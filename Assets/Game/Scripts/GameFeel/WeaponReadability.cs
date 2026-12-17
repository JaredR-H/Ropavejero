using UnityEngine;

/// Hace que un arma se lea bien sobre el piso:
///  - Contorno oscuro alrededor del sprite (como el de los personajes).
///  - Sombra en el suelo que la "despega" del piso.
///  - Sin efecto de la iluminacion de la sala (siempre con su color real).
///  - Estela del golpe del color del rol (turquesa = jugador, naranja = enemigo) con centro blanco brillante.
///  - Enemigos: al cargar un ataque, el arma parpadea en rojo/blanco cada vez mas rapido y suelta un destello justo antes.
/// La agregan solos WeaponVisual (jugador) y EnemyWeaponVisual (enemigos). Tambien puedes ponerla a mano en el objeto
/// del SpriteRenderer del arma para ajustar sus valores.
[DefaultExecutionOrder(200)]                     // despues de que WeaponVisual/EnemyWeaponVisual muevan el arma
[DisallowMultipleComponent]
public class WeaponReadability : MonoBehaviour
{
    [Tooltip("Marcado = arma de enemigo (colores de peligro y aviso al cargar).")]
    [SerializeField] bool isEnemy;

    [Header("Contorno")]
    [SerializeField] bool outline = true;
    [SerializeField] Color outlineColor = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    [Tooltip("Grosor del contorno en unidades del mundo.")]
    [SerializeField] float outlineWidth = 0.045f;

    [Header("Sombra en el suelo")]
    [SerializeField] bool shadow = true;
    [SerializeField] Color shadowColor = new Color(0f, 0f, 0f, 0.3f);
    [Tooltip("Desplazamiento de la sombra (unidades del mundo).")]
    [SerializeField] Vector2 shadowOffset = new Vector2(0.06f, -0.32f);
    [Tooltip("Orden de la sombra respecto al arma (negativo = debajo de los personajes).")]
    [SerializeField] int shadowOrderOffset = -10;

    [Header("Luz")]
    [Tooltip("El arma no se oscurece con la iluminacion de la sala.")]
    [SerializeField] bool ignoreLighting = true;

    [Header("Estela del golpe")]
    [Tooltip("Color de la estela (vacio/transparente = deja la que tenga la SwingTrail).")]
    [SerializeField] Color trailColor = new Color32(0x3F, 0xE0, 0xD0, 0xFF);
    [Tooltip("Linea blanca brillante en el centro de la estela.")]
    [SerializeField] bool trailWhiteCore = true;

    [Header("Aviso al cargar (enemigos)")]
    [SerializeField] bool warnOnCharge = true;
    [SerializeField] Color warnColor = new Color32(0xFF, 0x4A, 0x2E, 0xFF);
    [Tooltip("Destello (estrellita) en la punta justo antes del golpe.")]
    [SerializeField] bool warnGlint = true;

