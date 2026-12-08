using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Level 1's mandatory progression (decision P54), on Viaje with the level's enemies set aside (alive): the way out of
    /// the forest's clearing stays shut while its guards live (across the whole width of the scene, measured with the
    /// Bounds walk, and with a real sprint and jump at the barrier) and every guard can be reached on the NavMesh from the
    /// encounter's entrance; the doors of the settlement's square and of the post in the Campos stand open from the start
    /// (2026-11-20, Axel: no door opens at once) and are walked through; and the Campos' road, the forest's path and the
    /// escape have no parkour obstacles (P60, 2026-11-28), so none is walked or jumped around.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Level1Gates(Transform campos, Transform forest)
        {
            Transform settlement = GameObject.Find(AsentamientoLevelBuilder.RootName)?.transform;
            if (!Check(settlement != null, "Nivel 1 (P54): el asentamiento está cargado")) yield break;
            if (JumpClearance < 0f) yield return MeasureJumpClearance();
            float fieldsHalf = CamposLevelBuilder.ValleyHalfWidth + 4f;
            List<ParkourObstacle> escape = forest.Find(ForestLevelBuilder.EscapeName)?.GetComponentsInChildren<ParkourObstacle>().OrderBy(o => o.transform.position.z).ToList()
                                           ?? new List<ParkourObstacle>();
            // (2026-11-28, P60: the path and the escape have no obstacles left) the clearing's way out is its barricade's line
            EncounterGate clearingGate = forest.GetComponentsInChildren<EncounterGate>().FirstOrDefault();
            float clearingExit = clearingGate != null && clearingGate.Barriers.Count > 0 && clearingGate.Barriers[0] != null
                ? clearingGate.Barriers[0].transform.GetChild(0).position.z
                : escape.Count > 0 ? ObstacleBounds(escape[0]).center.z : 41f;

            // The settlement and the post (2026-11-20): no gate holds them, and their open doors are walked through
            int held = settlement.GetComponentsInChildren<EncounterGate>().Length + campos.GetComponentsInChildren<EncounterGate>().Length;
            Check(held == 0, $"Nivel 1: el asentamiento y el puesto de los campos no tienen cierres, sus puertas ya están abiertas ({held} cierres)");
            float sq = AsentamientoLevelBuilder.SquareZ1, postZ = CamposLevelBuilder.PostCenter.z + CamposLevelBuilder.PostHalfDepth;
            foreach ((string name, Vector3 from, float past) in new[]
            {
                ("el portón de la plaza", new Vector3(0f, 0f, sq - 4f), sq + 1.5f),
                ("el portón del puesto", new Vector3(CamposLevelBuilder.PostCenter.x, 0f, postZ - 4f), postZ + 1.5f),
            })
            {
                yield return FreshPlayer();
                yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), 0f);
                Keys(Key.W);
                for (float t = 0f; t < 4f && _movement.transform.position.z < past; t += 0.05f) yield return 0.05f;
                Keys();
                Check(_movement.transform.position.z >= past, $"Nivel 1: {name} está abierto y se cruza caminando (llega a z {_movement.transform.position.z:F2}, más allá de {past:F1})");
            }
            var encounters = new (string name, Transform root, float z, float half, Vector3 entrance)[]
            {
                ("el claro del bosque", forest, clearingExit, ForestLevelBuilder.HalfWidth, new Vector3(0f, 0f, 4f)),
            };
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            foreach (var (name, root, z, half, entrance) in encounters)
            {
                EncounterGate[] gates = root.GetComponentsInChildren<EncounterGate>();
                EncounterGate gate = gates.Length == 1 ? gates[0] : null;
                if (!Check(gate != null && gate.Enemies.Count > 0 && gate.Barriers.Count > 0 && gate.Barriers.All(b => b != null && b.layer != obstacleLayer),
                           $"Nivel 1: {name} tiene una salida cerrada por sus guardias, con barreras fuera de la capa Obstacle ({gates.Length} cierres)"))
                    continue;

                // Shut across the whole scene while the guards live (they are set aside, alive)
                List<string> leaks = LineGaps(z, -half, half, 0f);
                Check(leaks.Count == 0, $"Nivel 1: {name}: con enemigos vivos no se cruza su salida (z {z:F1}){(leaks.Count > 0 ? ": se sale en x " + string.Join(", ", leaks) : "")}");
                Vector3 barrier = gate.Barriers[0].transform.position;
                Vector3 from = new Vector3(barrier.x, 0f, z - 3f);   // (the forest's shrine stands 4 m before its barricade)
                yield return FreshPlayer();
                yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), 0f);
                yield return SprintAt(Vector3.forward, jump: true, 3f);
                float reached = _movement.transform.position.z;
                Check(reached < z && !_playerHealth.IsDead, $"Nivel 1: {name}: con sprint y salto contra la barrera no se pasa (llega a z {reached:F2}, la salida en {z:F1})");

                // Every guard can be reached from the encounter's entrance
                var unreachable = new List<string>();
                NavMesh.SamplePosition(entrance, out NavMeshHit door, 4f, NavMesh.AllAreas);
                foreach (Enemy e in gate.Enemies)
                {
                    var path = new NavMeshPath();
                    bool onMesh = e != null && NavMesh.SamplePosition(e.transform.position, out NavMeshHit at, 0.6f, NavMesh.AllAreas) &&
                                  NavMesh.CalculatePath(at.position, door.position, NavMesh.AllAreas, path);
                    if (!onMesh || path.status != NavMeshPathStatus.PathComplete) unreachable.Add(e != null ? e.name : "(ninguno)");
                }
                Check(unreachable.Count == 0, $"Nivel 1: {name}: cada enemigo es alcanzable por NavMesh ({gate.Enemies.Count - unreachable.Count}/{gate.Enemies.Count}{(unreachable.Count > 0 ? ", sin camino: " + string.Join(", ", unreachable) : "")})");
            }

            // With the gates out of the way, nothing but the obstacles goes on
            OpenGates(true);
            var obstacles = new List<(string scene, ParkourObstacle o, float half)>();
            foreach (ParkourObstacle o in campos.Find("RutaParkour")?.GetComponentsInChildren<ParkourObstacle>() ?? new ParkourObstacle[0]) obstacles.Add(("Campos", o, fieldsHalf));
            foreach (ParkourObstacle o in forest.Find("RutaParkour")?.GetComponentsInChildren<ParkourObstacle>() ?? new ParkourObstacle[0]) obstacles.Add(("Bosque", o, ForestLevelBuilder.HalfWidth));
            foreach (ParkourObstacle o in escape) obstacles.Add(("Bosque", o, ForestLevelBuilder.HalfWidth));
            // (2026-11-23, Axel: the rice field without obstacles; 2026-11-28, P60: nor the forest's path and escape, "elimina
            // todos los obstáculos antes de entrar en la montaña")
            Check(obstacles.Count == 0, $"Nivel 1: los campos, el sendero del bosque y la huida no tienen obstáculos de parkour ({obstacles.Count})");
            foreach (var (scene, o, half) in obstacles)
            {
                Bounds b = ObstacleBounds(o);
                // (Going through it is its action's: the routes below play it with the keys)
                List<string> leaks = LineGaps(b.center.z, -half, half, b.extents.x + 0.4f);
                Check(leaks.Count == 0, $"Nivel 1: {scene}: no se rodea {o.name}{(leaks.Count > 0 ? ", se pasa en x " + string.Join(", ", leaks) : "")}");
                foreach (float x in new[] { -(b.extents.x + 1.5f), b.extents.x + 1.5f })
                {
                    Vector3 start = new Vector3(x, 0f, b.min.z - 5f);
                    yield return FreshPlayer();
                    yield return Teleport(new Vector3(start.x, GroundY(start) + OriginAboveFeet, start.z), 0f);
                    yield return SprintAt(Vector3.forward, jump: true, 3f);
                    // Past its line only over the obstacle itself (the rocks may turn the run onto it: that is using it)
                    Vector3 end = _movement.transform.position;
                    bool over = Mathf.Abs(end.x - b.center.x) <= b.extents.x + 0.6f;
                    Check(end.z < b.center.z || over, $"Nivel 1: {scene}: con sprint y salto junto a {o.name} no se rodea (x {x:F1}: llega a ({end.x:F2}, {end.z:F2}), la línea en z {b.center.z:F1})");
                }
            }
            yield return FreshPlayer();
        }

        /// <summary>The x (1 m apart, between <paramref name="x0"/> and <paramref name="x1"/>, outside |x| &lt; <paramref name="skip"/>) where the Bounds walk crosses the line z going north.</summary>
        private static List<string> LineGaps(float z, float x0, float x1, float skip, float center = 0f)
        {
            var leaks = new List<string>();
            for (float x = x0 + 0.5f; x < x1; x += 1f)
            {
                if (Mathf.Abs(x - center) < skip) continue;
                // A point inside a wall would start the walk on its top, where nobody gets: that column is the wall's
                Vector2 from = new Vector2(x, z - BoundsInside);
                var column = Surfaces(from);
                var floor = column.Where(s => s.walkable && s.visible && Headroom(from, s.y)).ToList();
                if (column.Count > 0 && floor.Count > 0 && floor[0].y - column[0].y > 2.6f) continue;
                if (LeavesAcross(new Vector2(x, z), Vector2.up, out float _)) leaks.Add($"{x:F1}");
            }
            return leaks;
        }

        /// <summary>The action of a route point named Punto_i_Action, or null for a plain Punto_i.</summary>
        private static string RouteAction(string pointName)
        {
            string[] parts = pointName.Split('_');
            return parts.Length >= 3 ? parts[parts.Length - 1] : null;
        }

        private static Bounds ObstacleBounds(ParkourObstacle o)
        {
            Collider[] colliders = o.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
            if (colliders.Length == 0) return new Bounds(o.transform.position, Vector3.one);
            Bounds b = colliders[0].bounds;
            foreach (Collider c in colliders) b.Encapsulate(c.bounds);
            return b;
        }
    }
}
