#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// SOLO EDITOR. Menu Ropavejero > Idiomas:
///  1. Recolectar textos (escena abierta): junta TODOS los textos que ve el jugador (TextMeshPro de la escena y de
///     los prefabs, textos del tutorial, mensajes del juego) en la tabla Assets/Resources/Translations.asset.
///     Hazlo en cada escena (Splash, MainMenu, Tutorial, Game).
///  2. Exportar CSV: crea Assets/Game/Translations/Textos.csv (columnas es, en, pt) para traducirlo
///     (en Excel / Google Sheets, o mandandoselo a quien lo traduzca).
///  3. Importar CSV: vuelve a leer ese archivo ya traducido y llena la tabla.
/// Ropavejero > UI > Efecto en botones: agrega ButtonFeel a todos los botones de la escena.
public static class LanguageTools
{
    const string AssetPath = "Assets/Resources/Translations.asset";
    const string CsvFolder = "Assets/Game/Translations";
    const string CsvPath = CsvFolder + "/Textos.csv";

    // Textos del codigo y de los menus, ya traducidos (es, en, pt)
    static readonly string[][] Known =
    {
        new[] { "¡Sala completada!", "Room cleared!", "Sala concluída!" },
        new[] { "¡Tienes todos los objetos! Busca la salida", "You have all the items! Find the exit", "Você tem todos os objetos! Encontre a saída" },
        new[] { "Objeto {0}/{1}", "Item {0}/{1}", "Objeto {0}/{1}" },
        new[] { "¡El Ropavejero te atrapó! Te quedan {0} intentos", "The Ropavejero caught you! {0} tries left", "O Ropavejero te pegou! Restam {0} tentativas" },
        new[] { "¡El Ropavejero te atrapó! Este es tu último intento", "The Ropavejero caught you! This is your last try", "O Ropavejero te pegou! Esta é sua última tentativa" },
        new[] { "Te faltan recuerdos: {0}/{1}", "Memories missing: {0}/{1}", "Faltam memórias: {0}/{1}" },
        new[] { "Muertes: {0}", "Deaths: {0}", "Mortes: {0}" },
        new[] { "Objetos: {0}/{1}", "Items: {0}/{1}", "Objetos: {0}/{1}" },
        new[] { "Muertes: {0}\nTiempo: {1}\nObjetos: {2}/{3}", "Deaths: {0}\nTime: {1}\nItems: {2}/{3}", "Mortes: {0}\nTempo: {1}\nObjetos: {2}/{3}" },
        new[] { "¡Se acabó el tiempo! Inténtalo otra vez.", "Time's up! Try again.", "O tempo acabou! Tente de novo." },
        new[] { "¡Estás listo! El castillo te espera...", "You're ready! The castle awaits...", "Você está pronto! O castelo te espera..." },
        new[] { "¡Bastón!", "Cane!", "Bengala!" },
        new[] { "¡Machete!", "Machete!", "Facão!" },
        new[] { "CLIC IZQUIERDO", "LEFT CLICK", "CLIQUE ESQUERDO" },
        new[] { "MANTÉN CLIC IZQUIERDO", "HOLD LEFT CLICK", "SEGURE O CLIQUE ESQUERDO" },
        new[] { "ESPACIO", "SPACE", "ESPAÇO" },
        new[] { "Pausa", "Pause", "Pausa" },
        new[] { "Continuar", "Continue", "Continuar" },
        new[] { "Reanudar", "Resume", "Retomar" },
        new[] { "Reiniciar", "Restart", "Reiniciar" },
        new[] { "Reintentar", "Retry", "Tentar de novo" },
        new[] { "Opciones", "Options", "Opções" },
        new[] { "Salir", "Quit", "Sair" },
        new[] { "Jugar", "Play", "Jogar" },
        new[] { "Nueva partida", "New game", "Novo jogo" },
        new[] { "Créditos", "Credits", "Créditos" },
        new[] { "Menú", "Menu", "Menu" },
        new[] { "Menú principal", "Main menu", "Menu principal" },
        new[] { "Volver", "Back", "Voltar" },
        new[] { "Volver al menú", "Back to menu", "Voltar ao menu" },
        new[] { "Victoria", "Victory", "Vitória" },
        new[] { "¡Victoria!", "Victory!", "Vitória!" },
        new[] { "Fin del juego", "Game over", "Fim de jogo" },
        new[] { "Tiempo", "Time", "Tempo" },
        new[] { "Muertes", "Deaths", "Mortes" },
        new[] { "Objetos", "Items", "Objetos" },
        new[] { "Presiona cualquier tecla", "Press any key", "Pressione qualquer tecla" },
        new[] { "Presiona Enter", "Press Enter", "Pressione Enter" },
        new[] { "Saltar", "Skip", "Pular" },
        new[] { "Sí", "Yes", "Sim" },
        new[] { "No", "No", "Não" },
    };

