using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Ventanita de descripcion de un objeto: nombre (color de rareza), rareza, descripcion, mejoras con icono y precio.
/// Se usa al acercarse a un objeto (tienda o suelo) y al pasar el mouse por un objeto del inventario.
/// Pequena y al lado del objeto, para no tapar la pantalla. UNA en el Canvas del juego.
public class ItemTooltip : MonoBehaviour
{
    static ItemTooltip instance;
    static bool searched;
    public static ItemTooltip Instance
    {
        get
        {
            // Si lo dejaste desactivado en la jerarquia, se activa solo (una vez)
            if (instance == null && !searched)
            {
                searched = true;
                var found = FindFirstObjectByType<ItemTooltip>(FindObjectsInactive.Include);
                if (found != null) found.gameObject.SetActive(true);
            }
            return instance;
        }
        private set { instance = value; }
    }

    [SerializeField] CanvasGroup group;
    [Tooltip("El panel (su Pivot se cambia solo a izquierda/derecha segun el lado donde aparece).")]
    [SerializeField] RectTransform panel;
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text rarityText;
    [SerializeField] TMP_Text descriptionText;
    [Tooltip("Contenedor de las filas de mejoras (con Vertical Layout Group).")]
    [SerializeField] Transform statsContainer;
    [Tooltip("Fila de ejemplo (DESACTIVADA): un Image (icono) y un TMP (texto) como hijos.")]
    [SerializeField] GameObject statRowTemplate;
    [Tooltip("Fila del precio (Image de moneda + TMP). Se oculta si es gratis.")]
    [SerializeField] GameObject priceRow;
    [SerializeField] TMP_Text priceText;
    [Tooltip("Opcional: Image del borde del panel, se pinta del color de la rareza.")]
    [SerializeField] Image rarityBorder;

