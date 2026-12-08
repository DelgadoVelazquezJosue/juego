using UnityEngine;

/// <summary>
/// A door that slides open and shut instead of appearing and vanishing (2026-11-28, Axel: "al eliminar al jefe la
/// puerta desaparece, eso no tiene sentido"): its closed place is where the builder put it; open, it rests
/// <see cref="OpenOffset"/> (local) away, beside the doorway. Its collider moves with it. BossArena drives it.
/// </summary>
public class SlidingDoor : MonoBehaviour
{
    [Tooltip("Where the door rests when open, from its closed place (local to its parent).")]
    public Vector3 OpenOffset;
    [Tooltip("Seconds it takes to slide all the way.")]
    public float Seconds = 1.2f;
    [Tooltip("It starts open.")]
    public bool StartOpen;

    private Vector3 _closed;
    private float _t;
    private bool _open, _ready;

    /// <summary>It is open or opening.</summary>
    public bool IsOpen => _open;

    /// <summary>It has finished sliding.</summary>
    public bool Settled => Mathf.Approximately(_t, _open ? 1f : 0f);

    private void Awake() => Init();

    private void Init()
    {
        if (_ready) return;
        _ready = true;
        _closed = transform.localPosition;
        _open = StartOpen;
        _t = _open ? 1f : 0f;
        Apply();
    }

    /// <summary>Slides open or shut (<paramref name="instant"/>: at once, a reset).</summary>
    public void SetOpen(bool open, bool instant = false)
    {
        Init();
        _open = open;
        if (instant)
        {
            _t = open ? 1f : 0f;
            Apply();
        }
    }

    private void Update()
    {
        float target = _open ? 1f : 0f;
        if (Mathf.Approximately(_t, target)) return;
        _t = Mathf.MoveTowards(_t, target, Time.deltaTime / Mathf.Max(0.05f, Seconds));
        Apply();
    }

    private void Apply() => transform.localPosition = _closed + OpenOffset * Mathf.SmoothStep(0f, 1f, _t);
}
