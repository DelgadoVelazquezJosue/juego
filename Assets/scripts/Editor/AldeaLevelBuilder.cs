using System.Collections.Generic;
using System.Linq;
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
    /// Builds Assets/Scenes/Aldea.unity (decision P52, level 2 of the GDD: "La aldea"): the burned village north of the
    /// forest, from its opening (z = 60) to z = 184. A scenery scene of the journey: no player, camera, sun nor
    /// post-processing. Along the street (x = 0) the charred houses (each side, z = 72 to 128), three encounters with
    /// growing strength (two light warriors; two light and an archer on a roof; a heavy, a light and an archer on a
    /// roof), the checkpoints N2_CP1 and N2_CP2 before the square, and the square of the temple with the clan leader's
    /// arena (BossArena, gate on its south side). After the leader falls, BossAftermath plays the line of the family
    /// (N2_Jefe) and the village burns (the StateGroup "Fuego", state Aldea_Fuego). The escape (2026-12-02): under the
    /// falling rocks, a walled alley zigzags across the temple's precinct with its parkour and leaves north to the gorge with the level's exit (LevelExit,
    /// level index 1) in the scene Aldea_Huida (AldeaHuidaLevelBuilder, built after this one). Regenerating keeps the GUIDs.
    /// Menu: Tools → Warrior Woke → Construir Aldea. Batch: -executeMethod WarriorWoke.EditorTools.AldeaLevelBuilder.BuildBatch
    /// (it exits by itself). It runs CampaignSetup first (its states and lines), then ForestLevelBuilder (it opens the
    /// forest's north gate), StorySetup and MenuSetup.
    /// </summary>
    internal static class AldeaLevelBuilder
    {
        private const string Tag = "[Aldea]";
        public const string ScenePath = "Assets/Scenes/Aldea.unity";
        public const string RootName = "Aldea", RouteName = "Ruta", EscapeName = "Huida", ExitName = "Salida_N2";
        public const string StartId = "N2_Inicio", Checkpoint1Id = "N2_CP1", Checkpoint2Id = "N2_CP2", Checkpoint3Id = "N2_CP3";
        public const string EscapeRouteName = "Ruta_Huida", SecretRouteName = "Ruta_Secreta";
        public const string FireGroupName = "Fuego", ArenaName = "Arena_Lider", EncounterZonePrefix = "Zona_Encuentro";
        private const string ArtFolder = "Assets/Art/Aldea";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string ForestMaterials = "Assets/Art/Forest/Materials";
        private const string HornClipPath = "Assets/Audio/Generated/Music/Horagai.wav";
        private const string EscapeMusicPath = "Assets/Audio/Generated/Music/Huida.wav";
        private const string ForestPrefabs = "Assets/Prefabs/Forest";
        private const string NavMeshPath = "Assets/Data/Navigation/Aldea_NavMesh.asset";
        private const string MergedMeshFile = "Aldea_Combinado.asset";   // in SceneryMerger.MeshFolder
        private const string CampaignFolder = "Assets/Data/Campaign";

        // Layout (m), world coordinates; north is +Z (toward the square and the exit)
        public const float SouthZ = 60f, NorthZ = 184f, HalfWidth = 22f, RoadHalfWidth = 2.1f;
        /// <summary>Where the player may be (XZ, roofs included), for the Bounds test (P54): as wide as the barricades.</summary>
        public static readonly Vector2[] PlayArea =
            {
                new Vector2(-VillageHalf, SouthZ), new Vector2(VillageHalf, SouthZ), new Vector2(VillageHalf, GorgeZ1),   // (2026-12-02: the gorge out of the village, north-east)
                new Vector2(GorgeX0, GorgeZ1), new Vector2(GorgeX0, NorthZ + 1.5f), new Vector2(-VillageHalf, NorthZ + 1.5f),   // (north: the wall's face, P54)
            };
        public static readonly Vector3 StartPosition = new Vector3(0f, 1.2f, 66f);
        // N2_CP1 is on the roof of the house the street's parkour climbs (2026-11-17: at z 100 it was under the barricade);
        // N2_CP3 north of the arena, before the escape
        public const float Checkpoint1Z = 91f, Checkpoint2Z = 136f, Checkpoint3Z = 159.8f, ExitZ = 184f;
        // The street's parkour (2026-11-17, GDD §9 and §10: parkour between houses, walls, bridges and wooden structures, harder
        // than level 1's): a burning barricade cuts the whole village at z 100, so the way on is a burnt cart (mantle) at the
        // east house of z 92, its front (a 2.2 m ledge over a 1 m stone base), its roof, a plank over the barricade to the roof
        // of z 110 and the drop into the street; at z 119 the fallen beam of a gate (slide) with walls behind the houses
        public const float BarricadeZ0 = 99.5f, BarricadeZ1 = 101.5f, BarricadeHeight = 4f, BarricadeLowHeight = 2.6f, VillageHalf = 22.5f;
        public const float CartZ = 89.2f, CartHeight = 1f, CartDepth = 1.5f, CartWidth = 2.6f, ClimbBase = 1f;
        public const float PlankX = 10.5f, PlankWidth = 0.9f;
        public const float GateBeamZ = 118.5f, SlideClearance = 1.1f;
        // The square's sides are closed (the leader's arena is the only way on: its north gate opens when he falls)
        public const float TempleWallZ = 150f;
        // (2026-12-02, Josue) the escape: past the arena's north gate a yard (x ±YardHalf) and a walled alley in three lanes
        // across the temple's precinct, east, west and east again, with the exit at the east end of the third
        public const float YardHalf = 6f, AlleyWallThickness = 0.6f, TurnX = 17.5f;
        public const float Lane1Z0 = 160.5f, Lane1Z1 = 164.9f, Lane2Z0 = 165.5f, Lane2Z1 = 170.4f, Lane3Z0 = 171f, Lane3Z1 = 176f;
        public const float ClimbPlatformDepth = 8f, LedgePlatformDepth = 7f;
        // (2026-12-02, Josue: "aleja lo que te permite ir al capítulo 3"; "otra escena con esta parte, que te mande al capítulo
        // 3") the exit is not in this scene: lane 3 turns north at its east end (lane 4) and leaves the village through its
        // north wall into the gorge of the scene Aldea_Huida (AldeaHuidaLevelBuilder: x GorgeX0 to GorgeX1, z GorgeZ0 to
        // GorgeZ1), loaded with this one, whose parkour ends at the level's exit
        public const float GorgeX0 = 16.9f, GorgeX1 = 21.9f, GorgeZ0 = NorthZ + 2.5f, GorgeZ1 = 267f;
        /// <summary>The alley's walls (name, x0, x1, z0, z1): the yard's sides, then each lane's, open at the lane's turn.</summary>
        public static readonly (string name, float x0, float x1, float z0, float z1)[] AlleyWalls =
        {
            ("Callejon_Patio_Oeste", -YardHalf - AlleyWallThickness, -YardHalf, ArenaNorthFace, Lane1Z1),
            ("Callejon_Patio_Este", YardHalf, YardHalf + AlleyWallThickness, ArenaNorthFace, Lane1Z0),
            ("Callejon_Carril_1_Sur", YardHalf, VillageHalf, Lane1Z0 - AlleyWallThickness, Lane1Z0),
            ("Callejon_Carril_1_Norte", -VillageHalf, TurnX, Lane1Z1, Lane2Z0),
            ("Callejon_Carril_2_Norte", -TurnX, VillageHalf, Lane2Z1, Lane3Z0),
            ("Callejon_Carril_3_Norte", -VillageHalf, GorgeX0, Lane3Z1, Lane3Z1 + AlleyWallThickness),
            ("Callejon_Carril_4_Oeste", GorgeX0 - AlleyWallThickness, GorgeX0, Lane3Z1, GorgeZ0),
            ("Callejon_Este", GorgeX1, GorgeX1 + AlleyWallThickness, Lane1Z0, GorgeZ0),
        };
        private const float ArenaNorthFace = 157.25f;   // SquareCenter.z + ArenaHalf + half the wall's 0.5 m
        // The old rooftop escape's measures, gone from the level since 2026-12-02: only the level 2 tests still read them
        // (Level2's pocket and roof checks, Level2Gates' fourth gate) until they are rewritten for the alley
        public const float EscapeLedgeFace = RoadHalfWidth + 3f, FenceZ1 = 181.5f, RoofHeight = 2.2f, RoofZ0 = 158f;
        // The secret (GDD §10): a storehouse east of the climbed roof, reached with a running jump, with a kanabo on it
        public static readonly Vector3 SecretStoreCenter = new Vector3(18f, 0f, 92f);
        public const float SecretStoreHalfX = 2f, SecretStoreHalfZ = 4f;
        public const float HouseWallHeight = 3.2f;
        /// <summary>The archers' stands (2026-11-28): a standard climbing wall.</summary>
        public const float ArcherStandHeight = 3f;
        public static readonly float[] HouseZ = { 72f, 92f, 110f, 128f };
        public const float HouseX = 11f, HouseWidth = 7f, HouseDepth = 12f;
        public static readonly Vector3 SquareCenter = new Vector3(0f, 0f, 150f);
        public const float ArenaHalf = 7f, ArenaGateHalfWidth = 2f, ArenaWallHeight = 4f;
        // The temple's shrine, north of the alley (seen over its wall)
        public static readonly Vector3 TemplePosition = new Vector3(8f, 0f, 181f);

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        /// <summary>The settlement's CC0 materials (SettlementMaterials), for the village's dressing (2026-11-17).</summary>
        private static Dictionary<string, Material> _town;
        public static readonly Vector3 PagodaPosition = new Vector3(-10f, 0f, 182.5f);   // north of the alley, its base clear of its last wall
        public const float PalisadeZ = 62.5f, GateHalfWidth = 3.2f;
        /// <summary>P58: the compound walls behind the street's houses, and how far east the secret storehouse's yard reaches.</summary>
        public static readonly string[] BackWalls = { "Cerca_Trasera_Oeste", "Cerca_Trasera_Este_Sur", "Cerca_Trasera_Este_Patio", "Cerca_Trasera_Este_Almacen", "Cerca_Trasera_Este_Norte", "Cerca_Templo_Oeste" };
        public const float BackYardX = 21.5f;

        [MenuItem("Tools/Warrior Woke/Construir Aldea")]
        private static void BuildMenu() => Build();

        /// <summary>
        /// (2026-12-01, Josue: "esos cubos están fuera de los muros; que sean invisibles y que te manden al último
        /// checkpoint") the zones he marked with cubes behind the walls: position, rotation (Euler) and size (world).
        /// <see cref="CubesToReturnZones"/> turns the cubes of the open scene into zones and prints their lines for here.
        /// </summary>
        public static readonly (Vector3 position, Vector3 euler, Vector3 size)[] ReturnZones =
        {
        };

        /// <summary>
        /// The cubes named "Cube", "Cube (n)" in the open Aldea scene become invisible <see cref="ReturnZone"/> triggers
        /// (the scene is saved), and the console lists them for <see cref="ReturnZones"/>, so a rebuild keeps them.
        /// </summary>
        [MenuItem("Tools/Warrior Woke/Aldea: Cubos a Zonas de Regreso")]
        private static void CubesToReturnZones()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError($"{Tag} Abre la escena {ScenePath}."); return; }
            List<Transform> cubes = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                                         .Where(t => t.name == "Cube" || t.name.StartsWith("Cube (")).ToList();
            if (cubes.Count == 0) { Debug.LogWarning($"{Tag} No hay cubos \"Cube\" en la escena."); return; }
            var lines = new System.Text.StringBuilder();
            string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "f";
            string V(Vector3 v) => $"new Vector3({F(v.x)}, {F(v.y)}, {F(v.z)})";
            foreach (Transform cube in cubes)
            {
                Vector3 size = cube.lossyScale;
                var box = cube.GetComponent<BoxCollider>();
                if (box != null) size = Vector3.Scale(size, box.size);
                lines.AppendLine($"            ({V(box != null ? cube.TransformPoint(box.center) : cube.position)}, {V(cube.eulerAngles)}, {V(size)}),");
                MakeReturnZone(cube.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{Tag} {cubes.Count} cubos convertidos en zonas de regreso (invisibles, al último checkpoint). Para ReturnZones:\n{lines}");
        }

        /// <summary>An invisible trigger that sends the player back to its last checkpoint (ReturnZone).</summary>
        private static void MakeReturnZone(GameObject go)
        {
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            var box = go.GetComponent<BoxCollider>();
            foreach (Collider c in go.GetComponents<Collider>()) if (c != box) Object.DestroyImmediate(c);
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) Object.DestroyImmediate(renderer);
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) Object.DestroyImmediate(filter);
            if (go.GetComponent<ReturnZone>() == null) go.AddComponent<ReturnZone>();
        }

        public static void BuildBatch()
        {
            bool ok = false;
            try { ok = Build(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build()
        {
            foreach (string f in new[] { ArtFolder, MeshFolder, MaterialFolder, "Assets/Data/Navigation" }) Ensure(f);
            if (!LoadMaterials()) return false;
            _town = SettlementMaterials.Build();
            if (_town == null) return false;
            MetricBox.Reset();
            // The states and the lines this scene uses (CampaignSetup creates or updates them; the ids are kept)
            CampaignSetup.Build();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(RootName).transform;
            BuildGround(root);
            BuildStreet(root);
            BuildHouses(root);
            BuildFire(root);
            BuildEncounters(root);
            BuildSquare(root);
            BuildEscape(root);
            BuildParkour(root);
            BuildGates(root);
            BuildStartAndCheckpoints(root);
            BuildBounds(root);
            BuildDressing(root);
            BuildAtmosphere(root);
            Scatter(root);
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            ArenaDoors.Unfreeze(root);
            bool ok = BakeNavMesh(root);
            ok &= ParkourObstaclePrefabs.ValidateSceneObstacles(out int obstacles);
            Debug.Log($"{Tag} {obstacles} obstáculos estándar, {root.GetComponentsInChildren<Enemy>().Length} enemigos con el jefe.");
            CameraBlockers.Add(root);   // after the NavMesh: the camera's colliders are not walked on
            BuildSurroundings(root);    // seen only, after the camera's colliders (the camera never reaches it)
            // (2026-11-30) last: the still scenery drawn as a few large meshes (6776 renderers before)
            Debug.Log($"{Tag} Escenario combinado: {SceneryMerger.Merge(root, MergedMeshFile)}.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            // (2026-12-02) the end of the level, its own scene loaded with this one: the gorge and the exit to chapter 3
            ok &= AldeaHuidaLevelBuilder.Build(Materials, _town);
            AssetDatabase.SaveAssets();
            Debug.Log(ok ? $"{Tag} Aldea construida en {ScenePath} y su final en {AldeaHuidaLevelBuilder.ScenePath}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Height and materials ────────────────────────────────────────────────────

        /// <summary>Flat within the village (|x| ≤ 22, so the street, the houses and the square stand level); the sides rise.</summary>
        public static float Height(float x, float z)
        {
            float side = Mathf.Max(Mathf.Abs(x) - HalfWidth, 0f);
            float n = (Mathf.PerlinNoise(x * 0.06f + 7f, z * 0.06f + 29f) - 0.5f) * 2f;
            return side * 0.3f + n * Mathf.SmoothStep(0f, 1f, side / 6f);
        }

        private static bool LoadMaterials()
        {
            Materials.Clear();
            foreach (string name in new[] { "Suelo", "Sendero", "Madera", "MaderaOscura", "Piedra", "Tejado" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{ForestMaterials}/{name}.mat");
                if (m == null) { Debug.LogError($"{Tag} Falta {ForestMaterials}/{name}.mat: construye el bosque primero."); return false; }
                Materials[name] = m;
            }
            Materials["Carbon"] = Mat("Carbon", new Color(0.13f, 0.11f, 0.10f), 0.05f); // charred walls
            Materials["Ceniza"] = Mat("Ceniza", new Color(0.36f, 0.35f, 0.33f), 0.1f);  // ash on the street's edges
            Materials["Bermellon"] = Mat("Bermellon", new Color(0.42f, 0.10f, 0.07f), 0.1f); // the pagoda (as seen from the mountain)
            // (2026-12-02) the gorge out of the village (Aldea_Huida) is built like level 1's mountain: its rock and its wrecked planks
            Materials["RocaMontana"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Montana/Materials/Roca.mat") ?? Materials["Piedra"];
            Materials["Tablones"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Montana/Materials/Tablones.mat") ?? Materials["MaderaOscura"];
            WorldMaterials.Apply(); // the palette above, with its realistic textures
            return true;
        }

        private static Material Mat(string name, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            string path = $"{MeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ─── Ground, street and square ──────────────────────────────────────────────

        private static void BuildGround(Transform root)
        {
            float depth = NorthZ - SouthZ + 6f, centerZ = (SouthZ + NorthZ) * 0.5f;
            var go = new GameObject("Suelo") { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 0f, centerZ);
            Mesh mesh = ForestMeshes.HeightField(2f * HalfWidth + 20f, depth, 1f, (x, z) => Height(x, z + centerZ));
            mesh.name = "Aldea_Suelo";
            mesh = SaveMesh(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Materials["Suelo"];
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void BuildStreet(Transform root)
        {
            var points = new List<Vector3> { new Vector3(0f, 0f, SouthZ + 2f), new Vector3(0f, 0f, ExitZ - 2f) };
            var road = new GameObject("Calle");
            road.transform.SetParent(root, false);
            Mesh ribbon = ForestMeshes.Ribbon(points, 2f * RoadHalfWidth, Height, 0.03f);
            ribbon.name = "Aldea_Calle";
            road.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ribbon);
            var rr = road.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Materials["Sendero"];
            rr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ─── Houses ─────────────────────────────────────────────────────────────────

        /// <summary>Charred houses on both sides of the street (solid blocks).</summary>
        private static void BuildHouses(Transform root)
        {
            var houses = new GameObject("Casas").transform;
            houses.SetParent(root, false);
            foreach (float z in HouseZ)
                foreach (int s in new[] { -1, 1 })
                {
                    string name = $"Casa_{(s < 0 ? "Oeste" : "Este")}_{z:0}";
                    if (name == ClimbHouseName)
                    {
                        // Its stone base, and its front climbed as a standard 2.2 m ledge from the cart (BuildParkour)
                        Block(houses, name, new Vector3(s * HouseX, ClimbBase * 0.5f, z), new Vector3(HouseWidth, ClimbBase, HouseDepth), "Carbon");
                        var ledge = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.Ledge), houses);
                        ledge.name = name + "_Cornisa";
                        ledge.transform.SetPositionAndRotation(new Vector3(HouseX - HouseWidth * 0.5f, ClimbBase, z), Quaternion.Euler(0f, 90f, 0f));
                        ParkourObstaclePrefabs.SetBoxSize(ledge, HouseDepth, HouseWallHeight - ClimbBase, HouseWidth);
                        continue;
                    }
                    Block(houses, name, new Vector3(s * HouseX, HouseWallHeight * 0.5f, z), new Vector3(HouseWidth, HouseWallHeight, HouseDepth), "Carbon");
                }
        }

        /// <summary>The east house whose front the street's parkour climbs (z 92).</summary>
        public const string ClimbHouseName = "Casa_Este_92";

        /// <summary>A solid box on Ground with a material (walls, houses, the gate, the roof).</summary>
        private static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, string material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = LayerMask.NameToLayer("Ground");
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = Materials[material];
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        // ─── The fires (shown after the leader falls) ───────────────────────────────

        /// <summary>A StateGroup "Fuego": flames on the houses' walls, hidden until the state Aldea_Fuego names it.</summary>
        private static void BuildFire(Transform root)
        {
            var group = new GameObject(FireGroupName);
            group.transform.SetParent(root, false);
            var stateGroup = group.AddComponent<StateGroup>();
            stateGroup.Key = FireGroupName;
            int i = 0;
            foreach (float z in HouseZ)
                foreach (int s in new[] { -1, 1 })
                {
                    if ((i++ % 3) == 2) continue; // not every house burns out of the same tone
                    // Flames along the wall's top and a column of smoke (2026-11-17: they were orange boxes)
                    Vector3 at = new Vector3(s * (HouseX - HouseWidth * 0.5f + 0.6f), HouseWallHeight, z);
                    TownDressing.Fire(group.transform, $"Llama_{s:+0;-0}_{z:0}", at, new Vector3(1.2f, 0.2f, HouseDepth * 0.6f));
                }
        }

        // ─── The village's look (2026-11-17) ─────────────────────────────────────────

        /// <summary>
        /// Level 2 dressed like the village seen from the mountain (Axel's brief of 2026-11-16, section 10: the city is the
        /// next level's visual reference), with the settlement's CC0 materials of level 1: the street's houses burnt and
        /// broken (their solid blocks keep their colliders, hidden under charred walls, posts and what is left of their roofs),
        /// houses behind them, the temple's walls in plaster under tiles, the vermilion five-storey pagoda, and the palisade
        /// with the gate the player has just come through. Scenery only, but the pagoda's base and the palisade are solid.
        /// </summary>
        private static void BuildDressing(Transform root)
        {
            var look = new GameObject("Aspecto").transform;
            look.SetParent(root, false);
            var rng = new System.Random(217);
            float R() => (float)rng.NextDouble();
            GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, string material, Quaternion? rotation = null, bool collider = false, bool shadows = true) =>
                TownDressing.Part(_town, parent, name, center, size, material, rotation, collider, shadows);
            void Skin(Transform block, string material) => TownDressing.Skin(_town, block, material);

            // The street's houses: charred walls, posts broken at different heights, rafters and a strip of roof left on the
            // outer side (the archers stand on the middle of two of them)
            Transform houses = root.Find("Casas");
            foreach (float z in HouseZ)
                foreach (int s in new[] { -1, 1 })
                {
                    Transform block = houses.Find($"Casa_{(s < 0 ? "Oeste" : "Este")}_{z:0}");
                    bool climbed = block != null && block.name == ClimbHouseName;
                    Skin(block, R() < 0.2f ? "Carbon" : (R() < 0.55f ? "MaderaVieja" : "Yeso"));   // (2026-11-21, Axel: houses wholly black) charred only at the posts and beams
                    if (climbed) TownDressing.SkinObstacle(_town, houses.Find(ClimbHouseName + "_Cornisa")?.gameObject, "MaderaVieja");
                    var house = new GameObject($"Ruina_{(s < 0 ? "Oeste" : "Este")}_{z:0}").transform;
                    house.SetParent(look, false);
                    float front = s * (HouseX - HouseWidth * 0.5f - 0.12f), back = s * (HouseX + HouseWidth * 0.5f);
                    for (int i = 0; i < 4; i++)
                    {
                        float pz = z - HouseDepth * 0.5f + 0.2f + i * (HouseDepth - 0.4f) / 3f, ph = HouseWallHeight + 0.2f + R() * 1.2f;
                        if (climbed && i > 0 && i < 3) continue;   // the climbed front keeps only its corner posts
                        Part(house, $"Poste_{i}", new Vector3(front, ph * 0.5f, pz), new Vector3(0.3f, ph, 0.3f), "Vigas");
                    }
                    if (!climbed) Part(house, "Viga", new Vector3(front, HouseWallHeight - 0.2f, z), new Vector3(0.32f, 0.3f, HouseDepth), "Carbon");
                    if (climbed || block.name == "Casa_Este_110") continue;   // their roofs are walked (the parkour): bare
                    float tilt = 22f, slab = 2.6f;
                    Part(house, "Tejado_Resto", new Vector3(back - s * slab * 0.45f, HouseWallHeight + 0.45f, z + (R() - 0.5f)), new Vector3(slab, 0.16f, HouseDepth * (0.5f + R() * 0.4f)),
                         "Tejas", Quaternion.Euler(0f, 0f, -s * tilt));   // higher toward the ridge, inside
                    for (int i = 0; i < 3; i++)
                        Part(house, $"Cabrio_{i}", new Vector3(s * (HouseX + 1.2f), HouseWallHeight + 0.6f, z - 4f + i * 4f), new Vector3(HouseWidth * 0.55f, 0.18f, 0.18f), "Carbon",
                             Quaternion.Euler(R() * 20f - 10f, R() * 30f - 15f, s * (10f + R() * 20f)));
                }

            // Houses behind the street's, along the village's sides (burnt ones with their roofs caved in)
            int n = 0;
            for (int s = -1; s <= 1; s += 2)
                for (float z = SouthZ + 6f; z < 142f; z += 9.5f)
                {
                    bool burnt = R() < 0.45f;
                    // (2026-11-17) none across the barricade, the gate's walls or the secret's storehouse (their footprint: z ± 4 about z + 4)
                    float zc = z + 4f;
                    bool Overlaps(float z0, float z1) => zc + 4f > z0 && zc - 4f < z1;
                    // (P58) nor in the secret storehouse's walkable yard: these houses have no colliders
                    if (Overlaps(BarricadeZ0, BarricadeZ1) || Overlaps(GateBeamZ, GateBeamZ + 1f) ||
                        (s > 0 && Overlaps(HouseZ[0] + HouseDepth * 0.5f, BarricadeZ0))) continue;
                    AsentamientoLevelBuilder.House(look, $"Casa_Fondo_{n++}", new Vector3(s * 18.2f, 0f, z + 4f), 5f, 8f, Mathf.Round((3.5f + R() * 1.5f) * 2f) * 0.5f,
                                                   burnt ? "Carbon" : (R() < 0.5f ? "MaderaVieja" : "Yeso"), burnt, false, R() < 0.4f, _town, wrecked: true);   // (2026-11-21, Axel: the roofs of every village broken by the catapults)
                }

            // (2026-11-28, Axel: "que sea un dojo") the arena is the temple's dojo: walls of boards below and shoji above
            // between posts, a floor of planks, a tiled roof, the shrine shelf and a hanging scroll on the north wall, a rack
            // of wooden swords, and torches inside
            Transform arena = root.Find(ArenaName);
            foreach (string wall in new[] { "Muro_Sur_Izq", "Muro_Sur_Der", "Muro_Norte_Izq", "Muro_Norte_Der", "Muro_Oeste", "Muro_Este" })
                TownDressing.Wall(_town, arena.Find(wall), 0.45f, 1.75f, "Itado", "Shoji");
            BuildDojo(arena);

            // The pagoda: five vermilion storeys under skirts of tiles, the landmark seen from the mountain
            var pagoda = new GameObject("Pagoda").transform;
            pagoda.SetParent(look, false);
            Vector3 p = PagodaPosition;
            Part(pagoda, "Base", p + new Vector3(0f, 0.5f, 0f), new Vector3(10f, 1f, 10f), "Piedra", collider: true);
            float y0 = 1f;
            for (int i = 0; i < 5; i++)
            {
                float w = 6f - i * 0.7f, h = 3.4f;
                GameObject storey = Block(pagoda, $"Piso_{i}", p + new Vector3(0f, y0 + h * 0.5f, 0f), new Vector3(w, h, w), "Bermellon");
                if (i > 0) Object.DestroyImmediate(storey.GetComponent<Collider>());
                TownDressing.Skirts(_town, pagoda, $"Faldon_{i}", p + new Vector3(0f, y0 + h - 0.15f, 0f), w, 1.6f, i < 2);
                y0 += h;
            }
            Part(pagoda, "Aguja", p + new Vector3(0f, y0 + 3f, 0f), new Vector3(0.4f, 6f, 0.4f), "Vigas");
            for (int k = 0; k < 5; k++)
                Part(pagoda, $"Anillo_{k}", p + new Vector3(0f, y0 + 1f + k * 0.9f, 0f), new Vector3(0.9f, 0.12f, 0.9f), "Vigas");

            // The palisade across the village's south side, and its gate over the road (the player has just come through)
            var palisade = new GameObject("Empalizada").transform;
            palisade.SetParent(look, false);
            for (int s = -1; s <= 1; s += 2)
                for (float x = GateHalfWidth + 0.3f; x < HalfWidth + 1f; x += 3f)
                {
                    float len = Mathf.Min(3f, HalfWidth + 1f - x);
                    Part(palisade, $"Tramo_{s}_{x:F0}", new Vector3(s * (x + len * 0.5f), 1.6f, PalisadeZ), new Vector3(len, 3.2f, 0.4f), "MaderaVieja", collider: true);
                    Part(palisade, $"Poste_{s}_{x:F0}", new Vector3(s * x, 1.9f, PalisadeZ), new Vector3(0.4f, 3.8f, 0.5f), "Vigas");
                }
            for (int s = -1; s <= 1; s += 2)
                Part(palisade, $"Puerta_Pilar_{s}", new Vector3(s * GateHalfWidth, 2.6f, PalisadeZ), new Vector3(0.55f, 5.2f, 0.55f), "Vigas", collider: true);
            Part(palisade, "Puerta_Dintel", new Vector3(0f, 4.9f, PalisadeZ), new Vector3(2f * GateHalfWidth + 1.6f, 0.45f, 0.6f), "Vigas");
            Part(palisade, "Puerta_Tejado", new Vector3(0f, 5.35f, PalisadeZ), new Vector3(2f * GateHalfWidth + 2.4f, 0.16f, 1.6f), "Tejas");
            // (P54: shut behind the player; the forest is not loaded in this level, and open it led off the map)
            for (int s = -1; s <= 1; s += 2)
                Part(palisade, $"Puerta_Hoja_{(s < 0 ? "Oeste" : "Este")}", new Vector3(s * GateHalfWidth * 0.5f, 1.6f, PalisadeZ), new Vector3(GateHalfWidth - 0.1f, 3.2f, 0.15f), "MaderaVieja", collider: true);
        }

        private static void BuildDojo(Transform arena)
        {
            var dojo = new GameObject("Dojo").transform;
            dojo.SetParent(arena, false);
            Vector3 c = SquareCenter;
            float half = ArenaHalf, inner = half - 0.3f;
            GameObject Part(string name, Vector3 at, Vector3 size, string material, Quaternion? rotation = null) =>
                TownDressing.Part(_town, dojo, name, at, size, material, rotation);
            // The floor: planks along the hall
            for (int k = 0; k < 7; k++)
                Part($"Suelo_{k}", c + new Vector3(-inner + (k + 0.5f) * (2f * inner / 7f), 0.02f, 0f), new Vector3(2f * inner / 7f - 0.02f, 0.04f, 2f * inner), "Itado");
            // The roof over the hall, its eaves on the walls, its ridge north to south
            TownDressing.GableRoof(_town, dojo, "Tejado", c + new Vector3(0f, ArenaWallHeight, 0f), 2f * half + 0.5f, 2f * half + 0.5f, 0f, 26f, 0.9f);
            Part("Viga_Cumbrera_Interior", c + new Vector3(0f, ArenaWallHeight + 0.2f, 0f), new Vector3(0.3f, 0.3f, 2f * half), "Vigas");
            // The gables at the ridge's ends (north and south) closed with boards: no sky between the wall and the roof
            float gableHalf = half + 0.25f, gableTop = gableHalf * Mathf.Tan(26f * Mathf.Deg2Rad);
            var gable = new ForestMeshes.Builder(1);
            foreach (float gz in new[] { -half, half })
            {
                Vector3 a = new Vector3(-gableHalf, 0f, gz), b = new Vector3(gableHalf, 0f, gz), top = new Vector3(0f, gableTop, gz);
                gable.Quad(0, a, top, top, b);
                gable.Quad(0, b, top, top, a);
            }
            Mesh gableMesh = gable.Build("Dojo_Hastiales");
            gableMesh.name = "Dojo_Hastiales";
            gableMesh = SaveMesh(gableMesh);
            var gables = new GameObject("Hastiales");
            gables.transform.SetParent(dojo, false);
            gables.transform.position = c + new Vector3(0f, ArenaWallHeight, 0f);
            gables.AddComponent<MeshFilter>().sharedMesh = gableMesh;
            gables.AddComponent<MeshRenderer>().sharedMaterial = _town["Itado"];
            GameObjectUtility.SetStaticEditorFlags(gables, StaticEditorFlags.BatchingStatic);
            for (int k = -1; k <= 1; k++)
                Part($"Viga_Tirante_{k}", c + new Vector3(0f, ArenaWallHeight - 0.15f, k * half * 0.6f), new Vector3(2f * half, 0.25f, 0.25f), "Vigas");
            // The shrine shelf (kamidana) west of the north door, the scroll (kakejiku) east of it
            float wallZ = c.z + half - 0.3f;
            Part("Kamidana", new Vector3(-4.5f, 2.6f, wallZ - 0.2f), new Vector3(2.2f, 0.08f, 0.45f), "Vigas");
            Part("Kamidana_Santuario", new Vector3(-4.5f, 2.95f, wallZ - 0.2f), new Vector3(0.8f, 0.6f, 0.35f), "MaderaVieja");
            Part("Kamidana_Tejado", new Vector3(-4.5f, 3.3f, wallZ - 0.2f), new Vector3(1.0f, 0.08f, 0.5f), "Tejas");
            Part("Kakejiku", new Vector3(4.5f, 2.2f, wallZ - 0.03f), new Vector3(0.9f, 1.7f, 0.02f), "Shoji");
            Part("Kakejiku_Vara", new Vector3(4.5f, 3.08f, wallZ - 0.04f), new Vector3(1.05f, 0.05f, 0.05f), "Vigas");
            Part("Kakejiku_Trazo", new Vector3(4.5f, 2.25f, wallZ - 0.05f), new Vector3(0.08f, 1.1f, 0.01f), "Carbon");
            // The rack of wooden swords (bokken) on the east wall
            float eastX = c.x + half - 0.35f;
            Part("Bokken_Soporte_A", new Vector3(eastX, 1.6f, c.z - 1.2f), new Vector3(0.08f, 1.3f, 0.08f), "Vigas");
            Part("Bokken_Soporte_B", new Vector3(eastX, 1.6f, c.z + 1.2f), new Vector3(0.08f, 1.3f, 0.08f), "Vigas");
            for (int k = 0; k < 4; k++)
                Part($"Bokken_{k}", new Vector3(eastX - 0.06f, 1.1f + k * 0.3f, c.z), new Vector3(0.05f, 0.05f, 2.8f), "MaderaVieja");
            // Torches on the west and east walls, inside
            for (int s = -1; s <= 1; s += 2)
                for (int k = -1; k <= 1; k += 2)
                    TownDressing.Torch(_town, dojo, $"Antorcha_{s}_{k}", new Vector3(c.x + s * (half - 0.5f), 2.6f, c.z + k * 3.5f), new Vector3(-s, 0f, 0f), 9f, 2.2f);
            BuildDojoCollapse(arena, dojo);
        }

        /// <summary>
        /// (2026-11-28, Axel: "que el jefe nos derribe antes de caer y destruya la casa") what falls when the leader's blow
        /// throws the player (DojoCollapse): the roof, its beams, the gables and the shelves on the north wall drop into the
        /// hall and are gone in a cloud of dust; the ruins are left along the walls (tiles, broken rafters, a beam fallen
        /// across each corner). Seen only: no colliders, so the fight goes on over the same floor.
        /// </summary>
        private static void BuildDojoCollapse(Transform arena, Transform dojo)
        {
            Vector3 c = SquareCenter;
            float half = ArenaHalf;
            var falling = new List<Transform>();
            foreach (Transform child in dojo)
                if (child.name.StartsWith("Tejado") || child.name.StartsWith("Viga_") || child.name == "Hastiales" ||
                    child.name.StartsWith("Kamidana") || child.name.StartsWith("Kakejiku"))
                    falling.Add(child);
            // They move: nothing of them may be batched
            foreach (Transform f in falling)
                foreach (Transform t in f.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    t.gameObject.isStatic = false;
                }

            var ruins = new GameObject("Ruinas_Dojo").transform;
            ruins.SetParent(dojo, false);
            var rng = new System.Random(2811);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            GameObject Piece(string name, Vector3 at, Vector3 size, string material, Quaternion rotation) =>
                TownDressing.Part(_town, ruins, name, at, size, material, rotation);
            int n = 0;
            // Tiles and rafters heaped along each wall, inside (a band 0.3 to 1.2 m from it)
            for (int side = 0; side < 4; side++)
            {
                Vector3 along = side < 2 ? Vector3.right : Vector3.forward;
                Vector3 inward = side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left;
                Vector3 wall = c - inward * (half - 0.3f);
                for (float t = -half + 0.8f; t < half - 0.8f; t += R(0.5f, 1.1f))
                {
                    if (side < 2 && Mathf.Abs(t) < ArenaGateHalfWidth + 0.6f) continue;   // the doorways stay clear
                    Vector3 at = wall + along * t + inward * R(0.3f, 1.2f);
                    if (rng.NextDouble() < 0.6)
                        Piece($"Teja_{n++}", at + Vector3.up * R(0.05f, 0.3f), new Vector3(0.5f, 0.04f, 0.3f), "Tejas", Quaternion.Euler(R(-35f, 35f), R(0f, 360f), R(-35f, 35f)));
                    else
                        Piece($"Cabrio_{n++}", at + Vector3.up * 0.12f, new Vector3(0.12f, 0.12f, 1.6f), rng.NextDouble() < 0.5 ? "Vigas" : "Carbon",
                              Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-8f, 8f)));
                }
            }
            // A beam fallen across each corner, one end on the wall's top, the other on the floor
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 top = c + new Vector3(sx * (half - 0.3f), ArenaWallHeight - 0.2f, sz * (half - 1.6f));
                    Vector3 foot = c + new Vector3(sx * (half - 1.4f), 0.15f, sz * (half - 0.4f));
                    Piece($"Viga_Caida_{n++}", (top + foot) * 0.5f, new Vector3(0.28f, 0.28f, Mathf.Round(Vector3.Distance(top, foot) * 10f) / 10f), "Carbon",
                          Quaternion.LookRotation(top - foot));
                }
            // Two rafters still hanging from the north and south walls, under the open sky
            for (int sz = -1; sz <= 1; sz += 2)
                Piece($"Cabrio_Colgando_{sz}", c + new Vector3(R(-2f, 2f), ArenaWallHeight - 0.6f, sz * (half - 0.9f)), new Vector3(0.14f, 0.14f, 2.2f), "Carbon",
                      Quaternion.Euler(sz * 35f, R(-20f, 20f), 0f));

            // The dust of the fall, filling the hall for a few seconds
            var dustGo = new GameObject("Polvo_Derrumbe");
            dustGo.transform.SetParent(dojo, false);
            dustGo.transform.SetPositionAndRotation(c + Vector3.up * 1.5f, Quaternion.identity);
            var dust = dustGo.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            main.startColor = new Color(0.52f, 0.47f, 0.40f, 0.55f);
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;
            var emission = dust.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 90), new ParticleSystem.Burst(0.4f, 50) });
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2f * half, 2.5f, 2f * half);
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = grad;
            var dr = dustGo.GetComponent<ParticleSystemRenderer>();
            dr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            dr.shadowCastingMode = ShadowCastingMode.Off;

            var crash = dustGo.AddComponent<AudioSource>();
            crash.playOnAwake = false;
            crash.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/Kenney/Audio/Impact/impactWood_heavy_000.ogg");
            crash.spatialBlend = 0.4f;
            crash.volume = 1f;

            BossArena bossArena = arena.GetComponentInChildren<BossArena>();
            var collapse = bossArena.gameObject.AddComponent<DojoCollapse>();
            collapse.Falling = falling.ToArray();
            collapse.Ruins = new[] { ruins.gameObject };
            collapse.Dust = dust;
            collapse.Crash = crash;
            // (2026-12-02) the catapult's stone that brings it down, onto the ridge (BuildDojo's roof: 26° from the walls' top)
            collapse.Impact = c + new Vector3(0f, ArenaWallHeight + (half + 0.25f) * Mathf.Tan(26f * Mathf.Deg2Rad), 0f);
            var stonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Roca_1.prefab");
            if (stonePrefab != null)
                collapse.Projectile = BurningStone(dojo, "Piedra_Catapulta", collapse.Impact + collapse.Launch, 2f, stonePrefab).transform;
            else Debug.LogError($"{Tag} Falta {ForestPrefabs}/Roca_1.prefab para la piedra de la catapulta.");
            EditorUtility.SetDirty(collapse);
            // the leader's death plays it (BossAftermath, built with the square before the dojo)
            BossAftermath aftermath = arena.root.GetComponentInChildren<BossAftermath>();
            if (aftermath != null) { aftermath.Collapse = collapse; EditorUtility.SetDirty(aftermath); }
            else Debug.LogError($"{Tag} Falta Tras_Jefe (BossAftermath) para el derrumbe del dojo.");
        }

        // ─── The encounters ─────────────────────────────────────────────────────────

        /// <summary>
        /// Three encounters with growing strength (GDD §20): the first two light warriors; the second adds an archer on
        /// the roof of the west house; the third a heavy, a light and an archer on the roof of the east house.
        /// </summary>
        private static void BuildEncounters(Transform root)
        {
            var encounters = new GameObject("Encuentros").transform;
            encounters.SetParent(root, false);
            var zone1 = Zone(encounters, $"{EncounterZonePrefix}_1", new Vector3(0f, 0f, 84f));
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_1A", new Vector3(-2.5f, 0f, 80f), zone1, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_1B", new Vector3(2.5f, 0f, 88f), zone1, null);
            // (2026-11-17: level 2 had 8, under level 1's 11 armed; GDD §10 and §20, the difficulty rises toward the capital's 14)
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyPrefab, "Pesado_1", new Vector3(-2f, 0f, 86f), zone1, null);

            var zone2 = Zone(encounters, $"{EncounterZonePrefix}_2", new Vector3(0f, 0f, 110f));
            // (2026-11-28, Axel: "todo arquero debe poder alcanzarse para eliminarlo") the archers stand on wooden stands
            // against the houses' fronts, climbing walls the player goes up, instead of roofs no way led to
            Transform roof2 = TownDressing.ArcherStand(_town, encounters, "Torre_Arquero_2", new Vector3(-(HouseX - HouseWidth * 0.5f) + 3f, 0f, 110f), Vector3.right, ArcherStandHeight);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_2A", new Vector3(-2f, 0f, 104f), zone2, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_2B", new Vector3(2.5f, 0f, 110f), zone2, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.ArcherPrefab, "Arquero_2", roof2.position, zone2, new[] { roof2 });

            var zone3 = Zone(encounters, $"{EncounterZonePrefix}_3", new Vector3(0f, 0f, 128f));
            Transform roof3 = TownDressing.ArcherStand(_town, encounters, "Torre_Arquero_3", new Vector3(HouseX - HouseWidth * 0.5f - 3f, 0f, 128f), Vector3.left, ArcherStandHeight);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyPrefab, "Pesado_3", new Vector3(-1f, 0f, 124f), zone3, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_3", new Vector3(3f, 0f, 132f), zone3, null);
            // (2026-11-29, Axel: "el arquero pesado no aparece antes de la capital") the village's second stand holds the heavy archer
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyArcherPrefab, "Arquero_3", roof3.position, zone3, new[] { roof3 });
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_3B", new Vector3(-3f, 0f, 130f), zone3, null);

            // The fourth, after the leader: two of his men in the yard before the escape's alley (2026-12-02)
            var zone4 = Zone(encounters, $"{EncounterZonePrefix}_4", new Vector3(0f, 0f, (ArenaNorthFace + Lane1Z1) * 0.5f));
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_4A", new Vector3(-3f, 0f, 162.5f), zone4, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_4B", new Vector3(3f, 0f, 163.5f), zone4, null);

            // (2026-11-28, Axel: "los guardias, ponlos donde no me vean primero: me ven y no hacen nada") the warriors in the
            // street no longer stand facing the way the player comes, watching him walk up: they are busy, their backs to
            // the south, looting the houses' doors and the carts. Each one sees the player only once he is close or heard.
            foreach ((string name, float yaw) in new[]
            {
                ("Ligero_1A", 290f), ("Ligero_1B", 70f), ("Pesado_1", 15f),
                ("Ligero_2A", 300f), ("Ligero_2B", 60f),
                ("Pesado_3", 340f), ("Ligero_3", 80f), ("Ligero_3B", 280f),
                ("Ligero_4A", 330f), ("Ligero_4B", 60f),
            })
                encounters.Find(name).rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>An enemy zone (a trigger box on Ignore Raycast) centred at <paramref name="center"/> over the street and the houses' fronts.</summary>
        private static EnemyZone Zone(Transform parent, string name, Vector3 center)
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(16f, 4f, 14f);
            box.center = new Vector3(0f, 2f, 0f);
            return go.AddComponent<EnemyZone>();
        }

        // ─── The square: the clan leader's arena ────────────────────────────────────

        /// <summary>
        /// The square of the temple: a walled arena (gate on the south side, toward the street) with the clan leader in
        /// it, the temple's shrine on its west side, and the BossAftermath that plays the line and the fires.
        /// </summary>
        private static void BuildSquare(Transform root)
        {
            var arena = new GameObject(ArenaName).transform;
            arena.SetParent(root, false);
            arena.position = SquareCenter;
            float half = ArenaHalf, h = ArenaWallHeight, t = 0.5f, side = half - ArenaGateHalfWidth;
            Block(arena, "Muro_Sur_Izq", new Vector3(-half + side * 0.5f, h * 0.5f, SquareCenter.z - half), new Vector3(side, h, t), "MaderaOscura");
            Block(arena, "Muro_Sur_Der", new Vector3(half - side * 0.5f, h * 0.5f, SquareCenter.z - half), new Vector3(side, h, t), "MaderaOscura");
            Block(arena, "Muro_Norte_Izq", new Vector3(-half + side * 0.5f, h * 0.5f, SquareCenter.z + half), new Vector3(side + t, h, t), "MaderaOscura");
            Block(arena, "Muro_Norte_Der", new Vector3(half - side * 0.5f, h * 0.5f, SquareCenter.z + half), new Vector3(side + t, h, t), "MaderaOscura");
            // Its north gate: shut until the leader falls, the only way on to the escape. (2026-11-28, Axel: "al eliminarlo la
            // puerta desaparece, eso no tiene sentido") it slides open beside its doorway, outside the dojo
            var seal = new GameObject("Sello_Norte").transform;
            seal.SetParent(arena, false);
            seal.position = Vector3.zero;
            GameObject north = Block(seal, "Puerta_Norte", new Vector3(0f, h * 0.5f, SquareCenter.z + half), new Vector3(2f * ArenaGateHalfWidth, h, t), "Madera");
            SlidingDoor northDoor = ArenaDoors.Make(north, new Vector3(2f * ArenaGateHalfWidth + 0.1f, 0f, t + 0.05f), false);
            Block(arena, "Muro_Oeste", new Vector3(-half, h * 0.5f, SquareCenter.z), new Vector3(t, h, 2f * half), "MaderaOscura");
            Block(arena, "Muro_Este", new Vector3(half, h * 0.5f, SquareCenter.z), new Vector3(t, h, 2f * half), "MaderaOscura");
            // The south gate stands open beside its doorway from the start and slides shut behind the player
            GameObject gate = Block(arena, "Puerta", new Vector3(0f, h * 0.5f, SquareCenter.z - half), new Vector3(2f * ArenaGateHalfWidth, h, t), "Madera");
            ArenaDoors.Make(gate, new Vector3(2f * ArenaGateHalfWidth + 0.1f, 0f, -(t + 0.05f)), true);

            var zoneGo = new GameObject("Zona") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(arena, false);
            var zoneBox = zoneGo.AddComponent<BoxCollider>();
            zoneBox.isTrigger = true;
            zoneBox.size = new Vector3(2f * half - 1f, 4f, 2f * half - 1f);
            zoneBox.center = new Vector3(0f, 2f, 0f);
            var zone = zoneGo.AddComponent<EnemyZone>();

            // The leader stands in the north half, facing the gate (PlaceEnemy turns it toward the south, where the player comes from)
            Vector3 leaderAt = SquareCenter + new Vector3(0f, 0f, 4f);
            CamposLevelBuilder.PlaceEnemy(arena, EnemySetup.LeaderPrefab, "Jefe", leaderAt, zone, null);
            Enemy boss = arena.Find("Jefe").GetComponent<Enemy>();
            // (2026-11-28, Axel: "que esté esperando meditando mi llegada") he kneels in meditation until the player walks in
            boss.MeditatesAtPost = true;
            EditorUtility.SetDirty(boss);

            // The fight starts once the player is 2 m inside (the gate closes behind, not on him)
            var trigger = new GameObject("Arena") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            trigger.transform.SetParent(arena, false);
            var area = trigger.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.size = new Vector3(2f * half - 4f, 4f, 2f * half - 4f);
            area.center = new Vector3(0f, 2f, 0f);
            var bossArena = trigger.AddComponent<BossArena>();
            bossArena.Configure(boss, new[] { gate }, new[] { northDoor });
            EditorUtility.SetDirty(bossArena);
            // The leader is named on entering (GDD §8: he led the ambush)
            var told = new GameObject("Linea_Lider") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            told.transform.SetParent(arena, false);
            told.transform.position = SquareCenter + new Vector3(0f, 1.5f, -half + 1f);
            var toldBox = told.AddComponent<BoxCollider>();
            toldBox.isTrigger = true;
            toldBox.size = new Vector3(2f * ArenaGateHalfWidth + 2f, 3f, 2f);
            var story = told.AddComponent<StoryTrigger>();
            story.Line = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N2_Arena.asset");
            story.OnlyInChapter = 1;
            if (story.Line == null) Debug.LogError($"{Tag} Falta la línea N2_Arena en {CampaignFolder}: CampaignSetup no se aplicó.");

            // The temple's shrine beside the square, and the aftermath that plays when the leader falls
            var shrine = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Santuario.prefab"), root);
            shrine.name = "Santuario";
            shrine.transform.SetPositionAndRotation(TemplePosition, Quaternion.Euler(0f, 180f, 0f));

            var aftermath = new GameObject("Tras_Jefe").AddComponent<BossAftermath>();
            aftermath.transform.SetParent(root, false);
            aftermath.Arena = bossArena;
            aftermath.Line = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N2_Jefe.asset");
            aftermath.Afterwards = AssetDatabase.LoadAssetAtPath<EnvironmentState>($"{CampaignFolder}/Aldea_Fuego.asset");
            aftermath.BlendSeconds = 8f;   // (2026-11-28) the smoke thickens slowly, the sky stays
            // (2026-12-02) the war horn sounds once when the leader's health reaches zero; it and the escape's music are
            // imported as the rest of the music (preloaded: "la música no se reproduce")
            FeedbackSetup.ConfigureClip(HornClipPath);
            FeedbackSetup.ConfigureClip(EscapeMusicPath);
            aftermath.Horn = AssetDatabase.LoadAssetAtPath<AudioClip>(HornClipPath);
            if (aftermath.Horn == null) Debug.LogError($"{Tag} Falta el clip {HornClipPath} (synth_music.py).");
            // (2026-12-02) before it, his last words; with it, the escape's music (the dojo's fall is wired in BuildDojoCollapse)
            aftermath.DeathLine = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N2_Cenizas.asset");
            aftermath.EscapeMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(EscapeMusicPath);
            if (aftermath.DeathLine == null) Debug.LogError($"{Tag} Falta la línea N2_Cenizas en {CampaignFolder}: CampaignSetup no se aplicó.");
            if (aftermath.EscapeMusic == null) Debug.LogError($"{Tag} Falta el clip {EscapeMusicPath} (synth_music.py).");
            // continuing from N2_CP3 (north of the seal) or from the gorge's (Aldea_Huida, 2026-12-02), the leader has fallen
            aftermath.ClearedAt = new[] { Checkpoint3Id, AldeaHuidaLevelBuilder.Checkpoint4Id, AldeaHuidaLevelBuilder.Checkpoint5Id, AldeaHuidaLevelBuilder.Checkpoint6Id };
            if (aftermath.Line == null || aftermath.Afterwards == null)
                Debug.LogError($"{Tag} Falta la línea N2_Jefe o el estado Aldea_Fuego en {CampaignFolder}: CampaignSetup no se aplicó.");
            EditorUtility.SetDirty(aftermath);
        }

        // ─── The escape: the walled alley behind the temple (2026-12-02) ──────────────

        /// <summary>
        /// (2026-12-02, Josue: "cambia la parte final y agrega un parkour mientras te caen los meteoritos; encierra al
        /// jugador para que no se pueda mover donde quiera") the temple's precinct north of the arena is no longer open
        /// ground with a roof to climb: past the north gate a small yard (the leader's last two men) opens into a walled
        /// alley that zigzags three times across the precinct, each lane closed by coped walls (TownDressing.Wall, with
        /// their invisible top), while the rocks fall. Its parkour, as in level 1's escapes (the forest's vault, slide and
        /// vault; the mountain's climbing walls, mantles and ledges), every obstacle a standard one as wide as its lane:
        /// lane 1 (east) fallen rocks (low vault) and a beam (slide); lane 2 (west) a fallen wall (mantle), a caved-in roof
        /// (climbing wall, 3 m, walked on and dropped from) and a second beam (slide); lane 3 (east) an overturned cart
        /// (medium vault), a fallen roof (ledge, 2.2 m) and a heap of rocks (high vault), then the exit at its east end.
        /// </summary>
        private static void BuildEscape(Transform root)
        {
            var escape = new GameObject(EscapeName).transform;
            escape.SetParent(root, false);

            // The alley's walls: 4 m, coped and closed above (BuildDressing dresses them; TownDressing.Wall adds the top)
            foreach ((string name, float x0, float x1, float z0, float z1) in AlleyWalls)
                Block(escape, name, new Vector3((x0 + x1) * 0.5f, BarricadeHeight * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, BarricadeHeight, z1 - z0), "Piedra");

            // The obstacles, each across its whole lane (yaw 90: run east; −90: run west)
            GameObject Obstacle(ParkourObstacleType type, string name, float x, float lane0, float lane1, float yaw, float height, float depth)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), escape);
                go.name = name;
                go.transform.SetPositionAndRotation(new Vector3(x, 0f, (lane0 + lane1) * 0.5f), Quaternion.Euler(0f, yaw, 0f));
                if (type == ParkourObstacleType.SlideBar) ParkourObstaclePrefabs.BuildSlideBar(go, lane1 - lane0, height, depth, Materials["Carbon"]);
                else ParkourObstaclePrefabs.SetBoxSize(go, lane1 - lane0, height, depth);
                return go;
            }
            ParkourObstacleSpec Spec(ParkourObstacleType type) => ParkourStandard.Spec(type);
            var low = Spec(ParkourObstacleType.LowVault);
            var medium = Spec(ParkourObstacleType.MediumVault);
            var high = Spec(ParkourObstacleType.HighVault);
            var slide = Spec(ParkourObstacleType.SlideBar);
            var mantle = Spec(ParkourObstacleType.Mantle);
            var climb = Spec(ParkourObstacleType.ClimbWall);
            var ledge = Spec(ParkourObstacleType.Ledge);
            // Lane 1, east from the yard
            Obstacle(ParkourObstacleType.LowVault, "Rocas_Carril_1", 10f, Lane1Z0, Lane1Z1, 90f, low.Height, low.Depth);
            Obstacle(ParkourObstacleType.SlideBar, "Viga_Carril_1", 14.5f, Lane1Z0, Lane1Z1, 90f, slide.Height, slide.Depth);
            // Lane 2, west across the precinct
            Obstacle(ParkourObstacleType.Mantle, "Muro_Caido_Carril_2", 14f, Lane2Z0, Lane2Z1, -90f, mantle.Height, mantle.Depth);
            Obstacle(ParkourObstacleType.ClimbWall, "Tejado_Caido_Carril_2", 5f, Lane2Z0, Lane2Z1, -90f, climb.Height, ClimbPlatformDepth);
            Obstacle(ParkourObstacleType.SlideBar, "Viga_Carril_2", -11f, Lane2Z0, Lane2Z1, -90f, slide.Height, slide.Depth);
            // Lane 3, east to the exit
            Obstacle(ParkourObstacleType.MediumVault, "Carro_Carril_3", -14f, Lane3Z0, Lane3Z1, 90f, medium.Height, medium.Depth);
            Obstacle(ParkourObstacleType.Ledge, "Repisa_Carril_3", -6f, Lane3Z0, Lane3Z1, 90f, ledge.Height, LedgePlatformDepth);
            Obstacle(ParkourObstacleType.HighVault, "Rocas_Carril_3", 9f, Lane3Z0, Lane3Z1, 90f, high.Height, high.Depth);

            // Over each beam the rest of what fell (charred planks to the walls' height): a tunnel, not a bar to jump
            foreach (string beam in new[] { "Viga_Carril_1", "Viga_Carril_2" })
            {
                Transform bar = escape.Find(beam);
                float bottom = slide.Height + ParkourStandard.SlideBarThickness, lane = beam.EndsWith("1") ? Lane1Z1 - Lane1Z0 : Lane2Z1 - Lane2Z0;
                TownDressing.Part(_town, escape, beam + "_Escombros", bar.position + bar.forward * slide.Depth * 0.5f + Vector3.up * (bottom + (BarricadeHeight - bottom) * 0.5f),
                                  new Vector3(slide.Depth, BarricadeHeight - bottom, lane), "Carbon", collider: true);
            }

            BuildRockfall(root, escape);
        }

        /// <summary>
        /// (2026-11-28, Axel: "que cuando todo haya acabado comiencen a caer piedras donde tengamos que correr para escapar";
        /// 2026-12-02, Josue: the alley's parkour under them) after the leader the mountain gives way over the village
        /// (FallingRocks) and the rocks rain on the alley; the obstacles dressed as what fell (rocks, beams, a wall, roofs,
        /// a cart, and over the gorge of Aldea_Huida); torches on the alley's walls light the way and flames burn on its walls' tops.
        /// </summary>
        private static void BuildRockfall(Transform root, Transform escape)
        {
            var rockPrefabs = new GameObject[4];
            for (int i = 0; i < 4; i++) rockPrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Roca_{i}.prefab");
            if (System.Array.IndexOf(rockPrefabs, null) >= 0) { Debug.LogError($"{Tag} Faltan las rocas del bosque ({ForestPrefabs}/Roca_N)."); return; }
            var rng = new System.Random(2812);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            GameObject Rock(Transform parent, string name, Vector3 at, float height)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(rockPrefabs[rng.Next(4)], parent);
                go.name = name;
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)));
                foreach (Collider col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                Renderer[] rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    go.transform.localScale = go.transform.localScale * (height / Mathf.Max(0.05f, b.size.y));
                }
                return go;
            }

            // The vaults are rocks that fell already: their boxes hidden, rocks along them from wall to wall
            foreach (string name in new[] { "Rocas_Carril_1", "Rocas_Carril_3" })
            {
                Transform vault = escape.Find(name);
                ParkourObstacle o = vault.GetComponent<ParkourObstacle>();
                ParkourObstacleSpec spec = ParkourStandard.Spec(o.Type);
                foreach (MeshRenderer r in vault.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
                float lane0 = name.EndsWith("1") ? Lane1Z0 : Lane3Z0, lane1 = name.EndsWith("1") ? Lane1Z1 : Lane3Z1;
                Vector3 middle = vault.position + vault.forward * spec.Depth * 0.5f;
                for (float z = lane0 + 0.4f; z < lane1 - 0.2f; z += R(0.6f, 0.9f))
                    Rock(vault, $"Roca_{z:0.0}", new Vector3(middle.x, 0.02f, z), spec.Height + R(0.05f, 0.2f));
            }
            TownDressing.SkinObstacle(_town, escape.Find("Viga_Carril_1")?.gameObject, "Carbon");
            TownDressing.SkinObstacle(_town, escape.Find("Viga_Carril_2")?.gameObject, "Carbon");
            TownDressing.SkinObstacle(_town, escape.Find("Muro_Caido_Carril_2")?.gameObject, "Piedra");
            TownDressing.SkinObstacle(_town, escape.Find("Tejado_Caido_Carril_2")?.gameObject, "MaderaVieja");
            TownDressing.SkinObstacle(_town, escape.Find("Carro_Carril_3")?.gameObject, "MaderaVieja");
            TownDressing.SkinObstacle(_town, escape.Find("Repisa_Carril_3")?.gameObject, "MaderaVieja");
            foreach ((string name, float x0, float x1, float z0, float z1) in AlleyWalls) TownDressing.Wall(_town, escape.Find(name), 0.3f, 3.5f);

            // The torches that light the way, on the alley's walls at a lane's side, and the flames on the walls' tops
            var torchMats = new Dictionary<string, Material> { ["Vigas"] = Materials["MaderaOscura"], ["Carbon"] = Materials["Carbon"] };
            var way = new GameObject("Camino_Iluminado").transform;   // (its exit's lantern is in Aldea_Huida since 2026-12-02)
            way.SetParent(escape, false);
            int k = 0;
            void Torch(float x, float wallFaceZ, float outward) =>
                TownDressing.Torch(torchMats, way, $"Antorcha_{k++}", new Vector3(x, 2.6f, wallFaceZ + outward * 0.25f), new Vector3(0f, 0f, outward), 9f, 2.4f);
            Torch(12f, Lane1Z0, 1f);
            Torch(19f, Lane2Z0, 1f); Torch(0f, Lane2Z0, 1f); Torch(-16f, Lane2Z0, 1f);
            Torch(-18f, Lane3Z0, 1f); Torch(-2f, Lane3Z0, 1f); Torch(14f, Lane3Z0, 1f);
            var flames = new GameObject("Llamas_Muros").transform;
            flames.SetParent(escape, false);
            foreach (Vector3 at in new[] { new Vector3(-12f, 0f, Lane2Z0 - 0.3f), new Vector3(8f, 0f, Lane2Z0 - 0.3f), new Vector3(-4f, 0f, Lane3Z0 - 0.3f), new Vector3(16f, 0f, Lane3Z0 - 0.3f), new Vector3(4f, 0f, Lane3Z1 + 0.3f) })
                TownDressing.Fire(flames, $"Llama_{at.x:0}_{at.z:0}", at + Vector3.up * (BarricadeHeight + 0.25f), new Vector3(1.4f, 0.2f, 0.4f));

            // The rocks that fall from the mountain once the leader is down, over the yard and the alley
            var fall = new GameObject("Derrumbe_Montana").transform;
            fall.SetParent(escape, false);
            // (2026-12-02) the catapults' burning stones: each template a rock in its fire (FireEffects.Fireball)
            var templates = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                templates[i] = BurningStone(fall, $"Plantilla_Roca_{i}", new Vector3(0f, -50f, 150f), R(1.3f, 1.8f), rockPrefabs[i]);
                templates[i].SetActive(false);
            }
            var dustGo = new GameObject("Polvo_Rocas");
            dustGo.transform.SetParent(fall, false);
            dustGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var dust = dustGo.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.5f);
            main.startColor = new Color(0.5f, 0.46f, 0.4f, 0.6f);
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.15f;
            var emission = dust.emission;
            emission.rateOverTime = 0f;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.8f;
            var dr = dustGo.GetComponent<ParticleSystemRenderer>();
            dr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            dr.shadowCastingMode = ShadowCastingMode.Off;
            var rocks = fall.gameObject.AddComponent<FallingRocks>();
            rocks.Arena = root.GetComponentInChildren<BossArena>();
            // over the yard, the alley, the gorge and (through its roof's cracks) the cave of Aldea_Huida, to its mouth
            rocks.Area = new Rect(-VillageHalf + 0.5f, SquareCenter.z + ArenaHalf + 0.5f, 2f * VillageHalf - 1f, AldeaHuidaLevelBuilder.MouthZ - 3f - (SquareCenter.z + ArenaHalf + 0.5f));
            rocks.Covered = AldeaHuidaLevelBuilder.CaveCover;
            rocks.StartDelay = 1.2f;
            rocks.Templates = templates;
            rocks.Dust = dust;
            var thuds = new List<AudioClip>();
            for (int i = 0; i < 5; i++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/ThirdParty/Kenney/Audio/Impact/impactSoft_heavy_00{i}.ogg");
                if (clip != null) thuds.Add(clip);
            }
            rocks.Thuds = thuds.ToArray();
            EditorUtility.SetDirty(rocks);
        }

        /// <summary>
        /// (2026-12-02) a catapult's stone: the forest's rock <paramref name="prefab"/> (no colliders, not static) of
        /// <paramref name="height"/> m inside its fire, under an unscaled root at <paramref name="at"/>.
        /// </summary>
        private static GameObject BurningStone(Transform parent, string name, Vector3 at, float height, GameObject prefab)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            rock.name = "Roca";
            rock.transform.localPosition = Vector3.zero;
            foreach (Collider col in rock.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            Renderer[] rs = rock.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                rock.transform.localScale = rock.transform.localScale * (height / Mathf.Max(0.05f, b.size.y));
                b = rs[0].bounds;   // scaled: its middle on the root
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                rock.transform.position += at - b.center;
            }
            foreach (Renderer r in rs) r.shadowCastingMode = ShadowCastingMode.Off;
            FireEffects.Fireball(root.transform, "Fuego", height * 0.6f);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                t.gameObject.isStatic = false;
            }
            return root;
        }

        // ─── Start, checkpoints and the route ────────────────────────────────────────

        private static void BuildStartAndCheckpoints(Transform root)
        {
            var start = new GameObject(StartId).AddComponent<ChapterStart>();
            start.Id = StartId;
            start.transform.SetParent(root, false);
            start.transform.SetPositionAndRotation(StartPosition, Quaternion.identity);

            foreach ((string id, Vector3 at) in new[]
                     {
                         (Checkpoint1Id, new Vector3(HouseX, HouseWallHeight, Checkpoint1Z)), (Checkpoint2Id, new Vector3(0f, 0f, Checkpoint2Z)),
                         (Checkpoint3Id, new Vector3(-1f, 0f, Checkpoint3Z)),
                     })
            {
                var cp = new GameObject(id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                cp.transform.SetParent(root, false);
                cp.transform.SetPositionAndRotation(at, Quaternion.identity);
                var box = cp.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, 1.5f, 0f);
                box.size = new Vector3(2f * RoadHalfWidth + 6f, 3f, 1f);
                cp.AddComponent<Checkpoint>().Id = id;
            }

            // The routes the test plays stretch by stretch with the keys (2026-11-17): each point names how its stretch is
            // played (Calle, Tejado, Tabla and Bajada are walked)
            Route(root, RouteName, RoutePoints);
            Route(root, EscapeRouteName, EscapePoints);
            Route(root, SecretRouteName, SecretPoints);
        }

        /// <summary>The street, from the start to the arena's gate.</summary>
        public static readonly (Vector3 point, string action)[] RoutePoints =
        {
            (new Vector3(1.2f, 0f, StartPosition.z), "Calle"),
            (new Vector3(4.2f, 0f, CartZ), "Mantle"),
            (new Vector3(6.9f, CartHeight, CartZ), "Cornisa"),
            (new Vector3(PlankX, HouseWallHeight, CartZ), "Tejado"),
            (new Vector3(PlankX, HouseWallHeight, 97.4f), "Tabla"),
            (new Vector3(PlankX, HouseWallHeight, 106.5f), "Bajada"),
            (new Vector3(4.5f, 0f, 106.5f), "Calle"),
            (new Vector3(1.2f, 0f, GateBeamZ - 5f), "Calle"),
            (new Vector3(1.2f, 0f, GateBeamZ + 5f), "Calle"),
            (new Vector3(1.2f, 0f, 139f), "Fin"),
        };

        /// <summary>The escape (2026-12-02), from the arena's north gate through the yard, the alley's lanes and the gorge to the exit.</summary>
        public static readonly (Vector3 point, string action)[] EscapePoints =
        {
            (new Vector3(-1f, 0f, 158.5f), "Calle"),
            (new Vector3(3f, 0f, 162.7f), "Calle"),
            (new Vector3(7.5f, 0f, 162.7f), "Vault"),
            (new Vector3(12.5f, 0f, 162.7f), "Slide"),
            (new Vector3(17f, 0f, 162.7f), "Calle"),
            (new Vector3(20f, 0f, 162.7f), "Calle"),
            (new Vector3(20f, 0f, 168f), "Calle"),
            (new Vector3(16f, 0f, 168f), "Mantle"),
            (new Vector3(13.2f, 1.3f, 168f), "Calle"),
            (new Vector3(8f, 0f, 168f), "Escalada"),
            (new Vector3(2.5f, 3f, 168f), "Calle"),
            (new Vector3(-2.5f, 3f, 168f), "Bajada"),
            (new Vector3(-6f, 0f, 168f), "Slide"),
            (new Vector3(-14f, 0f, 168f), "Calle"),
            (new Vector3(-20f, 0f, 168f), "Calle"),
            (new Vector3(-20f, 0f, 173.5f), "VaultMedio"),
            (new Vector3(-10f, 0f, 173.5f), "Cornisa"),
            (new Vector3(-4.5f, 2.2f, 173.5f), "Calle"),
            (new Vector3(0.5f, 2.2f, 173.5f), "Bajada"),
            (new Vector3(5f, 0f, 173.5f), "VaultAlto"),
            (new Vector3(12f, 0f, 173.5f), "Calle"),
            (new Vector3(19.4f, 0f, 173.5f), "Calle"),
            // (2026-12-02) the gorge, in Aldea_Huida
            (new Vector3(19.4f, 0f, 189f), "Cornisa"),
            (new Vector3(19.4f, 2.2f, 197f), "Salto"),
            (new Vector3(19.4f, 2.2f, 203.5f), "Slide"),
            (new Vector3(19.4f, 2.2f, 207.5f), "Escalada"),
            (new Vector3(19.4f, 5.2f, 212f), "Calle"),
            (new Vector3(19.4f, 5.2f, 216.5f), "Salto"),
            (new Vector3(19.4f, 5.2f, 222f), "Slide"),
            (new Vector3(19.4f, 5.2f, 226.5f), "Salto"),
            (new Vector3(19.4f, 3.7f, 234f), "Cornisa"),
            (new Vector3(19.4f, 5.9f, 242f), "Salto"),
            (new Vector3(19.4f, 5.9f, 249.3f), "Slide"),
            (new Vector3(19.4f, 5.9f, 252.5f), "VaultMedio"),
            (new Vector3(19.4f, 5.9f, 256.3f), "Mantle"),
            (new Vector3(19.4f, 7.2f, 260f), "Fin"),
        };

        /// <summary>The secret: from the climbed roof, a running jump east onto the storehouse.</summary>
        public static readonly (Vector3 point, string action)[] SecretPoints =
        {
            (new Vector3(8.2f, HouseWallHeight, SecretStoreCenter.z), "Salto"),
            (new Vector3(SecretStoreCenter.x, HouseWallHeight, SecretStoreCenter.z), "Fin"),
        };

        private static void Route(Transform root, string name, (Vector3 point, string action)[] points)
        {
            var route = new GameObject(name).transform;
            route.SetParent(root, false);
            for (int i = 0; i < points.Length; i++)
            {
                var p = new GameObject($"Punto_{i}_{points[i].action}").transform;
                p.SetParent(route, false);
                p.position = points[i].point;
            }
        }

        // ─── The street's parkour, the closed sides and the secret (2026-11-17) ───────

        /// <summary>
        /// What makes level 2 a parkour level (GDD §9, §10; the audit of 2026-11-17 found one ledge, and every fight, the
        /// leader and the exit could be walked around): the barricade across the whole village with the climb, the roofs and
        /// the plank over it; the gate's fallen beam with its walls; the square's sides closed; the escape's pocket closed;
        /// the secret's storehouse with a kanabo; and the hints of the new combinations.
        /// </summary>
        private static void BuildParkour(Transform root)
        {
            var parkour = new GameObject("Parkour").transform;
            parkour.SetParent(root, false);
            float barricadeZ = (BarricadeZ0 + BarricadeZ1) * 0.5f, barricadeD = BarricadeZ1 - BarricadeZ0;
            float eastFront = HouseX - HouseWidth * 0.5f, eastBack = HouseX + HouseWidth * 0.5f;

            // The barricade: high on both sides, lower under the plank (still out of any reach from the ground)
            Block(parkour, "Barricada_Oeste", new Vector3((-VillageHalf + eastFront) * 0.5f, BarricadeHeight * 0.5f, barricadeZ), new Vector3(eastFront + VillageHalf, BarricadeHeight, barricadeD), "MaderaOscura");
            Block(parkour, "Barricada_Centro", new Vector3(HouseX, BarricadeLowHeight * 0.5f, barricadeZ), new Vector3(HouseWidth, BarricadeLowHeight, barricadeD), "MaderaOscura");
            Block(parkour, "Barricada_Este", new Vector3((eastBack + VillageHalf) * 0.5f, BarricadeHeight * 0.5f, barricadeZ), new Vector3(VillageHalf - eastBack, BarricadeHeight, barricadeD), "MaderaOscura");

            // The burnt cart against the climbed house (a standard mantle, its face toward the street)
            var cart = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.Mantle), parkour);
            cart.name = "Carro_Quemado";
            cart.transform.SetPositionAndRotation(new Vector3(eastFront - CartDepth, 0f, CartZ), Quaternion.Euler(0f, 90f, 0f));
            ParkourObstaclePrefabs.SetBoxSize(cart, CartWidth, CartHeight, CartDepth);

            // The plank from the roof of z 92 to the roof of z 110, over the barricade (a hair above both roofs)
            float plankZ0 = HouseZ[1] + HouseDepth * 0.5f - 0.4f, plankZ1 = HouseZ[2] - HouseDepth * 0.5f + 0.4f;
            TownDressing.Part(_town, parkour, "Tabla", new Vector3(PlankX, HouseWallHeight + 0.03f, (plankZ0 + plankZ1) * 0.5f), new Vector3(PlankWidth, 0.12f, plankZ1 - plankZ0),
                              "MaderaVieja", collider: true);

            // The gate's walls behind the houses. (2026-11-28, Axel: "elimina la viga innecesaria") its fallen beam is gone: the
            // gate is open once its guards fall (BuildGates)
            for (int s = -1; s <= 1; s += 2)
                Block(parkour, $"Muro_Porton_{(s < 0 ? "Oeste" : "Este")}", new Vector3(s * (eastFront + VillageHalf) * 0.5f, BarricadeHeight * 0.5f, GateBeamZ + 0.5f),
                      new Vector3(VillageHalf - eastFront, BarricadeHeight, 1f), "MaderaOscura");

            // The square's sides: the temple's outer walls from the arena to the village's edges
            float arenaOut = ArenaHalf + 0.25f;
            for (int s = -1; s <= 1; s += 2)
                Block(parkour, $"Muro_Templo_{(s < 0 ? "Oeste" : "Este")}", new Vector3(s * (arenaOut + VillageHalf) * 0.5f, BarricadeHeight * 0.5f, TempleWallZ),
                      new Vector3(VillageHalf - arenaOut, BarricadeHeight, 2f), "Piedra");

            // P58 (2026-11-27, Axel: the village was too open): compound walls behind the street's houses, from the palisade
            // to the temple's walls, so the alleys between the houses end in small yards instead of strips running to the
            // invisible edges and through the houses behind (which have no colliders). East, from the alley north of the
            // first house to the barricade, the wall stands back behind the secret's storehouse: its yard stays walkable
            // (a fall from the store lands there and walks back out through the alley).
            float yardZ0 = HouseZ[0] + HouseDepth * 0.5f, yardX = BackYardX;
            void BackWall(string name, float x0, float x1, float z0, float z1) =>
                Block(parkour, name, new Vector3((x0 + x1) * 0.5f, BarricadeHeight * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, BarricadeHeight, z1 - z0), "Piedra");
            BackWall("Cerca_Trasera_Oeste", -eastBack - 0.5f, -eastBack, PalisadeZ, TempleWallZ);
            BackWall("Cerca_Trasera_Este_Sur", eastBack, eastBack + 0.5f, PalisadeZ, yardZ0);
            BackWall("Cerca_Trasera_Este_Patio", eastBack, yardX + 0.5f, yardZ0 - 0.5f, yardZ0);
            BackWall("Cerca_Trasera_Este_Almacen", yardX, yardX + 0.5f, yardZ0 - 0.5f, BarricadeZ0 + 0.5f);
            BackWall("Cerca_Trasera_Este_Norte", eastBack, eastBack + 0.5f, BarricadeZ1 - 0.5f, TempleWallZ);
            // and the temple's precinct, past the arena, walled on its west side up to the escape alley's last wall
            BackWall("Cerca_Templo_Oeste", -VillageHalf, -VillageHalf + 0.5f, TempleWallZ, Lane3Z1 + AlleyWallThickness);

            // The secret: a storehouse level with the climbed roof, 1.5 m east of it, with a kanabo on top
            Vector3 store = SecretStoreCenter;
            Block(parkour, "Almacen_Secreto", new Vector3(store.x, HouseWallHeight * 0.5f, store.z), new Vector3(2f * SecretStoreHalfX, HouseWallHeight, 2f * SecretStoreHalfZ), "Madera");
            // (P54: a sprinting jump lands 4.8 to 6.0 m past the roof's edge, the store ends 5.5 m past it: a plank railing
            // along its far edge, on Ground and not a vault, keeps the long jumps on top instead of over the side)
            TownDressing.Part(_town, parkour, "Almacen_Secreto_Baranda", new Vector3(store.x + SecretStoreHalfX - 0.1f, HouseWallHeight + 0.5f, store.z),
                              new Vector3(0.2f, 1f, 2f * SecretStoreHalfZ), "MaderaVieja", Quaternion.identity, collider: true);
            var kanabo = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponSetup.KanaboPickup);
            if (kanabo == null) Debug.LogError($"{Tag} Falta {WeaponSetup.KanaboPickup}: aplica WeaponSetup.");
            else
            {
                var pickup = (GameObject)PrefabUtility.InstantiatePrefab(kanabo, parkour);
                pickup.name = "Secreto_Kanabo";
                pickup.transform.SetPositionAndRotation(new Vector3(store.x, HouseWallHeight, store.z), Quaternion.Euler(0f, 30f, 0f));
            }

            // Their look: charred and old wood, the temple's walls in plaster under tiles
            foreach ((string name, string material) in new[]
                     {
                         ("Muro_Porton_Oeste", "MaderaVieja"), ("Muro_Porton_Este", "MaderaVieja"), ("Almacen_Secreto", "MaderaVieja"),
                     })
                TownDressing.Skin(_town, parkour.Find(name), material);
            for (int s = -1; s <= 1; s += 2) TownDressing.Wall(_town, parkour.Find($"Muro_Templo_{(s < 0 ? "Oeste" : "Este")}"), 0.3f, 3.5f);
            foreach (string wall in BackWalls) TownDressing.Wall(_town, parkour.Find(wall), 0.3f, 3.5f);
            // (2026-11-28, Axel: "en la aldea siguen los cubos gigantes sin sentido: tenían que ser barricadas de guerra") the
            // barricade: stakes, broken planks and rubble over its hidden solid blocks
            if (WarProps.UseSettlementMaterials())
            {
                int seed = 11;
                // (2026-11-28, Axel: "parecen troncos, figuras perfectas") heaps of crates, cloth, stones and weapons instead
                foreach (string name in new[] { "Barricada_Oeste", "Barricada_Centro", "Barricada_Este" })
                    WarProps.Heap(parkour.Find(name), seed++, -1f);
            }
            TownDressing.SkinObstacle(_town, cart, "Carbon");
            // (Axel: "no hay ningún carro para subir") the cart reads as one: two wheels on its street side, its shafts on the ground
            for (int k = -1; k <= 1; k += 2)
            {
                var wheel = TownDressing.Part(_town, parkour, $"Carro_Rueda_{k}", new Vector3(eastFront - CartDepth - 0.08f, 0.5f, CartZ + k * 0.85f),
                                              new Vector3(0.12f, 1f, 1f), "MaderaVieja", Quaternion.Euler(45f, 0f, 0f));
                TownDressing.Part(_town, parkour, $"Carro_Rueda_{k}_Cruz", wheel.transform.position, new Vector3(0.14f, 1f, 1f), "Carbon", Quaternion.identity);
                TownDressing.Part(_town, parkour, $"Carro_Vara_{k}", new Vector3(eastFront - CartDepth - 1.3f, 0.25f, CartZ + k * 0.55f),
                                  new Vector3(2.4f, 0.1f, 0.1f), "MaderaVieja", Quaternion.Euler(0f, k * 4f, -12f));
            }

            // The hints of the new combinations (level 1 taught each move; these say where the way is)
            var hints = new GameObject("Avisos").transform;
            hints.SetParent(root, false);
            void Hint(string name, Vector3 min, Vector3 max, string text)
            {
                var go = new GameObject(name) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                go.transform.SetParent(hints, false);
                go.transform.position = (min + max) * 0.5f;
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = max - min;
                go.AddComponent<TutorialZone>().Text = text;
            }
            Hint("Aviso_Barricada", new Vector3(-VillageHalf, -0.5f, 85f), new Vector3(eastFront - CartDepth - 0.2f, 3f, BarricadeZ0),
                 "[SUBIR] La barricada cierra la calle: sube al carro quemado junto a la casa de la derecha con ESPACIO, luego a su tejado y cruza por la tabla");
            // (2026-12-02) the escape's alley: where it starts, and the two moves that need a key (the vaults are automatic)
            Hint("Aviso_Huida", new Vector3(-YardHalf, -0.5f, Checkpoint3Z + 1f), new Vector3(YardHalf, 3f, Lane1Z1),
                 "[CORRE] Caen rocas: sigue el callejón saltando, deslizándote y trepando");
            Hint("Aviso_Viga", new Vector3(11f, -0.5f, Lane1Z0), new Vector3(14.5f, 3f, Lane1Z1),
                 "[DESLIZARSE] Corre y pulsa C para pasar bajo la viga");
            Hint("Aviso_Tejado_Caido", new Vector3(5f, -0.5f, Lane2Z0), new Vector3(12.5f, 3f, Lane2Z1),
                 "[ESCALAR] Pulsa ESPACIO contra el tejado caído y otra vez arriba para subir");
        }

        // ─── The encounters' ways out (P54) ───────────────────────────────────────────

        /// <summary>
        /// Each encounter shuts its way on while its guards stand (decision P54, approach A: the entrance stays open): fallen
        /// beams around the burnt cart (the only way onto the roofs), charred planks heaped under the gate's beam, an
        /// overturned cart across the arena's gate, and rubble across the way into the escape's alley. The archers on the west and
        /// east roofs are not reached on foot: they do not hold a gate.
        /// </summary>
        private static void BuildGates(Transform root)
        {
            Transform encounters = root.Find("Encuentros");
            Enemy[] Guards(int zone) => encounters.GetComponentsInChildren<Enemy>()
                .Where(e => e.name.EndsWith($"_{zone}") || e.name.Contains($"_{zone}A") || e.name.Contains($"_{zone}B"))
                .Where(e => !e.name.StartsWith("Arquero")).ToArray();
            GameObject Piece(Transform parent, string name, Vector3 center, Vector3 size, string material, float yaw = 0f, float roll = 0f) =>
                TownDressing.Part(_town, parent, name, center, size, material, Quaternion.Euler(0f, yaw, roll), collider: true);
            var gates = new GameObject("Cierres").transform;
            gates.SetParent(root, false);
            float eastFront = HouseX - HouseWidth * 0.5f, cartX = eastFront - CartDepth;

            // 1: the beams fallen around the cart, in front and at both ends
            var beams = new GameObject("Vigas_Carro").transform;
            beams.SetParent(gates, false);
            Piece(beams, "Frente", new Vector3(cartX - 0.6f, 1.2f, CartZ), new Vector3(0.8f, 2.4f, CartWidth + 1.2f), "Carbon", 4f);
            Piece(beams, "Sur", new Vector3((cartX - 0.2f + eastFront) * 0.5f, 1.2f, CartZ - CartWidth * 0.5f - 0.3f), new Vector3(eastFront - cartX + 0.2f, 2.4f, 0.6f), "Vigas", 0f, 3f);
            Piece(beams, "Norte", new Vector3((cartX - 0.2f + eastFront) * 0.5f, 1.2f, CartZ + CartWidth * 0.5f + 0.3f), new Vector3(eastFront - cartX + 0.2f, 2.4f, 0.6f), "Vigas", 0f, -3f);
            LevelEdges.Gate(gates, "Salida_Encuentro_1", Guards(1), new[] { beams.gameObject }, new Vector3(cartX - 2.5f, 1.5f, CartZ), new Vector3(3f, 3f, 6f));

            // 2: charred planks heaped in front of the gate's beam, up over its top
            GameObject planks = Piece(gates, "Escombros_Porton", new Vector3(0f, 1.6f, GateBeamZ - 1.05f), new Vector3(2f * eastFront - 0.4f, 3.2f, 0.7f), "Carbon");
            LevelEdges.Gate(gates, "Salida_Encuentro_2", Guards(2), new[] { planks }, new Vector3(0f, 1.5f, GateBeamZ - 3f), new Vector3(2f * eastFront, 3f, 3f));

            // 3: a cart overturned across the arena's gate
            float arenaSouth = SquareCenter.z - ArenaHalf;
            GameObject cart = Piece(gates, "Carro_Arena", new Vector3(0f, 1.2f, arenaSouth - 0.8f), new Vector3(2f * ArenaGateHalfWidth + 1.2f, 2.4f, 1.2f), "MaderaVieja", 3f);
            LevelEdges.Gate(gates, "Salida_Encuentro_3", Guards(3), new[] { cart }, new Vector3(0f, 1.5f, arenaSouth - 3f), new Vector3(2f * ArenaGateHalfWidth + 4f, 3f, 3f));

            // 4: (2026-12-02) beams and rubble across the yard's way into the escape's alley, as high as its walls (no ledge to grab)
            float laneZ = (Lane1Z0 + Lane1Z1) * 0.5f, laneW = Lane1Z1 - Lane1Z0;
            GameObject rubble = Piece(gates, "Escombros_Callejon", new Vector3(YardHalf + 0.5f, BarricadeHeight * 0.5f, laneZ), new Vector3(1f, BarricadeHeight, laneW), "Carbon");
            LevelEdges.Gate(gates, "Salida_Encuentro_4", Guards(4), new[] { rubble }, new Vector3(YardHalf - 1.5f, 1.5f, laneZ), new Vector3(3f, 3f, laneW));
        }

        // ─── The air before the fire (2026-11-17: the village was clean until the leader fell) ─

        /// <summary>
        /// The village still smoking by day (CampaignSetup, GDD §22): smoke with embers over the burnt houses and the
        /// barricade, dust along the street, creaking wood and the battle far away; and small fires at the barricade's feet
        /// (they burn from the start: it is what closes the way).
        /// </summary>
        private static void BuildAtmosphere(Transform root)
        {
            var air = new GameObject("Atmosfera").transform;
            air.SetParent(root, false);
            var blend = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            var additive = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            if (blend == null || additive == null) Debug.LogError($"{Tag} Faltan los materiales de partículas de ImpactEffectsSetup.");
            Vector3[] smokes = { new Vector3(-11f, 3.5f, 72f), new Vector3(-6f, 4.5f, 100.5f), new Vector3(15f, 4.5f, 100.5f), new Vector3(-11f, 3.5f, 128f), new Vector3(-17f, 4f, 165f) };
            for (int i = 0; i < smokes.Length; i++)
            {
                FireEffects.SmokeColumn(air, $"Humo_{i}", smokes[i]);   // (2026-11-20) the flipbook's smoke and its embers
            }
            ParticleSystem dust = AsentamientoLevelBuilder.Particles(air, "Polvo", new Vector3(0f, 2.5f, 110f), blend, max: 160, rate: 16f, life: 10f, size: (0.03f, 0.07f), speed: (0.02f, 0.08f),
                                                                    color: new Color(0.85f, 0.8f, 0.7f, 0.35f), shapeRadius: 0f, sizeGrows: false);
            dust.transform.rotation = Quaternion.identity;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 4f, 80f);
            // (2026-11-28, Axel: "llamas flotantes encima") no flames over the barricades: small fires burn on the ground at
            // their feet, where the heap caught
            TownDressing.Fire(air, "Llamas_Barricada_Oeste", new Vector3(-9f, 0.15f, BarricadeZ0 - 1.2f), new Vector3(1.6f, 0.3f, 0.8f));
            TownDressing.Fire(air, "Llamas_Barricada_Este", new Vector3(18.5f, 0.15f, BarricadeZ0 - 1.2f), new Vector3(1.4f, 0.3f, 0.8f));
            AsentamientoLevelBuilder.Sound(air, "Crujidos_A", new Vector3(8f, 4f, 100f), CampaignSetup.Clip("Madera"), 0.7f, 2f, 22f);
            AsentamientoLevelBuilder.Sound(air, "Crujidos_B", new Vector3(-6f, 4f, 128f), CampaignSetup.Clip("Madera"), 0.6f, 2f, 22f);
            AsentamientoLevelBuilder.Sound(air, "Batalla_Lejana", new Vector3(0f, 10f, 140f), CampaignSetup.Clip("Batalla"), 0.12f, 45f, 90f);
        }

        // ─── The village's edges and the falls ───────────────────────────────────────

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
            }
            // (2026-12-01: the player must not leave the level) four walls from under the ground to 40 m, far above any
            // roof, the dojo or a jump from them; the south one at the palisade, which a running jump from the roofs of
            // z 72 cleared, and the sides from z 58 (south of it, as before) to the north wall. (2026-12-01, Josue:
            // "que no se pueda ir por fuera de los muros que rodean el área jugable") the south one over the palisade itself,
            // posts, gate pillars and lintel inside it, so nothing of the palisade is stood on or slipped under the lintel
            const float bottom = -2f, top = 40f;
            float southZ = PalisadeZ - 0.2f, northZ = NorthZ + 2f;
            float midZ = (SouthZ - 2f + northZ) * 0.5f, depth = northZ - SouthZ + 2.5f, h = top - bottom, y = (top + bottom) * 0.5f;
            Wall("Oeste", new Vector3(-HalfWidth - 1f, y, midZ), new Vector3(1f, h, depth));
            Wall("Este", new Vector3(HalfWidth + 1f, y, midZ), new Vector3(1f, h, depth));
            // (2026-12-02) open over the gorge, which its own cliffs close (Aldea_Huida)
            float northX0 = -HalfWidth - 2f, northX1 = GorgeX0 - AlleyWallThickness;
            Wall("Norte", new Vector3((northX0 + northX1) * 0.5f, y, northZ), new Vector3(northX1 - northX0, h, 1f));
            Wall("Sur", new Vector3(0f, y, southZ), new Vector3(2f * HalfWidth + 4f, h, 1f));
            // (2026-12-01, Josue) the coped walls around the play area (the compound walls behind the houses, P58, and the
            // temple's outer walls) are closed above by their own invisible wall (TownDressing.BlockTop, in BuildDressing)
            // (2026-12-01, Josue: cubes he placed behind the walls, "el jugador no puede estar ahí") wherever the player still
            // gets outside the walled village it goes back to its last checkpoint: the street inside the palisade and the
            // compound walls, the secret storehouse's yard (east, to the barricade) and the temple's precinct to the exit
            var keep = bounds.gameObject.AddComponent<VillageBounds>();
            float wallX = HouseX + HouseWidth * 0.5f + 0.5f, yardZ = HouseZ[0] + HouseDepth * 0.5f - 1f;
            keep.Areas = new[]
            {
                new Rect(-wallX, PalisadeZ - 1f, 2f * wallX, TempleWallZ + 1.5f - (PalisadeZ - 1f)),
                new Rect(wallX - 1f, yardZ, BackYardX + 1f - (wallX - 1f), BarricadeZ1 - yardZ),
                new Rect(-HalfWidth - 1f, TempleWallZ - 2f, 2f * HalfWidth + 2f, northZ + 2f - (TempleWallZ - 2f)),
                // (2026-12-02) the gorge and its cave; (2026-12-02, Axel: "en la salida de la cueva el jugador entra en un
                // bucle que lo hace retroceder") the cave runs past the gorge's end (GorgeZ1) to its mouth, and the outcrop
                // with the exit is wider than the gorge: both were outside, and the player was sent back to its checkpoint
                new Rect(GorgeX0 - 1f, NorthZ - 2f, GorgeX1 - GorgeX0 + 2f, AldeaHuidaLevelBuilder.MouthZ + 1f - (NorthZ - 2f)),
                new Rect(GorgeX0 - 3.5f, AldeaHuidaLevelBuilder.MouthZ - 1f, GorgeX1 - GorgeX0 + 7f, AldeaHuidaLevelBuilder.OutcropDepth + 2f),
            };
            keep.StartPosition = StartPosition;
            for (int i = 0; i < ReturnZones.Length; i++)
            {
                var zone = new GameObject($"Regreso_{i}");
                zone.transform.SetParent(bounds, false);
                zone.transform.SetPositionAndRotation(ReturnZones[i].position, Quaternion.Euler(ReturnZones[i].euler));
                zone.AddComponent<BoxCollider>().size = ReturnZones[i].size;
                MakeReturnZone(zone);
            }

            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            float fallZ0 = SouthZ - 40f, fallZ1 = GorgeZ1 + 20f;   // (2026-12-02) to past the gorge's end
            fall.transform.position = new Vector3(0f, -10f, (fallZ0 + fallZ1) * 0.5f);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(400f, 4f, fallZ1 - fallZ0);
            fall.AddComponent<KillZone>();
        }

        // ─── What surrounds the village ──────────────────────────────────────────────

        /// <summary>
        /// (2026-11-28, Axel: "detrás de la aldea no hay nada; que tenga coherencia con los montes que vimos y sentido de que
        /// está en medio del bosque") the land around the village as the summit showed it: the valley's floor under the
        /// village, wooded hills rising on both sides, a ridge behind it to the north, and to the south the mountain the
        /// player came down from. Seen only (Default layer, no collider, no shadows), covered by a forest of cedars and maples.
        /// </summary>
        public static float SurroundHeight(float x, float z)
        {
            float h = Height(x, z);
            float ax = Mathf.Abs(x);
            float sides = Mathf.Pow(Mathf.Clamp01((ax - 45f) / 190f), 1.3f) * 55f;
            float north = Mathf.SmoothStep(0f, 1f, (z - NorthZ - 15f) / 160f) * 70f;
            float south = Mathf.SmoothStep(0f, 1f, (SouthZ - 25f - z) / 170f) * 80f;
            float out0 = Mathf.Max(ax - HalfWidth - 20f, SouthZ - 6f - z, z - NorthZ - 6f, 0f);
            float n = (Mathf.PerlinNoise(x * 0.018f + 61f, z * 0.018f + 4f) - 0.5f) * 22f * Mathf.Clamp01(out0 / 60f);
            float hills = h + sides + north + south + n - 0.15f;
            // (2026-12-02, Axel: "una cueva con un horizonte donde se vea la capital") past the ridge the cave goes under,
            // the hills fall into a valley, and the cave's mouth opens in a cleft of their northern face
            float mouthZ = AldeaHuidaLevelBuilder.MouthZ, gx = (GorgeX0 + GorgeX1) * 0.5f;
            float fall = Mathf.SmoothStep(0f, 1f, (z - (mouthZ - 4f)) / 14f);
            if (fall > 0f) hills = Mathf.Lerp(hills, ValleyHeight(x, z), fall);
            float cleft = Mathf.Clamp01(1f - (Mathf.Abs(x - gx) - ((GorgeX1 - GorgeX0) * 0.5f + 3f + (z - mouthZ) * 0.7f)) / 6f) * Mathf.Clamp01((z - mouthZ + 2f) / 2f);
            if (cleft > 0f) hills = Mathf.Lerp(hills, Mathf.Min(hills, AldeaHuidaLevelBuilder.Top5 - 4f - (z - mouthZ) * 1.2f), cleft);
            // (2026-12-02) the gorge out of the village and its cave cut through the hills: their floor, cliffs and roof are Aldea_Huida's
            float across = Mathf.Abs(x - gx) - (GorgeX1 - GorgeX0) * 0.5f - 3f;
            float cut = Mathf.Clamp01(1f - across / 6f) * Mathf.Clamp01((mouthZ - z) / 6f) * Mathf.Clamp01((z - NorthZ + 4f) / 4f);
            return Mathf.Lerp(hills, h - 0.3f, cut);
        }

        /// <summary>
        /// (2026-12-02) the valley north of the village's hills, seen from the cave's mouth: low and rolling, rising into
        /// hills on its sides and behind the capital (AldeaHuidaLevelBuilder.CapitalView), which stands on a gentle rise.
        /// </summary>
        public static float ValleyHeight(float x, float z)
        {
            float floor = -38f + (Mathf.PerlinNoise(x * 0.012f + 17f, z * 0.012f + 5f) - 0.5f) * 10f;
            float sides = Mathf.Pow(Mathf.Clamp01((Mathf.Abs(x + 10f) - 150f) / 140f), 1.3f) * 90f;
            float far = Mathf.SmoothStep(0f, 1f, (z - (AldeaHuidaLevelBuilder.MouthZ + 420f)) / 120f) * 85f;
            Vector3 c = AldeaHuidaLevelBuilder.CapitalView;
            float rise = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z)) / 170f) * 8f;
            return floor + sides + far + rise;
        }

        private const float SurroundX = 300f, SurroundZ0 = -220f, SurroundZ1 = 860f;
        /// <summary>The forest of the surroundings reaches as far north as before the valley (2026-12-02): beyond, it thins.</summary>
        private const float TreesZ1 = 460f;

        /// <summary>
        /// (2026-11-28, Axel: "no se ve la montaña desde donde vimos el pueblo") the mountain of level 1, south of the village:
        /// a rocky peak over the wooded hills, its summit (the lookout) 190 m behind the palisade, its slopes broken in strata.
        /// </summary>
        public static readonly Vector3 MountainPeak = new Vector3(-8f, 0f, -150f);
        public static float MountainHeight(float x, float z)
        {
            float dx = (x - MountainPeak.x) * 0.8f, dz = (z - MountainPeak.z) * 1.15f;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            // a second, lower summit to the east and ridges running down: a range, not a cone
            float dx2 = (x - MountainPeak.x - 95f) * 0.9f, dz2 = (z - MountainPeak.z + 20f) * 1.2f;
            float d2 = Mathf.Sqrt(dx2 * dx2 + dz2 * dz2);
            float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.012f + 7f, z * 0.012f + 41f) - 0.5f) * 2f;
            float ridges = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.035f + 19f, z * 0.035f + 3f) - 0.5f) * 2f;
            float shape = Mathf.Max(Mathf.Pow(Mathf.Clamp01(1f - d / 200f), 1.25f), 0.7f * Mathf.Pow(Mathf.Clamp01(1f - d2 / 130f), 1.3f));
            float h = shape * (140f + ridge * 30f) + ridges * ridges * 22f * shape;
            const float stratum = 7f;
            float k = h / stratum;
            h = Mathf.Lerp(h, (Mathf.Floor(k) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, k - Mathf.Floor(k)))) * stratum, 0.55f);
            return h + (Mathf.PerlinNoise(x * 0.07f + 3f, z * 0.07f + 9f) - 0.5f) * 6f * shape - 4f;
        }

        private static void BuildSurroundings(Transform root)
        {
            var land = new GameObject("Entorno").transform;
            land.SetParent(root, false);
            float cz = (SurroundZ0 + SurroundZ1) * 0.5f;
            Mesh mesh = ForestMeshes.HeightField(2f * SurroundX, SurroundZ1 - SurroundZ0, 5f, (x, z) => SurroundHeight(x, z + cz));
            mesh.name = "Aldea_Entorno";
            mesh = SaveMesh(mesh);
            var go = new GameObject("Entorno_Suelo");
            go.transform.SetParent(land, false);
            go.transform.position = new Vector3(0f, 0f, cz);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Materials["Suelo"];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            // The mountain over the southern hills, of the rock it is built of in level 1
            var rock = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Montana/Materials/Roca.mat") ?? Materials["Piedra"];
            const float mx = 220f, mz0 = -220f, mz1 = 0f;
            Mesh peak = ForestMeshes.HeightField(2f * mx, mz1 - mz0, 4f, (x, z) => MountainHeight(x + MountainPeak.x, z + (mz0 + mz1) * 0.5f));
            peak.name = "Aldea_Montana";
            peak = SaveMesh(peak);
            var mountain = new GameObject("Montana_Fondo");
            mountain.transform.SetParent(land, false);
            mountain.transform.position = new Vector3(MountainPeak.x, 0f, (mz0 + mz1) * 0.5f);
            mountain.AddComponent<MeshFilter>().sharedMesh = peak;
            var pr = mountain.AddComponent<MeshRenderer>();
            pr.sharedMaterial = rock;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(mountain, StaticEditorFlags.BatchingStatic);
            // The forest on it: dense near the walls, everywhere on the hills, thinner high on the mountain
            GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}.prefab");
            var rng = new System.Random(2828);
            float R() => (float)rng.NextDouble();
            int trees = 0;
            for (int i = 0; i < 2600 && trees < 1100; i++)
            {
                float px = (R() * 2f - 1f) * (SurroundX - 10f), pz = SurroundZ0 + 10f + R() * (TreesZ1 - SurroundZ0 - 20f);
                bool inside = Mathf.Abs(px) < 40f && pz > SouthZ - 4f && pz < NorthZ + 8f;   // Scatter's ring and the village
                inside |= px > GorgeX0 - 8f && px < GorgeX1 + 8f && pz < AldeaHuidaLevelBuilder.MouthZ + 8f;   // (2026-12-02) and the gorge and its cave
                // nor in the view from the cave's mouth over the valley
                inside |= pz > AldeaHuidaLevelBuilder.MouthZ - 4f && Mathf.Abs(px - (GorgeX0 + GorgeX1) * 0.5f) < 12f + (pz - AldeaHuidaLevelBuilder.MouthZ) * 0.55f;
                if (inside) continue;
                if (Mathf.Abs(px) < 6f && pz < SouthZ && pz > SouthZ - 60f) continue;          // the road in from the forest
                float y = SurroundHeight(px, pz);
                if (y > 60f && R() < 0.6f) continue;
                float onRock = MountainHeight(px, pz);
                if (onRock > y + 1f) { if (onRock > 70f || R() < 0.5f) continue; y = onRock; }   // the bare rock high up
                string kind = R() < 0.3f ? "Arce_" + rng.Next(0, 3) : "Cedro_" + rng.Next(0, 3);
                GameObject tree = Place(P(kind), land, new Vector3(px, y - 0.2f, pz), R() * 360f, 1f + R() * 0.6f);
                foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                foreach (Collider c in tree.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                trees++;
            }
            Debug.Log($"{Tag} Entorno: colinas, cresta y montaña alrededor de la aldea, {trees} árboles.");
        }

        // ─── Trees beyond the walls ──────────────────────────────────────────────────

        /// <summary>The forest's trees and rocks beyond the village's walls, seeded.</summary>
        private static void Scatter(Transform root)
        {
            var veg = new GameObject("Vegetacion").transform;
            veg.SetParent(root, false);
            GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}.prefab");
            var rng = new System.Random(53);
            float R() => (float)rng.NextDouble();
            const float cell = 6f;
            int trees = 0;
            for (float z = SouthZ; z < NorthZ + 8f; z += cell)
                for (float x = -40f; x < 40f; x += cell)
                {
                    if (Mathf.Abs(x) < HalfWidth + 3f) continue;
                    float px = x + (R() - 0.5f) * cell * 0.8f, pz = z + (R() - 0.5f) * cell * 0.8f;
                    string kind = R() < 0.4f ? "Arce_" + rng.Next(0, 3) : "Cedro_" + rng.Next(0, 3);
                    GameObject tree = Place(P(kind), veg, new Vector3(px, Height(px, pz) - 0.05f, pz), R() * 360f, 0.85f + R() * 0.35f);
                    foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    trees++;
                }
            Debug.Log($"{Tag} {trees} árboles fuera de la aldea.");
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector3 position, float yaw, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            foreach (Transform t in go.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        // ─── Navigation ──────────────────────────────────────────────────────────────

        private static bool BakeNavMesh(Transform root)
        {
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 2f, (SouthZ + NorthZ) * 0.5f);
            surface.size = new Vector3(2f * HalfWidth + 4f, 30f, NorthZ - SouthZ + 4f);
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
