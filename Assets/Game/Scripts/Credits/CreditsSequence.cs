using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Creditos (mismo estilo que la intro): fondo negro, luciernagas y, por cada equipo, su titulo y cada persona
/// (nombre + rol) apareciendo con fundido. Al final (o al saltar) aparece la portada del juego con
/// "¡Gracias por jugar!" y el mensaje de Steam; cualquier tecla vuelve al menu principal.
///  - Espacio / Enter / clic / A: pasa al siguiente equipo.
///  - Mantener E o Esc (B / Start): llena el circulo y salta a la portada final.
/// La escena la arma Ropavejero > Creditos > Crear escena de creditos.
public class CreditsSequence : MonoBehaviour
{
    [Serializable]
    public class Person
    {
        public string name;
        [TextArea(1, 3)] public string roleEs;
        [TextArea(1, 3)] public string roleEn;
        [TextArea(1, 3)] public string rolePt;
    }

    [Serializable]
    public class Section
    {
        public string titleEs, titleEn, titlePt;
        public List<Person> people = new List<Person>();
    }

    [Header("Creditos (vacio = los de por defecto)")]
    [SerializeField] List<Section> sections = new List<Section>();

    [Header("Referencias: creditos")]
    [Tooltip("Contenedor centrado con Vertical Layout Group.")]
    [SerializeField] RectTransform block;
    [Tooltip("Plantilla del titulo del equipo (desactivada).")]
    [SerializeField] TMP_Text sectionTemplate;
    [Tooltip("Plantilla de una persona (desactivada): objeto con CanvasGroup y dos textos hijos, Nombre y Rol.")]
    [SerializeField] CanvasGroup personTemplate;

    [Header("Referencias: portada final")]
    [SerializeField] CanvasGroup finalGroup;
    [Tooltip("Imagen de la portada (la imagen completa del menu principal).")]
    [SerializeField] Image cover;
    [SerializeField] TMP_Text thanksText;
    [SerializeField] TMP_Text steamText;
    [SerializeField] TMP_Text continueText;

    [Header("Ritmo (segundos)")]
    [SerializeField] float startDelay = 1.2f;
    [SerializeField] float fadeIn = 1.3f;
    [Tooltip("Espera entre que aparece un elemento y el siguiente.")]
    [SerializeField] float stagger = 0.9f;
    [Tooltip("Tiempo con el equipo completo en pantalla: base + por persona.")]
    [SerializeField] float holdBase = 2.5f;
    [SerializeField] float holdPerPerson = 1.1f;
    [SerializeField] float fadeOut = 1.2f;
    [SerializeField] float betweenSections = 0.7f;

    [Header("Portada final")]
    [SerializeField] float coverFadeIn = 2.5f;
    [Tooltip("Zoom lento de la portada (escala inicial -> 1).")]
    [SerializeField] float coverZoomFrom = 1.08f;
    [SerializeField] float coverZoomTime = 10f;
    [Tooltip("Segundos antes de poder volver al menu.")]
    [SerializeField] float continueDelay = 4f;

    [Header("Saltar (mantener E o Esc)")]
    [SerializeField] CanvasGroup skipGroup;
    [SerializeField] Image skipFill;
    [SerializeField] TMP_Text skipLabel;
    [SerializeField] float holdToSkip = 1.3f;
    [SerializeField] float skipDrain = 0.6f;
    [SerializeField] float skipHintTime = 2.5f;

    [Header("Musica y escena")]
    [SerializeField] MusicId music = MusicId.Credits;
    [SerializeField] float musicFadeIn = 2.5f;
    [SerializeField] float musicFadeOut = 2.5f;
    [SerializeField] string menuScene = "MainMenu";

    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<CanvasGroup> fades = new List<CanvasGroup>();
    Coroutine credits;
    bool onFinal, canContinue, leaving, advance, needRelease;
    float skipProgress, skipAlpha, lastInput = -99f;

