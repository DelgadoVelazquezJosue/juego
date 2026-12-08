using UnityEngine;

/// <summary>
/// Puts the left hand on the handle in a two-handed hold (2026-12-01, Axel: "las armas cuando las utilizas no se agarran
/// bien con la mano"). HandGrip.AimTwoHanded turns the weapon along the line from the left hand to the right one, but the
/// mocap's hands were as far apart as the actor's stick needed: the left one hung up to 45 cm off the end of the kanabo's
/// handle. Keeping that line (the blow's direction), the left fist slides along it to <see cref="Gap"/> behind the right
/// one, its thumb toward the striking part as the right one's, by a two-bone IK of the left arm. Always behind the right
/// fist: where the actor's left hand led (lead −1: the blade past the left hand, away from the chest) the left fist goes
/// back past the right one along the same line, as in a kendo guard (the right hand at the guard, the left at the
/// pommel); in front of the right fist the katana has 11 cm of handle, its guard. No allocations.
/// </summary>
public sealed class LeftHandSeat
{
    /// <summary>From the right fist's grip to the left one's along the handle (m): two fists side by side.</summary>
    public const float Gap = 0.1f;

    private readonly Transform _upper, _lower, _hand, _index, _little;
    private readonly Vector3 _gripLocal;

    public bool Valid { get; }

    /// <summary>How far (m) the left fist's grip ended from its seat in the last Apply (tests).</summary>
    public float LastMiss { get; private set; } = -1f;

    public LeftHandSeat(Animator animator)
    {
        if (animator == null || !animator.isHuman) return;
        _upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        _lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        _index = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
        _little = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
        if (_upper == null || _lower == null || _index == null || _little == null) return;
        if (!HandGrip.Frame(animator, false, out _hand, out _gripLocal, out _)) return;
        Valid = true;
    }

    /// <summary>
    /// Seats the left fist on <paramref name="weapon"/>'s handle (its origin is the right fist's grip, +Y toward the
    /// striking part), <paramref name="weight"/> of the way; <paramref name="lead"/> 0 (no side chosen yet) leaves the
    /// hand alone.
    /// </summary>
    public void Apply(Transform weapon, float weight, float lead)
    {
        if (!Valid || weapon == null || weight <= 0.001f || lead == 0f) return;
        weight = Mathf.Clamp01(weight);
        Vector3 along = weapon.up;

        // The hand turned so its thumb side points along the handle toward the striking part (as the right hand's)
        Quaternion handFrom = _hand.rotation;
        Quaternion turned = Quaternion.FromToRotation(_index.position - _little.position, along) * handFrom;
        Quaternion handTo = Quaternion.Slerp(handFrom, turned, weight);
        _hand.rotation = handTo;

        // Where the fist's grip is now, and where it goes: Gap behind the right fist on the handle's line
        Vector3 grip = _hand.TransformPoint(_gripLocal);
        Vector3 seat = weapon.position - along * Gap;
        Vector3 wrist = _hand.position + (seat - grip) * weight;

        Quaternion upperFrom = _upper.rotation, lowerFrom = _lower.rotation;
        TwoBone(wrist);
        if (weight < 1f)
        {
            _upper.rotation = Quaternion.Slerp(upperFrom, _upper.rotation, weight);
            _lower.rotation = Quaternion.Slerp(lowerFrom, _lower.rotation, weight);
        }
        _hand.rotation = handTo; // the arm turned the hand with it: back to the turn it was given
        LastMiss = Vector3.Distance(_hand.TransformPoint(_gripLocal), seat);
    }

    /// <summary>The upper arm and the forearm bent so the wrist reaches <paramref name="target"/>, in the arm's own bend plane.</summary>
    private void TwoBone(Vector3 target)
    {
        Vector3 a = _upper.position, b = _lower.position, c = _hand.position;
        float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
        float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 0.01f, (ab + bc) * 0.999f);
        // The elbow: from its angle now to the one the reach needs (law of cosines)
        Vector3 toC = c - b, toA = a - b;
        Vector3 bendAxis = Vector3.Cross(toC, toA);
        if (bendAxis.sqrMagnitude < 1e-8f) bendAxis = _upper.right;   // a straight arm: bend it about its own side
        float now = Vector3.Angle(toA, toC);
        float wanted = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - reach * reach) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
        _lower.rotation = Quaternion.AngleAxis(now - wanted, bendAxis.normalized) * _lower.rotation;
        // The shoulder: the wrist onto the target's line
        _upper.rotation = Quaternion.FromToRotation(_hand.position - a, target - a) * _upper.rotation;
    }
}
