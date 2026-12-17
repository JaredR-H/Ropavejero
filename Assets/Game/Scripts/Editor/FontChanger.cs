#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// SOLO EDITOR. Menu: Ropavejero > UI > Cambiar fuentes.
/// Busca TODOS los textos (TextMeshPro) de las escenas abiertas y, si quieres, de los prefabs del proyecto,
/// y les pone la fuente de TITULO o de TEXTO. Cada texto viene marcado segun una regla (tamano y nombre) y
/// puedes cambiarlo a mano antes de aplicar. Se puede deshacer con Ctrl+Z (escenas).
/// Tambien guarda las 2 fuentes en Assets/Resources/GameFonts.asset para los textos creados por codigo.
public class FontChanger : EditorWindow
{
    TMP_FontAsset titleFont, bodyFont;
    Material titleMaterial, bodyMaterial;
    float sizeThreshold = 40f;
    string titleKeywords = "Title,Titulo,Name,Timer,Price,Coins,Deaths,Shields,Counter,Header,Boss";
    bool includePrefabs = true;
    string filter = "";
    Vector2 scroll;

    class Entry
    {
        public TMP_Text sceneText;      // texto en una escena abierta
        public string prefabPath;       // o: texto dentro de un prefab
        public string childPath;
        public string label;
        public string preview;
        public float size;
        public bool title;
        public string currentFont;
    }
    readonly List<Entry> entries = new List<Entry>();

    [MenuItem("Ropavejero/UI/Cambiar fuentes")]
    static void Open()
    {
        var w = GetWindow<FontChanger>("Cambiar fuentes");
        w.minSize = new Vector2(520, 480);
        w.LoadSaved();
        w.Scan();
    }

    void LoadSaved()
    {
        var gf = Resources.Load<GameFonts>("GameFonts");
        if (gf == null) return;
        titleFont = gf.titleFont;
        bodyFont = gf.bodyFont;
        titleMaterial = gf.titleMaterial;
        bodyMaterial = gf.bodyMaterial;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Fuentes", EditorStyles.boldLabel);
        titleFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Títulos (Freckle Face)", titleFont, typeof(TMP_FontAsset), false);
        titleMaterial = (Material)EditorGUILayout.ObjectField("   Material títulos (opcional)", titleMaterial, typeof(Material), false);
        bodyFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Textos / descripciones", bodyFont, typeof(TMP_FontAsset), false);
        bodyMaterial = (Material)EditorGUILayout.ObjectField("   Material textos (opcional)", bodyMaterial, typeof(Material), false);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Regla para marcar como TÍTULO", EditorStyles.boldLabel);
        sizeThreshold = EditorGUILayout.FloatField("Tamaño mayor o igual a", sizeThreshold);
        titleKeywords = EditorGUILayout.TextField("O su nombre contiene", titleKeywords);
        includePrefabs = EditorGUILayout.ToggleLeft("Incluir prefabs del proyecto (Assets/)", includePrefabs);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Buscar textos otra vez")) Scan();
            if (GUILayout.Button("Volver a aplicar la regla")) foreach (var e in entries) e.title = Rule(e.label, e.size);
        }

