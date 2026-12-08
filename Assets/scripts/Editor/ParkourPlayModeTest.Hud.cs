using System.Collections;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The player's HUD (P63): it is in the journey and on screen while playing; the health bar follows a hit and a
    /// revive and the dragon changes colour (gold whole, then green, yellow, red); the icon is the weapon in the hands,
    /// or the fist; the pause hides it.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator HudSection()
        {
            PlayerHud hud = Object.FindFirstObjectByType<PlayerHud>();
            if (!Check(hud != null, "HUD (P63): el viaje tiene el HUD del jugador")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var holder = _movement.GetComponent<WeaponHolder>();
            WeaponData before = holder.CurrentWeapon;
            yield return FreshPlayer();
            // At level 1's start he wakes under the beam (PinnedStart): a cinematic hold, so the HUD stays off
            yield return 0.5f;
            if (GamePause.CinematicLock)
            {
                Check(!hud.Showing, "HUD: oculto bajo la viga del inicio (CinematicLock)");
                yield return WakeUp();
            }
            yield return 0.5f;
            Check(hud.Showing, $"HUD: se ve mientras se juega (cinemática {GamePause.CinematicLock}, pausa {GamePause.IsPaused})");

            // Health: a hit lowers the bar to the health left; a revive fills it again
            _playerHealth.TakeDamage(30, _movement.transform.position + _movement.transform.forward);
            yield return 0.1f;
            Check(Mathf.Abs(hud.HealthBar.Shown - _playerHealth.Fraction) < 0.01f,
                  $"HUD: la barra baja con el golpe ({hud.HealthBar.Shown:F2}, vida {_playerHealth.Fraction:F2})");
            Check(hud.HealthBar.ShownColor == HealthBarView.ColorFor(_playerHealth.Fraction) && hud.HealthBar.ShownColor != HealthBarView.Gold,
                  $"HUD: el dragón deja el dorado al perder vida ({hud.HealthBar.ShownColor})");
            yield return FreshPlayer();
            Check(hud.HealthBar.Shown > 0.99f && hud.HealthBar.ShownColor == HealthBarView.Gold,
                  $"HUD: el dragón se llena y vuelve al dorado al curarse ({hud.HealthBar.Shown:F2})");

            // The weapon: the fist bare-handed, the katana's icon with the katana
            holder.Equip(null);
            yield return null;
            Check(hud.WeaponIcon.Current == null && hud.WeaponIcon.Shown == HudArt.IconFor(null), "HUD: desarmado muestra el puño");
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);
            holder.Equip(katana);
            yield return null;
            Check(hud.WeaponIcon.Current == katana && hud.WeaponIcon.Shown == HudArt.IconFor(katana), "HUD: con la katana muestra su icono");
            holder.Equip(before);

            // The pause owns the screen
            GamePause.Pause();
            yield return Realtime(0.6f);
            Check(!hud.Showing, "HUD: se oculta en la pausa");
            GamePause.Resume();
            yield return 0.6f;
            Check(hud.Showing, "HUD: vuelve al reanudar");
        }
    }
}
