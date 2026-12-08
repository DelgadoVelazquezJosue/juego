/// <summary>Decides whether the in-game HUD may be on screen now.</summary>
public interface IHudVisibility
{
    bool CanShow { get; }
}

/// <summary>
/// The HUD stays off whenever something else owns the screen: the pause, a cinematic (GamePause.CinematicLock), the
/// death screen, a load and the splash. Each check reads a state the game already publishes.
/// </summary>
public sealed class GameplayHudVisibility : IHudVisibility
{
    public bool CanShow =>
        !GamePause.IsPaused &&
        !GamePause.CinematicLock &&
        !DeathScreen.Blocking &&
        !LoadingScreen.Visible &&
        !SplashScreen.Visible;
}
