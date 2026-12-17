#if UNITY_EDITOR
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static IntroBuilder;

/// SOLO EDITOR. Ropavejero > Creditos > Crear escena de creditos:
/// crea la escena "Credits" (junto a MainMenu) con camara negra, luciernagas, las plantillas de los creditos,
/// la portada final con "¡Gracias por jugar!" y el circulo de "mantener para saltar". La agrega a la lista de escenas.
public static class CreditsBuilder
{
    const string SceneName = "Credits";
    const string GenFolder = "Assets/Game/UI/Generated";

    [MenuItem("Ropavejero/Creditos/Crear escena de creditos")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string folder = "Assets/Scenes";
        string menuGuid = AssetDatabase.FindAssets("MainMenu t:Scene").FirstOrDefault();
        if (menuGuid != null) folder = Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(menuGuid)).Replace('\\', '/');
        string scenePath = folder + "/" + SceneName + ".unity";
        if (File.Exists(scenePath) &&
            !EditorUtility.DisplayDialog("Creditos", "Ya existe " + scenePath + ". ¿Reemplazarla?", "Reemplazar", "Cancelar"))
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- Camara negra + luciernagas ----------
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();

        var fso = new SerializedObject(new GameObject("Luciernagas").AddComponent<MenuFireflies>());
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
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var root = canvasGo.transform;

        // Bloque de creditos
        var block = NewRect("Creditos", root);
        block.anchorMin = block.anchorMax = block.pivot = new Vector2(0.5f, 0.5f);
        block.sizeDelta = new Vector2(1500f, 0f);
        block.anchoredPosition = new Vector2(0f, 30f);
        var vlg = block.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 34f;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        block.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Plantilla: titulo del equipo
        var section = Text("Titulo equipo (plantilla)", block, "EQUIPO DE ARTE", 30f,
                           new Color(0.95f, 0.78f, 0.45f), TextAlignmentOptions.Center, true);
        section.characterSpacing = 12f;

        // Plantilla: persona (nombre + rol)
        var person = NewRect("Persona (plantilla)", block);
        var personGroup = person.gameObject.AddComponent<CanvasGroup>();
        var pv = person.gameObject.AddComponent<VerticalLayoutGroup>();
        pv.childAlignment = TextAnchor.MiddleCenter;
        pv.spacing = 6f;
        pv.childControlWidth = pv.childControlHeight = true;
        pv.childForceExpandWidth = true;
        pv.childForceExpandHeight = false;
        Text("Nombre", person, "Camilo Ospina", 50f, new Color(0.96f, 0.95f, 0.92f), TextAlignmentOptions.Center, true);
        Text("Rol", person, "Director de arte · Artista líder\nPersonajes, escenarios, assets, UI y arte conceptual", 27f,
             new Color(0.68f, 0.66f, 0.62f), TextAlignmentOptions.Center, false);

        // ---------- Portada final ----------
        var final = NewRect("Portada final", root);
        Stretch(final);
        var finalGroup = final.gameObject.AddComponent<CanvasGroup>();
        finalGroup.blocksRaycasts = false;

        var coverRt = NewRect("Portada (imagen del menu)", final);
        coverRt.anchorMin = coverRt.anchorMax = coverRt.pivot = new Vector2(0.5f, 0.5f);
        coverRt.sizeDelta = new Vector2(1920f, 1080f);
        var cover = coverRt.gameObject.AddComponent<Image>();
        cover.raycastTarget = false;
        cover.sprite = GuessCover();
        var arf = coverRt.gameObject.AddComponent<AspectRatioFitter>();
        arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        arf.aspectRatio = cover.sprite != null ? cover.sprite.rect.width / cover.sprite.rect.height : 16f / 9f;

        var shade = NewRect("Sombra inferior", final);
        shade.anchorMin = new Vector2(0f, 0f); shade.anchorMax = new Vector2(1f, 0.55f);
        shade.offsetMin = shade.offsetMax = Vector2.zero;
        var shadeImg = shade.gameObject.AddComponent<Image>();
        shadeImg.sprite = GradientSprite();
        shadeImg.color = new Color(0f, 0f, 0f, 0.9f);
        shadeImg.raycastTarget = false;

        var thanks = Text("Gracias", final, "¡Gracias por jugar!", 76f, Color.white, TextAlignmentOptions.Center, true);
        Bottom(thanks.rectTransform, 245f, 120f);
        var steam = Text("Steam", final, "Apoya el proyecto para que pronto llegue a Steam.", 36f,
                         new Color(0.95f, 0.86f, 0.62f), TextAlignmentOptions.Center, false);
        Bottom(steam.rectTransform, 170f, 60f);
        var cont = Text("Continuar", final, "Presiona cualquier tecla para volver al menú", 24f,
                        new Color(0.8f, 0.78f, 0.74f), TextAlignmentOptions.Center, false);
        Bottom(cont.rectTransform, 60f, 40f);

