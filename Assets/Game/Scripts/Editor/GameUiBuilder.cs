#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// SOLO EDITOR. Arma la UI de objetos ya conectada (no tienes que arrastrar referencias):
///  - Ropavejero > UI > Crear TODO (escena Game): HUD (arma, muertes, monedas, fila de objetos), minimapa,
///    ventana de descripcion (ItemTooltip) y animacion de objeto (ItemReveal).
///  - Ropavejero > UI > Solo animacion de objeto (escena Tutorial): solo el ItemReveal (para el arma).
///  - Ropavejero > UI > Revisar escena: te dice en la Console que falta o que esta mal.
/// Si algo ya existe, no lo duplica. Todo se puede deshacer con Ctrl+Z.
public static class GameUiBuilder
{
    static readonly Color Dark = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    static readonly Color Cream = new Color32(0xF3, 0xE6, 0xD6, 0xFF);
    static readonly Color Yellow = new Color32(0xFF, 0xD5, 0x4A, 0xFF);

    // ===================== Menus =====================
    [MenuItem("Ropavejero/UI/Crear TODO (HUD, objetos y minimapa)")]
    static void BuildAll()
    {
        Canvas canvas = FindOrCreateCanvas();
        EnsureEventSystem();
        var log = new StringBuilder();
        BuildHud(canvas, log);
        BuildTooltip(canvas, log);
        BuildReveal(canvas, log);
        Finish(canvas, log);
    }

    [MenuItem("Ropavejero/UI/Solo animacion de objeto (Tutorial)")]
    static void BuildRevealOnly()
    {
        Canvas canvas = FindOrCreateCanvas();
        EnsureEventSystem();
        var log = new StringBuilder();
        BuildReveal(canvas, log);
        Finish(canvas, log);
    }

    [MenuItem("Ropavejero/UI/Revisar escena")]
    static void Check()
    {
        var sb = new StringBuilder("REVISION DE LA ESCENA\n");
        int problems = 0;
        void Bad(string msg) { sb.AppendLine("✖ " + msg); problems++; }
        void Ok(string msg) => sb.AppendLine("✔ " + msg);

        var inv = Find<PlayerInventory>();
        if (inv == null) Bad("Falta PlayerInventory en el Player (las monedas y objetos no se guardan).");
        else Ok("PlayerInventory en " + inv.name);

        var lm = Find<LootManager>();
        if (lm == null) Bad("Falta el objeto LootManager (sin el no caen monedas ni funcionan cofres ni tienda).");
        else
        {
            var so = new SerializedObject(lm);
            if (so.FindProperty("database").objectReferenceValue == null) Bad("LootManager: falta asignar el ItemDatabase.");
            else Ok("LootManager con ItemDatabase");
            if (so.FindProperty("coinSprites").arraySize == 0) Bad("LootManager: Coin Sprites esta vacio (las monedas no se ven).");
        }

        CheckActive<InventoryUI>("InventoryUI (contador de monedas y fila de objetos)", Bad, Ok);
        CheckActive<ItemTooltip>("ItemTooltip (ventana de descripcion)", Bad, Ok);
        CheckActive<ItemReveal>("ItemReveal (animacion de objeto)", Bad, Ok);
        CheckActive<Minimap>("Minimap", Bad, Ok);

        var invUi = Find<InventoryUI>();
        if (invUi != null)
        {
            var so = new SerializedObject(invUi);
            if (so.FindProperty("coinsText").objectReferenceValue == null) Bad("InventoryUI: falta Coins Text.");
            if (so.FindProperty("slotTemplate").objectReferenceValue == null) Bad("InventoryUI: falta Slot Template.");
        }
        var reveal = Find<ItemReveal>();
        if (reveal != null && new SerializedObject(reveal).FindProperty("root").objectReferenceValue == null)
            Bad("ItemReveal: falta Root (su CanvasGroup).");

        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            Bad("Falta EventSystem (el mouse sobre los objetos del HUD no hace nada).");

        foreach (var c in Object.FindObjectsByType<Collectible>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.GetComponent<ItemPickup>() != null) Bad("'" + c.name + "' tiene Collectible E ItemPickup: quita el ItemPickup.");
            if (c.Relic == null) Bad("'" + c.name + "' (Collectible) no tiene Relic: no dara mejoras ni saldra en la fila.");
        }
        foreach (var w in Object.FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (new SerializedObject(w).FindProperty("weaponItem").objectReferenceValue == null)
                Bad("'" + w.name + "' (WeaponPickup) sin Weapon Item: usa la animacion vieja.");

        sb.AppendLine(problems == 0 ? "\nTodo en orden." : "\n" + problems + " cosa(s) por arreglar.");
        if (problems == 0) Debug.Log(sb.ToString()); else Debug.LogWarning(sb.ToString());
    }

