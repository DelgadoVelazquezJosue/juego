using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The dressing the village (level 2) and the capital (level 3) share since 2026-11-17: textured boxes (MetricBox, the
    /// settlement's CC0 materials of SettlementMaterials) over the solid blocks the levels were built with, whose colliders
    /// stay and whose flat renderers are hidden; tiled copings on walls; gabled tile roofs; and fires of particles. Scenery
    /// only: nothing here adds a collider unless asked.
    /// </summary>
    internal static class TownDressing
    {
        /// <summary>
        /// A textured box (no collider unless asked). Only a solid piece, or one that copies a solid block exactly
        /// (<paramref name="walkable"/>), is on the Ground layer: the village and the capital bake their NavMesh from the
        /// render meshes of Ground and Obstacle, and a scenery roof or rafter there would become floor (review, 2026-11-17).
        /// </summary>
        public static GameObject Part(Dictionary<string, Material> mats, Transform parent, string name, Vector3 center, Vector3 size, string material,
                                      Quaternion? rotation = null, bool collider = false, bool shadows = true, bool walkable = false)
        {
            GameObject go = MetricBox.Create(parent, name, center, size, rotation ?? Quaternion.identity, mats[material], collider || walkable ? "Ground" : "Default", collider);
            if (!shadows) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>
        /// (2026-11-28, Axel: "todo arquero debe poder alcanzarse para eliminarlo") an archer's stand the player climbs: a
        /// standard parkour obstacle (a ledge up to 2.2 m, a climbing wall up to 3.3 m) of 3 × 3 m whose face looks along
        /// <paramref name="toward"/> (where the player comes from), dressed in <paramref name="material"/> with corner posts and
        /// a railing on its three other sides (no colliders: the face stays free to grab). Returns the archer's post on top.
        /// </summary>
        public static Transform ArcherStand(Dictionary<string, Material> mats, Transform parent, string name, Vector3 faceFoot, Vector3 toward,
                                            float height, string material = "MaderaVieja")
        {
            toward.y = 0f;
            toward.Normalize();
            var type = height <= ParkourStandard.Spec(ParkourObstacleType.Ledge).MaxHeight ? ParkourObstacleType.Ledge : ParkourObstacleType.ClimbWall;
            var stand = (GameObject)PrefabUtility.InstantiatePrefab(ParkourObstaclePrefabs.Load(type), parent);
            stand.name = name;
            Quaternion rot = Quaternion.LookRotation(-toward, Vector3.up);   // the prefab's face looks down its −z
            stand.transform.SetPositionAndRotation(faceFoot, rot);
            ParkourObstaclePrefabs.SetBoxSize(stand, 3f, height, 3f);
            SkinObstacle(mats, stand, material);
            Vector3 P(float x, float y, float z) => faceFoot + rot * new Vector3(x, y, z);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = 0; sz <= 1; sz++)
                    Part(mats, stand.transform, $"Poste_{sx}_{sz}", P(sx * 1.38f, height + 0.5f, 0.12f + sz * 2.76f), new Vector3(0.18f, 1f, 0.18f), "Vigas", rot);
            Part(mats, stand.transform, "Baranda_Fondo", P(0f, height + 0.85f, 2.88f), new Vector3(2.9f, 0.12f, 0.1f), "Vigas", rot);
            for (int sx = -1; sx <= 1; sx += 2)
                Part(mats, stand.transform, $"Baranda_{sx}", P(sx * 1.44f, height + 0.85f, 1.5f), new Vector3(0.1f, 0.12f, 2.9f), "Vigas", rot);
            var post = new GameObject("Puesto_" + name).transform;
            post.SetParent(parent, false);
            post.position = P(0f, height, 1.6f);
            return post;
        }

        /// <summary>
        /// (2026-11-28, Axel: "en la capital no quiero formas geométricas perfectas con fuego: que parezcan murallas o restos
        /// de guerra") a solid block dressed as a war barricade: its box keeps the collider, hidden; over it a mound of rubble
        /// along its foot, sharpened stakes leaning out on both faces, broken planks lashed across them at two heights, some
        /// charred, and a wrecked cart and crates heaped on the side <paramref name="front"/> (−1: south) faces. Seeded. The caller
        /// loads WarProps' materials first (WarProps.UseSettlementMaterials).
        /// </summary>
        public static void WarBarricade(Dictionary<string, Material> mats, Transform block, int seed, float front)
        {
            if (block == null) return;
            block.GetComponent<MeshRenderer>().enabled = false;
            // Hidden, the bake (render meshes) no longer sees it: a volume keeps it out of the NavMesh, as the block was
            var keepOut = block.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>();
            keepOut.center = Vector3.zero;
            keepOut.size = Vector3.one;   // local: the block's own scale makes it its size
            keepOut.area = UnityEngine.AI.NavMesh.GetAreaFromName("Not Walkable");
            Vector3 size = block.lossyScale, c = block.position;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z, thick = alongX ? size.z : size.x, height = size.y;
            Vector3 along = alongX ? Vector3.right : Vector3.forward, across = alongX ? Vector3.forward : Vector3.right;
            Vector3 foot = c - Vector3.up * height * 0.5f;
            var rng = new System.Random(seed * 7919);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // Sizes in steps (MetricBox keeps one mesh asset per size: free sizes made hundreds)
            float Q(float v, float step) => Mathf.Max(step, Mathf.Round(v / step) * step);
            var g = new GameObject(block.name + "_Aspecto").transform;
            g.SetParent(block.parent, false);
            Quaternion Turn(float yawAlong, float pitch, float roll) => Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(pitch, yawAlong, roll);
            void Piece(string name, Vector3 at, Vector3 s, string mat, Quaternion rot) => Part(mats, g, name, at, s, mat, rot);

            // The rubble mound along the foot: stones and earth, uneven, a third of the height
            int n = 0;
            for (float t = -length * 0.5f + 0.8f; t < length * 0.5f - 0.4f; t += R(1.1f, 1.8f))
            {
                float h = Q(height * R(0.22f, 0.38f), 0.25f);
                Piece($"Escombro_{n++}", foot + along * t + across * R(-0.2f, 0.2f) + Vector3.up * h * 0.4f,
                     new Vector3(Q(R(1.4f, 2.2f), 0.4f), h, Q(thick + R(0.4f, 1.0f), 0.5f)), n % 3 == 0 ? "Piedra" : "Escombros", Turn(R(-12f, 12f), R(-6f, 6f), R(-8f, 8f)));
            }
            // The stakes, leaning out over each face (a sakamogi), their tops cut at a slant
            n = 0;
            for (int side = -1; side <= 1; side += 2)
                for (float t = -length * 0.5f + 0.4f; t < length * 0.5f - 0.2f; t += R(0.55f, 0.95f))
                {
                    float h = Q(height * R(0.7f, 1.05f), 0.25f), lean = R(14f, 26f) * side;
                    Quaternion rot = Quaternion.AngleAxis(lean, along) * Quaternion.AngleAxis(R(-6f, 6f), across);
                    Vector3 at = foot + along * t + across * (side * thick * 0.25f) + rot * (Vector3.up * h * 0.5f);
                    Piece($"Estaca_{n++}", at, new Vector3(0.16f, h, 0.16f), n % 4 == 0 ? "Carbon" : "Vigas", rot);
                }
            // Planks lashed across the stakes at two heights, broken in places
            n = 0;
            foreach (float level in new[] { 0.45f, 0.75f })
                for (int side = -1; side <= 1; side += 2)
                {
                    float t = -length * 0.5f;
                    while (t < length * 0.5f - 0.5f)
                    {
                        float len = Q(Mathf.Min(R(1.6f, 3.2f), length * 0.5f - t), 0.4f);
                        if (rng.NextDouble() > 0.25)   // a gap where a plank broke away
                            Piece($"Tablon_{n}", foot + along * (t + len * 0.5f) + across * (side * (thick * 0.5f + 0.05f)) + Vector3.up * (height * level + R(-0.15f, 0.15f)),
                                 new Vector3(len, 0.28f, 0.07f), rng.NextDouble() < 0.35 ? "Carbon" : "MaderaVieja", Turn(0f, 0f, R(-7f, 7f)));
                        n++;
                        t += len + R(0.05f, 0.4f);
                    }
                }
            // On the side it is met from: a wrecked cart and crates thrown against it
            Vector3 face = foot + across * (front * (thick * 0.5f + 1.3f));
            WarProps.CartWreck(g, "Carro_Destrozado", face + along * R(-length * 0.25f, length * 0.25f), R(0f, 360f));
            for (int k = 0; k < 3; k++)
                WarProps.Crate(g, $"Caja_{k}", face + along * R(-length * 0.45f, length * 0.45f) + across * R(-0.3f, 0.3f), R(0f, 360f), k == 1);
            WarProps.Barrel(g, "Barril", face + along * R(-length * 0.4f, length * 0.4f), R(0f, 360f), true);
        }

        /// <summary>Hides a solid block's flat look (its collider stays) under a textured box of the same size, beside it.</summary>
        public static void Skin(Dictionary<string, Material> mats, Transform block, string material)
        {
            if (block == null) return;
            block.GetComponent<MeshRenderer>().enabled = false;
            Part(mats, block.parent, block.name + "_Aspecto", block.position, block.lossyScale, material, block.rotation, walkable: true);
        }

        /// <summary>The same for each renderer of a standard parkour obstacle (its colliders stay).</summary>
        public static void SkinObstacle(Dictionary<string, Material> mats, GameObject obstacle, string material)
        {
            if (obstacle == null) return;
            foreach (MeshRenderer r in obstacle.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                Transform t = r.transform;
                r.enabled = false;
                Part(mats, obstacle.transform, t.name + "_Aspecto", t.position, t.lossyScale, material, t.rotation, walkable: true);
            }
        }

        /// <summary>How high (m) over a coped wall's top its invisible wall reaches, past any roof or jump.</summary>
        public const float TopBlockHeight = 40f;

        /// <summary>
        /// (2026-12-01, Josue: "no deberías poder saltar por encima de ellos; que en todo el juego tengan encima un muro
        /// invisible"; since 2026-12-02 only level 2's, Axel) a coped wall of the village is closed above: an invisible Ground box on its footprint from its foot
        /// to <see cref="TopBlockHeight"/> m over its top, so its top is never stood on, grabbed or jumped over. A child of
        /// the wall (no renderer: not in the NavMesh, which bakes render meshes), so it goes wherever the wall goes.
        /// </summary>
        public static void BlockTop(Transform wall)
        {
            if (wall == null || wall.Find("Tope_Invisible") != null) return;
            float height = wall.lossyScale.y;
            if (height < 0.01f) return;
            var top = new GameObject("Tope_Invisible") { layer = LayerMask.NameToLayer("Ground") };
            top.transform.SetParent(wall, false);
            float local = (height + TopBlockHeight) / height;   // the wall is a unit cube scaled to its size (as in Wall)
            var box = top.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, local, 1f);
            box.center = new Vector3(0f, -0.5f + local * 0.5f, 0f);
            GameObjectUtility.SetStaticEditorFlags(top, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>
        /// A wall in the castle-town style: its block hidden under stone up to <paramref name="stone"/> of its height and
        /// plaster above, a coping of tiles on top and, if <paramref name="postEvery"/> is above zero, wooden posts along it.
        /// </summary>
        public static void Wall(Dictionary<string, Material> mats, Transform wall, float stone, float postEvery = 0f, string lower = "Piedra", string upper = "Yeso")
        {
            if (wall == null) return;
            wall.GetComponent<MeshRenderer>().enabled = false;
            Vector3 size = wall.lossyScale, foot = wall.position - Vector3.up * size.y * 0.5f;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z, thick = alongX ? size.z : size.x, low = Mathf.Clamp01(stone) * size.y;
            Vector3 Along(float l, float h, float t) => alongX ? new Vector3(l, h, t) : new Vector3(t, h, l);
            if (low > 0.01f) Part(mats, wall.parent, wall.name + "_Piedra", foot + Vector3.up * low * 0.5f, Along(length, low, thick), lower, walkable: true);
            if (size.y - low > 0.01f) Part(mats, wall.parent, wall.name + "_Yeso", foot + Vector3.up * (low + (size.y - low) * 0.5f), Along(length, size.y - low, thick - 0.1f), upper, walkable: true);
            Part(mats, wall.parent, wall.name + "_Albardilla", foot + Vector3.up * (size.y + 0.12f), Along(length + 0.4f, 0.24f, thick + 0.6f), "Tejas");
            // (2026-12-02, Axel: from Josue's branch only level 2's content) only the village's walls are closed above
            if (wall.gameObject.scene.name == "Aldea") BlockTop(wall);
            if (postEvery <= 0f) return;
            int count = Mathf.Max(1, Mathf.CeilToInt(length / postEvery));
            for (int i = 0; i <= count; i++)
            {
                float d = -length * 0.5f + i * length / count;
                Part(mats, wall.parent, $"{wall.name}_Poste_{i}", foot + Vector3.up * (low + (size.y - low) * 0.5f) + (alongX ? new Vector3(d, 0f, 0f) : new Vector3(0f, 0f, d)),
                     Along(0.36f, size.y - low, thick + 0.12f), "Vigas");
            }
        }

        /// <summary>
        /// A gabled roof of tiles over a <paramref name="width"/> × <paramref name="depth"/> footprint whose eaves are at
        /// <paramref name="eaves"/> (world), its ridge along the depth, turned by <paramref name="yaw"/>.
        /// </summary>
        public static void GableRoof(Dictionary<string, Material> mats, Transform parent, string name, Vector3 eaves, float width, float depth, float yaw = 0f,
                                     float pitch = 28f, float overhang = 0.7f, bool shadows = true)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float hx = width * 0.5f, tan = Mathf.Tan(pitch * Mathf.Deg2Rad), slope = (hx + overhang) / Mathf.Cos(pitch * Mathf.Deg2Rad);
            float eaveY = -overhang * tan, ridgeY = hx * tan;
            for (int s = -1; s <= 1; s += 2)
                Part(mats, parent, $"{name}_{s}", eaves + turn * new Vector3(s * (hx + overhang) * 0.5f, (eaveY + ridgeY) * 0.5f, 0f), new Vector3(slope, 0.18f, depth + 2f * overhang),
                     "Tejas", turn * Quaternion.Euler(0f, 0f, -s * pitch), shadows: shadows);
            Part(mats, parent, $"{name}_Cumbrera", eaves + turn * new Vector3(0f, ridgeY + 0.08f, 0f), new Vector3(0.4f, 0.3f, depth + 2f * overhang + 0.2f), "Tejas", turn,
                 shadows: shadows);
        }

        /// <summary>Four skirts of tiles around a square storey of side <paramref name="side"/> (a pagoda's or a keep's).</summary>
        public static void Skirts(Dictionary<string, Material> mats, Transform parent, string name, Vector3 center, float side, float reach = 1.8f, bool shadows = true)
        {
            for (int k = 0; k < 4; k++)
            {
                Quaternion face = Quaternion.Euler(0f, k * 90f, 0f);
                Part(mats, parent, $"{name}_{k}", center + face * new Vector3(0f, 0f, side * 0.5f + reach * 0.5f - 0.4f), new Vector3(side + 2f * reach, 0.16f, reach + 0.3f), "Tejas",
                     face * Quaternion.Euler(24f, 0f, 0f), shadows: shadows);
            }
        }

        /// <summary>
        /// A torch on a wall (2026-11-17, GDD §22: the night lit by torches): an iron basket on a wooden bracket, a small flame
        /// of particles and a warm point light without shadows. <paramref name="at"/> is the flame; <paramref name="outward"/>
        /// points away from the wall.
        /// </summary>
        public static Light Torch(Dictionary<string, Material> mats, Transform parent, string name, Vector3 at, Vector3 outward, float range = 9f, float intensity = 2.4f)
        {
            var torch = new GameObject(name).transform;
            torch.SetParent(parent, false);
            torch.position = at;
            Quaternion face = Quaternion.LookRotation(outward, Vector3.up);
            Part(mats, torch, "Soporte", at - outward * 0.2f - Vector3.up * 0.32f, new Vector3(0.08f, 0.08f, 0.5f), "Vigas", face * Quaternion.Euler(-35f, 0f, 0f), shadows: false);
            Part(mats, torch, "Cesta", at - Vector3.up * 0.14f, new Vector3(0.22f, 0.2f, 0.22f), "Carbon", shadows: false);
            // (2026-11-20) the flame of FireEffects, its embers and smoke, and a light that flickers with it
            FireEffects.Torch(torch, "Llama", at);
            return FireEffects.Light(torch, at + outward * 0.25f + Vector3.up * 0.15f, range, intensity);
        }

        /// <summary>
        /// A fire on a wall's top over a box of <paramref name="spread"/> (world width, height, depth): since 2026-11-20 the
        /// layered fire of FireEffects (flames from a flipbook, the glow at their root, embers, smoke and a flickering light).
        /// They start when their group shows them.
        /// </summary>
        public static ParticleSystem Fire(Transform parent, string name, Vector3 at, Vector3 spread) => FireEffects.Fire(parent, name, at, spread);
    }
}
