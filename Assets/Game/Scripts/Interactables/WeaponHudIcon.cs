using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// Icono del arma en el HUD (esquina superior izquierda). Esta oculto mientras el jugador no tiene el arma
/// y aparece con squash & stretch y un destello blanco al recogerla. En el juego normal ya se ve desde el inicio.
/// Va en la Image del icono (con un CanvasGroup).
[RequireComponent(typeof(CanvasGroup))]
public class WeaponHudIcon : MonoBehaviour
{
    [Tooltip("Opcional: Image blanca encima del icono (misma forma) para el destello al aparecer.")]
    [SerializeField] Image flash;
    [SerializeField] float popTime = 0.5f;
    [Tooltip("Cuanto crece al aparecer (2 = el doble).")]
    [SerializeField] float popScale = 2.2f;

    CanvasGroup group;
    PlayerAttack attack;
    Vector3 baseScale;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        baseScale = transform.localScale;
        if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
    }

    void OnEnable() => PlayerAttack.WeaponUnlocked += OnUnlocked;
    void OnDisable() => PlayerAttack.WeaponUnlocked -= OnUnlocked;

    void Start()
    {
        attack = FindFirstObjectByType<PlayerAttack>();
        group.alpha = attack == null || attack.HasWeapon ? 1f : 0f;
    }

    void OnUnlocked() => StartCoroutine(Pop());

    IEnumerator Pop()
    {
        float t = 0f;
        while (t < popTime)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = Mathf.Clamp01(t / popTime);
            group.alpha = Mathf.Clamp01(k * 4f);
            // Entra grande y se asienta rebotando (se aplasta y estira)
            float size = Mathf.Lerp(popScale, 1f, 1f - (1f - k) * (1f - k));
            float spring = Mathf.Exp(-k * 6f) * Mathf.Cos(k * 18f);
            transform.localScale = new Vector3(baseScale.x * size * (1f + 0.2f * spring), baseScale.y * size * (1f - 0.2f * spring), baseScale.z);
            if (flash != null) flash.color = new Color(1f, 1f, 1f, 1f - k);
            yield return null;
        }
        transform.localScale = baseScale;
        group.alpha = 1f;
        if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
    }
}
