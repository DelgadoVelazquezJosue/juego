using UnityEngine;

/// <summary>
/// (2026-12-01, Josue: "esos cubos están fuera de los muros, el jugador no puede estar ahí; que vuelva dentro de los muros,
/// a su último checkpoint") level 2 only: the village's play area is the street inside the palisade and the compound
/// walls, the secret storehouse's yard and the temple's precinct with the escape. Wherever the player ends up outside
/// all of <see cref="Areas"/> (behind the walls, among the houses at the back, past the edges) it is put back at its
/// last checkpoint (the level's start when that one is not inside the village), unhurt, as a respawn without dying.
/// Armed only once the player has been inside: a teleport (the level's arrival or its exit to the next one) re-arms it.
/// </summary>
public class VillageBounds : MonoBehaviour
{
    [Tooltip("Where the player may be (world XZ: min x, min z, size x, size z); outside all of them it goes back.")]
    public Rect[] Areas = new Rect[0];
    [Tooltip("Where it goes back when its checkpoint is not inside the village.")]
    public Vector3 StartPosition;
    public float StartYaw;
    [Tooltip("Seconds outside before it goes back.")]
    public float Grace = 0.2f;

    /// <summary>A move longer than this in one frame is a teleport (m), not a walk out of the village.</summary>
    private const float TeleportJump = 8f;
    private bool _armed;
    private Vector3 _last;
    private float _outsideFor;

    public bool Inside(Vector3 p)
    {
        foreach (Rect r in Areas)
            if (r.Contains(new Vector2(p.x, p.z))) return true;
        return false;
    }

    private void Update()
    {
        Player player = Player.Instance;
        if (player == null) return;
        Vector3 p = player.transform.position;
        bool inside = Inside(p);
        if (!_armed || (p - _last).sqrMagnitude > TeleportJump * TeleportJump)
        {
            _armed = inside;
            _last = p;
            _outsideFor = 0f;
            return;
        }
        _last = p;
        if (inside) { _outsideFor = 0f; return; }

        var movement = player.GetComponent<PlayerMovement>();
        if (movement == null) return;
        _outsideFor += Time.deltaTime;
        if (_outsideFor < Grace) return;
        SendBack(movement);
    }

    /// <summary>The player back at its last checkpoint, or at the level's start when that one is not inside the village.</summary>
    public void SendBack(PlayerMovement movement)
    {
        bool checkpoint = Inside(movement.RespawnPoint);
        Vector3 to = checkpoint ? movement.RespawnPoint : StartPosition;
        if (SendBack(movement, to, checkpoint ? movement.RespawnRotation : Quaternion.Euler(0f, StartYaw, 0f)))
        {
            _last = to;
            _outsideFor = 0f;
        }
    }

    /// <summary>Puts the living player at <paramref name="to"/>, at rest, unhurt; false when dead (death has its own respawn).</summary>
    public static bool SendBack(PlayerMovement movement, Vector3 to, Quaternion facing)
    {
        if (movement == null || movement.StateMachine == null) return false;
        var health = movement.GetComponent<HealthSystem>();
        if ((health != null && health.IsDead) || movement.StateMachine.CurrentState == movement.DeadState) return false;
        movement.EndRootMotion();
        movement.Teleport(to, facing);
        movement.StateMachine.ChangeState(movement.IdleState);
        return true;
    }
}
