using System.Collections.Generic;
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
    /// Builds Assets/Scenes/Asentamiento.unity (decision P53, redone on 2026-11-18 at Axel's request): the burning settlement
    /// where level 1 begins, at night, south of the Campos (x ±24, z −332 to −200), generated from code with the CC0
    /// materials of SettlementMaterials on boxes with metric UVs (MetricBox). A scenery scene of the journey: no player,
    /// camera, sun nor post-processing.
    /// The escape is a chain of situations that turns left and right, and every step of it is parkour that cannot be
    /// walked around: he wakes on the upper floor of his burning house, whose only way out is the hole a fallen tree tore in
    /// its wall (crouched under the broken lintel) and down its outer stairs into the yard, closed (its gate is heaped with
    /// burning rubble); crates (mantle) and a wall (climb) up to the roofs; a jump over an alley, a fallen beam burning on top
    /// (slide under it) and on west over the roofs; the town hall, whose doors are blocked, so he goes in by its window from
    /// the roof and vaults its fallen furniture and beams, and leaves by a window into the square; three raiders loot the square (N1_CP0 under the window); north of it the river,
    /// whose bridge fell: only its stone side still stands, and he crosses hanging from it (a fall into the river kills).
    /// Ruta and Ruta_Rio: the points the test walks, each named with the action of the stretch that starts there.
    /// Menu: Tools → Warrior Woke → Construir Asentamiento. Batch: -executeMethod
    /// WarriorWoke.EditorTools.AsentamientoLevelBuilder.BuildBatch (it exits by itself). Then CamposLevelBuilder, StorySetup
    /// and MenuSetup. Run SettlementMaterials' textures first (fetch_ambientcg.py). Regenerating keeps the GUIDs.
    /// </summary>
    internal static class AsentamientoLevelBuilder
    {
        private const string Tag = "[Asentamiento]";
        public const string ScenePath = "Assets/Scenes/Asentamiento.unity";
        public const string RootName = "Asentamiento", RouteName = "Ruta", RiverRouteName = "Ruta_Rio", SquareName = "Plaza";
        public const string StartId = "N1_Inicio", Checkpoint0Id = "N1_CP0";
        private const string NavMeshPath = "Assets/Data/Navigation/Asentamiento_NavMesh.asset";
        private const string MergedMeshFile = "Asentamiento_Combinado.asset";   // in SceneryMerger.MeshFolder

        // Layout (m), world coordinates; north is +Z (toward the Campos)
        public const float SouthZ = -332f, NorthZ = -200f, HalfWidth = 24f;
        /// <summary>Where the player may be (XZ, roofs included), for the Bounds test (P54): the whole width up to Campos (z -200).</summary>
        public static readonly Vector2[] PlayArea =
            { new Vector2(-HalfWidth, SouthZ), new Vector2(HalfWidth, SouthZ), new Vector2(HalfWidth, NorthZ), new Vector2(-HalfWidth, NorthZ) };

        // The burning house where he wakes: its upper floor, walled all round but for the hole the tree tore in its east wall
        public const float HomeX0 = -24f, HomeX1 = -12f, HomeZ0 = SouthZ, HomeZ1 = -319f, HomeFloor = 3.2f, HomeWallHeight = 3f, HomeWall = 0.4f;
        public static readonly Vector3 StartPosition = new Vector3(-19.5f, HomeFloor + 1.2f, -325f);
        /// <summary>The hole in the east wall (its middle and half width), under a burning lintel 1.1 m over the floor (slide).</summary>
        public const float BreachZ = -325f, BreachHalf = 1.5f, SlideClearance = 1.1f, BreachGap = 1.4f;
        /// <summary>Where the fallen tree's roots lie in the yard: the trunk runs from the hole down to here.</summary>
        public const float TreeFootX = -1.5f, TreeWidth = 1.4f;
        /// <summary>The trunk's upper face at <paramref name="x"/> (from the hole, 0.55 m inside the wall, down to its roots).</summary>
        public static float TrunkY(float x) => HomeFloor * Mathf.Clamp01((TreeFootX - x) / (TreeFootX - (HomeX1 - 0.55f)));

        // The yard, with two raiders; the crates and the wall up to the first roof
        public const float YardX0 = HomeX1, YardX1 = 12f, YardZ1 = -314f;
        public const float CratesX = 5f, CrateWidth = 3f, CrateDepth = 1.5f, ClimbBase = 1.3f, RoofTop = 4.5f;

        // The roofs: A (climbed), the alley, B (a fallen beam, then the jump to the left), C (caved in at its north end)
        public const float RoofX0 = 0f, RoofX1 = 12f, RoofAZ1 = -302f, RoofBZ0 = -300f, RoofBZ1 = -288f, RoofBBase = 2f, BeamZ = -294f;
        public const float RoofCX0 = -14f, RoofCX1 = -2f, RoofCZ0 = -294f, RoofCZ1 = -282f, AlleyRubble = 2f;

        // The house with its doors blocked: three rooms, a vault from each to the next and out of the window
        public const float HouseX0 = -14f, HouseX1 = -2f, HouseZ0 = RoofCZ1, HouseWallHeight = 7f, VaultHeight = 1.0f;   // (2026-11-28, Axel: 1.05 had no vault from a stop, only a jump)
        public const float Room1Z1 = -276f, Room1OpeningX1 = -10.5f, ChestX = -8f, Room2Z1 = -270f, Room2OpeningX0 = -5.5f;
        // (2026-11-21, Axel: one linear way through the hall) the window over the east lane, the blocked door west of it
        public const float WindowX0 = -5.5f, WindowX1 = -2.5f, WindowTop = 3.8f, DoorX0 = -11.5f, DoorX1 = -9.5f;
        /// <summary>The hall's one way runs between here and its east wall; west of it the ceiling fell in and burns.</summary>
        public const float HallLaneX0 = -6.2f;

        // The square
        // (2026-11-20) its north wall 4 m further south, for the wider river; its gate on the road stands open (P54 changed)
        public const float SquareZ0 = -259f, SquareZ1 = -230f, SquareHalf = 14f, RoadHalf = 4f, Checkpoint0Z = -257.5f;
        public static readonly Vector3 PlazaCenter = new Vector3(0f, 0f, -243f);
        public const float StreetWallHeight = 4f, WallThickness = 0.6f, BlockHeight = 7.5f;

        // The river and its burnt bridge: the timber side of its frame still stands across it (hung from), from abutment to
        // abutment. North of it, from z -204 on, the Campos' hills rise beside the road: the north abutment stays south of them.
        // (2026-11-20, Axel: "alarga el puente") the river 16 m wide, the bridge 22 m long
        public const float RiverZ0 = -226f, RiverZ1 = -210f, RiverSurface = -3.2f, RiverBed = -6f;
        /// <summary>How much of the river bridge still stands at each bank (2026-11-21): the rest fell, but its hung top beam.</summary>
        public const float BridgeStanding = 3f;
        public const float BridgeX = 9f, AbutmentDepth = 3f, AbutmentHeight = 2.2f, SouthAbutmentZ0 = -229f, NorthAbutmentZ1 = -207f;
        public const float FenceHeight = 1.3f;
        /// <summary>The stone stairs up to the river bridge's south abutment, from the east (2026-11-21): their run along x.</summary>
        public const float StairsRun = 4.6f;
        /// <summary>Half the river's seen length (2026-11-20): it runs across the whole town and its forest floor.</summary>
        public const float RiverHalfLength = 75f;

        /// <summary>The street's EnvironmentZone (2026-11-16): over the roofs and through the house, between the walls.</summary>
        public const string StreetZoneName = "Ambiente_Calle";

        private static Dictionary<string, Material> _mats;

        [MenuItem("Tools/Warrior Woke/Construir Asentamiento")]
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
            _mats = SettlementMaterials.Build();
            if (_mats == null) return false;
            _mats["Tela"] = Derived("Tela", "Yeso", new Color(0.35f, 0.41f, 0.12f));   // the clan's banners, Olive (#59681F) over the cloth
            _mats["TelaRoja"] = Derived("TelaRoja", "Yeso", new Color(0.45f, 0.10f, 0.08f));
            _mats["Ceniza"] = Derived("Ceniza", "Escombros", new Color(0.2f, 0.18f, 0.17f));   // ash and scorched earth
            // (2026-11-20) the raid's props (WarProps): paper, rice, straw, rope, lacquer, iron, pottery, gilt, maps, ink, tatami
            _mats["Papel"] = Derived("Papel", "Yeso", new Color(0.92f, 0.88f, 0.76f));
            _mats["Arroz"] = Derived("Arroz", "Yeso", new Color(0.97f, 0.95f, 0.88f));
            _mats["Paja"] = Derived("Paja", "Yeso", new Color(0.78f, 0.66f, 0.42f));
            _mats["Cuerda"] = Derived("Cuerda", "Yeso", new Color(0.5f, 0.4f, 0.27f));
            _mats["Laca"] = Derived("Laca", "Yeso", new Color(0.07f, 0.06f, 0.06f));
            _mats["LacaRoja"] = Derived("LacaRoja", "Yeso", new Color(0.42f, 0.07f, 0.05f));
            _mats["Hierro"] = Derived("Hierro", "Piedra", new Color(0.3f, 0.3f, 0.32f));
            _mats["Ceramica"] = Derived("Ceramica", "Yeso", new Color(0.5f, 0.38f, 0.28f));
            _mats["Dorado"] = Derived("Dorado", "Yeso", new Color(0.75f, 0.57f, 0.2f));
            _mats["Mapa"] = Derived("Mapa", "Yeso", new Color(0.82f, 0.74f, 0.55f));
            _mats["Tinta"] = Derived("Tinta", "Yeso", new Color(0.08f, 0.08f, 0.1f));
            _mats["Tatami"] = Derived("Tatami", "Yeso", new Color(0.6f, 0.62f, 0.4f));
            // (2026-11-21) the fallen trunk's bark, charred, tiled along Unity's cylinder (its UVs run once round and once along)
            _mats["Tronco"] = Bark("Tronco", new Vector2(2.4f, 7f));
            _mats["Rama"] = Bark("Rama", new Vector2(0.5f, 0.6f));
            WarProps.Use(_mats);
            MetricBox.Reset();
            if (!AssetDatabase.IsValidFolder("Assets/Data/Navigation")) AssetDatabase.CreateFolder("Assets/Data", "Navigation");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(RootName).transform;
            BuildGround(root);
            BuildHome(root);
            BuildYard(root);
            BuildRoofs(root);
            BuildHouse(root);
            BuildSquare(root);
            BuildRiver(root);
            BuildBlocks(root);
            BuildRoutes(root);
            BuildTutorial(root);
            BuildStreetLight(root);
            BuildStory(root);
            BuildAtmosphere(root);
            BuildNight(root);
            BuildTown(root);
            BuildWarDebris(root);
            BuildRiverLands(root);
            BuildCamp(root);
            BuildBounds(root);
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            bool ok = BakeNavMesh(root);
            CameraBlockers.Add(root);   // after the NavMesh: the camera's colliders are not walked on
            // (2026-11-29) last: the still scenery drawn as a few large meshes, ~17 000 draw calls were the frame's cost
            Debug.Log($"{Tag} Escenario combinado: {SceneryMerger.Merge(root, MergedMeshFile)}.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            ok &= Validate(root);
            Debug.Log(ok ? $"{Tag} Asentamiento construido en {ScenePath}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        /// <summary>A copy of a settlement material with another tint (its textures kept), created or updated.</summary>
        private static Material Derived(string name, string from, Color tint)
        {
            string path = $"{SettlementMaterials.MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(_mats[from]);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = _mats[from].shader;   // (2026-11-21: plaster and stone moved to the world-projected shader)
                m.CopyPropertiesFromMaterial(_mats[from]);
            }
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The forest's bark (Corteza's maps, Bark014) as a URP Lit material with UV <paramref name="tiling"/>, charred.</summary>
        private static Material Bark(string name, Vector2 tiling)
        {
            var corteza = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Forest/Materials/Corteza.mat");
            string path = $"{SettlementMaterials.MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            Texture color = corteza != null ? corteza.GetTexture("_BaseMap") : _mats["Vigas"].GetTexture("_BaseMap");
            Texture normal = corteza != null ? corteza.GetTexture("_BumpMap") : _mats["Vigas"].GetTexture("_BumpMap");
            m.SetTexture("_BaseMap", color);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetColor("_BaseColor", new Color(0.5f, 0.43f, 0.38f));
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1.2f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ─── Pieces ──────────────────────────────────────────────────────────────────

        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, string material, float yaw = 0f,
                                      bool collider = true, Quaternion? rotation = null) =>
            MetricBox.Create(parent, name, center, size, rotation ?? Quaternion.Euler(0f, yaw, 0f), _mats[material], "Ground", collider);

        /// <summary>A scenery box that moves (the water wheel's): no collider, no static flags (static batching would freeze it).</summary>
        private static GameObject MovingBox(Transform parent, string name, Vector3 center, Vector3 size, string material, Quaternion rotation)
        {
            GameObject go = MetricBox.Create(parent, name, center, size, rotation, _mats[material], "Default", false);
            GameObjectUtility.SetStaticEditorFlags(go, (StaticEditorFlags)0);
            return go;
        }

        /// <summary>A box between two corners (x0..x1, y0..y1, z0..z1).</summary>
        private static GameObject Span(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, string material, bool collider = true) =>
            Box(parent, name, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), material, collider: collider);

        /// <summary>
        /// A wall: solid, on Ground (never climbed), its height out of any reach. Since 2026-11-20 (Axel: "aplica un estilo
        /// oriental de todo el camino") in the style of a Japanese earthen wall (tsuiji-bei): a stone plinth, wooden posts
        /// along it and a small roof of tiles on top (scenery). A facade's segment (<paramref name="coping"/> false) keeps
        /// its plinth and posts, its eaves made by Facade.
        /// </summary>
        private static void Wall(Transform parent, string name, Vector3 from, Vector3 to, float height, string material, bool coping = true)
        {
            Vector3 d = to - from;
            float length = d.magnitude, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Vector3 mid = (from + to) * 0.5f;
            Box(parent, name, mid + Vector3.up * (height * 0.5f), new Vector3(WallThickness, height, length), material, yaw);
            Quaternion along = Quaternion.Euler(0f, yaw, 0f);
            float plinth = Mathf.Min(0.8f, height * 0.2f);
            Box(parent, name + "_Zocalo", mid + Vector3.up * (plinth * 0.5f), new Vector3(WallThickness + 0.12f, plinth, length), "Piedra", yaw, false);
            int posts = Mathf.Max(1, Mathf.RoundToInt(length / 2.4f));
            for (int i = 0; i <= posts; i++)
                Box(parent, $"{name}_Poste_{i}", mid + along * new Vector3(0f, (plinth + height) * 0.5f, -length * 0.5f + i * length / posts),
                    new Vector3(WallThickness + 0.08f, height - plinth, 0.24f), material == "Carbon" ? "Carbon" : "Vigas", yaw, false);
            Box(parent, name + "_Viga", mid + Vector3.up * (height - 0.2f), new Vector3(WallThickness + 0.08f, 0.22f, length), material == "Carbon" ? "Carbon" : "Vigas", yaw, false);
            if (!coping) return;
            for (int s = -1; s <= 1; s += 2)
                Box(parent, $"{name}_Albardilla_{s}", mid + along * new Vector3(s * (WallThickness * 0.5f + 0.12f), height + 0.14f, 0f), new Vector3(WallThickness * 0.5f + 0.42f, 0.08f, length + 0.4f),
                    "Tejas", collider: false, rotation: along * Quaternion.Euler(0f, 0f, -s * 24f));
            Box(parent, name + "_Cumbrera", mid + Vector3.up * (height + 0.3f), new Vector3(0.22f, 0.16f, length + 0.5f), "Tejas", yaw, false);
        }

        /// <summary>
        /// A run of wall along z in segments of alternating facades (plaster, old planks, charred), with eaves of tiles on top
        /// and, since 2026-11-20, a lattice window (koshi) on its face toward the street: a charred one shows its dark room.
        /// </summary>
        private static void Facade(Transform parent, string name, float x, float z0, float z1, float height, int seed)
        {
            string[] looks = { "Yeso", "MaderaVieja", "Yeso", "Carbon" };
            var rng = new System.Random(seed);
            float z = z0;
            int i = 0;
            float side = Mathf.Sign(x), face = x - side * (WallThickness * 0.5f + 0.02f);
            while (z < z1 - 0.01f)
            {
                float len = Mathf.Min(z1 - z, 4f + (float)rng.NextDouble() * 3f);
                if (z1 - (z + len) < 1.5f) len = z1 - z;
                string look = looks[rng.Next(looks.Length)];
                Wall(parent, $"{name}_{i}", new Vector3(x, 0f, z), new Vector3(x, 0f, z + len), height, look, false);
                Box(parent, $"{name}_{i}_Alero", new Vector3(x + side * 0.7f, height + 0.25f, z + len * 0.5f), new Vector3(1.8f, 0.12f, len + 0.2f),
                    "Tejas", collider: false, rotation: Quaternion.Euler(0f, 0f, side * -22f));
                float w = Mathf.Min(len - 1.6f, 1.8f);
                if (w >= 0.8f)
                {
                    float zc = z + len * 0.5f, sill = 0.9f, top = Mathf.Min(2.1f, height - 0.8f);
                    if (i % 3 == 1)
                    {
                        // (2026-11-20, Axel: "todas las puertas bloqueadas con escombros o quemadas") a doorway heaped with rubble
                        Box(parent, $"{name}_{i}_Puerta", new Vector3(face, top * 0.5f, zc), new Vector3(0.02f, top, w), "Interior", collider: false);
                        Box(parent, $"{name}_{i}_Puerta_Dintel", new Vector3(face - side * 0.04f, top + 0.07f, zc), new Vector3(0.1f, 0.14f, w + 0.3f), look == "Carbon" ? "Carbon" : "Vigas", collider: false);
                        Box(parent, $"{name}_{i}_Puerta_Escombros", new Vector3(face - side * 0.4f, 0.4f, zc), new Vector3(0.8f, 0.8f, w + 0.5f), "Escombros", collider: false,
                            rotation: Quaternion.Euler(0f, 0f, side * 14f));
                        for (int k = 0; k < 2; k++)
                            Box(parent, $"{name}_{i}_Puerta_Viga_{k}", new Vector3(face - side * 0.15f, 0.8f + k * 0.7f, zc), new Vector3(0.2f, 0.2f, w + 0.6f), "Carbon", collider: false,
                                rotation: Quaternion.Euler(k == 0 ? 24f : -20f, 0f, 0f));
                    }
                    else
                    {
                        Box(parent, $"{name}_{i}_Ventana", new Vector3(face, (sill + top) * 0.5f, zc), new Vector3(0.02f, top - sill, w), look == "Carbon" ? "Interior" : "Koshi", collider: false);
                        Box(parent, $"{name}_{i}_Ventana_Repisa", new Vector3(face - side * 0.05f, sill - 0.05f, zc), new Vector3(0.12f, 0.1f, w + 0.2f), look == "Carbon" ? "Carbon" : "Vigas", collider: false);
                        Box(parent, $"{name}_{i}_Ventana_Dintel", new Vector3(face - side * 0.04f, top + 0.06f, zc), new Vector3(0.1f, 0.12f, w + 0.2f), look == "Carbon" ? "Carbon" : "Vigas", collider: false);
                    }
                }
                z += len;
                i++;
            }
        }

        /// <summary>
        /// A fence along x at <paramref name="z"/> (2026-11-20): a hidden solid box holds the body; over it, posts every
        /// 1.6 m with two rails and a capping rail (scenery), as the fences along a Japanese river bank.
        /// </summary>
        private static void Fence(Transform parent, string name, float x0, float x1, float z)
        {
            GameObject solid = Span(parent, name, x0, x1, 0f, FenceHeight, z - 0.08f, z + 0.08f, "Vigas");
            solid.GetComponent<MeshRenderer>().enabled = false;
            int posts = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.6f));
            for (int i = 0; i <= posts; i++)
                Box(parent, $"{name}_Poste_{i}", new Vector3(Mathf.Lerp(x0 + 0.08f, x1 - 0.08f, (float)i / posts), FenceHeight * 0.5f, z), new Vector3(0.16f, FenceHeight, 0.16f), "Vigas", collider: false);
            foreach ((string rail, float y, float h) in new[] { ("Baja", 0.35f, 0.08f), ("Media", 0.8f, 0.08f), ("Alta", FenceHeight - 0.05f, 0.1f) })
                Box(parent, $"{name}_Baranda_{rail}", new Vector3((x0 + x1) * 0.5f, y, z), new Vector3(x1 - x0, h, rail == "Alta" ? 0.2f : 0.07f), "Vigas", collider: false);
        }

        /// <summary>
        /// A standard parkour obstacle (Assets/Prefabs/Parkour), its debug look swapped for the settlement's materials: each
        /// of its boxes keeps its collider and gets a metric box of the same size on top of its hidden renderer.
        /// </summary>
        private static GameObject Obstacle(Transform parent, ParkourObstacleType type, string name, Vector3 pivot, Vector3 size, string material, string top = null,
                                           float yaw = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pivot, Quaternion.Euler(0f, yaw, 0f));
            if (type == ParkourObstacleType.SlideBar) ParkourObstaclePrefabs.BuildSlideBar(go, size.x, size.y, size.z, _mats[material]);
            else ParkourObstaclePrefabs.SetBoxSize(go, size.x, size.y, size.z);
            var renderers = new List<MeshRenderer>(go.GetComponentsInChildren<MeshRenderer>());
            foreach (MeshRenderer r in renderers)
            {
                Transform t = r.transform;
                Vector3 s = t.lossyScale;
                if (top == null)
                    MetricBox.Create(go.transform, t.name + "_Aspecto", t.position, s, t.rotation, _mats[material], "Ground", false);
                else
                {
                    MetricBox.Create(go.transform, t.name + "_Aspecto", t.position - Vector3.up * 0.01f, s - Vector3.up * 0.02f, t.rotation, _mats[material], "Ground", false);
                    MetricBox.Create(go.transform, t.name + "_Cubierta", t.position + Vector3.up * (s.y * 0.5f - 0.005f), new Vector3(s.x, 0.03f, s.z), t.rotation, _mats[top], "Ground", false);
                }
                r.enabled = false;
            }
            return go;
        }

        /// <summary>Keeps only <paramref name="actions"/> on a standard obstacle (saved as an override of the prefab).</summary>
        private static void SetActions(GameObject obstacle, ParkourActions actions)
        {
            var o = obstacle.GetComponent<ParkourObstacle>();
            o.EditorSetActions(actions);
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);   // or the scene keeps the prefab's actions
        }

        /// <summary>A sloping walkable box from <paramref name="top"/> down to <paramref name="bottom"/> (both on its upper face).</summary>
        private static GameObject Ramp(Transform parent, string name, Vector3 top, Vector3 bottom, float width, float thickness, string material)
        {
            Quaternion along = Quaternion.LookRotation(bottom - top, Vector3.up);
            Vector3 up = along * Vector3.up;
            float length = Vector3.Distance(top, bottom);
            return Box(parent, name, (top + bottom) * 0.5f - up * (thickness * 0.5f), new Vector3(width, thickness, length), material, rotation: along);
        }

        private static GameObject Fire(Transform parent, string name, Vector3 at, Vector3 spread) => TownDressing.Fire(parent, name, at, spread).gameObject;

        /// <summary>A round log (Unity's cylinder, <paramref name="material"/>'s bark along it), <paramref name="length"/> along its local y.</summary>
        private static GameObject Log(Transform parent, string name, Vector3 center, float length, float radius, Quaternion rotation, string material)
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer("Default") };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            Vector3 parentScale = parent.lossyScale;
            go.transform.localScale = new Vector3(radius * 2f / parentScale.x, length * 0.5f / parentScale.y, radius * 2f / parentScale.z);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            go.AddComponent<MeshRenderer>().sharedMaterial = _mats[material];
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        // ─── Ground ──────────────────────────────────────────────────────────────────

        private static void BuildGround(Transform root)
        {
            var ground = new GameObject("Suelo").transform;
            ground.SetParent(root, false);
            Span(ground, "Sur", -HalfWidth, HalfWidth, -0.5f, 0f, SouthZ, RiverZ0 - 1f, "Tierra");
            Span(ground, "Norte", -HalfWidth, HalfWidth, -0.5f, 0f, RiverZ1 + 1f, NorthZ, "Tierra");
            // Rubble spread over the yard and the square (a few millimetres above the earth, no collider)
            var patches = new GameObject("Escombros_Suelo").transform;
            patches.SetParent(root, false);
            Box(patches, "Patio_A", new Vector3(-4f, 0.004f, -323f), new Vector3(8f, 0.01f, 6f), "Escombros", 18f, false);
            Box(patches, "Patio_B", new Vector3(6f, 0.004f, -328f), new Vector3(6f, 0.01f, 5f), "Escombros", -12f, false);
            Box(patches, "Plaza_A", PlazaCenter + new Vector3(-5f, 0.004f, -3f), new Vector3(9f, 0.01f, 6f), "Escombros", 12f, false);
            Box(patches, "Plaza_B", PlazaCenter + new Vector3(6f, 0.004f, 7f), new Vector3(7f, 0.01f, 6f), "Escombros", -20f, false);
        }

        // ─── The burning house where he wakes ────────────────────────────────────────

        /// <summary>
        /// His house, burning: its ground floor a solid block (its stairs fell), its upper floor walled all round (3 m, out of any
        /// jump) under a roof broken open. He wakes pinned under a fallen beam (PinnedStart). A cedar fell through its east wall:
        /// the hole is the only way out, crouched under the broken lintel (1.4 m), onto the landing of its outer stairs.
        /// </summary>
        private static void BuildHome(Transform root)
        {
            var home = new GameObject("Casa_Quemada").transform;
            home.SetParent(root, false);
            float t = HomeWall, top = HomeFloor + HomeWallHeight;
            Span(home, "Planta_Baja", HomeX0, HomeX1, 0f, HomeFloor - 0.05f, HomeZ0, HomeZ1, "Carbon");
            Span(home, "Piso", HomeX0, HomeX1 + 0.1f, HomeFloor - 0.05f, HomeFloor, HomeZ0, HomeZ1, "MaderaVieja");
            Span(home, "Muro_Sur", HomeX0, HomeX1, HomeFloor, top, HomeZ0, HomeZ0 + t, "Yeso");
            Span(home, "Muro_Norte", HomeX0, HomeX1, HomeFloor, top, HomeZ1 - t, HomeZ1, "Yeso");
            Span(home, "Muro_Oeste", HomeX0, HomeX0 + t, HomeFloor, top, HomeZ0, HomeZ1, "MaderaVieja");
            Span(home, "Muro_Este_Sur", HomeX1 - t, HomeX1, HomeFloor, top, HomeZ0, BreachZ - BreachHalf, "MaderaVieja");
            Span(home, "Muro_Este_Norte", HomeX1 - t, HomeX1, HomeFloor, top, BreachZ + BreachHalf, HomeZ1, "MaderaVieja");
            // (2026-11-20, Axel: "para salir de su casa solo baste con agacharse con C") the lintel the tree broke hangs 1.4 m over
            // the floor: crouched (1.22 m) he goes under it, standing he does not; above it, the wall the tree did not break
            Span(home, "Dintel_Ardiendo", HomeX1 - t, HomeX1, HomeFloor + BreachGap, HomeFloor + BreachGap + 0.3f, BreachZ - BreachHalf, BreachZ + BreachHalf, "Carbon");
            Span(home, "Muro_Este_Dintel", HomeX1 - t, HomeX1, HomeFloor + BreachGap + 0.3f, top, BreachZ - BreachHalf, BreachZ + BreachHalf, "Carbon");

            // The roof that caved in: charred rafters across, a slab fallen inside, the sky (and the fire) above
            for (int i = 0; i < 5; i++)
                Box(home, $"Viga_Techo_{i}", new Vector3((HomeX0 + HomeX1) * 0.5f, top + 0.15f, HomeZ0 + 1.5f + i * 2.6f), new Vector3(HomeX1 - HomeX0, 0.25f, 0.25f), "Carbon",
                    collider: false, rotation: Quaternion.Euler(0f, 0f, i % 2 == 0 ? 3f : -4f));
            Box(home, "Techo_Caido", new Vector3(-20.5f, HomeFloor + 1.3f, -321.5f), new Vector3(5f, 0.2f, 3.5f), "Tejas", collider: false, rotation: Quaternion.Euler(-28f, 10f, 12f));
            // (2026-11-20, Axel: "en mi techo destrózalo para que tenga sentido cómo hay un cacho de techo roto") its roof of tiles,
            // its ridge along x and its ends closed by gables, broken where the cedar crashed through it (east, by the hole in the
            // wall: its crown lies in the attic) and where the slab now lying in the room fell from (north-west): strips of tiles
            // torn off, the charred rafters bare across the holes (one snapped, hanging), the ridge snapped, tiles on the floor
            {
                const float pitch = 28f, overhang = 0.6f, strip = 2.2f;
                float hz = (HomeZ1 - HomeZ0) * 0.5f, cz = (HomeZ0 + HomeZ1) * 0.5f, tan = Mathf.Tan(pitch * Mathf.Deg2Rad);
                float reach = hz + overhang, slopeLen = reach / Mathf.Cos(pitch * Mathf.Deg2Rad), ridgeY = top + hz * tan, x0 = HomeX0 - overhang;
                // per strip (west to east), the parts of each slope still covered, from the ridge (0) to the eaves (1)
                (float, float)[][] north =
                {
                    new[] { (0f, 1f) }, new[] { (0f, 0.25f), (0.75f, 1f) }, new[] { (0f, 0.45f), (0.85f, 1f) },
                    new[] { (0.6f, 1f) }, new[] { (0.85f, 1f) }, new[] { (0.4f, 1f) },
                };
                (float, float)[][] south =
                {
                    new[] { (0f, 1f) }, new[] { (0f, 1f) }, new[] { (0f, 1f) }, new[] { (0.3f, 1f) }, new[] { (0.5f, 1f) }, new[] { (0f, 1f) },
                };
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    (float, float)[][] parts = sd > 0 ? north : south;
                    Quaternion tilt = Quaternion.Euler(sd * pitch, 0f, 0f);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        float sx = x0 + (i + 0.5f) * strip;
                        for (int p = 0; p < parts[i].Length; p++)
                        {
                            (float f0, float f1) = parts[i][p];
                            float fc = (f0 + f1) * 0.5f;
                            Box(home, $"Tejado_{sd}_{i}_{p}", new Vector3(sx, ridgeY - fc * reach * tan, cz + sd * fc * reach), new Vector3(strip + 0.02f, 0.18f, (f1 - f0) * slopeLen),
                                "Tejas", collider: false, rotation: tilt);
                        }
                        if (parts[i].Length == 1 && parts[i][0].Item1 == 0f) continue;   // whole
                        for (int k = -1; k <= 1; k += 2)
                        {
                            bool snapped = (i + k + sd + 9) % 3 == 0;
                            float fc = snapped ? 0.3f : 0.5f, length = snapped ? slopeLen * 0.55f : slopeLen;
                            Box(home, $"Cabio_{sd}_{i}_{k}", new Vector3(sx + k * 0.6f, ridgeY - fc * reach * tan - 0.12f, cz + sd * fc * reach), new Vector3(0.14f, 0.14f, length), "Carbon",
                                collider: false, rotation: tilt * Quaternion.Euler(snapped ? sd * 22f : 0f, 0f, 0f));
                        }
                        Box(home, $"Correa_{sd}_{i}", new Vector3(sx, ridgeY - 0.55f * reach * tan - 0.2f, cz + sd * 0.55f * reach), new Vector3(strip, 0.12f, 0.12f), "Carbon", collider: false);
                    }
                }
                Box(home, "Cumbrera_Oeste", new Vector3(x0 + 1.5f * strip, ridgeY + 0.08f, cz), new Vector3(3f * strip, 0.3f, 0.4f), "Tejas", collider: false);
                Box(home, "Cumbrera_Este", new Vector3(x0 + 5.5f * strip, ridgeY - 0.1f, cz), new Vector3(strip, 0.3f, 0.4f), "Tejas", collider: false, rotation: Quaternion.Euler(0f, 0f, 9f));
                for (int k = 0; k < 8; k++)
                    Box(home, $"Teja_Suelo_{k}", new Vector3(-16.8f + (k % 4) * 0.9f, HomeFloor + 0.03f, -322.2f + (k / 4) * 1.1f + (k % 2) * 0.3f), new Vector3(0.5f, 0.03f, 0.3f), "Tejas", k * 41f, false);
            }
            {
                float rise = (HomeZ1 - HomeZ0) * 0.5f * Mathf.Tan(28f * Mathf.Deg2Rad);
                foreach ((string end, float x) in new[] { ("Oeste", HomeX0 + t * 0.5f), ("Este", HomeX1 - t * 0.5f) })
                    MetricBox.CreateGable(home, $"Hastial_{end}", new Vector3(x, top - 0.02f, (HomeZ0 + HomeZ1) * 0.5f), HomeZ1 - HomeZ0, rise + 0.02f, t,
                                          Quaternion.Euler(0f, 90f, 0f), _mats[end == "Oeste" ? "Yeso" : "MaderaVieja"]);
            }
            Span(home, "Escombros_Techo", -23.5f, -18.5f, HomeFloor, HomeFloor + 0.6f, -322f, -319.5f, "Escombros");
            Box(home, "Tansu_Volcado", new Vector3(-15f, HomeFloor + 0.3f, -329.5f), new Vector3(1.6f, 0.6f, 0.9f), "MaderaVieja", 12f);
            Box(home, "Futon", new Vector3(-21.5f, HomeFloor + 0.05f, -328.5f), new Vector3(1.2f, 0.1f, 2.1f), "Tela", collider: false);
            Fire(home, "Fuego_Techo", new Vector3(-21f, HomeFloor + 0.4f, -320.8f), new Vector3(4f, 0.6f, 1.6f));
            Fire(home, "Fuego_Muro", new Vector3(-23.3f, HomeFloor + 0.5f, -326f), new Vector3(0.6f, 1.2f, 5f));
            Fire(home, "Fuego_Dintel", new Vector3(HomeX1 - t * 0.5f, HomeFloor + BreachGap + 0.45f, BreachZ), new Vector3(0.5f, 0.4f, 2.6f));

            // (2026-11-20, Axel: "las escaleras ... donde hacemos slide") out of the hole, past the slide, a landing and small
            // wooden stairs down into the yard (the upper floor's outer stairs, 13 steps of 0.25 m), railed on both sides
            var stairs = new GameObject("Escalera_Brecha").transform;
            stairs.SetParent(home, false);
            const int steps = 13;
            float landing = 1.2f, run = 0.32f, stepRise = HomeFloor / steps, sx0 = HomeX1 + landing, half = BreachHalf - 0.2f;
            float sx1 = sx0 + (steps - 1) * run;
            Span(stairs, "Rellano", HomeX1, sx0, 0f, HomeFloor, BreachZ - half, BreachZ + half, "MaderaVieja");
            for (int i = 0; i < steps - 1; i++)   // the thirteenth step is the yard
                Span(stairs, $"Peldano_{i}", sx0 + i * run, sx0 + (i + 1) * run, 0f, HomeFloor - stepRise * (i + 1), BreachZ - half, BreachZ + half, "MaderaVieja");
            float slopeAngle = Mathf.Atan2(HomeFloor - stepRise, sx1 - sx0) * Mathf.Rad2Deg, slopeLength = Mathf.Sqrt((sx1 - sx0) * (sx1 - sx0) + (HomeFloor - stepRise) * (HomeFloor - stepRise));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float rz = BreachZ + sd * (half + 0.05f);
                Box(stairs, $"Baranda_Rellano_{sd}", new Vector3((HomeX1 + sx0) * 0.5f, HomeFloor + 0.9f, rz), new Vector3(landing, 0.08f, 0.08f), "Vigas");
                Box(stairs, $"Baranda_{sd}", new Vector3((sx0 + sx1) * 0.5f, (HomeFloor + stepRise) * 0.5f + 0.9f, rz), new Vector3(slopeLength, 0.08f, 0.08f), "Vigas",
                    rotation: Quaternion.Euler(0f, 0f, -slopeAngle));
                for (int k = 0; k <= 4; k++)
                {
                    float px = Mathf.Lerp(HomeX1 + 0.15f, sx1, k / 4f);
                    float floorY = px <= sx0 ? HomeFloor : Mathf.Lerp(HomeFloor, stepRise, (px - sx0) / (sx1 - sx0));
                    Box(stairs, $"Poste_{sd}_{k}", new Vector3(px, floorY * 0.5f + 0.47f, rz), new Vector3(0.1f, floorY + 0.94f, 0.1f), "Vigas", collider: false);
                }
            }
            // The cedar that tore the wall, leaning against it beside the stairs (scenery), its roots on the ground, its crown burning
            var tree = new GameObject("Arbol_Caido").transform;
            tree.SetParent(home, false);
            Vector3 treeTop = new Vector3(HomeX1 + 0.45f, HomeFloor + 2.4f, BreachZ - 2.9f), treeFoot = new Vector3(TreeFootX - 1.5f, 0.5f, BreachZ - 4.6f);
            Box(tree, "Tronco", (treeTop + treeFoot) * 0.5f, new Vector3(1f, 1f, Vector3.Distance(treeTop, treeFoot)), "Carbon", collider: false,
                rotation: Quaternion.LookRotation(treeFoot - treeTop, Vector3.up));
            Box(tree, "Raiz", treeFoot + new Vector3(0.5f, 0.4f, -0.2f), new Vector3(0.6f, 1.8f, 2.2f), "Carbon", collider: false, rotation: Quaternion.Euler(8f, 20f, 0f));
            Box(tree, "Copa", new Vector3(HomeX1 - 3f, top + 0.8f, BreachZ + 1f), new Vector3(4f, 1.6f, 4f), "Carbon", collider: false, rotation: Quaternion.Euler(10f, 20f, 15f));

            // (2026-11-20, Axel: "que el protagonista se tenga que quitar un trozo de madera de encima para simular que está
            // herido") the roof beam that pins him where he wakes: from the floor behind him, over his back, onto the chest it
            // knocked over; PinnedStart holds him under it until he heaves it off (E)
            Vector3 beamLow = new Vector3(StartPosition.x, HomeFloor + 0.1f, StartPosition.z - 2.6f), beamHigh = new Vector3(StartPosition.x, HomeFloor + 1.75f, StartPosition.z + 1.6f);
            GameObject pinned = MovingBox(home, "Viga_Encima", (beamLow + beamHigh) * 0.5f, new Vector3(0.3f, 0.3f, Vector3.Distance(beamLow, beamHigh) + 0.4f), "Carbon",
                                          Quaternion.LookRotation(beamHigh - beamLow, Vector3.up));
            var pin = pinned.AddComponent<PinnedStart>();
            pin.StartPoint = new Vector3(StartPosition.x, HomeFloor, StartPosition.z);
            pin.RestPosition = new Vector3(StartPosition.x - 1.3f, HomeFloor + 0.15f, StartPosition.z - 0.4f);
            pin.RestRotation = Quaternion.Euler(0f, 12f, 0f);
            Box(home, "Arcon_Apoyo", new Vector3(StartPosition.x, HomeFloor + 0.8f, StartPosition.z + 1.9f), new Vector3(0.9f, 1.6f, 0.6f), "MaderaVieja", collider: false,
                rotation: Quaternion.Euler(0f, 8f, 0f));
            // What the raid left in his house: the family altar knocked down, its mask broken and its offerings spilled, a paper
            // lantern and an oil lantern fallen, the crockery smashed, scrolls out of the chest, a rice bale burst, his sandals
            Box(home, "Butsudan", new Vector3(-17.6f, HomeFloor + 0.5f, HomeZ0 + t + 0.25f), new Vector3(0.9f, 1f, 0.45f), "Laca", collider: false);
            Box(home, "Butsudan_Puerta", new Vector3(-16.9f, HomeFloor + 0.5f, HomeZ0 + t + 0.75f), new Vector3(0.45f, 0.9f, 0.03f), "Laca", collider: false,
                rotation: Quaternion.Euler(0f, -60f, 0f));
            WarProps.Mask(home, "Mascara_Familia", new Vector3(-17.4f, HomeFloor, HomeZ0 + t + 0.95f), 20f, false, true);
            WarProps.Offerings(home, "Ofrendas", new Vector3(-18.3f, HomeFloor, HomeZ0 + t + 0.9f), -15f);
            WarProps.PaperLantern(home, "Chochin", new Vector3(-21.8f, HomeFloor, -323.6f), 40f, true);
            WarProps.OilLantern(home, "Andon", new Vector3(-22.6f, HomeFloor, -330.4f), 110f, true);
            WarProps.Shards(home, "Vajilla", new Vector3(-16.4f, HomeFloor, -321.4f), 3f, 8);
            WarProps.Tokkuri(home, "Tokkuri", new Vector3(-15.8f, HomeFloor, -321.9f), 70f);
            WarProps.Scroll(home, "Rollo_A", new Vector3(-14.4f, HomeFloor, -330.6f), 35f, true);
            WarProps.Scroll(home, "Rollo_B", new Vector3(-13.6f, HomeFloor, -329.9f), -20f, false);
            WarProps.RiceBale(home, "Tawara", new Vector3(-17.1f, HomeFloor, -320.1f), 80f, true);
            WarProps.Waraji(home, "Waraji", new Vector3(-13.4f, HomeFloor, -322.6f), 60f);
            // arrows in its walls toward the yard (shot from the yard's gate side)
            (Vector3 at, Vector3 flight)[] homeArrows =
            {
                (new Vector3(HomeX1, 1.1f, -330.6f), new Vector3(-1f, -0.12f, 0.15f)), (new Vector3(HomeX1, 2.3f, -329.2f), new Vector3(-1f, -0.2f, -0.1f)),
                (new Vector3(HomeX1, 1.6f, -328.1f), new Vector3(-1f, -0.1f, 0.2f)), (new Vector3(HomeX1, 2.6f, -321.9f), new Vector3(-1f, -0.15f, -0.2f)),
                (new Vector3(HomeX1, 1.3f, -320.6f), new Vector3(-1f, -0.1f, 0.1f)), (new Vector3(HomeX1, HomeFloor + 1.4f, -330.1f), new Vector3(-1f, -0.25f, 0.05f)),
                (new Vector3(HomeX1, HomeFloor + 2.2f, -321.2f), new Vector3(-1f, -0.2f, -0.15f)),
            };
            for (int k = 0; k < homeArrows.Length; k++) WarProps.Arrow(home, $"Flecha_Casa_{k}", homeArrows[k].at, homeArrows[k].flight);

            ChapterStart start = new GameObject(StartId).AddComponent<ChapterStart>();
            start.Id = StartId;
            start.transform.SetParent(root, false);
            start.transform.SetPositionAndRotation(StartPosition, Quaternion.Euler(0f, 90f, 0f));
        }

        // ─── The yard, its raiders, the crates and the wall ──────────────────────────

        private static void BuildYard(Transform root)
        {
            var yard = new GameObject("Patio").transform;
            yard.SetParent(root, false);
            float h = StreetWallHeight;
            Wall(yard, "Muro_Sur", new Vector3(YardX0, 0f, SouthZ + 0.3f), new Vector3(YardX1, 0f, SouthZ + 0.3f), h, "Yeso");
            // The east wall, open to the back lane (whoever falls into an alley between the roofs comes back this way)
            Wall(yard, "Muro_Este_Sur", new Vector3(YardX1 + 0.3f, 0f, SouthZ), new Vector3(YardX1 + 0.3f, 0f, -320f), h, "MaderaVieja");
            Wall(yard, "Muro_Este_Norte", new Vector3(YardX1 + 0.3f, 0f, -317.5f), new Vector3(YardX1 + 0.3f, 0f, YardZ1), h, "MaderaVieja");
            Facade(yard, "Callejon_Fondo", HalfWidth - 0.3f, SouthZ, RoofBZ1, h + 2f, 21);
            Wall(yard, "Callejon_Sur", new Vector3(YardX1, 0f, SouthZ + 0.3f), new Vector3(HalfWidth, 0f, SouthZ + 0.3f), h, "Yeso");

            // The first roof's house: a stone base, the climbing wall above the crates (standard), a deck of planks
            Span(yard, "Casa_A_Base", RoofX0, RoofX1, 0f, ClimbBase, YardZ1, RoofAZ1, "Piedra");
            Obstacle(yard, ParkourObstacleType.ClimbWall, "Casa_A_Muro", new Vector3((RoofX0 + RoofX1) * 0.5f, ClimbBase, YardZ1), new Vector3(RoofX1 - RoofX0, RoofTop - ClimbBase, RoofAZ1 - YardZ1),
                     "Yeso", "MaderaVieja");
            // The crates against it (a standard mantle, its face toward the yard)
            Obstacle(yard, ParkourObstacleType.Mantle, "Cajas", new Vector3(CratesX, 0f, YardZ1 - CrateDepth), new Vector3(CrateWidth, ClimbBase, CrateDepth), "MaderaVieja");

            // (2026-11-20, Axel) no raiders in the yard: only its well
            Vector3 c = new Vector3(2f, 0f, -323f);
            Box(yard, "Pozo", c + new Vector3(3.5f, 0.45f, -2.5f), new Vector3(1.8f, 0.9f, 1.8f), "Piedra", 45f);
            // (2026-11-20, Axel: "al salir de la casa estás encerrado... una puerta pero bloqueada con escombros") the yard's gate to
            // the back lane: its posts and roofed lintel, a leaf torn off into the yard, the other hanging, and the lane's burning
            // rubble heaped into it (a hidden solid keeps it shut): the yard is closed, the crates and the wall are the way on
            float gz0 = -320f, gz1 = -317.5f, gx = YardX1 + 0.3f, gc = (gz0 + gz1) * 0.5f;
            for (int j = 0; j < 2; j++)
                Box(yard, $"Porton_Poste_{j}", new Vector3(gx, 1.7f, j == 0 ? gz0 - 0.12f : gz1 + 0.12f), new Vector3(0.3f, 3.4f, 0.3f), "Vigas");
            Box(yard, "Porton_Dintel", new Vector3(gx, 3.45f, gc), new Vector3(0.36f, 0.28f, gz1 - gz0 + 0.9f), "Vigas", collider: false);
            Box(yard, "Porton_Tejadillo", new Vector3(gx, 3.7f, gc), new Vector3(1.3f, 0.12f, gz1 - gz0 + 1.4f), "Tejas", collider: false);
            Box(yard, "Porton_Hoja_Caida", new Vector3(gx - 1.6f, 0.05f, gc - 0.2f), new Vector3(1.25f, 0.08f, 2.5f), "Itado", 14f, false);
            Box(yard, "Porton_Hoja_Colgada", new Vector3(gx - 0.5f, 1.4f, gz1 - 0.2f), new Vector3(0.08f, 2.6f, 1.2f), "Itado", collider: false, rotation: Quaternion.Euler(0f, 55f, 6f));
            GameObject gateSolid = Span(yard, "Porton_Bloqueado", gx - 0.35f, gx + 1.8f, 0f, 3.3f, gz0, gz1, "Escombros");
            gateSolid.GetComponent<MeshRenderer>().enabled = false;
            Box(yard, "Porton_Escombros", new Vector3(gx + 0.9f, 0.7f, gc), new Vector3(2.4f, 1.5f, 2.6f), "Escombros", collider: false, rotation: Quaternion.Euler(0f, 8f, 6f));
            for (int k = 0; k < 4; k++)
                Box(yard, $"Porton_Viga_{k}", new Vector3(gx + 0.3f + (k % 2) * 0.5f, 0.6f + k * 0.55f, gc), new Vector3(0.26f, 0.26f, 3.4f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(k % 2 == 0 ? 18f : -22f, (k - 1.5f) * 10f, (k - 1.5f) * 8f));
            Box(yard, "Porton_Tejas", new Vector3(gx + 0.6f, 1.6f, gc + 0.4f), new Vector3(1.6f, 0.14f, 1.2f), "Tejas", collider: false, rotation: Quaternion.Euler(-24f, 20f, 30f));
            Fire(yard, "Fuego_Porton", new Vector3(gx + 1.3f, 0.6f, gc), new Vector3(1.4f, 0.8f, 2.2f));
            // The back lane beyond it burns: rubble, fallen beams and flames along it (seen over the walls)
            for (int k = 0; k < 4; k++)
            {
                Vector3 at = new Vector3(15.5f + (k % 2) * 4.5f, 0f, -327f + k * 9f);
                Box(yard, $"Callejon_Escombros_{k}", at + new Vector3(0f, 0.5f, 0f), new Vector3(3.2f, 1f, 2.4f), "Escombros", collider: false, rotation: Quaternion.Euler(0f, k * 35f, 5f));
                Box(yard, $"Callejon_Viga_{k}", at + new Vector3(0.3f, 1.1f, 0.2f), new Vector3(0.28f, 0.28f, 3.6f), "Carbon", collider: false, rotation: Quaternion.Euler(20f, k * 50f, 12f));
                Fire(yard, $"Fuego_Callejon_{k}", at + new Vector3(0f, 0.9f, 0f), new Vector3(2.2f, 1f, 1.8f));
            }
            // What the raid left in the yard: the well's rope cut and its bucket thrown down, barrels and a crate broken open,
            // rice bales, a jar and a lantern smashed, sandals lost, a war hat, a catapult stone in the earth, arrows in the walls
            Vector3 well = c + new Vector3(3.5f, 0f, -2.5f);
            for (int j = -1; j <= 1; j += 2)
                Box(yard, $"Pozo_Poste_{j}", well + new Vector3(j * 0.75f, 1.35f, 0f), new Vector3(0.12f, 1.8f, 0.12f), "Vigas", collider: false);
            Box(yard, "Pozo_Travesano", well + new Vector3(0f, 2.2f, 0f), new Vector3(1.7f, 0.12f, 0.12f), "Vigas", collider: false);
            WarProps.HangingRope(yard, "Pozo_Cuerda", well + new Vector3(0.1f, 2.15f, 0f), 0.7f);
            Box(yard, "Pozo_Cubo", well + new Vector3(1.3f, 0.15f, 0.6f), new Vector3(0.3f, 0.3f, 0.3f), "MaderaVieja", collider: false, rotation: Quaternion.Euler(0f, 30f, 80f));
            WarProps.Rope(yard, "Pozo_Cuerda_Cortada", well + new Vector3(1.1f, 0f, -0.9f), 140f);
            WarProps.Barrel(yard, "Barril_A", new Vector3(9.2f, 0f, -330.4f), 0f, false);
            WarProps.Barrel(yard, "Barril_B", new Vector3(8.1f, 0f, -329.6f), 35f, true);
            WarProps.Crate(yard, "Caja_A", new Vector3(10.4f, 0f, -329.9f), 12f, true);
            WarProps.RiceBale(yard, "Tawara_A", new Vector3(-6.2f, 0f, -316.6f), 70f, true);
            WarProps.RiceBale(yard, "Tawara_B", new Vector3(-7.3f, 0f, -317.2f), 95f, false);
            WarProps.SakeJar(yard, "Kame", new Vector3(10.6f, 0f, -322.4f), 0f, true);
            WarProps.PaperLantern(yard, "Chochin_Patio", new Vector3(0.5f, 0f, -330.4f), 60f, true);
            WarProps.Waraji(yard, "Waraji_Patio", new Vector3(-9.6f, 0f, -327.3f), 200f);
            WarProps.Shards(yard, "Tiestos_Patio", new Vector3(-3.8f, 0f, -329.2f), 5f, 9);
            WarProps.Jingasa(yard, "Jingasa_Patio", new Vector3(2.6f, 0f, -317.2f), 30f, 25f);
            WarProps.RoofImpact(yard, "Impacto_Patio", new Vector3(-2.6f, 0f, -320.5f), 25f, 31);
            (Vector3 at, Vector3 flight)[] yardArrows =
            {
                (new Vector3(-9.5f, 1.4f, SouthZ + 0.6f), new Vector3(0.15f, -0.2f, -1f)), (new Vector3(-5f, 2.2f, SouthZ + 0.6f), new Vector3(-0.1f, -0.15f, -1f)),
                (new Vector3(1.2f, 1.1f, SouthZ + 0.6f), new Vector3(0.2f, -0.1f, -1f)), (new Vector3(4.6f, 2.7f, SouthZ + 0.6f), new Vector3(0f, -0.25f, -1f)),
                (new Vector3(YardX1, 1.8f, -328.2f), new Vector3(1f, -0.15f, 0.2f)), (new Vector3(YardX1, 2.5f, -323.8f), new Vector3(1f, -0.2f, -0.1f)),
                (new Vector3(YardX1, 1.2f, -315.5f), new Vector3(1f, -0.1f, 0.15f)), (new Vector3(9.5f, 2.4f, YardZ1), new Vector3(0.1f, -0.15f, 1f)),
                (new Vector3(10.8f, 3.1f, YardZ1), new Vector3(-0.1f, -0.2f, 1f)),
            };
            for (int k = 0; k < yardArrows.Length; k++) WarProps.Arrow(yard, $"Flecha_Patio_{k}", yardArrows[k].at, yardArrows[k].flight);
            var rubble = new GameObject("Escombros_Ardiendo").transform;
            rubble.SetParent(yard, false);
            Vector3 pile = new Vector3(CratesX + 4.6f, 0f, YardZ1 - 1.4f);
            Box(rubble, "Vigas_A", pile + new Vector3(0f, 0.3f, 0f), new Vector3(2.6f, 0.3f, 0.3f), "Carbon", rotation: Quaternion.Euler(0f, 20f, 12f));
            Box(rubble, "Vigas_B", pile + new Vector3(0.3f, 0.45f, -0.3f), new Vector3(0.3f, 0.3f, 2.2f), "Carbon", rotation: Quaternion.Euler(-14f, -10f, 0f));
            Box(rubble, "Tejas", pile + new Vector3(-0.4f, 0.15f, 0.2f), new Vector3(1.6f, 0.3f, 1.2f), "Escombros", 30f);
            Fire(rubble, "Fuego", pile + new Vector3(0f, 0.3f, 0f), new Vector3(2f, 0.6f, 1.4f));
        }

        // ─── The roofs ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Roof A (climbed), the alley north of it (2 m, heaped with rubble 2.5 m under roof B: whoever falls in climbs roof B's
        /// face again), roof B with a fallen beam across it burning on top (slide under it), and on west over a narrow roof onto
        /// roof C, against the town hall's window. Their east edge is the burnt wall over the burning lane.
        /// </summary>
        private static void BuildRoofs(Transform root)
        {
            var roofs = new GameObject("Tejados").transform;
            roofs.SetParent(root, false);
            // Roof B: a base, and a standard ledge (2.5 m) over it, its west face over the gap
            Span(roofs, "Casa_B_Base", RoofX0, RoofX1, 0f, RoofBBase, RoofBZ0, RoofBZ1, "Piedra");
            Obstacle(roofs, ParkourObstacleType.Ledge, "Casa_B", new Vector3((RoofX0 + RoofX1) * 0.5f, RoofBBase, RoofBZ0), new Vector3(RoofX1 - RoofX0, RoofTop - RoofBBase, RoofBZ1 - RoofBZ0),
                     "Yeso", "Tejas");
            GameObject fallenBar = Obstacle(roofs, ParkourObstacleType.SlideBar, "Viga_Caida", new Vector3((RoofX0 + RoofX1) * 0.5f, RoofTop, BeamZ),
                                            new Vector3(RoofX1 - RoofX0 - 0.2f, SlideClearance, 1.0f), "Carbon");
            // (2026-11-20, Axel: "aparece de la nada y nada la sostiene... ponla en fuego, que deslizarse sea escapar del fuego sin
            // daño") and (2026-11-21, Axel: "te dije que era como un tronco, algo más genuino, no un trozo perfecto con llamas
            // encima") what fell across roof B is a cedar's trunk, round and barked, its back burning: it came down with the storey
            // that stood on the roof's east end (its charred frame still stands there, snapped), its west end on a heap of the
            // wall's stones, its east end in the broken frame. Its branches stand broken out of it and its butt is splintered.
            // The bar keeps the slide (its look hidden: the trunk is the look), its underside 1.1 m over the roof; a hidden solid
            // over it keeps it from being climbed, and its fire burns whoever tries
            foreach (MeshRenderer r in fallenBar.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            const float trunkRadius = 0.38f;
            float barTop = RoofTop + SlideClearance + ParkourStandard.SlideBarThickness;
            float trunkY = RoofTop + SlideClearance + trunkRadius + 0.03f, trunkX0 = RoofX0 - 0.7f, trunkX1 = RoofX1 - 0.1f;
            var trunk = new GameObject("Tronco_Caido").transform;
            trunk.SetParent(roofs, false);
            trunk.SetPositionAndRotation(new Vector3((trunkX0 + trunkX1) * 0.5f, trunkY, BeamZ), Quaternion.Euler(0f, 2.5f, 0f));
            Log(trunk, "Fuste", trunk.position, trunkX1 - trunkX0, trunkRadius, trunk.rotation * Quaternion.Euler(0f, 0f, 90f), "Tronco");
            (Vector3 at, Vector3 euler, float length)[] branches =
            {
                (new Vector3(-3.4f, 0.2f, 0.25f), new Vector3(35f, 0f, -55f), 0.9f), (new Vector3(-0.9f, 0.28f, -0.2f), new Vector3(-40f, 0f, -70f), 0.7f),
                (new Vector3(2.2f, 0.18f, 0.28f), new Vector3(55f, 0f, 60f), 1.1f), (new Vector3(4.4f, -0.15f, -0.3f), new Vector3(-60f, 0f, 40f), 0.6f),
            };
            for (int k = 0; k < branches.Length; k++)
            {
                Quaternion turn = trunk.rotation * Quaternion.Euler(branches[k].euler);
                Log(trunk, $"Rama_{k}", trunk.TransformPoint(branches[k].at) + turn * Vector3.up * (branches[k].length * 0.5f), branches[k].length, 0.07f, turn, "Rama");
            }
            // its butt, snapped: splinters standing out of the east end
            for (int k = 0; k < 7; k++)
            {
                Quaternion round = Quaternion.Euler(k * 51f, 0f, 0f);
                Vector3 at = trunk.TransformPoint(new Vector3((trunkX1 - trunkX0) * 0.5f + 0.25f, 0f, 0f) + round * new Vector3(0f, trunkRadius * (0.2f + (k % 3) * 0.25f), 0f));
                Box(trunk, $"Astilla_{k}", at, new Vector3(0.5f + (k % 3) * 0.2f, 0.07f, 0.09f), k % 2 == 0 ? "Carbon" : "Vigas", collider: false,
                    rotation: trunk.rotation * round * Quaternion.Euler(0f, (k % 3 - 1) * 12f, (k % 2 == 0 ? 8f : -10f)));
            }
            // what it lies on: its west end on the wall's stones, its east end on the storey's wreck (hidden solids keep them firm)
            foreach ((string end, float x0, float x1) in new[] { ("Oeste", RoofX0 - 0.6f, RoofX0 + 0.9f), ("Este", RoofX1 - 0.9f, RoofX1) })
            {
                GameObject rest = Span(roofs, $"Viga_Apoyo_{end}", x0, x1, RoofTop, RoofTop + SlideClearance, BeamZ - 0.6f, BeamZ + 0.6f, "Escombros");
                rest.GetComponent<MeshRenderer>().enabled = false;
                float cx = (x0 + x1) * 0.5f;
                Box(roofs, $"Apoyo_{end}_Piedra_A", new Vector3(cx, RoofTop + 0.35f, BeamZ - 0.15f), new Vector3(1.3f, 0.7f, 1f), "Piedra", collider: false, rotation: Quaternion.Euler(4f, 18f, -6f));
                Box(roofs, $"Apoyo_{end}_Piedra_B", new Vector3(cx + 0.1f, RoofTop + 0.85f, BeamZ + 0.1f), new Vector3(0.9f, 0.5f, 0.8f), "Piedra", collider: false, rotation: Quaternion.Euler(-7f, -25f, 9f));
                Box(roofs, $"Apoyo_{end}_Escombros", new Vector3(cx, RoofTop + 0.25f, BeamZ + 0.45f), new Vector3(1.6f, 0.5f, 0.9f), "Escombros", collider: false, rotation: Quaternion.Euler(8f, 30f, 4f));
                Box(roofs, $"Apoyo_{end}_Madero", new Vector3(cx, RoofTop + 0.6f, BeamZ - 0.5f), new Vector3(0.2f, 0.2f, 1.9f), "Carbon", collider: false, rotation: Quaternion.Euler(-28f, 40f, 0f));
            }
            GameObject over = Span(roofs, "Viga_Bloqueo", RoofX0, RoofX1, barTop + 0.05f, RoofTop + 3.2f, BeamZ - 0.3f, BeamZ + 0.3f, "Carbon");
            over.GetComponent<MeshRenderer>().enabled = false;
            // the frame of the storey it fell from, at the east end: two charred posts, its top beam snapped and hanging
            for (int j = -1; j <= 1; j += 2)
                Box(roofs, $"Piso_Roto_Poste_{j}", new Vector3(RoofX1 - 0.35f, RoofTop + 1.9f, BeamZ + j * 1.7f), new Vector3(0.28f, 3.8f, 0.28f), "Carbon");
            Box(roofs, "Piso_Roto_Viga", new Vector3(RoofX1 - 0.35f, RoofTop + 3.4f, BeamZ - 0.6f), new Vector3(0.26f, 0.26f, 3.2f), "Carbon", collider: false, rotation: Quaternion.Euler(-24f, 0f, 0f));
            Box(roofs, "Piso_Roto_Tablas", new Vector3(RoofX1 - 0.9f, RoofTop + 3.2f, BeamZ + 1.5f), new Vector3(1.2f, 0.08f, 1.6f), "MaderaVieja", collider: false, rotation: Quaternion.Euler(10f, 0f, -35f));
            Fire(roofs, "Fuego_Viga", new Vector3((trunkX0 + trunkX1) * 0.5f, trunkY + trunkRadius - 0.05f, BeamZ), new Vector3(9.5f, 0.4f, 0.3f));
            Fire(roofs, "Fuego_Piso_Roto", new Vector3(RoofX1 - 0.5f, RoofTop + 2.6f, BeamZ + 1.7f), new Vector3(0.5f, 0.8f, 0.5f));
            // (2026-11-20, Axel: "ese espacio donde hay fuego quítalo después del slide y deja un camino unido") past the beam roof B
            // goes on west into roof C: the gap between them is a narrow house now, roofed like them, one walk
            Span(roofs, "Union_Tejados", RoofCX1, RoofX0, 0f, RoofTop - 0.03f, RoofCZ0, RoofBZ1, "Yeso");
            Span(roofs, "Union_Tejados_Cubierta", RoofCX1, RoofX0, RoofTop - 0.03f, RoofTop, RoofCZ0, RoofBZ1, "Tejas");
            // (2026-11-20, Axel: the street blocked) the alley between roofs A and B heaped with rubble up to 2.5 m under roof B (a
            // fall in it climbs roof B's face again), and the burnt wall of the houses along the lane closing the roofs' east edge
            // and the alley's end: the lane below burns, nobody goes down to it
            Span(roofs, "Callejon_Escombros", RoofX0, RoofX1, 0f, AlleyRubble, RoofAZ1, RoofBZ0, "Escombros");
            for (int k = 0; k < 4; k++)
                Box(roofs, $"Callejon_Madero_{k}", new Vector3(1.5f + k * 3f, AlleyRubble + 0.15f, (RoofAZ1 + RoofBZ0) * 0.5f), new Vector3(0.24f, 0.24f, 2.6f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(8f, 25f - k * 17f, 6f));
            bool InLane(float z, float half) => z + half > RoofAZ1 - 0.1f && z - half < RoofBZ0 + 0.1f;
            Span(roofs, "Muro_Vecino_Sur", RoofX1, RoofX1 + 0.4f, 0f, RoofTop + 2f, YardZ1, RoofAZ1, "MaderaVieja");
            Span(roofs, "Muro_Vecino", RoofX1, RoofX1 + 0.4f, 0f, RoofTop + 2f, RoofBZ0, RoofBZ1, "MaderaVieja");
            for (int k = 0; k <= 8; k++)
            {
                float pz = Mathf.Lerp(YardZ1 + 0.2f, RoofBZ1 - 0.2f, k / 8f);
                if (InLane(pz, 0.12f)) continue;
                Box(roofs, $"Muro_Vecino_Poste_{k}", new Vector3(RoofX1 + 0.05f, (RoofTop + 2f) * 0.5f, pz), new Vector3(0.24f, RoofTop + 2f, 0.24f), "Carbon", collider: false);
            }
            for (int k = 0; k < 5; k++)
            {
                float rz = YardZ1 + 2.5f + k * 5f, rl = 1.6f + (k % 2);
                if (InLane(rz, rl * 0.5f)) continue;
                Box(roofs, $"Muro_Vecino_Roto_{k}", new Vector3(RoofX1 + 0.2f, RoofTop + 2.25f, rz), new Vector3(0.4f, 0.5f + (k % 3) * 0.3f, rl), "Carbon",
                    collider: false, rotation: Quaternion.Euler(0f, 0f, k % 2 == 0 ? 8f : -6f));
            }
            // (2026-11-21, Axel: "en el primer salto pon como una puerta arriba y debajo como una puerta para justificar ese
            // espacio") the gap is the lane between the two houses: where it meets the burning street its roofed wooden gate stands
            // shut and charred, its foot buried in the rubble (a hidden solid keeps it shut); on both roofs' edges the frame of the
            // door each upper storey opened onto the lane, its walls broken down to stumps round it (scenery, no colliders: the
            // jump goes from doorway to doorway)
            var laneGate = new GameObject("Porton_Callejon").transform;
            laneGate.SetParent(roofs, false);
            float gx = RoofX1 + 0.2f, gz0 = RoofAZ1, gz1 = RoofBZ0, gzc = (gz0 + gz1) * 0.5f, gateTop = RoofTop + 0.6f, leafBottom = AlleyRubble - 0.3f;
            GameObject shut = Span(laneGate, "Cierre", RoofX1, RoofX1 + 0.4f, 0f, RoofTop + 2f, gz0, gz1, "Carbon");
            shut.GetComponent<MeshRenderer>().enabled = false;
            for (int sd = -1; sd <= 1; sd += 2)
                Box(laneGate, $"Poste_{sd}", new Vector3(gx, gateTop * 0.5f, gzc + sd * ((gz1 - gz0) * 0.5f + 0.1f)), new Vector3(0.26f, gateTop, 0.26f), "Carbon", collider: false);
            Box(laneGate, "Dintel", new Vector3(gx, gateTop - 0.2f, gzc), new Vector3(0.3f, 0.3f, gz1 - gz0 + 0.7f), "Vigas", collider: false);
            TownDressing.GableRoof(_mats, laneGate, "Tejadillo", new Vector3(gx, gateTop + 0.02f, gzc), 1.1f, gz1 - gz0 + 0.8f, 0f, 30f, 0.35f);
            float leafHeight = gateTop - 0.35f - leafBottom;
            Box(laneGate, "Hoja_Sur", new Vector3(gx - 0.05f, leafBottom + leafHeight * 0.5f, gzc - 0.49f), new Vector3(0.1f, leafHeight, 0.96f), "Itado", collider: false);
            Box(laneGate, "Hoja_Norte", new Vector3(gx - 0.12f, leafBottom + leafHeight * 0.5f - 0.15f, gzc + 0.5f), new Vector3(0.1f, leafHeight, 0.96f), "Carbon", collider: false,
                rotation: Quaternion.Euler(-7f, 14f, 0f));   // torn off its upper hinge
            for (int k = 0; k < 3; k++)
                Box(laneGate, $"Travesano_{k}", new Vector3(gx - 0.13f, leafBottom + 0.6f + k * leafHeight * 0.35f, gzc - 0.49f), new Vector3(0.06f, 0.14f, 0.9f), "Vigas", collider: false);
            Box(laneGate, "Kannuki", new Vector3(gx - 0.2f, leafBottom + leafHeight * 0.55f, gzc - 0.2f), new Vector3(0.12f, 0.14f, 1.6f), "Carbon", collider: false,
                rotation: Quaternion.Euler(16f, 0f, 0f));   // its bar, knocked askew
            Fire(laneGate, "Fuego_Porton", new Vector3(gx - 0.6f, AlleyRubble + 0.25f, gzc), new Vector3(0.6f, 0.6f, 1.3f));
            foreach ((string roof, float z, float inward) in new[] { ("A", RoofAZ1 - 0.08f, -1f), ("B", RoofBZ0 + 0.08f, 1f) })
            {
                float d0 = CratesX - 1.25f, d1 = CratesX + 1.25f, doorTop = RoofTop + 2.6f;
                for (int sd = -1; sd <= 1; sd += 2)
                    Box(roofs, $"Puerta_Tejado_{roof}_Jamba_{sd}", new Vector3(sd < 0 ? d0 - 0.08f : d1 + 0.08f, (RoofTop + doorTop) * 0.5f, z), new Vector3(0.16f, doorTop - RoofTop, 0.16f),
                        "Carbon", collider: false);
                Box(roofs, $"Puerta_Tejado_{roof}_Dintel", new Vector3(CratesX, doorTop + 0.07f, z), new Vector3(d1 - d0 + 0.5f, 0.14f, 0.16f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(0f, 0f, roof == "A" ? 4f : -3f));
                Box(roofs, $"Puerta_Tejado_{roof}_Umbral", new Vector3(CratesX, RoofTop + 0.04f, z), new Vector3(d1 - d0, 0.08f, 0.16f), "Vigas", collider: false);
                Box(roofs, $"Puerta_Tejado_{roof}_Hoja", new Vector3(d1 + 1.1f, RoofTop + 0.05f, z + inward * 0.9f), new Vector3(0.9f, 0.04f, 1.8f), "Shoji", collider: false,
                    rotation: Quaternion.Euler(0f, roof == "A" ? 20f : -15f, 0f));
                int k = 0;
                foreach ((float a, float b) in new[] { (RoofX0 + 0.1f, d0 - 0.16f), (d1 + 0.16f, RoofX1 - 0.1f) })
                    for (float x = a; x < b - 0.2f; x += 1.2f, k++)
                    {
                        float w = Mathf.Min(1.2f, b - x), hh = 0.3f + ((k * 7 + (roof == "A" ? 3 : 0)) % 4) * 0.15f;
                        Box(roofs, $"Puerta_Tejado_{roof}_Muro_{k}", new Vector3(x + w * 0.5f, RoofTop + hh * 0.5f, z), new Vector3(w, hh, 0.14f), k % 3 == 0 ? "Carbon" : "Yeso", collider: false);
                    }
            }
            // Roof C (a platform), against the town hall's south wall and its window
            Span(roofs, "Casa_C", RoofCX0, RoofCX1, 0f, RoofTop - 0.03f, RoofCZ0, RoofCZ1, "Yeso");
            Span(roofs, "Casa_C_Cubierta", RoofCX0, RoofCX1, RoofTop - 0.03f, RoofTop, RoofCZ0, RoofCZ1, "Tejas");
            Box(roofs, "Casa_C_Borde_Roto", new Vector3((RoofCX0 + RoofCX1) * 0.5f, RoofTop - 0.2f, RoofCZ1 + 0.3f), new Vector3(RoofCX1 - RoofCX0, 0.18f, 0.9f), "Tejas",
                collider: false, rotation: Quaternion.Euler(35f, 0f, 2f));
            // Chimneys and tiles on the roofs (scenery)
            Box(roofs, "Chimenea_A", new Vector3(10.5f, RoofTop + 0.9f, -306f), new Vector3(0.9f, 1.8f, 0.9f), "Piedra");
            Box(roofs, "Chimenea_C", new Vector3(-12.5f, RoofTop + 0.9f, -291f), new Vector3(0.9f, 1.8f, 0.9f), "Piedra");
            Box(roofs, "Tejas_Sueltas", new Vector3(8f, RoofTop + 0.04f, -297f), new Vector3(2.2f, 0.06f, 1.4f), "Tejas", 17f, false);
            // (2026-11-20, Axel: "diséñalos rotos") the three roofs broken: tiles slid loose, charred rafters standing out of their
            // outer edges, ash, and fire at those edges (away from the way across them)
            var rng = new System.Random(294);
            float R() => (float)rng.NextDouble();
            (float x0, float x1, float z0, float z1, float edgeX)[] decks =
            {
                (RoofX0, RoofX1, YardZ1, RoofAZ1, RoofX1), (RoofX0, RoofX1, RoofBZ0, RoofBZ1, RoofX1), (RoofCX0, RoofCX1, RoofCZ0, RoofCZ1, RoofCX0),
            };
            for (int d = 0; d < decks.Length; d++)
            {
                var deck = decks[d];
                for (int k = 0; k < 14; k++)
                    Box(roofs, $"Tejado_{d}_Teja_{k}", new Vector3(Mathf.Lerp(deck.x0 + 0.4f, deck.x1 - 0.4f, R()), RoofTop + 0.02f, Mathf.Lerp(deck.z0 + 0.4f, deck.z1 - 0.4f, R())),
                        new Vector3(0.5f, 0.03f, 0.3f), "Tejas", collider: false, rotation: Quaternion.Euler((R() - 0.5f) * 10f, R() * 360f, (R() - 0.5f) * 10f));
                for (int k = 0; k < 2; k++)
                    Box(roofs, $"Tejado_{d}_Ceniza_{k}", new Vector3(Mathf.Lerp(deck.x0 + 1.5f, deck.x1 - 1.5f, R()), RoofTop + 0.025f + k * 0.006f, Mathf.Lerp(deck.z0 + 1.5f, deck.z1 - 1.5f, R())),
                        new Vector3(2.2f, 0.004f, 1.6f), "Ceniza", collider: false, rotation: Quaternion.Euler(0f, R() * 360f, 0f));
                float inward = deck.edgeX > 0f ? -1f : 1f;
                for (int k = 0; k < 4; k++)
                    Box(roofs, $"Tejado_{d}_Cabio_{k}", new Vector3(deck.edgeX + inward * 0.3f, RoofTop + 0.7f, Mathf.Lerp(deck.z0 + 1f, deck.z1 - 1f, k / 3f)), new Vector3(0.2f, 0.2f, 1.8f), "Carbon",
                        collider: false, rotation: Quaternion.Euler(-40f - R() * 20f, 90f * inward + (R() - 0.5f) * 30f, 0f));
                Fire(roofs, $"Fuego_Tejado_{d}", new Vector3(deck.edgeX + inward * 0.9f, RoofTop + 0.3f, (deck.z0 + deck.z1) * 0.5f + (d == 1 ? 3f : 0f)), new Vector3(1.2f, 0.5f, 3f));
            }
            // (2026-11-20, Axel: "los techos rotos como si fueran destruidos por catapultas") where the stones smashed into them,
            // and arrows in the chimneys and the neighbouring wall
            (string name, Vector3 at)[] hits =
            {
                ("A_1", new Vector3(2f, RoofTop, -306.5f)), ("A_2", new Vector3(9.5f, RoofTop, -311f)), ("B_1", new Vector3(2.4f, RoofTop, -297.6f)),
                ("B_2", new Vector3(8.6f, RoofTop, -290.2f)), ("C_1", new Vector3(-11.4f, RoofTop, -292.3f)), ("C_2", new Vector3(-12f, RoofTop, -285.6f)),
            };
            for (int k = 0; k < hits.Length; k++) WarProps.RoofImpact(roofs, "Impacto_" + hits[k].name, hits[k].at, k * 47f, 70 + k);
            (Vector3 at, Vector3 flight)[] roofArrows =
            {
                (new Vector3(10.05f, RoofTop + 1.2f, -306.2f), new Vector3(1f, -0.2f, 0.1f)), (new Vector3(-12.05f, RoofTop + 0.9f, -290.8f), new Vector3(-1f, -0.2f, 0f)),
                (new Vector3(RoofX1, RoofTop + 1.2f, -309f), new Vector3(1f, -0.1f, 0.2f)), (new Vector3(RoofX1, RoofTop + 0.8f, -297.5f), new Vector3(1f, -0.15f, -0.1f)),
                (new Vector3(RoofX1, RoofTop + 1.5f, -290f), new Vector3(1f, -0.1f, 0.1f)),
            };
            for (int k = 0; k < roofArrows.Length; k++) WarProps.Arrow(roofs, $"Flecha_Tejado_{k}", roofArrows[k].at, roofArrows[k].flight);
        }

        // ─── The house with its doors blocked ────────────────────────────────────────

        /// <summary>
        /// The town hall north of roof C: he goes in by its south window from roof C, its doors are blocked by fallen beams and
        /// fire, so the way out is over its fallen beams and furniture (a low, a high, a medium and a low standard vault) from
        /// room to room, turning left and right, and out of the window into the square (a medium vault). Its main door on the
        /// square is blocked too, and the little bridge over its front channel broken.
        /// </summary>
        private static void BuildHouse(Transform root)
        {
            var house = new GameObject("Casa_Bloqueada").transform;
            house.SetParent(root, false);
            float h = HouseWallHeight, t = 0.3f, x0 = HouseX0, x1 = HouseX1, z1 = SquareZ0;
            Span(house, "Muro_Oeste", x0 - t, x0, 0f, h, HouseZ0, z1, "MaderaVieja");
            Span(house, "Muro_Este", x1, x1 + t, 0f, h, HouseZ0, z1, "MaderaVieja");
            // (2026-11-20, Axel: "que los techos estén bien cubiertos") a gabled roof of tiles over the whole house, closed at both
            // ends by gables (he drops into room 1 from roof C under its eaves: they stand 2 m over him)
            float cx = (x0 + x1) * 0.5f, roofWidth = x1 - x0 + 2f * t, rise = roofWidth * 0.5f * Mathf.Tan(28f * Mathf.Deg2Rad);
            TownDressing.GableRoof(_mats, house, "Tejado", new Vector3(cx, h, (HouseZ0 + z1) * 0.5f), roofWidth, z1 - HouseZ0);
            MetricBox.CreateGable(house, "Hastial_Norte", new Vector3(cx, h - 0.02f, z1 - 0.2f), roofWidth, rise + 0.02f, 0.3f, Quaternion.identity, _mats["Yeso"]);
            MetricBox.CreateGable(house, "Hastial_Sur", new Vector3(cx, h - 0.02f, HouseZ0 + 0.1f), roofWidth, rise + 0.02f, 0.2f, Quaternion.identity, _mats["MaderaVieja"]);
            // (2026-11-20, Axel: a window that says it is the way in) its south wall over roof C, open by a wide broken window
            // (2.25 m: a standing body goes through), its frame, its lattice hanging, a torch beside it; he drops into room 1
            float sw0 = -8.8f, sw1 = -5.2f, swTop = h - 0.25f, sz = HouseZ0;
            Span(house, "Muro_Sur_Oeste", x0 - t, sw0, RoofTop, h, sz, sz + 0.3f, "Yeso");
            Span(house, "Muro_Sur_Este", sw1, x1 + t, RoofTop, h, sz, sz + 0.3f, "Yeso");
            Span(house, "Muro_Sur_Dintel", sw0, sw1, swTop, h, sz, sz + 0.3f, "Yeso");
            for (int j = -1; j <= 1; j += 2)
                Box(house, $"Ventana_Sur_Jamba_{j}", new Vector3(j < 0 ? sw0 - 0.07f : sw1 + 0.07f, (RoofTop + swTop) * 0.5f, sz - 0.04f), new Vector3(0.14f, swTop - RoofTop, 0.1f), "Vigas", collider: false);
            Box(house, "Ventana_Sur_Dintel", new Vector3((sw0 + sw1) * 0.5f, swTop + 0.08f, sz - 0.04f), new Vector3(sw1 - sw0 + 0.5f, 0.16f, 0.1f), "Vigas", collider: false);
            Box(house, "Ventana_Sur_Repisa", new Vector3((sw0 + sw1) * 0.5f, RoofTop + 0.04f, sz - 0.04f), new Vector3(sw1 - sw0 + 0.3f, 0.08f, 0.14f), "Vigas", collider: false);
            Box(house, "Ventana_Sur_Celosia", new Vector3(sw0 + 0.5f, RoofTop + 1.3f, sz + 0.2f), new Vector3(1.4f, 1.8f, 0.04f), "Koshi", collider: false,
                rotation: Quaternion.Euler(0f, 0f, -22f));
            Box(house, "Ventana_Sur_Celosia_Rota", new Vector3(sw1 - 0.6f, RoofTop + 0.05f, sz - 0.6f), new Vector3(1.2f, 0.04f, 0.9f), "Koshi", collider: false,
                rotation: Quaternion.Euler(0f, 18f, 0f));
            TownDressing.Torch(_mats, house, "Antorcha_Ventana", new Vector3(sw1 + 0.7f, RoofTop + 1.7f, sz - 0.1f), Vector3.back);
            // Room 1 to room 2: the wall, open at its west end, a fallen beam across the opening
            Span(house, "Pared_1", Room1OpeningX1, x1, 0f, h, Room1Z1 - 0.15f, Room1Z1 + 0.15f, "Yeso");
            // (2026-11-20, Axel: vaults "más genuinos y dinámicos", the whole repertoire) a low beam, a high chest, the medium
            // table, a low beam again and the medium window: each asks for another vault
            // (2026-11-21, Axel: "desarrolla un camino lineal donde se muestren todos los vaults, que sea la única opción para salir;
            // todos los demás caminos destrozados y con fuego") one way through the hall, seven vaults of every kind in a row: the
            // fallen pillar (low and deep), the barred door (medium and thin), the chest (high), the table (medium), a beam (low), the
            // magistrate's desk (medium and deep) and the window; the rest of each room burns
            Obstacle(house, ParkourObstacleType.LowVault, "Pilar_Caido", new Vector3(-9f, 0f, (HouseZ0 + Room1Z1 - 0.15f) * 0.5f), new Vector3(Room1Z1 - 0.15f - HouseZ0 - 0.1f, 0.6f, 1.2f),
                     "Vigas", yaw: -90f);
            Obstacle(house, ParkourObstacleType.MediumVault, "Viga_Puerta", new Vector3((x0 + Room1OpeningX1) * 0.5f, 0f, Room1Z1 - 0.15f), new Vector3(Room1OpeningX1 - x0, 1f, 0.3f),
                     "MaderaVieja", "Carbon");
            Fire(house, "Fuego_Sala1_Este", new Vector3(-3.6f, 0.3f, -279.4f), new Vector3(1.4f, 0.8f, 2.2f));
            // Room 2: the overturned chest across it (east), then the wall open at its east end, a table across the opening
            Obstacle(house, ParkourObstacleType.HighVault, "Cofre_Volcado", new Vector3(ChestX, 0f, (Room1Z1 + Room2Z1) * 0.5f), new Vector3(Room2Z1 - Room1Z1 - 0.3f, 1.1f, 0.4f),
                     "MaderaVieja", yaw: 90f);
            Span(house, "Pared_2", x0, Room2OpeningX0, 0f, h, Room2Z1 - 0.15f, Room2Z1 + 0.15f, "Yeso");
            Obstacle(house, ParkourObstacleType.MediumVault, "Mesa_Caida", new Vector3((Room2OpeningX0 + x1) * 0.5f, 0f, Room2Z1 - 0.2f), new Vector3(x1 - Room2OpeningX0, VaultHeight, 0.5f), "MaderaVieja");
            float lane = HallLaneX0;
            // (2026-11-28) the low beam between the table and the desk went; (2026-12-02, Axel: "elimina el obstáculo que está
            // justo antes de salir de la ventana") the desk too: from the table the way runs straight to the window
            // the hall west of the way: its ceiling fell in and burns (a hidden solid keeps the heap a wall)
            GameObject fallen = Span(house, "Sala_Derrumbe", lane - 0.4f, lane, 0f, 2.8f, Room2Z1 + 0.15f, z1 - 0.4f, "Escombros");
            fallen.GetComponent<MeshRenderer>().enabled = false;
            for (int k = 0; k < 4; k++)
            {
                float hz0 = Room2Z1 + 1.2f + k * 2.6f;
                Box(house, $"Sala_Derrumbe_Monton_{k}", new Vector3(lane - 0.9f, 0.5f, hz0), new Vector3(1.6f, 1f + (k % 2) * 0.4f, 2.4f), "Escombros", collider: false,
                    rotation: Quaternion.Euler(0f, k * 23f, k % 2 == 0 ? 8f : -6f));
                Box(house, $"Sala_Derrumbe_Viga_{k}", new Vector3(lane - 0.7f, 1.4f, hz0 + 0.4f), new Vector3(0.26f, 0.26f, 3.4f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(k % 2 == 0 ? 28f : -24f, 10f - k * 9f, 12f));
                Box(house, $"Sala_Derrumbe_Techo_{k}", new Vector3(lane - 1.6f, 1.1f, hz0 - 0.3f), new Vector3(2.2f, 0.05f, 1.6f), "MaderaVieja", collider: false,
                    rotation: Quaternion.Euler(0f, 15f, -40f + k * 6f));
                if (k != 2) Fire(house, $"Fuego_Sala_{k}", new Vector3(lane - 1.1f, 1f, hz0), new Vector3(0.8f, 0.8f, 1.2f));
            }
            // Room 3: the north wall onto the square, its door blocked, its window the way out (a sill of 1.05 m)
            Span(house, "Muro_Norte_Oeste", x0 - t, DoorX0, 0f, h, z1 - 0.4f, z1, "Yeso");
            Span(house, "Muro_Norte_Medio", DoorX1, WindowX0, 0f, h, z1 - 0.4f, z1, "Yeso");
            Span(house, "Muro_Norte_Este", WindowX1, x1 + t, 0f, h, z1 - 0.4f, z1, "Yeso");
            Span(house, "Muro_Ventana", WindowX0, WindowX1, WindowTop, h, z1 - 0.4f, z1, "Yeso");
            Obstacle(house, ParkourObstacleType.MediumVault, "Ventana", new Vector3((WindowX0 + WindowX1) * 0.5f, 0f, z1 - 0.4f), new Vector3(WindowX1 - WindowX0, VaultHeight, 0.4f), "MaderaVieja");
            // (2026-11-20) its frame on both faces, and its lattice slid open over the wall west of it
            float wc = (WindowX0 + WindowX1) * 0.5f, ww = WindowX1 - WindowX0;
            foreach (float fz in new[] { z1 - 0.44f, z1 + 0.04f })
            {
                string sideName = fz < z1 ? "Dentro" : "Fuera";
                for (int j = -1; j <= 1; j += 2)
                    Box(house, $"Ventana_Jamba_{j}_{sideName}", new Vector3(wc + j * (ww * 0.5f + 0.06f), (VaultHeight + WindowTop) * 0.5f, fz), new Vector3(0.12f, WindowTop - VaultHeight, 0.08f),
                        "Vigas", collider: false);
                Box(house, $"Ventana_Dintel_{sideName}", new Vector3(wc, WindowTop + 0.07f, fz), new Vector3(ww + 0.36f, 0.14f, 0.08f), "Vigas", collider: false);
            }
            Box(house, "Ventana_Celosia", new Vector3(WindowX0 - ww * 0.45f, (VaultHeight + WindowTop) * 0.5f, z1 + 0.05f), new Vector3(ww * 0.9f, WindowTop - VaultHeight - 0.1f, 0.04f), "Koshi", collider: false);
            Span(house, "Muro_Puerta", DoorX0, DoorX1, 2.6f, h, z1 - 0.4f, z1, "Yeso");
            // The blocked door (2026-11-20: a real doorway): its frame, its shoji leaf slid open over the wall, the square seen
            // through it, and the charred beams fallen across it, burning (a hidden solid keeps them a wall)
            float dc = (DoorX0 + DoorX1) * 0.5f, dw = DoorX1 - DoorX0;
            for (int j = -1; j <= 1; j += 2)
                Box(house, $"Puerta_Jamba_{j}", new Vector3(dc + j * (dw * 0.5f + 0.07f), 1.3f, z1 - 0.2f), new Vector3(0.14f, 2.6f, 0.5f), "Vigas", collider: false);
            Box(house, "Puerta_Dintel", new Vector3(dc, 2.68f, z1 - 0.2f), new Vector3(dw + 0.44f, 0.16f, 0.5f), "Vigas", collider: false);
            Box(house, "Puerta_Hoja", new Vector3(DoorX1 + dw * 0.45f, 1.27f, z1 - 0.45f), new Vector3(dw * 0.9f, 2.5f, 0.05f), "Shoji", collider: false);
            GameObject blocked = Span(house, "Puerta_Bloqueada", DoorX0, DoorX1, 0f, 2.6f, z1 - 1.2f, z1 - 0.4f, "Carbon");
            blocked.GetComponent<MeshRenderer>().enabled = false;
            for (int i = 0; i < 4; i++)
                Box(house, $"Puerta_Viga_{i}", new Vector3(dc, 0.35f + i * 0.62f, z1 - 0.8f - (i % 2) * 0.3f), new Vector3(2.7f, 0.24f, 0.24f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(0f, 8f * (i - 1.5f), i % 2 == 0 ? 24f : -20f));
            Box(house, "Puerta_Escombros", new Vector3(dc, 0.25f, z1 - 1f), new Vector3(dw, 0.5f, 0.8f), "Escombros", 6f, false);
            Fire(house, "Fuego_Puerta", new Vector3(dc, 0.3f, z1 - 1.6f), new Vector3(2f, 0.8f, 0.6f));
            // The west door of room 1, blocked too (seen as he lands): its frame on the wall, the dark doorway, its plank leaf
            // fallen in, and beams burning across it
            Box(house, "Puerta_Oeste_Hueco", new Vector3(x0 + 0.02f, 1.15f, -279f), new Vector3(0.02f, 2.3f, 1.8f), "Interior", collider: false);
            for (int j = -1; j <= 1; j += 2)
                Box(house, $"Puerta_Oeste_Jamba_{j}", new Vector3(x0 + 0.06f, 1.2f, -279f + j * 0.97f), new Vector3(0.12f, 2.4f, 0.14f), "Vigas", collider: false);
            Box(house, "Puerta_Oeste_Dintel", new Vector3(x0 + 0.06f, 2.4f, -279f), new Vector3(0.12f, 0.16f, 2.2f), "Vigas", collider: false);
            Box(house, "Puerta_Oeste_Hoja", new Vector3(x0 + 0.9f, 0.08f, -278.6f), new Vector3(1.6f, 0.06f, 2.2f), "Itado", collider: false, rotation: Quaternion.Euler(0f, 12f, 0f));
            for (int i = 0; i < 2; i++)
                Box(house, $"Puerta_Oeste_Viga_{i}", new Vector3(x0 + 0.35f, 0.7f + i * 0.9f, -279f), new Vector3(0.22f, 0.22f, 2.6f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(i == 0 ? 25f : -30f, 0f, 0f));
            Fire(house, "Fuego_Puerta_Oeste", new Vector3(x0 + 0.6f, 0.3f, -279f), new Vector3(0.6f, 0.8f, 1.8f));
            // Room 1 lies open under the caved-in roof: charred rafters, tiles fallen in
            for (int i = 0; i < 3; i++)
                Box(house, $"Viga_Caida_{i}", new Vector3(-8f + i * 2.5f, h - 1f - i * 0.6f, -279f + i * 0.6f), new Vector3(0.25f, 0.25f, 6f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(20f + i * 8f, 70f + i * 15f, 0f));
            Box(house, "Tejas_Caidas", new Vector3(-4.5f, 0.15f, -280f), new Vector3(2.8f, 0.3f, 2f), "Tejas", 22f, false);
            // Room 3's furniture (scenery), a fallen screen
            Box(house, "Biombo", new Vector3(-6.5f, 0.12f, -262.8f), new Vector3(2.4f, 0.06f, 1.2f), "Tela", 30f, false);

            // (2026-11-20, Axel: "dentro diséñalo como un ayuntamiento con estructura") the town's hall: posts along its walls,
            // beams over rooms 2 and 3, a coffered ceiling over the hall burnt through in the middle, tatami in the hall, the
            // magistrate's raised floor with the clan's banner, a hanging scroll and his armour thrown down, the records' shelves
            // in room 2, the notice board and the counter at the entry; what the raid threw down lies on the floor (scenery: no
            // colliders but the raised floor, stepped onto)
            float hallZ0 = Room2Z1 + 0.15f, hallZ1 = z1 - 0.4f;
            for (float pz = HouseZ0 + 1.5f; pz < z1 - 0.5f; pz += 3f)
                for (int sd = -1; sd <= 1; sd += 2)
                    Box(house, $"Hashira_{sd}_{-pz:0}", new Vector3(sd < 0 ? x0 + 0.12f : x1 - 0.12f, 1.95f, pz), new Vector3(0.24f, 3.9f, 0.24f), "Vigas", collider: false);
            for (float bz = Room1Z1 + 1.5f; bz < z1 - 0.5f; bz += 3f)
                Box(house, $"Viga_Techo_{-bz:0}", new Vector3((x0 + x1) * 0.5f, 3.75f, bz), new Vector3(x1 - x0, 0.26f, 0.22f), "Vigas", collider: false);
            for (int k = 0; k < 4; k++)
            {
                float q0 = hallZ0 + k * (hallZ1 - hallZ0) / 4f, q1 = q0 + (hallZ1 - hallZ0) / 4f;
                if (k == 2)
                {
                    Box(house, "Techo_Sala_Colgado", new Vector3(-6f, 3.3f, (q0 + q1) * 0.5f), new Vector3(2.4f, 0.04f, 1.2f), "Carbon", collider: false, rotation: Quaternion.Euler(40f, 10f, 0f));
                    continue;   // burnt through: the roof's dark above
                }
                Span(house, $"Techo_Sala_{k}", x0, x1, 3.9f, 3.94f, q0, q1, "MaderaVieja", collider: false);
            }
            for (int k = 0; k <= 6; k++)
                Box(house, $"Techo_Sala_Liston_{k}", new Vector3(x0 + k * 2f, 3.86f, (hallZ0 + hallZ1) * 0.5f), new Vector3(0.08f, 0.06f, hallZ1 - hallZ0), "Vigas", collider: false);
            for (int ix = 0; ix < 6; ix++)
                for (int iz = 0; iz < 11; iz++)
                {
                    float tz = hallZ0 + 0.5f + iz * 0.95f;
                    if (tz > hallZ1 - 0.4f) continue;
                    Box(house, $"Tatami_{ix}_{iz}", new Vector3(x0 + 1f + ix * 2f, 0.01f, tz), new Vector3(1.92f, 0.02f, 0.88f), (ix * 7 + iz * 3) % 9 == 0 ? "Carbon" : "Tatami", collider: false);
                }
            // the magistrate's raised floor (jodan), north-west of the hall, beside the window
            Span(house, "Jodan", x0, -10.8f, 0f, 0.3f, -264f, hallZ1, "MaderaVieja");
            Span(house, "Jodan_Tatami", x0 + 0.1f, -10.9f, 0.3f, 0.32f, -263.9f, hallZ1 - 0.1f, "Tatami", collider: false);
            Box(house, "Jodan_Estandarte", new Vector3(x0 + 0.03f, 2.3f, -261.7f), new Vector3(0.02f, 2f, 1.1f), "Tela", collider: false);
            Box(house, "Jodan_Estandarte_Mon", new Vector3(x0 + 0.045f, 2.6f, -261.7f), new Vector3(0.005f, 0.5f, 0.5f), "Dorado", collider: false, rotation: Quaternion.Euler(45f, 0f, 0f));
            Box(house, "Kakejiku", new Vector3(x0 + 0.03f, 2.1f, -263.3f), new Vector3(0.02f, 1.1f, 0.55f), "Papel", collider: false, rotation: Quaternion.Euler(3f, 0f, 0f));
            Box(house, "Kakejiku_Roto", new Vector3(x0 + 0.6f, 0.33f, -263.1f), new Vector3(0.5f, 0.005f, 0.55f), "Papel", 20f, false);
            Box(house, "Zabuton", new Vector3(-12.4f, 0.37f, -261.4f), new Vector3(0.7f, 0.1f, 0.7f), "TelaRoja", 20f, false);
            Box(house, "Fumizukue", new Vector3(-11.9f, 0.55f, -263.2f), new Vector3(0.9f, 0.3f, 0.4f), "Laca", collider: false, rotation: Quaternion.Euler(0f, 15f, 95f));
            WarProps.ArmorStand(house, "Armadura_Senor", new Vector3(-13.2f, 0.32f, -260.6f), 75f);
            WarProps.Gunsen(house, "Gunsen", new Vector3(-11.6f, 0.32f, -262.4f), -30f);
            WarProps.Map(house, "Mapa_Militar", new Vector3(-12.6f, 0.32f, -262.9f), 15f);
            WarProps.Scroll(house, "Rollo_Jodan", new Vector3(-13.5f, 0.32f, -263.4f), 70f, true);
            WarProps.OilLantern(house, "Andon_Jodan", new Vector3(-13.5f, 0.32f, -259.9f), 0f, false);
            WarProps.Offerings(house, "Ofrendas_Jodan", new Vector3(-11.3f, 0.32f, -260.2f), 40f);
            // the hall's floor
            WarProps.Scroll(house, "Rollo_Sala", new Vector3(-7.4f, 0f, -262.4f), 10f, true);
            WarProps.OilLantern(house, "Andon_Sala", new Vector3(-12.4f, 0f, -266.8f), 60f, true);
            WarProps.Mask(house, "Mascara_Sala", new Vector3(-6.8f, 0f, -267.6f), 140f, true, true);
            WarProps.Tokkuri(house, "Tokkuri_Sala", new Vector3(-8.6f, 0f, -266f), 20f);
            WarProps.Shards(house, "Tiestos_Sala", new Vector3(-9.6f, 0f, -268.2f), 2f, 7);
            // room 2, the records: shelves on its walls, their scrolls and papers thrown over the floor
            Box(house, "Estante_Este", new Vector3(x1 - 0.25f, 1.1f, -273.8f), new Vector3(0.4f, 2.2f, 3.2f), "MaderaVieja", collider: false);
            Box(house, "Estante_Oeste", new Vector3(-12.2f, 1f, Room2Z1 - 0.4f), new Vector3(3.4f, 2f, 0.4f), "MaderaVieja", collider: false);
            for (int k = 0; k < 4; k++)
            {
                Box(house, $"Estante_Este_Balda_{k}", new Vector3(x1 - 0.47f, 0.3f + k * 0.55f, -273.8f), new Vector3(0.04f, 0.04f, 3.2f), "Vigas", collider: false);
                Box(house, $"Estante_Oeste_Balda_{k}", new Vector3(-12.2f, 0.3f + k * 0.5f, Room2Z1 - 0.62f), new Vector3(3.4f, 0.04f, 0.04f), "Vigas", collider: false);
            }
            WarProps.Scroll(house, "Rollo_Archivo_A", new Vector3(-3.4f, 0f, -274.6f), 80f, true);
            WarProps.Scroll(house, "Rollo_Archivo_B", new Vector3(-11.8f, 0f, -271.3f), 15f, false);
            WarProps.Scroll(house, "Rollo_Archivo_C", new Vector3(-10.6f, 0f, -271.6f), 140f, false);
            for (int k = 0; k < 8; k++)
                Box(house, $"Papel_Suelto_{k}", new Vector3(-13f + k * 1.4f, 0.006f, -274.6f + (k % 3) * 1.3f), new Vector3(0.3f, 0.004f, 0.4f), "Papel", k * 37f, false);
            // room 1, the entry: the notice board torn, the counter
            Box(house, "Kosatsu", new Vector3(-11f, 1.9f, HouseZ0 + 0.04f), new Vector3(2.4f, 1.2f, 0.06f), "MaderaVieja", collider: false);
            for (int k = 0; k < 3; k++)
                Box(house, $"Kosatsu_Aviso_{k}", new Vector3(-11.8f + k * 0.75f, 1.9f, HouseZ0 + 0.08f), new Vector3(0.45f, 0.6f, 0.005f), "Papel", collider: false, rotation: Quaternion.Euler(0f, 0f, (k - 1) * 4f));
            Box(house, "Kosatsu_Aviso_Caido", new Vector3(-10.4f, 0.006f, -280.6f), new Vector3(0.45f, 0.004f, 0.6f), "Papel", 25f, false);
            Box(house, "Mostrador", new Vector3(x1 - 0.35f, 0.45f, -278.6f), new Vector3(0.5f, 0.9f, 3.2f), "MaderaVieja", collider: false);

            // Its front on the square: the hall's sign over the blocked door and a small roof over it (2026-11-21: the stone
            // channel before it, read as a fountain, was removed)
            float front = z1;
            Box(house, "Kanban", new Vector3(dc, 3.25f, front + 0.06f), new Vector3(2.2f, 0.55f, 0.08f), "MaderaVieja", collider: false);
            for (int k = 0; k < 4; k++)
                Box(house, $"Kanban_Letra_{k}", new Vector3(dc - 0.75f + k * 0.5f, 3.25f, front + 0.105f), new Vector3(0.3f, 0.32f, 0.01f), "Tinta", collider: false);
            Box(house, "Hisashi", new Vector3(dc, 3.65f, front + 0.6f), new Vector3(dw + 2f, 0.12f, 1.4f), "Tejas", collider: false, rotation: Quaternion.Euler(22f, 0f, 0f));
            (Vector3 at, Vector3 flight)[] hallArrows =
            {
                (new Vector3(-12.5f, 1.6f, front), new Vector3(0.1f, -0.15f, -1f)), (new Vector3(-11.2f, 2.4f, front), new Vector3(-0.15f, -0.2f, -1f)),
                (new Vector3(-2.4f, 1.8f, front), new Vector3(0.05f, -0.1f, -1f)), (new Vector3(-1.9f, 2.9f, front), new Vector3(-0.1f, -0.25f, -1f)),
            };
            for (int k = 0; k < hallArrows.Length; k++) WarProps.Arrow(house, $"Flecha_Ayuntamiento_{k}", hallArrows[k].at, hallArrows[k].flight);
        }

        // ─── The square, its raiders ─────────────────────────────────────────────────

        private static void BuildSquare(Transform root)
        {
            var square = new GameObject(SquareName).transform;
            square.SetParent(root, false);
            float h = StreetWallHeight, sx = SquareHalf + WallThickness * 0.5f, rx = RoadHalf + WallThickness * 0.5f;
            Facade(square, "Muro_Oeste", -sx, SquareZ0, SquareZ1, h, 7);
            Facade(square, "Muro_Este", sx, SquareZ0, SquareZ1, h, 8);
            Wall(square, "Muro_Norte_Oeste", new Vector3(-sx, 0f, SquareZ1), new Vector3(-rx, 0f, SquareZ1), h, "Yeso");
            Wall(square, "Muro_Norte_Este", new Vector3(rx, 0f, SquareZ1), new Vector3(sx, 0f, SquareZ1), h, "Yeso");
            // P54: the burnt walls of the houses behind the square, from its corners to the bounds: north only by the road
            Wall(square, "Muro_Barrio_Oeste", new Vector3(-sx, 0f, SquareZ1), new Vector3(-HalfWidth, 0f, SquareZ1), h, "Carbon");
            Wall(square, "Muro_Barrio_Este", new Vector3(sx, 0f, SquareZ1), new Vector3(HalfWidth, 0f, SquareZ1), h, "Carbon");

            // The carts the raiders loot (solid: they fight around them)
            Vector3 c = PlazaCenter;
            Box(square, "Carro_A", c + new Vector3(-6.5f, 0.5f, -2f), new Vector3(1.4f, 1f, 2.6f), "MaderaVieja", 15f);
            Box(square, "Carro_A_Rueda", c + new Vector3(-7.3f, 0.45f, -2.4f), new Vector3(0.12f, 0.9f, 0.9f), "Vigas", 15f, false);
            Box(square, "Carro_B", c + new Vector3(7f, 0.35f, 3f), new Vector3(1.4f, 0.7f, 2.6f), "MaderaVieja", -70f, rotation: Quaternion.Euler(0f, -70f, 12f));
            Box(square, "Fardos", c + new Vector3(-1.6f, 0.25f, -1.8f), new Vector3(0.8f, 0.5f, 0.6f), "Escombros", 40f);
            Box(square, "Cofre_Abierto", c + new Vector3(1.4f, 0.3f, -1.2f), new Vector3(0.9f, 0.6f, 0.6f), "MaderaVieja", -25f);
            Box(square, "Pozo", c + new Vector3(0f, 0.45f, 9f), new Vector3(1.8f, 0.9f, 1.8f), "Piedra", 45f);

            var zoneGo = new GameObject("Zona_Plaza") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(square, false);
            zoneGo.transform.position = new Vector3(0f, 0f, (SquareZ0 + SquareZ1) * 0.5f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f * SquareHalf, 6f, SquareZ1 - SquareZ0);
            box.center = new Vector3(0f, 3f, 0f);
            var zone = zoneGo.AddComponent<EnemyZone>();
            // (around the west cart, a few steps from the window he comes in by)
            CamposLevelBuilder.PlaceEnemy(square, EnemySetup.RaiderPrefab, "Asaltante_A", c + new Vector3(-4.5f, 0f, -4.5f), zone, null);
            CamposLevelBuilder.PlaceEnemy(square, EnemySetup.RaiderPrefab, "Asaltante_B", c + new Vector3(-1f, 0f, -3.5f), zone, null);
            CamposLevelBuilder.PlaceEnemy(square, EnemySetup.RaiderPrefab, "Asaltante_C", c + new Vector3(-3f, 0f, -0.5f), zone, null);
            // (2026-11-20, Axel: that they look like they are robbing) the loot around them: the west cart loaded with crates and
            // sacks, crates broken open, sacks spilled, a chest emptied; each raider turned to what he loots
            Box(square, "Carro_A_Caja_1", c + new Vector3(-6.4f, 1.3f, -2.6f), new Vector3(0.6f, 0.6f, 0.6f), "MaderaVieja", 22f, false);
            Box(square, "Carro_A_Caja_2", c + new Vector3(-6.7f, 1.25f, -1.5f), new Vector3(0.7f, 0.5f, 0.5f), "MaderaVieja", 5f, false);
            Box(square, "Carro_A_Saco", c + new Vector3(-6.2f, 1.75f, -2.1f), new Vector3(0.6f, 0.35f, 0.4f), "Tela", 40f, false);
            (string name, Vector3 at, Vector3 size, string mat, float yaw)[] loot =
            {
                ("Caja_Abierta_A", new Vector3(-5.4f, 0.3f, -5.4f), new Vector3(0.7f, 0.6f, 0.6f), "MaderaVieja", 12f),
                ("Caja_Abierta_A_Tapa", new Vector3(-6.1f, 0.03f, -5.8f), new Vector3(0.7f, 0.05f, 0.6f), "MaderaVieja", 50f),
                ("Saco_A", new Vector3(-3.7f, 0.2f, -5.6f), new Vector3(0.55f, 0.4f, 0.4f), "Tela", -20f),
                ("Saco_A_Derramado", new Vector3(-3.2f, 0.02f, -6.1f), new Vector3(0.9f, 0.03f, 0.6f), "Yeso", 10f),
                ("Caja_B", new Vector3(-0.1f, 0.25f, -4.6f), new Vector3(0.6f, 0.5f, 0.5f), "MaderaVieja", -35f),
                ("Caja_B_Rota", new Vector3(0.6f, 0.1f, -3.6f), new Vector3(0.6f, 0.2f, 0.5f), "Carbon", 60f),
                ("Saco_C_1", new Vector3(-4.6f, 0.2f, 0.3f), new Vector3(0.55f, 0.4f, 0.4f), "Tela", 30f),
                ("Saco_C_2", new Vector3(-4.9f, 0.55f, 0.1f), new Vector3(0.5f, 0.35f, 0.4f), "TelaRoja", -15f),
                ("Cofre_Abierto_Tapa", new Vector3(1.4f, 0.75f, -0.85f), new Vector3(0.9f, 0.06f, 0.6f), "MaderaVieja", -25f),
            };
            foreach (var l in loot)
                Box(square, l.name, c + l.at, l.size, l.mat, collider: false,
                    rotation: Quaternion.Euler(l.name.EndsWith("Tapa") && l.at.y > 0.5f ? -70f : 0f, l.yaw, 0f));
            (string name, Vector3 target)[] looting =
            {
                ("Asaltante_A", c + new Vector3(-5.4f, 0f, -5.4f)), ("Asaltante_B", c + new Vector3(1.4f, 0f, -1.2f)), ("Asaltante_C", c + new Vector3(-6.5f, 0f, -2f)),
            };
            foreach (Enemy e in square.GetComponentsInChildren<Enemy>())
                foreach (var l in looting)
                    if (e.name == l.name)
                    {
                        Vector3 look = l.target - e.transform.position;
                        look.y = 0f;
                        e.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                    }

            // (2026-11-20, Axel: a monument for the open ground) the clan's memorial in the east half of the square: a stone
            // pagoda (sekito) on two steps, its top tier knocked down in the raid, a stone tablet before it, two lanterns
            var monument = new GameObject("Monumento").transform;
            monument.SetParent(square, false);
            Vector3 m = c + new Vector3(5.5f, 0f, -4f);
            Box(monument, "Grada_1", m + new Vector3(0f, 0.175f, 0f), new Vector3(4.8f, 0.35f, 4.8f), "Piedra");
            Box(monument, "Grada_2", m + new Vector3(0f, 0.5f, 0f), new Vector3(3.6f, 0.3f, 3.6f), "Piedra");
            Box(monument, "Cuerpo_1", m + new Vector3(0f, 1.35f, 0f), new Vector3(1.6f, 1.4f, 1.6f), "Piedra");
            Box(monument, "Kasa_1", m + new Vector3(0f, 2.2f, 0f), new Vector3(2.6f, 0.3f, 2.6f), "Piedra", collider: false);
            Box(monument, "Cuerpo_2", m + new Vector3(0f, 2.8f, 0f), new Vector3(1.1f, 0.9f, 1.1f), "Piedra", collider: false);
            Box(monument, "Kasa_2", m + new Vector3(0f, 3.39f, 0f), new Vector3(2.1f, 0.28f, 2.1f), "Piedra", collider: false);
            Box(monument, "Cuerpo_3", m + new Vector3(0.05f, 3.88f, 0f), new Vector3(0.8f, 0.7f, 0.8f), "Piedra", collider: false, rotation: Quaternion.Euler(0f, 4f, 3f));
            Box(monument, "Kasa_3_Caida", m + new Vector3(1.9f, 0.8f, 1.3f), new Vector3(1.7f, 0.26f, 1.7f), "Piedra", collider: false, rotation: Quaternion.Euler(18f, 25f, -12f));
            Box(monument, "Sorin_Caido", m + new Vector3(-1.4f, 0.75f, 1.5f), new Vector3(0.2f, 0.2f, 1.3f), "Piedra", collider: false, rotation: Quaternion.Euler(0f, 35f, 0f));
            Box(monument, "Lapida", m + new Vector3(0f, 0.95f, -2.1f), new Vector3(1.2f, 1.3f, 0.22f), "Piedra", collider: false);
            Box(monument, "Estandarte_Clan", m + new Vector3(0f, 1.3f, -0.82f), new Vector3(1.2f, 1.1f, 0.03f), "Tela", collider: false, rotation: Quaternion.Euler(0f, 0f, 4f));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Vector3 l = m + new Vector3(sd * 2.9f, 0f, -2.6f);
                Box(monument, $"Toro_{sd}_Base", l + new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.4f, 0.6f), "Piedra");
                Box(monument, $"Toro_{sd}_Poste", l + new Vector3(0f, 0.85f, 0f), new Vector3(0.28f, 0.9f, 0.28f), "Piedra", collider: false);
                Box(monument, $"Toro_{sd}_Luz", l + new Vector3(0f, 1.5f, 0f), new Vector3(0.5f, 0.4f, 0.5f), "Piedra", collider: false);
                Box(monument, $"Toro_{sd}_Tejadillo", l + new Vector3(0f, 1.8f, 0f), new Vector3(0.8f, 0.2f, 0.8f), "Piedra", collider: false);
            }

            // (2026-11-20, Axel's list) the raid's leavings over the square: the supply cart wrecked, barrels, rice bales burst, sake
            // jars, lanterns torn down, the wooden pack horse knocked over, torn clan banners and the raiders' own, a helmet, a war
            // hat and sandals dropped, the festival's masks trodden at the monument, a cut rope; arrows in the walls
            WarProps.CartWreck(square, "Carro_Suministros", c + new Vector3(9.5f, 0f, 6.5f), -110f);
            WarProps.RiceBale(square, "Tawara_Plaza_A", c + new Vector3(8.2f, 0f, 4.6f), 20f, true);
            WarProps.RiceBale(square, "Tawara_Plaza_B", c + new Vector3(10.8f, 0f, 4.2f), -40f, false);
            WarProps.Barrel(square, "Barril_Plaza_A", c + new Vector3(11.8f, 0f, 8.8f), 0f, false);
            WarProps.Barrel(square, "Barril_Plaza_B", c + new Vector3(10.6f, 0f, 9.6f), 60f, true);
            WarProps.SakeJar(square, "Kame_Plaza_A", c + new Vector3(-8.4f, 0f, 3.2f), 0f, false);
            WarProps.SakeJar(square, "Kame_Plaza_B", c + new Vector3(-9.2f, 0f, 2.3f), 0f, true);
            WarProps.WoodenHorse(square, "Caballo_Madera", c + new Vector3(-12f, 0f, -1f), 30f);
            WarProps.PaperLantern(square, "Chochin_Plaza_A", c + new Vector3(2.4f, 0f, 3.6f), 10f, true);
            WarProps.PaperLantern(square, "Chochin_Plaza_B", c + new Vector3(-2.5f, 0f, 6.8f), 75f, true);
            WarProps.Rope(square, "Cuerda_Plaza", c + new Vector3(-5.4f, 0f, 0.6f), 30f);
            WarProps.Helmet(square, "Kabuto_Plaza", c + new Vector3(4.2f, 0f, 1.2f), 120f, 35f);
            WarProps.Armor(square, "Yoroi_Plaza", c + new Vector3(6.2f, 0f, 9.8f), 25f);
            WarProps.Jingasa(square, "Jingasa_Plaza", c + new Vector3(-1.2f, 0f, 9.4f), 0f, 18f);
            WarProps.Waraji(square, "Waraji_Plaza", c + new Vector3(1.6f, 0f, 6.1f), 40f);
            WarProps.Mask(square, "Mascara_Oni", m + new Vector3(-1.8f, 0f, -3.2f), 30f, true, false);
            WarProps.Mask(square, "Mascara_Noh", m + new Vector3(1.4f, 0f, -3.4f), -50f, false, true);
            WarProps.Offerings(square, "Ofrendas_Monumento", m + new Vector3(0.9f, 0f, -2.8f), 10f);
            WarProps.Shards(square, "Tiestos_Plaza", c + new Vector3(-8.8f, 0f, 1.6f), 9f, 10);
            WarProps.Banner(square, "Nobori_Clan_A", new Vector3(-SquareHalf + 0.6f, 0f, -248.6f), 90f, "Tela", true);
            WarProps.Banner(square, "Nobori_Clan_B", new Vector3(SquareHalf - 0.6f, 0f, -238f), -90f, "Tela", true, 68f);
            WarProps.Banner(square, "Nobori_Asaltantes", c + new Vector3(-7.6f, 0f, -0.2f), 200f, "TelaRoja", false);
            (Vector3 at, Vector3 flight)[] squareArrows =
            {
                (new Vector3(-SquareHalf + 0.32f, 1.4f, -255f), new Vector3(-1f, -0.15f, 0.1f)), (new Vector3(-SquareHalf + 0.32f, 2.5f, -249f), new Vector3(-1f, -0.2f, -0.1f)),
                (new Vector3(-SquareHalf + 0.32f, 1.9f, -237f), new Vector3(-1f, -0.1f, 0.15f)), (new Vector3(SquareHalf - 0.32f, 1.6f, -252f), new Vector3(1f, -0.15f, 0.1f)),
                (new Vector3(SquareHalf - 0.32f, 2.3f, -244f), new Vector3(1f, -0.2f, -0.15f)), (new Vector3(SquareHalf - 0.32f, 1.2f, -233f), new Vector3(1f, -0.1f, 0f)),
            };
            for (int k = 0; k < squareArrows.Length; k++) WarProps.Arrow(square, $"Flecha_Plaza_{k}", squareArrows[k].at, squareArrows[k].flight);

            // The square's gate on the road north (2026-11-20, Axel: doors already open, that look like doors; it replaces the
            // raiders' barricade of P54): two posts, a tie beam and a small roof of tiles, its two plank leaves swung open
            // into the square against the wall
            var gate = new GameObject("Porton_Plaza").transform;
            gate.SetParent(square, false);
            float gh = StreetWallHeight + 0.4f;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(gate, $"Poste_{s}", new Vector3(s * (RoadHalf + 0.2f), gh * 0.5f, SquareZ1), new Vector3(0.4f, gh, 0.4f), "Vigas");
                Box(gate, $"Poste_{s}_Base", new Vector3(s * (RoadHalf + 0.2f), 0.15f, SquareZ1), new Vector3(0.6f, 0.3f, 0.6f), "Piedra", collider: false);
                // the leaf, hinged at its post, turned 90° into the square: a door of planks framed in beams
                Vector3 leaf = new Vector3(s * (RoadHalf - 0.1f), 1.75f, SquareZ1 - 0.3f - RoadHalf * 0.5f);
                Box(gate, $"Hoja_{s}", leaf, new Vector3(0.12f, 3.3f, RoadHalf - 0.1f), "Itado");
                foreach (float y in new[] { -1.4f, 0f, 1.4f })
                    Box(gate, $"Hoja_{s}_Travesano_{y:0}", leaf + new Vector3(-s * 0.08f, y, 0f), new Vector3(0.06f, 0.16f, RoadHalf - 0.2f), "Vigas", collider: false);
            }
            Box(gate, "Viga", new Vector3(0f, gh - 0.3f, SquareZ1), new Vector3(2f * RoadHalf + 1.2f, 0.35f, 0.4f), "Vigas", collider: false);
            TownDressing.GableRoof(_mats, gate, "Tejadillo", new Vector3(0f, gh + 0.1f, SquareZ1), 1.6f, 2f * RoadHalf + 1.4f, 90f, 30f, 0.4f);

            // N1_CP0, under the window he leaves the house by (before the fight)
            var cp = new GameObject(Checkpoint0Id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            cp.transform.SetParent(root, false);
            cp.transform.SetPositionAndRotation(new Vector3((WindowX0 + WindowX1) * 0.5f, 0f, Checkpoint0Z), Quaternion.identity);
            var trigger = cp.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.5f, 0f);
            trigger.size = new Vector3(6f, 3f, 1f);
            cp.AddComponent<Checkpoint>().Id = Checkpoint0Id;
        }

        // ─── The river and its fallen bridge ─────────────────────────────────────────

        /// <summary>
        /// The river across the whole width north of the square, 3 m under its banks, fenced on both banks. Its bridge fell:
        /// only its stone side stands from the south abutment to the north one, its top buried under the fallen roof. It is
        /// hung from (standard ledges, grabbed only) along its west face, over the water, to the north abutment, the only one
        /// that is climbed. Whoever lets go falls into the river, a KillZone: death at once.
        /// </summary>
        private static void BuildRiver(Transform root)
        {
            var river = new GameObject("Rio").transform;
            river.SetParent(root, false);
            // The channel: its stone banks, its bed and the water
            // (2026-11-20) along the whole town, as far as its forest floor reaches: the river is seen running out of sight
            Span(river, "Orilla_Sur", -RiverHalfLength, RiverHalfLength, RiverBed, 0f, RiverZ0 - 1f, RiverZ0, "Piedra");
            Span(river, "Orilla_Norte", -RiverHalfLength, RiverHalfLength, RiverBed, 0f, RiverZ1, RiverZ1 + 1f, "Piedra");
            Span(river, "Lecho", -RiverHalfLength, RiverHalfLength, RiverBed - 0.5f, RiverBed, RiverZ0, RiverZ1, "Escombros");
            // (2026-11-20) the river's own water, running east (WorldMaterials.Water)
            WorldMaterials.Water();
            var water = MetricBox.Create(river, "Agua", new Vector3(0f, RiverSurface, (RiverZ0 + RiverZ1) * 0.5f), new Vector3(2f * RiverHalfLength, 0.05f, RiverZ1 - RiverZ0),
                                         Quaternion.identity, AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials.RiverWater), "Default", false);
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var kill = new GameObject("Rio_Caida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            kill.transform.SetParent(river, false);
            kill.transform.position = new Vector3(0f, RiverSurface - 0.5f, (RiverZ0 + RiverZ1) * 0.5f);
            var killBox = kill.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(2f * RiverHalfLength, 1.6f, RiverZ1 - RiverZ0);
            kill.AddComponent<KillZone>();

            // The water flows east: foam drifting along it, and its roar
            var foamMat = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            ParticleSystem foam = Particles(river, "Espuma", new Vector3(-RiverHalfLength + 2f, RiverSurface + 0.05f, (RiverZ0 + RiverZ1) * 0.5f), foamMat, max: 560, rate: 26f, life: 20f,
                                            size: (0.25f, 0.6f), speed: (0f, 0f), color: new Color(0.75f, 0.82f, 0.85f, 0.35f), shapeRadius: 0f, sizeGrows: false);
            foam.transform.rotation = Quaternion.identity;
            var shape = foam.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1f, 0.05f, RiverZ1 - RiverZ0 - 1f);
            var vel = foam.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(6f, 8f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var force = foam.forceOverLifetime;
            force.enabled = false;
            Sound(river, "Corriente", new Vector3(BridgeX - 2f, -1f, (RiverZ0 + RiverZ1) * 0.5f), CampaignSetup.Clip("Lluvia"), 0.55f, 4f, 30f);

            // The fences along both banks, open only at the bridge (the river is not a way)
            float fz0 = RiverZ0 - 0.25f, fz1 = RiverZ1 + 0.25f, gap0 = BridgeX - 1f, gap1 = BridgeX + AbutmentDepth + 0.3f;
            foreach ((string name, float z) in new[] { ("Valla_Sur", fz0), ("Valla_Norte", fz1) })
            {
                Fence(river, name + "_Oeste", -HalfWidth, gap0, z);
                Fence(river, name + "_Este", gap1, HalfWidth, z);
            }

            // The burnt bridge: the south abutment and the side of its frame across the river (grabbed, never climbed: its deck
            // burns under the fallen roof), the north abutment (grabbed and climbed)
            var bridge = new GameObject("Puente_Caido").transform;
            bridge.SetParent(river, false);
            float sideBottom = 0.2f;
            GameObject south = Obstacle(bridge, ParkourObstacleType.Ledge, "Estribo_Sur", new Vector3(BridgeX, 0f, (SouthAbutmentZ0 + RiverZ0) * 0.5f),
                                        new Vector3(RiverZ0 - SouthAbutmentZ0, AbutmentHeight, AbutmentDepth), "Piedra", "Piedra", 90f);
            // (2026-11-21, Axel: "haz un punto roto que justifique el uso de la viga para cruzar, la valla no deja descender y
            // siempre caes en el agua") the bridge is reached by the stone stairs east of it, up onto the south abutment; its deck
            // ends broken over the water (a hidden solid on Default, out of the parkour checks, keeps him off the beam's top);
            // at the break he lowers himself (C) onto the beam's west face and goes along it hanging. From the bank, Space at the
            // abutment still grabs it
            SetActions(south, ParkourActions.LedgeGrab | ParkourActions.LedgeDrop);
            BridgeStairs(bridge);
            GameObject side = Obstacle(bridge, ParkourObstacleType.Ledge, "Costado", new Vector3(BridgeX, sideBottom, (RiverZ0 + RiverZ1) * 0.5f),
                                       new Vector3(RiverZ1 - RiverZ0, AbutmentHeight - sideBottom, AbutmentDepth), "Piedra", "Vigas", 90f);
            SetActions(side, ParkourActions.LedgeGrab);
            BridgeFrame(bridge, side, BridgeX, 1f, RiverZ0, RiverZ1, AbutmentHeight, sideBottom, AbutmentDepth, RiverZ0 + BridgeStanding, RiverZ1 - BridgeStanding);
            Obstacle(bridge, ParkourObstacleType.Ledge, "Estribo_Norte", new Vector3(BridgeX, 0f, (RiverZ1 + NorthAbutmentZ1) * 0.5f),
                     new Vector3(NorthAbutmentZ1 - RiverZ1, AbutmentHeight, AbutmentDepth), "Piedra", "MaderaVieja", 90f);
            // Its piers broken off over the water, and what fell from the break into the river (scenery): the deck, the east
            // truss, the roof's tiles and its posts
            for (int i = 1; i <= 2; i++)
                Box(bridge, $"Pilar_{i}", new Vector3(BridgeX + AbutmentDepth * 0.5f, (RiverBed + RiverSurface + 1.2f) * 0.5f, Mathf.Lerp(RiverZ0, RiverZ1, i / 3f)),
                    new Vector3(AbutmentDepth - 0.4f, RiverSurface + 1.2f - RiverBed, 1.2f), "Piedra", collider: false, rotation: Quaternion.Euler(i == 1 ? 4f : -3f, 0f, i == 1 ? -5f : 6f));
            float span = RiverZ1 - RiverZ0, wz = (RiverZ0 + RiverZ1) * 0.5f;
            Box(bridge, "Tablero_Caido_A", new Vector3(BridgeX + 1.8f, RiverSurface + 0.5f, wz - 2.6f), new Vector3(3f, 0.25f, 4.4f), "MaderaVieja", collider: false,
                rotation: Quaternion.Euler(-24f, 8f, 28f));
            Box(bridge, "Tablero_Caido_B", new Vector3(BridgeX + 2.4f, RiverSurface + 0.2f, wz + 2.4f), new Vector3(2.8f, 0.25f, 3.6f), "Carbon", collider: false,
                rotation: Quaternion.Euler(18f, -6f, -22f));
            Box(bridge, "Armazon_Caido", new Vector3(BridgeX + AbutmentDepth + 0.8f, RiverSurface + 0.3f, wz), new Vector3(0.32f, 1.9f, span - 2f * BridgeStanding - 0.6f), "Vigas", collider: false,
                rotation: Quaternion.Euler(4f, 7f, 62f));
            for (int i = 0; i < 3; i++)
                Box(bridge, $"Riostra_Caida_{i}", new Vector3(BridgeX + AbutmentDepth + 0.4f + i * 0.3f, RiverSurface + 0.4f, wz - 3f + i * 3f), new Vector3(0.14f, 0.16f, 2.6f), "Vigas", collider: false,
                    rotation: Quaternion.Euler(i % 2 == 0 ? 40f : -40f, 12f, 58f));
            Box(bridge, "Tejado_Rio_A", new Vector3(BridgeX + 3.6f, RiverSurface + 0.15f, wz - 1f), new Vector3(1.8f, 0.16f, 3.2f), "Tejas", collider: false,
                rotation: Quaternion.Euler(-8f, 20f, 14f));
            Box(bridge, "Tejado_Rio_B", new Vector3(BridgeX + 1.2f, RiverSurface + 0.05f, wz + 4.4f), new Vector3(1.6f, 0.16f, 2.4f), "Tejas", collider: false,
                rotation: Quaternion.Euler(10f, -30f, -9f));
            Box(bridge, "Postes_Rio", new Vector3(BridgeX + 4.6f, RiverSurface + 0.05f, wz + 1.5f), new Vector3(0.2f, 0.2f, 3.4f), "Carbon", collider: false,
                rotation: Quaternion.Euler(4f, 40f, 0f));
            Fire(bridge, "Fuego_Estribo", new Vector3(BridgeX + 2f, AbutmentHeight + 0.2f, RiverZ0 + 1.8f), new Vector3(1.2f, 0.4f, 1.2f));
            Fire(bridge, "Fuego_Norte", new Vector3(BridgeX + 2f, AbutmentHeight + 0.2f, RiverZ1 - 1.4f), new Vector3(1f, 0.4f, 1.2f));

            // (2026-11-20, Axel: "dibuja el puente roto") its two broken ends: the posts of its entrance, its railing snapped, the
            // planks of its deck splintered over the water (scenery, east of the side he hangs from)
            foreach ((string end, float z, float dir) in new[] { ("Sur", SouthAbutmentZ0, 1f), ("Norte", NorthAbutmentZ1, -1f) })
            {
                for (int sd = 0; sd <= 1; sd++)
                {
                    float px = sd == 0 ? BridgeX + 0.15f : BridgeX + AbutmentDepth - 0.15f;
                    Box(bridge, $"Entrada_{end}_Poste_{sd}", new Vector3(px, AbutmentHeight + 0.75f, z + dir * 0.2f), new Vector3(0.24f, 1.5f, 0.24f), "Vigas", collider: false);
                    Box(bridge, $"Entrada_{end}_Giboshi_{sd}", new Vector3(px, AbutmentHeight + 1.6f, z + dir * 0.2f), new Vector3(0.3f, 0.25f, 0.3f), "Carbon", collider: false);
                    Box(bridge, $"Entrada_{end}_Baranda_{sd}", new Vector3(px, AbutmentHeight + 0.55f, z + dir * 1.3f), new Vector3(0.08f, 0.08f, 2.2f), "Vigas", collider: false,
                        rotation: Quaternion.Euler(dir * 14f, sd == 0 ? -6f : 6f, 0f));
                }
                float edge = end == "Sur" ? RiverZ0 : RiverZ1;
                for (int k = 0; k < 5; k++)
                {
                    float length = 0.8f + (k * 7 % 5) * 0.35f;
                    Box(bridge, $"Tablero_Roto_{end}_{k}", new Vector3(BridgeX + 1.3f + k * 0.34f, AbutmentHeight - 0.05f, edge + dir * length * 0.5f), new Vector3(0.3f, 0.07f, length),
                        k % 2 == 0 ? "MaderaVieja" : "Carbon", collider: false, rotation: Quaternion.Euler(dir * (10f + k * 5f), 0f, 0f));
                }
            }

            // (2026-11-20, Axel: a water mechanism by the beam, that justifies it) a water wheel downstream of the bridge, hung
            // from its side by two beams, turning with the current, and the flume that takes its water to the south bank
            float wheelR = 2.4f, wheelZ = Mathf.Lerp(RiverZ0, RiverZ1, 1f / 3f), wheelX = BridgeX + AbutmentDepth + wheelR + 0.6f, wheelY = RiverSurface + wheelR - 0.6f;
            var mill = new GameObject("Rueda_Hidraulica").transform;
            mill.SetParent(river, false);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Box(mill, $"Viga_Soporte_{sd}", new Vector3((BridgeX + AbutmentDepth + wheelX) * 0.5f, wheelY, wheelZ + sd * 0.7f), new Vector3(wheelX - BridgeX - AbutmentDepth + 0.3f, 0.3f, 0.3f), "Vigas", collider: false);
                Box(mill, $"Pilote_{sd}", new Vector3(wheelX, (RiverBed + wheelY) * 0.5f, wheelZ + sd * 0.7f), new Vector3(0.3f, wheelY - RiverBed, 0.3f), "Vigas", collider: false);
            }
            Box(mill, "Eje", new Vector3(wheelX, wheelY, wheelZ), new Vector3(0.24f, 0.24f, 1.7f), "Carbon", collider: false);
            var wheel = new GameObject("Rueda").transform;
            wheel.SetParent(mill, false);
            wheel.position = new Vector3(wheelX, wheelY, wheelZ);
            wheel.gameObject.AddComponent<WaterWheel>();
            const int rim = 16;
            for (int k = 0; k < rim; k++)
            {
                float a = k * 360f / rim, rad = a * Mathf.Deg2Rad;
                Vector3 dirOut = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                MovingBox(wheel, $"Aro_{k}", wheel.position + dirOut * wheelR, new Vector3(0.2f, 2f * Mathf.PI * wheelR / rim + 0.05f, 0.7f), "MaderaVieja", Quaternion.Euler(0f, 0f, a));
                MovingBox(wheel, $"Pala_{k}", wheel.position + dirOut * (wheelR + 0.25f), new Vector3(0.5f, 0.08f, 0.8f), "Vigas", Quaternion.Euler(0f, 0f, a));
                if (k % 2 == 0)
                    MovingBox(wheel, $"Radio_{k}", wheel.position + dirOut * (wheelR * 0.5f), new Vector3(wheelR, 0.14f, 0.14f), "Vigas", Quaternion.Euler(0f, 0f, a));
            }
            // its flume, on trestles, from over the wheel to a tub on the south bank
            float flumeY = wheelY + wheelR + 0.5f, fz0b = RiverZ0 - 1.6f, fz1b = wheelZ - 0.4f, flumeLength = fz1b - fz0b, fzc = (fz0b + fz1b) * 0.5f;
            Box(mill, "Canal_Fondo", new Vector3(wheelX - 0.5f, flumeY, fzc), new Vector3(0.5f, 0.06f, flumeLength), "MaderaVieja", collider: false);
            for (int sd = -1; sd <= 1; sd += 2)
                Box(mill, $"Canal_Lado_{sd}", new Vector3(wheelX - 0.5f + sd * 0.25f, flumeY + 0.14f, fzc), new Vector3(0.06f, 0.3f, flumeLength), "MaderaVieja", collider: false);
            var flumeWater = MetricBox.Create(mill, "Canal_Agua", new Vector3(wheelX - 0.5f, flumeY + 0.12f, fzc), new Vector3(0.4f, 0.02f, flumeLength), Quaternion.identity,
                                              AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials.RiverWater), "Default", false);
            flumeWater.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int k = 0; k < 3; k++)
            {
                float lz = Mathf.Lerp(fz0b + 0.5f, fz1b - 0.5f, k / 2f), legBottom = lz < RiverZ0 ? 0f : RiverBed;
                Box(mill, $"Caballete_{k}", new Vector3(wheelX - 0.5f, (legBottom + flumeY) * 0.5f, lz), new Vector3(0.16f, flumeY - legBottom, 0.16f), "Vigas", collider: false);
            }
            Box(mill, "Tina", new Vector3(wheelX - 0.5f, 0.45f, fz0b - 0.5f), new Vector3(1.4f, 0.9f, 1.4f), "MaderaVieja");
            var tubWater = MetricBox.Create(mill, "Tina_Agua", new Vector3(wheelX - 0.5f, 0.86f, fz0b - 0.5f), new Vector3(1.2f, 0.02f, 1.2f), Quaternion.identity,
                                            AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials.RiverWater), "Default", false);
            tubWater.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // (2026-11-20, Axel: rubble beside the river that does not let him pass) the banks closed west and east of the bridge by
            // heaps of rubble, a cart on its side and fallen beams, on both sides of the river (a hidden solid keeps each a wall)
            (string name, float x, float z0, float z1)[] heaps =
            {
                ("Sur_Oeste", -9f, SquareZ1 + 0.3f, RiverZ0 - 0.1f), ("Sur_Este", 18f, SquareZ1 + 0.3f, RiverZ0 - 0.1f),
                ("Norte_Oeste", -9f, RiverZ1 + 0.1f, NorthZ + 0.5f), ("Norte_Este", 18f, RiverZ1 + 0.1f, NorthZ + 0.5f),
            };
            foreach (var hp in heaps)
            {
                var heap = new GameObject("Barricada_" + hp.name).transform;
                heap.SetParent(river, false);
                GameObject solid = Span(heap, "Solido", hp.x - 1.2f, hp.x + 1.2f, 0f, 2.8f, hp.z0, hp.z1, "Escombros");
                solid.GetComponent<MeshRenderer>().enabled = false;
                float hz = (hp.z0 + hp.z1) * 0.5f, len = hp.z1 - hp.z0;
                Box(heap, "Monton", new Vector3(hp.x, 0.6f, hz), new Vector3(2.6f, 1.4f, len), "Escombros", collider: false, rotation: Quaternion.Euler(0f, 0f, 6f));
                Box(heap, "Carreta", new Vector3(hp.x - 0.2f, 1.6f, hz - len * 0.2f), new Vector3(0.14f, 1.2f, 2.2f), "MaderaVieja", collider: false, rotation: Quaternion.Euler(12f, 0f, 10f));
                for (int k = 0; k < 4; k++)
                    Box(heap, $"Viga_{k}", new Vector3(hp.x + (k - 1.5f) * 0.4f, 1.5f + (k % 2) * 0.5f, hz), new Vector3(0.26f, 0.26f, len + 0.6f), "Carbon", collider: false,
                        rotation: Quaternion.Euler(k % 2 == 0 ? 14f : -10f, (k - 1.5f) * 9f, (k - 1.5f) * 12f));
                Box(heap, "Cajas", new Vector3(hp.x + 0.6f, 1.6f, hz + len * 0.25f), new Vector3(0.7f, 0.6f, 0.7f), "MaderaVieja", collider: false, rotation: Quaternion.Euler(0f, 30f, 8f));
                Box(heap, "Tejas", new Vector3(hp.x - 0.4f, 2.2f, hz + 0.3f), new Vector3(1.8f, 0.14f, 1.4f), "Tejas", collider: false, rotation: Quaternion.Euler(-20f, 15f, 25f));
            }
        }

        /// <summary>
        /// The stone stairs up to the river bridge (2026-11-21): from the bank east of the south abutment up to its top, a hidden
        /// ramp under eight steps, a parapet on the river side (the fence is lower than the stairs); on the abutment's top, at
        /// the deck's broken end, the hidden solid that keeps him off the beam and the jagged planks and railing of the break.
        /// </summary>
        private static void BridgeStairs(Transform bridge)
        {
            var stairs = new GameObject("Escalinata").transform;
            stairs.SetParent(bridge, false);
            float x0 = BridgeX + AbutmentDepth, x1 = x0 + StairsRun, z0 = SouthAbutmentZ0 + 0.1f, z1 = RiverZ0 - 0.6f, zc = (z0 + z1) * 0.5f, w = z1 - z0;
            float angle = Mathf.Atan2(AbutmentHeight, StairsRun) * Mathf.Rad2Deg, length = Mathf.Sqrt(StairsRun * StairsRun + AbutmentHeight * AbutmentHeight);
            Quaternion slope = Quaternion.Euler(0f, 0f, -angle);
            Vector3 normal = slope * Vector3.up;
            GameObject ramp = Box(stairs, "Rampa", new Vector3((x0 + x1) * 0.5f, AbutmentHeight * 0.5f, zc) - normal * 0.15f, new Vector3(length, 0.3f, w), "Piedra", rotation: slope);
            ramp.GetComponent<MeshRenderer>().enabled = false;
            const int steps = 8;
            float run = StairsRun / steps, rise = AbutmentHeight / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = AbutmentHeight - i * rise;
                Box(stairs, $"Peldano_{i}", new Vector3(x0 + (i + 0.5f) * run, top * 0.5f, zc), new Vector3(run + 0.02f, top, w), i % 3 == 1 ? "Escombros" : "Piedra", collider: false);
            }
            // the parapet on the river side (a hidden solid as high as a man over the stairs)
            GameObject guard = Span(stairs, "Pretil_Solido", x0, x1, 0f, AbutmentHeight + 1.2f, z1, z1 + 0.25f, "Piedra");
            guard.GetComponent<MeshRenderer>().enabled = false;
            Box(stairs, "Pretil", new Vector3((x0 + x1) * 0.5f, AbutmentHeight * 0.5f + 0.35f, z1 + 0.12f), new Vector3(length, 0.7f, 0.25f), "Piedra", collider: false, rotation: slope);
            Box(stairs, "Pretil_Base", new Vector3((x0 + x1) * 0.5f, AbutmentHeight * 0.25f, z1 + 0.12f), new Vector3(StairsRun, AbutmentHeight * 0.5f, 0.25f), "Piedra", collider: false);
            // the deck's broken end over the river: the planks snapped, the railing hanging, a hidden solid over the beam's top
            var stop = new GameObject("Corte_Tablero") { layer = LayerMask.NameToLayer("Default") };
            stop.transform.SetParent(stairs, false);
            stop.transform.position = new Vector3(BridgeX + 0.15f + (AbutmentDepth - 0.15f) * 0.5f, AbutmentHeight + 1.4f, (RiverZ0 + RiverZ1) * 0.5f);
            stop.AddComponent<BoxCollider>().size = new Vector3(AbutmentDepth - 0.15f, 2.8f, RiverZ1 - RiverZ0);
            for (int k = 0; k < 6; k++)
            {
                float l = 0.5f + (k * 5 % 4) * 0.25f;
                Box(stairs, $"Borde_Roto_{k}", new Vector3(BridgeX + 0.3f + k * 0.48f, AbutmentHeight + 0.04f, RiverZ0 - 0.3f + l * 0.5f), new Vector3(0.42f, 0.08f, l), k % 2 == 0 ? "MaderaVieja" : "Carbon",
                    collider: false, rotation: Quaternion.Euler(8f + k * 6f, (k % 3 - 1) * 7f, 0f));
            }
            Box(stairs, "Baranda_Colgando", new Vector3(BridgeX + AbutmentDepth - 0.1f, AbutmentHeight - 0.3f, RiverZ0 + 0.6f), new Vector3(0.08f, 0.08f, 1.8f), "Vigas", collider: false,
                rotation: Quaternion.Euler(-48f, 0f, 0f));
        }

        /// <summary>
        /// A bridge's frame (2026-11-20, Axel: "desarrolla un camino bajo para poder colgarse"): the side's solid box stays (its
        /// colliders and its actions) under the look of a timber bridge seen from the water: plank sheathing set back, the top
        /// and bottom chords, posts and cross braces on its faces, the deck's edge on top and the crossbeams under it. The hung
        /// face is at <paramref name="face"/>, the bridge running <paramref name="depth"/> from it toward <paramref name="dir"/> (±x);
        /// the river's (+x) and, since 2026-11-21, the town hall's (−x).
        /// </summary>
        private static void BridgeFrame(Transform bridge, GameObject side, float face, float dir, float z0, float z1, float top, float bottom, float depth,
                                        float gap0 = 0f, float gap1 = 0f)
        {
            foreach (MeshRenderer r in side.GetComponentsInChildren<MeshRenderer>())
                if (r.name.EndsWith("_Aspecto") || r.name.EndsWith("_Cubierta")) r.enabled = false;
            var frame = new GameObject("Armazon").transform;
            frame.SetParent(bridge, false);
            bool broken = gap1 > gap0;
            // the stretches still standing: all of it, or (2026-11-21, Axel: the bridge must look broken) one at each bank
            var stretches = broken ? new[] { (z0, gap0), (gap1, z1) } : new[] { (z0, z1) };
            float height = top - bottom, mid = (top + bottom) * 0.5f;
            foreach ((string name, float at, float inward) in new[] { (dir > 0f ? "Oeste" : "Este", 0f, dir), (dir > 0f ? "Este" : "Oeste", depth, -dir) })
            {
                float fx = face + dir * at + inward * 0.12f, f = face + dir * at + inward * 0.04f;
                bool hung = at == 0f;
                int part = 0;
                foreach ((float a0, float a1) in stretches)
                {
                    string n = broken ? $"{name}_{part++}" : name;
                    float length = a1 - a0, zc = (a0 + a1) * 0.5f;
                    Box(frame, $"Forro_{n}", new Vector3(fx, mid, zc), new Vector3(0.1f, height - 0.2f, length), "MaderaVieja", collider: false);
                    if (!(broken && hung))
                        Box(frame, $"Cordon_Alto_{n}", new Vector3(f + inward * 0.12f, top - 0.18f, zc), new Vector3(0.32f, 0.36f, length + 0.4f), "Vigas", collider: false);
                    Box(frame, $"Cordon_Bajo_{n}", new Vector3(f + inward * 0.12f, bottom + 0.15f, zc), new Vector3(0.32f, 0.3f, length + 0.4f), "Vigas", collider: false);
                    int bays = Mathf.Max(broken ? 1 : 2, Mathf.RoundToInt(length / 2f));
                    float bay = length / bays;
                    for (int i = 0; i <= bays; i++)
                        Box(frame, $"Montante_{n}_{i}", new Vector3(f + inward * 0.1f, mid, a0 + i * bay), new Vector3(0.2f, height - 0.5f, 0.22f), "Vigas", collider: false);
                    float diag = Mathf.Atan2(height - 0.5f, bay) * Mathf.Rad2Deg, brace = Mathf.Sqrt(bay * bay + (height - 0.5f) * (height - 0.5f));
                    for (int i = 0; i < bays; i++)
                        Box(frame, $"Riostra_{n}_{i}", new Vector3(f + inward * 0.1f, mid, a0 + (i + 0.5f) * bay), new Vector3(0.14f, 0.16f, brace - 0.2f), "Vigas", collider: false,
                            rotation: Quaternion.Euler(i % 2 == 0 ? -diag : diag, 0f, 0f));
                }
            }
            // the deck's edge, charred, and the crossbeams under it, their ends out of the frame
            float cx = face + dir * depth * 0.5f;
            int deck = 0;
            foreach ((float a0, float a1) in stretches)
            {
                Box(frame, $"Tablero_Borde_{deck++}", new Vector3(cx, top + 0.06f, (a0 + a1) * 0.5f), new Vector3(depth + 0.1f, 0.12f, a1 - a0 + 0.2f), "Carbon", collider: false);
                int beams = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / 2f));
                for (int i = 0; i <= beams; i++)
                    Box(frame, $"Travesano_{deck}_{i}", new Vector3(cx, bottom - 0.12f, a0 + i * (a1 - a0) / beams), new Vector3(depth + 0.6f, 0.24f, 0.26f), "Vigas", collider: false);
            }
            if (!broken) return;
            // What held: the hung face's top beam, whole across the break (a big squared timber, the one he goes along), with the
            // stumps of its posts still pegged to it and swinging; the break's jagged ends on both stretches
            float hf = face + dir * 0.45f;
            Box(frame, "Viga", new Vector3(hf, top - 0.25f, (z0 + z1) * 0.5f), new Vector3(0.9f, 0.5f, z1 - z0 + 0.4f), "Vigas", collider: false);
            float gl = gap1 - gap0;
            for (int i = 0; i < 4; i++)
            {
                float z = gap0 + gl * (0.15f + i * 0.24f), l = 0.7f + (i * 7 % 5) * 0.18f;
                Box(frame, $"Montante_Colgando_{i}", new Vector3(face + dir * 0.25f, top - 0.5f - l * 0.5f, z), new Vector3(0.2f, l, 0.22f), "Carbon", collider: false,
                    rotation: Quaternion.Euler(i % 2 == 0 ? 9f : -12f, 0f, dir * (6f + i * 3f)));
            }
            foreach ((float z, float s) in new[] { (gap0, 1f), (gap1, -1f) })
                for (int k = 0; k < 5; k++)
                {
                    float l = 0.4f + (k * 3 % 4) * 0.22f;
                    Box(frame, $"Astilla_{(s > 0 ? "Sur" : "Norte")}_{k}", new Vector3(face + dir * (0.5f + k * 0.55f), top - 0.05f - (k % 2) * 0.4f, z + s * l * 0.4f),
                        new Vector3(0.36f, 0.1f, l), k % 2 == 0 ? "MaderaVieja" : "Carbon", collider: false, rotation: Quaternion.Euler(s * (14f + k * 9f), (k % 3 - 1) * 10f, 0f));
                }
        }

        // ─── The blocks of houses that close every way but the route ────────────────

        /// <summary>
        /// Solid blocks of houses (7.5 m: out of any reach from the roofs) between the route's places: each a collider on Ground
        /// and, over it, traditional houses (scenery) side by side.
        /// </summary>
        private static void BuildBlocks(Transform root)
        {
            var blocks = new GameObject("Manzanas").transform;
            blocks.SetParent(root, false);
            (string name, float x0, float x1, float z0, float z1)[] list =
            {
                ("Norte_Casa", HomeX0, HomeX1, HomeZ1, -300f),
                ("Norte_Patio", HomeX1, RoofX0, YardZ1, -300f),
                ("Sur_Tejado_C", HomeX0, RoofX0, -300f, RoofCZ0),
                ("Oeste_Casa", HomeX0, HouseX0 - 0.3f, RoofCZ0, SquareZ0),
                ("Este_Casa", RoofCX1, HalfWidth, RoofBZ1, SquareZ0),
                ("Oeste_Plaza", -HalfWidth, -SquareHalf - 0.6f, SquareZ0, SquareZ1),
                ("Este_Plaza", SquareHalf + 0.6f, HalfWidth, SquareZ0, SquareZ1),
            };
            var rng = new System.Random(318);
            float R() => (float)rng.NextDouble();
            float Q(float v) => Mathf.Round(v * 2f) * 0.5f;
            foreach (var b in list)
            {
                // (2026-11-20, Axel) the houses around the roofs burn: their roofs are no way
                bool nearRoofs = b.name == "Norte_Patio" || b.name == "Sur_Tejado_C" || b.name == "Este_Casa" || b.name == "Oeste_Casa" || b.name == "Norte_Casa";
                var go = new GameObject("Manzana_" + b.name) { layer = LayerMask.NameToLayer("Ground") };
                go.transform.SetParent(blocks, false);
                go.transform.position = new Vector3((b.x0 + b.x1) * 0.5f, BlockHeight * 0.5f, (b.z0 + b.z1) * 0.5f);
                go.AddComponent<BoxCollider>().size = new Vector3(b.x1 - b.x0, BlockHeight, b.z1 - b.z0);
                // Houses along its longer side, two rows when it is deep
                bool alongX = b.x1 - b.x0 >= b.z1 - b.z0;
                float length = alongX ? b.x1 - b.x0 : b.z1 - b.z0, across = alongX ? b.z1 - b.z0 : b.x1 - b.x0;
                int rows = across > 14f ? 2 : 1;
                for (int r = 0; r < rows; r++)
                {
                    float a0 = r * across / rows, a1 = (r + 1) * across / rows;
                    float s = 0f;
                    int i = 0;
                    while (s < length - 0.5f)
                    {
                        float w = Mathf.Min(length - s, Q(5.5f + R() * 3f));
                        if (length - (s + w) < 3f) w = length - s;
                        float height = Q(BlockHeight - 0.5f + R() * 1.5f);
                        bool burnt = R() < (nearRoofs ? 0.6f : 0.35f);
                        Vector3 foot = alongX ? new Vector3(b.x0 + s + w * 0.5f, 0f, b.z0 + (a0 + a1) * 0.5f) : new Vector3(b.x0 + (a0 + a1) * 0.5f, 0f, b.z0 + s + w * 0.5f);
                        float hw = alongX ? w : a1 - a0, hd = alongX ? a1 - a0 : w;
                        House(go.transform, $"Casa_{r}_{i}", foot, hw - 0.1f, hd - 0.1f, height, burnt ? "Carbon" : (R() < 0.4f ? "MaderaVieja" : "Yeso"), burnt, true, R() < 0.5f, wrecked: true);
                        if (nearRoofs && R() < 0.55f)
                            Fire(go.transform, $"Fuego_Casa_{r}_{i}", foot + new Vector3(0f, burnt ? 1.1f : height + 0.4f, 0f), new Vector3((hw - 0.1f) * 0.5f, 1.2f, (hd - 0.1f) * 0.5f));
                        s += w;
                        i++;
                    }
                }
            }
        }

        // ─── The routes the test walks ───────────────────────────────────────────────

        /// <summary>Each point (feet) with the action of the stretch that starts at it (the test reads it from its name).</summary>
        public static readonly (Vector3 point, string action)[] RoutePoints =
        {
            (new Vector3(-17.5f, HomeFloor, BreachZ), "Slide"),   // under the lintel and down the stairs into the yard
            (new Vector3(0.5f, 0f, BreachZ), "Calle"),
            (new Vector3(CratesX, 0f, YardZ1 - CrateDepth - 3.5f), "Mantle"),
            (new Vector3(CratesX, ClimbBase, YardZ1 - 0.6f), "Escalada"),
            (new Vector3(CratesX, RoofTop, -307f), "Salto"),
            (new Vector3(CratesX, RoofTop, -298f), "Slide"),
            (new Vector3(CratesX, RoofTop, -291f), "Calle"),
            (new Vector3(-6f, RoofTop, -291f), "Bajada"),
            (new Vector3(-6f, 0f, -279f), "VaultMedio"),   // (2026-11-21) over the fallen pillar, west
            (new Vector3((HouseX0 + Room1OpeningX1) * 0.5f, 0f, -279f), "VaultMedio"),
            (new Vector3((HouseX0 + Room1OpeningX1) * 0.5f, 0f, -274.8f), "VaultMedio"),
            (new Vector3((Room2OpeningX0 + HouseX1) * 0.5f, 0f, -274.8f), "VaultMedio"),
            (new Vector3((HallLaneX0 + HouseX1) * 0.5f, 0f, -268.6f), "VaultMedio"),
            (new Vector3((WindowX0 + WindowX1) * 0.5f, 0f, -261.6f), "VaultMedio"),
            (new Vector3((WindowX0 + WindowX1) * 0.5f, 0f, -258f), "Fin"),
        };

        /// <summary>From the square's barricade to the Campos, over the river hanging from the fallen bridge.</summary>
        public static readonly (Vector3 point, string action)[] RiverPoints =
        {
            (new Vector3(0f, 0f, SquareZ1 + 1.5f), "Calle"),
            (new Vector3(BridgeX + AbutmentDepth + StairsRun - 0.6f, 0f, SouthAbutmentZ0 + 1.2f), "Calle"),
            (new Vector3(BridgeX + 0.8f, AbutmentHeight, RiverZ0 - 0.6f), "Puente"),
            (new Vector3(BridgeX + 1.2f, AbutmentHeight, (RiverZ1 + NorthAbutmentZ1) * 0.5f), "Bajada"),
            (new Vector3(BridgeX + 1.2f, 0f, NorthAbutmentZ1 + 1.5f), "Calle"),
            (new Vector3(0f, 0f, NorthZ - 1f), "Calle"),
            (new Vector3(0f, 0f, NorthZ + 6f), "Fin"),
        };

        private static void BuildRoutes(Transform root)
        {
            foreach ((string name, (Vector3 point, string action)[] points) in new[] { (RouteName, RoutePoints), (RiverRouteName, RiverPoints) })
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
        }

        // ─── What to do, and what happened here ──────────────────────────────────────

        /// <summary>Past the hole in the wall: the landing and the stairs' first steps (declared before TutorialZones, which reads it).</summary>
        public static readonly (string name, Vector3 min, Vector3 max) StandUpZone =
            ("Aviso_Levantarse", new Vector3(HomeX1 + 0.3f, 0f, BreachZ - BreachHalf), new Vector3(HomeX1 + 4.5f, HomeFloor + 2.5f, BreachZ + BreachHalf));

        /// <summary>The prompts that teach each obstacle, with the real keys: one TutorialZone before each, ended past it.</summary>
        public static readonly (string name, Vector3 min, Vector3 max, string text, string hanging)[] TutorialZones =
        {
            // (2026-11-23, Axel: clear, short prompts that match the controls, nothing redundant) one action per prompt, Spanish
            // labels; the town hall's vaults are taught once (running into a vault obstacle crosses it by itself)
            ("Aviso_Brecha", new Vector3(-18f, HomeFloor, BreachZ - 2.5f), new Vector3(HomeX1 - HomeWall, HomeFloor + 2.5f, BreachZ + 2.5f),
             "[AGACHARSE] Pulsa C y sal agachado por el hueco del muro", null),
            (StandUpZone.name, StandUpZone.min, StandUpZone.max, "[LEVANTARSE] Pulsa C para ponerte de pie", null),
            ("Aviso_Cajas", new Vector3(CratesX - 3f, 0f, YardZ1 - CrateDepth - 4f), new Vector3(CratesX + 3f, 3f, YardZ1 - CrateDepth),
             "[SUBIR] Pulsa ESPACIO frente a las cajas", null),
            ("Aviso_Muro", new Vector3(CratesX - CrateWidth * 0.5f, ClimbBase - 0.2f, YardZ1 - CrateDepth), new Vector3(CratesX + CrateWidth * 0.5f, RoofTop - 0.3f, YardZ1),
             "[ESCALAR] Pulsa ESPACIO contra el muro y otra vez arriba para subir", null),
            ("Aviso_Salto", new Vector3(RoofX0, RoofTop - 0.3f, YardZ1 + 0.5f), new Vector3(RoofX1, RoofTop + 3f, RoofAZ1 + 0.5f),
             "[SALTO] Corre con SHIFT y pulsa ESPACIO en el borde del tejado", null),
            ("Aviso_Viga", new Vector3(RoofX0, RoofTop - 0.3f, RoofBZ0), new Vector3(RoofX1, RoofTop + 3f, BeamZ + 1.2f),
             "[DESLIZARSE] Corre y pulsa C para pasar bajo el tronco en llamas", null),
            ("Aviso_Tejado_Unido", new Vector3(RoofX0, RoofTop - 0.3f, BeamZ + 1.5f), new Vector3(RoofX1, RoofTop + 3f, RoofBZ1),
             "[TEJADOS] Sigue por los tejados hasta la ventana de la casa grande", null),
            ("Aviso_Callejon", new Vector3(RoofX0, AlleyRubble - 0.2f, RoofAZ1), new Vector3(RoofX1, RoofTop - 0.3f, RoofBZ0),
             "[CORNISA] Pulsa ESPACIO junto al tejado para agarrarte", "[CORNISA] ESPACIO para subir"),
            ("Aviso_Casa", new Vector3(HouseX0, 0f, HouseZ0), new Vector3(HouseX1, 3f, Room2Z1 - 0.3f),
             "[OBSTÁCULOS] Corre hacia lo que cayó: lo saltas solo", null),
            ("Aviso_Combate", new Vector3(HouseX0, 0f, SquareZ0 + 0.3f), new Vector3(0f, 3f, SquareZ0 + 6f),
             "[COMBATE] Clic izquierdo: golpe. Clic derecho: patada. Los dos: guardia. Q: esquivar", null),
            ("Aviso_Ventana", new Vector3(HouseX0, 0f, Room2Z1 + 0.3f), new Vector3(HouseX1, 3f, SquareZ0 - 0.4f),
             "[OBSTÁCULOS] Sal por la ventana del fondo", null),
            ("Aviso_Puente", new Vector3(BridgeX - 6f, 0f, SquareZ1 + 0.5f), new Vector3(BridgeX + StairsRun + AbutmentDepth, AbutmentHeight + 3f, RiverZ0 - 0.3f),
             "[CORNISA] Sube al puente roto y, en su borde oeste, pulsa C para colgarte de la viga",
             "[CORNISA] A/D para avanzar colgado. Si te sueltas, caes al río"),
        };

        private static void BuildTutorial(Transform root)
        {
            var tutorial = new GameObject("Avisos").transform;
            tutorial.SetParent(root, false);
            foreach (var z in TutorialZones)
            {
                var go = new GameObject(z.name) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                go.transform.SetParent(tutorial, false);
                go.transform.position = (z.min + z.max) * 0.5f;
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = z.max - z.min;
                var zone = go.AddComponent<TutorialZone>();
                zone.Text = z.text;
                zone.HangingText = z.hanging ?? string.Empty;
                // (2026-11-28, Axel: "una vez pasemos el hueco di que presione C para que se levante de nuevo") out of the
                // hole, on the landing and the stairs, the way to stand up, while he is still crouched
                if (z.name == StandUpZone.name) zone.OnlyCrouched = true;
            }
        }

        /// <summary>
        /// The street's light (2026-11-16): an EnvironmentZone with Asentamiento_Calle over the roofs and through the blocked
        /// house; the burning house, the yard, the square and the river keep the level's light.
        /// </summary>
        private static void BuildStreetLight(Transform root)
        {
            (EnvironmentState street, _) = CampaignSetup.BuildZoneStates();
            var go = new GameObject(StreetZoneName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(root, false);
            Vector3 min = new Vector3(HouseX0, -1f, YardZ1), max = new Vector3(RoofX1, 12f, SquareZ0);
            go.transform.position = (min + max) * 0.5f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = max - min;
            go.AddComponent<EnvironmentZone>().State = street;
        }

        private static void BuildStory(Transform root)
        {
            var story = new GameObject("Narrativa").transform;
            story.SetParent(root, false);

            // Abandoned weapons: models only (no pickup), lying on the ground
            void Weapon(string prefab, string name, Vector3 at, Vector3 euler)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
                if (asset == null) { Debug.LogWarning($"{Tag} Falta {prefab}"); return; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, story);
                go.name = name;
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(euler));
                foreach (Collider col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            }
            Weapon(CharacterModelSetup.TantoPrefab, "Tanto_Patio", new Vector3(8f, 0.03f, -327f), new Vector3(0f, 30f, 90f));
            Weapon(CharacterModelSetup.KatanaPrefab, "Katana_Plaza", PlazaCenter + new Vector3(9f, 0.03f, -6f), new Vector3(0f, 120f, 90f));
            Weapon(CharacterModelSetup.TantoPrefab, "Tanto_Plaza", PlazaCenter + new Vector3(-9.5f, 0.03f, 8f), new Vector3(0f, 40f, 90f));

            // Fallen stone lanterns (toro): base, post and the hood, scattered
            void Lantern(string name, Vector3 at, float yaw)
            {
                Box(story, name + "_Base", at + new Vector3(0f, 0.15f, 0f), new Vector3(0.7f, 0.3f, 0.7f), "Piedra", yaw);
                Box(story, name + "_Poste", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.9f, 0.18f, 0f), new Vector3(1.2f, 0.32f, 0.32f), "Piedra", yaw, false);
                Box(story, name + "_Tejadillo", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(1.8f, 0.2f, 0.4f), new Vector3(0.8f, 0.25f, 0.8f), "Piedra", collider: false,
                    rotation: Quaternion.Euler(18f, yaw + 25f, 0f));
            }
            Lantern("Toro_Patio", new Vector3(-8f, 0f, -330f), 20f);
            Lantern("Toro_Plaza_A", PlazaCenter + new Vector3(-10f, 0f, 9f), -60f);
            Lantern("Toro_Plaza_B", PlazaCenter + new Vector3(11.5f, 0f, -4.5f), 150f);
            Lantern("Toro_Orilla", new Vector3(-7f, 0f, RiverZ0 - 2.2f), 75f);

            // Torn banners hanging from the walls of the yard and the square (the clan's olive, and the raiders' red)
            (Vector3 at, float yaw, string mat)[] banners =
            {
                (new Vector3(YardX1 - 0.05f, 2.6f, -326f), -90f, "TelaRoja"),
                (new Vector3(2f, 2.6f, SouthZ + 0.65f), 0f, "Tela"),
                (new Vector3(-SquareHalf + 0.05f, 2.4f, -246f), 90f, "Tela"),
                (new Vector3(SquareHalf - 0.05f, 2.2f, -234f), -90f, "Tela"),
                (new Vector3(-6f, 2.5f, SquareZ1 - 0.35f), 180f, "TelaRoja"),
            };
            for (int i = 0; i < banners.Length; i++)
            {
                Box(story, $"Estandarte_{i}", banners[i].at, new Vector3(0.9f, 1.6f, 0.02f), banners[i].mat, collider: false,
                    rotation: Quaternion.Euler(0f, banners[i].yaw, 4f - 8f * (i % 2)));
                Box(story, $"Estandarte_{i}_Jiron", banners[i].at + Quaternion.Euler(0f, banners[i].yaw, 0f) * new Vector3(0.25f, -1.05f, 0f),
                    new Vector3(0.35f, 0.5f, 0.02f), banners[i].mat, collider: false, rotation: Quaternion.Euler(0f, banners[i].yaw, -14f));
            }
        }

        // ─── Smoke, embers, dust and sound ───────────────────────────────────────────

        private static void BuildAtmosphere(Transform root)
        {
            var air = new GameObject("Atmosfera").transform;
            air.SetParent(root, false);
            var blend = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            var additive = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            if (blend == null || additive == null) Debug.LogError($"{Tag} Faltan los materiales de partículas de ImpactEffectsSetup.");

            // Smoke columns over the burning houses, with embers rising in them
            Vector3[] fires =
            {
                new Vector3(-18f, 6.5f, -325f), new Vector3(16f, 7f, -300f), new Vector3(-19f, 7.5f, -275f), new Vector3(19f, 7f, -240f), new Vector3(-8f, 6f, -304f),
                // (2026-11-21) over the town beyond the bounds
                new Vector3(-34f, 5f, -300f), new Vector3(33f, 5f, -270f), new Vector3(-31f, 5f, -245f), new Vector3(36f, 5f, -318f), new Vector3(2f, 5f, -342f),
            };
            for (int i = 0; i < fires.Length; i++)
            {
                FireEffects.SmokeColumn(air, $"Humo_{i}", fires[i]);   // (2026-11-20) the flipbook's smoke and its embers
            }
            // Embers hanging in the air along the route
            var dust = Particles(air, "Ceniza", new Vector3(-2f, 4f, -290f), additive, max: 160, rate: 16f, life: 10f, size: (0.03f, 0.07f), speed: (0.02f, 0.08f),
                                 color: new Color(1f, 0.6f, 0.3f, 0.5f), shapeRadius: 0f, sizeGrows: false);
            dust.transform.rotation = Quaternion.identity;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 6f, 80f);

            // The fire roaring in his house, creaking wood in the ruins, and the battle far away
            Sound(air, "Fuego_Casa", new Vector3(-18f, 4.5f, -325f), CampaignSetup.Clip("Fuego"), 0.6f, 3f, 24f);
            Sound(air, "Crujidos_A", new Vector3(6f, 5f, -300f), CampaignSetup.Clip("Madera"), 0.7f, 2f, 22f);
            Sound(air, "Crujidos_B", new Vector3(-8f, 3f, -270f), CampaignSetup.Clip("Madera"), 0.6f, 2f, 22f);
            Sound(air, "Batalla_Lejana", new Vector3(0f, 8f, -275f), CampaignSetup.Clip("Batalla"), 0.12f, 45f, 80f);
        }

        /// <summary>The night's light (2026-11-18): torches on the walls along the route, warm and without shadows.</summary>
        private static void BuildNight(Transform root)
        {
            var night = new GameObject("Antorchas").transform;
            night.SetParent(root, false);
            (Vector3 at, Vector3 outward)[] torches =
            {
                (new Vector3(YardX1 - 0.1f, 2.8f, -324f), Vector3.left),
                (new Vector3(-4f, 2.8f, SouthZ + 0.7f), Vector3.forward),
                (new Vector3(RoofX1 - 0.4f, RoofTop + 1.2f, -296f), Vector3.left),
                (new Vector3(HouseX1 - 0.1f, 2.6f, -273f), Vector3.left),
                (new Vector3(HouseX0 + 0.1f, 2.6f, -265f), Vector3.right),
                (new Vector3(-SquareHalf + 0.4f, 2.8f, -250f), Vector3.right),
                (new Vector3(SquareHalf - 0.4f, 2.8f, -236f), Vector3.left),
                (new Vector3(-RoadHalf - 0.6f, 2.8f, SquareZ1 + 0.4f), Vector3.forward),
                (new Vector3(BridgeX - 1.6f, 2.8f, SquareZ1 + 0.4f), Vector3.forward),
                (new Vector3(BridgeX + AbutmentDepth + 0.6f, 1.9f, NorthAbutmentZ1 + 0.3f), Vector3.forward),
            };
            for (int i = 0; i < torches.Length; i++)
                TownDressing.Torch(_mats, night, $"Antorcha_{i}", torches[i].at, torches[i].outward);
        }

        // ─── The town and the forest around ──────────────────────────────────────────

        /// <summary>
        /// Beyond the bounds: rows of traditional houses along both sides and behind the burning house (scenery, no colliders),
        /// and old cedars all around, taller than the roofs (the forest the town was built in). Seeded.
        /// </summary>
        private static void BuildTown(Transform root)
        {
            var town = new GameObject("Barrio").transform;
            town.SetParent(root, false);
            var rng = new System.Random(117);
            float R() => (float)rng.NextDouble();
            float Q(float v) => Mathf.Round(v * 2f) * 0.5f;
            int houses = 0, fires = 0;
            // The forest's floor around the town, south and north of the river (2026-11-20: one slab covered the river with
            // earth and the body went through it; the river's channel runs open from side to side)
            float floorZ0 = SouthZ - 50f, floorZ1 = NorthZ + 10f;
            Box(town, "Suelo_Bosque_Sur", new Vector3(0f, -0.3f, (floorZ0 + RiverZ0 - 1f) * 0.5f), new Vector3(2f * RiverHalfLength, 0.5f, RiverZ0 - 1f - floorZ0), "Tierra", collider: false);
            Box(town, "Suelo_Bosque_Norte", new Vector3(0f, -0.3f, (RiverZ1 + 1f + floorZ1) * 0.5f), new Vector3(2f * RiverHalfLength, 0.5f, floorZ1 - RiverZ1 - 1f), "Tierra", collider: false);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = SouthZ + 2f;
                while (z < RiverZ0 - 6f)
                {
                    float depth = Q(6.5f + R() * 2.5f), z1 = Mathf.Min(z + depth, RiverZ0 - 4f);
                    float x = HalfWidth + 1f;
                    // (2026-11-21, Axel: what lies beyond the bounds looked far away) three rows of houses, the ruins burning
                    for (int band = 0; band < 3; band++)
                    {
                        float width = Q(5.5f + R() * 2.5f);
                        bool burnt = R() < 0.35f;
                        Vector3 foot = new Vector3(side * (x + width * 0.5f), 0f, (z + z1) * 0.5f);
                        House(town, $"Casa_{houses}", foot, width, z1 - z - 0.6f, Q(5f + R() * 3f),
                              burnt ? "Carbon" : (R() < 0.35f ? "MaderaVieja" : "Yeso"), burnt, band == 0, R() < 0.5f, wrecked: true);
                        if (burnt && fires < 14)
                            Fire(town, $"Fuego_Ruina_{fires++}", foot + Vector3.up * 1.1f, new Vector3(width * 0.3f, 1f, (z1 - z) * 0.3f));
                        houses++;
                        x += width + 2.5f + R() * 1.5f;
                    }
                    z = z1 + 1.2f;
                }
            }
            for (float x = -HalfWidth + 2f; x < HalfWidth - 6f; x += 8.5f)
            {
                bool burnt = R() < 0.3f;
                House(town, $"Casa_{houses}", new Vector3(x + 3.5f, 0f, SouthZ - 5f), 7f, 7f, Q(4f + R() * 2f), burnt ? "Carbon" : "Yeso", burnt, false, true, wrecked: true);
                houses++;
            }

            var trees = new GameObject("Cedros").transform;
            trees.SetParent(town, false);
            int cedars = 0;
            const float cell = 7f;
            for (float tz = SouthZ - 40f; tz < NorthZ - 6f; tz += cell)
                for (float tx = -70f; tx <= 70f; tx += cell)
                {
                    float px = tx + (R() - 0.5f) * cell * 0.8f, pz = tz + (R() - 0.5f) * cell * 0.8f;
                    bool outside = Mathf.Abs(px) > HalfWidth + 16f || pz < SouthZ - 12f;
                    if (!outside) continue;
                    if (pz > RiverZ0 - 4f && pz < RiverZ1 + 4f) continue;   // the river runs on between the trees
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Forest/Cedro_{rng.Next(0, 3)}.prefab");
                    if (prefab == null) { Debug.LogError($"{Tag} Faltan los cedros del bosque (ForestLevelBuilder)."); return; }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, trees);
                    float near = Mathf.InverseLerp(70f, HalfWidth, Mathf.Abs(px));
                    go.transform.SetPositionAndRotation(new Vector3(px, -0.1f, pz), Quaternion.Euler(0f, R() * 360f, 0f));
                    go.transform.localScale = Vector3.one * (1.5f + R() * 0.8f + near * 0.6f);
                    foreach (Transform t in go.GetComponentsInChildren<Transform>())
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    // (2026-11-21, Axel: the trees looked bad) the nearer cedars cast their shadows; the far ones do not
                    if (Mathf.Abs(px) > HalfWidth + 24f || pz < SouthZ - 20f)
                        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    cedars++;
                }
            Debug.Log($"{Tag} Barrio: {houses} casas y {cedars} cedros.");
        }

        /// <summary>
        /// Where the river comes from and goes (2026-11-20, Axel: "el charco inicia de la nada... agrega bosque o monte... ambiente en
        /// ambos lados"): a wooded hill of great rocks at each end of its channel (it comes down from the west one by a cascade and
        /// runs into the east one), the forest floor under them, and cedars, bushes and rocks along both banks beyond the town's
        /// fences, some rocks half in the water. Scenery only (no colliders), seeded; the plants under Barrio/Cedros.
        /// </summary>
        private static void BuildRiverLands(Transform root)
        {
            var lands = new GameObject("Rio_Entorno").transform;
            lands.SetParent(root, false);
            Transform plants = root.Find("Barrio/Cedros") ?? lands;
            var rng = new System.Random(226);
            float R() => (float)rng.NextDouble();
            float zc = (RiverZ0 + RiverZ1) * 0.5f, floorZ0 = SouthZ - 50f, floorZ1 = NorthZ + 10f;
            GameObject Place(string prefab, Transform parent, Vector3 at, float yaw, float scale)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Forest/{prefab}.prefab");
                if (asset == null) { Debug.LogError($"{Tag} Falta {prefab} (ForestLevelBuilder)."); return null; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = Vector3.one * scale;
                foreach (Collider col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                foreach (Transform t in go.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                return go;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                string end = side < 0 ? "Oeste" : "Este";
                float x0 = side * RiverHalfLength;
                // The forest floor beyond the town's, under the hill
                Box(lands, $"Suelo_Monte_{end}", new Vector3(x0 + side * 22f, -0.3f, (floorZ0 + floorZ1) * 0.5f), new Vector3(44f, 0.5f, floorZ1 - floorZ0), "Tierra", collider: false);
                // The hill: great rocks across the channel's end and beside it, rising away from the river
                (float dx, float dz, float scale)[] rocks =
                {
                    (2f, 0f, 11f), (4f, -11f, 9f), (4f, 11f, 9f), (12f, -4f, 13f), (12f, 8f, 12f), (14f, -18f, 10f), (14f, 20f, 10f),
                    (24f, 0f, 15f), (25f, -16f, 13f), (25f, 16f, 13f), (36f, -6f, 16f), (36f, 10f, 15f),
                };
                for (int k = 0; k < rocks.Length; k++)
                    Place($"Roca_{rng.Next(0, 4)}", lands, new Vector3(x0 + side * rocks[k].dx, RiverBed + 1f, zc + rocks[k].dz), R() * 360f, rocks[k].scale * (0.9f + R() * 0.2f));
                // Its woods: cedars on and around it
                for (float dx = 4f; dx < 44f; dx += 6f)
                    for (float dz = -34f; dz <= 30f; dz += 6f)
                    {
                        if (R() < 0.35f) continue;
                        float px = x0 + side * (dx + (R() - 0.5f) * 4f), pz = zc + dz + (R() - 0.5f) * 4f;
                        float lift = Mathf.Max(0f, 9f - Mathf.Abs(dz) * 0.2f) * Mathf.Clamp01((dx - 6f) / 20f);   // up the hill's slopes
                        Place($"Cedro_{rng.Next(0, 3)}", plants, new Vector3(px, -0.1f + lift, pz), R() * 360f, 1.6f + R() * 0.9f);
                    }
            }

            // The cascade the river comes down by, out of the west hill
            var foamMat = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            ParticleSystem fall = Particles(lands, "Cascada", new Vector3(-RiverHalfLength - 1.5f, 5f, zc), foamMat, max: 900, rate: 220f, life: 1.6f, size: (0.6f, 1.4f),
                                            speed: (0.3f, 0.8f), color: new Color(0.82f, 0.88f, 0.9f, 0.45f), shapeRadius: 0f, sizeGrows: true);
            var main = fall.main;
            main.gravityModifier = 1.1f;
            main.prewarm = true;
            fall.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var shape = fall.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.6f, RiverZ1 - RiverZ0 - 3f, 0.1f);   // (local y is world -z once turned to emit up)
            var push = fall.forceOverLifetime;
            push.x = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);   // out of the rocks, downstream
            ParticleSystem mist = Particles(lands, "Cascada_Bruma", new Vector3(-RiverHalfLength + 1.5f, RiverSurface + 0.3f, zc), foamMat, max: 160, rate: 30f, life: 3f,
                                            size: (1.5f, 3f), speed: (0.2f, 0.6f), color: new Color(0.8f, 0.85f, 0.88f, 0.2f), shapeRadius: 0f, sizeGrows: true);
            var mistShape = mist.shape;
            mistShape.shapeType = ParticleSystemShapeType.Box;
            mistShape.scale = new Vector3(2f, RiverZ1 - RiverZ0 - 2f, 0.1f);
            Sound(lands, "Cascada_Sonido", new Vector3(-RiverHalfLength, 0f, zc), CampaignSetup.Clip("Lluvia"), 0.7f, 6f, 40f);

            // Both banks beyond the fences: cedars, bushes and rocks, a few rocks half in the water
            int treeArrows = 0;
            for (float x = -RiverHalfLength + 3f; x < RiverHalfLength - 3f; x += 4.5f)
            {
                if (Mathf.Abs(x) < HalfWidth + 2f) continue;
                for (int bank = -1; bank <= 1; bank += 2)
                {
                    float edge = bank < 0 ? RiverZ0 - 1f : RiverZ1 + 1f;
                    float px = x + (R() - 0.5f) * 3f, pz = edge + bank * (0.8f + R() * 4f), roll = R();
                    if (roll < 0.3f)
                    {
                        GameObject cedar = Place($"Cedro_{rng.Next(0, 3)}", plants, new Vector3(px, -0.1f, pz), R() * 360f, 1.4f + R() * 0.8f);
                        // (2026-11-20, Axel's list) arrows shot across the river, stuck in its trunk
                        if (cedar != null && R() < 0.6f)
                            WarProps.ArrowInTree(lands, $"Flecha_Arbol_{treeArrows++}", cedar, 1.3f + R() * 0.9f, new Vector3((R() - 0.5f) * 0.6f, 0f, bank));
                    }
                    else if (roll < 0.65f) Place($"Arbusto_{rng.Next(0, 2)}", plants, new Vector3(px, -0.1f, pz), R() * 360f, 0.9f + R() * 0.7f);
                    else Place($"Roca_{rng.Next(0, 4)}", lands, new Vector3(px, -0.3f, pz), R() * 360f, 0.8f + R() * 1.2f);
                    if (R() < 0.3f)
                        Place($"Roca_{rng.Next(0, 4)}", lands, new Vector3(x + (R() - 0.5f) * 3f, RiverSurface - 0.6f, edge - bank * (1.2f + R())), R() * 360f, 1.2f + R() * 1.2f);
                }
            }
        }

        /// <summary>
        /// The raiders' camp, abandoned (2026-11-20, Axel's list: military tents and curtains, campfire remains, helmets, armour,
        /// war hats, sandals, maps and scrolls, sake): on the north bank west of the bridge, behind the rubble that closes the
        /// bank (seen from the bridge, not reached), its curtain torn, a tent fallen, the fire dead; east of the bridge, beside
        /// its barricade, the supplies they left: a cart wrecked, barrels and crates. Scenery, no weapons on the ground.
        /// </summary>
        private static void BuildCamp(Transform root)
        {
            var camp = new GameObject("Campamento").transform;
            camp.SetParent(root, false);
            WarProps.Jinmaku(camp, "Jinmaku_Norte", new Vector3(-17f, 0f, NorthZ - 1.2f), 0f, 10f, true);
            WarProps.Jinmaku(camp, "Jinmaku_Oeste", new Vector3(-HalfWidth + 2f, 0f, -205f), 90f, 6f, false);
            WarProps.Tent(camp, "Tienda_Caida", new Vector3(-19f, 0f, -206.2f), 90f, true);
            WarProps.Tent(camp, "Tienda", new Vector3(-13.8f, 0f, -203.4f), 0f, false);
            WarProps.Campfire(camp, "Fogata", new Vector3(-16.5f, 0f, -205f));
            WarProps.Stool(camp, "Shogi_A", new Vector3(-17.6f, 0f, -204.2f), 20f, false);
            WarProps.Stool(camp, "Shogi_B", new Vector3(-15.4f, 0f, -205.9f), 70f, true);
            Box(camp, "Mesa_Campana", new Vector3(-12.6f, 0.72f, -207.4f), new Vector3(1.2f, 0.04f, 0.8f), "MaderaVieja", 10f, false);
            for (int sd = -1; sd <= 1; sd += 2)
                Box(camp, $"Mesa_Campana_Pata_{sd}", new Vector3(-12.6f, 0.36f, -207.4f) + Quaternion.Euler(0f, 10f, 0f) * new Vector3(sd * 0.5f, 0f, 0f), new Vector3(0.05f, 0.7f, 0.7f),
                    "MaderaVieja", 10f, false);
            WarProps.Map(camp, "Mapa_Campana", new Vector3(-12.6f, 0.74f, -207.4f), 10f);
            WarProps.Scroll(camp, "Rollo_Campana", new Vector3(-11.6f, 0f, -206.6f), 60f, true);
            WarProps.Helmet(camp, "Kabuto_Campamento", new Vector3(-13.6f, 0f, -205.4f), 210f, 30f);
            WarProps.Jingasa(camp, "Jingasa_Campamento", new Vector3(-20.4f, 0f, -203.2f), 0f, 12f);
            WarProps.Armor(camp, "Yoroi_Campamento", new Vector3(-18.8f, 0f, -208.4f), 60f);
            WarProps.Waraji(camp, "Waraji_Campamento", new Vector3(-15.2f, 0f, -202.4f), 30f);
            WarProps.Tokkuri(camp, "Tokkuri_Campamento", new Vector3(-16f, 0f, -204.2f), 100f);
            WarProps.SakeJar(camp, "Kame_Campamento", new Vector3(-21.2f, 0f, -207.6f), 0f, false);
            WarProps.RiceBale(camp, "Tawara_Campamento", new Vector3(-11.6f, 0f, -202.6f), 30f, true);
            WarProps.Crate(camp, "Caja_Campamento", new Vector3(-20.6f, 0f, -201.9f), 15f, true);
            WarProps.Banner(camp, "Nobori_Campamento", new Vector3(-21.6f, 0f, -202.2f), 0f, "TelaRoja", true);
            WarProps.Banner(camp, "Nobori_Campamento_Caido", new Vector3(-11.2f, 0f, -208.8f), 120f, "TelaRoja", true, 76f);
            WarProps.PaperLantern(camp, "Chochin_Campamento", new Vector3(-14.6f, 0f, -207.8f), 30f, true);
            WarProps.Rope(camp, "Cuerda_Campamento", new Vector3(-18.4f, 0f, -202.6f), 80f);
            // east of the bridge, the supplies they left by the barricade
            WarProps.CartWreck(camp, "Carro_Campamento", new Vector3(21.4f, 0f, -205.2f), 80f);
            WarProps.Barrel(camp, "Barril_Campamento_A", new Vector3(19.8f, 0f, -202.4f), 0f, false);
            WarProps.Barrel(camp, "Barril_Campamento_B", new Vector3(20.9f, 0f, -201.8f), 20f, true);
            WarProps.Crate(camp, "Caja_Campamento_B", new Vector3(22.8f, 0f, -208.2f), 40f, false);
            WarProps.RiceBale(camp, "Tawara_Campamento_B", new Vector3(22.4f, 0f, -202.6f), -30f, false);
        }

        /// <summary>
        /// The aftermath of the raid on the ground (2026-11-20, Axel: "entre todas las casas pon ambientación de guerra, que el
        /// piso no esté tan limpio después de la catástrofe"): over the whole town, the yard, the square, the lanes and the
        /// streets between the houses around, patches of ash and scorched earth, rubble, scattered tiles, charred planks and
        /// broken spears. Where the player walks, only flat pieces (a few centimetres, no collider, nothing to trip on); beyond
        /// the bounds, between the houses, also overturned carts, barrels, fallen beams, rubble heaps and banners in the mud.
        /// Scenery only (no colliders, out of the NavMesh), fixed sizes (MetricBox keeps one mesh per size), seeded.
        /// </summary>
        private static void BuildWarDebris(Transform root)
        {
            var debris = new GameObject("Secuelas_Guerra").transform;
            debris.SetParent(root, false);
            var rng = new System.Random(1120);
            float R() => (float)rng.NextDouble();
            Vector3 Size(Vector3[] sizes) => sizes[rng.Next(sizes.Length)];
            Vector3[] patch = { new Vector3(3.2f, 0.004f, 2.2f), new Vector3(2.2f, 0.004f, 1.6f), new Vector3(4.2f, 0.004f, 2.8f) };
            Vector3[] tile = { new Vector3(0.32f, 0.03f, 0.26f), new Vector3(0.5f, 0.03f, 0.3f) };
            Vector3[] plank = { new Vector3(1.4f, 0.05f, 0.2f), new Vector3(0.9f, 0.05f, 0.18f), new Vector3(2f, 0.06f, 0.22f) };
            int pieces = 0;
            void Piece(string name, Vector3 at, Vector3 size, string material, Quaternion rotation)
            {
                GameObject go = MetricBox.Create(debris, $"{name}_{pieces++}", at, size, rotation, _mats[material], "Default", false);
                go.GetComponent<MeshRenderer>().shadowCastingMode = size.y < 0.1f ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            Quaternion Flat() => Quaternion.Euler(0f, R() * 360f, 0f);
            // (2026-11-21, Axel: pieces overlapping and flickering) each flat patch at its own height, 5 mm apart, so two that
            // overlap never share a plane
            float Layer() => 0.012f + (pieces % 12) * 0.005f;
            Quaternion Tilted(float tilt) => Quaternion.Euler((R() - 0.5f) * tilt, R() * 360f, (R() - 0.5f) * tilt);

            const float cell = 4f;
            for (float z = SouthZ - 44f; z < NorthZ + 8f; z += cell)
                for (float x = -66f; x <= 66f; x += cell)
                {
                    float px = x + (R() - 0.5f) * cell * 0.9f, pz = z + (R() - 0.5f) * cell * 0.9f;
                    if (pz > RiverZ0 - 1.5f && pz < RiverZ1 + 1.5f) continue;   // the river and its banks
                    if (pz > RiverZ1 + 1.5f && px > -4f && px < 16f) continue;   // the road to the Campos (CamposLevelBuilder lays it)
                    bool play = Mathf.Abs(px) < HalfWidth && pz >= SouthZ && pz <= NorthZ;
                    float floor = play ? 0f : -0.05f;
                    Vector3 at = new Vector3(px, floor, pz);
                    float roll = R();
                    if (roll < 0.16f)
                        Piece("Ceniza", at + Vector3.up * Layer(), Size(patch), "Ceniza", Flat());
                    else if (roll < 0.26f)
                        Piece("Escombro", at + Vector3.up * Layer(), Size(patch), "Escombros", Flat());
                    else if (roll < 0.36f)
                        for (int k = 0, n = 3 + rng.Next(4); k < n; k++)
                            Piece("Teja", at + new Vector3((R() - 0.5f) * 1.6f, 0.02f, (R() - 0.5f) * 1.6f), Size(tile), "Tejas", Tilted(16f));
                    else if (roll < 0.46f)
                        for (int k = 0, n = 1 + rng.Next(3); k < n; k++)
                            Piece("Tabla", at + new Vector3((R() - 0.5f) * 1.2f, 0.03f + k * 0.05f, (R() - 0.5f) * 1.2f), Size(plank), R() < 0.6f ? "Carbon" : "MaderaVieja", Tilted(6f));
                    else if (roll < 0.5f)
                        WarProps.Shards(debris, $"Tiestos_{pieces++}", at + Vector3.up * (floor < 0f ? 0.05f : 0f), R() * 10f, 5);
                    else if (!play && Mathf.Abs(px) > HalfWidth + 1f && roll < 0.58f)
                        Wreck(at, rng.Next(5));
                }

            // The bigger wrecks, between the houses beyond the bounds
            void Wreck(Vector3 at, int kind)
            {
                Quaternion yaw = Flat();
                switch (kind)
                {
                    case 0: // an overturned cart: its bed on its side, a board and a wheel fallen flat
                        Piece("Carreta", at + Vector3.up * 0.6f, new Vector3(2.2f, 1.1f, 0.12f), "MaderaVieja", yaw * Quaternion.Euler(0f, 0f, 8f));
                        Piece("Carreta_Tabla", at + yaw * new Vector3(0.2f, 0.06f, 0.8f), new Vector3(2f, 0.08f, 0.3f), "MaderaVieja", yaw * Quaternion.Euler(0f, 14f, 0f));
                        for (int k = 0; k < 2; k++)
                            Piece("Carreta_Rueda", at + yaw * new Vector3(-1.3f, 0.05f, -0.6f), new Vector3(0.9f, 0.07f, 0.9f), "Vigas", yaw * Quaternion.Euler(0f, k * 45f, 0f));
                        break;
                    case 1: // barrels, one stood and one rolled over (an octagon of two boxes each)
                        for (int k = 0; k < 2; k++)
                        {
                            Piece("Barril", at + Vector3.up * 0.4f, new Vector3(0.6f, 0.8f, 0.6f), "MaderaVieja", yaw * Quaternion.Euler(0f, k * 45f, 0f));
                            Piece("Barril_Caido", at + yaw * new Vector3(1f, 0.3f, 0.3f), new Vector3(0.6f, 0.8f, 0.6f), "Carbon", yaw * Quaternion.Euler(90f, 30f + k * 45f, 0f));
                        }
                        break;
                    case 2: // a heap of rubble with charred beams across it
                        Piece("Monton", at + Vector3.up * 0.2f, new Vector3(1.6f, 0.4f, 1.2f), "Escombros", yaw);
                        for (int k = 0; k < 3; k++)
                            Piece("Monton_Viga", at + yaw * new Vector3((k - 1) * 0.4f, 0.45f, 0f), new Vector3(0.25f, 0.25f, 2.4f), "Carbon",
                                  yaw * Quaternion.Euler(-10f + k * 8f, -25f + k * 25f, 6f));
                        break;
                    case 3: // a fallen beam and its tiles
                        Piece("Viga_Caida", at + Vector3.up * 0.4f, new Vector3(0.3f, 0.3f, 3f), "Carbon", yaw * Quaternion.Euler(-12f, 0f, 0f));
                        for (int k = 0; k < 4; k++)
                            Piece("Viga_Teja", at + yaw * new Vector3((R() - 0.5f) * 1.6f, 0.03f, (R() - 0.5f) * 2.2f), Size(tile), "Tejas", Tilted(16f));
                        break;
                    default: // a banner trodden into the mud, its pole broken
                        Piece("Estandarte_Caido", at + Vector3.up * 0.02f, new Vector3(0.9f, 0.02f, 1.4f), R() < 0.5f ? "TelaRoja" : "Tela", Tilted(6f));
                        Piece("Estandarte_Asta", at + yaw * new Vector3(0.5f, 0.04f, 0f), new Vector3(0.06f, 0.06f, 2.2f), "Vigas", yaw);
                        break;
                }
            }
            Debug.Log($"{Tag} Secuelas de la guerra: {pieces} piezas.");
        }

        /// <summary>
        /// A traditional house (no colliders): its body, corner posts and a beam under the eaves, a gabled roof of tiles along
        /// z with a ridge; two-storey ones get a skirt of tiles halfway up. The village of level 2 (AldeaLevelBuilder) and the
        /// capital build their houses with it too, passing the settlement's materials. A burnt one is a ruin (Ruin); a wrecked
        /// town's roofs are broken open by the catapults' stones.
        /// </summary>
        internal static void House(Transform parent, string name, Vector3 foot, float width, float depth, float height, string look, bool burnt, bool shadows,
                                   bool twoStorey, Dictionary<string, Material> materials = null, bool wrecked = false)
        {
            Dictionary<string, Material> mats = materials ?? _mats;
            var house = new GameObject(name).transform;
            house.SetParent(parent, false);
            void Part(string part, Vector3 at, Vector3 size, string material, Quaternion? rotation = null)
            {
                // Scenery only: on Default, out of the NavMesh the village and the capital bake from Ground render meshes
                GameObject go = MetricBox.Create(house, part, foot + at, size, rotation ?? Quaternion.identity, mats[material], "Default", false);
                if (!shadows) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            int hash = Mathf.Abs(Mathf.RoundToInt(foot.x * 13f + foot.z * 7f));
            if (burnt)
            {
                Ruin(Part, mats, width, depth, height, hash);
                return;
            }
            Part("Cuerpo", new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), look);
            float hx = width * 0.5f, hz = depth * 0.5f;
            for (int i = 0; i < 4; i++)
                Part($"Poste_{i}", new Vector3((i % 2 == 0 ? -1f : 1f) * (hx + 0.05f), height * 0.5f, (i < 2 ? -1f : 1f) * (hz + 0.05f)), new Vector3(0.3f, height, 0.3f), "Vigas");
            Part("Viga_Alta", new Vector3(0f, height - 0.15f, 0f), new Vector3(width + 0.2f, 0.3f, depth + 0.2f), "Vigas");

            // Doors and windows on both eave sides (2026-11-20, Axel: "que las puertas como ventanas aparezcan realmente eso y no
            // bloques"): bays of ~1.9 m, a doorway in one (its leaf slid open on the dark room) and lattice windows (koshi) on a sill
            // in the others; the upper storey, small lattice windows
            if (mats.ContainsKey("Koshi"))
            {
                float lower = twoStorey && height >= 5f ? height * 0.48f : height;
                int bays = Mathf.Max(1, Mathf.FloorToInt(depth / 1.9f));
                float bay = depth / bays, doorTop = Mathf.Min(2.1f, lower - 0.35f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float fx = s * (hx + 0.03f);
                    int door = s < 0 ? bays / 2 : (bays - 1) / 2;
                    for (int b = 0; b < bays; b++)
                    {
                        float zc = -hz + bay * (b + 0.5f), w = Mathf.Min(bay - 0.4f, 1.7f);
                        if (w < 0.6f) continue;
                        if (b == door && doorTop > 1.6f)
                        {
                            Part($"Puerta_{s}_Hueco", new Vector3(fx, doorTop * 0.5f, zc), new Vector3(0.02f, doorTop, w), "Interior");
                            Part($"Puerta_{s}_Dintel", new Vector3(fx + s * 0.04f, doorTop + 0.07f, zc), new Vector3(0.1f, 0.14f, w + 0.3f), "Vigas");
                            for (int j = -1; j <= 1; j += 2)
                                Part($"Puerta_{s}_Jamba_{j}", new Vector3(fx + s * 0.04f, doorTop * 0.5f, zc + j * (w * 0.5f + 0.06f)), new Vector3(0.1f, doorTop, 0.12f), "Vigas");
                            if (wrecked)
                            {
                                // (2026-11-20, Axel: "todas las puertas bloqueadas con escombros o quemadas") its doorway heaped with
                                // rubble and barred by fallen beams
                                Part($"Puerta_{s}_Escombros", new Vector3(fx + s * 0.4f, 0.35f, zc), new Vector3(0.8f, 0.7f, w + 0.4f), "Escombros", Quaternion.Euler(0f, 0f, -s * 14f));
                                Part($"Puerta_{s}_Viga_A", new Vector3(fx + s * 0.15f, doorTop * 0.45f, zc), new Vector3(0.2f, 0.2f, w + 0.6f), "Carbon", Quaternion.Euler(28f, 0f, 0f));
                                Part($"Puerta_{s}_Viga_B", new Vector3(fx + s * 0.2f, doorTop * 0.7f, zc), new Vector3(0.2f, 0.2f, w + 0.6f), "Carbon", Quaternion.Euler(-22f, 0f, 0f));
                            }
                            // the leaf slid open over the wall beside the doorway
                            Part($"Puerta_{s}_Hoja", new Vector3(fx + s * 0.06f, doorTop * 0.5f, zc + w * 0.75f), new Vector3(0.04f, doorTop - 0.04f, w * 0.5f),
                                 (b % 2 == 0) ? "Shoji" : "Itado");
                            continue;
                        }
                        float sill = 0.85f, top = Mathf.Min(1.95f, lower - 0.45f);
                        if (top - sill < 0.5f) continue;
                        Part($"Ventana_{s}_{b}", new Vector3(fx, (sill + top) * 0.5f, zc), new Vector3(0.02f, top - sill, w * 0.8f), "Koshi");
                        Part($"Ventana_{s}_{b}_Repisa", new Vector3(fx + s * 0.05f, sill - 0.05f, zc), new Vector3(0.12f, 0.1f, w * 0.8f + 0.2f), "Vigas");
                    }
                    if (lower < height - 1.2f)
                        for (int b = 0; b < bays; b++)
                        {
                            float zc = -hz + bay * (b + 0.5f), w = Mathf.Min(bay - 0.6f, 1.2f);
                            if (w < 0.5f) continue;
                            Part($"Ventana_Alta_{s}_{b}", new Vector3(fx, (lower + height) * 0.5f, zc), new Vector3(0.02f, Mathf.Min(0.8f, height - lower - 0.7f), w), "Koshi");
                        }
                }
            }
            if (twoStorey && height >= 5f)
                for (int s = -1; s <= 1; s += 2)
                    Part($"Faldon_{s}", new Vector3(s * (hx + 0.45f), height * 0.48f, 0f), new Vector3(1.1f, 0.1f, depth + 0.6f), "Tejas", Quaternion.Euler(0f, 0f, s * -24f));

            const float pitch = 28f, overhang = 0.7f;
            float tan = Mathf.Tan(pitch * Mathf.Deg2Rad), slope = (hx + overhang) / Mathf.Cos(pitch * Mathf.Deg2Rad);
            float eaveY = height - overhang * tan, ridgeY = height + hx * tan, ridgeLength = depth + 2f * overhang;
            // (2026-11-21, Axel: "todos los demás techos siguen intactos: rompe la mayoría como si fuera invadida por ataques de
            // catapulta") four houses in five of a wrecked town took one stone or two: each tore a real hole in the upper part of a
            // slope (the tiles gone from the ridge down, the eave's row left), the rafters bare and snapped across it, the dark
            // loft under it, broken tiles thrown round and the stone sunk in it
            var holes = new List<(int side, float z, float length)>();
            if (wrecked && hash % 5 != 0)
            {
                int count = hash % 3 == 0 ? 2 : 1, first = hash % 2 == 0 ? 1 : -1;
                float length = Mathf.Min(2f, depth * 0.45f);
                for (int k = 0; k < count; k++)
                {
                    float z = Mathf.Round(((hash / (7 + 4 * k)) % 5 - 2) * 0.2f * depth * 2f) * 0.5f;
                    holes.Add((k == 0 ? first : -first, Mathf.Clamp(z, -hz + length * 0.5f + 0.3f, hz - length * 0.5f - 0.3f), length));
                }
            }
            string dark = mats.ContainsKey("Interior") ? "Interior" : "Carbon";
            for (int s = -1; s <= 1; s += 2)
            {
                Quaternion slopeTurn = Quaternion.Euler(0f, 0f, -s * pitch);
                Vector3 center = new Vector3(s * (hx + overhang) * 0.5f, (eaveY + ridgeY) * 0.5f, 0f);
                // (slopeTurn * right points down the slope towards the eave on side +1, up towards the ridge on side -1)
                Vector3 down = slopeTurn * Vector3.right * s;
                float from = -ridgeLength * 0.5f;
                int run = 0;
                foreach (var hole in holes)
                {
                    if (hole.side != s) continue;
                    float a = hole.z - hole.length * 0.5f, b = hole.z + hole.length * 0.5f;
                    if (a - from > 0.05f)
                        Part($"Tejado_{s}_{run++}", center + Vector3.forward * ((from + a) * 0.5f), new Vector3(slope, 0.18f, a - from), "Tejas", slopeTurn);
                    // the eave's row of tiles stays under the hole
                    Part($"Tejado_{s}_Alero_{run}", center + down * (slope * 0.32f) + Vector3.forward * hole.z, new Vector3(slope * 0.36f, 0.18f, hole.length), "Tejas", slopeTurn);
                    Vector3 hollow = center - down * (slope * 0.18f) + Vector3.forward * hole.z;
                    for (int k = 0; k < 3; k++)
                        Part($"Impacto_{s}_{run}_Cabio_{k}", hollow + Vector3.forward * ((k - 1) * 0.62f) + Vector3.down * 0.06f, new Vector3(slope * (k == 1 ? 0.4f : 0.64f), 0.12f, 0.12f), "Carbon",
                             slopeTurn * Quaternion.Euler(0f, k == 1 ? 14f : 0f, (k == 1 ? 16f : -4f) * s));
                    Part($"Impacto_{s}_{run}_Desvan", new Vector3(s * hx * 0.45f, height + 0.03f, hole.z), new Vector3(hx * 0.9f, 0.04f, hole.length), dark);
                    for (int k = 0; k < 5; k++)
                    {
                        Quaternion around = Quaternion.Euler(0f, k * 72f + 15f, 0f);
                        Part($"Impacto_{s}_{run}_Teja_{k}", hollow + around * new Vector3(0f, 0.2f, hole.length * 0.55f), new Vector3(0.5f, 0.03f, 0.3f), "Tejas",
                             slopeTurn * around * Quaternion.Euler(-30f, 0f, 0f));
                    }
                    WarProps.CatapultStone(house, $"Impacto_{s}_{run}_Piedra", foot + hollow + Vector3.down * 0.25f, 0.3f, hash + run);
                    from = b;
                }
                Part($"Tejado_{s}_{run}", center + Vector3.forward * ((from + ridgeLength * 0.5f) * 0.5f), new Vector3(slope, 0.18f, ridgeLength * 0.5f - from), "Tejas", slopeTurn);
            }
            Part("Cumbrera", new Vector3(0f, ridgeY + 0.08f, 0f), new Vector3(0.4f, 0.3f, ridgeLength + 0.2f), "Tejas");
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject gable = MetricBox.CreateGable(house, $"Hastial_{s}", foot + new Vector3(0f, height - 0.02f, s * (hz - 0.05f)), width, hx * tan + 0.02f, 0.12f,
                                                         Quaternion.identity, mats[look]);
                if (!shadows) gable.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// A house the raid burnt down (2026-11-21, Axel: "algunas casas se ven totalmente negras: rómpelas como si hubiera
        /// ocurrido una guerra"): no roof left, its four walls broken into stretches of different heights (the corners stand
        /// longest, some stretches fallen out), plaster or planks below and charred black only at their broken tops, the corner
        /// posts snapped, and inside the heap of what fell: the roof's charred slabs leaning on the walls, its tiles and rafters
        /// across the rubble. Heights in half metres (MetricBox keeps one mesh per size).
        /// </summary>
        private static void Ruin(System.Action<string, Vector3, Vector3, string, Quaternion?> part, Dictionary<string, Material> mats, float width, float depth, float height, int hash)
        {
            var rng = new System.Random(hash + 17);
            float R() => (float)rng.NextDouble();
            float Half(float v) => Mathf.Max(0.5f, Mathf.Round(v * 2f) * 0.5f);
            string wall = mats.ContainsKey("Yeso") && hash % 2 == 0 ? "Yeso" : "MaderaVieja";
            string rubble = mats.ContainsKey("Escombros") ? "Escombros" : "Carbon";
            float hx = width * 0.5f, hz = depth * 0.5f;
            const float t = 0.24f, band = 0.4f;
            for (int side = 0; side < 4; side++)
            {
                bool alongZ = side < 2;
                float length = alongZ ? depth : width, sign = side % 2 == 0 ? -1f : 1f;
                int n = Mathf.Max(2, Mathf.RoundToInt(length / 1.6f));
                float seg = length / n;
                for (int k = 0; k < n; k++)
                {
                    bool corner = k == 0 || k == n - 1;
                    if (!corner && R() < 0.2f) continue;   // fallen out
                    float h = Half(height * (corner ? 0.7f + R() * 0.3f : 0.3f + R() * 0.65f));
                    float c = -length * 0.5f + seg * (k + 0.5f);
                    Vector3 at = alongZ ? new Vector3(sign * (hx - t * 0.5f), h * 0.5f, c) : new Vector3(c, h * 0.5f, sign * (hz - t * 0.5f));
                    Vector3 size = alongZ ? new Vector3(t, h - band, seg) : new Vector3(seg, h - band, t);
                    part($"Ruina_Muro_{side}_{k}", at + Vector3.down * (band * 0.5f), size, wall, null);
                    Vector3 burnt = alongZ ? new Vector3(t + 0.03f, band, seg) : new Vector3(seg, band, t + 0.03f);
                    part($"Ruina_Muro_{side}_{k}_Quemado", at + Vector3.up * (h * 0.5f - band * 0.5f), burnt, "Carbon",
                         Quaternion.Euler(alongZ ? (R() - 0.5f) * 8f : 0f, 0f, alongZ ? 0f : (R() - 0.5f) * 8f));
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float h = i % 3 == 0 ? height : Half(height * 0.55f);
                part($"Ruina_Poste_{i}", new Vector3((i % 2 == 0 ? -1f : 1f) * (hx + 0.05f), h * 0.5f, (i < 2 ? -1f : 1f) * (hz + 0.05f)), new Vector3(0.3f, h, 0.3f), "Carbon", null);
            }
            // What fell inside: the heap, the roof's slabs leaning from the walls, rafters and tiles across it
            part("Ruina_Escombros", new Vector3(0f, 0.4f, 0f), new Vector3(Half(width * 0.75f), 0.8f, Half(depth * 0.7f)), rubble, Quaternion.Euler(3f, 0f, -4f));
            for (int s = -1; s <= 1; s += 2)
                part($"Ruina_Tejado_{s}", new Vector3(s * hx * 0.45f, height * 0.32f, s * hz * 0.15f), new Vector3(Half(width * 0.6f), 0.18f, Half(depth * 0.45f)), s < 0 ? "Carbon" : "Tejas",
                     Quaternion.Euler(s * 6f, 0f, s * 38f));
            for (int k = 0; k < 4; k++)
                part($"Ruina_Cabio_{k}", new Vector3((R() - 0.5f) * hx, 0.9f + R() * 0.6f, -hz * 0.7f + k * hz * 0.45f), new Vector3(0.2f, 0.2f, Half(width * 0.9f)), "Carbon",
                     Quaternion.Euler(-25f + R() * 50f, 90f + (R() - 0.5f) * 40f, 0f));
            for (int k = 0; k < 6; k++)
                part($"Ruina_Teja_{k}", new Vector3((R() - 0.5f) * width * 0.7f, 0.84f + R() * 0.1f, (R() - 0.5f) * depth * 0.7f), new Vector3(0.5f, 0.03f, 0.3f), "Tejas",
                     Quaternion.Euler((R() - 0.5f) * 30f, R() * 360f, (R() - 0.5f) * 30f));
        }

        internal static ParticleSystem Particles(Transform parent, string name, Vector3 at, Material material, int max, float rate, float life,
                                                (float min, float max) size, (float min, float max) speed, Color color, float shapeRadius, bool sizeGrows)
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
            main.maxParticles = max;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(size.min, size.max);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.min, speed.max);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = shapeRadius > 0f ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Box;
            shape.angle = 8f;
            shape.radius = Mathf.Max(0.01f, shapeRadius);
            // A wind from the west bends the columns
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            force.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            force.z = new ParticleSystem.MinMaxCurve(0f, 0.05f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            if (sizeGrows)
            {
                var grow = ps.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        internal static void Sound(Transform parent, string name, Vector3 at, AudioClip clip, float volume, float minDistance, float maxDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = true;
            s.volume = volume;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
        }

        // ─── Bounds and navigation ───────────────────────────────────────────────────

        private static void BuildBounds(Transform root)
        {
            var bounds = new GameObject("Limites").transform;
            bounds.SetParent(root, false);
            void Invisible(string name, Vector3 c, Vector3 size)
            {
                var w = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
                w.transform.SetParent(bounds, false);
                w.transform.position = c;
                w.AddComponent<BoxCollider>().size = size;
                LevelEdges.Notice(w);   // (2026-11-30) the edge says why
            }
            float midZ = (SouthZ + NorthZ) * 0.5f, depth = NorthZ - SouthZ;
            Invisible("Oeste", new Vector3(-HalfWidth, 6f, midZ), new Vector3(1f, 20f, depth));
            Invisible("Este", new Vector3(HalfWidth, 6f, midZ), new Vector3(1f, 20f, depth));
            Invisible("Sur", new Vector3(0f, 6f, SouthZ), new Vector3(2f * HalfWidth, 20f, 1f));

            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            fall.transform.position = new Vector3(0f, -12f, midZ);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f * HalfWidth + 20f, 4f, depth + 20f);
            fall.AddComponent<KillZone>();
        }

        private static bool BakeNavMesh(Transform root)
        {
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 2f, (SouthZ + RiverZ0) * 0.5f);
            surface.size = new Vector3(2f * HalfWidth, 8f, RiverZ0 - SouthZ);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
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

        // ─── Validation ──────────────────────────────────────────────────────────────

        private static bool Validate(Transform root)
        {
            bool ok = true;
            bool Check(bool condition, string what)
            {
                if (!condition) Debug.LogError($"{Tag} {what}");
                return condition;
            }
            Transform start = root.Find(StartId);
            ok &= Check(start != null && start.GetComponent<ChapterStart>() != null && start.GetComponent<ChapterStart>().Id == StartId, $"Falta el inicio {StartId}");
            ok &= Check(root.Find(RouteName) != null && root.Find(RouteName).childCount == RoutePoints.Length, "Falta la ruta");
            ok &= Check(root.Find(RiverRouteName) != null && root.Find(RiverRouteName).childCount == RiverPoints.Length, "Falta la ruta del río");
            {
                ParkourObstacle o = root.Find("Rio/Puente_Caido/Costado")?.GetComponent<ParkourObstacle>();
                ok &= Check(o != null && o.Actions == ParkourActions.LedgeGrab, "Rio/Puente_Caido/Costado debe colgarse sin subirse ni bajarse");
                o = root.Find("Rio/Puente_Caido/Estribo_Sur")?.GetComponent<ParkourObstacle>();
                ok &= Check(o != null && o.Actions == (ParkourActions.LedgeGrab | ParkourActions.LedgeDrop), "Rio/Puente_Caido/Estribo_Sur debe colgarse y descolgarse desde su borde roto");
                ok &= Check(root.Find("Rio/Puente_Caido/Escalinata/Rampa")?.GetComponent<Collider>() != null, "Falta la escalinata del puente");
            }
            ok &= Check(root.Find("Rio/Rio_Caida")?.GetComponent<KillZone>() != null, "Falta la caída mortal del río");
            int taught = 0;   // the route's prompts (the gates have their own notice)
            foreach (TutorialZone z in root.GetComponentsInChildren<TutorialZone>())
                if (z.GetComponentInParent<EncounterGate>() == null && z.Text != LevelEdges.PathNotice) taught++;   // (nor the edges' notices)
            ok &= Check(taught == TutorialZones.Length, "Faltan los avisos del recorrido");
            ok &= Check(root.GetComponentsInChildren<EncounterGate>().Length == 0, "El asentamiento no tiene cierres: sus puertas ya están abiertas (2026-11-20)");
            int raiders = 0;
            foreach (Enemy e in root.GetComponentsInChildren<Enemy>())
            {
                raiders++;
                ok &= Check(NavMesh.SamplePosition(e.transform.position, out NavMeshHit _, 0.4f, NavMesh.AllAreas), $"{e.name} fuera del NavMesh");
            }
            ok &= Check(raiders == 3, $"El asentamiento tiene {raiders} asaltantes (se esperaban 3, en la plaza: el patio quedó sin enemigos el 2026-11-20)");
            // The forest's cedars keep the forest's flat look, and the river the forest's water
            Transform cedars = root.Find("Barrio/Cedros"), water = root.Find("Rio/Agua");
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || (cedars != null && r.transform.IsChildOf(cedars)) || r.transform == water) continue;
                foreach (Material m in r.sharedMaterials)
                    ok &= Check(m != null && (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") != null), $"{r.name}: material sin textura ({(m != null ? m.name : "ninguno")})");
            }
            ok &= ParkourObstaclePrefabs.ValidateSceneObstacles(out int count);
            Debug.Log($"{Tag} {count} obstáculos estándar, {raiders} asaltantes.");
            return ok;
        }
    }
}
