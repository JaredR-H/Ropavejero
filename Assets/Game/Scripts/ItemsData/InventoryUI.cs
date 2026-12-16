using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// HUD de inventario:
///  - Contador de monedas que sube numero a numero, con pop y un "+N" flotante (mas grande para 50 o 100).
///  - Columna de objetos a la izquierda: cada icono con borde del color de su rareza; con el mouse encima, su ventana.
///  - (Opcional) escudos de defensa.
/// UNO en el Canvas del juego.
public class InventoryUI : MonoBehaviour
{
    [Header("Monedas")]
    [SerializeField] TMP_Text coinsText;
    [Tooltip("Icono de moneda junto al numero (rebota al ganar).")]
    [SerializeField] RectTransform coinIcon;
    [Tooltip("Texto de ejemplo para el '+N' flotante (DESACTIVADO). Hijo del contador.")]
    [SerializeField] TMP_Text floatingTemplate;
    [Tooltip("Segundos para que el contador alcance el valor nuevo.")]
    [SerializeField] float rollTime = 0.45f;
    [SerializeField] Color gainColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] Color spendColor = new Color(0.95f, 0.3f, 0.35f);

    [Header("Objetos")]
    [Tooltip("Columna de objetos (con Vertical Layout Group o Grid Layout Group).")]
    [SerializeField] Transform slotsContainer;
    [Tooltip("Casilla de ejemplo (DESACTIVADA) con el componente InventorySlot.")]
    [SerializeField] InventorySlot slotTemplate;
    [Tooltip("Mostrar tambien los objetos principales (Cayena, Sombrero, Acordeon) en la columna.")]
    [SerializeField] bool showRelicsInColumn = true;

    [Header("Escudos (opcional)")]
    [SerializeField] TMP_Text shieldsText;
    [SerializeField] GameObject shieldsRoot;

    float shown;
    int target;
    Coroutine roll;
    Vector3 coinsBaseScale = Vector3.one;
    readonly List<InventorySlot> slots = new List<InventorySlot>();

    public static InventoryUI Instance { get; private set; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Awake()
    {
        Instance = this;
        if (floatingTemplate != null) floatingTemplate.gameObject.SetActive(false);
        if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);
        if (coinsText != null) coinsBaseScale = coinsText.rectTransform.localScale;
        if (shieldsRoot != null) shieldsRoot.SetActive(false);
    }

    void OnEnable()
    {
        PlayerInventory.CoinsChanged += OnCoins;
        PlayerInventory.ItemAdded += OnItem;
        PlayerInventory.ItemRemoved += OnItemRemoved;
        PlayerHealth.ShieldsChanged += OnShields;
    }

    void OnDisable()
    {
        PlayerInventory.CoinsChanged -= OnCoins;
        PlayerInventory.ItemAdded -= OnItem;
        PlayerInventory.ItemRemoved -= OnItemRemoved;
        PlayerHealth.ShieldsChanged -= OnShields;
    }

    void Start()
    {
        var inv = PlayerInventory.Instance;
        if (inv != null)
        {
            shown = target = inv.Coins;
            foreach (var it in inv.Items) AddSlot(it, false);
        }
        UpdateCoinsText();
    }

    // ---------- Monedas ----------
    void OnCoins(int total, int delta)
    {
        target = total;
        if (roll != null) StopCoroutine(roll);
        roll = StartCoroutine(Roll(delta));
        SpawnFloating(delta);
    }

    IEnumerator Roll(int delta)
    {
        float from = shown;
        float big = Mathf.Clamp01(Mathf.Abs(delta) / 100f);        // 1 = premio de 100
        float popAmount = Mathf.Lerp(0.18f, 0.6f, big);
        if (coinsText != null) coinsText.color = delta >= 0 ? gainColor : spendColor;

        float t = 0f, time = rollTime * Mathf.Lerp(1f, 2.2f, big);
        float nextTick = 0f;
        int lastShown = Mathf.RoundToInt(from);
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            shown = Mathf.Lerp(from, target, 1f - (1f - k) * (1f - k));
            UpdateCoinsText();

            // Cada vez que sube el numero: pequeno golpe (con premios grandes el contador "vibra")
            int now = Mathf.RoundToInt(shown);
            if (now != lastShown && Time.unscaledTime >= nextTick)
            {
                lastShown = now;
                nextTick = Time.unscaledTime + 0.035f;
                Kick(popAmount * (1f - k * 0.6f));
            }
            Relax();
            yield return null;
        }
        shown = target;
        UpdateCoinsText();
        Kick(popAmount);
        // vuelve al color normal
        float c = 0f;
        while (c < 0.4f)
        {
            c += Time.unscaledDeltaTime;
            if (coinsText != null) coinsText.color = Color.Lerp(delta >= 0 ? gainColor : spendColor, Color.white, c / 0.4f);
            Relax();
            yield return null;
        }
        if (coinsText != null) { coinsText.color = Color.white; coinsText.rectTransform.localScale = coinsBaseScale; }
        if (coinIcon != null) coinIcon.localScale = Vector3.one;
        roll = null;
    }

    float kick;
    void Kick(float amount) { kick = Mathf.Max(kick, amount); }

    void Relax()
    {
        kick = Mathf.MoveTowards(kick, 0f, Time.unscaledDeltaTime * 2.5f);
        if (coinsText != null)
            coinsText.rectTransform.localScale = new Vector3(coinsBaseScale.x * (1f + kick), coinsBaseScale.y * (1f + kick * 0.7f), 1f);
        if (coinIcon != null)
        {
            coinIcon.localScale = Vector3.one * (1f + kick * 0.8f);
            coinIcon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 40f) * 12f * kick);
        }
    }

    void UpdateCoinsText()
    {
        if (coinsText != null) coinsText.text = Mathf.RoundToInt(shown).ToString();
    }

    void SpawnFloating(int delta)
    {
        if (floatingTemplate == null || delta == 0) return;
        var f = Instantiate(floatingTemplate, floatingTemplate.transform.parent);
        f.gameObject.SetActive(true);
        f.text = (delta > 0 ? "+" : "") + delta;
        f.color = delta > 0 ? gainColor : spendColor;
        float big = Mathf.Clamp01(Mathf.Abs(delta) / 100f);
        StartCoroutine(Float(f, Mathf.Lerp(1f, 1.9f, big)));
    }

    IEnumerator Float(TMP_Text f, float size)
    {
        RectTransform rt = f.rectTransform;
        Vector2 start = rt.anchoredPosition;
        float t = 0f, time = 0.9f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            rt.anchoredPosition = start + Vector2.up * 50f * (1f - (1f - k) * (1f - k));
            float pop = k < 0.15f ? Mathf.Lerp(0.3f, 1.25f, k / 0.15f) : Mathf.Lerp(1.25f, 1f, (k - 0.15f) / 0.2f);
            rt.localScale = Vector3.one * size * pop;
            f.alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            yield return null;
        }
        Destroy(f.gameObject);
    }

    // ---------- Objetos ----------
    void OnItem(ItemData item) => AddSlot(item, true);

    void AddSlot(ItemData item, bool animate)
    {
        if (item == null || slotTemplate == null || slotsContainer == null) return;
        if (!showRelicsInColumn && RarityInfo.IsRelic(item.rarity)) return;
        var s = Instantiate(slotTemplate, slotsContainer);
        s.gameObject.SetActive(true);
        // Si la animacion de objeto lo esta mostrando, la casilla espera escondida hasta que el objeto llegue volando
        bool waitForReveal = animate && ItemReveal.IsPresenting(item);
        s.Setup(item, animate && !waitForReveal);
        if (waitForReveal) s.SetHidden(true);
        slots.Add(s);
    }

    /// La casilla de ese objeto (para que la animacion vuele hasta ella).
    public RectTransform SlotFor(ItemData item)
    {
        if (slotsContainer is RectTransform c)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(c);
            if (c.parent is RectTransform p) LayoutRebuilder.ForceRebuildLayoutImmediate(p);
        }
        for (int i = slots.Count - 1; i >= 0; i--)
            if (slots[i] != null && slots[i].Item == item) return (RectTransform)slots[i].transform;
        return null;
    }

    /// Muestra la casilla con su pop (cuando el objeto llega volando).
    public void RevealSlot(ItemData item)
    {
        for (int i = slots.Count - 1; i >= 0; i--)
            if (slots[i] != null && slots[i].Item == item && slots[i].Hidden) { slots[i].SetHidden(false); return; }
    }

    void OnItemRemoved(ItemData item)
    {
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            if (slots[i] == null || slots[i].Item != item) continue;
            Destroy(slots[i].gameObject);
            slots.RemoveAt(i);
            return;
        }
    }

    // ---------- Escudos ----------
    void OnShields(int current, int max)
    {
        if (shieldsRoot != null) shieldsRoot.SetActive(max > 0);
        if (shieldsText != null) shieldsText.text = current + "/" + max;
    }
}
