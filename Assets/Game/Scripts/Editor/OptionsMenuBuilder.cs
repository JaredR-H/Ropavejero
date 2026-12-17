#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// SOLO EDITOR. Ropavejero > UI > Crear menu de opciones (en cada escena: MainMenu, Tutorial y Game).
///  - Arma el menu de opciones completo y conectado, con el MISMO estilo de tu menu de pausa:
///    copia el marco, el boton (sprite, fuente y colores) y la fuente del titulo "PAUSA".
///  - Conecta solo los botones que dicen "OPCIONES" para que abran el menu.
///  - Traduce los textos de los menus que conoce (PAUSA, CONTINUAR, REINICIAR, OPCIONES, SALIR, JUGAR...).
/// Ropavejero > UI > Traducir textos de los menus: solo lo ultimo (si agregas botones nuevos).
public static class OptionsMenuBuilder
{
    const string GenFolder = "Assets/Game/UI/Generated";
    static readonly Color Dark = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    static readonly Color FillBlue = new Color32(0x5B, 0x8C, 0xC8, 0xFF);
    static readonly Color Cream = new Color32(0xF3, 0xE6, 0xD6, 0xFF);

    // Textos conocidos: ES -> (ES, EN, PT)
    static readonly Dictionary<string, string[]> Known = new Dictionary<string, string[]>
    {
        { "PAUSA", new[] { "Pausa", "Pause", "Pausa" } },
        { "CONTINUAR", new[] { "Continuar", "Continue", "Continuar" } },
        { "REANUDAR", new[] { "Reanudar", "Resume", "Retomar" } },
        { "REINICIAR", new[] { "Reiniciar", "Restart", "Reiniciar" } },
        { "REINTENTAR", new[] { "Reintentar", "Retry", "Tentar de novo" } },
        { "OPCIONES", new[] { "Opciones", "Options", "Opções" } },
        { "SALIR", new[] { "Salir", "Quit", "Sair" } },
        { "JUGAR", new[] { "Jugar", "Play", "Jogar" } },
        { "NUEVA PARTIDA", new[] { "Nueva partida", "New game", "Novo jogo" } },
        { "TUTORIAL", new[] { "Tutorial", "Tutorial", "Tutorial" } },
        { "CREDITOS", new[] { "Créditos", "Credits", "Créditos" } },
        { "MENU", new[] { "Menú", "Menu", "Menu" } },
        { "MENU PRINCIPAL", new[] { "Menú principal", "Main menu", "Menu principal" } },
        { "VOLVER", new[] { "Volver", "Back", "Voltar" } },
        { "VOLVER AL MENU", new[] { "Volver al menú", "Back to menu", "Voltar ao menu" } },
    };

    // ===================== Menus =====================
    [MenuItem("Ropavejero/UI/Crear menu de opciones")]
    static void Build()
    {
        if (Object.FindFirstObjectByType<OptionsMenu>(FindObjectsInactive.Include) != null)
        {
            EditorUtility.DisplayDialog("Menu de opciones", "Esta escena ya tiene un menu de opciones. Borralo si quieres crearlo de nuevo.", "OK");
            return;
        }
        var log = new StringBuilder();
        List<Button> optionButtons = FindButtons("OPCIONES", "OPTIONS");
        Button template = optionButtons.Count > 0 ? optionButtons[0] : FirstButton();
        Canvas canvas = template != null ? template.GetComponentInParent<Canvas>().rootCanvas : FindCanvas();
        if (canvas == null) { EditorUtility.DisplayDialog("Menu de opciones", "No encontre ningun Canvas en la escena.", "OK"); return; }
        EnsureEventSystem();

        // ----- Estilo copiado de tu menu -----
        Image frameSource = FindFrame(template);
        TMP_Text titleSource = FindText("PAUSA") ?? (template != null ? template.GetComponentInChildren<TMP_Text>(true) : null);
        var gameFonts = Resources.Load<GameFonts>("GameFonts");
        TMP_FontAsset bodyFont = gameFonts != null && gameFonts.bodyFont != null ? gameFonts.bodyFont : (titleSource != null ? titleSource.font : null);
        Color inkColor = titleSource != null ? titleSource.color : Dark;
        Sprite track = MakeSprite("UI_Track", 96, 32, 16, 3, false);
        Sprite handle = MakeSprite("UI_Handle", 64, 64, 32, 5, true);

        // ----- Raiz y panel -----
        RectTransform root = Ui("OptionsMenu", canvas.transform);
        Stretch(root);
        root.SetAsLastSibling();
        var fader = Object.FindFirstObjectByType<ScreenFader>(FindObjectsInactive.Include);
        if (fader != null && fader.transform.parent == canvas.transform) root.SetSiblingIndex(fader.transform.GetSiblingIndex());
        var menu = root.gameObject.AddComponent<OptionsMenu>();

        RectTransform panel = Ui("Panel", root);
        Stretch(panel);
        Image dim = Fill(Ui("Dim", panel, typeof(Image)), 0f).GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.55f);

