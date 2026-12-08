using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The countryside of the Campos (2026-11-21, Axel: "borra los tramos de murallas y piedras que no ayudan en nada, en su
    /// lugar haz un campo con camino lineal... dentro del campo de arroz una sección con paredes y el templo donde están los
    /// enemigos", with his list of the rice fields' elements): one lane between bamboo fences from the torii to the forest,
    /// broken only by the temple's walled yard, where the enemies are (no obstacles on it since 2026-11-23); outside it the open paddies, flooded
    /// and planted, stepped up toward the hills, with their channels, scarecrows, small bridges, a water mill still turning,
    /// a peasant's house still standing, a burnt barn, bamboo groves in the wind, cherry trees and the low mist.
    /// </summary>
    internal static partial class CamposLevelBuilder
    {
        // The lane (x = ±LaneHalf), wider at the entrance (±PlazaHalf as far as PlazaZ1)
        public const float LaneHalf = 4.2f, PlazaHalf = 6.5f, PlazaZ1 = -188f, FenceSolidHeight = 3.2f;
        // The paddies outside it: the channel beside the fence, the inner fields, the mill's channel, the outer terrace and the top one
        public const float ChannelX0 = 4.7f, ChannelX1 = 5.7f, InnerX0 = 7f, InnerX1 = 21f, MillX0 = 21.4f, MillX1 = 22.6f;
        public const float OuterX0 = 23f, OuterX1 = 35f, TopX0 = 36f, TopX1 = 39.5f, OuterLift = 0.45f, TopLift = 0.9f;
        public const float FieldZ0 = -186f, FieldLength = 13f, FieldStep = 16f, FieldZMax = -77f;
        /// <summary>The storehouse's yard (the secret): east of the lane, reached through the broken fence at PlotGapZ0..Z1.</summary>
        public const float PlotX1 = 20.5f, PlotZ0 = -179f, PlotZ1 = -162f, PlotGapZ0 = -176.2f, PlotGapZ1 = -174.2f;
        public static readonly Vector3 MillPosition = new Vector3(22f, 0f, -155.5f);
        public static readonly Vector3 FarmhousePosition = new Vector3(29f, 0f, -131.5f);
        /// <summary>A dry yard west of the lane (no paddy), where the raiders camped and the peasants left their tools.</summary>
        public static readonly Vector3 CampPosition = new Vector3(-13f, 0f, -148f);

        private static Dictionary<string, Material> _s;
        private static ForestMeshes.Builder _fence;

        // ─── Materials ────────────────────────────────────────────────────────────────

        /// <summary>The settlement's materials (its builder made them), for the temple, the houses and the props.</summary>
        private static bool LoadSettlement()
        {
            _s = new Dictionary<string, Material>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { SettlementMaterials.MaterialFolder }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null) _s[m.name] = m;
            }
            foreach (string n in new List<string>(WarProps.Needed) { "Itado", "Koshi", "Shoji", "Tejas", "Tronco", "Rama" })
                if (!_s.ContainsKey(n)) { Debug.LogError($"{Tag} Falta {n}.mat del asentamiento: constrúyelo primero."); return false; }
            WarProps.Use(_s);
            Materials["Bambu"] = Varied(Mat("Bambu", new Color(0.56f, 0.6f, 0.34f), 0.35f));
            Materials["AguaArrozal"] = Mat("AguaArrozal", new Color(0.13f, 0.17f, 0.2f), 0.93f);   // the flooded paddies mirror the sky
            Materials["Brote"] = Varied(Mat("Brote", new Color(0.3f, 0.47f, 0.16f), 0.2f));
            Materials["Dique"] = Varied(Mat("Dique", new Color(0.34f, 0.29f, 0.22f), 0.08f));
            Materials["Petalo"] = Mat("Petalo", new Color(0.96f, 0.72f, 0.8f), 0.15f);
            Materials["HojaArce"] = Mat("HojaArce", new Color(0.72f, 0.26f, 0.08f), 0.12f);
            Materials["Hierba"] = Varied(Mat("Hierba", new Color(0.42f, 0.46f, 0.2f), 0.1f));
            Materials["Junco"] = Varied(Mat("Junco", new Color(0.36f, 0.4f, 0.2f), 0.1f));
            Materials["Musgo"] = Varied(Mat("Musgo", new Color(0.24f, 0.32f, 0.14f), 0.05f));
            Materials["Cerezo"] = Foliage("Cerezo", "Assets/Art/Forest/Materials/Arce.mat", new Color(1f, 0.74f, 0.83f), true);
            Materials["BambuHoja"] = Foliage("BambuHoja", "Assets/Art/Forest/Materials/Arbusto.mat", new Color(0.55f, 0.68f, 0.3f), false);
            return Materials["Cerezo"] != null && Materials["BambuHoja"] != null;
        }

        private static Material Varied(Material m) { SettlementMaterials.Vary(m); EditorUtility.SetDirty(m); return m; }

        /// <summary>
        /// A foliage card material copied from the forest's <paramref name="source"/> (its cut-out atlas, both sides lit),
        /// tinted; <paramref name="blossom"/> re-colours its atlas (its grey, kept its alpha) so the cherry's crown is pink.
        /// </summary>
        private static Material Foliage(string name, string source, Color tint, bool blossom)
        {
            var from = AssetDatabase.LoadAssetAtPath<Material>(source);
            if (from == null) { Debug.LogError($"{Tag} Falta {source}: corre la vegetación realista."); return null; }
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); }
            m.shader = from.shader;
            m.CopyPropertiesFromMaterial(from);
            m.shaderKeywords = from.shaderKeywords;
            m.renderQueue = from.renderQueue;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            if (blossom)
            {
                Texture2D pink = Blossom(from.GetTexture("_BaseMap"));
                if (pink != null) m.SetTexture("_BaseMap", pink);
            }
            m.SetColor("_BaseColor", tint);
            // (2026-11-30) the legacy _Color and _MainTex follow, as WorldMaterials keeps them: copied from the source, they
            // were left at the forest's and every rebuild undid the sync
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", m.GetTexture("_BaseMap"));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The atlas in pinks and whites (its lightness kept), made once next to the Campos' materials.</summary>
        private static Texture2D Blossom(Texture atlas)
        {
            string path = $"{ArtFolder}/Cerezo_rgba.png";
            if (!File.Exists(path))
            {
                string src = atlas != null ? AssetDatabase.GetAssetPath(atlas) : null;
                if (string.IsNullOrEmpty(src) || !File.Exists(src)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes(src));
                Color[] px = t.GetPixels();
                Color petal = new Color(0.98f, 0.76f, 0.84f), deep = new Color(0.82f, 0.45f, 0.58f);
                for (int i = 0; i < px.Length; i++)
                {
                    float l = Mathf.Clamp01(px[i].grayscale * 1.6f);
                    Color c = Color.Lerp(deep, petal, l);
                    px[i] = new Color(c.r, c.g, c.b, px[i].a);
                }
                t.SetPixels(px);
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null)
                {
                    imp.alphaSource = TextureImporterAlphaSource.FromInput;
                    imp.alphaIsTransparency = true;
                    imp.mipMapsPreserveCoverage = true;
                    imp.alphaTestReferenceValue = 0.5f;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ─── Small pieces ─────────────────────────────────────────────────────────────

        private static Vector3 G(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>A piece of the settlement's look (no collider unless asked; with one it is on Ground).</summary>
        private static GameObject S(Transform parent, string name, Vector3 center, Vector3 size, string material, Quaternion? rotation = null, bool collider = false, bool shadows = true) =>
            TownDressing.Part(_s, parent, name, center, size, material, rotation, collider, shadows);

        /// <summary>An invisible solid on Ground.</summary>
        private static GameObject Solid(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation)
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>One of Unity's built-in meshes (Cylinder, Sphere, Capsule, Quad) with a material, no collider.</summary>
        private static GameObject Prim(Transform parent, string name, string mesh, Vector3 at, Vector3 scale, Quaternion rotation, Material material, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh + ".fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        // ─── The bamboo fences of the lane ────────────────────────────────────────────

        /// <summary>
        /// A bamboo fence (takegaki) from <paramref name="a"/> to <paramref name="b"/> (x, z): canes every 1.8 m tied with rope,
        /// three rails, a few charred or missing; a hidden solid FenceSolidHeight high on it (the fields are not a way).
        /// </summary>
        private static void Fence(Transform parent, string name, Vector2 a, Vector2 b, int seed, bool solid = true)
        {
            Vector3 A = new Vector3(a.x, 0f, a.y), B = new Vector3(b.x, 0f, b.y);
            float length = Vector3.Distance(A, B);
            if (length < 0.05f) return;
            Quaternion turn = Quaternion.LookRotation(B - A, Vector3.up);
            if (solid) LevelEdges.Notice(Solid(parent, name, (A + B) * 0.5f + Vector3.up * FenceSolidHeight * 0.5f, new Vector3(0.3f, FenceSolidHeight, length + 0.1f), turn));
            var rng = new System.Random(seed);
            int posts = Mathf.Max(1, Mathf.CeilToInt(length / 1.8f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 p = Vector3.Lerp(A, B, i / (float)posts);
                p.y = Height(p.x, p.z) - 0.05f;
                _fence.Cylinder(rng.NextDouble() < 0.12 ? 2 : 0, p, 0.055f, 0.045f, 1.55f + (float)rng.NextDouble() * 0.1f, 6);
                _fence.Box(1, p + Vector3.up * 1.3f, new Vector3(0.15f, 0.06f, 0.15f), turn);
            }
            foreach (float y in new[] { 0.4f, 0.85f, 1.3f })
                for (int i = 0; i < posts; i++)
                {
                    if (rng.NextDouble() < 0.05) continue;
                    Vector3 p0 = Vector3.Lerp(A, B, i / (float)posts), p1 = Vector3.Lerp(A, B, (i + 1) / (float)posts), c = (p0 + p1) * 0.5f;
                    c.y = Height(c.x, c.z) + y;
                    _fence.Box(rng.NextDouble() < 0.1 ? 2 : 0, c, new Vector3(0.05f, 0.05f, Vector3.Distance(p0, p1) + 0.12f), turn);
                }
        }

        /// <summary>The lane: the entrance's fences, both sides to the temple and from it to the forest, the storehouse's yard.</summary>
        private static void BuildLane(Transform root)
        {
            var lane = new GameObject("Camino_Cercado").transform;
            lane.SetParent(root, false);
            _fence = new ForestMeshes.Builder(3);
            float t0 = PostCenter.z - PostHalfDepth, t1 = PostCenter.z + PostHalfDepth;
            // (2026-11-30, Axel: "agregar valla bajando del puente") on the way down from the fallen bridge the field's south
            // edge was only an invisible wall (CamposLevelBuilder's Sur walls): a fence on it, from the bank's rubble on each
            // side to the road's mouth (the walls already stop him and speak: no solid of its own)
            Fence(lane, "Puente_Oeste", new Vector2(-7.8f, SouthZ), new Vector2(-AsentamientoLevelBuilder.RoadHalf, SouthZ), 13, solid: false);
            Fence(lane, "Puente_Este", new Vector2(AsentamientoLevelBuilder.RoadHalf, SouthZ), new Vector2(16.8f, SouthZ), 14, solid: false);
            Fence(lane, "Entrada_Oeste", new Vector2(-PlazaHalf, SouthZ), new Vector2(-PlazaHalf, PlazaZ1), 1);
            Fence(lane, "Entrada_Este", new Vector2(PlazaHalf, SouthZ), new Vector2(PlazaHalf, PlazaZ1), 2);
            Fence(lane, "Entrada_Cierre_Oeste", new Vector2(-PlazaHalf, PlazaZ1), new Vector2(-LaneHalf, PlazaZ1), 3);
            Fence(lane, "Entrada_Cierre_Este", new Vector2(PlazaHalf, PlazaZ1), new Vector2(LaneHalf, PlazaZ1), 4);
            Fence(lane, "Oeste_Sur", new Vector2(-LaneHalf, PlazaZ1), new Vector2(-LaneHalf, t0), 5);
            Fence(lane, "Este_Sur_A", new Vector2(LaneHalf, PlazaZ1), new Vector2(LaneHalf, PlotGapZ0), 6);
            Fence(lane, "Este_Sur_B", new Vector2(LaneHalf, PlotGapZ1), new Vector2(LaneHalf, t0), 7);
            Fence(lane, "Oeste_Norte", new Vector2(-LaneHalf, t1), new Vector2(-LaneHalf, NorthZ + 1f), 8);
            Fence(lane, "Este_Norte", new Vector2(LaneHalf, t1), new Vector2(LaneHalf, NorthZ + 1f), 9);
            // the storehouse's yard: its fence round it, broken toward the lane (the secret's way in, GDD §10)
            Fence(lane, "Huerto_Sur", new Vector2(LaneHalf, PlotZ0), new Vector2(PlotX1, PlotZ0), 10);
            Fence(lane, "Huerto_Este", new Vector2(PlotX1, PlotZ0), new Vector2(PlotX1, PlotZ1), 11);
            Fence(lane, "Huerto_Norte", new Vector2(PlotX1, PlotZ1), new Vector2(LaneHalf, PlotZ1), 12);
            for (int k = 0; k < 3; k++)
                _fence.Box(k == 1 ? 2 : 0, new Vector3(LaneHalf + 0.5f + k * 0.3f, 0.04f + k * 0.03f, (PlotGapZ0 + PlotGapZ1) * 0.5f + (k - 1) * 0.4f),
                           new Vector3(0.05f, 0.05f, 1.9f), Quaternion.Euler(0f, 20f + k * 25f, 0f));
            _fence.Cylinder(2, new Vector3(LaneHalf + 0.9f, 0.05f, PlotGapZ0 + 0.2f), 0.055f, 0.045f, 1.5f, 6);
            S(lane, "Huerto_Suelo", new Vector3((LaneHalf + PlotX1) * 0.5f, 0.012f, (PlotZ0 + PlotZ1) * 0.5f), new Vector3(PlotX1 - LaneHalf, 0.02f, PlotZ1 - PlotZ0), "Tierra", shadows: false);

            var go = new GameObject("Cerca_Bambu");
            go.transform.SetParent(lane, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(_fence.Build("Campos_Cerca"));
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Materials["Bambu"], _s["Cuerda"], _s["Carbon"] };
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            _fence = null;
        }

        // ─── The paddies ──────────────────────────────────────────────────────────────

        /// <summary>
        /// The rice paddies on both sides of the lane (decoration, no colliders): flooded fields mirroring the sky, two in three
        /// planted in rows of young rice, behind low earth dikes; the outer ones stepped up on stone faces toward the hills (the
        /// terraces). The channel beside the fence, the mill's channel between the inner and outer fields, and the cross channels.
        /// Large stretches are left open (Axel's brief: "deja grandes extensiones de arrozales visibles").
        /// </summary>
        private static void BuildPaddies(Transform root)
        {
            var b = new ForestMeshes.Builder(4);   // water, dikes, young rice, stone
            int planted = 0;
            void Field(float xa, float xb, float za, float zb, float y, bool rice)
            {
                float x0 = Mathf.Min(xa, xb), x1 = Mathf.Max(xa, xb);
                if (y > 0.01f) b.Box(3, new Vector3((x0 + x1) * 0.5f, y * 0.5f - 0.02f, (za + zb) * 0.5f), new Vector3(x1 - x0 + 0.5f, y + 0.04f, zb - za + 0.5f));
                float w = y + 0.025f;
                b.Quad(0, new Vector3(x0, w, za), new Vector3(x0, w, zb), new Vector3(x1, w, zb), new Vector3(x1, w, za));
                foreach ((Vector3 c, Vector3 s) in new[]
                {
                    (new Vector3((x0 + x1) * 0.5f, y + 0.09f, za), new Vector3(x1 - x0 + 0.4f, 0.18f, 0.4f)),
                    (new Vector3((x0 + x1) * 0.5f, y + 0.09f, zb), new Vector3(x1 - x0 + 0.4f, 0.18f, 0.4f)),
                    (new Vector3(x0, y + 0.09f, (za + zb) * 0.5f), new Vector3(0.4f, 0.18f, zb - za)),
                    (new Vector3(x1, y + 0.09f, (za + zb) * 0.5f), new Vector3(0.4f, 0.18f, zb - za)),
                })
                    b.Box(1, c, s);
                if (!rice) return;
                planted++;
                for (float x = x0 + 0.55f; x < x1 - 0.35f; x += 0.55f)
                    b.Box(2, new Vector3(x, y + 0.13f, (za + zb) * 0.5f), new Vector3(0.07f, 0.2f, zb - za - 0.9f));
            }
            void Water(float x0, float x1, float z0, float z1)
            {
                if (z1 - z0 < 0.1f) return;
                b.Quad(0, new Vector3(x0, 0.03f, z0), new Vector3(x0, 0.03f, z1), new Vector3(x1, 0.03f, z1), new Vector3(x1, 0.03f, z0));
                b.Box(3, new Vector3(x0 - 0.08f, 0.06f, (z0 + z1) * 0.5f), new Vector3(0.16f, 0.12f, z1 - z0));
                b.Box(3, new Vector3(x1 + 0.08f, 0.06f, (z0 + z1) * 0.5f), new Vector3(0.16f, 0.12f, z1 - z0));
            }
            float t0 = PostCenter.z - PostHalfDepth, t1 = PostCenter.z + PostHalfDepth;
            int k = 0;
            for (float z = FieldZ0; z + FieldLength <= FieldZMax + 0.01f; z += FieldStep, k++)
            {
                float z1 = z + FieldLength;
                bool templeBand = z1 > t0 - 2f && z < t1 + 2f;
                for (int s = -1; s <= 1; s += 2)
                {
                    bool plot = s > 0 && z1 > PlotZ0 - 1f && z < PlotZ1 + 1f;
                    bool house = s > 0 && FarmhousePosition.z > z - 1f && FarmhousePosition.z < z1 + 1f;
                    bool camp = s < 0 && CampPosition.z > z - 1f && CampPosition.z < z1 + 1f;
                    if (!templeBand && !plot && !camp) Field(s * InnerX0, s * InnerX1, z, z1, 0f, (k + (s > 0 ? 1 : 0)) % 3 != 0);
                    if (!house) Field(s * OuterX0, s * OuterX1, z, z1, OuterLift, (k + (s > 0 ? 0 : 2)) % 3 != 1);
                    Field(s * TopX0, s * TopX1, z, z1, TopLift, k % 2 == 0);
                    // the cross channel in the gap north of this row
                    if (!templeBand && !plot && z1 + 3f <= FieldZMax + 3f)
                    {
                        float zc = z1 + 1.5f;
                        float xa = s * ChannelX1, xb = s * MillX0;
                        b.Quad(0, new Vector3(Mathf.Min(xa, xb), 0.03f, zc - 0.4f), new Vector3(Mathf.Min(xa, xb), 0.03f, zc + 0.4f),
                               new Vector3(Mathf.Max(xa, xb), 0.03f, zc + 0.4f), new Vector3(Mathf.Max(xa, xb), 0.03f, zc - 0.4f));
                    }
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                float cx0 = s < 0 ? -ChannelX1 : ChannelX0, cx1 = s < 0 ? -ChannelX0 : ChannelX1;
                if (s > 0)
                {
                    Water(cx0, cx1, PlazaZ1, PlotZ0);
                    Water(cx0, cx1, PlotZ1, t0);
                }
                else Water(cx0, cx1, PlazaZ1, t0);
                Water(cx0, cx1, t1, FieldZMax);
                float mx0 = s < 0 ? -MillX1 : MillX0, mx1 = s < 0 ? -MillX0 : MillX1;
                Water(mx0, mx1, FieldZ0, FieldZMax);
            }
            var go = new GameObject("Arrozales");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(b.Build("Campos_Arrozales"));
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { Materials["AguaArrozal"], Materials["Dique"], Materials["Brote"], _s["Piedra"] };
            r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            Debug.Log($"{Tag} {planted} arrozales sembrados.");
        }

        // ─── The temple, the enemies' walled yard ─────────────────────────────────────

        /// <summary>
        /// The village temple, taken by the raiders (2026-11-21, Axel: "una sección con paredes y el templo donde están los
        /// enemigos"): its yard walled in stone and plaster under tiles, its two gates (sanmon) on the lane, the main hall on a
        /// stone platform to the west, the bell tower (the archer's post) and, east, the raiders' camp behind its curtains.
        /// The garrison and its zone as the post's (PostName kept).
        /// </summary>
        private static void BuildPost(Transform root)
        {
            var post = new GameObject(PostName).transform;
            post.SetParent(root, false);
            post.position = PostCenter;
            float x0 = PostCenter.x - PostHalfWidth, x1 = PostCenter.x + PostHalfWidth, z0 = PostCenter.z - PostHalfDepth, z1 = PostCenter.z + PostHalfDepth;
            const float t = 0.6f;
            void Wall(string name, Vector3 c, Vector3 size) => TownDressing.Wall(_s, Block(post, name, c, size, "Piedra").transform, 0.35f, 3.2f);
            Wall("Muro_Oeste", new Vector3(x0, WallHeight * 0.5f, PostCenter.z), new Vector3(t, WallHeight, z1 - z0 + t));
            Wall("Muro_Este", new Vector3(x1, WallHeight * 0.5f, PostCenter.z), new Vector3(t, WallHeight, z1 - z0 + t));
            S(post, "Patio", new Vector3(PostCenter.x, 0.012f, PostCenter.z), new Vector3(2f * PostHalfWidth - t, 0.02f, 2f * PostHalfDepth - t), "Escombros", shadows: false);
            foreach ((string side, float z, float outward) in new[] { ("Sur", z0, -1f), ("Norte", z1, 1f) })
            {
                float half = (PostHalfWidth - GateHalfWidth) * 0.5f;
                Wall($"Muro_{side}_Oeste", new Vector3(x0 + half, WallHeight * 0.5f, z), new Vector3(2f * half, WallHeight, t));
                Wall($"Muro_{side}_Este", new Vector3(x1 - half, WallHeight * 0.5f, z), new Vector3(2f * half, WallHeight, t));
                // the gate (sanmon): four pillars, the tie beams, its tiled roof and its tablet
                for (int s = -1; s <= 1; s += 2)
                    for (int d = -1; d <= 1; d += 2)
                        S(post, $"Puerta_{side}_Pilar_{s}_{d}", new Vector3(s * (GateHalfWidth + 0.25f), 2.15f, z + d * 0.9f), new Vector3(0.34f, 4.3f, 0.34f), "Vigas", collider: true);
                for (int d = -1; d <= 1; d += 2)
                    S(post, $"Puerta_{side}_Nuki_{d}", new Vector3(0f, 3.7f, z + d * 0.9f), new Vector3(2f * GateHalfWidth + 1.2f, 0.26f, 0.22f), "Vigas");
                S(post, $"Puerta_{side}_Dintel", new Vector3(0f, 4.2f, z), new Vector3(2f * GateHalfWidth + 1.4f, 0.34f, 2.2f), "MaderaVieja");
                TownDressing.GableRoof(_s, post, $"Puerta_{side}_Tejado", new Vector3(0f, 4.4f, z), 2.6f, 2f * GateHalfWidth + 1.2f, 90f, 28f, 0.8f);
                S(post, $"Puerta_{side}_Gaku", new Vector3(0f, 3.95f, z + outward * 1.05f), new Vector3(1.2f, 0.5f, 0.06f), "Laca");
                TownDressing.Torch(_s, post, $"Antorcha_{side}", new Vector3(GateHalfWidth + 0.25f, 2.6f, z + outward * 1.12f), new Vector3(0f, 0f, outward), 8f, 2f);
            }
            // The south gate's leaves, broken in: one hanging from its hinge against the wall, one fallen in the yard (off the lane)
            S(post, "Porton_Sur_Hoja_Colgada", new Vector3(-GateHalfWidth - 1.4f, 1.6f, z0 + 0.5f), new Vector3(1.9f, 3f, 0.12f), "Itado", Quaternion.Euler(0f, -12f, 6f));
            S(post, "Porton_Sur_Hoja_Caida", new Vector3(GateHalfWidth + 2.6f, 0.06f, z0 + 2.4f), new Vector3(1.9f, 0.12f, 3f), "Carbon", Quaternion.Euler(0f, 18f, 0f));
            // The north gate's leaves, swung open into the yard against the walls (2026-11-20, Axel: doors that look like doors)
            float lintel = 3.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                float leafX = s * (GateHalfWidth - 0.15f), leafZ = z1 - t * 0.5f - 1.1f - GateHalfWidth * 0.5f;
                S(post, $"Porton_Norte_{(s < 0 ? "Oeste" : "Este")}", new Vector3(leafX, lintel * 0.5f, leafZ), new Vector3(0.14f, lintel, GateHalfWidth - 0.1f), "Itado", collider: true);
                foreach (float y in new[] { 0.5f, lintel * 0.5f, lintel - 0.5f })
                    S(post, $"Porton_Norte_{(s < 0 ? "Oeste" : "Este")}_Barra_{y:0.0}", new Vector3(leafX - s * 0.1f, y, leafZ), new Vector3(0.06f, 0.18f, GateHalfWidth - 0.3f), "Vigas");
            }

            // The main hall (hondo), west of the lane, on its stone platform, facing it
            const float hx0 = -13.2f, hx1 = -6.8f, hz0 = -134f, hz1 = -121f, plat = 0.9f, body = 3.2f;
            float hcx = (hx0 + hx1) * 0.5f, hcz = (hz0 + hz1) * 0.5f;
            TownDressing.Skin(_s, Block(post, "Hondo_Base", new Vector3(hcx, plat * 0.5f, hcz), new Vector3(hx1 - hx0 + 1.4f, plat, hz1 - hz0 + 1.4f), "Piedra").transform, "Piedra");
            TownDressing.Wall(_s, Block(post, "Hondo", new Vector3(hcx, plat + body * 0.5f, hcz), new Vector3(hx1 - hx0, body, hz1 - hz0), "Piedra").transform, 0f, 2.2f, "Yeso", "Yeso");
            for (int i = 0; i < 5; i++)
                S(post, $"Hondo_Koshi_{i}", new Vector3(hx1 + 0.03f, plat + 1.3f, hz0 + 1.3f + i * 2.6f), new Vector3(0.04f, 2.2f, 2.1f), i == 2 ? "Shoji" : "Koshi");
            S(post, "Hondo_Engawa", new Vector3(hx1 + 0.75f, plat - 0.05f, hcz), new Vector3(1.5f, 0.12f, hz1 - hz0 + 0.6f), "MaderaVieja", collider: true);
            for (int i = 0; i < 3; i++)
                S(post, $"Hondo_Escalon_{i}", new Vector3(hx1 + 1.65f + i * 0.35f, (plat - i * 0.3f) * 0.5f, hcz), new Vector3(0.36f, plat - i * 0.3f, 3f), "Piedra", collider: true);
            TownDressing.GableRoof(_s, post, "Hondo_Tejado", new Vector3(hcx, plat + body, hcz), hx1 - hx0, hz1 - hz0, 0f, 32f, 1.3f);
            S(post, "Hondo_Hisashi", new Vector3(hx1 + 1.1f, plat + body - 0.35f, hcz), new Vector3(1.9f, 0.14f, 5f), "Tejas", Quaternion.Euler(0f, 0f, -20f));
            S(post, "Hondo_Saisen", new Vector3(hx1 + 1.1f, plat + 0.35f, hcz), new Vector3(0.6f, 0.5f, 1.2f), "MaderaVieja");
            S(post, "Hondo_Cuerda_Suzu", new Vector3(hx1 + 0.9f, plat + 2.2f, hcz), new Vector3(0.05f, 2.4f, 0.05f), "TelaRoja");
            // part of its roof broken in (the raid)
            S(post, "Hondo_Tejado_Boquete", new Vector3(hcx + 1.5f, plat + body + 1.4f, hcz + 3.5f), new Vector3(2.2f, 0.25f, 2.6f), "Carbon", Quaternion.Euler(0f, 0f, 32f));
            FireEffects.Fire(post, "Fuego_Hondo", new Vector3(hcx + 1.5f, plat + body + 1.2f, hcz + 3.5f), new Vector3(1.4f, 0.8f, 1.6f));

            // The bell tower (shoro): the archer's platform of stone, four posts, its roof and its bell over his head
            // Since 2026-11-23 (Axel: reach the archer with parkour) its platform is a standard climbing wall facing the south
            // gate: jump at its face, grab its top and climb (3 m, within ParkourStandard.ClimbWallMaxHeight)
            var tower = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.ClimbWall), post);
            tower.name = "Torre";
            tower.transform.SetPositionAndRotation(TowerPosition - new Vector3(0f, 0f, 1.5f), Quaternion.identity);
            ParkourObstaclePrefabs.SetBoxSize(tower, 3f, TowerHeight, 3f);
            TownDressing.SkinObstacle(_s, tower, "Piedra");
            for (int s = -1; s <= 1; s += 2)
                for (int d = -1; d <= 1; d += 2)
                    S(post, $"Torre_Pilar_{s}_{d}", TowerPosition + new Vector3(s * 1.3f, TowerHeight + 1.6f, d * 1.3f), new Vector3(0.22f, 3.2f, 0.22f), "Vigas");
            TownDressing.GableRoof(_s, post, "Torre_Tejado", TowerPosition + new Vector3(0f, TowerHeight + 3.2f, 0f), 3f, 3f, 0f, 30f, 0.7f);
            Prim(post, "Torre_Campana", "Cylinder", TowerPosition + new Vector3(0f, TowerHeight + 2.75f, 0f), new Vector3(0.8f, 0.42f, 0.8f), Quaternion.identity, _s["Hierro"]);
            var archerPost = new GameObject("Puesto_Arquero").transform;
            archerPost.SetParent(post, false);
            archerPost.position = TowerPosition + new Vector3(0f, TowerHeight, 0f);

            // The raiders' camp, east: two tents (solid), their curtains, the purification basin they kicked over
            foreach ((string name, Vector3 at) in new[] { ("Tienda_A", new Vector3(9f, 0f, -132f)), ("Tienda_B", new Vector3(9.5f, 0f, -119f)) })
            {
                Solid(post, name, at + Vector3.up * 0.95f, new Vector3(2.8f, 1.9f, 2.6f), Quaternion.identity);
                WarProps.Tent(post, name + "_Aspecto", at, 0f, false);
            }
            WarProps.Jinmaku(post, "Jinmaku_Campamento", new Vector3(12.6f, 0f, -125.5f), 90f, 9f, true);
            WarProps.Banner(post, "Nobori_Enemigo_A", new Vector3(6.2f, 0f, z0 + 1.6f), 0f, "TelaRoja", false);
            WarProps.Banner(post, "Nobori_Enemigo_B", new Vector3(-6.2f, 0f, z1 - 1.6f), 180f, "TelaRoja", true);
            for (int s = -1; s <= 1; s += 2)
                S(post, $"Temizuya_Poste_{s}", new Vector3(10f + s * 0.8f, 1.1f, -125.5f), new Vector3(0.14f, 2.2f, 0.14f), "Vigas");
            S(post, "Temizuya_Techo", new Vector3(10f, 2.3f, -125.5f), new Vector3(2.2f, 0.12f, 1.6f), "Tejas");
            S(post, "Temizuya_Pila", new Vector3(10.2f, 0.2f, -124.6f), new Vector3(1.2f, 0.4f, 0.7f), "Piedra", Quaternion.Euler(0f, 10f, 72f));
            GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}.prefab");
            foreach (Vector3 at in new[] { new Vector3(-5.4f, 0f, z0 + 2.2f), new Vector3(5.4f, 0f, z0 + 4.6f), new Vector3(-5.4f, 0f, z1 - 2.2f), new Vector3(5.4f, 0f, z1 - 2.6f) })
                Place(P("Linterna"), post, at, 0f);
            Cherry(post, "Cerezo_Templo_A", new Vector3(11.8f, 0f, -112f), 40f);
            Cherry(post, "Cerezo_Templo_B", new Vector3(-12.6f, 0f, -111.4f), 200f);

            // The garrison: an enemy zone over the yard
            var zoneGo = new GameObject("Zona_Puesto") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(post, false);
            zoneGo.transform.position = PostCenter;
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f * PostHalfWidth + 6f, 6f, 2f * PostHalfDepth + 10f);
            box.center = new Vector3(0f, 3f, 0f);
            var zone = zoneGo.AddComponent<EnemyZone>();
            PlaceEnemy(post, EnemySetup.LightPrefab, "Ligero_A", new Vector3(-4f, 0f, -130f), zone, null);
            PlaceEnemy(post, EnemySetup.LightPrefab, "Ligero_B", new Vector3(4.5f, 0f, -127f), zone, null);
            PlaceEnemy(post, EnemySetup.LightPrefab, "Ligero_C", new Vector3(-2f, 0f, -121f), zone, null);
            PlaceEnemy(post, EnemySetup.HeavyPrefab, "Pesado", new Vector3(2f, 0f, -115f), zone, null);
            PlaceEnemy(post, EnemySetup.ArcherPrefab, "Arquero", archerPost.position, zone, new[] { archerPost });
        }

        // ─── Trees ─────────────────────────────────────────────────────────────────────

        /// <summary>A cherry in bloom: a maple's tree with the pink crown, and its petals fallen round it.</summary>
        private static GameObject Cherry(Transform parent, string name, Vector3 at, float yaw, float scale = 0.85f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Arce_1.prefab");
            GameObject tree = Place(prefab, parent, new Vector3(at.x, Height(at.x, at.z) - 0.05f, at.z), yaw, scale);
            tree.name = name;
            foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++)
                    if (m[i] != null && m[i].name.StartsWith("Arce")) m[i] = Materials["Cerezo"];
                r.sharedMaterials = m;
            }
            Scatter(_petals, 0, at, 3.2f, 70, new Vector3(0.05f, 0.006f, 0.04f), 7 + (int)(at.x * 13f + at.z * 7f));
            return tree;
        }

        private static ForestMeshes.Builder _petals, _ground;

        /// <summary>Small flat pieces (petals, leaves) strewn within <paramref name="radius"/> of <paramref name="at"/>.</summary>
        private static void Scatter(ForestMeshes.Builder b, int sub, Vector3 at, float radius, int count, Vector3 size, int seed)
        {
            if (b == null) return;
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                float x = at.x + Mathf.Cos(a) * d, z = at.z + Mathf.Sin(a) * d;
                b.Box(sub, new Vector3(x, Height(x, z) + 0.045f + (float)rng.NextDouble() * 0.01f, z), size,
                      Quaternion.Euler((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f - 10f));
            }
        }

        /// <summary>Tufts of tall grass (sub 0) or reeds (sub 1): thin blades leaning out of a point.</summary>
        private static void Tufts(int sub, Vector3 at, float radius, int tufts, float height, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < tufts; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = (float)rng.NextDouble() * radius;
                float x = at.x + Mathf.Cos(a) * d, z = at.z + Mathf.Sin(a) * d, y = Mathf.Max(Height(x, z), at.y);
                for (int j = 0; j < 7; j++)
                {
                    float h = height * (0.6f + (float)rng.NextDouble() * 0.6f);
                    Quaternion lean = Quaternion.Euler((float)rng.NextDouble() * 30f - 15f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f - 15f);
                    _ground.Box(sub, new Vector3(x, y, z) + lean * new Vector3(0f, h * 0.5f, 0f), new Vector3(sub == 0 ? 0.04f : 0.03f, h, 0.012f), lean);
                }
            }
        }

        /// <summary>A grove of bamboo: canes 6–9 m high with their leaves at the top, each swaying in the wind (WindSway).</summary>
        private static void Grove(Transform parent, string name, Vector3 center, int canes, int seed)
        {
            var grove = new GameObject(name).transform;
            grove.SetParent(parent, false);
            var rng = new System.Random(seed);
            for (int i = 0; i < canes; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * 2.6f;
                float x = center.x + Mathf.Cos(a) * d, z = center.z + Mathf.Sin(a) * d, h = 6f + (float)rng.NextDouble() * 3f;
                var cane = new GameObject($"Cana_{i}").transform;
                cane.SetParent(grove, false);
                cane.SetPositionAndRotation(new Vector3(x, Height(x, z) - 0.1f, z), Quaternion.Euler((float)rng.NextDouble() * 6f - 3f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 6f - 3f));
                cane.gameObject.AddComponent<WindSway>().Setup(1.6f + (float)rng.NextDouble() * 1.6f, 0.7f + (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble() * 6.28f);
                float r = 0.04f + (float)rng.NextDouble() * 0.03f;
                Moving(Prim(cane, "Tallo", "Cylinder", cane.TransformPoint(new Vector3(0f, h * 0.5f, 0f)), new Vector3(r * 2f, h * 0.5f, r * 2f), cane.rotation, Materials["Bambu"], false));
                for (int j = 0; j < 3; j++)
                {
                    float y = h - 0.9f - j * 1.1f;
                    Moving(Prim(cane, $"Hojas_{j}", "Quad", cane.TransformPoint(new Vector3(0f, y, 0f)), new Vector3(2.2f - j * 0.3f, 1.8f, 1f),
                                cane.rotation * Quaternion.Euler(0f, j * 60f + (float)rng.NextDouble() * 20f, 0f), Materials["BambuHoja"], false));
                }
            }
        }

        private static void Moving(GameObject go) => GameObjectUtility.SetStaticEditorFlags(go, (StaticEditorFlags)0);

        /// <summary>A tree burnt to a black trunk, its branches broken short.</summary>
        private static void BurntTree(Transform parent, string name, Vector3 at, float height, int seed)
        {
            var rng = new System.Random(seed);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            Vector3 foot = new Vector3(at.x, Height(at.x, at.z) - 0.2f, at.z);
            Quaternion lean = Quaternion.Euler((float)rng.NextDouble() * 8f - 4f, 0f, (float)rng.NextDouble() * 8f - 4f);
            Prim(t, "Tronco", "Cylinder", foot + lean * new Vector3(0f, height * 0.5f, 0f), new Vector3(0.45f, height * 0.5f, 0.45f), lean, _s["Carbon"]);
            for (int k = 0; k < 4; k++)
            {
                Quaternion turn = lean * Quaternion.Euler(0f, k * 95f + (float)rng.NextDouble() * 30f, 50f + (float)rng.NextDouble() * 25f);
                float l = 0.8f + (float)rng.NextDouble() * 1.2f;
                Vector3 from = foot + lean * new Vector3(0f, height * (0.45f + k * 0.13f), 0f);
                Prim(t, $"Rama_{k}", "Cylinder", from + turn * new Vector3(0f, l * 0.5f, 0f), new Vector3(0.1f, l * 0.5f, 0.1f), turn, _s["Carbon"]);
            }
        }

        // ─── The countryside ──────────────────────────────────────────────────────────

        /// <summary>
        /// What the fields tell (Axel's list): the scarecrows, one in a peasant's clothes; the small bridges over the channel, one
        /// fallen in; the tools left on a dike, the baskets; the water mill still turning; a peasant's house still standing among
        /// the paddies and a burnt barn with its thatch fallen and a basket of rice by it; the enemy's banner caught in the rice;
        /// clothes left on the dikes; the bamboo groves at the hills' foot, cherry trees, maples with their leaves heaped, burnt
        /// trees, tall grass in the ruins and reeds along the channels, two ponds, and the low mist over the paddies.
        /// </summary>
        private static void BuildCountryside(Transform root)
        {
            var land = new GameObject("Campo").transform;
            land.SetParent(root, false);
            _ground = new ForestMeshes.Builder(2);
            var leaves = new ForestMeshes.Builder(1);

            Scarecrow(land, "Kakashi_Campesino", G(-14f, -167.5f), 100f, true);
            Scarecrow(land, "Kakashi_A", G(15f, -148f), -70f, false);
            Scarecrow(land, "Kakashi_B", G(-29f, -92f) + Vector3.up * OuterLift, 60f, false);

            SmallBridge(land, "Puente_Canal_A", -1f, -170.8f, false);
            SmallBridge(land, "Puente_Canal_B", 1f, -150.8f, true);   // partly fallen into the channel
            SmallBridge(land, "Puente_Canal_C", -1f, -86.8f, false);

            // tools on a dike, a basket, clothes left behind
            Vector3 c0 = CampPosition;
            S(land, "Kuwa_Mango", G(c0.x + 3.6f, c0.z - 5.2f) + Vector3.up * 0.03f, new Vector3(0.05f, 0.05f, 1.3f), "Vigas", Quaternion.Euler(4f, 30f, 0f));
            S(land, "Kuwa_Hoja", G(c0.x + 3.9f, c0.z - 4.6f) + Vector3.up * 0.02f, new Vector3(0.22f, 0.03f, 0.2f), "Hierro", Quaternion.Euler(0f, 30f, 0f));
            S(land, "Kama", G(c0.x + 2.8f, c0.z - 5.4f) + Vector3.up * 0.02f, new Vector3(0.04f, 0.03f, 0.45f), "Vigas", Quaternion.Euler(0f, -50f, 0f));
            Basket(land, "Cesta_Dique", G(c0.x + 4.6f, c0.z - 5.6f) + Vector3.up * 0.18f, false);
            S(land, "Ropa_A", G(c0.x + 5.2f, c0.z - 3.8f) + Vector3.up * 0.02f, new Vector3(0.9f, 0.02f, 0.6f), "Tela", Quaternion.Euler(0f, 25f, 0f));
            S(land, "Ropa_B", G(7.6f, -104.6f) + Vector3.up * 0.2f, new Vector3(0.7f, 0.02f, 1.1f), "Tela", Quaternion.Euler(0f, -40f, 3f));
            S(land, "Ropa_C", G(-15f, -187.2f) + Vector3.up * 0.02f, new Vector3(1f, 0.02f, 0.5f), "TelaRoja", Quaternion.Euler(0f, 70f, 0f));
            WarProps.Banner(land, "Estandarte_Enemigo_Arrozal", G(13.5f, -99f), 200f, "TelaRoja", true, 66f);

            Mill(land);

            // a peasant's house still standing among the paddies, its basket and its maple
            AsentamientoLevelBuilder.House(land, "Casa_Campesina", G(FarmhousePosition.x, FarmhousePosition.z), 6.5f, 5.5f, 3.2f, "MaderaVieja", false, true, false, _s, wrecked: false);
            Basket(land, "Cesta_Casa", G(FarmhousePosition.x - 4f, FarmhousePosition.z - 1.5f) + Vector3.up * 0.18f, true);
            // the burnt barn, its thatch fallen, its shoji broken, a basket of rice by it (left as they ran)
            Vector3 barn = G(-26f, -194f);
            AsentamientoLevelBuilder.House(land, "Granero_Quemado", barn, 6f, 5f, 3f, "Carbon", true, true, false, _s);
            S(land, "Granero_Paja_A", barn + new Vector3(1.2f, 0.7f, 0.3f), new Vector3(3.6f, 0.25f, 4.6f), "Paja", Quaternion.Euler(4f, 8f, 24f));
            S(land, "Granero_Paja_B", barn + new Vector3(-2.6f, 0.4f, -1.6f), new Vector3(2.6f, 0.2f, 2.4f), "Paja", Quaternion.Euler(-10f, 30f, -18f));
            S(land, "Granero_Shoji_Roto", barn + new Vector3(3.8f, 0.04f, -1.2f), new Vector3(0.9f, 0.04f, 1.7f), "Shoji", Quaternion.Euler(0f, 35f, 0f));
            Basket(land, "Cesta_Arroz_Granero", barn + new Vector3(4f, 0.18f, 1.4f), true);
            FireEffects.Fire(land, "Fuego_Granero", barn + new Vector3(-0.6f, 0.8f, 0.4f), new Vector3(1.6f, 0.8f, 1.4f));
            Tufts(0, barn, 6f, 26, 0.8f, 61);

            // collapsed stone walls (Axel's list: "muros de piedra derrumbados"): old field walls broken by the raid
            RuinedWall(land, "Muro_Derrumbado_Granero", new Vector2(-21.5f, -199f), new Vector2(-21.5f, -189f), 91);
            RuinedWall(land, "Muro_Derrumbado_Campamento", new Vector2(-20.5f, -153f), new Vector2(-20.5f, -143f), 92);
            RuinedWall(land, "Muro_Derrumbado_Este", new Vector2(23.5f, -76f), new Vector2(33f, -76f), 93);

            // bamboo at the hills' foot, burnt trees, cherries and maples
            Grove(land, "Bambu_A", G(-42f, -176f), 14, 71);
            Grove(land, "Bambu_B", G(42f, -140f), 16, 72);
            Grove(land, "Bambu_C", G(-42f, -118f), 12, 73);
            Grove(land, "Bambu_D", G(42f, -94f), 14, 74);
            Grove(land, "Bambu_E", G(-42f, -78f), 12, 75);
            BurntTree(land, "Arbol_Quemado_A", G(-41f, -150f), 6.5f, 81);
            BurntTree(land, "Arbol_Quemado_B", G(41f, -108f), 5.5f, 82);
            BurntTree(land, "Arbol_Quemado_C", G(-31f, -189f), 5f, 83);
            BurntTree(land, "Arbol_Quemado_D", G(30f, -72f), 6f, 84);
            Cherry(land, "Cerezo_Casa", FarmhousePosition + new Vector3(-4.6f, 0f, 3.6f), 120f);
            var maple = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Arce_0.prefab");
            foreach (Vector3 at in new[] { G(-26f, -171.5f), G(26f, -139.5f), G(-26f, -107.5f), G(26f, -91.5f) })
            {
                Place(maple, land, at - Vector3.up * 0.05f, at.z * 7f % 360f, 0.8f).name = $"Arce_Dique_{(int)-at.z}";
                Scatter(leaves, 0, at, 2.8f, 60, new Vector3(0.07f, 0.006f, 0.06f), (int)-at.z);
            }

            // two ponds with reeds, reeds along the channels, grass at the hills' foot
            foreach ((string name, Vector3 at, float rx, float rz) in new[] { ("Estanque_A", G(-19f, -125f), 2.8f, 1.9f), ("Estanque_B", G(30f, -68.5f), 3.2f, 2.2f) })
            {
                var pond = new GameObject(name);
                pond.transform.SetParent(land, false);
                pond.transform.position = at + Vector3.up * 0.035f;
                pond.AddComponent<MeshFilter>().sharedMesh = SaveMesh(Named(ForestMeshes.WaterDisk(rx, rz), $"Campos_{name}"));
                var pr = pond.AddComponent<MeshRenderer>();
                pr.sharedMaterial = Materials["AguaArrozal"];
                pr.shadowCastingMode = ShadowCastingMode.Off;
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 1.05f;
                    Tufts(1, at + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz), 0.6f, 3, 1.3f, k + (int)rx * 10);
                }
            }
            for (float z = PlazaZ1 + 3f; z < FieldZMax; z += 9.5f)
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (ChannelX1 + 0.25f);
                    bool inTemple = z > PostCenter.z - PostHalfDepth - 1f && z < PostCenter.z + PostHalfDepth + 1f;
                    bool inPlot = s > 0 && z > PlotZ0 - 1f && z < PlotZ1 + 1f;
                    if (!inTemple && !inPlot) Tufts(1, new Vector3(x, 0f, z), 0.4f, 2, 1.1f, (int)(-z * 3f) + s);
                }
            for (float z = SouthZ + 6f; z < NorthZ - 4f; z += 7f)
                for (int s = -1; s <= 1; s += 2)
                    Tufts(0, G(s * 40.5f, z), 1.6f, 5, 0.7f, (int)-z + s * 1000);

            Build(land, "Hierba_Juncos", _ground, new[] { Materials["Hierba"], Materials["Junco"] }, false);
            Build(land, "Hojas_Arce", leaves, new[] { Materials["HojaArce"] }, false);
            _ground = null;

            // the low mist over the paddies
            var blend = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            if (blend != null)
                foreach (Vector3 at in new[] { new Vector3(-22f, 0.6f, -168f), new Vector3(22f, 0.6f, -150f), new Vector3(-22f, 0.6f, -100f), new Vector3(22f, 0.6f, -88f) })
                    Mist(land, $"Niebla_{(at.x < 0 ? "Oeste" : "Este")}_{(int)-at.z}", at, blend);
        }

        private static Mesh Named(Mesh m, string name) { m.name = name; return m; }

        /// <summary>
        /// A dry-stone field wall from <paramref name="a"/> to <paramref name="b"/> (x, z), collapsed: courses of stones standing
        /// in stretches, broken down to its footing in others, its stones fallen out beside it. Scenery, no colliders.
        /// </summary>
        private static void RuinedWall(Transform parent, string name, Vector2 a, Vector2 b, int seed)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            var rng = new System.Random(seed);
            Vector3 A = new Vector3(a.x, 0f, a.y), B = new Vector3(b.x, 0f, b.y), dir = (B - A).normalized, across = Vector3.Cross(Vector3.up, dir);
            float length = Vector3.Distance(A, B);
            Quaternion turn = Quaternion.LookRotation(dir, Vector3.up);
            int k = 0;
            for (float d = 0.3f; d < length; d += 0.55f)
            {
                // how high it still stands here: whole (4 courses), half, or only its footing
                float h = Mathf.PerlinNoise(seed * 0.37f, d * 0.35f);
                int courses = h > 0.62f ? 4 : h > 0.42f ? 2 : 1;
                for (int c = 0; c < courses; c++)
                {
                    Vector3 p = A + dir * (d + (c % 2) * 0.27f) + across * ((float)rng.NextDouble() - 0.5f) * 0.06f;
                    p.y = Height(p.x, p.z) + 0.16f + c * 0.3f;
                    S(g, $"Piedra_{k++}", p, new Vector3(0.6f, 0.3f, 0.5f + (float)rng.NextDouble() * 0.12f) * (0.9f + (float)rng.NextDouble() * 0.2f), "Piedra",
                      turn * Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 8f, ((float)rng.NextDouble() - 0.5f) * 12f, ((float)rng.NextDouble() - 0.5f) * 8f), shadows: true);
                }
                if (courses < 4 && rng.NextDouble() < 0.7)
                {
                    // the stones that fell out of it lie beside it
                    Vector3 f = A + dir * d + across * ((rng.NextDouble() < 0.5 ? -1f : 1f) * (0.6f + (float)rng.NextDouble() * 0.9f));
                    f.y = Height(f.x, f.z) + 0.12f;
                    S(g, $"Piedra_Caida_{k++}", f, new Vector3(0.55f, 0.28f, 0.48f), "Piedra",
                      Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f));
                }
            }
            Tufts(0, (A + B) * 0.5f, length * 0.4f, 10, 0.7f, seed);
        }

        private static void Build(Transform parent, string name, ForestMeshes.Builder b, Material[] materials, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(b.Build($"Campos_{name}"));
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>A scarecrow (kakashi): a post and its arms, a straw body and head under a hat; dressed, in a peasant's clothes.</summary>
        private static void Scarecrow(Transform parent, string name, Vector3 at, float yaw, bool dressed)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Vector3 P(float x, float y, float z) => g.TransformPoint(new Vector3(x, y, z));
            S(g, "Poste", P(0f, 1f, 0f), new Vector3(0.09f, 2f, 0.09f), "Vigas");
            S(g, "Brazos", P(0f, 1.48f, 0f), new Vector3(1.7f, 0.07f, 0.07f), "Vigas", g.rotation);
            S(g, "Cuerpo", P(0f, 1.2f, 0f), new Vector3(0.42f, 0.65f, 0.28f), "Paja", g.rotation);
            S(g, "Cabeza", P(0f, 1.78f, 0f), new Vector3(0.3f, 0.32f, 0.28f), dressed ? "Papel" : "Paja", g.rotation);
            S(g, "Cara", P(0f, 1.8f, 0.145f), new Vector3(0.14f, 0.05f, 0.01f), "Tinta", g.rotation);
            WarProps.Jingasa(g, "Sombrero", P(0f, 1.9f, 0f), yaw, 6f);
            if (!dressed)
            {
                S(g, "Paja_Brazo", P(0.55f, 1.42f, 0f), new Vector3(0.5f, 0.16f, 0.16f), "Paja", g.rotation * Quaternion.Euler(0f, 0f, -12f));
                return;
            }
            S(g, "Kimono", P(0f, 1.18f, 0f), new Vector3(0.56f, 0.78f, 0.34f), "Tela", g.rotation);
            S(g, "Mangas", P(0f, 1.45f, 0f), new Vector3(1.25f, 0.26f, 0.3f), "Tela", g.rotation);
            S(g, "Obi", P(0f, 1.02f, 0f), new Vector3(0.58f, 0.1f, 0.36f), "Cuerda", g.rotation);
            S(g, "Tenugui", P(0.12f, 1.62f, 0.12f), new Vector3(0.36f, 0.06f, 0.3f), "Papel", g.rotation * Quaternion.Euler(0f, 0f, 8f));
        }

        /// <summary>A plank bridge over the channel beside the lane's fence, from the fence to the field's dike; fallen, its far end in the water.</summary>
        private static void SmallBridge(Transform parent, string name, float side, float z, bool fallen)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            float x0 = side * (ChannelX0 - 0.35f), x1 = side * (ChannelX1 + 0.4f), xc = (x0 + x1) * 0.5f, length = Mathf.Abs(x1 - x0);
            Quaternion drop = fallen ? Quaternion.Euler(0f, 0f, side * -9f) : Quaternion.identity;
            for (int k = 0; k < 4; k++)
            {
                bool lost = fallen && k == 2;
                Vector3 c = new Vector3(xc, fallen ? 0.06f : 0.16f, z - 0.45f + k * 0.3f);
                S(g, $"Tabla_{k}", lost ? c + new Vector3(side * 0.9f, -0.1f, 0.8f) : c, new Vector3(length, 0.06f, 0.26f), k % 2 == 0 ? "MaderaVieja" : "Vigas",
                  lost ? Quaternion.Euler(0f, 30f, 0f) : drop, shadows: false);
            }
            for (int d = -1; d <= 1; d += 2)
            {
                S(g, $"Poste_{d}", new Vector3(x1, 0.4f, z + d * 0.55f), new Vector3(0.1f, 0.8f, 0.1f), "Vigas", fallen && d > 0 ? Quaternion.Euler(20f, 0f, side * 25f) : (Quaternion?)null);
                if (!fallen || d < 0) S(g, $"Baranda_{d}", new Vector3(xc, 0.62f, z + d * 0.55f), new Vector3(length, 0.05f, 0.05f), "Vigas", drop);
            }
        }

        /// <summary>A round basket (Unity's cylinder in straw), full of rice or empty.</summary>
        private static void Basket(Transform parent, string name, Vector3 at, bool rice)
        {
            Prim(parent, name, "Cylinder", at, new Vector3(0.55f, 0.18f, 0.55f), Quaternion.identity, _s["Paja"]);
            if (rice) Prim(parent, name + "_Arroz", "Cylinder", at + Vector3.up * 0.17f, new Vector3(0.48f, 0.02f, 0.48f), Quaternion.identity, _s["Arroz"]);
        }

        /// <summary>
        /// The water mill (suisha) that still turns (Axel's list: "un molino de agua que sigue funcionando"): an overshot wheel
        /// on the mill's channel, fed by a flume on trestles, its axle into the small thatched mill house beside it.
        /// </summary>
        private static void Mill(Transform parent)
        {
            var mill = new GameObject("Suisha").transform;
            mill.SetParent(parent, false);
            const float radius = 1.45f;
            Vector3 c = new Vector3(MillPosition.x, radius + 0.1f, MillPosition.z);
            var wheel = new GameObject("Rueda").transform;
            wheel.SetParent(mill, false);
            wheel.SetPositionAndRotation(c, Quaternion.Euler(0f, 90f, 0f));   // its local z (the axle) along x, across the channel
            wheel.gameObject.AddComponent<WaterWheel>();
            const int rim = 14;
            for (int k = 0; k < rim; k++)
            {
                float a = k * 360f / rim, rad = a * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                Quaternion turn = wheel.rotation * Quaternion.Euler(0f, 0f, a);
                Moving(S(wheel, $"Aro_{k}", wheel.TransformPoint(local * radius), new Vector3(0.16f, 2f * Mathf.PI * radius / rim + 0.04f, 0.55f), "MaderaVieja", turn));
                Moving(S(wheel, $"Pala_{k}", wheel.TransformPoint(local * (radius + 0.18f)), new Vector3(0.38f, 0.06f, 0.6f), "Vigas", turn));
                if (k % 2 == 0) Moving(S(wheel, $"Radio_{k}", wheel.TransformPoint(local * radius * 0.5f), new Vector3(radius, 0.1f, 0.1f), "Vigas", turn));
            }
            S(mill, "Eje", c + Vector3.right * 1.6f, new Vector3(3.4f, 0.18f, 0.18f), "Carbon");
            foreach (float x in new[] { MillX0 - 0.15f, MillX1 + 0.15f })
                S(mill, $"Soporte_{x:0.0}", new Vector3(x, c.y * 0.5f, c.z), new Vector3(0.22f, c.y + 0.2f, 0.22f), "Vigas");
            // the flume over the wheel's top, from the north on trestles
            float fy = c.y + radius + 0.35f, fz0 = c.z + 0.4f, fz1 = c.z + 6f;
            S(mill, "Canal_Elevado", new Vector3(c.x, fy, (fz0 + fz1) * 0.5f), new Vector3(0.5f, 0.08f, fz1 - fz0), "MaderaVieja");
            for (int sd = -1; sd <= 1; sd += 2)
                S(mill, $"Canal_Lado_{sd}", new Vector3(c.x + sd * 0.25f, fy + 0.12f, (fz0 + fz1) * 0.5f), new Vector3(0.05f, 0.25f, fz1 - fz0), "MaderaVieja");
            var water = AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials.RiverWater);
            if (water != null) MetricBox.Create(mill, "Canal_Agua", new Vector3(c.x, fy + 0.06f, (fz0 + fz1) * 0.5f), new Vector3(0.4f, 0.02f, fz1 - fz0), Quaternion.identity, water, "Default", false);
            for (float z = fz0 + 1.2f; z < fz1; z += 2f)
                S(mill, $"Caballete_{z:0}", new Vector3(c.x, fy * 0.5f, z), new Vector3(0.7f, fy, 0.14f), "Vigas");
            // the mill house, thatched
            Vector3 h = new Vector3(c.x + 4.4f, 0f, c.z);
            S(mill, "Casa_Molino", h + new Vector3(0f, 1.2f, 0f), new Vector3(3.4f, 2.4f, 2.6f), "MaderaVieja");
            for (int sd = -1; sd <= 1; sd += 2)
                S(mill, $"Casa_Molino_Paja_{sd}", h + new Vector3(0f, 2.75f, sd * 0.75f), new Vector3(4f, 0.25f, 1.9f), "Paja", Quaternion.Euler(sd * 32f, 0f, 0f));
            Basket(mill, "Cesta_Molino", h + new Vector3(-1.2f, 0.18f, -1.9f), true);
        }

        /// <summary>A low drifting mist (large soft particles, slow, faint) over the paddies.</summary>
        private static void Mist(Transform parent, string name, Vector3 at, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.identity);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.maxParticles = 40;
            main.startLifetime = 24f;
            main.startSize = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = 0f;
            main.startColor = new Color(0.78f, 0.82f, 0.86f, 0.09f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = 1.6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 0.4f, 34f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0.02f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ─── The entrance ─────────────────────────────────────────────────────────────

        /// <summary>
        /// (2026-11-21, Axel's list: "entrada del campo de arroz") where the road leaves the settlement's bridge: the clan's
        /// wooden torii, scorched and its top broken, its worn shimenawa; stone lanterns on the earth road; the moss-grown Jizo by
        /// it; west, beyond the fence, an abandoned shrine with a lantern still lit; the guard house of the fields with the
        /// clan's banner, its burnt doors torn off; cherry trees in bloom, their petals on the road.
        /// </summary>
        private static void BuildEntrance(Transform root)
        {
            var gate = new GameObject("Entrada_Campos").transform;
            gate.SetParent(root, false);
            GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}.prefab");
            var torii = P("Torii");
            if (torii != null)
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(torii, gate);
                t.name = "Torii_Campos";
                t.transform.SetPositionAndRotation(G(0.5f, -197.2f), Quaternion.Euler(0f, -14f, 2f));   // leaning, as the raid left it
                t.transform.localScale = Vector3.one * 1.3f;
                Transform tt = t.transform;
                // its kasagi's east end snapped off and fallen beside it, the pillar below it scorched
                S(gate, "Torii_Kasagi_Roto", G(4.8f, -198.8f) + Vector3.up * 0.2f, new Vector3(2.1f, 0.4f, 0.6f), "Laca", Quaternion.Euler(0f, -30f, 12f));
                S(gate, "Torii_Quemadura", tt.TransformPoint(new Vector3(2.6f, 0.9f, 0f)), new Vector3(0.62f, 2.2f, 0.62f), "Carbon", tt.rotation);
                // the shimenawa under the tie beam, sagging, its paper streamers
                for (int k = 0; k < 4; k++)
                {
                    float x0 = -2.4f + k * 1.2f, x1 = x0 + 1.2f, sag = 0.25f * Mathf.Sin((k + 0.5f) / 4f * Mathf.PI);
                    Vector3 a = tt.TransformPoint(new Vector3(x0, 3.15f - 0.25f * Mathf.Sin(k / 4f * Mathf.PI), 0f));
                    Vector3 b = tt.TransformPoint(new Vector3(x1, 3.15f - 0.25f * Mathf.Sin((k + 1) / 4f * Mathf.PI), 0f));
                    S(gate, $"Shimenawa_{k}", (a + b) * 0.5f, new Vector3(Vector3.Distance(a, b) + 0.1f, 0.2f, 0.2f), "Cuerda", Quaternion.LookRotation(b - a) * Quaternion.Euler(0f, 90f, 0f));
                    S(gate, $"Shide_{k}", tt.TransformPoint(new Vector3(x0 + 0.6f, 3.15f - sag - 0.4f, 0f)), new Vector3(0.12f, 0.55f, 0.02f), "Papel", tt.rotation * Quaternion.Euler(0f, 0f, k % 2 == 0 ? 6f : -8f));
                }
            }
            foreach ((float x, float z) in new[] { (-5.6f, -195.5f), (5.6f, -195.5f), (-5.6f, -190.5f) })
                Place(P("Linterna"), gate, G(x, z), 0f);
            // the Jizo, moss-grown, their red bibs
            for (int k = 0; k < 3; k++)
            {
                Vector3 at = G(5.7f, -192.4f + k * 0.75f);
                S(gate, $"Jizo_{k}_Base", at + Vector3.up * 0.1f, new Vector3(0.5f, 0.2f, 0.5f), "Piedra");
                Prim(gate, $"Jizo_{k}_Cuerpo", "Capsule", at + Vector3.up * 0.55f, new Vector3(0.32f, 0.36f, 0.28f), Quaternion.identity, _s["Piedra"]);
                Prim(gate, $"Jizo_{k}_Cabeza", "Sphere", at + Vector3.up * 1.0f, Vector3.one * 0.24f, Quaternion.identity, _s["Piedra"]);
                Prim(gate, $"Jizo_{k}_Musgo", "Sphere", at + new Vector3(0f, 1.07f, -0.02f), new Vector3(0.25f, 0.12f, 0.25f), Quaternion.identity, Materials["Musgo"]);
                S(gate, $"Jizo_{k}_Babero", at + new Vector3(-0.13f, 0.72f, 0f), new Vector3(0.04f, 0.26f, 0.3f), "TelaRoja", Quaternion.Euler(0f, 0f, 10f));
            }
            // the shrine beyond the west fence, abandoned, a lantern before it still lit
            var shrine = P("Santuario");
            if (shrine != null) Place(shrine, gate, G(-10.5f, -184f), -90f, 0.9f).name = "Santuario_Abandonado";
            GameObject lit = Place(P("Linterna"), gate, G(-8.2f, -184f), 0f);
            lit.name = "Linterna_Encendida";
            FireEffects.Light(lit.transform, G(-8.2f, -184f) + Vector3.up * 1.05f, 6f, 1.6f);
            // a second small shrine east of the entrance, its doors burnt, its offerings scattered
            if (shrine != null)
            {
                GameObject small = Place(shrine, gate, G(10.5f, -190f), 200f, 0.6f);
                small.name = "Santuario_Pequeno";
                S(gate, "Santuario_Pequeno_Puerta", G(9.4f, -189.2f) + Vector3.up * 0.03f, new Vector3(0.5f, 0.04f, 0.8f), "Carbon", Quaternion.Euler(0f, 40f, 0f));
                S(gate, "Santuario_Pequeno_Ofrenda", G(9.1f, -190.6f) + Vector3.up * 0.05f, new Vector3(0.2f, 0.1f, 0.2f), "Ceramica", Quaternion.Euler(80f, 15f, 0f));
            }
            // the foreground (Axel's composition: "escombros, piedras, barro, madera quemada y vegetación") by the road's sides
            var rubble = new System.Random(1201);
            for (int k = 0; k < 18; k++)
            {
                float side = k % 2 == 0 ? -1f : 1f, x = side * (3.2f + (float)rubble.NextDouble() * 3f), z = SouthZ + 0.6f + (float)rubble.NextDouble() * 10.5f;
                bool wood = k % 3 == 0;
                S(gate, $"Escombro_{k}", G(x, z) + Vector3.up * (wood ? 0.05f : 0.08f),
                  wood ? new Vector3(0.12f, 0.1f, 0.9f + (float)rubble.NextDouble()) : Vector3.one * (0.18f + (float)rubble.NextDouble() * 0.2f),
                  wood ? "Carbon" : "Piedra", Quaternion.Euler((float)rubble.NextDouble() * 25f, (float)rubble.NextDouble() * 360f, (float)rubble.NextDouble() * 25f), shadows: true);
            }
            foreach ((float x, float z, float w, float d) in new[] { (-3.6f, -198.5f, 2.4f, 1.6f), (4.2f, -193.4f, 1.8f, 2.6f), (-4.4f, -189.6f, 1.6f, 1.2f) })
                S(gate, $"Barro_{x:0}_{-z:0}", G(x, z) + Vector3.up * 0.035f, new Vector3(w, 0.02f, d), "Tierra", Quaternion.Euler(0f, x * 17f, 0f), shadows: false);
            _ground = new ForestMeshes.Builder(2);
            Tufts(0, G(-5.8f, -197f), 0.8f, 4, 0.6f, 1301);
            Tufts(0, G(5.9f, -199f), 0.8f, 4, 0.6f, 1302);
            Build(gate, "Hierba_Entrada", _ground, new[] { Materials["Hierba"], Materials["Junco"] }, false);
            _ground = null;
            Cherry(gate, "Cerezo_Santuario", new Vector3(-12.5f, 0f, -180.8f), 70f);
            Cherry(gate, "Cerezo_Entrada_Oeste", new Vector3(-8.6f, 0f, -191.5f), 10f, 0.95f);
            Cherry(gate, "Cerezo_Entrada_Este", new Vector3(8.8f, 0f, -194.2f), 150f, 0.9f);
            Scatter(_petals, 0, new Vector3(0f, 0f, -193f), 6f, 160, new Vector3(0.05f, 0.006f, 0.04f), 1191);
            Scatter(_petals, 0, new Vector3(1f, 0f, -184f), 3.6f, 60, new Vector3(0.05f, 0.006f, 0.04f), 1192);

            // The guard house of the fields: the clan's banner, its curtain, its burnt doors torn off
            const float hx = -12.5f, hz = -196.6f, hw = 4.6f, hd = 4.2f;
            AsentamientoLevelBuilder.House(gate, "Caseta_Guardia", G(hx, hz), hw, hd, 3f, "MaderaVieja", false, true, false, _s, wrecked: true);
            Solid(gate, "Caseta_Guardia_Solido", G(hx, hz) + Vector3.up * 1.5f, new Vector3(hw, 3f, hd), Quaternion.identity);
            WarProps.Banner(gate, "Estandarte_Clan", G(hx + hw * 0.5f + 1.2f, hz - 1.6f), 90f, "Tela", true, 6f);
            WarProps.Banner(gate, "Nobori_Entrada", G(hx + hw * 0.5f + 1.2f, hz + 1.8f), 90f, "TelaRoja", true);
            WarProps.Jinmaku(gate, "Jinmaku_Caseta", G(hx, hz - hd * 0.5f - 1.4f), 0f, 5f, true);
            S(gate, "Puerta_Quemada_A", G(hx + hw * 0.5f + 0.4f, hz) + new Vector3(0f, 0.9f, 0.4f), new Vector3(0.1f, 1.8f, 0.9f), "Carbon", Quaternion.Euler(0f, 0f, -18f));
            S(gate, "Puerta_Quemada_B", G(hx + 1.2f, hz - hd * 0.5f - 0.6f) + Vector3.up * 0.05f, new Vector3(0.9f, 0.08f, 1.8f), "Itado", Quaternion.Euler(0f, 70f, 0f));
            WarProps.Barrel(gate, "Barril_Caseta", G(hx - hw * 0.5f - 0.6f, hz + 0.8f), 0f, false);
        }

        /// <summary>
        /// (2026-11-20, Axel's list; 2026-11-21 moved off the lane) the raid came this way: carts wrecked by the road and their
        /// load spilled, the rice bales burst at the storehouse, the dead fire where they camped, a war hat, sandals, ropes on
        /// the lane, arrows in the maples on the dikes. Scenery.
        /// </summary>
        private static void BuildWarProps(Transform root)
        {
            var war = new GameObject("Saqueo").transform;
            war.SetParent(root, false);
            WarProps.CartWreck(war, "Carro_Sur", G(-10f, -187.3f), 80f);
            WarProps.RiceBale(war, "Tawara_Carro_A", G(-11.6f, -189.2f), 20f, true);
            WarProps.RiceBale(war, "Tawara_Carro_B", G(-8.4f, -189.6f), 75f, false);
            WarProps.Barrel(war, "Barril_Carro", G(-12.6f, -190.4f), 40f, true);
            WarProps.Crate(war, "Caja_Carro", G(-9.2f, -191f), 15f, true);
            WarProps.Waraji(war, "Waraji_Camino", G(3.1f, -170f), 120f);
            WarProps.RiceBale(war, "Tawara_Almacen_A", G(11f, -173.4f), 10f, true);
            WarProps.RiceBale(war, "Tawara_Almacen_B", G(10.4f, -169.8f), 95f, true);
            WarProps.Crate(war, "Caja_Almacen", G(19.2f, -173.2f), 25f, true);
            WarProps.Barrel(war, "Barril_Almacen", G(19.6f, -170.6f), 0f, false);
            WarProps.Jingasa(war, "Jingasa_Camino", G(3.2f, -152f), 60f, 20f);
            Vector3 c0 = CampPosition;
            WarProps.Campfire(war, "Fogata", G(c0.x, c0.z));
            WarProps.Stool(war, "Shogi", G(c0.x - 1.4f, c0.z + 0.4f), 30f, true);
            WarProps.SakeJar(war, "Kame", G(c0.x + 1.3f, c0.z - 0.3f), 0f, true);
            WarProps.Tent(war, "Tienda_Saqueo", G(c0.x - 4f, c0.z + 3.5f), 20f, true);
            WarProps.Rope(war, "Cuerda", G(3.4f, -147f), 70f);
            WarProps.Banner(war, "Nobori", G(-6.4f, -102f), 160f, "TelaRoja", true, 72f);
            WarProps.CartWreck(war, "Carro_Norte", G(9f, -70.5f), -100f);
            WarProps.Barrel(war, "Barril_Norte", G(7.6f, -73.2f), 0f, false);
            WarProps.RiceBale(war, "Tawara_Norte", G(10.6f, -74f), -30f, true);
            Transform land = root.Find("Campo");
            int arrows = 0;
            if (land != null)
                foreach (Transform t in land)
                {
                    if (!t.name.StartsWith("Arce_Dique")) continue;
                    float s = -Mathf.Sign(t.position.x);
                    WarProps.ArrowInTree(war, $"Flecha_Arbol_{arrows++}", t.gameObject, 1.2f + (arrows % 3) * 0.35f, new Vector3(s, 0f, arrows % 2 == 0 ? 0.25f : -0.2f));
                }
        }
    }
}
