using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Efectos de golpe con brillo (impact frames), inspirados en Hollow Knight: Silksong:
///  - Golpe normal: 4 variantes que se alternan (estallido de estrella, cruz en X, tajo largo, salpicadura de tinta),
///    cada una con nucleo blanco, halo de color, anillo y chispas que salen en la direccion del golpe.
///  - Golpe cargado: lo mismo mas grande + 2 rayos largos dorados, doble anillo, destello de pantalla y pulso de bloom.
///  - Jefe: paleta rosa/magenta.
/// Todo es aditivo y con intensidad HDR (> 1), asi que el Bloom del post-procesado lo hace brillar.
/// Durante el hitstop el efecto avanza en camara lenta: se "congela" el impacto como en los juegos de referencia.
public static class HitFx
{
    /// Golpe del jugador a un enemigo. size ~ tamano del enemigo en unidades.
    public static void EnemyHit(Vector2 pos, Vector2 dir, bool charged, bool boss, float size = 1f)
    {
        var m = HitFxManager.Get();
        if (m != null) m.Hit(pos, dir, charged, boss, size);
    }

    /// Pulso de aire mientras se carga el golpe ("whoosh"): anillo + rafagas + nubecitas alrededor.
    public static void ChargeWhoosh(Vector2 pos, float charge)
    {
        var m = HitFxManager.Get();
        if (m != null) m.Whoosh(pos, charge);
    }

    /// Destellito en forma de estrella (brillo del arma cargada).
    public static void Twinkle(Vector2 pos, float size, Color color)
    {
        var m = HitFxManager.Get();
        if (m != null) m.Twinkle(pos, size, color);
    }

    /// Destello de aviso (estrella que revienta + halo + luz real): "se viene un ataque".
    public static void Warn(Vector2 pos, Color color, float size = 0.8f)
    {
        var m = HitFxManager.Get();
        if (m != null) m.Warn(pos, color, size);
    }

    /// Rayo electrico (zigzag que parpadea) de a hasta b.
    public static void Bolt(Vector2 a, Vector2 b, Color color, float life = 0.18f, float width = 0.09f, float jitter = 0.22f)
    {
        var m = HitFxManager.Get();
        if (m != null) m.Bolt(a, b, color, life, width, jitter);
    }

    /// Rayos que salen del centro en todas las direcciones (impacto electrico al suelo).
    public static void BoltBurst(Vector2 center, float radius, Color color, int count = 10, float life = 0.25f, float width = 0.11f)
    {
        var m = HitFxManager.Get();
        if (m != null) m.BoltBurst(center, radius, color, count, life, width);
    }

    /// Rayo que cae del cielo sobre 'ground' (impacto electrico). light = con luz real.
    public static void Strike(Vector2 ground, Color color, float scale = 1f, bool light = true)
    {
        var m = HitFxManager.Get();
        if (m != null) m.Strike(ground, color, scale, light);
    }

    /// Chisporroteo de rayitos alrededor de un punto durante 'duration' (carga de un ataque).
    /// center se pide en cada chispa (para seguir a quien carga). keep = false lo corta antes.
    public static void Crackle(System.Func<Vector2> center, float radius, Color color, float duration, float rate = 16f,
                               System.Func<bool> keep = null)
    {
        var m = HitFxManager.Get();
        if (m != null) m.StartCoroutine(m.CrackleRoutine(center, radius, color, duration, rate, keep));
    }

    /// Luz real (Light 2D) que crece durante 'duration' siguiendo a 'follow' (fuego, carga). Proyecta sombras dinamicas.
    public static void ChargeLight(Transform follow, Vector2 offset, Color color, float peak, float radius, float duration,
                                   System.Func<bool> keep = null, float flicker = 0.2f)
    {
        var m = HitFxManager.Get();
        if (m != null) m.StartCoroutine(m.ChargeLightRoutine(follow, offset, color, peak, radius, duration, keep, flicker));
    }

    /// Fogonazo de luz real (Light 2D) que se apaga en 'life'. shadows = hace proyectar sombras dinamicas.
    public static void LightBurst(Vector2 pos, Color color, float peak, float radius, float life, bool shadows = true)
    {
        var m = HitFxManager.Get();
        if (m != null) m.LightBurst(pos, color, peak, radius, life, shadows);
    }

    /// Nucleo de luz + anillo (sin chispas): centro de explosiones.
    public static void Flash(Vector2 pos, Color color, float size)
    {
        var m = HitFxManager.Get();
        if (m != null) m.FlashCore(pos, color, size);
    }

    /// Material aditivo HDR compartido (null si falta el shader Ropavejero/HitGlow).
    public static Material GlowMaterial => HitFxManager.GlowMat;
}

public class HitFxManager : MonoBehaviour
{
    [Header("Tamano")]
    [SerializeField] float normalSize = 1.15f;
    [SerializeField] float chargedSize = 1.8f;
    [SerializeField] float bossSize = 1.5f;
    [Tooltip("Brillo general (HDR: por encima de 1 brilla con el Bloom).")]
    [SerializeField] float intensity = 2.4f;

