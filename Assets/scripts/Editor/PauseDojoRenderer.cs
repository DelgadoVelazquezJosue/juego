using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Renders the pause's background (decision P48): a feudal dojo at night (the room of DojoMeshes, shared since
    /// P51 with the playable Dojo), built from code in an empty scene and rendered to Assets/Art/UI/PauseDojo.png. Tatami in rows on the floor, dark wooden pillars, beams and ceiling,
    /// shoji walls lit faintly from outside (moonlight), and the tokonoma at the back with the clan's emblem in gold
    /// leaf under a warm spot, a katana on its stand below it and two paper lanterns (andon) beside it. The camera sits
    /// at kneeling height left of the alcove, so the emblem falls right of centre and the left stays quiet for the
    /// entries. The emblem is original: two crossed katanas inside a ring (no real clan's mon). Textures and materials
    /// live only in memory; the scene is never saved. Menu: Tools → Warrior Woke → Renderizar Dojo de la Pausa. Batch:
    /// -executeMethod WarriorWoke.EditorTools.PauseDojoRenderer.RenderBatch (it exits by itself). MenuArtRenderer.Render
    /// also calls it; then MenuSetup puts the picture in the pause.
    /// </summary>
    internal static class PauseDojoRenderer
    {
        private const string Tag = "[PauseDojo]";

        private static readonly List<Object> Temporary = new List<Object>();
        private static Shader _lit;

        [MenuItem("Tools/Warrior Woke/Renderizar Dojo de la Pausa")]
        private static void RenderMenu() => RenderKeepingScene();

        public static void RenderBatch()
        {
            bool ok = false;
            try { ok = Render(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void RenderKeepingScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning($"{Tag} Sal de Play Mode para renderizar el dojo."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = SceneManager.GetActiveScene().path;
            try { Render(); }
            finally
            {
                if (!string.IsNullOrEmpty(previous) && File.Exists(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }
        }

        /// <summary>Builds the dojo in a new empty scene, renders it to <see cref="MenuSetup.PauseArtPath"/> and leaves the scene unsaved.</summary>
        public static bool Render()
        {
            _lit = Shader.Find("Universal Render Pipeline/Lit");
            if (_lit == null) { Debug.LogError($"{Tag} No se encontró el shader URP Lit"); return false; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // A dim, cool night inside: almost no ambient, a thin dark haze for depth, no sky reflected anywhere
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.030f, 0.034f, 0.042f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.035f;
            RenderSettings.fogColor = new Color(0.010f, 0.014f, 0.020f);

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            int lightLimit = urp != null ? urp.maxAdditionalLightsCount : 0;
            bool ok = false;
            try
            {
                // The PC asset lights each object with 2 additional lights at most: the lanterns, the spot and the moon
                // spill overlap on the back wall, so the shot alone raises it (restored below, never saved)
                if (urp != null) urp.maxAdditionalLightsCount = 8;
                Build();
                Volume();
                Vector3 eye = new Vector3(-1.8f, 1.1f, 0f);
                MenuArtRenderer.Shoot(eye, eye + new Vector3(0f, 0.15f, 8f), 50f, MenuSetup.PauseArtPath, new Color(0.01f, 0.012f, 0.016f), null, warmUp: true);
                ok = true;
            }
            finally
            {
                if (urp != null) urp.maxAdditionalLightsCount = lightLimit;
                foreach (Object o in Temporary) if (o != null) Object.DestroyImmediate(o);
                Temporary.Clear();
            }
            Debug.Log($"{Tag} Dojo de la pausa renderizado: {MenuSetup.PauseArtPath}.");
            return ok;
        }

        // ─── The room ────────────────────────────────────────────────────────────────

        /// <summary>The room of DojoMeshes at night: the shoji lit faintly by the moon, the lanterns and the emblem's spot.</summary>
        private static void Build()
        {
            Texture2D shojiMap = Temp(DojoMeshes.ShojiTexture()), emblemMap;
            var m = new DojoMeshes.Palette
            {
                Tatami = Mat(Temp(DojoMeshes.TatamiTexture()), Color.white, 0.18f),
                Wood = Mat(Temp(DojoMeshes.WoodTexture()), new Color(0.42f, 0.30f, 0.22f), 0.35f),
                DarkWood = Mat(Temp(DojoMeshes.WoodTexture()), new Color(0.20f, 0.14f, 0.10f), 0.30f),
                Lacquer = Mat(null, new Color(0.012f, 0.010f, 0.010f), 0.75f),
                Plaster = Mat(Temp(DojoMeshes.PlasterTexture()), new Color(0.46f, 0.40f, 0.32f), 0.05f),
                Shoji = Mat(shojiMap, Color.white, 0.05f),
                Paper = Mat(null, new Color(0.95f, 0.85f, 0.65f), 0.05f),
                Gold = Mat(emblemMap = Temp(DojoMeshes.EmblemTexture()), new Color(0.93f, 0.78f, 0.30f), 0.55f),
                Wrap = Mat(null, new Color(0.05f, 0.05f, 0.07f), 0.2f),
                Tsuba = Mat(null, new Color(0.35f, 0.28f, 0.12f), 0.6f),
            };
            DojoMeshes.Emit(m.Shoji, shojiMap, new Color(0.30f, 0.38f, 0.52f) * 0.42f);
            DojoMeshes.Emit(m.Paper, null, new Color(1f, 0.62f, 0.30f) * 1.6f);
            DojoMeshes.Emit(m.Gold, emblemMap, new Color(0.93f, 0.78f, 0.30f) * 0.08f);
            DojoMeshes.CutOut(m.Gold);
            DojoMeshes.Room(null, m, night: true);
        }

        /// <summary>The grade of the shot: neutral tonemapping (ACES crushes the dark wood), a soft vignette and a little bloom on the lanterns.</summary>
        private static void Volume()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Temporary.Add(profile);
            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.38f;
            vignette.smoothness.value = 0.55f;
            vignette.color.value = new Color(0f, 0.03f, 0.06f);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.9f;
            bloom.intensity.value = 0.45f;
            bloom.scatter.value = 0.6f;
            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = -12f;
            color.contrast.value = 12f;
            var go = new GameObject("Grade");
            var volume = go.AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = profile;
        }

        // ─── Materials and textures (in memory, destroyed after the shot) ────────────

        private static Material Mat(Texture2D texture, Color tint, float smoothness)
        {
            var m = new Material(_lit);
            Temporary.Add(m);
            if (texture != null) m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        private static Texture2D Temp(Texture2D t)
        {
            Temporary.Add(t);
            return t;
        }
    }
}
