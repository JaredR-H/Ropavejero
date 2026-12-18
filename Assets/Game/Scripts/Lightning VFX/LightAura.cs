using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Luz (Light2D) que acompana a un personaje, proyectil u objeto para separarlo del fondo oscuro.
///  - Se apaga/enciende con el sprite que sigue (y se desvanece con su transparencia).
///  - En calidad Baja se apagan las de enemigos, proyectiles y trampas (rendimiento).
/// La agrega Ropavejero > Iluminacion > 4. Luces, bordes y sombras. Ajusta la luz en su Light 2D.
[RequireComponent(typeof(Light2D))]
[DisallowMultipleComponent]
public class LightAura : MonoBehaviour
{
    public enum Kind { Player, Enemy, Boss, Projectile, Pickup, Trap, Other }

    [SerializeField] Kind kind = Kind.Other;
    [Tooltip("Sprite al que pertenece la luz: si se oculta o se vuelve transparente, la luz tambien.")]
    [SerializeField] SpriteRenderer follow;
    [Tooltip("Pulso suave de la intensidad (0 = fija).")]
    [SerializeField, Range(0f, 1f)] float pulse = 0f;
    [SerializeField] float pulseSpeed = 1.2f;

    Light2D light2D;
    float baseIntensity;
    bool allowed = true;
    float seed;

    /// Intensidad base (sin pulso ni transparencia). Otros scripts pueden cambiarla.
    public float BaseIntensity { get => baseIntensity; set => baseIntensity = value; }
    public Light2D Light => light2D;

    /// Configura el aura por codigo (luces creadas al jugar).
    public void Setup(Kind k, SpriteRenderer followRenderer)
    {
        kind = k;
        follow = followRenderer;
        ApplyTier();
    }

    void Awake()
    {
        light2D = GetComponent<Light2D>();
        baseIntensity = light2D.intensity;
        seed = Random.value * 10f;
    }

    void OnEnable()
    {
        GraphicsTier.Changed += ApplyTier;
        ApplyTier();
    }

    void OnDisable() => GraphicsTier.Changed -= ApplyTier;

    void ApplyTier()
    {
        bool low = GraphicsTier.Low;
        allowed = !(low && (kind == Kind.Enemy || kind == Kind.Projectile || kind == Kind.Trap));
    }

    void LateUpdate()
    {
        float k = allowed ? 1f : 0f;
        if (follow != null)
        {
            if (!follow.enabled || !follow.gameObject.activeInHierarchy || follow.sprite == null) k = 0f;
            else k *= follow.color.a;
        }
        if (pulse > 0f) k *= 1f + pulse * Mathf.Sin((Time.time + seed) * pulseSpeed * Mathf.PI * 2f);
        float i = baseIntensity * k;
        light2D.intensity = i;
        bool on = i > 0.001f;
        if (light2D.enabled != on) light2D.enabled = on;
    }
}
