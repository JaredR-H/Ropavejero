using UnityEngine;

/// Brillo del arma mientras se carga el golpe (como la espada de Link): una silueta blanca-dorada encima del arma y
/// un halo mas grande alrededor, que crecen con la carga. Al maximo late fuerte y suelta destellitos en forma de estrella.
/// Usa el material Ropavejero/HitGlow (aditivo HDR): con Bloom brilla de verdad.
/// Lo agrega PlayerAttack solo al arma del jugador; no hace falta ponerlo a mano.
[DefaultExecutionOrder(230)]
public class ChargeGlow : MonoBehaviour
{
    [SerializeField] Color color = new Color(1f, 0.95f, 0.8f);
    [SerializeField] Color maxColor = new Color(1f, 0.82f, 0.35f);
    [Tooltip("Que tan grande es el halo con la carga completa (1.2 = 20% mas grande que el arma).")]
    [SerializeField] float haloScale = 1.22f;
    [SerializeField] float haloIntensity = 2.6f;
    [SerializeField] float coverIntensity = 1.4f;
    [Tooltip("Cada cuanto sale un destellito con la carga completa (segundos).")]
    [SerializeField] float twinkleEvery = 0.16f;

    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    static readonly int SolidId = Shader.PropertyToID("_Solid");

    SpriteRenderer src, cover, halo;
    MaterialPropertyBlock mpb;
    float charge, shown, twinkleTimer;
    bool atMax;

    public static ChargeGlow For(SpriteRenderer weapon)
    {
        if (weapon == null) return null;
        var g = weapon.GetComponent<ChargeGlow>();
        return g != null ? g : weapon.gameObject.AddComponent<ChargeGlow>();
    }

    /// Colores del brillo (por ejemplo rojo para los enemigos).
    public void SetColors(Color normal, Color max)
    {
        color = normal;
        maxColor = max;
    }

    public void Set(float amount, bool max)
    {
        charge = Mathf.Clamp01(amount);
        atMax = max;
    }

    void Awake()
    {
        src = GetComponent<SpriteRenderer>();
        mpb = new MaterialPropertyBlock();
        cover = Make("Brillo carga");
        halo = Make("Halo carga");
    }

    SpriteRenderer Make(string n)
    {
        var go = new GameObject(n);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = HitFx.GlowMaterial;
        r.enabled = false;
        return r;
    }

    void LateUpdate()
    {
        if (src == null) return;
        float dt = Time.unscaledDeltaTime;
        shown = charge > shown ? charge : Mathf.MoveTowards(shown, charge, dt * 6f);    // se apaga rapido al soltar
        bool on = shown > 0.01f && src.enabled && src.sprite != null;
        cover.enabled = halo.enabled = on;
        if (!on) return;

        float pulse = atMax ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 16f) : 1f;
        Color c = Color.Lerp(color, maxColor, atMax ? 1f : shown * 0.5f);

        Sync(cover, 1);
        Sync(halo, 2);
        halo.transform.localScale = Vector3.one * Mathf.Lerp(1.02f, haloScale, shown) * (atMax ? 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 16f) : 1f);
        cover.transform.localScale = Vector3.one;

        Paint(cover, new Color(c.r, c.g, c.b, Mathf.Pow(shown, 1.5f) * 0.75f), (0.6f + coverIntensity * shown) * pulse);
        Paint(halo, new Color(c.r, c.g, c.b, shown * 0.55f), (0.4f + haloIntensity * shown * shown) * pulse);

        if (atMax)
        {
            twinkleTimer -= dt;
            if (twinkleTimer <= 0f)
            {
                twinkleTimer = twinkleEvery * Random.Range(0.6f, 1.4f);
                Bounds b = src.bounds;
                Vector2 p = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
                HitFx.Twinkle(p, Random.Range(0.25f, 0.45f), maxColor);
            }
        }
    }

    void Sync(SpriteRenderer r, int orderOffset)
    {
        r.sprite = src.sprite;
        r.flipX = src.flipX;
        r.flipY = src.flipY;
        r.sortingLayerID = src.sortingLayerID;
        r.sortingOrder = src.sortingOrder + orderOffset;
    }

    void Paint(SpriteRenderer r, Color c, float intensity)
    {
        r.color = c;
        r.GetPropertyBlock(mpb);
        mpb.SetFloat(IntensityId, intensity);
        mpb.SetFloat(SolidId, 1f);
        r.SetPropertyBlock(mpb);
    }

    void OnDestroy()
    {
        if (cover != null) Destroy(cover.gameObject);
        if (halo != null) Destroy(halo.gameObject);
    }
}
