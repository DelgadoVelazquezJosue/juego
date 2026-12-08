using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Captures and buffers all player inputs for a free-roam 3D character controller.
/// Input layout (GDD §14, decision P1):
///   Movement  : W/A/S/D or Arrow Keys (camera-relative forward/back/strafe)
///   Sprint    : Shift (held)
///   Walk      : Left Ctrl (held) — slow, oriented movement: strafe and walking backward (P28)
///   Jump      : Space
///   C         : slide when running with momentum, otherwise crouch / stand up (P2, P28)
///   Camera    : mouse (CameraFollow)
///   LightAtk  : left mouse button, or J
///   HeavyAtk  : right mouse button, or K
///   Block     : both mouse buttons (held, P54), or L (held)
///   Dodge     : Q (+ movement direction)
///   E         : pick up a weapon (GDD §5.10, P42)
///   Gamepad (GDD §14, 2026-11-19), on top of the keyboard and mouse: left stick moves, LT sprints, A jumps, X light,
///   Y heavy, LB blocks (held), RB dodges, B picks up, RT slides and the left stick's press walks (held).
///   Touch (Android, 2026-12-01), on top of both: TouchControls' virtual stick and buttons through TouchInput.
///   While GamePause.InputBlocked (paused, or just resumed) every input reads as released (P45).
///
/// Follows SRP — this class only reads hardware input and exposes it via IInputProvider.
/// Zero GC allocations per frame: no new() or string operations inside Update().
/// </summary>
public class PlayerInputHandler : MonoBehaviour, IInputProvider
{
    /// <summary>
    /// Seconds after one mouse button within which the other one makes the pair (the guard, P54): the blow the first
    /// click started is then cancelled before its strike.
    /// </summary>
    public const float MouseChordWindow = 0.08f;

    // ─── Input Action References (optional — New Input System) ──────────────────
    [Header("Optional Input Action References")]
    [SerializeField] private InputActionReference moveActionReference;
    [SerializeField] private InputActionReference sprintActionReference;
    [SerializeField] private InputActionReference jumpActionReference;
    [SerializeField] private InputActionReference slideActionReference;
    [SerializeField] private InputActionReference lightAttackActionReference;
    [SerializeField] private InputActionReference heavyAttackActionReference;
    [SerializeField] private InputActionReference blockActionReference;
    [SerializeField] private InputActionReference dodgeActionReference;
    [SerializeField] private InputActionReference interactActionReference;

    // ─── Buffered State ─────────────────────────────────────────────────────────
    private float _horizontalMove;
    private float _verticalMove;
    private bool _isSprintHeld;
    private bool _isWalkHeld;
    private bool _isJumpTriggered;
    private bool _isSlideTriggered;
    private bool _isLightAttackTriggered;
    private bool _isHeavyAttackTriggered;
    private bool _isBlockHeld;
    private bool _isDodgeTriggered;
    private bool _isInteractTriggered;

    // The mouse's pair (P54)
    private bool  _chordTriggered;          // the pair completed and the player has not taken it yet
    private bool  _chordHeld;               // the pair is held: the guard
    private bool  _mouseSpent;              // no button attacks until both are released (after the pair, the pause, a capture)
    private bool  _isChordPending;          // one button, pressed within the window: the pair may still come
    private bool  _cursorWasLocked;         // the cursor was captured last frame
    private float _firstClickTime = -10f;   // unscaled time of the single button's press

    // ─── IInputProvider Properties ───────────────────────────────────────────────
    public float HorizontalMove => _horizontalMove;
    public float VerticalMove => _verticalMove;
    public bool IsSprintHeld => _isSprintHeld;
    public bool IsWalkHeld => _isWalkHeld;
    public bool IsJumpTriggered => _isJumpTriggered;
    public bool IsSlideTriggered => _isSlideTriggered;
    public bool IsLightAttackTriggered => _isLightAttackTriggered;
    public bool IsHeavyAttackTriggered => _isHeavyAttackTriggered;
    public bool IsBlockHeld => _isBlockHeld;
    public bool IsDodgeTriggered => _isDodgeTriggered;
    public bool IsInteractTriggered => _isInteractTriggered;
    public bool IsChordPending => _isChordPending;

