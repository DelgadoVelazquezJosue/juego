using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds the enemies of the GDD (§12, §13; decisions P40, P42, P43), each on its model (CharacterModelSetup):
    /// the light warrior the Ninja Raw Scan, the light archer the Cult Member and the heavy archer the Night Hunter
    /// (the three rigged to Ch45's skeleton, P43); the heavy warrior and the two bosses the samurai of Xiaoyuyao,
    /// dressed per type with its clan's colours. With the weapon models in their hands (HandGrip), the EnemyAnimator
    /// controller and the EnemyData of each archetype with its attacks measured on its own model:
    ///  1. Imports the Quaternius takes the enemies use (the list is PlayerAnimationSetup's: both setups
    ///     share the UAL importers).
    ///  2. Builds Assets/Characters/Enemy/EnemyAnimator.controller: the player's measured locomotion blend
    ///     (its idle swapped for the combat idle) and dodge, guard, hit reactions, death, the bow shot and one
    ///     state per attack clip.
    ///  3. Builds the six prefabs (Assets/Prefabs/Enemies): light and heavy warrior, light and heavy archer, the
    ///     rival clan's leader and the Commander. The light warrior holds a katana and drops it when it dies, the
    ///     heavy one a kanabo (dropped too), the archers a bow in their left hand, a quiver on their back (the Night
    ///     Hunter's is modelled on it) and a tantō they draw when the player catches them (hidden until then), the
    ///     bosses a katana they keep (GDD §12, §13). Since P53 a seventh, the unarmed ninja raider: its fists and
    ///     feet strike (EnemyAttack.limb), with the player's karate clips.
    ///     Root at the feet: NavMeshAgent, kinematic Rigidbody, the hit capsule on
    ///     layer Enemy (what the player's blows sweep), a body capsule on Default (what stops the player's
    ///     CharacterController: Player and Enemy do not collide), HealthSystem, EnemyPerception,
    ///     EnemyAnimator, EnemyWeapon and Enemy; the model under "Model" with EnemyRootMotion.
    ///  4. Measures every attack on the prefab's own model and weapon (AnimationMode sampling): the strike
    ///     window is where the weapon's tip moves at half its peak speed or more around the peak (relative
    ///     to the hips, so the body's travel does not count), the reach is how far in front of the start the
    ///     tip gets during the window (with the clip's travel), the bow's release is the start of the drawing
    ///     hand's fastest motion. Writes the EnemyData assets (Assets/Data/Enemies) with GDD values.
    ///  5. Contact sheets of every attack with its window (Logs/EnemyClips/&lt;state&gt;.png) and a lineup of
    ///     the prefabs (Logs/EnemyClips/lineup.png) for visual review.
    /// Menu: Tools → Warrior Woke → Configurar Enemigos. Batch: -executeMethod
    /// WarriorWoke.EditorTools.EnemySetup.SetupBatch. Run after CharacterModelSetup (the models) and WeaponSetup
    /// (the weapons they drop).
    /// </summary>
    internal static class EnemySetup
    {
        public const string Folder         = "Assets/Characters/Enemy";
        public const string ControllerPath = Folder + "/EnemyAnimator.controller";
        public const string MaterialsFolder = Folder + "/Materials";
        public const string DataFolder     = "Assets/Data/Enemies";
        public const string PrefabFolder   = "Assets/Prefabs/Enemies";
        private const string ReviewFolder  = "Logs/EnemyClips";
        private const string Tag           = "[EnemySetup]";

        private const string ModelPath        = CharacterModelSetup.SamuraiPath;
        private const string PlayerController = "Assets/Characters/Player/PlayerAnimator.controller";
        private const string Ual1             = "Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx";
        private const string Ual2             = "Assets/ThirdParty/Quaternius/Animations/UAL2_Standard.fbx";
        private const string LowPolyCombat    = "Assets/LowPoly/Animations/Combat/";
        private const string LowPolyMove      = "Assets/LowPoly/Animations/Movement/";
        private const string Cmu              = "Assets/ThirdParty/CMU/Animations/";
        private const string CmuSword         = Cmu + "CMU_02_07_Swordplay.fbx";
        private const string Accad            = "Assets/ThirdParty/ACCAD/Animations/";
        /// <summary>The arms-only mask of the enemies' stance layer (P44).</summary>
        public const string StanceMaskPath   = Folder + "/PosturaBrazos.mask";

        /// <summary>Horizontal radius (m) of a human target: the reach counts the tip reaching its front.</summary>
        private const float TargetRadius = 0.35f;

        /// <summary>Metres the blade must go into the target's body for the reach to count it.</summary>
        private const float ReachMargin = 0.1f;

        /// <summary>
        /// Farthest centre (m ahead) of a body of radius TargetRadius straight ahead that the point
        /// <paramref name="q"/> (relative to the attacker) touches, or 0 if it is too far aside.
        /// </summary>
        private static float Touch(Vector3 q, Vector3 forward, Vector3 right, float radius = TargetRadius)
        {
            float f = Vector3.Dot(q, forward), l = Vector3.Dot(q, right);
            if (Mathf.Abs(l) >= radius) return 0f;
            return f + Mathf.Sqrt(radius * radius - l * l);
        }

        /// <summary>Heights (m above the floor) of a standing body the reach is measured in.</summary>
        private const float BodyLow = 0.4f, BodyHigh = 1.8f;

        /// <summary>Travel (m) of an attack clip from which its step moves the body (root motion).</summary>
        private const float StepTravel = 0.15f;

        /// <summary>Seconds of the enemy's dodge (EnemyDodgeState).</summary>
        private const float DodgeTime = 0.5f;

        // ─── Prefab paths (the area builder and the tests place them) ───────────────

        public const string LightPrefab     = PrefabFolder + "/Enemigo_Ligero.prefab";
        public const string HeavyPrefab     = PrefabFolder + "/Enemigo_Pesado.prefab";
        public const string ArcherPrefab    = PrefabFolder + "/Enemigo_Arquero.prefab";
        public const string HeavyArcherPrefab = PrefabFolder + "/Enemigo_ArqueroPesado.prefab";
        public const string LeaderPrefab    = PrefabFolder + "/Jefe_LiderClan.prefab";
        public const string CommanderPrefab = PrefabFolder + "/Jefe_Comandante.prefab";
        public const string RaiderPrefab    = PrefabFolder + "/Enemigo_Asaltante.prefab";

        // ─── Attack clips (one Animator state each) ─────────────────────────────────

        private readonly struct AttackClip
        {
            public readonly string State, File, Clip;
            public readonly bool Bow;
            /// <summary>An unarmed blow (P53): the fist or the foot that strikes; LastBone: the held weapon.</summary>
            public readonly HumanBodyBones Limb;
            /// <summary>CMU or ACCAD mocap: its state plays with the Humanoid Foot IK.</summary>
            public bool FootIK => File.StartsWith(Cmu) || File.StartsWith(Accad);
            /// <summary>A CMU weapon blow: the weapon is held with both hands (P44).</summary>
            public bool TwoHanded => File.StartsWith(Cmu) && Limb == HumanBodyBones.LastBone;

            public AttackClip(string state, string file, string clip, bool bow = false, HumanBodyBones limb = HumanBodyBones.LastBone)
            {
                State = state; File = file; Clip = clip; Bow = bow; Limb = limb;
            }
        }

        // P44: each weapon moves its own way. The light warrior keeps the one-handed cuts of Quaternius (a ninja's
        // quick sword); the bosses fight with the katana's two-handed cuts (CMU, the player's school); the heavy
        // warrior swings its kanabo with the whole body (CMU chop and swing, the LowPoly overhead slam); the
        // archer's tantō slashes and stabs short (LowPoly one-handed slash, the cross as a thrust)
        private static readonly AttackClip[] AttackClips =
        {
            new AttackClip("Corte_A", Ual2, "Sword_Regular_A"),
            new AttackClip("Corte_B", Ual2, "Sword_Regular_B"),
            new AttackClip("Corte_C", Ual2, "Sword_Regular_C"),
            new AttackClip("Estocada", Ual2, "Sword_Dash"),
            new AttackClip("Tajo", Ual1, "Sword_Attack"),
            new AttackClip("Golpe_Alto", LowPolyCombat + "MeleeAttack_TwoHanded.fbx", "MeleeAttack_TwoHanded"),
            new AttackClip("Embestida", Ual2, "Shield_Dash"),
            new AttackClip(EnemyAnimator.ShootName, LowPolyCombat + "BowShot.fbx", "BowShot", true),
            new AttackClip("Katana_Kesa", CmuSword, CombatTimings.KatanaKesaClip),
            new AttackClip("Katana_Gyaku", CmuSword, CombatTimings.KatanaGyakuClip),
            new AttackClip("Katana_Yoko", CmuSword, CombatTimings.KatanaYokoClip),
            new AttackClip("Katana_Men", CmuSword, CombatTimings.KatanaMenClip),
            new AttackClip("Kanabo_Golpe", Cmu + "CMU_79_01_ChopWood.fbx", CombatTimings.KanaboChopClip),
            new AttackClip("Tanto_Tajo", LowPolyCombat + "MeleeAttack_OneHanded.fbx", "MeleeAttack_OneHanded"),
            new AttackClip("Tanto_Estocada", Ual1, CombatTimings.CrossClip),
            // P53: the raider's karate, the player's own blows (CMU subject 135 and the ACCAD hook), with the fist or foot that strikes
            new AttackClip("Karate_OiZuki_D", Cmu + "CMU_135_09_Oizuki.fbx", CombatTimings.OiZukiRClip, limb: HumanBodyBones.RightHand),
            new AttackClip("Karate_OiZuki_I", Cmu + "CMU_135_09_Oizuki.fbx", CombatTimings.OiZukiLClip, limb: HumanBodyBones.LeftHand),
            new AttackClip("Karate_Gancho", Accad + "ACCAD_E6_HookRight.fbx", CombatTimings.HookClip, limb: HumanBodyBones.RightHand),
            new AttackClip("Karate_Mawashi", Cmu + "CMU_135_07_Mawashigeri.fbx", CombatTimings.MawashiClip, limb: HumanBodyBones.RightFoot),
            new AttackClip("Karate_Yoko", Cmu + "CMU_135_11_Yokogeri.fbx", CombatTimings.YokoClip, limb: HumanBodyBones.RightFoot),
        };

        // ─── Archetypes ─────────────────────────────────────────────────────────────

        /// <summary>One attack of an archetype: its clip state and the GDD/design values; the phases are measured.</summary>
        private readonly struct AttackSpec
        {
            public readonly string Name, State;
            public readonly float Rate, WindupHold, VulnerableAfter;
            public readonly int Damage, Next;
            public readonly bool Heavy, RootMotion, BodyHit;
            public AttackSpec(string name, string state, int damage, float rate, int next = -1, bool heavy = false,
                              float hold = 0f, float vulnerable = 0f, bool rootMotion = false, bool bodyHit = false)
            {
                Name = name; State = state; Damage = damage; Rate = rate; Next = next; Heavy = heavy;
                WindupHold = hold; VulnerableAfter = vulnerable; RootMotion = rootMotion; BodyHit = bodyHit;
            }
        }

        private sealed class Archetype
        {
            public string Name, Prefab, Asset;
            public EnemyKind Kind;
            public BossStyle Boss;
            public EnemyWeaponKind Weapon;
            /// <summary>Its model rigged to Ch45's skeleton (P43); null: the samurai of Xiaoyuyao.</summary>
            public CharacterModelSetup.RiggedModel Model;
            /// <summary>Its colours on the samurai (CharacterModelSetup.Clans; null: the original red).</summary>
            public string Clan;
            /// <summary>Its sounds (FeedbackSetup's CharacterSounds); null: its own (Asset).</summary>
            public string Sounds;
            /// <summary>Its model wears its own quiver (the Night Hunter): no quiver prefab on its back.</summary>
            public bool WornQuiver;
            /// <summary>The weapon it leaves when it dies (a WeaponData asset; null: none).</summary>
            public string Drop;
            public float Scale = 1f;
            public System.Action<EnemyData> Tune;
            public AttackSpec[] Attacks;
        }

        private static readonly Archetype[] Archetypes =
        {
            // GDD §12: 80 HP, 12 per cut. Comes in fast, chains cuts, dodges; weak to heavy blows and to
            // the answer after a block or a dodge. Every blow flinches it (poise below the player's jab)
            new Archetype
            {
                Name = "Guerrero ligero", Prefab = LightPrefab, Asset = "Ligero", Kind = EnemyKind.Light, Weapon = EnemyWeaponKind.Katana,
                Model = CharacterModelSetup.Ninja, Drop = WeaponSetup.KatanaData,
                Tune = d =>
                {
                    d.maxHealth = 80; d.poise = 10; d.iFrames = 0.1f;
                    d.walkSpeed = 1.6f; d.runSpeed = 4.6f; d.strafeSpeed = 2.0f; d.turnRate = 600f;
                    // Close: it waits inside its first cut's reach (2.3 m), so it opens with the combo
                    d.preferredMin = 1.5f; d.preferredMax = 2.3f; d.attackIntervalMin = 0.7f; d.attackIntervalMax = 1.3f; // P58: was 0.5–1.1
                    d.blockChance = 0.05f; d.dodgeChance = 0.35f; d.punishChance = 0.6f; d.guardDamageKept = 0.3f;
                    d.stance = EnemyStance.OneHandedSword; d.dodgeSlides = false; d.knockedDownByHeavy = true;
                },
                Attacks = new[]
                {
                    new AttackSpec("Corte 1", "Corte_A", 12, 1.15f, next: 1, vulnerable: 0.15f),
                    new AttackSpec("Corte 2", "Corte_B", 12, 1.15f, next: 2, vulnerable: 0.15f),
                    new AttackSpec("Corte 3", "Corte_C", 12, 1.1f, vulnerable: 0.35f),
                    new AttackSpec("Estocada", "Estocada", 12, 1.0f, vulnerable: 0.4f, rootMotion: true),
                },
            },
            // GDD §12: 150 HP, 25 per blow. Advances slowly, blocks, charges; every blow is telegraphed (the
            // wind-up is held) and leaves an opening. Light blows hurt it but do not interrupt it
            new Archetype
            {
                Name = "Guerrero pesado", Prefab = HeavyPrefab, Asset = "Pesado", Kind = EnemyKind.Heavy, Weapon = EnemyWeaponKind.Kanabo,
                Clan = "Pesado", Drop = WeaponSetup.KanaboData, Scale = 1.12f,
                Tune = d =>
                {
                    d.maxHealth = 150; d.poise = 45; d.iFrames = 0.1f;
                    d.walkSpeed = 1.3f; d.runSpeed = 3.0f; d.strafeSpeed = 1.2f; d.turnRate = 300f;
                    // It waits inside its blows' reach (the high blow 1.76 m with the kanabo, P42; the chop 1.0 m, P44):
                    // closing in from farther it would only ever meet the charge's reach first
                    d.preferredMin = 1.0f; d.preferredMax = 1.6f; d.attackIntervalMin = 1.3f; d.attackIntervalMax = 2.1f;
                    d.blockChance = 0.35f; d.dodgeChance = 0f; d.punishChance = 0.3f; d.guardDamageKept = 0.2f;
                    d.stance = EnemyStance.Kanabo; d.dodgeSlides = false; d.knockedDownByHeavy = false;
                },
                // P44: the kanabo's own blows (its sword cut went): the overhead slam, the woodcutter's chop and the
                // charge. (The CMU swing, the player's, measured −0.1 m on the samurai: the line of its hands turns
                // the club backward through the swing on that model's proportions)
                Attacks = new[]
                {
                    new AttackSpec("Golpe alto", "Golpe_Alto", 25, 0.85f, heavy: true, hold: 0.45f, vulnerable: 0.8f),
                    new AttackSpec("Golpe descendente", "Kanabo_Golpe", 25, 1.1f, heavy: true, hold: 0.35f, vulnerable: 0.6f),
                    new AttackSpec("Embestida", "Embestida", 25, 0.95f, heavy: true, hold: 0.55f, vulnerable: 1.0f, rootMotion: true, bodyHit: true),
                },
            },
            // GDD §12: 50 HP, 10 per arrow. Keeps its distance and looks for high ground; weak up close
            new Archetype
            {
                Name = "Arquero ligero", Prefab = ArcherPrefab, Asset = "Arquero", Kind = EnemyKind.Archer, Weapon = EnemyWeaponKind.Bow,
                Model = CharacterModelSetup.CultMemberBody,
                Tune = d =>
                {
                    d.maxHealth = 50; d.poise = 10; d.iFrames = 0.1f;
                    d.walkSpeed = 1.6f; d.runSpeed = 4.2f; d.strafeSpeed = 1.8f; d.turnRate = 480f;
                    d.sightRange = 26f; d.sightAngle = 75f; d.hearingRange = 9f;
                    d.preferredMin = 7f; d.preferredMax = 15f; d.attackIntervalMin = 1.4f; d.attackIntervalMax = 2.2f;
                    d.blockChance = 0f; d.dodgeChance = 0.3f; d.punishChance = 0f;
                    d.arrowDamage = 10; d.arrowSpeed = 28f; d.aimTime = 0.7f; d.retreatDistance = 5f;
                    // P42: caught up close it draws its tantō; with the player far again, back to the bow. Still
                    // weak up close (GDD §12): short cuts of 8 with an opening after them
                    d.meleeEnterDistance = 3f; d.meleeExitDistance = 6f; d.meleePreferredMin = 1f; d.meleePreferredMax = 1.6f;
                    d.stance = EnemyStance.None; d.dodgeSlides = false; d.knockedDownByHeavy = true;
                },
                // P44: the tantō's own moves (it borrowed the light warrior's cuts): a short slash and a thrust
                Attacks = new[]
                {
                    new AttackSpec("Disparo", EnemyAnimator.ShootName, 10, 1.0f),
                    new AttackSpec("Tajo corto", "Tanto_Tajo", 8, 1.3f, next: 2, vulnerable: 0.3f),
                    new AttackSpec("Puñalada", "Tanto_Estocada", 8, 1.2f, vulnerable: 0.5f),
                },
            },
            // P43 (2026-10-14): the GDD's archer in a heavier build, the Night Hunter. Same behaviour (bow at range,
            // the tantō when caught up close, back to the bow when the player leaves) with more life and harder
            // arrows, slower on its feet and in its draw; a light blow no longer flinches it
            new Archetype
            {
                Name = "Arquero pesado", Prefab = HeavyArcherPrefab, Asset = "ArqueroPesado", Kind = EnemyKind.Archer, Weapon = EnemyWeaponKind.Bow,
                Model = CharacterModelSetup.NightHunter, Sounds = "Arquero", WornQuiver = true,
                Tune = d =>
                {
                    d.maxHealth = 80; d.poise = 25; d.iFrames = 0.1f;
                    d.walkSpeed = 1.4f; d.runSpeed = 3.6f; d.strafeSpeed = 1.5f; d.turnRate = 400f;
                    d.sightRange = 26f; d.sightAngle = 75f; d.hearingRange = 9f;
                    d.preferredMin = 7f; d.preferredMax = 15f; d.attackIntervalMin = 1.8f; d.attackIntervalMax = 2.6f;
                    d.blockChance = 0f; d.dodgeChance = 0.15f; d.punishChance = 0f;
                    d.arrowDamage = 14; d.arrowSpeed = 30f; d.aimTime = 0.9f; d.retreatDistance = 5f;
                    d.meleeEnterDistance = 3f; d.meleeExitDistance = 6f; d.meleePreferredMin = 1f; d.meleePreferredMax = 1.6f;
                    d.stance = EnemyStance.None; d.dodgeSlides = false; d.knockedDownByHeavy = true;
                },
                Attacks = new[]
                {
                    new AttackSpec("Disparo", EnemyAnimator.ShootName, 14, 0.9f),
                    new AttackSpec("Tajo corto", "Tanto_Tajo", 10, 1.2f, next: 2, vulnerable: 0.35f),
                    new AttackSpec("Puñalada", "Tanto_Estocada", 10, 1.1f, vulnerable: 0.55f),
                },
            },
            // GDD §13: the rival clan's leader (world 1 boss), 300 HP, 15–25. Presses and punishes mistakes:
            // combos, heavy blows, guards, dodges and lunges; open after its heavy blows
            new Archetype
            {
                Name = "Líder del clan rival", Prefab = LeaderPrefab, Asset = "LiderClan", Kind = EnemyKind.Boss, Boss = BossStyle.ClanLeader,
                Weapon = EnemyWeaponKind.Katana, Clan = null, Scale = 1.05f,
                Tune = d =>
                {
                    d.maxHealth = 300; d.poise = 35; d.iFrames = 0.1f;
                    d.walkSpeed = 1.7f; d.runSpeed = 5.0f; d.strafeSpeed = 2.2f; d.turnRate = 600f;
                    d.sightRange = 30f; d.sightAngle = 90f; d.hearingRange = 12f; d.loseTime = 6f;
                    // It presses: it waits inside its katana's cuts (P44: the CMU swordsman's diagonal and overhead
                    // cuts reach ~1.0 m, so it waits at 0.92 m; at 1.08 m it could only open with the lunge)
                    d.preferredMin = 0.8f; d.preferredMax = 1.0f; d.attackIntervalMin = 0.6f; d.attackIntervalMax = 1.2f;
                    d.blockChance = 0.25f; d.dodgeChance = 0.25f; d.punishChance = 0.75f; d.guardDamageKept = 0.2f;
                    d.stance = EnemyStance.Katana; d.dodgeSlides = true; d.knockedDownByHeavy = false;
                },
                // P44: a swordsman of the katana (the two-handed cuts of the player's school), the lunge, and the
                // overhead cut as its heavy blow
                Attacks = new[]
                {
                    new AttackSpec("Corte diagonal", "Katana_Kesa", 15, 1.6f, next: 1, vulnerable: 0.1f),
                    new AttackSpec("Corte diagonal inverso", "Katana_Gyaku", 15, 1.6f, next: 2, vulnerable: 0.1f),
                    new AttackSpec("Corte horizontal", "Katana_Yoko", 18, 1.5f, vulnerable: 0.3f),
                    new AttackSpec("Estocada", "Estocada", 18, 1.1f, vulnerable: 0.4f, rootMotion: true),
                    new AttackSpec("Corte vertical", "Katana_Men", 25, 1.25f, heavy: true, hold: 0.3f, vulnerable: 1.1f),
                },
            },
            // GDD §13: the Commander (final boss), 450 HP, 20–30. Adapts its attacks to the player's style
            // (Enemy.HeavyBias, WindupHold, BlockChance); only small openings after its attacks
            new Archetype
            {
                Name = "El Comandante", Prefab = CommanderPrefab, Asset = "Comandante", Kind = EnemyKind.Boss, Boss = BossStyle.Commander,
                Weapon = EnemyWeaponKind.Katana, Clan = "Comandante", Scale = 1.08f,
                Tune = d =>
                {
                    d.maxHealth = 450; d.poise = 40; d.iFrames = 0.1f;
                    d.walkSpeed = 1.7f; d.runSpeed = 5.2f; d.strafeSpeed = 2.4f; d.turnRate = 720f;
                    d.sightRange = 30f; d.sightAngle = 90f; d.hearingRange = 12f; d.loseTime = 6f;
                    // It waits inside its overhead cut's reach (1.0 m, P44): the blow it answers a blocking player with
                    d.preferredMin = 0.85f; d.preferredMax = 1.0f; d.attackIntervalMin = 0.5f; d.attackIntervalMax = 1.0f;
                    d.blockChance = 0.3f; d.dodgeChance = 0.3f; d.punishChance = 0.8f; d.guardDamageKept = 0.15f;
                    d.stance = EnemyStance.Katana; d.dodgeSlides = true; d.knockedDownByHeavy = false;
                },
                // P44: the katana's cuts, quicker than the leader's, the lunge, the overhead cut and a fast one-handed slash
                Attacks = new[]
                {
                    new AttackSpec("Corte diagonal", "Katana_Kesa", 20, 1.7f, next: 1),
                    new AttackSpec("Corte diagonal inverso", "Katana_Gyaku", 22, 1.7f, next: 2),
                    new AttackSpec("Corte horizontal", "Katana_Yoko", 24, 1.6f, vulnerable: 0.2f),
                    new AttackSpec("Estocada", "Estocada", 24, 1.15f, vulnerable: 0.25f, rootMotion: true),
                    new AttackSpec("Corte vertical", "Katana_Men", 30, 1.35f, heavy: true, hold: 0.25f, vulnerable: 0.45f),
                    new AttackSpec("Tajo", "Tajo", 26, 1.1f, vulnerable: 0.3f),
                },
            },
            // P53: the ninja raider of the opening, unarmed (out of the GDD's table, like the heavy archer). Quick and
            // fragile: punches and kicks of 8 to 14, a guard and a dodge now and then, every blow flinches it; it leaves nothing
            new Archetype
            {
                Name = "Asaltante ninja", Prefab = RaiderPrefab, Asset = "Asaltante", Kind = EnemyKind.Light, Weapon = EnemyWeaponKind.Unarmed,
                Model = CharacterModelSetup.Ninja, Sounds = "Ligero",
                Tune = d =>
                {
                    d.maxHealth = 60; d.poise = 10; d.iFrames = 0.1f;
                    d.walkSpeed = 1.6f; d.runSpeed = 4.6f; d.strafeSpeed = 2.0f; d.turnRate = 600f;
                    // Up close: it waits inside the reach of its punches
                    d.preferredMin = 0.9f; d.preferredMax = 1.3f; d.attackIntervalMin = 0.8f; d.attackIntervalMax = 1.4f; // P58: was 0.6–1.2
                    d.blockChance = 0.2f; d.dodgeChance = 0.3f; d.punishChance = 0.5f; d.guardDamageKept = 0.3f;
                    d.stance = EnemyStance.None; d.dodgeSlides = false; d.knockedDownByHeavy = true;
                },
                Attacks = new[]
                {
                    new AttackSpec("Oi-zuki derecho", "Karate_OiZuki_D", 8, 1.2f, next: 1, vulnerable: 0.15f),
                    new AttackSpec("Oi-zuki izquierdo", "Karate_OiZuki_I", 8, 1.2f, vulnerable: 0.3f),
                    new AttackSpec("Gancho", "Karate_Gancho", 10, 1.2f, vulnerable: 0.3f),
                    new AttackSpec("Mawashi-geri", "Karate_Mawashi", 14, 1.3f, heavy: true, hold: 0.3f, vulnerable: 0.6f),
                    new AttackSpec("Yoko-geri", "Karate_Yoko", 12, 1.0f, vulnerable: 0.45f),
                },
            },
        };

        // ─── Entry points ───────────────────────────────────────────────────────────

        [MenuItem("Tools/Warrior Woke/Configurar Enemigos")]
        private static void SetupMenu() => Setup();

        public static void SetupBatch()
        {
            bool ok = false;
            try { ok = Setup(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        // The outline that warns of an enemy blow (P46, AttackWarning): White for a quick one, Golden Glow and wider for
        // a heavy one (the game's palette)
        private const string WarningShader      = "Assets/Art/VFX/ThreatOutline.shader";
        internal const string QuickWarningPath  = "Assets/Art/VFX/Aviso_Rapido.mat";
        internal const string HeavyWarningPath  = "Assets/Art/VFX/Aviso_Pesado.mat";

        /// <summary>The warning outline's material at <paramref name="path"/>, created or updated.</summary>
        private static Material WarningMaterial(string path, Color color, float width)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Shader>(WarningShader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_OutlineColor", color);
            mat.SetFloat("_OutlineWidth", width);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static bool Setup()
        {
            PlayerAnimationSetup.ConfigureQuaternius();
            EnsureFolder(Folder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(DataFolder);
            EnsureFolder(PrefabFolder);
            Directory.CreateDirectory(ReviewFolder);

            foreach (Archetype a in Archetypes)
            {
                Avatar avatar = LoadAvatar(ModelOf(a));
                if (avatar == null || !avatar.isHuman || AssetDatabase.LoadAssetAtPath<GameObject>(ModelOf(a)) == null)
                {
                    Debug.LogError($"{Tag} Falta el Avatar Humanoid de {ModelOf(a)}: corre 'Configurar Modelos de Personajes y Armas'.");
                    return false;
                }
            }

            AnimatorController controller = BuildController(out float fastest, out Dictionary<string, AnimationClip> clips);
            if (controller == null) return false;
            var materials = new SharedMaterials();
            float switchTime = clips[EnemyAnimator.DrawDaggerName].length;
            bool ok = true;
            var ci = CultureInfo.InvariantCulture;
            var csv = new StringBuilder("enemigo,ataque,estado,duracion,ritmo,inicio,fin,ventana_s,alcance,avance,altura_punta,danio\n");
            foreach (Archetype a in Archetypes)
            {
                EnemyData data = LoadOrCreateData(a, switchTime);
                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelOf(a));
                if (!BuildPrefab(a, controller, LoadAvatar(ModelOf(a)), modelAsset, materials, fastest, data)) { ok = false; continue; }
                ok &= MeasureAttacks(a, data, clips, csv, ci);
            }
            File.WriteAllText(Path.Combine(ReviewFolder, "ataques.csv"), csv.ToString());
            RenderLineup();
            // A review sheet: its failure must not stop the setup
            try { RenderPoses(controller, clips); }
            catch (System.Exception e) { Debug.LogWarning($"{Tag} No se pudo generar poses.png: {e.Message}"); }
            AssetDatabase.SaveAssets();
            ok &= Validate();
            Debug.Log(ok ? $"{Tag} Enemigos listos: {Archetypes.Length} prefabs en {PrefabFolder}, datos en {DataFolder}, hojas en {ReviewFolder}."
                         : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Controller ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The enemies' controller, rebuilt in place (the prefabs keep its GUID). The locomotion and the dodge
        /// are copies of the player's measured blends; the actions are plain states the AI cross-fades to.
        /// </summary>
        private static AnimatorController BuildController(out float fastest, out Dictionary<string, AnimationClip> clips)
        {
            fastest = 4f;
            clips = new Dictionary<string, AnimationClip>();
            var player = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerController);
            BlendTree playerLoco = FindTree(player, PlayerAnimatorIds.LocomotionName);
            BlendTree playerSlide = FindTree(player, PlayerAnimatorIds.DodgeName);
            BlendTree playerSlideOut = FindTree(player, PlayerAnimatorIds.DodgeOutName);
            if (playerLoco == null || playerSlide == null || playerSlideOut == null)
            {
                Debug.LogError($"{Tag} {PlayerController} no tiene los blends Locomotion, Dodge y DodgeOut: corre 'Configurar Animaciones del Jugador'.");
                return null;
            }

            foreach (AttackClip c in AttackClips)
            {
                AnimationClip clip = LoadClip(c.File, c.Clip);
                if (clip == null) return null;
                clips[c.State] = clip;
            }
            AnimationClip combatIdle = LoadClip(LowPolyCombat + "IdleCombat.fbx", "IdleCombat");
            AnimationClip block = LoadClip(Ual2, "Sword_Block");
            AnimationClip[] reactions = HitDirection.States.Select(s => PlayerAnimationSetup.LoadReactionStep(s.Clip)).ToArray();
            if (reactions.Any(r => r == null)) return null;
            AnimationClip knockback = LoadClip(Ual2, "Hit_Knockback");
            AnimationClip death = LoadClip(Ual1, PlayerAnimatorIds.DeathClip);
            AnimationClip guardUp = LoadClip(Ual1, "Punch_Enter");
            // P44: a parried blow's broken guard, getting up from the floor, a death falling forward, the rolls (the
            // light warrior's and the archers' dodge: the player's dodge is a slide since P44) and the guards
            AnimationClip stagger = LoadClip(Ual2, "Idle_Shield_Break");
            AnimationClip getUp = LoadClip(Ual2, "LayToIdle");
            AnimationClip deathForward = LoadClip(LowPolyCombat + "Death.fbx", "Death");
            AnimationClip rollF = LoadClip(LowPolyMove + "RollForward.fbx", "RollForward"), rollB = LoadClip(LowPolyMove + "RollBackward.fbx", "RollBackward");
            AnimationClip rollL = LoadClip(LowPolyMove + "RollLeft.fbx", "RollLeft"), rollR = LoadClip(LowPolyMove + "RollRight.fbx", "RollRight");
            AnimationClip swordGuard = LoadClip(Ual1, "Sword_Idle");
            AnimationClip katanaGuard = LoadClip(CmuSword, CombatTimings.KatanaGuardClip);
            AnimationClip kanaboGuard = LoadClip(Cmu + "CMU_124_07_BaseballSwing.fbx", CombatTimings.KanaboGuardClip);
            AnimationClip kneel = LoadClip(Ual1, "Fixing_Kneeling");   // (2026-11-28) a boss waits in meditation, the pose held
            AnimationClip sit = LoadClip(Ual1, "Sitting_Idle");        // (2026-11-29) the capital's troops sit drinking
            if (combatIdle == null || block == null || knockback == null || death == null || guardUp == null ||
                stagger == null || getUp == null || deathForward == null || rollF == null || rollB == null || rollL == null || rollR == null ||
                swordGuard == null || katanaGuard == null || kanaboGuard == null || kneel == null || sit == null) return null;
            clips[EnemyAnimator.DrawDaggerName] = guardUp;

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (AnimatorControllerParameter p in controller.parameters) controller.RemoveParameter(p);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
                if (sub is BlendTree) Object.DestroyImmediate(sub, true);

            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = "LocomotionRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("DodgeX", AnimatorControllerParameterType.Float);
            controller.AddParameter("DodgeY", AnimatorControllerParameterType.Float);

            // Locomotion: the player's blend (clips at their measured ground velocity), the idle a combat stance
            BlendTree loco = CopyTree(playerLoco, controller, EnemyAnimator.LocomotionName);
            var children = loco.children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].position == Vector2.zero) children[i].motion = combatIdle;
                fastest = Mathf.Max(fastest, children[i].position.magnitude);
            }
            loco.children = children;
            AnimatorState locomotion = sm.AddState(EnemyAnimator.LocomotionName, new Vector3(250f, 0f, 0f));
            locomotion.motion = loco;
            locomotion.speedParameter = "LocomotionRate";
            locomotion.speedParameterActive = true;
            sm.defaultState = locomotion;

            // The roll (LowPoly, by direction), fitted to the dodge's time
            var dodgeTree = new BlendTree { name = EnemyAnimator.DodgeName, hideFlags = HideFlags.HideInHierarchy, blendType = BlendTreeType.SimpleDirectional2D,
                                            blendParameter = "DodgeX", blendParameterY = "DodgeY" };
            AssetDatabase.AddObjectToAsset(dodgeTree, controller);
            dodgeTree.AddChild(rollF, new Vector2(0f, 1f));
            dodgeTree.AddChild(rollB, new Vector2(0f, -1f));
            dodgeTree.AddChild(rollL, new Vector2(-1f, 0f));
            dodgeTree.AddChild(rollR, new Vector2(1f, 0f));
            AnimatorState dodge = sm.AddState(EnemyAnimator.DodgeName, new Vector3(250f, 80f, 0f));
            dodge.motion = dodgeTree;
            dodge.speed = rollF.length / DodgeTime;
            // The swordsman's slide (the bosses, P44): the player's slide poses and their recovery into the locomotion
            AnimatorState slide = sm.AddState(EnemyAnimator.DodgeSlideName, new Vector3(250f, 160f, 0f));
            slide.motion = CopyTree(playerSlide, controller, EnemyAnimator.DodgeSlideName);
            slide.iKOnFeet = true;
            AnimatorState slideOut = sm.AddState(EnemyAnimator.DodgeSlideOutName, new Vector3(250f, 240f, 0f));
            slideOut.motion = CopyTree(playerSlideOut, controller, EnemyAnimator.DodgeSlideOutName);
            slideOut.iKOnFeet = true;
            AnimatorStateTransition backToLoco = slideOut.AddTransition(locomotion);
            backToLoco.hasExitTime = true;
            backToLoco.exitTime = 0.8f;
            backToLoco.duration = 0.15f;
            backToLoco.hasFixedDuration = true;

            AddState(sm, EnemyAnimator.BlockName, block, 1f, new Vector2(500, 0));
            // The hit reactions by direction (P47, HitDirection): the same steps as the player's, with Foot IK
            for (int i = 0; i < HitDirection.States.Length; i++)
            {
                AddState(sm, HitDirection.States[i].State, reactions[i], HitDirection.Rate, new Vector2(250, 640 + i * 70));
                StateNamed(sm, HitDirection.States[i].State).iKOnFeet = true;
            }
            AddState(sm, EnemyAnimator.KnockbackName, knockback, 1f, new Vector2(500, 240));
            AddState(sm, EnemyAnimator.DeathName, death, 1f, new Vector2(500, 320));
            AddState(sm, EnemyAnimator.StaggerName, stagger, stagger.length / CombatTimings.ParryStagger, new Vector2(500, 400));
            AddState(sm, EnemyAnimator.GetUpName, getUp, GetUpRate, new Vector2(500, 480));
            AddState(sm, EnemyAnimator.DeathForwardName, deathForward, 1f, new Vector2(500, 560));
            AddState(sm, EnemyAnimator.DrawName, clips[EnemyAnimator.ShootName], 1f, new Vector2(750, 320));
            for (int i = 0; i < AttackClips.Length; i++)
            {
                AddState(sm, AttackClips[i].State, clips[AttackClips[i].State], 1f, new Vector2(750, i * 70));
                if (AttackClips[i].FootIK) StateNamed(sm, AttackClips[i].State).iKOnFeet = true; // CMU and ACCAD mocap
            }
            // The archer's dagger (P42): the guard raised draws it; the same motion backward puts it away
            AddState(sm, EnemyAnimator.DrawDaggerName, guardUp, 1f, new Vector2(1000, 0));
            AddState(sm, EnemyAnimator.SheatheDaggerName, guardUp, -1f, new Vector2(1000, 70));
            // A boss kneeling in meditation (2026-11-28): the kneeling take at speed 0, held at EnemyAnimator.MeditateTime
            AddState(sm, EnemyAnimator.MeditateName, kneel, 0f, new Vector2(1000, 140));
            AddState(sm, EnemyAnimator.CelebrateName, sit, 1f, new Vector2(1000, 210));

            // The stance layer (P44): the guard each enemy holds with its arms while it waits in a fight
            AvatarMask mask = PlayerAnimationSetup.ArmsMask(StanceMaskPath);
            while (controller.layers.Length > 1) controller.RemoveLayer(controller.layers.Length - 1);
            var stanceMachine = new AnimatorStateMachine { name = EnemyAnimator.StanceLayerName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(stanceMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = EnemyAnimator.StanceLayerName, stateMachine = stanceMachine, avatarMask = mask,
                blendingMode = AnimatorLayerBlendingMode.Override, defaultWeight = 0f,
            });
            AnimationClip[] guards = { combatIdle, swordGuard, katanaGuard, kanaboGuard }; // EnemyStance order
            for (int i = 0; i < EnemyAnimator.StanceNames.Length; i++)
                AddState(stanceMachine, EnemyAnimator.StanceNames[i], guards[i], 1f, new Vector2(300, 60 * i));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} Controller: {ControllerPath} ({sm.states.Length} estados), clip de locomoción más rápido a {fastest:F2} m/s.");
            return controller;
        }

        /// <summary>Playback rate of getting up after a knockdown (Quaternius "LayToIdle", 1.53 s): a fighter scrambles up.</summary>
        private const float GetUpRate = 1.4f;

        private static AnimatorState StateNamed(AnimatorStateMachine sm, string name)
        {
            foreach (ChildAnimatorState s in sm.states)
                if (s.state.name == name) return s.state;
            return null;
        }

        private static BlendTree FindTree(AnimatorController controller, string state)
        {
            if (controller == null) return null;
            foreach (ChildAnimatorState s in controller.layers[0].stateMachine.states)
                if (s.state.name == state) return s.state.motion as BlendTree;
            return null;
        }

        private static BlendTree CopyTree(BlendTree source, AnimatorController controller, string name)
        {
            BlendTree copy = Object.Instantiate(source);
            copy.name = name;
            copy.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(copy, controller);
            return copy;
        }

        private static void AddState(AnimatorStateMachine sm, string name, Motion motion, float speed, Vector2 position)
        {
            AnimatorState state = sm.AddState(name, new Vector3(position.x, position.y, 0f));
            state.motion = motion;
            state.speed = speed;
        }

        // ─── Data ───────────────────────────────────────────────────────────────────

        private static EnemyData LoadOrCreateData(Archetype a, float switchTime)
        {
            string path = $"{DataFolder}/{a.Asset}.asset";
            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<EnemyData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.enemyName = a.Name;
            data.kind = a.Kind;
            data.bossStyle = a.Boss;
            data.weapon = a.Weapon;
            data.dropWeapon = a.Drop != null ? AssetDatabase.LoadAssetAtPath<WeaponData>(a.Drop) : null;
            data.dropChance = 1f;
            data.switchTime = switchTime;
            a.Tune(data);
            if (a.Drop != null && data.dropWeapon == null)
                Debug.LogError($"{Tag} Falta {a.Drop}: corre 'Configurar Armas del Jugador' antes.");
            EditorUtility.SetDirty(data);
            return data;
        }

        // ─── Prefabs ────────────────────────────────────────────────────────────────

        /// <summary>Materials of the archer's arrows (their shaft and head).</summary>
        private sealed class SharedMaterials
        {
            public readonly Material Wood, Iron, Bamboo, Feather;
            public SharedMaterials()
            {
                Wood = Mat("Madera", new Color(0.36f, 0.22f, 0.12f), 0f, 0.3f);
                Iron = Mat("Hierro", new Color(0.22f, 0.22f, 0.24f), 0.7f, 0.45f);
                // (2026-11-29) the ya: a shaft of seasoned bamboo (no) and hawk feathers (hane), dark with pale bars
                Bamboo = Mat("Bambu_Flecha", new Color(0.62f, 0.5f, 0.3f), 0f, 0.45f);
                Feather = Mat("Pluma_Flecha", new Color(0.16f, 0.14f, 0.13f), 0f, 0.15f);
            }
        }

        private static Material Mat(string name, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool BuildPrefab(Archetype a, AnimatorController controller, Avatar avatar, GameObject modelAsset,
                                        SharedMaterials m, float fastest, EnemyData data)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            var root = new GameObject(Path.GetFileNameWithoutExtension(a.Prefab)) { layer = enemyLayer };
            try
            {
                float s = a.Scale;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = "Model";
                model.transform.localScale = Vector3.one * s;
                Animator animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.avatar = avatar;
                animator.applyRootMotion = true; // handled by EnemyRootMotion
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // the blade's sweep needs the pose off-screen too
                model.AddComponent<EnemyRootMotion>();
                if (a.Model == null) Dress(model, a);
                // Soles on the floor: the root is at the feet
                model.transform.localPosition = new Vector3(0f, -IdleSole(model, animator) , 0f);

                // Weapons in the hands, at the fist's grip (HandGrip, as the player holds them): their Base and
                // Punta are what the strike sweeps
                Transform grip = null, tip = null, muzzle = null;
                GameObject held = null, dagger = null;
                float bladeRadius = 0.08f;
                if (a.Weapon == EnemyWeaponKind.Unarmed) { } // its fists and feet strike (EnemyWeapon's limb sweep, P53)
                else if (a.Weapon == EnemyWeaponKind.Bow)
                {
                    held = Hold(CharacterModelSetup.BowPrefab, animator, false);
                    muzzle = held.transform.Find("Salida");
                    dagger = Hold(CharacterModelSetup.TantoPrefab, animator, true);
                    grip = dagger.transform.Find("Base");
                    tip = dagger.transform.Find("Punta");
                    bladeRadius = 0.05f;
                }
                else
                {
                    bool katana = a.Weapon == EnemyWeaponKind.Katana;
                    held = Hold(katana ? CharacterModelSetup.KatanaPrefab : CharacterModelSetup.KanaboPrefab, animator, true);
                    grip = held.transform.Find("Base");
                    tip = held.transform.Find("Punta");
                    bladeRadius = katana ? 0.06f : 0.1f;
                }
                Arrow[] arrows = a.Weapon == EnemyWeaponKind.Bow ? BuildQuiver(root.transform, model, animator, m, s, !a.WornQuiver) : new Arrow[0];

                // Body
                float height = 1.8f * s;
                var agent = root.AddComponent<NavMeshAgent>();
                agent.baseOffset = 0f;
                agent.height = height;
                agent.radius = 0.5f * s;   // (2026-11-28) the avoidance keeps whole bodies apart, not only the trunks
                agent.speed = data.runSpeed;
                agent.angularSpeed = 0f;      // Enemy turns the body itself
                agent.acceleration = 16f;
                agent.stoppingDistance = 0.05f;
                agent.autoBraking = true;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                agent.avoidancePriority = a.Kind == EnemyKind.Boss ? 30 : a.Kind == EnemyKind.Heavy ? 40 : 50;
                var body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var hitCapsule = root.AddComponent<CapsuleCollider>(); // the player's blows sweep it (layer Enemy)
                hitCapsule.center = new Vector3(0f, height * 0.5f, 0f);
                hitCapsule.height = height;
                hitCapsule.radius = 0.35f * s;
                var blocker = new GameObject("Cuerpo") { layer = 0 }; // stops the player's CharacterController
                blocker.transform.SetParent(root.transform, false);
                var blockCapsule = blocker.AddComponent<CapsuleCollider>();
                blockCapsule.center = hitCapsule.center;
                blockCapsule.height = height;
                blockCapsule.radius = 0.3f * s;

                var health = root.AddComponent<HealthSystem>();
                var sh = new SerializedObject(health);
                sh.FindProperty("maxHealth").intValue = data.maxHealth;
                sh.FindProperty("iFramesDuration").floatValue = data.iFrames;
                sh.ApplyModifiedPropertiesWithoutUndo();

                var perception = root.AddComponent<EnemyPerception>();
                var sp = new SerializedObject(perception);
                sp.FindProperty("eyeHeight").floatValue = 1.6f * s;
                sp.FindProperty("blockingLayers").intValue = LayerMask.GetMask("Ground", "Obstacle");
                sp.ApplyModifiedPropertiesWithoutUndo();

                var enemyAnimator = root.AddComponent<EnemyAnimator>();
                var sa = new SerializedObject(enemyAnimator);
                sa.FindProperty("animator").objectReferenceValue = animator;
                sa.FindProperty("fastestClipSpeed").floatValue = fastest;
                sa.ApplyModifiedPropertiesWithoutUndo();

                if ((grip != null && tip != null) || a.Weapon == EnemyWeaponKind.Unarmed)
                {
                    var weapon = root.AddComponent<EnemyWeapon>();
                    weapon.Configure(grip, tip, bladeRadius);
                    var sw = new SerializedObject(weapon);
                    sw.FindProperty("targetLayers").intValue = LayerMask.GetMask("Player");
                    sw.FindProperty("blockingLayers").intValue = LayerMask.GetMask("Ground", "Obstacle");
                    sw.ApplyModifiedPropertiesWithoutUndo();
                }

                var enemy = root.AddComponent<Enemy>();
                enemy.Configure(data, null, null, arrows, muzzle);
                enemy.ConfigureWeapons(held, dagger);
                // The body's own recoil when it is struck (P44)
                var flinch = root.AddComponent<HitReaction>();
                var sf = new SerializedObject(flinch);
                sf.FindProperty("animator").objectReferenceValue = animator;
                sf.ApplyModifiedPropertiesWithoutUndo();
                // The warning of its blows (P46): an outline from the wind-up of a blow that can reach the player
                root.AddComponent<AttackWarning>().Configure(WarningMaterial(QuickWarningPath, Color.white, 2.5f),
                    WarningMaterial(HeavyWarningPath, new Color32(0xEC, 0xD4, 0x44, 0xFF), 4f), LayerMask.GetMask("Ground", "Obstacle"));
                FeedbackSetup.AddCharacterAudio(root, a.Sounds ?? a.Asset); // steps, voice and body fall (P41)

                PrefabUtility.SaveAsPrefabAsset(root, a.Prefab);
                string look = a.Model != null ? a.Model.Name : $"samurái del clan {a.Clan ?? "original (rojo)"}";
                Debug.Log($"{Tag} {a.Prefab}: {a.Name}, {look}, escala {s:F2}, {data.maxHealth} HP, arma {a.Weapon}" +
                          (dagger != null ? " y tantō" : "") + (data.dropWeapon != null ? $", suelta {data.dropWeapon.WeaponName}." : "."));
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                return false;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>The model of an archetype: its rigged model, or the samurai.</summary>
        private static string ModelOf(Archetype a) => a.Model != null ? a.Model.Path : ModelPath;

        /// <summary>
        /// The archetype's look on the samurai: its clan's colours (CharacterModelSetup's clan materials) on its whole
        /// armour, and the samurai's own props (its ground plane, its katana and scabbard, which are not the warrior)
        /// hidden. (Until P43 the light warrior went without the mask and the archer without helmet, mask and
        /// cuirass: the samurai has no chest under the cuirass, so the archer's chest was a hole.)
        /// </summary>
        private static void Dress(GameObject model, Archetype a)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (CharacterModelSetup.SamuraiProps.Contains(r.name))
                {
                    r.gameObject.SetActive(false);
                    continue;
                }
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material clan = mats[i] != null ? CharacterModelSetup.SamuraiMaterial(mats[i].name, a.Clan) : null;
                    if (clan != null) mats[i] = clan;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Height (m, model scale included) of the lowest vertex under the model's root in the combat idle.</summary>
        private static float IdleSole(GameObject model, Animator animator)
        {
            AnimationClip idle = LoadClip(LowPolyCombat + "IdleCombat.fbx", "IdleCombat");
            var mesh = new Mesh();
            Vector3 position = model.transform.position;
            Quaternion rotation = model.transform.rotation;
            AnimationMode.StartAnimationMode();
            try
            {
                Sample(model, idle, 0f);
                float min = float.MaxValue;
                foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.BakeMesh(mesh, true);
                    foreach (Vector3 v in mesh.vertices) min = Mathf.Min(min, smr.transform.TransformPoint(v).y);
                }
                return min - model.transform.position.y;
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                model.transform.SetPositionAndRotation(position, rotation);
                Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>A weapon prefab (Assets/Prefabs/Weapons) in the right (or left) fist, at its grip (HandGrip).</summary>
        private static GameObject Hold(string prefab, Animator animator, bool right)
        {
            var weapon = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));
            if (!HandGrip.Hold(weapon.transform, animator, right))
                throw new System.InvalidOperationException($"{Tag} El modelo no tiene los huesos de la mano para sostener {prefab}.");
            return weapon;
        }

        /// <summary>Gap (m) between the back's surface and the quiver's centre (half the quiver's depth).</summary>
        private const float QuiverDepth = 0.05f;

        /// <summary>
        /// The quiver on the back, unless the model wears its own (parented to the chest, as the Cult Member wore
        /// it: its own tilt kept; its centre just behind the back's surface at the chest, measured on the model)
        /// and four pooled arrows (they leave the hierarchy at Awake).
        /// </summary>
        private static Arrow[] BuildQuiver(Transform root, GameObject model, Animator animator, SharedMaterials m, float scale, bool quiverOnBack)
        {
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (quiverOnBack)
            {
                var quiver = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelSetup.QuiverPrefab));
                quiver.transform.SetParent(chest, true);
                float behind = BackBehind(model, chest, root) + QuiverDepth * scale;
                quiver.transform.SetPositionAndRotation(chest.position - root.forward * behind + root.right * (0.06f * scale), root.rotation);
                quiver.transform.localScale = Vector3.one / Mathf.Max(0.01f, chest.lossyScale.x);
            }

            var pool = new GameObject("Flechas").transform;
            pool.SetParent(root, false);
            var arrows = new Arrow[4];
            for (int i = 0; i < arrows.Length; i++)
            {
                var arrow = new GameObject($"Flecha_{i}");
                arrow.transform.SetParent(pool, false);
                // A Japanese ya (2026-11-29): 0.95 m of bamboo, a flat iron head (yanone), three feathers by the nock
                // and the nock itself; the pivot is the head (Arrow.length to the nock)
                Transform shaft = Part(arrow.transform, "Asta", PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.475f), new Vector3(0.011f, 0.475f, 0.011f), m.Bamboo);
                shaft.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Transform head = Part(arrow.transform, "Punta", PrimitiveType.Cube, new Vector3(0f, 0f, -0.02f), new Vector3(0.022f, 0.004f, 0.06f), m.Iron);
                head.localRotation = Quaternion.identity;
                for (int f = 0; f < 3; f++)
                {
                    Transform vane = Part(arrow.transform, "Pluma_" + f, PrimitiveType.Cube, Vector3.zero, new Vector3(0.002f, 0.028f, 0.15f), m.Feather);
                    vane.localRotation = Quaternion.Euler(0f, 0f, f * 120f);
                    vane.localPosition = vane.localRotation * new Vector3(0f, 0.016f, 0f) + new Vector3(0f, 0f, -0.84f);
                }
                Part(arrow.transform, "Culatin", PrimitiveType.Cube, new Vector3(0f, 0f, -0.945f), new Vector3(0.014f, 0.014f, 0.012f), m.Wood);
                arrows[i] = arrow.AddComponent<Arrow>();
                arrow.SetActive(false);
            }
            return arrows;
        }

        /// <summary>
        /// How far (m) behind the chest bone the back's surface is at the chest's height (the model in its bind pose,
        /// within a hand's width of the spine): where a quiver rests.
        /// </summary>
        private static float BackBehind(GameObject model, Transform chest, Transform root)
        {
            float behind = 0.1f;
            var mesh = new Mesh();
            try
            {
                foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.BakeMesh(mesh, true);
                    foreach (Vector3 v in mesh.vertices)
                    {
                        Vector3 d = smr.transform.TransformPoint(v) - chest.position;
                        if (Mathf.Abs(d.y) < 0.08f && Mathf.Abs(Vector3.Dot(d, root.right)) < 0.08f)
                            behind = Mathf.Max(behind, -Vector3.Dot(d, root.forward));
                    }
                }
            }
            finally { Object.DestroyImmediate(mesh); }
            return behind;
        }

        private static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // ─── Measurement ────────────────────────────────────────────────────────────

        private const int Samples = 80;

        /// <summary>Measured phases of one attack clip on one archetype's model and weapon.</summary>
        private struct Phases
        {
            public float Length, Start, End, Reach, ReachInPlace, Travel, TipHeight, PeakSpeed;
            /// <summary>A two-handed clip holds its weapon past the left hand (P44, WeaponSetup.ChooseLead).</summary>
            public bool LeftLeads;
        }

        private static bool MeasureAttacks(Archetype a, EnemyData data, Dictionary<string, AnimationClip> clips, StringBuilder csv, CultureInfo ci)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(a.Prefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            bool ok = true;
            var measured = new Dictionary<string, Phases>();
            var sheets = new PoseSheetRenderer(200, 280, 1.4f);
            try
            {
                GameObject model = instance.transform.Find("Model").gameObject;
                var animator = model.GetComponent<Animator>();
                var weapon = instance.GetComponent<EnemyWeapon>();
                Transform tipPoint = weapon != null ? weapon.Tip : null, gripPoint = weapon != null ? weapon.Grip : null;
                var attacks = new EnemyAttack[a.Attacks.Length];
                for (int i = 0; i < a.Attacks.Length; i++)
                {
                    AttackSpec spec = a.Attacks[i];
                    AttackClip source = AttackClips.First(c => c.State == spec.State);
                    string key = spec.State + (spec.BodyHit ? "_body" : "");
                    bool unarmed = source.Limb != HumanBodyBones.LastBone;
                    Transform limb = unarmed ? animator.GetBoneTransform(source.Limb) : null;
                    if (!measured.TryGetValue(key, out Phases ph))
                    {
                        AnimationMode.StartAnimationMode();
                        try
                        {
                            // An unarmed blow: the fist or the foot is the point that strikes, with its own radius (the player's)
                            float limbRadius = !unarmed ? 0f : EnemyWeapon.LimbKind(source.Limb) == StrikeKind.Kick ? 0.15f : 0.12f;
                            ph = Measure(model, animator, clips[spec.State], unarmed ? null : gripPoint, unarmed ? limb : tipPoint, source.Bow, spec.BodyHit, a.Scale,
                                         source.TwoHanded, leftLeads: source.TwoHanded && WeaponSetup.ChooseLead(model, animator, clips[spec.State], gripPoint) < 0f,
                                         limbRadius: limbRadius * a.Scale);
                        }
                        finally
                        {
                            AnimationMode.StopAnimationMode();
                            model.transform.localPosition = prefab.transform.Find("Model").localPosition;
                            model.transform.localRotation = Quaternion.identity;
                        }
                        instance.SetActive(false); // only the sheet's own instance in the picture
                        Sheet(prefab, clips[spec.State], ph, sheets, $"{a.Asset}_{spec.State}", source.Bow || spec.BodyHit, source.TwoHanded, ph.LeftLeads, source.Limb);
                        instance.SetActive(true);
                        measured[key] = ph;
                    }
                    float window = (ph.End - ph.Start) * ph.Length / spec.Rate;
                    // Every attack whose clip steps moves with it (the measured reach counts the step): without
                    // it the first cut stayed 0.8 m short and the combos never chained. One that does not step
                    // reaches only as far as the blade gets from where the body stands (the overhead club's clip
                    // leans 25 cm in and back: in place it struck 7 cm short of its "reach")
                    bool stepping = spec.RootMotion || (!source.Bow && ph.Travel > StepTravel);
                    if (!stepping) ph.Reach = ph.ReachInPlace;
                    attacks[i] = new EnemyAttack
                    {
                        name = spec.Name,
                        state = spec.State,
                        length = ph.Length,
                        rate = spec.Rate,
                        activeStart = ph.Start,
                        activeEnd = ph.End,
                        damage = spec.Damage,
                        heavy = spec.Heavy,
                        reach = ph.Reach,
                        rootMotion = stepping,
                        bodyHit = spec.BodyHit,
                        lunge = 0f,
                        windupHold = spec.WindupHold,
                        vulnerableAfter = spec.VulnerableAfter,
                        next = spec.Next,
                        twoHanded = source.TwoHanded, // the CMU cuts and blows are two-handed (P44)
                        leftLeads = ph.LeftLeads,
                        limb = source.Limb,
                    };
                    csv.Append(a.Asset).Append(',').Append(spec.Name).Append(',').Append(spec.State).Append(',')
                       .Append(ph.Length.ToString("F3", ci)).Append(',').Append(spec.Rate.ToString("F2", ci)).Append(',')
                       .Append(ph.Start.ToString("F3", ci)).Append(',').Append(ph.End.ToString("F3", ci)).Append(',')
                       .Append(window.ToString("F3", ci)).Append(',').Append(ph.Reach.ToString("F2", ci)).Append(',')
                       .Append(ph.Travel.ToString("F2", ci)).Append(',').Append(ph.TipHeight.ToString("F2", ci)).Append(',')
                       .Append(spec.Damage).Append('\n');
                    Debug.Log(string.Format(ci, "{0} {1} · {2} ({3}): {4:F2} s a ×{5:F2}, golpea de n = {6:F2} a {7:F2} ({8:F2} s), alcance {9:F2} m (avance {10:F2} m), punta a {11:F2} m de altura, {12} de daño",
                        Tag, a.Asset, spec.Name, spec.State, ph.Length, spec.Rate, ph.Start, ph.End, window, ph.Reach, ph.Travel, ph.TipHeight, spec.Damage));
                    if (!source.Bow)
                    {
                        ok &= PlayerAnimationSetup.Check(window >= 0.05f && window <= 0.6f, $"{a.Asset} {spec.Name}: ventana de golpe de {window:F2} s");
                        // A tantō is a third of a katana: the archer's cuts reach less (P42)
                        // The CMU two-handed cuts end with the hands close to the body: a swordsman's cut reaches ~1 m (P44)
                        // A fist or a foot reaches like a tantō (P53)
                        float minReach = a.Kind == EnemyKind.Archer || unarmed ? 0.6f : 0.9f;
                        ok &= PlayerAnimationSetup.Check(ph.Reach >= minReach && ph.Reach <= 5f, $"{a.Asset} {spec.Name}: alcance de {ph.Reach:F2} m");
                        ok &= PlayerAnimationSetup.Check(ph.TipHeight >= 0.3f && ph.TipHeight <= 2.2f, $"{a.Asset} {spec.Name}: la punta golpea a {ph.TipHeight:F2} m (a la altura de un cuerpo)");
                    }
                    else ok &= PlayerAnimationSetup.Check(ph.Start > 0.2f && ph.Start < 0.95f, $"{a.Asset} {spec.Name}: suelta la flecha en n = {ph.Start:F2}");
                }
                data.attacks = attacks;
                EditorUtility.SetDirty(data);
                if (a.Kind != EnemyKind.Archer) ok &= CheckWaitingReach(a, data);
            }
            finally
            {
                sheets.Dispose();
                Object.DestroyImmediate(instance);
            }
            return ok;
        }

        /// <summary>
        /// From where a melee archetype waits for its turn (EnemyData.WaitingDistance) it must be able to open
        /// without lunging: at least one other attack reaches, and so does every combo's first blow (and the
        /// Commander's heavy blows, its answer to a player who blocks). P44: the CMU cuts reach ~1 m, and a leader
        /// waiting at 1.08 m could only ever open with the lunge.
        /// </summary>
        private static bool CheckWaitingReach(Archetype a, EnemyData data)
        {
            float wait = data.WaitingDistance;
            bool any = false;
            var lacking = new List<string>();
            for (int i = 0; i < data.attacks.Length; i++)
            {
                EnemyAttack attack = data.attacks[i];
                if (attack.state == EnemyAnimator.ShootName || attack.IsLunge || data.attacks.Any(other => other.next == i)) continue;
                bool reaches = attack.reach >= wait;
                any |= reaches;
                bool required = attack.next >= 0 || (attack.heavy && a.Boss == BossStyle.Commander);
                if (required && !reaches) lacking.Add($"{attack.name} {attack.reach:F2} m");
            }
            return PlayerAnimationSetup.Check(any && lacking.Count == 0,
                $"{a.Asset}: espera a {wait:F2} m y desde ahí abre sin lanzarse" + (lacking.Count > 0 ? $" (no alcanzan: {string.Join(", ", lacking)})" : ""));
        }

        /// <summary>
        /// The strike window of <paramref name="clip"/>: the weapon tip's speed relative to the hips, sampled
        /// over the clip; the window is the run of samples at half the peak or more around the peak. For the
        /// bow, the drawing (right) hand: the release is the start of its fastest motion.
        /// </summary>
        private static Phases Measure(GameObject model, Animator animator, AnimationClip clip, Transform grip, Transform tip, bool bow, bool body, float scale,
                                      bool twoHanded = false, bool leftLeads = false, float limbRadius = 0f)
        {
            var hands = new WeaponSetup.TwoHands(animator, grip, twoHanded && !bow, leftLeads ? -1f : 1f);
            Transform root = model.transform;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform point = bow || tip == null ? hand : tip;
            var rel = new Vector3[Samples + 1];
            var world = new Vector3[Samples + 1];
            var gripWorld = new Vector3[Samples + 1];
            var rootPos = new Vector3[Samples + 1];
            Sample(model, clip, 0f);
            hands.Aim();
            Vector3 root0 = root.position, forward0 = root.forward, right0 = root.right;
            for (int i = 0; i <= Samples; i++)
            {
                Sample(model, clip, clip.length * i / Samples);
                hands.Aim();
                rel[i] = Quaternion.Inverse(root.rotation) * (point.position - hips.position);
                world[i] = point.position;
                gripWorld[i] = grip != null && !bow ? grip.position : point.position;
                rootPos[i] = root.position;
            }
            float dt = clip.length / Samples;
            var speed = new float[Samples + 1];
            int peak = 1;
            for (int i = 1; i <= Samples; i++)
            {
                // A charge strikes with the body: its window is the travel's fastest part
                speed[i] = body ? Vector3.Dot(rootPos[i] - rootPos[i - 1], forward0) / dt : (rel[i] - rel[i - 1]).magnitude / dt;
                if (bow && i < Samples / 4) continue; // the draw's first lift is not the release
                if (speed[i] > speed[peak]) peak = i;
            }
            // The blade cuts through its fast arc: from a third of its peak speed (half left the start of
            // the arc out, 0.05–0.09 s)
            float threshold = speed[peak] * (body ? 0.5f : 0.35f);
            int a = peak, b = peak;
            while (a > 1 && speed[a - 1] >= threshold) a--;
            while (b < Samples && speed[b + 1] >= threshold) b++;
            var ph = new Phases
            {
                Length = clip.length,
                Start = (a - 1) / (float)Samples, // the speed of sample i is the motion from i − 1 to i
                End = b / (float)Samples,
                PeakSpeed = speed[peak],
            };
            float reach = 0f, inPlace = 0f, height = 0f, strikeHeight = -1f;
            for (int i = a - 1; i <= b; i++)
            {
                // A charge reaches with the front of its body (EnemyWeapon: 0.35 m ahead of its axis)
                if (body)
                {
                    reach = Mathf.Max(reach, Vector3.Dot(rootPos[i] + forward0 * (0.35f * scale) - root0, forward0));
                }
                else
                {
                    // The farthest a body standing straight ahead can be and still be touched by the blade at
                    // its height: a point of the blade f ahead and l aside touches a body of radius R centred up
                    // to f + √(R² − l²) ahead. (The farthest point alone overstated it: the overhead club comes
                    // down across the body and its farthest point was 0.4 m aside, or near the ground)
                    for (int k = 0; k <= 10; k++)
                    {
                        Vector3 q = Vector3.Lerp(gripWorld[i], world[i], k / 10f);
                        float y = q.y - root0.y;
                        if (y < BodyLow || y > BodyHigh) continue;
                        float touch = Touch(q - root0, forward0, right0, TargetRadius + limbRadius);
                        // The height of the blade where it reaches farthest (P44: at the speed peak a chop's club is
                        // still over the head, 2.5 m up, though it strikes in front at a body's height)
                        if (touch > reach && !bow) strikeHeight = world[i].y - root0.y;
                        reach = Mathf.Max(reach, touch);
                        // Without its root motion the body stays where it is: the clip's travel so far does not count
                        inPlace = Mathf.Max(inPlace, Touch(q - rootPos[i], forward0, right0, TargetRadius + limbRadius));
                    }
                }
                if (i == peak) height = body ? 1.2f * scale : world[i].y - root0.y;
            }
            ph.Travel = Vector3.Dot(rootPos[Samples] - root0, forward0);
            // A margin so the blade goes into the body, not just grazes it
            ph.Reach = body ? reach + TargetRadius * 0.5f : reach - ReachMargin;
            ph.ReachInPlace = body ? ph.Reach : inPlace - ReachMargin;
            ph.TipHeight = strikeHeight >= 0f ? strikeHeight : height;
            ph.LeftLeads = leftLeads;
            hands.Restore(); // the next attack measured on this model starts from the one-handed grip
            return ph;
        }

        /// <summary>
        /// Contact sheet of one attack on a fresh instance of the prefab (a reused one rendered its skinned
        /// mesh a pose behind its bones): the start, the wind-up, the strike window (start, middle, end) and
        /// three frames of the recovery. The
        /// red marker is the weapon's tip (the hand for the bow, the body's front for a charge) inside the window.
        /// </summary>
        private static void Sheet(GameObject prefab, AnimationClip clip, Phases ph, PoseSheetRenderer sheets, string name, bool noTip, bool twoHanded = false,
                                  bool leftLeads = false, HumanBodyBones limb = HumanBodyBones.LastBone)
        {
            const int columns = 8;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            GameObject model = instance.transform.Find("Model").gameObject;
            var animator = model.GetComponent<Animator>();
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var weapon = instance.GetComponent<EnemyWeapon>();
            Transform tip = limb != HumanBodyBones.LastBone ? animator.GetBoneTransform(limb) : !noTip && weapon != null && weapon.Tip != null ? weapon.Tip : hand;
            var hands = new WeaponSetup.TwoHands(animator, weapon != null ? weapon.Grip : null, twoHanded && !noTip, leftLeads ? -1f : 1f);
            AnimationMode.StartAnimationMode();
            var baked = new BakedBody(model);
            try
            {
                sheets.Begin(columns, 2);
                float[] frames = { 0f, ph.Start * 0.5f, ph.Start, (ph.Start + ph.End) * 0.5f, ph.End,
                                   Mathf.Lerp(ph.End, 1f, 1f / 3f), Mathf.Lerp(ph.End, 1f, 2f / 3f), 1f };
                for (int c = 0; c < columns; c++)
                {
                    float n = frames[c];
                    Sample(model, clip, clip.length * n);
                    hands.Aim();
                    baked.Bake();
                    bool active = n >= ph.Start - 0.001f && n <= ph.End + 0.001f;
                    sheets.SetMarker(active ? tip.position : (Vector3?)null);
                    Vector3 focus = new Vector3(hips.position.x, 0.95f, hips.position.z);
                    sheets.Capture(0, c, focus, model.transform.right, 0f);
                    sheets.Capture(1, c, focus, (model.transform.right - model.transform.forward).normalized, 0f);
                }
                sheets.SetMarker(null);
                sheets.Save(Path.Combine(ReviewFolder, name + ".png"));
            }
            finally
            {
                baked.Dispose();
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>
        /// A skinned model drawn as baked meshes. In batch, a probe camera rendered the skinned mesh in a
        /// stale pose after AnimationMode sampling (the bones and the weapon moved, the body did not), so
        /// every frame bakes the current bones (SkinnedMeshRenderer.BakeMesh) into plain meshes in its place.
        /// </summary>
        internal sealed class BakedBody : System.IDisposable
        {
            private readonly SkinnedMeshRenderer[] _skins;
            private readonly Mesh[] _meshes;
            private readonly GameObject[] _proxies;

            public BakedBody(GameObject model)
            {
                _skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                _meshes = new Mesh[_skins.Length];
                _proxies = new GameObject[_skins.Length];
                for (int i = 0; i < _skins.Length; i++)
                {
                    _meshes[i] = new Mesh();
                    _proxies[i] = new GameObject("Horneado");
                    _proxies[i].AddComponent<MeshFilter>().sharedMesh = _meshes[i];
                    _proxies[i].AddComponent<MeshRenderer>().sharedMaterials = _skins[i].sharedMaterials;
                    _skins[i].forceRenderingOff = true;
                }
            }

            public void Bake()
            {
                for (int i = 0; i < _skins.Length; i++)
                {
                    _skins[i].BakeMesh(_meshes[i], true);
                    // The bounds of the new pose: with the previous ones the camera culled a part whose origin
                    // was out of view (the samurai's armour and clothes have theirs at the feet)
                    _meshes[i].RecalculateBounds();
                    _proxies[i].transform.SetPositionAndRotation(_skins[i].transform.position, _skins[i].transform.rotation);
                }
            }

            public void Dispose()
            {
                for (int i = 0; i < _skins.Length; i++)
                {
                    if (_skins[i] != null) _skins[i].forceRenderingOff = false;
                    Object.DestroyImmediate(_proxies[i]);
                    Object.DestroyImmediate(_meshes[i]);
                }
            }
        }

        /// <summary>The prefabs side by side in their combat idle (front and side), for review.</summary>
        private static void RenderLineup()
        {
            var sheets = new PoseSheetRenderer(260, 340, 1.25f);
            var instances = new List<GameObject>();
            AnimationClip idle = LoadClip(LowPolyCombat + "IdleCombat.fbx", "IdleCombat");
            try
            {
                sheets.Begin(Archetypes.Length, 2);
                for (int i = 0; i < Archetypes.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Archetypes[i].Prefab);
                    if (prefab == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    instances.Add(go);
                    go.transform.position = new Vector3(i * 6f, 0f, 0f);
                    GameObject model = go.transform.Find("Model").gameObject;
                    AnimationMode.StartAnimationMode();
                    var baked = new BakedBody(model);
                    try
                    {
                        Sample(model, idle, 0.3f);
                        baked.Bake();
                        Vector3 focus = go.transform.position + Vector3.up * 1.0f;
                        sheets.Capture(0, i, focus, -go.transform.forward, 0f);
                        sheets.Capture(1, i, focus, go.transform.right, 0f);
                    }
                    finally
                    {
                        baked.Dispose();
                        AnimationMode.StopAnimationMode();
                    }
                    go.SetActive(false); // one at a time in the picture
                }
                sheets.Save(Path.Combine(ReviewFolder, "lineup.png"));
            }
            finally
            {
                sheets.Dispose();
                foreach (GameObject go in instances) Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Every archetype, and the player (the Samurai Character on Ch45's bones), through the moves its body goes
        /// through (P43): combat idle, walk, run, its first attack at its strike, a hit, a heavy hit, the knockback
        /// and the end of its death, seen in a three-quarter view. One row each (Logs/EnemyClips/poses.png), to
        /// review that no model tears, sheds a limb or sinks in any of them.
        /// </summary>
        private static void RenderPoses(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            BlendTree loco = FindTree(controller, EnemyAnimator.LocomotionName);
            ChildMotion[] forward = loco != null ? loco.children.Where(c => c.position.y > 0.1f && Mathf.Abs(c.position.x) < 0.1f)
                                                                  .OrderBy(c => c.position.y).ToArray() : new ChildMotion[0];
            AnimationClip walk = forward.Length > 0 ? forward[0].motion as AnimationClip : null;
            AnimationClip run = forward.Length > 0 ? forward[forward.Length - 1].motion as AnimationClip : null;
            AnimationClip idle = LoadClip(LowPolyCombat + "IdleCombat.fbx", "IdleCombat");
            AnimationClip hit = PlayerAnimationSetup.LoadReactionStep(HitDirection.StepBackClip);
            AnimationClip hitHeavy = PlayerAnimationSetup.LoadReactionStep(HitDirection.StepBackHeavyClip);
            AnimationClip knockback = LoadClip(Ual2, "Hit_Knockback");
            AnimationClip death = LoadClip(Ual1, PlayerAnimatorIds.DeathClip);
            var rows = new List<(string Name, GameObject Prefab, AnimationClip Attack, float AttackAt)>();
            foreach (Archetype a in Archetypes)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(a.Prefab);
                EnemyData data = prefab != null ? prefab.GetComponent<Enemy>().Data : null;
                if (data == null || data.attacks.Length == 0) continue;
                EnemyAttack first = data.attacks.FirstOrDefault(x => x.state != EnemyAnimator.ShootName) ?? data.attacks[0];
                rows.Add((a.Name, prefab, clips[first.state], (first.activeStart + first.activeEnd) * 0.5f));
            }
            rows.Add(("Jugador", AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelSetup.PlayerPrefab), clips["Corte_A"], 0.5f));

            const int columns = 8;
            var sheets = new PoseSheetRenderer(200, 280, 1.2f);
            try
            {
                sheets.Begin(columns, rows.Count);
                for (int r = 0; r < rows.Count; r++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(rows[r].Prefab);
                    go.transform.SetPositionAndRotation(new Vector3(r * 6f, 0f, 0f), Quaternion.identity);
                    (AnimationClip Clip, float N)[] shots =
                    {
                        (idle, 0.3f), (walk, 0.25f), (run, 0.25f), (rows[r].Attack, rows[r].AttackAt),
                        (hit, 0.35f), (hitHeavy, 0.35f), (knockback, 0.5f), (death, 1f),
                    };
                    BakedBody baked = null;
                    try
                    {
                        GameObject model = go.transform.Find("Model").gameObject;
                        AnimationMode.StartAnimationMode();
                        baked = new BakedBody(model);
                        for (int c = 0; c < columns; c++)
                        {
                            if (shots[c].Clip == null) continue;
                            Sample(model, shots[c].Clip, shots[c].Clip.length * shots[c].N);
                            baked.Bake();
                            Transform hips = model.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
                            Vector3 focus = new Vector3(hips.position.x, 0.95f, hips.position.z);
                            sheets.Capture(r, c, focus, (go.transform.right - go.transform.forward).normalized, 0f);
                        }
                    }
                    finally
                    {
                        baked?.Dispose();
                        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                        Object.DestroyImmediate(go);
                    }
                }
                sheets.Save(Path.Combine(ReviewFolder, "poses.png"));
                File.WriteAllText(Path.Combine(ReviewFolder, "poses.txt"),
                    "Filas: " + string.Join(" · ", rows.Select(x => x.Name)) + ".\n" +
                    "Columnas: reposo de combate · caminar · correr · su primer ataque en el golpe · golpe recibido · golpe fuerte · derribo · final de la muerte.\n");
            }
            finally { sheets.Dispose(); }
        }

        // ─── Validation ─────────────────────────────────────────────────────────────

        public static bool Validate()
        {
            bool ok = true;
            foreach (Archetype a in Archetypes)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(a.Prefab);
                ok &= PlayerAnimationSetup.Check(prefab != null, $"Prefab {a.Prefab}");
                if (prefab == null) continue;
                var enemy = prefab.GetComponent<Enemy>();
                ok &= PlayerAnimationSetup.Check(enemy != null && enemy.Data != null && enemy.Data.attacks.Length == a.Attacks.Length,
                                                 $"{a.Asset}: Enemy con su EnemyData y {a.Attacks.Length} ataques medidos");
                Animator animator = prefab.GetComponentInChildren<Animator>();
                ok &= PlayerAnimationSetup.Check(animator != null && animator.runtimeAnimatorController != null && animator.avatar != null && animator.avatar.isHuman,
                                                 $"{a.Asset}: Animator con EnemyAnimator.controller y Avatar Humanoid");
                ok &= PlayerAnimationSetup.Check(prefab.layer == LayerMask.NameToLayer("Enemy") && prefab.GetComponent<CapsuleCollider>() != null,
                                                 $"{a.Asset}: cápsula de golpe en la layer Enemy");
                bool unarmed = a.Weapon == EnemyWeaponKind.Unarmed;
                bool melee = a.Weapon != EnemyWeaponKind.Bow;
                var weapon = prefab.GetComponent<EnemyWeapon>();
                ok &= PlayerAnimationSetup.Check(!melee || (weapon != null && (unarmed || (weapon.Grip != null && weapon.Tip != null))),
                                                 unarmed ? $"{a.Asset}: golpea con puños y pies (EnemyWeapon)" : $"{a.Asset}: arma con base y punta");
                if (unarmed && enemy != null && enemy.Data != null)
                    ok &= PlayerAnimationSetup.Check(enemy.HeldWeapon == null && enemy.Data.attacks.All(x => x.Unarmed && !x.twoHanded),
                                                     $"{a.Asset}: sin arma, cada golpe con su puño o su pie");
                ok &= PlayerAnimationSetup.Check(melee || (enemy != null && enemy.BowMuzzle != null), $"{a.Asset}: arco con punto de salida y carcaj");
                ok &= PlayerAnimationSetup.Check(animator != null && animator.avatar == LoadAvatar(ModelOf(a)), $"{a.Asset}: usa su modelo ({ModelOf(a)})");
                Transform hand = animator != null ? HandBone(prefab, animator, true) : null;
                Transform heldHand = animator != null ? HandBone(prefab, animator, melee) : null;
                ok &= PlayerAnimationSetup.Check(unarmed || (enemy != null && enemy.HeldWeapon != null && heldHand != null &&
                                                 enemy.HeldWeapon.transform.IsChildOf(heldHand)),
                                                 $"{a.Asset}: su arma ({(enemy != null && enemy.HeldWeapon != null ? enemy.HeldWeapon.name : "ninguna")}) está en la mano {(melee ? "derecha" : "izquierda")}");
                ok &= PlayerAnimationSetup.Check(melee || (enemy != null && enemy.Dagger != null && hand != null && enemy.Dagger.transform.IsChildOf(hand) &&
                                                           weapon != null && weapon.Tip != null && weapon.Tip.IsChildOf(enemy.Dagger.transform) &&
                                                           enemy.Data != null && enemy.Data.HasDagger),
                                                 $"{a.Asset}: tantō en la mano derecha con su filo como arma cuerpo a cuerpo");
                ok &= PlayerAnimationSetup.Check(a.Drop == null || (enemy != null && enemy.Data != null && enemy.Data.dropWeapon != null),
                                                 $"{a.Asset}: suelta {(a.Drop != null ? Path.GetFileNameWithoutExtension(a.Drop) : "nada")}");
                if (a.Model == null)
                    ok &= PlayerAnimationSetup.Check(UsesClan(prefab, a), $"{a.Asset}: materiales del clan {a.Clan ?? "original"}");
                else
                    ok &= PlayerAnimationSetup.Check(UsesOwnMaterials(prefab, a.Model), $"{a.Asset}: {a.Model.Name} con sus materiales URP texturizados");
                if (enemy != null && enemy.Data != null)
                    foreach (EnemyAttack attack in enemy.Data.attacks)
                        ok &= PlayerAnimationSetup.Check(attack.activeEnd > attack.activeStart && attack.length > 0f, $"{a.Asset} {attack.name}: fases medidas ({attack.activeStart:F2}–{attack.activeEnd:F2})");
            }
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null)
            {
                var names = new HashSet<string>(controller.layers[0].stateMachine.states.Select(s => s.state.name));
                foreach (string state in new[] { EnemyAnimator.LocomotionName, EnemyAnimator.BlockName, EnemyAnimator.DodgeName,
                                                 HitDirection.FrontState, HitDirection.FrontHeavyState, HitDirection.BackState,
                                                 HitDirection.BackHeavyState, HitDirection.LeftState, HitDirection.RightState,
                                                 EnemyAnimator.KnockbackName, EnemyAnimator.DeathName, EnemyAnimator.ShootName,
                                                 EnemyAnimator.DrawDaggerName, EnemyAnimator.SheatheDaggerName, EnemyAnimator.StaggerName,
                                                 EnemyAnimator.GetUpName, EnemyAnimator.DeathForwardName, EnemyAnimator.DodgeSlideName,
                                                 EnemyAnimator.DodgeSlideOutName })
                    ok &= PlayerAnimationSetup.Check(names.Contains(state), $"EnemyAnimator.controller tiene el estado {state}");
                foreach (AttackClip c in AttackClips) ok &= PlayerAnimationSetup.Check(names.Contains(c.State), $"EnemyAnimator.controller tiene el estado {c.State}");
                ok &= PlayerAnimationSetup.Check(controller.layers.Length > EnemyAnimator.StanceLayer && controller.layers[EnemyAnimator.StanceLayer].avatarMask != null &&
                                                 EnemyAnimator.StanceNames.All(n => controller.layers[EnemyAnimator.StanceLayer].stateMachine.states.Any(st => st.state.name == n)),
                                                 "EnemyAnimator.controller tiene la capa de postura con su máscara de brazos y una postura por arma");
            }
            else ok &= PlayerAnimationSetup.Check(false, $"Existe {ControllerPath}");
            return ok;
        }

        /// <summary>The prefab's hand bone (by the Avatar's mapping: the asset's Animator gives no bones).</summary>
        private static Transform HandBone(GameObject prefab, Animator animator, bool right)
        {
            string bone = HumanBoneName(animator.avatar, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            return bone == null ? null : prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == bone);
        }

        private static string HumanBoneName(Avatar avatar, HumanBodyBones human)
        {
            if (avatar == null) return null;
            string name = HumanTrait.BoneName[(int)human];
            foreach (HumanBone b in avatar.humanDescription.human)
                if (b.humanName == name) return b.boneName;
            return null;
        }

        /// <summary>Every visible part of the samurai wears its clan's material.</summary>
        private static bool UsesClan(GameObject prefab, Archetype a)
        {
            foreach (Renderer r in prefab.transform.Find("Model").GetComponentsInChildren<Renderer>())
                foreach (Material mat in r.sharedMaterials)
                {
                    Material clan = mat != null ? CharacterModelSetup.SamuraiMaterial(mat.name, a.Clan) : null;
                    if (clan != null && clan != mat) return false;
                }
            return true;
        }

        /// <summary>Every submesh of the rigged model draws with its own URP material, textured, none missing.</summary>
        private static bool UsesOwnMaterials(GameObject prefab, CharacterModelSetup.RiggedModel m)
        {
            var renderers = prefab.transform.Find("Model").GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length == 0) return false;
            foreach (SkinnedMeshRenderer r in renderers)
            {
                if (!r.gameObject.activeSelf || !r.enabled || r.sharedMesh == null || r.sharedMaterials.Length < r.sharedMesh.subMeshCount) return false;
                foreach (Material mat in r.sharedMaterials)
                    if (mat == null || mat != CharacterModelSetup.RiggedMaterial(m, mat.name) || mat.GetTexture("_BaseMap") == null) return false;
            }
            return true;
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────

        private static void Sample(GameObject model, AnimationClip clip, float time)
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(model, clip, time);
            AnimationMode.EndSampling();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static Avatar LoadAvatar(string path)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is Avatar avatar) return avatar;
            return null;
        }

        private static AnimationClip LoadClip(string path, string clipName)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is AnimationClip clip && clip.name == clipName && !clip.name.StartsWith("__preview__"))
                    return clip;
            Debug.LogError($"{Tag} No se encontró el clip '{clipName}' en {path}.");
            return null;
        }
    }
}
