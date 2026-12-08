using UnityEngine;

/// <summary>
/// The options the menus offer (decision P45): the master volume, the mouse sensitivity (a multiplier on
/// CameraFollow's) and full screen. Kept in PlayerPrefs (ww.volume, ww.sensitivity, ww.fullscreen) and applied when the
/// game starts and whenever an option changes. Nothing else in the game reads PlayerPrefs. The graphics quality is not
/// an option: each build platform has only its own Quality level (PC on Windows, Mobile on Android).
/// </summary>
public static class GameSettings
{
    public const float MinSensitivity = 0.25f, MaxSensitivity = 2f;
    public const string VolumeKey = "ww.volume", SensitivityKey = "ww.sensitivity", FullscreenKey = "ww.fullscreen";

    public static float Volume { get; private set; } = 1f;
    public static float MouseSensitivity { get; private set; } = 1f;
    public static bool Fullscreen { get; private set; } = true;

    /// <summary>An option changed (and was applied).</summary>
    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Changed = null;
        Load();
        Apply();
    }

    public static void Load()
    {
        Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1f), MinSensitivity, MaxSensitivity);
        Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat(VolumeKey, Volume);
        PlayerPrefs.SetFloat(SensitivityKey, MouseSensitivity);
        PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void Apply()
    {
        AudioListener.volume = Volume;
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
    }

    public static void SetVolume(float value) { Volume = Mathf.Clamp01(value); Commit(); }
    public static void SetMouseSensitivity(float value) { MouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity); Commit(); }
    public static void SetFullscreen(bool value) { Fullscreen = value; Commit(); }

    private static void Commit()
    {
        Save();
        Apply();
        Changed?.Invoke();
    }
}
