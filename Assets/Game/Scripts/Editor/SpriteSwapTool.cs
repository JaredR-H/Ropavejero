#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// SOLO EDITOR. Ropavejero > Cambiar sprites (mismo tamano):
/// Pones parejas "sprite viejo -> sprite nuevo" y:
///  1. Igualar tamano: ajusta el Pixels Per Unit, el pivote y los bordes (9-slice) del sprite NUEVO para que mida
///     lo mismo que el viejo y quede apoyado en el mismo punto (aunque la imagen nueva tenga otra resolucion).
///  2. Reemplazar: cambia el viejo por el nuevo en TODO el proyecto: prefabs (tambien los cambios hechos dentro de
///     prefabs anidados, como los botones de puzzle puestos en cada sala), TODAS las escenas (no solo la abierta),
///     animaciones, ScriptableObjects y listas de sprites en scripts. No toca posiciones ni escalas.
///  Buscar: dice en que archivos se usa cada sprite viejo, y si no se usa, por que puede ser.
public class SpriteSwapTool : EditorWindow
{
    [System.Serializable]
    class Pair { public Sprite oldSprite; public Sprite newSprite; }

    List<Pair> pairs = new List<Pair> { new Pair() };
    bool keepHeight = true;
    bool matchPivot = true;
    bool matchBorder = true;
    bool fixColliders = true;
    Vector2 scroll;

    static readonly string[] YamlExt = { ".prefab", ".unity", ".asset", ".anim", ".controller", ".overrideController", ".playable", ".mat" };

