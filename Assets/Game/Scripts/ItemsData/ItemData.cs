using UnityEngine;

/// Rareza de un objeto: decide su color, su precio y lo dificil que es conseguirlo.
/// Relic = los 3 objetos principales (Cayena, Sombrero vueltiao, Acordeon): no salen en tienda ni cofres.
public enum Rarity { Common = 0, Uncommon = 1, Rare = 2, Epic = 3, Legendary = 4, Mythic = 5, Relic = 6 }

/// Lo que puede mejorar un objeto.
public enum StatType
{
    Defense = 0,          // golpes extra que aguanta antes de morir (por sala)
    Damage = 1,           // dano extra por golpe
    MoveSpeed = 2,        // % de velocidad al caminar (0.1 = +10%)
    DashDistance = 3,     // % de distancia del dash
    DashCooldown = 4,     // % MENOS de espera entre dashes (0.3 = 30% menos)
    DashInvulnerability = 5, // segundos extra de invulnerabilidad en el dash
    RoomTime = 6,         // segundos extra en cada sala con reloj
    CoinLuck = 7,         // % mas de monedas
    ChargeSpeed = 8,      // % mas rapida la carga del golpe
}

[System.Serializable]
public struct StatMod
{
    public StatType stat;
    [Tooltip("Defensa/Dano/Tiempo: cantidad entera (1, 2, 5...). Porcentajes: 0.1 = 10%. Invulnerabilidad: segundos.")]
    public float amount;

    public StatMod(StatType stat, float amount)
    {
        this.stat = stat;
        this.amount = amount;
    }
}

/// Un objeto coleccionable (con perks). Se crea en Project: clic derecho > Create > Ropavejero > Item.
[CreateAssetMenu(menuName = "Ropavejero/Item", fileName = "Item")]
public class ItemData : ScriptableObject
{
    [Tooltip("Identificador unico (sin espacios). Sirve para no repetir objetos.")]
    public string id;
    public LocalizedText displayName = new LocalizedText();
    public LocalizedText description = new LocalizedText();
    [Tooltip("Dibujo del objeto (mirando de frente, fondo transparente). Se usa en el suelo, en la tienda, en la animacion y en la UI.")]
    public Sprite icon;
    public Rarity rarity = Rarity.Common;
    public StatMod[] mods;

    [Header("Donde puede salir")]
    public bool inShop = true;
    public bool inChests = true;
    [Tooltip("0 = usa el precio por rareza del ItemDatabase.")]
    public int priceOverride = 0;
}

/// Colores y nombres de las rarezas.
public static class RarityInfo
{
    public static Color ColorOf(Rarity r)
    {
        switch (r)
        {
            case Rarity.Uncommon: return new Color(0.35f, 0.85f, 0.35f);
            case Rarity.Rare: return new Color(0.25f, 0.55f, 1f);
            case Rarity.Epic: return new Color(0.68f, 0.35f, 0.95f);
            case Rarity.Legendary: return new Color(1f, 0.6f, 0.15f);
            case Rarity.Mythic: return new Color(0.95f, 0.2f, 0.25f);
            case Rarity.Relic: return new Color(1f, 0.84f, 0.29f);
            default: return new Color(0.95f, 0.93f, 0.9f);
        }
    }

    public static string NameOf(Rarity r)
    {
        switch (r)
        {
            case Rarity.Uncommon: return Loc.Pick("No común", "Uncommon", "Incomum");
            case Rarity.Rare: return Loc.Pick("Raro", "Rare", "Raro");
            case Rarity.Epic: return Loc.Pick("Épico", "Epic", "Épico");
            case Rarity.Legendary: return Loc.Pick("Legendario", "Legendary", "Lendário");
            case Rarity.Mythic: return Loc.Pick("Mítico", "Mythic", "Mítico");
            case Rarity.Relic: return Loc.Pick("Objeto principal", "Key item", "Objeto principal");
            default: return Loc.Pick("Común", "Common", "Comum");
        }
    }

    /// Las rarezas desde Raro tienen la animacion completa al recogerlas.
    public static bool IsBig(Rarity r) => r >= Rarity.Rare;

    public static bool IsRelic(Rarity r) => r == Rarity.Relic;

    /// Texto corto de una mejora: "+1 Defensa", "+10% Velocidad"...
    public static string Describe(StatMod m)
    {
        float a = m.amount;
        string pct = "+" + Mathf.RoundToInt(a * 100f) + "%";
        string sign = a >= 0 ? "+" : "";
        switch (m.stat)
        {
            case StatType.Defense: return sign + a.ToString("0") + " " + Loc.Pick("Resistencia", "Resistance", "Resistência");
            case StatType.Damage: return sign + a.ToString("0") + " " + Loc.Pick("Ataque", "Attack", "Ataque");
            case StatType.MoveSpeed: return pct + " " + Loc.Pick("Velocidad", "Speed", "Velocidade");
            case StatType.DashDistance: return pct + " " + Loc.Pick("Distancia de dash", "Dash distance", "Distância do dash");
            case StatType.DashCooldown: return "-" + Mathf.RoundToInt(a * 100f) + "% " + Loc.Pick("Espera de dash", "Dash cooldown", "Recarga do dash");
            case StatType.DashInvulnerability: return "+" + a.ToString("0.0#") + "s " + Loc.Pick("Invulnerable en dash", "Dash invulnerability", "Invulnerável no dash");
            case StatType.RoomTime: return sign + a.ToString("0") + "s " + Loc.Pick("por sala", "per room", "por sala");
            case StatType.CoinLuck: return pct + " " + Loc.Pick("Monedas", "Coins", "Moedas");
            case StatType.ChargeSpeed: return pct + " " + Loc.Pick("Carga del golpe", "Charge speed", "Carga do golpe");
        }
        return "";
    }
}
