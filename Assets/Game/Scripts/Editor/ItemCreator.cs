#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// Menu: Ropavejero > Crear o actualizar objetos.
/// Crea/actualiza 3 objetos principales + 19 objetos (ES/EN/PT) y el ItemDatabase en Assets/Game/Items.
/// Si un objeto ya existe, actualiza textos y mejoras pero CONSERVA su icono y su precio manual.
public static class ItemCreator
{
    const string Folder = "Assets/Game/Items";

    struct Def
    {
        public string id; public Rarity r;
        public string nEs, nEn, nPt, dEs, dEn, dPt;
        public StatMod[] mods;
    }

    static StatMod M(StatType s, float a) => new StatMod(s, a);

    static readonly Def[] Defs =
    {
        // ================= OBJETOS PRINCIPALES (no salen en tienda ni cofres) =================
        new Def { id = "cayena", r = Rarity.Relic,
            nEs = "Cayena", nEn = "Hibiscus", nPt = "Hibisco",
            dEs = "La flor de la costa. Florece aunque el sol queme: aguantas más.", dEn = "The flower of the coast. It blooms even under a burning sun: you endure more.", dPt = "A flor da costa. Floresce mesmo sob o sol forte: você aguenta mais.",
            mods = new[] { M(StatType.Defense, 1f), M(StatType.RoomTime, 10f) } },
        new Def { id = "sombrero_vueltiao", r = Rarity.Relic,
            nEs = "Sombrero Vueltiao", nEn = "Vueltiao Hat", nPt = "Chapéu Vueltiao",
            dEs = "Tejido vuelta a vuelta. Te mueves con el viento de la sabana.", dEn = "Woven turn by turn. You move with the savanna wind.", dPt = "Tecido volta a volta. Você se move com o vento da savana.",
            mods = new[] { M(StatType.MoveSpeed, 0.1f), M(StatType.DashDistance, 0.2f), M(StatType.DashCooldown, 0.15f) } },
        new Def { id = "acordeon", r = Rarity.Relic,
            nEs = "Acordeón", nEn = "Accordion", nPt = "Acordeão",
            dEs = "Cada nota es un golpe. Con él, el Ropavejero te escucha.", dEn = "Every note is a hit. With it, the Ropavejero hears you.", dPt = "Cada nota é um golpe. Com ele, o Ropavejero te escuta.",
            mods = new[] { M(StatType.Damage, 1f), M(StatType.ChargeSpeed, 0.25f) } },

        // ---------------- Comunes ----------------
        new Def { id = "bollo_yuca", r = Rarity.Common,
            nEs = "Bollo de Yuca", nEn = "Cassava Bun", nPt = "Bolinho de Mandioca",
            dEs = "Huele a casa. Te da energía para correr más.", dEn = "It smells like home. Gives you energy to run faster.", dPt = "Tem cheiro de casa. Dá energia para correr mais.",
            mods = new[] { M(StatType.MoveSpeed, 0.1f) } },
        new Def { id = "arena_puerto", r = Rarity.Common,
            nEs = "Arena de Puerto Colombia", nEn = "Puerto Colombia Sand", nPt = "Areia de Puerto Colombia",
            dEs = "Un puñado de playa. Tu dash llega más lejos.", dEn = "A handful of beach. Your dash goes further.", dPt = "Um punhado de praia. Seu dash vai mais longe.",
            mods = new[] { M(StatType.DashDistance, 0.15f) } },
        new Def { id = "butifarra", r = Rarity.Common,
            nEs = "Butifarra Soledeña", nEn = "Soledad Sausage", nPt = "Linguiça de Soledad",
            dEs = "¡Butifarra, butifarra! Te para el tiempo un ratico.", dEn = "Butifarra, butifarra! Buys you a little time.", dPt = "Butifarra, butifarra! Te dá um tempinho a mais.",
            mods = new[] { M(StatType.RoomTime, 5f) } },
        new Def { id = "abarcas", r = Rarity.Common,
            nEs = "Abarcas Tres Puntá", nEn = "Three-Point Sandals", nPt = "Sandálias Três Pontas",
            dEs = "Pisan firme en la arena y en la piedra.", dEn = "They step firmly on sand and stone.", dPt = "Pisam firme na areia e na pedra.",
            mods = new[] { M(StatType.MoveSpeed, 0.05f), M(StatType.DashDistance, 0.1f) } },

        // ---------------- No comunes ----------------
        new Def { id = "ponchera_palenquera", r = Rarity.Uncommon,
            nEs = "Ponchera Palenquera", nEn = "Palenquera Bowl", nPt = "Bacia Palenquera",
            dEs = "La cargan en la cabeza bajo el sol. Aguanta un golpe más en cada sala.", dEn = "Carried on the head under the sun. Take one more hit in every room.", dPt = "Levada na cabeça sob o sol. Aguente mais um golpe em cada sala.",
            mods = new[] { M(StatType.Defense, 1f) } },
        new Def { id = "maicena", r = Rarity.Uncommon,
            nEs = "Maicena de Carnaval", nEn = "Carnival Cornstarch", nPt = "Amido de Carnaval",
            dEs = "Donde cae la maicena, aparecen monedas.", dEn = "Where the cornstarch falls, coins appear.", dPt = "Onde cai o amido, aparecem moedas.",
            mods = new[] { M(StatType.CoinLuck, 0.25f) } },
        new Def { id = "guacharaca", r = Rarity.Uncommon,
            nEs = "Guacharaca", nEn = "Guacharaca", nPt = "Guacharaca",
            dEs = "Con ritmo, el golpe cargado se llena más rápido.", dEn = "With rhythm, your charged hit fills faster.", dPt = "Com ritmo, o golpe carregado enche mais rápido.",
            mods = new[] { M(StatType.ChargeSpeed, 0.3f) } },
        new Def { id = "mochila_wayuu", r = Rarity.Uncommon,
            nEs = "Mochila Wayuu", nEn = "Wayuu Bag", nPt = "Bolsa Wayuu",
            dEs = "Tejida en La Guajira. Cabe todo lo que brilla.", dEn = "Woven in La Guajira. Everything shiny fits inside.", dPt = "Tecida em La Guajira. Cabe tudo que brilha.",
            mods = new[] { M(StatType.CoinLuck, 0.2f), M(StatType.MoveSpeed, 0.05f) } },

        // ---------------- Raros ----------------
        new Def { id = "baston_marimonda", r = Rarity.Rare,
            nEs = "Bastón de Marimonda", nEn = "Marimonda Cane", nPt = "Bengala de Marimonda",
            dEs = "Golpea más fuerte.", dEn = "Hit harder.", dPt = "Bata mais forte.",
            mods = new[] { M(StatType.Damage, 1f) } },
        new Def { id = "mascara_torito", r = Rarity.Rare,
            nEs = "Máscara de Torito", nEn = "Little Bull Mask", nPt = "Máscara de Tourinho",
            dEs = "Cuernos firmes y patas ligeras.", dEn = "Firm horns and light hooves.", dPt = "Chifres firmes e patas leves.",
            mods = new[] { M(StatType.Defense, 1f), M(StatType.MoveSpeed, 0.05f) } },
        new Def { id = "careta_monocuco", r = Rarity.Rare,
            nEs = "Careta de Monocuco", nEn = "Monocuco Mask", nPt = "Máscara de Monocuco",
            dEs = "Nadie sabe quién eres. Esquiva más seguido y sin miedo.", dEn = "Nobody knows who you are. Dodge more often, without fear.", dPt = "Ninguém sabe quem você é. Esquive mais vezes, sem medo.",
            mods = new[] { M(StatType.DashCooldown, 0.3f), M(StatType.DashInvulnerability, 0.15f) } },
        new Def { id = "hamaca_sanjacintera", r = Rarity.Rare,
            nEs = "Hamaca Sanjacintera", nEn = "San Jacinto Hammock", nPt = "Rede de San Jacinto",
            dEs = "Un buen descanso entre sala y sala.", dEn = "A good rest between rooms.", dPt = "Um bom descanso entre as salas.",
            mods = new[] { M(StatType.Defense, 1f), M(StatType.RoomTime, 8f) } },

        // ---------------- Epicos ----------------
        new Def { id = "tambor_alegre", r = Rarity.Epic,
            nEs = "Tambor Alegre", nEn = "Alegre Drum", nPt = "Tambor Alegre",
            dEs = "Cada golpe retumba como en el desfile.", dEn = "Every hit booms like in the parade.", dPt = "Cada golpe ressoa como no desfile.",
            mods = new[] { M(StatType.Damage, 1f), M(StatType.ChargeSpeed, 0.2f) } },
        new Def { id = "pollera_colora", r = Rarity.Epic,
            nEs = "Pollera Colorá", nEn = "Red Pollera Skirt", nPt = "Saia Pollera Vermelha",
            dEs = "Gira, gira y nadie te alcanza.", dEn = "Spin and spin, and nobody catches you.", dPt = "Gira, gira e ninguém te alcança.",
            mods = new[] { M(StatType.MoveSpeed, 0.15f), M(StatType.DashDistance, 0.2f) } },
        new Def { id = "gaita_sanjacinto", r = Rarity.Epic,
            nEs = "Gaita de San Jacinto", nEn = "San Jacinto Flute", nPt = "Gaita de San Jacinto",
            dEs = "Su canto alarga la noche: más tiempo y más rapidez.", dEn = "Its song makes the night longer: more time and more speed.", dPt = "Seu canto alonga a noite: mais tempo e mais rapidez.",
            mods = new[] { M(StatType.RoomTime, 10f), M(StatType.MoveSpeed, 0.1f) } },

        // ---------------- Legendarios ----------------
        new Def { id = "corona_reina", r = Rarity.Legendary,
            nEs = "Corona de la Reina del Carnaval", nEn = "Carnival Queen's Crown", nPt = "Coroa da Rainha do Carnaval",
            dEs = "Quien la lleva, manda. Y cobra.", dEn = "Whoever wears it, rules. And gets paid.", dPt = "Quem a usa, manda. E recebe.",
            mods = new[] { M(StatType.Defense, 2f), M(StatType.CoinLuck, 0.5f) } },
        new Def { id = "capa_joselito", r = Rarity.Legendary,
            nEs = "Capa de Garabato", nEn = "Garabato Cape", nPt = "Capa de Garabato",
            dEs = "La capa de la danza donde la vida le gana a la muerte. Con ella vuelas y la muerte no te alcanza.", dEn = "The cape of the dance where life defeats death. With it you fly, and death can't catch you.", dPt = "A capa da dança em que a vida vence a morte. Com ela você voa, e a morte não te alcança.",
            mods = new[] { M(StatType.DashDistance, 0.3f), M(StatType.DashCooldown, 0.3f), M(StatType.DashInvulnerability, 0.2f) } },

        // ---------------- Miticos ----------------
        new Def { id = "garabato", r = Rarity.Mythic,
            nEs = "Arepa de Huevo", nEn = "Arepa with Egg", nPt = "Arepa com Ovo",
            dEs = "Crujiente por fuera, con el huevo escondido adentro. Pegas duro y te escurres sin que te toquen.", dEn = "Crispy outside, with an egg hidden inside. You hit hard and slip away untouched.", dPt = "Crocante por fora, com o ovo escondido dentro. Você bate forte e escapa sem ser tocado.",
            mods = new[] { M(StatType.Damage, 2f), M(StatType.DashCooldown, 0.3f), M(StatType.DashInvulnerability, 0.25f) } },
        new Def { id = "turbante_congo", r = Rarity.Mythic,
            nEs = "Cayeye", nEn = "Cayeye", nPt = "Cayeye",
            dEs = "Guineo verde machacado con queso costeño. Alimenta como ninguno: nada te tumba.", dEn = "Mashed green banana with coastal cheese. Nothing fills you up like it: nothing knocks you down.", dPt = "Banana verde amassada com queijo costeño. Alimenta como nenhum outro: nada te derruba.",
            mods = new[] { M(StatType.Defense, 2f), M(StatType.Damage, 1f), M(StatType.MoveSpeed, 0.15f), M(StatType.RoomTime, 10f) } },
    };

