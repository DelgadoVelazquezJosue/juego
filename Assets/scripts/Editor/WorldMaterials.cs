using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Realistic surfaces for the levels' generated meshes (2026-11-19, Axel: "the environment looks like a 1997 game").
    /// The forest, the mountain, the fields, the village and the capital painted their meshes with flat colours, and
    /// most of those meshes carry no UVs. Each material listed here moves to WarriorWoke/TriplanarLit with an ambientCG
    /// PBR set (CC0, Assets/ThirdParty/AmbientCG, fetch_ambientcg.py): base colour, OpenGL normal map and occlusion,
    /// projected in world space at the texture's real size. The tint keeps the level's palette: it is the palette
    /// colour divided by the texture's mean colour (in linear), so on average the surface keeps the colour the level
    /// was designed with and gains the texture's detail. The asset (and its GUID) is kept: every scene that uses it
    /// changes without being rebuilt. The level builders call <see cref="Apply"/> after setting their palette, so a
    /// rebuild keeps the textures. Water, lacquer, rope and the settlement (SettlementMaterials, real UVs) stay as
    /// they are, and the foliage belongs to RealisticVegetation (P57). Tools → Warrior Woke → Materiales Realistas, or -executeMethod WarriorWoke.EditorTools.WorldMaterials.ApplyBatch.
    /// </summary>
    internal static class WorldMaterials
    {
        private const string Tag = "[Materiales]";
        public const string ShaderName = "WarriorWoke/TriplanarLit";
        private const string Forest = "Assets/Art/Forest/Materials";
        private const string Mountain = "Assets/Art/Montana/Materials";
        private const string Fields = "Assets/Art/Campos/Materials";
        private const string Village = "Assets/Art/Aldea/Materials";
        private const string Capital = "Assets/Art/Capital/Materials";

        /// <summary>Material → (ambientCG id, metres one texture covers, smoothness, the level's palette colour).</summary>
        public static readonly (string Path, string Id, float Metres, float Smoothness, Color Palette)[] Specs =
        {
            // The forest (and the shared ground of the fields and the mountain)
            (Forest + "/Suelo", "Ground037", 2.1f, 0.05f, new Color(0.27f, 0.29f, 0.15f)),
            (Forest + "/Sendero", "Ground103", 2.5f, 0.05f, new Color(0.30f, 0.26f, 0.18f)),
            (Forest + "/Corteza", "Bark014", 1.2f, 0.10f, new Color(0.16f, 0.12f, 0.09f)),
            (Forest + "/Piedra", "Rock030", 2.4f, 0.15f, new Color(0.34f, 0.35f, 0.31f)),
            (Forest + "/Madera", "Wood035", 1.6f, 0.15f, new Color(0.26f, 0.19f, 0.12f)),
            (Forest + "/MaderaOscura", "Wood035", 1.6f, 0.20f, new Color(0.12f, 0.09f, 0.07f)),
            (Forest + "/Tejado", "RoofingTiles013A", 2.9f, 0.30f, new Color(0.10f, 0.11f, 0.12f)),
            // The mountain
            // (2026-11-28, Axel: "mejores texturas para las montañas") a cliff's rough rock, at a cliff's scale; the pieces the
            // climb goes up (ledges, walls, the block) are broken wooden planks, so they read against the rock
            (Mountain + "/Roca", "Rock028", 4.0f, 0.05f, new Color(0.44f, 0.42f, 0.37f)),
            (Mountain + "/Tablones", "Planks037A", 2.0f, 0.06f, new Color(0.40f, 0.29f, 0.18f)),
            (Mountain + "/Valle", "Grass004", 1.4f, 0.02f, new Color(0.33f, 0.37f, 0.26f)),
            (Mountain + "/Campo", "Grass004", 1.4f, 0.02f, new Color(0.46f, 0.47f, 0.30f)),
            (Mountain + "/Yeso", "Plaster007", 2.0f, 0.05f, new Color(0.62f, 0.58f, 0.50f)),
            (Mountain + "/Carbon", "Wood035", 1.6f, 0.05f, new Color(0.14f, 0.12f, 0.11f)),
            (Mountain + "/Bermellon", "Wood035", 1.6f, 0.10f, new Color(0.42f, 0.10f, 0.07f)),
            // The fields
            (Fields + "/Arrozal", "Grass004", 1.4f, 0.55f, new Color(0.36f, 0.43f, 0.20f)),
            (Fields + "/Yeso", "Plaster007", 2.0f, 0.10f, new Color(0.78f, 0.75f, 0.68f)),
            (Fields + "/Paja", "ThatchedRoof001A", 1.5f, 0.05f, new Color(0.52f, 0.44f, 0.26f)),
            // The village
            (Village + "/Carbon", "Wood035", 1.6f, 0.05f, new Color(0.13f, 0.11f, 0.10f)),
            (Village + "/Ceniza", "Ground110", 2.1f, 0.10f, new Color(0.36f, 0.35f, 0.33f)),
            (Village + "/Bermellon", "Wood035", 1.6f, 0.10f, new Color(0.42f, 0.10f, 0.07f)),
            // The capital
            (Capital + "/Muro", "Rock030", 2.0f, 0.10f, new Color(0.42f, 0.40f, 0.38f)),
        };

        public const string WaterShader = "WarriorWoke/Agua";
        /// <summary>The lake's still water (the forest's) and the settlement's river, which runs east.</summary>
        public const string LakeWater = Forest + "/Agua.mat", RiverWater = "Assets/Art/Asentamiento/Materials/Agua_Rio.mat";

        /// <summary>
        /// The water (2026-11-20, Axel: "mejora el renderizado y texturas del agua"): the lake's material moves to
        /// WarriorWoke/Agua (computed ripples, the lights mirrored, Fresnel), and the river gets its own, with the current and
        /// its foam. False if the shader is missing.
        /// </summary>
        public static bool Water()
        {
            Shader shader = Shader.Find(WaterShader);
            if (shader == null) { Debug.LogError($"{Tag} Falta el shader {WaterShader}"); return false; }
            var lake = AssetDatabase.LoadAssetAtPath<Material>(LakeWater);
            if (lake != null) SetWater(lake, shader, new Color(0.16f, 0.24f, 0.22f, 0.72f), new Color(0.03f, 0.07f, 0.07f, 0.9f), Vector2.zero, 2.6f, 0.55f, 0f);
            var river = AssetDatabase.LoadAssetAtPath<Material>(RiverWater);
            if (river == null && AssetDatabase.IsValidFolder("Assets/Art/Asentamiento/Materials"))
            {
                river = new Material(shader);
                AssetDatabase.CreateAsset(river, RiverWater);
            }
            if (river != null) SetWater(river, shader, new Color(0.17f, 0.25f, 0.24f, 0.78f), new Color(0.03f, 0.06f, 0.07f, 0.93f), new Vector2(2.8f, 0f), 1.8f, 0.9f, 0.25f);
            return true;
        }

        private static void SetWater(Material m, Shader shader, Color shallow, Color deep, Vector2 flow, float scale, float strength, float foam)
        {
            m.shader = shader;
            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_DeepColor", deep);
            m.SetVector("_Flow", new Vector4(flow.x, 0f, flow.y, 0f));
            m.SetFloat("_WaveScale", scale);
            m.SetFloat("_WaveStrength", strength);
            m.SetFloat("_Smoothness", 0.93f);
            m.SetFloat("_Foam", foam);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        [MenuItem("Tools/Warrior Woke/Materiales Realistas")]
        public static void ApplyMenu() => Apply();

        public static void ApplyBatch()
        {
            bool ok = false;
            try { ok = Apply() && Validate(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Moves every listed material that exists to the triplanar shader with its textures. False if a texture is missing.</summary>
        public static bool Apply()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogError($"{Tag} Falta el shader {ShaderName}"); return false; }
            int done = 0;
            foreach (var spec in Specs)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(spec.Path + ".mat");
                if (m == null) continue; // that level is not built
                Texture2D color = Texture(spec.Id, "Color", TextureImporterType.Default, true);
                Texture2D normal = Texture(spec.Id, "NormalGL", TextureImporterType.NormalMap, false);
                Texture2D occlusion = Texture(spec.Id, "AmbientOcclusion", TextureImporterType.Default, false, optional: true);
                if (color == null || normal == null)
                {
                    Debug.LogError($"{Tag} Faltan los mapas de {spec.Id}: corre Assets/ThirdParty/AmbientCG/fetch_ambientcg.py.");
                    return false;
                }
                float cull = m.HasProperty("_Cull") ? m.GetFloat("_Cull") : 2f; // the double-sided roofs stay so
                m.shader = shader;
                m.SetTexture("_BaseMap", color);
                m.SetTextureScale("_BaseMap", Vector2.one / spec.Metres);
                m.SetTextureOffset("_BaseMap", Vector2.zero);
                m.SetColor("_BaseColor", Tint(spec.Palette, MeanLinear(color)));
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.SetTexture("_OcclusionMap", occlusion != null ? occlusion : Texture2D.whiteTexture);
                m.SetFloat("_OcclusionStrength", occlusion != null ? 1f : 0f);
                m.SetFloat("_Smoothness", spec.Smoothness);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Cull", cull);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                done++;
            }
            EnsureAmbientOcclusion();
            if (!Water()) return false;
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} {done} materiales de los niveles con texturas PBR triplanares.");
            return true;
        }

        /// <summary>
        /// URP's screen-space ambient occlusion on the game's renderer: contact shadows where a wall meets the ground,
        /// under the rocks and between the roofs' beams, which the levels lack (no baked lighting, P9). Added once.
        /// The Mobile renderer goes without it (MobileQuality).
        /// </summary>
        private static void EnsureAmbientOcclusion()
        {
            // Every pipeline the game may run with: the default one and each quality level's ("PC" has its own)
            var pipelines = new System.Collections.Generic.HashSet<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset main) pipelines.Add(main);
            for (int q = 0; q < QualitySettings.names.Length; q++)
                if (QualitySettings.GetRenderPipelineAssetAt(q) is UniversalRenderPipelineAsset level) pipelines.Add(level);
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            var renderers = new System.Collections.Generic.HashSet<ScriptableRendererData>();
            foreach (var pipeline in pipelines)
                if (field?.GetValue(pipeline) is ScriptableRendererData[] list) renderers.UnionWith(list);
            foreach (ScriptableRendererData data in renderers)
            {
                if (data == null || MobileQuality.IsMobileRenderer(data) || data.rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion)) continue;
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "OclusionAmbiental";
                AssetDatabase.AddObjectToAsset(ssao, data);
                var so = new SerializedObject(ssao);
                so.FindProperty("m_Settings.Intensity").floatValue = 1.4f;
                so.FindProperty("m_Settings.Radius").floatValue = 0.35f;
                so.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.2f;
                so.FindProperty("m_Settings.Falloff").floatValue = 60f;
                so.ApplyModifiedPropertiesWithoutUndo();
                var dataSo = new SerializedObject(data);
                SerializedProperty features = dataSo.FindProperty("m_RendererFeatures");
                SerializedProperty map = dataSo.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.arraySize++;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                dataSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
                Debug.Log($"{Tag} Oclusión ambiental (SSAO) añadida a {AssetDatabase.GetAssetPath(data)}");
            }
        }

        /// <summary>Every listed material that exists uses the shader, a colour map and a normal map.</summary>
        public static bool Validate()
        {
            bool ok = true;
            foreach (var spec in Specs)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(spec.Path + ".mat");
                if (m == null) continue;
                bool good = m.shader != null && m.shader.name == ShaderName && m.GetTexture("_BaseMap") != null && m.GetTexture("_BumpMap") != null;
                if (!good) { Debug.LogError($"{Tag} {spec.Path}: sin el shader triplanar o sin sus mapas"); ok = false; }
            }
            return ok;
        }

        /// <summary>The tint that brings the texture's mean colour to the palette's (both compared in linear).</summary>
        internal static Color Tint(Color palette, Color meanLinear)
        {
            Color target = palette.linear;
            var t = new Color(Ratio(target.r, meanLinear.r), Ratio(target.g, meanLinear.g), Ratio(target.b, meanLinear.b), 1f);
            return t.gamma;
        }

        private static float Ratio(float target, float mean) => Mathf.Clamp(target / Mathf.Max(mean, 0.01f), 0f, 3f);

        /// <summary>The mean colour of a texture's file, in linear (read from the file: the import is not readable).</summary>
        internal static Color MeanLinear(Texture2D texture)
        {
            var copy = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                copy.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(texture)));
                Color[] pixels = copy.GetPixels();
                double r = 0, g = 0, b = 0;
                int step = Mathf.Max(1, pixels.Length / 65536), n = 0;
                for (int i = 0; i < pixels.Length; i += step, n++)
                {
                    Color c = pixels[i].linear;
                    r += c.r; g += c.g; b += c.b;
                }
                return new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        private static Texture2D Texture(string id, string map, TextureImporterType type, bool srgb, bool optional = false)
        {
            string path = $"{SettlementMaterials.TextureFolder}/{id}/{id}_{SettlementMaterials.Resolution}_{map}.jpg";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                if (!optional) Debug.LogError($"{Tag} Falta {path}");
                return null;
            }
            if (importer.textureType != type || importer.sRGBTexture != srgb || importer.maxTextureSize != SettlementMaterials.TextureSize ||
                importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != SettlementMaterials.Aniso)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.maxTextureSize = SettlementMaterials.TextureSize;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = SettlementMaterials.Aniso; // ground seen at grazing angles stays sharp
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