    [Header("Posicion")]
    [Tooltip("Separacion con el objeto (pixeles).")]
    [SerializeField] float gap = 30f;
    [Tooltip("Para objetos del mundo: cuanto a la derecha del objeto (unidades).")]
    [SerializeField] float worldOffsetX = 0.9f;
    [SerializeField] Color priceColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] Color priceDeniedColor = new Color(0.95f, 0.25f, 0.3f);

    readonly List<GameObject> rows = new List<GameObject>();
    object owner;
    Transform worldAnchor;
    RectTransform uiAnchor;
    Canvas canvas;
    Coroutine pop, flash;

    void Awake()
    {
        Instance = this;
        if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false; }
        if (statRowTemplate != null) statRowTemplate.SetActive(false);
        canvas = GetComponentInParent<Canvas>();
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; searched = false; }
    }

    public void ShowWorld(ItemData item, int price, Transform anchor)
    {
        owner = anchor;
        worldAnchor = anchor;
        uiAnchor = null;
        Fill(item, price);
        Reposition();
        Pop();
    }

    public void ShowUI(ItemData item, RectTransform anchor)
    {
        owner = anchor;
        uiAnchor = anchor;
        worldAnchor = null;
        Fill(item, 0);
        Reposition();
        Pop();
    }

    /// Lo oculta solo si lo estaba mostrando ese mismo objeto.
    public void Hide(object who)
    {
        if (who != null && who != owner) return;
        owner = null;
        worldAnchor = null;
        uiAnchor = null;
        if (pop != null) StopCoroutine(pop);
        if (group != null) group.alpha = 0f;
    }

    /// El precio se pone rojo y tiembla (no alcanzan las monedas).
    public void FlashPrice()
    {
        if (priceText == null) return;
        if (flash != null) StopCoroutine(flash);
        flash = StartCoroutine(FlashRoutine());
    }

    void Fill(ItemData item, int price)
    {
        if (item == null) return;
        Color c = RarityInfo.ColorOf(item.rarity);
        if (nameText != null) { nameText.text = item.displayName.Get(); nameText.color = c; }
        if (rarityText != null) { rarityText.text = RarityInfo.NameOf(item.rarity).ToUpper(); rarityText.color = c; }
        if (descriptionText != null) descriptionText.text = item.description.Get();
        if (rarityBorder != null) rarityBorder.color = c;

        foreach (var r in rows) if (r != null) Destroy(r);
        rows.Clear();
        if (statRowTemplate != null && statsContainer != null && item.mods != null)
        {
            var db = LootManager.Instance != null ? LootManager.Instance.Database : null;
            foreach (var m in item.mods)
            {
                var row = Instantiate(statRowTemplate, statsContainer);
                row.SetActive(true);
                var img = row.GetComponentInChildren<Image>(true);
                var txt = row.GetComponentInChildren<TMP_Text>(true);
                Sprite ic = db != null ? db.IconOf(m.stat) : null;
                if (img != null) { img.sprite = ic; img.enabled = ic != null; img.preserveAspect = true; }
                if (txt != null) txt.text = RarityInfo.Describe(m);
                rows.Add(row);
            }
        }

        if (priceRow != null) priceRow.SetActive(price > 0);
        if (priceText != null)
        {
            priceText.text = price.ToString();
            bool canPay = PlayerInventory.Instance == null || PlayerInventory.Instance.Coins >= price;
            priceText.color = canPay ? priceColor : priceDeniedColor;
        }
        if (panel != null) LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
    }

    void LateUpdate()
    {
        if (owner == null) return;
        if (worldAnchor == null && uiAnchor == null) { Hide(null); return; }
        Reposition();
    }

    // Al lado del objeto; si no cabe a la derecha, a la izquierda
    void Reposition()
    {
        if (panel == null || canvas == null) return;
        Canvas root = canvas.rootCanvas;
        Camera uiCam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        float scale = root.scaleFactor;
        float width = panel.rect.width * scale;

        Vector2 right, left;
        if (worldAnchor != null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            right = cam.WorldToScreenPoint(worldAnchor.position + Vector3.right * worldOffsetX);
            left = cam.WorldToScreenPoint(worldAnchor.position - Vector3.right * worldOffsetX);
        }
        else
        {
            Vector3[] corners = new Vector3[4];
            uiAnchor.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(uiCam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(uiCam, corners[2]);
            float midY = (a.y + b.y) * 0.5f;
            right = new Vector2(b.x, midY);
            left = new Vector2(a.x, midY);
        }

        bool onRight = right.x + gap * scale + width < Screen.width - 10f;
        Vector2 screen = onRight ? right + Vector2.right * gap * scale : left - Vector2.right * gap * scale;
        panel.pivot = new Vector2(onRight ? 0f : 1f, 0.5f);

        float halfH = panel.rect.height * scale * 0.5f;
        screen.y = Mathf.Clamp(screen.y, halfH + 10f, Screen.height - halfH - 10f);

        RectTransform parent = panel.parent as RectTransform;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out Vector2 local))
            panel.localPosition = new Vector3(local.x, local.y, panel.localPosition.z);
    }

    void Pop()
    {
        if (pop != null) StopCoroutine(pop);
        pop = StartCoroutine(PopRoutine());
    }

    IEnumerator PopRoutine()
    {
        float t = 0f;
        while (t < 0.22f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.22f);
            if (group != null) group.alpha = Mathf.Clamp01(k * 2.5f);
            float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 10f);
            if (panel != null) panel.localScale = new Vector3(1f + 0.08f * spring, 1f - 0.1f * spring, 1f) * Mathf.Lerp(0.85f, 1f, k);
            yield return null;
        }
        if (group != null) group.alpha = 1f;
        if (panel != null) panel.localScale = Vector3.one;
        pop = null;
    }

    IEnumerator FlashRoutine()
    {
        RectTransform rt = priceText.rectTransform;
        Vector3 basePos = rt.localPosition;
        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.unscaledDeltaTime;
            priceText.color = priceDeniedColor;
            rt.localPosition = basePos + new Vector3(Mathf.Sin(t * 70f) * 6f * (1f - t / 0.5f), 0f, 0f);
            yield return null;
        }
        rt.localPosition = basePos;
        flash = null;
    }
}
