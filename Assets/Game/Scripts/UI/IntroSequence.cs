using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Introduccion de la historia (estilo Hollow Knight): fondo negro, luciernagas y frases que aparecen una por una
/// con fundido, formando un bloque centrado; luego la pagina se desvanece y sigue la otra.
///  - Espacio / Enter / clic / A del mando: muestra ya la pagina entera, o pasa a la siguiente.
///  - Mantener E o Esc (o B / Start del mando): se llena el circulo y salta la intro.
///  - Al terminar (o saltar) la musica se desvanece y carga el Tutorial (o el juego si el tutorial ya se hizo).
/// Los textos vienen en espanol, ingles y portugues (usa el idioma elegido en Opciones).
/// La escena la arma Ropavejero > Intro > Crear escena de introduccion.
public class IntroSequence : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        [TextArea(1, 3)] public string es;
        [TextArea(1, 3)] public string en;
        [TextArea(1, 3)] public string pt;
        public Line() { }
        public Line(string es, string en, string pt) { this.es = es; this.en = en; this.pt = pt; }
    }

    [Serializable]
    public class Page
    {
        public List<Line> lines = new List<Line>();
    }

    [Header("Historia (vacia = la historia por defecto)")]
    [SerializeField] List<Page> pages = new List<Page>();

    [Header("Referencias")]
    [Tooltip("Contenedor centrado con Vertical Layout Group donde se crean las frases.")]
    [SerializeField] RectTransform textBlock;
    [Tooltip("Frase de ejemplo (desactivada): fuente, tamano y color de todas las frases.")]
    [SerializeField] TMP_Text lineTemplate;

    [Header("Ritmo (segundos)")]
    [SerializeField] float startDelay = 1.5f;
    [SerializeField] float lineFadeIn = 1.6f;
    [Tooltip("Espera entre una frase y la siguiente (desde que empieza a aparecer la anterior).")]
    [SerializeField] float lineInterval = 2.4f;
    [Tooltip("Letras por segundo que se asume que lee el jugador (para cuanto se queda la pagina completa).")]
    [SerializeField] float readSpeed = 22f;
    [SerializeField] float minPageHold = 2.2f;
    [SerializeField] float pageFadeOut = 1.4f;
    [SerializeField] float betweenPages = 0.8f;

    [Header("Avanzar con Espacio / Enter / clic")]
    [SerializeField] bool allowAdvance = true;

    [Header("Saltar (mantener E o Esc)")]
    [SerializeField] CanvasGroup skipGroup;
    [Tooltip("Imagen tipo Filled (Radial 360) que se llena.")]
    [SerializeField] Image skipFill;
    [SerializeField] TMP_Text skipLabel;
    [SerializeField] float holdToSkip = 1.3f;
    [Tooltip("Cuanto tarda en vaciarse al soltar.")]
    [SerializeField] float skipDrain = 0.6f;
    [Tooltip("Segundos que el aviso de saltar sigue visible despues de tocar una tecla.")]
    [SerializeField] float skipHintTime = 2.5f;

    [Header("Musica")]
    [SerializeField] MusicId music = MusicId.Intro;
    [SerializeField] float musicFadeIn = 3f;
    [SerializeField] float musicFadeOut = 2.5f;

    [Header("Escenas")]
    [SerializeField] string tutorialScene = "Tutorial";
    [SerializeField] string gameScene = "Game";

    const string SeenKey = "intro_seen";
    public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;

    readonly List<TMP_Text> shown = new List<TMP_Text>();
    float skipProgress, lastInput = -99f, skipAlpha;
    bool finishing, advanceRequested;
    Coroutine story;

    void Awake()
    {
        if (pages == null || pages.Count == 0) pages = DefaultStory();
        if (lineTemplate != null) lineTemplate.gameObject.SetActive(false);
        if (skipGroup != null) skipGroup.alpha = 0f;
        if (skipFill != null) skipFill.fillAmount = 0f;
    }

    void Start()
    {
        Time.timeScale = 1f;
        if (skipLabel != null)
            skipLabel.text = Loc.Pick("Mantén E / Esc para saltar", "Hold E / Esc to skip", "Segure E / Esc para pular");
        if (music != MusicId.None) Sfx.Music(music, musicFadeIn);
        story = StartCoroutine(Run());
    }

    // =========================== Historia ===========================
    IEnumerator Run()
    {
        yield return Wait(startDelay, false);
        for (int p = 0; p < pages.Count; p++)
        {
            yield return ShowPage(pages[p]);
            if (p < pages.Count - 1) yield return Wait(betweenPages, false);
        }
        Finish();
    }

    IEnumerator ShowPage(Page page)
    {
        ClearPage();
        // Se crean todas las frases invisibles desde el principio: el bloque queda centrado y nada salta
        foreach (var l in page.lines)
        {
            var t = Instantiate(lineTemplate, textBlock);
            t.gameObject.SetActive(true);
            t.text = Loc.Pick(l.es, l.en, l.pt);
            t.alpha = 0f;
            shown.Add(t);
        }

        int chars = 0;
        advanceRequested = false;
        for (int i = 0; i < shown.Count; i++)
        {
            StartCoroutine(FadeText(shown[i], 0f, 1f, lineFadeIn));
            chars += shown[i].text.Length;
            if (i < shown.Count - 1 && !advanceRequested) yield return Wait(lineInterval, true);
            if (advanceRequested)                  // Espacio: muestra el resto ya
            {
                for (int j = i + 1; j < shown.Count; j++) StartCoroutine(FadeText(shown[j], 0f, 1f, 0.4f));
                for (int j = i + 1; j < shown.Count; j++) chars += shown[j].text.Length;
                break;
            }
        }

        advanceRequested = false;
        float hold = Mathf.Max(minPageHold, chars / Mathf.Max(1f, readSpeed));
        yield return Wait(lineFadeIn * 0.6f + hold, true);
        advanceRequested = false;

        foreach (var t in shown) StartCoroutine(FadeText(t, t.alpha, 0f, pageFadeOut));
        yield return Wait(pageFadeOut, false);
        ClearPage();
    }

    void ClearPage()
    {
        foreach (var t in shown) if (t != null) Destroy(t.gameObject);
        shown.Clear();
    }

    /// Espera en tiempo real; si canAdvance, Espacio/Enter/clic la cortan.
    IEnumerator Wait(float seconds, bool canAdvance)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (canAdvance && advanceRequested) yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    static IEnumerator FadeText(TMP_Text t, float from, float to, float time)
    {
        float e = 0f;
        while (e < time && t != null)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / time);
            t.alpha = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
            yield return null;
        }
        if (t != null) t.alpha = to;
    }

    // =========================== Entrada ===========================
    void Update()
    {
        if (finishing) return;
        float dt = Time.unscaledDeltaTime;
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;

        bool holding = (kb != null && (kb.eKey.isPressed || kb.escapeKey.isPressed)) ||
                       (pad != null && (pad.buttonEast.isPressed || pad.startButton.isPressed));
        bool advance = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                       (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                       (pad != null && pad.buttonSouth.wasPressedThisFrame);
        bool anyKey = holding || advance || (kb != null && kb.anyKey.wasPressedThisFrame);

        if (anyKey) lastInput = Time.unscaledTime;
        if (advance && allowAdvance) advanceRequested = true;

        // Circulo de saltar: se llena manteniendo, se vacia al soltar
        skipProgress = holding ? skipProgress + dt / Mathf.Max(0.05f, holdToSkip)
                               : skipProgress - dt / Mathf.Max(0.05f, skipDrain);
        skipProgress = Mathf.Clamp01(skipProgress);
        if (skipFill != null) skipFill.fillAmount = skipProgress;

        bool visible = holding || skipProgress > 0f || Time.unscaledTime - lastInput < skipHintTime;
        skipAlpha = Mathf.MoveTowards(skipAlpha, visible ? 1f : 0f, dt * (visible ? 4f : 1.5f));
        if (skipGroup != null)
        {
            skipGroup.alpha = skipAlpha;
            float pop = 1f + 0.12f * Mathf.Sin(skipProgress * Mathf.PI);       // pequeno pulso mientras se llena
            skipGroup.transform.localScale = Vector3.one * pop;
        }

        if (skipProgress >= 1f)
        {
            Sfx.Play(SfxId.UIClick);
            Finish();
        }
    }

    // =========================== Final ===========================
    void Finish()
    {
        if (finishing) return;
        finishing = true;
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
        if (story != null) StopCoroutine(story);
        StartCoroutine(FinishRoutine());
    }

    IEnumerator FinishRoutine()
    {
        float textFade = Mathf.Min(1.2f, musicFadeOut);
        foreach (var t in shown) if (t != null) StartCoroutine(FadeText(t, t.alpha, 0f, textFade));
        if (music != MusicId.None) Sfx.StopMusic(musicFadeOut);

        float e = 0f, startSkip = skipAlpha;
        while (e < musicFadeOut)
        {
            e += Time.unscaledDeltaTime;
            if (skipGroup != null) skipGroup.alpha = Mathf.Lerp(startSkip, 0f, e / 0.5f);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.3f);
        SceneManager.LoadScene(TutorialFlow.Done ? gameScene : tutorialScene);
    }

    // =========================== Historia por defecto ===========================
    [ContextMenu("Cargar historia por defecto")]
    public void LoadDefaultStory() => pages = DefaultStory();

    static Page P(params Line[] lines) => new Page { lines = new List<Line>(lines) };
    static Line L(string es, string en, string pt) => new Line(es, en, pt);

    public static List<Page> DefaultStory() => new List<Page>
    {
        P(L("En las bodegas abandonadas de la aduana del Castillo de Salgar vive el Ropavejero.",
            "In the abandoned warehouses of the old customs house at the Castillo de Salgar lives the Ropavejero.",
            "Nos armazéns abandonados da alfândega do Castelo de Salgar vive o Ropavejero."),
          L("Recoge todo lo que otros pierden, y para él, aquel lugar olvidado es un inmenso tesoro.",
            "He gathers everything others lose, and to him, that forgotten place is an endless treasure.",
            "Ele recolhe tudo o que os outros perdem e, para ele, aquele lugar esquecido é um tesouro imenso.")),

        P(L("Hace mucho tiempo hizo un pacto con el castillo.",
            "Long ago, he made a pact with the castle.",
            "Há muito tempo, ele fez um pacto com o castelo."),
          L("El lugar le dio la forma que tiene hoy...",
            "The place gave him the shape he wears today...",
            "O lugar lhe deu a forma que tem hoje..."),
          L("...y una mazmorra bajo tierra, la caja fuerte donde guarda todo lo perdido.",
            "...and a dungeon beneath the earth, the vault where he keeps all that is lost.",
            "...e uma masmorra debaixo da terra, o cofre onde guarda tudo o que se perdeu.")),

        P(L("Juan David era un niño como cualquier otro.",
            "Juan David was a boy like any other.",
            "Juan David era um menino como qualquer outro."),
          L("En un paseo familiar, su mamá no dejaba de repetirle:",
            "On a family trip, his mother kept telling him:",
            "Num passeio em família, sua mãe não parava de repetir:"),
          L("\"No te sueltes, que te lleva el Ropavejero.\"",
            "\"Don't let go, or the Ropavejero will take you.\"",
            "\"Não solte a minha mão, senão o Ropavejero te leva.\"")),

        P(L("Pero él no creía en leyendas.",
            "But he didn't believe in legends.",
            "Mas ele não acreditava em lendas."),
          L("En un descuido se escapó, decidido a demostrar que el Ropavejero no existía...",
            "In a careless moment he slipped away, determined to prove the Ropavejero wasn't real...",
            "Num descuido, ele escapou, decidido a provar que o Ropavejero não existia..."),
          L("...y sus pasos lo llevaron hasta los alrededores del castillo.",
            "...and his steps led him to the edge of the castle.",
            "...e seus passos o levaram até os arredores do castelo.")),

        P(L("Allí, el Ropavejero lo encontró.",
            "There, the Ropavejero found him.",
            "Ali, o Ropavejero o encontrou."),
          L("Un niño solo, lejos de los suyos: para él, solo otro objeto perdido.",
            "A child alone, far from his family: to him, just another lost thing.",
            "Uma criança sozinha, longe dos seus: para ele, só mais um objeto perdido."),
          L("Lo cargó hasta la compuerta de la mazmorra mientras Juan David pataleaba por soltarse.",
            "He carried him to the dungeon's hatch while Juan David kicked and struggled to break free.",
            "Ele o carregou até a comporta da masmorra enquanto Juan David esperneava para se soltar.")),

        P(L("Al borde del hueco, el Ropavejero lo dejó caer.",
            "At the edge of the pit, the Ropavejero let him drop.",
            "Na beira do buraco, o Ropavejero o deixou cair."),
          L("Desesperado, Juan David se aferró a lo primero que encontró: el machete del Ropavejero.",
            "Desperate, Juan David grabbed the first thing he could: the Ropavejero's machete.",
            "Desesperado, Juan David se agarrou à primeira coisa que encontrou: o facão do Ropavejero."),
          L("En el forcejeo, se lo arrancó de la mano...",
            "In the struggle, he tore it from his hand...",
            "Na luta, arrancou-o da mão dele...")),

        P(L("...y cayó a la oscuridad de la mazmorra, con el machete entre sus manos.",
            "...and fell into the darkness of the dungeon, the machete in his hands.",
            "...e caiu na escuridão da masmorra, com o facão nas mãos."),
          L("Ahora deberá encontrar la salida antes de que el Ropavejero venga a recuperar lo que es suyo.",
            "Now he must find a way out before the Ropavejero comes to take back what is his.",
            "Agora ele precisa encontrar a saída antes que o Ropavejero venha buscar o que é dele.")),
    };
}
