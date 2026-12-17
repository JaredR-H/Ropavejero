using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Selector "<  Valor  >": las flechas cambian entre opciones (idioma, pantalla, resolucion, graficos...).
public class OptionSelector : MonoBehaviour
{
    [SerializeField] TMP_Text valueText;
    [SerializeField] Button leftButton;
    [SerializeField] Button rightButton;

    public event Action<int> Changed;
    public int Index { get; private set; }

    string[] options = new string[0];
    Coroutine pop;

    void Awake()
    {
        if (leftButton != null) leftButton.onClick.AddListener(() => Step(-1));
        if (rightButton != null) rightButton.onClick.AddListener(() => Step(1));
    }

    /// Opciones y cual esta elegida (sin avisar).
    public void Setup(string[] values, int index)
    {
        options = values ?? new string[0];
        Index = options.Length == 0 ? 0 : Mathf.Clamp(index, 0, options.Length - 1);
        Show();
    }

    public void Step(int dir)
    {
        if (options.Length == 0) return;
        Index = (Index + dir + options.Length) % options.Length;
        Show();
        Sfx.Play(SfxId.UIClick);
        if (pop != null) StopCoroutine(pop);
        if (isActiveAndEnabled) pop = StartCoroutine(Pop(dir));
        Changed?.Invoke(Index);
    }

    void Show()
    {
        if (valueText != null) valueText.text = options.Length > 0 ? options[Index] : "-";
    }

    // Solo escala (la posicion la maneja el Horizontal Layout Group; si se mueve, el texto se descentra)
    IEnumerator Pop(int dir)
    {
        RectTransform rt = valueText.rectTransform;
        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.unscaledDeltaTime;
            float k = t / 0.18f;
            float s = 1f + 0.18f * Mathf.Sin(k * Mathf.PI) * (1f - k);
            rt.localScale = new Vector3(s, 2f - s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
        pop = null;
    }
}