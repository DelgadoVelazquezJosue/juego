using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Capital.unity (decision P52, level 3 of the GDD, "La capital"): the walled capital, placed apart
    /// at x = 500 (the spec's layout, so no other level's geometry is near it). A scenery scene of the journey: no player,
    /// camera, sun nor post-processing. Along the street (x = 500, from the south wall at z = −12 to the courtyard) the
    /// town wall with its gate (z = 20), the houses, three encounters with growing strength (the old clan's troops), the
    /// checkpoint N3_CP1, and the courtyard of the castle: a walled arena with the Commander (BossArena, gate on its south
    /// side). (2026-11-29) The town is not at war: the old clan celebrates its victory, drunk, in the street, and the
    /// courtyard is held by the castle's guards. The escape: a ledge climbs onto the gatehouse roof, the roof runs east over
    /// the wall, and the drop takes the player to a postern into a field of white flowers where the Commander waits and the
    /// game ends with the family (CapitalFinale). Regenerating keeps the GUIDs.
    /// Menu: Tools → Warrior Woke → Construir Capital. Batch: -executeMethod WarriorWoke.EditorTools.CapitalLevelBuilder.BuildBatch
    /// (it exits by itself). It runs CampaignSetup first (its states and lines); then MenuSetup (the build settings).
    /// </summary>
    internal static partial class CapitalLevelBuilder
    {
        private const string Tag = "[Capital]";
        public const string ScenePath = "Assets/Scenes/Capital.unity";
        public const string RootName = "Capital", RouteName = "Ruta", EscapeName = "Huida", ExitName = "Salida_N3";
        public const string StartId = "N3_Inicio", Checkpoint1Id = "N3_CP1", Checkpoint2Id = "N3_CP2", Checkpoint3Id = "N3_CP3";
        public const string EscapeRouteName = "Ruta_Huida", SecretRouteName = "Ruta_Secreta";
        public const string FireGroupName = "Fuego", ArenaName = "Arena_Comandante", EncounterZonePrefix = "Zona_Encuentro";
        private const string ArtFolder = "Assets/Art/Capital";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string ForestMaterials = "Assets/Art/Forest/Materials";
        private const string ForestPrefabs = "Assets/Prefabs/Forest";
        private const string NavMeshPath = "Assets/Data/Navigation/Capital_NavMesh.asset";
        private const string MergedMeshFile = "Capital_Combinado.asset";   // in SceneryMerger.MeshFolder
        private const string CampaignFolder = "Assets/Data/Campaign";

        // Layout (m), world coordinates: the capital's street is at x = 500 (OriginX); north is +Z
        public const float OriginX = 500f;
        public const float SouthZ = -12f, NorthZ = 172f, WallHalfWidth = 40f, WallHeight = 6f, StreetHalfWidth = 2.1f;
        /// <summary>Where the player may be (XZ, roofs included), for the Bounds test (P54): inside the city walls.</summary>
        public static readonly Vector2[] PlayArea =
            {
                new Vector2(OriginX - WallHalfWidth, SouthZ), new Vector2(OriginX + WallHalfWidth, SouthZ),
                new Vector2(OriginX + WallHalfWidth, 96f), new Vector2(OriginX + 116f, 96f), new Vector2(OriginX + 116f, 164f), new Vector2(OriginX + WallHalfWidth, 164f),
                new Vector2(OriginX + WallHalfWidth, NorthZ), new Vector2(OriginX - WallHalfWidth, NorthZ),
            };
        public const float GateZ = 20f, GateHalfWidth = 4f;
        public static readonly float[] HouseZ = { 34f, 50f, 66f, 82f, 98f };
        public const float HouseX = 11f, HouseWidth = 8f, HouseDepth = 12f, HouseHeight = 4.5f;
        // (2026-11-17) N3_CP1 on the roof the street's climb reaches, N3_CP2 before the gate's beam, N3_CP3 north of the courtyard
        public const float Checkpoint1Z = 50f, Checkpoint2Z = 75f, Checkpoint3Z = 135f;
        // The street's parkour (2026-11-17, GDD §7, §9 and §20: harder than the village's): a burning barricade closes the
        // street at z 58; the way on is a stack of crates (mantle) at the west house of z 50, its front as a climbing wall
        // (from the crates, out of reach from the street), its roof, a broken eave and a 2.5 m jump to the archer's roof of
        // z 66, and the drop; then a fallen beam (slide) and an overturned cart (high vault, at a sprint) between the houses
        public const string ClimbHouseName = "Casa_Oeste_50", SecretHouseName = "Casa_Oeste_34";
        public const float ClimbBase = 1.3f, CrateDepth = 1.5f, CrateWidth = 3f, EaveZ = 57.5f, SecretEaveZ = 41f;
        public const float BarricadeZ0 = 58f, BarricadeZ1 = 60.5f, BarricadeHeight = 6f;
        public const float BeamZ = 77f, SlideClearance = 1.1f, CartZ = 86.5f, CartHeight = 1.1f;
        // The closed town: walls behind the street's houses and across the town north of them (the courtyard is the way)
        public const float PatioWallZ0 = 114f, PatioWallZ1 = 116f;
        public static readonly Vector3 StartPosition = new Vector3(OriginX, 1.2f, -4f);
        public static readonly Vector3 CourtyardCenter = new Vector3(OriginX, 0f, 124f);
        public const float ArenaHalf = 8f, ArenaGateHalfWidth = 2f, ArenaWallHeight = 5f;
        // The escape: the gatehouse's roof east of the courtyard, at the ledge's height (its standard rise)
        public const float RoofHeight = 2.2f, RoofZ0 = 118f, RoofZ1 = 140f, RoofX0 = OriginX + 12f, RoofX1 = OriginX + 22f;
        // (2026-11-17) the escape's last roof east of a 2.5 m gap, the exit past its drop, in a pocket closed from the town
        public const float StoreRoofX0 = OriginX + 24.5f, StoreRoofX1 = OriginX + 34f, FenceZ0 = 140f, FenceZ1 = 141.5f;
        public const float EscapeLedgeFace = RoofX0 - 1.25f;
        public const float ReturnLedgeZ = RoofZ0 + 1.5f;   // the ledge out of the gap, at its south end (off the jump's line)   // the gatehouse ledge's face (its pivot: the box runs east of it)
        public const float ExitX = OriginX + 37f, ExitZ = 129f;

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        /// <summary>The settlement's CC0 materials (SettlementMaterials), for the capital's dressing (2026-11-17).</summary>
        private static Dictionary<string, Material> _town;
        /// <summary>The castle's keep, north of the courtyard: the capital's landmark (2026-11-17).</summary>
        public static readonly Vector3 KeepPosition = new Vector3(OriginX, 0f, 152f);
        /// <summary>Depth (z) of the keep's stone base, and the half width of the walled square before the gate (P58).</summary>
        public const float KeepBaseDepth = 15f, ForecourtHalf = 14f;

        [MenuItem("Tools/Warrior Woke/Construir Capital")]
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
            _town = SettlementMaterials.Build();
            if (_town == null) return false;
            MetricBox.Reset();
            // The states and the lines this scene uses (CampaignSetup creates or updates them; the ids are kept)
            CampaignSetup.Build();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(RootName).transform;
            BuildGround(root);
            BuildStreet(root);
            BuildWalls(root);
            BuildHouses(root);
            BuildEncounters(root);
            BuildCourtyard(root);
            BuildEscape(root);
            BuildFinale(root);
            BuildParkour(root);
            BuildGates(root);
            BuildStartAndCheckpoint(root);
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
            // (2026-11-30) last: the still scenery drawn as a few large meshes (4409 renderers before)
            Debug.Log($"{Tag} Escenario combinado: {SceneryMerger.Merge(root, MergedMeshFile)}.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log(ok ? $"{Tag} Capital construida en {ScenePath}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Materials ───────────────────────────────────────────────────────────────

        private static bool LoadMaterials()
        {
            Materials.Clear();
            foreach (string name in new[] { "Suelo", "Sendero", "Madera", "MaderaOscura", "Piedra", "Tejado" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{ForestMaterials}/{name}.mat");
                if (m == null) { Debug.LogError($"{Tag} Falta {ForestMaterials}/{name}.mat: construye el bosque primero."); return false; }
                Materials[name] = m;
            }
            Materials["Muro"] = Mat("Muro", new Color(0.42f, 0.4f, 0.38f), 0.1f); // the town wall: pale stone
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

        // ─── Ground and street ───────────────────────────────────────────────────────

        /// <summary>The capital is level: a flat ground inside its walls (the walls rise on its edge).</summary>
        public static float Height(float x, float z) => 0f;

        private static void BuildGround(Transform root)
        {
            float width = 2f * WallHalfWidth + 10f, depth = NorthZ - SouthZ + 10f, centerZ = (SouthZ + NorthZ) * 0.5f;
            var go = new GameObject("Suelo") { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(OriginX, 0f, centerZ);
            Mesh mesh = ForestMeshes.HeightField(width, depth, 1f, (x, z) => Height(x, z + centerZ));
            mesh.name = "Capital_Suelo";
            mesh = SaveMesh(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Materials["Suelo"];
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void BuildStreet(Transform root)
        {
            var points = new List<Vector3> { new Vector3(OriginX, 0f, SouthZ + 2f), new Vector3(OriginX, 0f, 116f) };
            var road = new GameObject("Calle");
            road.transform.SetParent(root, false);
            Mesh ribbon = ForestMeshes.Ribbon(points, 2f * StreetHalfWidth, Height, 0.03f);
            ribbon.name = "Capital_Calle";
            road.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ribbon);
            var rr = road.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Materials["Sendero"];
            rr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ─── The walls and the gate ──────────────────────────────────────────────────

        /// <summary>The town wall: the long sides and the south end, and the wall across the street at the gate (an 8 m gap).</summary>
        private static void BuildWalls(Transform root)
        {
            var walls = new GameObject("Murallas").transform;
            walls.SetParent(root, false);
            float t = 1.5f, zMid = (SouthZ + NorthZ) * 0.5f, zLen = NorthZ - SouthZ;
            Block(walls, "Muro_Oeste", new Vector3(OriginX - WallHalfWidth, WallHeight * 0.5f, zMid), new Vector3(t, WallHeight, zLen), "Muro");
            // (2026-11-29) the east side leaves the postern's doorway onto the field of flowers (CapitalFinale)
            Block(walls, "Muro_Este", new Vector3(OriginX + WallHalfWidth, WallHeight * 0.5f, (SouthZ + PosternZ0) * 0.5f), new Vector3(t, WallHeight, PosternZ0 - SouthZ), "Muro");
            Block(walls, "Muro_Este_Norte", new Vector3(OriginX + WallHalfWidth, WallHeight * 0.5f, (PosternZ1 + NorthZ) * 0.5f), new Vector3(t, WallHeight, NorthZ - PosternZ1), "Muro");
            Block(walls, "Muro_Sur", new Vector3(OriginX, WallHeight * 0.5f, SouthZ), new Vector3(2f * WallHalfWidth, WallHeight, t), "Muro");
            Block(walls, "Muro_Norte", new Vector3(OriginX, WallHeight * 0.5f, NorthZ), new Vector3(2f * WallHalfWidth, WallHeight, t), "Muro");
            // The gate: the wall across the street, with the gap in its middle
            float side = WallHalfWidth - GateHalfWidth, sideX = GateHalfWidth + side * 0.5f;
            Block(walls, "Puerta_Oeste", new Vector3(OriginX - sideX, WallHeight * 0.5f, GateZ), new Vector3(side, WallHeight, t), "Muro");
            Block(walls, "Puerta_Este", new Vector3(OriginX + sideX, WallHeight * 0.5f, GateZ), new Vector3(side, WallHeight, t), "Muro");
        }

        /// <summary>A solid box on Ground with a material (walls, houses, the gatehouse roof).</summary>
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

        // ─── Houses and fires ────────────────────────────────────────────────────────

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
                        // A base as high as the crates, and its front a standard climbing wall over it (BuildParkour)
                        Block(houses, name, new Vector3(OriginX + s * HouseX, ClimbBase * 0.5f, z), new Vector3(HouseWidth, ClimbBase, HouseDepth), "MaderaOscura");
                        var wall = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.ClimbWall), houses);
                        wall.name = name + "_Muro";
                        wall.transform.SetPositionAndRotation(new Vector3(OriginX - (HouseX - HouseWidth * 0.5f), ClimbBase, z), Quaternion.Euler(0f, -90f, 0f));
                        ParkourObstaclePrefabs.SetBoxSize(wall, HouseDepth, HouseHeight - ClimbBase, HouseWidth);
                        continue;
                    }
                    Block(houses, name, new Vector3(OriginX + s * HouseX, HouseHeight * 0.5f, z), new Vector3(HouseWidth, HouseHeight, HouseDepth), "MaderaOscura");
                }
            // The gatehouse: its roof is the escape's walkway (BuildEscape); its wall faces the courtyard
            Block(houses, "Puerta_Castillo", new Vector3((RoofX0 + RoofX1) * 0.5f, RoofHeight * 0.5f, (RoofZ0 + RoofZ1) * 0.5f),
                  new Vector3(RoofX1 - RoofX0, RoofHeight, RoofZ1 - RoofZ0), "Tejado");
        }

        // ─── The capital's look (2026-11-17) ─────────────────────────────────────────

        /// <summary>
        /// The capital dressed as a castle town with the settlement's CC0 materials (as level 2 since 2026-11-17), without
        /// changing the route: the town wall and the courtyard's walls in stone under plaster and a coping of tiles, a gate
        /// tower over the town gate, the street's houses in plaster and wood with eaves over the street and gabled roofs (the
        /// two with archers keep a flat roof), more houses behind them, and the castle's keep north of the courtyard. The
        /// solid blocks keep their colliders under the textured boxes; only the keep's base is solid among the new pieces.
        /// </summary>
        private static void BuildDressing(Transform root)
        {
            var look = new GameObject("Aspecto").transform;
            look.SetParent(root, false);
            var rng = new System.Random(317);
            float R() => (float)rng.NextDouble();
            GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, string material, Quaternion? rotation = null, bool collider = false, bool shadows = true) =>
                TownDressing.Part(_town, parent, name, center, size, material, rotation, collider, shadows);

            // The town wall and the gate's two stretches: stone below, plaster above, tiles on top
            Transform walls = root.Find("Murallas");
            foreach (string wall in new[] { "Muro_Oeste", "Muro_Este", "Muro_Este_Norte", "Muro_Sur", "Muro_Norte", "Puerta_Oeste", "Puerta_Este" })
                TownDressing.Wall(_town, walls.Find(wall), 0.55f);
            // The gate tower: pillars at the gap, a beam, and a small house with its roof over them
            var tower = new GameObject("Torre_Puerta").transform;
            tower.SetParent(look, false);
            for (int s = -1; s <= 1; s += 2)
                Part(tower, $"Pilar_{s}", new Vector3(OriginX + s * (GateHalfWidth + 0.35f), WallHeight * 0.5f, GateZ), new Vector3(0.7f, WallHeight, 0.9f), "Vigas");
            Part(tower, "Dintel", new Vector3(OriginX, WallHeight + 0.3f, GateZ), new Vector3(2f * GateHalfWidth + 3f, 0.6f, 1.2f), "Vigas");
            Part(tower, "Cuerpo", new Vector3(OriginX, WallHeight + 1.85f, GateZ), new Vector3(2f * GateHalfWidth + 4f, 2.5f, 3.6f), "Yeso");
            for (float x = -GateHalfWidth - 1.5f; x <= GateHalfWidth + 1.51f; x += 2f)
                Part(tower, $"Poste_{x:F0}", new Vector3(OriginX + x, WallHeight + 1.85f, GateZ - 1.82f), new Vector3(0.22f, 2.5f, 0.12f), "Vigas");
            TownDressing.GableRoof(_town, tower, "Tejado", new Vector3(OriginX, WallHeight + 3.1f, GateZ), 3.6f, 2f * GateHalfWidth + 4f, 90f);

            // The street's houses: plaster with posts and a beam, an eave of tiles over the street, a gabled roof (the archers'
            // two keep their flat roofs, with a low rim of tiles)
            Transform houses = root.Find("Casas");
            foreach (float z in HouseZ)
                foreach (int s in new[] { -1, 1 })
                {
                    Transform block = houses.Find($"Casa_{(s < 0 ? "Oeste" : "Este")}_{z:0}");
                    TownDressing.Skin(_town, block, R() < 0.7f ? "Yeso" : "MaderaVieja");
                    bool climbed = block != null && block.name == ClimbHouseName;
                    if (climbed) TownDressing.SkinObstacle(_town, houses.Find(ClimbHouseName + "_Muro")?.gameObject, "MaderaVieja");
                    var house = new GameObject($"Fachada_{(s < 0 ? "Oeste" : "Este")}_{z:0}").transform;
                    house.SetParent(look, false);
                    float cx = OriginX + s * HouseX, front = OriginX + s * (HouseX - HouseWidth * 0.5f - 0.1f);
                    if (!climbed)   // the climbing wall keeps its face clear
                    {
                        for (int i = 0; i < 4; i++)
                            Part(house, $"Poste_{i}", new Vector3(front, HouseHeight * 0.5f, z - HouseDepth * 0.5f + 0.2f + i * (HouseDepth - 0.4f) / 3f), new Vector3(0.3f, HouseHeight, 0.3f), "Vigas");
                        Part(house, "Viga", new Vector3(front, 3.3f, z), new Vector3(0.3f, 0.3f, HouseDepth), "Vigas");
                        // Above the follow camera's height (it passes under it beside the houses)
                        Part(house, "Alero", new Vector3(front - s * 0.4f, 3.6f, z), new Vector3(0.9f, 0.12f, HouseDepth + 0.4f), "Tejas", Quaternion.Euler(0f, 0f, s * 18f));
                    }
                    // Flat roofs where they are walked or fought on: the archers', the climbed one and the secret's (2026-11-17)
                    bool archer = (s < 0 && Mathf.Approximately(z, 66f)) || (s > 0 && Mathf.Approximately(z, 98f)) || climbed ||
                                  (block != null && block.name == SecretHouseName);
                    if (archer)
                        foreach (int e in new[] { -1, 1 })
                            Part(house, $"Borde_{e}", new Vector3(cx, HouseHeight + 0.15f, z + e * (HouseDepth * 0.5f - 0.15f)), new Vector3(HouseWidth, 0.3f, 0.3f), "Tejas");
                    else
                        TownDressing.GableRoof(_town, house, "Tejado", new Vector3(cx, HouseHeight, z), HouseWidth, HouseDepth);
                }
            TownDressing.Skin(_town, houses.Find("Puerta_Castillo"), "Piedra");
            Transform gatehouse = houses.Find("Puerta_Castillo");
            if (gatehouse != null)
                Part(look, "Puerta_Castillo_Cubierta", gatehouse.position + Vector3.up * (RoofHeight * 0.5f + 0.005f), new Vector3(RoofX1 - RoofX0, 0.03f, RoofZ1 - RoofZ0), "MaderaVieja");
            TownDressing.SkinObstacle(_town, root.Find($"{EscapeName}/Repisa_Puerta")?.gameObject, "Piedra");

            // The courtyard's walls, like the town wall
            Transform arena = root.Find(CourtyardName);
            foreach (string wall in new[] { "Muro_Sur_Izq", "Muro_Sur_Der", "Muro_Norte_Izq", "Muro_Norte_Der", "Muro_Oeste", "Muro_Este" })
                TownDressing.Wall(_town, arena.Find(wall), 0.5f, 4f);
            // The closing walls (2026-11-17) like the town wall, the barricade charred, the escape's roofs and fence
            Transform parkour = root.Find("Parkour");
            foreach (string wall in new[] { "Muro_Trasero_Oeste", "Muro_Trasero_Este", "Muro_Callejon", "Muro_Patio_Oeste", "Muro_Patio_Este", "Muro_Puerta_Sur",
                                            "Masugata_Oeste", "Masugata_Este", "Patio_Interior_Oeste", "Patio_Interior_Este" })
                TownDressing.Wall(_town, parkour.Find(wall), 0.5f, 4f);
            foreach ((string name, string material) in new[]
                     {
                         ("Tejado_Almacen", "MaderaVieja"), ("Alero_Roto", "Tejas"), ("Alero_Secreto", "Tejas"),
                     })
                TownDressing.Skin(_town, parkour.Find(name), material);
            // (the raid's props need the settlement's derived materials too: iron, ceramic...)
            if (WarProps.UseSettlementMaterials())
            {
                // (2026-11-29) the street's block is the festival's stage, not a barricade of war (BuildCelebration)
                TownDressing.WarBarricade(_town, parkour.Find("Cerca_Salida"), 2, -1f);
                BuildCelebration(root);
            }
            foreach (string name in new[] { "Cajas", "Carro_Volcado", "Repisa_Retorno" })
                TownDressing.SkinObstacle(_town, parkour.Find(name)?.gameObject, name == "Repisa_Retorno" ? "Carbon" : "MaderaVieja");

            // More houses behind the street's, in two bands on each side (the town is alive: none burnt)
            int n = 0;
            for (int s = -1; s <= 1; s += 2)
                foreach (float bx in new[] { 20.5f, 30f })
                    for (float z = GateZ + 8f; z < 108f; z += 10f)
                    {
                        if (R() < 0.12f) continue;   // a garden
                        AsentamientoLevelBuilder.House(look, $"Casa_Fondo_{n++}", new Vector3(OriginX + s * bx, 0f, z + 4f), 6f, 8.5f, Mathf.Round((4f + R() * 2.5f) * 2f) * 0.5f,
                                                       R() < 0.6f ? "Yeso" : "MaderaVieja", false, false, R() < 0.5f, _town);
                    }

            // The keep: a stone base with sloping sides and three white storeys under skirts of tiles, a gabled roof on top
            var keep = new GameObject("Torre_Castillo").transform;
            keep.SetParent(look, false);
            Vector3 k = KeepPosition;
            Part(keep, "Base", k + new Vector3(0f, 2.5f, 0f), new Vector3(18f, 5f, 15f), "Piedra", collider: true);
            for (int i = 0; i < 4; i++)
                Part(keep, $"Talud_{i}", k + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 2.2f, (i % 2 == 0 ? 7.5f : 9f) + 0.6f), new Vector3(i % 2 == 0 ? 18.5f : 15.5f, 5f, 1.6f), "Piedra",
                     Quaternion.Euler(0f, i * 90f, 0f) * Quaternion.Euler(-14f, 0f, 0f));
            float y = 5f;
            float[] sides = { 12f, 9f, 6.5f }, heights = { 4.2f, 3.6f, 3.2f };
            for (int i = 0; i < sides.Length; i++)
            {
                Part(keep, $"Piso_{i}", k + new Vector3(0f, y + heights[i] * 0.5f, 0f), new Vector3(sides[i], heights[i], sides[i] * 0.8f), "Yeso");
                Part(keep, $"Piso_{i}_Banda", k + new Vector3(0f, y + heights[i] - 0.35f, 0f), new Vector3(sides[i] + 0.1f, 0.5f, sides[i] * 0.8f + 0.1f), "Vigas");
                if (i < sides.Length - 1) TownDressing.Skirts(_town, keep, $"Faldon_{i}", k + new Vector3(0f, y + heights[i] - 0.1f, 0f), sides[i] * 0.9f, 1.8f, i == 0);
                y += heights[i];
            }
            TownDressing.GableRoof(_town, keep, "Tejado", k + new Vector3(0f, y, 0f), sides[2] * 0.8f + 0.6f, sides[2] + 0.6f, 90f, 32f, 1.2f);   // its ridge along x

            BuildNight(root, look);
            BuildRain(root);
        }

        /// <summary>Path of the capital's night volume profile (bloom on, for the torches and the fire).</summary>
        public const string NightProfilePath = ArtFolder + "/Noche_Volumen.asset";

        /// <summary>
        /// The capital's night (GDD §22, 2026-11-17): torches at the town gate, along the street on the houses' fronts
        /// (one per house, alternating sides) and in the courtyard's corners, and a volume of the scene that turns the bloom on
        /// (the game's profile keeps it off by day: FeedbackSetup). <see cref="TorchCount"/> point lights, no shadows.
        /// </summary>
        /// <summary>The capital's torches: four at the town gate, one on each house of the street, four in the courtyard.</summary>
        public static int TorchCount => 4 + HouseZ.Length + 4;

        private static void BuildNight(Transform root, Transform look)
        {
            var torches = new GameObject("Antorchas").transform;
            torches.SetParent(look, false);
            int n = 0;
            for (int s = -1; s <= 1; s += 2)
                foreach (int face in new[] { -1, 1 })   // outside the gate and inside it
                    TownDressing.Torch(_town, torches, $"Antorcha_{n++}", new Vector3(OriginX + s * (GateHalfWidth + 1.2f), 3f, GateZ + face * 1.0f),
                                       new Vector3(0f, 0f, face));
            for (int i = 0; i < HouseZ.Length; i++)   // on the houses' street fronts (a torch off a wall floated)
            {
                int s = i % 2 == 0 ? -1 : 1;
                TownDressing.Torch(_town, torches, $"Antorcha_{n++}", new Vector3(OriginX + s * (HouseX - HouseWidth * 0.5f - 0.3f), 2.5f, HouseZ[i]), new Vector3(-s, 0f, 0f));
            }
            float c = ArenaHalf - 0.6f;
            foreach ((float x, float z) in new[] { (-c, -c), (c, -c), (-c, c), (c, c) })
                TownDressing.Torch(_town, torches, $"Antorcha_{n++}", CourtyardCenter + new Vector3(x, 3.2f, z), new Vector3(-Mathf.Sign(x), 0f, -Mathf.Sign(z)).normalized, 8f, 2f);

            // The night volume: the bloom tuned in FeedbackSetup, on
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(NightProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, NightProfilePath);
            }
            // The components are sub-assets of the profile (FeedbackSetup.Add). (2026-11-30) its Bloom is kept and set again:
            // rebuilt each time, it changed the file's ids for nothing; anything else in it is removed
            profile.TryGet(out Bloom bloom);
            foreach (Object sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(NightProfilePath))
                if (sub != bloom) Object.DestroyImmediate(sub, true);
            profile.components.RemoveAll(c => c == null || c != bloom);
            if (bloom == null)
            {
                bloom = profile.Add<Bloom>(false);
                bloom.name = nameof(Bloom);
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.active = true;
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.65f);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(5);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            var volumeGo = new GameObject("Volumen_Noche");
            volumeGo.transform.SetParent(root, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f;
            volume.sharedProfile = profile;
        }

        /// <summary>The rain's drops: how many fall each second and how many are alive at most (about 0.8 s each).</summary>
        public const float RainRate = 2400f;
        public const int RainMax = 2600;

        /// <summary>
        /// Rain over the capital at night (2026-11-17, GDD §22: rain is in the ambience and no level had it): thin streaks
        /// from a 36 x 36 m box 12 m above the camera (RainFollow), bent a little by the wind, and the rain's sound
        /// (Lluvia.wav, synth_music.py) heard everywhere in the level.
        /// </summary>
        private static void BuildRain(Transform root)
        {
            var go = new GameObject("Lluvia");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(new Vector3(OriginX, 12f, SouthZ), Quaternion.Euler(90f, 0f, 0f));   // its +Z falls
            go.AddComponent<RainFollow>();
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 2f;
            main.maxParticles = RainMax;
            main.startLifetime = 0.8f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
            main.startColor = new Color(0.72f, 0.78f, 0.9f, 0.32f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = RainRate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 36f, 0.1f);
            var wind = ps.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
            wind.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            wind.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1f;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            if (r.sharedMaterial == null) Debug.LogError($"{Tag} Falta Impact_Additive.mat: aplica ImpactEffectsSetup.");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var sound = go.AddComponent<AudioSource>();
            sound.clip = CampaignSetup.Clip("Lluvia");
            sound.loop = true;
            sound.playOnAwake = true;
            sound.volume = 0.3f;
            sound.spatialBlend = 0f;
            ps.Play();
        }

        // ─── The encounters ─────────────────────────────────────────────────────────

        /// <summary>
        /// Three encounters with growing strength (GDD §20): two light troops of the old clan; two light and an archer on
        /// a house's roof; a heavy, a light and an archer on another roof.
        /// </summary>
        private static void BuildEncounters(Transform root)
        {
            var encounters = new GameObject("Encuentros").transform;
            encounters.SetParent(root, false);
            // The difficulty rises over the village's (GDD §7, §10 and §20; 2026-11-17: the capital copied level 2's three
            // encounters): each encounter one enemy more, a heavy archer on the first roof and a fourth at the castle's gate
            var zone1 = Zone(encounters, $"{EncounterZonePrefix}_1", new Vector3(OriginX, 0f, 40f));
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_1A", new Vector3(OriginX - 2.5f, 0f, 36f), zone1, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_1B", new Vector3(OriginX + 2.5f, 0f, 44f), zone1, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyPrefab, "Pesado_1", new Vector3(OriginX, 0f, 46f), zone1, null);

            var zone2 = Zone(encounters, $"{EncounterZonePrefix}_2", new Vector3(OriginX, 0f, 72f));
            var roof2 = new GameObject("Puesto_Arquero_2").transform;
            roof2.SetParent(encounters, false);
            // (2026-11-29, Axel: "el arquero pesado no dispara") at the roof's street edge: from its middle the roof's own
            // edge stood between its bow and the street, so it never had a clear shot
            roof2.position = new Vector3(OriginX - (HouseX - HouseWidth * 0.5f - 0.9f), HouseHeight, 66f);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_2A", new Vector3(OriginX - 2f, 0f, 68f), zone2, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_2B", new Vector3(OriginX + 2.5f, 0f, 74f), zone2, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_2C", new Vector3(OriginX - 2.5f, 0f, 70f), zone2, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyArcherPrefab, "Arquero_2", roof2.position, zone2, new[] { roof2 });

            var zone3 = Zone(encounters, $"{EncounterZonePrefix}_3", new Vector3(OriginX, 0f, 96f));
            // (2026-11-28, Axel: "todo arquero debe poder alcanzarse") the second roof's archer is reached by the street's
            // parkour; the third stands on a wooden stand against its house, a climbing wall the player goes up
            Transform roof3 = TownDressing.ArcherStand(_town, encounters, "Torre_Arquero_3", new Vector3(OriginX + HouseX - HouseWidth * 0.5f - 3f, 0f, 98f), Vector3.left, 3f);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyPrefab, "Pesado_3", new Vector3(OriginX - 1f, 0f, 92f), zone3, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_3", new Vector3(OriginX + 3f, 0f, 100f), zone3, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.ArcherPrefab, "Arquero_3", roof3.position, zone3, new[] { roof3 });
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_3B", new Vector3(OriginX + 2f, 0f, 90f), zone3, null);

            // The castle's gate guard, before the courtyard
            var zone4 = Zone(encounters, $"{EncounterZonePrefix}_4", new Vector3(OriginX, 0f, 107f));
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.HeavyPrefab, "Pesado_4", new Vector3(OriginX, 0f, 111f), zone4, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_4A", new Vector3(OriginX - 2.5f, 0f, 108f), zone4, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_4B", new Vector3(OriginX + 2.5f, 0f, 108f), zone4, null);

            // The fifth (2026-11-17): two of the castle's guards north of the courtyard, between the Commander and the escape
            var zone5 = Zone(encounters, $"{EncounterZonePrefix}_5", new Vector3(OriginX - 4f, 0f, 138f));
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_5A", new Vector3(OriginX - 4f, 0f, 137f), zone5, null);
            CamposLevelBuilder.PlaceEnemy(encounters, EnemySetup.LightPrefab, "Ligero_5B", new Vector3(OriginX + 2f, 0f, 139f), zone5, null);
        }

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

        // ─── The courtyard: the Commander's arena ───────────────────────────────────

        /// <summary>The courtyard's group (2026-11-29: the castle's guards; the Commander's arena is the field's, ArenaName).</summary>
        public const string CourtyardName = "Patio_Castillo";

        /// <summary>
        /// The castle's courtyard: a walled square (open to the street on its south side) held by three of the castle's
        /// guards; its north doorway lets the player on once they fall (an EncounterGate).
        /// </summary>
        private static void BuildCourtyard(Transform root)
        {
            var arena = new GameObject(CourtyardName).transform;
            arena.SetParent(root, false);
            arena.position = CourtyardCenter;
            float half = ArenaHalf, h = ArenaWallHeight, t = 0.5f, side = half - ArenaGateHalfWidth;
            Block(arena, "Muro_Sur_Izq", new Vector3(CourtyardCenter.x - half + side * 0.5f, h * 0.5f, CourtyardCenter.z - half), new Vector3(side, h, t), "Piedra");
            Block(arena, "Muro_Sur_Der", new Vector3(CourtyardCenter.x + half - side * 0.5f, h * 0.5f, CourtyardCenter.z - half), new Vector3(side, h, t), "Piedra");
            Block(arena, "Muro_Norte_Izq", new Vector3(CourtyardCenter.x - half + side * 0.5f, h * 0.5f, CourtyardCenter.z + half), new Vector3(side + t, h, t), "Piedra");
            Block(arena, "Muro_Norte_Der", new Vector3(CourtyardCenter.x + half - side * 0.5f, h * 0.5f, CourtyardCenter.z + half), new Vector3(side + t, h, t), "Piedra");
            // Its north doorway, the only way to the escape: held by the castle's guards (2026-11-29: the Commander waits in
            // the field of flowers), it lets the player through once they fall
            var seal = new GameObject("Sello_Norte").transform;
            seal.SetParent(arena, false);
            seal.position = Vector3.zero;
            GameObject north = Block(seal, "Puerta_Norte", new Vector3(CourtyardCenter.x, h * 0.5f, CourtyardCenter.z + half), new Vector3(2f * ArenaGateHalfWidth, h, t), "Madera");
            Block(arena, "Muro_Oeste", new Vector3(CourtyardCenter.x - half, h * 0.5f, CourtyardCenter.z), new Vector3(t, h, 2f * half), "Piedra");
            Block(arena, "Muro_Este", new Vector3(CourtyardCenter.x + half, h * 0.5f, CourtyardCenter.z), new Vector3(t, h, 2f * half), "Piedra");

            var zoneGo = new GameObject("Zona") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(arena, false);
            var zoneBox = zoneGo.AddComponent<BoxCollider>();
            zoneBox.isTrigger = true;
            zoneBox.size = new Vector3(2f * half - 1f, 4f, 2f * half - 1f);
            zoneBox.center = new Vector3(0f, 2f, 0f);
            var zone = zoneGo.AddComponent<EnemyZone>();

            // The castle's guards, sober, turned toward the gate (PlaceEnemy turns them toward the south)
            CamposLevelBuilder.PlaceEnemy(arena, EnemySetup.HeavyPrefab, "Pesado_6", CourtyardCenter + new Vector3(0f, 0f, 3f), zone, null);
            CamposLevelBuilder.PlaceEnemy(arena, EnemySetup.LightPrefab, "Ligero_6A", CourtyardCenter + new Vector3(-3f, 0f, 1f), zone, null);
            CamposLevelBuilder.PlaceEnemy(arena, EnemySetup.LightPrefab, "Ligero_6B", CourtyardCenter + new Vector3(3f, 0f, 1f), zone, null);
            LevelEdges.Gate(arena, "Salida_Patio", arena.GetComponentsInChildren<Enemy>(), new[] { north },
                            CourtyardCenter + new Vector3(0f, 1.5f, half - 2f), new Vector3(2f * ArenaGateHalfWidth + 2f, 3f, 3f));
        }

        // ─── The escape over the gatehouse ───────────────────────────────────────────

        /// <summary>
        /// The escape: a ledge at the courtyard's east side climbs onto the gatehouse's roof (its top at the roof's height),
        /// the roof runs east over the wall, and the drop at its end (2.2 m, not lethal) lands where the exit waits, with
        /// the family.
        /// </summary>
        private static void BuildEscape(Transform root)
        {
            var escape = new GameObject(EscapeName).transform;
            escape.SetParent(root, false);
            // The ledge faces west (the corridor east of the courtyard); rotated so its forward is +X
            float depth = 2.5f, width = RoofZ1 - RoofZ0;
            var ledge = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.Ledge), escape);
            ledge.name = "Repisa_Puerta";
            // Its pivot is its face (2026-11-17: not its centre, as this said): the face at x 510.75, the top to 513.25
            ledge.transform.SetPositionAndRotation(new Vector3(EscapeLedgeFace, 0f, (RoofZ0 + RoofZ1) * 0.5f), Quaternion.Euler(0f, 90f, 0f));
            ParkourObstaclePrefabs.SetBoxSize(ledge, width, RoofHeight, depth);
            foreach (MeshRenderer r in ledge.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = Materials["Madera"];
            // (2026-11-29) past the drop, N3_CP4 and the postern onto the field (CapitalFinale); the exit is beside the family
        }

        // ─── Start, checkpoint and the route ─────────────────────────────────────────

        private static void BuildStartAndCheckpoint(Transform root)
        {
            var start = new GameObject(StartId).AddComponent<ChapterStart>();
            start.Id = StartId;
            start.transform.SetParent(root, false);
            start.transform.SetPositionAndRotation(StartPosition, Quaternion.identity);

            foreach ((string id, Vector3 at, float width) in new[]
                     {
                         (Checkpoint1Id, new Vector3(OriginX - HouseX, HouseHeight, Checkpoint1Z), HouseWidth), (Checkpoint2Id, new Vector3(OriginX, 0f, Checkpoint2Z), 14f),
                         (Checkpoint3Id, new Vector3(OriginX, 0f, Checkpoint3Z), 16f),
                     })
            {
                var cp = new GameObject(id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                cp.transform.SetParent(root, false);
                cp.transform.SetPositionAndRotation(at, Quaternion.identity);
                var box = cp.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, 1.5f, 0f);
                box.size = new Vector3(width, 3f, 1f);
                cp.AddComponent<Checkpoint>().Id = id;
            }

            // The routes the test plays stretch by stretch with the keys (2026-11-17): each point names how its stretch is
            // played (Calle, Tejado and Bajada are walked)
            Route(root, RouteName, RoutePoints);
            Route(root, EscapeRouteName, EscapePoints);
            Route(root, SecretRouteName, SecretPoints);
        }

        /// <summary>The street, from the start to the courtyard's gate.</summary>
        public static readonly (Vector3 point, string action)[] RoutePoints =
        {
            (new Vector3(OriginX + 1.2f, 0f, StartPosition.z), "Calle"),
            (new Vector3(OriginX + 1.2f, 0f, Checkpoint1Z), "Mantle"),
            (new Vector3(OriginX - 6.3f, ClimbBase, Checkpoint1Z), "Escalada"),
            (new Vector3(OriginX - 10f, HouseHeight, Checkpoint1Z), "Salto"),
            (new Vector3(OriginX - 10f, HouseHeight, 64f), "Bajada"),
            (new Vector3(OriginX - 3f, 0f, 64f), "Calle"),
            (new Vector3(OriginX, 0f, 71f), "Calle"),
            (new Vector3(OriginX, 0f, 81.5f), "VaultAlto"),
            (new Vector3(OriginX, 0f, 92f), "Calle"),
            (new Vector3(OriginX, 0f, 112f), "Fin"),
        };

        /// <summary>The escape, from the courtyard's north gate over the gatehouse and the jump to the store's roof.</summary>
        public static readonly (Vector3 point, string action)[] EscapePoints =
        {
            (new Vector3(OriginX, 0f, 133f), "Calle"),
            (new Vector3(OriginX + 9.5f, 0f, 137f), "Calle"),
            (new Vector3(OriginX + 9.5f, 0f, ExitZ), "Cornisa"),
            (new Vector3(OriginX + 14.5f, RoofHeight, ExitZ), "Salto"),
            (new Vector3(OriginX + 27f, RoofHeight, ExitZ), "Tejado"),
            (new Vector3(OriginX + 31f, RoofHeight, ExitZ), "Fin"),
        };

        /// <summary>The secret: from the climbed roof, a sprinting jump south onto the next roof, where the yari is.</summary>
        public static readonly (Vector3 point, string action)[] SecretPoints =
        {
            (new Vector3(OriginX - HouseX, HouseHeight, 54f), "Salto"),
            (new Vector3(OriginX - HouseX, HouseHeight, 33f), "Fin"),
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

        // ─── The street's parkour, the closed town and the secret (2026-11-17) ──────────

        /// <summary>
        /// What makes level 3 the hardest (GDD §7, §9, §10 and §20; the audit of 2026-11-17 found one optional ledge, and
        /// the street, the Commander and the exit could all be walked around): walls behind the street's houses and across
        /// the town north of them; the barricade with the crates, the climbing wall, the eave and the jump between roofs over
        /// it; the beam and the cart; the escape's pocket with its gap and the ledge back out of it; the secret's eave and
        /// the yari; and the hints of the new moves.
        /// </summary>
        private static void BuildParkour(Transform root)
        {
            var parkour = new GameObject("Parkour").transform;
            parkour.SetParent(root, false);
            float front = HouseX - HouseWidth * 0.5f, back = HouseX + HouseWidth * 0.5f, h = WallHeight;
            void Wall(string name, float x0, float x1, float z0, float z1, float height, string material = "Muro") =>
                Block(parkour, name, new Vector3(OriginX + (x0 + x1) * 0.5f, height * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, height, z1 - z0), material);

            // The closed town: behind the street's houses from the gate to the courtyard's wall, the alley that would let a
            // jump skip the beam and the cart, and across the town on both sides of the courtyard
            Wall("Muro_Trasero_Oeste", -back - 1f, -back, GateZ, PatioWallZ1, h);
            Wall("Muro_Trasero_Este", back, back + 1f, GateZ, PatioWallZ1, h);
            Wall("Muro_Callejon", -back, -front, HouseZ[2] + HouseDepth * 0.5f, HouseZ[3] - HouseDepth * 0.5f, h);
            Wall("Muro_Patio_Oeste", -WallHalfWidth, -ArenaHalf + 0.25f, PatioWallZ0, PatioWallZ1, h);
            Wall("Muro_Patio_Este", ArenaHalf - 0.25f, WallHalfWidth, PatioWallZ0, PatioWallZ1, h);

            // The barricade across the street and the east alley (its west end meets the house of z 66: the west alley is a
            // pit under the jump, open to the street south of it)
            Wall("Barricada", -front - 0.5f, back + 0.5f, BarricadeZ0, BarricadeZ1, BarricadeHeight, "MaderaOscura");
            // The crates against the climbed house (a standard mantle, its face toward the street)
            var crates = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.Mantle), parkour);
            crates.name = "Cajas";
            crates.transform.SetPositionAndRotation(new Vector3(OriginX - front + CrateDepth, 0f, Checkpoint1Z), Quaternion.Euler(0f, -90f, 0f));
            ParkourObstaclePrefabs.SetBoxSize(crates, CrateWidth, ClimbBase, CrateDepth);
            // The climbed roof's broken eave north (the jump to the archer's roof: 2.5 m) and the secret roof's south (3 m)
            float climbedNorth = Checkpoint1Z + HouseDepth * 0.5f, secretNorth = HouseZ[0] + HouseDepth * 0.5f;
            Wall("Alero_Roto", -back, -front, climbedNorth, EaveZ, 0.6f, "Tejado");
            parkour.Find("Alero_Roto").position += Vector3.up * (HouseHeight - 0.6f);
            Wall("Alero_Secreto", -back, -front, secretNorth, SecretEaveZ, 0.6f, "Tejado");
            parkour.Find("Alero_Secreto").position += Vector3.up * (HouseHeight - 0.6f);

            // The overturned cart (a standard high vault: only at a sprint), from house to house. (2026-11-29, Axel: "quita las
            // vigas innecesarias") the fallen beam to slide under, before it, is gone
            var cart = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.HighVault), parkour);
            cart.name = "Carro_Volcado";
            cart.transform.SetPositionAndRotation(new Vector3(OriginX, 0f, CartZ), Quaternion.identity);
            ParkourObstaclePrefabs.SetBoxSize(cart, 2f * front, CartHeight, 0.4f);

            // P58 (2026-11-27, Axel: the capital was too open): the space before the gate is a masugata, the walled square
            // of a castle's gate, instead of a field from wall to wall; and north of the Commander's courtyard an inner
            // bailey closes against the keep's base and the gatehouse, so the way on is the gatehouse's ledge and not the
            // empty lawns around the keep
            Wall("Masugata_Oeste", -ForecourtHalf - 1f, -ForecourtHalf, SouthZ, GateZ, h);
            Wall("Masugata_Este", ForecourtHalf, ForecourtHalf + 1f, SouthZ, GateZ, h);
            float keepSouth = KeepPosition.z - KeepBaseDepth * 0.5f, courtNorth = CourtyardCenter.z + ArenaHalf;
            Wall("Patio_Interior_Oeste", -ArenaHalf - 0.25f, -ArenaHalf + 0.25f, courtNorth - 0.25f, keepSouth + 0.5f, ArenaWallHeight);
            Wall("Patio_Interior_Este", ArenaHalf, EscapeLedgeFace - OriginX, RoofZ1, keepSouth + 0.5f, ArenaWallHeight);

            // The escape's pocket: closed south (the strip under the gatehouse) and north (a burning fence); the store's roof
            // 2.5 m east of the gatehouse's; a ledge in the gap back up to the gatehouse; the exit past the store's drop
            Wall("Muro_Puerta_Sur", EscapeLedgeFace - OriginX, WallHalfWidth, PatioWallZ1, RoofZ0, 4f);
            Wall("Cerca_Salida", EscapeLedgeFace - OriginX, WallHalfWidth, FenceZ0, FenceZ1, 4f, "MaderaOscura");
            Wall("Tejado_Almacen", StoreRoofX0 - OriginX, StoreRoofX1 - OriginX, RoofZ0, RoofZ1, RoofHeight, "Tejado");
            var back2 = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.Ledge), parkour);
            back2.name = "Repisa_Retorno";
            back2.transform.SetPositionAndRotation(new Vector3(RoofX1, 0f, ReturnLedgeZ), Quaternion.Euler(0f, -90f, 0f));
            ParkourObstaclePrefabs.SetBoxSize(back2, 3f, RoofHeight, 1.5f);

            // The secret's yari on the roof south of the climbed one
            var yari = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponSetup.YariPickup);
            if (yari == null) Debug.LogError($"{Tag} Falta {WeaponSetup.YariPickup}: aplica WeaponSetup.");
            else
            {
                var pickup = (GameObject)PrefabUtility.InstantiatePrefab(yari, parkour);
                pickup.name = "Secreto_Yari";
                pickup.transform.SetPositionAndRotation(SecretPoints[SecretPoints.Length - 1].point, Quaternion.Euler(0f, 60f, 0f));
            }

            // The hints of the new moves (none on the secret)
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
            Vector3 O(float x, float y, float z) => new Vector3(OriginX + x, y, z);
            Hint("Aviso_Escalada", O(-front, -0.5f, 44f), O(0f, 3f, 56f), "[SUBIR] Sube a las cajas con ESPACIO y salta al muro para agarrarte");
            Hint("Aviso_Tejado", O(-back, 4f, Checkpoint1Z + 0.6f), O(-front, 7.5f, EaveZ), "[SALTO] Corre con SHIFT y pulsa ESPACIO en el borde del tejado");
            Hint("Aviso_Carro", O(-front, -0.5f, 79f), O(front, 3f, CartZ - 0.2f), "[OBSTÁCULOS] Corre con SHIFT hacia el carro: lo saltas solo");
            Hint("Aviso_Huida", O(2f, -0.5f, 133f), O(EscapeLedgeFace - OriginX - 0.2f, 3f, FenceZ0), "[CORNISA] Sube al tejado de la caseta por la repisa");
            Hint("Aviso_Almacen", O(RoofX0 - OriginX + 1.5f, 1.7f, RoofZ0), O(RoofX1 - OriginX, 5f, RoofZ1), "[SALTO] Corre con SHIFT y pulsa ESPACIO hacia el tejado del almacén");
        }

        // ─── The encounters' ways out (P54) ───────────────────────────────────────────

        /// <summary>
        /// Each encounter shuts its way on while its guards stand (decision P54, approach A: the entrance stays open):
        /// rubble around the crates (the only way up the climbing wall), planks before the fallen beam, a cart across the
        /// courtyard's gate (the third and fourth encounters, with nothing between them, share it) and the gatehouse's
        /// fallen eave along the escape's ledge. The archers on the roofs are not reached on foot: they hold no gate.
        /// </summary>
        private static void BuildGates(Transform root)
        {
            Transform encounters = root.Find("Encuentros");
            Enemy[] Guards(params int[] zones) => encounters.GetComponentsInChildren<Enemy>()
                .Where(e => !e.name.StartsWith("Arquero") && zones.Any(z => e.name.EndsWith($"_{z}") || e.name.Contains($"_{z}A") || e.name.Contains($"_{z}B") || e.name.Contains($"_{z}C")))
                .ToArray();
            GameObject Piece(Transform parent, string name, Vector3 center, Vector3 size, string material, float yaw = 0f, float roll = 0f) =>
                TownDressing.Part(_town, parent, name, center, size, material, Quaternion.Euler(0f, yaw, roll), collider: true);
            var gates = new GameObject("Cierres").transform;
            gates.SetParent(root, false);
            float front = HouseX - HouseWidth * 0.5f, crateFace = OriginX - front + CrateDepth, houseFace = OriginX - front;

            // 1: rubble fallen around the crates, in front and at both ends
            var rubble = new GameObject("Escombros_Cajas").transform;
            rubble.SetParent(gates, false);
            Piece(rubble, "Frente", new Vector3(crateFace + 0.5f, 1.3f, Checkpoint1Z), new Vector3(0.8f, 2.6f, CrateWidth + 1.2f), "Carbon", -4f);
            Piece(rubble, "Sur", new Vector3((houseFace + crateFace + 0.1f) * 0.5f, 1.3f, Checkpoint1Z - CrateWidth * 0.5f - 0.3f), new Vector3(crateFace + 0.1f - houseFace, 2.6f, 0.6f), "Vigas", 0f, 3f);
            Piece(rubble, "Norte", new Vector3((houseFace + crateFace + 0.1f) * 0.5f, 1.3f, Checkpoint1Z + CrateWidth * 0.5f + 0.3f), new Vector3(crateFace + 0.1f - houseFace, 2.6f, 0.6f), "Vigas", 0f, -3f);
            LevelEdges.Gate(gates, "Salida_Encuentro_1", Guards(1), new[] { rubble.gameObject }, new Vector3(crateFace + 2.5f, 1.5f, Checkpoint1Z), new Vector3(3f, 3f, 6f));

            // 2: planks heaped before the fallen beam, up over its top
            GameObject planks = Piece(gates, "Escombros_Viga", new Vector3(OriginX, 1.1f, BeamZ - 1.05f), new Vector3(2f * front - 0.4f, 2.2f, 0.7f), "Carbon");
            LevelEdges.Gate(gates, "Salida_Encuentro_2", Guards(2), new[] { planks }, new Vector3(OriginX, 1.5f, BeamZ - 3f), new Vector3(2f * front, 3f, 3f));

            // 3: a cart overturned across the courtyard's gate (the third and fourth encounters)
            float courtSouth = CourtyardCenter.z - ArenaHalf;
            GameObject cart = Piece(gates, "Carro_Patio", new Vector3(OriginX, 1.2f, courtSouth - 0.85f), new Vector3(2f * ArenaGateHalfWidth + 1.2f, 2.4f, 1.1f), "MaderaVieja", 3f);
            LevelEdges.Gate(gates, "Salida_Encuentro_3", Guards(3, 4), new[] { cart }, new Vector3(OriginX, 1.5f, courtSouth - 3.5f), new Vector3(2f * ArenaGateHalfWidth + 4f, 3f, 3f));

            // 4: the gatehouse's eave fallen along the escape's ledge
            GameObject eave = Piece(gates, "Alero_Caido", new Vector3(EscapeLedgeFace - 0.45f, 1.3f, (RoofZ0 + RoofZ1) * 0.5f), new Vector3(0.7f, 2.6f, RoofZ1 - RoofZ0), "Carbon");
            LevelEdges.Gate(gates, "Salida_Encuentro_4", Guards(5), new[] { eave }, new Vector3(EscapeLedgeFace - 1.6f, 1.5f, (RoofZ0 + RoofZ1) * 0.5f), new Vector3(2f, 3f, RoofZ1 - RoofZ0));
        }

        // ─── The air of the city at war (2026-11-17) ──────────────────────────────────

        /// <summary>
        /// The capital at war before the Commander falls (GDD §9: "una ciudad afectada por los combates"): smoke with embers
        /// from fires beyond the walls, flames on the barricade and the fence with their crackle, and, in the group "Fuego"
        /// (after him), the keep in flames, as his line says.
        /// </summary>
        private static void BuildAtmosphere(Transform root)
        {
            var air = new GameObject("Atmosfera").transform;
            air.SetParent(root, false);
            var blend = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            var additive = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            if (blend == null || additive == null) Debug.LogError($"{Tag} Faltan los materiales de partículas de ImpactEffectsSetup.");
            // (2026-11-29, Axel: "que la ciudad no esté destruida, al contrario, que estén celebrando su victoria") no smoke,
            // no flames: the lanterns of the celebration (BuildCelebration) light the street
        }

        // ─── Bounds and falls ────────────────────────────────────────────────────────

        private static void BuildBounds(Transform root)
        {
            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            fall.transform.position = new Vector3(OriginX, -10f, (SouthZ + NorthZ) * 0.5f);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(400f, 4f, 240f);
            fall.AddComponent<KillZone>();
        }

        // ─── Trees beyond the walls ──────────────────────────────────────────────────

        /// <summary>The forest's trees beyond the town wall, on both sides, seeded.</summary>
        private static void Scatter(Transform root)
        {
            var veg = new GameObject("Vegetacion").transform;
            veg.SetParent(root, false);
            GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}.prefab");
            var rng = new System.Random(54);
            float R() => (float)rng.NextDouble();
            const float cell = 7f;
            int trees = 0;
            for (float z = SouthZ - 10f; z < NorthZ + 20f; z += cell)
                for (float x = OriginX - 60f; x < OriginX + 60f; x += cell)
                {
                    if (Mathf.Abs(x - OriginX) < WallHalfWidth + 6f) continue;
                    if (x > OriginX && z > 28f) continue;   // (2026-11-29) the field of flowers and its woods (CapitalFinale)
                    float px = x + (R() - 0.5f) * cell * 0.8f, pz = z + (R() - 0.5f) * cell * 0.8f;
                    string kind = R() < 0.4f ? "Arce_" + rng.Next(0, 3) : "Cedro_" + rng.Next(0, 3);
                    GameObject tree = Place(P(kind), veg, new Vector3(px, -0.05f, pz), R() * 360f, 0.85f + R() * 0.35f);
                    foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    trees++;
                }
            Debug.Log($"{Tag} {trees} árboles fuera de la muralla.");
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
            // (2026-11-29) from the west wall to the field's east edge
            float x0 = OriginX - WallHalfWidth - 2f, x1 = FieldX1 + 2f;
            surface.center = new Vector3((x0 + x1) * 0.5f, 2f, (SouthZ + NorthZ) * 0.5f);
            surface.size = new Vector3(x1 - x0, 30f, NorthZ - SouthZ + 4f);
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
