using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Aldea_Huida.unity (2026-12-02, Josue: "salientes que te pidan saltar o partes que te pidan
    /// deslizarte, en la parte final del viaje; otra escena con esta parte, y esa te manda al capítulo 3"): the end of
    /// level 2, loaded with the Aldea in the journey (ChapterData Nivel2_Aldea). The Aldea's escape alley turns north at its
    /// last lane and leaves the village through its north wall (x GorgeX0 to GorgeX1, from z GorgeZ0); here, between cliffs
    /// of the mountain's rock, the way climbs over rock shelves (salientes) split by gaps to jump at a run, with fallen
    /// beams to slide under on them, the mountain's pieces of planks (a step, a climbing wall, a ledge, a trunk to vault,
    /// a block) and the level's exit (LevelExit, level index 1, to chapter 3) at the top. Falling into a gap is death and
    /// the player is back at the gorge's last checkpoint (N2_CP4 to N2_CP6). The rocks falling over it are the Aldea's
    /// (FallingRocks covers the gorge). A scenery scene: no player, camera, sun nor post-processing. AldeaLevelBuilder.Build
    /// builds it after the Aldea (Tools → Warrior Woke → Construir Aldea), with the same materials.
    /// (2026-12-02, Axel: "que al final del camino sea como una cueva con un horizonte donde se vea la capital"; "haz la
    /// abertura de la cueva para que tenga sentido que caigan las piedras dentro") the gorge's end goes on into a cave under
    /// the hill: a tunnel of rock from the last block to its mouth (<see cref="MouthZ"/>), its roof split by cracks
    /// (<see cref="CaveCracks"/>) where light comes in (no stone falls in the cave, 2026-12-02). The mouth opens on a rock outcrop over the
    /// valley north of the village (AldeaLevelBuilder.SurroundHeight), and far across it stands the capital, seen only
    /// (no colliders). The level's exit is on the outcrop, and a zone at the mouth thins the haze (Aldea_Horizonte).
    /// </summary>
    internal static class AldeaHuidaLevelBuilder
    {
        private const string Tag = "[Aldea_Huida]";
        public const string SceneName = "Aldea_Huida";
        public const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";
        public const string RootName = "Aldea_Huida";
        public const string Checkpoint4Id = "N2_CP4", Checkpoint5Id = "N2_CP5", Checkpoint6Id = "N2_CP6";
        private const string ForestPrefabs = "Assets/Prefabs/Forest";

        // Layout (m, world, as in the Aldea): the gorge's floor is at 0; each shelf is a solid block, its top Top
        public const float X0 = AldeaLevelBuilder.GorgeX0, X1 = AldeaLevelBuilder.GorgeX1, Z0 = AldeaLevelBuilder.GorgeZ0, Z1 = AldeaLevelBuilder.GorgeZ1;
        public const float WallHeight = 14f, Cliff = 1.5f;
        public const float CenterX = (X0 + X1) * 0.5f, Width = X1 - X0;
        /// <summary>The gaps between the shelves (z0, z1): each is jumped at a run, and falling in is death.</summary>
        public static readonly (float z0, float z1)[] Gaps = { (200f, 202.5f), (218f, 220.5f), (228f, 230.5f), (246f, 248.5f) };
        public const float StepZ = 192f, Slide1Z = 205.5f, ClimbZ = 210f, Slide2Z = 224f, LedgeZ = 238f, Slide3Z = 250.5f, TrunkZ = 254.5f, MantleZ = 258f;
        // (2026-12-02) the cave: its roof from just before the block to its mouth, the outcrop beyond it; (2026-12-02, Axel:
        // "antes de que llegue se haga la transición al siguiente nivel") the exit inside the cave, short of the mouth
        public const float CaveZ0 = 256f, MouthZ = 300f, OutcropDepth = 6f, ExitZ = MouthZ - 2f, CaveHeight = 4.6f;
        public const float RoofY0 = Top5 + CaveHeight;
        /// <summary>The cave (world XZ): from its entrance on no burning stone falls (FallingRocks).</summary>
        public static readonly Rect CaveCover = new Rect(X0, CaveZ0, X1 - X0, MouthZ - CaveZ0);
        /// <summary>The cracks in the cave's roof (world XZ), open to the sky.</summary>
        public static readonly Rect[] CaveCracks =
        {
            new Rect(X0 + 1.2f, 261f, 2.4f, 1.8f), new Rect(X0 + 1.6f, 271f, 2.2f, 1.8f),
            new Rect(X0 + 1.0f, 281f, 2.6f, 1.8f), new Rect(X0 + 1.4f, 290f, 2.2f, 1.6f),
        };
        /// <summary>The capital far across the valley (its middle; the ground there is SurroundHeight's).</summary>
        public static readonly Vector3 CapitalView = new Vector3(-10f, 0f, MouthZ + 340f);
        public const float Top1 = 2.2f, Top2 = 5.2f, Top3 = 3.7f, Top4 = 5.9f, Top5 = 7.2f;
        public const float Checkpoint4Z = 189f, Checkpoint5Z = 221.5f, Checkpoint6Z = 249.3f;

        private static Dictionary<string, Material> _mats, _town;
        private static Transform _root;

        /// <summary>Builds and saves the scene. <paramref name="mats"/> are the Aldea's materials, <paramref name="town"/> the settlement's.</summary>
        public static bool Build(Dictionary<string, Material> mats, Dictionary<string, Material> town)
        {
            _mats = mats;
            _town = town;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _root = new GameObject(RootName).transform;
            Transform rock = new GameObject("Rocas").transform, pieces = new GameObject("Parkour").transform;
            rock.SetParent(_root, false);
            pieces.SetParent(_root, false);

            // The cliffs (closed above like every wall of the village) and the floor
            foreach (GameObject wall in new[]
                     {
                         Block(rock, "Risco_Oeste", X0 - Cliff, X0, -1f, WallHeight, Z0 - 0.5f, MouthZ, "RocaMontana"),
                         Block(rock, "Risco_Este", X1, X1 + Cliff, -1f, WallHeight, Z0 - 0.5f, MouthZ, "RocaMontana"),
                     })
                TownDressing.BlockTop(wall.transform);
            Block(rock, "Suelo_Barranco", X0, X1, -0.5f, 0f, Z0 - 0.5f, Z1, "Sendero");

            // The shelves, in the order they are met: the rock step's own shelf (a ledge), across the first gap a shelf with a
            // beam to slide under, the climbing wall up to the next, across the broken bridge a shelf with a second beam, a jump
            // down across the third gap, a ledge up, across the fourth gap a shelf with a beam and a trunk, and the block
            // (mantle) to the top, where the exit is
            Piece(pieces, ParkourObstacleType.Ledge, "Escalon_Roca", 0f, StepZ, Gaps[0].z0 - StepZ);
            Block(rock, "Saliente_1", X0, X1, 0f, Top1, Gaps[0].z1, ClimbZ, "RocaMontana");
            Block(rock, "Base_Muro", X0, X1, 0f, Top1, ClimbZ, Gaps[1].z0, "RocaMontana");
            Piece(pieces, ParkourObstacleType.ClimbWall, "Muro_Tablones", Top1, ClimbZ, Gaps[1].z0 - ClimbZ);
            Block(rock, "Saliente_2", X0, X1, 0f, Top2, Gaps[1].z1, Gaps[2].z0, "RocaMontana");
            Block(rock, "Saliente_3", X0, X1, 0f, Top3, Gaps[2].z1, LedgeZ, "RocaMontana");
            Block(rock, "Base_Cornisa", X0, X1, 0f, Top3, LedgeZ, Gaps[3].z0, "RocaMontana");
            Piece(pieces, ParkourObstacleType.Ledge, "Cornisa_Tablones", Top3, LedgeZ, Gaps[3].z0 - LedgeZ);
            Block(rock, "Saliente_4", X0, X1, 0f, Top4, Gaps[3].z1, Z1, "RocaMontana");
            Piece(pieces, ParkourObstacleType.Mantle, "Bloque_Tablones", Top4, MantleZ, Z1 - MantleZ);
            Beam(pieces, "Viga_1", Top1, Slide1Z);
            Beam(pieces, "Viga_2", Top2, Slide2Z);
            Beam(pieces, "Viga_3", Top4, Slide3Z);
            GameObject trunk = Piece(pieces, ParkourObstacleType.MediumVault, "Tronco_Atravesado", Top4, TrunkZ, ParkourStandard.Spec(ParkourObstacleType.MediumVault).Depth);
            Log(pieces, trunk.transform);

            // Each gap: death below (the bottom is a pit between the shelves), broken planks at its edges, and over the second
            // the broken bridge's decks, beams and ropes, as on the mountain
            var gaps = new GameObject("Huecos").transform;
            gaps.SetParent(_root, false);
            for (int i = 0; i < Gaps.Length; i++)
            {
                (float z0, float z1) = Gaps[i];
                var pit = new GameObject($"Hueco_{i + 1}") { layer = LayerMask.NameToLayer("Ignore Raycast") };
                pit.transform.SetParent(gaps, false);
                pit.transform.position = new Vector3(CenterX, 0.75f, (z0 + z1) * 0.5f);
                var box = pit.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(Width, 1.5f, z1 - z0);
                pit.AddComponent<KillZone>();
            }
            Bridge(gaps, Gaps[1].z0, Gaps[1].z1, Top2);

            Checkpoints();
            Torches();
            Hints();
            CliffRocks(rock);

            BuildCave(rock);

            // The level's exit on the outcrop past the cave's mouth, and a lantern's light over it
            var exitGo = new GameObject(AldeaLevelBuilder.ExitName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            exitGo.transform.SetParent(_root, false);
            exitGo.transform.SetPositionAndRotation(new Vector3(CenterX, Top5, ExitZ), Quaternion.identity);
            var exitBox = exitGo.AddComponent<BoxCollider>();
            exitBox.isTrigger = true;
            exitBox.center = new Vector3(0f, 1.5f, 0f);
            exitBox.size = new Vector3(Width + 4f, 3f, 2f);
            exitGo.AddComponent<LevelExit>().Level = 1;
            var glow = new GameObject("Luz_Salida").AddComponent<Light>();
            glow.transform.SetParent(_root, false);
            glow.transform.position = new Vector3(CenterX, Top5 + 3.5f, ExitZ);
            glow.type = LightType.Point;
            glow.range = 14f;
            glow.intensity = 3f;
            glow.color = new Color(1f, 0.78f, 0.5f);
            glow.shadows = LightShadows.None;

            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            bool ok = ParkourObstaclePrefabs.ValidateSceneObstacles(out int obstacles);
            CameraBlockers.Add(_root);
            BuildCapitalView();   // seen only, after the camera's colliders (the camera never reaches it)
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            Debug.Log(ok ? $"{Tag} {ScenePath} construida ({obstacles} obstáculos estándar)." : $"{Tag} Obstáculos fuera del estándar (ver arriba).");
            return ok;
        }

        /// <summary>The scene loads with the Aldea in the journey: it must be in the Build Settings (MenuSetup lists it too).</summary>
        private static void AddToBuild()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath)) return;
            int aldea = scenes.FindIndex(s => s.path == AldeaLevelBuilder.ScenePath);
            scenes.Insert(aldea >= 0 ? aldea + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ─── The cave and the capital far away (2026-12-02) ─────────────────────────

        /// <summary>
        /// The tunnel from the last block to the mouth: its floor at the block's top, the cliffs as its walls, a roof of
        /// rock split by the cracks (light shafts under them), torches, the outcrop past the mouth with an invisible rail,
        /// rocks framing the mouth and the zone that thins the haze to see the capital.
        /// </summary>
        private static void BuildCave(Transform rock)
        {
            var cave = new GameObject("Cueva").transform;
            cave.SetParent(_root, false);
            Block(rock, "Suelo_Cueva", X0, X1, -1f, Top5, Z1, MouthZ, "RocaMontana");
            Block(rock, "Repisa_Boca", X0 - 2.5f, X1 + 2.5f, Top5 - 3f, Top5, MouthZ, MouthZ + OutcropDepth, "RocaMontana");

            // The roof: whole slabs between the cracks, two strips beside each crack
            float z = CaveZ0;
            int k = 0;
            foreach (Rect c in CaveCracks)
            {
                Block(cave, $"Techo_{k++}", X0 - Cliff, X1 + Cliff, RoofY0, WallHeight, z, c.yMin, "RocaMontana");
                Block(cave, $"Techo_{k++}", X0 - Cliff, c.xMin, RoofY0, WallHeight, c.yMin, c.yMax, "RocaMontana");
                Block(cave, $"Techo_{k++}", c.xMax, X1 + Cliff, RoofY0, WallHeight, c.yMin, c.yMax, "RocaMontana");
                z = c.yMax;
                // the day coming in through it
                var shaft = new GameObject($"Luz_Grieta_{k}").AddComponent<Light>();
                shaft.transform.SetParent(cave, false);
                shaft.transform.SetPositionAndRotation(new Vector3(c.center.x, RoofY0 + 1f, c.center.y), Quaternion.Euler(90f, 0f, 0f));
                shaft.type = LightType.Spot;
                shaft.spotAngle = 60f;
                shaft.range = 9f;
                shaft.intensity = 6f;
                shaft.color = new Color(1f, 0.9f, 0.76f);
                shaft.shadows = LightShadows.None;
            }
            Block(cave, $"Techo_{k}", X0 - Cliff, X1 + Cliff, RoofY0, WallHeight, z, MouthZ, "RocaMontana");

            // Torches on the tunnel's walls, one side then the other
            var mats = new Dictionary<string, Material> { ["Vigas"] = _mats["MaderaOscura"], ["Carbon"] = _mats["Carbon"] };
            int t = 0;
            foreach (float tz in new[] { 266f, 276f, 286f, 295f })
            {
                bool west = t % 2 == 0;
                TownDressing.Torch(mats, cave, $"Antorcha_Cueva_{t++}", new Vector3(west ? X0 + 0.3f : X1 - 0.3f, Top5 + 2.6f, tz), west ? Vector3.right : Vector3.left, 9f, 2.2f);
            }

            // The outcrop's edges: no one walks off into the valley (invisible, as the village's walls' tops)
            void Rail(string name, float x0, float x1, float z0, float z1)
            {
                var go = new GameObject(name);
                go.transform.SetParent(cave, false);
                go.transform.position = new Vector3((x0 + x1) * 0.5f, Top5 + 2f, (z0 + z1) * 0.5f);
                go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 4f, z1 - z0);
            }
            Rail("Borde_Norte", X0 - 2.5f, X1 + 2.5f, MouthZ + OutcropDepth - 0.4f, MouthZ + OutcropDepth);
            Rail("Borde_Oeste", X0 - 2.9f, X0 - 2.5f, MouthZ, MouthZ + OutcropDepth);
            Rail("Borde_Este", X1 + 2.5f, X1 + 2.9f, MouthZ, MouthZ + OutcropDepth);

            // (2026-12-02, Axel: "elimina las piedras al final del camino") no rocks round the mouth nor on the outcrop

            // The mouth's light: a thin haze, so the capital is seen across the valley
            var state = AssetDatabase.LoadAssetAtPath<EnvironmentState>(CampaignSetup.HorizonStatePath);
            if (state == null) Debug.LogError($"{Tag} Falta {CampaignSetup.HorizonStatePath}: CampaignSetup no se aplicó.");
            var zoneGo = new GameObject("Ambiente_Horizonte") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(cave, false);
            zoneGo.transform.position = new Vector3(CenterX, Top5 + 4f, (MouthZ - 22f + MouthZ + OutcropDepth) * 0.5f);
            var zoneBox = zoneGo.AddComponent<BoxCollider>();
            zoneBox.isTrigger = true;
            zoneBox.size = new Vector3(Width + 6f, 8f, 22f + OutcropDepth);
            var zone = zoneGo.AddComponent<EnvironmentZone>();
            zone.State = state;
            zone.BlendSeconds = 3f;
        }

        /// <summary>
        /// The capital across the valley, seen from the cave's mouth (seen only: no colliders, no shadows): its walls of
        /// stone and white plaster with a tower at each corner, the town's houses under tiled roofs, and the castle's keep
        /// of five white storeys on its stone base, with tiled skirts and a gabled roof on top.
        /// </summary>
        private static void BuildCapitalView()
        {
            var city = new GameObject("Vista_Capital").transform;
            city.SetParent(_root, false);
            Vector3 c = CapitalView;
            float Ground(float x, float z) => AldeaLevelBuilder.SurroundHeight(x, z) - 0.5f;
            int n = 0;
            void Box(string name, Vector3 center, Vector3 size, string material, float yaw = 0f) =>
                TownDressing.Part(_town, city, $"{name}_{n++}", center, size, material, Quaternion.Euler(0f, yaw, 0f), shadows: false);
            void Roof(Vector3 eaves, float width, float depth, float yaw = 0f) =>
                TownDressing.GableRoof(_town, city, $"Tejado_{n++}", eaves, width, depth, yaw, 30f, 1.2f, shadows: false);

            // The walls round the town, with a tower at each corner
            const float hx = 120f, hz = 85f;
            Vector3[] corners = { c + new Vector3(-hx, 0f, -hz), c + new Vector3(hx, 0f, -hz), c + new Vector3(hx, 0f, hz), c + new Vector3(-hx, 0f, hz) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i], b = corners[(i + 1) % 4];
                float len = Vector3.Distance(a, b), yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
                for (float d = 0f; d < len; d += 20f)
                {
                    Vector3 m = Vector3.Lerp(a, b, Mathf.Min(d + 10f, len) / len);
                    float y = Ground(m.x, m.z);
                    Box("Muralla_Piedra", new Vector3(m.x, y + 3f, m.z), new Vector3(3f, 6f, 20.4f), "Piedra", yaw);
                    Box("Muralla_Yeso", new Vector3(m.x, y + 8f, m.z), new Vector3(1.6f, 4f, 20.4f), "Yeso", yaw);
                    Box("Muralla_Tejas", new Vector3(m.x, y + 10.3f, m.z), new Vector3(2.6f, 0.6f, 20.6f), "Tejas", yaw);
                }
                float ty = Ground(a.x, a.z);
                Box("Torre_Base", new Vector3(a.x, ty + 4f, a.z), new Vector3(14f, 8f, 14f), "Piedra");
                Box("Torre", new Vector3(a.x, ty + 12f, a.z), new Vector3(10f, 8f, 10f), "Yeso");
                Roof(new Vector3(a.x, ty + 16f, a.z), 10f, 10f);
            }

            // The houses, in streets
            var rng = new System.Random(1204);
            float R() => (float)rng.NextDouble();
            for (float x = -hx + 14f; x < hx - 10f; x += 16f)
                for (float z = -hz + 12f; z < hz - 10f; z += 14f)
                {
                    if (Mathf.Abs(x - 8f) < 46f && Mathf.Abs(z + 6f) < 40f) continue;   // the castle's grounds
                    if (R() < 0.15f) continue;
                    float px = c.x + x + (R() - 0.5f) * 3f, pz = c.z + z + (R() - 0.5f) * 3f, y = Ground(px, pz);
                    float w = 8f + R() * 4f, dep = 9f + R() * 3f, h = 4.5f + R() * 3f, yaw = R() < 0.5f ? 0f : 90f;
                    Box("Casa", new Vector3(px, y + h * 0.5f, pz), yaw == 0f ? new Vector3(w, h, dep) : new Vector3(dep, h, w), R() < 0.65f ? "Yeso" : "MaderaVieja");
                    Roof(new Vector3(px, y + h, pz), w, dep, yaw);
                }

            // The castle: a stone base and five storeys of white plaster, smaller each, with skirts of tiles
            Vector3 k = c + new Vector3(8f, 0f, -6f);
            float ky = Ground(k.x, k.z);
            Box("Castillo_Base", new Vector3(k.x, ky + 7f, k.z), new Vector3(46f, 14f, 38f), "Piedra");
            float y0 = ky + 14f, side = 32f;
            for (int i = 0; i < 5; i++)
            {
                const float h = 7f;
                Box("Castillo_Piso", new Vector3(k.x, y0 + h * 0.5f, k.z), new Vector3(side, h, side * 0.8f), "Yeso");
                if (i < 4) TownDressing.Skirts(_town, city, $"Castillo_Faldon_{i}", new Vector3(k.x, y0 + h, k.z), side * 0.9f, 3f, false);
                y0 += h;
                if (i < 4) side -= 4.5f;
            }
            Roof(new Vector3(k.x, y0, k.z), side, side * 0.8f, 90f);
            foreach (Transform tr in city.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(tr.gameObject, StaticEditorFlags.BatchingStatic);
            Debug.Log($"{Tag} Capital a lo lejos: {city.GetComponentsInChildren<MeshRenderer>().Length} piezas.");
        }

        // ─── Pieces ──────────────────────────────────────────────────────────────────

        /// <summary>A solid box on Ground (the cliffs, the floor, the shelves and the rock under the pieces).</summary>
        private static GameObject Block(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, string material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = LayerMask.NameToLayer("Ground");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            go.transform.localScale = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            go.GetComponent<MeshRenderer>().sharedMaterial = _mats[material];
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        /// <summary>A standard obstacle across the gorge, climbed northward from <paramref name="floor"/>, of the mountain's planks.</summary>
        private static GameObject Piece(Transform parent, ParkourObstacleType type, string name, float floor, float z, float depth)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), parent);
            go.name = name;
            go.transform.SetPositionAndRotation(new Vector3(CenterX, floor, z), Quaternion.identity);
            ParkourObstaclePrefabs.SetBoxSize(go, Width, ParkourStandard.Spec(type).Height, depth);
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = _mats["Tablones"];
            return go;
        }

        /// <summary>
        /// A beam fallen across a shelf (a standard slide bar as wide as the gorge) with charred planks over it up to 4.5 m:
        /// a tunnel to slide through, not a bar to jump.
        /// </summary>
        private static void Beam(Transform parent, string name, float floor, float z)
        {
            ParkourObstacleSpec spec = ParkourStandard.Spec(ParkourObstacleType.SlideBar);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(ParkourObstacleType.SlideBar), parent);
            go.name = name;
            go.transform.SetPositionAndRotation(new Vector3(CenterX, floor, z), Quaternion.identity);
            ParkourObstaclePrefabs.BuildSlideBar(go, Width, spec.Height, spec.Depth, _mats["Carbon"]);
            TownDressing.SkinObstacle(_town, go, "Carbon");
            float bottom = spec.Height + ParkourStandard.SlideBarThickness, top = 4.5f;
            TownDressing.Part(_town, parent, name + "_Escombros", new Vector3(CenterX, floor + (bottom + top) * 0.5f, z + spec.Depth * 0.5f),
                              new Vector3(Width, top - bottom, spec.Depth), "Carbon", collider: true);
        }

        /// <summary>The trunk seen as a log lying across the gorge (the vault's box hidden), as on the mountain.</summary>
        private static void Log(Transform parent, Transform vault)
        {
            foreach (MeshRenderer r in vault.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            var log = new ForestMeshes.Builder(1);
            log.Cylinder(0, Vector3.zero, 0.46f, 0.38f, Width + 0.6f, 9);
            Mesh mesh = log.Build("Aldea_Huida_Tronco");
            mesh.name = "Aldea_Huida_Tronco";
            const string path = "Assets/Art/Aldea/Meshes/Aldea_Huida_Tronco.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
            var lying = new GameObject("Tronco_Visible");
            lying.transform.SetParent(parent, false);
            lying.transform.SetPositionAndRotation(new Vector3(X0 - 0.3f, vault.position.y + 0.55f, vault.position.z + 0.15f), Quaternion.Euler(0f, 0f, -90f));   // along +X
            lying.AddComponent<MeshFilter>().sharedMesh = mesh;
            lying.AddComponent<MeshRenderer>().sharedMaterial = _mats["MaderaOscura"];
        }

        /// <summary>The broken bridge over a gap: its decks' broken ends, the beams under them, posts and rope rails, a hanging plank.</summary>
        private static void Bridge(Transform parent, float z0, float z1, float y)
        {
            foreach ((string end, float edge, float dir) in new[] { ("Sur", z0, 1f), ("Norte", z1, -1f) })
            {
                TownDressing.Part(_town, parent, $"Puente_Tablas_{end}", new Vector3(CenterX, y + 0.03f, edge - dir * 1.5f), new Vector3(Width - 0.4f, 0.06f, 3f), "MaderaVieja");
                for (int s = -1; s <= 1; s += 2)
                {
                    TownDressing.Part(_town, parent, $"Puente_Viga_Rota_{end}_{s}", new Vector3(CenterX + s * (Width * 0.5f - 0.5f), y - 0.45f, edge + dir * 0.25f), new Vector3(0.3f, 0.4f, 0.7f),
                                      "Vigas", Quaternion.Euler(dir * 14f, 0f, s * 6f));
                    TownDressing.Part(_town, parent, $"Puente_Cuerda_{end}_{s}", new Vector3(CenterX + s * (Width * 0.5f - 0.3f), y + 1f, edge - dir * 1.5f), new Vector3(0.06f, 0.06f, 3f), "Vigas");
                    TownDressing.Part(_town, parent, $"Puente_Poste_{end}_{s}", new Vector3(CenterX + s * (Width * 0.5f - 0.3f), y + 0.5f, edge - dir * 0.3f), new Vector3(0.14f, 1f, 0.14f), "Vigas");
                }
                TownDressing.Part(_town, parent, $"Puente_Tabla_Colgante_{end}", new Vector3(CenterX + dir * 0.6f, y - 0.9f, edge + dir * 0.1f), new Vector3(0.8f, 1.6f, 0.06f), "MaderaVieja",
                                  Quaternion.Euler(dir * 12f, 0f, 8f));
            }
        }

        // ─── Checkpoints, light, hints and look ─────────────────────────────────────

        /// <summary>One at the gorge's entrance and one after each pair of gaps: a fall costs a short stretch.</summary>
        private static void Checkpoints()
        {
            foreach ((string id, float y, float z) in new[] { (Checkpoint4Id, 0f, Checkpoint4Z), (Checkpoint5Id, Top2, Checkpoint5Z), (Checkpoint6Id, Top4, Checkpoint6Z) })
            {
                var cp = new GameObject(id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                cp.transform.SetParent(_root, false);
                cp.transform.SetPositionAndRotation(new Vector3(CenterX, y, z), Quaternion.identity);
                var box = cp.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, 1.5f, 0f);
                box.size = new Vector3(Width, 3f, 1f);
                cp.AddComponent<Checkpoint>().Id = id;
            }
        }

        /// <summary>A torch on the top corner of every piece climbed and at the far edge of every gap, facing the way they are met.</summary>
        private static void Torches()
        {
            var mats = new Dictionary<string, Material> { ["Vigas"] = _mats["MaderaOscura"], ["Carbon"] = _mats["Carbon"] };
            var torches = new GameObject("Antorchas").transform;
            torches.SetParent(_root, false);
            int k = 0;
            void Torch(float z, float top) => TownDressing.Torch(mats, torches, $"Antorcha_{k++}", new Vector3(X1 - 0.3f, top + 0.5f, z + 0.2f), Vector3.back, 10f, 2.6f);
            Torch(StepZ, Top1);
            Torch(Gaps[0].z1, Top1);
            Torch(ClimbZ, Top2);
            Torch(Gaps[1].z1, Top2);
            Torch(Gaps[2].z1, Top3);
            Torch(LedgeZ, Top4);
            Torch(Gaps[3].z1, Top4);
            Torch(MantleZ, Top5);
        }

        /// <summary>A hint before each piece, as on the mountain: what it is and the keys.</summary>
        private static void Hints()
        {
            var hints = new GameObject("Avisos").transform;
            hints.SetParent(_root, false);
            void Hint(string name, float floor, float z0, float z1, string text)
            {
                var go = new GameObject(name) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                go.transform.SetParent(hints, false);
                go.transform.position = new Vector3(CenterX, floor + 1.5f, (z0 + z1) * 0.5f);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(Width, 4f, z1 - z0);
                go.AddComponent<TutorialZone>().Text = text;
            }
            const string jump = "[SALTO] Corre con SHIFT y salta con ESPACIO al otro saliente: si caes, mueres";
            const string slide = "[DESLIZARSE] Corre y pulsa C para pasar bajo la viga";
            Hint("Aviso_Escalon", 0f, Z0 + 1f, StepZ, "[CORNISA] El escalón de tablones con la antorcha: ESPACIO para agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Hueco_1", Top1, StepZ + 3f, Gaps[0].z0, jump);
            Hint("Aviso_Viga_1", Top1, Gaps[0].z1 + 0.5f, Slide1Z, slide);
            Hint("Aviso_Muro", Top1, Slide1Z + 1.5f, ClimbZ, "[ESCALAR] El muro de tablones: corre hacia él, ESPACIO para saltar y agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Puente", Top2, ClimbZ + 3f, Gaps[1].z0, "[SALTO] El puente está roto: corre con SHIFT y salta con ESPACIO al otro lado");
            Hint("Aviso_Viga_2", Top2, Checkpoint5Z + 0.6f, Slide2Z, slide);
            Hint("Aviso_Hueco_3", Top2, Slide2Z + 1.5f, Gaps[2].z0, "[SALTO] Salta con carrera al saliente de abajo");
            Hint("Aviso_Cornisa", Top3, Gaps[2].z1 + 1f, LedgeZ, "[CORNISA] La cornisa de tablones: ESPACIO para agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Hueco_4", Top4, LedgeZ + 3f, Gaps[3].z0, jump);
            Hint("Aviso_Viga_3", Top4, Checkpoint6Z + 0.6f, Slide3Z, slide);
            Hint("Aviso_Tronco", Top4, Slide3Z + 1.5f, TrunkZ, "[VAULT] Corre hacia el tronco y pulsa ESPACIO para saltarlo");
            Hint("Aviso_Bloque", Top4, TrunkZ + 1f, MantleZ, "[SUBIR] Pulsa ESPACIO frente al bloque de tablones para subir");
        }

        /// <summary>Rocks of the forest on the cliffs' edges (no colliders), so they read as a gorge and not as boxes.</summary>
        private static void CliffRocks(Transform parent)
        {
            var prefabs = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Roca_{i}.prefab");
                if (prefabs[i] == null) { Debug.LogError($"{Tag} Falta {ForestPrefabs}/Roca_{i}."); return; }
            }
            var rng = new System.Random(1202);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int n = 0;
            for (float z = Z0; z < Z1; z += R(2.5f, 4f))
                foreach (int s in new[] { -1, 1 })
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[rng.Next(4)], parent);
                    go.name = $"Roca_Risco_{n++}";
                    go.transform.SetPositionAndRotation(new Vector3(s < 0 ? X0 - Cliff * 0.5f : X1 + Cliff * 0.5f, WallHeight - R(0.5f, 1.5f), z), Quaternion.Euler(0f, R(0f, 360f), 0f));
                    go.transform.localScale = Vector3.one * R(2.2f, 3.4f);
                    foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    foreach (Transform t in go.GetComponentsInChildren<Transform>())
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                }
        }
    }
}
