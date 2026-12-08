using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The mountain's dressing (2026-11-28, Axel's list): a landslide that explains the climb, broken stairs and ladders at
    /// the pieces that are climbed, many more rocks over the whole mountain, and life around the broken bridge. Scenery
    /// only: no colliders, so the parkour pieces and the floors are exactly what they were.
    /// </summary>
    internal static partial class MontanaLevelBuilder
    {
        /// <summary>A climbed piece: its centre (x), its face (z, facing −z), its foot and its top (y).</summary>
        private readonly struct Climb
        {
            public readonly string Name;
            public readonly float X, Z, Foot, Top;
            public readonly bool Wall;
            public Climb(string name, float x, float z, float foot, float top, bool wall) { Name = name; X = x; Z = z; Foot = foot; Top = top; Wall = wall; }
        }

        private static readonly Climb[] Climbs =
        {
            new Climb("Escalon", 0f, LedgeZ, 0f, LedgeTop, false),
            new Climb("Muro_1", Wall1X, Wall1Z, LedgeTop, Terrace2Y, true),
            new Climb("Terraza", Ledge2X, Ledge2Z, Terrace2Y, Terrace2Y + LedgeTop, false),
            new Climb("Bloque", 0f, MantleZ, BridgeY, MantleTop, false),
            new Climb("Muro_2", Wall2X, Wall2Z, MantleTop, Terrace5Y, true),
            new Climb("Cornisa_Final", Ledge3X, Ledge3Z, Terrace5Y, Terrace6Y, false),
        };

        private static void BuildDressing(Transform root)
        {
            var rng = new System.Random(2911);
            float R() => (float)rng.NextDouble();
            GameObject[] rocks = System.Array.ConvertAll(Prefabs("Roca", 4), MountainRockPrefab), cedars = Prefabs("Cedro", 3);
            var dressing = new GameObject("Derrumbe").transform;
            dressing.SetParent(root, false);

            // (2026-11-29, Axel: "las piedras las puedo atravesar"; 2026-12-01: "que las montañas de piedras no las puedas
            // atravesar": every pile, boulder and slope rock now) a rock the player can reach keeps its convex collider (Ground):
            // only the ones out of reach are scenery. Every rock wears the mountain's tone (MountainRock)
            GameObject Rock(Transform parent, string name, Vector3 at, float scale, bool shadows, bool solid = false)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(rocks[rng.Next(rocks.Length)], parent);
                go.name = name;
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(R() * 30f - 15f, R() * 360f, R() * 30f - 15f));
                go.transform.localScale = Vector3.one * scale;
                if (!solid) foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }
            GameObject Part(Transform parent, string name, Vector3 at, Vector3 size, string material, Quaternion rotation)
            {
                GameObject go = Box(parent, name, at, size, material, collider: false, rotation: rotation, layer: "Default");
                return go;
            }
            // Sizes in steps: one box mesh per size (MetricBox)
            float Q(float v) => Mathf.Max(0.1f, Mathf.Round(v * 10f) / 10f);

            // ─── The broken stairs and ladders: why each piece is climbed ───────────────────
            // A ledge was reached by stone steps set into its face, along its east half: the lower ones broke away and lie
            // at its foot, the upper ones still jut from the face. A climbing wall had a ladder: its upper part still leans
            // on the top, snapped halfway; its lower part lies on the ground.
            var stairs = new GameObject("Escaleras_Rotas").transform;
            stairs.SetParent(dressing, false);
            foreach (Climb c in Climbs)
            {
                var g = new GameObject("Escalera_" + c.Name).transform;
                g.SetParent(stairs, false);
                float rise = c.Top - c.Foot;
                if (!c.Wall)
                {
                    int steps = Mathf.Max(3, Mathf.RoundToInt(rise / 0.45f));
                    float stepRise = rise / steps, stepWidth = 1.3f / steps * 1.6f;
                    for (int k = 0; k < steps; k++)
                    {
                        float x = c.X + 0.7f + k * (1.3f / steps), y = c.Foot + (k + 1) * stepRise;
                        if (k >= steps / 2)
                            Part(g, $"Peldano_{k}", new Vector3(x, y - 0.1f, c.Z - 0.18f), new Vector3(Q(stepWidth), 0.2f, 0.4f), "Piedra", Quaternion.Euler(0f, 0f, (R() - 0.5f) * 4f));
                        else
                        {
                            // the stub left in the face, and the step itself fallen at the foot
                            Part(g, $"Peldano_Roto_{k}", new Vector3(x, y - 0.1f, c.Z - 0.05f), new Vector3(Q(stepWidth), 0.2f, 0.1f), "Piedra", Quaternion.identity);
                            Part(g, $"Peldano_Caido_{k}", new Vector3(x + (R() - 0.5f) * 0.8f, c.Foot + 0.1f, c.Z - 0.6f - R() * 0.9f), new Vector3(Q(stepWidth), 0.2f, 0.4f), "Piedra",
                                 Quaternion.Euler((R() - 0.5f) * 40f, R() * 360f, (R() - 0.5f) * 40f));
                        }
                    }
                    // (2026-11-29) the fallen steps' rubble lies beside the piece, against the wall, not in front of the face
                    // that is climbed (it stood in the way and the body went through it)
                    if (rocks.Length > 0)
                        for (int k = 0; k < 3; k++)
                            Rock(g, $"Escombro_{k}", new Vector3(c.X + 2.5f + R() * 0.7f, c.Foot - 0.15f, c.Z - 0.3f - R() * 0.9f), 0.35f + R() * 0.3f, true, true);
                    BreakLedge(g, c, R);
                }
                else
                {
                    // The ladder's upper half, leaning on the top at its east side, broken off halfway down
                    float x = c.X + 1.3f, lean = 0.45f;
                    Vector3 top = new Vector3(x, c.Top + 0.2f, c.Z - 0.05f), mid = new Vector3(x, c.Foot + rise * 0.5f, c.Z - lean);
                    Vector3 dir = (top - mid).normalized;
                    Quaternion along = Quaternion.LookRotation(Vector3.forward, dir);
                    float len = Vector3.Distance(top, mid);
                    for (int s = -1; s <= 1; s += 2)
                        Part(g, $"Larguero_{s}", (top + mid) * 0.5f + Vector3.right * s * 0.22f, new Vector3(0.07f, Q(len), 0.07f), "Madera", along);
                    for (int k = 1; k < 4; k++)
                        Part(g, $"Travesano_{k}", Vector3.Lerp(mid, top, k / 4f), new Vector3(0.5f, 0.05f, 0.05f), "Madera", along);
                    // Its lower half on the ground, a rung hanging from it
                    Vector3 ground = new Vector3(x + 0.6f, c.Foot + 0.05f, c.Z - 1.4f);
                    Quaternion lying = Quaternion.Euler(90f, 25f, 0f);
                    for (int s = -1; s <= 1; s += 2)
                        Part(g, $"Larguero_Caido_{s}", ground + lying * new Vector3(s * 0.22f, 0f, 0f), new Vector3(0.07f, Q(len * 0.9f), 0.07f), "Madera", lying);
                    for (int k = 0; k < 3; k++)
                        Part(g, $"Travesano_Caido_{k}", ground + lying * new Vector3(0f, (k - 1) * 0.4f, 0f), new Vector3(0.5f, 0.05f, 0.05f), "Madera", lying);
                    if (rocks.Length > 0)
                        Rock(g, "Escombro", new Vector3(c.X - 2.6f, c.Foot - 0.2f, c.Z - 0.6f), 0.5f, true, true);
                }
            }

            if (rocks.Length == 0) { Debug.LogError($"{Tag} Faltan las rocas del bosque."); return; }

            // ─── The landslide: boulders and scree come down onto the terraces ───────────────
            // Along each leg of the climb, piles against both walls (a little into the path\x27s edge, never its middle) and
            // boulders resting on the rock above it
            var slide = new GameObject("Derrumbe_Rocas").transform;
            slide.SetParent(dressing, false);
            int piles = 0;
            foreach (Leg leg in Legs)
            {
                if (leg.Half > 4f) continue;
                Vector2 ab = leg.B - leg.A;
                float len = ab.magnitude;
                if (len < 2f) continue;
                Vector2 dir = ab / len, side = new Vector2(dir.y, -dir.x);
                for (float t = 1f; t < len - 1f; t += 2.2f + R() * 2f)
                {
                    int s = R() < 0.5f ? -1 : 1;
                    Vector2 q = leg.A + dir * t + side * s * (leg.Half + 0.25f + R() * 0.4f);
                    if (q.y > RavineZ0 - 1f && q.y < RavineZ1 + 1f) continue;
                    if (NearParkour(q.x, q.y)) continue;
                    float floor = Mathf.Lerp(leg.YA, leg.YB, Mathf.Clamp01(t / len));
                    float scale = 0.5f + R() * 0.7f;
                    Rock(slide, $"Monton_{piles++}", new Vector3(q.x, floor - 0.25f * scale, q.y), scale, true, true);
                    // the scree above it, up the wall
                    for (int k = 1; k <= 2; k++)
                    {
                        Vector2 up = q + side * s * (0.9f * k + R() * 0.6f);
                        Rock(slide, $"Monton_{piles++}", new Vector3(up.x, Height(up.x, up.y) - 0.3f, up.y), 0.6f + R() * 0.9f, true);
                    }
                }
            }
            // Boulders that came down from above, on the shoulders of the climb
            int boulders = 0;
            for (int i = 0; i < 900 && boulders < 140; i++)
            {
                float x = (R() * 2f - 1f) * 60f, z = Mathf.Lerp(GroundZ0 + 8f, SummitEdgeZ, R());
                float d = PathDistance(x, z, out _);
                if (d < 3f || d > 22f || (z > RavineZ0 - 3f && z < RavineZ1 + 3f)) continue;
                Rock(slide, $"Penasco_{boulders++}", new Vector3(x, Height(x, z) - 0.6f, z), 1.4f + R() * 2.2f, d < 9f, true);
            }
            // Cedars the slide brought down, lying across the slopes (never on the path)
            int fallen = 0;
            if (cedars.Length > 0)
                for (int i = 0; i < 300 && fallen < 18; i++)
                {
                    float x = (R() * 2f - 1f) * 40f, z = Mathf.Lerp(GroundZ0 + 10f, SummitEdgeZ - 6f, R());
                    float d = PathDistance(x, z, out _);
                    if (d < 4f || d > 16f || (z > RavineZ0 - 3f && z < RavineZ1 + 3f)) continue;
                    var tree = (GameObject)PrefabUtility.InstantiatePrefab(cedars[rng.Next(cedars.Length)], slide);
                    tree.name = $"Cedro_Caido_{fallen++}";
                    tree.transform.SetPositionAndRotation(new Vector3(x, Height(x, z) + 0.3f, z), Quaternion.Euler(0f, R() * 360f, 0f) * Quaternion.Euler(78f + R() * 8f, 0f, 0f));
                    tree.transform.localScale = Vector3.one * (0.8f + R() * 0.3f);
                    foreach (Collider col in tree.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                    foreach (Renderer r in tree.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                }

            // ─── Rocks all over the mountain: no smooth surface ─────────────────────────
            var field = new GameObject("Rocas_Ladera").transform;
            field.SetParent(dressing, false);
            int stones = 0;
            for (int i = 0; i < 4000 && stones < 460; i++)
            {
                float x = (R() * 2f - 1f) * (GroundX - 4f), z = Mathf.Lerp(GroundZ0 + 4f, GroundZ1 - 4f, R());
                float d = Mathf.Min(PathDistance(x, z, out _), DescentDistance(x, z, out _));
                if (d < 2.5f) continue;
                if (z > SummitEdgeZ - 2f && Mathf.Abs(x) < 30f) continue;   // the view from the lookout stays open
                Rock(field, $"Roca_{stones++}", new Vector3(x, Height(x, z) - 0.25f, z), 0.4f + R() * 1.6f, d < 7f, true);
            }

            BuildRavineWalls(dressing, (n, at, s, sh) => Rock(null, n, at, s, sh), R);
            // The slab past the bridge (Losa_Deslizar): a long flat rock over the slide bar, its underside on the bar, and a
            // boulder on each side holding it, solid against the walls
            var slab = new GameObject("Losa_Caida").transform;
            slab.SetParent(dressing, false);
            GameObject slabRock = Rock(slab, "Losa", new Vector3(0f, BridgeY + 2.4f, SlideZ), 1f, true);
            slabRock.transform.rotation = Quaternion.Euler(R() * 6f - 3f, 90f + R() * 8f - 4f, R() * 6f - 3f);
            Bounds unit = RenderBounds(slabRock);
            // turned 90° about y: its local z runs across the way (world x), its local x along it (world z)
            slabRock.transform.localScale = new Vector3(1.4f / Mathf.Max(0.1f, unit.size.z), 1.5f / Mathf.Max(0.1f, unit.size.y), 4.8f / Mathf.Max(0.1f, unit.size.x));
            float under = RenderBounds(slabRock).min.y - (BridgeY + ParkourStandard.Spec(ParkourObstacleType.SlideBar).Height + ParkourStandard.SlideBarThickness - 0.05f);
            slabRock.transform.position -= Vector3.up * under;
            // (2026-11-30, Axel: "en el slide asegúrate que no se quede a medio camino") at x ±2.7 their rough sides reached
            // 0.8 m from the middle and caught the sliding body under the slab: now outside the way's walls (x ±2), the
            // channel under the slab clear from wall to wall
            for (int s = -1; s <= 1; s += 2)
                Rock(slab, s < 0 ? "Pena_Oeste" : "Pena_Este", new Vector3(s * 3.7f, BridgeY - 0.3f, SlideZ + R() * 0.6f - 0.3f), 1.5f + R() * 0.4f, true, true);
            BuildBridgeLife(root, rocks, R);
            Debug.Log($"{Tag} Derrumbe: {piles} rocas en las terrazas, {boulders} peñascos, {fallen} cedros caídos y {stones} rocas en la ladera.");
        }

        /// <summary>
        /// Near a piece of parkour (2026-11-29, Axel: "si activé la animación de vault"): the climbed pieces, the trunk vaulted
        /// on the first terrace and the bridge's heads. No rock of the landslide lies there: the body passed through them.
        /// </summary>
        private static bool NearParkour(float x, float z)
        {
            foreach (var p in Pieces) if (x > p.x0 - 1.5f && x < p.x1 + 1.5f && z > p.z0 - 2.5f && z < p.z1 + 1f) return true;
            if (Mathf.Abs(x - VaultX) < 3.5f && Mathf.Abs(z - Terrace1Z) < 3.5f) return true;
            if (Mathf.Abs(x) < 3.5f && Mathf.Abs(z - SlideZ) < 2.5f) return true;
            return Mathf.Abs(x) < 3f && ((z > RavineZ0 - 4f && z < RavineZ0 + 1f) || (z > RavineZ1 - 1f && z < RavineZ1 + 4f));
        }

        private static readonly Dictionary<Material, Material> MountainRocks = new Dictionary<Material, Material>();

        private static Bounds RenderBounds(GameObject go)
        {
            Renderer[] all = go.GetComponentsInChildren<Renderer>();
            if (all.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = all[0].bounds;
            foreach (Renderer r in all) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// The mountain's own copy of a forest rock (Art/Montana/Prefabs/&lt;name&gt;_Montana.prefab): the same scan and
        /// collider in the mountain's tone (MountainRock). A material override on each instance did not hold (its target
        /// inside the scanned model's prefab was lost on saving the scene).
        /// </summary>
        private static GameObject MountainRockPrefab(GameObject source)
        {
            if (source == null) return null;
            string folder = ArtFolder + "/Prefabs";
            Ensure(folder);
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, MountainRock);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(copy, $"{folder}/{source.name}_Montana.prefab");
            Object.DestroyImmediate(copy);
            return saved;
        }

        /// <summary>
        /// (2026-11-29, Axel: "las montañas y piedras se ven muy disparejas, unifícalas") the scanned rocks were the forest's
        /// warm sandstone against the mountain's grey granite: on the mountain each wears a copy cooled and darkened toward the
        /// cliff's grey (a little of its own colour stays, so no two read the same).
        /// </summary>
        private static Material MountainRock(Material source)
        {
            if (source == null || !source.HasProperty("_BaseColor")) return source;
            if (MountainRocks.TryGetValue(source, out Material done)) return done;
            string path = $"{MaterialFolder}/{source.name}_Montana.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.CopyPropertiesFromMaterial(source);
            Color c = source.GetColor("_BaseColor");
            var cooled = new Color(c.r * 0.66f, c.g * 0.72f, c.b * 0.86f, c.a);
            mat.SetColor("_BaseColor", cooled);
            // (2026-11-30) the legacy _Color follows it, as WorldMaterials keeps it on every material: copied from the source,
            // it was left at the forest rock's and every rebuild undid the sync
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", cooled);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Min(mat.GetFloat("_Smoothness"), 0.25f));
            EditorUtility.SetDirty(mat);
            MountainRocks[source] = mat;
            return mat;
        }

        /// <summary>
        /// (2026-11-29, Axel: "las cornisas para brincar a las escaleras deben estar rotas") a climbed ledge of planks looks
        /// broken: plank ends of uneven length splinter out of its face just under the lip, a few snapped and hanging, the lip
        /// itself chipped by stones lying on it at the sides. Scenery only: the hands still grip the piece's top.
        /// </summary>
        private static void BreakLedge(Transform parent, Climb c, System.Func<float> R)
        {
            int planks = 7;
            float width = 4f / planks;
            for (int k = 0; k < planks; k++)
            {
                if (R() < 0.25f) continue;   // a gap where a plank is gone
                float x = c.X - 2f + width * (k + 0.5f);
                float over = 0.06f + R() * 0.16f, hang = R() < 0.3f ? 25f + R() * 40f : R() * 8f;
                var rot = Quaternion.Euler(hang, (R() - 0.5f) * 10f, (R() - 0.5f) * 6f);
                Vector3 hinge = new Vector3(x, c.Top - 0.12f - R() * 0.12f, c.Z);
                float length = Mathf.Round((over + 0.1f) * 20f) / 20f;
                Box(parent, $"Tabla_Rota_{k}", hinge + rot * new Vector3(0f, 0f, -length * 0.5f), new Vector3(width - 0.05f, 0.08f, length), "Tablones",
                    collider: false, rotation: rot, layer: "Default");
            }
            // splinters along the lip and a dark hole where the face broke in
            for (int k = 0; k < 4; k++)
            {
                float x = c.X - 1.7f + R() * 3.4f;
                Box(parent, $"Astilla_{k}", new Vector3(x, c.Top - 0.35f - R() * 0.5f, c.Z - 0.04f), new Vector3(0.05f, Mathf.Round((0.4f + R() * 0.3f) * 10f) / 10f, 0.06f), "MaderaOscura",
                    collider: false, rotation: Quaternion.Euler(0f, 0f, (R() - 0.5f) * 50f), layer: "Default");
            }
            Box(parent, "Hueco", new Vector3(c.X + (R() - 0.5f) * 2f, (c.Foot + c.Top) * 0.5f, c.Z - 0.02f), new Vector3(0.6f, 0.4f, 0.03f), "Carbon",
                collider: false, rotation: Quaternion.Euler(0f, 0f, (R() - 0.5f) * 30f), layer: "Default");
        }

        /// <summary>
        /// (2026-11-29, Axel: "el barranco: paredes irregulares y asimétricas, con salientes, grietas, capas y rocas") the
        /// ravine's walls under the bridge: shelves of rock jutting out in layers at uneven depths (more on the south wall,
        /// which leans back), stones lying on some of them, dark cracks running down between, rubble at the foot. Scenery
        /// only (out of reach: a fall here is death). The wall's line itself wanders (Height: RavineJag).
        /// </summary>
        private static void BuildRavineWalls(Transform dressing, System.Func<string, Vector3, float, bool, GameObject> rock, System.Func<float> R)
        {
            var walls = new GameObject("Barranco_Paredes").transform;
            walls.SetParent(dressing, false);
            int n = 0;
            foreach (int side in new[] { -1, 1 })
                for (float x = -16f; x <= 16f; x += 1.6f + R() * 1.6f)
                {
                    for (float y = RavineFloor + 1.5f + R() * 2f; y < BridgeY - 2f; y += 2.6f + R() * 2.6f)
                    {
                        // The wall at this height: walk from the stream out until the rock rises over y
                        float z = RiverZ;
                        for (int i = 0; i < 60 && Height(x, z) < y; i++) z += side * 0.25f;
                        if (Height(x, z) < y) continue;
                        bool bridge = Mathf.Abs(x) < 2.4f && y > BridgeY - 4f;
                        if (bridge) continue;
                        float roll = R();
                        if (roll < 0.45f)
                        {
                            // A shelf of the rock's layers, long along the wall
                            GameObject shelf = rock($"Estrato_{n++}", new Vector3(x, y - 0.2f, z - side * 0.25f), 1f, R() < 0.5f);
                            shelf.transform.SetParent(walls, true);
                            shelf.transform.rotation = Quaternion.Euler((R() - 0.5f) * 8f, (R() - 0.5f) * 14f, (R() - 0.5f) * 10f);
                            shelf.transform.localScale = new Vector3(1.6f + R() * 2f, 0.35f + R() * 0.35f, 0.9f + R() * 0.8f);
                            if (R() < 0.5f)
                            {
                                GameObject stone = rock($"Piedra_Estrato_{n++}", new Vector3(x + (R() - 0.5f), y + 0.15f, z - side * 0.6f), 0.25f + R() * 0.3f, false);
                                stone.transform.SetParent(walls, true);
                            }
                        }
                        else if (roll < 0.62f)
                        {
                            // A crack running down the face
                            GameObject crack = Box(walls, $"Grieta_{n++}", new Vector3(x, y, z - side * 0.04f), new Vector3(0.15f, Mathf.Round(2f + R() * 4f), 0.05f), "Carbon",
                                collider: false, rotation: Quaternion.Euler(0f, 0f, (R() - 0.5f) * 24f), layer: "Default");
                        }
                        else if (roll < 0.8f)
                        {
                            GameObject boulder = rock($"Saliente_{n++}", new Vector3(x, y, z - side * 0.2f), 0.8f + R() * 1.4f, R() < 0.4f);
                            boulder.transform.SetParent(walls, true);
                        }
                    }
                    // rubble at the wall's foot, by the stream
                    float fz = RiverZ;
                    for (int i = 0; i < 60 && Height(x, fz) < RavineFloor + 1f; i++) fz += side * 0.25f;
                    GameObject rubble = rock($"Escombro_Barranco_{n++}", new Vector3(x + (R() - 0.5f), Height(x, fz - side * 0.6f) - 0.2f, fz - side * 0.6f), 0.5f + R() * 0.9f, false);
                    rubble.transform.SetParent(walls, true);
                }
            Debug.Log($"{Tag} Barranco: {n} estratos, grietas y salientes en sus paredes.");
        }

        /// <summary>
        /// (2026-11-28, Axel: "en la sección del puente pon más cosas para que se vea más vivo") stone lanterns at both heads,
        /// prayer flags from the posts to the cliff, crates and a barrel left by those who crossed, a waterfall off the north
        /// wall into the stream, its mist, and the water\x27s sound.
        /// </summary>
        private static void BuildBridgeLife(Transform root, GameObject[] rocks, System.Func<float> R)
        {
            var life = new GameObject("Puente_Vida").transform;
            life.SetParent(root, false);
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestPrefabs}/Linterna.prefab");
            foreach ((string name, float x, float z) in new[] { ("Sur_O", -2.3f, RavineZ0 - 1.6f), ("Sur_E", 2.3f, RavineZ0 - 1.6f), ("Norte_O", -2.3f, RavineZ1 + 1.6f), ("Norte_E", 2.3f, RavineZ1 + 1.6f) })
                if (lantern != null)
                {
                    var l = (GameObject)PrefabUtility.InstantiatePrefab(lantern, life);
                    l.name = "Linterna_" + name;
                    l.transform.SetPositionAndRotation(new Vector3(x, BridgeY - 0.05f, z), Quaternion.Euler(0f, x < 0 ? 90f : -90f, 0f));
                    l.transform.localScale = Vector3.one * 0.8f;
                    foreach (Collider c in l.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                }
            // Prayer flags: a rope from each bridge-head post up to the cliff over it, small cloths along it
            string[] cloth = { "Bermellon", "Yeso", "Laca", "Campo", "Bermellon" };
            int flags = 0;
            foreach ((float x, float z) in new[] { (-1.85f, RavineZ0 - 0.5f), (1.85f, RavineZ0 - 0.5f), (-1.85f, RavineZ1 + 0.5f), (1.85f, RavineZ1 + 0.5f) })
            {
                Vector3 a = new Vector3(x, BridgeY + 1f, z), b = new Vector3(Mathf.Sign(x) * 7f, 0f, z);
                b.y = Mathf.Min(Height(b.x, b.z), BridgeY + 7f) + 0.2f;
                Quaternion along = Quaternion.LookRotation(b - a);
                Box(life, $"Cuerda_Banderas_{flags}", (a + b) * 0.5f, new Vector3(0.03f, 0.03f, Mathf.Round(Vector3.Distance(a, b) * 10f) / 10f), "Cuerda", collider: false, rotation: along, layer: "Default");
                for (int k = 1; k <= 6; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / 7f) - Vector3.up * 0.16f;
                    Box(life, $"Bandera_{flags}_{k}", p, new Vector3(0.22f, 0.3f, 0.01f), cloth[(k + flags) % cloth.Length], collider: false,
                        rotation: Quaternion.Euler(0f, along.eulerAngles.y + 90f, (R() - 0.5f) * 14f), layer: "Default");
                }
                flags++;
            }
            // What travellers left at the south head: crates, a barrel, a basket of rocks
            if (WarProps.UseSettlementMaterials())
            {
                WarProps.Crate(life, "Caja_Puente_0", new Vector3(1.4f, BridgeY, RavineZ0 - 3f), 20f, false);
                WarProps.Crate(life, "Caja_Puente_1", new Vector3(1.5f, BridgeY + 0.6f, RavineZ0 - 3.1f), -10f, true);
                WarProps.Barrel(life, "Barril_Puente", new Vector3(-1.5f, BridgeY, RavineZ0 - 2.6f), 0f, false);
            }
            // A waterfall off the north wall, west of the bridge, into the stream; its mist where it lands
            float fx = -16f, fz = RavineZ1 + 0.3f, fy = Mathf.Min(Height(fx, RavineZ1 + 1.5f), BridgeY + 14f) - 0.3f;
            var add = AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsSetup.ArtFolder + "/Impact_Additive.mat");
            if (add != null)
            {
                var fall = new GameObject("Cascada");
                fall.transform.SetParent(life, false);
                fall.transform.SetPositionAndRotation(new Vector3(fx, fy, fz), Quaternion.identity);
                var ps = fall.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = Mathf.Sqrt(2f * (fy - RiverSurface) / 9.81f) + 0.2f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startColor = new Color(0.82f, 0.9f, 0.96f, 0.32f);
                main.gravityModifier = 1f;
                main.maxParticles = 700;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.rateOverTime = 120f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.6f, 0.1f, 0.3f);
                var r = fall.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = add;
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.06f;
                r.lengthScale = 1.5f;
                r.shadowCastingMode = ShadowCastingMode.Off;
                // the mist where it lands
                var mist = new GameObject("Cascada_Bruma");
                mist.transform.SetParent(life, false);
                mist.transform.SetPositionAndRotation(new Vector3(fx, RiverSurface + 0.3f, fz - 1.2f), Quaternion.Euler(-90f, 0f, 0f));
                var mp = mist.AddComponent<ParticleSystem>();
                mp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var mm = mp.main;
                mm.loop = true;
                mm.prewarm = true;
                mm.startLifetime = 3f;
                mm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
                mm.startSize = new ParticleSystem.MinMaxCurve(2f, 4f);
                mm.startColor = new Color(0.85f, 0.9f, 0.95f, 0.12f);
                mm.maxParticles = 80;
                mm.simulationSpace = ParticleSystemSimulationSpace.World;
                var me = mp.emission;
                me.rateOverTime = 18f;
                var ms = mp.shape;
                ms.shapeType = ParticleSystemShapeType.Cone;
                ms.angle = 35f;
                ms.radius = 1.2f;
                var mr = mist.GetComponent<ParticleSystemRenderer>();
                mr.sharedMaterial = add;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (rocks.Length > 0)
                    for (int k = 0; k < 4; k++)
                    {
                        var rock = (GameObject)PrefabUtility.InstantiatePrefab(rocks[k % rocks.Length], life);
                        rock.name = $"Cascada_Roca_{k}";
                        rock.transform.SetPositionAndRotation(new Vector3(fx + (k - 1.5f) * 1.1f, RiverSurface - 0.3f, fz - 1.5f - (k % 2) * 0.8f), Quaternion.Euler(0f, k * 70f, 0f));
                        rock.transform.localScale = Vector3.one * (1.1f + k * 0.15f);
                        foreach (Collider c in rock.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    }
            }
            // The water heard from the bridge
            AsentamientoLevelBuilder.Sound(life, "Arroyo_Sonido", new Vector3(0f, RiverSurface + 1f, RiverZ), CampaignSetup.Clip("Lluvia"), 0.7f, 8f, 60f);
            AsentamientoLevelBuilder.Sound(life, "Cascada_Sonido", new Vector3(fx, RiverSurface + 2f, fz), CampaignSetup.Clip("Lluvia"), 0.6f, 6f, 45f);
        }
    }
}
