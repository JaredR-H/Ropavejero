using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Minimapa estilo The Binding of Isaac (esquina superior derecha).
/// Lo arma SOLO a partir del mapa cargado (una casilla por sala, en su posicion de la cuadricula): tu solo le das
/// el sprite del cuadrado y los iconos. Estados:
///  - Oculta: salas que todavia no conoces.
///  - No explorada (morado oscuro): sala vecina a una que ya visitaste.
///  - Vista (lila): sala que ya visitaste.
///  - Actual (blanco): donde estas.
/// Siempre centrado en la sala actual (se desliza suave) y las salas se desvanecen con la distancia.
/// Va en un objeto con RectMask2D (el "Viewport"), para que lo que sale del recuadro no se vea.
[RequireComponent(typeof(RectMask2D))]
public class Minimap : MonoBehaviour
{
    [Header("Sprites")]
    [Tooltip("Cuadrado de sala (blanco: el color se lo pone el codigo). Vacio = cuadrado plano.")]
    [SerializeField] Sprite roomSprite;
    [Tooltip("Icono de la tienda (moneda). Blanco o de un solo color.")]
    [SerializeField] Sprite shopIcon;
    [Tooltip("Icono del jefe final (calavera).")]
    [SerializeField] Sprite bossIcon;
    [Tooltip("Opcional: icono de sala de objeto.")]
    [SerializeField] Sprite itemIcon;

    [Header("Colores")]
    [SerializeField] Color unexploredColor = new Color32(0x4A, 0x2E, 0x6B, 0xFF);   // morado oscuro
    [SerializeField] Color seenColor = new Color32(0xB9, 0x9C, 0xE0, 0xFF);         // lila
    [SerializeField] Color currentColor = Color.white;
    [Tooltip("Color del icono sobre salas vistas / actual.")]
    [SerializeField] Color iconColor = new Color32(0x2B, 0x1B, 0x2E, 0xFF);
    [Tooltip("Color del icono sobre salas no exploradas.")]
    [SerializeField] Color iconUnexploredColor = new Color32(0xB9, 0x9C, 0xE0, 0xFF);

    [Header("Tamano")]
    [Tooltip("Tamano de cada sala en pixeles (16:9 como las salas).")]
    [SerializeField] Vector2 cellSize = new Vector2(32f, 18f);
    [SerializeField] float gap = 4f;
    [Tooltip("Tamano del icono respecto al alto de la sala.")]
    [SerializeField, Range(0.3f, 1.5f)] float iconScale = 0.9f;

    [Header("Desvanecido por distancia (en salas)")]
    [SerializeField] float fadeStart = 1.5f;
    [SerializeField] float fadeEnd = 3.5f;
    [SerializeField, Range(0f, 1f)] float minAlpha = 0f;

    [Header("Movimiento")]
    [Tooltip("Que tan rapido se recentra al cambiar de sala.")]
    [SerializeField] float followSpeed = 10f;
    [SerializeField] float currentPop = 1.35f;

    [Header("Pruebas")]
    [Tooltip("Muestra todas las salas desde el inicio (para probar).")]
    [SerializeField] bool revealAll = false;

    class Cell
    {
        public Room room;
        public RectTransform rt;
        public Image bg, icon;
        public bool visited;
    }

    RectTransform content;
    readonly Dictionary<Room, Cell> cells = new Dictionary<Room, Cell>();
    Room current;
    float pop;
    bool built;

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        if (!built)
        {
            if (gm.Rooms == null || gm.Rooms.Count == 0 || gm.CurrentRoom == null) return;
            Build(gm.Rooms);
        }

        if (gm.CurrentRoom != current && gm.CurrentRoom != null)
        {
            current = gm.CurrentRoom;
            if (cells.TryGetValue(current, out var c)) c.visited = true;
            pop = 1f;
            Refresh();
        }

