using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds the impact effects of the blows (decision P45, ImpactEffects): three particle prefabs in
    /// Assets/Prefabs/VFX, generated from code like the rest of the feedback (FeedbackSetup calls it and wires
    /// them into the GameManager). A blow that lands throws red blood (P50: BloodLight to BloodDark; ImpactEffects
    /// adds drops for a blade) with a dark red mist (an olive dust until 2026-11-28); the palette's Golden Glow #ECD444 is the sparks of a
    /// guard and a parry, and White the parry's flash. Short and small: a handful of particles each.
    /// </summary>
    internal static class ImpactEffectsSetup
    {
        public const string PrefabFolder = "Assets/Prefabs/VFX";
        public const string ArtFolder = "Assets/Art/VFX";
        public const string BodyPath = PrefabFolder + "/Impact_Body.prefab";
        public const string GuardPath = PrefabFolder + "/Impact_Guard.prefab";
        public const string ParryPath = PrefabFolder + "/Impact_Parry.prefab";
        private const string DotPath = ArtFolder + "/SoftDot.png";

        /// <summary>The blood of a blow that lands (P50): bright red to nearly black red.</summary>
        public static readonly Color BloodLight = new Color(0.62f, 0.02f, 0.02f, 0.95f), BloodDark = new Color(0.30f, 0f, 0f, 0.9f);
        private static readonly Color Gold = new Color(0.925f, 0.831f, 0.267f);

        /// <summary>Builds (or rebuilds) the three prefabs; returns them as (body, guard, parry).</summary>
        public static (ParticleSystem body, ParticleSystem guard, ParticleSystem parry) Build()
        {
            Ensure(PrefabFolder);
            Ensure(ArtFolder);
            Texture2D dot = BuildDot();
            Material blend = BuildMaterial("Impact_Blend", dot, additive: false);
            Material add = BuildMaterial("Impact_Additive", dot, additive: true);

            var body = Save(BodyPath, root =>
            {
                // Red blood thrown back toward the attacker, falling, and a faint mist of it. (2026-11-28, Axel: "la sangre de
                // color verde ponla de color rojo") the mist was olive dust and read as green blood: now dark red
                Spatter(root, 14, new Vector2(2f, 4.5f), new Vector2(0.25f, 0.45f), new Vector2(0.025f, 0.06f), 1.2f, 35f,
                        BloodLight, BloodDark, blend, stretched: false);
                Spatter(Child(root, "Polvo"), 4, new Vector2(0.3f, 0.8f), new Vector2(0.3f, 0.4f), new Vector2(0.15f, 0.3f), 0f, 60f,
                        new Color(BloodDark.r, BloodDark.g, BloodDark.b, 0.35f), new Color(BloodDark.r * 0.7f, 0f, 0f, 0.3f), blend, stretched: false);
            });
            var guard = Save(GuardPath, root =>
                Spatter(root, 12, new Vector2(4f, 7f), new Vector2(0.12f, 0.25f), new Vector2(0.015f, 0.03f), 0.6f, 50f,
                        Gold, Color.white, add, stretched: true));
            var parry = Save(ParryPath, root =>
            {
                Spatter(root, 20, new Vector2(5f, 9f), new Vector2(0.15f, 0.3f), new Vector2(0.015f, 0.035f), 0.5f, 70f,
                        Gold, Color.white, add, stretched: true);
                Spatter(Child(root, "Destello"), 1, Vector2.zero, new Vector2(0.08f, 0.08f), new Vector2(0.6f, 0.6f), 0f, 0f,
                        Color.white, Color.white, add, stretched: false);
            });
            return (body, guard, parry);
        }

        // ─── Particles ───────────────────────────────────────────────────────────────

        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        /// <summary>One burst of <paramref name="count"/> particles in a cone along +Z (toward the attacker), fading out.</summary>
        private static void Spatter(GameObject go, int count, Vector2 speed, Vector2 lifetime, Vector2 size, float gravity, float coneAngle,
                                    Color a, Color b, Material material, bool stretched)
        {
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = count * 2;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, count - 2), (short)(count + 2)) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = coneAngle > 0f;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = 0.04f;

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.velocityScale = stretched ? 0.04f : 0f;
            renderer.lengthScale = stretched ? 1f : 2f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static ParticleSystem Save(string path, System.Action<GameObject> build)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            build(root);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<ParticleSystem>();
        }

        // ─── Material and texture ────────────────────────────────────────────────────

        private static Material BuildMaterial(string name, Texture2D dot, bool additive)
        {
            string path = $"{ArtFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", dot);
            mat.SetColor("_BaseColor", Color.white);
            // Transparent: alpha blending for the spatter, additive for the sparks and the flash
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A 64 px soft round dot: the shape of every particle.</summary>
        private static Texture2D BuildDot()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(DotPath);
            if (existing != null) return existing;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            System.IO.File.WriteAllBytes(DotPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(DotPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(DotPath);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(DotPath);
        }

        private static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