    void Awake()
    {
        if (sections == null || sections.Count == 0) sections = DefaultCredits();
        if (sectionTemplate != null) sectionTemplate.gameObject.SetActive(false);
        if (personTemplate != null) personTemplate.gameObject.SetActive(false);
        if (finalGroup != null) { finalGroup.alpha = 0f; finalGroup.gameObject.SetActive(false); }
        if (skipGroup != null) skipGroup.alpha = 0f;
        if (skipFill != null) skipFill.fillAmount = 0f;
    }

    void Start()
    {
        Time.timeScale = 1f;
        if (skipLabel != null)
            skipLabel.text = Loc.Pick("Mantén E / Esc para saltar", "Hold E / Esc to skip", "Segure E / Esc para pular");
        if (music != MusicId.None) Sfx.Music(music, musicFadeIn);
        credits = StartCoroutine(RunCredits());
    }

    // =========================== Creditos ===========================
    IEnumerator RunCredits()
    {
        yield return Wait(startDelay, false);
        for (int s = 0; s < sections.Count; s++)
        {
            yield return ShowSection(sections[s]);
            if (s < sections.Count - 1) yield return Wait(betweenSections, false);
        }
        ShowFinal();
    }

    IEnumerator ShowSection(Section sec)
    {
        Clear();
        // Titulo
        var title = Instantiate(sectionTemplate, block);
        title.gameObject.SetActive(true);
        title.text = Loc.Pick(sec.titleEs, sec.titleEn, sec.titlePt);
        var titleGroup = title.gameObject.AddComponent<CanvasGroup>();
        titleGroup.alpha = 0f;
        spawned.Add(title.gameObject);
        fades.Add(titleGroup);

        // Espacio debajo del titulo
        var gap = new GameObject("Espacio", typeof(RectTransform), typeof(LayoutElement));
        gap.transform.SetParent(block, false);
        gap.GetComponent<LayoutElement>().preferredHeight = 14f;
        spawned.Add(gap);

        // Personas (todas creadas invisibles: el bloque queda centrado desde el principio)
        foreach (var p in sec.people)
        {
            var g = Instantiate(personTemplate, block);
            g.gameObject.SetActive(true);
            g.alpha = 0f;
            var texts = g.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length > 0) texts[0].text = p.name;
            if (texts.Length > 1) texts[1].text = Loc.Pick(p.roleEs, p.roleEn, p.rolePt);
            spawned.Add(g.gameObject);
            fades.Add(g);
        }

        advance = false;
        for (int i = 0; i < fades.Count; i++)
        {
            StartCoroutine(Fade(fades[i], 0f, 1f, fadeIn));
            if (i < fades.Count - 1) yield return Wait(stagger, true);
            if (advance)
            {
                for (int j = i + 1; j < fades.Count; j++) StartCoroutine(Fade(fades[j], 0f, 1f, 0.4f));
                break;
            }
        }
        advance = false;
        yield return Wait(fadeIn * 0.6f + holdBase + holdPerPerson * sec.people.Count, true);
        advance = false;

