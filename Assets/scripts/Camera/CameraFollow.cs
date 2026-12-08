using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Third-person orbit camera over the shoulder (GDD §15, decision P5). The player turns it freely
/// with the mouse: its yaw and pitch are its own, not the character's. Player movement is relative
/// to this camera (PlayerMovement), so the camera no longer follows the body's facing — turning the
/// character never swings the camera, and walking backward or pivoting does not drag it around.
/// The camera moves only with the mouse: an automatic recenter behind the body brought back the loop
/// where turning the body turns the camera, which turns "forward" again.
/// Includes a collision pull-in so the camera never clips through geometry.
/// Camera shake (GDD §15: strong blows taken or dealt) is an impulse: <see cref="AddShake"/> adds trauma
/// that decays on its own, and the shake is drawn on top of the follow pose (Perlin noise in pitch, roll
/// and a few centimetres of offset), never fed back into it: the smoothing keeps following the target as
/// if nothing happened. There is no yaw in the shake, so the flattened forward and right the movement
/// reads from this camera do not change (pitch keeps them; the roll's leak is under 0.01).
/// Story shots (P51): BeginShot places the camera at a point looking at another, FollowShot keeps it at an offset
/// from an object (a bone, the bokken's blade) looking at it, and EndShot brings it back behind the player; each
/// blends from where the camera is over the given seconds of scaled time (a pause holds it), so it never jumps.
/// During a shot the mouse does not turn the orbit and there is no shake. ClearShot drops a shot at once (Reiniciar
/// capítulo).
/// Combat framing (GDD §15, P52): while the player is in guard against a rival (PlayerMovement.GuardTarget) the camera
/// backs off combatDistanceBonus and, if the rival leaves the central combatFrameFraction of the screen's width, turns
/// the orbit toward it at combatTurnRate until it is well inside again. Moving the mouse wins: no turn while it moves
/// (and MouseLookHold s after).
/// Parkour framing (GDD §15, 2026-11-17: "se ajusta ligeramente en zonas de parkour" and shows the path ahead): while the
/// player vaults, mantles, hangs, climbs, drops or slides, and parkourHold s after, the camera backs off
/// parkourDistanceBonus (less than in combat, which wins), so a run of obstacles keeps it out instead of pumping.
/// Low ceilings (2026-11-29): <see cref="CameraCeilingClearance"/> caps the orbit's pitch under a roof or a beam, so the
/// camera flattens toward the shoulder's height instead of rising into it.
/// Zero GC allocations per frame in LateUpdate.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Target Tracking")]
    [Tooltip("Target transform to follow. If autoDetectTarget is disabled, assign manually here.")]
    [SerializeField] private Transform target;

    [Tooltip("Automatically detects the Player via events or scene search when true. If false, uses the manual Target assigned above.")]
    [SerializeField] private bool autoDetectTarget = true;

    [Header("Shoulder Framing")]
    [Tooltip("Height of the look point above the target's pivot. The Player's pivot is the torso's center (~1 m above the feet), so 0.6 aims at the neck.")]
    [SerializeField] private float shoulderHeight = 0.6f;

    [Tooltip("Sideways offset from the target, along the camera's right (positive = right shoulder).")]
    [SerializeField] private float shoulderSide = 0.35f;

    [Tooltip("Distance behind the shoulder point the camera sits.")]
    [SerializeField] private float distance = 4f;

    [Header("Orbit")]
    [Tooltip("Degrees of rotation per pixel of mouse movement.")]
    [SerializeField] private float mouseSensitivity = 0.12f;

    [Tooltip("Degrees per second the gamepad's right stick turns the orbit at full tilt (yaw; pitch at 60 %). 2026-11-19.")]
    [SerializeField] private float stickSpeed = 180f;

    [Tooltip("Degrees of rotation per pixel of a camera drag on a touch screen, measured on a 1080 px high screen (2026-12-01).")]
    [SerializeField] private float touchSensitivity = 0.18f;

    [Tooltip("Lowest and highest pitch (degrees; positive looks down).")]
    [SerializeField] private float minPitch = -30f, maxPitch = 50f;

    [Tooltip("Pitch when the camera snaps behind the target.")]
    [SerializeField] private float defaultPitch = 10f;

    [Tooltip("Lock and hide the cursor while playing (the pause frees it; a click locks it again).")]
    [SerializeField] private bool lockCursor = true;

    [Header("Smoothing")]
    [Tooltip("Position smoothing time (lower is snappier).")]
    [SerializeField] private float positionSmoothTime = 0.08f;

    [Header("Collision")]
    [Tooltip("Layers considered solid for camera collision avoidance.")]
    [SerializeField] private LayerMask collisionMask = ~0;

    [Tooltip("Radius of the sphere cast used to keep the camera out of geometry.")]
    [SerializeField] private float collisionRadius = 0.25f;

    [Tooltip("Extra pull-in distance from a collision hit point, to avoid clipping into the surface.")]
    [SerializeField] private float collisionBuffer = 0.15f;

    [Header("Low ceilings")]
    [Tooltip("Caps the orbit's pitch under roofs and beams, so the camera never rises into them.")]
    [SerializeField] private CameraCeilingClearance ceiling = new CameraCeilingClearance();

    [Header("Shake (impulse)")]
    [Tooltip("Largest pitch and roll (degrees) of a full shake (trauma 1).")]
    [SerializeField] private float shakeMaxAngle = 3.5f;

    [Tooltip("Largest offset (m) of a full shake, along the camera's right and up. Keep it under the collision buffer.")]
    [SerializeField] private float shakeMaxOffset = 0.07f;

    [Tooltip("Frequency (Hz) of the shake's noise.")]
    [SerializeField] private float shakeFrequency = 18f;

    [Tooltip("Trauma lost per second: 1.8 ends a full shake in ~0.55 s.")]
    [SerializeField] private float shakeDecay = 1.8f;

    [Tooltip("Most trauma the shake reaches, whatever is added (a hit storm never becomes a permanent shake).")]
    [SerializeField, Range(0f, 1f)] private float shakeMaxTrauma = 0.85f;

    [Header("Combat framing (P52)")]
    [Tooltip("How much farther (m) the camera sits while the player is in guard against a rival.")]
    [SerializeField] private float combatDistanceBonus = 0.6f;

    [Tooltip("Central fraction of the screen's width the rival is kept in: outside it, the orbit turns toward it.")]
    [SerializeField, Range(0.1f, 1f)] private float combatFrameFraction = 0.7f;

    [Tooltip("Speed (°/s) of the orbit's turn toward a rival out of frame.")]
    [SerializeField] private float combatTurnRate = 90f;

    [Tooltip("Speed (m/s) at which the camera backs off and comes back.")]
    [SerializeField] private float combatDistanceRate = 1.2f;

    [Header("Parkour framing (GDD §15)")]
    [Tooltip("How much farther (m) the camera sits during parkour, so the path ahead shows.")]
    [SerializeField] private float parkourDistanceBonus = 0.4f;

    [Tooltip("Seconds the parkour framing holds after the last parkour move (a run of obstacles does not pump the camera).")]
    [SerializeField] private float parkourHold = 1.5f;

    private float _lastParkourTime = -10f;

    /// <summary>Seconds after the mouse last moved during which the framing does not turn the orbit.</summary>
    private const float MouseLookHold = 0.5f;

    private PlayerMovement _movement;
    private Camera    _camera;
    private float     _distanceBonus;
    private bool      _reframing;
    private float     _lastLookTime = -10f;

    private Vector3   _positionVelocity;
    private Vector3   _followPosition;
    private float     _yaw, _pitch;
    private float     _appliedPitch;
    private float     _trauma, _shakeTime;

    private enum ShotMode { None, Fixed, Follow, Ending }
    private ShotMode   _shot;
    private Vector3    _shotPosition, _shotLookAt, _shotOffset;
    private Transform  _shotTarget;
    private Vector3    _blendFromPosition;
    private Quaternion _blendFromRotation;
    private float      _blendTime, _blendLength;

    /// <summary>A story shot holds the camera (or it is still blending back behind the player).</summary>
    public bool InShot => _shot != ShotMode.None;

    /// <summary>The camera frames a rival in guard (P52): it sits farther and keeps the rival on screen.</summary>
    public bool Framing { get; private set; }

    /// <summary>The camera sits a little farther for the parkour (GDD §15): during a parkour move and parkourHold s after.</summary>
    public bool ParkourFraming { get; private set; }

    /// <summary>Camera yaw (degrees, world). Movement input is relative to it.</summary>
    public float Yaw => _yaw;

    /// <summary>Current trauma (0–1): the shake drawn is its square.</summary>
    public float Trauma => _trauma;

    /// <summary>Where the camera follows (without the shake).</summary>
    public Vector3 FollowPosition => _followPosition;

    /// <summary>Rotation of the orbit as placed (without the shake; a low ceiling may flatten its pitch).</summary>
    public Quaternion OrbitRotation => Quaternion.Euler(_appliedPitch, _yaw, 0f);

    /// <summary>A low ceiling currently flattens the orbit.</summary>
    public bool UnderCeiling => ceiling.Lowering;

    /// <summary>
    /// An impulse: <paramref name="amount"/> of trauma (0–1; ~0.25 a light blow, ~0.6 a heavy one) that
    /// decays on its own. Adds up to <c>shakeMaxTrauma</c>.
    /// </summary>
    public void AddShake(float amount)
    {
        if (amount <= 0f) return;
        _trauma = Mathf.Min(shakeMaxTrauma, Mathf.Max(_trauma, 0f) + amount);
    }

    private void OnEnable()
    {
        Player.OnPlayerSpawned += HandlePlayerSpawned;
    }

    private void OnDisable()
    {
        Player.OnPlayerSpawned -= HandlePlayerSpawned;
        if (lockCursor) Cursor.lockState = CursorLockMode.None;
    }

    private void Awake()
    {
        // The camera must never collide with the character it orbits
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0) collisionMask &= ~(1 << playerLayer);
        _camera = GetComponent<Camera>();
        _followPosition = transform.position;
        InitializeTarget();
        if (_movement == null && target != null) _movement = target.GetComponent<PlayerMovement>(); // a target set in the Inspector
    }

    private void Start()
    {
        // Backup in case the Player spawned between Awake and Start
        if (target == null && autoDetectTarget)
            InitializeTarget();

        if (target != null)
            SnapToTarget();

        // A level loaded from a menu entry (Iniciar, Reiniciar nivel) takes the cursor at once: the click that
        // chose it was in the menu, and the camera only turns with the cursor locked
        if (lockCursor && !GamePause.IsPaused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        UpdateCursor();
        ReadLook();
    }

    private bool _watchingFall;
    private Vector3 _fallWatchFrom;

    /// <summary>
    /// (2026-11-28) A fall to death: the camera stops where it is, at the edge, and turns to watch the body drop to the
    /// bottom. The next respawn snaps it behind the player again.
    /// </summary>
    private bool WatchFall()
    {
        bool falling = _movement != null && _movement.IsFallingToDeath;
        if (!falling)
        {
            if (_watchingFall) { _watchingFall = false; _followPosition = transform.position; _positionVelocity = Vector3.zero; }
            return false;
        }
        if (!_watchingFall) { _watchingFall = true; _fallWatchFrom = transform.position; }
        transform.position = _fallWatchFrom;
        Vector3 look = target.position + Vector3.up * 0.9f - _fallWatchFrom;
        if (look.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-8f * Time.deltaTime));
        return true;
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (WatchFall()) return;

        UpdateFraming();
        float reach = CurrentDistance;
        Vector3 shoulderPoint = GetShoulderPoint(_yaw);
        _appliedPitch = ceiling.Apply(_pitch, shoulderPoint, _yaw, reach, Probe, Time.deltaTime);
        Quaternion orbit = Quaternion.Euler(_appliedPitch, _yaw, 0f);
        Vector3 back = orbit * Vector3.back;
        Vector3 desiredPosition = shoulderPoint + back * reach;

        if (Physics.SphereCast(shoulderPoint, collisionRadius, back, out RaycastHit hit, reach, collisionMask, QueryTriggerInteraction.Ignore))
            desiredPosition = shoulderPoint + back * Mathf.Max(hit.distance - collisionBuffer, 0.1f);

        _followPosition = Vector3.SmoothDamp(_followPosition, desiredPosition, ref _positionVelocity, positionSmoothTime);
        // (2026-11-28, Axel: in the town hall's narrow rooms the view broke through the walls while vaulting) the smoothing
        // may lag only going out: a wall between the shoulder and the smoothed position pulls the camera in at once
        Vector3 toCamera = _followPosition - shoulderPoint;
        float along = toCamera.magnitude;
        if (along > 0.05f && Physics.SphereCast(shoulderPoint, collisionRadius, toCamera / along, out RaycastHit blocked, along, collisionMask, QueryTriggerInteraction.Ignore))
        {
            _followPosition = shoulderPoint + toCamera / along * Mathf.Max(blocked.distance - collisionBuffer, 0.1f);
            _positionVelocity = Vector3.zero;
        }
        if (_shot == ShotMode.None) ApplyPose(orbit);
        else ApplyShot(orbit);
    }

    /// <summary>The orbit's distance behind the shoulder: the framing's bonus on top of the set distance.</summary>
    private float CurrentDistance => distance + _distanceBonus;

    /// <summary>The sphere and layers the camera keeps out of geometry with.</summary>
    private CameraProbe Probe => new CameraProbe(collisionRadius, collisionBuffer, collisionMask);

    // ─── Combat framing (P52) ────────────────────────────────────────────────────

    private void UpdateFraming()
    {
        Enemy rival = _movement != null && _shot == ShotMode.None && !GamePause.IsPaused ? _movement.GuardTarget : null;
        Framing = rival != null;
        bool free = _movement != null && _shot == ShotMode.None && !GamePause.IsPaused;
        if (free && IsParkour(_movement.StateMachine?.CurrentState)) _lastParkourTime = Time.time;
        ParkourFraming = free && !Framing && Time.time - _lastParkourTime < parkourHold;
        float bonus = Framing ? combatDistanceBonus : ParkourFraming ? parkourDistanceBonus : 0f;
        _distanceBonus = Mathf.MoveTowards(_distanceBonus, bonus, combatDistanceRate * Time.deltaTime);
        if (!Framing || Time.unscaledTime - _lastLookTime < MouseLookHold)
        {
            _reframing = false;
            return;
        }
        // Where the rival is across the screen: its bearing from the orbit's heading against the half-width of the view
        Vector3 to = rival.transform.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return;
        float bearing = Vector3.SignedAngle(Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward, to, Vector3.up);
        float across = Mathf.Abs(bearing) >= 89f ? float.PositiveInfinity
                     : Mathf.Tan(Mathf.Abs(bearing) * Mathf.Deg2Rad) / Mathf.Tan(HalfHorizontalFov() * Mathf.Deg2Rad);
        // Out of the central band it turns, and keeps turning until the rival is well inside (no hunting at the edge)
        if (across > combatFrameFraction) _reframing = true;
        else if (across < combatFrameFraction * 0.5f) _reframing = false;
        if (_reframing) _yaw += Mathf.Sign(bearing) * Mathf.Min(combatTurnRate * Time.deltaTime, Mathf.Abs(bearing));
    }

    /// <summary>A parkour move: a vault, a mantle, hanging, climbing or dropping from a ledge, or a slide.</summary>
    private bool IsParkour(PlayerState state) =>
        state != null && (state == _movement.VaultState || state == _movement.MantleState || state == _movement.LedgeGrabState ||
                          state == _movement.LedgeClimbState || state == _movement.LedgeDropState || state == _movement.SlideState);

    /// <summary>Half the camera's horizontal field of view (degrees).</summary>
    private float HalfHorizontalFov()
    {
        if (_camera == null) return 45f;
        float halfVertical = _camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        return Mathf.Atan(Mathf.Tan(halfVertical) * _camera.aspect) * Mathf.Rad2Deg;
    }

    // ─── Story shots (P51) ───────────────────────────────────────────────────────

    /// <summary>Blends over <paramref name="blendSeconds"/> to <paramref name="position"/>, looking at <paramref name="lookAt"/>.</summary>
    public void BeginShot(Vector3 position, Vector3 lookAt, float blendSeconds)
    {
        StartBlend(blendSeconds);
        _shot = ShotMode.Fixed;
        _shotPosition = position;
        _shotLookAt = lookAt;
    }

    /// <summary>Blends to <paramref name="offset"/> from <paramref name="followed"/> (world axes) and keeps looking at it.</summary>
    public void FollowShot(Transform followed, Vector3 offset, float blendSeconds)
    {
        if (followed == null) return;
        StartBlend(blendSeconds);
        _shot = ShotMode.Follow;
        _shotTarget = followed;
        _shotOffset = offset;
    }

    /// <summary>Blends from the shot back behind the player (the orbit turned to his facing).</summary>
    public void EndShot(float blendSeconds)
    {
        if (_shot == ShotMode.None) return;
        StartBlend(blendSeconds);
        _shot = ShotMode.Ending;
        if (target == null) return;
        PlaceBehindTarget();
    }

    /// <summary>Drops any shot at once, the camera behind the player.</summary>
    public void ClearShot()
    {
        _shot = ShotMode.None;
        _shotTarget = null;
        SnapToTarget();
    }

    private void StartBlend(float seconds)
    {
        _blendFromPosition = transform.position;
        _blendFromRotation = transform.rotation;
        _blendTime = 0f;
        _blendLength = Mathf.Max(seconds, 0f);
    }

    private void ApplyShot(Quaternion orbit)
    {
        _blendTime += Time.deltaTime;
        float k = _blendLength > 0f ? Mathf.SmoothStep(0f, 1f, _blendTime / _blendLength) : 1f;
        Vector3 position;
        Quaternion rotation;
        switch (_shot)
        {
            case ShotMode.Fixed:
                position = _shotPosition;
                rotation = Look(_shotLookAt - _shotPosition);
                break;
            case ShotMode.Follow when _shotTarget != null:
                position = _shotTarget.position + _shotOffset;
                rotation = Look(-_shotOffset);
                break;
            case ShotMode.Follow:
                position = transform.position;
                rotation = transform.rotation;
                break;
            default: // Ending: back to the follow pose
                position = _followPosition;
                rotation = orbit;
                break;
        }
        transform.SetPositionAndRotation(Vector3.Lerp(_blendFromPosition, position, k), Quaternion.Slerp(_blendFromRotation, rotation, k));
        if (_shot == ShotMode.Ending && k >= 1f) _shot = ShotMode.None;
    }

    private Quaternion Look(Vector3 direction) =>
        direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : transform.rotation;

    /// <summary>The follow pose, with the shake on top (never stored in the follow state).</summary>
    private void ApplyPose(Quaternion orbit)
    {
        if (_trauma <= 0f)
        {
            transform.SetPositionAndRotation(_followPosition, orbit);
            return;
        }
        float shake = _trauma * _trauma;
        _shakeTime += Time.deltaTime * shakeFrequency;
        float pitch = shakeMaxAngle * shake * Noise(0.37f);
        float roll  = shakeMaxAngle * 0.6f * shake * Noise(17.3f);
        Vector3 offset = (orbit * Vector3.right) * (shakeMaxOffset * shake * Noise(41.7f)) +
                         (orbit * Vector3.up) * (shakeMaxOffset * shake * Noise(73.1f));
        transform.SetPositionAndRotation(_followPosition + offset, orbit * Quaternion.Euler(pitch, 0f, roll));
        _trauma = Mathf.Max(0f, _trauma - shakeDecay * Time.deltaTime);
    }

    /// <summary>Smooth noise in −1…1 along the shake's time, one channel per seed (Perlin rarely leaves ±0.6: stretched).</summary>
    private float Noise(float seed) => Mathf.Clamp((Mathf.PerlinNoise(seed, _shakeTime) * 2f - 1f) * 1.6f, -1f, 1f);

    // ─── Orbit ───────────────────────────────────────────────────────────────────

    private void ReadLook()
    {
        if (GamePause.IsPaused || InShot) { TouchInput.ConsumeLook(); return; }
        ReadStick();
        ReadTouchLook();
        Mouse mouse = Mouse.current;
        if (mouse == null || (lockCursor && Cursor.lockState != CursorLockMode.Locked)) return;
        Vector2 delta = mouse.delta.ReadValue();
        if (delta.sqrMagnitude < 0.0001f) return;
        _lastLookTime = Time.unscaledTime; // the framing gives way to the mouse (P52)
        float k = mouseSensitivity * GameSettings.MouseSensitivity; // the options' multiplier (P45)
        _yaw   += delta.x * k;
        _pitch  = Mathf.Clamp(_pitch - delta.y * k, minPitch, maxPitch);
    }

    /// <summary>The gamepad's right stick turns the orbit like the mouse (GDD §14, 2026-11-19), with the same multiplier.</summary>
    private void ReadStick()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return;
        Vector2 stick = pad.rightStick.ReadValue(); // the stick's default deadzone applies
        if (stick.sqrMagnitude < 0.0001f) return;
        _lastLookTime = Time.unscaledTime;
        float k = stickSpeed * GameSettings.MouseSensitivity * Time.unscaledDeltaTime;
        _yaw   += stick.x * k;
        _pitch  = Mathf.Clamp(_pitch - stick.y * k * 0.6f, minPitch, maxPitch);
    }

    /// <summary>
    /// A drag on the right half of a touch screen turns the orbit like the mouse (TouchControls, Android, 2026-12-01),
    /// in pixels of a 1080 px high screen, with the same multiplier.
    /// </summary>
    private void ReadTouchLook()
    {
        Vector2 delta = TouchInput.ConsumeLook();
        if (delta.sqrMagnitude < 0.0001f) return;
        _lastLookTime = Time.unscaledTime;
        float k = touchSensitivity * GameSettings.MouseSensitivity;
        _yaw   += delta.x * k;
        _pitch  = Mathf.Clamp(_pitch - delta.y * k, minPitch, maxPitch);
    }

    private void UpdateCursor()
    {
        // The pause owns the cursor while it is open (GamePause, P45)
        if (!lockCursor || GamePause.IsPaused) return;
        // Escape opens the pause (PauseMenu), which frees the cursor; a click locks it again
        Mouse mouse = Mouse.current;
        // A gamepad takes it too (2026-11-19): with it the player never clicks
        if ((mouse != null && mouse.leftButton.wasPressedThisFrame) || InputDevices.UsingGamepad)
            Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
    }

    private Vector3 GetShoulderPoint(float yaw)
    {
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 head = target.position + Vector3.up * shoulderHeight;
        // (2026-11-28) against a wall on the shoulder's side the point stays this side of it: a point inside the wall let
        // the collision cast start in it, miss it, and the view went through
        float side = Mathf.Abs(shoulderSide);
        if (side > 0.01f && Physics.SphereCast(head, collisionRadius, right * Mathf.Sign(shoulderSide), out RaycastHit wall, side, collisionMask, QueryTriggerInteraction.Ignore))
            side = Mathf.Max(wall.distance - collisionBuffer, 0f);
        return head + right * (Mathf.Sign(shoulderSide) * side);
    }

    // ─── Target ──────────────────────────────────────────────────────────────────

    private void HandlePlayerSpawned(Player player)
    {
        if (!autoDetectTarget || player == null) return;
        SetTarget(player.transform, snapImmediately: true);
    }

    /// <summary>
    /// Asigna un nuevo objetivo a seguir. Si snapImmediately es true, alinea la cámara de inmediato sin retraso de suavizado.
    /// </summary>
    public void SetTarget(Transform newTarget, bool snapImmediately = false)
    {
        target = newTarget;
        _movement = target != null ? target.GetComponent<PlayerMovement>() : null;
        if (target == null) return;

        if (snapImmediately)
            SnapToTarget();
    }

    /// <summary>
    /// Teletransporta instantáneamente la cámara detrás del hombro del target, mirando hacia donde
    /// mira el target (útil tras spawn/respawn).
    /// </summary>
    public void SnapToTarget()
    {
        if (target == null) return;

        ApplyPose(PlaceBehindTarget());
    }

    /// <summary>Turns the orbit to the target's facing at the default pitch (capped by a ceiling at once) and places the follow point there.</summary>
    private Quaternion PlaceBehindTarget()
    {
        _yaw   = target.eulerAngles.y;
        _pitch = defaultPitch;
        float reach = CurrentDistance;
        Vector3 shoulderPoint = GetShoulderPoint(_yaw);
        _appliedPitch = ceiling.Settle(_pitch, shoulderPoint, _yaw, reach, Probe);
        Quaternion orbit = Quaternion.Euler(_appliedPitch, _yaw, 0f);
        _followPosition = shoulderPoint + orbit * Vector3.back * reach;
        _positionVelocity = Vector3.zero;
        return orbit;
    }

    private void InitializeTarget()
    {
        if (target != null || !autoDetectTarget) return;

        if (Player.Instance != null)
        {
            SetTarget(Player.Instance.transform, snapImmediately: true);
            return;
        }

        Player player = FindAnyObjectByType<Player>();
        if (player != null)
        {
            SetTarget(player.transform, snapImmediately: true);
        }
        else
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                SetTarget(playerObj.transform, snapImmediately: true);
        }
    }
}
