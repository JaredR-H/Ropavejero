using System.Collections.Generic;
using UnityEngine;

/// Opciones de pantalla y graficos: se guardan en PlayerPrefs y se aplican solas al abrir el juego.
/// (Volumen: AudioManager. Idioma: Loc.)
public static class GameSettings
{
    const string KeyW = "set_res_w", KeyH = "set_res_h", KeyFull = "set_full", KeyQuality = "set_quality", KeyVsync = "set_vsync";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySaved()
    {
        if (PlayerPrefs.HasKey(KeyQuality)) QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality), 0, QualitySettings.names.Length - 1), true);
        if (PlayerPrefs.HasKey(KeyVsync)) QualitySettings.vSyncCount = PlayerPrefs.GetInt(KeyVsync) == 1 ? 1 : 0;
        if (PlayerPrefs.HasKey(KeyW))
        {
            bool full = PlayerPrefs.GetInt(KeyFull, 1) == 1;
            Screen.SetResolution(PlayerPrefs.GetInt(KeyW), PlayerPrefs.GetInt(KeyH), full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }

    // ---------- Pantalla ----------
    public static bool Fullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

    public static void SetFullscreen(bool full)
    {
        Vector2Int r = CurrentResolution;
        Screen.SetResolution(r.x, r.y, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        PlayerPrefs.SetInt(KeyFull, full ? 1 : 0);
        Save(r);
    }

    static List<Vector2Int> resolutions;

    /// Resoluciones del monitor (sin repetir, de menor a mayor, desde 1024x576).
    public static List<Vector2Int> Resolutions
    {
        get
        {
            if (resolutions != null) return resolutions;
            resolutions = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 1024 && v.y >= 576 && !resolutions.Contains(v)) resolutions.Add(v);
            }
            if (resolutions.Count == 0) resolutions.Add(new Vector2Int(Screen.width, Screen.height));
            resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return resolutions;
        }
    }

    public static Vector2Int CurrentResolution =>
        PlayerPrefs.HasKey(KeyW) ? new Vector2Int(PlayerPrefs.GetInt(KeyW), PlayerPrefs.GetInt(KeyH)) : new Vector2Int(Screen.width, Screen.height);

    public static int CurrentResolutionIndex
    {
        get
        {
            var list = Resolutions;
            Vector2Int cur = CurrentResolution;
            int best = list.Count - 1;
            for (int i = 0; i < list.Count; i++) if (list[i] == cur) return i;
            return best;
        }
    }

    public static void SetResolution(int index)
    {
        var list = Resolutions;
        if (list.Count == 0) return;
        Vector2Int r = list[Mathf.Clamp(index, 0, list.Count - 1)];
        Screen.SetResolution(r.x, r.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        Save(r);
    }

    static void Save(Vector2Int r)
    {
        PlayerPrefs.SetInt(KeyW, r.x);
        PlayerPrefs.SetInt(KeyH, r.y);
        PlayerPrefs.Save();
    }

    // ---------- Graficos ----------
    public static int Quality => QualitySettings.GetQualityLevel();

    public static void SetQuality(int level)
    {
        bool vsync = VSync;
        QualitySettings.SetQualityLevel(Mathf.Clamp(level, 0, QualitySettings.names.Length - 1), true);
        QualitySettings.vSyncCount = vsync ? 1 : 0;              // el nivel de calidad lo cambia: se respeta lo elegido
        PlayerPrefs.SetInt(KeyQuality, QualitySettings.GetQualityLevel());
        PlayerPrefs.Save();
        GraphicsTier.Notify();                                   // luces, sombras, motas y post-procesado se ajustan
    }

    /// Nombre de cada nivel de calidad en el idioma actual (Muy bajo / Bajo / Medio / Alto...).
    public static string[] QualityNames()
    {
        string[] names = QualitySettings.names;
        var result = new string[names.Length];
        for (int i = 0; i < names.Length; i++) result[i] = TranslateQuality(names[i]);
        return result;
    }

    static string TranslateQuality(string n)
    {
        switch (n.Replace(" ", "").ToLowerInvariant())
        {
            case "verylow": return Loc.Pick("Muy bajo", "Very low", "Muito baixo");
            case "low": case "performant": return Loc.Pick("Bajo", "Low", "Baixo");
            case "medium": case "balanced": return Loc.Pick("Medio", "Medium", "Médio");
            case "high": case "highfidelity": return Loc.Pick("Alto", "High", "Alto");
            case "veryhigh": return Loc.Pick("Muy alto", "Very high", "Muito alto");
            case "ultra": return "Ultra";
            default: return n;
        }
    }

    public static bool VSync => QualitySettings.vSyncCount > 0;

    public static void SetVSync(bool on)
    {
        QualitySettings.vSyncCount = on ? 1 : 0;
        PlayerPrefs.SetInt(KeyVsync, on ? 1 : 0);
        PlayerPrefs.Save();
    }
}
