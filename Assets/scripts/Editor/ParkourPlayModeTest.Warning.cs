using System.Collections;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The warning of enemy blows (decision P46, AttackWarning), on the test pad: a blow in reach lights the outline
    /// from its wind-up and it goes out when the strike window closes; the same blow out of reach never lights it;
    /// a blow interrupted by a hit puts it out at once; a heavy blow shows the heavy outline; an enemy on guard
    /// near the player shows nothing; and the outline is the model's silhouette (one copy per skinned mesh).
    /// Captures of both outlines: Logs/PlayModeWarning.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>What the game camera sees, into Logs/PlayModeWarning (to look at the outline).</summary>
        private static void CaptureWarning(string file)
        {
            var follow = Object.FindAnyObjectByType<CameraFollow>();
            Camera cam = follow != null ? follow.GetComponent<Camera>() : null;
            if (cam == null) return;
            const int w = 960, h = 540;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            System.IO.Directory.CreateDirectory("Logs/PlayModeWarning");
            System.IO.File.WriteAllBytes("Logs/PlayModeWarning/" + file, shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private static IEnumerator Warning()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_padZone != null, "Aviso (P46): está la pista de pruebas")) yield break;

            // A quick blow in reach: on from the wind-up, off once the strike window closes
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(-10f, 1.6f)), 180f);
            Enemy light = SpawnEnemy(EnemySetup.LightPrefab, Pad(-10f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.1f;
            var warning = light.GetComponent<AttackWarning>();
            if (!Check(warning != null && warning.Outlines.Count > 0, $"Aviso: el enemigo ligero tiene su contorno ({(warning != null ? warning.Outlines.Count : 0)} mallas)"))
                yield break;
            bool idleShown = false;
            // (the AI may attack on its own: only an outline outside an attack counts)
            for (float t = 0f; t < 0.5f; t += 0.02f) { idleShown |= warning.IsShowing && light.StateMachine.CurrentState != light.AttackState; yield return 0.02f; }
            _playerHealth.ActivateIFrames(10f);
            light.AttackState.Prepare(0);
            light.StateMachine.ChangeState(light.AttackState);
            float onAt = -1f, strikeAt = -1f, recoveryAt = -1f, offAt = -1f;
            bool heavySeen = false, shownOutsideAttack = false;
            for (float t = 0f; t < 2.5f; t += 0.01f)
            {
                bool attacking = light.StateMachine.CurrentState == light.AttackState;
                if (warning.IsShowing && onAt < 0f) { onAt = t; CaptureWarning("aviso_rapido.png"); }
                if (attacking && light.AttackState.Current == EnemyAttackState.Phase.Strike && strikeAt < 0f) strikeAt = t;
                if (attacking && light.AttackState.Current == EnemyAttackState.Phase.Recovery && recoveryAt < 0f) recoveryAt = t;
                if (onAt >= 0f && !warning.IsShowing && offAt < 0f) offAt = t;
                heavySeen |= warning.IsHeavy;
                shownOutsideAttack |= warning.IsShowing && !attacking;
                yield return 0.01f;
            }
            Check(!idleShown, "Aviso: un enemigo cerca del jugador que no ataca no muestra el contorno");
            Check(onAt >= 0f && onAt < 0.1f && strikeAt > onAt,
                  $"Aviso: el contorno sale con la anticipación del golpe, antes de la ventana de golpe (a {onAt:F2} s; golpe a {strikeAt:F2} s)");
            Check(offAt >= 0f && recoveryAt >= 0f && Mathf.Abs(offAt - recoveryAt) < 0.05f,
                  $"Aviso: se apaga al cerrarse la ventana de golpe (apagado a {offAt:F2} s, recuperación a {recoveryAt:F2} s)");
            Check(!heavySeen && !shownOutsideAttack, "Aviso: el golpe rápido usa el contorno rápido y nunca se ve fuera del ataque");
            bool rendered = false;
            foreach (SkinnedMeshRenderer r in warning.Outlines) rendered |= r.sharedMesh != null && r.bones.Length > 0;
            Check(rendered, "Aviso: el contorno es la silueta del modelo (copia de su malla con sus huesos)");
            yield return ClearEnemies();

            // The same blow out of reach: no warning (no false threat)
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(-10f, 5f)), 180f);
            light = SpawnEnemy(EnemySetup.LightPrefab, Pad(-10f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.1f;
            warning = light.GetComponent<AttackWarning>();
            light.AttackState.Prepare(0);
            light.StateMachine.ChangeState(light.AttackState);
            bool farShown = false;
            for (float t = 0f; t < 1.2f; t += 0.02f) { farShown |= warning.IsShowing; yield return 0.02f; }
            Check(!farShown, "Aviso: el mismo golpe fuera de alcance (5 m) no muestra el contorno");
            yield return ClearEnemies();

            // Interrupted by a hit during its wind-up: off at once
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(-10f, 1.6f)), 180f);
            light = SpawnEnemy(EnemySetup.LightPrefab, Pad(-10f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.1f;
            warning = light.GetComponent<AttackWarning>();
            _playerHealth.ActivateIFrames(10f);
            light.AttackState.Prepare(0);
            light.StateMachine.ChangeState(light.AttackState);
            for (float t = 0f; t < 0.5f && !warning.IsShowing; t += 0.01f) yield return 0.01f;
            bool wasOn = warning.IsShowing;
            light.Health.TakeDamage(10, _movement.transform.position);
            yield return 0.05f;
            Check(wasOn && !warning.IsShowing && light.StateMachine.CurrentState != light.AttackState,
                  $"Aviso: un golpe que interrumpe la anticipación lo apaga (encendido {wasOn}, ahora {warning.IsShowing})");
            yield return ClearEnemies();

            // A heavy blow: the heavy outline
            yield return FreshPlayer();
            Enemy heavy = SpawnEnemy(EnemySetup.HeavyPrefab, Pad(-10f, 0f), 0f, _padZone, noEvasion: true);
            int heavyIndex = -1;
            for (int i = 0; i < heavy.Data.attacks.Length && heavyIndex < 0; i++) if (heavy.Data.attacks[i].heavy) heavyIndex = i;
            if (Check(heavyIndex >= 0, "Aviso: el guerrero pesado tiene un golpe pesado"))
            {
                yield return Teleport(Body(Pad(-10f, Mathf.Min(1.6f, heavy.Data.attacks[heavyIndex].reach))), 180f);
                yield return 0.1f;
                warning = heavy.GetComponent<AttackWarning>();
                _playerHealth.ActivateIFrames(10f);
                heavy.AttackState.Prepare(heavyIndex);
                heavy.StateMachine.ChangeState(heavy.AttackState);
                bool heavyShown = false;
                for (float t = 0f; t < 1.5f; t += 0.02f)
                {
                    if (warning.IsHeavy && !heavyShown) CaptureWarning("aviso_pesado.png");
                    heavyShown |= warning.IsHeavy;
                    yield return 0.02f;
                }
                Check(heavyShown, $"Aviso: el golpe pesado ({heavy.Data.attacks[heavyIndex].name}) muestra el contorno pesado (dorado y más ancho)");
            }
            yield return ClearEnemies();
            _playerHealth.ActivateIFrames(0f);
            yield return FreshPlayer();
        }
    }
}
