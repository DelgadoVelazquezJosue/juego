using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The gamepad (GDD §14, 2026-11-19), with a virtual one on the test pad: the left stick moves and LT sprints,
    /// A jumps, X and Y attack, LB guards, RB dodges, the right stick turns the camera and Start pauses (A on "Continuar" resumes). The prompts
    /// name the gamepad's buttons while it is in use and the keyboard's again after a key.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static Gamepad _pad;

        /// <summary>Sets the virtual gamepad (everything released by default).</summary>
        private static void PadState(GamepadButton[] buttons = null, Vector2 left = default, Vector2 right = default, float lt = 0f)
        {
            var state = new GamepadState { leftStick = left, rightStick = right, leftTrigger = lt };
            if (buttons != null) foreach (GamepadButton b in buttons) state = state.WithButton(b);
            InputSystem.QueueStateEvent(_pad, state);
        }

        private static IEnumerator PadPress(GamepadButton button, float seconds = 0.06f)
        {
            PadState(new[] { button });
            yield return seconds;
            PadState();
        }

        private static IEnumerator GamepadSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            if (_dummy == null) FindDummy();
            if (!Check(_dummy != null, "Gamepad: está el muñeco de la pista de pruebas")) yield break;
            _pad = InputSystem.AddDevice<Gamepad>();
            _pad.MakeCurrent();
            PadState();
            yield return FreshPlayer();

            // The left stick moves; with LT held it sprints
            yield return Teleport(Corridor(-20f), 180f);
            yield return FreshPlayer();
            Vector3 from = _movement.transform.position;
            PadState(left: new Vector2(0f, 1f));
            yield return 1.2f;
            float walked = Vector3.Distance(from, _movement.transform.position);
            bool sprinted = false;
            PadState(left: new Vector2(0f, 1f), lt: 1f);
            for (float t = 0f; t < 1f; t += 0.05f)
            {
                yield return 0.05f;
                sprinted |= _movement.IsSprint;
            }
            PadState();
            Check(walked > 1.5f, $"Gamepad: el stick izquierdo mueve al jugador ({walked:F2} m en 1.2 s)");
            Check(sprinted, "Gamepad: LT con el stick esprinta");
            Check(InputDevices.UsingGamepad, "Gamepad: el juego sabe que se usa el mando");
            yield return 1.5f;

            // A jumps
            Visited.Clear();
            yield return PadPress(GamepadButton.South);
            yield return 0.4f;
            Check(Visited.Contains(_movement.JumpState), $"Gamepad: A salta (estados: {VisitedNames()})");
            yield return 1.5f;

            // X light, Y heavy (the kick), in front of the dummy
            var hit = new bool[1];
            yield return FaceDummy(1.0f);
            PadState(new[] { GamepadButton.West });
            yield return Within(0.05f, () => Current == _movement.LightAttackState, hit);
            PadState();
            Check(hit[0], $"Gamepad: X da el ataque ligero ({Current?.GetType().Name})");
            yield return 1.6f;
            yield return FaceDummy(1.0f);
            PadState(new[] { GamepadButton.North });
            yield return Within(0.05f, () => Current == _movement.HeavyAttackState, hit);
            PadState();
            Check(hit[0], $"Gamepad: Y da el ataque fuerte ({Current?.GetType().Name})");
            yield return 1.8f;

            // LB held guards; RB dodges
            yield return FaceDummy(1.0f);
            PadState(new[] { GamepadButton.LeftShoulder });
            yield return 0.4f;
            Check(Current == _movement.BlockState, $"Gamepad: LB mantenido bloquea ({Current?.GetType().Name})");
            PadState();
            yield return 0.6f;
            Visited.Clear();
            yield return PadPress(GamepadButton.RightShoulder);
            yield return 0.3f;
            Check(Visited.Contains(_movement.DodgeState), $"Gamepad: RB esquiva (estados: {VisitedNames()})");
            yield return 1.5f;
            yield return FreshPlayer();

            // The right stick turns the camera
            var cam = Object.FindAnyObjectByType<CameraFollow>();
            if (Check(cam != null, "Gamepad: está la cámara"))
            {
                float yaw = cam.Yaw;
                PadState(right: new Vector2(1f, 0f));
                yield return 0.5f;
                PadState();
                float turned = Mathf.Abs(Mathf.DeltaAngle(yaw, cam.Yaw));
                Check(turned > 20f, $"Gamepad: el stick derecho gira la cámara ({turned:F0}° en 0.5 s)");
            }

            // The prompts follow the device
            TutorialPrompt.Show("[VAULT] Corre con SHIFT y pulsa ESPACIO; J golpea y E recoge");
            const string padText = "[VAULT] Corre con LT y pulsa A; X golpea y B recoge";
            Check(TutorialPrompt.Shown == padText && TutorialPrompt.Text.Contains("ESPACIO"),
                  $"Gamepad: el aviso nombra los botones del mando (\"{TutorialPrompt.Shown}\")");
            Check(InputDevices.ForDevice("A/D para avanzar colgado") == "Stick izquierdo para avanzar colgado",
                  $"Gamepad: A/D pasa a ser el stick (\"{InputDevices.ForDevice("A/D para avanzar colgado")}\")");
            Keys(Key.W);
            yield return 0.1f;
            Keys();
            Check(!InputDevices.UsingGamepad && TutorialPrompt.Shown.Contains("ESPACIO"),
                  $"Gamepad: tras una tecla el aviso vuelve al teclado (\"{TutorialPrompt.Shown}\")");
            TutorialPrompt.Hide();

            // Start pauses (the pause menu's own) and A on "Continuar" resumes without jumping
            if (Object.FindAnyObjectByType<PauseMenu>() != null)
            {
                // Real-time waits: the pause stops the game's clock
                PadState(new[] { GamepadButton.Start });
                yield return Realtime(0.1f);
                PadState();
                yield return Realtime(0.2f);
                bool paused = GamePause.IsPaused;
                // A on "Continuar" (selected when the pause opens) resumes, and held it must not jump
                Visited.Clear();
                PadState(new[] { GamepadButton.South });
                yield return Realtime(0.2f);
                bool resumed = !GamePause.IsPaused;
                if (!resumed) GamePause.Resume(); // the game's clock must run for the waits below
                PadState(new[] { GamepadButton.South });
                yield return 0.5f;
                PadState();
                Check(paused && resumed, $"Gamepad: Start pausa y A en Continuar reanuda (pausado {paused}, reanudado {resumed})");
                Check(!Visited.Contains(_movement.JumpState), $"Gamepad: A mantenida al reanudar no salta (estados: {VisitedNames()})");
                yield return 0.5f;
            }

            PadState();
            yield return 0.1f;
            InputSystem.RemoveDevice(_pad);
            _pad = null;
            _keyboard.MakeCurrent();
            yield return FreshPlayer();
        }
    }
}
