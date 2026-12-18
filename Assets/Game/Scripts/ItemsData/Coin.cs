using UnityEngine;

/// Una moneda en el suelo. La crea el LootManager: sale disparada en parabola girando con estela,
/// rebota, flota y cuando el jugador se acerca vuela hacia el. No necesita prefab ni collider.
public class Coin : MonoBehaviour
{
    enum Phase { Flying, Waiting, Magnet }

    int value;
    Phase phase;
    Vector3 start, land;
    float height, duration, t, delay;
    float spin;
    Vector3 baseScale;
    SpriteRenderer sr;
    TrailRenderer trail;
    Transform player;
    float magnetRadius;
    float magnetSpeed;
    float idleTime;
    static Material trailMaterial;

    public static Coin Spawn(LootManager lm, Vector2 origin, int value, int kind, Transform parent, float delay)
    {
        var go = new GameObject("Coin " + value);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = origin;
        var c = go.AddComponent<Coin>();
        c.Setup(lm, value, kind, delay);
        return c;
    }

    void Setup(LootManager lm, int v, int kind, float startDelay)
    {
        value = v;
        delay = startDelay;
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = lm.SpriteFor(kind);
        sr.sortingLayerName = lm.SortingLayer;
        sr.sortingOrder = lm.SortingOrder;
        baseScale = Vector3.one * lm.ScaleFor(kind);
        transform.localScale = baseScale;
        magnetRadius = lm.MagnetRadius;

        trail = gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.22f;
        trail.minVertexDistance = 0.03f;
        trail.widthMultiplier = 0.16f * baseScale.x / 0.4f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        Color tc = lm.TrailFor(kind);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(tc, 0f), new GradientColorKey(tc, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.sortingLayerName = lm.SortingLayer;
        trail.sortingOrder = lm.SortingOrder - 1;
        if (trailMaterial == null)
        {
            // Estela con brillo HDR (aditiva): con el Bloom se ve como una cola de luz
            var sh = Shader.Find("Ropavejero/HitGlow");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                trailMaterial = new Material(sh) { name = "Coin Trail Glow" };
                trailMaterial.SetFloat("_Intensity", 2.6f);
            }
        }
        if (trailMaterial != null) trail.sharedMaterial = trailMaterial;
        trail.widthMultiplier *= 1.5f;
        trail.time = 0.3f;

        // La moneda no se apaga en la oscuridad: material sin luz + su propia Light 2D del color de su estela
        if (ItemVisuals.Unlit != null) sr.sharedMaterial = ItemVisuals.Unlit;
        var light = HitFxManager.NewLight(transform, tc, 1.1f, 0.9f);
        if (light != null) light.transform.localPosition = Vector3.zero;

        // Vuelo en parabola hacia un punto al azar, dentro de la sala
        start = transform.position;
        Vector2 dir = Random.insideUnitCircle.normalized;
        float dist = Random.Range(lm.FlyDistance.x, lm.FlyDistance.y);
        land = ClampToRoom(start + (Vector3)(dir * dist));
        height = Random.Range(lm.FlyHeight.x, lm.FlyHeight.y);
        duration = Random.Range(lm.FlyTime.x, lm.FlyTime.y);
        spin = Random.Range(0f, 10f);
        phase = Phase.Flying;
        sr.enabled = delay <= 0f;
    }

    static Vector3 ClampToRoom(Vector3 p)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.CurrentRoom == null) return p;
        Vector2 c = gm.CurrentRoom.CameraPosition;
        Vector2 half = gm.CurrentRoom.ViewSize * 0.5f - new Vector2(1.6f, 1.4f);   // lejos de las paredes
        return new Vector3(Mathf.Clamp(p.x, c.x - half.x, c.x + half.x), Mathf.Clamp(p.y, c.y - half.y, c.y + half.y), p.z);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (delay > 0f)
        {
            delay -= dt;
            if (delay <= 0f) sr.enabled = true;
            return;
        }

        if (player == null)
        {
            var pc = PlayerInventory.Instance;
            if (pc != null) player = pc.transform;
        }

        spin += dt * (phase == Phase.Flying ? 18f : 5f);
        // "Gira" aplastando el ancho (como una moneda que da vueltas)
        float flip = Mathf.Abs(Mathf.Cos(spin));
        transform.localScale = new Vector3(baseScale.x * Mathf.Max(0.15f, flip), baseScale.y, 1f);

        switch (phase)
        {
            case Phase.Flying:
            {
                t += dt;
                float k = Mathf.Clamp01(t / duration);
                Vector3 p = Vector3.Lerp(start, land, k);
                p.y += Mathf.Sin(k * Mathf.PI) * height;
                transform.position = p;
                if (k >= 1f)
                {
                    phase = Phase.Waiting;
                    idleTime = 0f;
                    trail.emitting = false;
                    Vfx.Play(VfxKind.Dust, transform.position, Vector2.up, 0.3f);
                }
                break;
            }
            case Phase.Waiting:
            {
                idleTime += dt;
                // Rebotito y flota
                float bounce = idleTime < 0.3f ? Mathf.Sin(idleTime / 0.3f * Mathf.PI) * 0.25f : Mathf.Sin(idleTime * 3f) * 0.05f;
                transform.position = land + Vector3.up * bounce;
                if (idleTime > 0.35f && player != null && Vector2.Distance(player.position, transform.position) < magnetRadius)
                {
                    phase = Phase.Magnet;
                    magnetSpeed = 3f;
                    trail.emitting = true;
                }
                break;
            }
            case Phase.Magnet:
            {
                if (player == null) { phase = Phase.Waiting; break; }
                magnetSpeed += dt * 30f;
                Vector3 target = player.position + Vector3.up * 0.35f;
                transform.position = Vector3.MoveTowards(transform.position, target, magnetSpeed * dt);
                if (Vector2.Distance(transform.position, target) < 0.25f) Collect();
                break;
            }
        }
    }

    void Collect()
    {
        if (PlayerInventory.Instance != null) PlayerInventory.Instance.AddCoins(value);
        Sfx.Play(SfxId.CoinPickup, transform.position, 1f, value >= 10 ? 0.9f : 1.05f);
        Vfx.Play(VfxKind.Stars, transform.position, Vector2.up, 0.35f);
        Destroy(gameObject);
    }
}
