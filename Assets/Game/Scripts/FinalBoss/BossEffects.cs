using UnityEngine;

/// Efectos del Ropavejero: ondas expansivas, nubes, piedras, grietas en el suelo y humo de la cabeza.
/// Si no le das sprites, usa unos generados por codigo (se ven bien de entrada; puedes cambiarlos por los tuyos).
public static class BossFxSprites
{
    static Sprite ring, puff, crack;
    static Sprite[] rocks;

    static Texture2D NewTex(int n) =>
        new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

    /// Anillo para la onda expansiva.
    public static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;
            const int n = 256;
            var t = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = 1f - Mathf.Abs(r - 0.86f) / 0.12f;          // anillo con bordes suaves
                    float inner = Mathf.Clamp01(1f - Mathf.Abs(r - 0.8f) / 0.35f) * 0.18f;   // un poco de relleno hacia adentro
                    float a = Mathf.Clamp01(band) * Mathf.Clamp01(band) + inner;
                    if (r > 1f) a = 0f;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                }
            t.Apply();
            ring = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 1 unidad de ancho
            return ring;
        }
    }

    /// Nube de polvo (varios circulos suaves juntos).
    public static Sprite Puff
    {
        get
        {
            if (puff != null) return puff;
            const int n = 128;
            var t = NewTex(n);
            var rnd = new System.Random(3);
            Vector3[] blobs = new Vector3[6];
            for (int i = 0; i < blobs.Length; i++)
            {
                float a = i / (float)blobs.Length * Mathf.PI * 2f;
                float d = i == 0 ? 0f : 0.32f + (float)rnd.NextDouble() * 0.12f;
                blobs[i] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.85f, i == 0 ? 0.5f : 0.3f + (float)rnd.NextDouble() * 0.12f);
            }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = (x + 0.5f) / n * 2f - 1f, py = (y + 0.5f) / n * 2f - 1f;
                    float a = 0f;
                    foreach (var b in blobs)
                    {
                        float d = Mathf.Sqrt((px - b.x) * (px - b.x) + (py - b.y) * (py - b.y)) / b.z;
                        a = Mathf.Max(a, Mathf.Clamp01((1f - d) * 2.2f));
                    }
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            puff = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return puff;
        }
    }

    /// Piedritas irregulares con borde oscuro (3 variantes).
    public static Sprite[] Rocks
    {
        get
        {
            if (rocks != null) return rocks;
            rocks = new Sprite[3];
            var rnd = new System.Random(11);
            Color fill = new Color32(0x8A, 0x7A, 0x72, 0xFF), light = new Color32(0xB0, 0xA2, 0x98, 0xFF), edge = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
            for (int v = 0; v < rocks.Length; v++)
            {
                const int n = 48;
                var t = NewTex(n);
                int pts = 7;
                float[] rad = new float[pts];
                for (int i = 0; i < pts; i++) rad[i] = 0.62f + (float)rnd.NextDouble() * 0.33f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float px = (x + 0.5f) / n * 2f - 1f, py = (y + 0.5f) / n * 2f - 1f;
                        float ang = (Mathf.Atan2(py, px) / (Mathf.PI * 2f) + 1f) % 1f * pts;
                        int i0 = Mathf.FloorToInt(ang) % pts, i1 = (i0 + 1) % pts;
                        float limit = Mathf.Lerp(rad[i0], rad[i1], ang - Mathf.Floor(ang));
                        float r = Mathf.Sqrt(px * px + py * py);
                        Color c = Color.clear;
                        if (r < limit) c = r > limit - 0.18f ? edge : (px + py > 0.2f ? light : fill);
                        t.SetPixel(x, y, c);
                    }
                t.Apply();
                rocks[v] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            }
            return rocks;
        }
    }

    static Sprite flame, star, crater;

    /// Llama (gota apuntando hacia arriba, suave) para el aura de rabia.
    public static Sprite Flame
    {
        get
        {
            if (flame != null) return flame;
            const int n = 64;
            var t = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = (x + 0.5f) / n * 2f - 1f, py = (y + 0.5f) / n * 2f - 1f;
                    // ancho maximo abajo, punta arriba
                    float h = (py + 1f) * 0.5f;                       // 0 abajo, 1 arriba
                    float halfW = Mathf.Lerp(0.75f, 0.02f, Mathf.Pow(h, 0.8f)) * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, 0.25f - h) / 0.25f, 2f)));
                    float d = halfW > 0f ? Mathf.Abs(px) / halfW : 2f;
                    float a = Mathf.Clamp01((1f - d) * 2.5f) * Mathf.Clamp01((1f - h) * 3f) * Mathf.Clamp01(h * 6f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            flame = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.3f), n);
            return flame;
        }
    }

    /// Destello de 4 puntas (brillo de los ojos).
    public static Sprite Star
    {
        get
        {
            if (star != null) return star;
            const int n = 128;
            var t = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = (x + 0.5f) / n * 2f - 1f, py = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float h = Mathf.Clamp01(1f - Mathf.Abs(py) / 0.06f) * Mathf.Clamp01(1f - Mathf.Abs(px));
                    float v = Mathf.Clamp01(1f - Mathf.Abs(px) / 0.06f) * Mathf.Clamp01(1f - Mathf.Abs(py));
                    float core = Mathf.Clamp01(1f - r / 0.3f);
                    float a = Mathf.Clamp01(Mathf.Max(h, v) + core * core);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            star = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return star;
        }
    }

    // Dentro/fuera de un poligono y distancia al borde mas cercano (para el contorno de las piedras)
    static float PolyEdgeDistance(float x, float y, float[] vx, float[] vy, out bool inside)
    {
        inside = false;
        float best = float.MaxValue;
        int cnt = vx.Length;
        for (int i = 0, j = cnt - 1; i < cnt; j = i++)
        {
            if (((vy[i] > y) != (vy[j] > y)) && (x < (vx[j] - vx[i]) * (y - vy[i]) / (vy[j] - vy[i]) + vx[i])) inside = !inside;
            float ex = vx[i] - vx[j], ey = vy[i] - vy[j];
            float len2 = ex * ex + ey * ey;
            float tt = len2 > 0f ? Mathf.Clamp01(((x - vx[j]) * ex + (y - vy[j]) * ey) / len2) : 0f;
            float dx = x - (vx[j] + ex * tt), dy = y - (vy[j] + ey * tt);
            best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy));
        }
        return best;
    }

    /// Crater: centro hundido oscuro, anillo de piedras rotas alrededor y grietas hacia afuera.
    public static Sprite Crater
    {
        get
        {
            if (crater != null) return crater;
            const int n = 256;
            var t = NewTex(n);
            var px = new Color[n * n];
            var rnd = new System.Random(21);
            Color pit = new Color32(0x1E, 0x12, 0x20, 0xE6);
            Color dark = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
            Color stone = new Color32(0x7A, 0x66, 0x6E, 0xFF);
            Color stoneLight = new Color32(0xA8, 0x94, 0x96, 0xFF);

            void Put(int ix, int iy, Color c)
            {
                if (ix < 0 || iy < 0 || ix >= n || iy >= n) return;
                Color o = px[iy * n + ix];
                float a = c.a;
                px[iy * n + ix] = new Color(Mathf.Lerp(o.r, c.r, a), Mathf.Lerp(o.g, c.g, a), Mathf.Lerp(o.b, c.b, a), Mathf.Max(o.a, a));
            }
            float cx = n / 2f, cy = n / 2f;

            // 1) Grietas que salen del borde del crater
            for (int i = 0; i < 9; i++)
            {
                float ang = i / 9f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.5f;
                float x = cx + Mathf.Cos(ang) * 50f, y = cy + Mathf.Sin(ang) * 40f;
                float len = 40f + (float)rnd.NextDouble() * 45f;
                for (float l = 0; l < len; l += 2f)
                {
                    ang += ((float)rnd.NextDouble() - 0.5f) * 0.5f;
                    x += Mathf.Cos(ang) * 2f; y += Mathf.Sin(ang) * 1.6f;
                    float w = Mathf.Lerp(3f, 0.8f, l / len);
                    for (int oy = -2; oy <= 2; oy++)
                        for (int ox = -2; ox <= 2; ox++)
                            if (ox * ox + oy * oy <= w * w) Put(Mathf.RoundToInt(x) + ox, Mathf.RoundToInt(y) + oy, dark);
                }
            }

            // 2) Hoyo central (eliptico, mas oscuro al centro)
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - cx) / 52f, dy = (y - cy) / 42f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 1f) Put(x, y, new Color(pit.r, pit.g, pit.b, Mathf.Lerp(0.95f, 0.55f, d)));
                }

            // 3) Piedras rotas en circulo: poligonos angulosos con borde oscuro y una cara clara
            int shards = 18;
            for (int i = 0; i < shards; i++)
            {
                float ang = i / (float)shards * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.25f;
                float ring = 50f + (float)rnd.NextDouble() * 16f;
                float sx = cx + Mathf.Cos(ang) * ring, sy = cy + Mathf.Sin(ang) * ring * 0.8f;
                float size = 12f + (float)rnd.NextDouble() * 11f;
                int pts = 4 + rnd.Next(2);
                var vx = new float[pts];
                var vy = new float[pts];
                float rot = (float)rnd.NextDouble() * Mathf.PI * 2f;
                for (int k = 0; k < pts; k++)
                {
                    float va = rot + k / (float)pts * Mathf.PI * 2f + ((float)rnd.NextDouble() - 0.5f) * 0.6f;
                    float vr = size * (0.55f + (float)rnd.NextDouble() * 0.45f);
                    vx[k] = Mathf.Cos(va) * vr;
                    vy[k] = Mathf.Sin(va) * vr * 0.8f;
                }
                float lightAng = (float)rnd.NextDouble() * Mathf.PI;            // linea que separa cara clara y oscura
                float lx = Mathf.Cos(lightAng), ly = Mathf.Sin(lightAng);
                int R = Mathf.CeilToInt(size) + 2;
                for (int oy = -R; oy <= R; oy++)
                    for (int ox = -R; ox <= R; ox++)
                    {
                        float dist = PolyEdgeDistance(ox, oy, vx, vy, out bool inside);
                        if (!inside) continue;
                        Color c = dist < 2.2f ? dark : ((ox * lx + oy * ly) > 0f ? stoneLight : stone);
                        Put(Mathf.RoundToInt(sx) + ox, Mathf.RoundToInt(sy) + oy, c);
                    }
            }
            t.SetPixels(px);
            t.Apply();
            crater = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 1 unidad (se escala con Crater Size)
            return crater;
        }
    }

    /// Grieta en el suelo (ramas oscuras desde el centro).
    public static Sprite Crack
    {
        get
        {
            if (crack != null) return crack;
            const int n = 256;
            var t = NewTex(n);
            var px = new Color[n * n];
            var rnd = new System.Random(5);
            Color dark = new Color32(0x1E, 0x12, 0x20, 0xF0);
            void Dot(float x, float y, float w)
            {
                int r = Mathf.CeilToInt(w);
                for (int oy = -r; oy <= r; oy++)
                    for (int ox = -r; ox <= r; ox++)
                    {
                        int ix = Mathf.RoundToInt(x) + ox, iy = Mathf.RoundToInt(y) + oy;
                        if (ix < 0 || iy < 0 || ix >= n || iy >= n) continue;
                        float d = Mathf.Sqrt(ox * ox + oy * oy);
                        if (d <= w) px[iy * n + ix] = dark;
                    }
            }
            void Branch(float x, float y, float ang, float len, float w, int depth)
            {
                float step = 3f;
                for (float l = 0; l < len; l += step)
                {
                    ang += ((float)rnd.NextDouble() - 0.5f) * 0.7f;
                    x += Mathf.Cos(ang) * step;
                    y += Mathf.Sin(ang) * step * 0.7f;               // un poco aplastada (perspectiva)
                    float k = 1f - l / len;
                    Dot(x, y, Mathf.Max(0.8f, w * k));
                    if (depth > 0 && rnd.NextDouble() < 0.06)
                        Branch(x, y, ang + (rnd.NextDouble() < 0.5 ? 0.8f : -0.8f), len * 0.45f, w * 0.6f, depth - 1);
                }
            }
            int arms = 7;
            for (int i = 0; i < arms; i++)
            {
                float a = i / (float)arms * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.5f;
                Branch(n / 2f, n / 2f, a, 70f + (float)rnd.NextDouble() * 45f, 4.5f, 2);
            }
            Dot(n / 2f, n / 2f, 9f);
            t.SetPixels(px);
            t.Apply();
            crack = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2.5f);   // ~2,5 unidades de ancho
            return crack;
        }
    }
}

