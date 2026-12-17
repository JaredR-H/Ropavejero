using System.Collections;
using UnityEngine;

/// El arma como objeto que se recoge (Tutorial, sala 3). Es un OBJETIVO de la sala: las puertas no se abren
/// hasta recogerla, aunque el puzzle ya este resuelto.
/// Al tocarla: zoom cinematico al arma, el arma flota girando con squash & stretch y estrellas, aparece el icono
/// en el HUD y el jugador la recibe. Despues la sala se completa (se abren las puertas).
/// Necesita un Collider2D con 'Is Trigger'.
[RequireComponent(typeof(Collider2D))]
public class WeaponPickup : MonoBehaviour, IRoomObjective
{
    [Tooltip("El sprite del arma en el suelo (hijo). Vacio = el SpriteRenderer de este objeto.")]
    [SerializeField] SpriteRenderer visual;

    [Header("En el suelo")]
    [SerializeField] float bobHeight = 0.12f;
    [SerializeField] float bobSpeed = 2.2f;
    [Tooltip("Estrellitas cada cierto tiempo para llamar la atencion (0 = ninguna).")]
    [SerializeField] float sparkleEvery = 1.2f;

    [Header("Animacion de objeto (la misma de los objetos)")]
    [Tooltip("ItemData del arma (Assets/Game/Items/arma). Si lo asignas y hay ItemReveal en el Canvas, se usa la animacion de objeto " +
             "(pantalla oscura, silueta, rayos, nombre y descripcion). Vacio = la animacion vieja de abajo.")]
    [SerializeField] ItemData weaponItem;

    [Header("Animacion vieja (si no hay Weapon Item)")]
    [SerializeField, Range(0.3f, 1f)] float zoom = 0.5f;
    [Tooltip("Cuanto sube flotando sobre la cabeza del jugador.")]
    [SerializeField] float riseHeight = 1.2f;
    [SerializeField] float riseTime = 0.6f;
    [Tooltip("Segundos que se queda arriba girando antes de pasar al jugador.")]
    [SerializeField] float holdTime = 1.1f;
    [SerializeField] float spinSpeed = 540f;
    [Tooltip("Texto corto que aparece mientras flota (vacio = nada).")]
    [SerializeField] string pickupText = "¡Machete!";

    public bool IsDone { get; private set; }

    Room room;
    Vector3 basePos;
    Vector3 baseScale;
    float nextSparkle;
    bool collecting;

    void Awake()
    {
        room = GetComponentInParent<Room>();
        if (visual == null) visual = GetComponent<SpriteRenderer>();
        if (visual != null)
        {
            basePos = visual.transform.localPosition;
            baseScale = visual.transform.localScale;
        }
        var c = GetComponent<Collider2D>();
        if (c != null) c.isTrigger = true;
    }

    /// IRoomObjective: no hace nada al entrar, solo espera a ser recogida.
    public void Begin() { }

