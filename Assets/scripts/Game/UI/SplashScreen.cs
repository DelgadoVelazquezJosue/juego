using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// The splash before the main menu (GDD §17, decision P52): the game's logo over Ink Black for 2.5 real seconds, once
/// per run of the game (coming back to the menu from a level goes straight to the menu). Any key or a click skips it.
/// While it shows, the menu does not take keys (the EventSystem sends no navigation), so the key that skips it does not
/// also choose an entry. MenuSetup builds it over the main menu.
/// </summary>
public class SplashScreen : MonoBehaviour
{
    public const float Seconds = 2.5f;

    private static bool _shown;
    private double _until;
    private bool _closing;

    /// <summary>The splash is on screen.</summary>
    public static bool Visible { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _shown = false;
        Visible = false;
    }

    private void Start()
    {
        if (_shown)
        {
            gameObject.SetActive(false);
            return;
        }
        _shown = true;
        Visible = true;
        _until = Time.realtimeSinceStartupAsDouble + Seconds;
        Navigation(false);
    }

    private void Update()
    {
        if (_closing)
        {
            // One frame after hiding: the key that skipped it is no longer "pressed this frame"
            Navigation(true);
            gameObject.SetActive(false);
            return;
        }
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad pad = Gamepad.current;
        bool skip = (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                    (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)); // 2026-11-19
        if (skip || Time.realtimeSinceStartupAsDouble >= _until) Close();
    }

    private void Close()
    {
        Visible = false;
        _closing = true;
        foreach (CanvasRenderer r in GetComponentsInChildren<CanvasRenderer>()) r.SetAlpha(0f);
    }

    private void OnDisable()
    {
        if (!Visible && !_closing) return;
        Visible = false;
        Navigation(true);
    }

    private static void Navigation(bool on)
    {
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = on;
    }
}
