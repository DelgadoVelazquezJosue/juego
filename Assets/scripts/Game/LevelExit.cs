using System.Collections;
using UnityEngine;

/// <summary>
/// The end of a level of the GDD's campaign (decision P52, GDD §17): a trigger at the end of the level's escape. When
/// the player walks in alive during that level, it locks him, fades to black, saves the next playable level, loads its
/// scenes behind the loading screen (2026-11-18), begins it with the player at its start (full health: a death in the middle of the fade is undone there),
/// unloads the scenes the next level does not use, fades back and frees him. After the last level it rolls the
/// credits (EndCredits). The passage runs on the StoryDirector, which outlives the scene this exit belongs to.
/// </summary>
[RequireComponent(typeof(Collider))]
public class LevelExit : MonoBehaviour
{
    /// <summary>Seconds of each fade (to black and back).</summary>
    public const float FadeSeconds = 0.8f;

    [Tooltip("The level that ends here (its index in the StoryDirector).")]
    public int Level;

    [Tooltip("Said when the last level ends here (the closing line, before the credits). Optional.")]
    public NarrationLine Farewell;

    /// <summary>A passage between levels is under way.</summary>
    public static bool Running { get; private set; }

    /// <summary>The player walked in and the exit waits for a story moment to end.</summary>
    private bool _waiting;

    /// <summary>The player is inside (a restart during the moment takes him out, and then the exit does not pass).</summary>
    private bool _inside;

    private void OnEnable() => _waiting = _inside = false;

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Player>() != null) _inside = false;
    }

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (Running || _waiting) return;
        Player player = other.GetComponentInParent<Player>();
        StoryDirector director = StoryDirector.Instance;
        if (player == null || director == null || director.Index != Level) return;
        _inside = true;
        director.StartCoroutine(AfterSequence(director, player.GetComponent<HealthSystem>()));
    }

    /// <summary>
    /// (2026-11-23) An exit on the same spot as a story moment (the summit's lookout) lets it end first: a frame for its
    /// trigger to start it, then the wait while it plays (it keeps the player alive and locked).
    /// </summary>
    private IEnumerator AfterSequence(StoryDirector director, HealthSystem health)
    {
        _waiting = true;
        yield return null;
        while (StorySequence.Active != null) yield return null;
        _waiting = false;
        if (Running || !_inside || director == null || director.Index != Level || (health != null && health.IsDead)) yield break;
        yield return Pass(director, health, Level, Farewell);
    }

    private static IEnumerator Pass(StoryDirector director, HealthSystem health, int level, NarrationLine farewell)
    {
        Running = true;
        int floor = health != null ? health.Floor : 0;
        if (health != null) health.Floor = Mathf.Max(floor, 1); // no death from a blow on the way out
        GamePause.CinematicLock = true;
        yield return ScreenFade.To(1f, FadeSeconds);

        int next = director.NextPlayable(level + 1);
        // P58: the level stays completed for good (the main menu's Capítulos), and the campaign with the last one
        CampaignProgress.MarkCompleted(director.Chapters[level] != null ? director.Chapters[level].name : "", next < 0);
        if (next < 0)
        {
            if (farewell != null && Narrator.Instance != null)
            {
                // The credits stop the narrator (and drop its queue): the farewell is read first, with a 15 s limit
                Narrator.Say(farewell);
                double until = Time.realtimeSinceStartupAsDouble + 15d;
                yield return null;
                while (Narrator.Instance != null && Narrator.Instance.Busy && Time.realtimeSinceStartupAsDouble < until) yield return null;
            }
            if (health != null) health.Floor = floor;
            Running = false;
            EndCredits.Play();
            yield break;
        }
        SaveGame.Write(new SaveGame.Data { Level = next });
        ChapterData from = director.Chapters[level], to = director.Chapters[next];
        LoadingScreen.Show(to);   // (2026-11-18) over the black, while the next level loads
        yield return director.Preload(to);
        director.BeginChapter(next, true); // at its start with full health, its kit and its intro (the title first)
        foreach (string scene in from.Scenes)
            if (System.Array.IndexOf(to.Scenes, scene) < 0) director.Unload(scene);
        yield return director.WarmUpLevel();   // (2026-11-29) the new level drawn once behind the screen
        yield return LoadingScreen.Hide();
        yield return ScreenFade.To(0f, FadeSeconds);
        GamePause.CinematicLock = false;
        if (health != null) health.Floor = floor;
        Running = false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.9f, 0.75f, 0.2f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 1.5f, new Vector3(4f, 3f, 0.3f));
    }
}
