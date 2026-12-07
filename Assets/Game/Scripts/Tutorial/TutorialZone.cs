using UnityEngine;

/// Zona invisible del tutorial: avisa cuando el jugador esta dentro (paso WaitForZone del TutorialSequence).
/// Necesita un Collider2D con 'Is Trigger' marcado. En la escena se ve como un recuadro verde.
[RequireComponent(typeof(Collider2D))]
public class TutorialZone : MonoBehaviour
{
    public bool PlayerInside { get; private set; }

    void Reset()
    {
        var c = GetComponent<Collider2D>();
        if (c != null) c.isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() != null) PlayerInside = true;
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerController>() != null) PlayerInside = false;
    }

    void OnDisable() => PlayerInside = false;

    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (c == null) return;
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.35f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}
