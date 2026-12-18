using UnityEngine;

/// Sombra proyectada en el suelo que reacciona a las luces cercanas (antorchas, explosiones, destellos, rayos...):
///  - Sale de los pies del sprite y apunta en direccion CONTRARIA a la antorcha (antorcha arriba -> sombra abajo,
///    antorcha a la izquierda -> sombra a la derecha...).
///  - Mas oscura cuanto mas cerca esta la antorcha; se desvanece al alejarse de todas.
///  - Con dos antorchas cerca: dos sombras (calidad Media y Alta), cada una hacia su lado.
/// Es una silueta del sprite (sigue su animacion, volteo y squash & stretch), sin luz propia.
/// La agrega Ropavejero > Iluminacion > 6. Sombras proyectadas.
[DefaultExecutionOrder(220)]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class DynamicShadow : MonoBehaviour
{
    [Header("Aspecto")]
    [SerializeField] Color color = new Color(0.05f, 0.02f, 0.08f, 1f);
    [Tooltip("Opacidad maxima (antorcha muy cerca).")]
    [SerializeField, Range(0f, 1f)] float maxAlpha = 0.5f;
    [Tooltip("Largo de la sombra respecto a la altura del sprite: cerca de la antorcha -> lejos.")]
    [SerializeField] Vector2 length = new Vector2(0.45f, 1.1f);
    [Tooltip("Orden de dibujo respecto al sprite (negativo = debajo).")]
    [SerializeField] int orderOffset = -6;
    [Tooltip("Ajuste del punto de los pies (unidades locales), por si el sprite tiene espacio vacio abajo.")]
    [SerializeField] Vector2 feetOffset = Vector2.zero;

    [Tooltip("Plana: la sombra es una copia corrida (botones, flechas, objetos planos). " +
             "Desmarcado: la sombra sale de los pies y se estira por el suelo (personajes, rocas).")]
    [SerializeField] bool flat = false;
    [Tooltip("Solo plana: cuanto se corre la sombra (unidades del mundo) con la antorcha al lado.")]
    [SerializeField] float flatOffset = 0.18f;

    [Header("Antorchas")]
    [Tooltip("Hasta que distancia afecta una antorcha, en veces su radio de luz.")]
    [SerializeField] float range = 1.8f;
    [Tooltip("Que tan rapido gira/cambia la sombra (suaviza el titileo).")]
    [SerializeField] float smoothing = 10f;

    static Material silhouetteMat;
    SpriteRenderer main;
    readonly Transform[] pivots = new Transform[2];
    readonly SpriteRenderer[] shadows = new SpriteRenderer[2];
    readonly Vector2[] dir = new Vector2[2];
    readonly float[] strength = new float[2];
    readonly float[] closeness = new float[2];
    int maxShadows = 2;

    static Material SilhouetteMat
    {
        get
        {
            if (silhouetteMat != null) return silhouetteMat;
            var sh = Shader.Find("GUI/Text Shader");
            if (sh != null) silhouetteMat = new Material(sh) { name = "Dynamic Shadow" };
            return silhouetteMat;
        }
    }

    Transform ignoreRoot;

    void Awake()
    {
        main = GetComponent<SpriteRenderer>();
        var body = GetComponentInParent<Rigidbody2D>();
        ignoreRoot = body != null ? body.transform : transform;
        if (SilhouetteMat == null) { enabled = false; return; }
        for (int i = 0; i < 2; i++)
        {
            var p = new GameObject("Sombra (pivote)");
            p.hideFlags = HideFlags.DontSave;
            p.transform.SetParent(transform, false);
            pivots[i] = p.transform;
            var s = new GameObject("Sombra");
            s.hideFlags = HideFlags.DontSave;
            s.transform.SetParent(p.transform, false);
            shadows[i] = s.AddComponent<SpriteRenderer>();
            shadows[i].sharedMaterial = SilhouetteMat;
            shadows[i].enabled = false;
            dir[i] = Vector2.down;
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
        foreach (var s in shadows) if (s != null) s.enabled = false;
    }

    void OnDestroy()
    {
        foreach (var p in pivots) if (p != null) Destroy(p.gameObject);
    }

    void ApplyTier() => maxShadows = GraphicsTier.Low ? 1 : 2;

    void LateUpdate()
    {
        if (main == null || shadows[0] == null) return;
        Sprite sp = main.sprite;
        bool visible = main.enabled && sp != null && main.color.a > 0.01f;

        // Pies: centro de la base del sprite (local)
        Vector2 feetLocal = Vector2.zero;
        if (sp != null)
        {
            Bounds b = sp.bounds;
            feetLocal = new Vector2(b.center.x, b.min.y) + feetOffset;
            if (main.flipX) feetLocal.x = -feetLocal.x;
        }
        Vector2 feetWorld = transform.TransformPoint(feetLocal);

        // Las dos antorchas que mas pesan
        int best0 = -1, best1 = -1;
        float w0 = 0f, w1 = 0f;
        Vector2 d0 = Vector2.down, d1 = Vector2.down;
        float c0 = 0f, c1 = 0f;
        var list = ShadowLights.Active;
        for (int i = 0; i < list.Count; i++)
        {
            var l = list[i];
            if (l == null || !l.isActiveAndEnabled || l.intensity <= 0.01f) continue;
            if (ignoreRoot != null && l.transform.IsChildOf(ignoreRoot)) continue;     // su propia luz no le hace sombra
            Vector2 lp = l.transform.position;
            Vector2 delta = feetWorld - lp;
            float reach = Mathf.Max(0.01f, l.pointLightOuterRadius * range);
            float dist = delta.magnitude;
            if (dist >= reach) continue;
            float close = 1f - dist / reach;
            float w = close * close * Mathf.Max(0.2f, l.intensity);
            Vector2 d = dist > 0.001f ? delta / dist : Vector2.down;
            if (w > w0) { best1 = best0; w1 = w0; d1 = d0; c1 = c0; best0 = i; w0 = w; d0 = d; c0 = close; }
            else if (w > w1) { best1 = i; w1 = w; d1 = d; c1 = close; }
        }

        float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        UpdateSlot(0, visible && best0 >= 0, d0, Mathf.Clamp01(w0), c0, k, feetLocal, sp);
        UpdateSlot(1, visible && best1 >= 0 && maxShadows > 1, d1, Mathf.Clamp01(w1), c1, k, feetLocal, sp);
    }

    void UpdateSlot(int i, bool on, Vector2 d, float w, float close, float k, Vector2 feetLocal, Sprite sp)
    {
        strength[i] = Mathf.Lerp(strength[i], on ? w : 0f, k);
        if (on)
        {
            dir[i] = Vector2.Lerp(dir[i], d, k).normalized;
            closeness[i] = Mathf.Lerp(closeness[i], close, k);
        }
        var r = shadows[i];
        bool show = strength[i] > 0.01f && sp != null && main.enabled;
        r.enabled = show;
        if (!show) return;

        r.sprite = sp;
        r.flipX = main.flipX;
        r.flipY = main.flipY;
        r.drawMode = main.drawMode;
        if (main.drawMode != SpriteDrawMode.Simple) r.size = main.size;
        r.sortingLayerID = main.sortingLayerID;
        r.sortingOrder = main.sortingOrder + orderOffset;
        r.color = new Color(color.r, color.g, color.b, maxAlpha * strength[i] * main.color.a);

        var p = pivots[i];
        if (flat)
        {
            // Copia del mismo tamano y giro, corrida en direccion contraria a la antorcha
            p.localPosition = Vector3.zero;
            p.localRotation = Quaternion.identity;
            p.localScale = Vector3.one;
            r.transform.localPosition = Vector3.zero;
            p.position = transform.position + (Vector3)(dir[i] * flatOffset * (0.5f + closeness[i]));
            return;
        }

        // El pivote esta en los pies; la sombra cuelga de ahi hacia "arriba" local, que se gira hacia dir
        Vector2 dd = dir[i];
        Vector3 ls = transform.lossyScale;
        if (ls.x < 0f) dd.x = -dd.x;          // personaje volteado con escala negativa
        if (ls.y < 0f) dd.y = -dd.y;
        p.localPosition = feetLocal;
        r.transform.localPosition = -(Vector3)feetLocal;
        float angle = Mathf.Atan2(dd.y, dd.x) * Mathf.Rad2Deg - 90f;
        p.rotation = Quaternion.Euler(0f, 0f, angle);
        float len = Mathf.Lerp(length.y, length.x, closeness[i]);   // antorcha cerca = sombra mas corta y marcada
        p.localScale = new Vector3(1f, len, 1f);
    }
}
