using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// El TEXTO del boton reacciona igual que el boton: squash & stretch al pasar el mouse (o seleccionarlo con
/// teclado/mando) y al hacer clic, y cambia de color con los mismos colores del Button (Normal, Highlighted,
/// Pressed, Selected, Disabled). Funciona con el juego en pausa.
/// Ponlo en el objeto del Button (o usa Ropavejero > UI > Efecto en botones para todos).
[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class ButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
                          ISelectHandler, IDeselectHandler
{
    [Tooltip("Texto del boton (vacio = el primer TextMeshPro hijo).")]
    [SerializeField] TMP_Text text;

    [Header("Squash & stretch del texto")]
    [SerializeField] float hoverScale = 1.1f;
    [Tooltip("Aplastado al presionar (x se ensancha, y se aplasta).")]
    [SerializeField] Vector2 pressSquash = new Vector2(1.15f, 0.82f);
    [Tooltip("Rebote al soltar el clic.")]
    [SerializeField] float clickPunch = 0.25f;
    [SerializeField] float spring = 220f;
    [SerializeField] float damping = 14f;

    [Header("Color del texto")]
    [Tooltip("Usa los colores del Button (multiplicados por el color original del texto).")]
    [SerializeField] bool useButtonColors = true;
    [SerializeField] Color hoverColor = new Color32(0xFF, 0xF1, 0xC4, 0xFF);
    [SerializeField] Color pressedColor = new Color32(0xD8, 0xC8, 0xA8, 0xFF);
    [SerializeField] Color disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);

    [Header("Sonido")]
    [SerializeField] bool hoverSound = true;

    Button button;
    Color baseColor;
    bool hovered, pressed, selected;
    Vector2 scale = Vector2.one, velocity;
    bool ready;

    void Awake()
    {
        button = GetComponent<Button>();
        if (text == null) text = GetComponentInChildren<TMP_Text>(true);
        if (text != null) baseColor = text.color;
        ready = text != null;
    }

    void OnDisable()
    {
        hovered = pressed = selected = false;
        scale = Vector2.one;
        velocity = Vector2.zero;
        if (ready) { text.rectTransform.localScale = Vector3.one; text.color = baseColor; }
    }

    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        if (hoverSound && button.IsInteractable()) Sfx.Play(SfxId.UIHover);
    }

    public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) pressed = true; }

    public void OnPointerUp(PointerEventData e)
    {
        if (!pressed) return;
        pressed = false;
        if (button.IsInteractable()) velocity += new Vector2(-clickPunch, clickPunch) * 20f;   // rebote: se estira hacia arriba
    }

    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;

    void Update()
    {
        if (!ready) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool interactable = button.IsInteractable();

        // Escala objetivo
        Vector2 target = Vector2.one;
        if (interactable)
        {
            if (pressed) target = pressSquash;
            else if (hovered || selected) target = Vector2.one * hoverScale;
        }
        Vector2 force = (target - scale) * spring - velocity * damping;
        velocity += force * dt;
        scale += velocity * dt;
        text.rectTransform.localScale = new Vector3(scale.x, scale.y, 1f);

        // Color
        Color tint;
        if (useButtonColors)
        {
            ColorBlock c = button.colors;
            Color state = !interactable ? c.disabledColor : pressed ? c.pressedColor : hovered ? c.highlightedColor : selected ? c.selectedColor : c.normalColor;
            tint = baseColor * state * c.colorMultiplier;
            tint.a = baseColor.a * state.a;
            // Si el Button usa blanco en todos los estados, se usan los colores propios para que se note
            if (state == Color.white && interactable && (pressed || hovered || selected)) tint = pressed ? pressedColor : hoverColor;
        }
        else tint = !interactable ? disabledColor : pressed ? pressedColor : (hovered || selected) ? hoverColor : baseColor;
        text.color = Color.Lerp(text.color, tint, 1f - Mathf.Exp(-20f * dt));
    }
}
