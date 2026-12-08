using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The feudal dojo's room and its textures (decisions P48 and P51), shared by the pause's picture
    /// (PauseDojoRenderer, a night shot built in memory) and the playable Dojo scene (DojoLevelBuilder, saved assets):
    /// tatami in rows, dark wooden pillars, beams and ceiling, shoji walls, and the tokonoma at the back with the clan's
    /// emblem in gold leaf, a katana on its stand and two paper lanterns (andon) beside it. The room is laid out in
    /// its own frame: floor at y = 0, the back wall at z = BackZ, the shoji wall on the left at x = LeftX; it is open
    /// on the right (x = RightX) and the front (z = FrontZ), which each user closes as it needs. Each piece is a
    /// primitive (with its collider) placed by local position, so the same call gives the same room under any parent.
    /// The emblem is original: two crossed katanas inside a ring (no real clan's mon).
    /// </summary>
    internal static class DojoMeshes
    {
        public const float LeftX = -5f, RightX = 6f, FrontZ = -1f, BackZ = 8f, Ceiling = 3.4f, Kamoi = 2.2f;
        public const float AlcoveHalf = 1.4f, AlcoveDepth = 0.9f, AlcoveFloor = 0.18f, AlcoveTop = 2.25f;
        public static readonly Vector3 EmblemCentre = new Vector3(0f, 1.42f, BackZ + AlcoveDepth - 0.02f);
        public const float EmblemSize = 1.35f;

        /// <summary>The room's materials (each user makes its own: in memory for the pause, assets for the level).</summary>
        public sealed class Palette
        {
            public Material Tatami, Wood, DarkWood, Lacquer, Plaster, Shoji, Paper, Gold, Wrap, Tsuba;
        }

        /// <summary>
        /// Builds the room under a new child "Dojo" of <paramref name="parent"/> (null: a scene root) and returns it.
        /// The andon carry their warm lights; with <paramref name="night"/> also the spot on the emblem and the
        /// moonlight spilling from the shoji (the pause's night).
        /// </summary>
        public static Transform Room(Transform parent, Palette m, bool night)
        {
            Transform root = new GameObject("Dojo").transform;
            if (parent != null) root.SetParent(parent, false);

            // Tatami: 1.8 × 0.9 mats in rows across the room, each row shifted by half a mat
            int row = 0;
            for (float z = FrontZ; z < BackZ - 0.01f; z += 0.9f, row++)
                for (float x = LeftX - (row % 2 == 0 ? 0f : 0.9f); x < RightX; x += 1.8f)
                {
                    float x0 = Mathf.Max(x, LeftX), x1 = Mathf.Min(x + 1.8f, RightX);
                    if (x1 - x0 < 0.2f) continue;
                    Box(root, "Tatami", new Vector3((x0 + x1) * 0.5f, 0.03f, z + 0.45f), new Vector3(x1 - x0 - 0.012f, 0.06f, 0.888f), m.Tatami);
                }

            // Back wall: plaster bays on each side of the tokonoma (a dark ground for the lanterns), shoji bays beyond
            // the right one; plaster above the kamoi
            Box(root, "Muro_Izq", new Vector3((LeftX - AlcoveHalf) * 0.5f, Kamoi * 0.5f, BackZ + 0.05f), new Vector3(-AlcoveHalf - LeftX, Kamoi, 0.1f), m.Plaster);
            Box(root, "Muro_Der", new Vector3((AlcoveHalf + 3.2f) * 0.5f, Kamoi * 0.5f, BackZ + 0.05f), new Vector3(3.2f - AlcoveHalf, Kamoi, 0.1f), m.Plaster);
            for (float x = 3.2f; x < RightX - 0.01f; x += 0.9f)
                Panel(root, "Shoji_Fondo", new Vector3(x + 0.45f, Kamoi * 0.5f + 0.03f, BackZ + 0.02f), new Vector2(0.88f, Kamoi - 0.06f), Quaternion.identity, m.Shoji);
            Box(root, "Muro_Alto", new Vector3((LeftX + RightX) * 0.5f, (Kamoi + Ceiling) * 0.5f, BackZ + 0.05f), new Vector3(RightX - LeftX, Ceiling - Kamoi, 0.1f), m.Plaster);

            // Left wall: shoji bays between pillars, plaster above
            for (float z = FrontZ; z < BackZ - 0.01f; z += 0.9f)
                Panel(root, "Shoji_Izq", new Vector3(LeftX + 0.02f, Kamoi * 0.5f + 0.03f, z + 0.45f), new Vector2(0.88f, Kamoi - 0.06f), Quaternion.Euler(0f, -90f, 0f), m.Shoji);
            Box(root, "Muro_Izq_Alto", new Vector3(LeftX - 0.05f, (Kamoi + Ceiling) * 0.5f, (FrontZ + BackZ) * 0.5f), new Vector3(0.1f, Ceiling - Kamoi, BackZ - FrontZ), m.Plaster);

            // Pillars every ken (1.8 m) and the kamoi beam that ties them at door height
            foreach (float x in new[] { LeftX, -3.2f, AlcoveHalf, 3.2f, 5.0f })
                Box(root, "Pilar", new Vector3(x, Ceiling * 0.5f, BackZ - 0.04f), new Vector3(0.15f, Ceiling, 0.15f), m.Wood);
            for (float z = FrontZ + 1.8f; z < BackZ - 0.1f; z += 1.8f)
                Box(root, "Pilar", new Vector3(LeftX + 0.04f, Ceiling * 0.5f, z), new Vector3(0.15f, Ceiling, 0.15f), m.Wood);
            Box(root, "Kamoi_Fondo", new Vector3((LeftX + RightX) * 0.5f, Kamoi + 0.06f, BackZ - 0.06f), new Vector3(RightX - LeftX, 0.12f, 0.1f), m.Wood);
            Box(root, "Kamoi_Izq", new Vector3(LeftX + 0.06f, Kamoi + 0.06f, (FrontZ + BackZ) * 0.5f), new Vector3(0.1f, 0.12f, BackZ - FrontZ), m.Wood);

            // Ceiling: dark boards and beams running toward the alcove
            Box(root, "Techo", new Vector3((LeftX + RightX) * 0.5f, Ceiling + 0.05f, (FrontZ + BackZ) * 0.5f + 0.5f), new Vector3(RightX - LeftX, 0.1f, BackZ - FrontZ + 1f), m.DarkWood);
            for (float x = LeftX + 0.9f; x < RightX; x += 1.2f)
                Box(root, "Viga", new Vector3(x, Ceiling - 0.08f, (FrontZ + BackZ) * 0.5f), new Vector3(0.12f, 0.16f, BackZ - FrontZ), m.Wood);
            Box(root, "Viga_Fondo", new Vector3((LeftX + RightX) * 0.5f, Ceiling - 0.12f, BackZ - 0.1f), new Vector3(RightX - LeftX, 0.2f, 0.18f), m.Wood);

            // Tokonoma: the raised floor with its lacquered edge, the toko-bashira, the lintel and the alcove's walls
            float back = BackZ + AlcoveDepth;
            Box(root, "Toko_Suelo", new Vector3(0f, AlcoveFloor * 0.5f, BackZ + AlcoveDepth * 0.5f), new Vector3(AlcoveHalf * 2f, AlcoveFloor, AlcoveDepth), m.DarkWood);
            Box(root, "Toko_Gamachi", new Vector3(0f, AlcoveFloor * 0.5f, BackZ + 0.03f), new Vector3(AlcoveHalf * 2f, AlcoveFloor + 0.01f, 0.07f), m.Lacquer);
            Box(root, "Toko_Fondo", new Vector3(0f, AlcoveTop * 0.5f, back + 0.05f), new Vector3(AlcoveHalf * 2f, AlcoveTop, 0.1f), m.Plaster);
            Box(root, "Toko_Lado", new Vector3(-AlcoveHalf - 0.05f, AlcoveTop * 0.5f, BackZ + AlcoveDepth * 0.5f), new Vector3(0.1f, AlcoveTop, AlcoveDepth), m.Plaster);
            Box(root, "Toko_Lado", new Vector3(AlcoveHalf + 0.05f, AlcoveTop * 0.5f, BackZ + AlcoveDepth * 0.5f), new Vector3(0.1f, AlcoveTop, AlcoveDepth), m.Plaster);
            Box(root, "Toko_Techo", new Vector3(0f, AlcoveTop + 0.04f, BackZ + AlcoveDepth * 0.5f), new Vector3(AlcoveHalf * 2f, 0.08f, AlcoveDepth), m.DarkWood);
            Box(root, "Otoshigake", new Vector3(0f, AlcoveTop + 0.07f, BackZ - 0.02f), new Vector3(AlcoveHalf * 2f + 0.1f, 0.14f, 0.1f), m.Wood);
            Box(root, "Toko_Bashira", new Vector3(-AlcoveHalf, Kamoi * 0.5f + 0.1f, BackZ - 0.04f), new Vector3(0.17f, Kamoi + 0.2f, 0.17f), m.DarkWood);

            // The emblem in gold leaf and, below it, a katana on its stand
            GameObject emblem = GameObject.CreatePrimitive(PrimitiveType.Quad);
            emblem.name = "Emblema";
            emblem.transform.SetParent(root, false);
            emblem.transform.localPosition = EmblemCentre;
            emblem.transform.localRotation = Quaternion.identity;
            emblem.transform.localScale = new Vector3(EmblemSize, EmblemSize, 1f);
            emblem.GetComponent<Renderer>().sharedMaterial = m.Gold;
            float rest = AlcoveFloor + 0.24f, swordZ = BackZ + AlcoveDepth * 0.55f;
            foreach (float x in new[] { -0.42f, 0.42f })
                Box(root, "Katanakake", new Vector3(x, AlcoveFloor + 0.13f, swordZ), new Vector3(0.05f, 0.26f, 0.22f), m.Lacquer);
            Box(root, "Saya", new Vector3(0.12f, rest, swordZ), new Vector3(0.78f, 0.035f, 0.03f), m.Lacquer);
            Box(root, "Tsuka", new Vector3(-0.47f, rest, swordZ), new Vector3(0.26f, 0.034f, 0.032f), m.Wrap);
            Box(root, "Tsuba", new Vector3(-0.33f, rest, swordZ), new Vector3(0.012f, 0.075f, 0.075f), m.Tsuba);

            // Two andon beside the alcove: paper boxes on legs with a warm light just above the paper
            foreach (float x in new[] { -AlcoveHalf - 0.55f, AlcoveHalf + 0.55f })
            {
                Box(root, "Andon_Papel", new Vector3(x, 0.55f, BackZ - 0.55f), new Vector3(0.3f, 0.6f, 0.3f), m.Paper);
                Box(root, "Andon_Tapa", new Vector3(x, 0.87f, BackZ - 0.55f), new Vector3(0.34f, 0.04f, 0.34f), m.Lacquer);
                foreach (Vector2 leg in new[] { new Vector2(-0.14f, -0.14f), new Vector2(0.14f, -0.14f), new Vector2(-0.14f, 0.14f), new Vector2(0.14f, 0.14f) })
                    Box(root, "Andon_Pata", new Vector3(x + leg.x, 0.19f, BackZ - 0.55f + leg.y), new Vector3(0.035f, 0.38f, 0.035f), m.Lacquer);
                Point(root, "Luz_Andon", new Vector3(x, 0.95f, BackZ - 0.75f), new Color(1f, 0.66f, 0.36f), 2.2f, 4.5f);
            }
            if (!night) return root;

            // The spot on the emblem, from inside the alcove under the lintel, and the moonlight spilling from the shoji
            var spotGo = new GameObject("Foco_Emblema");
            spotGo.transform.SetParent(root, false);
            spotGo.transform.localPosition = new Vector3(0f, AlcoveTop - 0.08f, BackZ + 0.1f);
            spotGo.transform.localRotation = Quaternion.LookRotation(EmblemCentre + Vector3.down * 0.25f - spotGo.transform.localPosition);
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.84f, 0.60f);
            spot.intensity = 3.2f;
            spot.range = 4f;
            spot.spotAngle = 95f;
            spot.innerSpotAngle = 40f;
            spot.shadows = LightShadows.Soft;
            Point(root, "Luna_Izq", new Vector3(LeftX + 0.8f, 1.2f, 3.5f), new Color(0.50f, 0.62f, 0.85f), 0.9f, 6f);
            Point(root, "Luna_Fondo", new Vector3(4.2f, 1.2f, BackZ - 0.8f), new Color(0.50f, 0.62f, 0.85f), 0.7f, 4f);
            return root;
        }

        // ─── Pieces ──────────────────────────────────────────────────────────────────

        public static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        public static GameObject Panel(Transform parent, string name, Vector3 centre, Vector2 size, Quaternion rotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = rotation;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        public static Light Point(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>The gold leaf's settings: the emblem's mask in the alpha channel cuts it out.</summary>
        public static void CutOut(Material gold)
        {
            gold.SetFloat("_AlphaClip", 1f);
            gold.SetFloat("_Cutoff", 0.5f);
            gold.EnableKeyword("_ALPHATEST_ON");
            gold.renderQueue = (int)RenderQueue.AlphaTest;
        }

        public static void Emit(Material m, Texture2D map, Color color)
        {
            m.EnableKeyword("_EMISSION");
            // (2026-11-29) not None: URP's material validation keeps _EMISSION only with an emissive GI flag
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", color);
        }

        // ─── Textures (procedural; each call makes a new one) ────────────────────────

        private static Texture2D NewTexture(string name, int w, int h, bool alpha = false)
        {
            return new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
        }

        /// <summary>A tatami's face: rush weave along the mat in muted straw-olive, with dark heri bands on its long edges.</summary>
        public static Texture2D TatamiTexture()
        {
            const int w = 512, h = 256, heri = 18;
            Texture2D t = NewTexture("Tatami", w, h);
            var straw = new Color(0.40f, 0.38f, 0.22f);
            var cloth = new Color(0.035f, 0.04f, 0.05f);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float strand = 0.86f + 0.14f * Mathf.Abs(Mathf.Sin(y * 1.9f)) + 0.05f * (Mathf.PerlinNoise(0.3f, y * 0.37f) - 0.5f);
                for (int x = 0; x < w; x++)
                {
                    Color c;
                    if (y < heri || y >= h - heri) c = cloth * (0.9f + 0.2f * Mathf.PerlinNoise(x * 0.08f, y * 0.4f));
                    else
                    {
                        float stitch = (x % 64 < 2) ? 0.8f : 1f; // the cross threads that hold the rush
                        c = straw * strand * stitch * (0.92f + 0.16f * Mathf.PerlinNoise(x * 0.02f, y * 0.05f));
                    }
                    px[y * w + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Wood grain: dark streaks along the board with slow waves.</summary>
        public static Texture2D WoodTexture()
        {
            const int w = 256, h = 512;
            Texture2D t = NewTexture("Madera", w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float wave = x * 0.11f + 2.2f * Mathf.PerlinNoise(y * 0.012f, x * 0.01f);
                    float grain = 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(wave * 1.7f)) * (0.6f + 0.4f * Mathf.PerlinNoise(x * 0.05f, y * 0.01f));
                    px[y * w + x] = new Color(grain, grain, grain);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Earthen plaster: a soft mottle.</summary>
        public static Texture2D PlasterTexture()
        {
            const int s = 256;
            Texture2D t = NewTexture("Yeso", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float v = 0.85f + 0.1f * Mathf.PerlinNoise(x * 0.03f, y * 0.03f) + 0.05f * Mathf.PerlinNoise(x * 0.2f, y * 0.2f);
                    px[y * s + x] = new Color(v, v, v);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>A shoji panel: washi paper in a wooden frame with a kumiko lattice (3 columns, 6 rows).</summary>
        public static Texture2D ShojiTexture()
        {
            const int w = 256, h = 512, frame = 12, bar = 4;
            Texture2D t = NewTexture("Shoji", w, h);
            var paperC = new Color(0.82f, 0.80f, 0.72f);
            var woodC = new Color(0.10f, 0.07f, 0.05f);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool edge = x < frame || x >= w - frame || y < frame * 2 || y >= h - frame;
                    int ix = x - frame, iy = y - frame * 2, iw = w - frame * 2, ih = h - frame * 3;
                    bool col = ix >= 0 && ix < iw && (ix % (iw / 3)) < bar && ix > bar;
                    bool rowLine = iy >= 0 && iy < ih && (iy % (ih / 6)) < bar && iy > bar;
                    float fibre = 0.95f + 0.05f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                    px[y * w + x] = edge || col || rowLine ? woodC : paperC * fibre;
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>
        /// The clan's emblem, a mask in the alpha channel: a ring and two katanas crossed inside it, tips up, the one
        /// running up to the left laid over the other with a thin gap where they cross.
        /// </summary>
        public static Texture2D EmblemTexture()
        {
            const int s = 1024;
            Texture2D t = NewTexture("Emblema", s, s, alpha: true);
            var px = new Color[s * s];
            float texel = 1f / s;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var p = new Vector2((x + 0.5f) / s - 0.5f, (y + 0.5f) / s - 0.5f);
                    float ring = Mathf.Abs(p.magnitude - 0.455f) - 0.032f;
                    float inner = Mathf.Abs(p.magnitude - 0.395f) - 0.006f;
                    float under = Katana(p, new Vector2(-0.29f, -0.29f), new Vector2(0.30f, 0.30f), 1f);
                    float over = Katana(p, new Vector2(0.29f, -0.29f), new Vector2(-0.30f, 0.30f), -1f);
                    under = Mathf.Max(under, -(over - 0.016f)); // the gap around the blade on top
                    float d = Mathf.Min(Mathf.Min(ring, inner), Mathf.Min(under, over));
                    float a = Mathf.Clamp01(0.5f - d / texel);
                    // Gold leaf is never flat: a faint mottle in the colour
                    float leaf = 0.9f + 0.1f * Mathf.PerlinNoise(x * 0.02f, y * 0.02f);
                    px[y * s + x] = new Color(leaf, leaf, leaf, a);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>
        /// Signed distance (emblem units) to a katana from its pommel <paramref name="a"/> to its tip <paramref name="b"/>:
        /// a straight grip, an oval tsuba and a curved blade (the curve to the <paramref name="side"/>) tapering to the point.
        /// </summary>
        private static float Katana(Vector2 p, Vector2 a, Vector2 b, float side)
        {
            Vector2 axis = b - a;
            float length = axis.magnitude;
            Vector2 dir = axis / length, normal = new Vector2(-dir.y, dir.x) * side;
            Vector2 q = p - a;
            float along = Vector2.Dot(q, dir) / length, across = Vector2.Dot(q, normal);
            const float gripEnd = 0.24f, bladeStart = 0.265f;

            // The grip, a capsule-like box ending in a small cap
            float grip = Mathf.Max(Mathf.Abs(across) - 0.027f, Mathf.Max(-along * length, (along - gripEnd) * length));
            // The tsuba: an oval across the sword
            Vector2 tsuba = new Vector2((along - 0.252f) * length / 0.014f, across / 0.066f);
            float guard = (tsuba.magnitude - 1f) * 0.014f;
            // The blade: curved (sori) and narrowing, the last 12 % to a point
            float u = Mathf.Clamp01((along - bladeStart) / (1f - bladeStart));
            float curve = 0.03f * 4f * u * (1f - u);
            float width = 0.025f * (u < 0.88f ? 1f - 0.25f * u : (1f - 0.25f * 0.88f) * (1f - u) / 0.12f);
            float blade = Mathf.Max(Mathf.Abs(across - curve) - width, Mathf.Max((bladeStart - along) * length, (along - 1f) * length));
            return Mathf.Min(grip, Mathf.Min(guard, blade));
        }
    }
}
