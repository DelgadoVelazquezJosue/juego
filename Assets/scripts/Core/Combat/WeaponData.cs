using UnityEngine;

/// <summary>The weapons of the GDD (§5.10, §18): what the player picks up and the enemies drop.</summary>
public enum WeaponKind { Katana, Kanabo, Yari }

/// <summary>
/// One attack with a weapon, measured on the player's model with the weapon in its hand (WeaponSetup, decision
/// P42): its clip state and rate and the moments of AttackData as normalized clip time. Serialized in the
/// WeaponData so each weapon carries its own move set (D5).
/// </summary>
[System.Serializable]
public class WeaponAttack
{
    public string name = "Ataque";
    [Tooltip("Animator state of the player's controller that plays it.")]
    public string state;
    [Tooltip("Length (s) of the clip at rate 1.")]
    public float length = 1f;
    public float rate = 1f;
    [Tooltip("Where the clip starts playing (normalized).")]
    public float startAt;
    [Tooltip("Strike window, full extension (normalized).")]
    public float hitStart = 0.3f, impact = 0.4f, hitEnd = 0.5f;
    [Tooltip("A second strike in the same clip (normalized; end <= start: none). Measured by WeaponSetup (2026-11-29).")]
    public float hitStart2, hitEnd2;
    [Tooltip("The next attack of the chain may start / moving interrupts the recovery (normalized).")]
    public float chainOpen = 0.55f, moveCancel = 0.75f;
    [Tooltip("Horizontal distance (m) from the hips to the blade's tip at full extension.")]
    public float reach = 1.2f;
    [Tooltip("Root travel (m) of the clip up to the impact.")]
    public float stepToImpact;
    [Tooltip("Seconds the attacker freezes when the blow lands.")]
    public float hitStop = 0.07f;
    [Tooltip("The clip is mocap played with the Humanoid Foot IK (CMU, P44): the feet rig follows its foot goals.")]
    public bool footIK;
    [Tooltip("A two-handed blow (P44): the weapon follows the line of both hands, not the right wrist alone.")]
    public bool twoHanded;
    [Tooltip("In a two-handed blow the blade runs past the left hand (measured: the actor's left hand led).")]
    public bool leftLeads;

    [Tooltip("Pace of the wind-up, the strike and the recovery on top of the rate (P50): the weapon's weight.")]
    public float windUpPace = 1f, strikePace = 1f, recoveryPace = 1f;

    [Tooltip("Least the body steps forward into the blow by the impact (m), target or not (P50): the weight of a heavy swing.")]
    public float commitStep;

    [Tooltip("Longest the clip's own step may carry the body with no target in reach (m; 0 = the whole step, P50).")]
    public float maxFreeStep;

    [System.NonSerialized] private AttackData _data;

    /// <summary>The attack as the combat states play it (built once).</summary>
    public AttackData Data => _data ??= new AttackData(name, state, length, rate, startAt, HumanBodyBones.RightHand, 0.06f,
                                                        hitStart, impact, hitEnd, chainOpen, moveCancel, reach, stepToImpact, hitStop,
                                                        state, armed: true, footIK: footIK, twoHanded: twoHanded, leftLeads: leftLeads,
                                                        windUpPace: windUpPace, strikePace: strikePace, recoveryPace: recoveryPace,
                                                        commitStep: commitStep, maxFreeStep: maxFreeStep,
                                                        hitStart2: hitStart2, hitEnd2: hitEnd2);
}

/// <summary>
/// Immutable data container for a weapon definition.
/// ScriptableObject — create via Assets > Create > WarriorWoke > Weapon Data.
///
/// Best practices:
///  - ScriptableObject avoids per-instance allocations; shared across all WeaponHolder instances.
///  - All fields are ReadOnly at runtime through properties.
///  - Follows SRP: pure data, zero behaviour.
/// </summary>
[CreateAssetMenu(fileName = "NewWeaponData", menuName = "WarriorWoke/Weapon Data")]
public class WeaponData : ScriptableObject
{
    // ─── Identity ─────────────────────────────────────────────────────────────────
    [Header("Identity")]
    [SerializeField] private string weaponName = "New Weapon";
    [SerializeField] private Sprite icon;
    [SerializeField] private WeaponKind kind = WeaponKind.Katana;

