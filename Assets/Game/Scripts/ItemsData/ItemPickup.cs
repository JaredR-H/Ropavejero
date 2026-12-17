using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// Un objeto en el suelo (tienda o sala): flota con un aura de rayos del color de su rareza.
/// Al acercarse, muestra su ventana de descripcion al lado. Al tocarlo:
///  - gratis: se recoge (animacion de objeto);
///  - con precio: al acercarse pregunta "¿Confirmar compra?" y se compra con E (o Y en el mando);
///    si no alcanzan las monedas, tiembla y avisa.
/// Lo puedes poner a mano (asignando Item) o lo crea la tienda (ShopRoom).
public class ItemPickup : MonoBehaviour
{
    [SerializeField] ItemData item;
    [Tooltip("0 = gratis. La tienda lo pone sola.")]
    [SerializeField] int price = 0;

    [Header("Visual")]
    [SerializeField] float iconSize = 1f;
    [SerializeField] float bobHeight = 0.12f;
    [SerializeField] float auraSize = 2.6f;
    [SerializeField] float auraSpin = 12f;
    [SerializeField] string sortingLayerName = "Default";
    [SerializeField] int sortingOrder = 6;

    [Header("Interaccion")]
    [Tooltip("Distancia a la que aparece su descripcion.")]
    [SerializeField] float showInfoDistance = 2f;
    [Tooltip("Distancia a la que se recoge/compra.")]
    [SerializeField] float pickupDistance = 0.6f;
    [Tooltip("Texto del precio debajo del objeto (solo tienda).")]
    [SerializeField] bool showPriceLabel = true;
    [Tooltip("Altura del precio respecto al objeto.")]
    [SerializeField] float priceLabelY = -0.85f;
    [SerializeField] Color priceColor = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    [SerializeField] Color priceOutline = Color.white;
    [SerializeField, Range(0f, 0.5f)] float priceOutlineWidth = 0.3f;

    [Header("Confirmar compra")]
    [Tooltip("Distancia a la que aparece '¿Confirmar compra?' y se puede comprar con E.")]
    [SerializeField] float confirmDistance = 1.3f;
    [Tooltip("Altura del aviso respecto al objeto.")]
    [SerializeField] float promptY = 1.05f;
    [SerializeField] Color promptColor = Color.white;
    [SerializeField] Color promptOutline = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    [SerializeField] Color promptKeyColor = new Color32(0xFF, 0xD5, 0x4A, 0xFF);

    public ItemData Item => item;
    public int Price => price;

    SpriteRenderer icon, rays, glow;
    TextMeshPro priceLabel, prompt;
    bool promptShown;
    float promptPop;
    Transform player;
    bool taken;
    bool infoShown;
    float deniedUntil;
    float shake;
    Vector3 iconBase;

    /// Crea un objeto en el suelo (lo usa la tienda).
    public static ItemPickup Create(ItemData item, Vector3 position, int price, Transform parent)
    {
        var go = new GameObject("Item " + (item != null ? item.id : "?"));
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var p = go.AddComponent<ItemPickup>();
        p.item = item;
        p.price = price;
        return p;
    }

    /// La tienda le pasa su aspecto (antes de que se dibuje).
    public void Configure(string layer, int order, float icon, float aura, bool priceLabel, float priceY)
    {
        if (!string.IsNullOrEmpty(layer)) sortingLayerName = layer;
        sortingOrder = order;
        iconSize = icon;
        auraSize = aura;
        showPriceLabel = priceLabel;
        priceLabelY = priceY;
    }

    void Start()
    {
        BuildVisual();
        Vfx.Play(VfxKind.SpawnPoof, transform.position, Vector2.up, 0.8f);
    }

    void BuildVisual()
    {
        if (item == null) return;
        Color c = RarityInfo.ColorOf(item.rarity);

        glow = MakeRenderer("Glow", ItemVisuals.Glow, sortingOrder - 2, auraSize * 0.9f);
        glow.color = new Color(c.r, c.g, c.b, 0.45f);
        rays = MakeRenderer("Rays", ItemVisuals.Rays, sortingOrder - 1, auraSize);
        rays.color = new Color(c.r, c.g, c.b, 0.55f);

        icon = MakeRenderer("Icon", item.icon, sortingOrder, 1f);
        if (item.icon != null)
        {
            float max = Mathf.Max(item.icon.bounds.size.x, item.icon.bounds.size.y);
            icon.transform.localScale = Vector3.one * (iconSize / Mathf.Max(0.01f, max));
        }
        iconBase = icon.transform.localPosition;

        if (price > 0 && showPriceLabel)
        {
            var go = new GameObject("Price");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, priceLabelY, 0f);
            priceLabel = go.AddComponent<TextMeshPro>();
            GameFonts.Apply(priceLabel, true);
            priceLabel.text = "$" + price;
            priceLabel.fontSize = 4.5f;
            priceLabel.fontStyle = FontStyles.Bold;
            priceLabel.alignment = TextAlignmentOptions.Center;
            priceLabel.color = priceColor;
            priceLabel.outlineWidth = priceOutlineWidth;          // contorno blanco: resalta sobre cualquier piso
            priceLabel.outlineColor = priceOutline;
            priceLabel.sortingLayerID = SortingLayer.NameToID(sortingLayerName);
            priceLabel.sortingOrder = sortingOrder + 1;
            priceLabel.rectTransform.sizeDelta = new Vector2(3f, 1f);
        }

