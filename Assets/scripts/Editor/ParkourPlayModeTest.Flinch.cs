using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The body's recoil (decision P47, HitReaction), on the player in the combat corridor: a harder blow bends it
    /// much more, a blow that cuts an attack short more than the same blow standing, the hips and the arms take part
    /// (the arm on the blow's side most), the head and arms follow the torso a moment later (a chain, not one rigid
    /// piece), and no bone ever goes past its limit (no impossible twist of the model).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Flinch()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            _playerFlinch = _movement.GetComponent<HitReaction>();
            if (!Check(_playerFlinch != null, "Estremecimiento (P47): el jugador tiene HitReaction")) yield break;

            float light = 0f, heavy = 0f, interrupted = 0f;
            yield return FlinchCase(10, HitSector.Front, false, p => light = p);
            yield return FlinchCase(25, HitSector.Front, false, p => heavy = p);
            Check(heavy >= 1.6f * light, $"Estremecimiento: un golpe de 25 inclina el torso {heavy:F1}° (≥ 1.6 × {light:F1}° de uno de 10)");

            yield return FlinchCase(10, HitSector.Front, true, p => interrupted = p);
            Check(interrupted >= 1.2f * light, $"Estremecimiento: el mismo golpe cortando un ataque inclina {interrupted:F1}° (≥ 1.2 × {light:F1}°)");

            // From the right: the hips and the arms take part, the right arm (the blow's side) most
            yield return FlinchCase(10, HitSector.Right, false, null);
            Check(_playerFlinch.PeakArm >= 8f && _playerFlinch.PeakPelvis >= 2f,
                  $"Estremecimiento: un golpe por la derecha mueve el brazo {_playerFlinch.PeakArm:F1}° (≥ 8) y la cadera {_playerFlinch.PeakPelvis:F1}° (≥ 2)");
            float lag = _playerFlinch.HeadPeakTime - _playerFlinch.TorsoPeakTime;
            Check(lag >= 0.03f, $"Estremecimiento: la cabeza llega a su máximo {lag * 1000f:F0} ms después del torso (≥ 30 ms: una cadena)");

            // The hardest blow: no bone past its limit
            yield return FlinchCase(60, HitSector.Back, false, null);
            Check(_playerFlinch.WorstLimitShare <= 1.0001f,
                  $"Estremecimiento: ningún hueso pasa de su límite ni con un golpe de 60 (el más cerca, al {_playerFlinch.WorstLimitShare * 100f:F0} %)");
            yield return FreshPlayer();
        }

        /// <summary>
        /// One blow of <paramref name="damage"/> from <paramref name="sector"/> on the player at rest (or, with
        /// <paramref name="duringAttack"/>, 0.1 s into an oi-zuki): reports the torso's peak recoil (°).
        /// </summary>
        private static IEnumerator FlinchCase(int damage, HitSector sector, bool duringAttack, System.Action<float> peak)
        {
            yield return FreshPlayer();
            yield return Teleport(Corridor(-30f));
            yield return 0.8f; // the last blow's i-frames and recoil
            if (duringAttack)
            {
                yield return Tap(Key.J);
                yield return 0.06f;
                Check(Current is PlayerAttackState, $"Estremecimiento: atacando cuando llega el golpe ({Current?.GetType().Name})");
            }
            _playerFlinch.ResetPeak();
            Transform body = _movement.transform;
            Vector3 dir = sector == HitSector.Back ? -body.forward : sector == HitSector.Left ? -body.right : sector == HitSector.Right ? body.right : body.forward;
            _playerHealth.TakeDamage(damage, body.position + dir * 2f);
            yield return 0.6f;
            peak?.Invoke(_playerFlinch.PeakTorso);
            yield return 0.6f;
        }
    }
}
