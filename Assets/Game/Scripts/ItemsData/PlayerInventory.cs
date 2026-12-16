using System.Collections.Generic;
using UnityEngine;

/// Monedas y objetos del jugador. Va en el Player. Al recibir un objeto aplica sus mejoras a
/// PlayerController (velocidad, dash), PlayerAttack (dano, carga), PlayerHealth (defensa) y GameManager (tiempo).
public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    [SerializeField] int startCoins = 0;

    public int Coins { get; private set; }
    public IReadOnlyList<ItemData> Items => items;
    /// Multiplicador de monedas (objetos de suerte).
    public float CoinMultiplier { get; private set; } = 1f;

    /// Avisos para la UI.
    public static event System.Action<int, int> CoinsChanged;       // (total, cuanto cambio)
    public static event System.Action<ItemData> ItemAdded;
    public static event System.Action<ItemData> ItemRemoved;

    readonly List<ItemData> items = new List<ItemData>();
    PlayerController controller;
    PlayerAttack attack;
    PlayerHealth health;

    void Awake()
    {
        Instance = this;
        controller = GetComponent<PlayerController>();
        attack = GetComponent<PlayerAttack>();
        health = GetComponent<PlayerHealth>();
        Coins = startCoins;
    }

    void Start()
    {
        Recalculate();
        CoinsChanged?.Invoke(Coins, 0);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Monedas ----------
    public void AddCoins(int amount)
    {
        if (amount == 0) return;
        Coins = Mathf.Max(0, Coins + amount);
        CoinsChanged?.Invoke(Coins, amount);
    }

    public bool TrySpend(int amount)
    {
        if (amount > Coins) return false;
        Coins -= amount;
        CoinsChanged?.Invoke(Coins, -amount);
        return true;
    }

    // ---------- Objetos ----------
    public bool Has(ItemData item) => items.Contains(item);

    public void AddItem(ItemData item)
    {
        if (item == null) return;
        items.Add(item);
        Recalculate();
        ItemAdded?.Invoke(item);
    }

    /// Quita un objeto (p. ej. un objeto principal recogido en una sala que se reinicia al morir).
    public void RemoveItem(ItemData item)
    {
        if (item == null || !items.Remove(item)) return;
        Recalculate();
        ItemRemoved?.Invoke(item);
    }

    /// Suma todas las mejoras de todos los objetos y las aplica.
    void Recalculate()
    {
        float move = 0f, dashDist = 0f, dashCd = 0f, dashInv = 0f, time = 0f, luck = 0f, charge = 0f;
        int defense = 0, damage = 0;
        foreach (var it in items)
        {
            if (it == null || it.mods == null) continue;
            foreach (var m in it.mods)
            {
                switch (m.stat)
                {
                    case StatType.Defense: defense += Mathf.RoundToInt(m.amount); break;
                    case StatType.Damage: damage += Mathf.RoundToInt(m.amount); break;
                    case StatType.MoveSpeed: move += m.amount; break;
                    case StatType.DashDistance: dashDist += m.amount; break;
                    case StatType.DashCooldown: dashCd += m.amount; break;
                    case StatType.DashInvulnerability: dashInv += m.amount; break;
                    case StatType.RoomTime: time += m.amount; break;
                    case StatType.CoinLuck: luck += m.amount; break;
                    case StatType.ChargeSpeed: charge += m.amount; break;
                }
            }
        }

        if (controller != null)
        {
            controller.StatMoveMultiplier = 1f + move;
            controller.StatDashDistance = 1f + dashDist;
            controller.StatDashCooldown = Mathf.Max(0.2f, 1f - dashCd);
            controller.StatDashInvulnerability = dashInv;
        }
        if (attack != null)
        {
            attack.BonusDamage = damage;
            attack.ChargeSpeedMultiplier = 1f + charge;
        }
        if (health != null) health.SetMaxShields(defense);
        if (GameManager.Instance != null) GameManager.Instance.RoomTimeBonus = time;
        CoinMultiplier = 1f + luck;
    }
}