    static void CheckActive<T>(string label, System.Action<string> bad, System.Action<string> ok) where T : Component
    {
        var c = Find<T>();
        if (c == null) bad("Falta " + label + ". Usa Ropavejero > UI > Crear TODO.");
        else if (!c.gameObject.activeInHierarchy) bad(label + " esta DESACTIVADO en la jerarquia: dejalo activo (se esconde solo).");
        else ok(label);
    }

    static T Find<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

    // ===================== HUD =====================
    static void BuildHud(Canvas canvas, StringBuilder log)
    {
        if (Find<InventoryUI>() != null) { log.AppendLine("• HUD: ya existe un InventoryUI, no se creo otro."); return; }

        RectTransform hud = Ui("HUD", canvas.transform);
        Stretch(hud);
        hud.SetAsFirstSibling();                      // detras de pausa, game over, etc.
        var invUi = hud.gameObject.AddComponent<InventoryUI>();

        // ----- Arriba izquierda: arma, contadores y fila de objetos -----
        RectTransform tl = Ui("TopLeft", hud);
        Corner(tl, new Vector2(0f, 1f), new Vector2(28f, -24f));
        var v = tl.gameObject.AddComponent<VerticalLayoutGroup>();
        LayoutSettings(v, 10, TextAnchor.UpperLeft);
        var fit = tl.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Arma
        var oldWeapon = Find<WeaponHudIcon>();
        if (oldWeapon != null)
        {
            Undo.SetTransformParent(oldWeapon.transform, tl, "Mover icono del arma");
            oldWeapon.transform.SetAsFirstSibling();
            Size(oldWeapon.gameObject, 72, 72);
            log.AppendLine("• Movi tu icono del arma (" + oldWeapon.name + ") dentro de HUD/TopLeft.");
        }
        else
        {
            RectTransform w = Ui("Weapon", tl, typeof(Image));
            Size(w.gameObject, 72, 72);
            w.GetComponent<Image>().preserveAspect = true;
            w.gameObject.AddComponent<WeaponHudIcon>();
            log.AppendLine("• HUD/TopLeft/Weapon: arrastra el dibujo del arma a su Image.");
        }

        RectTransform counters = Ui("Counters", tl);
        LayoutSettings(counters.gameObject.AddComponent<VerticalLayoutGroup>(), 4, TextAnchor.UpperLeft);

        TMP_Text deathsText = CounterRow("Deaths", counters, out _);
        TMP_Text coinsText = CounterRow("Coins", counters, out RectTransform coinIcon);
        TMP_Text shieldsText = CounterRow("Shields", counters, out _);
        shieldsText.text = "0/0";

        // "+N" flotante (fuera del layout)
        TMP_Text floatT = Text("FloatText", coinsText.transform.parent, "+1", 30, Yellow, TextAlignmentOptions.Left);
        floatT.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform frt = floatT.rectTransform;
        frt.anchorMin = frt.anchorMax = new Vector2(0f, 0.5f);
        frt.pivot = new Vector2(0f, 0.5f);
        frt.anchoredPosition = new Vector2(48f, 28f);
        frt.sizeDelta = new Vector2(160f, 40f);
        floatT.gameObject.SetActive(false);

        // Columna de objetos: hacia abajo, 8 por columna; si hay mas, empieza otra columna a la derecha
        RectTransform items = Ui("Items", tl);
        var grid = items.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(64f, 64f);
        grid.spacing = new Vector2(6f, 6f);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Vertical;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
        grid.constraintCount = 8;

        // Casilla = solo el icono (el dibujo ya trae su borde de color)
        RectTransform slot = Ui("SlotTemplate", items);
        Image icon = Fill(Ui("Icon", slot, typeof(Image)), 0f).GetComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = true;
        var invSlot = slot.gameObject.AddComponent<InventorySlot>();
        Ref(invSlot, "icon", icon);
        slot.gameObject.SetActive(false);

        Ref(invUi, "coinsText", coinsText);
        Ref(invUi, "coinIcon", coinIcon);
        Ref(invUi, "floatingTemplate", floatT);
        Ref(invUi, "slotsContainer", items);
        Ref(invUi, "slotTemplate", invSlot);
        Ref(invUi, "shieldsText", shieldsText);
        Ref(invUi, "shieldsRoot", shieldsText.transform.parent.gameObject);

        // Muertes -> UIManager
        var ui = Find<UIManager>();
        if (ui != null)
        {
            var so = new SerializedObject(ui);
            var old = so.FindProperty("deathsText").objectReferenceValue;
            if (old != null) log.AppendLine("• Tu texto viejo de muertes ('" + old.name + "') ya no se usa: puedes borrarlo.");
            so.FindProperty("deathsText").objectReferenceValue = deathsText;
            so.FindProperty("deathsFormat").stringValue = "{0}";
            if (so.FindProperty("timerText").objectReferenceValue == null)
            {
                TMP_Text timer = Text("Timer", hud, "60", 48, Color.white, TextAlignmentOptions.Center);
                Corner(timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f));
                timer.rectTransform.sizeDelta = new Vector2(300f, 64f);
                so.FindProperty("timerText").objectReferenceValue = timer;
            }
            so.ApplyModifiedProperties();
        }
        else log.AppendLine("• No encontre UIManager: el contador de muertes no se conecto.");