        // Centrar en la sala actual
        if (current != null && content != null)
        {
            Vector2 target = -CellPos(current.GridCell);
            content.anchoredPosition = Vector2.Lerp(content.anchoredPosition, target, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
            UpdateFade();
        }

        // Pop de la sala actual al entrar
        if (pop > 0f && current != null && cells.TryGetValue(current, out var cur))
        {
            pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 3f);
            float s = 1f + (currentPop - 1f) * pop * pop;
            cur.rt.localScale = Vector3.one * s;
        }
    }

    Vector2 CellPos(Vector2Int g) => new Vector2(g.x * (cellSize.x + gap), g.y * (cellSize.y + gap));

    void Build(IReadOnlyList<Room> rooms)
    {
        built = true;
        var go = new GameObject("Content", typeof(RectTransform));
        content = (RectTransform)go.transform;
        content.SetParent(transform, false);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0.5f, 0.5f);
        content.sizeDelta = Vector2.zero;

        foreach (var room in rooms)
        {
            if (room == null || cells.ContainsKey(room)) continue;
            var c = new Cell { room = room };

            var cg = new GameObject(room.name, typeof(RectTransform), typeof(Image));
            c.rt = (RectTransform)cg.transform;
            c.rt.SetParent(content, false);
            c.rt.sizeDelta = cellSize;
            c.rt.anchoredPosition = CellPos(room.GridCell);
            c.bg = cg.GetComponent<Image>();
            c.bg.sprite = roomSprite;
            c.bg.type = roomSprite != null && roomSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            c.bg.raycastTarget = false;

            Sprite ic = IconFor(room);
            if (ic != null)
            {
                var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                var irt = (RectTransform)ig.transform;
                irt.SetParent(c.rt, false);
                irt.sizeDelta = Vector2.one * cellSize.y * iconScale;
                c.icon = ig.GetComponent<Image>();
                c.icon.sprite = ic;
                c.icon.preserveAspect = true;
                c.icon.raycastTarget = false;
            }
            cells[room] = c;
        }
        Refresh();
    }

    Sprite IconFor(Room r)
    {
        if (r.IsBossRoom) return bossIcon;
        if (r.Type == RoomType.Shop) return shopIcon;
        if (r.Type == RoomType.Item) return itemIcon;
        return null;
    }

    // Decide que se ve y de que color
    void Refresh()
    {
        var known = new HashSet<Room>();
        foreach (var c in cells.Values)
        {
            if (!c.visited) continue;
            known.Add(c.room);
            foreach (DoorSide side in System.Enum.GetValues(typeof(DoorSide)))
            {
                var n = c.room.GetNeighbor(side);
                if (n != null) known.Add(n);
            }
        }

        foreach (var c in cells.Values)
        {
            bool show = revealAll || known.Contains(c.room);
            c.rt.gameObject.SetActive(show);
            if (!show) continue;

            bool isCurrent = c.room == current;
            Color bg = isCurrent ? currentColor : c.visited ? seenColor : unexploredColor;
            c.bg.color = bg;
            if (c.icon != null) c.icon.color = c.visited || isCurrent ? iconColor : iconUnexploredColor;
            if (!isCurrent) c.rt.localScale = Vector3.one;
            if (isCurrent) c.rt.SetAsLastSibling();      // encima de las demas
        }
    }

    void UpdateFade()
    {
        foreach (var c in cells.Values)
        {
            if (!c.rt.gameObject.activeSelf) continue;
            Vector2 d = c.room.GridCell - current.GridCell;
            float dist = d.magnitude;
            float a = Mathf.Lerp(1f, minAlpha, Mathf.InverseLerp(fadeStart, fadeEnd, dist));
            SetAlpha(c.bg, a);
            if (c.icon != null) SetAlpha(c.icon, a);
        }
    }

    static void SetAlpha(Image img, float a)
    {
        Color col = img.color;
        col.a = a;
        img.color = col;
    }

    /// Para pruebas o un objeto tipo "mapa": muestra todo el mapa.
    public void RevealAll()
    {
        revealAll = true;
        if (built) Refresh();
    }
}
