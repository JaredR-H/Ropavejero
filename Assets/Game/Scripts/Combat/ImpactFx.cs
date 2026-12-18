using UnityEngine;

/// Piezas de efectos de impacto que comparten enemigos y jefe: piedras disparadas, onda expansiva, mancha quemada y
/// la explosion completa (fogonazo de luz real, subida de la luz global, onda, piedras, mancha).
public static class ImpactFx
{
    static Material lit;

    static Material Lit
    {
        get
        {
            if (lit != null) return lit;
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            lit = new Material(sh) { name = "ImpactFx Lit" };
            return lit;
        }
    }

    /// Piedras que saltan en parabola en todas las direcciones, rebotan y se desvanecen (como las del jefe).
    public static void Rocks(Vector2 center, int count, float minSpeed, float maxSpeed, int layerId, int order, float sizeMul = 1f)
    {
        var set = BossFxSprites.Rocks;
        if (set == null || set.Length == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            d.y *= 0.75f;
            Sprite rock = set[Random.Range(0, set.Length)];
            if (rock == null) continue;
            float w = Mathf.Max(0.01f, rock.bounds.size.x);
            float size = Random.Range(0.22f, 0.42f) * sizeMul / w;
            FxBit.Spawn(rock, center + d * 0.3f, layerId, order + 1, Lit)
                 .Move(d * Random.Range(minSpeed, maxSpeed), 1.5f).Arc(0.1f, Random.Range(4f, 7.5f), 28f, 1)
                 .Spin(Random.Range(-540f, 540f)).Scale(size, size).Fade(0.75f).Life(Random.Range(1.2f, 1.7f));
        }
    }

    /// Onda expansiva: anillo que se abre hasta 'radius'.
    public static void Shockwave(Vector2 center, float radius, float time, Color color, int layerId, int order)
    {
        Sprite ring = BossFxSprites.Ring;
        float rw = Mathf.Max(0.01f, ring.bounds.size.x);
        FxBit.Spawn(ring, center, layerId, order, ItemVisuals.Unlit)
             .Scale(0.4f / rw, radius * 2f / rw, true).Tint(color).Fade(0.25f).Life(time);
    }

    /// Mancha negra de quemado en el suelo: se queda 'hold' segundos y se desvanece en 'fade'.
    public static void Scorch(Vector2 center, float size, float hold, float fade, int layerId, int order)
    {
        float life = hold + fade;
        float k = hold / Mathf.Max(0.01f, life);
        Sprite glow = ItemVisuals.Glow;
        float gw = Mathf.Max(0.01f, glow.bounds.size.x);
        FxBit.Spawn(glow, center, layerId, order, ItemVisuals.Unlit)
             .Scale(size * 1.3f / gw, size * 1.3f / gw).Tint(new Color(0.03f, 0.015f, 0.02f, 0.85f)).Fade(k).Life(life);
        Sprite crack = BossFxSprites.Crater;
        float cw = Mathf.Max(0.01f, crack.bounds.size.x);
        FxBit.Spawn(crack, center, layerId, order + 1, ItemVisuals.Unlit)
             .Scale(size * 0.8f / cw, size * 0.8f / cw).Pop(0.12f).Flip(Random.value < 0.5f)
             .Tint(new Color(0.12f, 0.05f, 0.03f, 0.75f)).Fade(k).Life(life);
    }

    /// Explosion completa: fogonazo de luz real (con sombras), sube un poco la luz global, nucleo y anillo con brillo,
    /// onda expansiva, piedras en todas direcciones y mancha quemada.
    public static void Explosion(Vector2 center, float radius, Color color, int layerId, int order,
                                 float globalAdd = 0.25f, int rocks = 10, bool scorch = true)
    {
        HitFx.LightBurst(center, color, 4.5f, radius * 2.6f, 0.45f, true);
        LightingDirector.FlashGlobal(globalAdd, 0.5f);
        LightingDirector.Pulse(1.2f, 0.25f, 0.35f);
        HitFx.Flash(center, color, radius * 0.6f);
        Shockwave(center, radius * 1.4f, 0.4f, new Color(1f, 0.85f, 0.6f, 0.9f), layerId, order + 2);
        Rocks(center, rocks, 2.5f, 6.5f, layerId, order);
        if (scorch) Scorch(center, radius * 0.9f, 2.5f, 2f, layerId, order - 20);
    }
}
