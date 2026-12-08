using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The narration (P51, spec §7): one line at a time, the story lines in order with their silences, the optional
    /// ones dropped while something plays, the subtitles showing the line in course and nothing in the silences, and
    /// a pause stopping the line where it was. Runs on any scene: it brings its own Narrator and Subtitles if the
    /// scene has none, and removes them afterwards.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator NarrationSection()
        {
            var made = new List<Object>();
            NarrationLine a = TestLine("Prueba_A", NarrationPriority.Story, made);
            NarrationLine b = TestLine("Prueba_B", NarrationPriority.Story, made);
            NarrationLine c = TestLine("Prueba_C", NarrationPriority.Story, made);
            NarrationLine optional = TestLine("Prueba_Opcional", NarrationPriority.Optional, made);

            // The queue alone, on a clock of its own
            var queue = new NarrationQueue();
            queue.Enqueue(a);
            queue.Enqueue(b);
            float startA = -1f, startB = -1f;
            bool optionalTaken = true;
            for (float now = 0f; now < 5f; now += 0.01f)
            {
                NarrationLine started = queue.Tick(now);
                if (started == a) { startA = now; optionalTaken = queue.Enqueue(optional); }
                if (started == b) startB = now;
            }
            float gap = startB - startA;
            Check(startA >= 0f && Mathf.Abs(gap - (1f + 0.6f + 0.3f)) < 0.02f,
                  $"Narración: la segunda línea de historia empieza {gap:F2} s después de la primera (1 + 0.6 + 0.3)");
            Check(!optionalTaken, "Narración: una línea opcional se descarta mientras suena otra");
            queue.Enqueue(c);
            queue.Clear();
            Check(!queue.Busy && queue.Current == null, "Narración: Clear deja la cola vacía");

            // The narrator and the subtitles in the game
            Narrator narrator = Narrator.Instance;
            if (narrator == null)
            {
                narrator = new GameObject("Narrador (prueba)").AddComponent<Narrator>();
                made.Add(narrator.gameObject);
            }
            Subtitles subtitles = Object.FindAnyObjectByType<Subtitles>();
            if (subtitles == null)
            {
                subtitles = new GameObject("Subtitulos (prueba)").AddComponent<Subtitles>();
                made.Add(subtitles.gameObject);
            }
            yield return null;
            // On Viaje the level's title and entry (P52) may still be playing: the test's lines must not queue behind them
            for (float t = 0f; t < 40f && narrator.Busy; t += 0.1f) yield return 0.1f;

            int open = 0, overlaps = 0, ended = 0, wrongText = 0;
            NarrationLine playing = null;
            System.Action<NarrationLine> onStart = l => { if (open > 0) overlaps++; open++; playing = l; };
            System.Action<NarrationLine> onEnd = l => { open--; ended++; playing = null; };
            narrator.LineStarted += onStart;
            narrator.LineEnded += onEnd;
            Narrator.Say(a);
            Narrator.Say(b);
            Narrator.Say(c);
            bool silentSeen = false;
            for (float t = 0f; t < 8f && ended < 3; t += 0.05f)
            {
                yield return 0.05f;
                if (playing != null && subtitles.Shown != playing.Spanish) wrongText++;
                if (playing == null && ended > 0)
                {
                    silentSeen = true;
                    if (!string.IsNullOrEmpty(subtitles.Shown)) wrongText++;
                }
            }
            Check(ended == 3 && overlaps == 0, $"Narración: tres Say seguidos suenan uno tras otro ({ended} terminadas, {overlaps} solapadas)");
            Check(silentSeen && wrongText == 0, $"Narración: los subtítulos muestran la línea en curso y nada en el silencio ({wrongText} muestras distintas)");

            // A pause of 2 s in the middle of a line: the line ends 2 s later
            double realStart = -1d, realEnd = -1d;
            System.Action<NarrationLine> startClock = l => realStart = EditorApplication.timeSinceStartup;
            System.Action<NarrationLine> endClock = l => realEnd = EditorApplication.timeSinceStartup;
            narrator.LineStarted += startClock;
            narrator.LineEnded += endClock;
            Narrator.Say(a);
            for (float t = 0f; t < 2f && realStart < 0d; t += 0.02f) yield return 0.02f;
            yield return Realtime(0.4f);
            GamePause.Pause();
            yield return Realtime(2f);
            GamePause.Resume();
            for (float t = 0f; t < 4f && realEnd < 0d; t += 0.02f) yield return 0.02f;
            double took = realEnd - realStart;
            Check(realStart > 0d && realEnd > 0d && System.Math.Abs(took - (a.Duration + 2f)) < 0.1d,
                  $"Narración: con 2 s de pausa la línea de {a.Duration:F1} s termina a los {took:F2} s ({a.Duration + 2f:F1} ± 0.1)");

            // The parchment (P53): the paper comes in under a line, with the text in Ink, and goes in the silence; a long
            // line fits inside it, and the paper stays inside the screen
            NarrationLine longLine = TestLine("Prueba_Larga", NarrationPriority.Story, made);
            longLine.Spanish = "Sobreviví a la emboscada en los campos del norte. Mi propio clan me traicionó y el Comandante, " +
                               "que fue mi maestro desde niño, me dio por muerto entre los cuerpos de mis hermanos de armas.";
            Narrator.Say(longLine);
            float paperIn = -1f;
            for (float t = 0f; t < 3f && paperIn < 0f; t += 0.02f)
            {
                if (subtitles.Shown == longLine.Spanish && subtitles.BackgroundAlpha >= 0.99f) paperIn = t;
                yield return 0.02f;
            }
            Check(paperIn >= 0f && subtitles.Background != null && subtitles.Background.sprite != null,
                  $"Narración: el pergamino aparece bajo la línea ({paperIn:F2} s, sprite {subtitles.Background?.sprite?.name})");
            Check(subtitles.TextColor == MenuPalette.Ink, $"Narración: el texto va en Ink sobre el papel ({subtitles.TextColor})");
            Check(subtitles.TextFits, $"Narración: una línea de {longLine.Spanish.Length} caracteres cabe en el pergamino");
            Check(subtitles.InsideScreen, "Narración: el pergamino queda dentro de la pantalla");
            CaptureUi(subtitles.GetComponent<Canvas>(), "Logs/Pergamino.png");
            for (float t = 0f; t < 4f && subtitles.Shown != ""; t += 0.05f) yield return 0.05f;
            yield return 0.4f;
            Check(subtitles.BackgroundAlpha <= 0.01f, $"Narración: en el silencio el pergamino se va ({subtitles.BackgroundAlpha:F2})");

            narrator.LineStarted -= onStart;
            narrator.LineEnded -= onEnd;
            narrator.LineStarted -= startClock;
            narrator.LineEnded -= endClock;
            narrator.StopAll(0f);
            yield return 0.3f;
            foreach (Object o in made)
                if (o != null) Object.Destroy(o);
            yield return null;
        }

        /// <summary>A line with a clip of 1 s of silence (AudioClip.Create) and the default silences.</summary>
        private static NarrationLine TestLine(string id, NarrationPriority priority, List<Object> made)
        {
            var line = ScriptableObject.CreateInstance<NarrationLine>();
            line.Id = id;
            line.Japanese = "テスト";
            line.Spanish = "Línea de prueba " + id;
            line.Priority = priority;
            line.Clip = AudioClip.Create(id, 24000, 1, 24000, false);
            made.Add(line);
            made.Add(line.Clip);
            return line;
        }
    }
}
