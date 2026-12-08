using UnityEngine;

/// <summary>
/// How hard the combat's impacts feel (decision P44), in one place the team can tune in the Inspector without
/// touching code: the freeze of a blow that lands (hit stop) on the attacker and on the victim, the camera
/// shakes of the blows the player deals and parries, and the strength of the bodies' procedural flinch
/// (HitReaction). Every value is a scale or a duration small enough not to delay the controls: a hit stop
/// pauses the animation, never the input buffer, and a shake never moves the camera's yaw.
/// The asset lives in Assets/Data/Combat (FeedbackSetup creates it) and the Main Camera's DamageFeedback
/// publishes it as <see cref="Active"/>; without one, the defaults below apply.
/// </summary>
[CreateAssetMenu(fileName = "CombatFeel", menuName = "WarriorWoke/Combat Feel")]
public class CombatFeel : ScriptableObject
{
    [Header("Hit stop")]
    [Tooltip("Scale of every hit stop (the attacker's, measured per attack, and the victim's). 0 turns them off.")]
    [Range(0f, 2f)] public float hitStopScale = 1f;
    [Tooltip("Seconds a victim freezes under a light blow (less than 20 damage).")]
    [Range(0f, 0.2f)] public float victimHitStopLight = 0.05f;
    [Tooltip("Seconds a victim freezes under a heavy blow (20 damage or more).")]
    [Range(0f, 0.2f)] public float victimHitStopHeavy = 0.1f;
    [Tooltip("Seconds attacker and defender freeze when a blow is parried.")]
    [Range(0f, 0.2f)] public float parryHitStop = 0.08f;

    [Header("Camera shake (trauma, 0–1)")]
    [Tooltip("Scale of every combat shake (taken, dealt, parried). 0 turns them off (motion sensitivity).")]
    [Range(0f, 1.5f)] public float shakeScale = 1f;
    [Tooltip("A light blow of the player that lands (fist, cut).")]
    [Range(0f, 0.5f)] public float dealtLightShake = 0.07f;
    [Tooltip("A heavy blow of the player that lands (kick, heavy cut, a counter).")]
    [Range(0f, 0.6f)] public float dealtHeavyShake = 0.22f;
    [Tooltip("Extra for the kanabo's blows (its weight), added to the light or heavy shake.")]
    [Range(0f, 0.3f)] public float clubExtraShake = 0.06f;
    [Tooltip("The player parries a blow.")]
    [Range(0f, 0.5f)] public float parryShake = 0.16f;

    [Header("Procedural flinch (HitReaction)")]
    [Tooltip("Scale of the torso's recoil when a body is struck. 0 leaves only the animation.")]
    [Range(0f, 2f)] public float flinchScale = 1f;

    [Header("Hit reach")]
    [Tooltip("Metres added to the radius of every blow's sweep, the player's and the enemies' (2026-12-01, Axel: blows that " +
             "looked like they landed passed 12-15 cm off the body and did nothing). The same as a hurt volume that much wider.")]
    [Range(0f, 0.3f)] public float hitReach = 0.1f;

    private static CombatFeel _active, _defaults;

    /// <summary>The settings in use: the asset the camera published, or the defaults.</summary>
    public static CombatFeel Active
    {
        get
        {
            if (_active != null) return _active;
            if (_defaults == null)
            {
                _defaults = CreateInstance<CombatFeel>();
                _defaults.hideFlags = HideFlags.HideAndDontSave;
            }
            return _defaults;
        }
        set => _active = value;
    }
}
