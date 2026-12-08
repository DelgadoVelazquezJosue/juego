using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The fire of every level (Axel, 2026-11-20: "esmérate en el fuego", a realistic fire instead of orange dots). A fire
    /// is four layers of particles and a light:
    ///  - Llamas: tongues of flame from a flipbook (Art/VFX/Fuego_Flipbook.png, 8×8 frames of a flame's life, made by
    ///    Art/VFX/fire_flipbooks.py), additive and blended between frames, rising and bent by turbulence and the wind;
    ///  - Nucleo: the hot glow at their root, low and wide;
    ///  - Brasas: embers stretched by their speed, thrown up and drifting in the turbulence for a few seconds;
    ///  - Humo: dark smoke from a flipbook (Humo_Flipbook.png), alpha blended, growing, turning and drifting downwind;
    ///  - Luz: a warm point light without shadows that flickers (FireFlicker), only on fires of 1.5 m² or more (the
    ///    renderer lights each object with 4 at most).
    /// The rates scale with the fire's area, so a 24 m wall of fire is as dense as a 1 m one. Torch() makes the small
    /// flame of a torch with the same textures. TownDressing.Fire and TownDressing.Torch call them.
    /// </summary>
    internal static class FireEffects
    {
        public const string Folder = ImpactEffectsSetup.ArtFolder;
        public const string FlamePath = Folder + "/Fuego_Flipbook.png", SmokePath = Folder + "/Humo_Flipbook.png", EmberPath = Folder + "/Brasa.png";
        public const int Tiles = 8;
        /// <summary>The smallest fire (m²) that gets a light.</summary>
        public const float LightArea = 1.5f;

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        private static Material Mat(string name)
        {
            if (Mats.TryGetValue(name, out Material cached) && cached != null) return cached;
            Material m = name switch
            {
                "Fuego" => Build("Fuego", FlamePath, additive: true, flipbook: true),
                "Humo" => Build("Humo", SmokePath, additive: false, flipbook: true),
                _ => Build("Brasa", EmberPath, additive: true, flipbook: false),
            };
            Mats[name] = m;
            return m;
        }

        private static Material Build(string name, string texturePath, bool additive, bool flipbook)
        {
            Texture2D tex = Texture(texturePath);
            string path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // Frames blended into each other: no stutter between the 64 frames
            mat.SetFloat("_FlipbookBlending", flipbook ? 1f : 0f);
            if (flipbook) mat.EnableKeyword("_FLIPBOOKBLENDING_ON"); else mat.DisableKeyword("_FLIPBOOKBLENDING_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D Texture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { Debug.LogError($"[Fuego] Falta {path} (Art/VFX/fire_flipbooks.py la genera)."); return null; }
            if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp || importer.sRGBTexture != true)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ─── The fire ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// A fire over a box of <paramref name="spread"/> (world width, height, depth) whose bottom centre is <paramref name="at"/>.
        /// Returns the flames' system (its layers are its children: they play and stop with it).
        /// </summary>
        public static ParticleSystem Fire(Transform parent, string name, Vector3 at, Vector3 spread)
        {
            // The burning surface: its floor, or its face when it is a wall (taller than deep)
            float area = Mathf.Max(spread.x * spread.z, spread.y * Mathf.Max(spread.x, spread.z), 0.3f);
            float scale = Mathf.Clamp(Mathf.Sqrt(Mathf.Min(spread.x, spread.z) + 0.5f), 0.8f, 1.6f); // how tall its tongues grow
            float density = Mathf.Pow(area, 0.8f);

            // The tongues of flame
            ParticleSystem flames = System(parent, name, at, Mat("Fuego"));
            // (2026-11-20, Axel) it burns the player who walks into it: from its root up to where its tongues reach
            float reach = spread.y * 0.5f + 1.2f;
            flames.gameObject.AddComponent<FireHazard>().Configure(at + Vector3.up * (reach * 0.5f - 0.1f), new Vector3(spread.x + 0.5f, reach, spread.z + 0.5f));
            var main = flames.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f * scale, 2.1f * scale);
            // Slow: the flipbook licks up, the particle stays near its root (a fast one leaves it and floats as a drop)
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            main.gravityModifier = -0.1f;
            // Many, overlapping and a little translucent: they merge into one sheet of fire instead of separate tongues
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.9f, 0.85f), new Color(1f, 0.8f, 0.66f, 0.7f));
            Emit(flames, Mathf.Clamp(28f * density, 16f, 360f), 1.3f);
            // Born in the lower half of the burning box (they grow up from it, not float in it)
            Box(flames, new Vector3(spread.x, spread.y * 0.5f, spread.z));
            var flameShape = flames.shape;
            flameShape.position = new Vector3(0f, 0f, spread.y * 0.25f);   // (local z is up)
            Flipbook(flames);
            Fade(flames, new[] { (0f, 0f), (0.06f, 1f), (0.6f, 0.9f), (1f, 0f) }, new Color(1f, 0.78f, 0.6f));
            Grow(flames, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 0.85f));
            Turbulence(flames, 0.45f, 0.9f, 0.7f);
            Wind(flames, 0.1f, 0.3f);

            // The hot glow at their root
            ParticleSystem core = System(flames.transform, "Nucleo", at + Vector3.up * 0.1f, Mat("Brasa"));
            main = core.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f * scale, 2.2f * scale);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startColor = new Color(1f, 0.42f, 0.1f, 0.35f);
            Emit(core, Mathf.Clamp(5f * density, 4f, 80f), 0.7f);
            Box(core, spread);
            Fade(core, new[] { (0f, 0f), (0.3f, 1f), (1f, 0f) }, new Color(1f, 0.3f, 0.06f));

            // The embers, thrown up and drifting
            ParticleSystem embers = System(flames.transform, "Brasas", at + Vector3.up * 0.3f, Mat("Brasa"));
            main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.08f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.6f);
            main.gravityModifier = -0.08f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.55f, 0.15f));
            Emit(embers, Mathf.Clamp(3f * Mathf.Pow(area, 0.6f), 2f, 30f), 3.2f);
            Box(embers, spread);
            Fade(embers, new[] { (0f, 0f), (0.05f, 1f), (0.7f, 0.8f), (1f, 0f) }, new Color(1f, 0.3f, 0.05f));
            Turbulence(embers, 1.4f, 1.3f, 0.9f);
            Wind(embers, 0.2f, 0.5f);
            var r = embers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;

            // The smoke, over the flames
            ParticleSystem smoke = System(flames.transform, "Humo", at + Vector3.up * (1.4f * scale + spread.y), Mat("Humo"));
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f * scale, 3.8f * scale);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0.09f, 0.085f, 0.7f), new Color(0.16f, 0.14f, 0.13f, 0.55f));
            Emit(smoke, Mathf.Clamp(1.4f * Mathf.Pow(area, 0.6f), 1.5f, 14f), 9f);
            Box(smoke, new Vector3(spread.x * 0.8f, 0.2f, spread.z * 0.8f));
            Flipbook(smoke);
            Fade(smoke, new[] { (0f, 0f), (0.12f, 1f), (0.6f, 0.6f), (1f, 0f) }, new Color(0.35f, 0.33f, 0.32f));
            Grow(smoke, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var spin = smoke.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            Turbulence(smoke, 0.35f, 0.25f, 0.3f);
            Wind(smoke, 0.25f, 0.55f);

            // Its light
            if (area >= LightArea)
                Light(flames.transform, at + Vector3.up * (0.9f * scale), Mathf.Clamp(5f + 1.2f * Mathf.Sqrt(area), 6f, 13f), Mathf.Clamp(1.6f + 0.25f * Mathf.Sqrt(area), 1.8f, 3.2f));
            return flames;
        }

        /// <summary>A torch's small flame at <paramref name="at"/>, with a few embers and a thin smoke.</summary>
        public static ParticleSystem Torch(Transform parent, string name, Vector3 at)
        {
            ParticleSystem flame = System(parent, name, at, Mat("Fuego"));
            var main = flame.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            main.gravityModifier = -0.15f;
            Emit(flame, 22f, 0.7f);
            var shape = flame.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;
            Flipbook(flame);
            Fade(flame, new[] { (0f, 0f), (0.08f, 1f), (0.6f, 0.9f), (1f, 0f) }, new Color(1f, 0.75f, 0.55f));
            Grow(flame, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 0.8f));
            Turbulence(flame, 0.15f, 1.2f, 0.8f);
            Wind(flame, 0.05f, 0.15f);

            ParticleSystem embers = System(flame.transform, "Brasas", at, Mat("Brasa"));
            main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new Color(1f, 0.7f, 0.3f);
            Emit(embers, 2.5f, 1.6f);
            Fade(embers, new[] { (0f, 0f), (0.05f, 1f), (1f, 0f) }, new Color(1f, 0.3f, 0.05f));
            Turbulence(embers, 0.8f, 1.5f, 0.9f);
            var r = embers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.5f;

            ParticleSystem smoke = System(flame.transform, "Humo", at + Vector3.up * 0.5f, Mat("Humo"));
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.12f, 0.11f, 0.1f, 0.35f);
            Emit(smoke, 2f, 3.5f);
            Flipbook(smoke);
            Fade(smoke, new[] { (0f, 0f), (0.15f, 1f), (1f, 0f) }, new Color(0.3f, 0.3f, 0.3f));
            Grow(smoke, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            Wind(smoke, 0.15f, 0.3f);
            return flame;
        }

        /// <summary>
        /// A column of smoke rising over a burning house, seen from afar (the flipbook's smoke, big, slow, bent by the wind),
        /// with embers rising in it. Returns the smoke's system (the embers are its child).
        /// </summary>
        public static ParticleSystem SmokeColumn(Transform parent, string name, Vector3 at, float radius = 1.2f)
        {
            ParticleSystem smoke = System(parent, name, at, Mat("Humo"));
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
            main.startSize = new ParticleSystem.MinMaxCurve(3f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.14f, 0.13f, 0.12f, 0.6f), new Color(0.22f, 0.2f, 0.19f, 0.5f));
            Emit(smoke, 3.5f, 13f);
            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = radius;
            Flipbook(smoke);
            Fade(smoke, new[] { (0f, 0f), (0.1f, 1f), (0.55f, 0.65f), (1f, 0f) }, new Color(0.4f, 0.38f, 0.37f));
            Grow(smoke, AnimationCurve.Linear(0f, 0.55f, 1f, 2.6f));
            var spin = smoke.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            Turbulence(smoke, 0.4f, 0.15f, 0.2f);
            Wind(smoke, 0.25f, 0.5f);

            ParticleSystem embers = System(smoke.transform, "Brasas", at, Mat("Brasa"));
            main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.4f), new Color(1f, 0.5f, 0.15f));
            Emit(embers, 6f, 4f);
            shape = embers.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = radius * 1.1f;
            Fade(embers, new[] { (0f, 0f), (0.05f, 1f), (0.7f, 0.8f), (1f, 0f) }, new Color(1f, 0.3f, 0.05f));
            Turbulence(embers, 1.2f, 1f, 0.8f);
            Wind(embers, 0.2f, 0.5f);
            var r = embers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;
            return smoke;
        }

        /// <summary>
        /// (2026-12-02, Axel: "piedras con fuego") a catapult's burning stone of about <paramref name="radius"/> m: flames
        /// wrapped round it, its glow, embers and a trail of smoke left in the air as it flies (world space, so they stay
        /// behind it), and its light. They play while the stone is active (from its landing, where it lies burning). No
        /// FireHazard: it moves (FallingRocks hurts the player it lands on). Returns the flames' system.
        /// </summary>
        public static ParticleSystem Fireball(Transform parent, string name, float radius)
        {
            Vector3 at = parent.position;
            ParticleSystem flames = System(parent, name, at, Mat("Fuego"));
            var main = flames.main;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.3f * radius, 2.4f * radius);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            main.gravityModifier = -0.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.9f, 0.9f), new Color(1f, 0.8f, 0.6f, 0.75f));
            Emit(flames, 46f, 0.65f);
            var shape = flames.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.55f;
            Flipbook(flames);
            Fade(flames, new[] { (0f, 0f), (0.08f, 1f), (0.6f, 0.85f), (1f, 0f) }, new Color(1f, 0.7f, 0.5f));
            Grow(flames, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1f));
            Turbulence(flames, 0.4f, 1.1f, 0.8f);

            ParticleSystem core = System(flames.transform, "Nucleo", at, Mat("Brasa"));
            main = core.main;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.8f * radius, 2.6f * radius);
            main.startSpeed = 0f;
            main.startColor = new Color(1f, 0.45f, 0.12f, 0.5f);
            Emit(core, 14f, 0.45f);
            shape = core.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.3f;
            Fade(core, new[] { (0f, 0f), (0.25f, 1f), (1f, 0f) }, new Color(1f, 0.3f, 0.06f));

            ParticleSystem embers = System(flames.transform, "Brasas", at, Mat("Brasa"));
            main = embers.main;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.55f, 0.15f));
            Emit(embers, 18f, 1.6f);
            shape = embers.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.6f;
            Fade(embers, new[] { (0f, 0f), (0.05f, 1f), (0.7f, 0.8f), (1f, 0f) }, new Color(1f, 0.3f, 0.05f));
            Turbulence(embers, 1f, 1.3f, 0.9f);
            var r = embers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;

            ParticleSystem smoke = System(flames.transform, "Humo", at, Mat("Humo"));
            main = smoke.main;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f * radius, 2f * radius);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0.09f, 0.085f, 0.65f), new Color(0.18f, 0.16f, 0.15f, 0.5f));
            Emit(smoke, 16f, 3.6f);
            shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.4f;
            Flipbook(smoke);
            Fade(smoke, new[] { (0f, 0f), (0.1f, 1f), (0.6f, 0.55f), (1f, 0f) }, new Color(0.35f, 0.33f, 0.32f));
            Grow(smoke, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            Turbulence(smoke, 0.3f, 0.3f, 0.3f);
            Wind(smoke, 0.2f, 0.45f);

            Light light = Light(flames.transform, at, 7f, 3f);
            light.gameObject.name = "Luz_Roca";
            return flames;
        }

        /// <summary>A warm point light without shadows that flickers (FireFlicker).</summary>
        public static Light Light(Transform parent, Vector3 at, float range, float intensity)
        {
            var go = new GameObject("Luz");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.56f, 0.24f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            go.AddComponent<FireFlicker>();
            return light;
        }

        // ─── The parts ────────────────────────────────────────────────────────────────

        private static ParticleSystem System(Transform parent, string name, Vector3 at, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f)); // emitting up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.2f, 0.2f, 0.05f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 1.5f;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend,
            });
            return ps;
        }

        private static void Emit(ParticleSystem ps, float rate, float maxLife)
        {
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var main = ps.main;
            main.maxParticles = Mathf.CeilToInt(rate * maxLife * 1.2f) + 2;
        }

        /// <summary>Emits over the fire's footprint (the box's local y is the world's depth, its z the height).</summary>
        private static void Box(ParticleSystem ps, Vector3 spread)
        {
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Mathf.Max(spread.x, 0.1f), Mathf.Max(spread.z, 0.1f), Mathf.Max(spread.y, 0.05f));
        }

        private static void Flipbook(ParticleSystem ps)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = Tiles;
            sheet.numTilesY = Tiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.04f * Tiles * Tiles);
            sheet.cycleCount = 1;
        }

        /// <summary>The alpha keys (time, alpha) over its life, its colour going from white to <paramref name="end"/>.</summary>
        private static void Fade(ParticleSystem ps, (float t, float a)[] alpha, Color end)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            var keys = new GradientAlphaKey[alpha.Length];
            for (int i = 0; i < alpha.Length; i++) keys[i] = new GradientAlphaKey(alpha[i].a, alpha[i].t);
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 0.35f), new GradientColorKey(end, 1f) }, keys);
            col.color = g;
        }

        private static void Grow(ParticleSystem ps, AnimationCurve curve)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void Turbulence(ParticleSystem ps, float strength, float frequency, float scroll)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = scroll;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.damping = true;
        }

        /// <summary>A wind from the west, bending the fire east (as the settlement's columns of smoke).</summary>
        private static void Wind(ParticleSystem ps, float min, float max)
        {
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = new ParticleSystem.MinMaxCurve(min, max);
            force.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            force.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        }
    }
}
