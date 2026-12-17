using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[CreateAssetMenu(menuName = "Ropavejero/Translations", fileName = "Translations")]
public class Translations : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [TextArea(1, 4)] public string es;
        [TextArea(1, 4)] public string en;
        [TextArea(1, 4)] public string pt;
    }

    public List<Entry> entries = new List<Entry>();
}

/// Traduce textos en espanol al idioma actual.
///  Tr.T("¡Sala completada!")            -> "Room cleared!"
///  Tr.F("Objeto {0}/{1}", 2, 3)          -> "Item 2/3"
/// Si un texto no esta en la tabla (o le falta esa traduccion), se deja en espanol.
public static class Tr
{
    static Dictionary<string, Translations.Entry> exact, loose;

    static void Load()
    {
        exact = new Dictionary<string, Translations.Entry>();
        loose = new Dictionary<string, Translations.Entry>();
        var asset = Resources.Load<Translations>("Translations");
        if (asset == null) return;
        foreach (var e in asset.entries)
        {
            if (e == null || string.IsNullOrEmpty(e.es)) continue;
            string k = e.es.Trim();
            exact[k] = e;
            loose[Key(k)] = e;
        }
    }

    /// Vuelve a leer la tabla (despues de importar).
    public static void Reload() { exact = null; loose = null; }

    static string Key(string s) => s.Trim().ToUpperInvariant();

    public static bool Has(string es)
    {
        if (string.IsNullOrEmpty(es)) return false;
        if (exact == null) Load();
        return exact.ContainsKey(es.Trim()) || loose.ContainsKey(Key(es));
    }

    public static string T(string es)
    {
        if (string.IsNullOrEmpty(es) || Loc.Current == Language.Spanish) return es;
        if (exact == null) Load();
        string k = es.Trim();
        bool upper = false;
        if (!exact.TryGetValue(k, out var e))
        {
            if (!loose.TryGetValue(Key(k), out e)) return es;
            upper = k == k.ToUpperInvariant() && k != k.ToLowerInvariant();     // el original esta en MAYUSCULAS
        }
        string t = Loc.Current == Language.English ? e.en : e.pt;
        if (string.IsNullOrEmpty(t)) return es;
        return upper ? t.ToUpperInvariant() : t;
    }

    public static string F(string esFormat, params object[] args)
    {
        try { return string.Format(T(esFormat), args); }
        catch (FormatException) { return string.Format(esFormat, args); }
    }
}

/// Traduce SOLO todos los textos (TextMeshPro): al cargar cada escena, al cambiar el idioma y CADA VEZ que un texto
/// aparece o cambia (salas que se crean al jugar, carteles que se activan, textos que pone el codigo).
/// Recuerda el texto original en espanol de cada uno. Los que tienen LocText o NoTranslate se dejan quietos.
public static class AutoTranslate
{
    static readonly HashSet<TMP_Text> pending = new HashSet<TMP_Text>();
    static readonly List<TMP_Text> buffer = new List<TMP_Text>();
    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => TranslateAll();
            Loc.Changed += TranslateAll;
            // TextMeshPro avisa cada vez que un texto se genera (al aparecer o al cambiar)
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            var go = new GameObject("[AutoTranslate]");
            go.hideFlags = HideFlags.HideInHierarchy;
            Object.DontDestroyOnLoad(go);
            go.AddComponent<AutoTranslateRunner>();
        }
        TranslateAll();
    }

    static void OnTextChanged(Object obj)
    {
        // No se cambia aqui mismo (estamos dentro del dibujado de TMP): se anota y se traduce en LateUpdate
        if (obj is TMP_Text t) pending.Add(t);
    }

    internal static void FlushPending()
    {
        if (pending.Count == 0) return;
        buffer.Clear();
        buffer.AddRange(pending);
        pending.Clear();
        foreach (var t in buffer) Translate(t);
    }

    public static void TranslateAll()
    {
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Translate(t);
    }

    public static void Translate(TMP_Text t)
    {
        if (t == null || t.GetComponent<LocText>() != null || t.GetComponent<NoTranslate>() != null) return;
        var state = t.GetComponent<TranslatedText>();
        if (state == null)
        {
            if (!Tr.Has(t.text)) return;                      // no es un texto de la tabla (numeros, nombres...)
            state = t.gameObject.AddComponent<TranslatedText>();
            state.hideFlags = HideFlags.HideInInspector;
            state.original = t.text;
        }
        else if (t.text != state.applied && t.text != state.original)
        {
            // Lo cambio el codigo: si el nuevo texto esta en la tabla, ese es el nuevo original
            if (!Tr.Has(t.text)) return;
            state.original = t.text;
        }
        string target = Tr.T(state.original);
        state.applied = target;
        if (t.text != target) t.text = target;
    }
}