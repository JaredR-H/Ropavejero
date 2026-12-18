using UnityEngine;

/// Motas de polvo flotando en el aire, alrededor de la camara. Usan un material Lit: brillan cuando pasan cerca de
/// una antorcha o de una luz, y casi no se ven en la oscuridad (como en las referencias).
/// Cantidad segun la calidad: Baja = ninguna, Media = la mitad, Alta = todas.
/// La agrega Ropavejero > Iluminacion > 2. Crear iluminacion de escena.
public class AmbientDust : MonoBehaviour
{
    [Tooltip("Motas en pantalla en calidad Alta.")]
    [SerializeField] int count = 90;
    [SerializeField] Vector2 size = new Vector2(0.025f, 0.075f);
    [SerializeField] Vector2 lifetime = new Vector2(7f, 13f);
    [SerializeField] float speed = 0.12f;
    [Tooltip("Subida lenta (negativo = suben).")]
    [SerializeField] float gravity = -0.004f;
    [SerializeField] Color color = new Color(1f, 0.94f, 0.82f, 0.75f);
    [Tooltip("Material de las motas (Sprite-Lit con un punto suave). Vacio = se crea uno.")]
    [SerializeField] Material material;
    [SerializeField] string sortingLayer = "";
    [SerializeField] int sortingOrder = 400;

    ParticleSystem ps;
    Camera cam;
    float lastOrtho = -1f, lastAspect = -1f;

    void Awake()
    {
        var go = new GameObject("Motas de polvo");
        go.transform.SetParent(transform, false);
        ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.prewarm = true;
        main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(color, new Color(color.r, color.g, color.b, color.a * 0.45f));
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = Mathf.Max(1, count);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(18f, 10f, 0.1f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.1f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = material != null ? material : AutoMaterial();
        if (!string.IsNullOrEmpty(sortingLayer)) r.sortingLayerName = sortingLayer;
        r.sortingOrder = sortingOrder;
    }

    void OnEnable()
    {
        GraphicsTier.Changed += ApplyTier;
        ApplyTier();
    }

    void OnDisable() => GraphicsTier.Changed -= ApplyTier;

    void ApplyTier()
    {
        if (ps == null) return;
        int t = GraphicsTier.Tier;
        int n = t == 0 ? 0 : t == 1 ? count / 2 : count;
        var main = ps.main;
        main.maxParticles = Mathf.Max(1, n);
        var em = ps.emission;
        em.rateOverTime = n / Mathf.Max(1f, (lifetime.x + lifetime.y) * 0.5f);
        var noise = ps.noise;
        noise.enabled = t == 2;
        if (n == 0) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        else if (!ps.isPlaying) ps.Play();
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || ps == null) return;
        Vector3 p = cam.transform.position;
        ps.transform.position = new Vector3(p.x, p.y, 0f);
        if (cam.orthographic && (cam.orthographicSize != lastOrtho || cam.aspect != lastAspect))
        {
            lastOrtho = cam.orthographicSize;
            lastAspect = cam.aspect;
            var shape = ps.shape;
            shape.scale = new Vector3(lastOrtho * 2f * lastAspect * 1.15f, lastOrtho * 2f * 1.15f, 0.1f);
        }
    }

    static Material AutoMaterial()
    {
        var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh) { name = "Motas (auto)" };
        m.mainTexture = SoftDot();
        return m;
    }

    public static Texture2D SoftDot()
    {
        const int s = 32;
        var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s * 0.5f, s * 0.5f)) / (s * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        t.Apply();
        return t;
    }
}
