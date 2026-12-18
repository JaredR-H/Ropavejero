using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Emisor de flechas pegado a una pared. Cambia al sprite de aviso ('telegraphTime') antes de disparar.
public class ArrowTrap : MonoBehaviour, IResettable
{
    [SerializeField] Arrow arrowPrefab;
    [SerializeField] Transform spawnPoint;                 // hijo, ~0.8 unidades DENTRO de la sala
    [SerializeField] Vector2 direction = Vector2.right;    // (1,0) (-1,0) (0,1) (0,-1)
    [SerializeField] float arrowSpeed = 7f;
    [SerializeField] float startDelay = 1f;                // cámbialo por emisor para desfasarlos
    [SerializeField] float interval = 2.5f;
    [SerializeField] float telegraphTime = 0.5f;
    [SerializeField] SpriteRenderer emitterRenderer;
    [Tooltip("Tamano de la nube de polvo al disparar (0 = sin polvo).")]
    [SerializeField] float fireDustScale = 0.6f;

    [Header("Sprites del emisor (vacío = sprite del SpriteRenderer)")]
    [SerializeField] Sprite idleSprite;
    [SerializeField] Sprite telegraphSprite;               // se muestra justo antes de disparar

    [Header("Sprites segun la direccion (si los pones, mandan sobre los de arriba)")]
    [Tooltip("Dispara hacia ABAJO (Y = -1): esta en la pared de arriba, se ve de frente.")]
    [SerializeField] Sprite frontSprite;
    [SerializeField] Sprite frontTelegraph;
    [Tooltip("Dispara hacia ARRIBA (Y = 1): esta en la pared de abajo, se ve de espaldas.")]
    [SerializeField] Sprite backSprite;
    [SerializeField] Sprite backTelegraph;
    [Tooltip("Dispara hacia la DERECHA (X = 1). Hacia la izquierda (X = -1) se usa el mismo volteado.")]
    [SerializeField] Sprite sideSprite;
    [SerializeField] Sprite sideTelegraph;
    [Tooltip("Marcalo si el dibujo de lado mira hacia la IZQUIERDA en vez de la derecha.")]
    [SerializeField] bool sideArtFacesLeft = false;

    [Header("Aviso: ojos rojos + 'chin'")]
    [Tooltip("Antes de disparar, los ojos brillan en rojo (con luz) y suena un 'chin'.")]
    [SerializeField] bool eyeWarning = true;
    [SerializeField] Color eyeColor = new Color(1f, 0.15f, 0.1f);
    [SerializeField] float eyeGlowSize = 0.35f;
    [SerializeField] float eyeLight = 1.6f;
    [Tooltip("Posicion de los ojos en cada vista: 0..1 desde la esquina inferior izquierda del dibujo (mirando a la derecha en la de lado).")]
    [SerializeField] Vector2[] frontEyes = { new Vector2(0.37f, 0.42f), new Vector2(0.63f, 0.42f) };
    [SerializeField] Vector2[] sideEyes = { new Vector2(0.62f, 0.45f) };
    [Tooltip("De espaldas no se ven los ojos: brilla este punto (vacio = el centro).")]
    [SerializeField] Vector2[] backEyes = { new Vector2(0.5f, 0.45f) };
    [SerializeField] bool warnSound = true;
    [SerializeField] SfxId warnSfx = SfxId.TrapWarn;

    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    readonly List<SpriteRenderer> eyeGlows = new List<SpriteRenderer>();
    MaterialPropertyBlock mpb;

    Sprite idleNow, telegraphNow;

    readonly List<Arrow> liveArrows = new List<Arrow>();
    Coroutine loop;
    SpriteSwapper swapper;

    void Awake()
    {
        if (emitterRenderer == null) emitterRenderer = GetComponent<SpriteRenderer>();
        ApplyDirectionSprites();
        swapper = new SpriteSwapper(emitterRenderer);
    }

    /// Elige el sprite (y el volteo) segun hacia donde dispara.
    void ApplyDirectionSprites()
    {
        idleNow = idleSprite;
        telegraphNow = telegraphSprite;
        if (emitterRenderer == null) return;

        Vector2 d = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        Sprite idle = null, tele = null;
        bool flip = false;
        if (Mathf.Abs(d.y) >= Mathf.Abs(d.x))
        {
            if (d.y < 0f) { idle = frontSprite; tele = frontTelegraph; }     // dispara hacia abajo
            else { idle = backSprite; tele = backTelegraph; }                 // dispara hacia arriba
        }
        else
        {
            idle = sideSprite;
            tele = sideTelegraph;
            flip = (d.x < 0f) != sideArtFacesLeft;                            // izquierda = volteado
        }
        if (idle == null) return;                                             // sin sprites por direccion: como antes

        idleNow = idle;
        telegraphNow = tele != null ? tele : idle;
        emitterRenderer.sprite = idle;
        emitterRenderer.flipX = flip;
    }

#if UNITY_EDITOR
    // En el editor se ve el sprite correcto apenas cambias la direccion (sin darle Play)
    void OnValidate()
    {
        if (Application.isPlaying) return;
        if (emitterRenderer == null) emitterRenderer = GetComponent<SpriteRenderer>();
        ApplyDirectionSprites();
    }
#endif

