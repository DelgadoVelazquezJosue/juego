using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Level 2's mandatory progression (decision P54), with the village's enemies set aside (alive): each of the four
    /// encounters shuts its way on while its guards live (the cart to the roofs, the gate's beam, the arena's gate and the
    /// escape's ledge), with a real sprint and jump at the barrier and, where the way is a line across the village, the
    /// Bounds walk along it; and every guard of those gates can be reached on the NavMesh from its encounter's entrance.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>
        /// One encounter's gate for <see cref="CheckGates"/>: the gate's name; the sprint-and-jump attempts at its barrier
        /// (from where, which way); whether an attempt passes by staying on the ground (<c>Up</c>: the way on climbs) or by
        /// staying south of <c>Line</c>; the lines across the level the Bounds walk must not cross (z, from x, to x, and
        /// the half-width around <c>Center</c> it skips); and the encounter's entrance, which every guard must reach.
        /// </summary>
        private sealed class GateCase
        {
            public string Name, Gate;
            public (Vector3 from, Vector3 dir)[] Attempts;
            public bool Up;
            public float Line, Center;
            public (float z, float x0, float x1, float skip)[] Lines = new (float, float, float, float)[0];
            public Vector3 Entrance;
        }

        private static IEnumerator Level2Gates(Transform village)
        {
            float cartFace = AldeaLevelBuilder.HouseX - AldeaLevelBuilder.HouseWidth * 0.5f - AldeaLevelBuilder.CartDepth;
            float cartZ = AldeaLevelBuilder.CartZ, beamZ = AldeaLevelBuilder.GateBeamZ, arenaSouth = AldeaLevelBuilder.SquareCenter.z - AldeaLevelBuilder.ArenaHalf;
            float ledge = AldeaLevelBuilder.EscapeLedgeFace, half = AldeaLevelBuilder.VillageHalf;
            // (attempts: from where, which way; "up" passes if the run never leaves the ground, otherwise if it stays south of the line)
            var encounters = new[]
            {
                new GateCase { Name = "el primer encuentro (el carro a los tejados)", Gate = "Salida_Encuentro_1", Up = true, Entrance = new Vector3(0f, 0f, 70f),
                               Attempts = new[] { (new Vector3(cartFace - 3f, 0f, cartZ), Vector3.right), (new Vector3(cartFace + 0.7f, 0f, cartZ - 4f), Vector3.forward), (new Vector3(cartFace + 0.7f, 0f, cartZ + 4f), Vector3.back) } },
                new GateCase { Name = "el segundo encuentro (la viga del portón)", Gate = "Salida_Encuentro_2", Line = beamZ, Lines = new[] { (beamZ, -half, half, 0f) }, Entrance = new Vector3(2f, 0f, 106.5f),
                               Attempts = new[] { (new Vector3(-4f, 0f, beamZ - 4f), Vector3.forward), (new Vector3(0f, 0f, beamZ - 4f), Vector3.forward), (new Vector3(4f, 0f, beamZ - 4f), Vector3.forward) } },
                new GateCase { Name = "el tercer encuentro (la puerta de la arena)", Gate = "Salida_Encuentro_3", Line = arenaSouth, Entrance = new Vector3(1.2f, 0f, beamZ + 4f),
                               Lines = new[] { (arenaSouth + 2f, -AldeaLevelBuilder.ArenaHalf, AldeaLevelBuilder.ArenaHalf, 0f), (AldeaLevelBuilder.TempleWallZ, -half, half, AldeaLevelBuilder.ArenaHalf + 0.4f) },
                               Attempts = new[] { (new Vector3(0f, 0f, arenaSouth - 5f), Vector3.forward), (new Vector3(1.5f, 0f, arenaSouth - 5f), Vector3.forward) } },
                new GateCase { Name = "el cuarto encuentro (la repisa de la huida)", Gate = "Salida_Encuentro_4", Up = true, Entrance = new Vector3(-1f, 0f, 158.5f),
                               Attempts = new[] { (new Vector3(ledge - 2.5f, 0f, 161f), Vector3.right), (new Vector3(ledge - 2.5f, 0f, 169f), Vector3.right), (new Vector3(ledge - 2.5f, 0f, 177f), Vector3.right) } },
            };
            yield return CheckGates("Nivel 2", village, AldeaLevelBuilder.StartPosition, encounters);
        }

        /// <summary>Every gate of <paramref name="cases"/> under <paramref name="root"/>, its guards alive (set aside).</summary>
        private static IEnumerator CheckGates(string level, Transform root, Vector3 measureAt, GateCase[] cases)
        {
            if (JumpClearance < 0f) yield return MeasureJumpClearance(measureAt);
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            EncounterGate[] all = root.GetComponentsInChildren<EncounterGate>();
            Check(all.Length == cases.Length, $"{level}: los {cases.Length} cierres de encuentro están en la escena ({all.Length})");
            foreach (GateCase c in cases)
            {
                string name = c.Name, gateName = c.Gate;
                var (attempts, up, line, lines, entrance) = (c.Attempts, c.Up, c.Line, c.Lines, c.Entrance);
                EncounterGate gate = all.FirstOrDefault(g => g.name == gateName);
                if (!Check(gate != null && gate.Enemies.Count > 0 && gate.Barriers.Count > 0 && gate.Barriers.All(b => b != null && b.layer != obstacleLayer &&
                                                                                                          b.GetComponentsInChildren<Collider>().All(c => c.gameObject.layer != obstacleLayer)),
                           $"{level}: {name} tiene una salida cerrada por sus guardias, con barreras fuera de la capa Obstacle"))
                    continue;

                var leaks = new List<string>();
                foreach (var (z, x0, x1, skip) in lines) leaks.AddRange(LineGaps(z, x0, x1, skip, c.Center).Select(x => $"({x}, {z:F1})"));
                if (lines.Length > 0)
                    Check(leaks.Count == 0, $"{level}: {name}: con enemigos vivos no se cruza su salida{(leaks.Count > 0 ? ": se sale en " + string.Join(", ", leaks) : "")}");
                foreach (var (from, dir) in attempts)
                {
                    yield return FreshPlayer();
                    yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                    float top = _movement.transform.position.y;
                    IEnumerator run = SprintAt(dir, jump: true, 3f);
                    while (run.MoveNext()) { top = Mathf.Max(top, _movement.transform.position.y); yield return run.Current; }
                    // (where it lands, not where the run's last frame catches it in the air)
                    for (float t = 0f; t < 1.5f && !_movement.IsGrounded; t += 0.05f) { top = Mathf.Max(top, _movement.transform.position.y); yield return 0.05f; }
                    Vector3 end = _movement.transform.position;
                    float rise = top - (GroundY(from) + OriginAboveFeet);
                    bool held = up ? end.y - (GroundY(from) + OriginAboveFeet) < 0.5f && rise < 1.6f : end.z < line;   // (the street is flat: on the cart or a roof is higher)
                    Check(held && !_playerHealth.IsDead,
                          $"{level}: {name}: con sprint y salto contra la barrera no se pasa (desde ({from.x:F1}, {from.z:F1}): llega a ({end.x:F2}, {end.y:F2}, {end.z:F2}), sube {rise:F2} m)");
                }

                var unreachable = new List<string>();
                NavMesh.SamplePosition(entrance, out NavMeshHit door, 4f, NavMesh.AllAreas);
                foreach (Enemy e in gate.Enemies)
                {
                    var path = new NavMeshPath();
                    bool onMesh = e != null && NavMesh.SamplePosition(e.transform.position, out NavMeshHit at, 0.6f, NavMesh.AllAreas) &&
                                  NavMesh.CalculatePath(at.position, door.position, NavMesh.AllAreas, path);
                    if (!onMesh || path.status != NavMeshPathStatus.PathComplete) unreachable.Add(e != null ? e.name : "(ninguno)");
                }
                Check(unreachable.Count == 0, $"{level}: {name}: cada enemigo es alcanzable por NavMesh ({gate.Enemies.Count - unreachable.Count}/{gate.Enemies.Count}{(unreachable.Count > 0 ? ", sin camino: " + string.Join(", ", unreachable) : "")})");
            }
            yield return FreshPlayer();
        }
    }
}