        // ----- Arriba derecha: minimapa -----
        if (Find<Minimap>() == null)
        {
            RectTransform mm = Ui("Minimap", hud, typeof(Image));
            Corner(mm, new Vector2(1f, 1f), new Vector2(-24f, -24f));
            mm.sizeDelta = new Vector2(230f, 140f);
            var bg = mm.GetComponent<Image>();
            bg.color = new Color(Dark.r, Dark.g, Dark.b, 0.55f);
            bg.raycastTarget = false;
            RectTransform viewport = Fill(Ui("Viewport", mm), 6f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Minimap>();
            log.AppendLine("• HUD/Minimap/Viewport: asigna Room Sprite, Shop Icon y Boss Icon en el componente Minimap.");
        }

        log.AppendLine("• HUD creado. Asigna los iconos: Counters/Deaths/Icon (calavera), Counters/Coins/Icon (moneda), Counters/Shields/Icon (escudo).");
    }

    static TMP_Text CounterRow(string name, Transform parent, out RectTransform iconRt)
    {
        RectTransform row = Ui(name, parent);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        LayoutSettings(h, 8, TextAnchor.MiddleLeft);
        iconRt = Ui("Icon", row, typeof(Image));
        Size(iconRt.gameObject, 36, 36);
        var img = iconRt.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        TMP_Text t = Text("Text", row, "0", 36, Color.white, TextAlignmentOptions.Left);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // ===================== Ventana de descripcion =====================
    static void BuildTooltip(Canvas canvas, StringBuilder log)
    {
        if (Find<ItemTooltip>() != null) { log.AppendLine("• ItemTooltip: ya existe, no se creo otro."); return; }

        RectTransform root = Ui("ItemTooltip", canvas.transform, typeof(CanvasGroup));
        Stretch(root);
        PlaceBeforeFader(root);
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        RectTransform panel = Ui("Panel", root, typeof(Image));
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0f, 0.5f);
        panel.sizeDelta = new Vector2(360f, 200f);
        var bg = panel.GetComponent<Image>();
        bg.color = new Color(Dark.r, Dark.g, Dark.b, 0.94f);
        bg.raycastTarget = false;
        var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(16, 16, 16, 14);
        v.spacing = 6;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform bar = Ui("RarityBar", panel, typeof(Image));
        bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(0f, 6f);
        bar.GetComponent<Image>().raycastTarget = false;

        TMP_Text nameT = Text("Name", panel, "Nombre", 28, Color.white, TextAlignmentOptions.Left);
        nameT.fontStyle = FontStyles.Bold;
        TMP_Text rarityT = Text("Rarity", panel, "RARO", 16, Color.white, TextAlignmentOptions.Left);
        TMP_Text descT = Text("Description", panel, "Descripcion", 19, Cream, TextAlignmentOptions.Left);

        RectTransform stats = Ui("Stats", panel);
        LayoutSettings(stats.gameObject.AddComponent<VerticalLayoutGroup>(), 3, TextAnchor.UpperLeft);
        GameObject statRow = StatRow(stats, 24, 19, TextAnchor.MiddleLeft);

        RectTransform price = Ui("PriceRow", panel);
        LayoutSettings(price.gameObject.AddComponent<HorizontalLayoutGroup>(), 6, TextAnchor.MiddleLeft);
        RectTransform coin = Ui("Coin", price, typeof(Image));
        Size(coin.gameObject, 24, 24);
        coin.GetComponent<Image>().raycastTarget = false;
        TMP_Text priceT = Text("Price", price, "0", 22, Yellow, TextAlignmentOptions.Left);

        var tip = root.gameObject.AddComponent<ItemTooltip>();
        Ref(tip, "group", group);
        Ref(tip, "panel", panel);
        Ref(tip, "nameText", nameT);
        Ref(tip, "rarityText", rarityT);
        Ref(tip, "descriptionText", descT);
        Ref(tip, "statsContainer", stats);
        Ref(tip, "statRowTemplate", statRow);
        Ref(tip, "priceRow", price.gameObject);
        Ref(tip, "priceText", priceT);
        Ref(tip, "rarityBorder", bar.GetComponent<Image>());
        log.AppendLine("• ItemTooltip creado. Asigna el dibujo de moneda en ItemTooltip/Panel/PriceRow/Coin.");
    }

