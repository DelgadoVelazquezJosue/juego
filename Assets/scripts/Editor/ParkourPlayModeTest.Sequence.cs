using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The story sequences and camera shots (P51, spec §6 and §9), on Viaje: a test sequence Lock → Shot (2 s) → Age
    /// (child) → Wait (0.5 s) → Age (adult) → EndShot (1 s) → Unlock holds the player still while W is held, takes the
    /// camera to the shot and brings it back behind the player without a jump (never over 1 m in a frame); a 1 s pause
    /// in the middle makes it 1 s longer; the player cannot die during a sequence (health stays at 1 or more); and
    /// Reiniciar capítulo in the middle stops it: no lock, no shot, no narration.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator SequenceSection()
        {
            var camera = Object.FindAnyObjectByType<CameraFollow>();
            if (!Check(camera != null && StoryDirector.Instance != null, "Secuencia: hay cámara y director")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var made = new List<Object>();
            var child = ScriptableObject.CreateInstance<AgeProfile>();
            child.Tint = new Color(0.5f, 0.5f, 0.5f);
            made.Add(child);

            Vector3 body = _movement.transform.position;
            Vector3 shotAt = body + new Vector3(4f, 2.5f, 4f);
            StorySequence sequence = TestSequence(shotAt, body + Vector3.up * 1.4f, child, null);

            // Played: the player held, the camera at the shot, and back behind him without a jump
            Vector3 from = _movement.transform.position;
            double t0 = EditorTime();
            sequence.Begin();
            Keys(Key.W);
            float nearest = float.MaxValue, step = 0f;
            Vector3 last = camera.transform.position;
            while (sequence.Playing && EditorTime() < t0 + 10d)
            {
                yield return null;
                nearest = Mathf.Min(nearest, Vector3.Distance(camera.transform.position, shotAt));
                step = Mathf.Max(step, Vector3.Distance(camera.transform.position, last));
                last = camera.transform.position;
            }
            double plain = EditorTime() - t0;
            float held = Flat(_movement.transform.position - from).magnitude;
            Keys();
            Check(held < 0.1f && nearest <= 0.2f, $"Secuencia: W no mueve al jugador ({held:F2} m) y la cámara llega al plano (a {nearest:F2} m)");
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                step = Mathf.Max(step, Vector3.Distance(camera.transform.position, last));
                last = camera.transform.position;
            }
            Check(!camera.InShot && !GamePause.CinematicLock && step <= 1f && Vector3.Distance(camera.transform.position, camera.FollowPosition) < 0.3f,
                  $"Secuencia: al terminar la cámara vuelve detrás del jugador sin saltos (máximo {step:F2} m por cuadro, plano {camera.InShot})");

            // A pause of 1 s in the middle: 1 s longer
            yield return 0.5f;
            t0 = EditorTime();
            sequence.Begin();
            yield return 1f;
            GamePause.Pause();
            yield return Realtime(1f);
            GamePause.Resume();
            while (sequence.Playing && EditorTime() < t0 + 10d) yield return null;
            double paused = EditorTime() - t0;
            Check(Mathf.Abs((float)(paused - plain) - 1f) < 0.25f, $"Secuencia: una pausa de 1 s la alarga 1 s ({plain:F2} s sin pausa, {paused:F2} s con ella)");

            // No death during a sequence
            yield return 0.5f;
            sequence.Begin();
            yield return 0.5f;
            _playerHealth.TakeDamage(999, _movement.transform.position);
            yield return 0.2f;
            Check(_playerHealth.CurrentHealth >= 1 && !_playerHealth.IsDead, $"Secuencia: un golpe mortal durante la secuencia deja al jugador con vida ({_playerHealth.CurrentHealth})");
            while (sequence.Playing) yield return 0.1f;
            Check(_playerHealth.Floor == 0, $"Secuencia: al terminar el jugador vuelve a poder morir (suelo de vida {_playerHealth.Floor})");
            _playerHealth.Revive();

            // Reiniciar capítulo in the middle stops it
            NarrationLine line = TestLine("Secuencia", NarrationPriority.Story, made);
            Object.Destroy(sequence.gameObject);
            yield return null;
            // Level 1's entry lines (P52) may still be speaking: wait for the narrator to be free so this line plays
            for (float t = 0f; t < 20f && Narrator.Instance != null && Narrator.Instance.Busy; t += 0.1f) yield return 0.1f;
            sequence = TestSequence(shotAt, body + Vector3.up * 1.4f, child, line);
            sequence.Begin();
            yield return 1f;
            bool speaking = Narrator.Instance != null && Narrator.Instance.Current == line;
            StoryDirector.Instance.RestartChapter();
            yield return 0.1f;
            Check(speaking && !sequence.Playing && StorySequence.Active == null && !GamePause.CinematicLock && !camera.InShot &&
                  Narrator.Instance.Current == null && _movement.GetComponent<PlayerAge>().Current == StoryDirector.Instance.Current.Age,
                  $"Secuencia: Reiniciar capítulo la detiene (hablaba {speaking}, en curso {sequence.Playing}, bloqueo {GamePause.CinematicLock}, plano {camera.InShot}, narración {Narrator.Instance.Current?.Id})");

            Object.Destroy(sequence.gameObject);
            yield return 0.5f;
            foreach (Object o in made) Object.Destroy(o);
        }

        private static StorySequence TestSequence(Vector3 shotAt, Vector3 lookAt, AgeProfile child, NarrationLine line)
        {
            var steps = new List<StorySequence.Step>
            {
                new StorySequence.Step { Kind = StorySequence.StepKind.Lock },
            };
            if (line != null) steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.Say, Line = line });
            steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.Shot, Seconds = 2f, Position = shotAt, LookAt = lookAt });
            steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.Age, Age = child });
            steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.Wait, Seconds = 0.5f });
            steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.Age, Age = null });
            steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.EndShot, Seconds = 1f });
            steps.Add(new StorySequence.Step { Kind = StorySequence.StepKind.Unlock });
            var go = new GameObject("SecuenciaDePrueba");
            var sequence = go.AddComponent<StorySequence>();
            sequence.Steps = steps.ToArray();
            return sequence;
        }
    }
}
