using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Bosque.unity (decision P45): a feudal Japanese forest by a lake, playable, from code
    /// (the project had no environment art for it). Since P51 it is a scenery scene of the journey, loaded additively
    /// by Viaje: it brings no player, camera, sun nor post-processing (Viaje has them; the forest's light is the
    /// Bosque_Atardecer EnvironmentState), only its sky material for the editor's view. South to north: the entrance
    /// (the ChapterStart Cap2_Inicio), a path through a
    /// cedar forest with the parkour route (standard obstacles dressed in wood and stone: a fallen timber, a stone
    /// wall, a beam on posts, a rock block and a stone terrace), a black lacquered torii, and the clearing by the
    /// lake and its guards (two light warriors, a heavy one and an archer; its shrine was removed on 2026-11-23). The lake lies east of the clearing, its shore closed by rocks and an invisible edge. Foreground
    /// rocks and bushes, mid-ground trees and the far rows fading in the fog give the depth. The palette: the
    /// forest in Olive Leaf tones, the shadows and the torii in Ink Black, a low golden sun (Golden Glow) and a
    /// warm haze. Walls of trees and invisible bounds keep the player in; a fall limit below kills. The south and
    /// north bounds open 8 m at x = 0, with flat ground to the edge, to walk on to the Dojo (south) and the Aldea
    /// (north); while that scene does not exist the opening is closed by an invisible gate (Paso_Sur, Paso_Norte).
    /// Since P52 the forest is the second half of level 1 of the GDD: the south opening leads to the Campos, the torii
    /// carries the checkpoint N1_CP2, and past the clearing an escape route (a low vault, a slide bar and a medium vault,
    /// with two archers on platforms shooting from the sides) runs to the north opening, into the gorge of the mountain
    /// (Montana, since 2026-11-16), whose summit holds the level's exit.
    /// Performance: low-poly meshes with two LODs, static batching, GPU instancing, one realtime light and a
    /// reflection probe refreshed once. Regenerating keeps the meshes' and prefabs' GUIDs.
    /// Menu: Tools → Warrior Woke → Construir Bosque. Batch: -executeMethod WarriorWoke.EditorTools.ForestLevelBuilder.BuildBatch
    /// (it exits by itself). Then StorySetup (Viaje) and MenuSetup (pause and Build Settings).
    /// </summary>
    internal static class ForestLevelBuilder
    {
        private const string Tag = "[Bosque]";
        public const string ScenePath = "Assets/Scenes/Bosque.unity";
        public const string RootName = "Bosque", GroundName = "Suelo", RouteName = "Ruta", LakeName = "Lago", ClearingName = "Claro";
        /// <summary>The ChapterStart where chapter 2 begins, at the entrance.</summary>
        public const string StartId = "Cap2_Inicio";
        /// <summary>P52: the checkpoint at the torii and the escape route's points (the level's exit is on the mountain since 2026-11-16).</summary>
        public const string Checkpoint2Id = "N1_CP2", EscapeRouteName = "Ruta_Huida", EscapeName = "Huida";
        /// <summary>The end of the escape, at the north opening, where the mountain's gorge begins.</summary>
        public const float ExitZ = 59f;
        /// <summary>The forest path's EnvironmentZone (2026-11-16): from the south edge to the clearing, under the cedars.</summary>
        public const string ForestZoneName = "Ambiente_Bosque";
        // The escape route past the clearing (front face z, type, material), each facing +Z
        // (2026-11-28, Axel: "tu pinche viga que tienes que deslizarte; elimina todos los obstáculos antes de entrar en la
        // montaña") the escape has no parkour any more: the way out of the clearing runs free to the mountain
        private static readonly (ParkourObstacleType type, float z, string material)[] Escape = { };
        /// <summary>Where the clearing's barricade stands across the way out (z), while its guards live.</summary>
        private const float ClearingBarricadeZ = 39.9f;

        /// <summary>Where the escape's side walls begin (just past the clearing's barricade, 2026-12-02).</summary>
        private const float EscapeWallZ0 = 40.6f;
        /// <summary>Half the width (m) of the openings in the south and north bounds.</summary>
        public const float OpeningHalfWidth = 4f;
        private const string ArtFolder = "Assets/Art/Forest";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string PrefabFolder = "Assets/Prefabs/Forest";
        private const string NavMeshPath = "Assets/Data/Navigation/Bosque_NavMesh.asset";
        public const string SkyPath = MaterialFolder + "/Cielo.mat";

        // Layout (m). The level spans x −HalfWidth…HalfWidth and z −HalfDepth…HalfDepth; north is +Z
        public const float HalfWidth = 70f, HalfDepth = 60f;
        /// <summary>Where the player may be (XZ), for the Bounds test (P54): the whole forest; the gorge of Montana goes on north of z 60.</summary>
        public static readonly Vector2[] PlayArea =
            { new Vector2(-HalfWidth, -HalfDepth), new Vector2(HalfWidth, -HalfDepth), new Vector2(HalfWidth, HalfDepth), new Vector2(-HalfWidth, HalfDepth) };
        public static readonly Vector3 SpawnPosition = new Vector3(0f, 1.2f, -55f);
        private const float PathHalfWidth = 5f, PathEndZ = 8f;
        public static readonly Vector3 ClearingCenter = new Vector3(0f, 0f, 22f);
        private const float ClearingRadius = 17f;
        public static readonly Vector3 LakeCenter = new Vector3(36f, 0f, 22f);
        public const float LakeRadiusX = 15f, LakeRadiusZ = 19f, WaterLevel = -0.35f;
        private const float LakeDepth = -2.2f;
        private static readonly Vector3 ToriiPosition = new Vector3(0f, 0f, 6f);
        /// <summary>The clearing's archer, at its north end (where the shrine stood until 2026-11-23).</summary>
        private static readonly Vector3 ArcherPosition = new Vector3(0f, 0f, 31.8f);
        private const float PlatformHeight = 0.6f;

        // The parkour route along the path (front face z, type); each faces +Z (the way the player comes). (2026-11-28, Axel:
        // "elimina los obstáculos para hacer vault saliendo del arrozal") the low and medium vaults at the forest's entrance are gone
        // (2026-11-28) the slide bar, the block and the ledge are gone too: nothing to vault, slide or climb before the mountain
        private static readonly (ParkourObstacleType type, float z, string material)[] Route = { };
        private const float LedgeDepth = 3f;
        /// <summary>Trees farther than this (m) from the playable ground cast no shadow.</summary>
        private const float ShadowReach = 8f;

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Tools/Warrior Woke/Construir Bosque")]
        private static void BuildMenu() => Build();

        public static void BuildBatch()
        {
            bool ok = false;
            try { ok = Build(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build()
        {
            foreach (string f in new[] { ArtFolder, MeshFolder, MaterialFolder, PrefabFolder, "Assets/Data/Navigation" }) Ensure(f);
            BuildMaterials();
            WorldMaterials.Apply(); // the palette above, with its realistic textures
            Dictionary<string, GameObject> prefabs = BuildPrefabs();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(RootName).transform;
            BuildGround(root);
            BuildLake(root);
            BuildRoute(root);
            BuildClearing(root, prefabs);
            BuildEscape(root);
            Scatter(root, prefabs);
            BuildBounds(root);
            BuildStart(root);
            BuildShade(root);
            BuildSky();
            bool ok = BakeNavMesh(root);
            CameraBlockers.Add(root);   // after the NavMesh: the camera's colliders are not walked on
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log(ok ? $"{Tag} Bosque construido en {ScenePath}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Height and layout ───────────────────────────────────────────────────────

        /// <summary>
        /// Distance (m) from (x, z) to the playable ground (path, clearing, beach and, with <paramref name="north"/>,
        /// the way to the north opening); 0 inside.
        /// </summary>
        private static float PlayableDistance(float x, float z, bool north = true)
        {
            float path = Mathf.Max(Mathf.Abs(x) - PathHalfWidth, 0f) + Mathf.Max(z - PathEndZ - 4f, 0f) + Mathf.Max(-HalfDepth - z, 0f);
            float clearing = Mathf.Max(new Vector2(x - ClearingCenter.x, z - ClearingCenter.z).magnitude - ClearingRadius, 0f);
            float beach = Mathf.Max(Mathf.Abs(z - LakeCenter.z) - 10f, 0f) + Mathf.Max(-x, 0f) + Mathf.Max(x - (LakeCenter.x - LakeRadiusX), 0f);
            float playable = Mathf.Min(path, Mathf.Min(clearing, beach));
            return north ? Mathf.Min(playable, NorthWay(x, z)) : playable;
        }

        /// <summary>Distance (m) from (x, z) to the way on to the Aldea (P51), from the clearing to the north opening.</summary>
        private static float NorthWay(float x, float z)
        {
            return Mathf.Max(Mathf.Abs(x) - OpeningHalfWidth, 0f) + Mathf.Max(ClearingCenter.z - z, 0f);
        }

        /// <summary>The lake's ellipse measure at (x, z): 1 on the shore line, below 1 inside.</summary>
        private static float LakeMeasure(float x, float z)
        {
            float dx = (x - LakeCenter.x) / LakeRadiusX, dz = (z - LakeCenter.z) / LakeRadiusZ;
            return dx * dx + dz * dz;
        }

        internal static float Height(float x, float z)
        {
            float n = (Mathf.PerlinNoise(x * 0.035f + 31f, z * 0.035f + 77f) - 0.5f) * 3.2f +
                      (Mathf.PerlinNoise(x * 0.12f + 5f, z * 0.12f + 9f) - 0.5f) * 0.6f;
            // The edges of the level rise a little: the forest closes around the playable ground
            float edge = Mathf.Max(Mathf.Abs(x) - (HalfWidth - 15f), 0f) * 0.12f + Mathf.Max(Mathf.Abs(z) - (HalfDepth - 12f), 0f) * 0.12f;
            float h = (n + edge) * Mathf.SmoothStep(0f, 1f, PlayableDistance(x, z) / 7f);
            // (2026-11-28, Axel: "al final de los arrozales empieza el camino y se rompe con la carretera") where the rice
            // fields' road comes in, the south edge does not rise: flat with the fields' ground at the seam (a hair under
            // it where the two grounds overlap, so the fields' ground shows), rising over the first 6 m of the forest
            float road = Mathf.SmoothStep(0f, 1f, (16f - Mathf.Abs(x)) / 6f);
            h = Mathf.Lerp(h, z < -HalfDepth ? -0.02f : h * Mathf.SmoothStep(0f, 1f, (z + HalfDepth) / 6f), road);
            // (2026-12-02, Axel: "faltan pedazos de suelo saliendo del arrozal") off the road the two grounds met up to 6 m
            // apart at the seam, and under the higher one's edge the sky showed: where they overlap the forest's lies a hair
            // under the fields' own, and over its first 12 m it climbs from there to its own height (the hills too, to x ±72)
            float seam = CamposLevelBuilder.Height(Mathf.Clamp(x, -65f, 65f), Mathf.Min(z, CamposLevelBuilder.NorthZ + 2f)) - 0.02f;
            h = Mathf.Lerp(seam, h, Mathf.Max(Mathf.SmoothStep(0f, 1f, (z - CamposLevelBuilder.NorthZ - 2f) / 12f), Mathf.SmoothStep(0f, 1f, (Mathf.Abs(x) - 65f) / 7f)));
            float lake = LakeMeasure(x, z);
            // Around the lake the ground never dips under the water (the surface reaches a little past the shore)
            if (lake < 1.8f) h = Mathf.Max(h, WaterLevel + 0.25f);
            if (lake < 1f) h = Mathf.Lerp(h, LakeDepth, Mathf.SmoothStep(0f, 1f, (1f - lake) / 0.35f));
            return h;
        }

        // ─── Materials ───────────────────────────────────────────────────────────────

        private static void BuildMaterials()
        {
            Texture2D groundTex = GroundTexture();
            // Moss and earth do not mirror the sky: no environment reflection nor highlights (against a low sun the
            // flat clearing turned white by Fresnel)
            Matte(Mat("Suelo", new Color(0.9f, 0.9f, 0.9f), 0f, groundTex));
            Matte(Mat("Sendero", new Color(0.30f, 0.26f, 0.18f), 0f));
            Mat("Corteza", new Color(0.13f, 0.10f, 0.08f), 0.1f);
            Mat("Cedro", new Color(0.16f, 0.22f, 0.07f), 0.05f);
            Mat("Arce", new Color(0.33f, 0.39f, 0.12f), 0.05f);        // Olive Leaf, slightly darker
            Mat("ArceDorado", new Color(0.62f, 0.52f, 0.17f), 0.05f);  // Golden Glow in the shade of the leaves
            Mat("Arbusto", new Color(0.24f, 0.29f, 0.09f), 0.05f);
            Mat("Piedra", new Color(0.34f, 0.35f, 0.31f), 0.15f);
            Mat("Madera", new Color(0.26f, 0.19f, 0.12f), 0.15f);
            Mat("MaderaOscura", new Color(0.12f, 0.09f, 0.07f), 0.2f);
            Mat("Laca", new Color(0.03f, 0.035f, 0.04f), 0.55f);       // the torii: Ink Black lacquer
            Mat("Tejado", new Color(0.10f, 0.11f, 0.12f), 0.3f, doubleSided: true);
            // Its own light grey olive: the scene has no baked lighting, so there is no sky reflection to brighten it
            Material water = Mat("Agua", new Color(0.32f, 0.37f, 0.33f, 0.9f), 0.93f);
            water.SetFloat("_Surface", 1f);
            water.SetFloat("_Blend", 0f);
            water.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            water.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            water.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            water.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            water.SetFloat("_ZWrite", 0f);
            water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            water.renderQueue = (int)RenderQueue.Transparent;
            water.SetShaderPassEnabled("DepthOnly", false);
            water.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(water);
        }

        private static void Matte(Material mat)
        {
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(mat);
        }

        private static Material Mat(string name, Color color, float smoothness, Texture2D tex = null, bool doubleSided = false)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            Materials[name] = mat;
            return mat;
        }

        /// <summary>Moss and earth: two Olive tones and earthy specks, tiling every 8 m.</summary>
        private static Texture2D GroundTexture()
        {
            string path = ArtFolder + "/Suelo.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color moss = new Color(0.24f, 0.28f, 0.11f), moss2 = new Color(0.31f, 0.35f, 0.13f), earth = new Color(0.33f, 0.28f, 0.18f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    // Tileable noise: sampled on a torus
                    float n = Tile(u, v, 4f), m = Tile(u + 0.37f, v + 0.11f, 16f);
                    Color c = Color.Lerp(moss, moss2, n);
                    c = Color.Lerp(c, earth, Mathf.SmoothStep(0.55f, 0.8f, m) * 0.7f);
                    tex.SetPixel(x, y, c);
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Tile(float u, float v, float freq)
        {
            float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f, r = freq / (Mathf.PI * 2f);
            return Mathf.PerlinNoise(Mathf.Cos(a) * r + Mathf.Sin(b) * r * 0.7f + 10f, Mathf.Sin(a) * r + Mathf.Cos(b) * r * 0.7f + 20f);
        }

        // ─── Prefabs ─────────────────────────────────────────────────────────────────

        private static Dictionary<string, GameObject> BuildPrefabs()
        {
            var p = new Dictionary<string, GameObject>();
            for (int i = 0; i < 3; i++)
            {
                p["Cedro_" + i] = Tree("Cedro_" + i, RealisticVegetation.Cedar(i, false), RealisticVegetation.Cedar(i, true), "Cedro");
                p["Arce_" + i] = Tree("Arce_" + i, RealisticVegetation.Maple(i, false), RealisticVegetation.Maple(i, true), i == 2 ? "ArceDorado" : "Arce");
            }
            for (int i = 0; i < 4; i++) p["Roca_" + i] = Rock(i);
            for (int i = 0; i < 2; i++) p["Arbusto_" + i] = Decor("Arbusto_" + i, RealisticVegetation.Bush(i), new[] { "Arbusto" });
            p["Torii"] = Solid("Torii", ForestMeshes.Torii(), new[] { "Laca" }, convex: false);
            p["Santuario"] = Solid("Santuario", ForestMeshes.Shrine(PlatformHeight), new[] { "Piedra", "MaderaOscura", "Tejado" }, convex: false);
            p["Linterna"] = Solid("Linterna", ForestMeshes.Lantern(), new[] { "Piedra" }, convex: true);
            RealisticVegetation.Apply(); // the foliage materials, and the rocks' scans over their lumps (P57)
            return p;
        }

        internal static Mesh SaveMesh(Mesh mesh)
        {
            string path = $"{MeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); // keeps the GUID, so prefabs and scenes keep their links
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static Material[] Mats(string[] names) => System.Array.ConvertAll(names, n => Materials[n]);

        /// <summary>
        /// A tree: two LODs (bark and foliage) and a trunk collider on Ground; the crown has no collider. Once its prefab
        /// exists only its meshes are refreshed (same assets, same GUIDs), as with the rocks: TreeImpostors adds a third,
        /// far LOD to the prefab in place, and saving a new root over it would drop it and give LOD0 and LOD1 new IDs.
        /// </summary>
        private static GameObject Tree(string name, Mesh high, Mesh low, string foliage)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");
            if (existing != null)
            {
                SaveMesh(high);
                SaveMesh(low);
                return existing;
            }
            var root = new GameObject(name);
            var lods = new LOD[2];
            for (int i = 0; i < 2; i++)
            {
                var child = new GameObject(i == 0 ? "LOD0" : "LOD1");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = SaveMesh(i == 0 ? high : low);
                var r = child.AddComponent<MeshRenderer>();
                r.sharedMaterials = Mats(new[] { "Corteza", foliage });
                r.shadowCastingMode = i == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                lods[i] = new LOD(i == 0 ? 0.2f : 0.015f, new Renderer[] { r });
            }
            root.AddComponent<LODGroup>().SetLODs(lods);
            var trunk = new GameObject("Tronco");
            trunk.layer = LayerMask.NameToLayer("Ground");
            trunk.transform.SetParent(root.transform, false);
            var capsule = trunk.AddComponent<CapsuleCollider>();
            capsule.radius = 0.4f;
            capsule.height = 4f;
            capsule.center = new Vector3(0f, 2f, 0f);
            return SavePrefab(root, name);
        }

        /// <summary>
        /// A rock. Once its prefab exists only its lump mesh is refreshed (same asset, same GUID): RealisticVegetation.Apply
        /// turns the prefab into the scan with its LODs in place, while saving a new root over it would give its LOD children
        /// and its LODGroup new IDs, and the rocks placed in Aldea, Asentamiento and Campos point to those IDs.
        /// </summary>
        private static GameObject Rock(int variant)
        {
            string name = "Roca_" + variant;
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");
            if (existing == null) return Solid(name, ForestMeshes.Rock(variant), new[] { "Piedra" }, convex: true);
            SaveMesh(ForestMeshes.Rock(variant));
            return existing;
        }

        /// <summary>A solid piece on Ground (new rocks, lantern, torii, shrine): the mesh is its collider.</summary>
        private static GameObject Solid(string name, Mesh mesh, string[] materials, bool convex)
        {
            var root = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
            Mesh m = SaveMesh(mesh);
            root.AddComponent<MeshFilter>().sharedMesh = m;
            root.AddComponent<MeshRenderer>().sharedMaterials = Mats(materials);
            var col = root.AddComponent<MeshCollider>();
            col.sharedMesh = m;
            col.convex = convex;
            return SavePrefab(root, name);
        }

        /// <summary>Decoration the body passes through (bushes): no collider, no shadow.</summary>
        private static GameObject Decor(string name, Mesh mesh, string[] materials)
        {
            var root = new GameObject(name);
            root.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
            var r = root.AddComponent<MeshRenderer>();
            r.sharedMaterials = Mats(materials);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return SavePrefab(root, name);
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector3 position, float yaw, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(go));
            return go;
        }

        // ─── Ground, path and lake ───────────────────────────────────────────────────

        private static void BuildGround(Transform root)
        {
            var go = new GameObject(GroundName) { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(root, false);
            Mesh mesh = SaveMesh(ForestMeshes.HeightField(2f * HalfWidth + 10f, 2f * HalfDepth + 10f, 1f, Height));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Materials["Suelo"];
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            // The path: an earth ribbon from the entrance to the clearing (the walkable floor is the ground under it)
            // (2026-11-28) it starts where the rice fields' road ends (CamposLevelBuilder: z = -60, 6 m wide) and narrows over
            // its first 10 m to the forest's 4.2 m: no gap of grass between the two
            var points = new List<Vector3> { new Vector3(0f, 0f, -HalfDepth), new Vector3(0f, 0f, -HalfDepth + 10f), new Vector3(0f, 0f, PathEndZ), ClearingCenter + new Vector3(0f, 0f, -6f) };
            var widths = new List<float> { CamposLevelBuilder.RoadWidth, 4.2f, 4.2f, 4.2f };
            var path = new GameObject("Sendero");
            path.transform.SetParent(go.transform, false);
            path.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ForestMeshes.Ribbon(points, widths, 4.2f, Height, 0.03f));
            var pr = path.AddComponent<MeshRenderer>();
            pr.sharedMaterial = Materials["Sendero"];
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildLake(Transform root)
        {
            var lake = new GameObject(LakeName).transform;
            lake.SetParent(root, false);
            lake.position = LakeCenter;
            var water = new GameObject("Agua");
            water.transform.SetParent(lake, false);
            water.transform.localPosition = new Vector3(0f, WaterLevel, 0f);
            water.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ForestMeshes.WaterDisk(LakeRadiusX + 1f, LakeRadiusZ + 1f));
            var wr = water.AddComponent<MeshRenderer>();
            wr.sharedMaterial = Materials["Agua"];
            wr.shadowCastingMode = ShadowCastingMode.Off;

            // The shore: an invisible edge the body stops at, on the shore line, in segments along the ellipse
            var edge = new GameObject("Orilla");
            edge.transform.SetParent(lake, false);
            const int n = 48;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * LakeRadiusX, 0f, Mathf.Sin(a0) * LakeRadiusZ);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * LakeRadiusX, 0f, Mathf.Sin(a1) * LakeRadiusZ);
                var seg = new GameObject($"Borde_{i:00}") { layer = LayerMask.NameToLayer("Ground") };
                seg.transform.SetParent(edge.transform, false);
                seg.transform.localPosition = (p0 + p1) * 0.5f + Vector3.up * 1.0f;
                seg.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(p1 - p0, Vector3.up), Vector3.up);
                seg.AddComponent<BoxCollider>().size = new Vector3((p1 - p0).magnitude + 0.3f, 2.4f, 0.5f);
            }

            // A reflection of the forest and the sky on the water, captured once when the level starts
            var probe = new GameObject("Reflejo").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(lake, false);
            probe.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.size = new Vector3(2f * LakeRadiusX + 20f, 20f, 2f * LakeRadiusZ + 20f);
        }

        // ─── The route, the torii and the clearing ───────────────────────────────────

        private static void BuildRoute(Transform root)
        {
            var route = new GameObject("RutaParkour").transform;
            route.SetParent(root, false);
            foreach ((ParkourObstacleType type, float z, string material) in Route)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), route);
                go.name = $"{ParkourStandard.Label(type)}_{-z:0}";
                go.transform.SetPositionAndRotation(new Vector3(0f, 0f, z), Quaternion.identity);
                if (type == ParkourObstacleType.Ledge)
                    ParkourObstaclePrefabs.SetBoxSize(go, ParkourStandard.PrefabWidth, ParkourStandard.Spec(type).Height, LedgeDepth);
                // Dressed for the level: the debug colors stay in the test area (P45)
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = Materials[material];
                // P54: rocks and bushes from its ends to the forest's sides, so only the obstacle goes on
                LevelEdges.BesideObstacle(route, go, HalfWidth, 4f, Height, 500 + (int)-z);
            }

            // (2026-11-28, Axel: "que las antorchas o fuego sean indicadores de hacia dónde ir") torches on posts along the
            // way, alternating sides, from the fields to the mountain's gorge: the lit line is the way on
            var torchMats = new Dictionary<string, Material> { ["Vigas"] = Materials["MaderaOscura"], ["Carbon"] = Materials["MaderaOscura"] };
            var torches = new GameObject("Antorchas_Camino").transform;
            torches.SetParent(root, false);
            int k = 0;
            for (float z = -56f; z <= ExitZ - 2f; z += 11f, k++)
            {
                if (z > ClearingCenter.z - 14f && z < ClearingCenter.z + 12f) continue;   // the clearing has its own light
                float side = k % 2 == 0 ? -1f : 1f, x = side * (PathHalfWidth + 0.7f), y = Height(x, z);
                MetricBox.Create(torches, $"Poste_{k}", new Vector3(x, y + 1.1f, z), new Vector3(0.14f, 2.2f, 0.14f), Quaternion.identity, Materials["MaderaOscura"], "Default", false);
                TownDressing.Torch(torchMats, torches, $"Antorcha_{k}", new Vector3(x - side * 0.2f, y + 2.2f, z), new Vector3(-side, 0f, 0f), 11f, 2.6f);
            }

            // Waypoints the test walks, each named with its stretch's action: along the path, the torii and into the clearing
            Waypoints(root, RouteName, new[]
            {
                (new Vector3(0f, 0f, -29.5f), "Caminar"), (new Vector3(0f, 0f, 4f), "Caminar"),
                (ClearingCenter + new Vector3(0f, 0f, -4f), "Fin"),
            });
        }

        private static void Waypoints(Transform root, string name, (Vector3 point, string action)[] points)
        {
            var waypoints = new GameObject(name).transform;
            waypoints.SetParent(root, false);
            for (int i = 0; i < points.Length; i++)
            {
                var p = new GameObject($"Punto_{i}_{points[i].action}").transform;
                p.SetParent(waypoints, false);
                p.position = new Vector3(points[i].point.x, Height(points[i].point.x, points[i].point.z), points[i].point.z);
            }
        }

        private static void BuildClearing(Transform root, Dictionary<string, GameObject> p)
        {
            var clearing = new GameObject(ClearingName).transform;
            clearing.SetParent(root, false);
            clearing.position = ClearingCenter;
            Place(p["Torii"], clearing, ToriiPosition, 0f);
            // (2026-11-23, Axel: "elimina el monumento situado antes de comenzar la subida a la montaña") no shrine in the clearing
            // Lanterns: pairs along the path and at the torii
            foreach (float z in new[] { -50f, -30f, -9f })
                for (int s = -1; s <= 1; s += 2) Place(p["Linterna"], clearing, new Vector3(s * 5.6f, Height(s * 5.6f, z), z), 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                Place(p["Linterna"], clearing, new Vector3(s * 4.4f, 0f, ToriiPosition.z + 1.5f), 0f);
            }

            // The guards of the clearing: an enemy zone over it
            var zoneGo = new GameObject("Zona_Claro") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(clearing, false);
            zoneGo.transform.position = ClearingCenter + new Vector3(0f, 0f, 2f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f * ClearingRadius + 2f, 4f, 2f * ClearingRadius + 6f);
            box.center = new Vector3(0f, 2f, 0f);
            var zone = zoneGo.AddComponent<EnemyZone>();
            var post = new GameObject("Puesto_Arquero").transform;
            post.SetParent(clearing, false);
            post.position = ArcherPosition;
            PlaceEnemy(clearing, EnemySetup.LightPrefab, "Ligero_A", ClearingCenter + new Vector3(-5f, 0f, -3f), zone, null);
            PlaceEnemy(clearing, EnemySetup.LightPrefab, "Ligero_B", ClearingCenter + new Vector3(5f, 0f, -2f), zone, null);
            PlaceEnemy(clearing, EnemySetup.HeavyPrefab, "Pesado", ClearingCenter + new Vector3(0f, 0f, 4f), zone, null);
            PlaceEnemy(clearing, EnemySetup.ArcherPrefab, "Arquero", post.position, zone, new[] { post });
        }

        /// <summary>
        /// P52: the checkpoint at the torii, the escape route to the north opening (its two archers on towers removed 2026-12-02),
        /// and the level's exit.
        /// </summary>

        private static void BuildEscape(Transform root)
        {
            var cp = new GameObject(Checkpoint2Id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            cp.transform.SetParent(root, false);
            cp.transform.SetPositionAndRotation(new Vector3(ToriiPosition.x, 0f, ToriiPosition.z - 1f), Quaternion.identity);
            var cpBox = cp.AddComponent<BoxCollider>();
            cpBox.isTrigger = true;
            cpBox.center = new Vector3(0f, 1.5f, 0f);
            cpBox.size = new Vector3(2f * PathHalfWidth + 4f, 3f, 1f);
            cp.AddComponent<Checkpoint>().Id = Checkpoint2Id;

            var escape = new GameObject(EscapeName).transform;
            escape.SetParent(root, false);
            foreach ((ParkourObstacleType type, float z, string material) in Escape)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), escape);
                go.name = $"{ParkourStandard.Label(type)}_{z:0}";
                go.transform.SetPositionAndRotation(new Vector3(0f, 0f, z), Quaternion.identity);
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = Materials[material];
                LevelEdges.BesideObstacle(escape, go, HalfWidth, 4f, Height, 600 + (int)z);   // P54: only the obstacle goes on
            }

            // P54: a barricade of logs in front of the first vault shuts the clearing's way out while its guards live
            var barricade = new GameObject("Barricada_Claro").transform;
            barricade.SetParent(escape, false);
            float bz = ClearingBarricadeZ;
            for (int i = 0; i < 4; i++)
                MetricBox.Create(barricade, $"Tronco_{i}", new Vector3((i % 2 == 0 ? 0.15f : -0.15f), 0.375f + i * 0.75f, bz), new Vector3(4.8f, 0.75f, 0.75f),
                                 Quaternion.Euler(0f, i % 2 == 0 ? 2f : -2f, 0f), Materials[i % 2 == 0 ? "Madera" : "MaderaOscura"], "Ground", true);
            for (int s = -1; s <= 1; s += 2)
                MetricBox.Create(barricade, $"Estaca_{(s < 0 ? "Oeste" : "Este")}", new Vector3(s * 2.5f, 1.6f, bz - 0.5f), new Vector3(0.3f, 3.2f, 0.3f),
                                 Quaternion.Euler(-8f, 0f, 0f), Materials["MaderaOscura"], "Ground", true);
            // (2026-11-30) its own closing lines: they came with the escape's obstacles, and since P60 removed those the
            // barricade was walked around through the trees
            LevelEdges.BesideObstacle(escape, barricade.gameObject, HalfWidth, 4f, Height, 700);
            LevelEdges.Gate(escape, "Salida_Claro", root.Find(ClearingName).GetComponentsInChildren<Enemy>(), new[] { barricade.gameObject },
                            new Vector3(0f, 1.5f, bz - 1.4f), new Vector3(8f, 3f, 2f));

            // (2026-12-02, Axel: "elimina a los 2 arqueros junto a sus estructuras antes de subir a las montañas") the two
            // archers on their yagura beside the escape, their zone and the towers are gone
            // (2026-12-02, Axel: "en la sección antes de entrar a la montaña, en cualquier sección que evada el camino, que
            // regrese porque su familia lo espera") from the clearing's barricade to the mountain's opening the path is walled
            // on both sides by an invisible wall that says why
            foreach ((string name, float x) in new[] { ("Cierre_Camino_Oeste", -6.6f), ("Cierre_Camino_Este", 6.6f) })
            {
                var wall = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
                wall.transform.SetParent(escape, false);
                wall.transform.position = new Vector3(x, 1f, (EscapeWallZ0 + HalfDepth) * 0.5f);
                wall.AddComponent<BoxCollider>().size = new Vector3(1.2f, 10f, HalfDepth - EscapeWallZ0);
                LevelEdges.Notice(wall);
            }
            // The points the test walks, each named with its stretch's action: across the clearing, then through every obstacle
            Waypoints(root, EscapeRouteName, new[]
            {
                (ClearingCenter + new Vector3(5.6f, 0f, 2f), "Caminar"), (new Vector3(0f, 0f, 38.4f), "Caminar"),
                (new Vector3(0f, 0f, ExitZ + 2f), "Fin"),
            });
            // Since 2026-11-16 the level's exit is on the mountain's summit (MontanaLevelBuilder), past the north opening
        }

        private static void PlaceEnemy(Transform parent, string prefabPath, string name, Vector3 position, EnemyZone zone, Transform[] posts)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), parent);
            go.name = name;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f)); // facing the torii
            var so = new SerializedObject(go.GetComponent<Enemy>());
            so.FindProperty("zone").objectReferenceValue = zone;
            SerializedProperty list = so.FindProperty("archerPosts");
            list.arraySize = posts != null ? posts.Length : 0;
            for (int i = 0; i < list.arraySize; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = posts[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─── The forest ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Trees, rocks and bushes on a jittered grid, never on the playable ground (with a margin) or in the lake:
        /// cedars in the deep forest, maples (a few golden) near the clearing and the shore, rocks along the shore
        /// and as foreground pieces beside the path. Seeded: the same forest every time.
        /// </summary>
        private static void Scatter(Transform root, Dictionary<string, GameObject> p)
        {
            var forest = new GameObject("Vegetacion").transform;
            forest.SetParent(root, false);
            var rng = new System.Random(45);
            float R() => (float)rng.NextDouble();
            const float cell = 5.2f;
            int trees = 0, rocks = 0, bushes = 0;
            for (float z = -HalfDepth + 1f; z < HalfDepth - 1f; z += cell)
                for (float x = -HalfWidth + 1f; x < HalfWidth - 1f; x += cell)
                {
                    float px = x + (R() - 0.5f) * cell * 0.8f, pz = z + (R() - 0.5f) * cell * 0.8f;
                    // The random sequence follows the ground before P51 (the menu's portrait keeps its trees): the
                    // trees on the way north are drawn as before and then left out
                    float free = PlayableDistance(px, pz, false), lake = LakeMeasure(px, pz);
                    if (lake < 1.35f || free < 3f) continue;
                    bool onWay = NorthWay(px, pz) < 3f;
                    Vector3 at = new Vector3(px, Height(px, pz) - 0.05f, pz);
                    float near = Mathf.Min(new Vector2(px - ClearingCenter.x, pz - ClearingCenter.z).magnitude, Mathf.Sqrt(lake) * LakeRadiusX);
                    bool maple = near < 34f && R() < 0.45f;
                    string kind = maple ? "Arce_" + (R() < 0.15f ? 2 : rng.Next(0, 2)) : "Cedro_" + rng.Next(0, 3);
                    GameObject tree = Place(p[kind], forest, at, R() * 360f, 0.85f + R() * 0.35f);
                    if (onWay)
                    {
                        Object.DestroyImmediate(tree);
                        if (R() < 0.2f && free > 4f) { rng.Next(0, 2); R(); R(); } // the bush's draws
                        continue;
                    }
                    // Only the trees near the playable ground cast shadows (the far rows cost ~6 ms of shadows on an
                    // integrated GPU and their shadows fall where nobody walks)
                    if (free > ShadowReach)
                        foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    trees++;
                    if (R() < 0.2f && free > 4f) { Place(p["Arbusto_" + rng.Next(0, 2)], forest, at + new Vector3(1.5f, 0f, 1f), R() * 360f, 0.8f + R() * 0.6f); bushes++; }
                }
            // The shore's rocks, half in the water
            for (int i = 0; i < 34; i++)
            {
                float a = i * Mathf.PI * 2f / 34f + (R() - 0.5f) * 0.1f;
                float k = 1.02f + R() * 0.08f;
                float px = LakeCenter.x + Mathf.Cos(a) * LakeRadiusX * k, pz = LakeCenter.z + Mathf.Sin(a) * LakeRadiusZ * k;
                if (PlayableDistance(px, pz) < 0.5f && Mathf.Abs(pz - LakeCenter.z) < 8f && R() < 0.6f) continue; // leave the beach open
                Place(p["Roca_" + rng.Next(0, 4)], forest, new Vector3(px, Height(px, pz) - 0.15f, pz), R() * 360f, 0.7f + R() * 0.8f);
                rocks++;
            }
            // Foreground pieces along the path (out of the parkour's approach and landing)
            for (float z = -54f; z < 0f; z += 7f)
                for (int s = -1; s <= 1; s += 2)
                {
                    float px = s * (PathHalfWidth + 1.5f + R() * 2f), pz = z + R() * 3f;
                    Place(p[R() < 0.5f ? "Roca_" + rng.Next(0, 4) : "Arbusto_" + rng.Next(0, 2)], forest, new Vector3(px, Height(px, pz) - 0.1f, pz), R() * 360f, 0.6f + R() * 0.5f);
                }
            Debug.Log($"{Tag} {trees} árboles, {rocks} rocas en la orilla y {bushes} arbustos.");
        }

        // ─── Bounds, scene objects and navigation ────────────────────────────────────

        private static void BuildBounds(Transform root)
        {
            var bounds = new GameObject("Limites").transform;
            bounds.SetParent(root, false);
            void Wall(string name, Vector3 c, Vector3 size)
            {
                var w = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
                w.transform.SetParent(bounds, false);
                w.transform.position = c;
                w.AddComponent<BoxCollider>().size = size;
                LevelEdges.Notice(w);   // (2026-11-30) the edge says why
            }
            // North and south: a wall on each side of the opening, and a gate in it while the next scene does not exist
            float side = HalfWidth - OpeningHalfWidth, sideX = OpeningHalfWidth + side * 0.5f;
            foreach ((string name, float z, string next) in new[] { ("Norte", HalfDepth, "Montana"), ("Sur", -HalfDepth, "Campos") })
            {
                // (P54: 32 m high: the mountain's terrain overhangs the north edge at up to 23 m, and the rocks of the escape's
                // lines were a step onto its foot)
                Wall(name + "_Oeste", new Vector3(-sideX, 14f, z), new Vector3(side, 32f, 1f));
                Wall(name + "_Este", new Vector3(sideX, 14f, z), new Vector3(side, 32f, 1f));
                if (!File.Exists($"Assets/Scenes/{next}.unity"))
                    Wall("Paso_" + name, new Vector3(0f, 3f, z), new Vector3(2f * OpeningHalfWidth, 10f, 1f));
            }
            Wall("Este", new Vector3(HalfWidth, 3f, 0f), new Vector3(1f, 10f, 2f * HalfDepth));
            Wall("Oeste", new Vector3(-HalfWidth, 3f, 0f), new Vector3(1f, 10f, 2f * HalfDepth));

            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            fall.transform.position = new Vector3(0f, -10f, 0f);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(400f, 4f, 400f);
            fall.AddComponent<KillZone>();
        }

        /// <summary>Where chapter 2 begins: the entrance, facing north up the path (P51).</summary>
        private static void BuildStart(Transform root)
        {
            var start = new GameObject(StartId).AddComponent<ChapterStart>();
            start.Id = StartId;
            start.transform.SetParent(root, false);
            start.transform.SetPositionAndRotation(SpawnPosition, Quaternion.identity);
        }

        /// <summary>
        /// The sky material Viaje uses (the game's own sky, SkySetup; the EnvironmentStates tint it), also this scene's sky
        /// for the editor's view. The light, the ambient and the fog are the Bosque_Atardecer state's (StorySetup).
        /// </summary>
        private static void BuildSky()
        {
            Material sky = SkySetup.Apply();
            if (sky != null) RenderSettings.skybox = sky;
        }

        /// <summary>
        /// The light under the cedars (2026-11-16): an EnvironmentZone with Bosque_Sombra from the south edge to the
        /// clearing; the clearing, the lake and the shrine keep the level's open light.
        /// </summary>
        private static void BuildShade(Transform root)
        {
            (_, EnvironmentState forest) = CampaignSetup.BuildZoneStates();
            var go = new GameObject(ForestZoneName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(root, false);
            Vector3 min = new Vector3(-HalfWidth, -5f, -HalfDepth), max = new Vector3(HalfWidth, 30f, ClearingCenter.z - ClearingRadius);
            go.transform.position = (min + max) * 0.5f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = max - min;
            go.AddComponent<EnvironmentZone>().State = forest;
        }

        private static bool BakeNavMesh(Transform root)
        {
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 2f, 0f);
            surface.size = new Vector3(2f * HalfWidth, 30f, 2f * HalfDepth);
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.layerMask = LayerMask.GetMask("Ground", "Obstacle");
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            if (surface.navMeshData == null) { Debug.LogError($"{Tag} No se pudo hornear el NavMesh."); return false; }
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath) != null) AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            surface.AddData();
            EditorUtility.SetDirty(surface);
            return true;
        }

        private static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
