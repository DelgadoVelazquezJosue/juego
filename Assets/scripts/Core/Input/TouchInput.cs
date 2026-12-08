using UnityEngine;

/// <summary>The on-screen buttons of the touch controls (Android, arquitectura.md §7.8 phase 1).</summary>
public enum TouchButton
{
    Jump,
    Slide,
    LightAttack,
    HeavyAttack,
    Block,
    Dodge,
    Sprint,
    Interact,
}

/// <summary>
/// What the touch controls give the player this frame: the virtual stick, the camera drag and the buttons. The
/// controls (TouchControls) write it; PlayerInputHandler and CameraFollow read it the way they read the keyboard and the
/// gamepad. A press stays latched until it is consumed or cleared, so the reader's order in the frame does not matter.
/// No allocations per frame.
/// </summary>
public static class TouchInput
{
    private static readonly int Count = System.Enum.GetValues(typeof(TouchButton)).Length;
    private static readonly bool[] Held = new bool[Count];
    private static readonly bool[] Pressed = new bool[Count];
    private static Vector2 _look;

    /// <summary>The virtual stick, each axis in −1…1 (zero when untouched).</summary>
    public static Vector2 Move { get; private set; }

    /// <summary>Sprint is on (the CORRER button toggles it; releasing the stick turns it off).</summary>
    public static bool SprintOn { get; private set; }

    public static void SetMove(Vector2 move) => Move = Vector2.ClampMagnitude(move, 1f);

    public static void SetSprint(bool on) => SprintOn = on;

    public static void Press(TouchButton button)
    {
        Held[(int)button] = true;
        Pressed[(int)button] = true;
    }

    public static void Release(TouchButton button) => Held[(int)button] = false;

    public static bool IsHeld(TouchButton button) => Held[(int)button];

    /// <summary>True once per press of <paramref name="button"/>.</summary>
    public static bool ConsumePress(TouchButton button)
    {
        bool value = Pressed[(int)button];
        Pressed[(int)button] = false;
        return value;
    }

    /// <summary>Any button is held down.</summary>
    public static bool AnyHeld
    {
        get
        {
            for (int i = 0; i < Count; i++) if (Held[i]) return true;
            return false;
        }
    }

    /// <summary>Adds a camera drag, in screen pixels scaled to a 1080 px high screen.</summary>
    public static void AddLook(Vector2 delta) => _look += delta;

    /// <summary>The camera drag since the last call.</summary>
    public static Vector2 ConsumeLook()
    {
        Vector2 value = _look;
        _look = Vector2.zero;
        return value;
    }

    /// <summary>Drops the latched presses and the pending drag (paused, a cinematic): nothing fires on resuming.</summary>
    public static void ClearPresses()
    {
        System.Array.Clear(Pressed, 0, Count);
        _look = Vector2.zero;
    }

    /// <summary>Everything released (the controls hide or lose their touches).</summary>
    public static void ReleaseAll()
    {
        System.Array.Clear(Held, 0, Count);
        ClearPresses();
        Move = Vector2.zero;
        SprintOn = false;
    }

    // Static state survives a play session when domain reload is off: start every session clean
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init() => ReleaseAll();
}