/// Una particula simple (nube, piedra, anillo, humo). La crea BossFx y se destruye sola.
public class FxBit : MonoBehaviour
{
    SpriteRenderer r;
    Vector2 groundPos, vel;
    float drag, life, t, spin, startScale, endScale, startAlpha, fadeFrom;
    Color color;
    // Piedras: altura falsa con gravedad y rebote
    bool useHeight;
    float height, vHeight, gravity;
    int bounces;
    // Anillo: crece con ease-out
    bool easeOut;
    float popTime;
    bool colorOver;
    Color midColor, endColor;
    float flipX = 1f;

    public static FxBit Spawn(Sprite sprite, Vector2 pos, int layerId, int order, Material mat)
    {
        var go = new GameObject("BossFx");
        go.transform.position = pos;
        var b = go.AddComponent<FxBit>();
        b.r = go.AddComponent<SpriteRenderer>();
        b.r.sprite = sprite;
        b.r.sortingLayerID = layerId;
        b.r.sortingOrder = order;
        if (mat != null) b.r.sharedMaterial = mat;
        b.groundPos = pos;
        b.color = Color.white;
        b.startAlpha = 1f;
        b.startScale = b.endScale = 1f;
        return b;
    }

    public FxBit Move(Vector2 velocity, float dragPerSecond) { vel = velocity; drag = dragPerSecond; return this; }
    public FxBit Life(float seconds) { life = Mathf.Max(0.05f, seconds); return this; }
    public FxBit Scale(float from, float to, bool ease = false) { startScale = from; endScale = to; easeOut = ease; Apply(0f); return this; }
    public FxBit Tint(Color c) { color = c; startAlpha = c.a; r.color = c; return this; }
    /// Desde que fraccion de su vida empieza a desvanecerse (0 = desde el principio).
    /// Aparece con un pop (rebote) en estos segundos.
    public FxBit Pop(float seconds) { popTime = seconds; Apply(0f); return this; }
    public FxBit Flip(bool flip) { flipX = flip ? -1f : 1f; Apply(0f); return this; }
    /// Cambia de color durante su vida: el del Tint -> 'mid' (a la mitad) -> 'end' (al final).
    public FxBit ColorTo(Color mid, Color end) { colorOver = true; midColor = mid; endColor = end; return this; }
    public FxBit Fade(float from) { fadeFrom = Mathf.Clamp01(from); return this; }
    public FxBit Spin(float degPerSecond) { spin = degPerSecond; transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f)); return this; }
    public FxBit Arc(float startHeight, float upSpeed, float g, int bounceCount)
    {
        useHeight = true; height = startHeight; vHeight = upSpeed; gravity = g; bounces = bounceCount;
        return this;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        float k = Mathf.Clamp01(t / life);

        groundPos += vel * dt;
        vel *= Mathf.Clamp01(1f - drag * dt);

        if (useHeight)
        {
            vHeight -= gravity * dt;
            height += vHeight * dt;
            if (height <= 0f && vHeight < 0f)
            {
                height = 0f;
                if (bounces > 0) { bounces--; vHeight = -vHeight * 0.35f; vel *= 0.5f; spin *= 0.5f; }
                else { vHeight = 0f; vel *= 0.2f; spin = 0f; useHeight = false; }
            }
        }
        transform.position = groundPos + Vector2.up * (useHeight ? height : 0f);
        if (spin != 0f) transform.Rotate(0f, 0f, spin * dt);
        Apply(k);

        float a = k < fadeFrom ? 1f : 1f - (k - fadeFrom) / Mathf.Max(0.01f, 1f - fadeFrom);
        if (colorOver)
        {
            Color c = k < 0.5f ? Color.Lerp(color, midColor, k * 2f) : Color.Lerp(midColor, endColor, (k - 0.5f) * 2f);
            r.color = new Color(c.r, c.g, c.b, c.a * a);
        }
        else r.color = new Color(color.r, color.g, color.b, startAlpha * a);

        if (t >= life) Destroy(gameObject);
    }

    void Apply(float k)
    {
        float e = easeOut ? 1f - (1f - k) * (1f - k) * (1f - k) : k;
        float s = Mathf.Lerp(startScale, endScale, e);
        if (popTime > 0f && t < popTime)
        {
            float q = t / popTime - 1f;                       // ease-out-back: se pasa un poquito y vuelve
            float back = 1f + 2.70158f * q * q * q + 1.70158f * q * q;
            s *= 0.55f + 0.45f * back;
        }
        transform.localScale = new Vector3(s * flipX, s, 1f);
    }
}
