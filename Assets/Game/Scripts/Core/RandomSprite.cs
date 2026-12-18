using UnityEngine;

/// Escoge al azar uno de varios sprites al aparecer (por ejemplo los 3 totems del prefab Rock),
/// para que cada sala tenga variacion. Se escoge UNA vez por objeto: si la sala se reinicia, el totem no cambia.
/// Si 'Ajustar collider' esta marcado, el BoxCollider2D / PolygonCollider2D / CapsuleCollider2D / CircleCollider2D
/// se escala al tamano del sprite escogido (tomando como base el sprite que tiene el prefab en el editor).
/// La sombra dinamica y el borde siguen al sprite solos.
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(SpriteRenderer))]
public class RandomSprite : MonoBehaviour
{
    [Tooltip("Los diseños posibles. Arrastra aqui los 3 totems.")]
    [SerializeField] Sprite[] variants;
    [Tooltip("Voltear al azar en horizontal (mas variacion). Desmarcalo si los totems tienen algo que no debe verse al reves (texto, luz).")]
    [SerializeField] bool randomFlipX = false;
    [Tooltip("Escala el collider al tamaño del sprite escogido.")]
    [SerializeField] bool adjustCollider = true;
    [Tooltip("El sprite para el que esta hecho el collider del prefab (se llena solo con el sprite actual). " +
             "Si ajustas el collider a mano a otro totem, pon aqui ese totem.")]
    [SerializeField] Sprite colliderSprite;

    void Awake()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (variants == null || variants.Length == 0 || sr == null) return;

        int count = 0;
        foreach (var v in variants) if (v != null) count++;
        if (count == 0) return;
        int pick = Random.Range(0, count);
        Sprite chosen = null;
        foreach (var v in variants)
        {
            if (v == null) continue;
            if (pick-- == 0) { chosen = v; break; }
        }

        Sprite before = colliderSprite != null ? colliderSprite : sr.sprite;
        sr.sprite = chosen;
        if (randomFlipX && Random.value < 0.5f) sr.flipX = !sr.flipX;
        if (adjustCollider && before != null && before != chosen) FitColliders(before, chosen);
    }

    void FitColliders(Sprite from, Sprite to)
    {
        Bounds a = from.bounds, b = to.bounds;
        if (a.size.x <= 0f || a.size.y <= 0f) return;
        Vector2 k = new Vector2(b.size.x / a.size.x, b.size.y / a.size.y);
        // Mantiene la posicion del collider relativa a la base del sprite (el totem se apoya en el mismo punto)
        Vector2 baseA = new Vector2(a.center.x, a.min.y), baseB = new Vector2(b.center.x, b.min.y);
        Vector2 Map(Vector2 p) => baseB + Vector2.Scale(p - baseA, k);

        foreach (var box in GetComponents<BoxCollider2D>())
        {
            box.offset = Map(box.offset);
            box.size = Vector2.Scale(box.size, k);
        }
        foreach (var cap in GetComponents<CapsuleCollider2D>())
        {
            cap.offset = Map(cap.offset);
            cap.size = Vector2.Scale(cap.size, k);
        }
        foreach (var cir in GetComponents<CircleCollider2D>())
        {
            cir.offset = Map(cir.offset);
            cir.radius *= Mathf.Min(k.x, k.y);
        }
        foreach (var poly in GetComponents<PolygonCollider2D>())
            for (int p = 0; p < poly.pathCount; p++)
            {
                var pts = poly.GetPath(p);
                for (int i = 0; i < pts.Length; i++) pts[i] = Map(pts[i]);
                poly.SetPath(p, pts);
            }
    }

#if UNITY_EDITOR
    [ContextMenu("Ver otro diseño (solo en el editor)")]
    void PreviewNext()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (variants == null || variants.Length == 0) return;
        int i = System.Array.IndexOf(variants, sr.sprite);
        UnityEditor.Undo.RecordObject(sr, "Ver otro diseño");
        sr.sprite = variants[(i + 1) % variants.Length];
    }

    void Reset()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null) { variants = new[] { sr.sprite }; colliderSprite = sr.sprite; }
    }

    void OnValidate()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (colliderSprite == null && sr != null) colliderSprite = sr.sprite;
    }
#endif
}