    [MenuItem("Ropavejero/Cambiar sprites (mismo tamano)")]
    static void Open() => GetWindow<SpriteSwapTool>("Cambiar sprites");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Pon cada sprite VIEJO con su sprite NUEVO. 1) Igualar tamano  2) Reemplazar en todo el proyecto.\n" +
                                "Haz una copia o commit antes: toca muchos archivos.", MessageType.Info);
        if (EditorSettings.serializationMode != SerializationMode.ForceText)
            EditorGUILayout.HelpBox("Project Settings > Editor > Asset Serialization debe estar en 'Force Text' para reemplazar en escenas y prefabs anidados.", MessageType.Warning);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < pairs.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            pairs[i].oldSprite = (Sprite)EditorGUILayout.ObjectField(pairs[i].oldSprite, typeof(Sprite), false);
            GUILayout.Label("→", GUILayout.Width(16));
            pairs[i].newSprite = (Sprite)EditorGUILayout.ObjectField(pairs[i].newSprite, typeof(Sprite), false);
            if (pairs[i].oldSprite != null && pairs[i].newSprite != null)
                GUILayout.Label(SizeText(pairs[i].oldSprite) + " → " + SizeText(pairs[i].newSprite), EditorStyles.miniLabel, GUILayout.Width(170));
            if (GUILayout.Button("x", GUILayout.Width(22))) { pairs.RemoveAt(i); i--; }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Pareja")) pairs.Add(new Pair());
        if (GUILayout.Button("Emparejar por nombre (seleccion en Project)")) PairBySelection();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        keepHeight = EditorGUILayout.Toggle(new GUIContent("Igualar por ALTO", "Desmarcado: iguala por ancho."), keepHeight);
        matchPivot = EditorGUILayout.Toggle(new GUIContent("Copiar pivote", "El nuevo se apoya en el mismo punto (pies, base...)."), matchPivot);
        matchBorder = EditorGUILayout.Toggle(new GUIContent("Copiar bordes (9-slice)", "Para botones de UI en modo Sliced: el nuevo recibe los bordes del viejo, escalados a su resolucion."), matchBorder);
        fixColliders = EditorGUILayout.Toggle(new GUIContent("Ajustar colliders", "BoxCollider2D y PolygonCollider2D del objeto se escalan al sprite nuevo."), fixColliders);

        EditorGUILayout.Space();
        if (GUILayout.Button("Buscar donde se usan los sprites viejos", GUILayout.Height(24))) FindUsages(true);
        if (GUILayout.Button("1. Igualar tamano de los sprites nuevos", GUILayout.Height(28))) MatchSizes();
        if (GUILayout.Button("2. Reemplazar en todo el proyecto", GUILayout.Height(28))) ReplaceEverywhere();
    }

    static string SizeText(Sprite s) => s.rect.width + "x" + s.rect.height + " @" + s.pixelsPerUnit;

    // Selecciona en Project los sprites NUEVOS: se emparejan con sprites viejos de mismo nombre (sin "_new", "v2", etc.)
    void PairBySelection()
    {
        var news = Selection.objects.SelectMany(o =>
        {
            if (o is Sprite sp) return new[] { sp };
            string path = AssetDatabase.GetAssetPath(o);
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
        }).Distinct().ToList();
        int found = 0;
        foreach (var n in news)
        {
            string key = Clean(n.name);
            string newPath = AssetDatabase.GetAssetPath(n);
            Sprite old = null;
            foreach (var g in AssetDatabase.FindAssets(key + " t:Sprite"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p == newPath) continue;
                old = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>().FirstOrDefault(s => Clean(s.name) == key);
                if (old != null) break;
            }
            if (old == null) continue;
            pairs.RemoveAll(x => x.oldSprite == null && x.newSprite == null);
            pairs.Add(new Pair { oldSprite = old, newSprite = n });
            found++;
        }
        Debug.Log("Cambiar sprites: " + found + " parejas encontradas por nombre de " + news.Count + " seleccionados.");
    }

    static string Clean(string n)
    {
        n = n.ToLowerInvariant();
        foreach (var t in new[] { "_new", "-new", " new", "_nuevo", "_v2", "_v3", "_final", " (1)" }) n = n.Replace(t, "");
        return n.Trim();
    }

    // ---------- 1. Igualar tamano ----------
    void MatchSizes()
    {
        int done = 0;
        foreach (var p in pairs)
        {
            if (p.oldSprite == null || p.newSprite == null) continue;
            string path = AssetDatabase.GetAssetPath(p.newSprite);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            // Tamano en el mundo del viejo = pixeles / PPU. El nuevo debe medir lo mismo.
            float oldWorld = keepHeight ? p.oldSprite.rect.height / p.oldSprite.pixelsPerUnit : p.oldSprite.rect.width / p.oldSprite.pixelsPerUnit;
            float scale = 1f;   // por si la textura se importo mas pequena (Max Size)
            imp.GetSourceTextureWidthAndHeight(out int srcW, out int srcH);
            if (p.newSprite.texture != null && p.newSprite.texture.width > 0) scale = srcW / (float)p.newSprite.texture.width;
            float newPixels = (keepHeight ? p.newSprite.rect.height : p.newSprite.rect.width) * scale;
            imp.spritePixelsPerUnit = newPixels / Mathf.Max(0.0001f, oldWorld);

            if (imp.spriteImportMode == SpriteImportMode.Single)
            {
                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                if (matchPivot)
                {
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = new Vector2(p.oldSprite.pivot.x / p.oldSprite.rect.width, p.oldSprite.pivot.y / p.oldSprite.rect.height);
                }
                if (matchBorder && p.oldSprite.border.sqrMagnitude > 0f)
                {
                    // border = (izq, abajo, der, arriba) en pixeles: se escala a la resolucion del nuevo
                    float kx = p.newSprite.rect.width * scale / p.oldSprite.rect.width;
                    float ky = p.newSprite.rect.height * scale / p.oldSprite.rect.height;
                    var b = p.oldSprite.border;
                    settings.spriteBorder = new Vector4(Mathf.Round(b.x * kx), Mathf.Round(b.y * ky), Mathf.Round(b.z * kx), Mathf.Round(b.w * ky));
                }
                imp.SetTextureSettings(settings);
            }
            imp.SaveAndReimport();
            done++;
        }
        Debug.Log("Cambiar sprites: tamano igualado en " + done + " sprites nuevos (Pixels Per Unit, pivote y bordes).");
    }

    // ---------- Buscar ----------
    struct Ref { public string guid; public long id; public string Key => "fileID: " + id + ", guid: " + guid; }

    static bool GetRef(Sprite s, out Ref r)
    {
        r = default;
        if (s == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out string g, out long id)) return false;
        r = new Ref { guid = g, id = id };
        return true;
    }

    static IEnumerable<string> YamlFiles() =>
        Directory.GetFiles("Assets", "*.*", SearchOption.AllDirectories)
                 .Where(f => YamlExt.Contains(Path.GetExtension(f).ToLowerInvariant()))
                 .Select(f => f.Replace('\\', '/'));

    /// Devuelve cuantas referencias hay en total. Con 'log' escribe en la consola donde estan.
    int FindUsages(bool log)
    {
        AssetDatabase.SaveAssets();
        var files = YamlFiles().ToList();
        int total = 0;
        foreach (var p in pairs)
        {
            if (p.oldSprite == null || !GetRef(p.oldSprite, out var r)) continue;
            var where = new List<string>();
            var otherIds = new Dictionary<long, int>();
            foreach (var f in files)
            {
                string txt = File.ReadAllText(f);
                if (!txt.Contains(r.guid)) continue;
                int n = Count(txt, r.Key);
                if (n > 0) where.Add(f + " (" + n + ")");
                // La misma imagen usada con OTRO sub-sprite (hoja cortada en varios sprites)
                int i = 0;
                while ((i = txt.IndexOf("guid: " + r.guid, i)) >= 0)
                {
                    int s = txt.LastIndexOf("fileID: ", i);
                    if (s >= 0 && long.TryParse(txt.Substring(s + 8, i - s - 8).Trim(' ', ','), out long id) && id != r.id)
                        otherIds[id] = otherIds.TryGetValue(id, out int c) ? c + 1 : 1;
                    i += 10;
                }
            }
            total += where.Count;
            if (!log) continue;
            if (where.Count > 0)
            {
                Debug.Log("Cambiar sprites: '" + p.oldSprite.name + "' se usa en " + where.Count + " archivos:\n  " + string.Join("\n  ", where.Take(40)), p.oldSprite);
                continue;
            }
            var msg = new StringBuilder("Cambiar sprites: '" + p.oldSprite.name + "' NO se usa en ningun prefab, escena, animacion ni asset.");
            if (otherIds.Count > 0)
            {
                var subs = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(p.oldSprite)).OfType<Sprite>();
                var names = new List<string>();
                foreach (var s in subs)
                    if (GetRef(s, out var sr) && otherIds.ContainsKey(sr.id)) names.Add("'" + s.name + "'");
                msg.Append("\n  PERO esa misma imagen se usa con otro sprite: " + (names.Count > 0 ? string.Join(", ", names) : "(un sprite que ya no existe en la hoja)") +
                           ". Arrastra ese sprite en el campo de la izquierda (despliega la imagen en Project con la flechita).");
            }
            else
            {
                msg.Append("\n  Posibles causas: el objeto usa otra imagen (selecciona el boton en la escena o prefab y arrastra al campo de la izquierda el sprite que tenga en su SpriteRenderer/Image/script)," +
                           " o el sprite lo carga el codigo, o el objeto se crea por codigo.");
            }
            Debug.LogWarning(msg.ToString(), p.oldSprite);
        }
        return total;
    }

    static int Count(string txt, string key)
    {
        int n = 0, i = 0;
        while ((i = txt.IndexOf(key, i)) >= 0) { n++; i += key.Length; }
        return n;
    }

    // ---------- 2. Reemplazar ----------
    void ReplaceEverywhere()
    {
        var valid = pairs.Where(p => p.oldSprite != null && p.newSprite != null && p.oldSprite != p.newSprite).ToList();
        if (valid.Count == 0) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;   // las escenas se editan en disco
        AssetDatabase.SaveAssets();

        // a) Colliders: se ajustan con el objeto real en los prefabs que tienen el sprite en su SpriteRenderer
        var map = valid.ToDictionary(p => p.oldSprite, p => p.newSprite);
        int colliderFixes = 0;
        if (fixColliders)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || !asset.GetComponentsInChildren<SpriteRenderer>(true).Any(r => r.sprite != null && map.ContainsKey(r.sprite))) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int n = 0;
                    foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        if (sr.sprite == null || !map.TryGetValue(sr.sprite, out var ns)) continue;
                        if (PrefabUtility.IsPartOfPrefabInstance(sr)) continue;   // lo hace su propio prefab
                        Vector2 oldSize = sr.sprite.bounds.size;
                        sr.sprite = ns;
                        if (FixColliders(sr.gameObject, oldSize, ns.bounds.size)) colliderFixes++;
                        n++;
                    }
                    if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        // b) Todo lo demas, directo en los archivos: prefabs anidados, todas las escenas, animaciones, datos...
        var refs = new List<(string from, string to, string name)>();
        foreach (var p in valid)
            if (GetRef(p.oldSprite, out var a) && GetRef(p.newSprite, out var b)) refs.Add((a.Key, b.Key, p.oldSprite.name));

        var openScenes = new List<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++) openScenes.Add(SceneManager.GetSceneAt(i).path);

        int total = 0, filesChanged = 0;
        bool openSceneChanged = false;
        var perSprite = refs.ToDictionary(r => r.name, r => 0);
        var utf8 = new UTF8Encoding(false);
        try
        {
            var files = YamlFiles().ToList();
            for (int fi = 0; fi < files.Count; fi++)
            {
                string f = files[fi];
                if (fi % 50 == 0) EditorUtility.DisplayProgressBar("Cambiar sprites", f, fi / (float)files.Count);
                string txt = File.ReadAllText(f);
                int n = 0;
                foreach (var r in refs)
                {
                    int c = Count(txt, r.from);
                    if (c == 0) continue;
                    txt = txt.Replace(r.from, r.to);
                    n += c;
                    perSprite[r.name] += c;
                }
                if (n == 0) continue;
                File.WriteAllText(f, txt, utf8);
                total += n;
                filesChanged++;
                if (openScenes.Contains(f)) openSceneChanged = true;
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        AssetDatabase.Refresh();
        if (openSceneChanged && openScenes.Count > 0 && !string.IsNullOrEmpty(openScenes[0]))
        {
            // Recargar las escenas abiertas para ver el cambio
            EditorSceneManager.OpenScene(openScenes[0], OpenSceneMode.Single);
            for (int i = 1; i < openScenes.Count; i++)
                if (!string.IsNullOrEmpty(openScenes[i])) EditorSceneManager.OpenScene(openScenes[i], OpenSceneMode.Additive);
        }

        var detail = string.Join("\n  ", perSprite.Select(kv => kv.Key + ": " + kv.Value + (kv.Value == 0 ? "  <- no se encontro (usa 'Buscar' para ver por que)" : "")));
        Debug.Log("Cambiar sprites: " + total + " referencias cambiadas en " + filesChanged + " archivos (escenas, prefabs, animaciones y datos)" +
                  (colliderFixes > 0 ? ", " + colliderFixes + " colliders ajustados" : "") + ".\n  " + detail);
        if (perSprite.Values.Any(v => v == 0) && colliderFixes == 0) FindUsages(true);
    }

    static bool FixColliders(GameObject go, Vector2 oldSize, Vector2 newSize)
    {
        if (oldSize.x <= 0f || oldSize.y <= 0f) return false;
        Vector2 k = new Vector2(newSize.x / oldSize.x, newSize.y / oldSize.y);
        if ((k - Vector2.one).sqrMagnitude < 0.0001f) return false;            // mismo tamano: nada que ajustar
        bool any = false;
        foreach (var box in go.GetComponents<BoxCollider2D>())
        {
            box.size = Vector2.Scale(box.size, k);
            box.offset = Vector2.Scale(box.offset, k);
            any = true;
        }
        foreach (var poly in go.GetComponents<PolygonCollider2D>())
        {
            for (int p = 0; p < poly.pathCount; p++)
                poly.SetPath(p, poly.GetPath(p).Select(v => Vector2.Scale(v, k)).ToArray());
            any = true;
        }
        return any;
    }
}
#endif
