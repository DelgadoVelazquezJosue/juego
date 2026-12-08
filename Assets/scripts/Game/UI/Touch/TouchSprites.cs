using UnityEngine;

/// <summary>The touch controls' shapes, drawn once at runtime (no assets): a filled disc and a ring, antialiased.</summary>
internal static class TouchSprites
{
    private const int Size = 128;
    private static Sprite _disc, _ring;

    public static Sprite Disc => _disc != null ? _disc : _disc = Draw("Disco", 0f);

    public static Sprite Ring => _ring != null ? _ring : _ring = Draw("Anillo", 0.86f);

    /// <summary>A white disc of the texture's full width; with <paramref name="hole"/> above 0, a ring that thick inside.</summary>
    private static Sprite Draw(string name, float hole)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        var pixels = new Color32[Size * Size];
        float half = Size * 0.5f, edge = 1.5f / half;
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
            float a = 1f - Mathf.SmoothStep(1f - edge, 1f, r);
            if (hole > 0f) a *= Mathf.SmoothStep(hole - edge, hole, r);
            pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }
}
