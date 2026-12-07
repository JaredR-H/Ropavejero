using UnityEngine;

/// La salida del tutorial: al tocarla, marca el tutorial como hecho y carga el juego con fundido.
/// Necesita un Collider2D con 'Is Trigger'. Puede empezar desactivada y aparecer con el paso Activate.
[RequireComponent(typeof(Collider2D))]
public class TutorialExit : MonoBehaviour
{
    [SerializeField] string gameScene = "Game";
    [Tooltip("Mensaje al salir (vacio = ninguno).")]
    [SerializeField] string message = "¡Estás listo! El castillo te espera...";
    [Tooltip("Al aparecer hace un 'pop' con polvo.")]
    [SerializeField] float appearPoof = 1.4f;

    bool used;

    void Reset()
    {
        var c = GetComponent<Collider2D>();
        if (c != null) c.isTrigger = true;
    }

    void OnEnable()
    {
        if (appearPoof > 0f && Time.timeSinceLevelLoad > 0.5f)
        {
            Vfx.Play(VfxKind.SpawnPoof, transform.position, Vector2.up, appearPoof);
            Sfx.Play(SfxId.GateOpen, transform.position);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (used || other.GetComponentInParent<PlayerController>() == null) return;
        var gm = GameManager.Instance;
        if (gm != null && gm.State != GameState.Playing) return;
        used = true;

        TutorialFlow.Done = true;
        var player = other.GetComponentInParent<PlayerController>();
        if (player != null) player.InputEnabled = false;
        if (TutorialUI.Instance != null && !string.IsNullOrEmpty(message)) TutorialUI.Instance.Toast(message);
        Sfx.Play(SfxId.PuzzleSolved);

        if (ScreenFader.Instance != null) ScreenFader.Instance.LoadScene(gameScene);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(gameScene);
    }
}