        // Ventana con el mismo marco (mismas proporciones, mas alta para que quepan las opciones)
        float H = 900f, W = 820f;
        if (frameSource != null && frameSource.sprite != null)
        {
            Vector2 fs = frameSource.rectTransform.rect.size;
            if (fs.y > 1f) W = H * fs.x / fs.y;
        }
        RectTransform window = Ui("Window", panel);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(W, H);
        Image frame = Fill(Ui("Frame", window, typeof(Image)), 0f).GetComponent<Image>();
        if (frameSource != null)
        {
            frame.sprite = frameSource.sprite;
            frame.type = frameSource.type;
            frame.color = frameSource.color;
            frame.material = frameSource.material;
            log.AppendLine("• Copie el marco de '" + frameSource.name + "'.");
        }
        else
        {
            frame.color = new Color(Cream.r, Cream.g, Cream.b, 0.97f);
            log.AppendLine("• No encontre el marco de tu menu: puse un fondo crema. Arrastra tu marco a OptionsMenu/Panel/Window/Frame.");
        }

        // Titulo
        TMP_Text title = Text("Title", window, "OPCIONES", 64f, inkColor, TextAlignmentOptions.Center, titleSource);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -H * 0.12f), new Vector2(W * 0.7f, 90f));
        Translate(title, "OPCIONES", true);

        // Filas
        float rowW = W * 0.64f;
        RectTransform rows = Ui("Rows", window);
        Anchor(rows, new Vector2(0.5f, 0.5f), new Vector2(0f, -H * 0.02f), new Vector2(rowW, H * 0.6f));
        var vl = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 6f;
        vl.childAlignment = TextAnchor.MiddleCenter;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        float labelW = rowW * 0.36f, ctrlW = rowW - labelW - 12f;
        Slider master = SliderRow(rows, "Master", new[] { "Volumen general", "Master volume", "Volume geral" }, labelW, ctrlW, track, handle, bodyFont, inkColor, out TMP_Text masterVal);
        Slider music = SliderRow(rows, "Music", new[] { "Música", "Music", "Música" }, labelW, ctrlW, track, handle, bodyFont, inkColor, out TMP_Text musicVal);
        Slider sfx = SliderRow(rows, "Sfx", new[] { "Efectos", "Sound effects", "Efeitos" }, labelW, ctrlW, track, handle, bodyFont, inkColor, out TMP_Text sfxVal);
        OptionSelector lang = SelectorRow(rows, "Language", new[] { "Idioma", "Language", "Idioma" }, labelW, ctrlW, template, bodyFont, inkColor);
        OptionSelector mode = SelectorRow(rows, "Screen", new[] { "Pantalla", "Display", "Tela" }, labelW, ctrlW, template, bodyFont, inkColor);
        OptionSelector res = SelectorRow(rows, "Resolution", new[] { "Resolución", "Resolution", "Resolução" }, labelW, ctrlW, template, bodyFont, inkColor);
        OptionSelector qual = SelectorRow(rows, "Quality", new[] { "Gráficos", "Graphics", "Gráficos" }, labelW, ctrlW, template, bodyFont, inkColor);
        OptionSelector vs = SelectorRow(rows, "VSync", new[] { "VSync", "VSync", "VSync" }, labelW, ctrlW, template, bodyFont, inkColor);

        // Boton Volver (copia de tu boton)
        Button back = CopyButton(template, window, "Back", "VOLVER");
        RectTransform brt = (RectTransform)back.transform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, H * 0.1f);
        var backText = back.GetComponentInChildren<TMP_Text>(true);
        if (backText != null) Translate(backText, "VOLVER", true);

        // Conectar componentes
        Ref(menu, "panel", panel.gameObject);
        Ref(menu, "window", window);
        Ref(menu, "masterSlider", master); Ref(menu, "musicSlider", music); Ref(menu, "sfxSlider", sfx);
        Ref(menu, "masterValue", masterVal); Ref(menu, "musicValue", musicVal); Ref(menu, "sfxValue", sfxVal);
        Ref(menu, "language", lang); Ref(menu, "screenMode", mode); Ref(menu, "resolution", res);
        Ref(menu, "quality", qual); Ref(menu, "vsync", vs);
        Ref(menu, "backButton", back);
        panel.gameObject.SetActive(false);

        // Conectar los botones "OPCIONES"
        foreach (var b in optionButtons)
        {
            GameObject hide = HideTargetFor(b);
            if (!AlreadyWired(b, menu))
            {
                Undo.RecordObject(b, "Conectar Opciones");
                UnityEventTools.AddObjectPersistentListener<GameObject>(b.onClick, menu.OpenFrom, hide);
                EditorUtility.SetDirty(b);
            }
            log.AppendLine("• Conecte el boton '" + b.name + "': al abrir opciones esconde '" + (hide != null ? hide.name : "nada") + "'.");
        }
        if (optionButtons.Count == 0) log.AppendLine("• No encontre ningun boton que diga OPCIONES: conectalo a mano (OnClick -> OptionsMenu.OpenFrom).");

        int translated = TranslateKnownTexts();
        log.AppendLine("• Traduje " + translated + " textos de los menus (cambian con el idioma).");

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("Menu de opciones creado:\n" + log);
    }

    [MenuItem("Ropavejero/UI/Traducir textos de los menus")]
    static void TranslateOnly()
    {
        int n = TranslateKnownTexts();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("Traduje " + n + " textos de los menus.");
    }

    // ===================== Filas =====================
    static Slider SliderRow(Transform parent, string name, string[] label, float labelW, float ctrlW, Sprite track, Sprite handle,
                            TMP_FontAsset font, Color ink, out TMP_Text value)
    {
        RectTransform row = Row(parent, name);
        Label(row, label, labelW, font, ink);

        RectTransform sRT = Ui("Slider", row, typeof(Slider));
        LE(sRT.gameObject, ctrlW - 84f, 34f);
        Image bg = Fill(Ui("Background", sRT, typeof(Image)), 4f).GetComponent<Image>();
        bg.sprite = track; bg.type = Image.Type.Sliced; bg.color = new Color(Dark.r, Dark.g, Dark.b, 0.85f);
        RectTransform fillArea = Fill(Ui("Fill Area", sRT), 4f);
        fillArea.offsetMax = new Vector2(-14f, -4f);
        RectTransform fill = Ui("Fill", fillArea, typeof(Image));
        fill.sizeDelta = new Vector2(10f, 0f);
        Image fillImg = fill.GetComponent<Image>();
        fillImg.sprite = track; fillImg.type = Image.Type.Sliced; fillImg.color = FillBlue;
        RectTransform handleArea = Fill(Ui("Handle Slide Area", sRT), 0f);
        handleArea.offsetMin = new Vector2(14f, 0f); handleArea.offsetMax = new Vector2(-14f, 0f);
        RectTransform h = Ui("Handle", handleArea, typeof(Image));
        h.sizeDelta = new Vector2(36f, 0f);
        Image hImg = h.GetComponent<Image>();
        hImg.sprite = handle; hImg.preserveAspect = true; hImg.color = Cream;

        var slider = sRT.GetComponent<Slider>();
        slider.fillRect = fill; slider.handleRect = h; slider.targetGraphic = hImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f; slider.maxValue = 1f; slider.value = 1f;
        var colors = slider.colors;
        colors.highlightedColor = new Color(1f, 0.93f, 0.75f);
        colors.selectedColor = new Color(1f, 0.85f, 0.4f);
        slider.colors = colors;

        value = Text("Value", row, "100%", 26f, ink, TextAlignmentOptions.Right, null);
        if (font != null) value.font = font;
        LE(value.gameObject, 72f, 40f);
        return slider;
    }

    static OptionSelector SelectorRow(Transform parent, string name, string[] label, float labelW, float ctrlW, Button template,
                                      TMP_FontAsset font, Color ink)
    {
        RectTransform row = Row(parent, name);
        Label(row, label, labelW, font, ink);

        RectTransform sel = Ui("Selector", row);
        LE(sel.gameObject, ctrlW, 44f);
        var h = sel.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 6f; h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = false;

        Button left = CopyButton(template, sel, "Left", "<");
        LE(left.gameObject, 46f, 42f);
        SmallText(left);
        TMP_Text val = Text("Value", sel, "-", 26f, ink, TextAlignmentOptions.Center, null);
        if (font != null) val.font = font;
        val.textWrappingMode = TextWrappingModes.NoWrap;
        var le = val.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f; le.preferredHeight = 42f;
        Button right = CopyButton(template, sel, "Right", ">");
        LE(right.gameObject, 46f, 42f);
        SmallText(right);

        var os = sel.gameObject.AddComponent<OptionSelector>();
        Ref(os, "valueText", val);
        Ref(os, "leftButton", left);
        Ref(os, "rightButton", right);
        return os;
    }

    static void SmallText(Button b)
    {
        var t = b.GetComponentInChildren<TMP_Text>(true);
        if (t == null) return;
        t.enableAutoSizing = false;
        t.fontSize = 30f;
        var rt = t.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        t.alignment = TextAlignmentOptions.Center;
    }

    static RectTransform Row(Transform parent, string name)
    {
        RectTransform row = Ui("Row_" + name, parent);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f; h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = false;
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 52f;
        return row;
    }

    static void Label(RectTransform row, string[] label, float width, TMP_FontAsset font, Color ink)
    {
        TMP_Text t = Text("Label", row, label[0], 28f, ink, TextAlignmentOptions.Left, null);
        if (font != null) t.font = font;
        LE(t.gameObject, width, 44f);
        var lt = t.gameObject.AddComponent<LocText>();
        var so = new SerializedObject(lt);
        so.FindProperty("es").stringValue = label[0];
        so.FindProperty("en").stringValue = label[1];
        so.FindProperty("pt").stringValue = label[2];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ===================== Estilo copiado =====================
    static Button CopyButton(Button template, Transform parent, string name, string text)
    {
        GameObject go;
        if (template != null)
        {
            go = Object.Instantiate(template.gameObject, parent, false);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Crear " + name);
            foreach (var lt in go.GetComponentsInChildren<LocText>(true)) Object.DestroyImmediate(lt);
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();             // sin las acciones del boton original
        }
        else
        {
            go = Ui(name, parent, typeof(Image), typeof(Button)).gameObject;
            ((RectTransform)go.transform).sizeDelta = new Vector2(260f, 64f);
            go.GetComponent<Image>().color = FillBlue;
            Text("Text", go.transform, text, 30f, Color.white, TextAlignmentOptions.Center, null);
        }
        var t = go.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = text;
        return go.GetComponent<Button>();
    }

    static Image FindFrame(Button from)
    {
        if (from == null) return null;
        Transform t = from.transform.parent;
        while (t != null)
        {
            var img = t.GetComponent<Image>();
            if (img != null && img.sprite != null && Mathf.Min(img.rectTransform.rect.width, img.rectTransform.rect.height) > 300f) return img;
            foreach (Transform sib in t)                               // el marco puede ser un hermano (por ejemplo "Frame")
            {
                var si = sib.GetComponent<Image>();
                if (si != null && si.sprite != null && !from.transform.IsChildOf(sib)
                    && Mathf.Min(si.rectTransform.rect.width, si.rectTransform.rect.height) > 300f) return si;
            }
            t = t.parent;
        }
        return null;
    }

    static GameObject HideTargetFor(Button b)
    {
        var ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
        if (ui != null)
        {
            var w = new SerializedObject(ui).FindProperty("pauseWindow").objectReferenceValue as RectTransform;
            if (w != null && b.transform.IsChildOf(w)) return w.gameObject;
        }
        Image frame = FindFrame(b);
        if (frame != null)
        {
            if (b.transform.IsChildOf(frame.transform)) return frame.gameObject;          // los botones van dentro del marco
            Transform p = frame.transform.parent;                                          // marco y botones son hermanos
            return p != null && p.GetComponent<Canvas>() == null ? p.gameObject : frame.gameObject;
        }
        return b.transform.parent != null ? b.transform.parent.gameObject : null;
    }

    static bool AlreadyWired(Button b, OptionsMenu menu)
    {
        for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            if (b.onClick.GetPersistentTarget(i) == menu && b.onClick.GetPersistentMethodName(i) == "OpenFrom") return true;
        return false;
    }

    // ===================== Traduccion de textos conocidos =====================
    static int TranslateKnownTexts()
    {
        int n = 0;
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.GetComponent<LocText>() != null || string.IsNullOrEmpty(t.text)) continue;
            string key = Normalize(t.text);
            if (!Known.ContainsKey(key)) continue;
            Translate(t, key, t.text.Trim() == t.text.Trim().ToUpper());
            n++;
        }
        return n;
    }

    static void Translate(TMP_Text t, string key, bool upper)
    {
        if (!Known.TryGetValue(Normalize(key), out var v)) return;
        var lt = t.GetComponent<LocText>();
        if (lt == null) lt = Undo.AddComponent<LocText>(t.gameObject);
        var so = new SerializedObject(lt);
        so.FindProperty("es").stringValue = v[0];
        so.FindProperty("en").stringValue = v[1];
        so.FindProperty("pt").stringValue = v[2];
        so.FindProperty("upperCase").boolValue = upper;
        so.ApplyModifiedProperties();
    }

    static string Normalize(string s)
    {
        s = s.Trim().ToUpperInvariant();
        return s.Replace("Á", "A").Replace("É", "E").Replace("Í", "I").Replace("Ó", "O").Replace("Ú", "U").Replace("¡", "").Replace("!", "");
    }

    // ===================== Busquedas =====================
    static List<Button> FindButtons(params string[] texts)
    {
        var list = new List<Button>();
        foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b.GetComponentInParent<OptionsMenu>(true) != null) continue;
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t == null) continue;
            string k = Normalize(t.text);
            foreach (var x in texts) if (k == x) { list.Add(b); break; }
        }
        return list;
    }

    static Button FirstButton() => Object.FindFirstObjectByType<Button>(FindObjectsInactive.Include);

    static TMP_Text FindText(string text)
    {
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (Normalize(t.text) == text) return t;
        return null;
    }

    static Canvas FindCanvas()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) return c;
        return null;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Undo.RegisterCreatedObjectUndo(go, "Crear EventSystem");
    }

    // ===================== Sprites generados (pista y perilla de los sliders) =====================
    // Relleno blanco (se tine con el color de la Image) y borde oscuro fijo
    static Sprite MakeSprite(string name, int w, int h, int radius, int border, bool circle)
    {
        string path = GenFolder + "/" + name + ".png";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder("Assets/Game")) AssetDatabase.CreateFolder("Assets", "Game");
        if (!AssetDatabase.IsValidFolder("Assets/Game/UI")) AssetDatabase.CreateFolder("Assets/Game", "UI");
        if (!AssetDatabase.IsValidFolder(GenFolder)) AssetDatabase.CreateFolder("Assets/Game/UI", "Generated");

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d;
                if (circle) d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(w / 2f, h / 2f)) - radius;
                else
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, w - radius), cy = Mathf.Clamp(y + 0.5f, radius, h - radius);
                    d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - radius;
                }
                float a = Mathf.Clamp01(0.5f - d);                       // borde suave
                Color c = d > -border ? Dark : Color.white;
                tex.SetPixel(x, y, new Color(c.r, c.g, c.b, a));
            }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        if (!circle) imp.spriteBorder = new Vector4(radius, radius, radius, radius);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ===================== Utilidades =====================
    static RectTransform Ui(string name, Transform parent, params System.Type[] comps)
    {
        var types = new List<System.Type> { typeof(RectTransform) };
        types.AddRange(comps);
        var go = new GameObject(name, types.ToArray());
        Undo.RegisterCreatedObjectUndo(go, "Crear " + name);
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static RectTransform Fill(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void LE(GameObject go, float w, float h)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
        le.preferredHeight = le.minHeight = h;
    }

    static TMP_Text Text(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, TMP_Text styleFrom)
    {
        RectTransform rt = Ui(name, parent, typeof(TextMeshProUGUI));
        var t = rt.GetComponent<TextMeshProUGUI>();
        if (styleFrom != null)
        {
            t.font = styleFrom.font;
            t.fontSharedMaterial = styleFrom.fontSharedMaterial;
            t.fontStyle = styleFrom.fontStyle;
            size = Mathf.Max(size, styleFrom.fontSize);
        }
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    static void Ref(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning("OptionsMenuBuilder: no encontre el campo '" + field + "' en " + target.GetType().Name); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
