using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Iluminacion general de la escena: luz global, post-procesado (bloom, color, vineta, grano) y su calidad.
///  - Enciende el post-procesado en la camara.
///  - Calidad Baja: sin bloom ni grano. Media: bloom. Alta: bloom de alta calidad + grano.
///  - Solo UNA luz global a la vez: durante el juego la suya; en Game Over / Victoria se apaga y se encienden
///    las otras luces globales de la escena (por ejemplo la de la pantalla de Game Over).
/// La crea Ropavejero > Iluminacion > 2. Crear iluminacion de escena (en Game y en Tutorial).
public class LightingDirector : MonoBehaviour
{
    [SerializeField] Volume volume;
    [SerializeField] Light2D globalLight;

    static LightingDirector instance;
    float pulseBloom, pulseExposure, pulseTime, pulseLeft;
    float baseBloom = -1f, baseExposure;
    Bloom rtBloom;
    ColorAdjustments rtColor;

    /// Pulso breve del post-procesado (golpes): suma bloom y exposicion y vuelve a lo normal en 'time' segundos.
    public static void Pulse(float bloomAdd, float exposureAdd, float time)
    {
        var d = instance;
        if (d == null) return;
        // Si ya hay un pulso mas fuerte en curso, se queda el mas fuerte
        float current = d.pulseLeft > 0f ? d.pulseBloom * d.pulseLeft / Mathf.Max(0.001f, d.pulseTime) : 0f;
        if (bloomAdd < current) return;
        d.pulseBloom = bloomAdd;
        d.pulseExposure = exposureAdd;
        d.pulseTime = Mathf.Max(0.02f, time);
        d.pulseLeft = d.pulseTime;
    }

    float flashAdd, flashTime, flashLeft, globalBase = -1f, flashRise, flashRiseLeft;
    Color flashColor, globalBaseColor;
    bool flashTinted;

    /// Sube un momento la luz global (explosiones, grito del jefe) y vuelve sola en 'time' segundos.
    public static void FlashGlobal(float add, float time) => FlashGlobal(add, time, Color.clear, 0f);

    /// Igual, pero tinendo la luz global hacia 'tint' (Color.clear = sin cambiar color) y subiendo en 'rise' segundos
    /// antes de bajar en 'time' (flash "progresivo").
    public static void FlashGlobal(float add, float time, Color tint, float rise)
    {
        var d = instance;
        if (d == null || d.globalLight == null) return;
        float current = d.flashLeft > 0f ? d.flashAdd * d.flashLeft / Mathf.Max(0.001f, d.flashTime) : 0f;
        if (add < current) return;
        if (d.globalBase < 0f) { d.globalBase = d.globalLight.intensity; d.globalBaseColor = d.globalLight.color; }
        d.flashAdd = add;
        d.flashTime = Mathf.Max(0.02f, time);
        d.flashLeft = d.flashTime;
        d.flashRise = Mathf.Max(0f, rise);
        d.flashRiseLeft = d.flashRise;
        d.flashTinted = tint.a > 0f;
        d.flashColor = tint;
    }

    VolumeProfile runtimeProfile;
    Camera lastCam;
    readonly List<Light2D> otherGlobals = new List<Light2D>();
    bool? lastEnd;

    void Start()
    {
        foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l != globalLight && l.lightType == Light2D.LightType.Global) otherGlobals.Add(l);
        SwitchGlobals(true);
    }

    void Update()
    {
        SwitchGlobals(false);
        UpdatePulse();
    }

    void UpdatePulse()
    {
        if (flashLeft > 0f && globalLight != null)
        {
            float fk;
            if (flashRiseLeft > 0f)
            {
                flashRiseLeft = Mathf.Max(0f, flashRiseLeft - Time.unscaledDeltaTime);
                float r = 1f - flashRiseLeft / Mathf.Max(0.001f, flashRise);
                fk = r * r;                                            // sube acelerando
            }
            else
            {
                flashLeft = Mathf.Max(0f, flashLeft - Time.unscaledDeltaTime);
                fk = flashLeft / flashTime;
                fk *= fk;
            }
            globalLight.intensity = globalBase + flashAdd * fk;
            globalLight.color = flashTinted ? Color.Lerp(globalBaseColor, flashColor, fk) : globalLight.color;
            if (flashLeft <= 0f && flashTinted) globalLight.color = globalBaseColor;
        }
        if (runtimeProfile == null) return;
        if (rtBloom == null) runtimeProfile.TryGet(out rtBloom);
        if (rtColor == null) runtimeProfile.TryGet(out rtColor);
        if (baseBloom < 0f)
        {
            baseBloom = rtBloom != null ? rtBloom.intensity.value : 0f;
            baseExposure = rtColor != null ? rtColor.postExposure.value : 0f;
        }
        if (pulseLeft <= 0f && pulseTime <= 0f) return;
        pulseLeft = Mathf.Max(0f, pulseLeft - Time.unscaledDeltaTime);
        float k = pulseTime > 0f ? pulseLeft / pulseTime : 0f;
        k *= k;
        if (rtBloom != null) rtBloom.intensity.Override(baseBloom + pulseBloom * k);
        if (rtColor != null) rtColor.postExposure.Override(baseExposure + pulseExposure * k);
        if (pulseLeft <= 0f) pulseTime = 0f;
    }

    void SwitchGlobals(bool force)
    {
        var gm = GameManager.Instance;
        bool end = gm != null && (gm.State == GameState.GameOver || gm.State == GameState.Win);
        if (!force && lastEnd == end) return;
        lastEnd = end;
        if (globalLight != null) globalLight.enabled = !end;
        foreach (var l in otherGlobals) if (l != null) l.enabled = end;
    }

    public Light2D GlobalLight => globalLight;

    void OnEnable()
    {
        instance = this;
        GraphicsTier.Changed += ApplyTier;
        ApplyTier();
    }

    void OnDisable() => GraphicsTier.Changed -= ApplyTier;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || cam == lastCam) return;
        lastCam = cam;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null) data.renderPostProcessing = true;
    }

    void ApplyTier()
    {
        if (volume == null) return;
        if (runtimeProfile == null) runtimeProfile = volume.profile;     // copia: no toca el asset
        int t = GraphicsTier.Tier;
        if (runtimeProfile.TryGet(out Bloom bloom))
        {
            bloom.active = t > 0;
            bloom.highQualityFiltering.Override(t == 2);
        }
        if (runtimeProfile.TryGet(out FilmGrain grain)) grain.active = t == 2;
    }
}
