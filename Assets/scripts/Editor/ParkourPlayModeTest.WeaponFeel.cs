using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The weight of each weapon (decision P50, its spec's "Cómo se prueba"): the kanabo winds up longer than the katana,
    /// and at the air every armed blow moves the body (the committed step is "aunque no haya objetivo"; with a target in
    /// reach the step yields to the spacing) and none holds its pose still for more than 0.15 s before its strike ends
    /// (at the air because a blow that lands freezes on purpose, the hit stop).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>Longest a blow may hold its weapon's tip still (s) before its strike ends, and what "still" is (m).</summary>
        private const float FrozenWindow = 0.15f, FrozenTravel = 0.02f;

        private static IEnumerator WeaponFeel()
        {
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);
            var kanabo = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KanaboData);
            _weapons = _movement.GetComponent<WeaponHolder>();
            _playerHealth = _movement.GetComponent<HealthSystem>();
            if (!Check(katana != null && kanabo != null && _weapons != null,
                       "Peso (P50): la katana, el kanabo y el portador de armas")) yield break;

            float katanaWindUp = MeanWindUp(katana), kanaboWindUp = MeanWindUp(kanabo);
            Check(kanaboWindUp > katanaWindUp + 0.05f,
                  $"Peso (P50): el anticipo del kanabo dura más que el de la katana ({kanaboWindUp:F2} s frente a {katanaWindUp:F2} s de media)");

            foreach (WeaponData weapon in new[] { katana, kanabo })
            {
                // At the air (the spec's committed step is "aunque no haya objetivo"; with a target in reach the step yields
                // to the spacing, as it should): each blow of the J chain, then K, steps the body and never freezes
                yield return FreshPlayer();
                _weapons.Equip(weapon);
                yield return Teleport(Corridor(-30f));
                yield return 0.3f;
                var atAir = new List<BlowSample>();
                yield return SampleBlows(new[] { Key.J, Key.J, Key.J }, atAir);
                yield return 0.8f;
                yield return SampleBlows(new[] { Key.K }, atAir);
                // The checks below are per blow: with fewer measured they would pass on what was not seen
                Check(atAir.Count == 4, $"Peso (P50): {weapon.name}: se midieron los 4 golpes, J → J → J y K ({atAir.Count}: {string.Join(", ", atAir.ConvertAll(b => b.Name))})");
                foreach (BlowSample b in atAir)
                    Check(b.Step >= 0.1f, $"Peso (P50): {weapon.name} {b.Name} mueve el cuerpo ({b.Step:F2} m hasta el final del golpe, ≥ 0.10){(b.Step < 0.1f ? $"; recorrido:{b.Path}" : "")}");
                foreach (BlowSample b in atAir)
                    Check(b.LongestStill <= FrozenWindow,
                          $"Peso (P50): {weapon.name} {b.Name} no se congela (la punta quieta {b.LongestStill:F2} s como mucho antes del final del golpe, ≤ {FrozenWindow:F2})");
            }
            _weapons.Equip(null);
            yield return FreshPlayer();
        }

        /// <summary>Mean wind-up (s) of a weapon's attacks: the time to its strike window, with its per-phase pace.</summary>
        private static float MeanWindUp(WeaponData weapon)
        {
            float sum = 0f;
            int n = 0;
            foreach (WeaponAttack a in weapon.LightAttacks) { sum += a.Data.SecondsTo(a.Data.HitStart); n++; }
            if (weapon.HeavyAttack != null) { sum += weapon.HeavyAttack.Data.SecondsTo(weapon.HeavyAttack.Data.HitStart); n++; }
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>One armed blow, from its start to the end of its strike window.</summary>
        private sealed class BlowSample
        {
            public string Name;
            public float Step, LongestStill;
            public readonly List<(float T, Vector3 Tip)> Tips = new List<(float, Vector3)>();
            public Vector3 Start;
            public float StartTime;
            public System.Text.StringBuilder Path = new System.Text.StringBuilder();
        }

        /// <summary>
        /// Presses <paramref name="keys"/> 0.15 s apart (each held 60 ms; the chain buffers them) and samples every frame each
        /// attack that starts, until its progress passes its HitEnd: the body's flat travel to it and the weapon tip's path.
        /// </summary>
        private static IEnumerator SampleBlows(Key[] keys, List<BlowSample> into)
        {
            Transform body = _movement.transform;
            Transform tip = _weapons.Held != null ? _weapons.Held.Find("Punta") : null;
            if (!Check(tip != null, "Peso (P50): el arma en la mano tiene su punta")) yield break;
            BlowSample open = null;
            AttackData openData = null;
            float t0 = Time.time;
            int pressed = 0;
            float released = -1f;
            while (Time.time - t0 < 4f)
            {
                float t = Time.time - t0;
                if (pressed < keys.Length && t >= pressed * 0.15f && released < 0f) { Keys(keys[pressed]); released = t + 0.06f; pressed++; }
                else if (released >= 0f && t >= released) { Keys(); released = -1f; }

                var attack = Current as PlayerAttackState;
                if (attack != null && attack.Data != null && attack.Data != openData)
                {
                    if (open != null) { Close(open, body); into.Add(open); }
                    openData = attack.Data;
                    open = new BlowSample { Name = attack.Data.Name, Start = body.position, StartTime = Time.time };
                }
                if (open != null)
                {
                    open.Tips.Add((Time.time, tip.position));
                    if (attack != null && open.Path.Length < 1500)
                    {
                        Vector3 dd = body.position - open.Start;
                        open.Path.Append($" n{attack.Progress:F2} a{Vector3.Dot(dd, body.forward):F2} v{new Vector2(_movement.Velocity.x, _movement.Velocity.z).magnitude:F1}");
                    }
                    if (attack == null || attack.Data != openData || attack.Progress >= openData.HitEnd)
                    {
                        Close(open, body);
                        into.Add(open);
                        open = null;
                        if (pressed >= keys.Length && attack == null) break;
                    }
                }
                else if (pressed >= keys.Length && attack == null && t > 0.5f) break;
                yield return null;
            }
            Keys();
            if (open != null) { Close(open, body); into.Add(open); }
        }

        /// <summary>The body's flat travel and the longest stretch the tip stayed within FrozenTravel along its path.</summary>
        private static void Close(BlowSample b, Transform body)
        {
            Vector3 d = body.position - b.Start;
            d.y = 0f;
            b.Step = d.magnitude;
            b.LongestStill = 0f;
            var tips = b.Tips;
            for (int i = 0; i < tips.Count; i++)
            {
                float travel = 0f;
                for (int j = i + 1; j < tips.Count; j++)
                {
                    travel += Vector3.Distance(tips[j].Tip, tips[j - 1].Tip);
                    if (travel >= FrozenTravel) break;
                    b.LongestStill = Mathf.Max(b.LongestStill, tips[j].T - tips[i].T);
                }
            }
        }
    }
}