        if (price > 0) BuildPrompt();
    }

    // "¿Confirmar compra?" + "Presiona E para comprar", encima del objeto
    void BuildPrompt()
    {
        var go = new GameObject("Prompt");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, promptY, 0f);
        prompt = go.AddComponent<TextMeshPro>();
        GameFonts.Apply(prompt, false);
        prompt.fontSize = 3.2f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.color = promptColor;
        prompt.outlineWidth = 0.25f;
        prompt.outlineColor = promptOutline;
        prompt.textWrappingMode = TextWrappingModes.NoWrap;
        prompt.sortingLayerID = SortingLayer.NameToID(sortingLayerName);
        prompt.sortingOrder = sortingOrder + 2;
        prompt.rectTransform.sizeDelta = new Vector2(5f, 1.2f);
        SetPromptText(false);
        go.SetActive(false);
    }

    void SetPromptText(bool denied)
    {
        if (prompt == null) return;
        string key = "<color=#" + ColorUtility.ToHtmlStringRGB(promptKeyColor) + ">E</color>";
        if (denied)
            prompt.text = "<color=#E8434B>" + Loc.Pick("¡No te alcanza!", "Not enough coins!", "Moedas insuficientes!") + "</color>";
        else
            prompt.text = Loc.Pick("¿Confirmar compra?", "Confirm purchase?", "Confirmar compra?") + "\n<size=70%>" +
                          Loc.Pick("Presiona " + key + " para comprar", "Press " + key + " to buy", "Pressione " + key + " para comprar") + "</size>";
    }

    void ShowPrompt(bool show)
    {
        if (prompt == null || promptShown == show) return;
        promptShown = show;
        prompt.gameObject.SetActive(show);
        promptPop = show ? 1f : 0f;
        if (show) SetPromptText(Time.time < deniedUntil);
    }

    static bool BuyPressed()
    {
        var k = Keyboard.current;
        if (k != null && k.eKey.wasPressedThisFrame) return true;
        var g = Gamepad.current;
        return g != null && g.buttonNorth.wasPressedThisFrame;
    }

    SpriteRenderer MakeRenderer(string label, Sprite sprite, int order, float size)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingLayerName = sortingLayerName;
        r.sortingOrder = order;
        if (label != "Icon") r.sharedMaterial = ItemVisuals.Unlit;   // el aura brilla siempre; el icono recibe luz
        if (sprite != null && label != "Icon")
        {
            float s = sprite.bounds.size.x;
            go.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, s));
        }
        return r;
    }

    void Update()
    {
        if (taken || item == null) return;
        if (player == null && PlayerInventory.Instance != null) player = PlayerInventory.Instance.transform;

        float t = Time.time;
        if (icon != null)
        {
            Vector3 s = shake > 0f ? (Vector3)(Random.insideUnitCircle * 0.06f * shake) : Vector3.zero;
            icon.transform.localPosition = iconBase + Vector3.up * Mathf.Sin(t * 2.2f) * bobHeight + s;
        }
        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 4f);
        if (rays != null) rays.transform.localRotation = Quaternion.Euler(0f, 0f, t * auraSpin);
        if (glow != null)
        {
            Color c = glow.color;
            c.a = 0.35f + 0.15f * Mathf.Sin(t * 3f);
            glow.color = c;
        }

        if (player == null) return;
        float d = Vector2.Distance(player.position, transform.position);

        // Ventana de descripcion
        bool near = d < showInfoDistance && GameManager.Instance != null && GameManager.Instance.IsPlaying;
        if (near != infoShown)
        {
            infoShown = near;
            if (ItemTooltip.Instance != null)
            {
                if (near)
                {
                    ItemTooltip.Instance.ShowWorld(item, price, transform);
                    Sfx.Play(SfxId.ItemNear, transform.position, 0.6f);
                }
                else ItemTooltip.Instance.Hide(transform);
            }
        }

        if (price <= 0)
        {
            // Gratis: se recoge al tocarlo
            if (d < pickupDistance && near) TryTake();
            return;
        }

        // Con precio: pregunta y se compra con E
        bool inRange = near && d < confirmDistance;
        ShowPrompt(inRange);
        if (prompt != null && promptShown)
        {
            if (Time.time >= deniedUntil && prompt.text.Contains("E434B")) SetPromptText(false);
            promptPop = Mathf.MoveTowards(promptPop, 0f, Time.deltaTime * 4f);
            float spring = Mathf.Sin(promptPop * Mathf.PI * 2.5f) * promptPop;
            prompt.transform.localScale = Vector3.one * (1f + 0.25f * spring);
            prompt.transform.localPosition = new Vector3(0f, promptY + Mathf.Sin(t * 3f) * 0.03f, 0f);
        }
        if (inRange && BuyPressed()) TryTake();
    }

    void TryTake()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;
        if (price > 0)
        {
            if (Time.time < deniedUntil) return;
            if (!inv.TrySpend(price))
            {
                // No alcanza: tiembla, suena y el precio se pone rojo un momento
                deniedUntil = Time.time + 0.8f;
                shake = 1f;
                Sfx.Play(SfxId.ShopDenied, transform.position);
                if (ItemTooltip.Instance != null) ItemTooltip.Instance.FlashPrice();
                SetPromptText(true);
                promptPop = 1f;
                return;
            }
            Sfx.Play(SfxId.ShopBuy, transform.position);
        }

        taken = true;
        if (ItemTooltip.Instance != null) ItemTooltip.Instance.Hide(transform);
        Vfx.Play(VfxKind.Poof, transform.position, Vector2.up, 1f);
        ItemReveal.Present(item, transform.position);
        Destroy(gameObject);
    }

    void OnDisable()
    {
        if (infoShown && ItemTooltip.Instance != null) ItemTooltip.Instance.Hide(transform);
        infoShown = false;
        ShowPrompt(false);
    }
}
