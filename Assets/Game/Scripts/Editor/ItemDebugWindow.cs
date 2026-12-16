#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// SOLO EDITOR (no existe en el build). Menu: Ropavejero > Debug de objetos.
/// Con el juego en Play: darte/quitarte cualquier objeto (con o sin animacion), monedas, simular cofres,
/// cambiar idioma y ver en vivo las estadisticas del jugador para comprobar que cada mejora funciona.
public class ItemDebugWindow : EditorWindow
{
    ItemDatabase db;
    Vector2 scroll;
    string search = "";
    bool withAnimation = true;
    bool showStats = true;

    [MenuItem("Ropavejero/Debug de objetos %#i")]      // atajo: Ctrl + Shift + I
    static void Open()
    {
        var w = GetWindow<ItemDebugWindow>("Debug objetos");
        w.minSize = new Vector2(380, 420);
    }

    void OnEnable()
    {
        if (db == null)
        {
            string guid = AssetDatabase.FindAssets("t:ItemDatabase").FirstOrDefault();
            if (guid != null) db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(AssetDatabase.GUIDToAssetPath(guid));
        }
    }

    void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

    void OnGUI()
    {
        db = (ItemDatabase)EditorGUILayout.ObjectField("Item Database", db, typeof(ItemDatabase), false);

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Dale Play a la escena Game para usar estos comandos.", MessageType.Info);
            return;
        }
        var inv = PlayerInventory.Instance;
        if (inv == null)
        {
            EditorGUILayout.HelpBox("No hay PlayerInventory en la escena (agregalo al Player).", MessageType.Warning);
            return;
        }

        // ---------- Monedas ----------
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Monedas: " + inv.Coins, EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+1")) inv.AddCoins(1);
            if (GUILayout.Button("+10")) inv.AddCoins(10);
            if (GUILayout.Button("+50")) inv.AddCoins(50);
            if (GUILayout.Button("+100")) inv.AddCoins(100);
            if (GUILayout.Button("Vaciar")) inv.TrySpend(inv.Coins);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            var lm = LootManager.Instance;
            GUI.enabled = lm != null;
            if (GUILayout.Button("Lluvia 10")) lm.SpawnCoins(PlayerPos(inv), 10);
            if (GUILayout.Button("Lluvia 50")) lm.SpawnCoins(PlayerPos(inv), 50);
            if (GUILayout.Button("Lluvia 100")) lm.SpawnCoins(PlayerPos(inv), 100);
            if (GUILayout.Button("Simular cofre"))
            {
                var item = lm.RollChest(PlayerPos(inv) + Vector2.up);
                if (item != null) ItemReveal.Present(item, inv.transform.position);
            }
            GUI.enabled = true;
        }

        // ---------- Opciones ----------
        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            withAnimation = EditorGUILayout.ToggleLeft("Con animación", withAnimation, GUILayout.Width(120));
            Loc.Current = (Language)EditorGUILayout.EnumPopup(Loc.Current);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Dar todos")) foreach (var it in Sorted()) if (!inv.Has(it)) inv.AddItem(it);
            if (GUILayout.Button("Quitar todos")) foreach (var it in inv.Items.ToList()) inv.RemoveItem(it);
            var hp = inv.GetComponent<PlayerHealth>();
            if (GUILayout.Button("Recargar escudos") && hp != null) hp.RefillShields();
        }

        // ---------- Estadisticas en vivo ----------
        showStats = EditorGUILayout.Foldout(showStats, "Estadísticas actuales del jugador", true);
        if (showStats) DrawStats(inv);

        // ---------- Lista de objetos ----------
        EditorGUILayout.Space(4);
        search = EditorGUILayout.TextField("Buscar", search);
        if (db == null) { EditorGUILayout.HelpBox("Asigna el ItemDatabase.", MessageType.Warning); return; }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        Rarity? last = null;
        foreach (var it in Sorted())
        {
            string name = it.displayName.Get();
            if (!string.IsNullOrEmpty(search) &&
                name.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0 &&
                (it.id ?? "").IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

            if (last != it.rarity)
            {
                last = it.rarity;
                var old = GUI.color;
                GUI.color = RarityInfo.ColorOf(it.rarity);
                EditorGUILayout.LabelField("— " + RarityInfo.NameOf(it.rarity).ToUpper() + " —", EditorStyles.boldLabel);
                GUI.color = old;
            }

            bool has = inv.Has(it);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                Texture tex = it.icon != null ? AssetPreview.GetAssetPreview(it.icon) : null;
                GUILayout.Label(tex, GUILayout.Width(32), GUILayout.Height(32));
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField((has ? "✔ " : "") + name, EditorStyles.boldLabel);
                    string mods = it.mods == null ? "" : string.Join("  ", it.mods.Select(RarityInfo.Describe));
                    EditorGUILayout.LabelField(mods, EditorStyles.miniLabel);
                }
                if (!has)
                {
                    if (GUILayout.Button("Dar", GUILayout.Width(60), GUILayout.Height(32)))
                    {
                        if (withAnimation) ItemReveal.Present(it, inv.transform.position);
                        else inv.AddItem(it);
                    }
                }
                else if (GUILayout.Button("Quitar", GUILayout.Width(60), GUILayout.Height(32))) inv.RemoveItem(it);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    IEnumerable<ItemData> Sorted()
    {
        if (db == null) return Enumerable.Empty<ItemData>();
        return db.items.Where(i => i != null).OrderByDescending(i => i.rarity == Rarity.Relic).ThenBy(i => i.rarity);
    }

    static Vector2 PlayerPos(PlayerInventory inv) => inv.transform.position;

    static void DrawStats(PlayerInventory inv)
    {
        var pc = inv.GetComponent<PlayerController>();
        var pa = inv.GetComponent<PlayerAttack>();
        var hp = inv.GetComponent<PlayerHealth>();
        var gm = GameManager.Instance;
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            if (hp != null) EditorGUILayout.LabelField("Resistencia (escudos)", hp.Shields + " / " + hp.MaxShields);
            if (pa != null)
            {
                EditorGUILayout.LabelField("Ataque extra", "+" + pa.BonusDamage + "  (golpe normal = " + (1 + pa.BonusDamage) + ")");
                EditorGUILayout.LabelField("Velocidad de carga", "x" + pa.ChargeSpeedMultiplier.ToString("0.00"));
            }
            if (pc != null)
            {
                EditorGUILayout.LabelField("Velocidad", "x" + pc.StatMoveMultiplier.ToString("0.00"));
                EditorGUILayout.LabelField("Distancia de dash", "x" + pc.StatDashDistance.ToString("0.00"));
                EditorGUILayout.LabelField("Espera de dash", "x" + pc.StatDashCooldown.ToString("0.00"));
                EditorGUILayout.LabelField("Invulnerable en dash", "+" + pc.StatDashInvulnerability.ToString("0.00") + " s");
            }
            if (gm != null) EditorGUILayout.LabelField("Tiempo extra por sala", "+" + gm.RoomTimeBonus.ToString("0") + " s (desde la próxima sala)");
            EditorGUILayout.LabelField("Monedas", "x" + inv.CoinMultiplier.ToString("0.00"));
        }
    }
}
#endif
