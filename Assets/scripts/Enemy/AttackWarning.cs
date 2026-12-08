using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The warning of an enemy blow (decision P46): an outline around the enemy from the wind-up of a melee attack that
/// can really reach the player until its strike window closes, so the player reads it in time to dodge or parry. It
/// goes out when the attack recovers, is interrupted or ends, and while the player is out of the blow's reach, out of
/// its front or behind a wall. White for a quick blow; golden and wider for a heavy one (it holds its wind-up and
/// shrugs off light hits: dodge it). Arrows do not show it: the archer draws often, and the warning would stop
/// meaning "a blow is coming".
/// The outline is a copy of each skinned mesh of the model with the outline material (ThreatOutline, an inverted
/// hull), built once on Awake and switched on and off: no material of the model changes.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class AttackWarning : MonoBehaviour
{
    [SerializeField] private Material quickMaterial;
    [SerializeField] private Material heavyMaterial;
    [Tooltip("Margin (m) over the blow's reach: the player's body and the step into the blow.")]
    [SerializeField] private float reachMargin = 0.5f;
    [Tooltip("Widest angle (°) between the enemy's front and the player for the blow to be a threat.")]
    [SerializeField] private float frontAngle = 70f;
    [Tooltip("What stops a blow between the enemy and the player (as EnemyWeapon's blocking layers).")]
    [SerializeField] private LayerMask blockingLayers;

    private Enemy _enemy;
    private readonly List<SkinnedMeshRenderer> _outlines = new List<SkinnedMeshRenderer>();
    private Material _shown;
    private LineRenderer _aim;

    /// <summary>The outline is on.</summary>
    public bool IsShowing => _shown != null;

    /// <summary>The outline on is the heavy blow's.</summary>
    public bool IsHeavy => _shown != null && _shown == heavyMaterial;

    /// <summary>The outline's renderers (one per skinned mesh of the model).</summary>
    public IReadOnlyList<SkinnedMeshRenderer> Outlines => _outlines;

    /// <summary>Editor setup (EnemySetup).</summary>
    public void Configure(Material quick, Material heavy, LayerMask blocking)
    {
        quickMaterial = quick;
        heavyMaterial = heavy;
        blockingLayers = blocking;
    }

    private void Awake()
    {
        _enemy = GetComponent<Enemy>();
        var sources = new List<SkinnedMeshRenderer>(GetComponentsInChildren<SkinnedMeshRenderer>(true));
        foreach (SkinnedMeshRenderer source in sources)
        {
            if (source.sharedMesh == null) continue;
            var go = new GameObject(source.name + "_Aviso");
            go.layer = source.gameObject.layer;
            go.transform.SetParent(source.transform, false);
            var outline = go.AddComponent<SkinnedMeshRenderer>();
            outline.sharedMesh = source.sharedMesh;
            outline.rootBone = source.rootBone;
            outline.bones = source.bones;
            Enemy.WidenBounds(source);
            outline.localBounds = source.localBounds;
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outline.receiveShadows = false;
            outline.enabled = false;
            _outlines.Add(outline);
        }
    }

    private void OnDisable()
    {
        Show(null);
        if (_aim != null) _aim.enabled = false;
    }

    private void LateUpdate()
    {
        bool aiming = Aiming();
        Show(aiming ? heavyMaterial : Threat(out bool heavy) ? (heavy ? heavyMaterial : quickMaterial) : null);
        ShowAim(aiming);
    }

    /// <summary>
    /// (2026-11-28, Axel: "una alerta visual de que van a tirar una flecha para poder esquivarla") an archer drawing its
    /// bow at the player glows like a heavy blow, and a thin line runs from the bow to him until the arrow leaves.
    /// </summary>
    private bool Aiming()
    {
        if (_enemy == null || _enemy.IsDead || _enemy.StateMachine == null || !_enemy.TargetAlive) return false;
        return _enemy.StateMachine.CurrentState == _enemy.ShootState && _enemy.ShootState.Aiming;
    }

    private void ShowAim(bool on)
    {
        if (!on)
        {
            if (_aim != null) _aim.enabled = false;
            return;
        }
        if (_aim == null)
        {
            var go = new GameObject("Aviso_Flecha");
            go.transform.SetParent(transform, false);
            _aim = go.AddComponent<LineRenderer>();
            _aim.positionCount = 2;
            _aim.useWorldSpace = true;
            _aim.startWidth = 0.035f;
            _aim.endWidth = 0.01f;
            _aim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aim.receiveShadows = false;
            // (a plain vertex-coloured line: the outline material expands along normals a line does not have)
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) _aim.sharedMaterial = new Material(shader);
            _aim.startColor = new Color32(0xFF, 0x3B, 0x2F, 0xE6);
            _aim.endColor = new Color32(0xFF, 0x3B, 0x2F, 0x99);
        }
        Vector3 from = _enemy.BowMuzzle != null ? _enemy.BowMuzzle.position : transform.position + Vector3.up * 1.5f;
        _aim.SetPosition(0, from);
        _aim.SetPosition(1, _enemy.Perception.TargetChest);
        _aim.enabled = true;
    }

    /// <summary>The enemy is in a melee blow, before its strike window closes, that can reach the player.</summary>
    private bool Threat(out bool heavy)
    {
        heavy = false;
        if (_enemy == null || _enemy.IsDead || _enemy.StateMachine == null) return false;
        EnemyAttackState state = _enemy.AttackState;
        if (_enemy.StateMachine.CurrentState != state || state.Attack == null || state.Current == EnemyAttackState.Phase.Recovery)
            return false;
        Player player = Player.Instance;
        if (player == null || !_enemy.TargetAlive) return false;

        EnemyAttack attack = state.Attack;
        Vector3 to = player.transform.position - transform.position;
        to.y = 0f;
        float reach = attack.reach + attack.lunge + reachMargin;
        if (to.magnitude > reach || Vector3.Angle(transform.forward, to) > frontAngle) return false;
        // A wall in between stops the blow (EnemyWeapon checks the same): no warning through it
        Vector3 from = transform.position + Vector3.up * 1.2f, at = player.transform.position + Vector3.up * 1.2f;
        if (blockingLayers.value != 0 && Physics.Linecast(from, at, blockingLayers, QueryTriggerInteraction.Ignore)) return false;
        heavy = attack.heavy;
        return true;
    }

    private void Show(Material material)
    {
        if (material == _shown) return;
        _shown = material;
        foreach (SkinnedMeshRenderer outline in _outlines)
        {
            if (outline == null) continue;
            if (material != null)
            {
                var materials = new Material[outline.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                outline.sharedMaterials = materials;
            }
            outline.enabled = material != null;
        }
    }
}
