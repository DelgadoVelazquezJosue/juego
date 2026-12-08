using UnityEngine;

/// <summary>
/// A closed place of a level (2026-11-16: the settlement's street, the forest's path): while the player is inside, the
/// EnvironmentDirector blends to <see cref="State"/> (more shade, denser fog, the same sun so the shadows keep their
/// direction); leaving blends back to the look there was on entering, unless something else changed the look meanwhile
/// (a new level, a boss's aftermath). A new attempt of the chapter (death, REINTENTAR: StoryDirector.ChapterBegan) forgets
/// the zone, as the director has already put the level's look; if the player starts again inside, the zone applies again.
/// A zone disabled or unloaded with the player inside gives the look back at once (2026-11-30).
/// Needs a trigger collider; the scenery builders place them. Zones must not overlap.
/// </summary>
[RequireComponent(typeof(Collider))]
public class EnvironmentZone : MonoBehaviour
{
    public EnvironmentState State;

    [Tooltip("Seconds of the blend on entering and on leaving.")]
    public float BlendSeconds = 2f;

    /// <summary>The player is inside and the zone's look applies.</summary>
    public bool Inside { get; private set; }

    private EnvironmentState _before;
    private StoryDirector _director;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnEnable() => Subscribe();

    private void Start() => Subscribe(); // the director may wake after this scenery scene

    private void OnDisable()
    {
        if (_director != null) _director.ChapterBegan -= OnChapterBegan;
        _director = null;
        // A zone that goes away with the player inside (its scene unloaded) gives the look back at once, as leaving
        // does: level 2 begins on the ground of level 1's mountain while that scene is still loaded (LevelExit unloads it
        // after BeginChapter), so its climb zone took the village's look until the next level
        if (Inside) Restore(0f);
        Inside = false;
        _before = null;
    }

    private void Subscribe()
    {
        if (_director != null || StoryDirector.Instance == null) return;
        _director = StoryDirector.Instance;
        _director.ChapterBegan += OnChapterBegan;
    }

    private void OnChapterBegan(int chapter)
    {
        Inside = false;
        _before = null;
    }

    private void OnTriggerEnter(Collider other) => Enter(other);

    private void OnTriggerStay(Collider other) => Enter(other); // after a new attempt that began inside

    private void Enter(Collider other)
    {
        if (Inside || State == null || EnvironmentDirector.Instance == null || other.GetComponentInParent<Player>() == null) return;
        EnvironmentDirector env = EnvironmentDirector.Instance;
        Inside = true;
        _before = env.Current;
        if (env.Current != State) env.Apply(State, BlendSeconds);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!Inside || other.GetComponentInParent<Player>() == null) return;
        Inside = false;
        Restore(BlendSeconds);
        _before = null;
    }

    /// <summary>Blends back to the look there was on entering, unless something else changed the look meanwhile.</summary>
    private void Restore(float blendSeconds)
    {
        EnvironmentDirector env = EnvironmentDirector.Instance;
        if (env != null && env.Current == State && _before != null && _before != State) env.Apply(_before, blendSeconds);
    }
}
