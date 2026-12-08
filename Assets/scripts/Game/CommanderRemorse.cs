using UnityEngine;

/// <summary>
/// (2026-11-29, Axel: "al final, al ver que vamos a matar al Comandante, él solo se mate con su propia espada por
/// arrepentimiento") the Commander cannot fall to the player's blade: once his health is down to <see cref="AtFraction"/>
/// (his HealthSystem.Floor holds him there) he stops fighting, kneels in the flowers and says his last words
/// (<see cref="Line"/>); then he drives his own katana through his belly and falls. No blow reaches him meanwhile (his
/// i-frames). His death is an ordinary one: his BossArena is cleared, BossAftermath says its line and the family appears
/// (FamilyReunion). Once only.
/// </summary>
public class CommanderRemorse : MonoBehaviour
{
    public BossArena Arena;
    [Tooltip("The Commander's health (fraction) at which he gives up the fight.")]
    [Range(0.05f, 0.5f)] public float AtFraction = 0.2f;
    [Tooltip("What he says, kneeling.")]
    public NarrationLine Line;
    [Tooltip("Seconds kneeling before the blade.")]
    public float KneelSeconds = 3.5f;
    [Tooltip("Seconds from the blade to his fall.")]
    public float BladeSeconds = 1.1f;

    /// <summary>He is kneeling, or dead by his own hand.</summary>
    public bool Started => _start >= 0f;
    /// <summary>He is dead.</summary>
    public bool Done { get; private set; }

    private Enemy _enemy;
    private HealthSystem _health;
    private EnemyWeapon _weapon;
    private float _start = -1f;
    private bool _bladeIn;

    private void Start()
    {
        _enemy = Arena != null ? Arena.Boss : null;
        _health = _enemy != null ? _enemy.Health : null;
        _weapon = _enemy != null ? _enemy.GetComponent<EnemyWeapon>() : null;
        if (_health != null) _health.Floor = Mathf.CeilToInt(_health.MaxHealth * AtFraction);
    }

    private void Update()
    {
        if (Done || _enemy == null || _health == null) return;
        if (_health.IsDead) { Done = true; return; }
        if (_start < 0f)
        {
            if (!Arena.Closed || _health.Fraction > AtFraction + 0.001f) return;
            Begin();
            return;
        }
        float t = Time.time - _start;
        _health.ActivateIFrames(1f);   // no blow of the player's reaches him now
        if (!_bladeIn && t >= KneelSeconds) Blade();
        if (_bladeIn && t >= KneelSeconds + BladeSeconds) Die();
    }

    private void Begin()
    {
        _start = Time.time;
        EnemyCoordinator.Release(_enemy);
        _enemy.Stop();
        // Out of the fight for good: his state machine and his grip stop (re-enabled for his death)
        _enemy.enabled = false;
        if (_weapon != null) _weapon.enabled = false;
        Player player = Player.Instance;
        if (player != null)
        {
            Vector3 to = player.transform.position - _enemy.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) _enemy.transform.rotation = Quaternion.LookRotation(to);
        }
        _enemy.Anim.PlayMeditation(0.6f);
        if (Line != null) Narrator.Say(Line);
    }

    /// <summary>His katana, turned on himself: the blade through the belly, its hilt in front, its tip out at the back.</summary>
    private void Blade()
    {
        _bladeIn = true;
        GameObject held = _enemy.HeldWeapon;
        Animator animator = _enemy.GetComponentInChildren<Animator>();
        Transform hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        Vector3 belly = hips != null ? hips.position + Vector3.up * 0.15f : _enemy.transform.position + Vector3.up * 0.7f;
        if (held != null && held.activeInHierarchy)
        {
            Vector3 axis = BladeAxis(held);
            Vector3 into = (-_enemy.transform.forward + Vector3.up * 0.25f).normalized;
            held.transform.rotation = Quaternion.FromToRotation(held.transform.rotation * axis, into) * held.transform.rotation;
            held.transform.position = belly - into * 0.35f;
            if (hips != null) held.transform.SetParent(hips, true);   // it stays in him as he falls
        }
        _enemy.KeepsWeapon = true;   // the blade stays where it is: nothing drops to the ground
        CombatEvents.RaiseHit(_enemy.transform, _health, StrikeKind.Blade, true, belly, _health.CurrentHealth, HitResult.Taken);
    }

    private void Die()
    {
        Done = true;
        _enemy.enabled = true;   // its death state (and the arena, the aftermath) through the ordinary death
        _health.Floor = 0;
        _health.InstantKill();
    }

    /// <summary>The weapon's long axis in its own space, from its pivot (the grip) toward the tip.</summary>
    private static Vector3 BladeAxis(GameObject weapon)
    {
        Bounds b = default;
        bool any = false;
        foreach (MeshFilter mf in weapon.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds local = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = weapon.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        if (!any) return Vector3.forward;
        Vector3 size = b.size;
        int k = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        Vector3 axis = k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward;
        return Mathf.Abs(b.max[k]) >= Mathf.Abs(b.min[k]) ? axis : -axis;
    }
}
