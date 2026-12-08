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
    /// Builds Assets/Scenes/Campos.unity (decision P52, level 1 of the GDD: "Los campos"): the farmland south of the
    /// forest, from z = −200 to the forest's south opening (z = −60), generated from code in the forest's style (its
    /// trees, rocks, bushes and materials). A scenery scene of the journey: no player, camera, sun nor post-processing.
    /// South to north along the earth road (x = 0): since P53 the road comes in from the settlement (AsentamientoLevelBuilder,
    /// where level 1 starts: the Campos have no start of their own and their south side is open on the road), among rice paddies, the farm (a
    /// fence and a stone wall across the road, the low vault and the medium vault; beside it a storehouse whose flat
    /// roof is reached by its ledge, with the yari lying on it: the level's secret, GDD §10), the military post (a
    /// palisade with a gate on the road, three light warriors and a heavy one inside and an archer on a tower), the
    /// checkpoint N1_CP1 past the post, a fallen beam (slide) and a stone terrace (mantle) before the forest. The valley
    /// is flat between x = ±40; hills with trees close it on both sides. Ruta: the points the test walks (the free side
    /// of the road). Ruta_Secreta: from the road to the yari. Regenerating keeps the GUIDs.
    /// Menu: Tools → Warrior Woke → Construir Campos. Batch: -executeMethod WarriorWoke.EditorTools.CamposLevelBuilder.BuildBatch
    /// (it exits by itself). Then ForestLevelBuilder (it opens its south opening), StorySetup and MenuSetup.
    /// </summary>
    internal static partial class CamposLevelBuilder
    {
        private const string Tag = "[Campos]";
        public const string ScenePath = "Assets/Scenes/Campos.unity";
        public const string RootName = "Campos", RouteName = "Ruta", SecretRouteName = "Ruta_Secreta", PostName = "Puesto";
        public const string Checkpoint1Id = "N1_CP1", BridgeCheckpointId = "N1_CP_Puente";
        private const string ArtFolder = "Assets/Art/Campos";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string ForestMaterials = "Assets/Art/Forest/Materials";
        private const string ForestPrefabs = "Assets/Prefabs/Forest";
        private const string NavMeshPath = "Assets/Data/Navigation/Campos_NavMesh.asset";
        private const string MergedMeshFile = "Campos_Combinado.asset";   // in SceneryMerger.MeshFolder

        // Layout (m), world coordinates; north is +Z (toward the forest)
        public const float SouthZ = -200f, NorthZ = -62f, HalfWidth = 60f, ValleyHalfWidth = 40f, RoadHalfWidth = 5f;
        /// <summary>The valley's edge (P54): a line of rocks at the hills' foot, with the invisible solid on it.</summary>
        public const float EdgeHalfWidth = ValleyHalfWidth + 4f;
        /// <summary>Where the player may be (XZ), for the Bounds test (P54): from the settlement (z -200) to the forest (z -60), between the rocks at the hills' foot.</summary>
        public static readonly Vector2[] PlayArea =
            { new Vector2(-EdgeHalfWidth, SouthZ), new Vector2(EdgeHalfWidth, SouthZ), new Vector2(EdgeHalfWidth, -60f), new Vector2(-EdgeHalfWidth, -60f) };
        /// <summary>Where the road's walk begins (the first route point; the level's start is in the settlement since P53).</summary>
        public static readonly Vector3 StartPosition = new Vector3(0f, 1.2f, -194f);
        public static readonly Vector3 PostCenter = new Vector3(0f, 0f, -124f);
        /// <summary>Width (m) of the earth road; the forest's path starts this wide where it ends (z = NorthZ + 2).</summary>
        public const float RoadWidth = 6f;
        public const float PostHalfWidth = 14f, PostHalfDepth = 15f, GateHalfWidth = 4f, WallHeight = 3f;
        public static readonly Vector3 TowerPosition = new Vector3(-9f, 0f, -116f);
        public const float TowerHeight = 3f;
        public static readonly Vector3 StorehousePosition = new Vector3(15f, 0f, -172f);
        public const float StorehouseWidth = 6f, StorehouseHeight = 2.2f, StorehouseDepth = 5f;
        public const float Checkpoint1Z = -104f;

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Tools/Warrior Woke/Construir Campos")]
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
            foreach (string f in new[] { ArtFolder, MeshFolder, MaterialFolder, "Assets/Data/Navigation" }) Ensure(f);
            if (!LoadMaterials()) return false;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(RootName).transform;
            if (!LoadSettlement()) return false;
            BuildGround(root);
            _petals = new ForestMeshes.Builder(1);
            BuildPaddies(root);
            BuildLane(root);
            BuildRoute(root);
            BuildFarm(root);
            BuildPost(root);
            Scatter(root);
            BuildCountryside(root);
            BuildEntrance(root);
            BuildWarProps(root);
            Build(root, "Petalos", _petals, new[] { Materials["Petalo"] }, false);
            _petals = null;
            BuildBounds(root);
            BuildStartAndCheckpoint(root);
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            bool ok = BakeNavMesh(root);
            CameraBlockers.Add(root);   // after the NavMesh: the camera's colliders are not walked on
            // (2026-11-30) last: the still scenery drawn as a few large meshes (1430 renderers before)
            Debug.Log($"{Tag} Escenario combinado: {SceneryMerger.Merge(root, MergedMeshFile)}.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log(ok ? $"{Tag} Campos construidos en {ScenePath}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Height and materials ────────────────────────────────────────────────────

        /// <summary>
        /// Flat in the valley (|x| ≤ 40) and at the south end's start; hills rise toward the sides and the south edge, except
        /// on the road, which goes on flat to the settlement (P53).
        /// </summary>
        public static float Height(float x, float z)
        {
            // (2026-11-20, Axel: "en los campos de arroz se corta demasiado el camino, unifícalo") the valley is flat from the
            // settlement's bank on: no rise across the road at the south edge; the hills rise only on the sides, growing in over
            // the first 20 m so they meet the settlement's walls without a step
            float side = Mathf.Max(Mathf.Abs(x) - ValleyHalfWidth, 0f) * Mathf.SmoothStep(0f, 1f, (z - SouthZ) / 20f);
            float n = (Mathf.PerlinNoise(x * 0.05f + 13f, z * 0.05f + 41f) - 0.5f) * 3f;
            return side * 0.35f + n * Mathf.SmoothStep(0f, 1f, side / 8f);
        }

        private static bool LoadMaterials()
        {
            Materials.Clear();
            foreach (string name in new[] { "Suelo", "Sendero", "Madera", "MaderaOscura", "Piedra", "Tejado", "Agua" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{ForestMaterials}/{name}.mat");
                if (m == null) { Debug.LogError($"{Tag} Falta {ForestMaterials}/{name}.mat: construye el bosque primero."); return false; }
                Materials[name] = m;
            }
            Materials["Arrozal"] = Mat("Arrozal", new Color(0.36f, 0.43f, 0.20f), 0.55f);  // young rice over water, Olive Leaf
            Materials["Yeso"] = Mat("Yeso", new Color(0.78f, 0.75f, 0.68f), 0.1f);       // the storehouse's plaster
            Materials["Paja"] = Mat("Paja", new Color(0.52f, 0.44f, 0.26f), 0.05f);       // thatch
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

        // ─── Ground, road and paddies ────────────────────────────────────────────────

        private static void BuildGround(Transform root)
        {
            // from the settlement's edge (it lays its own ground south of it: no two grounds overlapping)
            float depth = NorthZ - SouthZ + 2f, centerZ = (SouthZ + NorthZ + 2f) * 0.5f;
            var go = new GameObject("Suelo") { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 0f, centerZ);
            Mesh mesh = ForestMeshes.HeightField(2f * HalfWidth + 10f, depth, 1f, (x, z) => Height(x, z + centerZ));
            mesh.name = "Campos_Suelo";
            mesh = SaveMesh(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Materials["Suelo"];
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            // One road from the settlement's bridge: it leaves the bridge's foot, bends onto the valley's axis and runs north
            var points = new List<Vector3>
            {
                new Vector3(AsentamientoLevelBuilder.BridgeX, 0f, AsentamientoLevelBuilder.NorthAbutmentZ1 - 0.5f), new Vector3(7f, 0f, SouthZ - 4f),
                new Vector3(2f, 0f, SouthZ - 0.5f), new Vector3(0f, 0f, SouthZ + 4f), new Vector3(0f, 0f, NorthZ + 2f),
            };
            var road = new GameObject("Camino");
            road.transform.SetParent(go.transform, false);
            road.transform.position = Vector3.zero;
            Mesh ribbon = ForestMeshes.Ribbon(points, RoadWidth, Height, 0.03f);
            ribbon.name = "Campos_Camino";
            road.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ribbon);
            var rr = road.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Materials["Sendero"];
            rr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ─── The route ──────────────────────────────────────────────────────────────

        /// <summary>
        /// The points the test walks along the lane, through the temple's gates (2026-11-23, Axel: "elimina todos los
        /// obstáculos colocados en el campo de arroz": the lane has no obstacles; its parkour is the bell tower's wall).
        /// </summary>
        private static void BuildRoute(Transform root)
        {
            Waypoints(root, RouteName, new[]
            {
                new Vector3(0f, 0f, -186f), new Vector3(0f, 0f, -152f), new Vector3(0f, 0f, -104f), new Vector3(0f, 0f, -70f),
            }, new[] { "Caminar", "Caminar", "Caminar", "Fin" });
        }

        private static void Waypoints(Transform root, string name, Vector3[] points, string[] actions = null)
        {
            var waypoints = new GameObject(name).transform;
            waypoints.SetParent(root, false);
            for (int i = 0; i < points.Length; i++)
            {
                var p = new GameObject(actions != null ? $"Punto_{i}_{actions[i]}" : $"Punto_{i}").transform;
                p.SetParent(waypoints, false);
                p.position = new Vector3(points[i].x, points[i].y > 0f ? points[i].y : Height(points[i].x, points[i].z), points[i].z);
            }
        }

        // ─── The farm and its storehouse (the secret) ────────────────────────────────

        private static void BuildFarm(Transform root)
        {
            var farm = new GameObject("Granja").transform;
            farm.SetParent(root, false);
            // The storehouse: a standard ledge (its flat roof is reached by climbing its front), dressed as a kura
            var kura = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.Ledge), farm);
            kura.name = "Almacen";
            kura.transform.SetPositionAndRotation(StorehousePosition, Quaternion.identity);
            ParkourObstaclePrefabs.SetBoxSize(kura, StorehouseWidth, StorehouseHeight, StorehouseDepth);
            foreach (MeshRenderer r in kura.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = Materials["Yeso"];
            // The yari on its roof (GDD §10: a secret route with a weapon)
            var yari = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponSetup.YariPickup);
            if (yari == null) Debug.LogError($"{Tag} Falta {WeaponSetup.YariPickup}: corre WeaponSetup primero.");
            else
            {
                var pick = (GameObject)PrefabUtility.InstantiatePrefab(yari, farm);
                pick.name = "Yari_Secreta";
                pick.transform.SetPositionAndRotation(StorehousePosition + new Vector3(0f, StorehouseHeight, StorehouseDepth * 0.5f), Quaternion.Euler(0f, 90f, 0f));
            }
            Waypoints(root, SecretRouteName, new[]
            {
                new Vector3(4f, 0f, StorehousePosition.z - 3f), new Vector3(StorehousePosition.x, 0f, StorehousePosition.z - 1.2f),
                StorehousePosition + new Vector3(0f, StorehouseHeight, StorehouseDepth * 0.5f),
            });
        }

        /// <summary>A solid box on Ground with a material (walls, buildings, the tower).</summary>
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

        public static void PlaceEnemy(Transform parent, string prefabPath, string name, Vector3 position, EnemyZone zone, Transform[] posts)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), parent);
            go.name = name;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f)); // facing the player who comes from the south
            var so = new SerializedObject(go.GetComponent<Enemy>());
            so.FindProperty("zone").objectReferenceValue = zone;
            SerializedProperty list = so.FindProperty("archerPosts");
            list.arraySize = posts != null ? posts.Length : 0;
            for (int i = 0; i < list.arraySize; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = posts[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─── Trees and rocks ─────────────────────────────────────────────────────────

        /// <summary>The forest's trees on the hills that close the valley. Seeded.</summary>
        private static void Scatter(Transform root)
        {
            var veg = new GameObject("Vegetacion").transform;
            veg.SetParent(root, false);
            GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}.prefab");
            var rng = new System.Random(52);
            float R() => (float)rng.NextDouble();
            int trees = 0;
            const float cell = 6f;
            for (float z = SouthZ - 2f; z < NorthZ; z += cell)
                for (float x = -HalfWidth; x < HalfWidth; x += cell)
                {
                    float px = x + (R() - 0.5f) * cell * 0.8f, pz = z + (R() - 0.5f) * cell * 0.8f;
                    if (Mathf.Abs(px) <= ValleyHalfWidth + 2f || pz < SouthZ + 3f) continue;   // the hills only, off the settlement's wall
                    bool near = Mathf.Abs(px) < ValleyHalfWidth + 10f;
                    string kind = near && R() < 0.4f ? "Arce_" + rng.Next(0, 3) : "Cedro_" + rng.Next(0, 3);
                    GameObject tree = Place(P(kind), veg, new Vector3(px, Height(px, pz) - 0.05f, pz), R() * 360f, 0.85f + R() * 0.35f);
                    // The hills are 40 m from the road: their shadows fall where nobody walks (~2 ms of shadows saved)
                    foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    trees++;
                }
            Debug.Log($"{Tag} {trees} árboles y arbustos.");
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

        // ─── Bounds, start, checkpoint and navigation ────────────────────────────────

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
            float midZ = (SouthZ + NorthZ) * 0.5f;
            // The sides: the lane's fences keep the player on it; these only close the valley behind the hills' trees
            Wall("Oeste", new Vector3(-EdgeHalfWidth, 4f, midZ), new Vector3(1f, 12f, NorthZ - SouthZ + 4f));
            Wall("Este", new Vector3(EdgeHalfWidth, 4f, midZ), new Vector3(1f, 12f, NorthZ - SouthZ + 4f));
            // South: open on the road to the settlement (P53); the settlement's road walls meet these
            float southSide = ValleyHalfWidth + 4f - AsentamientoLevelBuilder.RoadHalf;
            Wall("Sur_Oeste", new Vector3(-(AsentamientoLevelBuilder.RoadHalf + southSide * 0.5f), 4f, SouthZ), new Vector3(southSide, 12f, 1f));
            Wall("Sur_Este", new Vector3(AsentamientoLevelBuilder.RoadHalf + southSide * 0.5f, 4f, SouthZ), new Vector3(southSide, 12f, 1f));
            // North: the forest's south bound closes the sides of its opening; here, the valley's corners up to it
            float side = ValleyHalfWidth + 4f - ForestLevelBuilder.OpeningHalfWidth;
            Wall("Norte_Oeste", new Vector3(-(ForestLevelBuilder.OpeningHalfWidth + side * 0.5f), 4f, NorthZ + 1f), new Vector3(side, 12f, 1f));
            Wall("Norte_Este", new Vector3(ForestLevelBuilder.OpeningHalfWidth + side * 0.5f, 4f, NorthZ + 1f), new Vector3(side, 12f, 1f));

            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            fall.transform.position = new Vector3(0f, -10f, midZ);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(400f, 4f, 200f);
            fall.AddComponent<KillZone>();
        }

        private static void BuildStartAndCheckpoint(Transform root)
        {
            // (2026-11-28, Axel: "agrega un checkpoint al pasar el puente para entrar al arrozal") N1_CP_Puente, where the road
            // leaves the fallen bridge's foot: whoever dies in the fields starts past the river, not back in the town
            var bridgeCp = new GameObject(BridgeCheckpointId) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            bridgeCp.transform.SetParent(root, false);
            bridgeCp.transform.SetPositionAndRotation(new Vector3(6f, 0f, SouthZ + 2f), Quaternion.identity);
            var bridgeBox = bridgeCp.AddComponent<BoxCollider>();
            bridgeBox.isTrigger = true;
            bridgeBox.center = new Vector3(0f, 1.5f, 0f);
            bridgeBox.size = new Vector3(16f, 3f, 1f);
            bridgeCp.AddComponent<Checkpoint>().Id = BridgeCheckpointId;

            // N1_CP1, past the post: a trigger across the road (GDD §5.13: after a fight)
            var cp = new GameObject(Checkpoint1Id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            cp.transform.SetParent(root, false);
            cp.transform.SetPositionAndRotation(new Vector3(0f, 0f, Checkpoint1Z), Quaternion.identity);
            var box = cp.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0f);
            box.size = new Vector3(2f * RoadHalfWidth + 6f, 3f, 1f);
            cp.AddComponent<Checkpoint>().Id = Checkpoint1Id;
        }

        private static bool BakeNavMesh(Transform root)
        {
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 2f, (SouthZ + NorthZ) * 0.5f);
            surface.size = new Vector3(2f * ValleyHalfWidth + 8f, 30f, NorthZ - SouthZ + 4f);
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