    // ─── Lifecycle ───────────────────────────────────────────────────────────────

    private void OnEnable()
    {
        moveActionReference?.action?.Enable();
        sprintActionReference?.action?.Enable();
        jumpActionReference?.action?.Enable();
        slideActionReference?.action?.Enable();
        lightAttackActionReference?.action?.Enable();
        heavyAttackActionReference?.action?.Enable();
        blockActionReference?.action?.Enable();
        dodgeActionReference?.action?.Enable();
        interactActionReference?.action?.Enable();
    }

    private void OnDisable()
    {
        moveActionReference?.action?.Disable();
        sprintActionReference?.action?.Disable();
        jumpActionReference?.action?.Disable();
        slideActionReference?.action?.Disable();
        lightAttackActionReference?.action?.Disable();
        heavyAttackActionReference?.action?.Disable();
        blockActionReference?.action?.Disable();
        dodgeActionReference?.action?.Disable();
        interactActionReference?.action?.Disable();
    }

    private void Update()
    {
        // Paused, or just resumed with the confirming key still down (P45): nothing reaches the player, and
        // what was latched is dropped so it does not fire on resuming
        if (GamePause.InputBlocked)
        {
            ClearInput();
            return;
        }
        ReadMovementInput();
        ReadParkourInput();
        ReadCombatInput();
        ReadInteractInput();
        ReadGamepad();
        ReadTouch();
    }

    /// <summary>
    /// The touch controls (Android, arquitectura.md §7.8 phase 1), added like the gamepad: the virtual stick moves only
    /// when nothing else does, the held buttons add to the others and the presses latch like theirs.
    /// </summary>
    private void ReadTouch()
    {
        Vector2 stick = TouchInput.Move;
        if (_horizontalMove == 0f && _verticalMove == 0f && stick.sqrMagnitude > 0f)
        {
            _horizontalMove = stick.x;
            _verticalMove   = stick.y;
        }
        _isSprintHeld |= TouchInput.SprintOn;
        _isBlockHeld  |= TouchInput.IsHeld(TouchButton.Block);
        if (TouchInput.ConsumePress(TouchButton.Jump))        _isJumpTriggered = true;
        if (TouchInput.ConsumePress(TouchButton.Slide))       _isSlideTriggered = true;
        if (TouchInput.ConsumePress(TouchButton.LightAttack)) _isLightAttackTriggered = true;
        if (TouchInput.ConsumePress(TouchButton.HeavyAttack)) _isHeavyAttackTriggered = true;
        if (TouchInput.ConsumePress(TouchButton.Dodge))       _isDodgeTriggered = true;
        if (TouchInput.ConsumePress(TouchButton.Interact))    _isInteractTriggered = true;
    }

