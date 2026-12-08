using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The level's first moment (2026-11-20, Axel: "al iniciar el juego el protagonista se tenga que quitar un trozo de madera de
/// encima para simular que está herido"): he wakes crouched under a fallen roof beam. While it pins him the player is held
/// (CinematicLock) and the prompt asks for E (B on a gamepad) several times: each press heaves the beam a little; at the
/// last it is thrown off and rolls to the floor beside him. He is left hurt (half his health, which the regeneration brings
/// back) and still crouched, the way out of the burning house (the hole the tree tore, low: C keeps him crouched).
/// Happens once per load of the level, when the chapter begins with him at its start (not after a checkpoint nor a death).
/// AsentamientoLevelBuilder puts it on the beam.
/// </summary>
public class PinnedStart : MonoBehaviour
{
    [Tooltip("Where he starts (the chapter's start, feet): he is pinned only if he is there.")]
    public Vector3 StartPoint;

    [Tooltip("Where the beam rolls to once thrown off (world).")]
    public Vector3 RestPosition;
    public Quaternion RestRotation = Quaternion.identity;

    [Tooltip("Presses of E it takes to heave the beam off.")]
    public int Presses = 5;

    [Tooltip("The health he is left with (fraction of the maximum).")]
    [Range(0.1f, 1f)] public float HurtFraction = 0.5f;

    // The first steps (2026-11-23, Axel: first look around with the mouse, then the beam, then WASD to move), one at a time
    private const string LookText = "Ratón Mira a tu alrededor";
    private const string PinnedText = "E ×5 Quítate la viga de encima";
    private const string MoveText = "WASD Muévete";

    /// <summary>Degrees the camera turns that complete the look step.</summary>
    private const float LookAngle = 25f;

    /// <summary>Metres walked that complete the move step.</summary>
    private const float MoveDistance = 2f;

    private enum Phase { Waiting, Looking, Pinned, Throwing, Walking, Done }

    private Phase _phase = Phase.Waiting;
    private bool _armed;
    private int _count;
    private float _heave, _throwTime, _walked;
    private Vector3 _lookFrom, _lastFeet;
    private Vector3 _pinnedPosition;
    private Quaternion _pinnedRotation;
    private PlayerMovement _player;
    private StoryDirector _director;

    private void Awake()
    {
        _pinnedPosition = transform.position;
        _pinnedRotation = transform.rotation;
    }

    private void OnEnable() => Subscribe();

    private void Start() => Subscribe();   // the director may wake after this scenery scene

    private void OnDisable()
    {
        if (_director != null) _director.ChapterBegan -= OnChapterBegan;
        _director = null;
        // (P59, 2026-11-27: the look step holds the player too; a level unloaded during it left him locked)
        if (_phase == Phase.Looking || _phase == Phase.Pinned || _phase == Phase.Throwing) Release();
    }

    private void Subscribe()
    {
        if (_director != null || StoryDirector.Instance == null) return;
        _director = StoryDirector.Instance;
        _director.ChapterBegan += OnChapterBegan;
        if (_director.Current != null) _armed = true;   // the chapter began before this scene woke
    }

    private void OnChapterBegan(int chapter)
    {
        if (_phase == Phase.Waiting) _armed = true;
    }

    private void Update()
    {
        // (P59, 2026-11-27) Moved away from under the beam while held (a restart, a respawn, the tests' teleports): the
        // hold is over, or the lock would stay with nothing left to lift it
        if ((_phase == Phase.Looking || _phase == Phase.Pinned) && _player != null)
        {
            Vector3 away = _player.transform.position - StartPoint;
            away.y = 0f;
            if (away.magnitude > 1.5f) { Release(); TutorialPrompt.Hide(); _phase = Phase.Done; return; }
        }
        switch (_phase)
        {
            case Phase.Waiting: TryPin(); break;
            case Phase.Looking: Look(); break;
            case Phase.Pinned: Struggle(); break;
            case Phase.Throwing: Throw(); break;
            case Phase.Walking: Walk(); break;
        }
    }

