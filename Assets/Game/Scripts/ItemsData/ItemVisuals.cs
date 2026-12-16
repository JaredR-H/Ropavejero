using UnityEngine;

/// Texturas generadas por codigo para resaltar objetos: rayos de luz (como el aura de la animacion) y un brillo
/// redondo suave. Asi no hace falta dibujarlas (si quieres, puedes reemplazarlas con las tuyas en los componentes).
public static class ItemVisuals
{
    static Sprite rays, glow, dot;

    /// Rayos que salen del centro, mas fuertes en el centro y desvanecidos hacia afuera.
    public static Sprite Rays
    {
        get
        {
            if (rays != null) return rays;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var rnd = new System.Random(7);
            int count = 18;
            float[] widths = new float[count];
            float[] lengths = new float[count];
            for (int i = 0; i < count; i++)
            {
                widths[i] = 0.25f + (float)rnd.NextDouble() * 0.35f;
                lengths[i] = 0.55f + (float)rnd.NextDouble() * 0.45f;
            }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f;
                    float seg = ang * count;
                    int i = Mathf.FloorToInt(seg) % count;
                    float local = seg - Mathf.Floor(seg);                       // 0..1 dentro del sector
                    float ray = Mathf.Clamp01(1f - Mathf.Abs(local - 0.5f) / (widths[i] * 0.5f));
                    ray = ray * ray * (3f - 2f * ray);
                    float fade = Mathf.Clamp01(1f - r / lengths[i]);
                    float core = Mathf.Clamp01(1f - r / 0.35f);
                    float a = Mathf.Clamp01(ray * fade * fade * 0.9f + core * core * 0.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            rays = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f);
            return rays;
        }
    }

    /// Brillo redondo suave.
    public static Sprite Glow
    {
        get
        {
            if (glow != null) return glow;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            glow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f);
            return glow;
        }
    }

    /// Puntito para particulas de la UI.
    public static Sprite Dot
    {
        get
        {
            if (dot != null) return dot;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - d) * 2.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return dot;
        }
    }

    static Material unlit;
    /// Material sin luz para que el aura siempre brille.
    public static Material Unlit
    {
        get
        {
            if (unlit != null) return unlit;
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null) unlit = new Material(sh);
            return unlit;
        }
    }
}
