#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// SOLO EDITOR. Ropavejero > Intro > Crear escena de introduccion:
/// crea la escena "Intro" (junto a MainMenu), con camara negra, luciernagas, el bloque de texto, el circulo de
/// "mantener para saltar" e IntroSequence con la historia ya escrita. La agrega a la lista de escenas despues de MainMenu.
public static class IntroBuilder
{
    const string SceneName = "Intro";
    const string GenFolder = "Assets/Game/UI/Generated";

    [MenuItem("Ropavejero/Intro/Crear escena de introduccion")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Carpeta: la misma de MainMenu
        string folder = "Assets/Scenes";
        string menuGuid = AssetDatabase.FindAssets("MainMenu t:Scene").FirstOrDefault();
        string menuPath = menuGuid != null ? AssetDatabase.GUIDToAssetPath(menuGuid) : null;
        if (menuPath != null) folder = Path.GetDirectoryName(menuPath).Replace('\\', '/');
        string scenePath = folder + "/" + SceneName + ".unity";
        if (File.Exists(scenePath) &&
            !EditorUtility.DisplayDialog("Intro", "Ya existe " + scenePath + ". ¿Reemplazarla?", "Reemplazar", "Cancelar"))
            return;
        if (!AssetDatabase.IsValidFolder(folder)) Directory.CreateDirectory(folder);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- Camara negra ----------
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();

        // ---------- Luciernagas (las mismas del menu, mas tenues) ----------
        var ff = new GameObject("Luciernagas");
        var fireflies = ff.AddComponent<MenuFireflies>();
        var fso = new SerializedObject(fireflies);
        Set(fso, "count", p => p.intValue = 20);
        Set(fso, "area", p => p.vector2Value = new Vector2(17f, 9.5f));
        Set(fso, "sizeRange", p => p.vector2Value = new Vector2(0.06f, 0.14f));
        Set(fso, "minGlow", p => p.floatValue = 0.05f);
        Set(fso, "speedRange", p => p.vector2Value = new Vector2(0.15f, 0.45f));
        Set(fso, "color", p => p.colorValue = new Color(1f, 0.92f, 0.6f, 0.8f));
        Set(fso, "fadeInDelay", p => p.floatValue = 0.3f);
        Set(fso, "fadeInTime", p => p.floatValue = 3f);
        fso.ApplyModifiedPropertiesWithoutUndo();

        // ---------- Canvas ----------
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Bloque de texto centrado
        var block = NewRect("Texto", canvasGo.transform);
        block.anchorMin = block.anchorMax = new Vector2(0.5f, 0.5f);
        block.pivot = new Vector2(0.5f, 0.5f);
        block.sizeDelta = new Vector2(1500f, 0f);
        block.anchoredPosition = new Vector2(0f, 40f);
        var vlg = block.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 22f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var fit = block.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Frase de ejemplo
        var lineRt = NewRect("Frase (plantilla)", block);
        var line = lineRt.gameObject.AddComponent<TextMeshProUGUI>();
        line.text = "En las bodegas abandonadas de la aduana del Castillo de Salgar vive el Ropavejero.";
        line.fontSize = 40f;
        line.alignment = TextAlignmentOptions.Center;
        line.color = new Color(0.93f, 0.91f, 0.86f, 1f);
        line.textWrappingMode = TextWrappingModes.Normal;
        line.raycastTarget = false;
        lineRt.gameObject.AddComponent<NoTranslate>();
        try { GameFonts.Apply(line, false); } catch { }

        // Saltar: abajo a la derecha
        var skip = NewRect("Saltar", canvasGo.transform);
        skip.anchorMin = skip.anchorMax = new Vector2(1f, 0f);
        skip.pivot = new Vector2(1f, 0f);
        skip.anchoredPosition = new Vector2(-60f, 50f);
        skip.sizeDelta = new Vector2(520f, 72f);
        var skipGroup = skip.gameObject.AddComponent<CanvasGroup>();
        skipGroup.alpha = 0f;
        skipGroup.blocksRaycasts = false;
        skipGroup.interactable = false;

        Sprite ring = RingSprite();
        var ringBg = NewRect("Circulo fondo", skip);
        ringBg.anchorMin = ringBg.anchorMax = ringBg.pivot = new Vector2(1f, 0.5f);
        ringBg.sizeDelta = new Vector2(64f, 64f);
        ringBg.anchoredPosition = Vector2.zero;
        var bgImg = ringBg.gameObject.AddComponent<Image>();
        bgImg.sprite = ring;
        bgImg.color = new Color(1f, 1f, 1f, 0.18f);
        bgImg.raycastTarget = false;

        var ringFill = NewRect("Circulo relleno", ringBg);
        ringFill.anchorMin = Vector2.zero; ringFill.anchorMax = Vector2.one;
        ringFill.offsetMin = ringFill.offsetMax = Vector2.zero;
        var fillImg = ringFill.gameObject.AddComponent<Image>();
        fillImg.sprite = ring;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Radial360;
        fillImg.fillOrigin = (int)Image.Origin360.Top;
        fillImg.fillClockwise = true;
        fillImg.fillAmount = 0f;
        fillImg.color = new Color(1f, 0.93f, 0.7f, 1f);
        fillImg.raycastTarget = false;

        var labelRt = NewRect("Texto saltar", skip);
        labelRt.anchorMin = new Vector2(0f, 0f); labelRt.anchorMax = new Vector2(1f, 1f);
        labelRt.offsetMin = Vector2.zero; labelRt.offsetMax = new Vector2(-84f, 0f);
        var label = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = "Mantén E / Esc para saltar";
        label.fontSize = 26f;
        label.alignment = TextAlignmentOptions.MidlineRight;
        label.color = new Color(0.85f, 0.83f, 0.78f, 1f);
        label.raycastTarget = false;
        labelRt.gameObject.AddComponent<NoTranslate>();
        try { GameFonts.Apply(label, false); } catch { }

        // ---------- IntroSequence ----------
        var seqGo = new GameObject("Intro");
        var seq = seqGo.AddComponent<IntroSequence>();
        seq.LoadDefaultStory();
        var so = new SerializedObject(seq);
        Set(so, "textBlock", p => p.objectReferenceValue = block);
        Set(so, "lineTemplate", p => p.objectReferenceValue = line);
        Set(so, "skipGroup", p => p.objectReferenceValue = skipGroup);
        Set(so, "skipFill", p => p.objectReferenceValue = fillImg);
        Set(so, "skipLabel", p => p.objectReferenceValue = label);
        so.ApplyModifiedPropertiesWithoutUndo();
        lineRt.gameObject.SetActive(false);

        EditorSceneManager.SaveScene(scene, scenePath);
        AddToBuild(scenePath, menuPath);
        Selection.activeObject = seqGo;
        Debug.Log("Intro: escena creada en " + scenePath + " y agregada a la lista de escenas. " +
                  "Pon la musica en el SoundLibrary (entrada 'Intro') y la fuente en 'Frase (plantilla)'.");
    }

    internal static void Set(SerializedObject so, string name, System.Action<SerializedProperty> set)
    {
        var p = so.FindProperty(name);
        if (p != null) set(p);
        else Debug.LogWarning("Intro: no encontre el campo '" + name + "' en " + so.targetObject.GetType().Name);
    }

    internal static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    internal static void AddToBuild(string scenePath, string menuPath)
    {
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == scenePath);
        int idx = menuPath != null ? list.FindIndex(s => s.path == menuPath) : -1;
        var entry = new EditorBuildSettingsScene(scenePath, true);
        if (idx >= 0) list.Insert(idx + 1, entry); else list.Add(entry);
        EditorBuildSettings.scenes = list.ToArray();
    }

    // Anillo suave de 128 px (antialias), para el circulo de saltar
    internal static Sprite RingSprite()
    {
        string path = GenFolder + "/IntroRing.png";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;
        Directory.CreateDirectory(GenFolder);
        const int size = 128;
        float outer = size * 0.5f - 2f, inner = outer - 11f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
