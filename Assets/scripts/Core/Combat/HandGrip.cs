using UnityEngine;

/// <summary>
/// Where a Humanoid fist holds a weapon (decisions P40, P42): the point inside the closed fist and the axis
/// a held shaft runs along (from the little finger's knuckle toward the index's, out of the thumb side),
/// both in the hand bone's space. A weapon prefab (Assets/Prefabs/Weapons: the fist at its origin, +Y along
/// the blade, +Z where the edge faces) placed in this frame sits in the hand. Shared by EnemySetup (the
/// enemies' weapons, at edit time) and WeaponHolder (the player's, when a weapon is picked up).
/// </summary>
public static class HandGrip
{
    /// <summary>The grip frame of the right (or left) hand of <paramref name="animator"/>; false if it lacks the bones.</summary>
    public static bool Frame(Animator animator, bool right, out Transform hand, out Vector3 gripLocal, out Quaternion axisLocal)
    {
        hand = animator != null ? animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand) : null;
        gripLocal = Vector3.zero;
        axisLocal = Quaternion.identity;
        if (hand == null) return false;
        Transform index = animator.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
        Transform middle = animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        Transform little = animator.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
        if (index == null || middle == null || little == null) return false;
        Vector3 h = hand.position;
        Vector3 shaft = (index.position - little.position).normalized;
        Vector3 fingers = (middle.position - h).normalized;
        Vector3 palm = Vector3.Cross(index.position - h, little.position - h).normalized * (right ? -1f : 1f);
        Vector3 grip = h + (middle.position - h) * 0.85f + palm * 0.035f;
        gripLocal = hand.InverseTransformPoint(grip);
        // The shaft's local +Y; its +Z along the fingers (the blade's edge faces where the fingers point)
        Vector3 up = hand.InverseTransformDirection(shaft);
        Vector3 fwd = hand.InverseTransformDirection(Vector3.ProjectOnPlane(fingers, shaft).normalized);
        axisLocal = Quaternion.LookRotation(fwd, up);
        return true;
    }

    /// <summary>
    /// The two-handed grip (P44): the weapon, held by the right hand at <paramref name="baseLocal"/> (its
    /// one-handed grip frame), turned so its blade runs along the line of both hands and away from the chest —
    /// the way a stick held in both hands points (raised over the head it points up and back, cutting in front it
    /// points forward). The mocap of the two-handed cuts and blows (CMU) has unreliable wrists (few hand markers):
    /// the line between the two hands is the real axis of the stick the actor held, and which hand led changed from
    /// cut to cut, so the side is the one away from the chest (<paramref name="chest"/>). <paramref name="lead"/>
    /// keeps that side between frames (+1: past the right hand, −1: past the left hand, 0: not chosen yet) and
    /// switches it only when the other side clearly points away (no flicker when the line crosses the chest's
    /// direction); a blow keeps the side chosen for its clip (<paramref name="keepLead"/>: measured by the tools, the
    /// actor's grip does not change within a cut, and a switch would snap the blade round). <paramref name="weight"/>
    /// blends from the one-handed grip (0) to the two-handed one (1). Hands closer than 5 cm give no axis: the
    /// one-handed grip stays. No allocations.
    /// </summary>
    public static void AimTwoHanded(Transform weapon, Transform rightHand, Transform leftHand, Transform chest, Quaternion baseLocal,
                                    float weight, ref float lead, bool keepLead = false)
    {
        if (weapon == null) return;
        weapon.localRotation = baseLocal;
        if (weight <= 0f || rightHand == null || leftHand == null || chest == null) return;
        Vector3 axis = rightHand.position - leftHand.position;
        float length = axis.magnitude;
        // Hands almost together give a noisy line: the grip eases back to the one-handed frame instead of snapping
        weight *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MinHandsApart, FullHandsApart, length));
        if (weight <= 0f) return;
        axis /= length;
        Vector3 outward = (rightHand.position + leftHand.position) * 0.5f - chest.position;
        float away = outward.sqrMagnitude > 0.0001f ? Vector3.Dot(axis, outward.normalized) : 0f;
        if (lead == 0f) lead = away >= 0f ? 1f : -1f;
        else if (!keepLead && away * lead < -LeadHysteresis) lead = -lead;
        Quaternion aim = Quaternion.FromToRotation(weapon.up, axis * lead);
        weapon.rotation = Quaternion.Slerp(Quaternion.identity, aim, Mathf.Clamp01(weight)) * weapon.rotation;
    }

    /// <summary>Hands this far apart (m) or less give no axis; from FullHandsApart the line of both hands rules.</summary>
    private const float MinHandsApart = 0.03f, FullHandsApart = 0.08f;

    /// <summary>How clearly (cosine) the other side must point away from the chest before the blade switches to it.</summary>
    private const float LeadHysteresis = 0.25f;

    /// <summary>
    /// How much the line of both hands points away from the chest, past the right hand (positive) or past the left
    /// one (negative), weighted by how fast the hands move (the blow, not the stillness around it): one sample of a
    /// clip's choice of side (the tools add them up over the clip).
    /// </summary>
    public static float LeadScore(Transform rightHand, Transform leftHand, Transform chest, float handsSpeed)
    {
        if (rightHand == null || leftHand == null || chest == null) return 0f;
        Vector3 axis = rightHand.position - leftHand.position;
        Vector3 outward = (rightHand.position + leftHand.position) * 0.5f - chest.position;
        if (axis.sqrMagnitude < 0.0025f || outward.sqrMagnitude < 0.0001f) return 0f;
        return Vector3.Dot(axis.normalized, outward.normalized) * handsSpeed;
    }

    /// <summary>The upper chest of a Humanoid (the chest if it has none): where "away from the chest" starts.</summary>
    public static Transform ChestOf(Animator animator)
    {
        if (animator == null || !animator.isHuman) return null;
        Transform upper = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        return upper != null ? upper : animator.GetBoneTransform(HumanBodyBones.Chest);
    }

    /// <summary>
    /// Puts <paramref name="weapon"/> (a weapon prefab's root) in the hand: parented to the hand bone, at the
    /// grip frame, keeping its world size whatever the character's scale.
    /// </summary>
    public static bool Hold(Transform weapon, Animator animator, bool right)
    {
        if (!Frame(animator, right, out Transform hand, out Vector3 grip, out Quaternion axis)) return false;
        weapon.SetParent(hand, false);
        weapon.localPosition = grip;
        weapon.localRotation = axis;
        weapon.localScale = Vector3.one / Mathf.Max(0.01f, hand.lossyScale.x);
        return true;
    }

    /// <summary>
    /// Keeps the striking part (<paramref name="from"/> to <paramref name="to"/>) out of the body (2026-12-01, Axel: the
    /// blade through the body): where it passes within a body part's radius of the chest, the hips or the head, the
    /// weapon turns about the fist (its origin) just enough to clear it. Catches what the clips and the two-handed aim
    /// leave in (a blow's first frames, a guard close to the chest); the part next to the fist cannot swing away.
    /// <paramref name="weight"/> 0 leaves it as it is.
    /// </summary>
    public static void ClearBody(Transform weapon, Transform from, Transform to, Transform chest, Transform hips, Transform head, Vector3 forward, float weight)
    {
        if (weapon == null || from == null || to == null || weight <= 0f) return;
        for (int pass = 0; pass < 2; pass++)
        {
            ClearPart(weapon, from, to, chest, ChestClearance, forward, weight);
            ClearPart(weapon, from, to, hips, HipsClearance, forward, weight);
            ClearPart(weapon, from, to, head, HeadClearance, forward, weight);
        }
    }

    /// <summary>How far (m) the striking part keeps from the chest's, the hips' and the head's bone.</summary>
    public const float ChestClearance = 0.16f, HipsClearance = 0.15f, HeadClearance = 0.12f;

    private static void ClearPart(Transform weapon, Transform from, Transform to, Transform part, float radius, Vector3 forward, float weight)
    {
        if (part == null) return;
        Vector3 grip = weapon.position, a = from.position, b = to.position, center = part.position;
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(center - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        Vector3 closest = a + ab * t;
        Vector3 away = closest - center;
        float distance = away.magnitude;
        if (distance >= radius) return;
        Vector3 lever = closest - grip;
        if (lever.sqrMagnitude < 0.0025f) return;   // the fist's own spot: nothing to turn
        Vector3 push = distance > 0.005f ? away / distance : Vector3.ProjectOnPlane(forward, lever).normalized;
        Vector3 wanted = center + push * radius;
        Quaternion turn = Quaternion.FromToRotation(lever, wanted - grip);
        weapon.rotation = Quaternion.Slerp(Quaternion.identity, turn, Mathf.Clamp01(weight)) * weapon.rotation;
        weapon.position = grip;
    }
}
