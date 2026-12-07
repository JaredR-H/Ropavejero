using UnityEngine;

/// Recuerda si el jugador ya hizo el tutorial y decide a que escena ir.
/// Ponlo en el boton JUGAR del menu (en vez de SceneLoader): la primera vez va al Tutorial, despues directo al juego.
/// Tambien sirve para un boton "Saltar tutorial" en el menu de pausa del Tutorial.
public class TutorialFlow : MonoBehaviour
{
    const string Key = "tutorial_done";

    [SerializeField] string tutorialScene = "Tutorial";
    [SerializeField] string gameScene = "Game";

    public static bool Done
    {
        get => PlayerPrefs.GetInt(Key, 0) == 1;
        set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// Boton JUGAR: tutorial la primera vez, el juego las siguientes.
    public void Play() => Load(Done ? gameScene : tutorialScene);

    /// Boton "Tutorial" (repetirlo cuando quiera).
    public void PlayTutorial() => Load(tutorialScene);

    /// Boton "Saltar tutorial": lo da por hecho y va al juego.
    public void SkipTutorial()
    {
        Done = true;
        Time.timeScale = 1f;
        Load(gameScene);
    }

    /// Para probar: vuelve a mostrar el tutorial la proxima vez.
    [ContextMenu("Reset Tutorial Done")]
    public void ResetDone() => Done = false;

    void Load(string scene)
    {
        if (ScreenFader.Instance != null) ScreenFader.Instance.LoadScene(scene);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
    }
}
