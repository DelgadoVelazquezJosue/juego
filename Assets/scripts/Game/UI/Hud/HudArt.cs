using UnityEngine;

/// <summary>
/// The HUD's drawings, made at runtime from distance fields (2026-11-30): the health bar (a lacquered plaque with the
/// clan's emblem at its left and the channel the green health fills, 2026-12-01, in place of the dragon) and the icon of each weapon
/// and of the fist, lying flat in its own materials (the katana's is painted, in Resources). Each is drawn once and kept.
/// </summary>
public static class HudArt
{
    public const int BarWidth = 640, BarHeight = 96;

    /// <summary>The channel the health fills, in the bar's pixels (from its lower left).</summary>
    public static readonly Rect BarChannel = new Rect(146f, 35f, 464f, 26f);

    /// <summary>Where the kanji 命 (life, Axel 2026-12-01) stands, between the emblem and the channel, in the bar's pixels.</summary>
    public static readonly Rect LifeKanji = new Rect(100f, 22f, 44f, 52f);

    private static Sprite _barFrame, _barFill, _katana, _bokken, _kanabo, _yari, _fist;

    /// <summary>
    /// Where the clan's emblem sits on the bar, in its pixels (2026-12-01, Axel: "elimina el escudo de lado y en su lugar
    /// pon el escudo del pueblo de Dorian"): the dojo's emblem, two crossed katanas in a ring.
    /// </summary>
    public static readonly Vector2 EmblemCenter = new Vector2(50f, BarHeight * 0.5f);
    public const float EmblemRadius = 44f;

    /// <summary>The clan's emblem (white, the Image tints it gold), a copy of the dojo's in Resources.</summary>
    public static Sprite Emblem => _emblem != null ? _emblem : (_emblem = LoadIcon("UI/Emblema"));
    private static Sprite _emblem;

    /// <summary>The bar's lacquered plaque with its gold trim and a dark disc at its left for the emblem, the channel dark.</summary>
    public static Sprite BarFrame => _barFrame != null ? _barFrame : (_barFrame = DrawBarFrame());

    /// <summary>The health in the channel: white, shaded round (the Image tints it green).</summary>
    public static Sprite BarFill => _barFill != null ? _barFill : (_barFill = DrawBarFill());

    /// <summary>The icon of <paramref name="weapon"/> (its own Icon if it has one), or the fist with none.</summary>
    public static Sprite IconFor(WeaponData weapon)
    {
        if (weapon == null) return _fist != null ? _fist : (_fist = LoadFlat("UI/PunoIcono", 0f, false) ?? FistIcon());
        if (weapon.Icon != null) return weapon.Icon;
        switch (weapon.Kind)
        {
            case WeaponKind.Kanabo: return _kanabo != null ? _kanabo : (_kanabo = LoadFlat("UI/KanaboIcono", 45f, true) ?? KanaboIcon());
            case WeaponKind.Yari: return _yari != null ? _yari : (_yari = YariIcon());
            default:
                bool wooden = weapon.name.ToLowerInvariant().Contains("bokken") || weapon.WeaponName.ToLowerInvariant().Contains("bokken");
                return wooden ? (_bokken != null ? _bokken : (_bokken = BokkenIcon()))
                              : (_katana != null ? _katana : (_katana = LoadFlat("UI/KatanaIcono", 23f, false) ?? KatanaIcon()));
        }
    }

    // ─── The health bar (2026-12-01, Axel: "pon la barra verde tradicional pero dale un aspecto oriental") ───────
    // A plaque of black-red lacquer with a gold trim, the clan's emblem at its left (HealthBarView), and the channel the
    // green health fills.

    private static readonly Color Plaque = new Color(0.17f, 0.05f, 0.04f), Gold = new Color(0.82f, 0.64f, 0.28f),
        Channel = new Color(0.04f, 0.04f, 0.04f);

