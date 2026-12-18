#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// SOLO EDITOR. Menu Ropavejero > Iluminacion:
///  0. Hacer TODO           : los pasos 1, 3, 4 y 5 en el proyecto + el paso 2 en la escena abierta.
///  1. Configurar render    : URP con el Renderer 2D en todos los niveles de calidad, HDR y post-procesado.
///  2. Iluminacion de escena: luz global oscura, post-procesado (bloom, color, vineta, grano) y motas de polvo.
///                            Hazlo en la escena del juego y en la del Tutorial.
///  3. Antorchas en salas   : 8 luces de antorcha con titileo y sombras en cada sala (+4 velas moradas en la tienda).
///  4. Personajes y objetos : borde y luz propia (aura) en jugador, enemigos, jefe, proyectiles, objetos,
///                            rocas, trampas y botones de puzzle (luz que se enciende con la secuencia).
///  5. Sprites a Lit        : los sprites del juego pasan al material Sprite-Lit para que reciban las luces.
///  6. Sombras proyectadas  : sombra en el suelo que sale contraria a la antorcha mas cercana (y mas oscura cerca).
/// Se puede repetir sin duplicar nada. Las luces son Light 2D normales: muevelas o ajustalas como quieras.
public static class LightingTools
{
    const string Folder = "Assets/Game/Lighting";
    const string RoomLightsName = "Iluminacion sala";
    const string AuraName = "Luz aura";
    const string ButtonLightName = "Luz boton";

    // Posiciones de las antorchas en la sala (0..1 desde la esquina inferior izquierda de la vista de la sala)
    static readonly Vector2[] Torches =
    {
        new Vector2(0.257f, 0.943f), new Vector2(0.737f, 0.943f),    // pared de arriba
        new Vector2(0.259f, 0.055f), new Vector2(0.739f, 0.055f),    // pared de abajo
        new Vector2(0.019f, 0.716f), new Vector2(0.019f, 0.330f),    // pared izquierda
        new Vector2(0.979f, 0.719f), new Vector2(0.979f, 0.336f),    // pared derecha
    };
    static readonly Vector2[] ShopCandles =
    {
        new Vector2(0.381f, 0.670f), new Vector2(0.614f, 0.670f),    // velas de adelante del kiosco
        new Vector2(0.372f, 0.800f), new Vector2(0.623f, 0.800f),    // velas de atras
    };

    static readonly string[] SkipNames =
        { "shadow", "sombra", "glow", "aura", "brillo", "luz", "light", "fx", "borde", "outline", "weapon", "arma",
          "eye", "ojo", "telegraph", "flash", "trail", "estela", "icon", "label", "texto" };

