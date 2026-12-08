using UnityEngine;

/// <summary>
/// 30 frames per second on the Mobile quality level (Android, arquitectura.md §7.8 phases 7 and 8): steady frames and
/// less heat and battery than chasing the screen's refresh rate. The PC quality level keeps its own setting.
/// </summary>
public static class MobileFrameRate
{
    public const int Target = 30;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (MobileQualityLevel.IsActive) Application.targetFrameRate = Target;
    }
}