    void OnEnable() => ResetState();

    public void ResetState()
    {
        StopAllCoroutines();
        HideEyes();
        loop = null;

        foreach (var a in liveArrows)
            if (a != null) Destroy(a.gameObject);
        liveArrows.Clear();

        if (swapper != null) swapper.Show(idleNow);
        if (isActiveAndEnabled) loop = StartCoroutine(Loop());
    }

    IEnumerator Loop()
    {
        yield return new WaitForSeconds(startDelay);
        while (true)
        {
            swapper.Show(telegraphNow);
            if (eyeWarning) StartCoroutine(EyeWarning(telegraphTime));
            yield return new WaitForSeconds(telegraphTime);
            HideEyes();
            Fire();
            swapper.Show(idleNow);
            yield return new WaitForSeconds(interval);
        }
    }

    // ---------- Aviso: ojos rojos ----------
    Vector2[] CurrentEyes()
    {
        Vector2 d = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        if (Mathf.Abs(d.y) >= Mathf.Abs(d.x)) return d.y < 0f ? frontEyes : backEyes;
        return sideEyes;
    }

    Vector3 EyeWorld(Vector2 uv)
    {
        Bounds b = emitterRenderer.bounds;
        if (emitterRenderer.flipX) uv.x = 1f - uv.x;
        return new Vector3(b.min.x + uv.x * b.size.x, b.min.y + uv.y * b.size.y, 0f);
    }

    IEnumerator EyeWarning(float time)
    {
        if (emitterRenderer == null) yield break;
        var eyes = CurrentEyes();
        if (eyes == null || eyes.Length == 0) eyes = new[] { new Vector2(0.5f, 0.5f) };
        if (mpb == null) mpb = new MaterialPropertyBlock();
        while (eyeGlows.Count < eyes.Length)
        {
            var go = new GameObject("Ojo (aviso)");
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = ItemVisuals.Glow;
            r.sharedMaterial = HitFx.GlowMaterial;
            eyeGlows.Add(r);
        }

        if (warnSound) Sfx.Play(warnSfx, transform.position);
        Vector3 center = Vector3.zero;
        for (int i = 0; i < eyes.Length; i++)
        {
            Vector3 p = EyeWorld(eyes[i]);
            center += p;
            HitFx.Twinkle(p, eyeGlowSize * 1.4f, eyeColor);                 // destello "chin"
        }
        center /= eyes.Length;
        if (eyeLight > 0f)
            HitFx.ChargeLight(transform, center - transform.position, eyeColor, eyeLight, 1.6f, time, null, 0.15f);

        float gw = Mathf.Max(0.01f, ItemVisuals.Glow.bounds.size.x);
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 30f);
            for (int i = 0; i < eyes.Length; i++)
            {
                var r = eyeGlows[i];
                r.enabled = true;
                r.transform.position = EyeWorld(eyes[i]);
                r.transform.localScale = Vector3.one / Mathf.Max(0.001f, transform.lossyScale.x) * eyeGlowSize / gw * (0.6f + 0.6f * k);
                r.sortingLayerID = emitterRenderer.sortingLayerID;
                r.sortingOrder = emitterRenderer.sortingOrder + 2;
                r.color = new Color(eyeColor.r, eyeColor.g, eyeColor.b, Mathf.Min(1f, 0.4f + k));
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(IntensityId, (1.2f + 2.2f * k) * pulse);
                r.SetPropertyBlock(mpb);
            }
            yield return null;
        }
    }

    void HideEyes()
    {
        foreach (var r in eyeGlows) if (r != null) r.enabled = false;
    }

    void Fire()
    {
        liveArrows.RemoveAll(a => a == null);
        // Se instancia bajo el mismo padre que el emisor (p. ej. "Traps"), así se desactiva junto con la sala.
        var arrow = Instantiate(arrowPrefab, spawnPoint.position, Quaternion.identity, transform.parent);
        arrow.Launch(direction, arrowSpeed);
        liveArrows.Add(arrow);
        if (fireDustScale > 0f) Vfx.Play(VfxKind.Dust, spawnPoint.position, direction, fireDustScale);
        Sfx.Play(SfxId.ArrowFire, spawnPoint.position);
    }

    void OnDrawGizmosSelected()
    {
        if (spawnPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawRay(spawnPoint.position, (Vector3)direction.normalized * 4f);
    }
}
