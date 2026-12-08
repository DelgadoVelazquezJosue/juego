using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The game's sky (2026-11-16): sets the sky material every scene uses (ForestLevelBuilder.SkyPath, Cielo.mat, its GUID
    /// kept) to the project's own shader WarriorWoke/Cielo with its look, instead of Unity's Skybox/Procedural. The
    /// EnvironmentStates tint it in play (EnvironmentDirector). Menu: Tools → Warrior Woke → Aplicar Cielo. Batch:
    /// -executeMethod WarriorWoke.EditorTools.SkySetup.ApplyBatch (it exits by itself). ForestLevelBuilder calls it too.
    /// </summary>
    internal static class SkySetup
    {
        public const string ShaderName = "WarriorWoke/Cielo";

        [MenuItem("Tools/Warrior Woke/Aplicar Cielo")]
        private static void ApplyMenu() => Apply();

        public static void ApplyBatch()
        {
            bool ok = false;
            try { ok = Apply() != null; }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>The sky material, created if missing, on the game's shader with its look (the dawn of level 1).</summary>
        public static Material Apply()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Cielo] No se encontró el shader {ShaderName}");
                return null;
            }
            var sky = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            if (sky == null)
            {
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky, ForestLevelBuilder.SkyPath);
            }
            sky.shader = shader;
            sky.SetColor("_SkyTint", new Color(0.55f, 0.56f, 0.58f));
            sky.SetColor("_ZenithColor", new Color(0.20f, 0.34f, 0.58f));
            sky.SetColor("_MidColor", new Color(0.62f, 0.74f, 0.86f));
            sky.SetColor("_HorizonColor", new Color(0.86f, 0.72f, 0.55f));
            sky.SetColor("_GroundColor", new Color(0.04f, 0.05f, 0.05f));
            sky.SetColor("_MountainColor", new Color(0.30f, 0.36f, 0.44f));
            sky.SetFloat("_Exposure", 1.15f);
            sky.SetFloat("_CloudCover", 0.45f);
            // The high range to the north (2026-11-17): over the forest from the settlement, behind the village from the summit
            sky.SetFloat("_RangeHeight", 0.26f);
            sky.SetFloat("_RangeAzimuth", 0f);
            sky.SetFloat("_RangeWidth", 1.1f);
            sky.SetFloat("_SnowLine", 0.72f);
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cielo] {ForestLevelBuilder.SkyPath} usa {ShaderName}.");
            return sky;
        }
    }
}
