using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The unarmed ninja raider (P53), on the empty test pad of S13: it sees and chases, strikes with the fist or the
    /// foot of each blow (8 to 14 of damage, more than one kind of blow), guards or dodges now and then, flinches at
    /// the player's blows, never stands idle in front of the player and leaves nothing when it dies.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Raiders()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_padZone != null, "S13: la pista de pruebas de enemigos está en el área")) yield break;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySetup.RaiderPrefab);
            Enemy asset = prefab != null ? prefab.GetComponent<Enemy>() : null;
            if (!Check(asset != null && asset.Data != null, $"Asaltante: existe {EnemySetup.RaiderPrefab} con su EnemyData")) yield break;
            EnemyData data = asset.Data;
            Check(data.weapon == EnemyWeaponKind.Unarmed && data.dropWeapon == null && data.maxHealth == 60 && data.poise == 10,
                  $"Asaltante: desarmado, 60 de vida, poise 10 y no suelta nada ({data.weapon}, {data.maxHealth}, {data.poise}, {data.dropWeapon})");
            Check(data.attacks.Length == 5 && data.attacks.All(a => a.limb != HumanBodyBones.LastBone && !a.twoHanded),
                  $"Asaltante: cinco golpes, cada uno con su puño o su pie ({string.Join(", ", data.attacks.Select(a => $"{a.name} {a.limb}"))})");
            Check(asset.HeldWeapon == null, "Asaltante: no lleva arma en la mano");

            // Sight and chase
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 8f)), 180f);
            Enemy e = SpawnEnemy(EnemySetup.RaiderPrefab, Pad(0f, 2f), 0f, _padZone);
            float seen = -1f;
            for (float t = 0f; t < 2f; t += 0.05f)
            {
                if (e.IsEngaged && e.StateMachine.CurrentState != e.IdleState) { seen = t; break; }
                yield return 0.05f;
            }
            Check(seen >= 0f && seen < 2f, $"Asaltante: ve al jugador a 6 m y lo persigue (a los {seen:F2} s)");
            yield return ClearEnemies();

            // Its blows on a player standing still, 3 m away
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 4f)), 180f);
            e = SpawnEnemy(EnemySetup.RaiderPrefab, Pad(0f, 1f), 0f, _padZone);
            var kinds = new List<string>();
            void OnHit(HitInfo h)
            {
                if (h.Attacker == e.transform && h.Result == HitResult.Taken) kinds.Add($"{h.Kind} {h.Damage}");
            }
            CombatEvents.Hit += OnHit;
            float idleFor = 0f, longestIdle = 0f, watched = 0f;
            Vector3 last = e.transform.position;
            using (var log = new EnemyLog(e, _playerHealth))
            {
                // Its openers are a random pick (a penalty only for repeating the last one): after the first, the punch
                // combo comes out ~48% of the time, so 3-5 openers (10 s) left ~10-18% of the runs with kicks only.
                // Eight openers bring that under 1%.
                int Openers() => log.AttackNames.Count(n => !e.IsFollowUp(System.Array.FindIndex(data.attacks, a => a.name == n)));
                for (; watched < 25f && Openers() < 8; watched += 0.05f)
                {
                    if (_playerHealth.CurrentHealth < 40) _playerHealth.Revive(); // it keeps fighting a standing player
                    bool still = Flat(e.transform.position, last) < 0.02f && e.StateMachine.CurrentState != e.AttackState;
                    idleFor = still ? idleFor + 0.05f : 0f;
                    longestIdle = Mathf.Max(longestIdle, idleFor);
                    last = e.transform.position;
                    yield return 0.05f;
                }
                CombatEvents.Hit -= OnHit;
                var distinct = log.AttackNames.Distinct().ToList();
                Check(kinds.Count >= 2 && kinds.All(k => k.StartsWith("Punch") || k.StartsWith("Kick")),
                      $"Asaltante: acierta con el puño o el pie ({kinds.Count} golpes en {watched:F1} s:{string.Join(", ", kinds)})");
                Check(log.Damage.Count >= 2 && log.Damage.TrueForAll(x => x >= 8 && x <= 14), $"Asaltante: de 8 a 14 de daño por golpe [{string.Join(", ", log.Damage)}]");
                // More than its punch combo (the two oi-zukis): a hook or a kick too
                Check(distinct.Count >= 3, $"Asaltante: varía sus golpes ({string.Join(", ", log.AttackNames.Select((n, i) => $"{n} a {log.AttackDistances[i]:F2} m"))})");
                Check(log.MaxHitsPerAttack <= 1, $"Asaltante: cada golpe le da al jugador una vez (máximo {log.MaxHitsPerAttack})");
                Check(longestIdle <= 4f, $"Asaltante: nunca se queda quieto frente al jugador más de 4 s ({longestIdle:F1} s)");
            }
            CombatEvents.Hit -= OnHit;
            yield return ClearEnemies();

            // The player's light blows: it guards or dodges some, and flinches at the ones that land
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 3f)), 180f);
            e = SpawnEnemy(EnemySetup.RaiderPrefab, Pad(0f, 1.5f), 0f, _padZone);
            yield return 0.5f;
            // Each blow a fresh jab (no chain), started while the raider is on guard: it reacts to a blow only from there
            int onGuard = 0;
            for (int i = 0; i < 12 && !e.IsDead; i++)
            {
                if (_playerHealth.CurrentHealth < 40) _playerHealth.Revive();
                if (e.Health.CurrentHealth <= 20) e.Health.Revive(); // alive through the twelve blows
                for (float t = 0f; t < 3f && e.StateMachine.CurrentState != e.CombatState; t += 0.02f) yield return 0.02f;
                if (e.StateMachine.CurrentState == e.CombatState) onGuard++;
                yield return Tap(Key.J);
                yield return 1.0f;
            }
            Debug.Log($"{Tag} Asaltante: {onGuard} de 12 golpes empezaron con él en guardia");
            Check(e.Blocks + e.Dodges >= 1, $"Asaltante: bloquea o esquiva algunos golpes ({e.Blocks} bloqueos, {e.Dodges} esquivas en 12 golpes)");
            Check(e.Staggers >= 1, $"Asaltante: se estremece con los golpes que recibe ({e.Staggers})");

            // Its death: nothing on the ground
            int pickups = Object.FindObjectsByType<WeaponPickup>().Length;
            e.Health.InstantKill();
            yield return 1.5f;
            Check(e.IsDead && e.Dropped == null && Object.FindObjectsByType<WeaponPickup>().Length == pickups,
                  $"Asaltante: muere y no suelta arma ({e.IsDead}, {e.Dropped})");
            yield return ClearEnemies();
            yield return FreshPlayer();
        }
    }
}