    /// <summary>
    /// The gamepad (GDD §14 table, 2026-11-19), added to what the keyboard and mouse gave: the stick moves only when no
    /// key does, the held buttons add to the keys and the presses latch like theirs. The slide (outside the GDD) is RT,
    /// and walking (P28) the left stick's press.
    /// </summary>
    private void ReadGamepad()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return;
        Vector2 stick = pad.leftStick.ReadValue(); // the stick's default deadzone applies
        if (_horizontalMove == 0f && _verticalMove == 0f && stick.sqrMagnitude > 0f)
        {
            _horizontalMove = stick.x;
            _verticalMove   = stick.y;
        }
        _isSprintHeld |= pad.leftTrigger.ReadValue() > InputDevices.TriggerPress;
        _isWalkHeld   |= pad.leftStickButton.isPressed;
        _isBlockHeld  |= pad.leftShoulder.isPressed;
        if (pad.buttonSouth.wasPressedThisFrame)   _isJumpTriggered = true;
        if (pad.rightTrigger.wasPressedThisFrame)  _isSlideTriggered = true;
        if (pad.buttonWest.wasPressedThisFrame)    _isLightAttackTriggered = true;
        if (pad.buttonNorth.wasPressedThisFrame)   _isHeavyAttackTriggered = true;
        if (pad.rightShoulder.wasPressedThisFrame) _isDodgeTriggered = true;
        if (pad.buttonEast.wasPressedThisFrame)    _isInteractTriggered = true;
    }

    private void ClearInput()
    {
        _horizontalMove = 0f;
        _verticalMove = 0f;
        _isSprintHeld = false;
        _isWalkHeld = false;
        _isJumpTriggered = false;
        _isSlideTriggered = false;
        _isLightAttackTriggered = false;
        _isHeavyAttackTriggered = false;
        _isBlockHeld = false;
        _isDodgeTriggered = false;
        _isInteractTriggered = false;
        TouchInput.ClearPresses();
        // A button held through the pause (or the click on "Continuar") does nothing until both are released
        _chordTriggered = false;
        _chordHeld = false;
        _isChordPending = false;
        _mouseSpent = true;
    }

    private void ReadInteractInput()
    {
        // Interact (pick up a weapon) — E
        if (interactActionReference?.action != null)
        {
            if (interactActionReference.action.WasPressedThisFrame())
                _isInteractTriggered = true;
        }
        else if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            _isInteractTriggered = true;
        }
    }

    public bool ConsumeInteractTrigger()
    {
        bool value = _isInteractTriggered;
        _isInteractTriggered = false;
        return value;
    }

    // ─── Private Readers ─────────────────────────────────────────────────────────

    private void ReadMovementInput()
    {
        // Sprint — Shift (held, not triggered)
        if (sprintActionReference?.action != null)
            _isSprintHeld = sprintActionReference.action.IsPressed();
        else
            _isSprintHeld = Keyboard.current != null &&
                            (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);

        _isWalkHeld = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;

        if (moveActionReference?.action != null)
        {
            Vector2 move = moveActionReference.action.ReadValue<Vector2>();
            _horizontalMove = move.x;
            _verticalMove   = move.y;
            return;
        }

        if (Keyboard.current == null) return;

        var kb = Keyboard.current;
        bool right = kb.dKey.isPressed || kb.rightArrowKey.isPressed;
        bool left  = kb.aKey.isPressed || kb.leftArrowKey.isPressed;
        bool up    = kb.wKey.isPressed || kb.upArrowKey.isPressed;
        bool down  = kb.sKey.isPressed || kb.downArrowKey.isPressed;

        if (right && left)
        {
            // Last-input-wins: keep current value when both held simultaneously
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                _horizontalMove = 1f;
            else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                _horizontalMove = -1f;
        }
        else if (right)  _horizontalMove =  1f;
        else if (left)   _horizontalMove = -1f;
        else             _horizontalMove =  0f;

        if (up && down)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                _verticalMove = 1f;
            else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                _verticalMove = -1f;
        }
        else if (up)   _verticalMove =  1f;
        else if (down) _verticalMove = -1f;
        else           _verticalMove =  0f;
    }

    private void ReadParkourInput()
    {
        // Jump
        if (jumpActionReference?.action != null)
        {
            if (jumpActionReference.action.WasPressedThisFrame())
                _isJumpTriggered = true;
        }
        else if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            _isJumpTriggered = true;
        }

        // Slide — C
        if (slideActionReference?.action != null)
        {
            if (slideActionReference.action.WasPressedThisFrame())
                _isSlideTriggered = true;
        }
        else if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            _isSlideTriggered = true;
        }
    }

    private void ReadCombatInput()
    {
        var kb = Keyboard.current;

        // Light Attack — J
        if (lightAttackActionReference?.action != null)
        {
            if (lightAttackActionReference.action.WasPressedThisFrame())
                _isLightAttackTriggered = true;
        }
        else if (kb != null && kb.jKey.wasPressedThisFrame)
        {
            _isLightAttackTriggered = true;
        }

        // Heavy Attack — K
        if (heavyAttackActionReference?.action != null)
        {
            if (heavyAttackActionReference.action.WasPressedThisFrame())
                _isHeavyAttackTriggered = true;
        }
        else if (kb != null && kb.kKey.wasPressedThisFrame)
        {
            _isHeavyAttackTriggered = true;
        }

        // Block — L (held, not triggered)
        if (blockActionReference?.action != null)
        {
            _isBlockHeld = blockActionReference.action.IsPressed();
        }
        else
        {
            _isBlockHeld = kb != null && kb.lKey.isPressed;
        }

        // The mouse (P54): left light, right heavy, both the guard
        if (ReadMouseCombat()) _isBlockHeld = true;

        // Dodge — Q
        if (dodgeActionReference?.action != null)
        {
            if (dodgeActionReference.action.WasPressedThisFrame())
                _isDodgeTriggered = true;
        }
        else if (kb != null && kb.qKey.wasPressedThisFrame)
        {
            _isDodgeTriggered = true;
        }
    }

    /// <summary>
    /// Reads the mouse's attack buttons (P54) and returns whether the pair is held (the guard). A press attacks at
    /// once; the other button within <see cref="MouseChordWindow"/> makes the pair instead of a second attack. After
    /// the pair, neither button attacks until both are released. A click while the cursor was free only captures it.
    /// </summary>
    private bool ReadMouseCombat()
    {
        Mouse mouse = Mouse.current;
        bool wasLocked = _cursorWasLocked;
        _cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
        _isChordPending = false;
        if (mouse == null) return false;

        bool left = mouse.leftButton.isPressed, right = mouse.rightButton.isPressed;        if (!left && !right)
        {
            _chordHeld = false;
            _mouseSpent = false;
            return false;
        }
        if (_chordHeld)
        {
            if (left && right) return true;
            _chordHeld = false;
            _mouseSpent = true;
            return false;
        }
        if (_mouseSpent) return false;

        bool leftDown = mouse.leftButton.wasPressedThisFrame, rightDown = mouse.rightButton.wasPressedThisFrame;
        float now = Time.unscaledTime;
        bool sameFrame = leftDown && rightDown;
        if (left && right && (sameFrame || ((leftDown || rightDown) && now - _firstClickTime <= MouseChordWindow)))
        {
            _chordHeld = true;
            _chordTriggered = true;
            // A click the player has not taken yet is part of the pair, not a blow
            _isLightAttackTriggered = false;
            _isHeavyAttackTriggered = false;
            return true;
        }
        // The click that captures the cursor (CameraFollow) does not attack
        if (!wasLocked)
        {
            _mouseSpent = true;
            return false;
        }
        if (leftDown || rightDown)
        {
            if (leftDown) _isLightAttackTriggered = true;
            else _isHeavyAttackTriggered = true;
            // The second button out of the window is a press of its own, and cannot make a pair any more
            _firstClickTime = left && right ? -10f : now;
        }
        _isChordPending = (left != right) && now - _firstClickTime <= MouseChordWindow;
        return false;
    }

    /// <summary>The mouse pair completed since the last call (P54); see <see cref="IInputProvider.ConsumeBlockChordTrigger"/>.</summary>
    public bool ConsumeBlockChordTrigger()
    {
        bool value = _chordTriggered;
        _chordTriggered = false;
        return value;
    }

    // ─── Consume Methods (prevent double-consumption across Update/FixedUpdate) ──

    public bool ConsumeJumpTrigger()
    {
        bool value = _isJumpTriggered;
        _isJumpTriggered = false;
        return value;
    }

    public bool ConsumeSlideTrigger()
    {
        bool value = _isSlideTriggered;
        _isSlideTriggered = false;
        return value;
    }

    public bool ConsumeLightAttackTrigger()
    {
        bool value = _isLightAttackTriggered;
        _isLightAttackTriggered = false;
        return value;
    }

    public bool ConsumeHeavyAttackTrigger()
    {
        bool value = _isHeavyAttackTriggered;
        _isHeavyAttackTriggered = false;
        return value;
    }

    public bool ConsumeDodgeTrigger()
    {
        bool value = _isDodgeTriggered;
        _isDodgeTriggered = false;
        return value;
    }
}