    [Header("Colores")]
    [Tooltip("Colores que se alternan en los golpes normales.")]
    [SerializeField] Color[] palette =
    {
        new Color(1f, 0.55f, 0.15f),   // naranja fuego
        new Color(0.62f, 0.35f, 1f),   // violeta
        new Color(0.35f, 0.62f, 1f),   // azul
        new Color(1f, 0.85f, 0.35f),   // amarillo
    };
    [SerializeField] Color bossColor = new Color(1f, 0.4f, 0.75f);
    [SerializeField] Color chargedColor = new Color(1f, 0.78f, 0.28f);

    [Header("Extras")]
    [Tooltip("Luz 2D que destella en el golpe (copia una luz de la escena).")]
    [SerializeField] bool hitLight = true;
    [Tooltip("Destello blanco de pantalla en el golpe cargado.")]
    [SerializeField] bool screenFlash = true;
    [Tooltip("Pulso del Bloom en los golpes (mas fuerte en el cargado).")]
    [SerializeField] bool bloomPulse = true;
    [Tooltip("En hitstop el efecto avanza a esta velocidad (0.3 = camara lenta, el impacto 'se congela').")]
    [SerializeField, Range(0f, 1f)] float hitstopSpeed = 0.3f;
    [SerializeField] string sortingLayer = "";
    [SerializeField] int sortingOrder = 600;

    static HitFxManager instance;
    static Material glowMat;
    static bool warned;
    static Sprite sSoft, sSpike, sRing, sStar, sSplash, sSquare, sCrown;
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    class Fx
    {
        public SpriteRenderer r;
        public float age, life, delay, drag, angle, spin, i0, i1;
        public Vector2 pos, vel, s0, s1;
        public Color col;
        public bool alongVel;
    }

    class LightFx { public Light2D l; public float age, life, peak; public bool shadows; }

    readonly List<Fx> live = new List<Fx>();
    readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
    readonly List<LightFx> lights = new List<LightFx>();
    readonly Stack<Light2D> freeLights = new Stack<Light2D>();
    MaterialPropertyBlock mpb;
    int lastVariant = -1, lastColor = -1;

