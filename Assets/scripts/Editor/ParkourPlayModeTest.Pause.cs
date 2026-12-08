using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The pause (decision P45), on GamePause directly (the menu that drives it has its own section, Menus):
    /// the world stops (time, characters, audio) while keys keep arriving, nothing pressed during the pause
    /// reaches the player, the key that resumes does not jump or strike, an action paused halfway (a vault, a
    /// hit stop) ends as it would have, the cursor is free while paused, and nothing reloads. Waits here are in
    /// real seconds (Realtime): Time.time stops with the pause.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Pause()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            yield return FreshPlayer();
            Player before = Player.Instance;
            GamePause.ResetForSceneLoad();

            // Holding W: the pause freezes the body, the enemies, the clock and the audio
            yield return Teleport(Corridor(-20f), 180f);
            var enemies = new List<(Transform t, Vector3 at)>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>()) enemies.Add((e.transform, e.transform.position));
            Keys(Key.W);
            yield return 0.4f;
            GamePause.Pause();
            Vector3 at = _movement.transform.position;
            float clock = Time.time;
            yield return Realtime(1f);
            float moved = (_movement.transform.position - at).magnitude;
            float enemyMoved = 0f;
            foreach ((Transform t, Vector3 p) in enemies) if (t != null) enemyMoved = Mathf.Max(enemyMoved, (t.position - p).magnitude);
            Check(GamePause.IsPaused && Time.timeScale == 0f && AudioListener.pause && Time.time == clock,
                  $"Pausa: el tiempo y el audio se detienen (escala {Time.timeScale}, audio en pausa {AudioListener.pause})");
            Check(moved < 0.01f, $"Pausa: con W mantenida el jugador no se mueve ({moved * 100f:F1} cm en 1 s real)");
            Check(enemyMoved < 0.01f, $"Pausa: los enemigos no se mueven ({enemyMoved * 100f:F1} cm)");
            Check(Cursor.lockState == CursorLockMode.None && Cursor.visible, $"Pausa: el cursor queda libre y visible ({Cursor.lockState}, {Cursor.visible})");

            // J and K pressed while paused never reach the player, not even on resuming
            Keys(Key.J);
            yield return Realtime(0.1f);
            Keys(Key.K);
            yield return Realtime(0.1f);
            Keys();
            yield return Realtime(0.1f);
            Visited.Clear();
            GamePause.Resume();
            yield return 0.8f;
            Check(!Visited.Contains(_movement.LightAttackState) && !Visited.Contains(_movement.HeavyAttackState),
                  $"Pausa: J y K pulsadas con el juego en pausa no atacan al reanudar (estados: {VisitedNames()})");
            // In batch mode there is no focused game view: Unity ignores the lock request and CameraFollow shows the
            // cursor of an unlocked view, so the cursor is only checked from the menu (in the Editor) or by hand
            bool cursorBack = Application.isBatchMode || (Cursor.lockState == CursorLockMode.Locked && !Cursor.visible);
            Check(!GamePause.IsPaused && Time.timeScale == 1f && !AudioListener.pause && cursorBack,
                  $"Reanudar: tiempo, audio y cursor vuelven ({Time.timeScale}, audio en pausa {AudioListener.pause}, {Cursor.lockState}, visible {Cursor.visible})");

            // Resuming with Space still down (the key that confirmed "Continuar") does not jump
            GamePause.Pause();
            Keys(Key.Space);
            yield return Realtime(0.2f);
            Visited.Clear();
            GamePause.Resume();
            yield return 0.5f;
            Keys();
            yield return 0.4f;
            Check(!Visited.Contains(_movement.JumpState), $"Reanudar con Espacio aún pulsada no salta (estados: {VisitedNames()})");

            // A vault paused halfway ends as it would have
            float x = ParkourTestCircuitBuilder.LowVaultX, front = ParkourTestCircuitBuilder.VaultFront;
            yield return Teleport(new Vector3(x, Floor + OriginAboveFeet, front + 4.5f));
            Visited.Clear();
            Keys(Key.W);
            for (float t = 0f; t < 3f && _movement.transform.position.z - front > 2.2f; t += 0.02f) yield return 0.02f;
            yield return Tap(Key.Space, Key.W);
            for (float t = 0f; t < 2f && Current != _movement.VaultState; t += 0.02f) yield return 0.02f;
            yield return 0.15f;
            bool inVault = Current == _movement.VaultState;
            GamePause.Pause();
            Keys();
            Vector3 frozenAt = _movement.transform.position;
            yield return Realtime(0.8f);
            bool held = Current == _movement.VaultState && (_movement.transform.position - frozenAt).magnitude < 0.01f;
            GamePause.Resume();
            for (float t = 0f; t < 4f && !(_movement.IsGrounded && (Current == _movement.IdleState || Current == _movement.RunState)); t += 0.02f) yield return 0.02f;
            bool ended = _movement.IsGrounded && (Current == _movement.IdleState || Current == _movement.RunState) && _movement.transform.position.z < front - 0.4f;
            Check(inVault && held && ended, $"Un vault pausado a la mitad se queda quieto y al reanudar termina al otro lado (en vault {inVault}, quieto {held}, terminó {ended}, z {_movement.transform.position.z:F2})");

            // A blow paused during its hit stop lands once and the attack ends
            if (_dummy == null) _dummy = Object.FindAnyObjectByType<TrainingDummy>();
            if (_dummy != null)
            {
                yield return FaceDummy(1.0f);
                int hits0 = _dummy.Hits;
                yield return Tap(Key.J);
                for (float t = 0f; t < 1f && !(_playerAnimator != null && _playerAnimator.IsHitStopped); t += 0.005f) yield return 0.005f;
                bool stopped = _playerAnimator != null && _playerAnimator.IsHitStopped;
                GamePause.Pause();
                yield return Realtime(0.6f);
                GamePause.Resume();
                for (float t = 0f; t < 2f && Current != _movement.IdleState; t += 0.02f) yield return 0.02f;
                Check(stopped && _dummy.Hits - hits0 == 1 && Current == _movement.IdleState,
                      $"Un golpe pausado en su hit stop conecta una vez y el ataque termina (hit stop {stopped}, golpes {_dummy.Hits - hits0}, estado {Current.GetType().Name})");
                yield return SettleDummy();
            }

            Check(Player.Instance == before && before != null, "Pausar y reanudar no recarga la escena (el mismo Player)");
            GamePause.ResetForSceneLoad();
            yield return 0.3f;
        }
    }
}