    private static Sprite DrawBarFrame()
    {
        // the plaque from behind the emblem to the end cap (x 70 to 622)
        Vector2 mid = new Vector2(346f, BarHeight * 0.5f);
        var parts = new System.Collections.Generic.List<Part>
        {
            new Part(p => RoundedBox(p, mid, new Vector2(276f, 22f), 7f), Plaque),
            new Part(p => Mathf.Abs(RoundedBox(p, mid, new Vector2(272f, 18f), 5f)) - 1.4f, Gold),
            new Part(p => RoundedBox(p, new Vector2(627f, BarHeight * 0.5f), new Vector2(5f, 26f), 2.5f), Gold),            // the end cap
            new Part(p => RoundedBox(p, BarChannel.center, BarChannel.size * 0.5f, 5f), Channel),
            new Part(p => Vector2.Distance(p, EmblemCenter) - EmblemRadius - 2f, Plaque),                                       // behind the emblem
        };
        return DrawParts(BarWidth, BarHeight, parts.ToArray());
    }

    private static Sprite DrawBarFill()
    {
        int w = Mathf.RoundToInt(BarChannel.width), h = Mathf.RoundToInt(BarChannel.height);
        var pixels = new Color32[w * h];
        Vector2 c = new Vector2(w * 0.5f, h * 0.5f), half = new Vector2(w * 0.5f - 1f, h * 0.5f - 1f);
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            // round: darker at the bottom, a bright band a third from the top
            float shade = Mathf.Lerp(0.62f, 1f, v) + 0.25f * Mathf.Exp(-Mathf.Pow((v - 0.72f) / 0.1f, 2f));
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(0.5f - RoundedBox(new Vector2(x + 0.5f, y + 0.5f), c, half, 4f));
                pixels[y * w + x] = new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade), Mathf.Min(1f, shade), a);
            }
        }
        return ToSprite(w, h, pixels);
    }

    // ─── The icons (256 × 80, the weapon lying flat: the grip at the left, the point at the right) ─────────
    // (2026-12-01, Axel: "los iconos ponlos de manera horizontal y que se vean más serios y realistas") each part in its
    // own material (the wrap, iron, brass, steel, wood), lit from above, with a dark outline round the whole weapon

    public const int IconWidth = 256, IconHeight = 80;

    /// <summary>One shape of a drawing in its colour. With a relief (px) it is shaded as a rounded body that deep.</summary>
    private readonly struct Part
    {
        public readonly System.Func<Vector2, float> Shape;
        public readonly Color Color;
        public readonly float Relief;
        public Part(System.Func<Vector2, float> shape, Color color, float relief = 0f) { Shape = shape; Color = color; Relief = relief; }
    }

    private static readonly Color Steel = new Color(0.74f, 0.77f, 0.80f), Edge = new Color(0.96f, 0.97f, 0.98f),
        Iron = new Color(0.20f, 0.19f, 0.18f), Brass = new Color(0.70f, 0.54f, 0.24f), Wrap = new Color(0.12f, 0.12f, 0.15f),
        Silk = new Color(0.70f, 0.65f, 0.54f), Oak = new Color(0.60f, 0.42f, 0.24f), Grain = new Color(0.42f, 0.28f, 0.15f),
        DarkWood = new Color(0.26f, 0.18f, 0.12f), Lacquer = new Color(0.32f, 0.12f, 0.09f), Stud = new Color(0.58f, 0.58f, 0.60f),
        Bare = new Color(0.86f, 0.84f, 0.80f);

    /// <summary>A painted icon in Resources (the katana's, Axel 2026-12-01), or null without it.</summary>
    private static Sprite LoadIcon(string path)
    {
        var tex = Resources.Load<Texture2D>(path);
        return tex != null ? Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }

    /// <summary>
    /// A painted weapon in Resources laid flat (2026-12-01): the picture shows it at <paramref name="angle"/>° (the grip
    /// at the lower left), so it is turned back by that much, its white background keyed out when
    /// <paramref name="keyWhite"/> (the kanabo's is a JPG), and cropped round the weapon. Null without the picture.
    /// </summary>
    private static Sprite LoadFlat(string path, float angle, bool keyWhite, int outWidth = 512)
    {
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        int w = tex.width, h = tex.height;
        // a readable copy (the imported texture is not)
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Color[] src = copy.GetPixels();
        Object.Destroy(copy);
        if (keyWhite)
            for (int i = 0; i < src.Length; i++)
            {
                Color c = src[i];
                float a = Mathf.Clamp01((0.973f - Mathf.Min(c.r, Mathf.Min(c.g, c.b))) / 0.14f);
                if (a > 0f) c = new Color((c.r - (1f - a)) / a, (c.g - (1f - a)) / a, (c.b - (1f - a)) / a); // without the white under it
                c.a = a;
                src[i] = c;
            }
        // the weapon's box once turned flat
        float cos = Mathf.Cos(angle * Mathf.Deg2Rad), sin = Mathf.Sin(angle * Mathf.Deg2Rad);
        Vector2 centre = new Vector2(w * 0.5f, h * 0.5f);
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int y = 0; y < h; y += 2)
            for (int x = 0; x < w; x += 2)
            {
                if (src[y * w + x].a < 0.1f) continue;
                float dx = x - centre.x, dy = y - centre.y;
                float qx = dx * cos + dy * sin, qy = -dx * sin + dy * cos;
                minX = Mathf.Min(minX, qx); maxX = Mathf.Max(maxX, qx); minY = Mathf.Min(minY, qy); maxY = Mathf.Max(maxY, qy);
            }
        if (minX > maxX) return null;
        const float pad = 6f;
        minX -= pad; minY -= pad; maxX += pad; maxY += pad;
        float scale = (maxX - minX) / outWidth;
        int outHeight = Mathf.Max(1, Mathf.RoundToInt((maxY - minY) / scale));
        var pixels = new Color32[outWidth * outHeight];
        for (int y = 0; y < outHeight; y++)
            for (int x = 0; x < outWidth; x++)
            {
                float qx = minX + (x + 0.5f) * scale, qy = minY + (y + 0.5f) * scale;
                float sx = qx * cos - qy * sin + centre.x, sy = qx * sin + qy * cos + centre.y;
                pixels[y * outWidth + x] = Bilinear(src, w, h, sx - 0.5f, sy - 0.5f);
            }
        return ToSprite(outWidth, outHeight, pixels);
    }

    private static Color Bilinear(Color[] src, int w, int h, float x, float y)
    {
        if (x < 0f || y < 0f || x > w - 1 || y > h - 1) return Color.clear;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
        float fx = x - x0, fy = y - y0;
        return Color.Lerp(Color.Lerp(src[y0 * w + x0], src[y0 * w + x1], fx), Color.Lerp(src[y1 * w + x0], src[y1 * w + x1], fx), fy);
    }

    private static Sprite KatanaIcon()
    {
        System.Func<Vector2, float> blade = p => Bezier(p, new Vector2(90f, 40f), new Vector2(170f, 36f), new Vector2(246f, 50f), 5.5f, 0.6f);
        var parts = new System.Collections.Generic.List<Part>
        {
            new Part(p => Tapered(p, new Vector2(13f, 40f), new Vector2(75f, 40f), 7f, 7.5f), Wrap),                  // tsuka
            new Part(p => RoundedBox(p, new Vector2(12f, 40f), new Vector2(3.5f, 7.5f), 2f), Iron),                   // kashira
            new Part(p => Ellipse(p, new Vector2(80f, 40f), 4f, 16f), Iron),                                          // tsuba
            new Part(p => RoundedBox(p, new Vector2(88f, 40f), new Vector2(4f, 6f), 1f), Brass),                      // habaki
            new Part(blade, Steel),
            new Part(p => Mathf.Max(blade(p), Bezier(p, new Vector2(92f, 36.5f), new Vector2(170f, 32.5f), new Vector2(244f, 48f), 1.6f, 0.4f)), Edge), // the edge
        };
        for (int k = 0; k < 5; k++)                                                                                     // the wrap's diamonds
        {
            Vector2 c = new Vector2(22f + k * 12f, 40f);
            parts.Add(new Part(p => RoundedBox(Rotate(p, c, 45f), c, new Vector2(3f, 3f), 0.6f), Silk));
        }
        return DrawIcon(parts.ToArray());
    }

    private static Sprite BokkenIcon()
    {
        System.Func<Vector2, float> wood = p => Mathf.Min(Tapered(p, new Vector2(12f, 40f), new Vector2(82f, 40f), 7.5f, 7.5f),
                                                          Bezier(p, new Vector2(82f, 40f), new Vector2(166f, 37f), new Vector2(244f, 48f), 6.5f, 3f));
        return DrawIcon(
            new Part(wood, Oak),
            new Part(p => Mathf.Max(wood(p), Tapered(p, new Vector2(82f, 30f), new Vector2(82f, 50f), 1f, 1f)), Grain),          // where the grip ends
            new Part(p => Mathf.Max(wood(p) + 1.5f, Bezier(p, new Vector2(90f, 41.5f), new Vector2(166f, 38.5f), new Vector2(236f, 48.5f), 0.7f)), Grain)); // the grain
    }

    private static Sprite KanaboIcon()
    {
        var parts = new System.Collections.Generic.List<Part>
        {
            new Part(p => Tapered(p, new Vector2(12f, 40f), new Vector2(72f, 40f), 6f, 6.5f), Wrap),                   // the handle
            new Part(p => RoundedBox(p, new Vector2(11f, 40f), new Vector2(3.5f, 8f), 2f), Iron),                      // its ring
            new Part(p => Tapered(p, new Vector2(68f, 40f), new Vector2(236f, 40f), 11f, 18f), DarkWood),              // the club
        };
        for (int k = 0; k < 8; k++)                                                                                     // its iron studs
        {
            float x = Mathf.Lerp(86f, 226f, k / 7f), r = Mathf.Lerp(11f, 18f, (x - 68f) / 168f);
            float[] rows = k % 2 == 0 ? new[] { -0.6f, 0.6f } : new[] { 0f };
            foreach (float row in rows)
            {
                Vector2 c = new Vector2(x, 40f + row * r);
                parts.Add(new Part(p => Vector2.Distance(p, c) - 2.8f, Stud));
            }
        }
        return DrawIcon(parts.ToArray());
    }

    private static Sprite YariIcon()
    {
        System.Func<Vector2, float> head = p => Mathf.Min(Tapered(p, new Vector2(192f, 40f), new Vector2(214f, 40f), 4f, 7f),
                                                          Tapered(p, new Vector2(214f, 40f), new Vector2(252f, 40f), 7f, 0.4f));
        return DrawIcon(
            new Part(p => Tapered(p, new Vector2(8f, 40f), new Vector2(186f, 40f), 3.4f, 3.4f), Lacquer),              // the shaft
            new Part(p => RoundedBox(p, new Vector2(8f, 40f), new Vector2(5f, 4.2f), 1.5f), Iron),                     // the butt cap
            new Part(p => RoundedBox(p, new Vector2(187f, 40f), new Vector2(6f, 5f), 1.5f), Brass),                    // the collar
            new Part(head, Steel),
            new Part(p => Mathf.Max(head(p), Tapered(p, new Vector2(196f, 40f), new Vector2(248f, 40f), 1.1f, 0.3f)), Edge)); // the ridge
    }

    private static readonly Color Skin = new Color(0.78f, 0.58f, 0.45f), Knuckle = new Color(0.82f, 0.56f, 0.45f),
        Crease = new Color(0.45f, 0.30f, 0.23f), Nail = new Color(0.90f, 0.74f, 0.66f);

    /// <summary>
    /// The fist alone (2026-12-01, Axel: "los iconos de los puños deben ser realistas", "solo un puño") seen from above,
    /// lying flat as the weapons: the back of the hand, the four folded fingers stacked at the right (the index at the
    /// bottom) and the thumb across under them. Every part is shaded as a rounded
    /// body lit from the upper left, with contact shadows where one lies on another. A painted Resources/UI/PunoIcono
    /// takes its place when there is one.
    /// </summary>
    private static Sprite FistIcon()
    {
        var parts = new System.Collections.Generic.List<Part>
        {
            new Part(p => Tapered(p, new Vector2(122f, 42f), new Vector2(180f, 46f), 15.5f, 21f), Skin, 16f),           // the back of the hand
        };
        float[] fy = { 25f, 40f, 54f, 66f }, fr = { 8.5f, 8.5f, 7.6f, 6.6f }, fx = { 214f, 216f, 212f, 205f };
        for (int k = 3; k >= 0; k--)                                                                                    // the fingers, pinky first
        {
            Vector2 a = new Vector2(176f, fy[k]), b = new Vector2(fx[k], fy[k] - 1f);
            float r = fr[k], fyk = fy[k];
            parts.Add(new Part(p => Vector2.Distance(p, a) - r - 1.5f, Knuckle, r + 1.5f));                             // its knuckle
            parts.Add(new Part(p => Tapered(p, a, b, r, r - 0.4f), Skin, r));
            float jx = Mathf.Lerp(a.x, b.x, 0.62f);                                                                     // its middle joint
            parts.Add(new Part(p => Mathf.Max(Tapered(p, a, b, r, r - 0.4f) + 1.2f, Mathf.Abs(p.x - jx - (p.y - fyk) * 0.15f) - 0.7f), Crease));
        }
        System.Func<Vector2, float> thumb = p => Tapered(p, new Vector2(150f, 18f), new Vector2(202f, 20f), 8f, 6.6f);
        parts.Add(new Part(thumb, Skin, 7.5f));                                                                         // the thumb
        parts.Add(new Part(p => Mathf.Max(thumb(p), RoundedBox(p, new Vector2(199f, 21.5f), new Vector2(4.5f, 3.6f), 2f)), Nail, 3f));
        // (Axel: "solo un puño") the hand alone, 1.12 times as big, in the middle of the icon
        const float grow = 1.12f;
        Vector2 from = new Vector2(IconWidth * 0.5f, IconHeight * 0.5f), to = new Vector2(166f, 43f);
        for (int i = 0; i < parts.Count; i++)
        {
            Part part = parts[i];
            parts[i] = new Part(q => part.Shape((q - from) / grow + to) * grow, part.Color, part.Relief * grow);
        }
        return DrawIcon(parts.ToArray());
    }

    /// <summary>
    /// Paints the parts, each over the ones before, lit from above (darker underneath), with a 2.5 px dark outline round
    /// their union: the soft edge of a part blends into the dark behind it.
    /// </summary>
    private static Sprite DrawIcon(params Part[] parts) => DrawParts(IconWidth, IconHeight, parts);

    private static Sprite DrawParts(int width, int height, Part[] parts)
    {
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float light = Mathf.Lerp(0.72f, 1.12f, y / (float)(height - 1));
            for (int x = 0; x < width; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                Color rgb = Color.black;
                float fill = 0f, union = float.MaxValue;
                foreach (Part part in parts)
                {
                    float d = part.Shape(p);
                    union = Mathf.Min(union, d);
                    // a raised part shades what lies under it just outside its edge
                    if (part.Relief > 0f && fill > 0f && d > 0f && d < ContactShadow) rgb *= 1f - 0.4f * (1f - d / ContactShadow);
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) continue;
                    Color c = part.Relief > 0f ? Shade(part, p, d) : part.Color * light;
                    rgb = Color.Lerp(rgb, c, a);
                    fill = Mathf.Max(fill, a);
                }
                rgb.a = Mathf.Max(fill, Mathf.Clamp01(0.5f - (union - 2.5f)) * 0.85f);
                pixels[y * width + x] = rgb;
            }
        }
        return ToSprite(width, height, pixels);
    }

    // ─── Distance fields ──────────────────────────────────────────────────────────

    private const float ContactShadow = 3f;
    private static readonly Vector3 LightDir = new Vector3(-0.35f, 0.55f, 0.76f).normalized;
    private static readonly Vector3 HalfDir = (LightDir + Vector3.forward).normalized;

    /// <summary>
    /// A raised part's colour at <paramref name="p"/>: its normal leans out along the shape's gradient at the edge and
    /// stands up inside (a round profile <see cref="Part.Relief"/> px deep), lit from the upper left, with a soft sheen.
    /// </summary>
    private static Color Shade(Part part, Vector2 p, float d)
    {
        const float e = 0.5f;
        Vector2 g = new Vector2(part.Shape(p + new Vector2(e, 0f)) - part.Shape(p - new Vector2(e, 0f)),
                                part.Shape(p + new Vector2(0f, e)) - part.Shape(p - new Vector2(0f, e)));
        g = g.sqrMagnitude > 1e-8f ? g.normalized : Vector2.zero;
        float t = Mathf.Clamp01(-d / part.Relief), side = 1f - t;
        Vector3 n = new Vector3(g.x * side, g.y * side, Mathf.Sqrt(Mathf.Max(0f, 1f - side * side))).normalized;
        float diffuse = Mathf.Clamp01(Vector3.Dot(n, LightDir));
        float sheen = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(n, HalfDir)), 24f) * 0.16f;
        Color c = part.Color * (0.34f + 0.8f * diffuse);
        return new Color(c.r + sheen, c.g + sheen, c.b + sheen);
    }

    private static Sprite ToSprite(int width, int height, Color32[] pixels)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Distance to a segment whose radius goes from <paramref name="ra"/> at a to <paramref name="rb"/> at b.</summary>
    private static float Tapered(Vector2 p, Vector2 a, Vector2 b, float ra, float rb)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t) - Mathf.Lerp(ra, rb, t);
    }

    /// <summary>Distance to a quadratic curve (sampled), its radius from <paramref name="r0"/> to <paramref name="r1"/>.</summary>
    private static float Bezier(Vector2 p, Vector2 a, Vector2 c, Vector2 b, float r0, float r1 = -1f)
    {
        if (r1 < 0f) r1 = r0;
        float d = float.MaxValue;
        Vector2 prev = a;
        const int n = 16;
        for (int i = 1; i <= n; i++)
        {
            float t = i / (float)n, u = 1f - t;
            Vector2 q = u * u * a + 2f * u * t * c + t * t * b;
            d = Mathf.Min(d, Tapered(p, prev, q, Mathf.Lerp(r0, r1, (i - 1) / (float)n), Mathf.Lerp(r0, r1, t)));
            prev = q;
        }
        return d;
    }

    private static float Ellipse(Vector2 p, Vector2 c, float rx, float ry)
    {
        Vector2 q = new Vector2((p.x - c.x) / rx, (p.y - c.y) / ry);
        return (q.magnitude - 1f) * Mathf.Min(rx, ry);
    }

    private static float RoundedBox(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * r;
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d = Mathf.Min(Tapered(p, a, b, 0f, 0f), Mathf.Min(Tapered(p, b, c, 0f, 0f), Tapered(p, c, a, 0f, 0f)));
        float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
        bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
        return inside ? -d : d;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    /// <summary><paramref name="p"/> turned by <paramref name="degrees"/> about <paramref name="pivot"/>.</summary>
    private static Vector2 Rotate(Vector2 p, Vector2 pivot, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        Vector2 v = p - pivot;
        return pivot + new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
