using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>The kind of device the player is using, for the prompts on screen.</summary>
public enum PlayerDevice
{
    KeyboardMouse,
    Gamepad,
    Touch,
}

/// <summary>
/// The device the player is using (gamepad, GDD §14, 2026-11-19; touch, arquitectura.md §7.8 phase 1, 2026-12-01):
/// the gamepad the last time one of its controls moved, the touch screen the last time it was touched, the keyboard
/// and mouse the last time one of theirs did. A phone starts on touch. The prompts on screen follow it
/// (<see cref="ForDevice"/>): with a gamepad "ESPACIO" reads "A", "J" reads "X" and so on, with the GDD's table; on
/// touch they read the on-screen buttons ("SALTO", "LIGERO"...). Watches the devices after each input update (no
/// MonoBehaviour), reading states only: no allocations per frame.
/// </summary>
public static class InputDevices
{
    /// <summary>A trigger counts as pressed past this (LT sprints, RT slides).</summary>
    public const float TriggerPress = 0.4f;

    /// <summary>The device used last.</summary>
    public static PlayerDevice Current { get; private set; }

    /// <summary>The gamepad was the last device used.</summary>
    public static bool UsingGamepad => Current == PlayerDevice.Gamepad;

    /// <summary>The touch screen was the last device used.</summary>
    public static bool UsingTouch => Current == PlayerDevice.Touch;

    /// <summary>The device in use changed (the prompts redraw).</summary>
    public static event System.Action Changed;

    // The keyboard's names in the prompts. One pass, whole words: "A/D" becomes the stick before "ESPACIO" becomes "A"
    private static readonly Regex Keys = new Regex(@"\b(A/D|WASD|ESPACIO|SHIFT|J|K|L|Q|C|E)\b", RegexOptions.CultureInvariant);
    private static readonly Regex TouchKeys =
        new Regex(@"\b(A/D|WASD|ESPACIO|SHIFT|Ratón|Clic izquierdo|Clic derecho|Los dos|J|K|L|Q|C|E)\b", RegexOptions.CultureInvariant);

    /// <summary>The names of the on-screen buttons, as the touch controls label them and the prompts show them.</summary>
    public const string TouchStick = "Stick", TouchLook = "Arrastrar", TouchJump = "SALTO", TouchSprint = "CORRER",
        TouchLight = "LIGERO", TouchHeavy = "FUERTE", TouchBlock = "GUARDIA", TouchDodge = "ESQUIVA",
        TouchSlide = "AGACHAR", TouchInteract = "TOMAR";

    // The gamepad's buttons of the GDD's table (§14)
    private static string Button(Match m)
    {
        switch (m.Value)
        {
            case "A/D":
            case "WASD":    return "Stick izquierdo";
            case "ESPACIO": return "A";
            case "SHIFT":   return "LT";
            case "J":       return "X";
            case "K":       return "Y";
            case "L":       return "LB";
            case "Q":       return "RB";
            case "C":       return "RT";
            case "E":       return "B";
            default:        return m.Value;
        }
    }

    // The on-screen buttons (TouchControls)
    private static string TouchName(Match m)
    {
        switch (m.Value)
        {
            case "A/D":
            case "WASD":           return TouchStick;
            case "Ratón":          return TouchLook;
            case "ESPACIO":        return TouchJump;
            case "SHIFT":          return TouchSprint;
            case "J":
            case "Clic izquierdo": return TouchLight;
            case "K":
            case "Clic derecho":   return TouchHeavy;
            case "L":
            case "Los dos":        return TouchBlock; // the mouse's pair (P54) is one button here
            case "Q":              return TouchDodge;
            case "C":              return TouchSlide;
            case "E":              return TouchInteract;
            default:               return m.Value;
        }
    }

    /// <summary><paramref name="text"/> with the buttons of the device in use; as written for the keyboard.</summary>
    public static string ForDevice(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        switch (Current)
        {
            case PlayerDevice.Gamepad: return Keys.Replace(text, Button);
            case PlayerDevice.Touch:   return TouchKeys.Replace(text, TouchName);
            default:                   return text;
        }
    }

    /// <summary>The gamepad in use, or null (none connected).</summary>
    public static Gamepad Pad => Gamepad.current;

    // Static state survives a play session when domain reload is off: start every session clean
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        Current = Application.isMobilePlatform ? PlayerDevice.Touch : PlayerDevice.KeyboardMouse;
        Changed = null;
        InputSystem.onAfterUpdate -= Watch;
        InputSystem.onAfterUpdate += Watch;
    }

    private static void Watch()
    {
        if (!Application.isPlaying) return;
        bool pad = PadActive(Gamepad.current), desk = DeskActive(), touch = TouchActive();
        int active = (pad ? 1 : 0) + (desk ? 1 : 0) + (touch ? 1 : 0);
        if (active != 1) return; // nothing, or several at once: the last one stays
        PlayerDevice now = pad ? PlayerDevice.Gamepad : touch ? PlayerDevice.Touch : PlayerDevice.KeyboardMouse;
        if (Current == now) return;
        Current = now;
        Changed?.Invoke();
    }

    private static bool PadActive(Gamepad p)
    {
        if (p == null) return false;
        return p.leftStick.ReadValue().sqrMagnitude > 0.25f || p.rightStick.ReadValue().sqrMagnitude > 0.25f ||
               p.buttonSouth.isPressed || p.buttonEast.isPressed || p.buttonWest.isPressed || p.buttonNorth.isPressed ||
               p.leftShoulder.isPressed || p.rightShoulder.isPressed || p.startButton.isPressed || p.selectButton.isPressed ||
               p.leftTrigger.ReadValue() > TriggerPress || p.rightTrigger.ReadValue() > TriggerPress ||
               p.leftStickButton.isPressed || p.rightStickButton.isPressed || p.dpad.ReadValue().sqrMagnitude > 0.25f;
    }

    private static bool DeskActive()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.anyKey.isPressed) return true;
        Mouse mouse = Mouse.current;
        return mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.delta.ReadValue().sqrMagnitude > 4f);
    }

    private static bool TouchActive()
    {
        Touchscreen screen = Touchscreen.current;
        return screen != null && screen.primaryTouch.press.isPressed;
    }
}
