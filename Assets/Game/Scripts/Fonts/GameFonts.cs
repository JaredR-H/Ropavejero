using TMPro;
using UnityEngine;

/// Las 2 fuentes del juego (titulos y textos). Vive en Assets/Resources/GameFonts.asset y la llena sola la
/// ventana "Ropavejero > UI > Cambiar fuentes". La usan los textos que se crean por codigo (precio y aviso de la tienda).
[CreateAssetMenu(menuName = "Ropavejero/Game Fonts", fileName = "GameFonts")]
public class GameFonts : ScriptableObject
{
    public TMP_FontAsset titleFont;
    [Tooltip("Opcional: material preset de los titulos (con contorno, sombra...).")]
    public Material titleMaterial;
    public TMP_FontAsset bodyFont;
    [Tooltip("Opcional: material preset de los textos.")]
    public Material bodyMaterial;

    static GameFonts instance;
    static bool loaded;

    public static GameFonts Instance
    {
        get
        {
            if (!loaded) { instance = Resources.Load<GameFonts>("GameFonts"); loaded = true; }
            return instance;
        }
    }

    /// Pone la fuente de titulo o de texto a un TMP creado por codigo (si hay GameFonts).
    public static void Apply(TMP_Text text, bool title)
    {
        var f = Instance;
        if (f == null || text == null) return;
        var font = title ? f.titleFont : f.bodyFont;
        if (font == null) return;
        text.font = font;
        var mat = title ? f.titleMaterial : f.bodyMaterial;
        if (mat != null) text.fontSharedMaterial = mat;
    }
}