    void Update()
    {
        if (IsDone || collecting || visual == null) return;
        visual.transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        if (sparkleEvery > 0f && Time.time >= nextSparkle)
        {
            nextSparkle = Time.time + sparkleEvery;
            Vfx.Play(VfxKind.Stars, visual.transform.position, Vector2.up, 0.6f);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (IsDone || collecting) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;
        var gm = GameManager.Instance;
        if (gm != null && gm.State != GameState.Playing) return;
        if (weaponItem != null) StartCoroutine(CollectWithReveal(player));
        else StartCoroutine(Collect(player));
    }

    IEnumerator CollectWithReveal(PlayerController player)
    {
        collecting = true;
        Sfx.Play(SfxId.Collect, transform.position);
        Vector3 pos = visual != null ? visual.transform.position : transform.position;
        if (visual != null) visual.enabled = false;
        Vfx.Play(VfxKind.Poof, pos, Vector2.up, 1f);

        // Muestra la animacion (no la agrega al inventario: el arma no es un objeto con mejoras)
        var hudIcon = FindFirstObjectByType<WeaponHudIcon>();      // vuela hasta el icono del arma del HUD
        ItemReveal.Present(weaponItem, pos, false, hudIcon != null ? (RectTransform)hudIcon.transform : null);
        yield return null;
        while (ItemReveal.Busy) yield return null;

        // Al cerrar: el arma pasa al jugador y aparece el icono del HUD con su pop
        var attack = player.GetComponent<PlayerAttack>();
        if (attack != null) attack.UnlockWeapon();
        Vfx.Play(VfxKind.Stars, player.transform.position, Vector2.up, 1.2f);
        IsDone = true;

        yield return new WaitForSecondsRealtime(0.3f);
        if (room != null) room.ObjectiveCompleted(this);
        collecting = false;
    }

    IEnumerator Collect(PlayerController player)
    {
        collecting = true;
        Sfx.Play(SfxId.Collect, transform.position);

        var cinematic = RoomCompleteCinematic.Instance;
        Vector3 headPos = player.transform.position + Vector3.up * riseHeight;
        bool focused = cinematic != null && cinematic.BeginFocus(headPos, zoom, 0.2f, 0.06f);
        if (!focused) player.InputEnabled = false;

        // Sube hasta encima de la cabeza del jugador, girando
        Transform v = visual != null ? visual.transform : transform;
        Vector3 from = v.position;
        float t = 0f;
        while (t < riseTime)
        {
            t += Step();
            float k = Mathf.Clamp01(t / riseTime);
            float e = 1f - (1f - k) * (1f - k);
            v.position = Vector3.Lerp(from, headPos, e);
            v.localRotation = Quaternion.Euler(0f, 0f, e * 360f);
            v.localScale = baseScale * (1f + 0.6f * e);
            yield return null;
        }

        // Arriba: brilla, gira y hace squash & stretch
        Vfx.Play(VfxKind.Poof, headPos, Vector2.up, 1f);
        Sfx.Play(SfxId.ChargeReady, headPos);
        if (TutorialUI.Instance != null && !string.IsNullOrEmpty(pickupText)) TutorialUI.Instance.Toast(pickupText);

        t = 0f;
        float nextStars = 0f;
        while (t < holdTime)
        {
            float dt = Step();
            t += dt;
            float spring = Mathf.Exp(-t * 4f) * Mathf.Cos(t * 14f);
            v.localScale = new Vector3(baseScale.x * 1.6f * (1f + 0.25f * spring), baseScale.y * 1.6f * (1f - 0.25f * spring), 1f);
            v.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 6f) * 12f);
            nextStars -= dt;
            if (nextStars <= 0f)
            {
                nextStars = 0.3f;
                Vfx.Play(VfxKind.Stars, headPos, Vector2.up, 0.8f);
            }
            yield return null;
        }

        // Pasa al jugador
        t = 0f;
        Vector3 top = v.position;
        while (t < 0.25f)
        {
            t += Step();
            float k = Mathf.Clamp01(t / 0.25f);
            v.position = Vector3.Lerp(top, player.transform.position, k * k);
            v.localScale = baseScale * Mathf.Lerp(1.6f, 0.2f, k);
            yield return null;
        }
        if (visual != null) visual.enabled = false;
        Vfx.Play(VfxKind.Stars, player.transform.position, Vector2.up, 1.2f);

        var attack = player.GetComponent<PlayerAttack>();
        if (attack != null) attack.UnlockWeapon();
        IsDone = true;

        yield return new WaitForSecondsRealtime(0.5f);
        if (focused) yield return cinematic.EndFocus(true);
        else player.InputEnabled = true;

        // Ahora si: si el puzzle ya estaba resuelto, la sala se completa y se abren las puertas
        if (room != null) room.ObjectiveCompleted(this);
        collecting = false;
    }

    static float Step() => Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
}
