using System;
using UnityEngine;

/// Nivel grafico del juego segun la Calidad elegida en Opciones:
///  0 = Bajo   (sin sombras, sin luces de enemigos/proyectiles, sin motas, sin bloom)
///  1 = Medio  (sombras de antorchas, todas las luces, la mitad de motas, bloom)
///  2 = Alto   (todo, motas completas, grano de pelicula, bloom de alta calidad)
/// Se reparte solo entre los niveles de Calidad del proyecto (3, 6 o los que haya).
public static class GraphicsTier
{
    public static event Action Changed;

    public static int Tier
    {
        get
        {
            int n = QualitySettings.names.Length;
            if (n <= 1) return 2;
            float t = QualitySettings.GetQualityLevel() / (float)(n - 1);
            return t < 0.34f ? 0 : t < 0.67f ? 1 : 2;
        }
    }

    public static bool Low => Tier == 0;
    public static bool High => Tier == 2;

    /// Lo llama GameSettings al cambiar la calidad.
    public static void Notify() => Changed?.Invoke();
}
