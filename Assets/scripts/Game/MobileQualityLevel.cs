using UnityEngine;

/// <summary>
/// Whether the game runs on the Mobile quality level (Android: each build platform has only its own level, GameSettings).
/// In the Editor it is the Mobile level when the build platform is Android.
/// </summary>
public static class MobileQualityLevel
{
    public const string Name = "Mobile";

    public static bool IsActive => QualitySettings.names[QualitySettings.GetQualityLevel()] == Name;
}
