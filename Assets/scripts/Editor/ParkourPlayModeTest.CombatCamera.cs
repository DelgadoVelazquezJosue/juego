using System.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The combat framing (GDD §15, decision P52), on S13's pad: a light warrior 4 m away at 100° from the camera's
    /// front; once the player is in guard against it, within 2 s it is inside the central 70 % of the screen and the
    /// camera has backed off 0.5 to 0.7 m from the shoulder (the orbit turned toward it: the rival walks into view on
    /// its own too); with no rival, within 2 s the distance is back to normal.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator CombatCameraSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var follow = Object.FindAnyObjectByType<CameraFollow>();
            Camera cam = follow != null ? follow.GetComponent<Camera>() : null;
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(follow != null && cam != null && _padZone != null, "S13 y la cámara de seguimiento para el encuadre de combate")) yield break;

            var so = new SerializedObject(follow);
            float shoulderHeight = so.FindProperty("shoulderHeight").floatValue, shoulderSide = so.FindProperty("shoulderSide").floatValue;
            float CameraDistance()
            {
                Vector3 right = Quaternion.Euler(0f, follow.Yaw, 0f) * Vector3.right;
                Vector3 shoulder = _movement.transform.position + Vector3.up * shoulderHeight + right * shoulderSide;
                return Vector3.Distance(follow.FollowPosition, shoulder);
            }

            yield return FreshPlayer();
            Vector3 feet = Pad(0f, 6f);
            yield return Teleport(Body(feet), 180f);
            yield return 0.5f;
            float normal = CameraDistance();
            Check(!follow.Framing, $"Sin rival la cámara no encuadra (a {normal:F2} m del hombro)");

            // A light warrior 4 m away, 100° to the right of the camera's front, facing the player
            Vector3 dir = Quaternion.Euler(0f, follow.Yaw + 100f, 0f) * Vector3.forward;
            Vector3 at = feet + dir * 4f;
            Enemy rival = SpawnEnemy(EnemySetup.LightPrefab, at, Quaternion.LookRotation(-dir).eulerAngles.y, _padZone, noEvasion: true);
            float guardAt = -1f;
            for (float t = 0f; t < 4f && guardAt < 0f; t += 0.05f)
            {
                if (_movement.GuardTarget == rival) guardAt = t;
                yield return 0.05f;
            }
            if (!Check(guardAt >= 0f, $"El jugador entra en guardia contra el guerrero ligero ({guardAt:F2} s)"))
            {
                yield return ClearEnemies();
                yield break;
            }
            Vector3 first = cam.WorldToViewportPoint(rival.transform.position + Vector3.up * 1.2f);
            float yaw0 = follow.Yaw;
            yield return 2f;
            float turned = Mathf.DeltaAngle(yaw0, follow.Yaw);
            Vector3 vp = cam.WorldToViewportPoint(rival.transform.position + Vector3.up * 1.2f);
            float grown = CameraDistance() - normal;
            Check(follow.Framing && vp.z > 0f && vp.x >= 0.15f && vp.x <= 0.85f,
                  $"A los 2 s de la guardia el rival está en el 70 % central (x = {vp.x:F2}; al empezar {(first.z > 0f ? first.x.ToString("F2") : "detrás")})");
            Check(turned > 20f, $"La órbita gira hacia el rival ({turned:F0}°; el ratón no se movió)");
            Check(grown >= 0.5f && grown <= 0.7f, $"La cámara se aleja {grown:F2} m del hombro (0.5 a 0.7)");

            yield return ClearEnemies();
            yield return 2f;
            float back = CameraDistance();
            Check(!follow.Framing && Mathf.Abs(back - normal) <= 0.05f, $"Sin rival, a los 2 s vuelve a su distancia ({back:F2} m; normal {normal:F2} m)");

            // The parkour framing (GDD §15, 2026-11-17): a vault backs the camera off a little, it holds while the run goes on,
            // and it comes back afterwards
            yield return FreshPlayer();
            ParkourObstacleSpec mid = ParkourStandard.Spec(ParkourObstacleType.MediumVault);
            float front = ParkourTestCircuitBuilder.VaultFront;
            yield return Teleport(new Vector3(ParkourTestCircuitBuilder.MediumVaultX, Floor + OriginAboveFeet, front + 5.5f), 180f);
            yield return 1f;
            float before = CameraDistance();
            Check(!follow.ParkourFraming, $"Sin parkour la cámara no se aleja ({before:F2} m)");
            Visited.Clear();
            Keys(Key.LeftShift, Key.W);
            for (float t = 0f; t < 3f && _movement.transform.position.z - front > 2.4f; t += 0.02f) yield return 0.02f;
            yield return Tap(Key.Space, Key.LeftShift, Key.W);
            bool framed = false;
            for (float t = 0f; t < 2f && !(Visited.Contains(_movement.VaultState) && Current != _movement.VaultState); t += 0.02f)
            {
                framed |= follow.ParkourFraming;
                yield return 0.02f;
            }
            Keys();
            yield return 0.4f;
            float during = CameraDistance() - before;
            Check(Visited.Contains(_movement.VaultState) && framed && follow.ParkourFraming && during >= 0.25f && during <= 0.45f,
                  $"Durante el parkour la cámara se aleja un poco y se mantiene al terminar ({during:F2} m, 0.25 a 0.45; {VisitedNames()})");
            yield return 2.5f;
            float after = CameraDistance();
            Check(!follow.ParkourFraming && Mathf.Abs(after - before) <= 0.05f, $"Sin parkour, a los 2.5 s vuelve a su distancia ({after:F2} m; antes {before:F2} m)");
            yield return FreshPlayer();
        }
    }
}
