using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The levels' trees, bushes and rocks with real foliage and scanned stone (decision P57, 2026-11-19; Axel: the
    /// environment looked like a 1997 game, and textures alone left cones and faceted lumps). Every level places the
    /// forest's prefabs (Cedro_0-2, Arce_0-2, Arbusto_0-1, Roca_0-3), so changing them changes all levels without
    /// rebuilding a scene.
    ///
    /// - Cedars (sugi) and maples: a bark trunk (Corteza, triplanar) and foliage cards, quads textured with real
    ///   branches cut out by their alpha (Poly Haven CC0: fir twigs for the cedars, jacaranda leaves for the maples and
    ///   bushes). Each card bends down towards its tip, and its normals point away from the crown so the crown lights
    ///   as one volume. Two levels of detail, same submeshes as before (0 bark, 1 foliage), and a third far one, an
    ///   impostor (TreeImpostors, 2026-12-01). The trunk collider stays.
    /// - Bushes: a mound of leaf cards (no collider, as before).
    /// - Rocks: Poly Haven scans (rock_07, rock_09, boulder_01, stone_01) reduced by Blender to ~1500 and ~250
    ///   triangles (fetch_polyhaven.py, decimate_rocks.py), stretched to the size of the rock each one replaces. The
    ///   collider stays the old convex lump: the rocks close the sides of the obstacles (P54) and must keep blocking
    ///   exactly as they did.
    ///
    /// The mesh assets keep their GUIDs (ForestLevelBuilder.SaveMesh) and the rock prefabs are edited in place, so
    /// scene instances keep their placement. ForestLevelBuilder builds its trees with these meshes and calls
    /// <see cref="Apply"/>; Tools → Warrior Woke → Vegetación Realista runs it on an existing project.
    /// </summary>
    internal static class RealisticVegetation
    {
        private const string Tag = "[Vegetación]";
        private const string Source = "Assets/ThirdParty/PolyHaven";
        private const string MeshFolder = "Assets/Art/Forest/Meshes";
        private const string MaterialFolder = "Assets/Art/Forest/Materials";
        private const string PrefabFolder = "Assets/Prefabs/Forest";
        private const float Cutoff = 0.45f;

        /// <summary>A cut-out branch in a 1024 px atlas (pixels, origin top-left) and the side its stem enters from.</summary>
        private readonly struct Sprig
        {
            public readonly Rect Px;
            public readonly char Base; // 'B'ottom, 'L'eft, 'R'ight
            public Sprig(float x0, float y0, float x1, float y1, char stem) { Px = Rect.MinMaxRect(x0, y0, x1, y1); Base = stem; }
            public float Aspect => Base == 'B' ? Px.width / Px.height : Px.height / Px.width; // width over length
        }

        private static readonly Sprig[] Fir =
        {
            new Sprig(195f, 45f, 440f, 322f, 'B'), new Sprig(665f, 40f, 962f, 378f, 'B'), new Sprig(312f, 412f, 660f, 797f, 'B'),
        };

        private static readonly Sprig[] Leaves =
        {
            new Sprig(160f, 25f, 1012f, 482f, 'L'), new Sprig(0f, 330f, 440f, 712f, 'L'), new Sprig(250f, 600f, 1024f, 1012f, 'R'),
        };

        /// <summary>Foliage material → (atlas, the level's palette colour).</summary>
        private static readonly (string Name, string Atlas, Color Palette)[] Foliage =
        {
            ("Cedro", "fir_tree_01", new Color(0.20f, 0.27f, 0.12f)),
            ("Arce", "jacaranda_tree", new Color(0.33f, 0.39f, 0.15f)),
            ("ArceDorado", "jacaranda_tree", new Color(0.62f, 0.50f, 0.17f)),
            ("Arbusto", "jacaranda_tree", new Color(0.26f, 0.31f, 0.12f)),
        };

        /// <summary>Roca_i → the scan that replaces it.</summary>
        private static readonly string[] Rocks = { "boulder_01", "rock_09", "stone_01", "rock_07" };
        private static readonly Color RockPalette = new Color(0.40f, 0.40f, 0.37f);

        [MenuItem("Tools/Warrior Woke/Vegetación Realista")]
        public static void ApplyMenu() => Apply();

        public static void ApplyBatch()
        {
            bool ok = false;
            try { ok = Apply() && Validate(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Foliage materials, tree and bush meshes, and the rocks. False if a Poly Haven file is missing.</summary>
        public static bool Apply()
        {
            if (!ApplyFoliageMaterials()) return false;
            for (int i = 0; i < 3; i++)
            {
                Save(Cedar(i, false));
                Save(Cedar(i, true));
                Save(Maple(i, false));
                Save(Maple(i, true));
            }
            for (int i = 0; i < 2; i++) Save(Bush(i));
            for (int i = 0; i < Rocks.Length; i++)
                if (!ApplyRock(i)) return false;
            AssetDatabase.SaveAssets();
            // CopySerialized leaves the old geometry on the GPU until the asset reloads
            foreach (string path in Saved) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            Saved.Clear();
            // (2026-12-01) the far impostor, pictured from the near model just saved
            if (!TreeImpostors.Apply()) return false;
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} Árboles, arbustos y rocas con follaje y piedra reales (Poly Haven, CC0).");
            return true;
        }

        /// <summary>The foliage materials cut out their atlas, and every rock prefab has its scan and the old collider.</summary>
        public static bool Validate()
        {
            bool ok = true;
            foreach (var f in Foliage)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{f.Name}.mat");
                bool good = m != null && m.GetTexture("_BaseMap") != null && m.IsKeywordEnabled("_ALPHATEST_ON") && m.GetFloat("_Cull") == 0f;
                if (!good) { Debug.LogError($"{Tag} {f.Name}: sin atlas recortado"); ok = false; }
            }
            for (int i = 0; i < Rocks.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Roca_{i}.prefab");
                var col = prefab != null ? prefab.GetComponent<MeshCollider>() : null;
                var lod = prefab != null ? prefab.GetComponent<LODGroup>() : null;
                bool good = col != null && col.convex && col.sharedMesh != null && col.sharedMesh.name == $"Roca_{i}" &&
                            lod != null && lod.lodCount == 2 && prefab.GetComponent<MeshRenderer>() == null;
                if (!good) { Debug.LogError($"{Tag} Roca_{i}: sin el escaneo o sin su colisionador original"); ok = false; }
            }
            return TreeImpostors.Validate() && ok;
        }

        private static readonly List<string> Saved = new List<string>();

        /// <summary>Saves the mesh over its asset (same GUID) and remembers it to reload.</summary>
        private static Mesh Save(Mesh mesh)
        {
            Mesh saved = ForestLevelBuilder.SaveMesh(mesh);
            Saved.Add(AssetDatabase.GetAssetPath(saved));
            return saved;
        }

        // ─── Foliage materials ───────────────────────────────────────────────────────

        private static bool ApplyFoliageMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var f in Foliage)
            {
                Texture2D atlas = Atlas(f.Atlas, out Color mean);
                if (atlas == null) return false;
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{f.Name}.mat");
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{f.Name}.mat"); }
                m.shader = lit;
                m.SetTexture("_BaseMap", atlas);
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetTextureOffset("_BaseMap", Vector2.zero);
                Color tint = WorldMaterials.Tint(f.Palette, mean);
                m.SetColor("_BaseColor", tint);
                // (2026-11-30) the legacy _Color follows it, as WorldMaterials keeps it on every material: left at the
                // builder's palette colour, every rebuild undid the sync
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                // (2026-11-21, Axel: the trees looked bad) the leaves' own normal map, so the light shapes them
                Texture2D normal = FoliageNormal(f.Atlas);
                m.SetTexture("_BumpMap", normal);
                if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                m.SetTexture("_OcclusionMap", null);
                m.DisableKeyword("_OCCLUSIONMAP");
                m.SetFloat("_Smoothness", 0.12f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", Cutoff);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_AlphaToMask", 1f);   // with MSAA the cut edges are smoothed, not stair-stepped
                m.SetFloat("_Cull", 0f); // cards are seen from both sides
                m.doubleSidedGI = true;  // as the material inspector sets it for a two-sided surface
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
            }
            return true;
        }

        /// <summary>The atlas's OpenGL normal map (*_nor_gl_1k.jpg next to its colour), imported as a normal map; null if missing.</summary>
        private static Texture2D FoliageNormal(string asset)
        {
            string folder = $"{Source}/{asset}";
            string path = Directory.Exists(folder) ? Directory.GetFiles(folder, "*_nor_gl_1k.jpg").FirstOrDefault() : null;
            if (path == null) return null;
            path = path.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// The atlas's colour and alpha joined into one RGBA texture (URP Lit reads the cut-out from the base map's
        /// alpha), made once next to its sources. The transparent pixels take the leaves' mean colour so the mipmaps do
        /// not darken the edges; the import preserves alpha coverage so far trees do not thin out.
        /// </summary>
        private static Texture2D Atlas(string asset, out Color meanLinear)
        {
            meanLinear = Color.gray;
            string folder = $"{Source}/{asset}";
            string diff = Directory.Exists(folder) ? Directory.GetFiles(folder, "*_diff_1k.jpg").FirstOrDefault() : null;
            string alpha = Directory.Exists(folder) ? Directory.GetFiles(folder, "*_alpha_1k.jpg").FirstOrDefault() : null;
            if (diff == null || alpha == null)
            {
                Debug.LogError($"{Tag} Faltan los mapas de {asset}: corre {Source}/fetch_polyhaven.py.");
                return null;
            }
            string path = $"{folder}/{asset}_rgba.png";
            var c = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var a = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                c.LoadImage(File.ReadAllBytes(diff));
                a.LoadImage(File.ReadAllBytes(alpha));
                Color[] colour = c.GetPixels(), mask = a.GetPixels();
                double r = 0, g = 0, b = 0;
                int n = 0;
                for (int i = 0; i < colour.Length; i++)
                {
                    if (mask[i].r < 0.5f) continue;
                    Color l = colour[i].linear;
                    r += l.r; g += l.g; b += l.b; n++;
                }
                meanLinear = new Color((float)(r / Mathf.Max(n, 1)), (float)(g / Mathf.Max(n, 1)), (float)(b / Mathf.Max(n, 1)), 1f);
                if (!File.Exists(path))
                {
                    Color fill = meanLinear.gamma;
                    for (int i = 0; i < colour.Length; i++)
                    {
                        float k = mask[i].r;
                        colour[i] = k < 0.5f ? new Color(fill.r, fill.g, fill.b, k) : new Color(colour[i].r, colour[i].g, colour[i].b, k);
                    }
                    var rgba = new Texture2D(c.width, c.height, TextureFormat.RGBA32, false);
                    rgba.SetPixels(colour);
                    File.WriteAllBytes(path, rgba.EncodeToPNG());
                    Object.DestroyImmediate(rgba);
                    AssetDatabase.ImportAsset(path);
                }
            }
            finally { Object.DestroyImmediate(c); Object.DestroyImmediate(a); }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer.mipMapsPreserveCoverage || !importer.alphaIsTransparency || importer.anisoLevel < 4)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = Cutoff;
                importer.maxTextureSize = 1024;
                importer.anisoLevel = 4;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ─── Meshes ──────────────────────────────────────────────────────────────────

        /// <summary>Two submeshes (0 bark, 1 foliage), its own normals per vertex.</summary>
        private sealed class Plant
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int>[] _sub = { new List<int>(), new List<int>() };

            /// <summary>A smooth tube from <paramref name="a"/> to <paramref name="b"/> (the bark; its material is triplanar).</summary>
            public void Tube(Vector3 a, Vector3 b, float ra, float rb, int segments)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 other = Vector3.Cross(axis, side);
                int start = _v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float t = i * Mathf.PI * 2f / segments;
                    Vector3 d = side * Mathf.Cos(t) + other * Mathf.Sin(t);
                    _v.Add(a + d * ra); _n.Add(d); _uv.Add(new Vector2(i / (float)segments, 0f));
                    _v.Add(b + d * rb); _n.Add(d); _uv.Add(new Vector2(i / (float)segments, 1f));
                }
                for (int i = 0; i < segments; i++)
                {
                    int k = start + i * 2;
                    _sub[0].AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
            }

            /// <summary>
            /// A foliage card from <paramref name="root"/> along <paramref name="dir"/>, <paramref name="side"/> across,
            /// bending down by <paramref name="droop"/> × its length at the tip. <paramref name="normal"/> gives each
            /// vertex its normal from its position.
            /// </summary>
            public void Card(Vector3 root, Vector3 dir, Vector3 side, float length, Sprig sprig, float droop, System.Func<Vector3, Vector3> normal, float widen = 1f)
            {
                float width = length * sprig.Aspect * widen;
                int start = _v.Count;
                for (int row = 0; row <= 2; row++)
                {
                    float along = row / 2f;
                    Vector3 centre = root + dir * (length * along) + Vector3.down * (droop * length * along * along);
                    for (int col = 0; col <= 1; col++)
                    {
                        float across = col - 0.5f;
                        Vector3 p = centre + side * (width * across);
                        _v.Add(p);
                        _n.Add(normal(p));
                        _uv.Add(UV(sprig, along, across + 0.5f));
                    }
                }
                for (int row = 0; row < 2; row++)
                {
                    int k = start + row * 2;
                    _sub[1].AddRange(new[] { k, k + 2, k + 3, k, k + 3, k + 1 });
                }
            }

            private static Vector2 UV(Sprig s, float along, float across)
            {
                float x, y;
                switch (s.Base)
                {
                    case 'L': x = Mathf.Lerp(s.Px.xMin, s.Px.xMax, along); y = Mathf.Lerp(s.Px.yMin, s.Px.yMax, across); break;
                    case 'R': x = Mathf.Lerp(s.Px.xMax, s.Px.xMin, along); y = Mathf.Lerp(s.Px.yMax, s.Px.yMin, across); break;
                    default: x = Mathf.Lerp(s.Px.xMin, s.Px.xMax, across); y = Mathf.Lerp(s.Px.yMax, s.Px.yMin, along); break;
                }
                return new Vector2(x / 1024f, 1f - y / 1024f);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _uv);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(_sub[0], 0);
                mesh.SetTriangles(_sub[1], 1);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        private static float Range(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

        /// <summary>Any unit vector perpendicular to <paramref name="d"/>, turned by <paramref name="angle"/> around it.</summary>
        private static Vector3 Across(Vector3 d, float angle)
        {
            Vector3 flat = Vector3.Cross(Vector3.up, d);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.right;
            return Quaternion.AngleAxis(angle, d) * flat.normalized;
        }

        /// <summary>
        /// A Japanese cedar (sugi): a tall straight trunk and a narrow cone of drooping fir branches from a third of
        /// its height, a tuft at the top. Same size as the cones it replaces (9 to 11.6 m, ~2.3 m radius).
        /// </summary>
        public static Mesh Cedar(int variant, bool low)
        {
            var rng = new System.Random(100 + variant);
            float height = 9f + variant * 1.3f, crownBase = height * 0.3f, radius = 2.3f;
            var plant = new Plant();
            plant.Tube(Vector3.zero, Vector3.up * (height * 0.82f), 0.34f, 0.07f, low ? 5 : 8); // ends inside the crown
            Vector3 Normal(Vector3 p)
            {
                var flat = new Vector3(p.x, 0f, p.z);
                return (flat.sqrMagnitude < 0.01f ? Vector3.up : flat.normalized + Vector3.up * 0.45f).normalized;
            }
            int whorls = low ? 9 : 16, perWhorl = low ? 5 : 6;
            for (int w = 0; w < whorls; w++)
            {
                float t = (w + 0.5f) / whorls;
                float y = Mathf.Lerp(crownBase, height - 1.2f, t);
                float reach = radius * Mathf.Pow(1f - t, 0.85f) + 0.45f;
                float spin = Range(rng, 0f, 360f);
                for (int k = 0; k < perWhorl; k++)
                {
                    float yaw = spin + k * 360f / perWhorl + Range(rng, -18f, 18f);
                    float pitch = Mathf.Lerp(-28f, -8f, t) + Range(rng, -6f, 6f); // lower branches hang more
                    Vector3 dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                    dir = new Vector3(dir.x, -Mathf.Abs(dir.y), dir.z).normalized;
                    float length = reach * Range(rng, 0.85f, 1.1f) * (low ? 1.15f : 1f);
                    Vector3 root = new Vector3(0f, y + Range(rng, -0.15f, 0.15f), 0f) + dir * 0.1f;
                    Sprig sprig = Fir[rng.Next(Fir.Length)];
                    plant.Card(root, dir, Across(dir, Range(rng, -15f, 15f)), length, sprig, 0.12f, Normal, low ? 1.35f : 1f);
                    if (!low) plant.Card(root, dir, Across(dir, 70f + Range(rng, -15f, 15f)), length * 0.9f, sprig, 0.1f, Normal);
                }
                // Inner sprigs between the branches: the crown reads full, not as spokes
                for (int k = 0; !low && k < 3; k++)
                {
                    float yaw = spin + (k + 0.5f) * 120f;
                    Vector3 dir = (Quaternion.Euler(0f, yaw, 0f) * Vector3.forward + Vector3.down * 0.25f).normalized;
                    plant.Card(new Vector3(0f, y + 0.2f, 0f), dir, Across(dir, 35f), reach * 0.6f, Fir[rng.Next(Fir.Length)], 0.08f, Normal);
                }
            }
            // The leader: two crossed sprigs pointing up
            Vector3 top = Vector3.up * (height - 1.6f);
            plant.Card(top, Vector3.up, Vector3.right, 1.8f, Fir[1], 0f, Normal);
            plant.Card(top, Vector3.up, Vector3.forward, 1.8f, Fir[1], 0f, Normal);
            return plant.Build($"Cedro_{variant}{(low ? "_LOD1" : "")}");
        }

        /// <summary>A broadleaf tree (maple): a short trunk splitting into limbs and a round crown of leafy branches (~7 m).</summary>
        public static Mesh Maple(int variant, bool low)
        {
            var rng = new System.Random(200 + variant);
            var plant = new Plant();
            plant.Tube(Vector3.zero, Vector3.up * 4.4f, 0.27f, 0.08f, low ? 5 : 7); // ends inside the crown
            var centre = new Vector3(0f, 4.9f, 0f);
            var radii = new Vector3(2.7f, 1.75f, 2.6f);
            int limbs = low ? 3 : 4;
            for (int i = 0; i < limbs; i++)
            {
                float a = i * Mathf.PI * 2f / limbs + variant;
                Vector3 from = Vector3.up * Range(rng, 2.4f, 3.0f);
                Vector3 to = centre + new Vector3(Mathf.Cos(a) * 1.5f, Range(rng, -0.3f, 0.6f), Mathf.Sin(a) * 1.5f);
                plant.Tube(from, to, 0.15f, 0.05f, low ? 4 : 6);
            }
            Vector3 Normal(Vector3 p)
            {
                Vector3 d = p - centre;
                return (new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized + Vector3.up * 0.2f).normalized;
            }
            int cards = low ? 40 : 110;
            for (int i = 0; i < cards; i++)
            {
                Vector3 u = new Vector3(Range(rng, -1f, 1f), Range(rng, -0.45f, 1f), Range(rng, -1f, 1f));
                if (u.sqrMagnitude < 0.05f) u = Vector3.up;
                u.Normalize();
                Vector3 root = centre + Vector3.Scale(u * Range(rng, 0.2f, 0.55f), radii);
                Vector3 dir = (u + new Vector3(Range(rng, -0.3f, 0.3f), Range(rng, -0.1f, 0.3f), Range(rng, -0.3f, 0.3f))).normalized;
                float length = Range(rng, 1.9f, 2.6f) * (low ? 1.3f : 1f);
                plant.Card(root, dir, Across(dir, Range(rng, -40f, 40f)), length, Leaves[rng.Next(Leaves.Length)], 0.18f, Normal);
            }
            return plant.Build($"Arce_{variant}{(low ? "_LOD1" : "")}");
        }

        /// <summary>A mound of leafy sprigs (~2 m wide, ~1.1 m tall); bark submesh empty.</summary>
        public static Mesh Bush(int variant)
        {
            var rng = new System.Random(400 + variant);
            var plant = new Plant();
            var centre = new Vector3(0f, 0.35f, 0f);
            var radii = new Vector3(1.0f, 0.65f, 0.75f);
            Vector3 Normal(Vector3 p)
            {
                Vector3 d = p - centre;
                return (new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized + Vector3.up * 0.3f).normalized;
            }
            for (int i = 0; i < 40; i++)
            {
                Vector3 u = new Vector3(Range(rng, -1f, 1f), Range(rng, 0.1f, 1f), Range(rng, -1f, 1f)).normalized;
                Vector3 root = centre + Vector3.Scale(u * Range(rng, 0f, 0.3f), radii) + Vector3.down * 0.25f;
                float length = Range(rng, 0.8f, 1.1f);
                plant.Card(root, u, Across(u, Range(rng, -50f, 50f)), length, Leaves[rng.Next(Leaves.Length)], 0.25f, Normal);
            }
            return plant.Build($"Arbusto_{variant}");
        }

        // ─── Rocks ───────────────────────────────────────────────────────────────────

        /// <summary>
        /// Roca_i: its scan, both levels of detail stretched to the old lump's bounds, under an LODGroup; the root keeps
        /// the lump as its convex collider. The prefab is edited in place so the scenes keep their rocks where they are.
        /// </summary>
        private static bool ApplyRock(int i)
        {
            string id = Rocks[i];
            string prefabPath = $"{PrefabFolder}/Roca_{i}.prefab";
            var lump = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/Roca_{i}.asset");
            if (lump == null || AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogError($"{Tag} Falta Roca_{i}: construye el bosque primero.");
                return false;
            }
            Material material = RockMaterial(i, id);
            if (material == null) return false;
            var meshes = new Mesh[2];
            for (int lod = 0; lod < 2; lod++)
            {
                Mesh scan = Scan($"{Source}/{id}/{id}_LOD{lod}.fbx");
                if (scan == null) { Debug.LogError($"{Tag} Falta {Source}/{id}/{id}_LOD{lod}.fbx: corre fetch_polyhaven.py."); return false; }
                meshes[lod] = Save(Fit(scan, lump.bounds, $"RocaEscaneo_{i}_LOD{lod}"));
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (root.TryGetComponent(out MeshRenderer oldRenderer)) Object.DestroyImmediate(oldRenderer);
                if (root.TryGetComponent(out MeshFilter oldFilter)) Object.DestroyImmediate(oldFilter);
                var collider = Need<MeshCollider>(root);
                collider.sharedMesh = lump;
                collider.convex = true;
                var lods = new LOD[2];
                for (int lod = 0; lod < 2; lod++)
                {
                    Transform child = root.transform.Find($"LOD{lod}") ?? new GameObject($"LOD{lod}").transform;
                    child.SetParent(root.transform, false);
                    child.gameObject.layer = root.layer;
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    Need<MeshFilter>(child.gameObject).sharedMesh = meshes[lod];
                    var r = Need<MeshRenderer>(child.gameObject);
                    r.sharedMaterial = material;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    lods[lod] = new LOD(lod == 0 ? 0.1f : 0.006f, new Renderer[] { r });
                }
                Need<LODGroup>(root).SetLODs(lods);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return true;
        }

        private static T Need<T>(GameObject go) where T : Component => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

        private static Material RockMaterial(int i, string id)
        {
            string folder = $"{Source}/{id}";
            Texture2D colour = Map($"{folder}/{id}_diff_1k.jpg", TextureImporterType.Default, true);
            Texture2D normal = Map($"{folder}/{id}_nor_gl_1k.jpg", TextureImporterType.NormalMap, false);
            Texture2D ao = Map($"{folder}/{id}_ao_1k.jpg", TextureImporterType.Default, false);
            if (colour == null || normal == null)
            {
                Debug.LogError($"{Tag} Faltan los mapas de {id}: corre {Source}/fetch_polyhaven.py.");
                return null;
            }
            string path = $"{MaterialFolder}/RocaEscaneo_{i}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", colour);
            m.SetColor("_BaseColor", Brightness(RockPalette, WorldMaterials.MeanLinear(colour)));
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
            if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP"); }
            m.SetFloat("_Smoothness", 0.15f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A grey tint that only matches the scan's brightness to the palette's: tinting each channel turned its lit faces blue-white.</summary>
        private static Color Brightness(Color palette, Color meanLinear)
        {
            Color target = palette.linear;
            float k = Mathf.Clamp(target.grayscale / Mathf.Max(meanLinear.grayscale, 0.01f), 0.3f, 2f);
            return new Color(k, k, k, 1f).gamma;
        }

        private static Texture2D Map(string path, TextureImporterType type, bool srgb)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            if (importer.textureType != type || importer.sRGBTexture != srgb || importer.anisoLevel < 4)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.maxTextureSize = 1024;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>The scan's mesh in the model's own space (the import may rotate it), with smooth normals.</summary>
        private static Mesh Scan(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return null;
            if (importer.importNormals != ModelImporterNormals.Calculate || importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.importNormals = ModelImporterNormals.Calculate;
                importer.normalSmoothingAngle = 180f;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            if (filter == null) return null;
            Matrix4x4 toModel = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            Mesh source = filter.sharedMesh;
            var mesh = new Mesh();
            Vector3[] v = source.vertices, n = source.normals;
            for (int k = 0; k < v.Length; k++) { v[k] = toModel.MultiplyPoint3x4(v[k]); n[k] = toModel.MultiplyVector(n[k]).normalized; }
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = source.uv;
            mesh.triangles = source.triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The scan stretched to <paramref name="target"/> (its longest side along X, like the lumps), normals kept right.</summary>
        private static Mesh Fit(Mesh scan, Bounds target, string name)
        {
            Bounds b = scan.bounds;
            Quaternion turn = b.size.z > b.size.x ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            Vector3[] v = scan.vertices, n = scan.normals;
            for (int k = 0; k < v.Length; k++) { v[k] = turn * (v[k] - b.center); n[k] = turn * n[k]; }
            var turned = new Bounds(turn * Vector3.zero, Vector3.zero);
            foreach (Vector3 p in v) turned.Encapsulate(p);
            Vector3 scale = new Vector3(target.size.x / turned.size.x, target.size.y / turned.size.y, target.size.z / turned.size.z);
            for (int k = 0; k < v.Length; k++)
            {
                v[k] = target.center + Vector3.Scale(v[k] - turned.center, scale);
                n[k] = new Vector3(n[k].x / scale.x, n[k].y / scale.y, n[k].z / scale.z).normalized;
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = scan.uv;
            mesh.triangles = scan.triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Object.DestroyImmediate(scan);
            return mesh;
        }
    }
}
