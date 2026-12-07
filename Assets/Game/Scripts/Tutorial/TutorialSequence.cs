using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TutorialSequence : MonoBehaviour
{
    public enum StepType
    {
        // ---- Texto ----
        Say,                    // Cuadro de dialogo (detiene el juego mientras se lee). Usa: Speaker, Lines
        Hint,                   // Cartelito fijo que no detiene el juego. Usa: Text
        HideHint,               // Quita el cartelito
        Toast,                  // Texto grande que aparece y se va solo. Usa: Text
        Prompt,                 // Imagen de la tecla + texto corto que parpadea en blanco. Usa: Icon, Text
        HidePrompt,             // Quita la indicacion

        // ---- Camara y tiempo ----
        Focus,                  // Zoom a un objeto con barras negras (cinematica, el juego se detiene). Usa: Target, Value = zoom (0.5), Value2 = segundos
        FocusHold,              // Igual que Focus pero se queda hasta EndFocus (para hablar mientras se enfoca). Usa: Target, Value = zoom
        EndFocus,               // Termina el FocusHold y devuelve el control
        SlowMo,                 // Camara lenta SOSTENIDA mientras se juega. Usa: Value = velocidad (0.05 = casi quieto), Value2 = zoom (0.6 = mas cerca),
                                //   Target = a que se enfoca (vacio = el jugador), Cinematic = con barras negras
        ReleaseSlowMo,          // Vuelve a velocidad normal (suave) y quita el zoom/barras

        // ---- Esperar ----
        Wait,                   // Espera segundos reales. Usa: Value
        WaitForMove,            // El jugador camina X unidades. Usa: Value
        WaitForAttack,          // X golpes normales. Usa: Value (cantidad)
        WaitForChargedAttack,   // X golpes cargados. Usa: Value
        WaitForDash,            // X dashes. Usa: Value
        WaitForZone,            // El jugador entra a una TutorialZone. Usa: Zone
        WaitForEnemyWindup,     // Un enemigo de esta sala empieza a preparar su ataque
        WaitForThreatNear,      // Una flecha o proyectil se acerca al jugador. Usa: Value = distancia
        WaitForEnemiesDefeated, // Todos los enemigos de esta sala derrotados (o la lista Objects si la llenas)
        WaitForRoomCompleted,   // La sala se completa (puzzle resuelto, oleadas, boton final...)
        WaitForPuzzleSolved,    // Un puzzle concreto se resuelve. Usa: Puzzle
        WaitForEnemyNear,       // Un enemigo de la sala llega cerca del jugador. Usa: Value = distancia

        // ---- Sala ----
        LockDoors,              // Cierra las puertas de la sala
        UnlockDoors,            // Las abre
        Activate,               // Activa los objetos de la lista Objects (enemigos, carteles, la salida...)
        Deactivate,             // Los desactiva
    }

    [System.Serializable]
    public class Step
    {
        public StepType type;
        [Tooltip("Say: quien habla (vacio = sin nombre).")]
        public string speaker;
        [Tooltip("Say: las paginas del dialogo (una por elemento).")]
        [TextArea(2, 4)] public string[] lines;
        [Tooltip("Hint / Toast: el texto.")]
        [TextArea(1, 3)] public string text;
        [Tooltip("Focus / FocusHold: a que se enfoca la camara.")]
        public Transform target;
        [Tooltip("Valor principal (ver la descripcion de cada paso).")]
        public float value = 1f;
        [Tooltip("Valor secundario (ver la descripcion de cada paso).")]
        public float value2 = 1f;
        [Tooltip("WaitForZone: la zona.")]
        public TutorialZone zone;
        [Tooltip("Activate / Deactivate / WaitForEnemiesDefeated: los objetos.")]
        public GameObject[] objects;
        [Tooltip("Prompt: imagen de la tecla (barra espaciadora, clic del mouse...).")]
        public Sprite icon;
        [Tooltip("SlowMo: con barras negras de cinematica.")]
        public bool cinematic = true;
        [Tooltip("WaitForPuzzleSolved: el puzzle.")]
        public RoomPuzzle puzzle;
    }

    [Tooltip("Vacio = la sala donde esta este objeto.")]
    [SerializeField] Room room;
    [Tooltip("Espera al entrar a la sala antes del primer paso (deja que termine la transicion).")]
    [SerializeField] float startDelay = 0.4f;
    [Tooltip("Marcado: el guion se ejecuta una sola vez (si mueres o sales y vuelves, no se repite).")]
    [SerializeField] bool runOnce = true;
    [SerializeField] List<Step> steps = new List<Step>();

    bool started, finished;
    int moveCount, attacks, charged, dashes, windups;
    bool focusHeld;

    public bool Finished => finished;

    void Awake()
    {
        if (room == null) room = GetComponentInParent<Room>();
    }

    void OnEnable()
    {
        PlayerAttack.AnyAttack += OnAttack;
        PlayerAttack.AnyChargedAttack += OnCharged;
        PlayerController.AnyDash += OnDash;
        Enemy.AnyWindup += OnWindup;
    }

    void OnDisable()
    {
        PlayerAttack.AnyAttack -= OnAttack;
        PlayerAttack.AnyChargedAttack -= OnCharged;
        PlayerController.AnyDash -= OnDash;
        Enemy.AnyWindup -= OnWindup;
        if (!gameObject.scene.isLoaded) return;      // se esta cerrando la escena (o saliendo de Play): nada que limpiar
        // Si la sala se apaga a mitad de un paso, nada se queda pegado
        if (started && !finished)
        {
            CleanupEffects();
            started = false;            // salio de la sala a mitad del guion: empieza de nuevo al volver
        }
        if (!runOnce) started = false;
    }

    void OnAttack() => attacks++;
    void OnCharged() => charged++;
    void OnDash() => dashes++;
    void OnWindup(Enemy e)
    {
        if (e != null && room != null && e.GetComponentInParent<Room>() == room) windups++;
    }

    static GameManager GM => GameManager.Instance;
    bool Playing => GM != null && GM.State == GameState.Playing;
    bool InMyRoom => GM != null && GM.CurrentRoom == room;

    void Update()
    {
        if (started || (finished && runOnce)) return;
        if (InMyRoom && Playing)
        {
            started = true;
            StartCoroutine(Run());
        }
    }

    IEnumerator Run()
    {
        yield return WaitReal(startDelay);
        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            if (s == null) continue;
            yield return Execute(s);
        }
        CleanupEffects();
        finished = true;
    }

    IEnumerator Execute(Step s)
    {
        var ui = TutorialUI.Instance;
        var feel = GameFeel.Instance;
        var cinematic = RoomCompleteCinematic.Instance;
        PlayerController player = FindPlayer();

        switch (s.type)
        {
            // ---------------- Texto ----------------
            case StepType.Say:
            {
                yield return WaitUntilPlayingOrFocused();
                bool paused = !focusHeld && GM != null && GM.BeginCutscene();
                if (ui != null) yield return ui.Say(s.speaker, s.lines);
                if (paused && GM != null) GM.EndCutscene();
                break;
            }
            case StepType.Hint:
                if (ui != null) ui.ShowHint(s.text);
                break;
            case StepType.HideHint:
                if (ui != null) ui.HideHint();
                break;
            case StepType.Toast:
                if (ui != null) ui.Toast(s.text);
                break;
            case StepType.Prompt:
                if (ui != null) ui.ShowPrompt(s.icon, s.text);
                break;
            case StepType.HidePrompt:
                if (ui != null) ui.HidePrompt();
                break;

            // ---------------- Camara y tiempo ----------------
            case StepType.Focus:
            case StepType.FocusHold:
            {
                yield return WaitUntilPlaying();
                if (cinematic == null || s.target == null) break;
                float zoom = s.value > 0f ? s.value : 0.5f;
                if (!cinematic.BeginFocus(s.target.position, zoom, 0f, 0f)) break;
                focusHeld = true;
                if (s.type == StepType.Focus)
                {
                    yield return WaitReal(s.value2 > 0f ? s.value2 : 1.5f);
                    yield return cinematic.EndFocus(true);
                    focusHeld = false;
                }
                break;
            }
            case StepType.EndFocus:
                if (focusHeld && cinematic != null) yield return cinematic.EndFocus(true);
                focusHeld = false;
                break;

            case StepType.SlowMo:
            {
                Sfx.Play(SfxId.ReactionSlowMo);
                if (player != null) player.ReadyDash();           // que el dash responda al instante en camara lenta
                if (feel != null) feel.SetHeldSlowMo(s.value > 0f ? s.value : 0.1f);
                Transform focus = s.target != null ? s.target : (player != null ? player.transform : null);
                float z = s.value2 > 0f ? s.value2 : 1f;
                if (z > 1.01f) z = 1f / z;                       // acepta 1.5 (mas cerca) o 0.66: mismo resultado
                if (s.cinematic && cinematic != null && focus != null && cinematic.BeginLiveFocus(focus, z))
                    liveFocus = true;
                else if (feel != null && focus != null && z < 0.99f)
                    feel.SetHeldZoom(focus, 1f / z);
                break;
            }
            case StepType.ReleaseSlowMo:
                yield return EaseOutSlowMo(0.35f);
                break;

            // ---------------- Esperar ----------------
            case StepType.Wait:
                yield return WaitReal(s.value);
                break;

            case StepType.WaitForMove:
            {
                if (player == null) break;
                float moved = 0f;
                Vector2 last = player.transform.position;
                while (moved < s.value)
                {
                    Vector2 p = player.transform.position;
                    float d = (p - last).magnitude;
                    if (d < 1f && Playing) moved += d;              // teletransportes no cuentan
                    last = p;
                    yield return null;
                }
                break;
            }
            case StepType.WaitForAttack:
                attacks = 0;
                while (attacks < Mathf.Max(1, (int)s.value)) yield return null;
                break;
            case StepType.WaitForChargedAttack:
                charged = 0;
                while (charged < Mathf.Max(1, (int)s.value)) yield return null;
                break;
            case StepType.WaitForDash:
                dashes = 0;
                while (dashes < Mathf.Max(1, (int)s.value)) yield return null;
                break;
            case StepType.WaitForZone:
                if (s.zone == null) break;
                while (!s.zone.PlayerInside) yield return null;
                break;
            case StepType.WaitForEnemyWindup:
                windups = 0;
                while (windups == 0) yield return null;
                break;
            case StepType.WaitForThreatNear:
                while (!ThreatNear(player, s.value > 0f ? s.value : 1.8f)) yield return null;
                break;
            case StepType.WaitForEnemiesDefeated:
                while (!AllEnemiesDefeated(s.objects)) yield return null;
                break;
            case StepType.WaitForRoomCompleted:
                while (room != null && !room.IsCompleted) yield return null;
                break;
            case StepType.WaitForPuzzleSolved:
                while (s.puzzle != null && !s.puzzle.IsDone) yield return null;
                break;
            case StepType.WaitForEnemyNear:
                while (!EnemyNear(player, s.value > 0f ? s.value : 3f)) yield return null;
                break;

            // ---------------- Sala ----------------
            case StepType.LockDoors:
                if (room != null) room.SetEncounterDoorsLocked(true);
                break;
            case StepType.UnlockDoors:
                if (room != null) room.SetEncounterDoorsLocked(false);
                break;
            case StepType.Activate:
            case StepType.Deactivate:
                if (s.objects != null)
                    foreach (var o in s.objects)
                        if (o != null) o.SetActive(s.type == StepType.Activate);
                break;
        }
    }

    // ---------- Ayudas ----------
    PlayerController cachedPlayer;
    PlayerController FindPlayer()
    {
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();
        return cachedPlayer;
    }

    IEnumerator WaitUntilPlaying()
    {
        while (!Playing) yield return null;
    }

    IEnumerator WaitUntilPlayingOrFocused()
    {
        while (!Playing && !focusHeld) yield return null;
    }

    static IEnumerator WaitReal(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            yield return null;
        }
    }

    // La camara lenta vuelve a la normalidad poco a poco (se siente mejor que de golpe)
    bool liveFocus;

    IEnumerator EaseOutSlowMo(float duration)
    {
        if (liveFocus && RoomCompleteCinematic.Instance != null) RoomCompleteCinematic.Instance.EndLiveFocus();
        liveFocus = false;
        var feel = GameFeel.Instance;
        if (feel == null) yield break;
        feel.ClearHeldZoom();
        float from = feel.HeldSlowMo;
        float t = 0f;
        while (t < duration && from < 0.999f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            feel.SetHeldSlowMo(Mathf.Lerp(from, 1f, t / duration));
            yield return null;
        }
        feel.ClearHeldSlowMo();
    }

    void CleanupEffects()
    {
        var feel = GameFeel.Instance;
        if (feel != null)
        {
            feel.ClearHeldSlowMo();
            feel.ClearHeldZoom();
        }
        if (TutorialUI.Instance != null)
        {
            TutorialUI.Instance.HideHint();
            TutorialUI.Instance.HidePrompt();
        }
        if (liveFocus && RoomCompleteCinematic.Instance != null) RoomCompleteCinematic.Instance.EndLiveFocus();
        liveFocus = false;
        if (focusHeld && RoomCompleteCinematic.Instance != null)
        {
            RoomCompleteCinematic.Instance.EndFocusImmediate();
            if (GM != null) GM.EndCutscene();
        }
        focusHeld = false;
    }

    static readonly List<Collider2D> hits = new List<Collider2D>();
    static bool ThreatNear(PlayerController player, float radius)
    {
        if (player == null) return false;
        var filter = new ContactFilter2D { useTriggers = true };
        Physics2D.OverlapCircle(player.transform.position, radius, filter, hits);
        for (int i = 0; i < hits.Count; i++)
        {
            var c = hits[i];
            if (c == null) continue;
            if (c.GetComponentInParent<Arrow>() != null || c.GetComponentInParent<EnemyProjectile>() != null) return true;
        }
        return false;
    }

    bool EnemyNear(PlayerController player, float distance)
    {
        if (player == null || room == null) return false;
        Vector2 p = player.transform.position;
        foreach (var e in room.GetComponentsInChildren<Enemy>())
            if (!e.IsDefeated && Vector2.Distance(e.transform.position, p) <= distance) return true;
        return false;
    }

    bool AllEnemiesDefeated(GameObject[] list)
    {
        if (list != null && list.Length > 0)
        {
            foreach (var o in list)
            {
                if (o == null || !o.activeInHierarchy) continue;
                var e = o.GetComponent<Enemy>();
                if (e != null && !e.IsDefeated) return false;
            }
            return true;
        }
        if (room == null) return true;
        foreach (var e in room.GetComponentsInChildren<Enemy>())
            if (!e.IsDefeated) return false;
        return true;
    }
}
