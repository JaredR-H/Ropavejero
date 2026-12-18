using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Titileo de antorcha / vela para una Light2D: la intensidad, el radio y el color bailan con ruido suave,
/// y la luz tiembla un poquito de sitio (las sombras se mueven como con fuego real).
/// En calidad Baja la antorcha no proyecta sombras.
[RequireComponent(typeof(Light2D))]
public class TorchFlicker : MonoBehaviour
{
    [Tooltip("Cuanto varia la intensidad (0,2 = +-20%).")]
    [SerializeField, Range(0f, 0.6f)] float intensityAmount = 0.18f;
    [Tooltip("Cuanto varia el radio.")]
    [SerializeField, Range(0f, 0.3f)] float radiusAmount = 0.06f;
    [Tooltip("Velocidad del titileo.")]
    [SerializeField] float speed = 6f;
    [Tooltip("Temblor de la posicion (unidades del mundo).")]
    [SerializeField] float jitter = 0.03f;
    [Tooltip("Colores entre los que oscila (transparente = usa el color de la luz).")]
    [SerializeField] Color colorA = new Color(0, 0, 0, 0);
    [SerializeField] Color colorB = new Color(0, 0, 0, 0);
    [Tooltip("Proyecta sombras (en calidad Media y Alta).")]
    [SerializeField] bool castShadows = true;

    /// Antorchas encendidas (las usa DynamicShadow para proyectar sombras).
    public static readonly List<TorchFlicker> Active = new List<TorchFlicker>();
    public Light2D Light => l;
    public float BaseRadius => baseRadius;
    public float BaseIntensity => baseIntensity;

    Light2D l;
    float baseIntensity, baseRadius, seed;
    Vector3 basePos;

    void Awake()
    {
        l = GetComponent<Light2D>();
        baseIntensity = l.intensity;
        baseRadius = l.pointLightOuterRadius;
        basePos = transform.localPosition;
        seed = Random.value * 100f;
        if (colorA.a <= 0f) colorA = l.color;
        if (colorB.a <= 0f) colorB = l.color;
    }

    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
        ShadowLights.Add(l);
        GraphicsTier.Changed += ApplyTier;
        ApplyTier();
    }

    void OnDisable()
    {
        Active.Remove(this);
        ShadowLights.Remove(l);
        GraphicsTier.Changed -= ApplyTier;
    }

    void ApplyTier() => l.shadowsEnabled = castShadows && !GraphicsTier.Low;

    void Update()
    {
        float t = Time.time * speed;
        float n1 = Mathf.PerlinNoise(seed, t);
        float n2 = Mathf.PerlinNoise(seed + 17.3f, t * 0.45f);
        float f = (n1 * 0.7f + n2 * 0.3f) * 2f - 1f;              // -1..1
        l.intensity = baseIntensity * (1f + f * intensityAmount);
        l.pointLightOuterRadius = baseRadius * (1f + f * radiusAmount);
        l.color = Color.Lerp(colorA, colorB, n2);
        if (jitter > 0f)
        {
            float jx = Mathf.PerlinNoise(seed + 3.1f, t * 0.8f) * 2f - 1f;
            float jy = Mathf.PerlinNoise(seed + 7.7f, t * 0.8f) * 2f - 1f;
            transform.localPosition = basePos + new Vector3(jx, jy, 0f) * jitter;
        }
    }
}