    // ─── Combat Stats ──────────────────────────────────────────────────────────────
    [Header("Combat Stats")]
    [Tooltip("Damage applied by a light attack with this weapon.")]
    [SerializeField] private int lightAttackDamage = 10;

    [Tooltip("Damage applied by a heavy attack with this weapon.")]
    [SerializeField] private int heavyAttackDamage = 25;

    [Tooltip("Hitbox sphere radius override (0 = use Hitbox default).")]
    [SerializeField] private float hitboxRadius = 0f;

    [Tooltip("Force applied to the enemy Rigidbody on a heavy hit.")]
    [SerializeField] private float knockbackForce = 5f;

    [Tooltip("Radius (m) of the blade's sweep (from its Base to its Punta).")]
    [SerializeField] private float sweepRadius = 0.06f;

    [Tooltip("The sound of a blow of this weapon that lands (null: its kind's, a blade's or a club's). The bokken's wood (P51).")]
    [SerializeField] private SoundCue hitCue;

    // ─── Model and moves (P42) ────────────────────────────────────────────────────
    [Header("Model and moves")]
    [Tooltip("The weapon held in the hand (Assets/Prefabs/Weapons: the fist at its origin, Base and Punta children).")]
    [SerializeField] private GameObject heldPrefab;
    [Tooltip("The weapon lying on the ground, ready to be picked up with E (WeaponPickup).")]
    [SerializeField] private GameObject pickupPrefab;
    [Tooltip("The light chain (J): up to 3 (GDD §5.6), measured with the weapon in the player's hand.")]
    [SerializeField] private WeaponAttack[] lightAttacks = new WeaponAttack[0];
    [Tooltip("The heavy attack (K).")]
    [SerializeField] private WeaponAttack heavyAttack = new WeaponAttack();

    // ─── Pickup ───────────────────────────────────────────────────────────────────
    [Header("Pickup")]
    [Tooltip("Unique string ID used to reference this weapon type in gameplay systems.")]
    [SerializeField] private string weaponId;

    // ─── Read-Only Properties ─────────────────────────────────────────────────────
    public string WeaponName        => weaponName;
    public Sprite Icon              => icon;
    public WeaponKind Kind          => kind;
    public int    LightAttackDamage => lightAttackDamage;
    public int    HeavyAttackDamage => heavyAttackDamage;
    public float  HitboxRadius      => hitboxRadius;
    public float  KnockbackForce    => knockbackForce;
    public float  SweepRadius       => sweepRadius;
    public string WeaponId          => weaponId;
    public GameObject HeldPrefab    => heldPrefab;
    public GameObject PickupPrefab  => pickupPrefab;
    public WeaponAttack[] LightAttacks => lightAttacks;
    public WeaponAttack HeavyAttack => heavyAttack;
    public SoundCue HitCue          => hitCue;

    /// <summary>What the blow sounds like (CombatEvents): the kanabo is a club, the others blades.</summary>
    public StrikeKind Strike => kind == WeaponKind.Kanabo ? StrikeKind.Club : StrikeKind.Blade;

    /// <summary>Writes the weapon (WeaponSetup, with its moves measured in the player's hand).</summary>
    public void Configure(string displayName, WeaponKind weaponKind, int lightDamage, int heavyDamage, float knockback, float bladeRadius,
                          GameObject held, GameObject pickup, WeaponAttack[] light, WeaponAttack heavy)
    {
        weaponName = displayName;
        weaponId = displayName.ToLowerInvariant();
        kind = weaponKind;
        lightAttackDamage = lightDamage;
        heavyAttackDamage = heavyDamage;
        knockbackForce = knockback;
        sweepRadius = bladeRadius;
        heldPrefab = held;
        pickupPrefab = pickup;
        lightAttacks = light;
        heavyAttack = heavy;
    }
}
