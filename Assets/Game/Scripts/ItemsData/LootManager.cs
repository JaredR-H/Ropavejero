using System.Collections.Generic;
using UnityEngine;

/// Reglas del botin: monedas que sueltan los enemigos, contenido de los cofres, como se ven las monedas.
/// UNO por escena de juego (en el mismo objeto del GameManager o suelto). En el Tutorial no lo pongas: asi no hay botin.
public class LootManager : MonoBehaviour
{
    public static LootManager Instance { get; private set; }

    [SerializeField] ItemDatabase database;
    public ItemDatabase Database => database;

    [Header("Monedas: aspecto")]
    [Tooltip("Valor de cada tipo de moneda, de mayor a menor (p. ej. 25, 10, 5, 1).")]
    [SerializeField] int[] denominations = { 25, 10, 5, 1 };
    [Tooltip("Dibujo de cada tipo de moneda, en el MISMO orden que Denominations (gema, oro, plata, cobre...).")]
    [SerializeField] Sprite[] coinSprites;
    [Tooltip("Tamano de cada tipo de moneda (mismo orden). Las grandes valen mas y se ven mas grandes.")]
    [SerializeField] float[] coinScales = { 0.55f, 0.45f, 0.4f, 0.35f };
    [Tooltip("Color de la estela de cada tipo de moneda (mismo orden).")]
    [SerializeField] Color[] trailColors =
    {
        new Color(0.45f, 0.95f, 1f), new Color(1f, 0.85f, 0.25f), new Color(0.9f, 0.92f, 1f), new Color(1f, 0.7f, 0.35f)
    };
    [Tooltip("Maximo de monedas en pantalla por cada 'lluvia' (las cantidades grandes usan monedas de mas valor).")]
    [SerializeField] int maxCoinsPerBurst = 14;
    [SerializeField] string sortingLayerName = "Default";
    [Tooltip("Orden de dibujo de las monedas (encima del suelo, cerca del de los personajes).")]
    [SerializeField] int sortingOrder = 5;

    [Header("Monedas: vuelo")]
    [SerializeField] Vector2 flyDistance = new Vector2(0.6f, 2.2f);
    [SerializeField] Vector2 flyHeight = new Vector2(1f, 2.2f);
    [SerializeField] Vector2 flyTime = new Vector2(0.45f, 0.7f);
    [Tooltip("Distancia a la que la moneda vuela sola hacia el jugador.")]
    [SerializeField] float magnetRadius = 1.6f;

    [Header("Enemigos")]
    [Tooltip("Probabilidad de que un enemigo suelte monedas (0.35 = 35%).")]
    [SerializeField, Range(0f, 1f)] float enemyDropChance = 0.35f;
    [SerializeField] Vector2Int enemyCoins = new Vector2Int(1, 4);
    [Tooltip("Monedas que suelta el jefe al morir.")]
    [SerializeField] int bossCoins = 100;

    [Header("Cofres")]
    [Tooltip("Probabilidad de que un cofre tenga un OBJETO (el resto, monedas).")]
    [SerializeField, Range(0f, 1f)] float chestItemChance = 0.15f;
    [SerializeField] Vector2Int chestCoins = new Vector2Int(8, 30);
    [Tooltip("Probabilidad de 'premio gordo' de monedas en un cofre.")]
    [SerializeField, Range(0f, 1f)] float chestJackpotChance = 0.06f;
    [SerializeField] Vector2Int chestJackpot = new Vector2Int(60, 120);

    void Awake()
    {
        Instance = this;
        HitFxManager.Get();          // prepara desde el inicio la luz que usan las monedas
    }
    void OnEnable() => Enemy.AnyDefeated += OnEnemyDefeated;
    void OnDisable() => Enemy.AnyDefeated -= OnEnemyDefeated;
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    float Luck => PlayerInventory.Instance != null ? PlayerInventory.Instance.CoinMultiplier : 1f;

    void OnEnemyDefeated(Enemy e)
    {
        if (e == null) return;
        Vector2 pos = e.transform.position;
        if (e is BossController)
        {
            SpawnCoins(pos, Mathf.RoundToInt(bossCoins * Luck));
            return;
        }
        // La suerte sube la probabilidad y la cantidad
        if (Random.value > Mathf.Clamp01(enemyDropChance * Luck)) return;
        SpawnCoins(pos, Mathf.RoundToInt(Random.Range(enemyCoins.x, enemyCoins.y + 1) * Luck));
    }

    /// Lo que sale de un cofre: true + item si es objeto; si no, lanza monedas.
    public ItemData RollChest(Vector2 position)
    {
        if (database != null && Random.value < chestItemChance)
        {
            var exclude = PlayerInventory.Instance != null ? new List<ItemData>(PlayerInventory.Instance.Items) : null;
            var item = database.Roll(false, exclude);
            if (item != null) return item;
        }
        Vector2Int range = Random.value < chestJackpotChance ? chestJackpot : chestCoins;
        SpawnCoins(position, Mathf.RoundToInt(Random.Range(range.x, range.y + 1) * Luck));
        return null;
    }

    // ---------- Monedas ----------
    /// Lanza 'amount' monedas desde 'origin', repartidas en monedas de distinto valor.
    public void SpawnCoins(Vector2 origin, int amount)
    {
        if (amount <= 0) return;
        List<int> values = Split(amount);
        Sfx.Play(SfxId.CoinBurst, origin);
        var gm = GameManager.Instance;
        Transform parent = gm != null && gm.CurrentRoom != null ? gm.CurrentRoom.transform : null;
        for (int i = 0; i < values.Count; i++)
        {
            int d = System.Array.IndexOf(denominations, values[i]);
            Coin.Spawn(this, origin, values[i], d < 0 ? denominations.Length - 1 : d, parent, i * 0.03f);
        }
    }

    // Reparte una cantidad en pocas monedas (las grandes primero) sin pasar del maximo
    List<int> Split(int amount)
    {
        var list = new List<int>();
        int left = amount;
        // Para que se vea "lluvia", las cantidades pequenas se dan en monedas de 1
        if (amount <= 6)
        {
            for (int i = 0; i < amount; i++) list.Add(1);
            return list;
        }
        foreach (int d in denominations)
        {
            while (left >= d && list.Count < maxCoinsPerBurst - 1)
            {
                list.Add(d);
                left -= d;
            }
        }
        if (left > 0) list.Add(left);           // el resto va en la ultima moneda
        return list;
    }

    // ---------- Datos para las monedas ----------
    internal Sprite SpriteFor(int d) => coinSprites != null && d < coinSprites.Length ? coinSprites[d] : null;
    internal float ScaleFor(int d) => coinScales != null && d < coinScales.Length ? coinScales[d] : 0.4f;
    internal Color TrailFor(int d) => trailColors != null && d < trailColors.Length ? trailColors[d] : new Color(1f, 0.85f, 0.25f);
    internal string SortingLayer => sortingLayerName;
    internal int SortingOrder => sortingOrder;
    internal Vector2 FlyDistance => flyDistance;
    internal Vector2 FlyHeight => flyHeight;
    internal Vector2 FlyTime => flyTime;
    internal float MagnetRadius => magnetRadius;
}