    static GameObject StatRow(Transform parent, float iconSize, float fontSize, TextAnchor align)
    {
        RectTransform row = Ui("StatRow", parent);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        LayoutSettings(h, 8, align);
        RectTransform ic = Ui("Icon", row, typeof(Image));
        Size(ic.gameObject, iconSize, iconSize);
        var img = ic.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        Text("Text", row, "+1 Ataque", fontSize, Color.white, TextAlignmentOptions.Left).textWrappingMode = TextWrappingModes.NoWrap;
        row.gameObject.SetActive(false);
        return row.gameObject;
    }

    // ===================== Animacion de objeto =====================
    static void BuildReveal(Canvas canvas, StringBuilder log)
    {
        if (Find<ItemReveal>() != null) { log.AppendLine("• ItemReveal: ya existe, no se creo otro."); return; }

        RectTransform root = Ui("ItemReveal", canvas.transform, typeof(CanvasGroup));
        Stretch(root);
        PlaceBeforeFader(root);
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Image dim = Fill(Ui("Dim", root, typeof(Image)), 0f).GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.85f);
        Image glow = Centered(Ui("Glow", root, typeof(Image)), 540f).GetComponent<Image>();
        Image rays = Centered(Ui("Rays", root, typeof(Image)), 900f).GetComponent<Image>();
        Image icon = Centered(Ui("Icon", root, typeof(Image)), 260f).GetComponent<Image>();
        Image sil = Centered(Ui("Silhouette", root, typeof(Image)), 260f).GetComponent<Image>();
        foreach (var im in new[] { glow, rays, icon, sil }) { im.raycastTarget = false; im.preserveAspect = true; }
        RectTransform particles = Fill(Ui("Particles", root), 0f);

