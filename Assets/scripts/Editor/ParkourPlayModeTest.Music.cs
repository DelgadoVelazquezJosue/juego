using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Music and ambience (decision P52, GDD §23), run on Viaje: at a level's start the exploration music and the level's
    /// own ambience play; an enemy chasing the player brings the combat music in under 2 s and, with no enemy left on him,
    /// the exploration comes back; with a boss's arena closed the boss's music plays (the village, level 2, with its own
    /// ambience); the music follows the options' volume (AudioListener.volume) and in the pause it keeps playing at half
    /// volume. It ends at level 1's start.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator MusicSection()
        {
            StoryDirector director = StoryDirector.Instance;
            MusicDirector music = MusicDirector.Instance;
            if (!Check(director != null && music != null, "Música: Viaje tiene un director de música")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            Check(music.Exploration != null && music.Combat != null && music.Boss != null, "Música: las tres pistas (exploración, combate, jefe) están asignadas");
            Check(System.Array.TrueForAll(director.Chapters, c => c != null && c.Ambience != null),
                  $"Música: cada nivel declara su ambiente ({string.Join(", ", System.Array.ConvertAll(director.Chapters, c => c != null && c.Ambience != null ? c.Ambience.name : "null"))})");

            // Level 1's start: exploration and the fields' ambience
            yield return BeginAt(0);
            for (float t = 0f; t < 5f && music.Current != MusicDirector.Mood.Explore; t += 0.1f) yield return 0.1f;
            yield return 2f; // the crossfade (1.5 s) is over
            Check(music.Current == MusicDirector.Mood.Explore && music.PlayingMusic == music.Exploration && music.MusicPlaying,
                  $"Música: al empezar el nivel 1 suena la exploración ({music.Current}, {Name(music.PlayingMusic)})");
            Check(music.PlayingAmbience == director.Current.Ambience && music.AmbiencePlaying,
                  $"Música: suena el ambiente del nivel 1 ({Name(music.PlayingAmbience)}, se esperaba {Name(director.Current.Ambience)})");

            // An enemy goes for the player: combat in under 2 s
            Transform campos = GameObject.Find(CamposLevelBuilder.RootName)?.transform;
            Enemy chaser = null;
            foreach (Enemy e in Object.FindObjectsByType<Enemy>())
                if (!e.IsDead && campos != null && e.transform.IsChildOf(campos)) { chaser = e; break; }
            if (!Check(chaser != null, "Música: hay un enemigo vivo en los campos")) yield break;
            Vector3 front = chaser.transform.position + chaser.transform.forward * 7f;
            yield return Teleport(new Vector3(front.x, GroundY(front) + OriginAboveFeet, front.z), chaser.transform.eulerAngles.y + 180f);
            _playerHealth.ActivateIFrames(30f);
            chaser.Engage();
            float combatAt = -1f;
            for (float t = 0f; t < 3f && combatAt < 0f; t += 0.05f)
            {
                if (music.Current == MusicDirector.Mood.Combat) combatAt = t;
                yield return 0.05f;
            }
            Check(combatAt >= 0f && combatAt < 2f, $"Música: un enemigo que persigue al jugador trae la de combate en menos de 2 s ({combatAt:F2} s)");
            yield return 2f;
            Check(music.PlayingMusic == music.Combat && music.MusicPlaying, $"Música: suena la pista de combate ({Name(music.PlayingMusic)})");

            // No enemy on him: back to exploration
            float exploreAt = -1f;
            for (float t = 0f; t < 8f && exploreAt < 0f; t += 0.1f)
            {
                var engaged = new List<Enemy>();
                foreach (Enemy e in EnemyCoordinator.All) if (e != null && e.IsEngaged && !e.IsDead) engaged.Add(e);
                foreach (Enemy e in engaged) e.Health.InstantKill();
                if (engaged.Count == 0 && music.Current == MusicDirector.Mood.Explore) exploreAt = t;
                yield return 0.1f;
            }
            Check(exploreAt >= 0f, $"Música: sin enemigos encima vuelve la exploración ({music.Current}, a {exploreAt:F1} s)");
            _playerHealth.ActivateIFrames(0f);
            yield return 2f; // the crossfade back to exploration is over

            // The options' volume and the pause
            float volume = GameSettings.Volume;
            GameSettings.SetVolume(0.3f);
            Check(Mathf.Approximately(AudioListener.volume, 0.3f) && !music.IgnoresListenerVolume,
                  $"Música: la música sigue el volumen de las opciones ({AudioListener.volume:F2})");
            GameSettings.SetVolume(volume);
            float playing = music.MusicVolume;
            GamePause.Pause();
            yield return Realtime(2f);
            Check(music.MusicPlaying && Mathf.Abs(music.MusicVolume - playing * 0.5f) < 0.02f,
                  $"Música: en la pausa la música sigue a la mitad del volumen ({music.MusicVolume:F2} de {playing:F2})");
            GamePause.Resume();
            yield return Realtime(2f);
            Check(Mathf.Abs(music.MusicVolume - playing) < 0.02f, $"Música: al volver de la pausa recupera su volumen ({music.MusicVolume:F2})");

            // The village (level 2): its own ambience, and the leader's arena closed brings the boss's music
            for (float t = 0f; t < 30f && Narrator.Instance != null && Narrator.Instance.Busy; t += 0.1f) yield return 0.1f;
            yield return BeginAt(1);
            yield return 2f;
            Check(music.PlayingAmbience == director.Current.Ambience && director.Current.Ambience != director.Chapters[0].Ambience && music.AmbiencePlaying,
                  $"Música: el nivel 2 cambia al ambiente de la aldea ({Name(music.PlayingAmbience)})");
            Transform village = GameObject.Find(AldeaLevelBuilder.RootName)?.transform;
            BossArena arena = null;
            foreach (BossArena b in Object.FindObjectsByType<BossArena>()) if (village != null && b.transform.IsChildOf(village)) arena = b;
            if (!Check(arena != null && arena.Boss != null && !arena.Cleared, "Música: la arena del líder del clan está en la aldea, sin despejar")) yield break;
            foreach (Enemy e in Object.FindObjectsByType<Enemy>())
                if (e != arena.Boss && e.transform.IsChildOf(village)) e.gameObject.SetActive(false);
            OpenGates(true);   // P54: the guards set aside alive keep their gates shut, one across the way to the square
            Vector3 square = AldeaLevelBuilder.SquareCenter;
            yield return Teleport(new Vector3(0f, GroundY(square) + OriginAboveFeet, square.z - 9f), 0f);
            _playerHealth.ActivateIFrames(30f);
            Keys(Key.W);
            for (float t = 0f; t < 3f && !arena.Closed; t += 0.05f) yield return 0.05f;
            Keys();
            float bossAt = -1f;
            for (float t = 0f; t < 3f && bossAt < 0f && arena.Closed; t += 0.05f)
            {
                if (music.Current == MusicDirector.Mood.Boss) bossAt = t;
                yield return 0.05f;
            }
            Check(arena.Closed && bossAt >= 0f && bossAt < 2f, $"Música: con la arena cerrada suena la del jefe (cerrada {arena.Closed}, a {bossAt:F2} s; jugador en {_movement.transform.position}, {Current?.GetType().Name}, bloqueado {GamePause.CinematicLock}, dentro {arena.Inside(_movement.transform.position)})");
            yield return 2f;
            Check(music.PlayingMusic == music.Boss && music.MusicPlaying, $"Música: suena la pista del jefe ({Name(music.PlayingMusic)})");
            arena.Boss.Health.InstantKill();
            for (float t = 0f; t < 8f && music.Current != MusicDirector.Mood.Explore; t += 0.1f) yield return 0.1f;
            Check(music.Current == MusicDirector.Mood.Explore, $"Música: muerto el jefe vuelve la exploración ({music.Current})");
            _playerHealth.ActivateIFrames(0f);
            OpenGates(false);

            for (float t = 0f; t < 30f && Narrator.Instance != null && Narrator.Instance.Busy; t += 0.1f) yield return 0.1f;
            yield return BeginAt(0);
        }

        private static string Name(Object o) => o != null ? o.name : "null";
    }
}
