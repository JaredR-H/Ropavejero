using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ItemReveal : MonoBehaviour
{
    public static ItemReveal Instance { get; private set; }

    [Header("Piezas (todas dentro de este objeto)")]
    [SerializeField] CanvasGroup root;
    [Tooltip("Image negra a pantalla completa.")]
    [SerializeField] Image dim;
    [Tooltip("Image de los rayos detras del objeto (vacia = se generan solos).")]
    [SerializeField] Image rays;
    [SerializeField] Image glow;
    [Tooltip("El objeto a color.")]
    [SerializeField] Image icon;
    [Tooltip("Copia del objeto encima, para la silueta negra/blanca.")]
    [SerializeField] Image silhouette;
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text description;
    [SerializeField] Transform statsContainer;
    [Tooltip("Fila de ejemplo (DESACTIVADA): un Image (icono) y un TMP (texto) como hijos.")]
    [SerializeField] GameObject statRowTemplate;
    [Tooltip("Texto 'Clic para continuar' (opcional).")]
    [SerializeField] TMP_Text continueHint;
    [Tooltip("Capa (RectTransform a pantalla completa) donde se dibujan las particulas.")]
    [SerializeField] RectTransform particleLayer;

    [Header("Tiempos")]
    [SerializeField] float absorbTime = 1.3f;
    [SerializeField] float simpleRevealTime = 0.45f;
    [Tooltip("Segundos que tarda el objeto en volar del centro a su casilla del HUD.")]
    [SerializeField] float flyTime = 0.55f;
    [SerializeField] float iconSize = 260f;
    [SerializeField] float raysSize = 900f;

    [Header("Color de los textos")]
    [Tooltip("El nombre del objeto sale del color de su rareza.")]
    [SerializeField] bool titleRarityColor = true;
    [Tooltip("Las mejoras (+1 Ataque...) tambien salen del color de la rareza.")]
    [SerializeField] bool statsRarityColor = true;
    [Tooltip("La descripcion tambien (mas suave, mezclada con crema).")]
    [SerializeField] bool descriptionRarityTint = false;

    [Header("Oscuridad del fondo")]
    [Tooltip("Raro, Epico, Legendario, Mitico y objetos principales.")]
    [SerializeField, Range(0f, 1f)] float dimBig = 0.85f;
    [Tooltip("Comun y No comun.")]
    [SerializeField, Range(0f, 1f)] float dimSmall = 0.8f;

    struct Particle { public RectTransform rt; public Image img; public Vector2 pos, vel; public float life, maxLife, size; public bool inward; }

    readonly List<Particle> particles = new List<Particle>();
    readonly Queue<RectTransform> pool = new Queue<RectTransform>();
    readonly List<GameObject> rows = new List<GameObject>();
    struct Entry { public ItemData item; public bool add; public RectTransform target; }
    ItemData current;
    readonly Queue<Entry> pending = new Queue<Entry>();
    bool showing;
    bool skip;
    Material silhouetteMat;

    // ========== Uso ==========
    /// Muestra la animacion y al final agrega el objeto al inventario. Sin ItemReveal en la escena, lo agrega directo.
    /// addToInventory = false: solo muestra la animacion (el objeto ya se agrego antes, como los objetos principales).
    /// flyTarget = a donde vuela al cerrarse (vacio = a su casilla de la fila de objetos del HUD).
    public static void Present(ItemData item, Vector3 fromWorld, bool addToInventory = true, RectTransform flyTarget = null)
    {
        if (item == null) return;
        if (Instance == null)
        {
            // Si lo dejaste desactivado en la jerarquia, se activa solo
            var found = FindFirstObjectByType<ItemReveal>(FindObjectsInactive.Include);
            if (found != null) found.gameObject.SetActive(true);
        }
        if (Instance == null || !Instance.isActiveAndEnabled)
        {
            if (addToInventory && PlayerInventory.Instance != null) PlayerInventory.Instance.AddItem(item);
            return;
        }
        Instance.pending.Enqueue(new Entry { item = item, add = addToInventory, target = flyTarget });
        if (!Instance.showing) Instance.StartCoroutine(Instance.RunQueue());
    }

    /// true mientras se esta mostrando (o hay objetos en cola).
    public static bool Busy => Instance != null && (Instance.showing || Instance.pending.Count > 0);

    /// true si ese objeto se esta mostrando o esta en cola (su casilla del HUD espera escondida).
    public static bool IsPresenting(ItemData item)
    {
        if (Instance == null || item == null) return false;
        if (Instance.current == item) return true;
        foreach (var e in Instance.pending) if (e.item == item) return true;
        return false;
    }

    void Awake()
    {
        Instance = this;
        if (root != null) { root.alpha = 0f; root.blocksRaycasts = false; root.interactable = false; }
        if (statRowTemplate != null) statRowTemplate.SetActive(false);
        if (rays != null && rays.sprite == null) rays.sprite = ItemVisuals.Rays;
        if (glow != null && glow.sprite == null) glow.sprite = ItemVisuals.Glow;
        var sh = Shader.Find("GUI/Text Shader");        // dibuja la forma del sprite de un solo color (silueta)
        if (sh != null && silhouette != null)
        {
            silhouetteMat = new Material(sh);
            silhouette.material = silhouetteMat;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (showing) Animate(Time.unscaledDeltaTime);
    }

    IEnumerator RunQueue()
    {
        showing = true;
        while (pending.Count > 0)
        {
            // Si hay una cinematica (sala completada, puertas), espera a que termine
            var gm = GameManager.Instance;
            while (gm != null && gm.State == GameState.Transition) yield return null;

            Entry e = pending.Dequeue();
            if (gm != null && gm.State != GameState.Playing)
            {
                // Murio o termino la partida: sin animacion
                if (e.add && PlayerInventory.Instance != null) PlayerInventory.Instance.AddItem(e.item);
                if (InventoryUI.Instance != null) InventoryUI.Instance.RevealSlot(e.item);
                continue;
            }
            yield return Show(e.item, e.add, e.target);
        }
        showing = false;
    }

    // ========== Secuencia ==========
    IEnumerator Show(ItemData item, bool add, RectTransform target)
    {
        current = item;
        var gm = GameManager.Instance;
        bool cutscene = gm != null && gm.BeginCutscene();
        float prevScale = Time.timeScale;
        Time.timeScale = 0f;
        skip = false;

        bool big = RarityInfo.IsBig(item.rarity);
        Color rc = RarityInfo.ColorOf(item.rarity);
        Prepare(item, rc, big);

        root.blocksRaycasts = true;
        yield return Fade(0f, 1f, 0.2f);

        if (big) yield return BigReveal(item, rc);
        else yield return SimpleReveal(item, rc);

        ShowTexts(item);
        if (continueHint != null)
        {
            continueHint.text = Loc.Pick("Clic para continuar", "Click to continue", "Clique para continuar");
            continueHint.gameObject.SetActive(true);
        }

        // Esperar clic (no se cierra sola)
        float wait = 0f;
        yield return null;
        while (true)
        {
            wait += Time.unscaledDeltaTime;
            if (continueHint != null) continueHint.alpha = 0.5f + 0.5f * Mathf.Sin(wait * 4f);
            if (Pressed()) break;
            yield return null;
        }

        // Pasa al inventario (su casilla se crea escondida) y el objeto vuela hasta ella
        if (add && PlayerInventory.Instance != null) PlayerInventory.Instance.AddItem(item);
        if (target == null && InventoryUI.Instance != null) target = InventoryUI.Instance.SlotFor(item);

        if (target != null && target.gameObject.activeInHierarchy) yield return FlyTo(target, rc);
        else yield return Fade(1f, 0f, 0.18f);

        current = null;
        if (InventoryUI.Instance != null) InventoryUI.Instance.RevealSlot(item);
        root.alpha = 0f;
        root.blocksRaycasts = false;
        ClearParticles();
        RestoreLayout();

        Time.timeScale = prevScale <= 0f ? 1f : prevScale;
        if (cutscene && gm != null) gm.EndCutscene();
    }

    void Prepare(ItemData item, Color rc, bool big)
    {
        if (dim != null) dim.color = new Color(0f, 0f, 0f, big ? dimBig : dimSmall);
        SetIcon(icon, item.icon);
        SetIcon(silhouette, item.icon);
        icon.enabled = !big;
        icon.color = Color.black;                         // los comunes empiezan negros
        silhouette.enabled = big;
        silhouette.color = Color.black;
        if (rays != null) { rays.rectTransform.sizeDelta = Vector2.one * raysSize * (big ? 1f : 0.6f); rays.color = new Color(rc.r, rc.g, rc.b, 0f); }
        if (glow != null) { glow.rectTransform.sizeDelta = Vector2.one * raysSize * 0.6f; glow.color = new Color(rc.r, rc.g, rc.b, 0f); }
        if (title != null) title.alpha = 0f;
        if (description != null) description.alpha = 0f;
        if (continueHint != null) continueHint.gameObject.SetActive(false);
        foreach (var r in rows) if (r != null) Destroy(r);
        rows.Clear();
        icon.rectTransform.localScale = Vector3.one;
        silhouette.rectTransform.localScale = Vector3.one;
    }

    void SetIcon(Image img, Sprite s)
    {
        if (img == null) return;
        img.sprite = s;
        img.preserveAspect = true;
        img.rectTransform.sizeDelta = Vector2.one * iconSize;
        img.rectTransform.anchoredPosition = Vector2.zero;
    }

    IEnumerator BigReveal(ItemData item, Color rc)
    {
        Sfx.Play(SfxId.ItemAbsorb);

        // Aparece la silueta negra con pop
        yield return PopScale(silhouette.rectTransform, 0.25f, 0.5f);

        // Absorbe: negro -> blanco, tiembla cada vez mas, particulas blancas hacia el centro
        float t = 0f, nextSpawn = 0f;
        while (t < absorbTime && !skip)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / absorbTime);
            silhouette.color = Color.Lerp(Color.black, Color.white, k * k);
            silhouette.rectTransform.anchoredPosition = Random.insideUnitCircle * 14f * k;
            nextSpawn -= dt;
            if (nextSpawn <= 0f)
            {
                nextSpawn = Mathf.Lerp(0.06f, 0.015f, k);
                SpawnInward();
            }
            if (glow != null) glow.color = new Color(1f, 1f, 1f, 0.35f * k);
            if (Pressed()) skip = true;
            yield return null;
        }

        // Explota: aparece a color
        silhouette.enabled = false;
        silhouette.rectTransform.anchoredPosition = Vector2.zero;
        icon.enabled = true;
        icon.color = Color.white;
        Sfx.Play(SfxId.ItemRevealBig);
        Burst(rc, 44);
        if (rays != null) rays.color = new Color(rc.r, rc.g, rc.b, 0.85f);
        if (glow != null) glow.color = new Color(rc.r, rc.g, rc.b, 0.6f);
        yield return PopScale(icon.rectTransform, 0.4f, 1.7f);
    }

    IEnumerator SimpleReveal(ItemData item, Color rc)
    {
        Sfx.Play(SfxId.ItemRevealSmall);
        yield return PopScale(icon.rectTransform, 0.2f, 0.6f);
        float t = 0f;
        while (t < simpleRevealTime && !skip)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / simpleRevealTime);
            icon.color = Color.Lerp(Color.black, Color.white, k);
            if (rays != null) rays.color = new Color(rc.r, rc.g, rc.b, 0.55f * k);
            if (Pressed()) skip = true;
            yield return null;
        }
        icon.color = Color.white;
        if (rays != null) rays.color = new Color(rc.r, rc.g, rc.b, 0.55f);
        Burst(rc, 16);
        yield return PopScale(icon.rectTransform, 0.3f, 1.35f);
    }

    void ShowTexts(ItemData item)
    {
        if (title != null)
        {
            title.text = item.displayName.Get().ToUpper();
            title.color = titleRarityColor ? RarityInfo.ColorOf(item.rarity) : Color.white;
            title.alpha = 1f;
            StartCoroutine(PopScale(title.rectTransform, 0.3f, 1.4f));
        }
        if (description != null)
        {
            description.text = item.description.Get();
            description.color = descriptionRarityTint
                ? Color.Lerp(new Color32(0xF3, 0xE6, 0xD6, 0xFF), RarityInfo.ColorOf(item.rarity), 0.45f)
                : (Color)new Color32(0xF3, 0xE6, 0xD6, 0xFF);
            description.alpha = 1f;
        }
        if (statRowTemplate != null && statsContainer != null && item.mods != null)
        {
            var db = LootManager.Instance != null ? LootManager.Instance.Database : null;
            int i = 0;
            foreach (var m in item.mods)
            {
                var row = Instantiate(statRowTemplate, statsContainer);
                row.SetActive(true);
                var img = row.GetComponentInChildren<Image>(true);
                var txt = row.GetComponentInChildren<TMP_Text>(true);
                Sprite ic = db != null ? db.IconOf(m.stat) : null;
                if (img != null) { img.sprite = ic; img.enabled = ic != null; img.preserveAspect = true; }
                if (txt != null)
                {
                    txt.text = RarityInfo.Describe(m);
                    txt.color = statsRarityColor ? RarityInfo.ColorOf(item.rarity) : Color.white;
                }
                rows.Add(row);
                StartCoroutine(DelayedPop((RectTransform)row.transform, 0.1f + i * 0.08f));
                i++;
            }
        }
    }

    IEnumerator DelayedPop(RectTransform rt, float delay)
    {
        rt.localScale = Vector3.zero;
        float t = 0f;
        while (t < delay) { t += Time.unscaledDeltaTime; yield return null; }
        yield return PopScale(rt, 0.28f, 0f);
    }

    // ========== Vuelo al HUD ==========
    IEnumerator FlyTo(RectTransform target, Color rc)
    {
        RectTransform rt = icon.rectTransform;
        RectTransform parent = (RectTransform)rt.parent;

        // Destino en el espacio del objeto (centro de la casilla del HUD)
        Canvas c = GetComponentInParent<Canvas>().rootCanvas;
        Camera cam = c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        // (la casilla puede estar en escala 0 mientras espera: se mide con la escala de su padre)
        Transform tp = target.parent != null ? target.parent : target;
        Vector3 worldCenter = target.TransformPoint(target.rect.center);
        if (target.lossyScale.x == 0f) worldCenter = tp.TransformPoint(target.localPosition + (Vector3)(target.rect.center));
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, worldCenter);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, cam, out Vector2 dest);
        float destSize = Mathf.Max(target.rect.width, target.rect.height) * tp.lossyScale.x /
                         Mathf.Max(0.0001f, parent.lossyScale.x);

        Vector2 start = rt.anchoredPosition;
        Vector2 startSize = rt.sizeDelta;
        float startDim = dim != null ? dim.color.a : 0f;
        Color raysC = rays != null ? rays.color : Color.clear;
        Color glowC = glow != null ? glow.color : Color.clear;
        // La curva sale un poco hacia abajo/afuera antes de ir a la esquina
        Vector2 ctrl = Vector2.Lerp(start, dest, 0.35f) + new Vector2(0f, -140f);

        Sfx.Play(SfxId.ItemNear);
        float t = 0f, nextTrail = 0f;
        while (t < flyTime)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / flyTime);
            float e = k * k * (3f - 2f * k);                      // suave al salir y al llegar

            // Curva de Bezier: centro -> esquina
            Vector2 a = Vector2.Lerp(start, ctrl, e), b = Vector2.Lerp(ctrl, dest, e);
            rt.anchoredPosition = Vector2.Lerp(a, b, e);
            float pop = k < 0.15f ? 1f + 0.15f * (k / 0.15f) : 1.15f - 0.15f * Mathf.Clamp01((k - 0.15f) / 0.3f);
            rt.sizeDelta = Vector2.Lerp(startSize, Vector2.one * destSize, e) * pop;

            // Todo lo demas se va desvaneciendo
            float fade = 1f - Mathf.Clamp01(k * 2.5f);
            if (dim != null) { Color d = dim.color; d.a = startDim * (1f - e); dim.color = d; }
            if (rays != null) rays.color = new Color(raysC.r, raysC.g, raysC.b, raysC.a * fade);
            if (glow != null) glow.color = new Color(glowC.r, glowC.g, glowC.b, glowC.a * fade);
            if (title != null) title.alpha = fade;
            if (description != null) description.alpha = fade;
            if (continueHint != null) continueHint.alpha = 0f;
            foreach (var r in rows) if (r != null) r.transform.localScale = Vector3.one * fade;

            // Estela de chispitas
            nextTrail -= dt;
            if (nextTrail <= 0f && particleLayer != null)
            {
                nextTrail = 0.02f;
                var p = MakeParticle(Random.value < 0.5f ? Color.white : rc, Random.Range(8f, 14f));
                p.pos = ToParticleSpace(rt);
                p.vel = Random.insideUnitCircle * 60f;
                p.maxLife = p.life = 0.35f;
                particles.Add(p);
            }
            yield return null;
        }

        // Llega: pequeno estallido en la casilla
        rt.anchoredPosition = dest;
        if (particleLayer != null)
        {
            Vector2 at = ToParticleSpace(rt);
            for (int i = 0; i < 12; i++)
            {
                var p = MakeParticle(i % 2 == 0 ? Color.white : rc, Random.Range(8f, 14f));
                p.pos = at;
                p.vel = Random.insideUnitCircle.normalized * Random.Range(150f, 320f);
                p.maxLife = p.life = Random.Range(0.25f, 0.4f);
                particles.Add(p);
            }
        }
        Sfx.Play(SfxId.ItemRevealSmall, 0.6f, 1.3f);
        icon.enabled = false;

        // Deja terminar las chispas (el juego sigue en pausa un instante)
        float w = 0f;
        while (w < 0.25f) { w += Time.unscaledDeltaTime; yield return null; }
    }

    Vector2 ToParticleSpace(RectTransform from)
    {
        Vector3 world = from.TransformPoint(from.rect.center);
        return (Vector2)particleLayer.InverseTransformPoint(world);
    }

    // Deja todo listo para el siguiente objeto
    void RestoreLayout()
    {
        RectTransform rt = icon.rectTransform;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.one * iconSize;
        if (title != null) title.alpha = 0f;
        if (description != null) description.alpha = 0f;
        foreach (var r in rows) if (r != null) Destroy(r);
        rows.Clear();
    }

    // ========== Particulas de UI ==========
    void SpawnInward()
    {
        if (particleLayer == null) return;
        float ang = Random.value * Mathf.PI * 2f;
        float dist = Random.Range(420f, 620f);
        var p = MakeParticle(Color.white, Random.Range(8f, 16f));
        p.pos = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
        p.vel = -p.pos.normalized * Random.Range(500f, 800f);
        p.maxLife = p.life = dist / p.vel.magnitude;
        p.inward = true;
        particles.Add(p);
    }

    void Burst(Color rc, int count)
    {
        if (particleLayer == null) return;
        for (int i = 0; i < count; i++)
        {
            Color c = i % 3 == 0 ? Color.white : rc;
            var p = MakeParticle(c, Random.Range(10f, 24f));
            p.pos = Vector2.zero;
            p.vel = Random.insideUnitCircle.normalized * Random.Range(400f, 1100f);
            p.maxLife = p.life = Random.Range(0.5f, 0.9f);
            particles.Add(p);
        }
    }

    Particle MakeParticle(Color c, float size)
    {
        RectTransform rt;
        if (pool.Count > 0) rt = pool.Dequeue();
        else
        {
            var go = new GameObject("p", typeof(RectTransform), typeof(Image));
            rt = (RectTransform)go.transform;
            rt.SetParent(particleLayer, false);
            var im = go.GetComponent<Image>();
            im.sprite = ItemVisuals.Dot;
            im.raycastTarget = false;
        }
        rt.gameObject.SetActive(true);
        rt.sizeDelta = Vector2.one * size;
        var img = rt.GetComponent<Image>();
        img.color = c;
        return new Particle { rt = rt, img = img, size = size };
    }

    void Animate(float dt)
    {
        if (rays != null) rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 10f);
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.life -= dt;
            if (p.inward) p.vel *= 1f + dt * 1.5f;           // aceleran hacia el centro
            else p.vel *= 1f - Mathf.Clamp01(dt * 3f);       // frenan al salir
            p.pos += p.vel * dt;
            float k = Mathf.Clamp01(p.life / p.maxLife);
            p.rt.anchoredPosition = p.pos;
            p.rt.localScale = Vector3.one * (p.inward ? Mathf.Lerp(0.3f, 1f, k) : k);
            Color c = p.img.color;
            c.a = p.inward ? Mathf.Clamp01((1f - k) * 3f) : k;
            p.img.color = c;
            if (p.life <= 0f)
            {
                p.rt.gameObject.SetActive(false);
                pool.Enqueue(p.rt);
                particles.RemoveAt(i);
            }
            else particles[i] = p;
        }
    }

    void ClearParticles()
    {
        foreach (var p in particles)
        {
            p.rt.gameObject.SetActive(false);
            pool.Enqueue(p.rt);
        }
        particles.Clear();
    }

    // ========== Utilidades ==========
    IEnumerator Fade(float from, float to, float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            root.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / time));
            yield return null;
        }
        root.alpha = to;
    }

    // Aparece con rebote (desde 'fromScale')
    IEnumerator PopScale(RectTransform rt, float time, float fromScale)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            float spring = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 12f);
            float s = Mathf.LerpUnclamped(fromScale, 1f, 1f - spring * (1f - k));
            rt.localScale = new Vector3(s * (1f + 0.12f * spring), s * (1f - 0.12f * spring), 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    static bool Pressed()
    {
        var m = Mouse.current;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
        var k = Keyboard.current;
        if (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) return true;
        var g = Gamepad.current;
        return g != null && g.buttonSouth.wasPressedThisFrame;
    }
}