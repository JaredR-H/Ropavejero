using UnityEngine;
using UnityEngine.Events;

public abstract class RoomPuzzle : MonoBehaviour, IRoomObjective, IResettable
{
    [Header("Dificultad")]
    [Tooltip("Marcado: los valores 'facil' y 'dificil' se mezclan segun lo lejos que esta la sala del inicio del mapa.")]
    [SerializeField] protected bool scaleWithDepth = true;
    [Tooltip("Si no escala con la profundidad: dificultad fija (0 = facil, 1 = dificil).")]
    [SerializeField, Range(0f, 1f)] protected float fixedDifficulty = 0f;

    [Header("Puzzle en dos partes (opcional)")]
    [Tooltip("Este puzzle no empieza hasta que se resuelva ESE otro puzzle de la misma sala (p. ej. primero la secuencia, despues el de orden).")]
    [SerializeField] RoomPuzzle startAfter;
    [Tooltip("Objeto con los botones/manchas de este puzzle: se oculta hasta que empieza y aparece con una nube.")]
    [SerializeField] GameObject revealRoot;

    [Header("Eventos")]
    [Tooltip("Se ejecuta al resolver el puzzle (por ejemplo, para un efecto o un sonido).")]
    [SerializeField] UnityEvent onSolved;

    protected Room room;
    bool done;
    bool running;

    public bool IsDone => done;
    /// Aviso: este puzzle se acaba de resolver.
    public event System.Action Solved;
    bool waiting;
    bool Blocked => startAfter != null && !startAfter.IsDone;
    protected bool IsRunning => running && !done;

    /// 0 = facil, 1 = dificil.
    protected float Difficulty => scaleWithDepth && room != null ? room.DifficultyT : fixedDifficulty;
    protected float Scale(float easy, float hard) => Mathf.Lerp(easy, hard, Difficulty);
    protected int ScaleInt(int easy, int hard) => Mathf.RoundToInt(Scale(easy, hard));

    protected virtual void Awake()
    {
        room = GetComponentInParent<Room>();
        if (startAfter != null)
        {
            startAfter.Solved += OnPrerequisiteSolved;
            if (revealRoot != null) revealRoot.SetActive(false);
        }
    }

    void OnPrerequisiteSolved()
    {
        Reveal(true);
        waiting = false;
        if (done || running) return;

        // Arranca si el jugador esta en esta sala (no depende de si la sala ya llamo a Begin antes)
        var gm = GameManager.Instance;
        bool inRoom = room == null || gm == null || gm.CurrentRoom == room;
        if (!inRoom) return;

        OnResetPuzzle();            // botones limpios: nada se queda hundido de antes
        Begin();
    }

    void Reveal(bool animate)
    {
        if (revealRoot == null || revealRoot.activeSelf) return;
        revealRoot.SetActive(true);
        if (!animate) return;
        Sfx.Play(SfxId.EnemySpawn, revealRoot.transform.position);
        foreach (var b in revealRoot.GetComponentsInChildren<PuzzleButton>())
            Vfx.Play(VfxKind.SpawnPoof, b.transform.position, Vector2.up, 1f);
    }

    /// La llama Room cuando el jugador entra.
    public void Begin()
    {
        if (done || running) return;
        if (Blocked)
        {
            waiting = true;         // empieza cuando se resuelva el otro puzzle
            return;
        }
        Reveal(false);
        running = true;
        OnBegin();
    }

    protected abstract void OnBegin();
    protected abstract void OnResetPuzzle();
    protected abstract void ShowSolved();

    protected void Solve()
    {
        if (done) return;
        done = true;
        running = false;

        ShowSolved();
        onSolved?.Invoke();
        Solved?.Invoke();
        if (room != null) room.ObjectiveCompleted(this);
    }

    /// Reinicio de la sala: si ya esta completada se queda resuelto; si no, empieza de cero.
    public void ResetState()
    {
        StopAllCoroutines();
        running = false;
        waiting = false;

        if (room != null && room.IsCompleted)
        {
            done = true;
            Reveal(false);
            ShowSolved();
        }
        else
        {
            done = false;
            OnResetPuzzle();
            if (Blocked && revealRoot != null) revealRoot.SetActive(false);
        }
    }
}
