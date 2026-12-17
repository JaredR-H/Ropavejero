using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// Menu de opciones: volumen (general, musica, efectos), idioma, pantalla completa/ventana, resolucion,
/// graficos y VSync. Todo se guarda y se aplica al instante. Sirve igual en el menu principal y en la pausa.
/// El boton "Opciones" llama a OpenFrom(objeto a esconder): esconde ese menu mientras las opciones estan abiertas
/// y lo vuelve a mostrar al cerrar (boton Volver, Esc o B del mando).
/// Lo arma solo: Ropavejero > UI > Crear menu de opciones.
public class OptionsMenu : MonoBehaviour
{
    public static OptionsMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.open;

    [Header("Piezas")]
    [SerializeField] GameObject panel;
    [SerializeField] RectTransform window;

    [Header("Volumen")]
    [SerializeField] Slider masterSlider;
    [SerializeField] Slider musicSlider;
    [SerializeField] Slider sfxSlider;
    [SerializeField] TMP_Text masterValue;
    [SerializeField] TMP_Text musicValue;
    [SerializeField] TMP_Text sfxValue;

    [Header("Selectores")]
    [SerializeField] OptionSelector language;
    [SerializeField] OptionSelector screenMode;
    [SerializeField] OptionSelector resolution;
    [SerializeField] OptionSelector quality;
    [SerializeField] OptionSelector vsync;

    [SerializeField] Button backButton;

    bool open;
    GameObject hidden;
    GameObject returnSelection;
    bool loading;
    float nextTick;

    void Awake()
    {
        Instance = this;
        if (panel != null) panel.SetActive(false);

        if (masterSlider != null) masterSlider.onValueChanged.AddListener(v => SetVolume(0, v));
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(v => SetVolume(1, v));
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(v => SetVolume(2, v));
        if (language != null) language.Changed += i => Loc.Current = (Language)i;
        if (screenMode != null) screenMode.Changed += i => GameSettings.SetFullscreen(i == 0);
        if (resolution != null) resolution.Changed += GameSettings.SetResolution;
        if (quality != null) quality.Changed += GameSettings.SetQuality;
        if (vsync != null) vsync.Changed += i => GameSettings.SetVSync(i == 1);
        if (backButton != null) backButton.onClick.AddListener(Close);
        Loc.Changed += RefreshTexts;
    }

    void OnDestroy()
    {
        Loc.Changed -= RefreshTexts;
        if (Instance == this) Instance = null;
    }

    // ---------- Abrir / cerrar ----------
    /// Para el boton "Opciones": esconde 'menuToHide' (la ventana de pausa o los botones del menu) y abre las opciones.
    public void OpenFrom(GameObject menuToHide)
    {
        hidden = menuToHide;
        returnSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (hidden != null) hidden.SetActive(false);
        Open();
    }

    public void Open()
    {
        if (panel == null) return;
        LoadValues();
        panel.SetActive(true);
        open = true;
        Sfx.Play(SfxId.UIClick);
        StopAllCoroutines();
        StartCoroutine(PopIn());
        if (EventSystem.current != null && masterSlider != null) EventSystem.current.SetSelectedGameObject(masterSlider.gameObject);
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        PlayerPrefs.Save();
        Sfx.Play(SfxId.UIBack);
        if (panel != null) panel.SetActive(false);
        if (hidden != null) hidden.SetActive(true);
        if (EventSystem.current != null && returnSelection != null) EventSystem.current.SetSelectedGameObject(returnSelection);
        hidden = null;
    }

    void Update()
    {
        if (!open) return;
        var k = Keyboard.current;
        var g = Gamepad.current;
        if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame)) Close();
    }

    IEnumerator PopIn()
    {
        if (window == null) yield break;
        float t = 0f;
        while (t < 0.28f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.28f);
            float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 12f);
            float s = Mathf.LerpUnclamped(0.6f, 1f, 1f - spring * (1f - k));
            window.localScale = new Vector3(s * (1f + 0.08f * spring), s * (1f - 0.08f * spring), 1f);
            yield return null;
        }
        window.localScale = Vector3.one;
    }

    // ---------- Valores ----------
    void LoadValues()
    {
        loading = true;
        var am = AudioManager.Instance;
        if (masterSlider != null) masterSlider.value = am != null ? am.masterVolume : PlayerPrefs.GetFloat("vol_master", 1f);
        if (musicSlider != null) musicSlider.value = am != null ? am.musicVolume : PlayerPrefs.GetFloat("vol_music", 1f);
        if (sfxSlider != null) sfxSlider.value = am != null ? am.sfxVolume : PlayerPrefs.GetFloat("vol_sfx", 1f);
        ShowPercents();
        RefreshTexts();
        loading = false;
    }

    // Textos de los selectores en el idioma actual
    void RefreshTexts()
    {
        if (language != null) language.Setup(new[] { "Español", "English", "Português" }, (int)Loc.Current);
        if (screenMode != null)
            screenMode.Setup(new[] { Loc.Pick("Pantalla completa", "Fullscreen", "Tela cheia"), Loc.Pick("Ventana", "Windowed", "Janela") },
                             GameSettings.Fullscreen ? 0 : 1);
        if (resolution != null)
        {
            var list = GameSettings.Resolutions;
            var names = new string[list.Count];
            for (int i = 0; i < list.Count; i++) names[i] = list[i].x + " x " + list[i].y;
            resolution.Setup(names, GameSettings.CurrentResolutionIndex);
        }
        if (quality != null) quality.Setup(GameSettings.QualityNames(), GameSettings.Quality);
        if (vsync != null) vsync.Setup(new[] { Loc.Pick("No", "Off", "Não"), Loc.Pick("Sí", "On", "Sim") }, GameSettings.VSync ? 1 : 0);
    }

    void SetVolume(int which, float v)
    {
        if (loading) return;
        var am = AudioManager.Instance;
        string key = which == 0 ? "vol_master" : which == 1 ? "vol_music" : "vol_sfx";
        if (am != null)
        {
            if (which == 0) am.SetMasterVolume(v);
            else if (which == 1) am.SetMusicVolume(v);
            else am.SetSfxVolume(v);
        }
        else PlayerPrefs.SetFloat(key, v);
        ShowPercents();
        if (which != 1 && Time.unscaledTime >= nextTick)        // se escucha el volumen de los efectos al moverlo
        {
            nextTick = Time.unscaledTime + 0.09f;
            Sfx.Play(SfxId.UIHover);
        }
    }

    void ShowPercents()
    {
        if (masterValue != null && masterSlider != null) masterValue.text = Mathf.RoundToInt(masterSlider.value * 100f) + "%";
        if (musicValue != null && musicSlider != null) musicValue.text = Mathf.RoundToInt(musicSlider.value * 100f) + "%";
        if (sfxValue != null && sfxSlider != null) sfxValue.text = Mathf.RoundToInt(sfxSlider.value * 100f) + "%";
    }
}