        TMP_Text title = Text("Title", root, "NOMBRE", 96, Color.white, TextAlignmentOptions.Center);
        Corner(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f));
        title.rectTransform.sizeDelta = new Vector2(1600f, 140f);
        title.textWrappingMode = TextWrappingModes.NoWrap;

        TMP_Text desc = Text("Description", root, "Descripcion", 30, Cream, TextAlignmentOptions.Center);
        desc.rectTransform.anchoredPosition = new Vector2(0f, -210f);
        desc.rectTransform.sizeDelta = new Vector2(1000f, 90f);

        RectTransform stats = Ui("Stats", root);
        stats.anchoredPosition = new Vector2(0f, -300f);
        stats.pivot = new Vector2(0.5f, 1f);
        stats.sizeDelta = new Vector2(700f, 200f);
        var v = stats.gameObject.AddComponent<VerticalLayoutGroup>();
        LayoutSettings(v, 6, TextAnchor.UpperCenter);
        v.childForceExpandWidth = true;
        GameObject statRow = StatRow(stats, 32, 28, TextAnchor.MiddleCenter);

        TMP_Text hint = Text("ContinueHint", root, "Clic para continuar", 26, Cream, TextAlignmentOptions.Center);
        Corner(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f));
        hint.rectTransform.sizeDelta = new Vector2(800f, 50f);

        var rv = root.gameObject.AddComponent<ItemReveal>();
        Ref(rv, "root", group);
        Ref(rv, "dim", dim);
        Ref(rv, "rays", rays);
        Ref(rv, "glow", glow);
        Ref(rv, "icon", icon);
        Ref(rv, "silhouette", sil);
        Ref(rv, "title", title);
        Ref(rv, "description", desc);
        Ref(rv, "statsContainer", stats);
        Ref(rv, "statRowTemplate", statRow);
        Ref(rv, "continueHint", hint);
        Ref(rv, "particleLayer", particles);
        log.AppendLine("• ItemReveal creado (no necesita sprites: los rayos, el brillo y las particulas se generan solos).");
    }

    // ===================== Utilidades =====================
    static Canvas FindOrCreateCanvas()
    {
        if (Selection.activeGameObject != null)
        {
            var sel = Selection.activeGameObject.GetComponentInParent<Canvas>();
            if (sel != null) return sel.rootCanvas;
        }
        var ui = Find<UIManager>();
        if (ui != null && ui.GetComponentInParent<Canvas>() != null) return ui.GetComponentInParent<Canvas>().rootCanvas;
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) return c;

        var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(go, "Crear Canvas");
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Undo.RegisterCreatedObjectUndo(go, "Crear EventSystem");
    }

    static void PlaceBeforeFader(RectTransform rt)
    {
        var fader = Find<ScreenFader>();
        if (fader != null && fader.transform.parent == rt.parent) rt.SetSiblingIndex(fader.transform.GetSiblingIndex());
        else rt.SetAsLastSibling();
    }

    static void Finish(Canvas canvas, StringBuilder log)
    {
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = canvas.gameObject;
        Debug.Log("UI de Ropavejero:\n" + log);
    }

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
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static RectTransform Fill(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    static RectTransform Centered(RectTransform rt, float size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(size, size);
        return rt;
    }

    static void Corner(RectTransform rt, Vector2 anchor, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
    }

    static void Size(GameObject go, float w, float h)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
        le.preferredHeight = le.minHeight = h;
        ((RectTransform)go.transform).sizeDelta = new Vector2(w, h);
    }

    static void LayoutSettings(HorizontalOrVerticalLayoutGroup g, float spacing, TextAnchor align)
    {
        g.spacing = spacing;
        g.childAlignment = align;
        g.childControlWidth = g.childControlHeight = true;
        g.childForceExpandWidth = g.childForceExpandHeight = false;
    }

    static TMP_Text Text(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        RectTransform rt = Ui(name, parent, typeof(TextMeshProUGUI));
        var t = rt.GetComponent<TextMeshProUGUI>();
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
        if (p == null) { Debug.LogWarning("GameUiBuilder: no encontre el campo '" + field + "' en " + target.GetType().Name); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
