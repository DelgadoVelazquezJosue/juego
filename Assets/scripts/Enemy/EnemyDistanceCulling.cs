using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hides an enemy that is far and out of the fight (2026-12-01, arquitectura.md §7.8 phase 4): its renderers go off and
/// its Animator stops (CullCompletely), so a distant body costs neither skinning nor animation. The AI keeps running: the
/// NavMeshAgent moves the body, and the animation's root motion only matters in an attack, which needs the fight.
/// "Far" is a screen size, like the LODs: the body's height below <see cref="MinScreenHeight"/> of the screen, scaled by
/// the quality's LOD bias (PC 2: ~100 m; Mobile 1: ~50 m). Enemy adds it at runtime.
/// </summary>
public class EnemyDistanceCulling : MonoBehaviour
{
    /// <summary>Fraction of the screen's height under which a body out of the fight is hidden.</summary>
    public const float MinScreenHeight = 0.03f;

    /// <summary>Margin against flicker at the edge: shown again only above this many times the threshold.</summary>
    public const float ShowMargin = 1.15f;

    /// <summary>Seconds between checks (each enemy starts at a random offset).</summary>
    public const float CheckInterval = 0.25f;

    private Enemy _enemy;
    private Animator _animator;
    private AnimatorCullingMode _cullingMode;
    private Renderer[] _renderers;
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private float _nextCheck;

    /// <summary>Hidden now (tests).</summary>
    public bool Hidden { get; private set; }

    private void Awake()
    {
        _enemy = GetComponent<Enemy>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _nextCheck = Random.value * CheckInterval;
    }

    private void Start()
    {
        _animator = _enemy != null && _enemy.Anim != null ? _enemy.Anim.Animator : GetComponentInChildren<Animator>();
        if (_animator != null) _cullingMode = _animator.cullingMode;
    }

    private void OnDisable() => Show();

    private void Update()
    {
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + CheckInterval;
        Camera cam = Camera.main;
        if (cam == null || _enemy == null) return;

        if (_enemy.IsEngaged) { Show(); return; }
        float height = ScreenHeight(cam);
        if (!Hidden && height < MinScreenHeight) Hide();
        else if (Hidden && height > MinScreenHeight * ShowMargin) Show();
    }

    /// <summary>The body's height as a fraction of the screen's, times the LOD bias (as LODGroup measures it).</summary>
    private float ScreenHeight(Camera cam)
    {
        float body = (_enemy.Agent != null ? _enemy.Agent.height : 1.8f) * Mathf.Abs(transform.lossyScale.y);
        float distance = Mathf.Max(0.01f, Vector3.Distance(cam.transform.position, transform.position));
        float view = cam.orthographic ? cam.orthographicSize * 2f : 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        return body / view * QualitySettings.lodBias;
    }

    private void Hide()
    {
        Hidden = true;
        _hidden.Clear();
        foreach (Renderer r in _renderers)
        {
            if (r == null || !r.enabled) continue; // only what was on comes back
            r.enabled = false;
            _hidden.Add(r);
        }
        if (_animator != null) _animator.cullingMode = AnimatorCullingMode.CullCompletely;
    }

    private void Show()
    {
        if (!Hidden) return;
        Hidden = false;
        foreach (Renderer r in _hidden) if (r != null) r.enabled = true;
        _hidden.Clear();
        if (_animator != null) _animator.cullingMode = _cullingMode;
    }
}
