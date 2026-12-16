using System.Collections.Generic;
using UnityEngine;

/// Todos los objetos del juego y las reglas para sortearlos (probabilidad por rareza, precios, iconos de mejoras).
/// Se crea en Project: clic derecho > Create > Ropavejero > Item Database.
[CreateAssetMenu(menuName = "Ropavejero/Item Database", fileName = "ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    public List<ItemData> items = new List<ItemData>();

    [Header("Probabilidad por rareza (pesos: Comun, No comun, Raro, Epico, Legendario, Mitico)")]
    [Tooltip("En los cofres. Legendario y Mitico casi imposibles.")]
    public float[] chestWeights = { 60f, 27f, 10f, 2.6f, 0.35f, 0.05f };
    [Tooltip("En la tienda (un poco mejores que en los cofres).")]
    public float[] shopWeights = { 40f, 32f, 18f, 8f, 1.7f, 0.3f };

    [Header("Precio por rareza (monedas)")]
    public int[] prices = { 15, 30, 55, 90, 150, 250 };

    [Header("Iconos de cada mejora (para la ventana de descripcion y la animacion)")]
    [Tooltip("En el orden de StatType: Defensa, Ataque, Velocidad, Distancia dash, Espera dash, Invulnerable dash, Tiempo, Monedas, Carga.")]
    public Sprite[] statIcons = new Sprite[9];

    public int PriceOf(ItemData item)
    {
        if (item == null) return 0;
        if (item.priceOverride > 0) return item.priceOverride;
        int r = (int)item.rarity;
        return prices != null && r < prices.Length ? prices[r] : 50;
    }

    public Sprite IconOf(StatType stat)
    {
        int i = (int)stat;
        return statIcons != null && i < statIcons.Length ? statIcons[i] : null;
    }

    /// Sortea un objeto. 'exclude' = los que ya tiene el jugador o ya estan en la tienda (no se repiten).
    public ItemData Roll(bool forShop, ICollection<ItemData> exclude)
    {
        float[] w = forShop ? shopWeights : chestWeights;
        // Primero la rareza, despues un objeto de esa rareza (si no queda ninguno, baja de rareza)
        Rarity rarity = RollRarity(w);
        for (int r = (int)rarity; r >= 0; r--)
        {
            var pool = Candidates((Rarity)r, forShop, exclude);
            if (pool.Count > 0) return pool[Random.Range(0, pool.Count)];
        }
        for (int r = (int)rarity + 1; r <= (int)Rarity.Mythic; r++)
        {
            var pool = Candidates((Rarity)r, forShop, exclude);
            if (pool.Count > 0) return pool[Random.Range(0, pool.Count)];
        }
        return null;
    }

    static Rarity RollRarity(float[] weights)
    {
        float total = 0f;
        foreach (var x in weights) total += Mathf.Max(0f, x);
        float roll = Random.value * total;
        for (int i = 0; i < weights.Length; i++)
        {
            roll -= Mathf.Max(0f, weights[i]);
            if (roll <= 0f) return (Rarity)i;
        }
        return Rarity.Common;
    }

    readonly List<ItemData> temp = new List<ItemData>();
    List<ItemData> Candidates(Rarity r, bool forShop, ICollection<ItemData> exclude)
    {
        temp.Clear();
        foreach (var it in items)
        {
            if (it == null || it.rarity != r) continue;
            if (forShop ? !it.inShop : !it.inChests) continue;
            if (exclude != null && exclude.Contains(it)) continue;
            temp.Add(it);
        }
        return temp;
    }
}
