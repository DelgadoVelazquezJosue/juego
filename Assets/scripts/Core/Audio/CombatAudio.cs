using UnityEngine;

/// <summary>
/// The sound of the blows (GDD §23, decision P41): listens to CombatEvents and plays what each moment of
/// an attack sounds like. The swing sounds when the limb or the weapon starts its measured strike phase
/// (the attack executed, hit or not); an impact only for a blow that landed (Taken), by what struck and
/// where (a punch to the head is sharper than one to the body); a block for one that a guard stopped
/// (Guarded); nothing for one that was dodged. An attack reports each target once, so an impact never
/// sounds twice for one blow. The voice (effort, pain) is the character's: CharacterAudio.
/// Lives on the GameManager prefab, next to AudioManager.
/// </summary>
public class CombatAudio : MonoBehaviour
{
    [SerializeField] private CombatSounds sounds;
    [Tooltip("Volume of a light blow relative to a heavy one.")]
    [SerializeField, Range(0f, 1f)] private float lightVolume = 0.85f;

    public CombatSounds Sounds => sounds;

    private void OnEnable()
    {
        CombatEvents.WindUp += OnWindUp;
        CombatEvents.Swung += OnSwung;
        CombatEvents.Hit += OnHit;
    }

    private void OnDisable()
    {
        CombatEvents.WindUp -= OnWindUp;
        CombatEvents.Swung -= OnSwung;
        CombatEvents.Hit -= OnHit;
    }

    private void OnWindUp(StrikeInfo s)
    {
        if (sounds == null) return;
        if (s.Kind == StrikeKind.Arrow) AudioManager.Play(sounds.bowDraw, s.Position);
        else AudioManager.Play(sounds.windUp, s.Position, s.Heavy ? 1f : 0.7f);
    }

    private void OnSwung(StrikeInfo s)
    {
        if (sounds == null) return;
        SoundCue cue = s.Kind switch
        {
            StrikeKind.Punch => sounds.punchSwing,
            StrikeKind.Kick => sounds.kickSwing,
            StrikeKind.Blade => sounds.bladeSwing,
            StrikeKind.Club => sounds.clubSwing,
            StrikeKind.Charge => sounds.clubSwing,
            StrikeKind.Arrow => sounds.bowRelease,
            _ => null
        };
        AudioManager.Play(cue, s.Position, s.Heavy ? 1f : lightVolume, null, s.Kind == StrikeKind.Charge ? 0.8f : 1f);
    }

    /// <summary>Pitch of a parry's clash, relative to a block's (P44).</summary>
    private const float ParryPitch = 1.12f;

    private void OnHit(HitInfo h)
    {
        if (sounds == null) return;
        SoundCue cue = null;
        if (h.Target == null) cue = h.Kind == StrikeKind.Arrow ? sounds.arrowWorld : null; // into a wall or the floor
        else if (h.Result == HitResult.Taken)
        {
            cue = h.Kind switch
            {
                StrikeKind.Punch => h.Head ? sounds.punchHead : sounds.punchBody,
                StrikeKind.Kick => sounds.kickBody,
                StrikeKind.Blade => sounds.bladeBody,
                StrikeKind.Club => sounds.clubBody,
                StrikeKind.Charge => sounds.chargeBody,
                StrikeKind.Arrow => sounds.arrowBody,
                _ => null
            };
            // A weapon with its own impact (the bokken's wood, P51)
            if (h.Kind == StrikeKind.Blade || h.Kind == StrikeKind.Club)
            {
                WeaponHolder holder = h.Attacker != null ? h.Attacker.GetComponent<WeaponHolder>() : null;
                if (holder != null && holder.CurrentWeapon != null && holder.CurrentWeapon.HitCue != null) cue = holder.CurrentWeapon.HitCue;
            }
        }
        else if (h.Result == HitResult.Guarded || h.Result == HitResult.Parried)
            cue = h.Kind switch
            {
                StrikeKind.Blade => sounds.blockBlade,
                StrikeKind.Club or StrikeKind.Charge => sounds.blockHeavy,
                _ => sounds.blockUnarmed
            };
        // A parry (P44) rings out: the block's clash at full volume and a little higher
        bool parried = h.Result == HitResult.Parried;
        AudioManager.Play(cue, h.Point, h.Heavy || parried || h.Kind == StrikeKind.Kick ? 1f : lightVolume, null, parried ? ParryPitch : 1f);
    }
}
