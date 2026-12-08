using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The end of the game (2026-11-29, Axel: "que la batalla final sea en un campo de flores blancas como las de
    /// Gladiador; al ver que vamos a matar al Comandante, él solo se mate con su propia espada por arrepentimiento, y al fin
    /// podamos encontrar a nuestra familia según el GDD para descansar en paz"). Past the escape's drop a postern opens in
    /// the town wall's east side onto a field of white flowers under the night, closed by hills and woods. The Commander
    /// waits in its middle; his arena (BossArena) shuts the postern behind the player. Brought down to a fifth of his
    /// health he kneels and takes his own life (CommanderRemorse); then the door of the family's house at the far end of the
    /// field (2026-12-02: the figures of light gave way to it) opens the last exit (FamilyReunion), and walking up to it
    /// ends the game (LevelExit: the farewell line and the credits).
    /// </summary>
    internal static partial class CapitalLevelBuilder
    {
        // The postern in the east wall (its doorway, z) and the field beyond it (x: from the wall out; z)
        public const float PosternZ0 = 126f, PosternZ1 = 132f;
        public const float FieldX0 = OriginX + WallHalfWidth + 1f, FieldX1 = OriginX + 116f, FieldZ0 = 96f, FieldZ1 = 164f;
        public static readonly Vector3 FieldCenter = new Vector3(OriginX + 84f, 0f, 130f);
        public static readonly Vector3 FamilyPosition = new Vector3(OriginX + 111f, 0f, 130f);
        public const string Checkpoint4Id = "N3_CP4", FieldName = "Campo_Flores";
        private const string FamilyControllerPath = ArtFolder + "/Familia.controller";   // (gone since 2026-12-02: deleted on building)
        // (2026-12-02) the family's house, centred on FamilyPosition: its door faces the field (west, toward the postern)
        public const float HouseHalfX = 3.6f, HouseHalfZ = 4.6f, HouseFloor = 0.55f, HouseWallHeight = 3f, DoorHalfWidth = 0.9f, DoorHeight = 2.1f;

        /// <summary>The field's ground: flat at the wall, rolling gently in the field, rising into hills beyond its edges.</summary>
        public static float FieldHeight(float x, float z)
        {
            float inside = Mathf.Clamp01((x - (FieldX0 + 4f)) / 10f);
            float roll = (Mathf.PerlinNoise(x * 0.045f + 3f, z * 0.045f + 11f) - 0.5f) * 2.2f + Mathf.Sin(x * 0.07f) * 0.35f;
            float outX = Mathf.Max(0f, x - (FieldX1 + 2f));
            float outZ = Mathf.Max(0f, FieldZ0 - 2f - z, z - (FieldZ1 + 2f));
            float beyond = Mathf.Max(outX, outZ);
            float hills = beyond > 0f ? Mathf.Pow(beyond, 1.25f) * 0.35f * (0.7f + Mathf.PerlinNoise(x * 0.02f, z * 0.02f) * 0.8f) : 0f;
            return inside * roll + hills;
        }

        private static void BuildFinale(Transform root)
        {
            var field = new GameObject(FieldName).transform;
            field.SetParent(root, false);

            // The ground: from the wall's foot out to the hills
            float gx0 = OriginX + WallHalfWidth + 5f, gx1 = OriginX + 200f, gz0 = 30f, gz1 = 230f;
            var ground = new GameObject("Suelo_Campo") { layer = LayerMask.NameToLayer("Ground") };
            ground.transform.SetParent(field, false);
            Vector3 gc = new Vector3((gx0 + gx1) * 0.5f, 0f, (gz0 + gz1) * 0.5f);
            ground.transform.position = gc;
            Mesh mesh = ForestMeshes.HeightField(gx1 - gx0, gz1 - gz0, 2f, (x, z) => FieldHeight(x + gc.x, z + gc.z));
            mesh.name = "Capital_Campo";
            mesh = SaveMesh(mesh);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            Material meadow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Montana/Materials/Valle.mat") ?? Materials["Suelo"];
            ground.AddComponent<MeshRenderer>().sharedMaterial = meadow;
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic);

            BuildFlowers(field);
            BuildPostern(root, field);

            // The field's edges: rocks and bushes with an invisible wall (the town wall closes its west side)
            LevelEdges.Line(field, "Borde_Norte", new Vector2(FieldX0, FieldZ1), new Vector2(FieldX1, FieldZ1), 4f, FieldHeight, 291);
            LevelEdges.Line(field, "Borde_Sur", new Vector2(FieldX0, FieldZ0), new Vector2(FieldX1, FieldZ0), 4f, FieldHeight, 292);
            LevelEdges.Line(field, "Borde_Este", new Vector2(FieldX1, FieldZ0), new Vector2(FieldX1, FieldZ1), 4f, FieldHeight, 293);

            // Woods on the hills around it
            var woods = new GameObject("Bosque_Campo").transform;
            woods.SetParent(field, false);
            var rng = new System.Random(2913);
            float R() => (float)rng.NextDouble();
            int trees = 0;
            for (float z = gz0 + 4f; z < gz1 - 4f; z += 6f)
                for (float x = gx0 + 4f; x < gx1 - 4f; x += 6f)
                {
                    float px = x + (R() - 0.5f) * 4.5f, pz = z + (R() - 0.5f) * 4.5f;
                    bool inField = px > FieldX0 - 6f && px < FieldX1 + 3f && pz > FieldZ0 - 3f && pz < FieldZ1 + 3f;
                    if (inField || R() < 0.25f) continue;
                    string kind = R() < 0.35f ? "Arce_" + rng.Next(0, 3) : "Cedro_" + rng.Next(0, 3);
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/{kind}.prefab");
                    if (prefab == null) continue;
                    GameObject tree = Place(prefab, woods, new Vector3(px, FieldHeight(px, pz) - 0.1f, pz), R() * 360f, 0.9f + R() * 0.4f);
                    foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    trees++;
                }

            // Moonlight over the field (the night's ambient alone left it black): soft cold lights high up, no shadows
            int n = 0;
            foreach (float dx in new[] { -18f, 18f })
                foreach (float dz in new[] { -18f, 18f })
                {
                    var moon = new GameObject($"Luz_Luna_{n++}").AddComponent<Light>();
                    moon.transform.SetParent(field, false);
                    moon.transform.position = FieldCenter + new Vector3(dx, 12f, dz);
                    moon.type = LightType.Point;
                    moon.range = 34f;
                    moon.intensity = 1.6f;
                    moon.color = new Color(0.72f, 0.8f, 1f);
                    moon.shadows = LightShadows.None;
                }

            BuildCommanderArena(root, field);
            BuildFamily(root, field);
            Debug.Log($"{Tag} Campo de flores: {trees} árboles alrededor, el Comandante y la familia.");
        }

        /// <summary>
        /// The white flowers: bunches of thin green stems with a white five-petal bloom each, in 12 m chunks (one mesh each,
        /// two materials, no shadows), seeded. The path from the postern to the family stays a little thinner.
        /// </summary>
        private static void BuildFlowers(Transform field)
        {
            Material white = FlowerMaterial("Flor_Blanca", new Color(0.93f, 0.94f, 0.9f), new Color(0.16f, 0.16f, 0.15f), 0.25f);
            Material stem = FlowerMaterial("Flor_Tallo", new Color(0.2f, 0.34f, 0.14f), Color.black, 0.1f);
            var flowers = new GameObject("Flores").transform;
            flowers.SetParent(field, false);
            var rng = new System.Random(2914);
            float R() => (float)rng.NextDouble();
            const float chunk = 12f, density = 5f;
            int count = 0, k = 0;
            for (float z0 = FieldZ0 - 1f; z0 < FieldZ1 + 1f; z0 += chunk)
                for (float x0 = FieldX0; x0 < FieldX1 + 1f; x0 += chunk)
                {
                    var v = new List<Vector3>();
                    var stems = new List<int>();
                    var blooms = new List<int>();
                    Vector3 origin = new Vector3(x0 + chunk * 0.5f, 0f, z0 + chunk * 0.5f);
                    int total = Mathf.RoundToInt(chunk * chunk * density);
                    for (int i = 0; i < total; i++)
                    {
                        float x = x0 + R() * chunk, z = z0 + R() * chunk;
                        if (x < FieldX0 + 1.5f || x > FieldX1 || z < FieldZ0 || z > FieldZ1) continue;
                        if (Mathf.Abs(z - FamilyPosition.z) < 1f && R() < 0.6f) continue;   // the way through, thinner
                        if (InHouse(x, z)) continue;   // (2026-12-02) not through the family's house
                        float y = FieldHeight(x, z), h = 0.3f + R() * 0.45f, lean = (R() - 0.5f) * 0.12f;
                        Vector3 foot = new Vector3(x, y, z) - origin, top = foot + new Vector3(lean, h, lean * 0.5f);
                        float a = R() * Mathf.PI;
                        Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.012f;
                        int s = v.Count;
                        v.Add(foot - side); v.Add(foot + side); v.Add(top + side); v.Add(top - side);
                        stems.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                        // The bloom: a centre and five petals' tips, tilted a little toward the sky
                        float r = 0.045f + R() * 0.035f, spin = R() * Mathf.PI * 2f;
                        Quaternion tilt = Quaternion.Euler((R() - 0.5f) * 40f, 0f, (R() - 0.5f) * 40f);
                        int c = v.Count;
                        v.Add(top + Vector3.up * 0.01f);
                        for (int p = 0; p < 10; p++)
                        {
                            float ang = spin + p * Mathf.PI * 2f / 10f, rr = p % 2 == 0 ? r : r * 0.35f;
                            v.Add(top + tilt * new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr));
                        }
                        for (int p = 0; p < 10; p++) blooms.AddRange(new[] { c, c + 1 + (p + 1) % 10, c + 1 + p });
                        count++;
                    }
                    if (v.Count == 0) continue;
                    var m = new Mesh { name = $"Capital_Flores_{k}", indexFormat = IndexFormat.UInt32 };
                    m.SetVertices(v);
                    m.subMeshCount = 2;
                    m.SetTriangles(stems, 0);
                    m.SetTriangles(blooms, 1);
                    var normals = new Vector3[v.Count];
                    for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                    m.normals = normals;
                    m.RecalculateBounds();
                    m = SaveMesh(m);
                    var go = new GameObject($"Flores_{k++}");
                    go.transform.SetParent(flowers, false);
                    go.transform.position = origin;
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = new[] { stem, white };
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                }
            Debug.Log($"{Tag} {count} flores blancas en {k} trozos.");
        }

        private static Material FlowerMaterial(string name, Color color, Color emission, float smoothness)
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
            mat.SetFloat("_Cull", 0f);   // both faces: the stems and the petals are single sheets
            mat.doubleSidedGI = true;
            if (emission.maxColorComponent > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                // (2026-11-29) not None: URP's material validation keeps _EMISSION only with an emissive GI flag
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// The postern: a doorway in the town wall's east side (BuildWalls leaves the gap) with its posts, lintel and roof,
        /// its door sliding shut behind the player while the Commander lives (his arena's gate), and N3_CP4 before it.
        /// </summary>
        private static void BuildPostern(Transform root, Transform field)
        {
            float x = OriginX + WallHalfWidth, zc = (PosternZ0 + PosternZ1) * 0.5f, w = PosternZ1 - PosternZ0;
            var gate = new GameObject("Portillo_Este").transform;
            gate.SetParent(field, false);
            foreach (int s in new[] { -1, 1 })
                TownDressing.Part(_town, gate, $"Pilar_{s}", new Vector3(x, 2.4f, zc + s * (w * 0.5f + 0.25f)), new Vector3(1.7f, 4.8f, 0.5f), "Vigas");
            TownDressing.Part(_town, gate, "Dintel", new Vector3(x, 4.9f, zc), new Vector3(1.9f, 0.4f, w + 1.2f), "Vigas");
            TownDressing.Part(_town, gate, "Muro_Sobre", new Vector3(x, (5.1f + WallHeight) * 0.5f, zc), new Vector3(1.5f, WallHeight - 5.1f, w), "Yeso", collider: true);
            TownDressing.GableRoof(_town, gate, "Tejado", new Vector3(x, WallHeight, zc), 2.6f, w + 2f, 0f);
            // Its door, outside the wall's face, open; it slides along the wall to shut
            GameObject door = Block(field, "Puerta_Portillo", new Vector3(x + 1.1f, 2.5f, zc), new Vector3(0.3f, 5f, w), "Madera");
            ArenaDoors.Make(door, new Vector3(0f, 0f, w + 0.6f), true);

            var cp = new GameObject(Checkpoint4Id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            cp.transform.SetParent(root, false);
            cp.transform.position = new Vector3(ExitX, 0f, ExitZ);
            var box = cp.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0f);
            box.size = new Vector3(3f, 3f, 8f);
            cp.AddComponent<Checkpoint>().Id = Checkpoint4Id;
        }

        /// <summary>The Commander in the middle of the field, his arena, his remorse and what his fall leaves.</summary>
        private static void BuildCommanderArena(Transform root, Transform field)
        {
            var arena = new GameObject(ArenaName).transform;
            arena.SetParent(field, false);
            arena.position = FieldCenter;
            float sizeX = FieldX1 - FieldX0 - 2f, sizeZ = FieldZ1 - FieldZ0 - 2f;
            Vector3 mid = new Vector3((FieldX0 + FieldX1) * 0.5f, 0f, (FieldZ0 + FieldZ1) * 0.5f);

            var zoneGo = new GameObject("Zona") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            zoneGo.transform.SetParent(arena, false);
            zoneGo.transform.position = mid;
            var zoneBox = zoneGo.AddComponent<BoxCollider>();
            zoneBox.isTrigger = true;
            zoneBox.size = new Vector3(sizeX, 8f, sizeZ);
            zoneBox.center = new Vector3(0f, 2f, 0f);
            var zone = zoneGo.AddComponent<EnemyZone>();

            Vector3 at = FieldCenter + Vector3.up * FieldHeight(FieldCenter.x, FieldCenter.z);
            CamposLevelBuilder.PlaceEnemy(arena, EnemySetup.CommanderPrefab, "Comandante", at, zone, null);
            Transform commander = arena.Find("Comandante");
            commander.rotation = Quaternion.Euler(0f, -90f, 0f);   // toward the postern
            Enemy boss = commander.GetComponent<Enemy>();

            // The fight closes once the player is a dozen metres into the field
            var trigger = new GameObject("Arena") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            trigger.transform.SetParent(arena, false);
            trigger.transform.position = mid + new Vector3(6f, 0f, 0f);
            var area = trigger.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.size = new Vector3(sizeX - 12f, 8f, sizeZ);
            area.center = new Vector3(0f, 2f, 0f);
            var bossArena = trigger.AddComponent<BossArena>();
            bossArena.Configure(boss, new[] { field.Find("Puerta_Portillo").gameObject });
            EditorUtility.SetDirty(bossArena);

            var remorse = trigger.AddComponent<CommanderRemorse>();
            remorse.Arena = bossArena;
            remorse.Line = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N3_Remordimiento.asset");
            EditorUtility.SetDirty(remorse);

            // He is named on stepping through the postern (GDD §8: he holds the family)
            var told = new GameObject("Linea_Comandante") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            told.transform.SetParent(arena, false);
            told.transform.position = new Vector3(FieldX0 + 3f, 1.5f, (PosternZ0 + PosternZ1) * 0.5f);
            var toldBox = told.AddComponent<BoxCollider>();
            toldBox.isTrigger = true;
            toldBox.size = new Vector3(3f, 3f, PosternZ1 - PosternZ0 + 2f);
            var story = told.AddComponent<StoryTrigger>();
            story.Line = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N3_Arena.asset");
            story.OnlyInChapter = 2;

            var aftermath = new GameObject("Tras_Jefe").AddComponent<BossAftermath>();
            aftermath.transform.SetParent(root, false);
            aftermath.Arena = bossArena;
            aftermath.Line = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N3_Jefe.asset");
            aftermath.Afterwards = null;   // (2026-11-29) the night stays as it is: nothing burns
            EditorUtility.SetDirty(aftermath);
            if (story.Line == null || aftermath.Line == null || remorse.Line == null)
                Debug.LogError($"{Tag} Faltan las líneas N3_Arena, N3_Remordimiento o N3_Jefe en {CampaignFolder}: CampaignSetup no se aplicó.");
        }

        /// <summary>
        /// (2026-12-02, Axel: "al llegar con la familia, que sea en una casa al fondo del campo con la puerta oriental
        /// abierta, pero que no se vea lo que hay adentro por la oscuridad de la noche") the family's house at the far end
        /// of the field: a farmhouse on a stone footing and a raised wooden floor, white plaster between dark posts, a tiled
        /// gabled roof, its sliding door (a shoji) pushed open beside the doorway that faces the field. Inside it is black:
        /// its walls and floor of the dark room's material and, two metres in, a darkness no light reaches; no light of its
        /// own. Its last exit is at the doorway, shut until the Commander is dead (FamilyReunion); walking up to it ends the
        /// game (LevelExit: the reunion's line and the credits). The family is inside, never seen.
        /// </summary>
        private static void BuildFamily(Transform root, Transform field)
        {
            // (the family's figures of light and their controller are gone with this house)
            foreach (string old in new[] { FamilyControllerPath, $"{MaterialFolder}/Familia_Luz.mat" })
                if (AssetDatabase.LoadMainAssetAtPath(old) != null) AssetDatabase.DeleteAsset(old);

            var house = new GameObject("Casa_Familia").transform;
            house.SetParent(field, false);
            Vector3 c = FamilyPosition;
            float y = Mathf.Max(FieldHeight(c.x - HouseHalfX, c.z - HouseHalfZ), FieldHeight(c.x - HouseHalfX, c.z + HouseHalfZ),
                                FieldHeight(c.x + HouseHalfX, c.z - HouseHalfZ), FieldHeight(c.x + HouseHalfX, c.z + HouseHalfZ), FieldHeight(c.x, c.z));
            float floor = y + HouseFloor, top = floor + HouseWallHeight, front = c.x - HouseHalfX;
            GameObject Part(string name, Vector3 center, Vector3 size, string material, bool collider = true) =>
                TownDressing.Part(_town, house, name, center, size, material, collider: collider);

            // The footing (down into the ground, wherever it dips) and the raised floor
            Part("Cimiento", new Vector3(c.x, (y - 1f + floor - 0.12f) * 0.5f, c.z), new Vector3(2f * HouseHalfX + 0.3f, floor - 0.12f - (y - 1f), 2f * HouseHalfZ + 0.3f), "Piedra");
            Part("Suelo", new Vector3(c.x, floor - 0.06f, c.z), new Vector3(2f * HouseHalfX, 0.12f, 2f * HouseHalfZ), "Interior");
            Part("Piedra_Escalon", new Vector3(front - 0.6f, (y - 0.3f + floor - 0.35f) * 0.5f, c.z), new Vector3(0.9f, floor - 0.35f - (y - 0.3f), 1.6f), "Piedra");

            // The walls: plaster outside, the dark room's lining inside; the front open in its middle (the doorway)
            const float t = 0.2f, lining = 0.04f;
            float inX0 = front + t, inX1 = c.x + HouseHalfX - t, inZ0 = c.z - HouseHalfZ + t, inZ1 = c.z + HouseHalfZ - t;
            float midY = (floor + top) * 0.5f, h = top - floor;
            Part("Muro_Fondo", new Vector3(c.x + HouseHalfX - t * 0.5f, midY, c.z), new Vector3(t, h, 2f * HouseHalfZ), "Yeso");
            foreach (int s in new[] { -1, 1 })
            {
                Part($"Muro_Lado_{s}", new Vector3(c.x, midY, c.z + s * (HouseHalfZ - t * 0.5f)), new Vector3(2f * HouseHalfX, h, t), "Yeso");
                float sideLen = HouseHalfZ - DoorHalfWidth;
                Part($"Muro_Frente_{s}", new Vector3(front + t * 0.5f, midY, c.z + s * (DoorHalfWidth + sideLen * 0.5f)), new Vector3(t, h, sideLen), "Yeso");
                Part($"Forro_Lado_{s}", new Vector3((inX0 + inX1) * 0.5f, midY, s > 0 ? inZ1 - lining * 0.5f : inZ0 + lining * 0.5f), new Vector3(inX1 - inX0, h, lining), "Interior", false);
                Part($"Forro_Frente_{s}", new Vector3(inX0 + lining * 0.5f, midY, c.z + s * (DoorHalfWidth + sideLen * 0.5f)), new Vector3(lining, h, sideLen - t), "Interior", false);
            }
            Part("Forro_Fondo", new Vector3(inX1 - lining * 0.5f, midY, c.z), new Vector3(lining, h, inZ1 - inZ0), "Interior", false);
            Part("Dintel", new Vector3(front + t * 0.5f, (floor + DoorHeight + top) * 0.5f, c.z), new Vector3(t, top - floor - DoorHeight, 2f * DoorHalfWidth), "Yeso");
            Part("Techo_Interior", new Vector3(c.x, top - 0.03f, c.z), new Vector3(2f * HouseHalfX - 2f * t, 0.06f, 2f * HouseHalfZ - 2f * t), "Interior", false);
            // The dark posts at the corners and the doorway's frame, the beam under the eaves
            foreach (int sz in new[] { -1, 1 })
                foreach (float px in new[] { front, c.x + HouseHalfX })
                    Part($"Poste_{px:0}_{sz}", new Vector3(px, midY, c.z + sz * HouseHalfZ), new Vector3(0.26f, h, 0.26f), "Vigas", false);
            foreach (int sz in new[] { -1, 1 })
                Part($"Marco_Puerta_{sz}", new Vector3(front - 0.02f, floor + DoorHeight * 0.5f, c.z + sz * DoorHalfWidth), new Vector3(0.24f, DoorHeight, 0.16f), "Vigas", false);
            Part("Marco_Dintel", new Vector3(front - 0.02f, floor + DoorHeight + 0.08f, c.z), new Vector3(0.24f, 0.16f, 2f * DoorHalfWidth + 0.16f), "Vigas", false);
            Part("Viga_Alero", new Vector3(front - 0.02f, top - 0.12f, c.z), new Vector3(0.24f, 0.24f, 2f * HouseHalfZ + 0.3f), "Vigas", false);

            // The shoji pushed open: slid in front of the wall beside the doorway, paper in a frame of thin bars
            Vector3 door = new Vector3(front - 0.12f, floor + DoorHeight * 0.5f, c.z + DoorHalfWidth * 2f - 0.05f);
            Part("Shoji", door, new Vector3(0.03f, DoorHeight - 0.1f, 2f * DoorHalfWidth - 0.1f), "Yeso", false);
            for (int k = -1; k <= 1; k++)
                Part($"Shoji_Barra_V_{k}", door + new Vector3(-0.03f, 0f, k * DoorHalfWidth * 0.95f), new Vector3(0.04f, DoorHeight - 0.1f, 0.04f), "Vigas", false);
            for (int k = -2; k <= 2; k++)
                Part($"Shoji_Barra_H_{k}", door + new Vector3(-0.03f, k * (DoorHeight - 0.1f) * 0.24f, 0f), new Vector3(0.04f, 0.04f, 2f * DoorHalfWidth - 0.1f), "Vigas", false);

            // Two metres in, a darkness no light reaches: nothing inside is seen from the field
            Material dark = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Casa_Oscuridad.mat");
            if (dark == null)
            {
                dark = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(dark, $"{MaterialFolder}/Casa_Oscuridad.mat");
            }
            dark.SetColor("_BaseColor", Color.black);
            EditorUtility.SetDirty(dark);
            GameObject black = Part("Oscuridad", new Vector3(inX0 + 2f, midY, c.z), new Vector3(0.02f, h, inZ1 - inZ0), "Interior", false);
            black.GetComponent<MeshRenderer>().sharedMaterial = dark;

            // The roof: tiled, its ridge along the house, its eaves over the doorway; its gables closed with plaster
            TownDressing.GableRoof(_town, house, "Tejado", new Vector3(c.x, top, c.z), 2f * HouseHalfX + 0.2f, 2f * HouseHalfZ + 0.2f, 0f, 30f, 0.9f);
            float gx = HouseHalfX + 0.1f, gTop = gx * Mathf.Tan(30f * Mathf.Deg2Rad);
            var gable = new ForestMeshes.Builder(1);
            foreach (float gz in new[] { -HouseHalfZ, HouseHalfZ })
            {
                Vector3 a = new Vector3(-gx, 0f, gz), b = new Vector3(gx, 0f, gz), apex = new Vector3(0f, gTop, gz);
                gable.Tri(0, a, apex, b);
                gable.Tri(0, b, apex, a);
            }
            Mesh gableMesh = gable.Build("Casa_Familia_Hastiales");
            gableMesh.name = "Casa_Familia_Hastiales";
            gableMesh = SaveMesh(gableMesh);
            var gables = new GameObject("Hastiales");
            gables.transform.SetParent(house, false);
            gables.transform.position = new Vector3(c.x, top, c.z);
            gables.AddComponent<MeshFilter>().sharedMesh = gableMesh;
            gables.AddComponent<MeshRenderer>().sharedMaterial = _town["Yeso"];

            // A stone lantern by the path (it has no light)
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Linterna.prefab");
            if (lantern != null)
            {
                var l = (GameObject)PrefabUtility.InstantiatePrefab(lantern, house);
                Vector3 lp = new Vector3(front - 2.5f, 0f, c.z - HouseHalfZ + 0.8f);
                lp.y = FieldHeight(lp.x, lp.z);
                l.transform.position = lp;
            }

            // The last exit, at the doorway: its farewell line is the reunion (CampaignSetup)
            var exitGo = new GameObject(ExitName) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            exitGo.transform.SetParent(field, false);
            exitGo.transform.position = new Vector3(front - 1.2f, y, c.z);
            var exitBox = exitGo.AddComponent<BoxCollider>();
            exitBox.isTrigger = true;
            exitBox.center = new Vector3(0f, 1.5f, 0f);
            exitBox.size = new Vector3(2.4f, 3f, 2f * DoorHalfWidth + 2f);
            var exit = exitGo.AddComponent<LevelExit>();
            exit.Level = 2;
            exit.Farewell = AssetDatabase.LoadAssetAtPath<NarrationLine>($"{CampaignFolder}/Lineas/N3_Reencuentro.asset");
            if (exit.Farewell == null) Debug.LogError($"{Tag} Falta la línea N3_Reencuentro: CampaignSetup no se aplicó.");
            EditorUtility.SetDirty(exit);

            var reunion = new GameObject("Reencuentro").AddComponent<FamilyReunion>();
            reunion.transform.SetParent(field, false);
            reunion.Arena = field.Find(ArenaName + "/Arena").GetComponent<BossArena>();
            reunion.Exit = exit;
            EditorUtility.SetDirty(reunion);
        }

        /// <summary>True inside the house's footprint (with a margin): no flowers grow through its floor.</summary>
        private static bool InHouse(float x, float z) =>
            Mathf.Abs(x - FamilyPosition.x) < HouseHalfX + 1.2f && Mathf.Abs(z - FamilyPosition.z) < HouseHalfZ + 0.4f;
    }
}