        EditorGUILayout.Space(6);
        int nTitle = entries.Count(e => e.title);
        EditorGUILayout.LabelField(entries.Count + " textos encontrados: " + nTitle + " títulos, " + (entries.Count - nTitle) + " textos. Haz clic en el botón para cambiarlo.", EditorStyles.miniLabel);
        filter = EditorGUILayout.TextField("Filtrar", filter);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var e in entries)
        {
            if (!string.IsNullOrEmpty(filter) && e.label.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0 &&
                (e.preview ?? "").IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var old = GUI.color;
                GUI.color = e.title ? new Color(1f, 0.85f, 0.4f) : new Color(0.75f, 0.85f, 1f);
                if (GUILayout.Button(e.title ? "TÍTULO" : "TEXTO", GUILayout.Width(70))) e.title = !e.title;
                GUI.color = old;
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(e.label, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField("\"" + e.preview + "\"   ·   tamaño " + e.size.ToString("0") + "   ·   ahora: " + e.currentFont, EditorStyles.miniLabel);
                }
                if (e.sceneText != null && GUILayout.Button("Ver", GUILayout.Width(40)))
                {
                    Selection.activeObject = e.sceneText.gameObject;
                    EditorGUIUtility.PingObject(e.sceneText.gameObject);
                }
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(4);
        GUI.enabled = titleFont != null && bodyFont != null && entries.Count > 0;
        if (GUILayout.Button("APLICAR FUENTES", GUILayout.Height(32))) Apply();
        GUI.enabled = true;
        if (titleFont == null || bodyFont == null)
            EditorGUILayout.HelpBox("Asigna las 2 fuentes (archivos 'Font Asset' de TextMeshPro, no el .ttf).", MessageType.Info);
    }

    bool Rule(string label, float size)
    {
        if (size >= sizeThreshold) return true;
        foreach (var k in titleKeywords.Split(','))
        {
            string key = k.Trim();
            if (key.Length > 0 && label.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    static string PathOf(Transform t, Transform root)
    {
        var parts = new List<string>();
        while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
        return string.Join("/", parts);
    }

    static string Short(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace("\n", " ");
        return s.Length > 40 ? s.Substring(0, 40) + "…" : s;
    }

    void Scan()
    {
        entries.Clear();
        // Escenas abiertas
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    string label = scene.name + ": " + PathOf(t.transform, null);
                    entries.Add(new Entry
                    {
                        sceneText = t, label = label, preview = Short(t.text), size = t.fontSize,
                        title = Rule(label, t.fontSize), currentFont = t.font != null ? t.font.name : "(ninguna)"
                    });
                }
        }
        // Prefabs
        if (includePrefabs)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true))
                {
                    string child = PathOf(t.transform, go.transform);
                    string label = "[Prefab] " + System.IO.Path.GetFileNameWithoutExtension(path) + (child.Length > 0 ? "/" + child : "");
                    entries.Add(new Entry
                    {
                        prefabPath = path, childPath = child, label = label, preview = Short(t.text), size = t.fontSize,
                        title = Rule(label, t.fontSize), currentFont = t.font != null ? t.font.name : "(ninguna)"
                    });
                }
            }
        }
        Repaint();
    }

    void SetFont(TMP_Text t, bool title)
    {
        t.font = title ? titleFont : bodyFont;
        Material m = title ? titleMaterial : bodyMaterial;
        t.fontSharedMaterial = m != null ? m : t.font.material;
        EditorUtility.SetDirty(t);
    }

    void Apply()
    {
        int scenes = 0, prefabs = 0;
        // Escenas
        var dirtyScenes = new HashSet<Scene>();
        foreach (var e in entries.Where(x => x.sceneText != null))
        {
            Undo.RecordObject(e.sceneText, "Cambiar fuentes");
            SetFont(e.sceneText, e.title);
            if (PrefabUtility.IsPartOfPrefabInstance(e.sceneText)) PrefabUtility.RecordPrefabInstancePropertyModifications(e.sceneText);
            dirtyScenes.Add(e.sceneText.gameObject.scene);
            scenes++;
        }
        foreach (var s in dirtyScenes) EditorSceneManager.MarkSceneDirty(s);

        // Prefabs
        foreach (var group in entries.Where(x => x.prefabPath != null).GroupBy(x => x.prefabPath))
        {
            var root = PrefabUtility.LoadPrefabContents(group.Key);
            try
            {
                foreach (var e in group)
                {
                    Transform t = string.IsNullOrEmpty(e.childPath) ? root.transform : root.transform.Find(e.childPath);
                    var txt = t != null ? t.GetComponent<TMP_Text>() : null;
                    if (txt == null) continue;
                    SetFont(txt, e.title);
                    prefabs++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, group.Key);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        SaveGameFonts();
        Scan();
        Debug.Log("Fuentes cambiadas: " + scenes + " textos en escenas y " + prefabs + " en prefabs. Guarda la escena (Ctrl+S).");
    }

    // Guarda las fuentes para los textos que se crean por codigo
    void SaveGameFonts()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        const string path = "Assets/Resources/GameFonts.asset";
        var gf = AssetDatabase.LoadAssetAtPath<GameFonts>(path);
        if (gf == null)
        {
            gf = CreateInstance<GameFonts>();
            AssetDatabase.CreateAsset(gf, path);
        }
        gf.titleFont = titleFont;
        gf.titleMaterial = titleMaterial;
        gf.bodyFont = bodyFont;
        gf.bodyMaterial = bodyMaterial;
        EditorUtility.SetDirty(gf);
        AssetDatabase.SaveAssets();
    }
}
#endif
