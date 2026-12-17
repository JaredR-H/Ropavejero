using TMPro;
using UnityEngine;

/// Texto de la UI en los 3 idiomas: cambia solo cuando cambias el idioma en Opciones.
/// Ponlo en cualquier objeto con un TextMeshPro y escribe las 3 versiones.
[RequireComponent(typeof(TMP_Text))]
public class LocText : MonoBehaviour
{
    [SerializeField] string es;
    [SerializeField] string en;
    [SerializeField] string pt;
    [Tooltip("Muestra el texto en MAYUSCULAS.")]
    [SerializeField] bool upperCase;

    TMP_Text text;

    public void Set(string spanish, string english, string portuguese, bool upper)
    {
        es = spanish; en = english; pt = portuguese; upperCase = upper;
        Refresh();
    }

    void OnEnable()
    {
        Loc.Changed += Refresh;
        Refresh();
    }

    void OnDisable() => Loc.Changed -= Refresh;

    void Refresh()
    {
        if (text == null) text = GetComponent<TMP_Text>();
        if (text == null || string.IsNullOrEmpty(es)) return;
        string s = Loc.Pick(es, en, pt);
        text.text = upperCase ? s.ToUpper() : s;
    }
}
