using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Fighting in guard (decision P47), on the test pad with one light enemy pinned in place (its agent off, so the
    /// distances hold): within 6 m of a rival that is alive, aware of the player and sees it, the body faces the rival
    /// and A/D, S and W move it around, away and toward it in the guard's footwork; Shift leaves the guard and runs;
    /// past 7.5 m or with the rival dead there is no guard, and the body does not snap round when the rival dies; and
    /// the attack, the guard, the dodge start as fast as outside it.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>Largest angle (°) between the body and the rival while moving in guard.</summary>
        private const float GuardFacingTolerance = 25f;

        private static IEnumerator GuardSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_padZone != null, "Guardia (P47): está la pista de pruebas")) yield break;

            yield return FreshPlayer();
            Enemy rival = SpawnEnemy(EnemySetup.LightPrefab, Pad(-10f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.1f;
            rival.Agent.enabled = false; // pinned: the distances are the test's
            yield return Teleport(Body(Pad(-10f, 4f)), 180f);
            _playerHealth.ActivateIFrames(60f);
            for (float t = 0f; t < 2f && _movement.GuardTarget != rival; t += 0.1f) yield return 0.1f;
            if (!Check(_movement.GuardTarget == rival, $"Guardia: con un rival alerta a 4 m, en guardia frente a él (objetivo: {(_movement.GuardTarget != null ? _movement.GuardTarget.name : "ninguno")})"))
            {
                yield return ClearEnemies();
                yield break;
            }

            yield return GuardMove(rival, Key.A, "A (alrededor)", minPath: 0.7f, distanceChange: 0f);
            yield return GuardMove(rival, Key.S, "S (retrocede)", minPath: 0.5f, distanceChange: +0.4f);
            yield return Teleport(Body(Pad(-10f, 4f)), 180f);
            yield return GuardMove(rival, Key.W, "W (avanza)", minPath: 0.4f, distanceChange: -0.4f);

            // Shift leaves the guard and runs
            yield return Teleport(Body(Pad(-10f, 4.5f)), 180f);
            Keys(Key.LeftShift, Key.A);
            float fastest = 0f;
            bool left = false;
            for (float t = 0f; t < 1.6f; t += 0.05f) // from standing, turning 90°: the start takes ~1 s
            {
                yield return 0.05f;
                left |= _movement.GuardTarget == null;
                fastest = Mathf.Max(fastest, _movement.HorizontalSpeed);
            }
            Keys();
            Check(left && fastest > 3f, $"Guardia: Shift sale de la guardia y corre ({fastest:F1} m/s)");

            // Out of range: no guard
            yield return Teleport(Body(Pad(-10f, 8.5f)), 180f);
            yield return 0.5f;
            Check(_movement.GuardTarget == null, "Guardia: a 8.5 m del rival no hay guardia");

            // The same speed of response in guard: the attack, the guard and the dodge start right away
            yield return Teleport(Body(Pad(-10f, 4f)), 180f);
            yield return 0.4f;
            yield return GuardResponse(Key.J, () => Current is PlayerAttackState, "J (ataque)");
            yield return GuardResponse(Key.L, () => Current == _movement.BlockState, "L (bloqueo)");
            yield return GuardResponse(Key.Q, () => Current == _movement.DodgeState, "Q (esquiva)", Key.A);

            // The rival dies in the middle of a step: the guard ends without the body snapping round
            yield return Teleport(Body(Pad(-10f, 4f)), 180f);
            yield return 0.4f;
            Keys(Key.A);
            yield return 0.5f;
            rival.Health.TakeDamage(9999, _movement.transform.position);
            float lastYaw = _movement.transform.eulerAngles.y, maxRate = 0f;
            for (float t = 0f; t < 1.0f; t += 0.05f)
            {
                yield return 0.05f;
                float yaw = _movement.transform.eulerAngles.y;
                maxRate = Mathf.Max(maxRate, Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / 0.05f);
                lastYaw = yaw;
            }
            Keys();
            Check(_movement.GuardTarget == null && maxRate <= 360f,
                  $"Guardia: al morir el rival a mitad de un paso la guardia termina sin girar de golpe (giro máximo {maxRate:F0}°/s ≤ 360)");
            _playerHealth.ActivateIFrames(0f);
            yield return ClearEnemies();
        }

        /// <summary>
        /// Holds <paramref name="key"/> 1.2 s in guard: the body faces the rival in every sample, travels at least
        /// <paramref name="minPath"/> m and its distance to the rival changes by <paramref name="distanceChange"/>
        /// (at least that much in that direction; 0: it stays within ±0.8 m, circling).
        /// </summary>
        private static IEnumerator GuardMove(Enemy rival, Key key, string label, float minPath, float distanceChange)
        {
            yield return 0.3f;
            Vector3 last = _movement.transform.position;
            float startDistance = FlatDistanceTo(rival), path = 0f, worstFacing = 0f;
            bool guarded = true;
            Keys(key);
            for (float t = 0f; t < 1.2f; t += 0.05f)
            {
                yield return 0.05f;
                Vector3 p = _movement.transform.position;
                path += Vector2.Distance(new Vector2(p.x, p.z), new Vector2(last.x, last.z));
                last = p;
                guarded &= _movement.GuardTarget == rival;
                if (t > 0.3f) worstFacing = Mathf.Max(worstFacing, FacingError(rival));
            }
            Keys();
            float change = FlatDistanceTo(rival) - startDistance;
            bool distanceOk = distanceChange > 0f ? change >= distanceChange
                            : distanceChange < 0f ? change <= distanceChange
                            : Mathf.Abs(change) <= 0.8f;
            Check(guarded && path >= minPath && worstFacing <= GuardFacingTolerance && distanceOk,
                  $"Guardia, {label}: recorre {path:F2} m (≥ {minPath:F1}) mirando al rival (desvío máximo {worstFacing:F0}° ≤ {GuardFacingTolerance:F0}), distancia {change:+0.00;-0.00} m");
            yield return 0.4f;
        }

        /// <summary>Taps <paramref name="key"/> in guard and checks the action begins within 0.1 s.</summary>
        private static IEnumerator GuardResponse(Key key, System.Func<bool> started, string label, params Key[] held)
        {
            for (float t = 0f; t < 3f && !(Current == _movement.IdleState || Current == _movement.RunState); t += 0.1f) yield return 0.1f;
            yield return 0.3f;
            bool inGuard = _movement.GuardTarget != null;
            var down = new Key[held.Length + 1];
            held.CopyTo(down, 0);
            down[held.Length] = key;
            Keys(down);
            float at = -1f;
            for (float t = 0f; t < 0.4f && at < 0f; t += 0.02f)
            {
                yield return 0.02f;
                if (started()) at = t + 0.02f;
            }
            Keys();
            Check(inGuard && at >= 0f && at <= 0.1f, $"Guardia, {label}: empieza en {(at >= 0f ? at.ToString("F2") : "nunca")} s (≤ 0.10) estando en guardia");
            for (float t = 0f; t < 2.5f && !(Current == _movement.IdleState || Current == _movement.RunState); t += 0.1f) yield return 0.1f;
            yield return 0.6f; // the dodge's cooldown
        }

        private static float FlatDistanceTo(Enemy enemy) => Flat(_movement.transform.position, enemy.transform.position);

        /// <summary>Angle (°) between where the body faces and the rival.</summary>
        private static float FacingError(Enemy enemy)
        {
            Vector3 to = enemy.transform.position - _movement.transform.position;
            to.y = 0f;
            return to.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(_movement.transform.forward, to);
        }
    }
}