    public static Material GlowMat
    {
        get
        {
            if (glowMat != null) return glowMat;
            var sh = Shader.Find("Ropavejero/HitGlow");
            if (sh == null)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning("HitFx: no encontre el shader 'Ropavejero/HitGlow'. Agregalo a Always Included Shaders. " +
                                     "Uso uno sin brillo HDR mientras tanto.");
                }
                sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (sh == null) sh = Shader.Find("Sprites/Default");
            }
            glowMat = new Material(sh) { name = "HitGlow (auto)" };
            return glowMat;
        }
    }

    public static HitFxManager Get()
    {
        if (instance != null) return instance;
        instance = FindFirstObjectByType<HitFxManager>();
        if (instance == null) instance = new GameObject("HitFx").AddComponent<HitFxManager>();
        return instance;
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        mpb = new MaterialPropertyBlock();
        BuildSprites();
        if (string.IsNullOrEmpty(sortingLayer))
        {
            var layers = SortingLayer.layers;
            for (int i = layers.Length - 1; i >= 0; i--)
                if (!layers[i].name.ToUpperInvariant().Contains("UI")) { sortingLayer = layers[i].name; break; }
        }
    }

    // =========================== Recetas ===========================
    public void Hit(Vector2 pos, Vector2 dir, bool charged, bool boss, float size)
    {
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();
        float s = Mathf.Max(0.3f, size) * (charged ? chargedSize : boss ? bossSize : normalSize);
        Color accent = charged ? chargedColor : boss ? bossColor : NextColor();
        Color hot = Color.Lerp(Color.white, accent, 0.25f);
        float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float I = intensity;

        // Nucleo blanco que revienta + halo de color
        Spawn(sSoft, pos, 0f, V(s * 0.45f), V(s * 1.1f), Color.white, I * 1.4f, I * 0.4f, 0.09f);
        Spawn(sSoft, pos, 0f, V(s * 1.2f), V(s * 2.6f), WithA(accent, 0.55f), I * 0.7f, 0.1f, 0.24f);

        int variant;
        do variant = Random.Range(0, 4); while (variant == lastVariant);
        lastVariant = variant;

        switch (variant)
        {
            case 0: // Estallido de estrella con puas
                Spawn(sStar, pos, Random.Range(0f, 90f), V(s * 0.7f), V(s * 1.7f), Color.white, I * 1.3f, I * 0.3f, 0.13f);
                for (int i = 0, n = Random.Range(5, 8); i < n; i++)
                {
                    float ang = Random.Range(0f, 360f);
                    float len = s * Random.Range(1.2f, 2.2f);
                    Spawn(sSpike, pos, ang, new Vector2(len * 0.6f, Wd(s * 0.13f)), new Vector2(len, Wd(0f)), hot, I, I * 0.3f, Random.Range(0.11f, 0.16f));
                }
                Spawn(sRing, pos, 0f, V(s * 0.3f), V(s * 1.9f), accent, I, 0.2f, 0.18f);
                break;

            case 1: // Cruz en X
                float rx = a + Random.Range(-20f, 20f);
                for (int k = -1; k <= 1; k += 2)
                {
                    Spawn(sSpike, pos, rx + 45f * k, new Vector2(s * 2.4f, Wd(s * 0.3f)), new Vector2(s * 3.4f, Wd(0f)), Color.white, I * 1.3f, I * 0.3f, 0.15f);
                    Spawn(sSpike, pos, rx + 45f * k, new Vector2(s * 2.8f, Wd(s * 0.6f)), new Vector2(s * 3.8f, Wd(0f)), WithA(accent, 0.7f), I, 0.2f, 0.18f);
                }
                Spawn(sRing, pos, 0f, V(s * 0.5f), V(s * 1.6f), accent, I, 0.2f, 0.16f);
                Spawn(sRing, pos, 0f, V(s * 0.2f), V(s * 1.0f), WithA(accent, 0.6f), I, 0.2f, 0.2f, delay: 0.04f);
                break;

            case 2: // Tajo largo en la direccion del golpe
                float ra = a + Random.Range(-25f, 25f);
                Spawn(sSpike, pos, ra, new Vector2(s * 3.5f, Wd(s * 0.18f)), new Vector2(s * 5.5f, Wd(0f)), Color.white, I * 1.4f, I * 0.3f, 0.13f);
                Vector2 perp = new Vector2(-dir.y, dir.x) * s * 0.18f;
                Spawn(sSpike, pos + perp, ra + 4f, new Vector2(s * 2.5f, Wd(s * 0.1f)), new Vector2(s * 4f, Wd(0f)), accent, I, 0.2f, 0.16f, delay: 0.02f);
                Spawn(sSpike, pos - perp, ra - 4f, new Vector2(s * 2f, Wd(s * 0.07f)), new Vector2(s * 3.2f, Wd(0f)), accent, I, 0.2f, 0.15f, delay: 0.03f);
                Sparks(pos, dir, s, accent, 6, 60f);
                break;

            default: // Salpicadura de tinta hacia donde va el golpe
                Spawn(sSplash, pos, a, V(s * 0.6f), V(s * 1.6f), Color.white, I * 1.2f, I * 0.2f, 0.17f);
                Spawn(sSplash, pos, a + 180f + Random.Range(-30f, 30f), V(s * 0.3f), V(s * 0.9f), WithA(accent, 0.8f), I, 0.2f, 0.14f, delay: 0.02f);
                break;
        }

        Sparks(pos, dir, s, accent, charged ? 16 : 7, 70f);

        if (boss)
        {
            // Jefe: un poco mas exagerado -> anillo doble, rayo cruzado y mas chispas
            Spawn(sRing, pos, 0f, V(s * 0.4f), V(s * 2.4f), Color.white, I * 1.1f, 0.2f, 0.2f, delay: 0.03f);
            float rb = a + Random.Range(-40f, 40f) + 90f;
            Spawn(sSpike, pos, rb, new Vector2(s * 3f, Wd(s * 0.22f)), new Vector2(s * 4.6f, Wd(0f)), WithA(accent, 0.9f), I * 1.2f, 0.2f, 0.17f, delay: 0.01f);
            Sparks(pos, -dir, s * 0.8f, accent, 5, 90f);
        }

        if (charged)
        {
            // Dos rayos largos dorados + segundo anillo
            for (int k = 0; k < 2; k++)
            {
                float rayA = a + (k == 0 ? 1f : -1f) * Random.Range(15f, 35f) + (k == 0 ? 0f : 180f);
                Spawn(sSpike, pos, rayA, new Vector2(s * 5f, Wd(s * 0.32f)), new Vector2(s * 8f, Wd(0f)), accent, I * 1.2f, I * 0.2f, 0.24f, delay: 0.015f);
                Spawn(sSpike, pos, rayA, new Vector2(s * 4f, Wd(s * 0.12f)), new Vector2(s * 7f, Wd(0f)), Color.white, I * 1.5f, I * 0.3f, 0.18f, delay: 0.015f);
            }
            Spawn(sRing, pos, 0f, V(s * 0.6f), V(s * 2.8f), Color.white, I * 1.2f, 0.2f, 0.22f, delay: 0.05f);
            if (screenFlash) ScreenFlash(0.35f, 0.08f);
        }

        if (hitLight) FlashLight(pos, accent, charged ? 4f : boss ? 3.2f : 2.4f, s * (charged ? 3.2f : 2.2f), charged ? 0.24f : boss ? 0.18f : 0.14f);
        if (bloomPulse) LightingDirector.Pulse(charged ? 1.6f : boss ? 0.8f : 0.45f, charged ? 0.35f : boss ? 0.18f : 0.1f, charged ? 0.35f : 0.2f);
    }

    public void Whoosh(Vector2 pos, float charge)
    {
        float s = 0.6f + charge * 0.6f;
        Color c = Color.Lerp(Color.white, chargedColor, charge * 0.6f);
        Spawn(sRing, pos, 0f, V(s * 0.4f), V(s * 2f), WithA(c, 0.35f + 0.25f * charge), intensity * 0.6f, 0.1f, 0.3f);
        // Rafagas de aire saliendo en todas las direcciones
        int n = 6;
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            float ang = off + i * 360f / n + Random.Range(-12f, 12f);
            Vector2 d = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            Spawn(sSpike, pos + d * s * 0.35f, ang, new Vector2(s * 0.5f, Wd(s * 0.05f)), new Vector2(s * 0.9f, Wd(0f)),
                  WithA(c, 0.6f), intensity * 0.7f, 0.1f, 0.22f, vel: d * s * 5f, drag: 6f, alongVel: true);
            Vfx.Play(VfxKind.Dust, pos + d * 0.15f, d, 0.3f + 0.25f * charge);
        }
    }

    public void Twinkle(Vector2 pos, float size, Color color)
    {
        Spawn(sStar, pos, Random.Range(0f, 90f), V(size * 0.2f), V(size), color, intensity * 1.2f, 0.2f, 0.22f, spin: Random.Range(-180f, 180f));
    }

    void Sparks(Vector2 pos, Vector2 dir, float s, Color accent, int count, float cone)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-cone, cone);
            Vector2 d = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            float len = s * Random.Range(0.25f, 0.45f);
            Color c = Random.value < 0.4f ? Color.white : accent;
            Spawn(sSpike, pos + d * s * 0.2f, ang, new Vector2(len, Wd(s * 0.07f)), new Vector2(len * 0.5f, Wd(s * 0.02f)),
                  c, intensity, intensity * 0.3f, Random.Range(0.18f, 0.32f),
                  vel: d * s * Random.Range(7f, 13f), drag: 7f, alongVel: true);
        }
    }

    void ScreenFlash(float alpha, float life)
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        Spawn(sSquare, cam.transform.position, 0f, new Vector2(w * 1.1f, h * 1.1f), new Vector2(w * 1.1f, h * 1.1f),
              new Color(1f, 0.97f, 0.9f, alpha), 1f, 0.5f, life);
    }

    Color NextColor()
    {
        if (palette == null || palette.Length == 0) return Color.white;
        int i;
        do i = Random.Range(0, palette.Length); while (i == lastColor && palette.Length > 1);
        lastColor = i;
        return palette[i];
    }

    static Vector2 V(float x) => new Vector2(x, x);
    static float Wd(float worldWidth) => worldWidth / 0.25f;     // la pua mide 1 x 0.25 unidades
    static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);

    public void Warn(Vector2 pos, Color color, float size)
    {
        Spawn(sStar, pos, Random.Range(0f, 45f), V(size * 0.15f), V(size * 1.3f), Color.white, intensity * 1.5f, 0.2f, 0.26f, spin: 220f);
        Spawn(sStar, pos, 45f, V(size * 0.1f), V(size * 0.8f), color, intensity * 1.3f, 0.2f, 0.3f, spin: -160f);
        Spawn(sSoft, pos, 0f, V(size * 0.6f), V(size * 1.8f), WithA(color, 0.6f), intensity, 0.1f, 0.3f);
        LightBurst(pos, color, 2.2f, size * 2.8f, 0.32f, true);
    }

    public void FlashCore(Vector2 pos, Color color, float size)
    {
        Spawn(sSoft, pos, 0f, V(size * 0.5f), V(size * 1.3f), Color.white, intensity * 1.5f, 0.3f, 0.14f);
        Spawn(sSoft, pos, 0f, V(size * 1.2f), V(size * 3f), WithA(color, 0.6f), intensity, 0.1f, 0.35f);
        Spawn(sRing, pos, 0f, V(size * 0.4f), V(size * 2.6f), color, intensity * 1.1f, 0.2f, 0.28f);
    }

    public System.Collections.IEnumerator CrackleRoutine(System.Func<Vector2> center, float radius, Color color, float duration,
                                                        float rate, System.Func<bool> keep)
    {
        float t = 0f, next = 0f;
        while (t < duration && (keep == null || keep()))
        {
            if (Time.timeScale > 0f)
            {
                t += Time.deltaTime;
                next -= Time.deltaTime;
                if (next <= 0f)
                {
                    float k = Mathf.Clamp01(t / duration);
                    next = 1f / Mathf.Lerp(rate * 0.5f, rate, k);
                    Vector2 c = center();
                    Vector2 a = c + Random.insideUnitCircle * radius * 0.25f;
                    Vector2 b = c + Random.insideUnitCircle.normalized * radius * Random.Range(0.6f, 1.1f);
                    Bolt(a, b, color, Random.Range(0.07f, 0.13f), Mathf.Lerp(0.04f, 0.08f, k), 0.3f);
                }
            }
            yield return null;
        }
    }

    public System.Collections.IEnumerator ChargeLightRoutine(Transform follow, Vector2 offset, Color color, float peak, float radius,
                                                            float duration, System.Func<bool> keep, float flicker)
    {
        Light2D l = TakeLight();
        if (l == null) yield break;
        l.color = color;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = radius * 0.1f;
        l.intensity = 0f;
        l.enabled = true;
        ShadowLights.Add(l);
        float t = 0f, seed = Random.value * 50f;
        while (t < duration && follow != null && follow.gameObject.activeInHierarchy && (keep == null || keep()))
        {
            if (Time.timeScale > 0f) t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            float f = 1f + (Mathf.PerlinNoise(seed, Time.time * 12f) * 2f - 1f) * flicker;
            l.transform.position = (Vector2)follow.position + offset;
            l.intensity = peak * k * k * f;
            yield return null;
        }
        GiveBackLight(l);
    }


    // =========================== Rayos ===========================
    // Cada rayo = dos lineas: un halo ancho de color y un nucleo blanco delgado (como los rayos dibujados a mano).
    // La forma se genera por desplazamiento de punto medio (quiebres grandes con detalle pequeno), con ramas,
    // y "re-golpea": cambia de forma y parpadea varias veces antes de apagarse.
    class BoltFx
    {
        public LineRenderer glow, core;
        public Vector2 a, b;
        public Color col;
        public float age, life, width, jag, regen, regenEvery, flicker = 1f;
        public int levels;
        public bool first = true;
    }

    readonly List<BoltFx> bolts = new List<BoltFx>();
    readonly Stack<LineRenderer[]> freeBolts = new Stack<LineRenderer[]>();
    readonly List<Vector2> pathA = new List<Vector2>(), pathB = new List<Vector2>();
    static readonly AnimationCurve StrikeWidth = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.2f, 0.9f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0.55f));
    static readonly AnimationCurve ArcWidth = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0.25f));

    public void Bolt(Vector2 a, Vector2 b, Color color, float life, float width, float jitter) =>
        AddBolt(a, b, color, life, width, jitter, 0.03f, 4, false);

    BoltFx AddBolt(Vector2 a, Vector2 b, Color color, float life, float width, float jag, float regenEvery, int levels, bool strike)
    {
        var pair = freeBolts.Count > 0 ? freeBolts.Pop() : NewPair();
        var f = new BoltFx
        {
            glow = pair[0], core = pair[1], a = a, b = b, col = color, life = Mathf.Max(0.04f, life),
            width = width, jag = jag, regenEvery = regenEvery, levels = levels
        };
        f.glow.widthCurve = f.core.widthCurve = strike ? StrikeWidth : ArcWidth;
        f.glow.enabled = f.core.enabled = true;
        bolts.Add(f);
        RegenBolt(f);
        return f;
    }

    /// Rayo con ramas: el principal de a a b y 'branches' ramas que salen de el.
    void BranchedBolt(Vector2 a, Vector2 b, Color color, float life, float width, float jag, int branches, bool strike)
    {
        AddBolt(a, b, color, life, width, jag, strike ? 0.055f : 0.035f, 5, strike);
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.01f) return;
        Vector2 dir = d / len;
        for (int i = 0; i < branches; i++)
        {
            float t = Random.Range(0.3f, 0.7f);
            Vector2 start = Vector2.Lerp(a, b, t) + new Vector2(-dir.y, dir.x) * Random.Range(-0.15f, 0.15f) * len * 0.2f;
            float ang = Random.Range(25f, 50f) * (Random.value < 0.5f ? 1f : -1f) * Mathf.Deg2Rad;
            Vector2 bd = new Vector2(dir.x * Mathf.Cos(ang) - dir.y * Mathf.Sin(ang), dir.x * Mathf.Sin(ang) + dir.y * Mathf.Cos(ang));
            AddBolt(start, start + bd * (1f - t) * len * Random.Range(0.35f, 0.6f), color, life * Random.Range(0.6f, 0.9f),
                    width * 0.5f, jag * 1.2f, 0.045f, 4, false);
        }
    }

    LineRenderer[] NewPair()
    {
        var pair = new LineRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject(i == 0 ? "rayo halo" : "rayo nucleo");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = GlowMat;
            lr.useWorldSpace = true;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;           // esquinas filosas
            lr.textureMode = LineTextureMode.Stretch;
            if (!string.IsNullOrEmpty(sortingLayer)) lr.sortingLayerName = sortingLayer;
            lr.sortingOrder = sortingOrder + i;
            pair[i] = lr;
        }
        return pair;
    }

    void RegenBolt(BoltFx f)
    {
        // Desplazamiento de punto medio
        pathA.Clear();
        pathA.Add(f.a);
        pathA.Add(f.b);
        float disp = (f.b - f.a).magnitude * f.jag;
        for (int level = 0; level < f.levels; level++)
        {
            pathB.Clear();
            for (int i = 0; i < pathA.Count - 1; i++)
            {
                Vector2 p0 = pathA[i], p1 = pathA[i + 1];
                Vector2 seg = p1 - p0;
                Vector2 perp = seg.sqrMagnitude > 1e-6f ? new Vector2(-seg.y, seg.x).normalized : Vector2.zero;
                pathB.Add(p0);
                pathB.Add((p0 + p1) * 0.5f + perp * Random.Range(-disp, disp));
            }
            pathB.Add(pathA[pathA.Count - 1]);
            pathA.Clear();
            pathA.AddRange(pathB);
            disp *= 0.52f;
        }
        int n = pathA.Count;
        f.glow.positionCount = f.core.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            var v = new Vector3(pathA[i].x, pathA[i].y, 0f);
            f.glow.SetPosition(i, v);
            f.core.SetPosition(i, v);
        }
        // Parpadeo: a veces un cuadro casi apagado (re-golpe)
        f.flicker = f.first ? 1f : (Random.value < 0.14f ? 0.08f : Random.Range(0.5f, 1f));
        f.first = false;
        f.regen = f.regenEvery;
    }

    void UpdateBolts(float dt)
    {
        for (int i = bolts.Count - 1; i >= 0; i--)
        {
            var f = bolts[i];
            f.age += dt;
            float k = f.age / f.life;
            if (k >= 1f)
            {
                f.glow.enabled = f.core.enabled = false;
                freeBolts.Push(new[] { f.glow, f.core });
                bolts.RemoveAt(i);
                continue;
            }
            f.regen -= dt;
            if (f.regen <= 0f) RegenBolt(f);
            float vis = Mathf.Pow(1f - k, 0.6f) * f.flicker;
            f.glow.widthMultiplier = f.width * 3.4f;
            f.core.widthMultiplier = f.width * (1f - 0.4f * k);
            f.glow.startColor = f.glow.endColor = new Color(f.col.r, f.col.g, f.col.b, 0.55f * vis);
            Color c = Color.Lerp(Color.white, f.col, 0.18f);
            f.core.startColor = f.core.endColor = new Color(c.r, c.g, c.b, vis);
            Paint(f.glow, intensity * 0.8f);
            Paint(f.core, intensity * 1.8f);
        }
    }

    void Paint(Renderer r, float value)
    {
        r.GetPropertyBlock(mpb);
        mpb.SetFloat(IntensityId, value);
        r.SetPropertyBlock(mpb);
    }

    /// Rayos electricos que se extienden por el suelo desde el centro (con una rama cada uno).
    public void BoltBurst(Vector2 center, float radius, Color color, int count, float life, float width)
    {
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            float ang = (off + 360f / count * i + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.75f);
            float len = radius * Random.Range(0.55f, 1.1f);
            BranchedBolt(center + d * 0.2f, center + d * len, color, life * Random.Range(0.8f, 1.2f), width, 0.3f, 1, false);
        }
        Spawn(sSoft, center, 0f, new Vector2(radius * 0.6f, radius * 0.25f), new Vector2(radius * 1.6f, radius * 0.6f),
              WithA(color, 0.6f), intensity * 0.9f, 0.1f, life * 1.3f);
    }

    /// Rayo que cae del cielo en 'ground': rayo con ramas, corona de puas blancas, brillo eliptico en el suelo,
    /// chispas, rayitos por el suelo y luz real (opcional).
    public void Strike(Vector2 ground, Color color, float s, bool light)
    {
        Vector2 top = ground + new Vector2(Random.Range(-0.7f, 0.7f) * s, 5.5f * s);
        BranchedBolt(top, ground, color, 0.3f, 0.13f * s, 0.2f, 2, true);

        Spawn(sCrown, ground, 0f, new Vector2(s * 0.5f, s * 0.2f), new Vector2(s * 1.3f, s * 1.5f), Color.white, intensity * 1.6f, 0.2f, 0.2f);
        Spawn(sCrown, ground, Random.Range(-8f, 8f), new Vector2(s * 0.8f, s * 0.3f), new Vector2(s * 1.9f, s * 1.9f), WithA(color, 0.85f), intensity, 0.1f, 0.26f);
        Spawn(sSoft, ground, 0f, new Vector2(s * 1.2f, s * 0.45f), new Vector2(s * 3.2f, s * 1.1f), WithA(color, 0.7f), intensity * 0.9f, 0.1f, 0.4f);
        Spawn(sSoft, ground, 0f, V(s * 0.3f), V(s * 0.9f), Color.white, intensity * 1.6f, 0.2f, 0.1f);
        Sparks(ground, Vector2.up, s * 0.7f, color, 6, 75f);
        for (int i = 0; i < 3; i++)
        {
            float ang = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.5f);
            AddBolt(ground, ground + d * Random.Range(0.8f, 1.5f) * s, color, Random.Range(0.15f, 0.25f), 0.035f * s, 0.35f, 0.035f, 4, false);
        }
        if (light) LightBurst(ground, color, 3.5f, 3.2f * s, 0.3f, true);
    }

    // =========================== Motor ===========================
    void Spawn(Sprite sp, Vector2 pos, float angle, Vector2 s0, Vector2 s1, Color col, float i0, float i1, float life,
               float delay = 0f, Vector2 vel = default, float drag = 0f, bool alongVel = false, float spin = 0f)
    {
        var r = free.Count > 0 ? free.Pop() : NewRenderer();
        r.sprite = sp;
        r.enabled = false;
        live.Add(new Fx
        {
            r = r, pos = pos, angle = angle, s0 = s0, s1 = s1, col = col, i0 = i0, i1 = i1,
            life = Mathf.Max(0.02f, life), delay = delay, vel = vel, drag = drag, alongVel = alongVel, spin = spin
        });
    }

    SpriteRenderer NewRenderer()
    {
        var go = new GameObject("fx");
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = GlowMat;
        if (!string.IsNullOrEmpty(sortingLayer)) r.sortingLayerName = sortingLayer;
        r.sortingOrder = sortingOrder;
        return r;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Time.timeScale < 0.1f) dt *= hitstopSpeed;          // impacto "congelado" durante el hitstop

        for (int i = live.Count - 1; i >= 0; i--)
        {
            var f = live[i];
            if (f.delay > 0f) { f.delay -= dt; continue; }
            f.age += dt;
            float k = f.age / f.life;
            if (k >= 1f)
            {
                f.r.enabled = false;
                free.Push(f.r);
                live.RemoveAt(i);
                continue;
            }
            f.pos += f.vel * dt;
            if (f.drag > 0f) f.vel *= Mathf.Exp(-f.drag * dt);
            f.angle += f.spin * dt;

            float e = 1f - (1f - k) * (1f - k) * (1f - k);       // ease out
            Vector2 sc = Vector2.LerpUnclamped(f.s0, f.s1, e);
            float alpha = 1f - k * k;
            float ang = f.alongVel && f.vel.sqrMagnitude > 0.0001f ? Mathf.Atan2(f.vel.y, f.vel.x) * Mathf.Rad2Deg : f.angle;

            var t = f.r.transform;
            t.position = new Vector3(f.pos.x, f.pos.y, 0f);
            t.rotation = Quaternion.Euler(0f, 0f, ang);
            t.localScale = new Vector3(sc.x, sc.y, 1f);
            f.r.color = new Color(f.col.r, f.col.g, f.col.b, f.col.a * alpha);
            f.r.GetPropertyBlock(mpb);
            mpb.SetFloat(IntensityId, Mathf.Lerp(f.i0, f.i1, k));
            f.r.SetPropertyBlock(mpb);
            f.r.enabled = true;
        }

        UpdateBolts(dt);

        for (int i = lights.Count - 1; i >= 0; i--)
        {
            var lf = lights[i];
            lf.age += dt;
            float k = lf.age / lf.life;
            if (k >= 1f || lf.l == null)
            {
                GiveBackLight(lf.l);
                lights.RemoveAt(i);
                continue;
            }
            lf.l.intensity = lf.peak * (1f - k) * (1f - k);
        }
    }

    [Tooltip("Cuantas luces de golpe puede haber a la vez.")]
    [SerializeField] int maxLights = 8;

    static Light2D cleanTemplate;     // luz puntual sin scripts, desactivada, lista para copiar

    /// Crea una Light 2D (copia limpia de una luz de la escena) como hijo de parent. Null si aun no hay plantilla.
    /// Sirve en cualquier momento, tambien dentro de un golpe (solo copia, no destruye nada).
    public static Light2D NewLight(Transform parent, Color color, float radius, float intensity)
    {
        Get();
        if (cleanTemplate == null) return null;
        var go = Instantiate(cleanTemplate.gameObject, parent, false);
        go.name = "Luz";
        go.SetActive(true);
        var l = go.GetComponent<Light2D>();
        l.color = color;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = radius * 0.15f;
        l.intensity = intensity;
        l.enabled = true;
        return l;
    }

    // Las luces se preparan en Start (fuera de los callbacks de fisica, donde Unity no deja destruir componentes):
    // se copia una luz puntual de la escena (asi trae sus capas de orden) y se le quitan sus scripts.
    void Start()
    {
        Light2D template = null;
        foreach (var cand in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            if (cand.lightType == Light2D.LightType.Point) { template = cand; break; }
        if (template == null) return;

        var holder = new GameObject("hold");
        holder.SetActive(false);
        // Plantilla limpia (para monedas y otros que necesiten una luz)
        if (cleanTemplate == null)
        {
            var t = Instantiate(template.gameObject, holder.transform);
            foreach (var mb in t.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(mb is Light2D)) DestroyImmediate(mb);
            for (int c = t.transform.childCount - 1; c >= 0; c--) DestroyImmediate(t.transform.GetChild(c).gameObject);
            t.GetComponent<Light2D>().shadowsEnabled = false;
            t.SetActive(false);
            t.transform.SetParent(transform, false);
            cleanTemplate = t.GetComponent<Light2D>();
        }
        for (int i = 0; i < (hitLight ? maxLights : 0); i++)
        {
            var clone = Instantiate(template.gameObject, holder.transform);
            foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(mb is Light2D)) DestroyImmediate(mb);
            for (int c = clone.transform.childCount - 1; c >= 0; c--) DestroyImmediate(clone.transform.GetChild(c).gameObject);
            clone.name = "Luz golpe";
            var l = clone.GetComponent<Light2D>();
            l.enabled = false;
            clone.transform.SetParent(transform, false);
            l.shadowsEnabled = false;
            freeLights.Push(l);
        }
        Destroy(holder);
    }

    void FlashLight(Vector2 pos, Color color, float peak, float radius, float life) => LightBurst(pos, color, peak, radius, life, true);

    Light2D TakeLight()
    {
        if (freeLights.Count > 0) return freeLights.Pop();
        if (lights.Count > 0)
        {
            var old = lights[0];
            lights.RemoveAt(0);
            ShadowLights.Remove(old.l);
            return old.l;
        }
        return null;
    }

    void GiveBackLight(Light2D l)
    {
        if (l == null) return;
        l.enabled = false;
        ShadowLights.Remove(l);
        freeLights.Push(l);
    }

    public void LightBurst(Vector2 pos, Color color, float peak, float radius, float life, bool shadows)
    {
        Light2D l = TakeLight();
        if (l == null) return;
        l.transform.position = new Vector3(pos.x, pos.y, 0f);
        l.color = color;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = radius * 0.1f;
        l.intensity = peak;
        l.enabled = true;
        lights.Add(new LightFx { l = l, life = life, peak = peak, shadows = shadows });
        if (shadows) ShadowLights.Add(l);
    }

    // =========================== Texturas ===========================
    static void BuildSprites()
    {
        if (sSoft != null) return;
        sSoft = Make(64, 64, 64, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Clamp01(1f - d);
            return a * a;
        });
        sSpike = Make(128, 32, 128, (u, v) =>
        {
            float w = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 1.3f);       // se afina hacia las puntas
            float y = Mathf.Abs(v);
            return w <= 0f ? 0f : Mathf.Clamp01((w - y) / Mathf.Max(0.05f, w * 0.6f));
        });
        sRing = Make(128, 128, 128, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.07f);
        });
        sStar = Make(128, 128, 128, (u, v) =>
        {
            float au = Mathf.Abs(u), av = Mathf.Abs(v);
            float arm1 = Mathf.Clamp01(1f - av / Mathf.Max(0.001f, 0.16f * (1f - au))) * (1f - au);
            float arm2 = Mathf.Clamp01(1f - au / Mathf.Max(0.001f, 0.16f * (1f - av))) * (1f - av);
            float d = Mathf.Sqrt(u * u + v * v);
            float core = Mathf.Clamp01(1f - d / 0.3f);
            return Mathf.Clamp01(Mathf.Max(arm1, arm2) + core * core);
        });
        // Salpicadura: corona de puas irregulares, mas largas hacia +x (la direccion del golpe)
        var rnd = new System.Random(7);
        int spikes = 26;
        float[] len = new float[spikes];
        for (int i = 0; i < spikes; i++) len[i] = 0.45f + (float)rnd.NextDouble() * 0.45f;
        sSplash = Make(128, 128, 128, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float th = Mathf.Atan2(v, u);
            float f = (th / (Mathf.PI * 2f) + 1f) % 1f * spikes;
            int i0 = Mathf.FloorToInt(f) % spikes;
            float frac = f - Mathf.Floor(f);
            float tip = 1f - Mathf.Abs(frac - 0.5f) * 2f;                       // 1 en el centro de cada pua
            float r = Mathf.Lerp(0.35f, len[i0], tip * tip) + 0.12f * Mathf.Cos(th);
            float outer = Mathf.Clamp01((r - d) / 0.05f);
            float inner = Mathf.Clamp01((d - 0.22f) / 0.08f);
            return outer * inner;
        });
        sSquare = Make(4, 4, 4, (u, v) => 1f);
        // Corona de impacto: puas que salen hacia arriba desde una base (como el golpe de un rayo en el suelo)
        var rc = new System.Random(11);
        int K = 11;
        var dirs = new Vector2[K];
        var lens = new float[K];
        var wid = new float[K];
        for (int i = 0; i < K; i++)
        {
            float ang = Mathf.Lerp(-78f, 78f, i / (float)(K - 1)) + (float)(rc.NextDouble() - 0.5) * 12f;
            dirs[i] = new Vector2(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad));
            float center = 1f - Mathf.Abs(ang) / 90f;
            lens[i] = (0.45f + 1.15f * center) * (0.65f + 0.35f * (float)rc.NextDouble());
            wid[i] = 0.07f + 0.08f * (float)rc.NextDouble();
        }
        sCrown = Make(128, 128, 128, (u, v) =>
        {
            Vector2 d = new Vector2(u, v + 0.85f);
            float a = Mathf.Clamp01(1f - ((u / 0.42f) * (u / 0.42f) + ((v + 0.85f) / 0.16f) * ((v + 0.85f) / 0.16f)));
            for (int i = 0; i < K; i++)
            {
                float along = Vector2.Dot(d, dirs[i]);
                if (along <= 0f || along >= lens[i]) continue;
                float perp = Mathf.Abs(d.x * dirs[i].y - d.y * dirs[i].x);
                float w = wid[i] * (1f - along / lens[i]);
                a = Mathf.Max(a, Mathf.Clamp01((w - perp) / 0.02f));
            }
            return a;
        }, new Vector2(0.5f, 0.075f));
    }

    static Sprite Make(int w, int h, float ppu, System.Func<float, float, float> alpha) => Make(w, h, ppu, alpha, new Vector2(0.5f, 0.5f));

    static Sprite Make(int w, int h, float ppu, System.Func<float, float, float> alpha, Vector2 pivot)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float v = (y + 0.5f) / h * 2f - 1f;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(u, v)) * 255));
            }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), pivot, ppu);
    }
}
