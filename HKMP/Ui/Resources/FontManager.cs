using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Ui.Resources;

/// <summary>
/// The font manager that stores fonts that are used in-game.
/// </summary>
internal static class FontManager {
    /// <summary>
    /// The font used for UI.
    /// </summary>
    public static Font UIFontRegular;

    /// <summary>
    /// Load the fonts by trying to find them in the game through Unity.
    /// </summary>
    public static void LoadFonts() {
        Font chinese = null;
        foreach (var font in UnityEngine.Resources.FindObjectsOfTypeAll<Font>()) {
            switch (font.name) {
                case "NotoSerifCJKsc-Regular":
                    chinese = font;
                    break;
                case "Perpetua":
                    UIFontRegular = font;
                    break;
            }
        }

        // The native menu font covers all supported UI languages.
        if (chinese) UIFontRegular = chinese;

        if (UIFontRegular == null) {
            Logger.Error("UI font regular is missing!");
        }
    }

    // Adapted from HKMultiplayerMOD RemoteAvatar, a0dfef8 (MIT, Yesid Robayo).
    // Use the installed menu font, including for map labels. The native TMP
    // title atlas omits ordinary characters that are valid in player names.
    internal static TextMesh AddName(GameObject label, Renderer anchor, float characterSize) {
        var text = label.AddComponent<TextMesh>();
        text.font = UIFontRegular;
        text.richText = false;
        text.fontSize = 48;
        text.characterSize = characterSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        var renderer = label.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = text.font.material;
        if (anchor) {
            renderer.sortingLayerID = anchor.sortingLayerID;
            renderer.sortingOrder = anchor.sortingOrder + 10;
        }
        return text;
    }
}
