using UnityEngine;

/// <summary>
/// A place of the journey that starts something when the player walks in (decision P51): a StorySequence or a
/// NarrationLine, once per attempt of the chapter (it re-arms when the chapter begins again: after a death or
/// Reiniciar capítulo, StoryDirector.ChapterBegan), and only in its chapter if OnlyInChapter says one (the dojo's gate
/// must not begin chapter 2 again when the player walks back through it). Needs a trigger collider; the scenery
/// builders place them.
/// </summary>
[RequireComponent(typeof(Collider))]
public class StoryTrigger : MonoBehaviour
{
    public StorySequence Sequence;
    public NarrationLine Line;

    [Tooltip("Fires only while this chapter (StoryDirector index) is in course; -1: in any.")]
    public int OnlyInChapter = -1;

    /// <summary>Already fired in this attempt.</summary>
    public bool Fired { get; private set; }

    private StoryDirector _director;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnEnable() => Subscribe();

    private void Start() => Subscribe(); // the director may wake after this scenery scene

    private void OnDisable()
    {
        if (_director != null) _director.ChapterBegan -= Rearm;
        _director = null;
    }

    private void Subscribe()
    {
        if (_director != null || StoryDirector.Instance == null) return;
        _director = StoryDirector.Instance;
        _director.ChapterBegan += Rearm;
    }

    private void Rearm(int chapter) => Fired = false;

    private void OnTriggerEnter(Collider other)
    {
        if (Fired || other.GetComponentInParent<Player>() == null) return;
        if (OnlyInChapter >= 0 && (StoryDirector.Instance == null || StoryDirector.Instance.Index != OnlyInChapter)) return;
        Fired = true;
        if (Sequence != null) Sequence.Begin();
        if (Line != null) Narrator.Say(Line);
    }
}
