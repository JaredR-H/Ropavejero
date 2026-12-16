using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;


[RequireComponent(typeof(Collider2D))]
public class Chest : MonoBehaviour
{
    [Tooltip("Probabilidad de que el cofre EXISTA en esta partida (0.3 = 30%). 1 = siempre.")]
    [SerializeField, Range(0f, 1f)] float spawnChance = 0.3f;

    [Header("Aparicion")]
    [Tooltip("Aparece solo cuando se completa la sala. Si la sala ya esta completa (o no tiene objetivos), aparece al entrar.")]
    [SerializeField] bool appearOnRoomComplete = true;
    [Tooltip("Espera despues de completar la sala (para que no se pise con la cinematica).")]
    [SerializeField] float appearDelay = 0.5f;

    [Header("Visual")]
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Sprite closedSprite;
    [SerializeField] Sprite openSprite;
    [Tooltip("Brillito para llamar la atencion mientras esta cerrado (0 = nada).")]
    [SerializeField] float sparkleEvery = 1.6f;

    [Header("Aura (como los objetos de la tienda)")]
    [SerializeField] bool showAura = true;
    [SerializeField] Color auraColor = Color.white;
    [SerializeField] float auraSize = 2.8f;
    [SerializeField] float auraSpin = 12f;

    [Header("Al abrir")]
    [SerializeField] float openSquash = 0.35f;
    [SerializeField] float dustScale = 1f;
    [Tooltip("Desde donde salen las monedas respecto al cofre.")]
    [SerializeField] Vector2 coinOrigin = new Vector2(0f, 0.3f);

    [Header("Destello al abrir")]
    [Tooltip("Luz 2D que se enciende un momento (ilumina la sala alrededor).")]
    [SerializeField] bool openLight = true;
    [SerializeField] Color lightColor = new Color(1f, 0.93f, 0.75f);
    [SerializeField] float lightIntensity = 2.5f;
    [SerializeField] float lightRadius = 4.5f;
    [SerializeField] float flashTime = 0.7f;
    [Tooltip("Tamano del destello blanco y de los rayos que se expanden.")]
    [SerializeField] float flashSize = 4f;
    [Tooltip("Estelas de luz que salen disparadas en todas direcciones.")]
    [SerializeField] int streakCount = 10;
    [SerializeField] Color streakColor = new Color(1f, 0.95f, 0.7f);
    [SerializeField] Vector2 streakSpeed = new Vector2(4f, 7f);

    bool opened;
    bool visible = true;
    float nextSparkle;
    Vector3 baseScale;
    Collider2D col;
    Room room;
    SpriteRenderer rays, glow;
    float auraAlpha = 1f;

    void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        baseScale = spriteRenderer != null ? spriteRenderer.transform.localScale : Vector3.one;
        if (spriteRenderer != null && closedSprite != null) spriteRenderer.sprite = closedSprite;
        col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        // Se decide una sola vez al cargar el mapa si este cofre existe
        if (Random.value > spawnChance) { gameObject.SetActive(false); return; }

        BuildAura();

