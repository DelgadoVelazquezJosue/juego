using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The game's pause (GDD §17, decision P45): one place that stops and resumes the world. Pausing sets
/// Time.timeScale to 0 (characters, animators, physics, hit stops and every timer on Time.time stop with it),
/// pauses the audio and frees the cursor for the menu. Resuming restores the scale the game had, the audio and
/// the locked cursor, and keeps the player's input blocked until the action keys are released (or 0.25 real
/// seconds pass): the key that confirmed "Continuar" never becomes a jump or a blow. PlayerInputHandler and
/// CameraFollow read InputBlocked and IsPaused. The menu that drives it is PauseMenu; SceneFlow resets it before
/// loading a scene, so a scene never starts paused.
/// </summary>
public static class GamePause
{
    /// <summary>Real seconds the input stays blocked after resuming if an action key is still held.</summary>
    public const float ResumeGrace = 0.25f;

    private static float _savedScale = 1f;
    private static bool _awaitRelease;
    private static float _blockedUntil;

    public static bool IsPaused { get; private set; }

    /// <summary>A cinematic holds the player (P51): while true, InputBlocked is true. A scene load clears it.</summary>
    public static bool CinematicLock { get; set; }

    /// <summary>The player's input is ignored: paused, a cinematic, or just resumed with an action key still down.</summary>
    public static bool InputBlocked
    {
        get
        {
            if (IsPaused || CinematicLock) return true;
            if (!_awaitRelease) return false;
            if (Time.unscaledTime >= _blockedUntil || !ActionKeyHeld()) _awaitRelease = false;
            return _awaitRelease;
        }
    }

    /// <summary>Fires on pausing (true) and resuming (false).</summary>
    public static event System.Action<bool> Changed;

    public static void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        _savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Changed?.Invoke(true);
    }

    public static void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = _savedScale;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _awaitRelease = true;
        _blockedUntil = Time.unscaledTime + ResumeGrace;
        Changed?.Invoke(false);
    }

    /// <summary>
    /// The player's input stays blocked until the action keys are released (or ResumeGrace real seconds pass), as after
    /// resuming: the key that pressed a button (REINTENTAR, P53) never becomes a jump or a blow.
    /// </summary>
    public static void HoldInputUntilReleased()
    {
        _awaitRelease = true;
        _blockedUntil = Time.unscaledTime + ResumeGrace;
    }

    /// <summary>Before loading a scene: normal time, audio on, not paused (the next scene decides its cursor).</summary>
    public static void ResetForSceneLoad()
    {
        bool was = IsPaused;
        IsPaused = false;
        CinematicLock = false;
        _awaitRelease = false;
        Time.timeScale = 1f;
        _savedScale = 1f;
        AudioListener.pause = false;
        if (was) Changed?.Invoke(false);
    }

    // Static state survives a play session when domain reload is off: start every session clean
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsPaused = false;
        CinematicLock = false;
        _awaitRelease = false;
        _savedScale = 1f;
        Changed = null;
    }

    private static bool ActionKeyHeld()
    {
        // The mouse's attack buttons too (P54): the click on "Continuar" must not strike on resuming
        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed)) return true;
        // And the gamepad's (2026-11-19): A on "Continuar" must not jump on resuming
        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed ||
                            pad.buttonNorth.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed ||
                            pad.startButton.isPressed || pad.rightTrigger.ReadValue() > InputDevices.TriggerPress)) return true;
        // And the touch controls' buttons (2026-12-01)
        if (TouchInput.AnyHeld) return true;
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        return kb.spaceKey.isPressed || kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.jKey.isPressed ||
               kb.kKey.isPressed || kb.lKey.isPressed || kb.qKey.isPressed || kb.eKey.isPressed || kb.cKey.isPressed;
    }
}
