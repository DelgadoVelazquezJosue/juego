using UnityEngine;

// ────────────────────────────────────────────────────────────────────────────────
// PlayerKnockdownState and PlayerGetUpState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Thrown to the floor (2026-11-28, Axel: "que el jefe nos derribe antes de caer"): a scripted blow, not a hit reaction
/// (PlayerMovement.KnockDown, used by the level 2 leader's DojoCollapse). The body falls on its back in the death's clip
/// (Death01, Quaternius) and lies there until <see cref="LieTime"/>, then gets up (PlayerGetUpState). It cannot be hurt
/// meanwhile (the HealthSystem's invulnerability covers both): a body on the floor is not finished off.
/// </summary>
public class PlayerKnockdownState : PlayerState
{
    /// <summary>Seconds from the blow to getting up: the fall's clip, and a moment on the floor.</summary>
    public const float LieTime = 1.7f;

    public PlayerKnockdownState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    public override void Enter()
    {
        base.Enter();
        player.CancelSprint();
        player.StopTurning();
        player.StopHorizontal(player.Velocity.y);
    }

    public override void LogicUpdate()
    {
        if (Time.time - startTime >= LieTime) stateMachine.ChangeState(player.GetUpState);
    }

    public override void PhysicsUpdate() => player.StopHorizontal(player.Velocity.y);
}

/// <summary>Up from the floor after a knockdown (Quaternius "LayToIdle", as the enemies get up), then back to the fight.</summary>
public class PlayerGetUpState : PlayerState
{
    /// <summary>Seconds the clip takes at its rate (1.53 s at ×1.4, PlayerAnimationSetup).</summary>
    public const float Duration = 1.1f;

    public PlayerGetUpState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    public override void LogicUpdate()
    {
        if (Time.time - startTime >= Duration)
            stateMachine.ChangeState(player.HasMoveInput ? (PlayerState)player.RunState : player.IdleState);
    }

    public override void PhysicsUpdate() => player.StopHorizontal(player.Velocity.y);
}
