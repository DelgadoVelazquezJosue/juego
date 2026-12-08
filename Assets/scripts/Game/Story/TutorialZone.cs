using UnityEngine;

/// <summary>
/// A stretch of a level that teaches its obstacle (2026-11-16, the settlement): while the player is inside, TutorialPrompt
/// says <see cref="Text"/> (or <see cref="HangingText"/> while hanging from a ledge or climbing from it, if it has one); leaving hides it, unless
/// another zone already put its own. A new attempt of the chapter (death, REINTENTAR: StoryDirector.ChapterBegan) hides it
/// too, and the zone waits for the player to walk in again. Needs a trigger collider; the scenery builders place them.
/// </summary>
[RequireComponent(typeof(Collider))]
public class TutorialZone : MonoBehaviour
{
    [TextArea] public string Text;

    [Tooltip("Said while the player hangs from a ledge inside the zone; empty: Text.")]
    [TextArea] public string HangingText;

    /// <summary>The player is inside.</summary>
    [Tooltip("Shown only while the player is crouched (the way to stand up again, 2026-11-28).")]
    public bool OnlyCrouched;

    public bool Inside { get; private set; }

    private PlayerMovement _player;
    private string _shown;
    private StoryDirector _director;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnEnable() => Subscribe();

    private void Start() => Subscribe(); // the director may wake after this scenery scene

    private void OnDisable()
    {
        if (_director != null) _director.ChapterBegan -= OnChapterBegan;
        _director = null;
        Leave();
    }

    private void Subscribe()
    {
        if (_director != null || StoryDirector.Instance == null) return;
        _director = StoryDirector.Instance;
        _director.ChapterBegan += OnChapterBegan;
    }

    private void OnChapterBegan(int chapter) => Leave();

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Player>() == null) return;
        _player = other.GetComponentInParent<PlayerMovement>();
        Inside = true;
        _shown = null; // shown on the next Update, as entering another zone may replace it
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Player>() == null) return;
        Leave();
    }

    private void Update()
    {
        if (!Inside) return;
        // Climbing up from the hang still counts as hanging: the grab text must not come back for the climb's second
        PlayerState state = _player != null && _player.StateMachine != null ? _player.StateMachine.CurrentState : null;
        bool hanging = state != null && (state == _player.LedgeGrabState || state == _player.LedgeClimbState);
        if (OnlyCrouched && (state == null || state != _player.CrouchState))
        {
            if (_shown != null && TutorialPrompt.Text == _shown) TutorialPrompt.Hide();
            _shown = null;
            return;
        }
        string wanted = hanging && !string.IsNullOrEmpty(HangingText) ? HangingText : Text;
        if (wanted == _shown) return; // shown once: another zone entered later may have put its own
        TutorialPrompt.Show(wanted);
        _shown = wanted;
    }

    /// <summary>Hides the prompt if it is still this zone's, and waits for the player to walk in again.</summary>
    private void Leave()
    {
        if (Inside && _shown != null && TutorialPrompt.Text == _shown) TutorialPrompt.Hide();
        Inside = false;
        _shown = null;
    }
}
