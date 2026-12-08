using UnityEngine;

/// <summary>
/// Closes a Humanoid hand round a weapon's handle (2026-11-30, Axel: "las armas cuando las utilizas no se agarran bien
/// con la mano"). The mocap the weapons use (CMU, ACCAD) has no fingers: the hand hung half open round the handle.
/// On the final pose, each finger of the hand is bent round the handle that HandGrip puts in it (the shaft runs from
/// the little finger's knuckle to the index's): the four fingers wrap the handle from the palm side and the thumb
/// closes over them. The bend is set in the hand's own frame, so it is the same whatever the clip does with the
/// fingers, and it eases in and out with the weight. No allocations.
/// </summary>
public sealed class FistGrip
{
    // Index, middle, ring, little, thumb: proximal, intermediate, distal each
    private static readonly HumanBodyBones[] RightBones =
    {
        HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
        HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
        HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
        HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
        HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
    };
    private static readonly HumanBodyBones[] LeftBones =
    {
        HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
        HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
        HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
        HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
        HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
    };

    /// <summary>Bend (°) of each joint of a finger round the handle, from the knuckle out (added up along the finger).</summary>
    public static readonly float[] FingerBend = { 62f, 88f, 42f };

    private readonly Transform _hand;
    private readonly Transform[] _bones = new Transform[15];
    private readonly Vector3[] _along = new Vector3[15];   // each bone's direction toward the next joint, in its own space
    private readonly bool _right;

    /// <summary>The hand has every finger bone the grip bends.</summary>
    public bool Valid { get; }

    public FistGrip(Animator animator, bool right)
    {
        _right = right;
        if (animator == null || !animator.isHuman) return;
        _hand = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (_hand == null) return;
        HumanBodyBones[] ids = right ? RightBones : LeftBones;
        for (int i = 0; i < 15; i++)
        {
            _bones[i] = animator.GetBoneTransform(ids[i]);
            if (_bones[i] == null) return;
        }
        // A bone's length does not change with the pose: its direction to the next joint, in its own space, is fixed.
        // The last joint (no next one mapped) points the way the joint before it does, in its own space.
        for (int i = 0; i < 15; i++)
        {
            Transform next = i % 3 < 2 ? _bones[i + 1] : _bones[i].childCount > 0 ? _bones[i].GetChild(0) : null;
            Vector3 world = next != null ? next.position - _bones[i].position : Vector3.zero;
            _along[i] = world.sqrMagnitude > 1e-8f ? _bones[i].InverseTransformDirection(world).normalized : _along[i - 1];
        }
        Valid = true;
    }

    /// <summary>Bends the fingers round the handle, <paramref name="weight"/> of the way (0: the clip's hand).</summary>
    public void Apply(float weight)
    {
        if (!Valid || weight <= 0.001f) return;
        weight = Mathf.Clamp01(weight);
        Vector3 h = _hand.position;
        Vector3 index = _bones[0].position, little = _bones[9].position;
        // The handle's axis, and the palm's side (where the handle is: HandGrip's frame)
        Vector3 shaft = (index - little).normalized;
        Vector3 palm = Vector3.Cross(index - h, little - h).normalized * (_right ? -1f : 1f);
        Vector3 reach = Vector3.zero;
        for (int f = 0; f < 4; f++)
        {
            // Out of the hand through this finger's knuckle, across the handle; bent toward the palm and round it
            Vector3 out0 = Vector3.ProjectOnPlane(_bones[f * 3].position - h, shaft).normalized;
            reach += out0;
            Vector3 axis = Vector3.Cross(out0, palm).normalized;
            float angle = 0f;
            for (int j = 0; j < 3; j++)
            {
                angle += FingerBend[j];
                Aim(f * 3 + j, Quaternion.AngleAxis(angle, axis) * out0, weight);
            }
        }
        // The thumb over the fingers: from its base across the palm's side, its tip along the handle toward the index
        reach.Normalize();
        Aim(13, (palm * 0.8f + shaft * 0.55f + reach * 0.2f).normalized, weight);
        Aim(14, (palm * 0.35f + shaft * 0.9f + reach * 0.35f).normalized, weight);
    }

    /// <summary>Turns bone <paramref name="i"/> so it points along <paramref name="direction"/>, <paramref name="weight"/> of the way.</summary>
    private void Aim(int i, Vector3 direction, float weight)
    {
        Transform bone = _bones[i];
        Vector3 now = bone.TransformDirection(_along[i]);
        Quaternion bent = Quaternion.FromToRotation(now, direction) * bone.rotation;
        bone.rotation = weight >= 1f ? bent : Quaternion.Slerp(bone.rotation, bent, weight);
    }
}