    // Objetos de la version anterior que ya no se usan: se sacan del ItemDatabase (el archivo no se borra).
    static readonly string[] Obsolete = { "reloj_muelle", "pluma_garza", "farol_castillo", "corazon_salgar", "ojo_ropavejero" };

    [MenuItem("Ropavejero/Crear o actualizar objetos")]
    public static void Create()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Game")) AssetDatabase.CreateFolder("Assets", "Game");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game", "Items");

        string dbPath = Folder + "/ItemDatabase.asset";
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(dbPath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(db, dbPath);
        }

        int created = 0, updated = 0;
        foreach (var d in Defs)
        {
            string path = Folder + "/" + d.id + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            bool isNew = item == null;
            if (isNew) item = ScriptableObject.CreateInstance<ItemData>();

            // Se actualizan textos, rareza y mejoras. Se CONSERVAN el icono y el precio manual.
            item.id = d.id;
            item.rarity = d.r;
            item.displayName = new LocalizedText(d.nEs, d.nEn, d.nPt);
            item.description = new LocalizedText(d.dEs, d.dEn, d.dPt);
            item.mods = d.mods;
            bool relic = d.r == Rarity.Relic;
            item.inShop = !relic;
            item.inChests = !relic;

            if (isNew) { AssetDatabase.CreateAsset(item, path); created++; }
            else { EditorUtility.SetDirty(item); updated++; }
            if (!db.items.Contains(item)) db.items.Add(item);
        }

        // El arma: solo para la animacion de WeaponPickup (no va en el ItemDatabase, no sale en tienda ni cofres)
        {
            string path = Folder + "/arma.asset";
            var weapon = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            bool isNew = weapon == null;
            if (isNew) weapon = ScriptableObject.CreateInstance<ItemData>();
            weapon.id = "arma";
            weapon.rarity = Rarity.Relic;
            weapon.displayName = new LocalizedText("Machete", "Machete", "Facão");
            weapon.description = new LocalizedText("Ahora puedes golpear. Mantén presionado para un golpe cargado.",
                                                   "Now you can hit. Hold to charge a stronger hit.",
                                                   "Agora você pode golpear. Segure para um golpe carregado.");
            weapon.mods = new StatMod[0];
            weapon.inShop = false;
            weapon.inChests = false;
            if (isNew) { AssetDatabase.CreateAsset(weapon, path); created++; }
            else EditorUtility.SetDirty(weapon);
            db.items.Remove(weapon);
        }

        int removed = db.items.RemoveAll(it => it == null || System.Array.IndexOf(Obsolete, it.id) >= 0);

        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();
        Selection.activeObject = db;
        Debug.Log("ItemCreator: " + created + " nuevos, " + updated + " actualizados, " + removed +
                  " viejos quitados del ItemDatabase. Asigna el dibujo (Icon) a los que no lo tengan.");
    }
}
#endif