        // ---------- Saltar ----------
        var skip = NewRect("Saltar", root);
        skip.anchorMin = skip.anchorMax = skip.pivot = new Vector2(1f, 0f);
        skip.anchoredPosition = new Vector2(-60f, 50f);
        skip.sizeDelta = new Vector2(520f, 72f);
        var skipGroup = skip.gameObject.AddComponent<CanvasGroup>();
        skipGroup.alpha = 0f;
        skipGroup.blocksRaycasts = false;
        Sprite ring = RingSprite();
        var ringBg = NewRect("Circulo fondo", skip);
        ringBg.anchorMin = ringBg.anchorMax = ringBg.pivot = new Vector2(1f, 0.5f);
        ringBg.sizeDelta = new Vector2(64f, 64f);
        var bgImg = ringBg.gameObject.AddComponent<Image>();
        bgImg.sprite = ring; bgImg.color = new Color(1f, 1f, 1f, 0.18f); bgImg.raycastTarget = false;
        var ringFill = NewRect("Circulo relleno", ringBg);
        Stretch(ringFill);
        var fillImg = ringFill.gameObject.AddComponent<Image>();
        fillImg.sprite = ring;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Radial360;
        fillImg.fillOrigin = (int)Image.Origin360.Top;
        fillImg.fillAmount = 0f;
        fillImg.color = new Color(1f, 0.93f, 0.7f, 1f);
        fillImg.raycastTarget = false;
        var label = Text("Texto saltar", skip, "Mantén E / Esc para saltar", 26f, new Color(0.85f, 0.83f, 0.78f),
                         TextAlignmentOptions.MidlineRight, false);
        var lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = new Vector2(-84f, 0f);

        // ---------- CreditsSequence ----------
        var seqGo = new GameObject("Creditos");
        var seq = seqGo.AddComponent<CreditsSequence>();
        seq.LoadDefaultCredits();
        var so = new SerializedObject(seq);
        Set(so, "block", p => p.objectReferenceValue = block);
        Set(so, "sectionTemplate", p => p.objectReferenceValue = section);
        Set(so, "personTemplate", p => p.objectReferenceValue = personGroup);
        Set(so, "finalGroup", p => p.objectReferenceValue = finalGroup);
        Set(so, "cover", p => p.objectReferenceValue = cover);
        Set(so, "thanksText", p => p.objectReferenceValue = thanks);
        Set(so, "steamText", p => p.objectReferenceValue = steam);
        Set(so, "continueText", p => p.objectReferenceValue = cont);
        Set(so, "skipGroup", p => p.objectReferenceValue = skipGroup);
        Set(so, "skipFill", p => p.objectReferenceValue = fillImg);
        Set(so, "skipLabel", p => p.objectReferenceValue = label);
        so.ApplyModifiedPropertiesWithoutUndo();

        section.gameObject.SetActive(false);
        person.gameObject.SetActive(false);
        final.gameObject.SetActive(false);

        EditorSceneManager.SaveScene(scene, scenePath);
        AddToBuild(scenePath, null);
        Selection.activeObject = seqGo;
        Debug.Log("Creditos: escena creada en " + scenePath + " y agregada a la lista de escenas. " +
                  (cover.sprite == null ? "FALTA la portada: arrastra la imagen del menu a 'Portada final/Portada (imagen del menu)'. " : "") +
                  "Pon la musica en el SoundLibrary (entrada 'Credits').");
    }

    static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
                                TextAlignmentOptions align, bool title)
    {
        var rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        rt.gameObject.AddComponent<NoTranslate>();
        try { GameFonts.Apply(t, title); } catch { }
        t.fontSize = size;
        t.color = color;
        return t;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Bottom(RectTransform rt, float y, float height)
    {
        rt.anchorMin = new Vector2(0.1f, 0f); rt.anchorMax = new Vector2(0.9f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0f, height);
        rt.anchoredPosition = new Vector2(0f, y);
    }

    // Busca una imagen que parezca la portada (nombre con "portada", "cover" o "menu")
    static Sprite GuessCover()
    {
        foreach (var word in new[] { "portada", "cover", "mainmenu", "menu_bg", "fondo_menu" })
            foreach (var g in AssetDatabase.FindAssets(word + " t:Sprite"))
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g));
                if (s != null && s.rect.width >= 1000) return s;
            }
        return null;
    }

    // Degradado vertical: negro abajo -> transparente arriba
    static Sprite GradientSprite()
    {
        string path = GenFolder + "/CreditsShade.png";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;
        Directory.CreateDirectory(GenFolder);
        var tex = new Texture2D(4, 256, TextureFormat.RGBA32, false);
        for (int y = 0; y < 256; y++)
        {
            float k = 1f - y / 255f;
            byte a = (byte)(Mathf.SmoothStep(0f, 1f, k) * 255);
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color32(255, 255, 255, a));
        }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
