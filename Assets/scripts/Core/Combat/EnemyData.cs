using UnityEngine;

/// <summary>Combat archetype of an enemy (GDD §12–§13).</summary>
public enum EnemyKind { Light, Heavy, Archer, Boss }

/// <summary>The two bosses' identities (GDD §13): the rival clan's leader (world 1) and the Commander (final).</summary>
public enum BossStyle { None, ClanLeader, Commander }

/// <summary>What an enemy holds (the Sketchfab models of Assets/Prefabs/Weapons, P42); Unarmed: its fists and feet (the raider, P53).</summary>
public enum EnemyWeaponKind { Katana, Kanabo, Bow, Unarmed }

/// <summary>
/// The guard an enemy holds with its arms while it waits in a fight (P44, the stance layer of its controller):
/// none, a one-handed sword (the light warrior's), the two-handed katana (the bosses'), the kanabo on the shoulder.
/// </summary>
public enum EnemyStance { None, OneHandedSword, Katana, Kanabo }

/// <summary>
/// One attack of an enemy: its Animator state and the measured phases of its clip (P40: EnemySetup samples
/// each clip on Ch45 and finds where the weapon hand strikes). The weapon can only hurt between
/// <see cref="activeStart"/> and <see cref="activeEnd"/> (normalized clip time), once per target.
/// </summary>
[System.Serializable]
public class EnemyAttack
{
    public string name = "Attack";
    [Tooltip("Animator state of the attack (EnemyAnimator.controller).")]
    public string state;
    [Tooltip("Clip length (s) at rate 1, and the playback rate.")]
    public float length = 1f, rate = 1f;
    [Tooltip("Normalized clip time when the weapon starts and stops striking (measured: the weapon hand's fast part).")]
    public float activeStart = 0.3f, activeEnd = 0.5f;
    public int damage = 10;
    [Tooltip("A heavy blow: telegraphed (the wind-up is held), staggers the player, breaks a guard.")]
    public bool heavy;
    [Tooltip("Distance (m, from the enemy's center to the target's) from which the attack is started.")]
    public float reach = 1.8f;
    [Tooltip("The clip's own step (a dash, a charge) moves the body, stopped at arm's length from the target.")]
    public bool rootMotion;
    [Tooltip("A charge: the body itself strikes (its shoulder and chest), while the clip's travel is fastest.")]
    public bool bodyHit;
    [Tooltip("Extra metres the body travels toward the target while the weapon strikes (for clips without their own step).")]
    public float lunge;
    [Tooltip("Seconds the wind-up is held before the strike (the telegraph of a heavy blow).")]
    public float windupHold;
    [Tooltip("Seconds of extra recovery after the clip: the opening the player can punish.")]
    public float vulnerableAfter;
    [Tooltip("Index of the attack that may follow in a combo (−1: none).")]
    public int next = -1;
    [Tooltip("A two-handed blow (P44, the katana's and the kanabo's CMU moves): the weapon follows the line of both hands.")]
    public bool twoHanded;
    [Tooltip("In a two-handed blow the blade runs past the left hand (measured: the actor's left hand led).")]
    public bool leftLeads;
    [Tooltip("An unarmed blow (P53): the fist or the foot that strikes (LastBone: the held weapon strikes).")]
    public HumanBodyBones limb = HumanBodyBones.LastBone;

    /// <summary>The blow strikes with a fist or a foot, not with a weapon (P53).</summary>
    public bool Unarmed => limb != HumanBodyBones.LastBone;

    /// <summary>A lunge: it closes the distance itself, so it opens from afar (Enemy.ChooseAttack prefers it beyond 2.2 m).</summary>
    public bool IsLunge => lunge > 0.5f || (rootMotion && reach > 3.5f);
}

/// <summary>
/// Immutable data of an enemy archetype (D5): GDD values (health, damage, behavior) and the tuning of its
/// AI. ScriptableObject — the assets (Assets/Data/Enemies) are written by Tools → Warrior Woke → Configurar
/// Enemigos (EnemySetup), with the measured attack phases. Read-only at runtime.
/// </summary>
[CreateAssetMenu(fileName = "NewEnemyData", menuName = "WarriorWoke/Enemy Data")]
public class EnemyData : ScriptableObject
{
    [Header("Identity")]
    public string enemyName = "Enemy";
    public EnemyKind kind = EnemyKind.Light;
    public BossStyle bossStyle = BossStyle.None;
    public EnemyWeaponKind weapon = EnemyWeaponKind.Katana;

