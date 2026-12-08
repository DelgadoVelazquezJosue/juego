using System.Collections;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Hit reactions by direction (decision P47): a blow from the front, the back, the left or the right makes the
    /// player and a light enemy step away from it (a mocap step of the ACCAD actor: back, forward or to the side), a
    /// heavy blow steps farther than a light one, and the control comes back no later than before (1.0 s, + 0.05).
    /// A blow while hanging from a ledge does not interrupt the hang, and a step back with a wall behind stops at it.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>Latest the player may still be in its reaction (s): the 1.0 s it had before P47, + 0.05.</summary>
        private const float ReactionControlBack = 1.05f;

        private static readonly HitSector[] Sectors = { HitSector.Front, HitSector.Back, HitSector.Left, HitSector.Right };

        /// <summary>Unit direction (flat) from a body toward a blow coming from <paramref name="sector"/>.</summary>
        private static Vector3 Toward(Transform body, HitSector sector)
        {
            switch (sector)
            {
                case HitSector.Back:  return -body.forward;
                case HitSector.Left:  return -body.right;
                case HitSector.Right: return body.right;
                default:              return body.forward;
            }
        }

        private static IEnumerator Reactions()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_padZone != null, "Reacciones (P47): está la pista de pruebas")) yield break;

            // The player, from each side
            float lightStep = 0f, heavyStep = 0f;
            foreach (HitSector sector in Sectors)
            {
                yield return FreshPlayer();
                yield return Teleport(Corridor(-30f));
                yield return 0.6f; // the last reaction's i-frames
                Transform body = _movement.transform;
                Vector3 from = body.position, away = -Toward(body, sector);
                _playerHealth.TakeDamage(10, from + Toward(body, sector) * 2f);
                bool hurt = Current == _movement.HurtState;
                yield return 0.06f;
                bool clip = AnimIs(HitDirection.Hash(sector, false));
                float t = 0.06f, step = 0f;
                for (; t < 2f && Current == _movement.HurtState; t += 0.02f)
                {
                    step = Mathf.Max(step, Vector3.Dot(body.position - from, away));
                    yield return 0.02f;
                }
                if (sector == HitSector.Front) lightStep = step;
                Check(hurt && clip && step >= 0.15f && t <= ReactionControlBack,
                      $"Reacciones, jugador, golpe {sector}: paso {step:F2} m alejándose del golpe (≥ 0.15) con su clip ({(clip ? "sí" : "no")}) y control de vuelta a {t:F2} s (≤ {ReactionControlBack:F2})");
            }

            // A heavy blow steps farther than a light one
            yield return FreshPlayer();
            yield return Teleport(Corridor(-30f));
            yield return 0.6f;
            {
                Transform body = _movement.transform;
                Vector3 from = body.position;
                _playerHealth.TakeDamage(25, from + body.forward * 2f);
                yield return 0.06f;
                bool clip = AnimIs(HitDirection.Hash(HitSector.Front, true));
                for (float t = 0f; t < 2f && Current == _movement.HurtState; t += 0.02f)
                {
                    heavyStep = Mathf.Max(heavyStep, Vector3.Dot(from - body.position, body.forward));
                    yield return 0.02f;
                }
                Check(clip && heavyStep > lightStep + 0.1f,
                      $"Reacciones: un golpe fuerte (25) hace retroceder más ({heavyStep:F2} m) que uno leve ({lightStep:F2} m), con su clip");
            }

            // A wall right behind: the step back stops at it (Review Focus 5)
            yield return FreshPlayer();
            yield return Teleport(Corridor(-30f));
            yield return 0.6f;
            {
                Transform body = _movement.transform;
                var cc = _movement.Controller;
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "PruebaTemporal";
                wall.layer = LayerMask.NameToLayer("Obstacle");
                wall.transform.SetPositionAndRotation(body.position - body.forward * (cc.radius + 0.3f + 0.25f), body.rotation);
                wall.transform.localScale = new Vector3(3f, 3f, 0.5f);
                Physics.SyncTransforms();
                _playerHealth.TakeDamage(25, body.position + body.forward * 2f);
                bool overlap = false;
                for (float t = 0f; t < 2f && Current == _movement.HurtState; t += 0.02f)
                {
                    Vector3 c = body.TransformPoint(cc.center);
                    float half = Mathf.Max(0f, cc.height * 0.5f - cc.radius);
                    foreach (Collider hit in Physics.OverlapCapsule(c + Vector3.up * half, c - Vector3.up * half, cc.radius - 0.02f, Solid, QueryTriggerInteraction.Ignore))
                        overlap |= hit.gameObject == wall;
                    yield return 0.02f;
                }
                Check(!overlap, "Reacciones: con un muro 0.3 m detrás, el paso atrás se detiene en él (sin meterse)");
                Object.Destroy(wall);
                yield return null;
            }

            // Hanging from a ledge, a blow does not interrupt the hang (Review Focus 4)
            yield return FreshPlayer();
            yield return Hang(new Vector3(ParkourTestCircuitBuilder.LedgeX, Floor + OriginAboveFeet, ParkourTestCircuitBuilder.LedgeFront + 0.75f));
            if (Check(Current == _movement.LedgeGrabState, "Reacciones: colgado de la cornisa"))
            {
                Visited.Clear();
                _playerHealth.TakeDamage(10, _movement.transform.position + _movement.CurrentLedge.Normal * 2f);
                yield return 0.5f;
                Check(Current == _movement.LedgeGrabState && !Visited.Contains(_movement.HurtState),
                      $"Reacciones: un golpe colgado no interrumpe el agarre (estados: {VisitedNames()})");
                Keys(UnityEngine.InputSystem.Key.S);
                yield return 0.3f;
                Keys();
                yield return 1.5f;
            }

            // A light enemy, from each side (the player away, outside the pad's zone: it stays on guard)
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 21f)), 180f);
            Enemy light = SpawnEnemy(EnemySetup.LightPrefab, Pad(-3f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.5f;
            foreach (HitSector sector in Sectors)
            {
                Transform body = light.transform;
                Vector3 from = body.position, away = -Toward(body, sector);
                light.Health.TakeDamage(10, from + Toward(body, sector) * 1.2f);
                yield return 0.05f;
                bool reacting = light.StateMachine.CurrentState == light.HitState && light.HitState.Reaction == HitDirection.Hash(sector, false);
                // Measured while it reacts: once it recovers, its AI walks (back to its post, around the player)
                float step = 0f;
                for (float t = 0f; t < 1.6f && light.StateMachine.CurrentState == light.HitState; t += 0.02f)
                {
                    step = Mathf.Max(step, Vector3.Dot(body.position - from, away));
                    yield return 0.02f;
                }
                Check(reacting && step >= 0.15f,
                      $"Reacciones, enemigo ligero, golpe {sector}: su clip ({(reacting ? "sí" : "no")}) y un paso de {step:F2} m alejándose (≥ 0.15)");
                yield return 1.0f;
            }
            yield return ClearEnemies();
            yield return WeaponReactions();
        }

        // ─── Reactions by weapon (P50, decision 5) ───────────────────────────────────

        /// <summary>One measured reaction: its kind and clip when it started, how far it stepped away and how long it lasted.</summary>
        private sealed class ReactionSample
        {
            public EnemyHitState.Kind Kind;
            public int Clip;
            public float Step, Duration, MaxSpeed;
            public override string ToString() => $"{Kind}, paso {Step:F2} m, {Duration:F2} s, máx {MaxSpeed:F1} m/s";
        }

        /// <summary>
        /// Strikes <paramref name="e"/> from 1.2 m in front with <paramref name="amount"/> (with <paramref name="kind"/>, or the
        /// untyped TakeDamage) and measures its reaction until it leaves its HitState, then waits for it to settle.
        /// </summary>
        private static IEnumerator SampleReaction(Enemy e, int amount, StrikeKind? kind, ReactionSample into)
        {
            // Every blow from the same place: the steps of the earlier ones (up to 2 m) would leave it at its zone's edge
            e.Agent.Warp(Pad(-3f, 0f));
            e.transform.rotation = Quaternion.identity;
            yield return 0.3f;
            Transform body = e.transform;
            Vector3 from = body.position, src = from + body.forward * 1.2f, away = -body.forward;
            if (kind.HasValue) e.Health.TakeDamage(amount, src, false, kind.Value);
            else e.Health.TakeDamage(amount, src);
            into.Kind = e.HitState.Current;
            into.Clip = e.HitState.Reaction;
            into.Step = 0f;
            into.MaxSpeed = 0f;
            float t = 0f;
            // Every frame: a jump of the body in one frame (a teleport) shows as its speed
            while (t < 5f && e.StateMachine.CurrentState == e.HitState)
            {
                Vector3 before = body.position;
                yield return null;
                t += Time.deltaTime;
                Vector3 moved = body.position - before;
                moved.y = 0f;
                if (Time.deltaTime > 0f) into.MaxSpeed = Mathf.Max(into.MaxSpeed, moved.magnitude / Time.deltaTime);
                into.Step = Mathf.Max(into.Step, Vector3.Dot(body.position - from, away));
            }
            into.Duration = t;
            yield return 1.0f;
            e.Health.Heal(1000);
        }

        private static IEnumerator WeaponReactions()
        {
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 21f)), 180f);

            // The heavy warrior (not knocked down by a heavy blow): the club pushes farther, the blade recovers sooner
            Enemy heavy = SpawnEnemy(EnemySetup.HeavyPrefab, Pad(-3f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.5f;
            var club = new ReactionSample();
            var blade = new ReactionSample();
            var plain = new ReactionSample();
            yield return SampleReaction(heavy, 30, StrikeKind.Club, club);
            yield return SampleReaction(heavy, 30, StrikeKind.Blade, blade);
            yield return SampleReaction(heavy, 30, null, plain);
            foreach ((string label, ReactionSample s) in new[] { ("kanabo", club), ("katana", blade), ("sin tipo", plain) })
                Check(s.MaxSpeed < TeleportSpeed,
                      $"Reacciones: el paso del pesado ({label}) no salta en un cuadro (máx {s.MaxSpeed:F1} m/s, < {TeleportSpeed:F0}; {s})");
            Check(club.Step >= blade.Step + 0.3f,
                  $"Armas (P50): el kanabo empuja más que la katana (kanabo: {club}; katana: {blade})");
            Check(blade.Duration <= club.Duration - 0.15f && blade.Duration <= plain.Duration - 0.15f,
                  $"Armas (P50): la reacción a la katana es más corta (katana: {blade}; kanabo: {club}; sin tipo: {plain})");
            var light30 = new ReactionSample();
            yield return SampleReaction(heavy, 30, StrikeKind.Club, light30);
            // "Not knocked down" counts only for a body that reacted (Kind keeps the last reaction's when there is none)
            Check(light30.Duration > 0.1f && light30.Kind != EnemyHitState.Kind.Knockdown,
                  $"Armas (P50): un golpe ligero de kanabo (30) hace reaccionar al pesado sin derribarlo ({light30})");

            // The club's heavy blow knocks the heavy warrior down; a blow on the ground does not restart it; it gets up
            {
                Vector3 src = heavy.transform.position + heavy.transform.forward * 1.2f;
                heavy.Health.TakeDamage(50, src, false, StrikeKind.Club);
                bool down = heavy.HitState.Current == EnemyHitState.Kind.Knockdown && heavy.StateMachine.CurrentState == heavy.HitState;
                yield return 0.6f;
                float elapsed = heavy.HitState.Elapsed;
                heavy.Health.TakeDamage(10, src, false, StrikeKind.Club);
                yield return 0.05f;
                bool kept = heavy.StateMachine.CurrentState == heavy.HitState && heavy.HitState.Elapsed > elapsed;
                bool gotUp = false;
                for (float t = 0f; t < 4.5f && heavy.StateMachine.CurrentState == heavy.HitState; t += 0.02f)
                {
                    gotUp |= heavy.HitState.GettingUp;
                    yield return 0.02f;
                }
                Check(down && kept && gotUp,
                      $"Armas (P50): el golpe fuerte del kanabo (50) derriba al pesado y se levanta (derribado {down}, sigue en el suelo tras otro golpe {kept}, se levanta {gotUp})");
                yield return 1.0f;
                heavy.Health.Heal(1000);
            }
            yield return ClearEnemies();

            // A boss is not knocked down by the club's heavy blow (50 < 30 % of its health)
            Enemy leader = SpawnEnemy(EnemySetup.LeaderPrefab, Pad(-3f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.5f;
            var boss = new ReactionSample();
            yield return SampleReaction(leader, 50, StrikeKind.Club, boss);
            Check(boss.Duration > 0.1f && boss.Kind != EnemyHitState.Kind.Knockdown, $"Armas (P50): el kanabo hace reaccionar a un jefe sin derribarlo ({boss})");
            yield return ClearEnemies();

            // The light warrior: the club's quick step even on a light blow; the blade never knocks it down; untyped as before
            Enemy light = SpawnEnemy(EnemySetup.LightPrefab, Pad(-3f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.5f;
            var quick = new ReactionSample();
            yield return SampleReaction(light, 10, StrikeKind.Club, quick);
            var lightStep = new ReactionSample();
            yield return SampleReaction(light, 10, null, lightStep);
            foreach ((string label, ReactionSample s) in new[] { ("leve", lightStep), ("kanabo", quick) })
                Check(s.MaxSpeed < TeleportSpeed,
                      $"Reacciones: el paso del ligero ({label}) no salta en un cuadro (máx {s.MaxSpeed:F1} m/s, < {TeleportSpeed:F0}; {s})");
            Check(quick.Clip == HitDirection.Hash(HitSector.Front, true),
                  $"Armas (P50): el kanabo usa el paso rápido aun con un golpe ligero (10) ({quick})");
            var cut = new ReactionSample();
            yield return SampleReaction(light, 35, StrikeKind.Blade, cut);
            Check(cut.Duration > 0.1f && cut.Kind == EnemyHitState.Kind.Heavy, $"Armas (P50): la katana (35) hace reaccionar al ligero sin derribarlo ({cut})");
            var untyped = new ReactionSample();
            yield return SampleReaction(light, 25, null, untyped);
            Check(untyped.Kind == EnemyHitState.Kind.Knockdown,
                  $"Armas (P50): sin tipo, el ligero sigue cayendo con un golpe fuerte (25) ({untyped})");
            yield return ClearEnemies();

            // The player's blow carries its weapon's kind
            if (_dummy == null) _dummy = Object.FindAnyObjectByType<TrainingDummy>();
            var weapons = _movement.GetComponent<WeaponHolder>();
            var katana = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);
            var kanabo = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KanaboData);
            if (!Check(_dummy != null && weapons != null && katana != null && kanabo != null,
                       "Armas (P50): el muñeco, el portador de armas, la katana y el kanabo")) yield break;
            var dummyHealth = _dummy.GetComponent<HealthSystem>();
            foreach ((WeaponData data, StrikeKind expected) in new[] { (katana, StrikeKind.Blade), (kanabo, StrikeKind.Club) })
            {
                yield return FreshPlayer();
                weapons.Equip(data);
                yield return FaceDummy(1.4f);
                StrikeKind seen = StrikeKind.Arrow;
                int hits = 0;
                System.Action<int, Vector3> onHit = (amount, source) => { seen = dummyHealth.LastHitKind; hits++; };
                dummyHealth.OnDamageReceived += onHit;
                try
                {
                    Keys(UnityEngine.InputSystem.Key.J);
                    yield return 0.06f;
                    Keys();
                    for (float t = 0f; t < 2f && hits == 0; t += 0.02f) yield return 0.02f;
                }
                finally { dummyHealth.OnDamageReceived -= onHit; }
                Check(hits > 0 && seen == expected,
                      $"Armas (P50): el golpe del jugador lleva el tipo de su arma ({data.name}: {(hits > 0 ? seen.ToString() : "no conectó")}, se esperaba {expected})");
                yield return 1.0f;
            }
            weapons.Equip(null);
            yield return FreshPlayer();
        }
    }
}
