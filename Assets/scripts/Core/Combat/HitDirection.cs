using UnityEngine;

/// <summary>Where a blow comes from, relative to the body it hits (decision P47).</summary>
public enum HitSector { Front, Back, Left, Right }

/// <summary>
/// The hit reactions by direction (decision P47), shared by the player and every enemy: a blow steps the body away
/// from it with a step of the ACCAD actor's footwork (a step back for a blow from the front, forward for one from
/// behind, to the other side for one from a side), the quick variant for a heavy blow. The step is the clip's root
/// motion, applied with collisions (the player's motor, the enemy's NavMesh), and HitReaction adds the torso's
/// recoil on top. The Animator states (player and enemies) and their clips are named here.
/// </summary>
public static class HitDirection
{
    // Animator states, by where the blow came from
    public const string FrontState = "ReactFront", FrontHeavyState = "ReactFrontHeavy",
                        BackState = "ReactBack", BackHeavyState = "ReactBackHeavy",
                        LeftState = "ReactLeft", RightState = "ReactRight";

    // Clips (sub-clips of the ACCAD takes, PlayerAnimationSetup.CmuTakes), by where the step goes
    public const string StepBackClip = "Step_Back", StepBackHeavyClip = "Step_Back_Heavy",
                        StepForwardClip = "Step_Forward", StepForwardHeavyClip = "Step_Forward_Heavy",
                        StepLeftClip = "Step_Left", StepRightClip = "Step_Right";

    /// <summary>Playback rate of the steps: the actor's footwork (0.8–1.1 s) as a reaction (0.6–0.85 s).</summary>
    public const float Rate = 1.3f;

    /// <summary>Every reaction state with the clip it plays (the setup tools build them from this).</summary>
    public static readonly (string State, string Clip)[] States =
    {
        (FrontState, StepBackClip), (FrontHeavyState, StepBackHeavyClip),
        (BackState, StepForwardClip), (BackHeavyState, StepForwardHeavyClip),
        (LeftState, StepRightClip), (RightState, StepLeftClip),
    };

    private static readonly int FrontHash = Animator.StringToHash(FrontState), FrontHeavyHash = Animator.StringToHash(FrontHeavyState),
                                BackHash = Animator.StringToHash(BackState), BackHeavyHash = Animator.StringToHash(BackHeavyState),
                                LeftHash = Animator.StringToHash(LeftState), RightHash = Animator.StringToHash(RightState);

    /// <summary>The sector (four of 90°) of <paramref name="source"/> around <paramref name="body"/>.</summary>
    public static HitSector Sector(Transform body, Vector3 source)
    {
        Vector3 local = body.InverseTransformDirection(source - body.position);
        if (Mathf.Abs(local.z) >= Mathf.Abs(local.x)) return local.z >= 0f ? HitSector.Front : HitSector.Back;
        return local.x >= 0f ? HitSector.Right : HitSector.Left;
    }

    /// <summary>The Animator state of the reaction to a blow from <paramref name="sector"/> (the sides have one step).</summary>
    public static int Hash(HitSector sector, bool heavy)
    {
        switch (sector)
        {
            case HitSector.Back:  return heavy ? BackHeavyHash : BackHash;
            case HitSector.Left:  return LeftHash;
            case HitSector.Right: return RightHash;
            default:              return heavy ? FrontHeavyHash : FrontHash;
        }
    }

    /// <summary>True if <paramref name="stateHash"/> is one of the reactions.</summary>
    public static bool IsReaction(int stateHash) =>
        stateHash == FrontHash || stateHash == FrontHeavyHash || stateHash == BackHash || stateHash == BackHeavyHash ||
        stateHash == LeftHash || stateHash == RightHash;
}