    [Header("Vitals (GDD §5.11)")]
    public int maxHealth = 80;
    [Tooltip("Damage taken (within PoiseWindow s) that interrupts and staggers it: low = every blow flinches it, high = only heavy blows.")]
    public int poise = 15;
    [Tooltip("Seconds of invulnerability after a hit (below the player's 0.25 s chain cadence).")]
    public float iFrames = 0.1f;

    [Header("Movement")]
    public float walkSpeed = 1.6f, runSpeed = 4.5f, strafeSpeed = 1.8f;
    [Tooltip("Fastest turn (°/s) toward the target.")]
    public float turnRate = 540f;

    [Header("Perception (GDD §21)")]
    public float sightRange = 18f;
    [Tooltip("Half angle (°) of the field of view.")]
    public float sightAngle = 70f;
    [Tooltip("A target moving fast or fighting within this distance is heard (also behind or out of sight).")]
    public float hearingRange = 8f;
    [Tooltip("Seconds without seeing the target before it goes to look where it was last seen.")]
    public float loseTime = 3f;
    [Tooltip("Seconds it looks around where the target was before going back to its post.")]
    public float investigateTime = 4f;

    [Header("Combat")]
    [Tooltip("Distance band (m) it keeps to the target while waiting to attack.")]
    public float preferredMin = 2.2f, preferredMax = 3.2f;

    /// <summary>Where in its band (0 = preferredMin, 1 = preferredMax) it waits for its turn to attack.</summary>
    public const float WaitingPoint = 0.6f;

    /// <summary>The distance (m) it waits at in its band: its opening attacks must reach from there (EnemySetup checks it).</summary>
    public float WaitingDistance => Mathf.Lerp(preferredMin, preferredMax, WaitingPoint);
    [Tooltip("Seconds between its attacks (GDD §5.14: every ~0.5–1.5 s).")]
    public float attackIntervalMin = 0.6f, attackIntervalMax = 1.3f;
    public EnemyAttack[] attacks = new EnemyAttack[0];
    [Range(0f, 1f), Tooltip("Chance to raise the guard when the target starts an attack in front of it.")]
    public float blockChance = 0.1f;
    [Range(0f, 1f), Tooltip("Chance to dodge when the target starts an attack in front of it.")]
    public float dodgeChance = 0.3f;
    [Range(0f, 1f), Tooltip("Chance to attack at once when the target is open (recovering from its own attack or a hit).")]
    public float punishChance = 0.5f;
    [Tooltip("Share of a frontal hit's damage that gets through its guard.")]
    public float guardDamageKept = 0.2f;

    [Header("Body (P44)")]
    [Tooltip("Its guard held by the arms while it waits in a fight (stance layer).")]
    public EnemyStance stance = EnemyStance.None;
    [Tooltip("It dodges with a swordsman's low slide (the bosses) instead of a roll (the light warrior, the archers).")]
    public bool dodgeSlides;
    [Tooltip("A heavy blow knocks it to the ground (it gets up after); otherwise it only staggers (the big ones).")]
    public bool knockedDownByHeavy = true;

    [Header("Ranged (archer)")]
    public int arrowDamage = 10;
    public float arrowSpeed = 28f;
    [Tooltip("Seconds it aims (draws) before releasing.")]
    public float aimTime = 0.7f;
    [Tooltip("Closer than this (m) it backs away to its range.")]
    public float retreatDistance = 5f;

    [Header("Dagger (archer, P42)")]
    [Tooltip("The target this close (m) catches the archer: it draws its dagger and fights up close (0: never).")]
    public float meleeEnterDistance = 0f;
    [Tooltip("The target this far (m) again: it sheathes the dagger and goes back to the bow (above the enter distance: no flicker).")]
    public float meleeExitDistance = 6f;
    [Tooltip("Distance band (m) it keeps with the dagger out.")]
    public float meleePreferredMin = 1f, meleePreferredMax = 1.6f;
    [Tooltip("Seconds it takes to draw or sheathe the dagger (the clip, measured).")]
    public float switchTime = 0.8f;

    [Header("Drop (GDD §12)")]
    [Tooltip("The weapon it leaves on the ground when it dies, for the player to pick up with E (none: nothing).")]
    public WeaponData dropWeapon;
    [Range(0f, 1f), Tooltip("Chance it leaves it.")]
    public float dropChance = 1f;

    /// <summary>It draws a dagger when the target comes close (an archer with melee attacks).</summary>
    public bool HasDagger => kind == EnemyKind.Archer && meleeEnterDistance > 0f && attacks != null && attacks.Length > 1;
}
