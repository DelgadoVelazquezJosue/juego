using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The Mobile quality level (Android, arquitectura.md §7.8 phase 2): its own renderer, a copy of the PC one without
    /// the screen-space ambient occlusion, and a lighter pipeline asset (no HDR, hard 1024 px shadows to 25 m in one
    /// cascade, no additional light shadows, render scale 0.8) and lighter Mesh LODs (threshold 4). The PC quality level
    /// is not touched.
    /// Menu: Tools → Warrior Woke → Configurar Calidad Mobile. Safe to run again.
    /// </summary>
    internal static class MobileQuality
    {
        private const string Tag = "[MobileQuality]";
        public const string PipelinePath = "Assets/URPDefaultResources/Mobile.asset";
        public const string RendererPath = "Assets/URPDefaultResources/Mobile_Renderer.asset";
        private const string SourceRendererPath = "Assets/URPDefaultResources/Default_Forward_Renderer.asset";

        private const int ShadowResolution = 1024;
        private const float ShadowDistance = 25f;
        private const float RenderScale = 0.8f;
        private const string LevelName = "Mobile";
        private const float MeshLodThreshold = 4f;

        [MenuItem("Tools/Warrior Woke/Configurar Calidad Mobile")]
        private static void ApplyMenu() => Apply();

        public static bool Apply()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null) { Debug.LogError($"{Tag} No existe {PipelinePath}"); return false; }
            ScriptableRendererData renderer = Renderer();
            if (renderer == null) return false;
            RemoveAmbientOcclusion(renderer);

            var so = new SerializedObject(pipeline);
            SerializedProperty list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            so.FindProperty("m_DefaultRendererIndex").intValue = 0;
            so.FindProperty("m_SoftShadowsSupported").boolValue = false; // read-only in the API
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            pipeline.supportsHDR = false;
            pipeline.renderScale = RenderScale;
            pipeline.mainLightShadowmapResolution = ShadowResolution;
            pipeline.shadowDistance = ShadowDistance;
            pipeline.shadowCascadeCount = 1;
            pipeline.maxAdditionalLightsCount = 1;
            EditorUtility.SetDirty(pipeline);
            SetMeshLodThreshold();
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} Calidad Mobile con {RendererPath} (sin SSAO), sin HDR, sombras de {ShadowResolution} px a {ShadowDistance} m, escala {RenderScale}.");
            return Validate();
        }

        /// <summary>
        /// The Mobile quality level picks lighter Mesh LODs (CharacterMeshLods): the player at the game's camera distance
        /// draws ~80 k triangles instead of 159 k, 0.01 % of the pixels changed in the measured view (2026-12-01).
        /// </summary>
        private static void SetMeshLodThreshold()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = settings.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                if (level.FindPropertyRelative("name").stringValue != LevelName) continue;
                level.FindPropertyRelative("meshLodThreshold").floatValue = MeshLodThreshold;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The Mobile renderer, copied once from the PC renderer so it keeps its rendering path (Forward+).</summary>
        private static ScriptableRendererData Renderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            if (data != null) return data;
            if (!AssetDatabase.CopyAsset(SourceRendererPath, RendererPath)) { Debug.LogError($"{Tag} No se pudo copiar {SourceRendererPath}"); return null; }
            return AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
        }

        private static void RemoveAmbientOcclusion(ScriptableRendererData data)
        {
            var so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            for (int i = features.arraySize - 1; i >= 0; i--)
            {
                if (features.GetArrayElementAtIndex(i).objectReferenceValue is not ScreenSpaceAmbientOcclusion ssao) continue;
                features.DeleteArrayElementAtIndex(i);
                map.DeleteArrayElementAtIndex(i);
                Object.DestroyImmediate(ssao, true);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        /// <summary>A renderer the Mobile quality level uses only (WorldMaterials leaves it without SSAO).</summary>
        public static bool IsMobileRenderer(ScriptableRendererData data) => data != null && AssetDatabase.GetAssetPath(data) == RendererPath;

        public static bool Validate()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            var list = pipeline != null ? field?.GetValue(pipeline) as ScriptableRendererData[] : null;
            bool ok = list != null && list.Length == 1 && IsMobileRenderer(list[0])
                && !list[0].rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion)
                && !pipeline.supportsHDR && pipeline.mainLightShadowmapResolution == ShadowResolution;
            if (!ok) Debug.LogError($"{Tag} {PipelinePath} no usa {RendererPath} sin SSAO o no tiene los ajustes de Mobile");
            return ok;
        }
    }
}
