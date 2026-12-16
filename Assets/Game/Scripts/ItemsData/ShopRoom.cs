using System.Collections.Generic;
using UnityEngine;

public class ShopRoom : MonoBehaviour
{
    [Tooltip("Los puestos de la tienda (objetos vacios en fila). Normalmente 3.")]
    [SerializeField] Transform[] slots;
    [Tooltip("Multiplica todos los precios de esta tienda (1 = precio normal, 0.8 = 20% mas barato).")]
    [SerializeField] float priceMultiplier = 1f;

    [Header("Aspecto de los objetos")]
    [Tooltip("Sorting Layer de los objetos (la misma de tus personajes). Vacio = Default.")]
    [SerializeField] string sortingLayerName = "Default";
    [SerializeField] int sortingOrder = 6;
    [Tooltip("Tamano del icono en unidades.")]
    [SerializeField] float iconSize = 1f;
    [Tooltip("Tamano del aura de rayos.")]
    [SerializeField] float auraSize = 2.6f;
    [SerializeField] bool showPriceLabel = true;
    [Tooltip("Altura del precio respecto al objeto.")]
    [SerializeField] float priceLabelY = -0.85f;

    bool stocked;
    Room room;

    void Awake()
    {
        room = GetComponentInParent<Room>(true);
    }

    void Update()
    {
        if (stocked) return;
        var gm = GameManager.Instance;
        // Espera a que el jugador entre (y a que el LootManager este listo)
        if (gm != null && room != null && gm.CurrentRoom != room) return;
        var lm = LootManager.Instance;
        if (lm == null || lm.Database == null) return;
        Stock(lm);
    }

    void Stock(LootManager lm)
    {
        stocked = true;
        if (slots == null) return;

        var exclude = new List<ItemData>();
        if (PlayerInventory.Instance != null) exclude.AddRange(PlayerInventory.Instance.Items);

        foreach (var slot in slots)
        {
            if (slot == null) continue;
            var item = lm.Database.Roll(true, exclude);
            if (item == null) continue;
            exclude.Add(item);
            int price = Mathf.Max(1, Mathf.RoundToInt(lm.Database.PriceOf(item) * priceMultiplier));
            var p = ItemPickup.Create(item, slot.position, price, slot);
            p.Configure(sortingLayerName, sortingOrder, iconSize, auraSize, showPriceLabel, priceLabelY);
        }
    }

    // Para ver los puestos en la escena
    void OnDrawGizmos()
    {
        if (slots == null) return;
        Gizmos.color = new Color(1f, 0.84f, 0.29f, 0.8f);
        foreach (var s in slots) if (s != null) Gizmos.DrawWireSphere(s.position, 0.45f);
    }
}