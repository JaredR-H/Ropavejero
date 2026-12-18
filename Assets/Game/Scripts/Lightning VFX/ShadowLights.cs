using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Luces que hacen proyectar las sombras dinamicas (DynamicShadow): antorchas, explosiones, destellos de golpe,
/// el fuego del AreaEnemy, los rayos del jefe... Las auras de los personajes y el brillo de las armas NO entran.
public static class ShadowLights
{
    public static readonly List<Light2D> Active = new List<Light2D>();

    public static void Add(Light2D l)
    {
        if (l != null && !Active.Contains(l)) Active.Add(l);
    }

    public static void Remove(Light2D l) => Active.Remove(l);
}

/// Ponlo en un objeto con Light 2D para que esa luz haga proyectar sombras dinamicas mientras este encendida.
[RequireComponent(typeof(Light2D))]
public class ShadowLightSource : MonoBehaviour
{
    Light2D l;
    void Awake() => l = GetComponent<Light2D>();
    void OnEnable() => ShadowLights.Add(l);
    void OnDisable() => ShadowLights.Remove(l);
}