    // =====================================================================================
    [MenuItem("Ropavejero/Iluminacion/0. Hacer TODO (proyecto + escena abierta)", priority = 0)]
    static void All()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ConfigureRender();
        RoomTorches();
        Actors();
        SpritesToLit();
        DropShadows();
        SceneLighting();
        Debug.Log("Iluminacion: listo. Repite '2. Crear iluminacion de escena' en la otra escena (Game / Tutorial).");
    }

    // =====================================================================================
    // 1. Render
    [MenuItem("Ropavejero/Iluminacion/1. Configurar render (URP 2D, HDR, post-procesado)", priority = 11)]
    static void ConfigureRender()
    {
        var assets = new List<UniversalRenderPipelineAsset>();
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset d) assets.Add(d);
        for (int i = 0; i < QualitySettings.names.Length; i++)
            if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset q && !assets.Contains(q)) assets.Add(q);
        if (assets.Count == 0) { Debug.LogError("Iluminacion: el proyecto no usa URP."); return; }

        Renderer2DData r2d = null;
        foreach (var a in assets) { r2d = Find2D(a); if (r2d != null) break; }
        if (r2d == null)
        {
            string g = AssetDatabase.FindAssets("t:Renderer2DData").FirstOrDefault();
            if (g != null) r2d = AssetDatabase.LoadAssetAtPath<Renderer2DData>(AssetDatabase.GUIDToAssetPath(g));
        }
        if (r2d == null) { Debug.LogError("Iluminacion: no encontre un Renderer 2D (Renderer2DData)."); return; }

        // Renderer 2D: HDR emulado y datos de post-procesado
        var rso = new SerializedObject(r2d);
        SetFloat(rso, "m_HDREmulationScale", 2f);
        var ppd = rso.FindProperty("m_PostProcessData");
        if (ppd != null && ppd.objectReferenceValue == null)
        {
            var data = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (data == null)
            {
                string g = AssetDatabase.FindAssets("t:PostProcessData").FirstOrDefault();
                if (g != null) data = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(g));
            }
            if (data != null) ppd.objectReferenceValue = data;
        }
        rso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(r2d);

        // Cada asset de URP (uno por nivel de calidad): HDR y Renderer 2D
        int fixedRenderers = 0;
        foreach (var a in assets)
        {
            var so = new SerializedObject(a);
            SetBool(so, "m_SupportsHDR", true);
            var list = so.FindProperty("m_RendererDataList");
            var idx = so.FindProperty("m_DefaultRendererIndex");
            if (list != null)
            {
                int di = idx != null ? Mathf.Clamp(idx.intValue, 0, Mathf.Max(0, list.arraySize - 1)) : 0;
                if (list.arraySize == 0) { list.arraySize = 1; di = 0; }
                var el = list.GetArrayElementAtIndex(di);
                if (!(el.objectReferenceValue is Renderer2DData)) { el.objectReferenceValue = r2d; fixedRenderers++; }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Iluminacion 1: render listo (" + assets.Count + " assets de URP, HDR activado" +
                  (fixedRenderers > 0 ? ", " + fixedRenderers + " pasados al Renderer 2D" : "") + ").");
    }

    static Renderer2DData Find2D(UniversalRenderPipelineAsset a)
    {
        var list = new SerializedObject(a).FindProperty("m_RendererDataList");
        if (list == null) return null;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue is Renderer2DData r) return r;
        return null;
    }

    // =====================================================================================
    // 2. Escena
    [MenuItem("Ropavejero/Iluminacion/2. Crear iluminacion de escena (escena abierta)", priority = 12)]
    static void SceneLighting()
    {
        EnsureFolder();
        var profile = GetOrCreateProfile();
        var dustMat = GetOrCreateDustMaterial();

        var director = Object.FindFirstObjectByType<LightingDirector>(FindObjectsInactive.Include);
        GameObject root;
        if (director != null) root = director.gameObject;
        else
        {
            root = new GameObject("Iluminacion (escena)");
            Undo.RegisterCreatedObjectUndo(root, "Iluminacion");
            director = root.AddComponent<LightingDirector>();
        }

        // Luz global PROPIA del juego (las otras, como la del Game Over, las maneja LightingDirector)
        Light2D global = null;
        foreach (var l in root.GetComponentsInChildren<Light2D>(true))
            if (l.lightType == Light2D.LightType.Global) { global = l; break; }
        if (global == null)
        {
            var g = new GameObject("Luz global (juego)");
            g.transform.SetParent(root.transform, false);
            global = ObjectFactory.AddComponent<Light2D>(g);
            var gso = new SerializedObject(global);
            SetInt(gso, "m_LightType", (int)Light2D.LightType.Global);
            gso.ApplyModifiedPropertiesWithoutUndo();
        }
        global.gameObject.SetActive(true);
        global.enabled = true;
        AllSortingLayers(global);
        global.intensity = 0.55f;
        global.color = new Color(0.74f, 0.68f, 0.95f);
        int others = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                           .Count(l => l != global && l.lightType == Light2D.LightType.Global);
        if (others > 0)
            Debug.Log("Iluminacion: hay " + others + " luz(es) global(es) mas en la escena (por ejemplo la del Game Over). " +
                      "No las toques: durante el juego se apagan solas y se encienden en Game Over.");

        // Post-procesado
        var volume = root.GetComponentInChildren<Volume>(true);
        if (volume == null)
        {
            var v = new GameObject("Post-procesado");
            v.transform.SetParent(root.transform, false);
            volume = v.AddComponent<Volume>();
        }
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;

        // Motas de polvo
        var dust = root.GetComponent<AmbientDust>();
        if (dust == null) dust = root.AddComponent<AmbientDust>();
        var dso = new SerializedObject(dust);
        SetObj(dso, "material", dustMat);
        SetString(dso, "sortingLayer", TopWorldLayer());
        dso.ApplyModifiedPropertiesWithoutUndo();

        var so = new SerializedObject(director);
        SetObj(so, "volume", volume);
        SetObj(so, "globalLight", global);
        so.ApplyModifiedPropertiesWithoutUndo();

        // Post-procesado encendido en la camara
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null) continue;
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeObject = root;
        Debug.Log("Iluminacion 2: escena '" + SceneManager.GetActiveScene().name + "' lista (luz global, post-procesado, motas). Guarda con Ctrl+S.");
    }

    static string TopWorldLayer()
    {
        var layers = SortingLayer.layers.Where(l => !l.name.ToUpperInvariant().Contains("UI")).ToArray();
        return layers.Length > 0 ? layers[layers.Length - 1].name : "Default";
    }

    static VolumeProfile GetOrCreateProfile()
    {
        string path = Folder + "/PostProcesado.asset";
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p != null) return p;
        p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);

        var bloom = p.Add<Bloom>(false);
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(0.9f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(new Color(1f, 0.92f, 0.85f));
        bloom.highQualityFiltering.Override(true);

        var ca = p.Add<ColorAdjustments>(false);
        ca.postExposure.Override(0.1f);
        ca.contrast.Override(14f);
        ca.saturation.Override(10f);
        ca.colorFilter.Override(new Color(1f, 0.97f, 0.94f));

        var lgg = p.Add<LiftGammaGain>(false);
        lgg.lift.Override(new Vector4(0.98f, 0.95f, 1.06f, 0f));    // sombras hacia morado/azul
        lgg.gain.Override(new Vector4(1.04f, 1f, 0.95f, 0f));       // luces hacia calido

        var vig = p.Add<Vignette>(false);
        vig.color.Override(new Color(0.07f, 0.02f, 0.09f));
        vig.intensity.Override(0.32f);
        vig.smoothness.Override(0.45f);

        var grain = p.Add<FilmGrain>(false);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.16f);
        grain.response.Override(0.8f);

        foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    static Material GetOrCreateDustMaterial()
    {
        string matPath = Folder + "/Motas.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m != null) return m;
        string texPath = Folder + "/Mota.png";
        if (!File.Exists(texPath))
        {
            var t = AmbientDust.SoftDot();
            File.WriteAllBytes(texPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.textureType = TextureImporterType.Sprite;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        m = new Material(sh) { name = "Motas" };
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        AssetDatabase.CreateAsset(m, matPath);
        return m;
    }

    // =====================================================================================
    // 3. Antorchas
    [MenuItem("Ropavejero/Iluminacion/3. Antorchas en todas las salas", priority = 13)]
    static void RoomTorches()
    {
        int rooms = 0;
        foreach (string path in PrefabPaths())
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<Room>(true) == null) continue;
            if (IsVariantOf<Room>(asset)) { Debug.Log("Iluminacion 3: " + asset.name + " es variante, hereda las luces de su base."); continue; }

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = 0;
                foreach (var room in root.GetComponentsInChildren<Room>(true))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(room.gameObject)) continue;
                    BuildRoomLights(room.gameObject);
                    n++;
                }
                if (n > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    rooms += n;
                    Debug.Log("Iluminacion 3: antorchas en " + path);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        // Salas puestas directamente en la escena (sin prefab)
        foreach (var room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(room.gameObject)) continue;
            BuildRoomLights(room.gameObject);
            rooms++;
            EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Iluminacion 3: antorchas en " + rooms + " salas.");
    }

    static void BuildRoomLights(GameObject root)
    {
        var room = root.GetComponent<Room>();
        var rso = new SerializedObject(room);
        Vector2 size = rso.FindProperty("screenSize")?.vector2Value ?? new Vector2(16f, 9f);
        var camPt = rso.FindProperty("cameraPoint")?.objectReferenceValue as Transform;
        Vector3 center = camPt != null ? root.transform.InverseTransformPoint(camPt.position) : Vector3.zero;

        var old = root.transform.Find(RoomLightsName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var holder = new GameObject(RoomLightsName);
        holder.transform.SetParent(root.transform, false);
        holder.transform.localPosition = new Vector3(center.x, center.y, 0f);

        float h = size.y;
        for (int i = 0; i < Torches.Length; i++)
        {
            Vector2 p = Vector2.Scale(Torches[i] - new Vector2(0.5f, 0.5f), size);
            MakeFlame(holder.transform, "Antorcha " + (i + 1), p, 0.30f * h, 1.35f,
                      new Color(1f, 0.6f, 0.3f), new Color(1f, 0.52f, 0.22f), new Color(1f, 0.74f, 0.4f), true);
        }
        if (root.GetComponentInChildren<ShopRoom>(true) != null)
        {
            for (int i = 0; i < ShopCandles.Length; i++)
            {
                Vector2 p = Vector2.Scale(ShopCandles[i] - new Vector2(0.5f, 0.5f), size);
                MakeFlame(holder.transform, "Vela morada " + (i + 1), p, 0.17f * h, 1.25f,
                          new Color(0.78f, 0.45f, 1f), new Color(0.65f, 0.35f, 1f), new Color(0.95f, 0.55f, 1f), false);
            }
        }
    }

    static void MakeFlame(Transform parent, string name, Vector2 pos, float radius, float intensity,
                          Color color, Color colorA, Color colorB, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var l = ObjectFactory.AddComponent<Light2D>(go);
        ConfigurePoint(l, radius, radius * 0.08f, intensity, color, 0.55f, shadows, 0.12f);

        var f = go.AddComponent<TorchFlicker>();
        var so = new SerializedObject(f);
        SetColor(so, "colorA", colorA);
        SetColor(so, "colorB", colorB);
        SetBool(so, "castShadows", shadows);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // =====================================================================================
    // 4. Personajes y objetos
    enum Kind { None, Player, Enemy, Boss, Projectile, Pickup, Button, Rock, Trap, Gate }

    [MenuItem("Ropavejero/Iluminacion/4. Luces, bordes y sombras en personajes y objetos", priority = 14)]
    static void Actors()
    {
        int count = 0, prefabs = 0;
        foreach (string path in PrefabPaths())
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || !HasActors(asset)) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = ProcessHierarchy(root);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, path); count += n; prefabs++; }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        // Objetos de la escena abierta que no vienen de un prefab
        var scene = SceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
        {
            int n = ProcessHierarchy(go);
            if (n > 0) { count += n; EditorSceneManager.MarkSceneDirty(scene); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log(shadowMode
            ? "Iluminacion 6: " + count + " objetos con sombra proyectada (" + prefabs + " prefabs)."
            : "Iluminacion 4: " + count + " objetos con borde y luz (" + prefabs + " prefabs).");
    }

    // =====================================================================================
    // 6. Sombras proyectadas (reaccionan a las antorchas)
    [MenuItem("Ropavejero/Iluminacion/6. Sombras proyectadas (reaccionan a las antorchas)", priority = 16)]
    static void DropShadows()
    {
        shadowMode = true;
        try { Actors(); }
        finally { shadowMode = false; }
    }

    static bool shadowMode;

    static bool AddDropShadow(SpriteRenderer main, Kind kind)
    {
        bool flat = kind == Kind.Button || kind == Kind.Projectile || kind == Kind.Pickup || kind == Kind.Trap;
        if (kind == Kind.Gate) return false;
        var ds = main.GetComponent<DynamicShadow>();
        if (ds == null) ds = main.gameObject.AddComponent<DynamicShadow>();
        var so = new SerializedObject(ds);
        SetBool(so, "flat", flat);
        if (kind == Kind.Boss) SetFloat(so, "maxAlpha", 0.55f);
        if (kind == Kind.Projectile) SetFloat(so, "flatOffset", 0.12f);
        so.ApplyModifiedPropertiesWithoutUndo();
        // Las sombras de Shadow Caster 2D sobran: se quitan para no tener dos sombras
        var sc = main.GetComponent<ShadowCaster2D>();
        if (sc != null) Object.DestroyImmediate(sc, true);
        return true;
    }

    static bool HasActors(GameObject go)
    {
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null && KindOf(mb) != Kind.None) return true;
        return false;
    }

    static Kind KindOf(MonoBehaviour mb)
    {
        switch (mb)
        {
            case PlayerController _: return Kind.Player;
            case BossController _: return Kind.Boss;
            case Enemy _: return Kind.Enemy;
            case EnemyProjectile _: return Kind.Projectile;
            case Arrow _: return Kind.Projectile;
            case PuzzleButton _: return Kind.Button;
            case Collectible _: return Kind.Pickup;
            case Chest _: return Kind.Pickup;
            case ItemPickup _: return Kind.Pickup;
            case WeaponPickup _: return Kind.Pickup;
            case BreakableObject _: return Kind.Rock;
            case SpikeTrap _: return Kind.Trap;
            case ArrowTrap _: return Kind.Trap;
            case UnstableFloor _: return Kind.Trap;
            case RoomGate _: return Kind.Gate;
        }
        return Kind.None;
    }

    static int ProcessHierarchy(GameObject root)
    {
        int n = 0;
        var done = new HashSet<GameObject>();
        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            Kind kind = KindOf(mb);
            if (kind == Kind.None) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(mb.gameObject)) continue;   // lo hace su propio prefab
            if (!done.Add(mb.gameObject)) continue;
            if (Process(mb, kind)) n++;
        }
        return n;
    }

    static bool Process(MonoBehaviour owner, Kind kind)
    {
        var main = MainRenderer(owner.gameObject);
        if (main == null) return false;
        if (shadowMode) return AddDropShadow(main, kind);

        Vector2 size = main.sprite != null ? (Vector2)main.sprite.bounds.size : Vector2.one;
        size = Vector2.Scale(size, new Vector2(Mathf.Abs(main.transform.lossyScale.x), Mathf.Abs(main.transform.lossyScale.y)));
        float h = Mathf.Max(0.2f, Mathf.Max(size.x, size.y));
        Vector3 localCenter = main.sprite != null ? main.sprite.bounds.center : Vector3.zero;

        // --- Borde ---
        if (main.GetComponent<WeaponReadability>() == null)
        {
            var o = main.GetComponent<SpriteOutline>();
            if (o == null) o = main.gameObject.AddComponent<SpriteOutline>();
            var oso = new SerializedObject(o);
            SetFloat(oso, "width", kind == Kind.Boss ? 0.065f : kind == Kind.Projectile ? 0.035f : 0.045f);
            oso.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- Luz ---
        switch (kind)
        {
            case Kind.Player:
                Aura(main, localCenter, LightAura.Kind.Player, 2.4f * h, 0.85f, new Color(1f, 0.9f, 0.78f), 0f, 0f); break;
            case Kind.Enemy:
                Aura(main, localCenter, LightAura.Kind.Enemy, 1.9f * h, 0.6f, new Color(1f, 0.45f, 0.35f), 0f, 0f); break;
            case Kind.Boss:
                Aura(main, localCenter, LightAura.Kind.Boss, 1.5f * h, 0.85f, new Color(0.8f, 0.35f, 0.55f), 0.08f, 0f); break;
            case Kind.Projectile:
                Aura(main, localCenter, LightAura.Kind.Projectile, Mathf.Max(0.9f, 3f * h), 1.2f, new Color(1f, 0.62f, 0.4f), 0f, 0.15f); break;
            case Kind.Pickup:
                Aura(main, localCenter, LightAura.Kind.Pickup, Mathf.Max(1.2f, 2f * h), 0.9f, new Color(1f, 0.85f, 0.45f), 0.12f, 0.08f); break;
            case Kind.Button:
                ButtonLight((PuzzleButton)owner, main, localCenter, h); break;
        }
        return true;
    }

    /// El SpriteRenderer principal: el mas grande que no sea sombra, brillo, arma, ojos, etc.
    static SpriteRenderer MainRenderer(GameObject go)
    {
        SpriteRenderer best = null;
        float bestArea = -1f;
        foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.GetComponent<WeaponReadability>() != null) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(r.gameObject) && !PrefabUtility.IsPartOfPrefabInstance(go)) continue;
            string n = r.gameObject.name.ToLowerInvariant();
            if (r.gameObject != go && SkipNames.Any(s => n.Contains(s))) continue;
            float area = r.sprite != null ? r.sprite.bounds.size.x * r.sprite.bounds.size.y : 0f;
            if (r.gameObject == go) area += 1000f;          // preferir el del mismo objeto
            if (area > bestArea) { bestArea = area; best = r; }
        }
        return best;
    }

    static void Aura(SpriteRenderer main, Vector3 localCenter, LightAura.Kind kind, float radius, float intensity,
                     Color color, float pulse, float volume)
    {
        var t = main.transform.Find(AuraName);
        GameObject go = t != null ? t.gameObject : new GameObject(AuraName);
        go.transform.SetParent(main.transform, false);
        go.transform.localPosition = localCenter;
        var l = go.GetComponent<Light2D>();
        if (l == null) l = ObjectFactory.AddComponent<Light2D>(go);
        ConfigurePoint(l, radius, radius * 0.15f, intensity, color, 0.6f, false, volume);

        var a = go.GetComponent<LightAura>();
        if (a == null) a = go.AddComponent<LightAura>();
        var so = new SerializedObject(a);
        SetInt(so, "kind", (int)kind);
        SetObj(so, "follow", main);
        SetFloat(so, "pulse", pulse);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ButtonLight(PuzzleButton button, SpriteRenderer main, Vector3 localCenter, float h)
    {
        var t = main.transform.Find(ButtonLightName);
        GameObject go = t != null ? t.gameObject : new GameObject(ButtonLightName);
        go.transform.SetParent(main.transform, false);
        go.transform.localPosition = localCenter;
        var l = go.GetComponent<Light2D>();
        if (l == null) l = ObjectFactory.AddComponent<Light2D>(go);
        Color c = SpriteColor(main.sprite);
        ConfigurePoint(l, 2.6f * h, 0.25f * h, 0.12f, c, 0.5f, false, 0.3f);

        var so = new SerializedObject(button);
        SetObj(so, "glowLight", l);
        SetColor(so, "glowColor", c);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// Color "real" de un sprite (promedio de sus pixeles mas saturados), leyendo el archivo de imagen.
    static Color SpriteColor(Sprite s)
    {
        Color fallback = new Color(1f, 0.9f, 0.6f);
        if (s == null) return fallback;
        string p = AssetDatabase.GetAssetPath(s.texture);
        if (string.IsNullOrEmpty(p) || !File.Exists(p)) return fallback;
        var tex = new Texture2D(2, 2);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(p))) return fallback;
            float k = tex.width / (float)s.texture.width;
            Rect r = s.rect;
            Vector3 sum = Vector3.zero;
            float w = 0f;
            const int N = 24;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int px = Mathf.Clamp(Mathf.RoundToInt((r.x + (x + 0.5f) / N * r.width) * k), 0, tex.width - 1);
                    int py = Mathf.Clamp(Mathf.RoundToInt((r.y + (y + 0.5f) / N * r.height) * k), 0, tex.height - 1);
                    Color c = tex.GetPixel(px, py);
                    if (c.a < 0.5f) continue;
                    Color.RGBToHSV(c, out _, out float sat, out float val);
                    float wt = sat * sat * val;
                    sum += new Vector3(c.r, c.g, c.b) * wt;
                    w += wt;
                }
            if (w < 0.01f) return fallback;
            Vector3 avg = sum / w;
            float m = Mathf.Max(avg.x, Mathf.Max(avg.y, avg.z));
            if (m < 0.01f) return fallback;
            return new Color(avg.x / m, avg.y / m, avg.z / m);
        }
        finally { Object.DestroyImmediate(tex); }
    }

    // =====================================================================================
    // 5. Sprites a Lit
    [MenuItem("Ropavejero/Iluminacion/5. Pasar sprites al material Lit (reciben luz)", priority = 15)]
    static void SpritesToLit()
    {
        var lit = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
        if (lit == null)
        {
            string g = AssetDatabase.FindAssets("Sprite-Lit-Default t:Material").FirstOrDefault();
            if (g != null) lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
        }
        if (lit == null) { Debug.LogError("Iluminacion 5: no encontre el material Sprite-Lit-Default."); return; }

        int changed = 0;
        foreach (string path in PrefabPaths())
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<SpriteRenderer>(true) == null) continue;
            if (!asset.GetComponentsInChildren<SpriteRenderer>(true).Any(r => NeedsLit(r))) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = 0;
                foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (NeedsLit(r) && !PrefabUtility.IsPartOfPrefabInstance(r.gameObject)) { r.sharedMaterial = lit; n++; }
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, path); changed += n; }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        var scene = SceneManager.GetActiveScene();
        foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!NeedsLit(r) || PrefabUtility.IsPartOfPrefabInstance(r.gameObject)) continue;
            Undo.RecordObject(r, "Lit");
            r.sharedMaterial = lit;
            changed++;
            EditorSceneManager.MarkSceneDirty(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Iluminacion 5: " + changed + " sprites pasados a Sprite-Lit-Default.");
    }

    static bool NeedsLit(SpriteRenderer r)
    {
        if (r == null || r.GetComponent<WeaponReadability>() != null) return false;
        string n = r.gameObject.name.ToLowerInvariant();
        if (SkipNames.Any(s => n.Contains(s))) return false;
        var m = r.sharedMaterial;
        if (m == null || m.shader == null) return true;
        string sh = m.shader.name;
        return sh == "Sprites/Default" || sh == "Universal Render Pipeline/2D/Sprite-Unlit-Default";
    }

    // =====================================================================================
    // Utilidades
    static IEnumerable<string> PrefabPaths() =>
        AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath);

    static bool IsVariantOf<T>(GameObject asset) where T : Component
    {
        if (PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Variant) return false;
        var basePrefab = PrefabUtility.GetCorrespondingObjectFromSource(asset);
        return basePrefab != null && basePrefab.GetComponent<T>() != null;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Game")) AssetDatabase.CreateFolder("Assets", "Game");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game", "Lighting");
    }

    static void ConfigurePoint(Light2D l, float outer, float inner, float intensity, Color color, float falloff,
                               bool shadows, float volume)
    {
        var so = new SerializedObject(l);
        SetInt(so, "m_LightType", (int)Light2D.LightType.Point);
        SetBool(so, "m_ShadowsEnabled", shadows);
        SetFloat(so, "m_ShadowIntensity", 0.55f);
        SetFloat(so, "m_ShadowSoftness", 0.3f);
        bool hasVol = SetBool(so, "m_LightVolumeEnabled", volume > 0f);
        SetFloat(so, "m_LightVolumeIntensity", volume);
        if (!hasVol) SetFloat(so, "m_LightVolumeOpacity", volume);
        so.ApplyModifiedPropertiesWithoutUndo();
        AllSortingLayers(l);
        l.pointLightOuterRadius = outer;
        l.pointLightInnerRadius = inner;
        l.intensity = intensity;
        l.color = color;
        l.falloffIntensity = falloff;
    }

    static void AllSortingLayers(Light2D l)
    {
        var so = new SerializedObject(l);
        var p = so.FindProperty("m_ApplyToSortingLayers");
        if (p == null) return;
        var layers = SortingLayer.layers;
        p.arraySize = layers.Length;
        for (int i = 0; i < layers.Length; i++) p.GetArrayElementAtIndex(i).intValue = layers[i].id;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static bool SetFloat(SerializedObject so, string n, float v) { var p = so.FindProperty(n); if (p == null) return false; p.floatValue = v; return true; }
    static bool SetInt(SerializedObject so, string n, int v) { var p = so.FindProperty(n); if (p == null) return false; p.intValue = v; return true; }
    static bool SetBool(SerializedObject so, string n, bool v) { var p = so.FindProperty(n); if (p == null) return false; p.boolValue = v; return true; }
    static bool SetColor(SerializedObject so, string n, Color v) { var p = so.FindProperty(n); if (p == null) return false; p.colorValue = v; return true; }
    static bool SetString(SerializedObject so, string n, string v) { var p = so.FindProperty(n); if (p == null) return false; p.stringValue = v; return true; }
    static bool SetObj(SerializedObject so, string n, Object v) { var p = so.FindProperty(n); if (p == null) return false; p.objectReferenceValue = v; return true; }
}
#endif
