using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The audiovisual feedback section of the Play Mode test (decision P41): the critical-health effect
    /// (thresholds, intensity by health, a subtle heartbeat, the clear centre, the fade with the
    /// regeneration), the camera shake (proportional, decays, never moves the follow nor the movement's
    /// axes), the post-processing actually evaluated by the camera, and the sounds: a swing at the clip's
    /// strike phase, an impact only for a blow that landed and once per blow, blocks, enemies (wind-up,
    /// swing, blade, hurt, death and body fall, steps), the archer, the player's steps and landing, and the
    /// voice limit of a crowd. It counts what AudioManager really started (AudioManager.CuePlayed), not
    /// what it heard: in batch the audio device may be absent. Review images in Logs/PlayModeFeedback.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string FeedbackFolder = "Logs/PlayModeFeedback";

        private sealed class SoundLog : System.IDisposable
        {
            public readonly List<(string Cue, float Time, Vector3 At)> Played = new List<(string, float, Vector3)>();
            public readonly List<float> SwingProgress = new List<float>();
            public SoundLog()
            {
                AudioManager.CuePlayed += OnPlayed;
                CombatEvents.Swung += OnSwung;
                ImpactEffects.Played += OnImpact;
            }
            private void OnPlayed(SoundCue cue, Vector3 at) => Played.Add((cue.name, Time.time, at));
            // The impact effects (P45) are logged as "VFX_<kind>" next to the sounds
            private void OnImpact(ImpactKind kind, Vector3 at) => Played.Add(("VFX_" + kind, Time.time, at));
            private void OnSwung(StrikeInfo s)
            {
                if (_movement != null && s.Attacker == _movement.transform && _movement.StateMachine.CurrentState is PlayerAttackState a)
                    SwingProgress.Add(a.Progress);
            }
            public int Count(string cue)
            {
                int n = 0;
                foreach (var p in Played) if (p.Cue == cue) n++;
                return n;
            }
            public int CountPrefix(string prefix)
            {
                int n = 0;
                foreach (var p in Played) if (p.Cue.StartsWith(prefix)) n++;
                return n;
            }
            public int CountNear(string prefix, Vector3 at, float radius)
            {
                int n = 0;
                foreach (var p in Played) if (p.Cue.StartsWith(prefix) && Vector3.Distance(p.At, at) <= radius) n++;
                return n;
            }
            public float First(string cue)
            {
                foreach (var p in Played) if (p.Cue == cue) return p.Time;
                return -1f;
            }
            public void Clear() { Played.Clear(); SwingProgress.Clear(); }
            public string Describe()
            {
                var counts = new SortedDictionary<string, int>();
                foreach (var p in Played) counts[p.Cue] = counts.TryGetValue(p.Cue, out int n) ? n + 1 : 1;
                var parts = new List<string>();
                foreach (var kv in counts) parts.Add($"{kv.Key}×{kv.Value}");
                return parts.Count > 0 ? string.Join(", ", parts) : "nada";
            }
            public void Dispose()
            {
                AudioManager.CuePlayed -= OnPlayed;
                CombatEvents.Swung -= OnSwung;
                ImpactEffects.Played -= OnImpact;
            }
        }

        private static DamageFeedback _feedback;
        private static CameraFollow _cameraFollow;

        private static IEnumerator Feedback()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            _feedback = Object.FindAnyObjectByType<DamageFeedback>();
            _cameraFollow = Object.FindAnyObjectByType<CameraFollow>();
            var regen = _movement.GetComponent<HealthRegen>();
            var playerAudio = _movement.GetComponent<CharacterAudio>();
            var combatAudio = Object.FindAnyObjectByType<CombatAudio>();
            if (!Check(_feedback != null && _cameraFollow != null && regen != null && playerAudio != null && playerAudio.Sounds != null &&
                       combatAudio != null && combatAudio.Sounds != null,
                       "Efectos conectados: DamageFeedback en la cámara, HealthRegen y CharacterAudio en el Player, CombatAudio en el GameManager"))
                yield break;
            Directory.CreateDirectory(FeedbackFolder);
            if (_dummy == null) _dummy = Object.FindAnyObjectByType<TrainingDummy>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;

            yield return PostProcessing();
            yield return CriticalHealth(regen);
            yield return CameraShake();
            yield return PlayerCombatSounds();
            yield return EnemySounds();
            yield return MovementSounds(playerAudio);
            yield return VoiceLimit(combatAudio.Sounds);
            yield return FreshPlayer();
            yield return Blood();
        }

        // ─── Red blood, more from blades (P50, decision 6) ───────────────────────────

        private static IEnumerator Blood()
        {
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<ParticleSystem>(ImpactEffectsSetup.BodyPath);
            if (Check(prefab != null, "Sangre (P50): existe el efecto del golpe al cuerpo"))
            {
                ParticleSystem.MinMaxGradient c = prefab.main.startColor;
                bool Red(Color k) => k.r >= 0.25f && k.r >= 4f * k.g && k.r >= 4f * k.b;
                Check(Red(c.colorMin) && Red(c.colorMax), $"Sangre (P50): el golpe al cuerpo es rojo ({c.colorMin}, {c.colorMax})");
            }

            // The same blow on a body with each kind: the blade throws more drops than the club, a fist or a foot no extra ones
            yield return Teleport(Body(Pad(0f, 21f)), 180f);
            Enemy e = SpawnEnemy(EnemySetup.LightPrefab, Pad(-3f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.5f;
            var counts = new Dictionary<StrikeKind, int>();
            foreach (StrikeKind kind in new[] { StrikeKind.Blade, StrikeKind.Club, StrikeKind.Punch, StrikeKind.Kick })
            {
                Vector3 point = e.transform.position + Vector3.up * 1.2f;
                CombatEvents.RaiseHit(_movement.transform, e.Health, kind, false, point, 20, HitResult.Taken);
                // The most drops alive over 0.3 s: read on the next frame only, a long one (a capture) could miss the burst
                ParticleSystem fx = ImpactEffects.LastPlayed;
                counts[kind] = fx != null ? fx.particleCount : -1;
                for (float t = 0f; t < 0.3f && fx != null; t += 0.02f)
                {
                    yield return 0.02f;
                    counts[kind] = Mathf.Max(counts[kind], fx.particleCount);
                }
                yield return 0.4f;
            }
            Check(counts[StrikeKind.Blade] >= counts[StrikeKind.Club] + 6,
                  $"Sangre (P50): una hoja suelta más que el mazo ({counts[StrikeKind.Blade]} gotas frente a {counts[StrikeKind.Club]})");
            // The body's burst is random, 12 to 16 drops (ImpactEffectsSetup: 14 ± 2): a fist stays within it
            Check(counts[StrikeKind.Punch] >= 12 && counts[StrikeKind.Punch] <= 16,
                  $"Sangre (P50): un puñetazo no suelta partículas extra ({counts[StrikeKind.Punch]} gotas, la ráfaga base es de 12 a 16)");
            Check(counts[StrikeKind.Kick] >= 12 && counts[StrikeKind.Kick] <= 16,
                  $"Sangre (P50): una patada no suelta partículas extra ({counts[StrikeKind.Kick]} gotas, la ráfaga base es de 12 a 16)");
            yield return ClearEnemies();
        }

        // ─── Post-processing ─────────────────────────────────────────────────────────

        private static IEnumerator PostProcessing()
        {
            yield return FreshPlayer();
            Camera cam = _cameraFollow.GetComponent<Camera>();
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset, $"El proyecto usa URP ({QualitySettings.renderPipeline?.name ?? GraphicsSettings.defaultRenderPipeline?.name})");
            Check(data != null && data.renderPostProcessing, "La cámara renderiza el postproceso");
            GameObject post = GameObject.Find(FeedbackSetup.PostObjectName);
            Volume level = post != null ? post.GetComponent<Volume>() : null;
            Check(level != null && level.isGlobal && level.weight > 0.99f && level.sharedProfile != null, "Level-1 tiene el Volume global del grade");

            // What the camera's volume stack really evaluates at full health (the damage volumes at 0): the
            // stack is updated when the camera renders (in batch nothing renders by itself), so render it first
            yield return Teleport(Body(Pad(0f, 14f)), 180f);
            yield return 0.3f;
            CaptureGame(cam, "grade.png");
            VolumeStack stack = VolumeManager.instance.stack;
            var tone = stack.GetComponent<Tonemapping>();
            var color = stack.GetComponent<ColorAdjustments>();
            var vignette = stack.GetComponent<Vignette>();
            var bloom = stack.GetComponent<Bloom>();
            var blur = stack.GetComponent<MotionBlur>();
            var dof = stack.GetComponent<DepthOfField>();
            var aberration = stack.GetComponent<ChromaticAberration>();
            Check(tone.mode.value == TonemappingMode.Neutral && color.saturation.value < -5f && color.contrast.value > 5f,
                  $"Grade activo: tonemapping neutral, contraste {color.contrast.value:F0}, saturación {color.saturation.value:F0}");
            Check(vignette.intensity.value > 0.1f && vignette.intensity.value < 0.3f && vignette.color.value.r < 0.05f,
                  $"Viñeta ambiental sutil y negra a vida completa ({vignette.intensity.value:F2})");
            Check(!bloom.IsActive(), "Bloom apagado de día (no hay luces que lo justifiquen; listo para los niveles de noche)");
            Check(!blur.IsActive() && !dof.IsActive() && aberration.intensity.value < 0.01f,
                  "Sin motion blur, profundidad de campo ni aberración fuera del impacto");
            Check(RenderSettings.fog && RenderSettings.fogDensity < 0.01f, $"Niebla atmosférica ligera (densidad {RenderSettings.fogDensity})");
            data.renderPostProcessing = false;
            CaptureGame(cam, "sin_postproceso.png");
            data.renderPostProcessing = true;

            // Cost of a frame in a fight (the five enemies of the encounter engaged), with and without the
            // post-processing: full renders at 1920×1080, each one waited for (a 1-pixel read back)
            yield return Teleport(Body(new Vector3(ParkourTestCircuitBuilder.EncounterX, Floor, ParkourTestCircuitBuilder.EncounterZ + 6f)), 180f);
            _playerHealth.ActivateIFrames(30f);
            yield return 2f;
            // With and without the post-processing in alternating pairs (PairedCost): measured apart, the GPU's drift
            // between the two read as the post-processing's cost
            var (onMs, offMs, postMs) = PairedCost(cam, v => data.renderPostProcessing = v, 5, 40);
            FrameCost frame = ViewCost(cam);
            // What each part costs: the antialiasing, and the bloom if it were on (the runtime copy of the
            // profile: the asset is never touched)
            AntialiasingMode aa = data.antialiasing;
            float aaMs = PairedCost(cam, v => data.antialiasing = v ? aa : AntialiasingMode.None).delta;
            float bloomMs = 0f;
            if (level != null && level.profile.TryGet(out Bloom levelBloom))
            {
                bloomMs = PairedCost(cam, v => levelBloom.active = v).delta;
                levelBloom.active = false;
            }
            Debug.Log($"{Tag} Costo por parte: FXAA {aaMs:F2} ms, grade y viñeta {postMs - aaMs:F2} ms; el bloom (apagado) costaría {bloomMs:F2} ms");
            Debug.Log($"{Tag} Render del encuentro (5 enemigos, 1920×1080): {onMs:F2} ms por cuadro con postproceso, {offMs:F2} ms sin él, el postproceso {postMs:F2} ms (Editor en batch, orientativo)");
            Check(frame.Under(16.7f) && postMs < 3.5f, // 0.8 ms measured paired (2026-11-15); measured apart it read 2.1
                  $"El postproceso cabe de sobra en un cuadro de 60 fps en el encuentro, en una GPU integrada (cuadro {frame}; el postproceso {postMs:F2} ms)");
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 14f)), 180f);
        }

        /// <summary>
        /// An empty frame (no geometry: the sky and the post-processing) on this machine's integrated GPU at full speed, measured
        /// alone on 2026-11-15 (2.6-3.1 ms). The same GPU ran 1.5× slower in some runs with no leak behind it (same scenes,
        /// renderers, memory and CPU time): the empty frame took 4.2-4.8 ms and the settlement's square 18-22 ms instead of 12.
        /// A view scaled by this over the empty frame measured beside it is its cost at full speed.
        /// </summary>
        private const float ReferenceEmptyFrameMs = 2.8f;

        /// <summary>The cost of a view and of the empty frame measured beside it.</summary>
        private struct FrameCost
        {
            public float Ms, EmptyMs;
            public float AtReference => EmptyMs > 0f ? Ms * ReferenceEmptyFrameMs / EmptyMs : Ms;
            /// <summary>Under budget as measured, or once the GPU's speed of the moment is taken out.</summary>
            public bool Under(float budget) => Ms < budget || AtReference < budget;
            public override string ToString() => $"{Ms:F2} ms (cuadro vacío {EmptyMs:F2} ms; a la velocidad de referencia de la GPU, {AtReference:F2} ms)";
        }

        /// <summary>A view's frame and the empty frame, measured in alternating pairs over five rounds (the median of each).</summary>
        private static FrameCost ViewCost(Camera cam)
        {
            int mask = cam.cullingMask;
            var (on, off, _) = PairedCost(cam, v => cam.cullingMask = v ? mask : 0, 5, 40);
            return new FrameCost { Ms = on, EmptyMs = off };
        }

        /// <summary>
        /// Median ms with a part on, with it off, and of the difference, measured back to back in alternating order over
        /// <paramref name="rounds"/> (on-off, off-on, …): a GPU whose speed drifts during the measure moves both alike.
        /// Measured one after the other the parts read the drift (one run showed every part costing 4-12 ms of a 22 ms
        /// frame). It ends with the part on.
        /// </summary>
        private static (float on, float off, float delta) PairedCost(Camera cam, System.Action<bool> set, int rounds = 3, int count = 20)
        {
            var on = new float[rounds];
            var off = new float[rounds];
            var delta = new float[rounds];
            for (int r = 0; r < rounds; r++)
            {
                bool first = r % 2 == 0;
                set(first);
                float a = RenderCost(cam, count);
                set(!first);
                float b = RenderCost(cam, count);
                on[r] = first ? a : b;
                off[r] = first ? b : a;
                delta[r] = on[r] - off[r];
            }
            set(true);
            return (Median(on), Median(off), Median(delta));
        }

        /// <summary>What a part of the view costs (ms), paired; nothing for a part that is missing.</summary>
        private static float PartCost(Camera cam, GameObject part) =>
            part != null ? PairedCost(cam, part.SetActive).delta : 0f;

        /// <summary>What the sun's shadows cost (ms), paired.</summary>
        private static float ShadowCost(Camera cam)
        {
            Light sun = RenderSettings.sun;
            if (sun == null) return 0f;
            LightShadows shadows = sun.shadows;
            return PairedCost(cam, v => sun.shadows = v ? shadows : LightShadows.None).delta;
        }

        /// <summary>What the camera's post-processing costs (ms), paired.</summary>
        private static float PostCost(Camera cam)
        {
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            return PairedCost(cam, v => data.renderPostProcessing = v).delta;
        }

        private static float Median(float[] values)
        {
            var s = (float[])values.Clone();
            System.Array.Sort(s);
            int n = s.Length;
            return n % 2 == 1 ? s[n / 2] : 0.5f * (s[n / 2 - 1] + s[n / 2]);
        }

        /// <summary>Mean milliseconds of <paramref name="count"/> renders of <paramref name="cam"/> at 1920×1080, each waited for.</summary>
        private static float RenderCost(Camera cam, int count)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render(); // warm-up
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < count; i++)
            {
                cam.Render();
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // waits for the GPU
            }
            watch.Stop();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(pixel);
            rt.Release();
            Object.DestroyImmediate(rt);
            return (float)watch.Elapsed.TotalMilliseconds / count;
        }

        private static Texture2D _bloodPixels;

        /// <summary>
        /// The main camera's view to a PNG, with the blood overlay composited on top as the player sees it: in
        /// the game the overlay canvas draws after the post-processing, which a render texture does not get.
        /// </summary>
        private static void CaptureGame(Camera cam, string file)
        {
            const int w = 960, h = 540;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            var overlay = _feedback.GetComponentInChildren<UnityEngine.UI.RawImage>(true);
            float alpha = _feedback.OverlayAlpha;
            if (overlay != null && overlay.enabled && alpha > 0.001f)
            {
                if (_bloodPixels == null)
                {
                    _bloodPixels = new Texture2D(2, 2);
                    _bloodPixels.LoadImage(File.ReadAllBytes(FeedbackSetup.BloodPath));
                }
                float scale = overlay.rectTransform.localScale.x;
                Color tint = overlay.color;
                Color[] px = shot.GetPixels();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = 0.5f + ((x + 0.5f) / w - 0.5f) / scale, v = 0.5f + ((y + 0.5f) / h - 0.5f) / scale;
                        Color b = _bloodPixels.GetPixelBilinear(u, v) * tint;
                        int i = y * w + x;
                        px[i] = Color.Lerp(px[i], new Color(b.r, b.g, b.b, 1f), b.a);
                    }
                shot.SetPixels(px);
                shot.Apply();
            }
            File.WriteAllBytes(Path.Combine(FeedbackFolder, file), shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        // ─── Critical health ─────────────────────────────────────────────────────────

        private static IEnumerator CriticalHealth(HealthRegen regen)
        {
            yield return FreshPlayer();
            Camera cam = _cameraFollow.GetComponent<Camera>();
            Vector3 front = _movement.transform.position + _movement.transform.forward * 2f;
            yield return 0.6f;
            Check(_feedback.Intensity < 0.001f && _feedback.OverlayAlpha < 0.001f && _feedback.DangerWeight < 0.001f,
                  "A vida completa no hay sangre ni viñeta de peligro");

            // 100 → 50: above the threshold (40 %), still nothing
            _playerHealth.TakeDamage(50, front);
            yield return 0.8f;
            Check(_feedback.Intensity < 0.001f, $"A 50 % de vida aún no aparece (intensidad {_feedback.Intensity:F2})");

            // 50 → 30 → 15: grows with the damage
            _playerHealth.TakeDamage(20, front);
            yield return 0.8f;
            float at30 = _feedback.Intensity, alpha30 = _feedback.OverlayAlpha, weight30 = _feedback.DangerWeight;
            _playerHealth.TakeDamage(15, front);
            yield return 0.8f;
            float at15 = _feedback.Intensity, alpha15 = _feedback.OverlayAlpha, weight15 = _feedback.DangerWeight;
            Check(at30 > 0.1f && at15 > at30 + 0.3f && alpha15 > alpha30 && weight15 > weight30,
                  $"Bajo el umbral la sangre crece con el daño: a 30 % intensidad {at30:F2} (overlay {alpha30:F2}, viñeta {weight30:F2}), a 15 % {at15:F2} (overlay {alpha15:F2}, viñeta {weight15:F2})");

            // The heartbeat: subtle, and quicker near death
            float min = 1f, max = 0f, sum = 0f;
            int samples = 0, peaks = 0;
            float prev = _feedback.OverlayAlpha, prevSlope = 0f;
            for (float t = 0f; t < 2f; t += 0.02f)
            {
                yield return 0.02f;
                float a = _feedback.OverlayAlpha;
                min = Mathf.Min(min, a);
                max = Mathf.Max(max, a);
                sum += a;
                samples++;
                float slope = a - prev;
                if (prevSlope > 0f && slope <= 0f) peaks++;
                prevSlope = slope;
                prev = a;
            }
            float mean = sum / samples;
            Check(max - min > 0.02f && (max - min) / mean < 0.35f && peaks >= 2 && peaks <= 4,
                  $"Pulsación sutil de latido: el overlay varía {min:F2}–{max:F2} (media {mean:F2}), {peaks} latidos en 2 s");
            CaptureGame(cam, "vida_critica.png");

            // The centre of the screen stays clear (the texture, read from its file)
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(FeedbackSetup.BloodPath));
            float centre = 0f, edge = 0f;
            int nc = 0, ne = 0;
            for (int y = 0; y < tex.height; y += 8)
                for (int x = 0; x < tex.width; x += 8)
                {
                    float u = (x + 0.5f) / tex.width - 0.5f, v = (y + 0.5f) / tex.height - 0.5f;
                    float r = Mathf.Sqrt(u * u + v * v) * 2f;
                    float a = tex.GetPixel(x, y).a;
                    if (r < 0.5f) { centre = Mathf.Max(centre, a); nc++; }
                    else if (r > 0.95f) { edge += a; ne++; }
                }
            Object.DestroyImmediate(tex);
            Check(centre < 0.01f && edge / ne > 0.35f,
                  $"La sangre no cubre el centro: alfa máximo {centre:F2} en el centro, media {edge / ne:F2} en los bordes");

            // Recovery: after the delay health comes back and the blood fades gradually
            float hitAt = _playerHealth.LastDamageTime;
            int start = _playerHealth.CurrentHealth;
            float regenAt = -1f, clearAt = -1f, maxDropRate = 0f, last = _feedback.Intensity;
            for (float t = 0f; t < 14f; t += 0.05f)
            {
                yield return 0.05f;
                float now = _feedback.Intensity;
                maxDropRate = Mathf.Max(maxDropRate, (last - now) / 0.05f);
                last = now;
                if (regenAt < 0f && _playerHealth.CurrentHealth > start) regenAt = Time.time - hitAt;
                if (regenAt > 0f && now < 0.001f && _feedback.OverlayAlpha < 0.001f) { clearAt = Time.time - hitAt; break; }
            }
            Check(regenAt > regen.Delay - 0.2f && regenAt < regen.Delay + 0.6f,
                  $"La vida se regenera tras {regen.Delay:F0} s sin daño (empezó a los {regenAt:F2} s del último golpe; GDD §5.11)");
            Check(clearAt > regenAt + 1.5f && maxDropRate < 0.8f,
                  $"Al recuperarse la sangre se desvanece gradualmente (limpia {clearAt - regenAt:F2} s después de empezar a curarse; caída máxima {maxDropRate:F2}/s)");

            // A hit resets the regeneration's delay
            yield return FreshPlayer();
            _playerHealth.TakeDamage(40, front);
            yield return 3f;
            _playerHealth.TakeDamage(10, front);
            int afterSecond = _playerHealth.CurrentHealth;
            yield return 3.5f;
            Check(_playerHealth.CurrentHealth == afterSecond, $"Un golpe reinicia la espera de la regeneración (a los 3.5 s del segundo golpe: {_playerHealth.CurrentHealth} HP)");

            // Death fills the screen; the respawn clears it
            _playerHealth.InstantKill();
            yield return 0.6f;
            Check(_feedback.Intensity > 0.95f, $"Al morir el efecto es completo ({_feedback.Intensity:F2})");
            yield return FreshPlayer();
            yield return 2f;
            Check(_feedback.Intensity < 0.001f, $"Al reaparecer con la vida completa el efecto desaparece ({_feedback.Intensity:F2})");
        }

        // ─── Camera shake ────────────────────────────────────────────────────────────

        private static IEnumerator CameraShake()
        {
            Transform cam = _cameraFollow.transform;

            // Proportional to the damage (the hurt reaction steps the body back: only the shake is measured)
            IEnumerator Measure(int damage, float[] result)
            {
                yield return FreshPlayer();
                yield return Teleport(Body(Pad(0f, 14f)), 180f);
                yield return 0.8f;
                _playerHealth.TakeDamage(damage, _movement.transform.position + _movement.transform.forward * 2f);
                float trauma = _cameraFollow.Trauma, maxAngle = 0f, maxOffset = 0f, end = -1f, flash = 0f;
                bool shot = false;
                for (float t = 0f; t < 1.2f; t += 0.01f)
                {
                    yield return 0.01f;
                    maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(cam.rotation, _cameraFollow.OrbitRotation));
                    maxOffset = Mathf.Max(maxOffset, Vector3.Distance(cam.position, _cameraFollow.FollowPosition));
                    flash = Mathf.Max(flash, _feedback.FlashWeight);
                    if (!shot && damage >= 20 && t >= 0.03f) { shot = true; CaptureGame(cam.GetComponent<Camera>(), "impacto_fuerte.png"); }
                    if (end < 0f && _cameraFollow.Trauma <= 0f) end = t;
                }
                result[0] = trauma; result[1] = maxAngle; result[2] = maxOffset; result[3] = end; result[4] = flash;
            }
            var light = new float[5];
            var heavy = new float[5];
            yield return Measure(10, light);
            yield return Measure(25, heavy);
            Check(light[0] > 0.1f && heavy[0] > light[0] * 1.8f && heavy[1] > light[1],
                  $"Sacudida proporcional al golpe: 10 de daño → trauma {light[0]:F2} ({light[1]:F2}°), 25 → {heavy[0]:F2} ({heavy[1]:F2}°)");
            Check(heavy[1] > 0.4f && heavy[1] < 3.6f && heavy[2] < 0.08f, $"Sacudida perceptible pero contenida: máximo {heavy[1]:F2}° y {heavy[2] * 100f:F1} cm");
            Check(light[3] > 0f && heavy[3] > 0f && heavy[3] < 0.7f, $"Se apaga sola: {light[3]:F2} s el golpe ligero, {heavy[3]:F2} s el fuerte");
            Check(heavy[4] > 0.5f && light[4] < 0.01f, $"Solo un golpe fuerte dispara el destello de impacto (peso máximo {heavy[4]:F2}; el ligero {light[4]:F2})");

            // The shake never moves the follow nor the axes the movement reads (an impulse on a body at rest)
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 14f)), 180f);
            yield return 1f;
            Vector3 follow0 = _cameraFollow.FollowPosition;
            Vector3 forward0 = _movement.CameraForwardFlat();
            _cameraFollow.AddShake(0.8f);
            float followDrift = 0f, axisDrift = 0f, angle = 0f;
            for (float t = 0f; t < 1f; t += 0.01f)
            {
                yield return 0.01f;
                followDrift = Mathf.Max(followDrift, Vector3.Distance(_cameraFollow.FollowPosition, follow0));
                axisDrift = Mathf.Max(axisDrift, Vector3.Angle(forward0, _movement.CameraForwardFlat()));
                angle = Mathf.Max(angle, Quaternion.Angle(cam.rotation, _cameraFollow.OrbitRotation));
            }
            Check(angle > 0.5f && followDrift < 0.002f && axisDrift < 0.5f,
                  $"La sacudida ({angle:F2}°) no mueve el seguimiento ({followDrift * 1000f:F1} mm) ni los ejes del movimiento ({axisDrift:F2}°)");
            Check(Vector3.Distance(cam.position, _cameraFollow.FollowPosition) < 0.001f && Quaternion.Angle(cam.rotation, _cameraFollow.OrbitRotation) < 0.01f,
                  "Al terminar la cámara vuelve exactamente a su pose de seguimiento");

            // A hit the guard holds shakes much less
            yield return FreshPlayer();
            Keys(Key.L);
            yield return 0.4f;
            _playerHealth.TakeDamage(25, _movement.transform.position + _movement.transform.forward * 2f);
            float guarded = _cameraFollow.Trauma;
            yield return 0.6f;
            Keys();
            Check(_playerHealth.LastHitGuarded && guarded < heavy[0] * 0.5f,
                  $"Un golpe bloqueado sacude menos (trauma {guarded:F2} contra {heavy[0]:F2})");

            // Storm of hits: the shake never exceeds its ceiling
            yield return FreshPlayer();
            float peak = 0f;
            for (int i = 0; i < 6; i++)
            {
                _playerHealth.Revive();
                _playerHealth.TakeDamage(30, _movement.transform.position + _movement.transform.forward * 2f);
                peak = Mathf.Max(peak, _cameraFollow.Trauma);
                yield return 0.1f;
            }
            Check(peak <= 0.86f, $"Golpes seguidos no saturan la sacudida (trauma máximo {peak:F2})");
            yield return FreshPlayer();
        }

        // ─── Combat sounds ───────────────────────────────────────────────────────────

        private static IEnumerator PlayerCombatSounds()
        {
            // A punch at the air: the swing, no impact
            yield return FreshPlayer();
            yield return Teleport(Corridor(-60f), 180f);
            using (var log = new SoundLog())
            {
                yield return Tap(Key.J);
                yield return 0.9f;
                var light = _movement.LightAttackState;
                Check(log.Count("Punch_Swing") == 1 && log.CountPrefix("Punch_Body") + log.CountPrefix("Punch_Head") == 0,
                      $"Un puñetazo al aire suena (swing) pero no conecta: ningún impacto ({log.Describe()})");
                Check(log.CountPrefix("VFX_") == 0, $"Un puñetazo al aire no dispara efectos de impacto ({log.Describe()})");
                Check(log.SwingProgress.Count == 1 && Mathf.Abs(log.SwingProgress[0] - CombatTimings.OiZukiR.HitStart) < 0.06f,
                      $"El swing suena con la fase de golpe medida del clip (n {(log.SwingProgress.Count > 0 ? log.SwingProgress[0] : -1f):F2}, golpe desde {CombatTimings.OiZukiR.HitStart:F2})");

                log.Clear();
                yield return Tap(Key.K);
                yield return 1.4f;
                Check(log.Count("Kick_Swing") == 1 && log.Count("Kick_Body") == 0,
                      $"Una patada al aire: swing de patada sin impacto ({log.Describe()})");
            }

            // Into the training dummy: one impact per blow that lands, after its swing
            if (_dummy == null) yield break;
            using (var log = new SoundLog())
            {
                yield return FaceDummy(1.0f);
                int hits0 = _dummy.Hits;
                float t0 = Time.time;
                int particles0 = Object.FindObjectsByType<ParticleSystem>().Length;
                yield return Tap(Key.J);
                yield return 0.12f;
                yield return Tap(Key.J);
                yield return 0.12f;
                yield return Tap(Key.J);
                yield return 1.6f;
                int landed = _dummy.Hits - hits0;
                // P46: the chain's third blow is the mawashi-geri, a kick
                int impacts = log.Count("Punch_Body") + log.Count("Punch_Head") + log.Count("Kick_Body") + log.Count("Kick_Head");
                Check(landed == 3 && impacts == landed && log.Count("Punch_Swing") + log.Count("Kick_Swing") == 3,
                      $"J → J → J sobre el muñeco: 3 swings y un impacto por golpe que conecta ({landed} golpes; {log.Describe()})");
                float swing = log.First("Punch_Swing"), body = log.First("Punch_Body"), head = log.First("Punch_Head");
                float impact = Mathf.Min(body < 0f ? float.MaxValue : body, head < 0f ? float.MaxValue : head);
                Check(swing > 0f && impact >= swing && impact - swing < 0.25f, $"El impacto sigue a su swing ({(impact - swing) * 1000f:F0} ms después)");
                Check(landed == 3 && log.Count("VFX_Body") == landed && log.CountNear("VFX_Body", _dummy.transform.position + Vector3.up * 1.2f, 0.8f) == landed &&
                      log.Count("VFX_Guard") + log.Count("VFX_Parry") == 0,
                      $"Cada golpe que conecta dispara un efecto de impacto en el cuerpo, junto al muñeco ({log.Describe()})");
                int particles1 = Object.FindObjectsByType<ParticleSystem>().Length;
                Check(particles0 > 0 && particles1 == particles0, $"Los efectos salen de un pool: no se crean sistemas de partículas al golpear ({particles0} → {particles1})");

                yield return SettleDummy();
                log.Clear();
                hits0 = _dummy.Hits;
                yield return FaceDummy(1.1f);
                float trauma = 0f;
                yield return Tap(Key.K);
                for (float t = 0f; t < 1.4f; t += 0.02f) { trauma = Mathf.Max(trauma, _cameraFollow.Trauma); yield return 0.02f; }
                Check(_dummy.Hits - hits0 == 1 && log.Count("Kick_Swing") == 1 && log.Count("Kick_Body") == 1,
                      $"La patada que conecta: un swing y un impacto contundente ({log.Describe()})");
                Check(trauma > 0.1f, $"Un ataque fuerte que conecta sacude la cámara (trauma {trauma:F2}; GDD §15)");
            }
            yield return SettleDummy();
        }

        private static IEnumerator EnemySounds()
        {
            if (_padZone == null) yield break;
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 0f)), 180f);
            using (var log = new SoundLog())
            {
                // A light warrior comes, winds up, swings and cuts the player
                Enemy e = SpawnEnemy(EnemySetup.LightPrefab, Pad(0f, -6f), 0f, _padZone, noEvasion: true);
                int damaged = 0;
                void Count(int amount, Vector3 source) { if (!_playerHealth.LastHitGuarded) damaged++; }
                _playerHealth.OnDamageReceived += Count;
                int armorSteps = 0;
                for (float t = 0f; t < 10f && damaged < 2; t += 0.1f)
                {
                    int before = log.Played.Count;
                    yield return 0.1f;
                    for (int i = before; i < log.Played.Count; i++)
                        if (log.Played[i].Cue == "Step_Armor" && Vector3.Distance(log.Played[i].At, e.transform.position) < 1.5f) armorSteps++;
                    if (_playerHealth.CurrentHealth < 40) _playerHealth.Revive();
                }
                _playerHealth.OnDamageReceived -= Count;
                Check(armorSteps >= 2, $"El enemigo que se acerca suena a pasos con armadura ({armorSteps} pasos junto a él)");
                Check(log.Count("Blade_Swing") >= damaged && log.Count("WindUp_Cloth") >= 1,
                      $"Sus ataques: preparación ({log.Count("WindUp_Cloth")}) y corte ({log.Count("Blade_Swing")} swings)");
                Check(damaged >= 1 && log.Count("Blade_Body") == damaged,
                      $"Cada corte que conecta suena una vez ({damaged} cortes recibidos, {log.Count("Blade_Body")} impactos)");
                Check(log.Count("VFX_Body") == damaged, $"Cada corte recibido dispara un efecto de impacto ({damaged} cortes, {log.Count("VFX_Body")} efectos)");
                Check(log.CountPrefix("Voice_Player_Hurt") >= 1, $"El jugador se queja al recibir el corte ({log.Describe()})");

                // The guard holds: a block, never a cut
                log.Clear();
                yield return FreshPlayer();
                Vector3 to = e.transform.position - _movement.transform.position;
                to.y = 0f;
                yield return Teleport(_movement.transform.position, Quaternion.LookRotation(to).eulerAngles.y);
                Keys(Key.L);
                for (float t = 0f; t < 1f && Current != _movement.BlockState; t += 0.05f) yield return 0.05f;
                log.Clear(); // only what happens with the guard up
                int guarded = 0;
                void Guard(int amount, Vector3 source) { if (_playerHealth.LastHitGuarded) guarded++; }
                _playerHealth.OnDamageReceived += Guard;
                for (float t = 0f; t < 8f && guarded < 1; t += 0.1f) yield return 0.1f;
                yield return 0.3f;
                _playerHealth.OnDamageReceived -= Guard;
                Keys();
                Check(guarded >= 1 && log.Count("Block_Blade") == guarded && log.Count("Blade_Body") == 0,
                      $"Un corte bloqueado suena a bloqueo, no a corte ({guarded} bloqueados; {log.Describe()})");
                Check(log.Count("VFX_Guard") == guarded && log.Count("VFX_Body") == 0,
                      $"Un corte bloqueado saca chispas de la guardia, no un impacto en el cuerpo ({log.Describe()})");

                // The enemy hurt and killed: its voice, its fall to the ground, and silence after
                log.Clear();
                _playerHealth.ActivateIFrames(30f);
                e.Health.TakeDamage(10, _movement.transform.position);
                yield return 0.6f;
                Check(log.CountPrefix("Voice_Ligero_Hurt") >= 1, $"El enemigo se queja al recibir un golpe ({log.Describe()})");
                log.Clear();
                e.Health.TakeDamage(500, _movement.transform.position);
                float died = Time.time;
                yield return 3f;
                float fall = log.First("Body_Fall");
                Check(log.Count("Voice_Ligero_Death") == 1 && fall > died + 0.3f && fall < died + 2.2f,
                      $"Muerte del enemigo: grito y caída del cuerpo al llegar al suelo ({(fall > 0f ? fall - died : -1f):F2} s después)");
                log.Clear();
                yield return 2f;
                int after = log.CountNear("Step", e.transform.position, 2f) + log.CountNear("Blade", e.transform.position, 3f) + log.CountPrefix("Voice_Ligero");
                Check(after == 0, $"El enemigo muerto no vuelve a sonar ({log.Describe()})");
            }
            yield return ClearEnemies();

            // The archer: the bow drawn, the string released, the arrow lands
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(-8f, 14f)), 180f);
            using (var log = new SoundLog())
            {
                SpawnEnemy(EnemySetup.ArcherPrefab, Pad(-8f, -9f), 0f, _padZone); // clear of the pad's wall, with its quiver
                for (float t = 0f; t < 8f && log.Count("Arrow_Body") + log.Count("Arrow_World") == 0; t += 0.1f)
                {
                    yield return 0.1f;
                    if (_playerHealth.CurrentHealth < 40) _playerHealth.Revive();
                }
                Check(log.Count("Bow_Draw") >= 1 && log.Count("Bow_Release") >= 1 && log.Count("Arrow_Body") + log.Count("Arrow_World") >= 1,
                      $"El arquero: tensa, suelta y la flecha impacta ({log.Describe()})");
            }
            yield return ClearEnemies();
        }

        // ─── Movement ────────────────────────────────────────────────────────────────

        private static IEnumerator MovementSounds(CharacterAudio playerAudio)
        {
            yield return FreshPlayer();
            yield return Teleport(Corridor(-10f), 180f);
            using (var log = new SoundLog())
            {
                int steps0 = playerAudio.StepCount;
                yield return 1f;
                Check(playerAudio.StepCount == steps0, $"Quieto no suenan pasos ({playerAudio.StepCount - steps0})");
                Keys(Key.W);
                yield return 0.6f; // the run builds up
                int s1 = playerAudio.StepCount;
                yield return 2f;
                int running = playerAudio.StepCount - s1;
                Keys();
                // Running at ~4.3 m/s the actor's stride makes ~2.5–3.5 steps a second
                Check(running >= 4 && running <= 9, $"Corriendo suenan los pasos de cada pie al apoyarse ({running} en 2 s)");
                yield return 1f;

                log.Clear();
                yield return Tap(Key.Space);
                yield return 1.5f;
                Check(log.Count("Land") == 1 && log.Count("Land_Hard") == 0, $"El salto aterriza con un sonido de aterrizaje ({log.Describe()})");

                // P46: the slide scrapes the ground once, while it lasts, and goes quiet when it ends
                var scrape = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundCue>(FeedbackSetup.CuesFolder + "/Slide_Scrape.asset");
                yield return Teleport(Corridor(-10f), 180f);
                log.Clear();
                Keys(Key.LeftShift, Key.W);
                yield return 1.0f;
                yield return Tap(Key.C, Key.LeftShift, Key.W);
                bool slid = false, silentWhileSliding = false;
                float endedAt = -1f, quietAt = -1f;
                for (float t = 0f; t < 3f; t += 0.02f)
                {
                    bool sliding = Current == _movement.SlideState;
                    slid |= sliding;
                    if (sliding && t > 0.1f && AudioManager.Instance.Playing(scrape) == 0) silentWhileSliding = true;
                    if (slid && !sliding && endedAt < 0f) endedAt = t;
                    if (endedAt >= 0f && quietAt < 0f && AudioManager.Instance.Playing(scrape) == 0) quietAt = t;
                    yield return 0.02f;
                }
                Keys();
                Check(slid && log.Count("Slide_Scrape") == 1 && !silentWhileSliding,
                      $"El slide suena una sola vez y sin cortes mientras dura ({log.Count("Slide_Scrape")} veces; deslizó {slid})");
                Check(endedAt >= 0f && quietAt >= 0f && quietAt - endedAt <= 0.2f,
                      $"El sonido del slide se apaga al terminar el movimiento ({(quietAt - endedAt) * 1000f:F0} ms después)");
                Check(scrape != null && scrape.clips.Length > 0 && scrape.clips[0] != null && scrape.clips[0].name.StartsWith("slide_dirt"),
                      "El slide suena a tierra y grava (los clips sintetizados de P46)");
            }

            // P46: the archers shoot from 7–15 m: the bow is heard at full volume up to 8 m
            var draw = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundCue>(FeedbackSetup.CuesFolder + "/Bow_Draw.asset");
            var loose = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundCue>(FeedbackSetup.CuesFolder + "/Bow_Release.asset");
            Check(draw != null && loose != null && draw.minDistance >= 8f && loose.minDistance >= 8f,
                  $"El arco se oye a la distancia de tiro de los arqueros (volumen completo hasta {(draw != null ? draw.minDistance : 0f):F0} m)");
        }

        // ─── Mix ─────────────────────────────────────────────────────────────────────

        private static IEnumerator VoiceLimit(CombatSounds sounds)
        {
            yield return FreshPlayer();
            using (var log = new SoundLog())
            {
                Vector3 at = _movement.transform.position;
                for (int i = 0; i < 20; i++) AudioManager.Play(sounds.bladeSwing, at + Vector3.right * i * 0.1f);
                Check(log.Count(sounds.bladeSwing.name) == 1, $"El mismo sonido 20 veces en un instante suena una vez ({log.Count(sounds.bladeSwing.name)})");
                for (int i = 0; i < 12; i++)
                {
                    yield return sounds.bladeSwing.minInterval + 0.01f;
                    AudioManager.Play(sounds.bladeSwing, at);
                }
                int copies = AudioManager.Instance.Playing(sounds.bladeSwing);
                Check(copies <= sounds.bladeSwing.maxVoices, $"Varios enemigos atacando: como mucho {sounds.bladeSwing.maxVoices} cortes a la vez ({copies})");
                Check(AudioManager.Instance.ActiveVoices <= 24, $"Las voces del pool nunca se exceden ({AudioManager.Instance.ActiveVoices})");
            }
        }
    }
}
