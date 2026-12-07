using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class TutorialUI : MonoBehaviour
{
    public static TutorialUI Instance { get; private set; }

    [Header("Cuadro de dialogo")]
    [SerializeField] CanvasGroup dialogueGroup;
    [Tooltip("Objeto que hace el squash & stretch al aparecer (normalmente el panel del cuadro).")]
    [SerializeField] RectTransform dialoguePanel;
    [SerializeField] TMP_Text speakerText;
    [SerializeField] TMP_Text bodyText;
    [Tooltip("Iconito de 'continuar' (flecha, tecla...). Rebota cuando el texto termino de escribirse.")]
    [SerializeField] RectTransform continueIcon;
    [Tooltip("Letras por segundo.")]
    [SerializeField] float typeSpeed = 45f;
    [Tooltip("Sonido cada cuantas letras (0 = sin sonido de letras).")]
    [SerializeField] int blipEvery = 3;

    [Header("Pista (no detiene el juego)")]
    [SerializeField] CanvasGroup hintGroup;
    [SerializeField] RectTransform hintPanel;
    [SerializeField] TMP_Text hintText;
    [Tooltip("La pista late suavemente para llamar la atencion.")]
    [SerializeField] float hintPulse = 0.04f;

    [Header("Indicacion de accion (imagen de la tecla + texto corto que parpadea en blanco)")]
    [SerializeField] CanvasGroup promptGroup;
    [SerializeField] RectTransform promptPanel;
    [Tooltip("Imagen de la tecla/boton (barra espaciadora, clic...). Se cambia en cada paso.")]
    [SerializeField] Image promptIcon;
    [SerializeField] TMP_Text promptText;
    [Tooltip("Marcado: el ICONO de la tecla va al lado del jugador y lo sigue (el texto se queda arriba, donde lo pusiste).")]
    [SerializeField] bool promptFollowsPlayer = true;
    [Tooltip("Donde va respecto al jugador, en unidades del mundo (X = al lado, Y = altura).")]
    [SerializeField] Vector2 promptWorldOffset = new Vector2(1.2f, 0.8f);
    [Tooltip("Si el jugador esta cerca del borde derecho de la pantalla, la indicacion pasa a su lado izquierdo.")]
    [SerializeField] bool promptSwapSideAtEdge = true;
    [Tooltip("Margen con los bordes de la pantalla (pixeles).")]
    [SerializeField] float promptScreenMargin = 40f;

    [Header("Aviso corto")]
    [SerializeField] CanvasGroup toastGroup;
    [SerializeField] TMP_Text toastText;
    [SerializeField] float toastTime = 1.6f;

    [Header("Nombres de teclas (en los textos: {MOVER}, {ATACAR}, {CARGAR}, {DASH}, {CONTINUAR})")]
    [SerializeField] string keyMove = "WASD";
    [SerializeField] string keyAttack = "CLIC IZQUIERDO";
    [SerializeField] string keyCharge = "MANTÉN CLIC IZQUIERDO";
    [SerializeField] string keyDash = "ESPACIO";
    [SerializeField] string keyContinue = "ENTER";
    [SerializeField] Color keyColor = new Color(1f, 0.83f, 0.29f);

    public bool DialogueOpen { get; private set; }

    Coroutine toastRoutine, hintRoutine, promptRoutine, iconRoutine;
    bool promptVisible;
    Transform promptTarget;
    Canvas canvas;
    float hintVisible;
    float dialogueTime;

    void Awake()
    {
        Instance = this;
        SetGroup(dialogueGroup, 0f);
        SetGroup(hintGroup, 0f);
        SetGroup(toastGroup, 0f);
        SetGroup(promptGroup, 0f);
    }

    // La indicacion sigue al jugador (despues de que la camara se movio este frame)
    void LateUpdate()
    {
        if (promptVisible && promptFollowsPlayer) PlacePromptNextToPlayer();
    }

    void PlacePromptNextToPlayer()
    {
        RectTransform follower = promptIcon != null ? promptIcon.rectTransform : null;
        if (follower == null || !follower.gameObject.activeSelf) return;
        if (promptTarget == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
            promptTarget = player.transform;
        }
        Camera cam = Camera.main;
        if (cam == null) return;
        if (canvas == null) canvas = follower.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        Canvas root = canvas.rootCanvas;
        Camera uiCam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;

        Vector3 world = promptTarget.position + (Vector3)promptWorldOffset;
        Vector3 screen = cam.WorldToScreenPoint(world);

        // Cerca del borde derecho: al otro lado del jugador
        if (promptSwapSideAtEdge && screen.x > Screen.width - promptScreenMargin - follower.rect.width * root.scaleFactor * 0.5f)
        {
            world = promptTarget.position + new Vector3(-promptWorldOffset.x, promptWorldOffset.y, 0f);
            screen = cam.WorldToScreenPoint(world);
        }

        float halfW = follower.rect.width * root.scaleFactor * 0.5f;
        float halfH = follower.rect.height * root.scaleFactor * 0.5f;
        screen.x = Mathf.Clamp(screen.x, promptScreenMargin + halfW, Screen.width - promptScreenMargin - halfW);
        screen.y = Mathf.Clamp(screen.y, promptScreenMargin + halfH, Screen.height - promptScreenMargin - halfH);

        RectTransform parent = follower.parent as RectTransform;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out Vector2 local))
            follower.localPosition = new Vector3(local.x, local.y, follower.localPosition.z);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        float t = Time.unscaledTime;

        // La pista late
        if (hintPanel != null && hintVisible > 0f)
            hintPanel.localScale = Vector3.one * (1f + Mathf.Sin(t * 5f) * hintPulse);


        // El icono de continuar rebota
        if (continueIcon != null && continueIcon.gameObject.activeSelf)
            continueIcon.anchoredPosition = new Vector2(continueIcon.anchoredPosition.x, Mathf.Abs(Mathf.Sin(t * 6f)) * 6f);
    }

    // =====================================================================
    // DIALOGO
    // =====================================================================
    /// Muestra las paginas una por una. Espera a que el jugador las lea todas.
    public IEnumerator Say(string speaker, string[] pages)
    {
        if (pages == null || pages.Length == 0 || dialogueGroup == null) yield break;
        DialogueOpen = true;

        if (speakerText != null)
        {
            speakerText.text = speaker;
            speakerText.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
        }
        if (bodyText != null) bodyText.text = "";
        if (continueIcon != null) continueIcon.gameObject.SetActive(false);

        Sfx.Play(SfxId.DialogueOpen);
        yield return Pop(dialogueGroup, dialoguePanel, true);

        for (int p = 0; p < pages.Length; p++)
        {
            yield return TypePage(Format(pages[p]));
            if (continueIcon != null) continueIcon.gameObject.SetActive(true);
            yield return WaitContinue();
            if (continueIcon != null) continueIcon.gameObject.SetActive(false);
            Sfx.Play(SfxId.DialogueNext);
        }

        yield return Pop(dialogueGroup, dialoguePanel, false);
        DialogueOpen = false;
    }

    IEnumerator TypePage(string text)
    {
        if (bodyText == null) yield break;
        bodyText.text = text;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        int total = bodyText.textInfo.characterCount;

        float shown = 0f;
        int lastBlip = 0;
        yield return null;                                   // no contar la tecla del paso anterior
        while (shown < total)
        {
            if (ContinuePressed())
            {
                bodyText.maxVisibleCharacters = total;       // completa la pagina de una vez
                yield return null;
                yield break;
            }
            shown += typeSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            int n = Mathf.Min(total, Mathf.FloorToInt(shown));
            bodyText.maxVisibleCharacters = n;
            if (blipEvery > 0 && n - lastBlip >= blipEvery)
            {
                lastBlip = n;
                Sfx.Play(SfxId.DialogueBlip, 0.6f, Random.Range(0.95f, 1.08f));
            }
            yield return null;
        }
        bodyText.maxVisibleCharacters = total;
    }

    IEnumerator WaitContinue()
    {
        yield return null;
        while (!ContinuePressed()) yield return null;
    }

    static bool ContinuePressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                           kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
        var m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame) return true;
        var g = Gamepad.current;
        return g != null && g.buttonSouth.wasPressedThisFrame;
    }

    // =====================================================================
    // PISTA Y AVISO
    // =====================================================================
    public void ShowHint(string text)
    {
        if (hintGroup == null) return;
        if (hintText != null) hintText.text = Format(text);
        if (hintRoutine != null) StopCoroutine(hintRoutine);
        hintRoutine = StartCoroutine(HintRoutine(true));
    }

    public void HideHint()
    {
        if (hintGroup == null || hintVisible <= 0f) return;
        if (hintRoutine != null) StopCoroutine(hintRoutine);
        hintRoutine = StartCoroutine(HintRoutine(false));
    }

    IEnumerator HintRoutine(bool show)
    {
        hintVisible = show ? 1f : 0f;
        yield return Pop(hintGroup, hintPanel, show);
        if (!show && hintPanel != null) hintPanel.localScale = Vector3.one;
        hintRoutine = null;
    }

    /// Imagen de la tecla + texto corto que parpadea (p. ej. barra espaciadora + "¡Esquiva!"). Se queda hasta HidePrompt.
    public void ShowPrompt(Sprite icon, string text)
    {
        if (promptGroup == null) return;
        if (promptIcon != null)
        {
            promptIcon.sprite = icon;
            promptIcon.gameObject.SetActive(icon != null);
            if (icon != null) promptIcon.preserveAspect = true;
        }
        if (promptText != null)
        {
            promptText.text = Format(text);
            promptText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }
        promptVisible = true;
        if (promptFollowsPlayer) PlacePromptNextToPlayer();      // aparece ya en su sitio
        if (promptRoutine != null) StopCoroutine(promptRoutine);
        promptRoutine = StartCoroutine(Pop(promptGroup, promptPanel, true));
        if (iconRoutine != null) StopCoroutine(iconRoutine);
        if (icon != null && promptIcon != null) iconRoutine = StartCoroutine(ScalePop(promptIcon.rectTransform));
    }

    // Pop del icono (crece rebotando y se queda quieto)
    static IEnumerator ScalePop(RectTransform rt)
    {
        float t = 0f;
        const float dur = 0.32f;
        while (t < dur)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = Mathf.Clamp01(t / dur);
            float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 9f);
            rt.localScale = new Vector3(1f + 0.22f * spring, 1f - 0.25f * spring, 1f) * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(k * 3f));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    public void HidePrompt()
    {
        if (promptGroup == null || !promptVisible) return;
        promptVisible = false;
        if (promptRoutine != null) StopCoroutine(promptRoutine);
        promptRoutine = StartCoroutine(Pop(promptGroup, promptPanel, false));
    }

    public void Toast(string text)
    {
        if (toastGroup == null) return;
        if (toastText != null) toastText.text = Format(text);
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    IEnumerator ToastRoutine()
    {
        Sfx.Play(SfxId.TutorialSuccess);
        RectTransform rt = toastGroup.transform as RectTransform;
        yield return Pop(toastGroup, rt, true);
        float t = 0f;
        while (t < toastTime)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            yield return null;
        }
        yield return Pop(toastGroup, rt, false);
        toastRoutine = null;
    }

    // =====================================================================
    // Utilidades
    // =====================================================================
    /// Cambia {MOVER}, {ATACAR}... por las teclas resaltadas.
    public string Format(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string c = ColorUtility.ToHtmlStringRGB(keyColor);
        string K(string k) => "<color=#" + c + "><b>[" + k + "]</b></color>";
        return text.Replace("{MOVER}", K(keyMove))
                   .Replace("{ATACAR}", K(keyAttack))
                   .Replace("{CARGAR}", K(keyCharge))
                   .Replace("{DASH}", K(keyDash))
                   .Replace("{CONTINUAR}", K(keyContinue))
                   .Replace("\\n", "\n");
    }

    // Aparece con squash & stretch (o se va encogiendose)
    static IEnumerator Pop(CanvasGroup group, RectTransform panel, bool show)
    {
        if (group == null) yield break;
        float dur = show ? 0.28f : 0.16f;
        float t = 0f;
        while (t < dur)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = Mathf.Clamp01(t / dur);
            group.alpha = show ? Mathf.Clamp01(k * 2f) : 1f - k;
            if (panel != null)
            {
                if (show)
                {
                    float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 9f);
                    panel.localScale = new Vector3(1f + 0.18f * spring, 1f - 0.22f * spring, 1f) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(k * 3f));
                }
                else panel.localScale = Vector3.one * Mathf.Lerp(1f, 0.85f, k);
            }
            yield return null;
        }
        group.alpha = show ? 1f : 0f;
        if (panel != null) panel.localScale = Vector3.one;
    }

    static void SetGroup(CanvasGroup g, float a)
    {
        if (g == null) return;
        g.alpha = a;
        g.blocksRaycasts = false;
        g.interactable = false;
    }
}
