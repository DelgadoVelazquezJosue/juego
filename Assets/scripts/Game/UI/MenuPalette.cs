using UnityEngine;

/// <summary>
/// The game's identity colors (decision P45): Ink Black gives depth (backgrounds, silhouettes, panels), Olive Leaf
/// ties the screens to the forest (lines, tracks), Golden Glow marks what is selected and what matters, and White
/// keeps the text readable. Variations only in lightness and transparency (WithAlpha, Shade).
/// </summary>
public static class MenuPalette
{
    public static readonly Color Ink   = new Color(0f, 8f / 255f, 15f / 255f);          // #00080F
    public static readonly Color Olive = new Color(89f / 255f, 104f / 255f, 31f / 255f);  // #59681F
    public static readonly Color Gold  = new Color(236f / 255f, 212f / 255f, 68f / 255f); // #ECD444
    public static readonly Color White = Color.white;                                     // #FFFFFF

    public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    /// <summary>The color darkened by <paramref name="k"/> (0–1), keeping its alpha.</summary>
    public static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
}
