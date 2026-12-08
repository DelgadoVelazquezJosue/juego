using System.Collections;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The sky and the light of level 1 (2026-11-16), run on Viaje: the sky is the game's own (WarriorWoke/Cielo, not
    /// Unity's procedural one), each EnvironmentState sets its cloud cover, and a view of the sky shows clouds (it is not
    /// a smooth gradient). Review images in Logs/Cielo: the courtyard, the street, the roofs, the fields, the forest and
    /// the sky away from the sun.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string SkyShader = "WarriorWoke/Cielo";

        private static IEnumerator SkySection()
        {
            yield return BeginAt(0); // the level's state, at its start
            yield return 1f;
            EnvironmentDirector director = EnvironmentDirector.Instance;
            Material sky = RenderSettings.skybox;
            Check(sky != null && sky.shader != null && sky.shader.name == SkyShader,
                  $"Cielo: el nivel usa el cielo propio {SkyShader} ({(sky != null && sky.shader != null ? sky.shader.name : "ninguno")})");

            // Each state sets its clouds
            if (Check(director != null && director.Current != null, "Cielo: el director de ambiente tiene el estado del nivel"))
            {
                EnvironmentState level = director.Current;
                EnvironmentState cloudy = Object.Instantiate(level);
                cloudy.CloudCover = 0.8f;
                director.Apply(cloudy, 0f);
                yield return null;
                float cover = sky != null && sky.HasProperty("_CloudCover") ? sky.GetFloat("_CloudCover") : -1f;
                Check(Mathf.Abs(cover - 0.8f) < 0.01f, $"Cielo: el estado pone la nubosidad del cielo ({cover:F2}, se esperaba 0.80)");
                director.Apply(level, 0f);
                Object.Destroy(cloudy);
                yield return null;
            }

            // A view of the sky is not a smooth gradient: it has clouds (the mean change of brightness between neighbouring
            // columns in its upper part; Unity's procedural sky changes only from top to bottom)
            Camera cam = Camera.main;
            if (Check(cam != null, "Cielo: hay cámara"))
            {
                // (since 2026-11-20 level 1 starts at night) the sky's checks are taken under a day state, and the range's
                // outline under a clear one (low night clouds were counted as a range); the level's state comes back after
                EnvironmentState levelSky = director != null ? director.Current : null;
                var dayState = UnityEditor.AssetDatabase.LoadAssetAtPath<EnvironmentState>("Assets/Data/Campaign/Aldea_Dia.asset");
                EnvironmentState clear = dayState != null ? Object.Instantiate(dayState) : null;
                if (clear != null) clear.CloudCover = 0f;
                if (director != null && dayState != null) director.Apply(dayState, 0f);
                yield return null;
                Vector3 from = new Vector3(0f, 4f, -240f);
                Vector3 to = from + Quaternion.Euler(-25f, 100f, 0f) * Vector3.forward;
                (float detail, float day) = SkyDetail(cam, from, to);
                Check(detail > 0.003f, $"Cielo: la vista del cielo tiene nubes, no un degradado liso (variación entre columnas {detail:F4} > 0.0030)");

                // The high range to the north (2026-11-17, "montañas al fondo"): looking north, the sky alone (no scenery) has a
                // mountain outline between 4° and 14° in most columns; looking south only the low ranges, under 4°
                if (director != null && clear != null) director.Apply(clear, 0f);
                yield return null;
                float north = RangeOutline(cam, 0f), south = RangeOutline(cam, 180f);
                if (director != null && dayState != null) director.Apply(dayState, 0f);
                yield return null;
                Check(north > 0.6f && south < 0.15f,
                      $"Cielo: la cordillera alta se ve al norte, sobre el bosque, y no al sur (columnas con silueta entre 4° y 14°: norte {north:P0}, más del 60 %; sur {south:P0}, menos del 15 %)");
                ReviewShots("Cielo", new (string, Vector3, Vector3)[]
                {
                    ("9_cordillera_tejados", new Vector3(0f, 9f, -262f), new Vector3(0f, 20f, -150f)),
                    ("9_cordillera_bosque", new Vector3(0f, 3f, -120f), new Vector3(0f, 14f, -20f)),
                });

                // A night state darkens the sky, clouds and horizon included (they follow the weak sun and the fog)
                var night = UnityEditor.AssetDatabase.LoadAssetAtPath<EnvironmentState>("Assets/Data/Campaign/Capital_Noche.asset");
                var fire = UnityEditor.AssetDatabase.LoadAssetAtPath<EnvironmentState>("Assets/Data/Campaign/Aldea_Fuego.asset");
                if (Check(director != null && night != null && fire != null, "Cielo: existen los estados de noche y de fuego"))
                {
                    EnvironmentState level = director.Current;
                    director.Apply(night, 0f);
                    yield return null;
                    (float _, float dark) = SkyDetail(cam, from, to);
                    Check(dark < day * 0.5f, $"Cielo: de noche el cielo es oscuro (brillo medio {dark:F2} contra {day:F2} de día, menos de la mitad)");
                    ReviewShots("Cielo", new (string, Vector3, Vector3)[] { ("7_noche", new Vector3(0f, 2.5f, -190f), new Vector3(0f, 6f, -120f)) });
                    director.Apply(fire, 0f);
                    yield return null;
                    ReviewShots("Cielo", new (string, Vector3, Vector3)[] { ("8_fuego", new Vector3(0f, 2.5f, -190f), new Vector3(0f, 6f, -120f)) });
                    director.Apply(level, 0f);
                    yield return null;
                }
                if (director != null && levelSky != null) director.Apply(levelSky, 0f);
                if (clear != null) Object.Destroy(clear);
                yield return null;
            }

            // Closed and open places (2026-11-16): the settlement's street and the forest's path shade the light when walked
            // into, and the open courtyard and the clearing bring the level's back; a new attempt from inside leaves the level's
            if (director != null && director.Current != null)
            {
                EnvironmentState level = director.Current;
                var streetState = UnityEditor.AssetDatabase.LoadAssetAtPath<EnvironmentState>(CampaignSetup.StreetStatePath);
                var forestState = UnityEditor.AssetDatabase.LoadAssetAtPath<EnvironmentState>(CampaignSetup.ForestStatePath);
                EnvironmentZone streetZone = GameObject.Find(AsentamientoLevelBuilder.StreetZoneName)?.GetComponent<EnvironmentZone>();
                EnvironmentZone forestZone = GameObject.Find(ForestLevelBuilder.ForestZoneName)?.GetComponent<EnvironmentZone>();
                if (Check(streetState != null && forestState != null && streetZone != null && forestZone != null
                          && streetZone.State == streetState && forestZone.State == forestState,
                          "Cielo: la calle del asentamiento y el sendero del bosque tienen su zona de ambiente"))
                {
                    _movement.GetComponent<HealthSystem>().ActivateIFrames(120f);
                    IEnumerator At(float x, float z)
                    {
                        yield return Teleport(new Vector3(x, GroundY(new Vector3(x, 0f, z)) + OriginAboveFeet, z), 0f);
                        yield return 2f; // with Teleport's 0.7 s, past the 2 s blend
                    }
                    string Look() => $"{(director.Current != null ? director.Current.name : "ninguno")}, niebla {RenderSettings.fogDensity:F4}";
                    bool Is(EnvironmentState s) => director.Current == s && Mathf.Abs(RenderSettings.fogDensity - s.FogDensity) < 0.0005f;

                    yield return At(1.5f, -310f);
                    Check(Is(streetState) && streetState.FogDensity > level.FogDensity,
                          $"Cielo: al entrar en la calle la luz se vuelve la de {streetState.name}, con más niebla ({Look()})");
                    yield return At(0f, -326f);
                    Check(Is(level), $"Cielo: al volver al patio abierto vuelve la luz del nivel {level.name} ({Look()})");
                    yield return At(1.5f, -310f);
                    yield return BeginAt(0);
                    yield return 2f;
                    Check(Is(level), $"Cielo: REINTENTAR desde la calle deja la luz del nivel, no la de la calle ({Look()})");
                    yield return At(0f, -30f);
                    Check(Is(forestState), $"Cielo: en el sendero del bosque la luz es la de {forestState.name} ({Look()})");
                    yield return At(0f, 22f);
                    Check(Is(level), $"Cielo: en el claro del bosque vuelve la luz del nivel ({Look()})");

                    // A new attempt that begins inside the street (review, 2026-11-16): the zone applies again
                    yield return At(0f, -326f);
                    Vector3 inside = new Vector3(1.5f, GroundY(new Vector3(1.5f, 0f, -310f)) + OriginAboveFeet, -310f);
                    _movement.SetRespawnPoint(inside, Quaternion.identity);
                    _movement.Respawn();
                    yield return 2.7f;
                    Check(Is(streetState), $"Cielo: un intento que empieza dentro de la calle vuelve a poner su luz ({Look()})");
                    // Another look put while inside (a boss's aftermath, a sequence) is kept on leaving
                    EnvironmentState other = Object.Instantiate(level);
                    other.FogDensity = 0.03f;
                    director.Apply(other, 0f);
                    yield return At(0f, -326f);
                    Check(director.Current == other, $"Cielo: al salir de la calle no se pisa otra luz puesta mientras se estaba dentro ({Look()})");
                    director.Apply(level, 0f);
                    Object.Destroy(other);
                    yield return BeginAt(0); // the level's start as respawn point again
                }
            }

            // The forest's longer shadows (2026-11-21); its shafts of light were removed on 2026-11-28 (Axel: "se ven mal")
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Check(pipeline != null && pipeline.shadowDistance >= 80f && pipeline.shadowCascadeCount == 4,
                  $"Cielo: las sombras llegan a 80 m con 4 cascadas (2026-11-21) ({(pipeline != null ? $"{pipeline.shadowDistance} m, {pipeline.shadowCascadeCount}" : "sin URP")})");

            ReviewShots("Cielo", new (string, Vector3, Vector3)[]
            {
                ("1_patio", new Vector3(0f, 1.8f, -329f), new Vector3(0f, 1.0f, -318f)),
                ("2_calle", new Vector3(1.5f, 1.8f, -315f), new Vector3(-0.5f, 2.2f, -301f)),
                ("3_tejados", new Vector3(1.5f, 4.0f, -300f), new Vector3(0f, 2.8f, -280f)),
                ("4_campos", new Vector3(0f, 2.5f, -190f), new Vector3(0f, 2.0f, -120f)),
                ("5_bosque", new Vector3(0f, 2.5f, -50f), new Vector3(0f, 2.5f, -10f)),
                ("5_bosque_lado", new Vector3(-6f, 2f, -40f), new Vector3(8f, 3f, -28f)),
                ("6_cielo", new Vector3(0f, 4f, -240f), new Vector3(0f, 4f, -240f) + Quaternion.Euler(-25f, 100f, 0f) * Vector3.forward),
            });
            // The player ends in the forest: the next section begins again (BeginAt); the level's lines queued here are cut so
            // that its begin shows its title
            if (Narrator.Instance != null) Narrator.Instance.StopAll();
        }

        /// <summary>
        /// Renders only the sky (no scenery) looking level toward <paramref name="yaw"/> and returns the fraction of columns
        /// where, going up from 4° to 14° of elevation, the brightness jumps by more than 0.03 between rows 2 px apart (an
        /// outline against the sky).
        /// </summary>
        private static float RangeOutline(Camera cam, float yaw)
        {
            const int w = 320, h = 360;
            Vector3 p0 = cam.transform.position;
            Quaternion r0 = cam.transform.rotation;
            int mask = cam.cullingMask;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2f, 0f), Quaternion.Euler(0f, yaw, 0f));
            cam.cullingMask = 0;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            cam.cullingMask = mask;
            cam.transform.SetPositionAndRotation(p0, r0);
            System.IO.Directory.CreateDirectory("Logs/Cielo");
            System.IO.File.WriteAllBytes($"Logs/Cielo/9_solo_cielo_{yaw:0}.png", shot.EncodeToPNG());
            Color[] px = shot.GetPixels();
            float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            int Row(float degrees) => Mathf.Clamp(Mathf.RoundToInt(h * 0.5f + Mathf.Tan(degrees * Mathf.Deg2Rad) / half * h * 0.5f), 0, h - 3);
            int low = Row(4f), high = Row(14f), outlined = 0, columns = 0;
            for (int x = w / 4; x < w * 3 / 4; x += 2)
            {
                columns++;
                for (int y = low; y < high; y++)
                    if (Mathf.Abs(px[y * w + x].grayscale - px[(y + 2) * w + x].grayscale) > 0.03f) { outlined++; break; }
            }
            Object.DestroyImmediate(shot);
            rt.Release();
            Object.DestroyImmediate(rt);
            return columns > 0 ? outlined / (float)columns : 0f;
        }

        /// <summary>
        /// Renders the view and measures, in its upper 40 %, the mean brightness change between columns 8 px apart and the
        /// mean brightness.
        /// </summary>
        private static (float detail, float brightness) SkyDetail(Camera cam, Vector3 from, Vector3 to)
        {
            const int w = 480, h = 270;
            Vector3 p0 = cam.transform.position;
            Quaternion r0 = cam.transform.rotation;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            cam.transform.SetPositionAndRotation(p0, r0);
            Color[] px = shot.GetPixels();
            double sum = 0d, light = 0d;
            int n = 0;
            for (int y = (int)(h * 0.6f); y < h; y += 4)
                for (int x = 0; x + 8 < w; x += 4)
                {
                    sum += Mathf.Abs(px[y * w + x].grayscale - px[y * w + x + 8].grayscale);
                    light += px[y * w + x].grayscale;
                    n++;
                }
            Object.DestroyImmediate(shot);
            rt.Release();
            Object.DestroyImmediate(rt);
            return n > 0 ? ((float)(sum / n), (float)(light / n)) : (0f, 0f);
        }
    }
}