        foreach (var g in fades) StartCoroutine(Fade(g, g.alpha, 0f, fadeOut));
        yield return Wait(fadeOut, false);
        Clear();
    }

    void Clear()
    {
        foreach (var g in spawned) if (g != null) Destroy(g);
        spawned.Clear();
        fades.Clear();
    }

    IEnumerator Wait(float seconds, bool canAdvance)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (canAdvance && advance) yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    static IEnumerator Fade(CanvasGroup g, float from, float to, float time)
    {
        float e = 0f;
        while (e < time && g != null)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / time);
            g.alpha = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
            yield return null;
        }
        if (g != null) g.alpha = to;
    }

    // =========================== Portada final ===========================
    void ShowFinal()
    {
        if (onFinal) return;
        onFinal = true;
        if (credits != null) StopCoroutine(credits);
        StartCoroutine(FinalRoutine());
    }

    IEnumerator FinalRoutine()
    {
        // Lo que quedara de creditos se va
        foreach (var g in fades) if (g != null) StartCoroutine(Fade(g, g.alpha, 0f, 0.8f));
        yield return Wait(0.9f, false);
        Clear();

        if (finalGroup == null) { canContinue = true; yield break; }
        if (thanksText != null) thanksText.text = Loc.Pick("¡Gracias por jugar!", "Thanks for playing!", "Obrigado por jogar!");
        if (steamText != null)
            steamText.text = Loc.Pick("Apoya el proyecto para que pronto llegue a Steam.",
                                      "Support the project so it can soon launch on Steam.",
                                      "Apoie o projeto para que ele chegue em breve à Steam.");
        if (continueText != null)
            continueText.text = Loc.Pick("Presiona cualquier tecla para volver al menú",
                                         "Press any key to return to the menu",
                                         "Pressione qualquer tecla para voltar ao menu");

        var thanks = GroupOf(thanksText);
        var steam = GroupOf(steamText);
        var cont = GroupOf(continueText);
        if (thanks != null) thanks.alpha = 0f;
        if (steam != null) steam.alpha = 0f;
        if (cont != null) cont.alpha = 0f;

        if (cover != null && cover.sprite != null)
        {
            var fit = cover.GetComponent<AspectRatioFitter>();      // llena la pantalla sin deformar la portada
            if (fit != null) fit.aspectRatio = cover.sprite.rect.width / cover.sprite.rect.height;
        }
        finalGroup.gameObject.SetActive(true);
        StartCoroutine(Fade(finalGroup, 0f, 1f, coverFadeIn));
        if (cover != null) StartCoroutine(CoverZoom());

        yield return Wait(coverFadeIn * 0.7f, false);
        if (thanks != null) StartCoroutine(Fade(thanks, 0f, 1f, 1.4f));
        yield return Wait(1.2f, false);
        if (steam != null) StartCoroutine(Fade(steam, 0f, 1f, 1.4f));
        yield return Wait(Mathf.Max(0f, continueDelay - 1.2f - coverFadeIn * 0.7f), false);

        canContinue = true;
        needRelease = true;              // si venia manteniendo E para saltar, que suelte antes
        while (!leaving && cont != null) // "Presiona cualquier tecla" respira suave
        {
            cont.alpha = Mathf.MoveTowards(cont.alpha, 0.45f + 0.45f * Mathf.Sin(Time.unscaledTime * 2.4f) + 0.1f,
                                           Time.unscaledDeltaTime * 2f);
            yield return null;
        }
    }

    IEnumerator CoverZoom()
    {
        var t = cover.rectTransform;
        float e = 0f;
        while (e < coverZoomTime && !leaving)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / coverZoomTime);
            k = 1f - (1f - k) * (1f - k);
            t.localScale = Vector3.one * Mathf.Lerp(coverZoomFrom, 1f, k);
            yield return null;
        }
    }

    static CanvasGroup GroupOf(TMP_Text t)
    {
        if (t == null) return null;
        var g = t.GetComponent<CanvasGroup>();
        return g != null ? g : t.gameObject.AddComponent<CanvasGroup>();
    }

    // =========================== Entrada ===========================
    void Update()
    {
        if (leaving) return;
        float dt = Time.unscaledDeltaTime;
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;

        bool holding = (kb != null && (kb.eKey.isPressed || kb.escapeKey.isPressed)) ||
                       (pad != null && (pad.buttonEast.isPressed || pad.startButton.isPressed));
        bool pressed = (kb != null && kb.anyKey.wasPressedThisFrame) ||
                       (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) ||
                       (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        bool advanceKey = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) ||
                          (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                          (pad != null && pad.buttonSouth.wasPressedThisFrame);

        if (onFinal)
        {
            // Esconde el circulo y espera una tecla para volver al menu
            skipProgress = 0f;
            skipAlpha = Mathf.MoveTowards(skipAlpha, 0f, dt * 3f);
            if (skipGroup != null) skipGroup.alpha = skipAlpha;
            if (needRelease && !holding) needRelease = false;
            if (canContinue && !needRelease && pressed) Leave();
            return;
        }

        if (pressed) lastInput = Time.unscaledTime;
        if (advanceKey) advance = true;

        skipProgress = holding ? skipProgress + dt / Mathf.Max(0.05f, holdToSkip)
                               : skipProgress - dt / Mathf.Max(0.05f, skipDrain);
        skipProgress = Mathf.Clamp01(skipProgress);
        if (skipFill != null) skipFill.fillAmount = skipProgress;

        bool visible = holding || skipProgress > 0f || Time.unscaledTime - lastInput < skipHintTime;
        skipAlpha = Mathf.MoveTowards(skipAlpha, visible ? 1f : 0f, dt * (visible ? 4f : 1.5f));
        if (skipGroup != null)
        {
            skipGroup.alpha = skipAlpha;
            skipGroup.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(skipProgress * Mathf.PI));
        }

        if (skipProgress >= 1f)
        {
            Sfx.Play(SfxId.UIClick);
            ShowFinal();
        }
    }

    void Leave()
    {
        if (leaving) return;
        leaving = true;
        Sfx.Play(SfxId.UIClick);
        StartCoroutine(LeaveRoutine());
    }

    IEnumerator LeaveRoutine()
    {
        if (music != MusicId.None) Sfx.StopMusic(musicFadeOut);
        if (finalGroup != null) StartCoroutine(Fade(finalGroup, finalGroup.alpha, 0f, musicFadeOut));
        yield return new WaitForSecondsRealtime(musicFadeOut + 0.3f);
        SceneManager.LoadScene(menuScene);
    }

    // =========================== Creditos por defecto ===========================
    [ContextMenu("Cargar creditos por defecto")]
    public void LoadDefaultCredits() => sections = DefaultCredits();

    static Person P(string name, string es, string en, string pt) => new Person { name = name, roleEs = es, roleEn = en, rolePt = pt };
    static Section S(string es, string en, string pt, params Person[] people) =>
        new Section { titleEs = es, titleEn = en, titlePt = pt, people = new List<Person>(people) };

    public static List<Section> DefaultCredits() => new List<Section>
    {
        S("EQUIPO DE DESARROLLO", "DEVELOPMENT TEAM", "EQUIPE DE DESENVOLVIMENTO",
          P("Jared Rueda",
            "Programador líder · Diseñador de videojuegos\nProgramación, desarrollo y arte de los objetos de la tienda",
            "Lead Programmer · Game Designer\nProgramming, development and shop item art",
            "Programador líder · Game Designer\nProgramação, desenvolvimento e arte dos itens da loja")),

        S("EQUIPO DE DISEÑO DE JUEGO", "GAME DESIGN TEAM", "EQUIPE DE GAME DESIGN",
          P("Carlos Henao",
            "Diseñador de videojuegos líder\nDiseño de juego",
            "Lead Game Designer\nGame design",
            "Game Designer líder\nGame design"),
          P("Jesus Arroyo",
            "Diseñador de videojuegos\nDiseño de juego",
            "Game Designer\nGame design",
            "Game Designer\nGame design")),

        S("EQUIPO DE ARTE", "ART TEAM", "EQUIPE DE ARTE",
          P("Camilo Ospina",
            "Director de arte · Artista líder\nPersonajes, escenarios, assets, UI y arte conceptual",
            "Art Director · Lead Artist\nCharacters, environments, assets, UI and concept art",
            "Diretor de arte · Artista líder\nPersonagens, cenários, assets, UI e arte conceitual"),
          P("Luisa Schoonewolf",
            "Bocetos, arte conceptual y UI",
            "Sketches, concept art and UI",
            "Esboços, arte conceitual e UI"),
          P("Julieth Moreno",
            "Bocetos y arte conceptual",
            "Sketches and concept art",
            "Esboços e arte conceitual")),

        S("MÚSICA Y SFX", "MUSIC & SFX", "MÚSICA E SFX",
          P("Marlon Rueda",
            "Director de sonido · Compositor\nMúsica y efectos de sonido",
            "Sound Director · Composer\nMusic and sound effects",
            "Diretor de som · Compositor\nMúsica e efeitos sonoros")),
    };
}
