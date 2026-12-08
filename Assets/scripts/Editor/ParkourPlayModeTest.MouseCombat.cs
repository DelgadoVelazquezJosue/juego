using System.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Fighting with the mouse (decision P54): the left button is the light attack and the right one the heavy one,
    /// both at once on the press; the two together (the second within PlayerInputHandler.MouseChordWindow of the
    /// first) are the guard, and the blow the first click started is cancelled before it can land. J, K and L work as
    /// before. On the test pad, in front of the training dummy, with a virtual mouse.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static Mouse _mouse;

        /// <summary>Sets the virtual mouse's buttons (both released by default).</summary>
        private static void Buttons(bool left = false, bool right = false)
        {
            var state = new MouseState();
            if (left) state = state.WithButton(MouseButton.Left);
            if (right) state = state.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(_mouse, state);
        }

        /// <summary>Waits up to <paramref name="seconds"/> for <paramref name="done"/>; true if it happened.</summary>
        private static IEnumerator Within(float seconds, System.Func<bool> done, bool[] result)
        {
            result[0] = done();
            for (float t = 0f; t < seconds && !result[0]; t += 0.01f)
            {
                yield return 0.01f;
                result[0] = done();
            }
        }

        private static IEnumerator MouseCombatSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            _weapons = _movement.GetComponent<WeaponHolder>();
            if (_dummy == null) FindDummy();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_weapons != null && _dummy != null && _padZone != null,
                       "Ratón (P54): el jugador tiene WeaponHolder, y están el muñeco y la pista de pruebas"))
                yield break;

            _mouse = InputSystem.AddDevice<Mouse>();
            _mouse.MakeCurrent();
            Cursor.lockState = CursorLockMode.Locked;
            _weapons.Equip(null);
            yield return FreshPlayer();

            MouseChordWindowFitsEveryAttack();
            yield return MouseAttacks();
            yield return MouseGuard();
            yield return MouseChainGuard();
            yield return MouseKeyboardCounter();
            yield return MouseParry();
            yield return MouseCursorClick();
            yield return MousePause();

            Buttons();
            yield return 0.1f;
            InputSystem.RemoveDevice(_mouse);
            _mouse = null;
            _keyboard.MakeCurrent();
            Cursor.lockState = CursorLockMode.Locked;
            yield return FreshPlayer();
        }

        /// <summary>
        /// Every attack that opens a chain (and the kicks that close one), unarmed and with each weapon, strikes after
        /// the window: a cancelled one never lands. The chain's later blows may strike sooner: they wait for the window
        /// (MouseChainGuard).
        /// </summary>
        private static void MouseChordWindowFitsEveryAttack()
        {
            var attacks = new System.Collections.Generic.List<AttackData>
            {
                CombatTimings.LightChain(1), CombatTimings.Kick,
                CombatTimings.ComboFinisher(1), CombatTimings.ComboFinisher(2), CombatTimings.ComboFinisher(3),
            };
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponData"))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                if (weapon == null) continue;
                if (weapon.LightAttacks.Length > 0 && weapon.LightAttacks[0] != null) attacks.Add(weapon.LightAttacks[0].Data);
                if (weapon.HeavyAttack != null && !string.IsNullOrEmpty(weapon.HeavyAttack.state)) attacks.Add(weapon.HeavyAttack.Data);
            }
            string early = "";
            foreach (AttackData a in attacks)
            {
                float strike = a.SecondsTo(a.HitStart);
                if (strike <= PlayerInputHandler.MouseChordWindow) early += $" {a.Name} ({strike:F3} s)";
            }
            Check(early.Length == 0,
                  $"Ratón: los {attacks.Count} ataques empiezan a golpear después de la ventana de {PlayerInputHandler.MouseChordWindow:F2} s; antes:{(early.Length == 0 ? " ninguno" : early)}");
        }

        private static IEnumerator MouseAttacks()
        {
            var hit = new bool[1];

            yield return FaceDummy(1.0f);
            Buttons(left: true);
            yield return Within(0.05f, () => Current == _movement.LightAttackState, hit);
            Buttons();
            Check(hit[0], $"Ratón: el clic izquierdo da el ataque ligero en 0.05 s ({Current?.GetType().Name})");
            yield return 1.6f;

            yield return FaceDummy(1.0f);
            Buttons(right: true);
            yield return Within(0.05f, () => Current == _movement.HeavyAttackState, hit);
            Buttons();
            Check(hit[0], $"Ratón: el clic derecho da el ataque fuerte (patada) en 0.05 s ({Current?.GetType().Name})");
            yield return 1.8f;

            // The second button out of the window is a press of its own: no guard
            yield return FaceDummy(1.0f);
            Buttons(left: true);
            yield return 0.15f;
            Buttons(left: true, right: true);
            bool guarded = false;
            for (float t = 0f; t < 0.4f; t += 0.02f)
            {
                yield return 0.02f;
                guarded |= Current == _movement.BlockState;
            }
            Buttons();
            Check(!guarded, "Ratón: el derecho 0.15 s después del izquierdo (fuera de la ventana) no es la guardia");
            yield return 2.0f;
            yield return FreshPlayer();
        }

        private static IEnumerator MouseGuard()
        {
            foreach (bool leftFirst in new[] { true, false })
            {
                string order = leftFirst ? "izquierdo y 0.05 s después derecho" : "derecho y 0.05 s después izquierdo";
                yield return FaceDummy(1.0f);
                int hits = _dummy.Hits;
                Buttons(left: leftFirst, right: !leftFirst);
                yield return 0.05f;
                Buttons(left: true, right: true);
                yield return 0.15f;
                bool blocking = Current == _movement.BlockState && _movement.IsBlockHeld;
                yield return 0.8f;
                Check(blocking && Current == _movement.BlockState && _dummy.Hits == hits,
                      $"Ratón, {order}: guardia sin golpe al muñeco ({Current?.GetType().Name}, golpes {_dummy.Hits - hits})");

                // Releasing one ends the guard; the one still held does not attack
                Buttons(left: leftFirst, right: !leftFirst);
                bool attacked = false, left = false;
                for (float t = 0f; t < 0.5f; t += 0.02f)
                {
                    yield return 0.02f;
                    left |= Current != _movement.BlockState;
                    attacked |= Current is PlayerAttackState;
                }
                Buttons();
                Check(left && !attacked, $"Ratón, {order}: al soltar uno se sale de la guardia sin atacar ({Current?.GetType().Name})");
                yield return 0.5f;
            }
            yield return FreshPlayer();
        }

        /// <summary>
        /// With the katana, whose second cut strikes 0.03 s after it starts: a second left click in the chain and the
        /// right one 0.05 s later are the guard, and that cut never lands.
        /// </summary>
        private static IEnumerator MouseChainGuard()
        {
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Katana.asset");
            if (!Check(katana != null, "Ratón: está la katana")) yield break;
            _weapons.Equip(katana);
            yield return FreshPlayer();
            yield return FaceDummy(1.2f);
            Buttons(left: true);
            yield return 0.06f;
            Buttons();
            bool chainOpen = false;
            for (float t = 0f; t < 1.5f && !chainOpen; t += 0.01f)
            {
                yield return 0.01f;
                chainOpen = Current == _movement.LightAttackState && _movement.LightAttackState.Data != null &&
                            _movement.LightAttackState.Progress >= _movement.LightAttackState.Data.ChainOpen;
            }
            int hits = _dummy.Hits;
            Buttons(left: true);
            yield return 0.05f;
            Buttons(left: true, right: true);
            // The first cut, already striking, finishes: the guard takes over at its move-cancel point
            var guarded = new bool[1];
            yield return Within(0.8f, () => Current == _movement.BlockState, guarded);
            bool guarding = guarded[0];
            yield return 0.3f;
            Buttons();
            Check(chainOpen && guarding && _dummy.Hits == hits,
                  $"Ratón, katana: segundo clic izquierdo en la cadena y el derecho 0.05 s después dan la guardia sin que el segundo corte conecte ({Current?.GetType().Name}, golpes {_dummy.Hits - hits})");
            yield return 0.6f;
            _weapons.Equip(null);
            yield return FreshPlayer();
        }

        /// <summary>The keyboard's counter from the guard (L held, J) is not cancelled into the guard.</summary>
        private static IEnumerator MouseKeyboardCounter()
        {
            yield return FaceDummy(1.0f);
            Keys(Key.L);
            yield return 0.5f;
            yield return Tap(Key.J, Key.L);
            bool attacking = false;
            for (float t = 0f; t < 0.25f; t += 0.02f)
            {
                attacking |= Current is PlayerAttackState;
                yield return 0.02f;
            }
            Keys();
            Check(attacking, $"Ratón: con L mantenida, J ataca desde la guardia y no se cancela ({Current?.GetType().Name})");
            yield return 1.6f;
            yield return FreshPlayer();
        }

        /// <summary>Both buttons just before an enemy's cut parry it; releasing both and clicking left counters.</summary>
        private static IEnumerator MouseParry()
        {
            Enemy e = SpawnEnemy(EnemySetup.LightPrefab, Pad(4f, -4f), 0f, _padZone, noEvasion: true);
            e.enabled = false;
            yield return Teleport(Body(Pad(4f, -2.4f)), 180f);
            yield return FreshPlayer();
            e.enabled = true;
            int parries = _movement.BlockState.Parries;
            bool guarded = false;
            for (float t = 0f; t < 8f && !guarded; t += 0.01f)
            {
                if (e.StateMachine.CurrentState == e.AttackState && e.AttackState.Attack != null &&
                    e.AttackState.Progress >= e.AttackState.Attack.activeStart - 0.08f)
                {
                    Buttons(left: true, right: true);
                    guarded = true;
                }
                yield return 0.01f;
            }
            for (float t = 0f; t < 0.6f && _movement.BlockState.Parries == parries; t += 0.01f) yield return 0.01f;
            bool parried = _movement.BlockState.Parries == parries + 1;
            Check(guarded && parried, $"Ratón: los dos botones justo antes del corte lo paran (paradas {_movement.BlockState.Parries - parries})");

            int enemyHp = e.Health.CurrentHealth;
            Buttons();
            yield return 0.03f;
            Buttons(left: true);
            yield return 0.06f;
            Buttons();
            bool counter = _movement.LightAttackState.Counter && Current == _movement.LightAttackState;
            for (float t = 0f; t < 0.8f && e.Health.CurrentHealth == enemyHp; t += 0.01f) yield return 0.01f;
            Check(parried && counter && e.Health.CurrentHealth < enemyHp,
                  $"Ratón: tras la parada, soltar los dos y clic izquierdo da el contraataque ({enemyHp - e.Health.CurrentHealth} de daño)");
            yield return ClearEnemies();
            yield return FreshPlayer();
        }

        /// <summary>With the cursor free (after the pause), the click only captures it.</summary>
        private static IEnumerator MouseCursorClick()
        {
            yield return FaceDummy(1.0f);
            Cursor.lockState = CursorLockMode.None;
            yield return 0.1f;
            Buttons(left: true);
            bool attacked = false;
            for (float t = 0f; t < 0.3f; t += 0.02f)
            {
                yield return 0.02f;
                attacked |= Current is PlayerAttackState;
            }
            Buttons();
            Check(!attacked, $"Ratón: con el cursor libre el clic no ataca ({Current?.GetType().Name})");
            Cursor.lockState = CursorLockMode.Locked;
            yield return 1.6f;
            yield return FreshPlayer();
        }

        /// <summary>Closing the pause with both buttons down neither strikes nor leaves the guard stuck.</summary>
        private static IEnumerator MousePause()
        {
            yield return FaceDummy(1.0f);
            GamePause.Pause();
            yield return null;
            Buttons(left: true, right: true);
            yield return null;
            GamePause.Resume();
            Cursor.lockState = CursorLockMode.Locked;
            yield return 0.3f;
            Buttons();
            bool attacked = false, guarding = false;
            for (float t = 0f; t < 0.5f; t += 0.02f)
            {
                yield return 0.02f;
                attacked |= Current is PlayerAttackState;
                guarding = Current == _movement.BlockState;
            }
            Check(!attacked && !guarding, $"Ratón: cerrar la pausa con los dos botones pulsados no golpea ni deja la guardia pegada ({Current?.GetType().Name})");
            yield return FreshPlayer();
        }
    }
}
