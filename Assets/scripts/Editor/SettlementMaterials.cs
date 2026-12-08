using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The settlement's PBR materials (decision P53): URP Lit with the base colour, the OpenGL normal map and the ambient
    /// occlusion of the ambientCG materials (CC0, Assets/ThirdParty/AmbientCG, fetch_ambientcg.py), tiled for the real size
    /// of each texture: the meshes carry UVs in metres (MetricBox; the ground's UVs too), so the tiling is 1 / metres. The
    /// importer is set here too (the normals as normal maps, the occlusion linear, 1K). Charred wood is the beams' wood,
    /// darkened. Materials in Assets/Art/Asentamiento/Materials, created or updated (GUIDs kept).
    /// Batch check: -executeMethod WarriorWoke.EditorTools.SettlementMaterials.BuildBatch (it exits by itself).
    /// </summary>
    internal static class SettlementMaterials
    {
        private const string Tag = "[Materiales]";
        public const string TextureFolder = "Assets/ThirdParty/AmbientCG";
        public const string MaterialFolder = "Assets/Art/Asentamiento/Materials";
        /// <summary>
        /// (2026-11-21, Axel: "se sigue viendo como una imagen estirada") the ambientCG maps at 2K (1K until then), imported at
        /// full size with 16x anisotropic filtering: the ground and the walls seen at grazing angles stay sharp.
        /// </summary>
        public const string Resolution = "2K-JPG";
        public const int TextureSize = 2048, Aniso = 16;
        /// <summary>
        /// A tileable grey noise (VariationPath, made here) laid over every material as its detail albedo, 4.5 times larger than
        /// the texture: patches of lighter and darker wear across a wall or the ground, so the repeat of the texture is not seen.
        /// </summary>
        public const string VariationPath = "Assets/Art/Asentamiento/Textures/Variacion.png";
        public const float VariationScale = 4.5f;

        /// <summary>
        /// Name → (ambientCG id, metres one texture covers, smoothness, tint, world-projected). Since 2026-11-21 (Axel: every box
        /// showed the same corner of its texture) the earth, rubble, plaster and stone are projected in world space
        /// (WorldMaterials.ShaderName, with its wear noise): the texture runs on across neighbouring boxes. Wood and tiles keep the
        /// metric UVs (their grain and rows follow each box) with the detail variation (Vary).
        /// </summary>
        private static readonly (string Name, string Id, float Metres, float Smoothness, Color Tint, bool World)[] Specs =
        {
            ("Tierra", "Ground103", 2.5f, 0.12f, Color.white, true),
            ("Escombros", "Ground110", 2.1f, 0.10f, Color.white, true),
            ("MaderaVieja", "Planks037A", 2.0f, 0.18f, new Color(0.85f, 0.80f, 0.75f), false),
            ("Vigas", "Wood035", 1.6f, 0.20f, new Color(0.80f, 0.74f, 0.68f), false),
            ("Tejas", "RoofingTiles013A", 2.9f, 0.30f, Color.white, false),
            ("Yeso", "Plaster007", 2.0f, 0.08f, new Color(0.86f, 0.83f, 0.76f), true),
            ("Piedra", "Rock030", 2.0f, 0.15f, Color.white, true),
            ("Carbon", "Wood035", 1.6f, 0.05f, new Color(0.22f, 0.19f, 0.17f), false),
        };

        /// <summary>
        /// The doors' and windows' panels (2026-11-20, Axel: "que las puertas como ventanas aparezcan realmente eso"): name →
        /// (metres one texture covers, smoothness), from oriental_panels.py in PanelFolder (shoji paper in its wooden frame, the
        /// koshi lattice of a window, a door of planks). "Interior" is the dark room seen through an open door (no texture).
        /// </summary>
        private static readonly (string Name, float Metres, float Smoothness)[] Panels =
        {
            ("Shoji", 1f, 0.10f), ("Koshi", 1f, 0.25f), ("Itado", 1f, 0.20f),
        };
        public const string PanelFolder = "Assets/Art/Asentamiento/Textures";

        public static void BuildBatch()
        {
            bool ok = false;
            try { ok = Build() != null && Validate(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>The materials by name (null if a texture is missing).</summary>
        public static Dictionary<string, Material> Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/Asentamiento")) AssetDatabase.CreateFolder("Assets/Art", "Asentamiento");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Art/Asentamiento", "Materials");
            var result = new Dictionary<string, Material>();
            foreach (var spec in Specs)
            {
                Texture2D color = Texture(spec.Id, "Color", TextureImporterType.Default, true);
                Texture2D normal = Texture(spec.Id, "NormalGL", TextureImporterType.NormalMap, false);
                Texture2D occlusion = Texture(spec.Id, "AmbientOcclusion", TextureImporterType.Default, false, optional: true);
                if (color == null || normal == null) { Debug.LogError($"{Tag} Faltan los mapas de {spec.Id}: corre fetch_ambientcg.py."); return null; }
                string path = $"{MaterialFolder}/{spec.Name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.shader = spec.World ? Shader.Find(WorldMaterials.ShaderName) : Shader.Find("Universal Render Pipeline/Lit");
                float tile = 1f / spec.Metres;
                m.SetTexture("_BaseMap", color);
                m.SetTextureScale("_BaseMap", new Vector2(tile, tile));
                m.SetColor("_BaseColor", spec.Tint);
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                if (occlusion != null)
                {
                    m.SetTexture("_OcclusionMap", occlusion);
                    m.SetFloat("_OcclusionStrength", 1f);
                    m.EnableKeyword("_OCCLUSIONMAP");
                }
                m.SetFloat("_Smoothness", spec.Smoothness);
                m.SetFloat("_Metallic", 0f);
                if (!spec.World) Vary(m);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                result[spec.Name] = m;
            }
            foreach (var panel in Panels)
            {
                Texture2D color = Import($"{PanelFolder}/{panel.Name}_Color.png", TextureImporterType.Default, true);
                Texture2D normal = Import($"{PanelFolder}/{panel.Name}_Normal.png", TextureImporterType.NormalMap, false);
                if (color == null || normal == null) { Debug.LogError($"{Tag} Faltan las texturas de {panel.Name}: corre oriental_panels.py."); return null; }
                Material m = Lit(panel.Name);
                m.SetTexture("_BaseMap", color);
                m.SetTextureScale("_BaseMap", Vector2.one / panel.Metres);
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Smoothness", panel.Smoothness);
                m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
                result[panel.Name] = m;
            }
            Material room = Lit("Interior");
            // (the charred wood's texture, almost black: a dark room with its beams barely seen)
            room.SetTexture("_BaseMap", result["Carbon"].GetTexture("_BaseMap"));
            room.SetTextureScale("_BaseMap", result["Carbon"].GetTextureScale("_BaseMap"));
            room.SetColor("_BaseColor", new Color(0.06f, 0.05f, 0.045f));
            room.SetFloat("_Smoothness", 0f);
            EditorUtility.SetDirty(room);
            result["Interior"] = room;
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} {result.Count} materiales en {MaterialFolder}.");
            return result;
        }

        /// <summary>The wear's variation over <paramref name="m"/> (URP Lit's detail albedo, x2: grey 0.5 keeps the colour).</summary>
        public static void Vary(Material m)
        {
            Texture2D noise = Variation();
            if (noise == null) return;
            m.SetTexture("_DetailAlbedoMap", noise);
            // (the detail map's tiling is relative to the base map's UVs in metres: one patch every VariationScale texture repeats)
            Vector2 baseScale = m.GetTextureScale("_BaseMap");
            m.SetTextureScale("_DetailAlbedoMap", baseScale / VariationScale);
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        /// <summary>The tileable grey noise (mean 0.5), made once and imported.</summary>
        private static Texture2D Variation()
        {
            if (!System.IO.File.Exists(VariationPath))
            {
                const int size = 512;
                var rng = new System.Random(2111);
                var values = new float[size * size];
                float amplitude = 1f, total = 0f;
                for (int octave = 0, grid = 4; octave < 5; octave++, grid *= 2, amplitude *= 0.5f)
                {
                    var lattice = new float[grid * grid];
                    for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rng.NextDouble();
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float gx = (float)x * grid / size, gy = (float)y * grid / size;
                            int x0 = (int)gx, y0 = (int)gy, x1 = (x0 + 1) % grid, y1 = (y0 + 1) % grid;
                            float tx = Mathf.SmoothStep(0f, 1f, gx - x0), ty = Mathf.SmoothStep(0f, 1f, gy - y0);
                            float a = Mathf.Lerp(lattice[y0 * grid + x0], lattice[y0 * grid + x1], tx);
                            float b = Mathf.Lerp(lattice[y1 * grid + x0], lattice[y1 * grid + x1], tx);
                            values[y * size + x] += Mathf.Lerp(a, b, ty) * amplitude;
                        }
                    total += amplitude;
                }
                double mean = 0;
                for (int i = 0; i < values.Length; i++) mean += values[i] / total;
                mean /= values.Length;
                var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
                var pixels = new Color32[values.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    // 0.5 around the mean, about ± 0.2 at its extremes
                    float v = 0.5f + (values[i] / total - (float)mean) * 1.1f;
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    pixels[i] = new Color32(b, b, b, 255);
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(VariationPath));
                System.IO.File.WriteAllBytes(VariationPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(VariationPath);
            }
            var importer = AssetImporter.GetAtPath(VariationPath) as TextureImporter;
            if (importer == null) return null;
            if (importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != Aniso || !importer.sRGBTexture)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = Aniso;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(VariationPath);
        }

        /// <summary>A URP Lit material in MaterialFolder, created or loaded (its GUID kept).</summary>
        private static Material Lit(string name)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.enableInstancing = true;
            return m;
        }

        private static Texture2D Import(string path, TextureImporterType type, bool srgb)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            if (importer.textureType != type || importer.sRGBTexture != srgb || importer.maxTextureSize != 512)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D Texture(string id, string map, TextureImporterType type, bool srgb, bool optional = false)
        {
            string path = $"{TextureFolder}/{id}/{id}_{Resolution}_{map}.jpg";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                if (!optional) Debug.LogError($"{Tag} Falta {path}");
                return null;
            }
            if (importer.textureType != type || importer.sRGBTexture != srgb || importer.maxTextureSize != TextureSize || importer.anisoLevel != Aniso)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.maxTextureSize = TextureSize;
                importer.anisoLevel = Aniso;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Each material has its colour and normal map, the normal imported as a normal map.</summary>
        public static bool Validate()
        {
            bool ok = true;
            foreach (var spec in Specs)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{spec.Name}.mat");
                Texture normal = m != null ? m.GetTexture("_BumpMap") : null;
                var importer = normal != null ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter : null;
                bool good = m != null && m.GetTexture("_BaseMap") != null && importer != null && importer.textureType == TextureImporterType.NormalMap;
                if (!good) { Debug.LogError($"{Tag} {spec.Name}: falta un mapa o la normal no es normal map"); ok = false; }
                else Debug.Log($"{Tag} {spec.Name}: {spec.Id}, {spec.Metres} m, oclusión {(m.GetTexture("_OcclusionMap") != null ? "sí" : "no")}");
            }
            return ok;
        }
    }
}
