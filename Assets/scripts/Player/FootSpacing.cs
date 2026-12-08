using UnityEngine;

/// <summary>
/// Keeps the feet from crossing (2026-11-28, Axel: "la animación de correr, se cruzan sus pies"): the motion-captured
/// run puts each foot near the body's midline, and retargeted to this skeleton the feet passed over each other. On
/// the final pose (LateUpdate, after the Animator and Animation Rigging) the feet are measured across the body; when
/// they are closer than <see cref="MinGap"/> each thigh turns out about the body's forward axis just enough to open
/// the gap (at most <see cref="MaxAngle"/>). Only on the ground and outside the clips that carry the body
/// (parkour, a weapon's blows): there the clip's own feet are kept. Lives on the model (the Animator's GameObject); added by
/// PlayerAnimator. No allocations.
/// </summary>
public class FootSpacing : MonoBehaviour
{
    /// <summary>Narrowest the feet may be across the body (m, ankle to ankle).</summary>
    public const float MinGap = 0.18f;
    /// <summary>Most a thigh turns out (degrees).</summary>
    public const float MaxAngle = 12f;

    /// <summary>Set by PlayerAnimator: off while a clip carries the body.</summary>
    public PlayerMovement Movement { get; set; }

    private Transform _hips, _leftThigh, _rightThigh, _leftFoot, _rightFoot;
    private float _weight;

    private void Awake()
    {
        var animator = GetComponent<Animator>();
        if (animator == null || !animator.isHuman) { enabled = false; return; }
        _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        _leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        _rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        _leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        _rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (_hips == null || _leftThigh == null || _rightThigh == null || _leftFoot == null || _rightFoot == null) enabled = false;
    }

    private void LateUpdate()
    {
        // Blended in and out (0.15 s) so a clip that carries the body hands over without a snap
        // (2026-12-01) not in a weapon's blow either: the attacks are not root-motion driven, and turning the thigh out
        // moved a planted, locked foot up to 19 cm (the unarmed blows and kicks keep it, as tuned)
        bool armedBlow = Movement != null && Movement.StateMachine?.CurrentState is PlayerAttackState attack && attack.Data != null && attack.Data.Armed;
        bool active = Movement == null || (!Movement.IsRootMotionDriven && !armedBlow);
        _weight = Mathf.MoveTowards(_weight, active ? 1f : 0f, Time.deltaTime / 0.15f);
        if (_weight <= 0f) return;

        Vector3 right = transform.right, forward = transform.forward;
        // On the ground only: both feet below the hips by most of a leg
        float legL = Vector3.Distance(_leftThigh.position, _leftFoot.position), legR = Vector3.Distance(_rightThigh.position, _rightFoot.position);
        if (_hips.position.y - Mathf.Max(_leftFoot.position.y, _rightFoot.position.y) < 0.45f * Mathf.Max(legL, legR)) return;

        float gap = Vector3.Dot(_rightFoot.position - _leftFoot.position, right);
        if (gap >= MinGap) return;
        float open = (MinGap - gap) * 0.5f * _weight;   // each foot takes half
        // A positive turn about the forward axis carries a foot below the thigh to the right
        Turn(_leftThigh, forward, -Mathf.Min(Mathf.Atan2(open, legL) * Mathf.Rad2Deg, MaxAngle));
        Turn(_rightThigh, forward, Mathf.Min(Mathf.Atan2(open, legR) * Mathf.Rad2Deg, MaxAngle));
    }

    private static void Turn(Transform thigh, Vector3 axis, float degrees) => thigh.rotation = Quaternion.AngleAxis(degrees, axis) * thigh.rotation;
}
