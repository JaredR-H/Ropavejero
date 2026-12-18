using UnityEngine;

/// Borde alrededor de un sprite (el mismo estilo que el de las armas): copias de la silueta, de un solo color,
/// desplazadas alrededor y dibujadas detras. No reciben luz, asi que el borde se lee igual en zonas oscuras.
/// Sigue al sprite en todo: animacion, volteo, transparencia, escala (squash & stretch) y orden de dibujo.
/// En calidad Baja usa 4 copias en vez de 8.
/// Ponlo en el objeto que tiene el SpriteRenderer (lo agrega Ropavejero > Iluminacion > 4).
[DefaultExecutionOrder(210)]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteOutline : MonoBehaviour
{
    [SerializeField] Color color = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    [Tooltip("Grosor del borde en unidades del mundo.")]
    [SerializeField] float width = 0.045f;
    [Tooltip("Orden de dibujo del borde respecto al sprite (negativo = detras).")]
    [SerializeField] int orderOffset = -1;

    static readonly Vector2[] dirs =
    {
        new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
        new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f)
    };
    static Material silhouetteMat;

    SpriteRenderer main;
    SpriteRenderer[] copies;
    int activeCount = 8;

    public Color Color { get => color; set => color = value; }
    public float Width { get => width; set => width = value; }

    static Material SilhouetteMat
    {
        get
        {
            if (silhouetteMat != null) return silhouetteMat;
            var sh = Shader.Find("GUI/Text Shader");          // pinta la forma del sprite de un solo color
            if (sh != null) silhouetteMat = new Material(sh) { name = "Sprite Outline" };
            return silhouetteMat;
        }
    }

    void Awake()
    {
        main = GetComponent<SpriteRenderer>();
        if (SilhouetteMat == null) { enabled = false; return; }
        copies = new SpriteRenderer[dirs.Length];
        for (int i = 0; i < dirs.Length; i++)
        {
            var go = new GameObject("Borde");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = SilhouetteMat;
            copies[i] = r;
        }
    }

    void OnEnable()
    {
        GraphicsTier.Changed += ApplyTier;
        ApplyTier();
    }

    void OnDisable()
    {
        GraphicsTier.Changed -= ApplyTier;
        if (copies != null) foreach (var c in copies) if (c != null) c.enabled = false;
    }

    void OnDestroy()
    {
        if (copies != null) foreach (var c in copies) if (c != null) Destroy(c.gameObject);
    }

    void ApplyTier() => activeCount = GraphicsTier.Low ? 4 : 8;

    void LateUpdate()
    {
        if (main == null || copies == null) return;
        Vector3 ls = transform.lossyScale;
        bool visible = main.enabled && main.sprite != null && main.color.a > 0.01f &&
                       Mathf.Abs(ls.x) > 0.001f && Mathf.Abs(ls.y) > 0.001f;
        Color c = new Color(color.r, color.g, color.b, color.a * main.color.a);

        for (int i = 0; i < copies.Length; i++)
        {
            var r = copies[i];
            bool on = visible && i < activeCount;
            r.enabled = on;
            if (!on) continue;
            r.sprite = main.sprite;
            r.flipX = main.flipX;
            r.flipY = main.flipY;
            r.drawMode = main.drawMode;
            if (main.drawMode != SpriteDrawMode.Simple) r.size = main.size;
            r.sortingLayerID = main.sortingLayerID;
            r.sortingOrder = main.sortingOrder + orderOffset;
            r.maskInteraction = main.maskInteraction;
            r.color = c;
            r.transform.localPosition = transform.InverseTransformVector(dirs[i] * width);
        }
    }
}
