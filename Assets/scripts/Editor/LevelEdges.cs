using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Natural edges and encounter gates for the level builders (decision P54). A line of the forest's rocks and bushes
    /// with an invisible solid along it, out of any jump's reach (the last resort of the spec, always over something
    /// visible), closes an open field or wood; an EncounterGate with its notice shuts an encounter's way out.
    /// </summary>
    internal static class LevelEdges
    {
        public const string GateNotice = "Derrota a los guardias";
        /// <summary>Said at the level's edges (2026-11-30, Axel: "que aparezca un mensaje indicando que lo espera su familia").</summary>
        public const string PathNotice = "Tu familia te espera. Regresa al camino";
        private const string PrefabFolder = "Assets/Prefabs/Forest/";

        /// <summary>
        /// A line from <paramref name="from"/> to <paramref name="to"/> (XZ) of rocks and bushes on the ground of
        /// <paramref name="height"/>, the first <paramref name="inset"/> m left free of them, and an invisible Ground box
        /// along the whole line from under the ground to <paramref name="solid"/> m over its highest point (never on the
        /// Obstacle layer: parkour does not climb it).
        /// </summary>
        public static Transform Line(Transform parent, string name, Vector2 from, Vector2 to, float solid,
                                     System.Func<float, float, float> height, int seed, float inset = 0f, bool notice = true)
        {
            var line = new GameObject(name).transform;
            line.SetParent(parent, false);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            GameObject[] rocks = Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}Roca_{i}.prefab")).ToArray();
            GameObject[] bushes = Enumerable.Range(0, 2).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}Arbusto_{i}.prefab")).ToArray();
            float length = Vector2.Distance(from, to);
            Vector2 dir = (to - from) / length, side = new Vector2(-dir.y, dir.x);
            float low = float.MaxValue, high = float.MinValue;
            for (float d = 0f; d <= length; d += 1f)
            {
                Vector2 p = from + dir * d;
                float y = height(p.x, p.y);
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            // Rocks about 2.4 m wide, one every 2 m, a bush now and then
            for (float d = inset + 1f; d <= length; d += 2f)
            {
                Vector2 p = from + dir * d + side * ((R() - 0.5f) * 0.6f);
                bool bush = R() < 0.3f;
                GameObject prefab = bush ? bushes[rng.Next(0, bushes.Length)] : rocks[rng.Next(0, rocks.Length)];
                if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, line);
                go.transform.SetPositionAndRotation(new Vector3(p.x, height(p.x, p.y) - 0.15f, p.y), Quaternion.Euler(0f, R() * 360f, 0f));
                go.transform.localScale = Vector3.one * (bush ? 1.1f + R() * 0.4f : 0.9f + R() * 0.4f);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            var solidGo = new GameObject("Solido") { layer = LayerMask.NameToLayer("Ground") };
            solidGo.transform.SetParent(line, false);
            Vector2 mid = (from + to) * 0.5f;
            float bottom = low - 2f, top = high + solid;
            solidGo.transform.SetPositionAndRotation(new Vector3(mid.x, (bottom + top) * 0.5f, mid.y), Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)));
            solidGo.AddComponent<BoxCollider>().size = new Vector3(1.2f, top - bottom, length);
            if (notice) Notice(solidGo);
            return line;
        }

        /// <summary>
        /// Closes the sides of a parkour obstacle across a field or wood (P54): a line on each side, at the obstacle's
        /// depth, from its ends out to |x| = <paramref name="halfWidth"/>; only the obstacle goes on.
        /// </summary>
        public static void BesideObstacle(Transform parent, GameObject obstacle, float halfWidth, float solid, System.Func<float, float, float> height, int seed)
        {
            Physics.SyncTransforms();
            Collider[] colliders = obstacle.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
            Bounds b = colliders[0].bounds;
            foreach (Collider c in colliders) b.Encapsulate(c.bounds);
            for (int s = -1; s <= 1; s += 2)
                // (5 cm off its side: the obstacle's run-up and landing stay free, and no body fits there)
                Line(parent, $"Cierre_{obstacle.name}_{(s < 0 ? "Oeste" : "Este")}", new Vector2(b.center.x + s * (b.extents.x + 0.05f), b.center.z),
                     new Vector2(s * (halfWidth + 0.6f), b.center.z), solid, height, seed + s, inset: 1f, notice: false);   // (beside the obstacle its own hint stays)
        }

        /// <summary>
        /// The level's edge speaks (2026-11-30): a trigger <paramref name="reach"/> m around the invisible box
        /// <paramref name="solid"/> (same height) where TutorialPrompt says <see cref="PathNotice"/> while the player
        /// stands against it. The wall still stops him.
        /// </summary>
        public static void Notice(GameObject solid, float reach = 0.7f)
        {
            var wall = solid.GetComponent<BoxCollider>();
            if (wall == null) return;
            var go = new GameObject("Aviso_Camino") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(solid.transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = wall.center;
            Vector3 scale = solid.transform.lossyScale;
            box.size = new Vector3(wall.size.x + 2f * reach / Mathf.Max(0.01f, Mathf.Abs(scale.x)), wall.size.y,
                                   wall.size.z + 2f * reach / Mathf.Max(0.01f, Mathf.Abs(scale.z)));
            go.AddComponent<TutorialZone>().Text = PathNotice;
        }

        /// <summary>
        /// An encounter's way out (P54): the gate over <paramref name="guards"/> with <paramref name="barriers"/>, and the
        /// notice in front of them while they stand.
        /// </summary>
        public static EncounterGate Gate(Transform parent, string name, IEnumerable<Enemy> guards, GameObject[] barriers, Vector3 noticeCenter, Vector3 noticeSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var noticeGo = new GameObject("Aviso") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            noticeGo.transform.SetParent(go.transform, false);
            noticeGo.transform.position = noticeCenter;
            var box = noticeGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = noticeSize;
            var notice = noticeGo.AddComponent<TutorialZone>();
            notice.Text = GateNotice;
            // (2026-11-28, Axel: "cosas que solo aparecen después de un combate no tienen sentido; deberían estar desde el
            // principio pero solo se pueden usar al terminar el combate") the way out is seen from the start: the barrier is
            // an invisible block while the guards stand (the notice says why), not rubble that vanishes when they fall
            foreach (GameObject barrier in barriers)
                if (barrier != null)
                    foreach (Renderer r in barrier.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var gate = go.AddComponent<EncounterGate>();
            gate.Configure(guards.ToArray(), barriers, notice);
            return gate;
        }
    }
}
