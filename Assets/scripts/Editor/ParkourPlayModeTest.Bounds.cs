using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The edges of the journey's scenes (decision P54): no scene can be left by running and jumping. Each builder declares
    /// its PlayArea (where the player may be, XZ). For every level, with its scenes loaded: along every edge that no other
    /// loaded scene continues, each 2 m, what stands just outside must rise JumpClearance + 0.3 m over the highest floor
    /// within 4 m inside, or be a fatal fall (a KillZone with nothing above it, or 10 m down); the real player sprints and
    /// jumps outward from 12 points near the edges and after 2 s is inside or dead; a KillZone lies under the whole map.
    /// JumpClearance is measured, not assumed: the rise of a sprinting jump on flat ground. BoundsGaps lists the stretches
    /// that fail, with coordinates, for the levels' builders.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>The rise of the player's root in a sprinting jump on flat ground (m), measured by BoundsSection.</summary>
        private static float JumpClearance = -1f;

        private const float BoundsStep = 2f, BoundsInside = 4f, FatalDrop = 10f;

        /// <summary>Each level's scenes with their play areas (the order of the journey's chapters).</summary>
        private static readonly (string scene, Vector2[] area)[][] LevelAreas =
        {
            new[]
            {
                ("Asentamiento", AsentamientoLevelBuilder.PlayArea), ("Campos", CamposLevelBuilder.PlayArea),
                ("Bosque", ForestLevelBuilder.PlayArea), ("Montana", MontanaLevelBuilder.PlayArea),
            },
            new[] { ("Aldea", AldeaLevelBuilder.PlayArea) },
            new[] { ("Capital", CapitalLevelBuilder.PlayArea) },
        };

        private static IEnumerator BoundsSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null, "Límites (P54): el viaje está cargado")) yield break;
            JumpClearance = -1f; // static: a run without a domain reload would keep the last one

            for (int level = 0; level < LevelAreas.Length; level++)
            {
                yield return BeginAt(level);
                yield return FreshPlayer();
                if (JumpClearance < 0f) yield return MeasureJumpClearance();
                var areas = LevelAreas[level];

                foreach (var (scene, area) in areas)
                {
                    List<string> gaps = BoundsGaps(scene, areas);
                    Check(gaps.Count == 0, $"Límites, {scene}: ningún borde se cruza saltando (salto de {JumpClearance:F2} m){(gaps.Count > 0 ? ": " + string.Join("; ", gaps) : "")}");
                    string uncovered = KillZoneHoles(area);
                    Check(uncovered == "", $"Límites, {scene}: una zona de caída mortal cubre todo el mapa{(uncovered != "" ? " (sin cubrir: " + uncovered + ")" : "")}");
                }
                var escapes = new List<string>();
                foreach (var (scene, area) in areas)
                    yield return JumpOutward(scene, area, areas, escapes, level);
                Check(escapes.Count == 0, $"Límites, nivel {level + 1}: con sprint y salto hacia fuera nadie sale del mapa{(escapes.Count > 0 ? ": " + string.Join("; ", escapes) : "")}");
            }
            yield return BeginAt(0);
            yield return FreshPlayer();
        }

        // ─── The jump ─────────────────────────────────────────────────────────────────

        private static IEnumerator MeasureJumpClearance(Vector3? at = null)
        {
            // (on flat ground facing north: level 1's start by default, a scene of the level being run otherwise)
            yield return Teleport(at ?? CamposLevelBuilder.StartPosition, 0f);
            Keys(Key.W, Key.LeftShift);
            yield return 0.9f;
            float before = _movement.transform.position.y, top = before;
            Keys(Key.W, Key.LeftShift, Key.Space);
            yield return 0.05f;
            for (float t = 0f; t < 1.4f; t += 0.02f)
            {
                Keys(Key.W, Key.LeftShift);
                top = Mathf.Max(top, _movement.transform.position.y);
                yield return 0.02f;
            }
            Keys();
            JumpClearance = top - before;
            Check(JumpClearance > 0.3f && JumpClearance < 3f, $"Límites: el salto con sprint sube {JumpClearance:F2} m sobre suelo plano");
            yield return 0.5f;
        }

        // ─── The static check ─────────────────────────────────────────────────────────

        /// <summary>
        /// The stretches of <paramref name="scene"/>'s edge a sprinting jump crosses, with their coordinates. Edges that
        /// another of <paramref name="levelAreas"/> continues are inside the level and do not count.
        /// </summary>
        private static List<string> BoundsGaps(string scene, (string scene, Vector2[] area)[] levelAreas)
        {
            Vector2[] area = levelAreas.First(a => a.scene == scene).area;
            var gaps = new List<string>();
            Vector2 runStart = default, runEnd = default;
            int run = 0;
            float highest = float.MinValue;
            void Close()
            {
                if (run == 0) return;
                gaps.Add($"({runStart.x:F0}, {runStart.y:F0})→({runEnd.x:F0}, {runEnd.y:F0}) {run} puntos, se sale a {highest:F1} m");
                run = 0;
                highest = float.MinValue;
            }
            for (int i = 0; i < area.Length; i++)
            {
                Vector2 a = area[i], b = area[(i + 1) % area.Length];
                Vector2 outward = Outward(area, a, b);
                float length = Vector2.Distance(a, b);
                for (float d = BoundsStep * 0.5f; d < length; d += BoundsStep)
                {
                    Vector2 p = Vector2.Lerp(a, b, d / length);
                    if (InsideAny(p + outward * 0.5f, levelAreas) || !LeavesAcross(p, outward, out float at, scene)) { Close(); continue; }
                    if (run == 0) runStart = p;
                    runEnd = p;
                    run++;
                    highest = Mathf.Max(highest, at);
                }
                Close();
            }
            return gaps;
        }

        /// <summary>
        /// Whether a player on the ground 4 m inside <paramref name="p"/> gets 2 m past the edge going straight out:
        /// each 0.25 m it may step or jump up JumpClearance + 0.3 m (2.6 m onto a parkour piece, a ledge it can climb),
        /// drop any height and pass under what leaves it 1.8 m of headroom. A fall into a KillZone or of 10 m ends the
        /// way (a fatal fall closes the edge). <paramref name="at"/>: the height it leaves at.
        /// </summary>
        private const float UnreachableTop = 5f;

        private static bool LeavesAcross(Vector2 p, Vector2 outward, out float at, string scene = null)
        {
            at = 0f;
            float jump = Mathf.Max(JumpClearance, 0f) + 0.3f;
            Vector2 from = p - outward * BoundsInside;
            float? kill = KillZoneTop(from);
            // (2026-11-30) The walk starts on <paramref name="scene"/>'s own ground: Montana's ground runs on 4 m under the
            // forest's north edge (from z 56, buried 4–6 m down), and starting on it the walk passed under Norte_Este's foot
            // and read a gap at (61, 60) that no player reaches
            // (Not on an invisible wall's top: nobody stands there, it is out of reach by construction)
            var ground = Surfaces(from, scene).Where(s => s.walkable && s.visible && (kill == null || s.y > kill.Value) && Headroom(from, s.y)).ToList();
            if (ground.Count == 0) return false; // nothing to stand on there
            // (P54: nor on top of a solid over 5 m tall, a wall nobody climbs: the highest roof reached is the capital's 4.5 m)
            var column0 = Surfaces(from, scene);
            if (ground[0].y - column0[0].y > UnreachableTop && !Headroom(from, column0[0].y)) return false;
            // (P58: nor on the Aldea's compound walls, 4 m of stone nobody climbs: a point on their outer face read their top
            // as the ground there)
            if (OnUnclimbedWall(from, ground[0].y)) return false;
            float h = ground[0].y;
            for (float d = -BoundsInside + 0.25f; d <= 2f; d += 0.25f)
            {
                Vector2 q = p + outward * d;
                List<(float y, bool walkable, bool parkour, bool visible)> column = Surfaces(q);
                float? killHere = KillZoneTop(q);
                // (2026-11-30) It never drops through a solid: the lowest it can land on is the first surface under its feet.
                // Blocked by Norte_Este over the forest's ground, the walk fell through that ground onto Montana's, buried
                // 4–6 m under it, and went on under the wall
                float floor = float.MinValue;
                for (int i = 0; i < column.Count; i++)
                    if (column[i].y <= h + 0.05f) floor = column[i].y;
                // The highest flat surface it can get onto with headroom above it (it slides off a steep one)
                float? next = null;
                for (int i = 0; i < column.Count; i++)
                {
                    var (y, walkable, parkour, _) = column[i];
                    float reach = parkour ? 2.6f : jump;
                    if (walkable && y >= floor - 0.01f && y <= h + reach && Headroom(q, y)) next = y;
                }
                if (column.Count == 0)
                {
                    // A void: into a KillZone it dies, else it is out of the map
                    if (killHere != null) return false;
                    at = h;
                    return d > 0f;
                }
                // Only steep ground below: it slides down onto it; above: a wall it cannot get over
                if (next == null && column[column.Count - 1].y < h) next = column[column.Count - 1].y;
                if (next == null) return false;
                if (killHere != null && next.Value < killHere.Value) return false;
                if (h - next.Value >= FatalDrop) return false;
                h = next.Value;
            }
            at = h;
            return true;
        }

        /// <summary>Whether the surface at <paramref name="y"/> over <paramref name="xz"/> is the top of a wall listed as never climbed.</summary>
        private static bool OnUnclimbedWall(Vector2 xz, float y)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(xz.x, y + 0.5f, xz.y), Vector3.down, 1f, Solid, QueryTriggerInteraction.Ignore))
                if (Mathf.Abs(hit.point.y - y) < 0.05f && System.Array.IndexOf(AldeaLevelBuilder.BackWalls, hit.collider.name) >= 0) return true;
            return false;
        }

        /// <summary>Whether a body fits standing on <paramref name="y"/> at <paramref name="xz"/> (nothing solid in the 1.7 m above it).</summary>
        private static bool Headroom(Vector2 xz, float y)
        {
            foreach (Collider c in Physics.OverlapBox(new Vector3(xz.x, y + 0.95f, xz.y), new Vector3(0.1f, 0.8f, 0.1f), Quaternion.identity, Solid, QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<PlayerMovement>() == null && c.GetComponentInParent<Enemy>() == null) return false;
            return true;
        }

        /// <summary>
        /// The solid surfaces at <paramref name="xz"/>, lowest first (the player and the enemies aside); visible: something
        /// is drawn with it. With <paramref name="scene"/>, only that scene's.
        /// </summary>
        private static List<(float y, bool walkable, bool parkour, bool visible)> Surfaces(Vector2 xz, string scene = null)
        {
            int obstacle = LayerMask.NameToLayer("Obstacle");
            var list = new List<(float y, bool walkable, bool parkour, bool visible)>();
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(xz.x, 300f, xz.y), Vector3.down, 600f, Solid, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<PlayerMovement>() != null || hit.collider.GetComponentInParent<Enemy>() != null) continue;
                Collider c = hit.collider;
                if (scene != null && c.gameObject.scene.name != scene) continue;
                list.Add((hit.point.y, hit.normal.y >= 0.7f, c.gameObject.layer == obstacle,
                          c.GetComponentInChildren<Renderer>() != null || c.GetComponentInParent<Renderer>() != null));
            }
            list.Sort((x, y) => x.y.CompareTo(y.y));
            return list;
        }

        /// <summary>The top of a KillZone under <paramref name="xz"/>, if any.</summary>
        private static float? KillZoneTop(Vector2 xz)
        {
            float? top = null;
            foreach (KillZone kill in Object.FindObjectsByType<KillZone>())
            {
                Bounds b = kill.GetComponent<Collider>().bounds;
                if (xz.x >= b.min.x && xz.x <= b.max.x && xz.y >= b.min.z && xz.y <= b.max.z)
                    top = top.HasValue ? Mathf.Max(top.Value, b.max.y) : b.max.y;
            }
            return top;
        }

        /// <summary>The parts of <paramref name="area"/> (an 8 m grid) with no KillZone under them.</summary>
        private static string KillZoneHoles(Vector2[] area)
        {
            float minX = area.Min(v => v.x), maxX = area.Max(v => v.x), minZ = area.Min(v => v.y), maxZ = area.Max(v => v.y);
            var holes = new List<string>();
            for (float x = minX + 4f; x < maxX; x += 8f)
                for (float z = minZ + 4f; z < maxZ; z += 8f)
                    if (Inside(new Vector2(x, z), area) && KillZoneTop(new Vector2(x, z)) == null) holes.Add($"({x:F0}, {z:F0})");
            return holes.Count == 0 ? "" : $"{holes.Count} puntos, de {holes.First()} a {holes.Last()}";
        }

        // ─── The real jump outward ────────────────────────────────────────────────────

        /// <summary>From 12 points 3 m inside the scene's open edges, sprint and jump outward for 2 s: inside or dead.</summary>
        private static IEnumerator JumpOutward(string scene, Vector2[] area, (string scene, Vector2[] area)[] levelAreas, List<string> escapes, int level)
        {
            var open = new List<(Vector2 p, Vector2 outward)>();
            for (int i = 0; i < area.Length; i++)
            {
                Vector2 a = area[i], b = area[(i + 1) % area.Length], outward = Outward(area, a, b);
                float length = Vector2.Distance(a, b);
                for (float d = 0.5f; d < length; d += 0.5f)
                {
                    Vector2 p = Vector2.Lerp(a, b, d / length);
                    if (!InsideAny(p + outward * 0.5f, levelAreas)) open.Add((p, outward));
                }
            }
            if (open.Count == 0) yield break;
            const int samples = 12;
            for (int k = 0; k < samples; k++)
            {
                // (2026-11-28) The mountain's lookout preloads level 2 (its moment, StorySequence), and the Aldea lies on
                // the same ground: left loaded, its streets under the mountain became the stand points of the next
                // samples, which read as escapes. Every sample starts with the level's own scenes only
                if (OtherLevelLoaded(level)) { yield return BeginAt(level); yield return FreshPlayer(); }
                var (p, outward) = open[(int)((k + 0.5f) * open.Count / samples)];
                Vector2 from = p - outward * 3f;
                if (!StandPoint(from, out Vector3 stand)) continue;
                yield return Teleport(stand, Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg);
                int chapter = StoryDirector.Instance.Index;
                // (2026-11-28) Any other level begun during the sample is the exit's passage, even one that started late
                bool passedOn = false;
                System.Action<int> onBegan = i => passedOn |= i != level;
                StoryDirector.Instance.ChapterBegan += onBegan;
                yield return SprintAt(new Vector3(outward.x, 0f, outward.y), jump: true, 2f);
                // (2026-11-28) The exit starts a frame after its trigger, and loading the next level in batch can take
                // longer than 10 s: with a shorter wait it finished during the next sample, which then read the
                // capital's start as an escape from the Aldea
                yield return 0.1f;
                for (float t = 0f; t < 60f && LevelExit.Running; t += 0.1f) yield return 0.1f;
                // Standing in a level exit's trigger at the end: its passage may start a moment later (it waits a frame for
                // a story moment), so it is let run here rather than during the next sample
                Vector3 end = _movement.transform.position;
                bool atExit = System.Array.Exists(Object.FindObjectsByType<LevelExit>(), e => e.GetComponent<Collider>().bounds.Contains(end + Vector3.up * 0.5f));
                if (atExit)
                    for (float t = 0f; t < 1f && !LevelExit.Running; t += 0.05f) yield return 0.05f;
                for (float t = 0f; t < 60f && LevelExit.Running; t += 0.1f) yield return 0.1f;
                StoryDirector.Instance.ChapterBegan -= onBegan;
                if (passedOn || atExit || StoryDirector.Instance.Index != chapter)
                {
                    // The level's own exit (the Aldea's lies on its north edge): that is the way on, not off the map
                    yield return BeginAt(level);
                    yield return FreshPlayer();
                    continue;
                }
                Vector3 at = _movement.transform.position;
                bool dead = _playerHealth.IsDead || Current == _movement.DeadState;
                if (!dead && !InsideAny(new Vector2(at.x, at.z), levelAreas))
                    escapes.Add($"{scene} desde ({from.x:F0}, {from.y:F0}) hasta ({at.x:F1}, {at.y:F1}, {at.z:F1})");
                yield return FreshPlayer();
            }
        }

        /// <summary>Whether a scene of another level than <paramref name="level"/> is loaded.</summary>
        private static bool OtherLevelLoaded(int level)
        {
            ChapterData[] chapters = StoryDirector.Instance.Chapters;
            for (int i = 0; i < chapters.Length; i++)
                if (i != level && chapters[i] != null)
                    foreach (string scene in chapters[i].Scenes)
                        if (System.Array.IndexOf(chapters[level].Scenes, scene) < 0 && UnityEngine.SceneManagement.SceneManager.GetSceneByName(scene).isLoaded) return true;
            return false;
        }

        /// <summary>
        /// A place to stand near <paramref name="xz"/>: the NavMesh within 4 m of its lowest walkable surface above any
        /// KillZone, or that surface (a ravine's floor under its KillZone is no place to start).
        /// </summary>
        private static bool StandPoint(Vector2 xz, out Vector3 stand)
        {
            stand = default;
            float? kill = KillZoneTop(xz);
            var ground = Surfaces(xz).Where(s => s.walkable && (kill == null || s.y > kill.Value)).ToList();
            if (ground.Count == 0) return false;
            Vector3 probe = new Vector3(xz.x, ground[0].y, xz.y);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 4f, NavMesh.AllAreas)) probe = hit.position;
            stand = new Vector3(probe.x, probe.y + OriginAboveFeet, probe.z);
            return true;
        }

        // ─── Polygons ─────────────────────────────────────────────────────────────────

        private static Vector2 Outward(Vector2[] area, Vector2 a, Vector2 b)
        {
            Vector2 edge = (b - a).normalized;
            Vector2 n = new Vector2(edge.y, -edge.x);
            return Inside((a + b) * 0.5f + n * 0.1f, area) ? -n : n;
        }

        private static bool InsideAny(Vector2 p, (string scene, Vector2[] area)[] areas) => areas.Any(a => Inside(p, a.area));

        private static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }
    }
}
