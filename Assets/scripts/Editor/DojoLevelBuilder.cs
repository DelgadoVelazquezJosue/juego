using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Dojo.unity (decision P51), the scenery of chapter 1, loaded additively by Viaje: master
    /// Ishida's dojo on a terrace south of the forest, centred at (0, 0, −100). South to north: the hall (the room of
    /// DojoMeshes, the same as the pause's picture, turned to open on the courtyard, closed and roofed; the ChapterStart
    /// Cap1_Inicio on its tatami), the courtyard of 20 × 16 m with sand, walls and four straw dummies (TrainingDummy),
    /// Ishida beside the hall's door (the player's model in his own colour, standing in the idle pose, no
    /// PlayerMovement), and the gate, shut until T1 opens it, with the trigger of T1b just outside. From the gate a
    /// path goes down 2 m to the forest's south opening (z = −65, where the forest's ground begins). The cherry trees
    /// (StateGroup Primavera) and the red maples (Otono) stand on the same spots around the courtyard and the path;
    /// cedars on the hills close the view. Invisible walls keep the player on the terrace and the path; a fall limit
    /// below kills. The dojo brings no sun (Viaje's light is the EnvironmentState: Dojo_Primavera, then the forest's
    /// evening). No NavMesh: nothing walks on its own here. DojoTraining runs the five prompts and plays T1.
    /// The textures and materials are saved in Assets/Art/Dojo; the forest's prefabs and materials give the trees,
    /// the ground, the roofs and the path (build the forest first). Regenerating keeps the GUIDs.
    /// Menu: Tools → Warrior Woke → Construir Dojo. Batch: -executeMethod WarriorWoke.EditorTools.DojoLevelBuilder.BuildBatch
    /// (it exits by itself). Then ForestLevelBuilder (it opens the forest's south gate once this scene exists),
    /// StorySetup and MenuSetup (Build Settings).
    /// </summary>
    internal static class DojoLevelBuilder
    {
        private const string Tag = "[Dojo]";
        public const string ScenePath = "Assets/Scenes/Dojo.unity";
        public const string RootName = "Dojo", HallName = "Sala", CourtyardName = "Patio", GateName = "Puerta", ClosedGateName = "Puerta_Cerrada";
        /// <summary>The ChapterStart where chapter 1 begins, on the hall's tatami facing the courtyard.</summary>
        public const string StartId = "Cap1_Inicio";
        private const string ArtFolder = "Assets/Art/Dojo";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string IshidaFolder = ArtFolder + "/Ishida";
        private const string ForestMaterials = "Assets/Art/Forest/Materials";
        private const string ForestPrefabs = "Assets/Prefabs/Forest";
        private const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
        private const string IshidaControllerPath = StorySetup.DataFolder + "/Ishida.controller";
        private const string IdleClipPath = "Assets/LowPoly/Animations/Movement/Idle.fbx";

        // Layout (m). The terrace is at y = Terrace; north is +Z
        public const float Terrace = 2f;
        private const float CourtHalfX = 10f, CourtSouth = -108f, CourtNorth = -92f, GateHalf = 2f, WallHeight = 2f, WallThick = 0.4f;
        /// <summary>The hall's frame: DojoMeshes' room turned 180°, its open front on the courtyard's south side.</summary>
        private static readonly Vector3 HallOrigin = new Vector3(0f, Terrace, CourtSouth - 1f);
        private const float PathHalf = 2f, PathBottomZ = -65f, PathTopZ = -90f, BoundHalf = 4f;
        private static readonly Vector3 StartPosition = new Vector3(-0.5f, Terrace + 1.2f, -112f);
        private static readonly Vector3[] DummySpots = { new Vector3(-6f, 0f, -99f), new Vector3(-2f, 0f, -99f), new Vector3(2f, 0f, -99f), new Vector3(6f, 0f, -99f) };
        private static readonly Vector3 IshidaSpot = new Vector3(3.6f, 0f, -105.6f);
        private static readonly Vector2[] TreeSpots =
        {
            new Vector2(-13.5f, -95f), new Vector2(13.5f, -97f), new Vector2(-13.5f, -104f), new Vector2(13.5f, -105f),
            new Vector2(-6.5f, -88f), new Vector2(7f, -86f), new Vector2(-7f, -77f), new Vector2(6.5f, -73f),
        };

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Tools/Warrior Woke/Construir Dojo")]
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
            if (!StorySetup.BuildData(out _)) return false;
            foreach (string f in new[] { ArtFolder, MaterialFolder, MeshFolder, IshidaFolder }) Ensure(f);
            Materials.Clear();
            DojoMeshes.Palette palette = BuildMaterials();
            if (palette == null) return false;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform root = new GameObject(RootName).transform;
            BuildGround(root);
            BuildHall(root, palette);
            Transform courtyard = BuildCourtyard(root);
            BuildDummies(courtyard);
            bool ok = BuildIshida(courtyard);
            GameObject closed = BuildGate(root);
            BuildTrees(root);
            BuildBounds(root);
            BuildStory(root, closed);
            ok &= Validate(root);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log(ok ? $"{Tag} Dojo construido en {ScenePath}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Ground and layout ───────────────────────────────────────────────────────

        /// <summary>Distance (m) from (x, z) to the walkable ground: the terrace with the hall and the courtyard, and the path.</summary>
        private static float PlayableDistance(float x, float z)
        {
            float terrace = Mathf.Max(Mathf.Abs(x) - 13f, 0f) + Mathf.Max(-121f - z, 0f) + Mathf.Max(z - PathTopZ, 0f);
            float path = Mathf.Max(Mathf.Abs(x) - BoundHalf, 0f) + Mathf.Max(CourtNorth - z, 0f) + Mathf.Max(z - PathBottomZ, 0f);
            return Mathf.Min(terrace, path);
        }

        /// <summary>The path's fall: the terrace's height down to the forest's ground (0) at its entrance.</summary>
        private static float PathHeight(float z) => Terrace * Mathf.Clamp01((z - PathBottomZ) / (PathTopZ - PathBottomZ));

        /// <summary>Ground height at (x, z): flat where one walks, hills around that soften toward the forest.</summary>
        private static float Height(float x, float z)
        {
            float d = PlayableDistance(x, z);
            float hills = 2.5f + 3f * Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 3f) + d * 0.04f;
            hills *= Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(-75f, PathBottomZ, z)); // the forest's edge is lower
            return PathHeight(z) + hills * Mathf.SmoothStep(0f, 1f, d / 8f);
        }

        private static void BuildGround(Transform root)
        {
            const float minX = -45f, maxX = 45f, minZ = -135f, maxZ = PathBottomZ;
            float cz = (minZ + maxZ) * 0.5f;
            var go = new GameObject("Suelo") { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 0f, cz);
            Mesh mesh = ForestMeshes.HeightField(maxX - minX, maxZ - minZ, 1f, (x, z) => Height(x, z + cz));
            mesh.name = "Dojo_Suelo";
            mesh = SaveMesh(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Forest("Suelo");
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            Static(go);

            // The path: the forest's earth on the way down (the ground under it is the floor)
            float length = new Vector2(PathBottomZ - PathTopZ, Terrace).magnitude;
            float pitch = Mathf.Atan2(Terrace, PathBottomZ - PathTopZ) * Mathf.Rad2Deg;
            Visual(root, "Sendero", new Vector3(0f, Terrace * 0.5f + 0.02f, (PathTopZ + PathBottomZ) * 0.5f), new Vector3(PathHalf * 2f, 0.02f, length), Quaternion.Euler(pitch, 0f, 0f), Forest("Sendero"));
            Visual(root, "Sendero_Alto", new Vector3(0f, Terrace + 0.02f, (CourtNorth + PathTopZ) * 0.5f), new Vector3(PathHalf * 2f, 0.02f, PathTopZ - CourtNorth), Quaternion.identity, Forest("Sendero"));
        }

        // ─── Materials ───────────────────────────────────────────────────────────────

        /// <summary>The room's materials by day (the shoji glow warm, not moonlit) and the dojo's own; null if a forest material is missing.</summary>
        private static DojoMeshes.Palette BuildMaterials()
        {
            foreach (string name in new[] { "Suelo", "Sendero", "Corteza", "Tejado", "MaderaOscura" })
                if (Forest(name) == null) { Debug.LogError($"{Tag} Falta {ForestMaterials}/{name}.mat: construye el bosque primero."); return null; }
            Texture2D shoji = SaveTexture(DojoMeshes.ShojiTexture(), "Shoji");
            Texture2D emblem = SaveTexture(DojoMeshes.EmblemTexture(), "Emblema");
            Texture2D wood = SaveTexture(DojoMeshes.WoodTexture(), "Madera");
            var m = new DojoMeshes.Palette
            {
                Tatami = Mat("Tatami", SaveTexture(DojoMeshes.TatamiTexture(), "Tatami"), Color.white, 0.18f),
                Wood = Mat("Madera", wood, new Color(0.42f, 0.30f, 0.22f), 0.35f),
                DarkWood = Mat("MaderaOscura", wood, new Color(0.20f, 0.14f, 0.10f), 0.30f),
                Lacquer = Mat("Laca", null, new Color(0.012f, 0.010f, 0.010f), 0.75f),
                Plaster = Mat("Yeso", SaveTexture(DojoMeshes.PlasterTexture(), "Yeso"), new Color(0.62f, 0.56f, 0.46f), 0.05f),
                Shoji = Mat("Shoji", shoji, Color.white, 0.05f),
                Paper = Mat("Papel", null, new Color(0.95f, 0.85f, 0.65f), 0.05f),
                Gold = Mat("Oro", emblem, new Color(0.93f, 0.78f, 0.30f), 0.55f),
                Wrap = Mat("Envoltura", null, new Color(0.05f, 0.05f, 0.07f), 0.2f),
                Tsuba = Mat("Tsuba", null, new Color(0.35f, 0.28f, 0.12f), 0.6f),
            };
            DojoMeshes.Emit(m.Shoji, shoji, new Color(0.62f, 0.58f, 0.48f) * 0.35f);
            DojoMeshes.Emit(m.Paper, null, new Color(1f, 0.62f, 0.30f) * 1.2f);
            DojoMeshes.Emit(m.Gold, emblem, new Color(0.93f, 0.78f, 0.30f) * 0.08f);
            DojoMeshes.CutOut(m.Gold);
            Mat("Arena", null, new Color(0.62f, 0.58f, 0.50f), 0.05f);           // the courtyard's raked sand
            Mat("Paja", null, new Color(0.62f, 0.52f, 0.28f), 0.05f);            // the dummies' straw
            Mat("Sakura", null, new Color(0.86f, 0.62f, 0.68f), 0.05f);          // spring
            Mat("ArceRojo", null, new Color(0.62f, 0.20f, 0.07f), 0.05f);        // autumn
            foreach (Material mat in Materials.Values) EditorUtility.SetDirty(mat);
            return m;
        }

        private static Material Forest(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{ForestMaterials}/{name}.mat");

        private static Material Mat(string name, Texture2D tex, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            Materials[name] = mat;
            return mat;
        }

        /// <summary>Saves a procedural texture as a PNG in the dojo's folder (clamped, with mipmaps) and returns the asset.</summary>
        private static Texture2D SaveTexture(Texture2D t, string file)
        {
            string path = $"{ArtFolder}/{file}.png";
            bool alpha = t.format == TextureFormat.RGBA32;
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = alpha;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            string path = $"{MeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); // keeps the GUID
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ─── The hall ────────────────────────────────────────────────────────────────

        /// <summary>
        /// DojoMeshes' room turned to open on the courtyard: its right side and its front closed (a 4 m opening on the
        /// courtyard), an outer shell where the shoji only face inward, a gabled roof and invisible walls.
        /// </summary>
        private static void BuildHall(Transform root, DojoMeshes.Palette m)
        {
            var hall = new GameObject(HallName).transform;
            hall.SetParent(root, false);
            hall.SetPositionAndRotation(HallOrigin, Quaternion.Euler(0f, 180f, 0f));
            Transform room = DojoMeshes.Room(hall, m, night: false);
            room.name = "Interior";

            const float L = DojoMeshes.LeftX, R = DojoMeshes.RightX, F = DojoMeshes.FrontZ, B = DojoMeshes.BackZ, C = DojoMeshes.Ceiling, K = DojoMeshes.Kamoi;
            float back = B + DojoMeshes.AlcoveDepth + 0.15f;
            const float openL = -1.5f, openR = 2.5f;
            Transform shell = new GameObject("Cierre").transform;
            shell.SetParent(hall, false);
            DojoMeshes.Box(shell, "Muro_Derecho", new Vector3(R + 0.05f, C * 0.5f, (F + B) * 0.5f), new Vector3(0.1f, C, B - F), m.Plaster);
            DojoMeshes.Box(shell, "Frente_Izq", new Vector3((L + openL) * 0.5f, K * 0.5f, F - 0.05f), new Vector3(openL - L, K, 0.1f), m.Plaster);
            DojoMeshes.Box(shell, "Frente_Der", new Vector3((openR + R) * 0.5f, K * 0.5f, F - 0.05f), new Vector3(R - openR, K, 0.1f), m.Plaster);
            DojoMeshes.Box(shell, "Frente_Alto", new Vector3((L + R) * 0.5f, (K + C) * 0.5f, F - 0.05f), new Vector3(R - L, C - K, 0.1f), m.Plaster);
            DojoMeshes.Box(shell, "Kamoi_Frente", new Vector3((L + R) * 0.5f, K + 0.06f, F - 0.12f), new Vector3(R - L, 0.12f, 0.06f), m.Wood);
            foreach (float x in new[] { openL, openR })
                DojoMeshes.Box(shell, "Pilar_Puerta", new Vector3(x, C * 0.5f, F - 0.1f), new Vector3(0.16f, C, 0.16f), m.Wood);
            DojoMeshes.Box(shell, "Exterior_Izq", new Vector3(L - 0.2f, C * 0.5f, (F + back) * 0.5f), new Vector3(0.2f, C, back - F + 0.2f), m.DarkWood);
            DojoMeshes.Box(shell, "Exterior_Fondo", new Vector3((L + R) * 0.5f, C * 0.5f, back), new Vector3(R - L + 0.4f, C, 0.2f), m.DarkWood);
            DojoMeshes.Box(shell, "Zocalo", new Vector3((L + R) * 0.5f, -0.15f, (F + back) * 0.5f), new Vector3(R - L + 0.6f, 0.3f, back - F + 0.4f), m.DarkWood);

            // The roof: two slopes along the hall (the ridge from the front to the back) and the gables closed
            float halfSpan = (R - L) * 0.5f + 0.9f, rise = 1.7f, run = back - F + 1.8f;
            float slope = Mathf.Atan2(rise, halfSpan) * Mathf.Rad2Deg, side = new Vector2(halfSpan, rise).magnitude;
            float midX = (L + R) * 0.5f, midZ = (F + back) * 0.5f;
            Material tiles = Forest("Tejado");
            DojoMeshes.Box(shell, "Tejado_Izq", new Vector3(midX - halfSpan * 0.5f, C + 0.15f + rise * 0.5f, midZ), new Vector3(side, 0.14f, run), tiles).transform.localRotation = Quaternion.Euler(0f, 0f, slope);
            DojoMeshes.Box(shell, "Tejado_Der", new Vector3(midX + halfSpan * 0.5f, C + 0.15f + rise * 0.5f, midZ), new Vector3(side, 0.14f, run), tiles).transform.localRotation = Quaternion.Euler(0f, 0f, -slope);
            // The gables: a triangle of dark boards under each end of the roof (seen from both sides)
            var gableBuilder = new ForestMeshes.Builder(1);
            float halfWidth = (R - L) * 0.5f + 0.1f;
            foreach (float z in new[] { F - 0.1f, back })
            {
                Vector3 a = new Vector3(midX - halfWidth, C + 0.1f, z), b = new Vector3(midX + halfWidth, C + 0.1f, z), top = new Vector3(midX, C + 0.1f + rise, z);
                gableBuilder.Tri(0, a, top, b);
                gableBuilder.Tri(0, a, b, top);
            }
            var gables = new GameObject("Hastiales");
            gables.transform.SetParent(shell, false);
            gables.AddComponent<MeshFilter>().sharedMesh = SaveMesh(gableBuilder.Build("Dojo_Hastiales"));
            gables.AddComponent<MeshRenderer>().sharedMaterial = m.DarkWood;

            foreach (Transform t in hall.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = LayerMask.NameToLayer("Ground");
            // The shoji are one-sided quads: invisible walls hold the body on every side
            Transform walls = new GameObject("Paredes").transform;
            walls.SetParent(hall, false);
            Wall(walls, "Pared_Izq", new Vector3(L - 0.15f, 3f, (F + back) * 0.5f), new Vector3(0.3f, 6f, back - F), local: true);
            Wall(walls, "Pared_Fondo", new Vector3((L + R) * 0.5f, 3f, back + 0.05f), new Vector3(R - L, 6f, 0.3f), local: true);
            Static(hall.gameObject);
            foreach (Light l in hall.GetComponentsInChildren<Light>()) l.intensity *= 0.6f; // the andon by day
        }

        // ─── The courtyard ───────────────────────────────────────────────────────────

        private static Transform BuildCourtyard(Transform root)
        {
            var courtyard = new GameObject(CourtyardName).transform;
            courtyard.SetParent(root, false);
            courtyard.position = new Vector3(0f, Terrace, (CourtSouth + CourtNorth) * 0.5f);
            float depth = CourtNorth - CourtSouth;
            Visual(courtyard, "Arena", new Vector3(0f, Terrace + 0.01f, courtyard.position.z), new Vector3(CourtHalfX * 2f, 0.02f, depth), Quaternion.identity, Materials["Arena"]);

            // Plaster walls with a dark wood sill and a tiled cap; the hall closes the south side between its corners
            void CourtWall(string name, Vector3 a, Vector3 b)
            {
                Vector3 c = (a + b) * 0.5f;
                float length = Vector3.Distance(a, b) + WallThick;
                bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
                Vector3 size(float w, float h) => alongX ? new Vector3(length, h, w) : new Vector3(w, h, length);
                GameObject wall = DojoMeshes.Box(courtyard, name, new Vector3(c.x, Terrace + WallHeight * 0.5f, c.z), size(WallThick, WallHeight), Materials["Yeso"]);
                wall.transform.position = new Vector3(c.x, Terrace + WallHeight * 0.5f, c.z);
                GameObject sill = DojoMeshes.Box(courtyard, name + "_Zocalo", Vector3.zero, size(WallThick + 0.04f, 0.35f), Forest("MaderaOscura"));
                sill.transform.position = new Vector3(c.x, Terrace + 0.175f, c.z);
                GameObject cap = DojoMeshes.Box(courtyard, name + "_Tejas", Vector3.zero, size(WallThick + 0.3f, 0.16f), Forest("Tejado"));
                cap.transform.position = new Vector3(c.x, Terrace + WallHeight + 0.08f, c.z);
                foreach (GameObject g in new[] { wall, sill, cap }) g.layer = LayerMask.NameToLayer("Ground");
            }
            float s = CourtSouth, n = CourtNorth, x = CourtHalfX;
            CourtWall("Muro_Oeste", new Vector3(-x, 0f, s), new Vector3(-x, 0f, n));
            CourtWall("Muro_Este", new Vector3(x, 0f, s), new Vector3(x, 0f, n));
            CourtWall("Muro_Sur_Oeste", new Vector3(-x, 0f, s), new Vector3(-DojoMeshes.RightX, 0f, s));
            CourtWall("Muro_Sur_Este", new Vector3(-DojoMeshes.LeftX, 0f, s), new Vector3(x, 0f, s));
            CourtWall("Muro_Norte_Oeste", new Vector3(-x, 0f, n), new Vector3(-GateHalf - 0.3f, 0f, n));
            CourtWall("Muro_Norte_Este", new Vector3(GateHalf + 0.3f, 0f, n), new Vector3(x, 0f, n));
            Static(courtyard.gameObject);
            return courtyard;
        }

        /// <summary>
        /// Four makiwara-like dummies in a row facing the hall: a straw bundle on a wooden post with a crossbar. As in
        /// the test area (S12): the body on layer Enemy is what the blows strike and sways on its spring; a thinner
        /// post on Ground stops the player's body.
        /// </summary>
        private static void BuildDummies(Transform courtyard)
        {
            int enemy = LayerMask.NameToLayer("Enemy"), ground = LayerMask.NameToLayer("Ground");
            const float radius = ParkourTestCircuitBuilder.DummyRadius, height = ParkourTestCircuitBuilder.DummyHeight;
            for (int i = 0; i < DummySpots.Length; i++)
            {
                var dummy = new GameObject($"Muneco_{i + 1}") { layer = enemy };
                dummy.transform.SetParent(courtyard, false);
                dummy.transform.SetPositionAndRotation(DummySpots[i] + Vector3.up * Terrace, Quaternion.Euler(0f, 180f, 0f)); // facing the hall
                var rb = dummy.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                var health = dummy.AddComponent<HealthSystem>();
                var hs = new SerializedObject(health);
                hs.FindProperty("maxHealth").intValue = 1000;
                hs.FindProperty("iFramesDuration").floatValue = 0.1f;
                hs.ApplyModifiedPropertiesWithoutUndo();

                var body = new GameObject("Cuerpo") { layer = enemy };
                body.transform.SetParent(dummy.transform, false);
                var capsule = body.AddComponent<CapsuleCollider>();
                capsule.radius = radius;
                capsule.height = height;
                capsule.center = new Vector3(0f, height * 0.5f, 0f);
                Piece(body.transform, PrimitiveType.Cylinder, "Paja", new Vector3(0f, 1.05f, 0f), new Vector3(radius * 1.9f, 0.55f, radius * 1.9f), Materials["Paja"]);
                Piece(body.transform, PrimitiveType.Cylinder, "Cuerda", new Vector3(0f, 1.25f, 0f), new Vector3(radius * 1.95f, 0.03f, radius * 1.95f), Forest("MaderaOscura"));
                Piece(body.transform, PrimitiveType.Cylinder, "Cuerda", new Vector3(0f, 0.85f, 0f), new Vector3(radius * 1.95f, 0.03f, radius * 1.95f), Forest("MaderaOscura"));
                Piece(body.transform, PrimitiveType.Cylinder, "Mastil", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.12f, height * 0.5f, 0.12f), Materials["Madera"]);
                Piece(body.transform, PrimitiveType.Cube, "Brazos", new Vector3(0f, 1.45f, 0f), new Vector3(0.9f, 0.07f, 0.07f), Materials["Madera"]);
                Piece(body.transform, PrimitiveType.Sphere, "Cabeza", new Vector3(0f, height - 0.15f, 0f), Vector3.one * 0.28f, Materials["Paja"]);

                var post = new GameObject("Poste") { layer = ground };
                post.transform.SetParent(dummy.transform, false);
                var postCollider = post.AddComponent<CapsuleCollider>();
                postCollider.radius = ParkourTestCircuitBuilder.DummyPostRadius;
                postCollider.height = height;
                postCollider.center = new Vector3(0f, height * 0.5f, 0f);
                Piece(dummy.transform, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.04f, 0f), new Vector3(0.6f, 0.04f, 0.6f), Forest("MaderaOscura"));

                var td = new SerializedObject(dummy.AddComponent<TrainingDummy>());
                td.FindProperty("body").objectReferenceValue = body.transform;
                td.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// Ishida (spec §9: no new models): a copy of the player's model with every behaviour removed (no
        /// PlayerMovement, no MxM, no rig), dressed in a sober indigo (tinted copies of its materials) and standing in
        /// the idle pose with an Animator of one state; a capsule on Ground keeps the player out of him.
        /// </summary>
        private static bool BuildIshida(Transform courtyard)
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            Transform model = player != null ? player.transform.Find("Model") : null;
            AnimationClip idle = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(IdleClipPath))
                if (o is AnimationClip c && c.name == "Idle") idle = c;
            if (model == null || idle == null) { Debug.LogError($"{Tag} Falta el modelo de {PlayerPrefab} o el clip Idle de {IdleClipPath}."); return false; }

            GameObject ishida = Object.Instantiate(model.gameObject);
            ishida.name = "Ishida";
            ishida.transform.SetParent(courtyard, false);
            Vector3 toDummies = DummySpots[2] - IshidaSpot;
            ishida.transform.SetPositionAndRotation(IshidaSpot + Vector3.up * Terrace, Quaternion.LookRotation(new Vector3(toDummies.x, 0f, toDummies.z)));
            ishida.transform.localScale = Vector3.one;
            Transform rig = ishida.transform.Find("ContactRig");
            if (rig != null) Object.DestroyImmediate(rig.gameObject);
            StripBehaviours(ishida);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(IshidaControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(IshidaControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.defaultState;
            if (state == null) state = machine.AddState("Idle");
            state.name = "Idle";
            state.motion = idle;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);
            var animator = ishida.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;

            var tint = new Color(0.42f, 0.46f, 0.62f);
            foreach (Renderer r in ishida.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) mats[i] = Tinted(mats[i], tint);
                r.sharedMaterials = mats;
            }
            var capsule = ishida.AddComponent<CapsuleCollider>();
            capsule.radius = 0.35f;
            capsule.height = 1.9f;
            capsule.center = new Vector3(0f, 0.95f, 0f);
            foreach (Transform t in ishida.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = LayerMask.NameToLayer("Ground");
            return true;
        }

        /// <summary>Removes every MonoBehaviour, those nothing else requires first (MxM's trajectory before its animator).</summary>
        private static void StripBehaviours(GameObject go)
        {
            for (int pass = 0; pass < 10; pass++)
            {
                MonoBehaviour[] all = go.GetComponentsInChildren<MonoBehaviour>(true);
                if (all.Length == 0) return;
                foreach (MonoBehaviour mb in all)
                {
                    if (mb == null) continue;
                    bool required = false;
                    foreach (Component other in mb.GetComponents<Component>())
                    {
                        if (other == null || other == mb) continue;
                        foreach (RequireComponent rc in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                            if (Requires(rc.m_Type0, mb) || Requires(rc.m_Type1, mb) || Requires(rc.m_Type2, mb)) required = true;
                    }
                    if (!required) Object.DestroyImmediate(mb);
                }
            }
        }

        private static bool Requires(System.Type type, Component c) => type != null && type.IsInstanceOfType(c);

        /// <summary>A copy of <paramref name="source"/> in Ishida's folder with its base colour times <paramref name="tint"/>.</summary>
        private static Material Tinted(Material source, Color tint)
        {
            string path = $"{IshidaFolder}/{source.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = source.shader;
                mat.CopyPropertiesFromMaterial(source);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", source.GetColor("_BaseColor") * tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ─── The gate, the trees and the bounds ──────────────────────────────────────

        /// <summary>The gate on the courtyard's north side: posts, a lintel and a little roof, and the doors (shut, with their collider).</summary>
        private static GameObject BuildGate(Transform root)
        {
            Transform gate = new GameObject("Porton").transform;
            gate.SetParent(root, false);
            Material dark = Forest("MaderaOscura");
            foreach (float x in new[] { -GateHalf - 0.15f, GateHalf + 0.15f })
                DojoMeshes.Box(gate, "Poste", new Vector3(x, Terrace + 1.6f, CourtNorth), new Vector3(0.3f, 3.2f, 0.3f), dark);
            DojoMeshes.Box(gate, "Dintel", new Vector3(0f, Terrace + 3.1f, CourtNorth), new Vector3(GateHalf * 2f + 1f, 0.28f, 0.4f), dark);
            DojoMeshes.Box(gate, "Tejadillo", new Vector3(0f, Terrace + 3.38f, CourtNorth), new Vector3(GateHalf * 2f + 1.6f, 0.14f, 1.4f), Forest("Tejado"));
            foreach (Transform t in gate.GetComponentsInChildren<Transform>()) t.gameObject.layer = LayerMask.NameToLayer("Ground");
            Static(gate.gameObject);

            var closed = new GameObject(ClosedGateName) { layer = LayerMask.NameToLayer("Ground") };
            closed.transform.SetParent(root, false);
            closed.transform.position = new Vector3(0f, Terrace, CourtNorth);
            foreach (float x in new[] { -GateHalf * 0.5f, GateHalf * 0.5f })
            {
                GameObject door = DojoMeshes.Box(closed.transform, "Hoja", new Vector3(x, 1.4f, 0f), new Vector3(GateHalf - 0.04f, 2.8f, 0.1f), Materials["Madera"]);
                Object.DestroyImmediate(door.GetComponent<Collider>());
                door.layer = closed.layer;
            }
            var block = closed.AddComponent<BoxCollider>();
            block.center = new Vector3(0f, 1.5f, 0f);
            block.size = new Vector3(GateHalf * 2f, 3f, 0.4f);
            return closed;
        }

        /// <summary>The cherry trees (Primavera) and the red maples (Otono) on the same spots, and cedars on the hills.</summary>
        private static void BuildTrees(Transform root)
        {
            Transform trees = new GameObject("Arboles").transform;
            trees.SetParent(root, false);
            foreach ((string key, string foliage) in new[] { (StorySetup.SpringGroup, "Sakura"), (StorySetup.AutumnGroup, "ArceRojo") })
            {
                var group = new GameObject(key).AddComponent<StateGroup>();
                group.Key = key;
                group.transform.SetParent(trees, false);
                for (int i = 0; i < TreeSpots.Length; i++)
                {
                    Vector2 p = TreeSpots[i];
                    GameObject tree = PlaceTree($"Arce_{i % 3}", group.transform, new Vector3(p.x, Height(p.x, p.y) - 0.1f, p.y), i * 47f, 0.9f + (i % 3) * 0.1f);
                    foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>())
                        r.sharedMaterials = new[] { Forest("Corteza"), Materials[foliage] };
                }
            }
            var rng = new System.Random(5100);
            Transform cedars = new GameObject("Cedros").transform;
            cedars.SetParent(trees, false);
            for (int placed = 0, tries = 0; placed < 40 && tries < 600; tries++)
            {
                float x = (float)(rng.NextDouble() * 84 - 42), z = (float)(rng.NextDouble() * 64 - 132);
                if (PlayableDistance(x, z) < 5f || z > PathBottomZ - 3f) continue;
                PlaceTree($"Cedro_{placed % 3}", cedars, new Vector3(x, Height(x, z) - 0.2f, z), (float)rng.NextDouble() * 360f, 0.85f + (float)rng.NextDouble() * 0.3f);
                placed++;
            }
        }

        private static GameObject PlaceTree(string prefab, Transform parent, Vector3 position, float yaw, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{prefab}.prefab"), parent);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            Static(go);
            return go;
        }

        /// <summary>Invisible walls around the terrace and along the path, and the fall limit.</summary>
        private static void BuildBounds(Transform root)
        {
            Transform bounds = new GameObject("Limites").transform;
            bounds.SetParent(root, false);
            float x = CourtHalfX + 0.5f, south = HallOrigin.z - DojoMeshes.BackZ - 2f;
            Wall(bounds, "Oeste", new Vector3(-x, Terrace + 4f, (south + CourtNorth) * 0.5f), new Vector3(1f, 10f, CourtNorth - south));
            Wall(bounds, "Este", new Vector3(x, Terrace + 4f, (south + CourtNorth) * 0.5f), new Vector3(1f, 10f, CourtNorth - south));
            Wall(bounds, "Sur", new Vector3(0f, Terrace + 4f, south), new Vector3(2f * x, 10f, 1f));
            float side = x - GateHalf - 0.3f;
            Wall(bounds, "Norte_Oeste", new Vector3(-(GateHalf + 0.3f + side * 0.5f), Terrace + 4f, CourtNorth + 0.4f), new Vector3(side, 10f, 0.6f));
            Wall(bounds, "Norte_Este", new Vector3(GateHalf + 0.3f + side * 0.5f, Terrace + 4f, CourtNorth + 0.4f), new Vector3(side, 10f, 0.6f));
            float pathLength = -ForestLevelBuilder.HalfDepth - CourtNorth;
            foreach (float px in new[] { -BoundHalf - 0.5f, BoundHalf + 0.5f })
                Wall(bounds, "Sendero", new Vector3(px, 3f, CourtNorth + pathLength * 0.5f), new Vector3(1f, 12f, pathLength));

            var fall = new GameObject("LimiteDeCaida") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            fall.transform.SetParent(root, false);
            fall.transform.position = new Vector3(0f, -10f, -100f);
            var box = fall.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(200f, 4f, 120f);
            fall.AddComponent<KillZone>();
        }

        // ─── The chapter ─────────────────────────────────────────────────────────────

        /// <summary>Cap1_Inicio, the training with T1 (which opens the gate) and the gate's trigger with T1b.</summary>
        private static void BuildStory(Transform root, GameObject closedGate)
        {
            var start = new GameObject(StartId).AddComponent<ChapterStart>();
            start.Id = StartId;
            start.transform.SetParent(root, false);
            start.transform.SetPositionAndRotation(StartPosition, Quaternion.identity);

            var t1 = new GameObject("T1").AddComponent<StorySequence>();
            t1.transform.SetParent(root, false);
            t1.Steps = StorySetup.T1Steps(step => UnityEventTools.AddBoolPersistentListener(step.OnEvent, closedGate.SetActive, false));
            var training = new GameObject("Entrenamiento").AddComponent<DojoTraining>();
            training.transform.SetParent(root, false);
            training.Chapter = 0;
            training.Completion = t1;
            training.Gate = closedGate;

            var gate = new GameObject(GateName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            gate.transform.SetParent(root, false);
            gate.transform.position = new Vector3(0f, Terrace + 1.5f, CourtNorth + 3f);
            var trigger = gate.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(BoundHalf * 2f, 3f, 2f);
            var t1b = gate.AddComponent<StorySequence>();
            t1b.Steps = StorySetup.T1bSteps();
            var story = gate.AddComponent<StoryTrigger>();
            story.Sequence = t1b;
            story.OnlyInChapter = 0;
        }

        private static bool Validate(Transform root)
        {
            bool ok = true;
            void Check(bool condition, string message)
            {
                if (!condition) { Debug.LogError($"{Tag} {message}"); ok = false; }
            }
            Check(root.GetComponentsInChildren<TrainingDummy>().Length == 4, "El patio debe tener 4 muñecos");
            foreach (Light l in root.GetComponentsInChildren<Light>(true)) Check(l.type != LightType.Directional, $"El dojo no trae sol propio ({l.name})");
            var training = root.GetComponentInChildren<DojoTraining>();
            Check(training != null && training.Completion != null && training.Gate != null, "El entrenamiento sin T1 o sin puerta");
            Check(training != null && training.Completion != null && System.Array.Exists(training.Completion.Steps, s => s.Kind == StorySequence.StepKind.Equip && s.Weapon != null) &&
                  System.Array.Exists(training.Completion.Steps, s => s.Kind == StorySequence.StepKind.Event && s.OnEvent.GetPersistentEventCount() == 1), "T1 debe entregar la katana y abrir la puerta");
            Check(root.Find(GateName)?.GetComponent<StoryTrigger>()?.Sequence != null, "La puerta sin T1b");
            Check(root.GetComponentInChildren<ChapterStart>() != null, $"Falta {StartId}");
            Check(root.Find($"{CourtyardName}/Ishida")?.GetComponent<Animator>()?.runtimeAnimatorController != null, "Ishida sin su pose");
            return ok;
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────────

        /// <summary>An invisible wall on Ground (world position, or local to <paramref name="parent"/>).</summary>
        private static void Wall(Transform parent, string name, Vector3 centre, Vector3 size, bool local = false)
        {
            var w = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
            w.transform.SetParent(parent, false);
            if (local) w.transform.localPosition = centre;
            else w.transform.position = centre;
            w.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>A box seen but not touched (sand, the path's earth): no collider, no shadow.</summary>
        private static void Visual(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion rotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Static(go);
        }

        /// <summary>A visible piece of a dummy (no collider: the dummy's own colliders are the body and the post).</summary>
        private static void Piece(Transform parent, PrimitiveType type, string name, Vector3 localPosition, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Static(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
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
