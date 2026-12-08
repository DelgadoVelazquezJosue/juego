using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The flow between scenes (GDD §17, decisions P45 and P51): the main menu, the journey and back. Every change resets
/// the pause first (GamePause.ResetForSceneLoad), so the next scene never starts with the time stopped or the audio
/// paused. MenuSetup orders Build Settings: the main menu first (the only start screen since P49), then Viaje (the
/// persistent scene of the journey, which loads the scenery scenes after it additively: since P52 the GDD's levels,
/// Campos, Bosque, Aldea and Capital), then the test area (Level-1).
/// </summary>
public static class SceneFlow
{
    public const string MainMenu = "MainMenu";

    /// <summary>Build index of the scene Nueva partida and Continuar load (Viaje): the first scene after the main menu.</summary>
    public const int FirstLevelIndex = 1;

    /// <summary>Continuar was chosen (P52): the StoryDirector resumes the saved game instead of starting a new one.</summary>
    public static bool ContinueRequested { get; private set; }

    /// <summary>The level chosen in Capítulos (P58), or −1: the StoryDirector starts that one instead of the first.</summary>
    public static int ChapterRequested { get; private set; } = -1;

    /// <summary>Reads and clears ChapterRequested (the StoryDirector, once, when it starts).</summary>
    public static int ConsumeChapter()
    {
        int chapter = ChapterRequested;
        ChapterRequested = -1;
        return chapter;
    }

    /// <summary>Reads and clears ContinueRequested (the StoryDirector, once, when it starts).</summary>
    public static bool ConsumeContinue()
    {
        bool requested = ContinueRequested;
        ContinueRequested = false;
        return requested;
    }

    /// <summary>
    /// Starts loading the first level in the background (P49) and returns the operation: the menu keeps drawing (its
    /// fade) while the level loads, and the caller lets the scene in (allowSceneActivation) when its fade is done.
    /// </summary>
    public static AsyncOperation StartGame(bool continueSaved = false) => Begin(continueSaved, -1);

    /// <summary>
    /// Capítulos (P58): replays level <paramref name="chapter"/> from its start, like Nueva partida does with the first; the
    /// story goes on from there. The progress (CampaignProgress) is not touched.
    /// </summary>
    public static AsyncOperation StartChapter(int chapter) => Begin(false, chapter);

    private static AsyncOperation Begin(bool continueSaved, int chapter)
    {
        ContinueRequested = continueSaved;
        ChapterRequested = chapter;
        GamePause.ResetForSceneLoad();
        AsyncOperation load = SceneManager.LoadSceneAsync(FirstLevelIndex);
        load.allowSceneActivation = false;
        return load;
    }

    /// <summary>
    /// Reiniciar: in the journey, Reiniciar desde checkpoint, back to the last checkpoint without reloading
    /// (StoryDirector.RestartChapter, P51 and P52); elsewhere (the test area) the scene reloads.
    /// </summary>
    public static void RestartLevel()
    {
        if (StoryDirector.Instance == null)
        {
            Load(SceneManager.GetActiveScene().name);
            return;
        }
        GamePause.Resume();
        StoryDirector.Instance.RestartChapter();
    }

    public static void ToMainMenu() => Load(MainMenu);

    private static void Load(string scene)
    {
        GamePause.ResetForSceneLoad();
        SceneManager.LoadScene(scene);
    }
}
