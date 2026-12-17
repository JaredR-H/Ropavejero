using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum FacingDirection { Down, Up, Left, Right }

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] float moveSpeed = 5f;

    [Header("Suavizado del movimiento (arranque y frenado)")]
    [Tooltip("Segundos para llegar a la velocidad maxima desde quieto. 0 = instantaneo (como antes).")]
    [SerializeField, Min(0f)] float accelerationTime = 0.08f;
    [Tooltip("Segundos para frenar hasta quedar quieto al soltar las teclas (el 'deslice').")]
    [SerializeField, Min(0f)] float decelerationTime = 0.14f;
    [Tooltip("Al cambiar a la direccion contraria, frena este multiplo mas rapido (para que no se sienta resbaloso).")]
    [SerializeField, Min(1f)] float turnBoost = 2f;
    [Tooltip("Al terminar el dash conserva un poco de impulso y frena suave en vez de pararse en seco.")]
    [SerializeField] bool dashKeepsMomentum = true;

    [Header("Dash (Espacio)")]
    [SerializeField] float dashSpeed = 16f;
    [SerializeField] float dashDuration = 0.14f;
    [SerializeField] float dashCooldown = 0.45f;
    [Tooltip("Marcado: durante el dash no te matan. Desmarcado: el dash solo te mueve rapido.")]
    [SerializeField] bool dashIsInvulnerable = false;
    [Tooltip("Opcional: TrailRenderer que solo emite durante el dash.")]
    [SerializeField] TrailRenderer dashTrail;
    [Tooltip("Tamano de la nube de polvo al empezar el dash (0 = sin polvo).")]
    [SerializeField] float dashDustScale = 1.1f;
    [Tooltip("Donde salen las particulas de polvo respecto al pivote (normalmente los pies).")]
    [SerializeField] Vector2 feetOffset = new Vector2(0f, -0.05f);

    [Header("Salto falso (C) (solo visual + inmune a trampas del suelo)")]
    [SerializeField] float jumpDuration = 0.45f;
    [SerializeField] float jumpHeight = 0.9f;
    [SerializeField] float airSpeedMultiplier = 1.15f;

    [Header("Orientacion")]
    [Tooltip("Marcado: el personaje mira hacia el mouse. Desmarcado: mira hacia donde camina.")]
    [SerializeField] bool facingFollowsMouse = true;

    [Header("Empuje (knockback)")]
    [Tooltip("Cuanto tarda en frenarse un empuje (unidades/segundo al cuadrado).")]
    [SerializeField] float knockbackDecay = 28f;

    [Header("Visual")]
    [SerializeField] Transform visual;              // hijo "Visual": es lo que sube al saltar
    [SerializeField] SpriteRenderer visualRenderer;
    [SerializeField] Transform shadow;              // hijo "Shadow": se queda en el suelo
    [Tooltip("Opcional: JuiceAnimator (squash & stretch y balanceo). Si esta vacio se busca en los hijos.")]
    [SerializeField] JuiceAnimator juice;

    [Header("Sprites estaticos (solo se usan si NO hay Animator)")]
    [SerializeField] Sprite spriteFront;
    [SerializeField] Sprite spriteBack;
    [SerializeField] Sprite spriteSide;             // dibujado mirando a la DERECHA (se voltea con flipX)

    Rigidbody2D rb;
    PlayerAim aim;
    Vector2 moveInput;
    Vector2 knockVelocity;
    Vector2 moveVelocity;        // velocidad de caminar suavizada
    bool held;                   // atrapado (por ejemplo, en el saco del Ropavejero)
    Vector2 heldPosition;
    bool inputBeforeHold = true;
    Vector2 dashDir;
    float dashTimeLeft;
    float dashCooldownTimer;
    bool inputEnabled = true;
    bool usesAnimator;
    Vector3 visualBasePos;
    Vector3 shadowBaseScale = Vector3.one;
    Coroutine jumpRoutine;

    public FacingDirection Facing { get; private set; } = FacingDirection.Down;
    public bool IsAirborne { get; private set; }
    public bool IsDashing { get; private set; }
    /// Aviso para el tutorial: el jugador acaba de hacer dash.
    public static event System.Action AnyDash;
    public bool IsHeld => held;
    public bool IsInvulnerable => IsDashing && dashIsInvulnerable;
    public JuiceAnimator Juice => juice;
    public float SpeedMultiplier { get; set; } = 1f;

    // ---- Mejoras de objetos (las pone PlayerInventory) ----
    /// Multiplica la velocidad al caminar (1 = normal).
    public float StatMoveMultiplier { get; set; } = 1f;
    /// Multiplica la distancia del dash (1 = normal).
    public float StatDashDistance { get; set; } = 1f;
    /// Multiplica la espera entre dashes (0.7 = 30% menos espera).
    public float StatDashCooldown { get; set; } = 1f;
    /// Segundos extra de invulnerabilidad al hacer dash (0 = nada).
    public float StatDashInvulnerability { get; set; } = 0f;
    public Vector2 LastMoveDirection { get; private set; } = Vector2.down;

    /// true si el jugador realmente se esta desplazando (no cuenta empujar contra una pared).
    public bool IsMoving => moveInput.sqrMagnitude > 0.01f && rb != null && rb.linearVelocity.sqrMagnitude > 0.05f;

    /// Valor del parametro "Direction" del Animator: 0 = frente, 1 = espalda, 2 = perfil (izquierda y derecha).
    public int AnimDirection
    {
        get
        {
            switch (Facing)
            {
                case FacingDirection.Up: return 1;
                case FacingDirection.Left:
                case FacingDirection.Right: return 2;
                default: return 0;
            }
        }
    }

    public Vector2 FacingVector
    {
        get
        {
            switch (Facing)
            {
                case FacingDirection.Up: return Vector2.up;
                case FacingDirection.Left: return Vector2.left;
                case FacingDirection.Right: return Vector2.right;
                default: return Vector2.down;
            }
        }
    }

    // ---------- Aturdido (grito del jefe) ----------
    float stunTimer;
    float nextStunStars;
    public bool IsStunned => stunTimer > 0f;

    /// Deja al jugador sin poder moverse ni atacar unos segundos, con estrellitas sobre la cabeza.
    public void Stun(float seconds)
    {
        if (seconds <= 0f) return;
        stunTimer = Mathf.Max(stunTimer, seconds);
        moveInput = Vector2.zero;
        nextStunStars = 0f;
    }

    void TickStun()
    {
        stunTimer -= Time.deltaTime;
        moveInput = Vector2.zero;
        if (Time.time >= nextStunStars)
        {
            nextStunStars = Time.time + 0.3f;
            float top = visualRenderer != null ? visualRenderer.bounds.max.y : transform.position.y + 1f;
            Vfx.Play(VfxKind.Stars, new Vector2(transform.position.x, top + 0.1f), Vector2.up, 0.45f);
        }
        if (juice != null) juice.SetOverlay(Mathf.Sin(Time.time * 30f) * 6f, 0f, Vector2.zero);
        if (stunTimer <= 0f && juice != null) juice.ClearOverlay();
    }

    public bool InputEnabled
    {
        get => inputEnabled;
        set
        {
            inputEnabled = value;
            if (!value)
            {
                moveInput = Vector2.zero;
                moveVelocity = Vector2.zero;
                EndDash();
                if (rb != null) rb.linearVelocity = Vector2.zero;
            }
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        aim = GetComponent<PlayerAim>();
        if (visual != null) visualBasePos = visual.localPosition;
        if (shadow != null) shadowBaseScale = shadow.localScale;
        usesAnimator = GetComponentInChildren<Animator>(true) != null;
        if (juice == null) juice = GetComponentInChildren<JuiceAnimator>(true);
        if (dashTrail != null) dashTrail.emitting = false;
    }

    void Start() => ApplyFacingSprite();

    void Update()
    {
        if (juice != null) juice.SetMove(inputEnabled && (IsDashing || IsMoving) ? 1f : 0f);

        if (stunTimer > 0f) { TickStun(); return; }
        if (!inputEnabled) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
        moveInput = new Vector2(x, y).normalized;
        if (moveInput.sqrMagnitude > 0.01f) LastMoveDirection = moveInput;

        if (facingFollowsMouse && aim != null) UpdateFacing(aim.Direction);
        else UpdateFacing(moveInput);

        if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;

        if (kb.spaceKey.wasPressedThisFrame) TryDash();

        if (kb.cKey.wasPressedThisFrame && !IsAirborne && !IsDashing)
            jumpRoutine = StartCoroutine(JumpRoutine());
    }

    void FixedUpdate()
    {
        // Atrapado: se queda clavado en el sitio, sin moverse ni ser empujado
        if (held)
        {
            rb.position = heldPosition;
            rb.linearVelocity = Vector2.zero;
            knockVelocity = Vector2.zero;
            moveVelocity = Vector2.zero;
            return;
        }

        Vector2 velocity;

        if (IsDashing)
        {
            velocity = dashDir * dashSpeed * StatDashDistance;
            dashTimeLeft -= Time.fixedDeltaTime;
            if (dashTimeLeft <= 0f) EndDash(dashKeepsMomentum);
        }
        else
        {
            float speed = moveSpeed * SpeedMultiplier * StatMoveMultiplier * (IsAirborne ? airSpeedMultiplier : 1f);
            Vector2 target = moveInput * speed;

            // Acelera y frena con suavidad en vez de cambiar de velocidad de golpe
            float rate;
            if (target.sqrMagnitude > 0.0001f)
            {
                bool reversing = moveVelocity.sqrMagnitude > 0.01f && Vector2.Dot(moveVelocity.normalized, target.normalized) < 0f;
                rate = accelerationTime <= 0f ? float.PositiveInfinity
                     : Mathf.Max(speed, 0.01f) / accelerationTime * (reversing ? turnBoost : 1f);
            }
            else
            {
                rate = decelerationTime <= 0f ? float.PositiveInfinity
                     : Mathf.Max(moveSpeed, moveVelocity.magnitude) / decelerationTime;
            }
            moveVelocity = float.IsPositiveInfinity(rate) ? target : Vector2.MoveTowards(moveVelocity, target, rate * Time.fixedDeltaTime);
            velocity = moveVelocity;
        }

        knockVelocity = Vector2.MoveTowards(knockVelocity, Vector2.zero, knockbackDecay * Time.fixedDeltaTime);
        rb.linearVelocity = velocity + knockVelocity;
    }

    // ---------- Dash ----------
    /// Tutorial: deja el dash listo para usarse YA (corta un dash en curso y quita la espera).
    /// En camara lenta la espera del dash duraria muchisimo en tiempo real.
    public void ReadyDash()
    {
        if (IsDashing) EndDash(false);
        dashCooldownTimer = 0f;
    }

    void TryDash()
    {
        if (IsDashing || dashCooldownTimer > 0f) return;

        Vector2 dir = moveInput.sqrMagnitude > 0.01f ? moveInput : (aim != null ? aim.Direction : FacingVector);
        dashDir = dir.normalized;
        dashTimeLeft = dashDuration;
        dashCooldownTimer = dashCooldown * StatDashCooldown;
        IsDashing = true;
        if (StatDashInvulnerability > 0f)
        {
            var h = GetComponent<PlayerHealth>();
            if (h != null) h.GrantInvulnerability(dashDuration + StatDashInvulnerability);
        }
        if (dashTrail != null) dashTrail.emitting = true;
        if (dashDustScale > 0f) Vfx.Play(VfxKind.Dust, rb.position + feetOffset, -dashDir, dashDustScale);
        Sfx.Play(SfxId.Dash, rb.position);
        AnyDash?.Invoke();
        if (juice != null) juice.Play("Dash", dashDir);     // estiramiento pronunciado en la direccion del dash
    }

    void EndDash(bool keepMomentum = false)
    {
        // Sale del dash a velocidad de caminar en la misma direccion, y desde ahi frena suave
        if (keepMomentum && IsDashing) moveVelocity = dashDir * moveSpeed * SpeedMultiplier;
        IsDashing = false;
        if (dashTrail != null) dashTrail.emitting = false;
    }

    // ---------- Empuje ----------
    /// Empuja al jugador en la direccion dada. El empuje se frena solo (Knockback Decay).
    public void ApplyKnockback(Vector2 direction, float force)
    {
        EndDash();
        knockVelocity = direction.normalized * force;
    }

    // ---------- Orientacion ----------
    void UpdateFacing(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.01f) return;

        FacingDirection newFacing;
        if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
            newFacing = dir.x > 0f ? FacingDirection.Right : FacingDirection.Left;
        else
            newFacing = dir.y > 0f ? FacingDirection.Up : FacingDirection.Down;

        if (newFacing == Facing) return;
        Facing = newFacing;
        ApplyFacingSprite();
    }

    void ApplyFacingSprite()
    {
        if (visualRenderer == null) return;

        // El volteo siempre lo hace este script: las animaciones solo cambian el sprite.
        visualRenderer.flipX = Facing == FacingDirection.Left;
        if (usesAnimator) return;

        switch (Facing)
        {
            case FacingDirection.Down:
                if (spriteFront != null) visualRenderer.sprite = spriteFront;
                break;
            case FacingDirection.Up:
                if (spriteBack != null) visualRenderer.sprite = spriteBack;
                break;
            default:   // Left y Right
                if (spriteSide != null) visualRenderer.sprite = spriteSide;
                break;
        }
    }

    // ---------- Salto falso ----------
    IEnumerator JumpRoutine()
    {
        IsAirborne = true;
        float t = 0f;
        while (t < jumpDuration)
        {
            t += Time.deltaTime;
            float n = Mathf.Clamp01(t / jumpDuration);
            float k = 4f * n * (1f - n);                       // parabola 0 -> 1 -> 0
            if (visual != null) visual.localPosition = visualBasePos + Vector3.up * (k * jumpHeight);
            if (shadow != null) shadow.localScale = shadowBaseScale * (1f - 0.3f * k);
            yield return null;
        }
        ResetVisualOffsets();
        IsAirborne = false;
        jumpRoutine = null;
    }

    void ResetVisualOffsets()
    {
        if (visual != null) visual.localPosition = visualBasePos;
        if (shadow != null) shadow.localScale = shadowBaseScale;
    }

    // ---------- Atrapado ----------
    /// Deja al jugador quieto en 'position' sin control (true) o lo suelta y le devuelve el control (false).
    public void Hold(bool value, Vector2 position = default)
    {
        if (value)
        {
            if (!held) inputBeforeHold = inputEnabled;
            held = true;
            heldPosition = position;
            InputEnabled = false;
            rb.position = position;
            transform.position = position;
        }
        else if (held)
        {
            held = false;
            InputEnabled = inputBeforeHold;
        }
    }

    // ---------- Reaparicion ----------
    public void TeleportTo(Vector2 position)
    {
        held = false;
        if (jumpRoutine != null) StopCoroutine(jumpRoutine);
        jumpRoutine = null;
        IsAirborne = false;
        EndDash();
        knockVelocity = Vector2.zero;
        moveVelocity = Vector2.zero;
        ResetVisualOffsets();
        if (juice != null) juice.StopAll();

        rb.linearVelocity = Vector2.zero;
        rb.position = position;
        transform.position = position;

        Facing = FacingDirection.Down;
        ApplyFacingSprite();
    }
}