    SpriteRenderer weapon;
    SpriteRenderer[] outlines;
    SpriteRenderer shadowR, flashR;
    static readonly Vector2[] dirs =
    {
        new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
        new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f)
    };
    static Material silhouetteMat, unlitMat;

    float warnTime, warnDuration;
    bool warning, glinted;
    float flashBoost;

    /// Busca o crea el componente en el arma. Si lo crea, le pone los colores del rol.
    public static WeaponReadability For(SpriteRenderer weaponRenderer, bool enemy)
    {
        if (weaponRenderer == null) return null;
        var r = weaponRenderer.GetComponent<WeaponReadability>();
        if (r == null)
        {
            r = weaponRenderer.gameObject.AddComponent<WeaponReadability>();
            r.isEnemy = enemy;
            r.trailColor = enemy ? new Color32(0xFF, 0x9A, 0x3C, 0xFF) : new Color32(0x3F, 0xE0, 0xD0, 0xFF);
            r.Setup();
        }
        return r;
    }

    bool setUp;

    void Start() => Setup();

    void Setup()
    {
        if (setUp) return;
        weapon = GetComponent<SpriteRenderer>();
        if (weapon == null) return;
        setUp = true;

        if (ignoreLighting && UnlitMat != null) weapon.sharedMaterial = UnlitMat;

        if (outline && SilhouetteMat != null)
        {
            outlines = new SpriteRenderer[dirs.Length];
            for (int i = 0; i < dirs.Length; i++) outlines[i] = MakeCopy("Outline", outlineColor);
        }
        if (shadow && SilhouetteMat != null) shadowR = MakeCopy("Shadow", shadowColor);
        if (isEnemy && warnOnCharge && SilhouetteMat != null)
        {
            flashR = MakeCopy("Warn", Color.clear);
            flashR.enabled = false;
        }

        // Estela: color del rol + centro blanco, y detras del contorno
        var trail = GetComponent<SwingTrail>();
        if (trail != null) trail.SetLook(trailColor.a > 0.01f ? trailColor : (Color?)null, trailWhiteCore, -3);
    }

    static Material SilhouetteMat
    {
        get
        {
            if (silhouetteMat != null) return silhouetteMat;
            var sh = Shader.Find("GUI/Text Shader");          // pinta la forma del sprite de un solo color
            if (sh != null) silhouetteMat = new Material(sh) { name = "Weapon Silhouette" };
            return silhouetteMat;
        }
    }

    static Material UnlitMat
    {
        get
        {
            if (unlitMat != null) return unlitMat;
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null) unlitMat = new Material(sh) { name = "Weapon Unlit" };
            return unlitMat;
        }
    }

    SpriteRenderer MakeCopy(string label, Color c)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = SilhouetteMat;
        r.color = c;
        return r;
    }

    void LateUpdate()
    {
        if (weapon == null) return;
        Vector3 ls = transform.lossyScale;
        bool visible = weapon.enabled && weapon.sprite != null && weapon.color.a > 0.01f
                       && Mathf.Abs(ls.x) > 0.001f && Mathf.Abs(ls.y) > 0.001f;      // escala 0 (apareciendo) = nada
        float alpha = weapon.color.a;

        if (outlines != null)
        {
            for (int i = 0; i < outlines.Length; i++)
            {
                var o = outlines[i];
                Sync(o, visible, weapon.sortingOrder - 1);
                o.color = new Color(outlineColor.r, outlineColor.g, outlineColor.b, outlineColor.a * alpha);
                if (visible) o.transform.localPosition = transform.InverseTransformVector(dirs[i] * outlineWidth);
            }
        }

        if (shadowR != null)
        {
            Sync(shadowR, visible, weapon.sortingOrder + shadowOrderOffset);
            shadowR.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, shadowColor.a * alpha);
            shadowR.transform.position = transform.position + (Vector3)shadowOffset;
        }

        UpdateWarn(visible);
    }

    void Sync(SpriteRenderer r, bool visible, int order)
    {
        r.enabled = visible;
        if (!visible) return;
        r.sprite = weapon.sprite;
        r.flipX = weapon.flipX;
        r.flipY = weapon.flipY;
        r.sortingLayerID = weapon.sortingLayerID;
        r.sortingOrder = order;
    }

    // ---------- Aviso al cargar ----------
    /// El enemigo empieza a cargar: el arma parpadea cada vez mas rapido durante 'duration' segundos.
    public void Warn(float duration)
    {
        if (flashR == null) return;
        warning = true;
        glinted = false;
        warnTime = 0f;
        warnDuration = Mathf.Max(0.05f, duration);
    }

    /// Termina el aviso (golpe, cancelado o golpeado).
    public void StopWarn()
    {
        warning = false;
        flashBoost = 0f;
        if (flashR != null) flashR.enabled = false;
    }

    void UpdateWarn(bool visible)
    {
        if (flashR == null) return;
        if (!warning && flashBoost <= 0f) { flashR.enabled = false; return; }

        float a = 0f;
        Color c = warnColor;
        if (warning)
        {
            warnTime += Time.deltaTime;
            float k = Mathf.Clamp01(warnTime / warnDuration);
            float freq = Mathf.Lerp(6f, 22f, k * k);
            float wave = 0.5f + 0.5f * Mathf.Sin(warnTime * freq * Mathf.PI * 2f);
            a = Mathf.Lerp(0.15f, 0.75f, k) * wave;
            c = Color.Lerp(warnColor, Color.white, wave * k * 0.6f);

            // Destello justo antes del golpe
            if (!glinted && k >= 0.85f)
            {
                glinted = true;
                flashBoost = 1f;
                if (warnGlint) Vfx.Play(VfxKind.Stars, TipPosition(), Vector2.up, 0.55f);
            }
            if (warnTime >= warnDuration + 0.25f) warning = false;     // por si nadie llama StopWarn
        }
        if (flashBoost > 0f)
        {
            flashBoost = Mathf.MoveTowards(flashBoost, 0f, Time.deltaTime * 6f);
            a = Mathf.Max(a, flashBoost);
            c = Color.Lerp(c, Color.white, flashBoost);
        }

        Sync(flashR, visible && a > 0.01f, weapon.sortingOrder + 1);
        flashR.transform.localPosition = Vector3.zero;
        flashR.color = new Color(c.r, c.g, c.b, a);
    }

    /// Punta del arma (el sprite se dibuja apuntando a la derecha).
    public Vector2 TipPosition()
    {
        if (weapon == null || weapon.sprite == null) return transform.position;
        Bounds b = weapon.sprite.bounds;
        float x = weapon.flipX ? b.min.x : b.max.x;
        return transform.TransformPoint(new Vector3(x * 0.9f, b.center.y, 0f));
    }
}
