using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Una casilla de la columna de objetos: icono + borde del color de la rareza.
/// Con el mouse encima muestra la ventana del objeto (ItemTooltip) y la casilla crece un poco.
public class InventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("El icono del objeto (el dibujo ya trae su borde de color).")]
    [SerializeField] Image icon;
    [Tooltip("Opcional: marco que se pinta del color de la rareza. Vacio = solo el icono.")]
    [SerializeField] Image border;
    [Tooltip("Opcional: brillo suave detras, del color de la rareza.")]
    [SerializeField] Image glow;
    [SerializeField] float hoverScale = 1.12f;

    public ItemData Item { get; private set; }
    public bool Hidden { get; private set; }

    /// Escondida mientras el objeto vuela desde la animacion; al mostrarla hace pop.
    public void SetHidden(bool hidden)
    {
        Hidden = hidden;
        if (rt == null) rt = (RectTransform)transform;
        if (hidden)
        {
            StopAllCoroutines();
            popping = true;               // que Update no toque la escala
            rt.localScale = Vector3.zero;
        }
        else StartCoroutine(Pop());
    }
    RectTransform rt;
    float targetScale = 1f;

    public void Setup(ItemData item, bool animate)
    {
        Item = item;
        rt = (RectTransform)transform;
        Color c = RarityInfo.ColorOf(item.rarity);
        // Sin marco, el propio icono es el que detecta el mouse
        if (icon != null) { icon.sprite = item.icon; icon.preserveAspect = true; icon.raycastTarget = border == null; }
        if (border != null) border.color = c;
        if (glow != null)
        {
            if (glow.sprite == null) glow.sprite = ItemVisuals.Glow;
            glow.color = new Color(c.r, c.g, c.b, 0.35f);
            glow.raycastTarget = false;
        }
        if (animate) StartCoroutine(Pop());
    }

    IEnumerator Pop()
    {
        popping = true;
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.35f);
            float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 12f);
            float s = Mathf.LerpUnclamped(0f, 1f, 1f - spring * (1f - k));
            rt.localScale = Vector3.one * s;
            yield return null;
        }
        rt.localScale = Vector3.one;
        popping = false;
    }

    bool popping;

    void Update()
    {
        if (rt == null || popping) return;
        float s = Mathf.MoveTowards(rt.localScale.x, targetScale, Time.unscaledDeltaTime * 2f);
        rt.localScale = Vector3.one * s;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        targetScale = hoverScale;
        if (ItemTooltip.Instance != null && Item != null) ItemTooltip.Instance.ShowUI(Item, rt);
    }

    public void OnPointerExit(PointerEventData e)
    {
        targetScale = 1f;
        if (ItemTooltip.Instance != null) ItemTooltip.Instance.Hide(rt);
    }

    void OnDisable()
    {
        if (ItemTooltip.Instance != null && rt != null) ItemTooltip.Instance.Hide(rt);
    }
}
