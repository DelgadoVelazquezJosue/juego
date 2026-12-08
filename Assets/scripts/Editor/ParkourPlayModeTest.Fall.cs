using System.Collections;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Falling from a height (GDD §5.11 and §5.12, decision P52), in the test area's free corridor: the damage curve
    /// (none under 6 m, 20 to 80 HP from 6 to 9.9 m, instant death from 10 m), and real drops of 4, 8 and 12 m: the
    /// first costs nothing, the second what the curve says for the measured drop, the third kills and the player
    /// reappears at the respawn point with full health.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator FallSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            Check(FallDamage.DamageFor(5.9f) == 0 && FallDamage.DamageFor(6f) == 20 && FallDamage.DamageFor(8f) == 50 &&
                  FallDamage.DamageFor(9.99f) == 80 && FallDamage.DamageFor(10f) == int.MaxValue,
                  $"Caída: la curva de daño ({FallDamage.DamageFor(5.9f)}, {FallDamage.DamageFor(6f)}, {FallDamage.DamageFor(8f)}, {FallDamage.DamageFor(9.99f)}, {FallDamage.DamageFor(10f)})");

            foreach (float height in new[] { 4f, 8f, 12f })
            {
                yield return Teleport(Corridor(-20f));
                _playerHealth.InitializeHealth(_playerHealth.MaxHealth);
                int landings = 0;
                void Landed() => landings++;
                _movement.Landed += Landed;
                _movement.Teleport(Corridor(-20f) + Vector3.up * height, Quaternion.Euler(0f, 180f, 0f));
                for (float t = 0f; t < 4f && landings == 0; t += 0.02f) yield return 0.02f;
                yield return 0.2f;
                _movement.Landed -= Landed;
                float drop = _movement.LastDropHeight;
                int lost = _playerHealth.MaxHealth - _playerHealth.CurrentHealth;
                if (height < 10f)
                {
                    int expected = FallDamage.DamageFor(drop);
                    Check(landings > 0 && !_playerHealth.IsDead && lost == expected && (height < 6f ? lost == 0 : lost > 0),
                          $"Caída de {height:F0} m: cae {drop:F2} m y pierde {lost} de vida (la curva dice {expected})");
                    continue;
                }
                Check(landings > 0 && _playerHealth.IsDead, $"Caída de {height:F0} m: cae {drop:F2} m y muere al instante (vida {_playerHealth.CurrentHealth})");
                for (float t = 0f; t < 2f && Current != _movement.DeadState; t += 0.05f) yield return 0.05f;
                for (float t = 0f; t < PlayerDeadState.RespawnDelay + 2f && Current != _movement.IdleState; t += 0.1f) yield return 0.1f;
                Check(!_playerHealth.IsDead && _playerHealth.CurrentHealth == _playerHealth.MaxHealth &&
                      Flat(_movement.transform.position - _movement.RespawnPoint).magnitude < 1f,
                      $"Caída de {height:F0} m: reaparece con la vida llena en el punto de reaparición ({_movement.transform.position}, punto {_movement.RespawnPoint}, vida {_playerHealth.CurrentHealth}, muerto {_playerHealth.IsDead}, estado {Current.GetType().Name})");
            }
            yield return Teleport(Corridor(-20f));
        }
    }
}