    private void TryPin()
    {
        if (!_armed || GamePause.IsPaused || GamePause.CinematicLock) return;
        if (_director != null && _director.Busy) return;   // still loading: wait for the chapter to begin
        if (_director != null && !string.IsNullOrEmpty(_director.LastCheckpoint)) { _armed = false; _phase = Phase.Done; return; }
        _player = Player.Instance != null ? Player.Instance.GetComponent<PlayerMovement>() : null;
        if (_player == null) return;
        Vector3 offset = _player.transform.position - StartPoint;
        offset.y = 0f;
        if (offset.magnitude > 1.5f) { _armed = false; _phase = Phase.Done; return; }

        _phase = Phase.Looking;
        _lookFrom = CameraForward();
        _count = 0;
        _heave = 0f;
        _player.StateMachine.ChangeState(_player.CrouchState);
        GamePause.CinematicLock = true;
        var health = _player.GetComponent<HealthSystem>();
        if (health != null) health.SetHealth(Mathf.CeilToInt(health.MaxHealth * HurtFraction));
        TutorialPrompt.Show(LookText);
    }

    /// <summary>Held under the beam, the camera still turns with the mouse (or the right stick): once it has, the beam.</summary>
    private void Look()
    {
        if (GamePause.IsPaused || Vector3.Angle(_lookFrom, CameraForward()) < LookAngle) return;
        _phase = Phase.Pinned;
        TutorialPrompt.Show(PinnedText);
    }

    private static Vector3 CameraForward()
    {
        Camera cam = Camera.main;
        if (cam == null) return Vector3.forward;
        Vector3 f = cam.transform.forward;
        f.y = 0f;
        return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
    }

    private void Struggle()
    {
        if (GamePause.IsPaused) return;
        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (pressed)
        {
            _count++;
            _heave = 1f;
            if (_count >= Presses)
            {
                _phase = Phase.Throwing;
                _throwTime = 0f;
                Release();
                TutorialPrompt.Show(MoveText);
                return;
            }
        }
        // Each press lifts the beam a hand's breadth; it sinks back onto his back
        _heave = Mathf.MoveTowards(_heave, 0f, Time.deltaTime * 2.5f);
        float lift = 0.12f * _heave * (0.6f + 0.4f * _count / Mathf.Max(1, Presses));
        transform.SetPositionAndRotation(_pinnedPosition + Vector3.up * lift, _pinnedRotation * Quaternion.Euler(-lift * 40f, 0f, 0f));
    }

    private void Throw()
    {
        _throwTime += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_throwTime / 0.55f));
        Vector3 arc = Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.4f;
        transform.SetPositionAndRotation(Vector3.Lerp(_pinnedPosition, RestPosition, t) + arc, Quaternion.Slerp(_pinnedRotation, RestRotation, t));
        if (t < 1f) return;
        _phase = Phase.Walking;
        _walked = 0f;
        _lastFeet = _player != null ? _player.transform.position : Vector3.zero;
    }

    /// <summary>The move prompt goes after a few steps (or when a zone's prompt, the breach's, has replaced it).</summary>
    private void Walk()
    {
        if (_player == null || TutorialPrompt.Text != MoveText) { _phase = Phase.Done; return; }
        Vector3 feet = _player.transform.position;
        Vector3 step = feet - _lastFeet;
        step.y = 0f;
        _lastFeet = feet;
        if (GamePause.IsPaused || GamePause.CinematicLock || step.magnitude > 1f) return;   // (a respawn is not walking)
        _walked += step.magnitude;
        if (_walked < MoveDistance) return;
        TutorialPrompt.Hide();
        _phase = Phase.Done;
    }

    private void Release()
    {
        GamePause.CinematicLock = false;
    }
}