    // Componentes cuyos textos escritos en el Inspector tambien se recogen
    static bool CollectStringsOf(MonoBehaviour mb)
    {
        if (mb == null) return false;
        string n = mb.GetType().Name;
        return n.StartsWith("Tutorial") || n == "WeaponPickup" || n == "GameManager" || n == "UIManager" || n.Contains("Dialogue");
    }

    // ===================== 1. Recolectar =====================
    [MenuItem("Ropavejero/Idiomas/1. Recolectar textos (escena abierta)")]
    static void Collect()
    {
        var table = LoadOrCreate();
        var found = new List<string>();

        // TextMeshPro de las escenas abiertas
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            AddIfText(t, found);

        // TextMeshPro dentro de prefabs del proyecto
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (go == null) continue;
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) AddIfText(t, found);
        }

        // Textos escritos en el Inspector (pasos y dialogos del tutorial, mensajes...): en la escena Y en los prefabs
        // (las salas del tutorial suelen ser prefabs que se crean al jugar, por eso no estaban en la escena)
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            CollectInspectorStrings(mb, found);
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (go == null) continue;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) CollectInspectorStrings(mb, found);
        }
        // Teclas del tutorial (keyMove, keyAttack...): se recogen aparte
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null || mb.GetType().Name != "TutorialUI") continue;
            var so = new SerializedObject(mb);
            foreach (var f in new[] { "keyMove", "keyAttack", "keyCharge", "keyDash", "keyContinue" })
            {
                var p = so.FindProperty(f);
                if (p != null && LooksLikeText(p.stringValue)) found.Add(p.stringValue.Trim());
            }
        }

        int added = 0;
        foreach (var k in Known) added += Add(table, k[0], k[1], k[2]) ? 1 : 0;
        foreach (var s in found.Distinct()) added += Add(table, s, "", "") ? 1 : 0;

        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
        Tr.Reload();
        int missing = table.entries.Count(e => string.IsNullOrEmpty(e.en) || string.IsNullOrEmpty(e.pt));
        Selection.activeObject = table;
        Debug.Log("Idiomas: " + added + " textos nuevos en la tabla (" + table.entries.Count + " en total, " + missing +
                  " sin traducir). Repite en cada escena y luego usa '2. Exportar CSV'.");
    }

    static void CollectInspectorStrings(MonoBehaviour mb, List<string> found)
    {
        if (!CollectStringsOf(mb)) return;
        var so = new SerializedObject(mb);
        var it = so.GetIterator();
        while (it.Next(true))
        {
            if (it.propertyType != SerializedPropertyType.String) continue;
            string path = it.propertyPath.ToLowerInvariant();
            if (path.Contains("scene") || path.Contains("tag") || path.Contains("layer") || path.Contains("anim") ||
                path.Contains("editorclassidentifier") || path.Contains("trigger") || path.Contains("state")) continue;
            if (path.Contains("key") && !path.StartsWith("key")) continue;
            if (LooksLikeText(it.stringValue)) found.Add(it.stringValue.Trim());
        }
    }

    static void AddIfText(TMP_Text t, List<string> list)
    {
        if (t == null || t.GetComponent<LocText>() != null || t.GetComponent<NoTranslate>() != null) return;
        if (t.GetComponentInParent<OptionsMenu>(true) != null) return;
        if (LooksLikeText(t.text)) list.Add(t.text.Trim());
    }

    // Tiene al menos 2 letras (descarta numeros, "100%", "-", "<", "$80"...)
    static bool LooksLikeText(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        if (s.Contains("::") || s.Trim() == "New Text") return false;       // nombres internos de Unity
        int letters = s.Count(char.IsLetter);
        return letters >= 2;
    }

    static bool Add(Translations table, string es, string en, string pt)
    {
        var e = table.entries.FirstOrDefault(x => x.es != null && x.es.Trim() == es.Trim());
        if (e != null)
        {
            if (string.IsNullOrEmpty(e.en) && !string.IsNullOrEmpty(en)) e.en = en;
            if (string.IsNullOrEmpty(e.pt) && !string.IsNullOrEmpty(pt)) e.pt = pt;
            return false;
        }
        table.entries.Add(new Translations.Entry { es = es, en = en, pt = pt });
        return true;
    }

    static Translations LoadOrCreate()
    {
        var t = AssetDatabase.LoadAssetAtPath<Translations>(AssetPath);
        if (t != null) return t;
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        t = ScriptableObject.CreateInstance<Translations>();
        AssetDatabase.CreateAsset(t, AssetPath);
        return t;
    }

    // ===================== 2. Exportar CSV =====================
    [MenuItem("Ropavejero/Idiomas/2. Exportar CSV para traducir")]
    static void Export()
    {
        var table = LoadOrCreate();
        if (!AssetDatabase.IsValidFolder("Assets/Game")) AssetDatabase.CreateFolder("Assets", "Game");
        if (!AssetDatabase.IsValidFolder(CsvFolder)) AssetDatabase.CreateFolder("Assets/Game", "Translations");
        var sb = new StringBuilder();
        sb.AppendLine("es,en,pt");
        foreach (var e in table.entries) sb.AppendLine(Q(e.es) + "," + Q(e.en) + "," + Q(e.pt));
        File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(true));
        AssetDatabase.ImportAsset(CsvPath);
        EditorUtility.RevealInFinder(CsvPath);
        Debug.Log("Idiomas: exporte " + table.entries.Count + " textos a " + CsvPath + ". Llena las columnas en y pt y usa '3. Importar CSV'.");
    }

    static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    // ===================== 3. Importar CSV =====================
    [MenuItem("Ropavejero/Idiomas/3. Importar CSV traducido")]
    static void Import()
    {
        string path = File.Exists(CsvPath) ? CsvPath : EditorUtility.OpenFilePanel("CSV de traducciones", Application.dataPath, "csv");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var rows = ParseCsv(File.ReadAllText(path, Encoding.UTF8));
        var table = LoadOrCreate();
        int updated = 0;
        for (int i = 1; i < rows.Count; i++)                           // la fila 0 es el encabezado
        {
            var r = rows[i];
            if (r.Count < 1 || string.IsNullOrWhiteSpace(r[0])) continue;
            string es = r[0], en = r.Count > 1 ? r[1] : "", pt = r.Count > 2 ? r[2] : "";
            var e = table.entries.FirstOrDefault(x => x.es != null && x.es.Trim() == es.Trim());
            if (e == null) { e = new Translations.Entry { es = es }; table.entries.Add(e); }
            if (!string.IsNullOrEmpty(en)) e.en = en;
            if (!string.IsNullOrEmpty(pt)) e.pt = pt;
            updated++;
        }
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
        Tr.Reload();
        int missing = table.entries.Count(e => string.IsNullOrEmpty(e.en) || string.IsNullOrEmpty(e.pt));
        Debug.Log("Idiomas: importe " + updated + " filas. Quedan " + missing + " textos sin traducir.");
    }

    // CSV con comillas (soporta comas, comillas y saltos de linea dentro de un texto). Acepta , o ;
    static List<List<string>> ParseCsv(string text)
    {
        if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
        char sep = text.IndexOf('\n') > 0 && text.Substring(0, text.IndexOf('\n')).Contains(";") ? ';' : ',';
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == sep) { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = new List<string>();
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }

    [MenuItem("Ropavejero/Idiomas/Abrir tabla de traducciones")]
    static void OpenTable() => Selection.activeObject = LoadOrCreate();

    // ===================== Efecto en botones =====================
    [MenuItem("Ropavejero/UI/Efecto en botones (escena abierta)")]
    static void AddButtonFeel()
    {
        int n = 0;
        foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b.GetComponent<ButtonFeel>() != null || b.GetComponentInChildren<TMP_Text>(true) == null) continue;
            Undo.AddComponent<ButtonFeel>(b.gameObject);
            n++;
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("Agregue ButtonFeel a " + n + " botones. Guarda la escena (Ctrl+S).");
    }
}
#endif
