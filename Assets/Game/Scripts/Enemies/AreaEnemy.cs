using System.Collections;
using UnityEngine;

public class AreaEnemy : Enemy
{
    enum State { Chasing, Fuse }

    [Header("Bomba")]
    [Tooltip("Distancia al jugador a la que activa la bomba.")]
    [SerializeField] float triggerDistance = 1.8f;
    [Tooltip("Segundos parpadeando antes de explotar.")]
    [SerializeField] float fuseTime = 1.2f;
    [Tooltip("Intervalo del parpadeo al empezar y al final (se acelera).")]
    [SerializeField] float blinkSlow = 0.18f;
    [SerializeField] float blinkFast = 0.05f;
    [Tooltip("Radio de la explosion: todo el que este dentro muere.")]
    [SerializeField] float explosionRadius = 2.2f;
    [Tooltip("Prefab opcional de la explosion (animacion o particulas que se destruya sola).")]
    [SerializeField] GameObject explosionPrefab;
    [SerializeField] float explosionEffectLifetime = 1.5f;

    [Header("Explosion: sensacion")]
    [Tooltip("Intensidad de la vibracion de camara al explotar (0 = ninguna, 1 = maxima).")]
    [Range(0f, 1f)]
    [SerializeField] float explosionShake = 0.6f;
    [Tooltip("Segundos de pausa (hitstop) al explotar.")]
    [SerializeField] float explosionHitStop = 0.06f;
    [Tooltip("Que tan marcada es la animacion de carga (balanceo y squash & stretch) mientras se enciende la bomba.")]
    [SerializeField] float chargeIntensity = 1.5f;

    [Header("Sprites")]
    [Tooltip("Sprite mientras carga la explosion (mecha encendida). Vacio = no cambia de sprite.")]
    [SerializeField] Sprite chargingSprite;
    [Tooltip("Sprite normal. Vacio = el que ya tiene el SpriteRenderer al empezar.")]
    [SerializeField] Sprite idleSprite;

    [Header("Fuego y explosion (VFX)")]
    [Tooltip("Luz del fuego mientras arde la mecha (sube hasta este brillo).")]
    [SerializeField] float fireLightIntensity = 3.2f;
    [SerializeField] Color fireColor = new Color(1f, 0.5f, 0.15f);
    [Tooltip("Cuanto sube la luz global en la explosion (poquito).")]
    [SerializeField] float globalFlash = 0.22f;
    [SerializeField] int explosionRocks = 10;
    [Tooltip("Mancha negra de quemado en el suelo.")]
    [SerializeField] bool scorchMark = true;

    State state = State.Chasing;

    // Este enemigo mata con la explosion, no por contacto.
    protected override bool ContactKills => false;

    protected override void Awake()
    {
        base.Awake();
        if (idleSprite == null && sr != null) idleSprite = sr.sprite;
    }

    protected override void OnReset()
    {
        state = State.Chasing;
        if (sr != null && idleSprite != null) sr.sprite = idleSprite;
    }

    protected override Vector2 ComputeDesiredVelocity()
    {
        if (state == State.Fuse) return Vector2.zero;

        Vector2 toPlayer = PlayerPosition - rb.position;
        if (toPlayer.sqrMagnitude < 0.0001f) return Vector2.zero;

        FaceDirection(toPlayer);
        return Navigate(toPlayer) * moveSpeed;     // rodea rocas y paredes
    }

    protected override void Tick(float dt)
    {
        if (state != State.Chasing) return;
        if (Vector2.Distance(PlayerPosition, rb.position) <= triggerDistance) StartFuse();
    }

    // Al derrotarlo no desaparece: enciende la bomba.
    protected override void Defeat(Vector2 direction)
    {
        defeated = true;     // ya no recibe mas golpes
        NotifyDefeated();
        StartFuse();
    }

    void StartFuse()
    {
        if (state == State.Fuse) return;
        state = State.Fuse;
        RaiseWindup();
        if (sr != null && chargingSprite != null) sr.sprite = chargingSprite;
        Sfx.Play(SfxId.FuseHiss, transform.position);
        if (juice != null) juice.Play("Charge", Vector2.zero, fuseTime, chargeIntensity);   // dura lo que la mecha
        // Se prende en fuego: luz real que crece con la mecha (hace sombras a lo que este cerca)
        HitFx.ChargeLight(transform, Vector2.up * 0.2f, fireColor, fireLightIntensity, explosionRadius * 1.6f, fuseTime,
                          () => state == State.Fuse && !defeated, 0.35f);
        StartCoroutine(FuseRoutine());
    }

    IEnumerator FuseRoutine()
    {
        float t = 0f;
        float nextToggle = 0f;
        bool on = false;

        while (t < fuseTime)
        {
            if (GameIsPlaying)
            {
                t += Time.deltaTime;
                if (t >= nextToggle)
                {
                    on = !on;
                    if (flasher != null) flasher.SetFlash(on);
                    nextToggle = t + Mathf.Lerp(blinkSlow, blinkFast, Mathf.Clamp01(t / fuseTime));
                }
            }
            yield return null;
        }

        if (flasher != null) flasher.SetFlash(false);
        Explode();
    }

    void Explode()
    {
        Vector2 center = transform.position;
        Sfx.Play(SfxId.Explosion, center);

        if (explosionPrefab != null)
            Destroy(Instantiate(explosionPrefab, center, Quaternion.identity), explosionEffectLifetime);
        else
            Vfx.Play(VfxKind.Explosion, center, Vector2.zero, explosionRadius / 2.2f);   // explosion por defecto del VfxManager
        if (GameFeel.Instance != null) GameFeel.Instance.Explosion(explosionShake, explosionHitStop);
        int layer = sr != null ? sr.sortingLayerID : 0;
        int order = sr != null ? sr.sortingOrder : 0;
        ImpactFx.Explosion(center, explosionRadius, fireColor, layer, order, globalFlash, explosionRocks, scorchMark);

        foreach (var col in Physics2D.OverlapCircleAll(center, explosionRadius))
            HazardUtil.TryKillPlayer(col, center, false);

        defeated = true;
        gameObject.SetActive(false);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, triggerDistance);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
