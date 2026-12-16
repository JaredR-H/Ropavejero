using UnityEngine;

/// Idiomas del juego. El menu de opciones cambia Loc.Current; los textos que usan LocalizedText se actualizan solos.
public enum Language { Spanish = 0, English = 1, Portuguese = 2 }

public static class Loc
{
    const string Key = "language";
    static Language? current;

    /// Aviso: cambio el idioma.
    public static event System.Action Changed;

    public static Language Current
    {
        get
        {
            if (!current.HasValue) current = (Language)PlayerPrefs.GetInt(Key, (int)Language.Spanish);
            return current.Value;
        }
        set
        {
            if (current.HasValue && current.Value == value) return;
            current = value;
            PlayerPrefs.SetInt(Key, (int)value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    /// Elige el texto del idioma actual (si falta, usa el espanol).
    public static string Pick(string es, string en, string pt)
    {
        switch (Current)
        {
            case Language.English: return string.IsNullOrEmpty(en) ? es : en;
            case Language.Portuguese: return string.IsNullOrEmpty(pt) ? es : pt;
            default: return es;
        }
    }
}

/// Un texto en los 3 idiomas del juego.
[System.Serializable]
public class LocalizedText
{
    [TextArea(1, 3)] public string es;
    [TextArea(1, 3)] public string en;
    [TextArea(1, 3)] public string pt;

    public LocalizedText() { }
    public LocalizedText(string es, string en, string pt)
    {
        this.es = es;
        this.en = en;
        this.pt = pt;
    }

    public string Get() => Loc.Pick(es, en, pt);
    public override string ToString() => Get();
}
