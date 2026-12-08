using System.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Chapter 1, El comienzo (P51, spec §5 and §6), on Viaje starting at chapter 1: the player appears in the dojo's
    /// hall (Cap1_Inicio) young, with the bokken; the five training prompts show one after the other and each goes
    /// away when its action is done (move, light attack on a dummy, heavy attack, block, dodge); the bokken's blow on
    /// a dummy takes 5 and sounds Golpe_Bokken; then T1 plays and ends with the adult, the autumn state and the
    /// katana; walking out of the gate loads the Bosque and begins chapter 2 where he walks (no jump); two lines never
    /// sound at once; and the render cost of a look over the courtyard (review images in Logs/Dojo). It ends with Reiniciar capítulo in chapter 2
    /// (the player at the forest's entrance, as the Forest section expects).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Chapter1Section()
        {
            StoryDirector director = StoryDirector.Instance;
            // P52: the journey plays the GDD's levels; Dorian's chapter 1 (the Dojo) only when a director has it
            if (director != null && !System.Array.Exists(director.Chapters, c => c != null && System.Array.IndexOf(c.Scenes, "Dojo") >= 0))
            {
                Debug.Log($"{Tag} INFO  Capítulo 1: el viaje no tiene el capítulo del dojo (P52, P51 en pausa); no se prueba");
                yield break;
            }
            if (!Check(director != null && director.Index == 0 && director.Current != null, $"Capítulo 1: el viaje empieza en el capítulo 1 ({director?.Index})")) yield break;
            ChapterData chapter = director.Current;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var weapons = _movement.GetComponent<WeaponHolder>();
            var age = _movement.GetComponent<PlayerAge>();
            var bokken = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.BokkenData);
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);

            // Two lines never at once, during the whole chapter
            int speaking = 0, overlap = 0;
            void Started(NarrationLine l) { if (++speaking > 1) overlap++; }
            void Ended(NarrationLine l) => speaking = Mathf.Max(0, speaking - 1);
            Narrator.Instance.LineStarted += Started;
            Narrator.Instance.LineEnded += Ended;

            ChapterStart start = ChapterStart.Find(DojoLevelBuilder.StartId);
            Check(start != null && SceneManager.GetSceneByName("Dojo").isLoaded && Flat(_movement.transform.position - start.transform.position).magnitude < 0.5f,
                  $"Capítulo 1: el jugador aparece en {DojoLevelBuilder.StartId} con el Dojo cargado ({_movement.transform.position})");
            Check(age.Current != null && age.Current == chapter.Age && weapons.CurrentWeapon == bokken,
                  $"Capítulo 1: empieza niño y con el bokken (edad {age.Current?.name}, arma {weapons.CurrentWeapon?.name})");

            DojoShots("primavera");
            var training = Object.FindAnyObjectByType<DojoTraining>();
            Transform root = GameObject.Find(DojoLevelBuilder.RootName)?.transform;
            TrainingDummy[] dummies = root != null ? root.GetComponentsInChildren<TrainingDummy>() : new TrainingDummy[0];
            if (!Check(training != null && dummies.Length == 4, $"Capítulo 1: el dojo tiene su entrenamiento y 4 muñecos ({dummies.Length})")) yield break;

            // The five prompts, in order, each done by its action
            string[] expected = DojoTraining.Prompts;
            bool[] shown = new bool[expected.Length];
            for (int i = 0; i < expected.Length; i++)
            {
                for (float t = 0f; t < 3f && !(TutorialPrompt.Visible && TutorialPrompt.Text == expected[i]); t += 0.1f) yield return 0.1f;
                shown[i] = TutorialPrompt.Visible && TutorialPrompt.Text == expected[i] && training.Step == i;
                if (i == 1 || i == 2) yield return FaceTrainingDummy(dummies[0]);
                switch (i)
                {
                    case 0:
                        Keys(Key.W);
                        yield return 1.5f;
                        Keys();
                        break;
                    case 1:
                        int hits = dummies[0].Hits;
                        int played = 0;
                        void OnCue(SoundCue cue, Vector3 at) { if (cue != null && cue.name == StorySetup.BokkenHitCueName) played++; }
                        AudioManager.CuePlayed += OnCue;
                        yield return Tap(Key.J);
                        yield return 1.2f;
                        AudioManager.CuePlayed -= OnCue;
                        Check(dummies[0].Hits == hits + 1 && dummies[0].LastDamage == bokken.LightAttackDamage && played == 1,
                              $"Capítulo 1: el bokken le resta {dummies[0].LastDamage} al muñeco y suena {StorySetup.BokkenHitCueName} ({played} veces)");
                        break;
                    case 2:
                        yield return Tap(Key.K);
                        yield return 1.6f;
                        break;
                    case 3:
                        Keys(Key.L);
                        yield return 0.6f;
                        Keys();
                        yield return 0.4f;
                        break;
                    case 4:
                        Keys(Key.A);
                        yield return 0.2f;
                        yield return Tap(Key.Q, Key.A);
                        Keys();
                        yield return 1f;
                        break;
                }
                yield return 0.2f;
                bool next = i + 1 < expected.Length ? TutorialPrompt.Text == expected[i + 1] || training.Step > i : !TutorialPrompt.Visible || TutorialPrompt.Text != expected[i];
                Check(shown[i] && training.Step > i && next, $"Capítulo 1: aviso {i + 1}, \"{expected[i]}\", aparece y se cumple (paso {training.Step}, aviso \"{TutorialPrompt.Text}\" visible {TutorialPrompt.Visible})");
            }

            // T1: the adult, autumn, Ishida's katana
            for (float t = 0f; t < 3f && StorySequence.Active == null; t += 0.1f) yield return 0.1f;
            bool played1 = StorySequence.Active != null;
            for (float t = 0f; t < 40f && StorySequence.Active != null; t += 0.2f) yield return 0.2f;
            EnvironmentState state = EnvironmentDirector.Instance != null ? EnvironmentDirector.Instance.Current : null;
            Check(played1 && StorySequence.Active == null && age.Current == null && state != null && state.Shows("Otono") && !state.Shows("Primavera") &&
                  weapons.CurrentWeapon == katana && !GamePause.CinematicLock && !TutorialPrompt.Visible,
                  $"Capítulo 1: T1 termina con el adulto, el otoño y la katana (secuencia {played1}, edad {age.Current?.name}, estado {state?.name}, arma {weapons.CurrentWeapon?.name}, bloqueo {GamePause.CinematicLock})");

            DojoShots("otono");

            // The cost of a look over the courtyard, with the autumn trees
            Transform courtyard = root.Find(DojoLevelBuilder.CourtyardName);
            if (Check(courtyard != null, "Capítulo 1: el dojo tiene su patio"))
            {
                Vector3 at = courtyard.position + new Vector3(-6f, 0f, -5f);
                yield return Teleport(new Vector3(at.x, DojoGround(at) + OriginAboveFeet, at.z), 40f);
                yield return 1f;
                Camera cam = Camera.main;
                FrameCost frame = ViewCost(cam); // the GPU's speed of the moment taken out (ViewCost)
                // What each part costs, paired (PartCost): the forest seen past the gate, the sun's shadows, the hall and the trees
                Debug.Log($"{Tag} INFO  Dojo, costo por parte: bosque {PartCost(cam, GameObject.Find(ForestLevelBuilder.RootName)):F2} ms, sombras del sol {ShadowCost(cam):F2} ms, " +
                          $"sala {PartCost(cam, root.Find(DojoLevelBuilder.HallName)?.gameObject):F2} ms, árboles {PartCost(cam, root.Find("Arboles")?.gameObject):F2} ms");
                Check(frame.Under(16f), $"Capítulo 1: el patio del dojo cabe en un cuadro de 60 fps en esta máquina ({frame} de render a 1920×1080)");
            }

            // T1b: out of the gate and down the path, chapter 2 begins where he walks
            Transform gate = root.Find(DojoLevelBuilder.GateName);
            if (Check(gate != null && gate.GetComponent<StoryTrigger>() != null, "Capítulo 1: la puerta del dojo dispara T1b"))
            {
                Vector3 inside = gate.position - Vector3.forward * 4f;
                yield return Teleport(new Vector3(inside.x, DojoGround(inside) + OriginAboveFeet, inside.z), 0f);
                Vector3 last = _movement.transform.position;
                float jump = 0f;
                Keys(Key.W);
                for (float t = 0f; t < 20f && !(director.Index == 1 && SceneManager.GetSceneByName("Bosque").isLoaded); t += 0.05f)
                {
                    yield return 0.05f;
                    jump = Mathf.Max(jump, Flat(_movement.transform.position - last).magnitude);
                    last = _movement.transform.position;
                }
                Keys();
                Check(director.Index == 1 && SceneManager.GetSceneByName("Bosque").isLoaded && jump < 1f,
                      $"Capítulo 1: al salir por la puerta se carga el Bosque y empieza el capítulo 2 sin mover al jugador (capítulo {director.Index + 1}, mayor paso {jump:F2} m)");
                // The path leads into the forest: down to its entrance without falling
                Vector3 pathEnd = new Vector3(0f, 0f, -ForestLevelBuilder.HalfDepth + 3f);
                yield return Teleport(new Vector3(0f, DojoGround(gate.position + Vector3.forward * 3f) + OriginAboveFeet, gate.position.z + 3f), 0f);
                Keys(Key.W);
                for (float t = 0f; t < 15f && _movement.transform.position.z < pathEnd.z; t += 0.1f) yield return 0.1f;
                Keys();
                Check(_movement.transform.position.z >= pathEnd.z && _movement.IsGrounded && !_playerHealth.IsDead,
                      $"Capítulo 1: el sendero baja del dojo a la entrada del bosque sin caer ({_movement.transform.position})");
            }

            yield return 1f;
            Narrator.Instance.LineStarted -= Started;
            Narrator.Instance.LineEnded -= Ended;
            Check(overlap == 0, $"Capítulo 1: nunca suenan dos líneas a la vez ({overlap} solapes)");
            director.RestartChapter();
            yield return 1f;
        }

        /// <summary>Review images of the dojo in Logs/Dojo: the hall inside, the courtyard from the hall, the dojo from the gate and from the path.</summary>
        private static void DojoShots(string season)
        {
            float y = DojoLevelBuilder.Terrace;
            ReviewShots("Dojo", new (string, Vector3, Vector3)[]
            {
                ($"1_sala_{season}", new Vector3(-0.5f, y + 1.5f, -109f), new Vector3(-0.5f, y + 1.2f, -118f)),
                ($"2_patio_{season}", new Vector3(-0.5f, y + 1.7f, -110f), new Vector3(0f, y + 1f, -96f)),
                ($"3_dojo_{season}", new Vector3(4f, y + 2.5f, -93.5f), new Vector3(-1f, y + 1f, -110f)),
                ($"4_sendero_{season}", new Vector3(3f, 3f, -70f), new Vector3(0f, y + 1.5f, -96f)),
            });
        }

        /// <summary>Stands the player 1.4 m in front of <paramref name="dummy"/>, facing it.</summary>
        private static IEnumerator FaceTrainingDummy(TrainingDummy dummy)
        {
            Vector3 d = dummy.transform.position;
            Vector3 at = d + dummy.transform.forward * 1.4f; // in front of its face
            Vector3 to = d - at;
            yield return Teleport(new Vector3(at.x, DojoGround(at) + OriginAboveFeet, at.z), Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            yield return 0.3f;
        }

        /// <summary>The floor under <paramref name="p"/> from just above the player's head (the hall has a roof).</summary>
        private static float DojoGround(Vector3 p)
        {
            float from = Mathf.Max(p.y, _movement.transform.position.y) + 6f;
            return Physics.Raycast(new Vector3(p.x, from, p.z), Vector3.down, out RaycastHit hit, 30f, LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore)
                ? hit.point.y : p.y;
        }
    }
}
