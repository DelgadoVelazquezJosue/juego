using System.IO;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The narration's parchment (decision P53): Assets/Resources/UI/Pergamino.png, painted from code with a fixed seed so
    /// it carries no third-party license. A strip of aged washi paper (warm, with long fibres, soft ink-brown stains and
    /// its long edges darkened and slightly torn), two thin ink rules along the edges and a faint ink brushstroke, held at
    /// both ends by the dark lacquered rods of a hanging scroll. Imported as a sliced Sprite (the rods and the edges never
    /// stretch). Subtitles loads it from Resources. StorySetup calls Build; menu: Tools → Warrior Woke → Pintar Pergamino.
    /// </summary>
    internal static class ParchmentArt
    {
        public const string PngPath = "Assets/Resources/UI/Pergamino.png";
        private const int W = 1024, H = 200;
        /// <summary>Where the paper starts at each end (the rods are left of it and right of it) and its top and bottom margin.</summary>
        private const int RodWidth = 30, PaperInset = 22, PaperMargin = 14;
        private const int BorderX = 72, BorderY = 30;

        [MenuItem("Tools/Warrior Woke/Pintar Pergamino")]
        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PngPath));
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color[W * H];
            var rng = new System.Random(53);
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;
            Color paper = new Color(0.86f, 0.79f, 0.64f), stain = new Color(0.52f, 0.39f, 0.25f), burnt = new Color(0.30f, 0.20f, 0.12f);
            Color ink = MenuPalette.Ink;

            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c;
                    float a = 1f;
                    bool rod = x < RodWidth || x >= W - RodWidth;
                    if (rod)
                    {
                        // A lacquered rod: a cylinder lit from the upper left, with rounded caps past the paper
                        float u = (x < RodWidth ? x : W - 1 - x) / (float)(RodWidth - 1); // 0 at the outer edge
                        float shade = 0.35f + 0.65f * Mathf.Sin(u * Mathf.PI);
                        c = Color.Lerp(new Color(0.05f, 0.03f, 0.03f), new Color(0.28f, 0.16f, 0.10f), shade);
                        float cap = Mathf.Min(y, H - 1 - y);
                        a = Mathf.Clamp01((cap - 1f) / 3f);
                    }
                    else
                    {
                        int top = H - 1 - PaperMargin, bottom = PaperMargin;
                        // Torn long edges: the paper's edge wanders by a few pixels
                        float tear = (Mathf.PerlinNoise(x * 0.08f + ox, 3.1f) - 0.5f) * 5f;
                        float fromEdge = Mathf.Min(y - bottom - tear, top - y + tear);
                        if (fromEdge < 0f) { px[y * W + x] = new Color(0, 0, 0, 0); continue; }
                        // Paper, fibres along its length, stains and the darkened edges
                        float fibre = Mathf.PerlinNoise(x * 0.012f + ox, y * 0.45f + oy);
                        float grain = Mathf.PerlinNoise(x * 0.35f + oy, y * 0.35f + ox);
                        float blot = Mathf.SmoothStep(0.55f, 0.85f, Mathf.PerlinNoise(x * 0.006f + 11f, y * 0.03f + 7f));
                        c = paper * (0.94f + 0.08f * fibre + 0.04f * (grain - 0.5f));
                        c = Color.Lerp(c, stain, blot * 0.18f);
                        float edge = 1f - Mathf.Clamp01(fromEdge / 14f);
                        float ends = 1f - Mathf.Clamp01((Mathf.Min(x - RodWidth, W - RodWidth - 1 - x)) / 40f);
                        c = Color.Lerp(c, burnt, Mathf.Max(edge * edge, ends * ends * 0.7f) * 0.55f);
                        // Two thin ink rules inside the long edges, between the rods
                        float rule = Mathf.Min(Mathf.Abs(fromEdge - 9f), 99f);
                        if (rule < 1.0f && x > RodWidth + PaperInset && x < W - RodWidth - PaperInset)
                            c = Color.Lerp(c, ink, 0.55f * (1f - rule));
                        // A faint ink brushstroke across the right half (a wash, under the text's contrast)
                        float sx = (x - W * 0.62f) / (W * 0.30f), sy = (y - H * 0.5f - sx * 30f) / (H * 0.16f);
                        float stroke = Mathf.Clamp01(1f - sx * sx) * Mathf.Exp(-sy * sy) * (0.6f + 0.4f * fibre);
                        c = Color.Lerp(c, ink, stroke * 0.07f);
                        a = Mathf.Clamp01(fromEdge / 1.5f);
                    }
                    c.a = a;
                    px[y * W + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(PngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PngPath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(PngPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(BorderX, BorderY, BorderX, BorderY);
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            Debug.Log($"[Pergamino] {PngPath} ({W}×{H}, bordes {BorderX}/{BorderY}).");
        }
    }
}
