using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Montana.unity (2026-11-16, Axel's level 1 brief, sections 9 and 10): the end of level 1, the
    /// mountain north of the forest. A scenery scene of the journey (no player, camera, sun nor post-processing), loaded
    /// with the rest of level 1. From the forest's north opening (z = 60) the climb zigzags up the mountain's face
    /// (2026-11-20: terraces cut into the rock, each turning right or left, with the parkour the level already taught and
    /// no way around it): a 2.2 m rock step (a standard ledge), right over a fallen trunk (medium vault) to a climbing wall,
    /// left under a fallen slab (slide) past the checkpoint N1_CP3 to a ledge, right to the ravine crossed on a broken
    /// bridge (a 2 m gap to jump; falling is death, GDD §5.12), a fallen trunk to slide under (closed above), a rock block
    /// to mantle, left to a second climbing wall, right to the last ledge and the ramp to the summit, 15 m above the
    /// forest. On the summit, a lookout with an old torii over the valley: far away, 260 m
    /// north and 55 m below, the village of level 2 under its smoke (a distant model, no colliders). Walking onto the
    /// lookout plays its sequence once per attempt (StoryTrigger): the camera frames the village through the torii and
    /// the narrator says N1_Cima and N1_Camino; then the player is free to look, and the path down to the east ends at
    /// the level's exit (Salida_N1, LevelExit of level 0). The summit's EnvironmentZone thins the haze (Montana_Cima) so
    /// the village is seen. Regenerating keeps the GUIDs. The scene is added to Build Settings after Bosque.
    /// Menu: Tools → Warrior Woke → Construir Montaña. Batch: -executeMethod WarriorWoke.EditorTools.MontanaLevelBuilder.BuildBatch
    /// (it exits by itself). It runs CampaignSetup first (its state and lines). Then ForestLevelBuilder (it opens the
    /// forest's north opening onto the gorge) and StorySetup (Viaje's levels).
    /// </summary>
    internal static partial class MontanaLevelBuilder
    {
        private const string Tag = "[Montaña]";
        public const string ScenePath = "Assets/Scenes/Montana.unity";
        public const string RootName = "Montana", RouteName = "Ruta", ExitName = "Salida_N1", Checkpoint3Id = "N1_CP3";
        public const string LookoutName = "Mirador", VillageName = "Vista_Aldea", SummitZoneName = "Ambiente_Cima", SequenceName = "Secuencia_Cima";
        private const string ArtFolder = "Assets/Art/Montana";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string ForestMaterials = "Assets/Art/Forest/Materials";
        private const string ForestPrefabs = "Assets/Prefabs/Forest";
        private const string MergedMeshFile = "Montana_Combinado.asset";   // in SceneryMerger.MeshFolder

        // Layout (m), world coordinates; north is +Z. Since 2026-11-20 (Axel: "la montaña sea más dinámica y no tan lineal
        // para que podamos subir haciendo parkour en ella") the climb zigzags up the mountain's face: each terrace turns
        // right or left and ends in a piece of parkour that takes it a level higher
        public const float SouthZ = 60f;
        /// <summary>Where the player may be (XZ), for the Bounds test (P54): the zigzag of terraces 1.5 m past their floors,
        /// the bridge, the summit and its descent east to x 26. The rock between and around the terraces is too steep to
        /// stand on; its tops, 20 m over them, are never reached.</summary>
        public static readonly Vector2[] PlayArea =
        {
            new Vector2(-10f, SouthZ), new Vector2(10f, SouthZ), new Vector2(10f, 84.5f), new Vector2(22.5f, 84.5f),   // the first terrace
            new Vector2(22.5f, 96.5f), new Vector2(-12.5f, 96.5f), new Vector2(-12.5f, 102.5f), new Vector2(3.5f, 102.5f), // the second, the ledge
            new Vector2(3.5f, 143f), new Vector2(9.5f, 143f), new Vector2(9.5f, 167f), new Vector2(26f, 167f),           // the bridge, the fifth, the descent
            new Vector2(26f, 178f), new Vector2(-9.5f, 178f), new Vector2(-9.5f, 161.5f), new Vector2(-4f, 161.5f),       // the summit
            new Vector2(2.5f, 152f), new Vector2(2.5f, 150f), new Vector2(-16.5f, 150f), new Vector2(-16.5f, 137.5f),     // the ramp, the fifth, the fourth
            new Vector2(-3.5f, 137.5f), new Vector2(-3.5f, 109.5f), new Vector2(-19.5f, 109.5f), new Vector2(-19.5f, 89.5f), // the bridge, the third
            new Vector2(-3.5f, 89.5f), new Vector2(-3.5f, 84.5f), new Vector2(-10f, 84.5f),                                // the second, the step
        };
        // The levels of the climb: the gorge (0), the first terrace (rock step), the second (climbing wall), the bridge's
        public const float LedgeTop = 2.2f, Terrace2Y = 5.2f, BridgeY = 7.4f, MantleTop = 8.7f, Terrace5Y = 11.7f, Terrace6Y = 13.9f, SummitY = 15f;
        // 1. The rock step at the gorge's end (a standard ledge), then right (east) along the first terrace
        public const float LedgeZ = 81f, LedgeDepth = 3f, Terrace1Z = 88f, VaultX = 10f, Wall1X = 19f;
        // 2. The climbing wall up to the second terrace, then left (west): a slab to slide under, the checkpoint
        public const float Wall1Z = 90f, WallDepth = 2.5f, Terrace2Z = 93f, SlabX = 9f, Checkpoint3X = -8f, Ledge2X = -16f;
        public const float Checkpoint3Z = Terrace2Z;
        // 3. The ledge at its west end, up north and right (east) to the broken bridge
        public const float Ledge2Z = 95f, Terrace3Z = 106f;
        // 4. The ravine across the mountain and its bridge (2 m missing in the middle), the fallen trunk and the rock block
        public const float RavineZ0 = 110f, RavineZ1 = 130f, RavineFloor = -30f;
        /// <summary>
        /// (2026-11-28, Axel: "que se vea como en el arroyo, no un río mal renderizado") the stream along the ravine's floor:
        /// its axis, its half width and its water's height (its bed 1.2 m under the floor, its banks up to 1.2 m over it).
        /// </summary>
        public const float RiverZ = 120f, RiverHalf = 4f, RiverSurface = RavineFloor - 0.5f;
        public const float GapZ0 = 119f, GapZ1 = 121f;
        public const float SlideZ = 133f, MantleZ = 138f;
        // 5. Left (west) along the fifth terrace to the second climbing wall, then right (east) to the last ledge
        public const float Terrace4Z = 141f, Wall2X = -13f, Wall2Z = 143f, Terrace5Z = 146.5f, Ledge3X = 6f, Ledge3Z = 148.5f;
        // 6. The last ramp to the summit
        public const float Ramp2Z0 = 152f, Ramp2Z1 = 163f;
        public const float SummitEdgeZ = 176f, SummitHalfWidth = 8f;
        public static readonly Vector3 LookoutPoint = new Vector3(0f, SummitY, 170f);
        // The way down to the east, from the summit to the exit
        public const float DescentZ = 171f, DescentHalf = 2.5f, DescentX1 = 26f;
        public const float ValleyY = -40f;
        /// <summary>The village of level 2 seen from the summit, far across the valley.</summary>
        public static readonly Vector3 VillageCenter = new Vector3(-28f, ValleyY, 432f);

        /// <summary>A stretch of the climb's path: from A to B (XZ), its floor from YA to YB, Half wide on each side.</summary>
        public readonly struct Leg
        {
            public readonly Vector2 A, B;
            public readonly float YA, YB, Half;
            public Leg(float ax, float az, float bx, float bz, float ya, float yb, float half)
            {
                A = new Vector2(ax, az); B = new Vector2(bx, bz); YA = ya; YB = yb; Half = half;
            }
        }

        /// <summary>
        /// The climb, terrace by terrace. Each leg that starts on a piece of parkour starts 0.3 m inside its box, so the rock
        /// under it rises inside the obstacle and its top is the next floor.
        /// </summary>
        public static readonly Leg[] Legs =
        {
            new Leg(0f, SouthZ - 4f, 0f, 70f, 0f, 0f, 4f),                                         // the forest's opening
            new Leg(0f, 70f, 0f, LedgeZ, 0f, 0f, 2f),                                              // to the rock step
            new Leg(0f, LedgeZ + 0.3f, 0f, Terrace1Z, LedgeTop, LedgeTop, 2f),                    // over it
            new Leg(0f, Terrace1Z, Wall1X + 2f, Terrace1Z, LedgeTop, LedgeTop, 2f),               // right: the first terrace
            new Leg(Wall1X + 2f, Terrace2Z, Ledge2X - 2f, Terrace2Z, Terrace2Y, Terrace2Y, 2f),   // left: the second
            new Leg(Ledge2X, Ledge2Z + 0.3f, Ledge2X, Terrace3Z, LedgeTop + Terrace2Y, BridgeY, 2f), // north over the ledge
            new Leg(Ledge2X, Terrace3Z, 0f, Terrace3Z, BridgeY, BridgeY, 2f),                     // right, to the bridge
            new Leg(0f, Terrace3Z, 0f, RavineZ0, BridgeY, BridgeY, 2f),
            new Leg(0f, RavineZ1, 0f, MantleZ, BridgeY, BridgeY, 2f),                             // the trunk, the block
            new Leg(0f, MantleZ + 0.3f, 0f, Terrace4Z, MantleTop, MantleTop, 2f),
            new Leg(0f, Terrace4Z, Wall2X - 2f, Terrace4Z, MantleTop, MantleTop, 2f),             // left: the fourth terrace
            new Leg(Wall2X - 2f, Terrace5Z, Ledge3X + 2f, Terrace5Z, Terrace5Y, Terrace5Y, 2f),   // right: the fifth
            new Leg(Ledge3X, Ledge3Z + 0.3f, Ledge3X, Ramp2Z0, Terrace6Y, Terrace6Y, 2f),         // over the last ledge
            new Leg(Ledge3X, Ramp2Z0, 0f, Ramp2Z1, Terrace6Y, SummitY, 2.5f),                    // the last ramp
            new Leg(0f, Ramp2Z1, 0f, SummitEdgeZ, SummitY, SummitY, SummitHalfWidth),             // the summit
            // past the lookout's edge the mountain drops away (no rock rises behind it to hide the valley)
            new Leg(0f, SummitEdgeZ, 0f, SummitEdgeZ + 40f, SummitY - 3f, ValleyY + 15f, SummitHalfWidth),
        };

        /// <summary>The footprints (x0, x1, z0, z1) and tops of the climbed pieces: the rock under them never rises over their top.</summary>
        private static readonly (float x0, float x1, float z0, float z1, float top)[] Pieces =
        {
            (-2f, 2f, LedgeZ, LedgeZ + LedgeDepth, LedgeTop),
            (Wall1X - 2f, Wall1X + 2f, Wall1Z, Wall1Z + WallDepth, Terrace2Y),
            (Ledge2X - 2f, Ledge2X + 2f, Ledge2Z, Ledge2Z + LedgeDepth, Terrace2Y + LedgeTop),
            (-2f, 2f, MantleZ, MantleZ + 1.5f, MantleTop),
            (Wall2X - 2f, Wall2X + 2f, Wall2Z, Wall2Z + WallDepth, Terrace5Y),
            (Ledge3X - 2f, Ledge3X + 2f, Ledge3Z, Ledge3Z + LedgeDepth, Terrace6Y),
        };

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Tools/Warrior Woke/Construir Montaña")]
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
            foreach (string f in new[] { ArtFolder, MeshFolder, MaterialFolder }) Ensure(f);
            if (!LoadMaterials()) return false;
            CampaignSetup.Build(); // the summit's state and the lines (ids kept)
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(RootName).transform;
            BuildGround(root);
            BuildObstacles(root);
            BuildBridge(root);
            BuildBounds(root);
            BuildSummit(root);
            BuildVillage(root);
            Scatter(root);
            BuildHorizon(root);
            BuildDressing(root);
            BuildRoute(root);
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            CameraBlockers.Add(root);
            // (2026-11-30) last: the still scenery drawn as a few large meshes (4965 renderers before)
            Debug.Log($"{Tag} Escenario combinado: {SceneryMerger.Merge(root, MergedMeshFile)}.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} Montaña construida en {ScenePath}. Regenera ForestLevelBuilder para abrir su paso norte y StorySetup para el nivel 1.");
            return true;
        }

        // ─── Height ───────────────────────────────────────────────────────────────────

        /// <summary>
        /// The distance (m) from (x, z) to the climb's path, out of its width (0 on it), and the path's floor there: the
        /// nearest leg's floor, the lowest one where two meet.
        /// </summary>
        public static float PathDistance(float x, float z, out float floor)
        {
            floor = 0f;
            float best = float.MaxValue, bestFloor = float.MaxValue;
            var p = new Vector2(x, z);
            foreach (Leg leg in Legs)
            {
                Vector2 ab = leg.B - leg.A;
                float len = ab.magnitude;
                Vector2 dir = len > 0.001f ? ab / len : Vector2.up;
                float along = Vector2.Dot(p - leg.A, dir);
                float across = Mathf.Abs(dir.x * (p.y - leg.A.y) - dir.y * (p.x - leg.A.x));
                float d = Mathf.Max(across - leg.Half, 0f) + Mathf.Max(-along, along - len, 0f);
                float f = Mathf.Lerp(leg.YA, leg.YB, len > 0.001f ? Mathf.Clamp01(along / len) : 0f);
                if (d < best - 0.001f || (Mathf.Abs(d - best) <= 0.001f && f < bestFloor)) { best = d; bestFloor = f; }
            }
            floor = bestFloor;
            return best;
        }

        /// <summary>The way down to the east of the summit: distance (m) from it and its floor there.</summary>
        private static float DescentDistance(float x, float z, out float y)
        {
            y = SummitY - Mathf.Max(x - SummitHalfWidth, 0f) * 0.2f;
            return Mathf.Max(Mathf.Abs(z - DescentZ) - DescentHalf, 0f) + Mathf.Max(x - DescentX1, 0f) + Mathf.Max(SummitHalfWidth - x, 0f) * 10f;
        }

        /// <summary>The rock's rise <paramref name="d"/> m out of a path whose floor is <paramref name="floor"/>.</summary>
        private static float Rim(float x, float z, float d, float floor)
        {
            float n = Mathf.PerlinNoise(x * 0.11f + 3f, z * 0.11f + 17f) - 0.5f;
            float crag = (Mathf.PerlinNoise(x * 0.38f + 51f, z * 0.38f + 23f) - 0.5f) * 2.2f * Mathf.Clamp01(d / 1.5f);
            // (2026-11-28, Axel: "que no se vea tan plana, con escalones y pendientes") past 3 m from the path the rise breaks
            // into strata: flat shelves and steep risers, each 2.6 m; farther out the mountain keeps climbing in slopes
            float rise = Mathf.Min(d * 2.4f, 20f);
            const float stratum = 2.6f;
            float k = rise / stratum, f = k - Mathf.Floor(k);
            float stepped = (Mathf.Floor(k) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, f))) * stratum;
            rise = Mathf.Lerp(rise, stepped, Mathf.Clamp01((d - 3f) / 3f));
            float far = Mathf.Clamp01((d - 12f) / 30f) * (14f + Mathf.PerlinNoise(x * 0.02f + 70f, z * 0.02f + 13f) * 26f);
            return floor + rise + far + n * 2f * Mathf.Min(d, 6f) * 0.8f + crag
                   + (Mathf.PerlinNoise(x * 0.03f + 11f, z * 0.03f + 5f) - 0.5f) * 10f * Mathf.Clamp01((d - 8f) / 8f);
        }

        public static float Height(float x, float z)
        {
            // The lowest rock any leg leaves here: each terrace is cut into the mountain, its walls rising from it
            float h = float.MaxValue;
            var p = new Vector2(x, z);
            foreach (Leg leg in Legs)
            {
                Vector2 ab = leg.B - leg.A;
                float len = ab.magnitude;
                Vector2 dir = len > 0.001f ? ab / len : Vector2.up;
                float along = Vector2.Dot(p - leg.A, dir);
                float across = Mathf.Abs(dir.x * (p.y - leg.A.y) - dir.y * (p.x - leg.A.x));
                float d = Mathf.Max(across - leg.Half, 0f) + Mathf.Max(-along, along - len, 0f);
                float f = Mathf.Lerp(leg.YA, leg.YB, len > 0.001f ? Mathf.Clamp01(along / len) : 0f);
                h = Mathf.Min(h, Rim(x, z, d, f));
            }
            float dd = DescentDistance(x, z, out float descY);
            h = Mathf.Min(h, Rim(x, z, dd, descY));
            // Inside a climbed piece the rock stays under its top (the piece is its face)
            foreach (var piece in Pieces)
                if (x > piece.x0 + 0.02f && x < piece.x1 - 0.02f && z > piece.z0 + 0.02f && z < piece.z1 - 0.02f) h = Mathf.Min(h, piece.top - 0.03f);
            float n = Mathf.PerlinNoise(x * 0.11f + 3f, z * 0.11f + 17f) - 0.5f;
            // The ravine crosses the mountain from side to side
            float inRavine = Mathf.Min(z - RavineZ0, RavineZ1 - z);
            if (inRavine > 0f) h = Mathf.Lerp(h, RiverBed(x, z), Mathf.Clamp01(inRavine / 1.2f));
            // (2026-11-28, Axel: "como en el arroyo, valles") away from the bridge the ravine opens into a valley: by the path its
            // walls stay sheer (the gap is the same), farther out they lean back in stepped slopes down to the stream's banks
            float t = Mathf.Clamp01((Mathf.Abs(x) - 12f) / 25f);
            float bottom = Mathf.Lerp(9.4f - RavineJag(x, z), 6f, t), steep = Mathf.Lerp(40f, 0.6f, t);
            // (2026-11-28, Axel: "las montañas que unen los puentes, que no estén tan planas") the slopes vary: each stretch
            // steeper or gentler, its steps taller or lower, its shelves tilted, knolls and hollows on them
            float vary = Mathf.PerlinNoise(x * 0.045f + 140f, z * 0.045f + 61f);
            float rise = Mathf.Max(0f, Mathf.Abs(z - RiverZ) - bottom) * steep * Mathf.Lerp(1f, 0.55f + vary * 0.9f, t);
            float stair = Mathf.Lerp(2.6f, 1.6f + vary * 2.8f, t);
            float k = rise / stair;
            rise = Mathf.Lerp(rise, (Mathf.Floor(k) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, k - Mathf.Floor(k)))) * stair, t);
            float knolls = (Mathf.PerlinNoise(x * 0.09f + 33f, z * 0.09f + 98f) - 0.5f) * 5f;
            h = Mathf.Min(h, RiverBed(x, z) + rise + (n * 3f + knolls) * t);
            // North of the summit the mountain falls to the valley
            if (z > SummitEdgeZ) h = Mathf.Lerp(h, ValleyHeight(x, z), Mathf.SmoothStep(0f, 1f, (z - SummitEdgeZ - 3f) / 28f));
            // (2026-11-28, Axel: "montes mal renderizados que se ven desde lejos") the mountain's south edge and its sides come
            // down in slopes to the forest's floor and to the valleys: the flat face hung under its edges (Ladera_Bordes) showed
            // from the forest and the fields as a smooth hill with no relief
            float edgeSouth = (z - GroundZ0) * 1.6f;
            float edgeGround = z < SideValleyZ1 ? SideValleyHeight(Mathf.Sign(x) * GroundX, z) : ValleyHeight(x, z) - 0.4f;
            float edgeSide = edgeGround + (GroundX - Mathf.Abs(x)) * 1.6f;
            return Mathf.Min(h, edgeSouth, edgeSide);
        }

        /// <summary>
        /// (2026-11-29, Axel: "paredes irregulares y asimétricas") how far (m) the ravine's wall stands in toward the stream
        /// here: it wanders along each wall on its own (the south wall farther in), never back past the bridge's heads.
        /// </summary>
        private static float RavineJag(float x, float z)
        {
            bool south = z < RiverZ;
            float o = south ? 0f : 57f;
            float jag = Mathf.PerlinNoise(x * 0.13f + 210f + o, o * 0.3f + 4f) * 0.65f + Mathf.PerlinNoise(x * 0.41f + 90f + o, 11f + o) * 0.35f;
            return (south ? 2.2f : 1.3f) * jag;
        }

        /// <summary>The stream's bed across the ravine and the valleys it runs out into: its channel, then banks of stones and earth.</summary>
        public static float RiverBed(float x, float z)
        {
            float dz = Mathf.Abs(z - RiverZ);
            float n = Mathf.PerlinNoise(x * 0.21f + 7f, z * 0.21f + 3f) - 0.5f;
            float bank = Mathf.SmoothStep(0f, 1f, (dz - RiverHalf) / 3f);
            return RavineFloor - 1.2f + bank * (2.4f + n * 1.4f) + n * 0.25f;
        }

        /// <summary>
        /// The valleys the stream runs out into, east and west of the mountain (seen only): its banks, then slopes rising
        /// into wooded hills on both sides, meeting the valley north of the summit.
        /// </summary>
        public static float SideValleyHeight(float x, float z)
        {
            float dz = Mathf.Abs(z - RiverZ);
            float slope = Mathf.Max(0f, dz - RiverHalf - 2f);
            float n = Mathf.PerlinNoise(x * 0.025f + 21f, z * 0.025f + 2f) - 0.5f;
            float h = RiverBed(x, z) + slope * 0.5f + slope * slope * 0.006f + n * 16f * Mathf.Clamp01(slope / 18f);
            if (z > SideValleyZ1 - 15f) h = Mathf.Lerp(h, ValleyHeight(x, z) - 0.4f, Mathf.SmoothStep(0f, 1f, (z - SideValleyZ1 + 15f) / 15f));
            // its south end comes down to the forest's floor: seen from the forest and the fields, wooded land, never a wall
            h = Mathf.Lerp(h, -0.5f, Mathf.SmoothStep(0f, 1f, (SideValleyZ0 + 24f - z) / 24f));
            return h;
        }

        /// <summary>Where the side valleys end (z): south, the mountain's foot; north, the valley of the summit begins.</summary>
        private const float SideValleyZ0 = 56f, SideValleyZ1 = 150f;

        /// <summary>The valley below the summit (seen only): flat around the village, hills on its sides, a ridge behind it.</summary>
        public static float ValleyHeight(float x, float z)
        {
            // (2026-11-28, Axel: "montes mal renderizados que se ven desde lejos") the side hills rise only far from the mountain,
            // around the village: by the mountain they stayed 110 m high and showed over it from the forest and the fields
            float side = Mathf.Pow(Mathf.Clamp01((Mathf.Abs(x - VillageCenter.x * 0.5f) - 80f) / 180f), 1.5f) * 95f * Mathf.SmoothStep(0f, 1f, (z - 250f) / 130f);
            float behind = Mathf.SmoothStep(0f, 1f, (z - 560f) / 120f) * 70f;
            float shoulder = Mathf.SmoothStep(0f, 1f, (215f - z) / 40f) * 15f * Mathf.SmoothStep(0f, 1f, (Mathf.Abs(x) - 30f) / 45f);
            float flat = Mathf.Clamp01((Vector2.Distance(new Vector2(x, z), new Vector2(VillageCenter.x, VillageCenter.z)) - 50f) / 60f);
            float n = (Mathf.PerlinNoise(x * 0.015f + 40f, z * 0.015f + 9f) - 0.5f) * 16f * (0.25f + 0.75f * flat);
            return ValleyY + side + behind + shoulder + n;
        }

        // ─── Materials ────────────────────────────────────────────────────────────────

        private static bool LoadMaterials()
        {
            Materials.Clear();
            foreach (string name in new[] { "Suelo", "Sendero", "Madera", "MaderaOscura", "Piedra", "Tejado", "Laca" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{ForestMaterials}/{name}.mat");
                if (m == null) { Debug.LogError($"{Tag} Falta {ForestMaterials}/{name}.mat: construye el bosque primero."); return false; }
                Materials[name] = m;
            }
            Materials["Roca"] = Mat("Roca", new Color(0.44f, 0.42f, 0.37f), 0.05f);       // the mountain's ground
            Materials["Valle"] = Mat("Valle", new Color(0.33f, 0.37f, 0.26f), 0.02f);     // the valley, far away
            Materials["Campo"] = Mat("Campo", new Color(0.46f, 0.47f, 0.30f), 0.02f);     // the village's fields
            Materials["Yeso"] = Mat("Yeso", new Color(0.62f, 0.58f, 0.50f), 0.05f);       // the village's walls
            Materials["Carbon"] = Mat("Carbon", new Color(0.14f, 0.12f, 0.11f), 0.05f);   // burnt houses
            Materials["Cuerda"] = Mat("Cuerda", new Color(0.45f, 0.38f, 0.26f), 0.05f);   // the bridge's ropes
            Materials["Tablones"] = Mat("Tablones", new Color(0.40f, 0.29f, 0.18f), 0.06f); // the climbed pieces: broken planks (2026-11-28)
            WorldMaterials.Water();
            Materials["Agua"] = AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials.RiverWater);          // the ravine's stream (running water)
            if (Materials["Agua"] == null) { Debug.LogError($"{Tag} Falta {WorldMaterials.RiverWater}."); return false; }
            Materials["Bermellon"] = Mat("Bermellon", new Color(0.42f, 0.10f, 0.07f), 0.1f); // the pagoda, the landmark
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
            m.SetFloat("_EnvironmentReflections", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static GameObject Solid(Transform parent, string name, Mesh mesh, Material material, bool collider, Vector3 position, string layer = "Ground")
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer(layer) };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, string material, bool collider = true,
                                      Quaternion? rotation = null, string layer = "Ground")
            => MetricBox.Create(parent, name, center, size, rotation ?? Quaternion.identity, Materials[material], layer, collider);

        // ─── Ground ───────────────────────────────────────────────────────────────────

        private const float GroundX = 100f, GroundZ0 = 56f, GroundZ1 = 212f;
        /// <summary>How far (x, each side) the ravine's river and the meadows it opens onto reach (seen only).</summary>
        private const float RavineMeadowX = 320f;

        private static void BuildGround(Transform root)
        {
            float cx = 0f, cz = (GroundZ0 + GroundZ1) * 0.5f;
            Mesh ground = SaveMesh(ForestMeshes.HeightField(2f * GroundX, GroundZ1 - GroundZ0, 1f, (x, z) => Height(x + cx, z + cz)), "Suelo");
            Solid(root, "Suelo", ground, Materials["Roca"], true, new Vector3(cx, 0f, cz));
            // (2026-11-21, Axel: "ese monte mal renderizado") the mountain's ground ends high over the forest at its south edge
            // and its sides: seen from the forest and the fields only its surface showed, slabs floating over the trees. A face
            // of rock under each of those edges, down below the forest's floor, makes it the mountain's flank.
            var skirt = new ForestMeshes.Builder(1);
            const float skirtBottom = ValleyY - 5f;
            void Face(Vector3 a0, Vector3 a1)
            {
                Vector3 b0 = new Vector3(a0.x, skirtBottom, a0.z), b1 = new Vector3(a1.x, skirtBottom, a1.z);
                skirt.Quad(0, b0, a0, a1, b1);   // both sides: seen from outside, never a hole from any side
                skirt.Quad(0, b1, a1, a0, b0);
            }
            for (float x = -GroundX; x < GroundX - 0.01f; x += 1f)
                Face(new Vector3(x, Height(x, GroundZ0), GroundZ0), new Vector3(x + 1f, Height(x + 1f, GroundZ0), GroundZ0));
            foreach (float sx in new[] { -GroundX, GroundX })
                for (float z = GroundZ0; z < GroundZ1 - 0.01f; z += 1f)
                    Face(new Vector3(sx, Height(sx, z), z), new Vector3(sx, Height(sx, z + 1f), z + 1f));
            var flank = Solid(root, "Ladera_Bordes", SaveMesh(skirt.Build("Ladera_Bordes"), "Ladera_Bordes"), Materials["Roca"], false, Vector3.zero, "Default");
            flank.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // The valley (seen only): wide, coarse, a little under the mountain where they meet
            const float vx = 340f, vz0 = 150f, vz1 = 760f;
            float vcz = (vz0 + vz1) * 0.5f;
            // (2026-11-28, Axel: "montes mal renderizados que se ven desde lejos") 4 m cells, not 8: its hills read as land, not facets
            Mesh valley = SaveMesh(ForestMeshes.HeightField(2f * vx, vz1 - vz0, 4f, (x, z) => ValleyHeight(x, z + vcz) - 0.4f), "Valle");
            var v = Solid(root, "Valle", valley, Materials["Valle"], false, new Vector3(0f, 0f, vcz), "Default");
            v.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // (2026-11-28) the valleys east and west the ravine's stream runs out into, with a face under their south edge
            foreach (int s in new[] { -1, 1 })
            {
                const float sx0 = GroundX - 1f, sx1 = 340f, cell = 2f;
                float scx = s * (sx0 + sx1) * 0.5f, scz = (SideValleyZ0 + SideValleyZ1) * 0.5f;
                Mesh side = SaveMesh(ForestMeshes.HeightField(sx1 - sx0, SideValleyZ1 - SideValleyZ0, cell, (x, z) => SideValleyHeight(x + scx, z + scz)), s < 0 ? "Valle_Rio_Oeste" : "Valle_Rio_Este");
                var sv = Solid(root, s < 0 ? "Valle_Rio_Oeste" : "Valle_Rio_Este", side, Materials["Valle"], false, new Vector3(scx, 0f, scz), "Default");
                sv.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var edge = new ForestMeshes.Builder(1);
                for (float x = sx0; x < sx1 - 0.01f; x += cell)
                {
                    float xa = s * x, xb = s * (x + cell);
                    Vector3 a0 = new Vector3(xa, SideValleyHeight(xa, SideValleyZ0), SideValleyZ0), a1 = new Vector3(xb, SideValleyHeight(xb, SideValleyZ0), SideValleyZ0);
                    Vector3 b0 = new Vector3(xa, skirtBottom, SideValleyZ0), b1 = new Vector3(xb, skirtBottom, SideValleyZ0);
                    edge.Quad(0, b0, a0, a1, b1);
                    edge.Quad(0, b1, a1, a0, b0);
                }
                string edgeName = s < 0 ? "Valle_Rio_Oeste_Borde" : "Valle_Rio_Este_Borde";
                Solid(root, edgeName, SaveMesh(edge.Build(edgeName), edgeName), Materials["Valle"], false, Vector3.zero, "Default").GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // The path: a strip of earth along each leg of the climb (not on the summit), the lookout and the way down
            for (int i = 0; i < Legs.Length; i++)
            {
                Leg leg = Legs[i];
                if (leg.Half > 4f) continue;
                var points = new List<Vector3>();
                float len = Vector2.Distance(leg.A, leg.B);
                for (float t = 0f; t <= len + 0.01f; t += 2f)
                {
                    Vector2 q = Vector2.Lerp(leg.A, leg.B, len > 0f ? t / len : 0f);
                    points.Add(new Vector3(q.x, 0f, q.y));
                }
                if (points.Count < 2) points.Add(new Vector3(leg.B.x, 0f, leg.B.y));
                float width = Mathf.Min(2f * leg.Half - 1f, 3f);
                Solid(root, $"Sendero_{i + 1}", SaveMesh(ForestMeshes.Ribbon(points, width, Height, 0.03f), $"Sendero_{i + 1}"), Materials["Sendero"], false, Vector3.zero, "Default");
            }
            var summitPath = new List<Vector3> { new Vector3(0f, 0f, Ramp2Z1), new Vector3(0f, 0f, LookoutPoint.z), new Vector3(SummitHalfWidth, 0f, DescentZ), new Vector3(DescentX1 - 1f, 0f, DescentZ) };
            Solid(root, "Sendero_Cima", SaveMesh(ForestMeshes.Ribbon(summitPath, 2.6f, Height, 0.03f), "Sendero_Cima"), Materials["Sendero"], false, Vector3.zero, "Default");
        }

        // ─── The parkour ──────────────────────────────────────────────────────────────

        /// <summary>A standard piece at <paramref name="at"/> (its approach face, on the floor) turned <paramref name="yaw"/>; a box piece gets <paramref name="depth"/>.</summary>
        private static GameObject Obstacle(Transform parent, ParkourObstacleType type, Vector3 at, float yaw, string material, string name, float depth = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), parent);
            go.name = name;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            if (depth > 0f) ParkourObstaclePrefabs.SetBoxSize(go, ParkourStandard.PrefabWidth, ParkourStandard.Spec(type).Height, depth);
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = Materials[material];
            return go;
        }

        /// <summary>
        /// The climb's parkour (2026-11-20), in the order it is met: the rock step, a fallen trunk across the first terrace
        /// (a medium vault), the first climbing wall, a fallen slab to slide under on the second terrace, the ledge at its west
        /// end, the bridge's gap (BuildBridge), the fallen trunk to slide under, the rock block (mantle), the second climbing
        /// wall and the last ledge before the ramp to the summit.
        /// </summary>
        private static void BuildObstacles(Transform root)
        {
            // (2026-11-28, Axel: "no se distingue dónde subir"; "como madera destruida para que tengan sentido") every piece
            // the climb goes up is a wrecked wooden platform or plank wall (Tablones), not rock like the cliff around it
            var parkour = new GameObject("Parkour").transform;
            parkour.SetParent(root, false);
            Obstacle(parkour, ParkourObstacleType.Ledge, new Vector3(0f, 0f, LedgeZ), 0f, "Tablones", "Escalon_Roca", LedgeDepth);
            // Right, along the first terrace: a trunk fallen across it (vaulted at a run), seen as a log
            Obstacle(parkour, ParkourObstacleType.MediumVault, new Vector3(VaultX, LedgeTop, Terrace1Z), 90f, "MaderaOscura", "Tronco_Atravesado");
            var log = new ForestMeshes.Builder(1);
            log.Cylinder(0, Vector3.zero, 0.42f, 0.34f, 5.2f, 9);
            Mesh logMesh = SaveMesh(log.Build("Tronco_Corto"), "Tronco_Corto");
            var lying = Solid(parkour, "Tronco_Atravesado_Visible", logMesh, Materials["MaderaOscura"], false, Vector3.zero, "Default");
            lying.transform.rotation = Quaternion.Euler(90f, 0f, 4f);   // along Z, across the terrace
            lying.transform.position = new Vector3(VaultX + 0.15f, LedgeTop + 0.6f, Terrace1Z - 2.6f);
            // The first climbing wall, up to the second terrace
            Obstacle(parkour, ParkourObstacleType.ClimbWall, new Vector3(Wall1X, LedgeTop, Wall1Z), 0f, "Tablones", "Muro_Roca_1", WallDepth);
            // (2026-11-28, Axel: "tu pinche viga que tienes que deslizarte") no slab to slide under along the second terrace
            // The ledge at its west end, up north toward the bridge
            Obstacle(parkour, ParkourObstacleType.Ledge, new Vector3(Ledge2X, Terrace2Y, Ledge2Z), 0f, "Tablones", "Escalon_Terraza", LedgeDepth);
            // (2026-11-28) nor a fallen trunk past the bridge. (2026-11-29, Axel: "al pasar el puente roto, unas piedras para
            // deslizarse, ya que las piedras bloquean el camino") a slab of the landslide came down across the way past the
            // bridge, wedged between two boulders: a standard slide bar under it (1.1 m clear), the rock closed above
            Obstacle(parkour, ParkourObstacleType.SlideBar, new Vector3(0f, BridgeY, SlideZ), 0f, "Piedra", "Losa_Deslizar");
            Box(parkour, "Losa_Deslizar_Cierre", new Vector3(0f, BridgeY + 2.6f, SlideZ), new Vector3(4f, 2.4f, 0.6f), "Piedra").GetComponent<MeshRenderer>().enabled = false;
            // The rock block: a standard mantle; then left to the second climbing wall and right to the last ledge
            Obstacle(parkour, ParkourObstacleType.Mantle, new Vector3(0f, BridgeY, MantleZ), 0f, "Tablones", "Bloque_Roca");
            Obstacle(parkour, ParkourObstacleType.ClimbWall, new Vector3(Wall2X, MantleTop, Wall2Z), 0f, "Tablones", "Muro_Roca_2", WallDepth);
            Obstacle(parkour, ParkourObstacleType.Ledge, new Vector3(Ledge3X, Terrace5Y, Ledge3Z), 0f, "Tablones", "Cornisa_Final", LedgeDepth);

            // (2026-11-28, Axel: "no se distingue dónde subir") a torch on the top corner of every climbed piece, facing the
            // way it is approached: from below its flame marks where to go up, and its light shows the planks
            var torchMats = new Dictionary<string, Material> { ["Vigas"] = Materials["MaderaOscura"], ["Carbon"] = Materials["Carbon"] };
            var torches = new GameObject("Antorchas_Subida").transform;
            torches.SetParent(root, false);
            for (int i = 0; i < Pieces.Length; i++)
            {
                var piece = Pieces[i];
                TownDressing.Torch(torchMats, torches, $"Antorcha_{i}", new Vector3(piece.x1 - 0.25f, piece.top + 0.5f, piece.z0 + 0.2f), Vector3.back, 10f, 2.6f);
            }

            // (2026-11-28, Axel: "en la sección de la cornisa todavía sigo sin saber") a hint before every piece of the climb:
            // which way it is, what it is and the keys, as the settlement and the village do
            var hints = new GameObject("Avisos").transform;
            hints.SetParent(root, false);
            void Hint(string name, float x0, float x1, float floor, float z0, float z1, string text)
            {
                var go = new GameObject(name) { layer = LayerMask.NameToLayer("Ignore Raycast") };
                go.transform.SetParent(hints, false);
                go.transform.position = new Vector3((x0 + x1) * 0.5f, floor + 1.5f, (z0 + z1) * 0.5f);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(x1 - x0, 4f, z1 - z0);
                go.AddComponent<TutorialZone>().Text = text;
            }
            Hint("Aviso_Escalon", -4f, 4f, 0f, LedgeZ - 7f, LedgeZ, "[CORNISA] Al frente, el escalón de tablones con la antorcha: ESPACIO para agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Tronco", 3f, VaultX, LedgeTop, Terrace1Z - 2f, Terrace1Z + 2f, "[VAULT] Corre hacia el tronco y pulsa ESPACIO para saltarlo");
            Hint("Aviso_Muro_1", VaultX + 2f, Wall1X + 2f, LedgeTop, Terrace1Z - 2f, Wall1Z, "[ESCALAR] Al final de la terraza, a la izquierda: el muro de tablones con la antorcha. Corre hacia él, ESPACIO para saltar y agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Cornisa", Ledge2X - 4f, SlabX - 3f, Terrace2Y, Terrace2Z - 2f, Ledge2Z, "[CORNISA] Al final de la terraza, a la derecha: la cornisa de tablones con la antorcha. ESPACIO para agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Puente", -2f, 2f, BridgeY, Terrace3Z + 2f, GapZ0, "[SALTAR] El puente está roto: corre con SHIFT y salta con ESPACIO al otro lado");
            Hint("Aviso_Losa", -2f, 2f, BridgeY, GapZ1 + 2f, SlideZ, "[DESLIZARSE] Corre y pulsa C para pasar bajo la losa caída");
            Hint("Aviso_Bloque", -2f, 2f, BridgeY, SlideZ + 1f, MantleZ, "[SUBIR] Pulsa ESPACIO frente al bloque de tablones para subir");
            Hint("Aviso_Muro_2", Wall2X - 4f, -2f, MantleTop, Terrace4Z - 2f, Wall2Z, "[ESCALAR] Al final de la terraza, a la derecha: el muro de tablones con la antorcha. ESPACIO para saltar y agarrarte y ESPACIO otra vez para subir");
            Hint("Aviso_Cornisa_Final", Wall2X + 4f, Ledge3X + 4f, Terrace5Y, Terrace5Z - 2f, Ledge3Z, "[CORNISA] Al final de la terraza, a la izquierda: la última cornisa de tablones. ESPACIO para agarrarte y ESPACIO otra vez para subir");

            // The climb's own light, from the gorge to the last ramp (it overlaps the summit's zone, which takes over there)
            var state = AssetDatabase.LoadAssetAtPath<EnvironmentState>(CampaignSetup.ClimbStatePath);
            var zoneGo = new GameObject("Ambiente_Subida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(root, false);
            const float zx0 = -24f, zx1 = 28f, zz0 = SouthZ - 2f, zz1 = Ramp2Z1 - 2f;
            zoneGo.transform.position = new Vector3((zx0 + zx1) * 0.5f, 10f, (zz0 + zz1) * 0.5f);
            var zoneBox = zoneGo.AddComponent<BoxCollider>();
            zoneBox.isTrigger = true;
            zoneBox.size = new Vector3(zx1 - zx0, 50f, zz1 - zz0);
            var zone = zoneGo.AddComponent<EnvironmentZone>();
            zone.State = state;
            zone.BlendSeconds = 3f;
        }

        /// <summary>The broken bridge over the ravine: planks on two beams, rope rails, and 2 m missing in the middle.</summary>
        private static void BuildBridge(Transform root)
        {
            var bridge = new GameObject("Puente").transform;
            bridge.SetParent(root, false);
            const float width = 3.6f, deck = 0.3f;
            foreach ((string name, float z0, float z1) in new[] { ("Sur", RavineZ0 - 1f, GapZ0), ("Norte", GapZ1, RavineZ1 + 1f) })
            {
                float len = z1 - z0, cz = (z0 + z1) * 0.5f;
                Box(bridge, "Tablas_" + name, new Vector3(0f, BridgeY - deck * 0.5f, cz), new Vector3(width, deck, len), "Tablones");
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(bridge, $"Viga_{name}_{s}", new Vector3(s * (width * 0.5f - 0.15f), BridgeY - deck - 0.2f, cz), new Vector3(0.3f, 0.4f, len), "MaderaOscura", collider: false);
                    Box(bridge, $"Cuerda_{name}_{s}", new Vector3(s * (width * 0.5f + 0.05f), BridgeY + 1.0f, cz), new Vector3(0.06f, 0.06f, len), "Cuerda", collider: false);
                    for (float z = z0 + 0.5f; z <= z1 - 0.4f; z += 3f)
                        Box(bridge, $"Poste_{name}_{s}_{z:0}", new Vector3(s * (width * 0.5f + 0.05f), BridgeY + 0.5f, z), new Vector3(0.14f, 1.0f, 0.14f), "MaderaOscura", collider: false);
                }
            }
            // The broken ends: planks hanging into the ravine, and a rope hanging
            Box(bridge, "Tabla_Colgante_A", new Vector3(-0.6f, BridgeY - 0.9f, GapZ0 + 0.15f), new Vector3(0.8f, 1.6f, 0.06f), "Madera", collider: false, rotation: Quaternion.Euler(12f, 0f, 8f));
            Box(bridge, "Tabla_Colgante_B", new Vector3(0.7f, BridgeY - 0.7f, GapZ1 - 0.15f), new Vector3(0.7f, 1.2f, 0.06f), "Madera", collider: false, rotation: Quaternion.Euler(-10f, 0f, -6f));
            Box(bridge, "Cuerda_Rota", new Vector3(width * 0.5f + 0.05f, BridgeY - 0.6f, GapZ0 + 0.2f), new Vector3(0.05f, 3.2f, 0.05f), "Cuerda", collider: false, rotation: Quaternion.Euler(8f, 0f, 0f));
            // (2026-11-28, Axel: "se ve perfectamente cortado a la mitad") the broken ends splinter: planks of uneven length
            // stick out over the gap, some sagging, a few hanging by a nail (no colliders: the deck's edge is where it was)
            var rng = new System.Random(1128);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            const int planks = 6;
            float plankWidth = width / planks;
            foreach ((string end, float edge, float dir) in new[] { ("Sur", GapZ0, 1f), ("Norte", GapZ1, -1f) })
                for (int k = 0; k < planks; k++)
                {
                    float over = R(0.1f, 0.85f), sag = R(-4f, 22f);
                    float x = -width * 0.5f + plankWidth * (k + 0.5f) + R(-0.03f, 0.03f);
                    var rot = Quaternion.Euler(dir * sag, R(-5f, 5f), R(-3f, 3f));
                    Vector3 hinge = new Vector3(x, BridgeY - deck * 0.5f, edge - dir * 0.3f);
                    float length = Mathf.Round((over + 0.3f) * 10f) / 10f;   // in steps: one mesh per size (MetricBox)
                    Box(bridge, $"Astilla_{end}_{k}", hinge + rot * new Vector3(0f, 0f, dir * length * 0.5f), new Vector3(plankWidth - 0.04f, deck * 0.7f, length),
                        "Tablones", collider: false, rotation: rot);
                }
            // The beams under the deck snapped too: their stubs stick out at the gap
            foreach ((string end, float edge, float dir) in new[] { ("Sur", GapZ0, 1f), ("Norte", GapZ1, -1f) })
                for (int s = -1; s <= 1; s += 2)
                    Box(bridge, $"Viga_Rota_{end}_{s}", new Vector3(s * (width * 0.5f - 0.15f), BridgeY - deck - 0.25f, edge + dir * 0.3f), new Vector3(0.3f, 0.4f, 0.6f),
                        "MaderaOscura", collider: false, rotation: Quaternion.Euler(dir * 14f, 0f, s * 6f));

            // (2026-11-29, Axel: "extremos astillados, vigas expuestas y fragmentos colgando") the cross joists under the deck
            // show at each broken end, one snapped and hanging; planks hang on their ropes into the ravine
            foreach ((string end, float edge, float dir) in new[] { ("Sur", GapZ0, 1f), ("Norte", GapZ1, -1f) })
            {
                Box(bridge, $"Travesano_{end}", new Vector3(0f, BridgeY - deck - 0.12f, edge - dir * 0.2f), new Vector3(width + 0.6f, 0.18f, 0.18f), "MaderaOscura",
                    collider: false, rotation: Quaternion.Euler(0f, R(-3f, 3f), R(-2f, 2f)));
                Box(bridge, $"Travesano_Roto_{end}", new Vector3(R(-0.8f, 0.8f), BridgeY - deck - 0.9f, edge + dir * 0.25f), new Vector3(0.18f, 1.4f, 0.18f), "MaderaOscura",
                    collider: false, rotation: Quaternion.Euler(dir * R(15f, 30f), 0f, R(-25f, 25f)));
                for (int k = 0; k < 2; k++)
                {
                    float x = R(-1.4f, 1.4f), drop = R(1.2f, 2.6f);
                    Vector3 top = new Vector3(x, BridgeY - deck, edge - dir * 0.1f);
                    Box(bridge, $"Cuerda_Fragmento_{end}_{k}", top - Vector3.up * drop * 0.5f, new Vector3(0.03f, Mathf.Round(drop * 10f) / 10f, 0.03f), "Cuerda", collider: false);
                    Box(bridge, $"Fragmento_{end}_{k}", top - Vector3.up * (drop + 0.25f), new Vector3(0.6f, 0.5f, 0.05f), "Tablones", collider: false,
                        rotation: Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-20f, 20f)));
                }
            }
            BuildStream(bridge);
            // Rails nobody falls over by accident: invisible walls along the bridge (the gap is the only way down)
            for (int s = -1; s <= 1; s += 2)
                Box(bridge, $"Baranda_{s}", new Vector3(s * (width * 0.5f + 0.25f), BridgeY + 1.5f, (RavineZ0 + RavineZ1) * 0.5f), new Vector3(0.5f, 3f, RavineZ1 - RavineZ0 + 2f), "Madera", collider: true).GetComponent<MeshRenderer>().enabled = false;
            // A fall into the ravine is death (GDD §5.12): its floor is 36 m down; this limit catches the body before it
            var fall = new GameObject("Barranco") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(bridge, false);
            fall.transform.position = new Vector3(0f, BridgeY - 14f, (RavineZ0 + RavineZ1) * 0.5f);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(60f, 4f, RavineZ1 - RavineZ0 - 1f);
            fall.AddComponent<KillZone>();
            // The checkpoint on the second terrace, past the first climbing wall and the slab (GDD §10: after the important parts)
            var cp = new GameObject(Checkpoint3Id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            cp.transform.SetParent(root, false);
            cp.transform.SetPositionAndRotation(new Vector3(Checkpoint3X, Terrace2Y, Checkpoint3Z), Quaternion.identity);
            var cpBox = cp.AddComponent<BoxCollider>();
            cpBox.isTrigger = true;
            cpBox.center = new Vector3(0f, 1.5f, 0f);
            cpBox.size = new Vector3(1f, 3f, 6f);   // across the second terrace (it runs west)
            cp.AddComponent<Checkpoint>().Id = Checkpoint3Id;
        }

        /// <summary>
        /// (2026-11-28, Axel: "como en el arroyo, no simplemente un río mal renderizado; valles o pueblos lejanos") the stream
        /// at the ravine's floor: running water in its channel from one valley to the other, stones and boulders along its
        /// banks and in it, cedars on the valleys' slopes, and a hamlet on each valley's north bank.
        /// </summary>
        private static void BuildStream(Transform bridge)
        {
            var stream = new GameObject("Arroyo").transform;
            stream.SetParent(bridge, false);
            var water = Box(stream, "Agua", new Vector3(0f, RiverSurface, RiverZ), new Vector3(2f * RavineMeadowX, 0.05f, 2f * RiverHalf + 1.2f), "Agua", collider: false);
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject[] rocks = System.Array.ConvertAll(Prefabs("Roca", 4), MountainRockPrefab), cedars = Prefabs("Cedro", 3);
            var rng = new System.Random(2811);
            float R() => (float)rng.NextDouble();
            GameObject Place(GameObject prefab, Vector3 at, float scale, bool tilt)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stream);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(tilt ? R() * 20f : 0f, R() * 360f, tilt ? R() * 20f : 0f));
                go.transform.localScale = Vector3.one * scale;
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
            int stones = 0;
            if (rocks.Length > 0)
                for (float x = -RavineMeadowX + 4f; x < RavineMeadowX - 4f; x += 4f + R() * 4f)
                {
                    // the banks: stones on both sides of the water, some half in it
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float z = RiverZ + s * (RiverHalf + R() * 2.5f - 0.3f);
                        float scale = 0.7f + R() * 1.3f;
                        Place(rocks[rng.Next(rocks.Length)], new Vector3(x + R() * 2f, RiverBed(x, z) - 0.3f * scale, z), scale, true);
                        stones++;
                    }
                    // now and then a boulder in the current
                    if (R() < 0.25f)
                    {
                        float z = RiverZ + (R() - 0.5f) * RiverHalf;
                        Place(rocks[rng.Next(rocks.Length)], new Vector3(x, RiverSurface - 0.5f, z), 1.2f + R() * 1.2f, true);
                        stones++;
                    }
                }
            // Cedars on the side valleys' slopes, fewer near the water
            int trees = 0;
            if (cedars.Length > 0)
                for (int i = 0; i < 420; i++)
                {
                    float side = R() < 0.5f ? -1f : 1f;
                    float x = side * (GroundX + 6f + R() * (RavineMeadowX - GroundX - 10f)), z = SideValleyZ0 + 2f + R() * (SideValleyZ1 - SideValleyZ0 - 4f);
                    float dz = Mathf.Abs(z - RiverZ);
                    if (dz < RiverHalf + 6f || R() > Mathf.Clamp01((dz - 6f) / 20f)) continue;
                    if (Mathf.Abs(x - side * HamletX) < 26f && z > HamletZ - 14f && z < HamletZ + 14f) continue;
                    Place(cedars[rng.Next(cedars.Length)], new Vector3(x, SideValleyHeight(x, z) - 0.3f, z), 1f + R() * 0.6f, false);
                    trees++;
                }
            // A hamlet on each valley's north bank, its houses stepped up the slope, smoke from one of them
            Mesh roof = SaveMesh(Roof(8f, 11f, 3.2f, 0.8f), "Caserio_Tejado");
            foreach (int s in new[] { -1, 1 })
            {
                var hamlet = new GameObject(s < 0 ? "Caserio_Oeste" : "Caserio_Este").transform;
                hamlet.SetParent(stream, false);
                for (int k = 0; k < 6; k++)
                {
                    float x = s * HamletX + (k % 3 - 1) * 12f + (R() - 0.5f) * 3f, z = HamletZ + (k / 3) * 11f + (R() - 0.5f) * 3f;
                    float y = Mathf.Min(SideValleyHeight(x - 3f, z - 4f), SideValleyHeight(x + 3f, z + 4f)) - 0.3f;
                    float yaw = (R() - 0.5f) * 20f + (s < 0 ? 0f : 180f);
                    GameObject house = Box(hamlet, $"Casa_{k}", new Vector3(x, y + 2.5f, z), new Vector3(8f, 5f, 11f), k % 3 == 0 ? "Madera" : "Yeso", collider: false,
                                           rotation: Quaternion.Euler(0f, yaw, 0f), layer: "Default");
                    house.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    var top = new GameObject($"Casa_{k}_Tejado");
                    top.transform.SetParent(hamlet, false);
                    top.transform.SetPositionAndRotation(new Vector3(x, y + 5f, z), Quaternion.Euler(0f, yaw, 0f));
                    top.AddComponent<MeshFilter>().sharedMesh = roof;
                    var r = top.AddComponent<MeshRenderer>();
                    r.sharedMaterial = Materials["Tejado"];
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(top, StaticEditorFlags.BatchingStatic);
                }
                var blend = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
                if (blend != null)
                    Smoke(hamlet, "Humo", new Vector3(s * HamletX, SideValleyHeight(s * HamletX, HamletZ) + 6f, HamletZ), blend);
            }
            Debug.Log($"{Tag} Arroyo: {stones} piedras, {trees} cedros en sus valles y dos caseríos.");
        }

        // ─── The land around level 1 ─────────────────────────────────────────────────

        /// <summary>The ground of each scene of level 1 (seen together): its footprint and its height.</summary>
        private static readonly (float x0, float x1, float z0, float z1, System.Func<float, float, float> h)[] Footprints =
        {
            (-75f, 75f, -382f, -198f, (x, z) => 0f),                                   // the settlement and its south forest
            (-65f, 65f, -200f, -60f, (x, z) => CamposLevelBuilder.Height(x, z)),       // the fields
            (-75f, 75f, -65f, 65f, (x, z) => ForestLevelBuilder.Height(x, z)),         // the forest
            (-100f, 100f, 56f, 212f, Height),                                          // the mountain
            (-340f, -99f, 56f, 150f, SideValleyHeight), (99f, 340f, 56f, 150f, SideValleyHeight),
            (-340f, 340f, 150f, 758f, (x, z) => ValleyHeight(x, z) - 0.4f),           // the valley of the village
        };

        /// <summary>
        /// (2026-11-28, Axel: "al salir del arrozal se ven montes donde no se ve nada y se ve el fondo gris; ponle monte o
        /// tierra") the land beyond the scenes' grounds: past the fields', the forest's and the settlement's sides there was
        /// nothing, only the grey sky. From each ground's edge, at its height, wooded hills rise away; under the grounds it
        /// sinks out of sight. Seen only: no collider, no shadows.
        /// </summary>
        public static float HorizonHeight(float x, float z)
        {
            float best = float.MaxValue, edgeH = 0f, under = float.MaxValue;
            bool inside = false;
            foreach (var f in Footprints)
            {
                float dx = Mathf.Max(f.x0 - x, 0f, x - f.x1), dz = Mathf.Max(f.z0 - z, 0f, z - f.z1);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d <= 0f)
                {
                    inside = true;
                    float depth = Mathf.Min(x - f.x0, f.x1 - x, z - f.z0, f.z1 - z);
                    under = Mathf.Min(under, depth > 12f ? -90f : f.h(x, z) - 6f);
                    continue;
                }
                if (d < best)
                {
                    best = d;
                    edgeH = f.h(Mathf.Clamp(x, f.x0, f.x1), Mathf.Clamp(z, f.z0, f.z1));
                }
            }
            if (inside) return under;
            float n = Mathf.PerlinNoise(x * 0.012f + 91f, z * 0.012f + 37f) - 0.5f;
            return edgeH - 1.5f + best * 0.22f + Mathf.SmoothStep(0f, 1f, best / 220f) * 60f + n * 34f * Mathf.Clamp01(best / 90f);
        }

        private static void BuildHorizon(Transform root)
        {
            const float x0 = -820f, x1 = 820f, z0 = -520f, z1 = 1000f;
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            Mesh mesh = SaveMesh(ForestMeshes.HeightField(x1 - x0, z1 - z0, 10f, (x, z) => HorizonHeight(x + cx, z + cz)), "Horizonte");
            var go = Solid(root, "Horizonte", mesh, Materials["Valle"], false, new Vector3(cx, 0f, cz), "Default");
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject[] cedars = Prefabs("Cedro", 3);
            if (cedars.Length == 0) return;
            var rng = new System.Random(1129);
            float R() => (float)rng.NextDouble();
            int trees = 0;
            for (int i = 0; i < 6000 && trees < 520; i++)
            {
                float px = Mathf.Lerp(x0 + 20f, x1 - 20f, R()), pz = Mathf.Lerp(z0 + 20f, z1 - 20f, R());
                float py = HorizonHeight(px, pz);
                if (py < -20f) continue;                       // under a ground
                bool near = false;                              // never on a ground, nor within 6 m of one
                foreach (var f in Footprints)
                    if (px > f.x0 - 6f && px < f.x1 + 6f && pz > f.z0 - 6f && pz < f.z1 + 6f) { near = true; break; }
                if (near) continue;
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(cedars[rng.Next(cedars.Length)], go.transform);
                tree.transform.SetPositionAndRotation(new Vector3(px, py - 0.4f, pz), Quaternion.Euler(0f, R() * 360f, 0f));
                tree.transform.localScale = Vector3.one * (1.2f + R() * 0.8f);
                foreach (Renderer r in tree.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                foreach (Collider c in tree.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                trees++;
            }
            Debug.Log($"{Tag} Horizonte: colinas alrededor del nivel 1 con {trees} cedros.");
        }

        /// <summary>The hamlets in the side valleys: how far out (x, each side) and where on the north bank (z).</summary>
        private const float HamletX = 215f, HamletZ = 134f;

        /// <summary>Invisible walls along the gorge where the rock beside the parkour could be climbed around, and around the summit.</summary>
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
            // (2026-11-30, Axel: "no debería poder ir en línea recta en la montaña") the rock beside the zigzag could still be
            // walked or jumped up straight to the summit: a wall on every edge of PlayArea but the gorge's entry from the forest,
            // from under the gorge to over the highest rock, so only the terraces and their parkour lead up
            for (int i = 0; i < PlayArea.Length; i++)
            {
                Vector2 a = PlayArea[i], b = PlayArea[(i + 1) % PlayArea.Length];
                if (Mathf.Approximately(a.y, SouthZ) && Mathf.Approximately(b.y, SouthZ)) continue;
                var w = new GameObject($"Contorno_{i}") { layer = LayerMask.NameToLayer("Ground") };
                w.transform.SetParent(bounds, false);
                w.transform.SetPositionAndRotation(new Vector3((a.x + b.x) * 0.5f, 18f, (a.y + b.y) * 0.5f), Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y)));
                w.AddComponent<BoxCollider>().size = new Vector3(1f, 44f, Vector2.Distance(a, b) + 1f);
                LevelEdges.Notice(w);
            }
            // Along the parkour (the step, the ravine, the trunk and the block): no way around them
            // (the first terrace and the fourth turn off them: the walls stop where they begin)
            foreach ((float z0, float z1, float y, int s) in new[] { (LedgeZ - 4f, Terrace1Z - 2.2f, 1f, -1), (LedgeZ - 4f, Terrace1Z - 2.2f, 1f, 1),
                                                                      (RavineZ1, Terrace4Z - 2.2f, BridgeY + 1f, -1), (RavineZ1, Terrace4Z + 2.2f, BridgeY + 1f, 1) })
                Wall($"Lado_{z0:0}_{s}", new Vector3(s * 2.5f, y + 4f, (z0 + z1) * 0.5f), new Vector3(1f, 12f, z1 - z0));
            // P54: the gorge's entry, over its steep sides: the forest's ground goes on under them and must lead nowhere
            for (int s = -1; s <= 1; s += 2)
                Wall($"Entrada_{(s < 0 ? "Oeste" : "Este")}", new Vector3(s * 9.5f, 11f, (SouthZ + 0.5f + 72f) * 0.5f), new Vector3(1f, 28f, 72f - SouthZ - 0.5f));
            // The summit's edge over the cliff, and its west side; the way down's end
            Wall("Cima_Norte", new Vector3(4f, SummitY + 2f, SummitEdgeZ - 0.2f), new Vector3(2f * SummitHalfWidth + 12f, 6f, 1f));   // (to x 18: past it the mountain drops)
            Wall("Cima_Oeste", new Vector3(-SummitHalfWidth - 0.5f, SummitY + 2f, (Ramp2Z1 + SummitEdgeZ) * 0.5f), new Vector3(1f, 6f, SummitEdgeZ - Ramp2Z1 + 4f));
            Wall("Bajada_Fin", new Vector3(DescentX1 + 0.5f, SummitY, DescentZ), new Vector3(1f, 10f, 2f * DescentHalf + 2f));
            // Beyond the edge nobody lands anywhere: the cliff ends in a fall limit
            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            fall.transform.position = new Vector3(0f, -20f, 158f);   // (since 2026-11-20 under the whole mountain: its terraces reach x -18 and 21)
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(240f, 4f, 204f);
            fall.AddComponent<KillZone>();
        }

        // ─── The summit ───────────────────────────────────────────────────────────────

        private static void BuildSummit(Transform root)
        {
            var summit = new GameObject(LookoutName).transform;
            summit.SetParent(root, false);
            // The old torii at the edge, framing the valley; a fence of posts and a rope along the edge
            var torii = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Torii.prefab");
            if (torii != null)
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(torii, summit);
                t.name = "Torii_Mirador";
                t.transform.SetPositionAndRotation(new Vector3(0f, SummitY, SummitEdgeZ - 3.2f), Quaternion.identity);
                t.transform.localScale = Vector3.one * 0.8f;
            }
            // (2026-11-28, Axel: "la valla al terminar la misión 1 está flotando") each post stands on the ground under it (the
            // rock starts falling toward the valley at the edge) and sinks 0.3 m into it; the rope runs post to post
            const float fenceZ = SummitEdgeZ - 1.4f;
            Vector3? last = null;
            for (float x = -SummitHalfWidth + 0.5f; x <= SummitHalfWidth - 0.4f; x += 1.5f)
            {
                float y = Height(x, fenceZ);
                Box(summit, $"Valla_{x:0.0}", new Vector3(x, y + 0.35f, fenceZ), new Vector3(0.14f, 1.3f, 0.14f), "MaderaOscura", collider: false);
                var top = new Vector3(x, y + 0.85f, fenceZ);
                if (last.HasValue)
                {
                    Vector3 a = last.Value, mid = (a + top) * 0.5f;
                    Box(summit, $"Valla_Cuerda_{x:0.0}", mid, new Vector3(0.05f, 0.05f, Vector3.Distance(a, top)), "Cuerda", collider: false, rotation: Quaternion.LookRotation(top - a));
                }
                last = top;
            }
            // A stone lantern and a small marker by the way down
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Linterna.prefab");
            if (lantern != null)
                foreach (Vector3 at in new[] { new Vector3(-5.5f, SummitY, 168f), new Vector3(SummitHalfWidth - 0.6f, SummitY, DescentZ + DescentHalf + 0.6f) })
                    ((GameObject)PrefabUtility.InstantiatePrefab(lantern, summit)).transform.position = at;
            Box(summit, "Hito", new Vector3(SummitHalfWidth + 3f, Height(SummitHalfWidth + 3f, DescentZ - 2.2f) + 0.6f, DescentZ - 2.2f), new Vector3(0.35f, 1.2f, 0.25f), "Piedra", collider: false);

            // The summit's light: a thin haze, so the village is seen
            var state = AssetDatabase.LoadAssetAtPath<EnvironmentState>(CampaignSetup.SummitStatePath);
            var zoneGo = new GameObject(SummitZoneName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(summit, false);
            zoneGo.transform.position = new Vector3(DescentX1 * 0.5f, SummitY + 6f, (Ramp2Z1 - 4f + SummitEdgeZ) * 0.5f);
            var zoneBox = zoneGo.AddComponent<BoxCollider>();
            zoneBox.isTrigger = true;
            zoneBox.size = new Vector3(DescentX1 + 2f * SummitHalfWidth + 4f, 16f, SummitEdgeZ - Ramp2Z1 + 6f);
            var zone = zoneGo.AddComponent<EnvironmentZone>();
            zone.State = state;
            zone.BlendSeconds = 3f;

            // The moment on the lookout: the camera frames the village through the torii, the narrator says where to go
            var cima = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignSetup.LinesFolder}/N1_Cima.asset");
            var camino = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignSetup.LinesFolder}/N1_Camino.asset");
            if (cima == null || camino == null) Debug.LogError($"{Tag} Faltan las líneas N1_Cima y N1_Camino (CampaignSetup).");
            var seqGo = new GameObject(SequenceName);
            seqGo.transform.SetParent(summit, false);
            var seq = seqGo.AddComponent<StorySequence>();
            Vector3 eye = new Vector3(1.2f, SummitY + 2.3f, LookoutPoint.z - 4.5f);
            Vector3 look = VillageCenter + new Vector3(0f, 14f, 0f);
            Vector3 high = new Vector3(-0.5f, SummitY + 3.6f, SummitEdgeZ - 6.5f);
            seq.Steps = new[]
            {
                new StorySequence.Step { Kind = StorySequence.StepKind.Lock },
                new StorySequence.Step { Kind = StorySequence.StepKind.Shot, Seconds = 2.2f, Position = eye, LookAt = look },
                new StorySequence.Step { Kind = StorySequence.StepKind.Say, Line = cima },
                new StorySequence.Step { Kind = StorySequence.StepKind.Shot, Seconds = 5f, Position = high, LookAt = look + new Vector3(0f, -6f, 0f) },
                new StorySequence.Step { Kind = StorySequence.StepKind.WaitNarration },
                new StorySequence.Step { Kind = StorySequence.StepKind.Say, Line = camino },
                new StorySequence.Step { Kind = StorySequence.StepKind.WaitNarration },
                new StorySequence.Step { Kind = StorySequence.StepKind.Wait, Seconds = 1f },
                new StorySequence.Step { Kind = StorySequence.StepKind.EndShot, Seconds = 1.5f },
                new StorySequence.Step { Kind = StorySequence.StepKind.Unlock },
            };
            var trigGo = new GameObject("Disparador_Mirador") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            trigGo.transform.SetParent(summit, false);
            trigGo.transform.position = new Vector3(0f, SummitY, LookoutPoint.z - 4f);
            var trigBox = trigGo.AddComponent<BoxCollider>();
            trigBox.isTrigger = true;
            trigBox.center = new Vector3(0f, 1.5f, 0f);
            trigBox.size = new Vector3(2f * SummitHalfWidth, 3f, 1.5f);
            var trigger = trigGo.AddComponent<StoryTrigger>();
            trigger.Sequence = seq;
            trigger.OnlyInChapter = 0;

            // The level's exit on the lookout itself (2026-11-23, Axel: reaching the place of the village passes to the next
            // mission by itself): from the lookout's trigger to the edge, so it is entered with the moment and never before
            // it; LevelExit waits for the moment to end, then passes
            float exitZ0 = trigGo.transform.position.z - trigBox.size.z * 0.5f, exitZ1 = SummitEdgeZ - 0.5f;
            var exitGo = new GameObject(ExitName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            exitGo.transform.SetParent(root, false);
            exitGo.transform.SetPositionAndRotation(new Vector3(0f, SummitY, (exitZ0 + exitZ1) * 0.5f), Quaternion.identity);
            var exitBox = exitGo.AddComponent<BoxCollider>();
            exitBox.isTrigger = true;
            exitBox.center = new Vector3(0f, 1.5f, 0f);
            exitBox.size = new Vector3(2f * SummitHalfWidth, 3f, exitZ1 - exitZ0);
            exitGo.AddComponent<LevelExit>().Level = 0;
        }

        // ─── The village far away ─────────────────────────────────────────────────────

        /// <summary>A gabled roof (two slopes and two gables) over a w × d footprint, h high, its eaves at y = 0.</summary>
        private static Mesh Roof(float w, float d, float h, float overhang)
        {
            var b = new ForestMeshes.Builder(1);
            float x = w * 0.5f + overhang, z = d * 0.5f + overhang;
            Vector3 a = new Vector3(-x, 0f, -z), bb = new Vector3(x, 0f, -z), c = new Vector3(x, 0f, z), e = new Vector3(-x, 0f, z);
            Vector3 r0 = new Vector3(0f, h, -z), r1 = new Vector3(0f, h, z);
            b.Quad(0, a, r0, r1, e);   // west slope
            b.Quad(0, c, r1, r0, bb);  // east slope
            b.Tri(0, bb, r0, a);       // south gable
            b.Tri(0, e, r1, c);        // north gable
            return b.Build("Tejado");
        }

        /// <summary>A hipped roof (a flat pyramid) over a w × w footprint, for the pagoda's tiers.</summary>
        private static Mesh HipRoof(float w, float h)
        {
            var b = new ForestMeshes.Builder(1);
            float x = w * 0.5f;
            Vector3 top = new Vector3(0f, h, 0f);
            Vector3[] c = { new Vector3(-x, 0f, -x), new Vector3(x, 0f, -x), new Vector3(x, 0f, x), new Vector3(-x, 0f, x) };
            for (int i = 0; i < 4; i++) b.Tri(0, c[i], top, c[(i + 1) % 4]);
            return b.Build("TejadoPagoda");
        }

        private static void BuildVillage(Transform root)
        {
            var village = new GameObject(VillageName).transform;
            village.SetParent(root, false);
            Mesh roof = SaveMesh(Roof(8f, 11f, 3.2f, 0.8f), "Aldea_Tejado");
            Mesh roofBurnt = SaveMesh(Roof(8f, 11f, 1.6f, 0.4f), "Aldea_Tejado_Caido");
            Mesh tier = SaveMesh(HipRoof(11f, 2.6f), "Aldea_Pagoda_Tejado");
            var rng = new System.Random(1116);
            float R() => (float)rng.NextDouble();
            float Ground(float x, float z) => ValleyHeight(x, z) - 0.4f;
            void Piece(string name, Mesh mesh, string material, Vector3 at, float yaw, Vector3 scale)
            {
                var go = new GameObject(name);
                go.transform.SetParent(village, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Materials[material];
                r.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            void Block(string name, Vector3 center, Vector3 size, string material, float yaw)
            {
                GameObject go = Box(village, name, center, size, material, collider: false, rotation: Quaternion.Euler(0f, yaw, 0f), layer: "Default");
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Vector3 c0 = VillageCenter;
            // The fields around it (flat terraces of rice and barley, a little above the valley)
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + R() * 0.3f, dist = 62f + R() * 34f;
                float x = c0.x + Mathf.Cos(a) * dist, z = c0.z + Mathf.Sin(a) * dist * 0.8f;
                Block($"Campo_{i}", new Vector3(x, Ground(x, z) + 0.2f, z), new Vector3(26f + R() * 14f, 0.5f, 16f + R() * 10f), i % 3 == 0 ? "Valle" : "Campo", R() * 40f - 20f);
            }
            // The houses: along the main street (north-south) and a cross street, some burnt (the roof fallen, walls black)
            int n = 0;
            foreach ((float dx, float dz, float yaw) in Houses())
            {
                float x = c0.x + dx, z = c0.z + dz, y = Ground(x, z);
                bool burnt = n % 4 == 1;
                Block($"Casa_{n}", new Vector3(x, y + 2.5f, z), new Vector3(10.4f, 5f, 14.3f), burnt ? "Carbon" : (n % 3 == 0 ? "Madera" : "Yeso"), yaw);
                Piece($"Casa_{n}_Tejado", burnt ? roofBurnt : roof, burnt ? "Carbon" : "Tejado", new Vector3(x, y + 5f, z), yaw, Vector3.one * 1.3f);
                n++;
            }
            // The temple's pagoda: five tiers, the landmark of the village
            Vector3 p = c0 + new Vector3(16f, 0f, 46f);
            p.y = Ground(p.x, p.z);
            Block("Pagoda_Base", p + new Vector3(0f, 0.6f, 0f), new Vector3(14f, 1.2f, 14f), "Piedra", 0f);
            float y0 = p.y + 1.2f;
            for (int i = 0; i < 5; i++)
            {
                float w = 8f - i * 0.9f, h = 4.2f;
                Block($"Pagoda_Piso_{i}", new Vector3(p.x, y0 + h * 0.5f, p.z), new Vector3(w, h, w), "Bermellon", 0f);
                Piece($"Pagoda_Tejado_{i}", tier, "Tejado", new Vector3(p.x, y0 + h - 0.4f, p.z), 0f, Vector3.one * (1f - i * 0.1f));
                y0 += h;
            }
            Block("Pagoda_Aguja", new Vector3(p.x, y0 + 4f, p.z), new Vector3(0.5f, 8f, 0.5f), "MaderaOscura", 0f);
            // The palisade around the village
            const int posts = 48;
            for (int i = 0; i < posts; i++)
            {
                float a0 = i / (float)posts * Mathf.PI * 2f, a1 = (i + 1) / (float)posts * Mathf.PI * 2f;
                Vector3 q0 = c0 + new Vector3(Mathf.Cos(a0) * 64f, 0f, Mathf.Sin(a0) * 54f), q1 = c0 + new Vector3(Mathf.Cos(a1) * 64f, 0f, Mathf.Sin(a1) * 54f);
                if (i == posts * 3 / 4) continue; // the gate, toward the mountain
                Vector3 m = (q0 + q1) * 0.5f;
                m.y = Ground(m.x, m.z) + 1.6f;
                Block($"Empalizada_{i}", m, new Vector3(0.6f, 3.2f, Vector3.Distance(q0, q1) + 0.3f), "MaderaOscura", Mathf.Atan2(q1.x - q0.x, q1.z - q0.z) * Mathf.Rad2Deg);
            }
            // The road from the foot of the mountain to the gate
            var road = new List<Vector3>();
            for (float t = 0f; t <= 1.001f; t += 0.05f)
                road.Add(Vector3.Lerp(new Vector3(6f, 0f, 205f), c0 + new Vector3(0f, 0f, -56f), t) + new Vector3(Mathf.Sin(t * Mathf.PI * 2f) * 14f, 0f, 0f));
            var roadGo = Solid(village, "Camino", SaveMesh(ForestMeshes.Ribbon(road, 5f, (x, z) => ValleyHeight(x, z) - 0.4f, 0.15f), "Aldea_Camino"), Materials["Sendero"], false, Vector3.zero, "Default");
            roadGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // The smoke rising from the burnt houses: what tells it from afar
            var blend = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Blend.mat");
            if (blend == null) Debug.LogError($"{Tag} Falta el material de partículas de ImpactEffectsSetup.");
            Vector3[] fires = { new Vector3(-14f, 0f, -10f), new Vector3(12f, 0f, 8f), new Vector3(-6f, 0f, 24f), new Vector3(20f, 0f, -22f) };
            for (int i = 0; i < fires.Length; i++)
            {
                Vector3 at = c0 + fires[i];
                at.y = Ground(at.x, at.z) + 4f;
                Smoke(village, $"Humo_{i}", at, blend);
            }
        }

        /// <summary>The houses' places (from the village's centre) and their turn.</summary>
        private static IEnumerable<(float dx, float dz, float yaw)> Houses()
        {
            for (int i = 0; i < 6; i++)
                for (int s = -1; s <= 1; s += 2)
                    yield return (s * 10f, -40f + i * 14f, 0f);           // the main street
            for (int i = 0; i < 4; i++)
                for (int s = -1; s <= 1; s += 2)
                    yield return (-44f + i * 14f + (i > 1 ? 30f : 0f), s * 10f + 6f, 90f); // the cross street
            yield return (-36f, 30f, 20f);
            yield return (34f, -26f, -15f);
            yield return (-30f, -32f, 10f);
            yield return (40f, 22f, 5f);
        }

        private static void Smoke(Transform parent, string name, Vector3 at, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 6f;
            main.maxParticles = 60;
            main.startLifetime = 16f;
            main.startSize = new ParticleSystem.MinMaxCurve(10f, 18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 3.6f);
            main.startColor = new Color(0.34f, 0.33f, 0.34f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = 3f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 2f;
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = new ParticleSystem.MinMaxCurve(0.08f, 0.18f); // the wind from the west bends the columns
            force.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            force.z = new ParticleSystem.MinMaxCurve(0f, 0.1f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ─── Trees and rocks ──────────────────────────────────────────────────────────

        private static GameObject[] Prefabs(string name, int count)
        {
            var list = new List<GameObject>();
            for (int i = 0; i < count; i++)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{name}_{i}.prefab");
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }

        /// <summary>
        /// Cedars on the gorge's rims and the mountain's shoulders, fewer higher up; rocks along the walls. Seeded, never
        /// on the path (4 m of margin), on the ravine or past the summit's edge. Only the trees near the path cast shadows.
        /// </summary>
        private static void Scatter(Transform root)
        {
            var veg = new GameObject("Vegetacion").transform;
            veg.SetParent(root, false);
            GameObject[] cedars = Prefabs("Cedro", 3), rocks = System.Array.ConvertAll(Prefabs("Roca", 4), MountainRockPrefab);
            if (cedars.Length == 0) { Debug.LogError($"{Tag} Faltan los cedros del bosque."); return; }
            var rng = new System.Random(2026);
            float R() => (float)rng.NextDouble();
            int trees = 0;
            const float cell = 6f;
            for (float z = GroundZ0 + 4f; z < SummitEdgeZ + 6f; z += cell)
                for (float x = -GroundX + 4f; x < GroundX - 4f; x += cell)
                {
                    float px = x + (R() - 0.5f) * cell * 0.8f, pz = z + (R() - 0.5f) * cell * 0.8f;
                    float d = PathDistance(px, pz, out _);
                    float dd = DescentDistance(px, pz, out _);
                    if (Mathf.Min(d, dd) < 4f) continue;
                    if (pz > RavineZ0 - 3f && pz < RavineZ1 + 3f) continue;
                    if (pz > SummitEdgeZ - 2f && Mathf.Abs(px) < 30f) continue; // the view from the lookout stays open
                    float y = Height(px, pz);
                    float keep = Mathf.Lerp(0.85f, 0.3f, Mathf.InverseLerp(SummitY, SummitY + 20f, y));
                    if (R() > keep) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(cedars[rng.Next(cedars.Length)], veg);
                    go.transform.SetPositionAndRotation(new Vector3(px, y - 0.2f, pz), Quaternion.Euler(0f, R() * 360f, 0f));
                    go.transform.localScale = Vector3.one * (0.8f + R() * 0.5f);
                    bool near = Mathf.Min(d, dd) < 9f;
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    trees++;
                }
            // Rocks against the terraces' walls, on both sides of each leg (none on another leg's floor)
            foreach (Leg leg in Legs)
            {
                if (leg.Half > 4f) continue;
                Vector2 ab = leg.B - leg.A;
                float len = ab.magnitude;
                if (len < 1f) continue;
                Vector2 dir = ab / len, side = new Vector2(dir.y, -dir.x);
                for (float t = 1.5f; t < len - 1f; t += 5f)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 q = leg.A + dir * (t + R() * 3f) + side * s * (leg.Half + 0.9f + R() * 0.8f);
                        if (q.y > RavineZ0 - 1f && q.y < RavineZ1 + 1f) continue;
                        if (PathDistance(q.x, q.y, out _) < 0.6f) continue;
                        Vector2 inward = q - side * s * 0.6f;
                        float scale = 0.9f + R() * 0.9f;
                        float py = Mathf.Min(Height(q.x, q.y), Height(inward.x, inward.y)) - 0.35f * scale; // on the wall's foot, half sunk
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(rocks[rng.Next(rocks.Length)], veg);
                        go.transform.SetPositionAndRotation(new Vector3(q.x, py, q.y), Quaternion.Euler(R() * 20f, R() * 360f, R() * 20f));
                        go.transform.localScale = Vector3.one * scale;
                        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    }
            }
            // Far cedars on the valley's hills, around the village (no shadows)
            for (int i = 0; i < 160; i++)
            {
                float px = (R() - 0.5f) * 560f, pz = 230f + R() * 420f;
                if (Vector2.Distance(new Vector2(px, pz), new Vector2(VillageCenter.x, VillageCenter.z)) < 100f) continue;
                if (Mathf.Abs(px) < 40f && pz < 300f) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(cedars[rng.Next(cedars.Length)], veg);
                go.transform.SetPositionAndRotation(new Vector3(px, ValleyHeight(px, pz) - 0.6f, pz), Quaternion.Euler(0f, R() * 360f, 0f));
                go.transform.localScale = Vector3.one * (1.1f + R() * 0.6f);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            Debug.Log($"{Tag} {trees} cedros en la montaña y 160 en el valle.");
        }

        // ─── The route the test walks ─────────────────────────────────────────────────

        /// <summary>
        /// Points along the climb, each named with the action of the stretch that starts at it (as the settlement's Ruta):
        /// every terrace's turn is a walked stretch (Paso) and every piece of parkour has its own.
        /// </summary>
        private static void BuildRoute(Transform root)
        {
            var route = new GameObject(RouteName).transform;
            route.SetParent(root, false);
            (string action, Vector3 at)[] points =
            {
                ("Cornisa", new Vector3(0f, 0f, LedgeZ - 5f)),
                ("Paso", new Vector3(0f, 0f, Terrace1Z - 0.5f)),                    // right
                ("VaultMedio", new Vector3(VaultX - 5f, 0f, Terrace1Z)),
                ("Paso", new Vector3(VaultX + 4f, 0f, Terrace1Z)),
                ("Escalada", new Vector3(Wall1X, 0f, Wall1Z - 2.5f)),
                ("Paso", new Vector3(Wall1X - 1f, 0f, Terrace2Z)),                 // left
                ("Paso", new Vector3(SlabX - 3f, 0f, Terrace2Z)),
                ("Cornisa", new Vector3(Ledge2X, 0f, Terrace2Z)),
                ("Paso", new Vector3(Ledge2X, 0f, Ledge2Z + LedgeDepth + 3f)),
                ("Paso", new Vector3(Ledge2X, 0f, Terrace3Z)),                      // right
                ("Paso", new Vector3(0f, 0f, Terrace3Z)),
                ("Salto", new Vector3(0f, 0f, GapZ0 - 6f)),
                ("Slide", new Vector3(0f, 0f, GapZ1 + 2f)),
                ("Mantle", new Vector3(0f, 0f, SlideZ + 1.6f)),
                ("Paso", new Vector3(0f, 0f, Terrace4Z - 0.5f)),                    // left
                ("Escalada", new Vector3(Wall2X, 0f, Terrace4Z - 0.5f)),
                ("Paso", new Vector3(Wall2X, 0f, Terrace5Z)),                       // right
                ("Cornisa", new Vector3(Ledge3X, 0f, Terrace5Z)),
                ("Paso", new Vector3(Ledge3X, 0f, Ramp2Z0 + 1f)),
                ("Fin", new Vector3(0f, 0f, LookoutPoint.z - 7f)),
            };
            for (int i = 0; i < points.Length; i++)
            {
                var pt = new GameObject($"Punto_{i}_{points[i].action}").transform;
                pt.SetParent(route, false);
                Vector3 p = points[i].at;
                bool onBridge = p.z > RavineZ0 && p.z < RavineZ1;
                pt.position = new Vector3(p.x, onBridge ? BridgeY : Height(p.x, p.z), p.z);
            }
        }

        // ─── Build Settings ───────────────────────────────────────────────────────────

        /// <summary>Montana after Bosque in Build Settings (the level is skipped while one of its scenes is missing).</summary>
        private static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;
            int at = scenes.FindIndex(s => s.path == ForestLevelBuilder.ScenePath);
            scenes.Insert(at >= 0 ? at + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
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
