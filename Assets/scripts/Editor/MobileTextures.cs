using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The textures of the Android build (arquitectura.md §7.8 phase 6): every texture under Assets gets an Android
    /// override in ASTC (6×6; 4×4 for the interface, where blocks would show) capped at 1024 px, or 2048 px for the
    /// characters and the ground, never above its own size. The textures that materials use stream their mipmaps, and
    /// the Mobile quality level turns mipmap streaming on with a budget of <see cref="StreamingBudgetMB"/> MB, so a phone
    /// only loads the mip levels the camera needs. Textures no material uses (the interface, the blood overlay) do not
    /// stream: nothing would ask for their full size. PC keeps its settings: its quality level does not stream and its
    /// import settings do not change. Menu: Tools → Warrior Woke → Configurar Texturas Android. Batch:
    /// -executeMethod WarriorWoke.EditorTools.MobileTextures.ApplyBatch. Safe to run again.
    /// </summary>
    internal static class MobileTextures
    {
        private const string Tag = "[MobileTextures]";
        private const string Platform = "Android";
        public const int DefaultMax = 1024, LargeMax = 2048;
        public const int StreamingBudgetMB = 150;

        /// <summary>Folders whose textures keep up to 2048 px on Android: the characters and the ground.</summary>
        private static readonly string[] LargeFolders =
        {
            "Assets/Characters/",
            "Assets/ThirdParty/Sketchfab/CultMember/",
            "Assets/ThirdParty/Sketchfab/NightHunter/",
            "Assets/ThirdParty/Sketchfab/NinjaRawScan/",
            "Assets/ThirdParty/Sketchfab/Samurai_Xiaoyuyao/",
            "Assets/ThirdParty/Sketchfab/SamuraiCharacter/",
            "Assets/ThirdParty/AmbientCG/Ground",
            "Assets/ThirdParty/AmbientCG/Grass",
        };

        [MenuItem("Tools/Warrior Woke/Configurar Texturas Android")]
        private static void ApplyMenu() => Apply();

        public static void ApplyBatch()
        {
            bool ok = false;
            try { ok = Apply(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Apply()
        {
            HashSet<string> onMaterials = TexturesOnMaterials();
            double before = 0, after = 0;
            int changed = 0, streaming = 0;
            List<string> paths = TexturePaths();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    before += EstimateMB(importer, AndroidSettings(importer));
                    bool stream = onMaterials.Contains(path) && CanStream(importer);
                    if (Configure(importer, path, stream))
                    {
                        importer.SaveAndReimport();
                        changed++;
                    }
                    if (stream) streaming++;
                    after += EstimateMB(importer, importer.GetPlatformTextureSettings(Platform));
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            EnableStreaming();
            Debug.Log($"{Tag} {paths.Count} texturas ({changed} cambiadas), {streaming} con mipmap streaming. Android, estimado con todos los mipmaps: {before:F0} → {after:F0} MB.");
            return Validate();
        }

        /// <summary>Sets the Android override; returns whether anything changed.</summary>
        private static bool Configure(TextureImporter importer, string path, bool stream)
        {
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(Platform);
            bool ui = IsInterface(importer);
            int cap = ui ? importer.maxTextureSize : LargeFolders.Any(path.StartsWith) ? LargeMax : DefaultMax;
            int max = Mathf.Min(importer.maxTextureSize, cap);
            TextureImporterFormat format = ui ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            bool same = android.overridden && android.maxTextureSize == max && android.format == format &&
                        importer.streamingMipmaps == stream;
            if (same) return false;
            android.overridden = true;
            android.maxTextureSize = max;
            android.format = format;
            android.compressionQuality = (int)TextureCompressionQuality.Normal;
            importer.SetPlatformTextureSettings(android);
            importer.streamingMipmaps = stream;
            return true;
        }

        /// <summary>The Android settings as the build would use them (the default ones if not overridden).</summary>
        private static TextureImporterPlatformSettings AndroidSettings(TextureImporter importer)
        {
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(Platform);
            if (!android.overridden) android.maxTextureSize = importer.maxTextureSize;
            return android;
        }

        private static bool IsInterface(TextureImporter importer) =>
            importer.textureType == TextureImporterType.Sprite || importer.textureType == TextureImporterType.GUI ||
            !importer.mipmapEnabled;

        private static bool CanStream(TextureImporter importer) =>
            importer.mipmapEnabled && !IsInterface(importer) &&
            (importer.textureType == TextureImporterType.Default || importer.textureType == TextureImporterType.NormalMap);

        private static List<string> TexturePaths() =>
            AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .Where(p => AssetImporter.GetAtPath(p) is TextureImporter)
                .ToList();

        /// <summary>The textures some material under Assets samples.</summary>
        private static HashSet<string> TexturesOnMaterials()
        {
            var set = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
                foreach (string dependency in AssetDatabase.GetDependencies(AssetDatabase.GUIDToAssetPath(guid), false))
                    if (AssetImporter.GetAtPath(dependency) is TextureImporter) set.Add(dependency);
            return set;
        }

        /// <summary>Video memory of a texture with all its mips on Android (ASTC 6×6 3.56 bits per pixel, 4×4 8).</summary>
        private static double EstimateMB(TextureImporter importer, TextureImporterPlatformSettings android)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            float scale = Mathf.Min(1f, android.maxTextureSize / (float)Mathf.Max(width, height, 1));
            double pixels = width * scale * height * scale * (importer.mipmapEnabled ? 4.0 / 3.0 : 1.0);
            double bits = android.overridden && android.format == TextureImporterFormat.ASTC_4x4 ? 8.0 : 3.56;
            return pixels * bits / 8.0 / (1024.0 * 1024.0);
        }

        /// <summary>The Mobile quality level streams mipmaps (the PC one is left as it is).</summary>
        private static void EnableStreaming()
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            if (asset == null) { Debug.LogError($"{Tag} No se pudo leer QualitySettings.asset"); return; }
            var so = new SerializedObject(asset);
            SerializedProperty mobile = MobileLevel(so);
            if (mobile == null) { Debug.LogError($"{Tag} No hay calidad {MobileQualityLevel.Name}"); return; }
            mobile.FindPropertyRelative("streamingMipmapsActive").boolValue = true;
            mobile.FindPropertyRelative("streamingMipmapsAddAllCameras").boolValue = true;
            mobile.FindPropertyRelative("streamingMipmapsMemoryBudget").floatValue = StreamingBudgetMB;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static SerializedProperty MobileLevel(SerializedObject so)
        {
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                if (level.FindPropertyRelative("name").stringValue == MobileQualityLevel.Name) return level;
            }
            return null;
        }

        public static bool Validate()
        {
            int wrong = 0;
            foreach (string path in TexturePaths())
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(Platform);
                bool large = LargeFolders.Any(path.StartsWith) || IsInterface(importer);
                if (!android.overridden || !android.format.ToString().StartsWith("ASTC") || (!large && android.maxTextureSize > DefaultMax))
                {
                    if (wrong++ < 10) Debug.LogError($"{Tag} {path}: Android {android.format} {android.maxTextureSize} px");
                }
            }
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            SerializedProperty mobile = asset != null ? MobileLevel(new SerializedObject(asset)) : null;
            bool streams = mobile != null && mobile.FindPropertyRelative("streamingMipmapsActive").boolValue;
            if (!streams) Debug.LogError($"{Tag} La calidad {MobileQualityLevel.Name} no tiene mipmap streaming");
            if (wrong > 0) Debug.LogError($"{Tag} {wrong} texturas sin el ajuste de Android");
            return wrong == 0 && streams;
        }
    }
}