        room = GetComponentInParent<Room>(true);
        if (appearOnRoomComplete && room != null && !room.EncounterCompleted)
        {
            SetVisible(false);
            room.RoomCompleted += OnRoomCompleted;
        }
    }

    void OnDestroy()
    {
        if (room != null) room.RoomCompleted -= OnRoomCompleted;
    }

    void OnEnable()
    {
        // Si la sala se completo mientras estaba apagada, aparece ya
        if (!visible && room != null && room.EncounterCompleted) StartCoroutine(Appear(0.1f));
    }

    void OnRoomCompleted()
    {
        if (visible || !isActiveAndEnabled) return;
        StartCoroutine(Appear(appearDelay));
    }

    void SetVisible(bool v)
    {
        visible = v;
        if (spriteRenderer != null) spriteRenderer.enabled = v;
        if (col != null) col.enabled = v;
        if (rays != null) rays.enabled = v;
        if (glow != null) glow.enabled = v;
    }

    // Aparece con pop, polvo y sonido
    IEnumerator Appear(float delay)
    {
        if (visible) yield break;
        visible = true;              // evita aparecer dos veces
        auraAlpha = 0f;
        yield return new WaitForSeconds(delay);

        Transform v = spriteRenderer != null ? spriteRenderer.transform : transform;
        v.localScale = Vector3.zero;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (rays != null) rays.enabled = true;
        if (glow != null) glow.enabled = true;
        Vfx.Play(VfxKind.SpawnPoof, transform.position, Vector2.up, 1.1f);
        Sfx.Play(SfxId.ItemNear, transform.position);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(0.15f, Vector2.up);

        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 12f);
            float s = 1f - spring * (1f - k);
            v.localScale = new Vector3(baseScale.x * s * (1f + 0.2f * spring), baseScale.y * s * (1f - 0.2f * spring), baseScale.z);
            auraAlpha = k;
            yield return null;
        }
        v.localScale = baseScale;
        auraAlpha = 1f;
        if (col != null) col.enabled = true;     // ya se puede abrir
    }

    void BuildAura()
    {
        if (!showAura || spriteRenderer == null) return;
        glow = MakeAura("Aura Glow", ItemVisuals.Glow, spriteRenderer.sortingOrder - 2, auraSize * 0.9f);
        rays = MakeAura("Aura Rays", ItemVisuals.Rays, spriteRenderer.sortingOrder - 1, auraSize);
    }

    SpriteRenderer MakeAura(string label, Sprite sprite, int order, float size)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.position = spriteRenderer.bounds.center;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = ItemVisuals.Unlit;
        r.sortingLayerID = spriteRenderer.sortingLayerID;
        r.sortingOrder = order;
        Vector3 ls = transform.lossyScale;
        float k = size / Mathf.Max(0.01f, sprite.bounds.size.x);
        go.transform.localScale = new Vector3(k / Mathf.Max(0.01f, Mathf.Abs(ls.x)), k / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
        return r;
    }

    void Update()
    {
        if (!visible) return;

        // Aura girando y latiendo (se apaga al abrir)
        if (rays != null)
        {
            rays.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * auraSpin);
            rays.color = new Color(auraColor.r, auraColor.g, auraColor.b, 0.5f * auraAlpha);
        }
        if (glow != null)
            glow.color = new Color(auraColor.r, auraColor.g, auraColor.b, (0.3f + 0.12f * Mathf.Sin(Time.time * 3f)) * auraAlpha);
        if (opened)
        {
            auraAlpha = Mathf.MoveTowards(auraAlpha, 0f, Time.deltaTime * 1.5f);
            if (auraAlpha <= 0f && rays != null) { Destroy(rays.gameObject); Destroy(glow.gameObject); rays = glow = null; }
        }

        if (opened || sparkleEvery <= 0f) return;
        if (Time.time >= nextSparkle)
        {
            nextSparkle = Time.time + sparkleEvery * Random.Range(0.7f, 1.3f);
            Vfx.Play(VfxKind.Stars, (Vector2)transform.position + coinOrigin + Random.insideUnitCircle * 0.3f, Vector2.up, 0.35f);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (opened || !visible || other.GetComponentInParent<PlayerController>() == null) return;
        var gm = GameManager.Instance;
        if (gm != null && gm.State != GameState.Playing) return;
        StartCoroutine(Open());
    }

    IEnumerator Open()
    {
        opened = true;
        StartCoroutine(OpenFlash());
        SpawnStreaks();
        Sfx.Play(SfxId.ChestOpen, transform.position);
        if (spriteRenderer != null && openSprite != null) spriteRenderer.sprite = openSprite;
        Vfx.Play(VfxKind.Dust, transform.position, Vector2.up, dustScale);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(0.25f, Vector2.up);

        // Squash & stretch de la tapa
        Transform v = spriteRenderer != null ? spriteRenderer.transform : transform;
        float t = 0f;
        bool fired = false;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            float spring = Mathf.Exp(-t * 8f) * Mathf.Cos(t * 22f);
            v.localScale = new Vector3(baseScale.x * (1f + openSquash * spring), baseScale.y * (1f - openSquash * spring), baseScale.z);
            if (!fired && t > 0.08f)
            {
                fired = true;
                Vector2 origin = (Vector2)transform.position + coinOrigin;
                var lm = LootManager.Instance;
                ItemData item = lm != null ? lm.RollChest(origin) : null;
                if (item != null)
                {
                    // Objeto: NO sale volando; se abre y pasa directo a la animacion de objeto
                    Vfx.Play(VfxKind.Poof, origin, Vector2.up, 1f);
                    ItemReveal.Present(item, transform.position);
                }
            }
            yield return null;
        }
        v.localScale = baseScale;
    }

    // ---------- Destello: luz 2D + brillo blanco que se expande + rayos ----------
    IEnumerator OpenFlash()
    {
        Vector3 center = (Vector2)transform.position + coinOrigin;
        int layer = spriteRenderer != null ? spriteRenderer.sortingLayerID : 0;
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder : 0;

        Light2D light = null;
        if (openLight)
        {
            var lg = new GameObject("Chest Light");
            lg.transform.position = center;
            light = lg.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = lightColor;
            light.intensity = 0f;
            light.pointLightInnerRadius = lightRadius * 0.2f;
            light.pointLightOuterRadius = lightRadius;
        }

        SpriteRenderer flash = MakeFx("Chest Flash", ItemVisuals.Glow, center, layer, order + 2);
        SpriteRenderer burst = MakeFx("Chest Rays", ItemVisuals.Rays, center, layer, order + 1);
        float spin = Random.Range(-40f, 40f);

        float t = 0f;
        while (t < flashTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / flashTime);
            float up = k < 0.12f ? k / 0.12f : 1f - (k - 0.12f) / 0.88f;     // sube rapido, baja lento
            float outK = 1f - (1f - k) * (1f - k);

            if (light != null) light.intensity = lightIntensity * up;
            if (flash != null)
            {
                flash.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, flashSize, outK) / ItemVisuals.Glow.bounds.size.x;
                flash.color = new Color(1f, 1f, 1f, 0.9f * up);
            }
            if (burst != null)
            {
                burst.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, flashSize * 1.4f, outK) / ItemVisuals.Rays.bounds.size.x;
                burst.transform.rotation = Quaternion.Euler(0f, 0f, spin * t * 4f);
                burst.color = new Color(lightColor.r, lightColor.g, lightColor.b, 0.8f * (1f - k));
            }
            yield return null;
        }
        if (light != null) Destroy(light.gameObject);
        if (flash != null) Destroy(flash.gameObject);
        if (burst != null) Destroy(burst.gameObject);
    }

    SpriteRenderer MakeFx(string label, Sprite sprite, Vector3 pos, int layer, int order)
    {
        var go = new GameObject(label);
        go.transform.position = pos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = ItemVisuals.Unlit;
        r.sortingLayerID = layer;
        r.sortingOrder = order;
        r.color = new Color(1f, 1f, 1f, 0f);
        return r;
    }

    // ---------- Estelas de luz disparadas en todas direcciones ----------
    static Material streakMat;

    void SpawnStreaks()
    {
        if (streakCount <= 0) return;
        if (streakMat == null && ItemVisuals.Unlit != null) streakMat = new Material(ItemVisuals.Unlit);
        Vector2 center = (Vector2)transform.position + coinOrigin;
        int layer = spriteRenderer != null ? spriteRenderer.sortingLayerID : 0;
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder + 1 : 1;
        for (int i = 0; i < streakCount; i++)
        {
            float ang = (i + Random.Range(-0.35f, 0.35f)) / streakCount * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.75f + 0.35f).normalized;   // un poco mas hacia arriba
            StartCoroutine(Streak(center, dir * Random.Range(streakSpeed.x, streakSpeed.y), layer, order));
        }
    }

    IEnumerator Streak(Vector2 from, Vector2 vel, int layer, int order)
    {
        var go = new GameObject("Chest Streak");
        go.transform.position = from;
        var head = go.AddComponent<SpriteRenderer>();
        head.sprite = ItemVisuals.Dot;
        head.sharedMaterial = ItemVisuals.Unlit;
        head.sortingLayerID = layer;
        head.sortingOrder = order;
        head.color = Color.white;
        float size = Random.Range(0.12f, 0.2f);
        go.transform.localScale = Vector3.one * size / ItemVisuals.Dot.bounds.size.x;

        var tr = go.AddComponent<TrailRenderer>();
        tr.time = 0.3f;
        tr.minVertexDistance = 0.02f;
        tr.widthMultiplier = size;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(streakColor, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.sortingLayerID = layer;
        tr.sortingOrder = order - 1;
        if (streakMat != null) tr.sharedMaterial = streakMat;

        float life = Random.Range(0.45f, 0.7f), t = 0f;
        while (t < life)
        {
            float dt = Time.deltaTime;
            t += dt;
            vel += Vector2.down * 9f * dt;           // cae en parabola
            vel *= 1f - Mathf.Clamp01(dt * 1.5f);
            go.transform.position += (Vector3)(vel * dt);
            float k = t / life;
            head.color = new Color(1f, 1f, 1f, 1f - k);
            go.transform.localScale = Vector3.one * size * (1f - k * 0.6f) / ItemVisuals.Dot.bounds.size.x;
            yield return null;
        }
        tr.emitting = false;
        head.enabled = false;
        yield return new WaitForSeconds(tr.time);
        Destroy(go);
    }
}