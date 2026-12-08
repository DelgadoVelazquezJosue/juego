using UnityEngine;

/// <summary>Story lines wait their turn; optional ones are dropped if anything is playing or waiting (P51).</summary>
public enum NarrationPriority { Story, Optional }

/// <summary>
/// One line of narration (decision P51, spec §7): Dorian, grown up, remembers. The Japanese voice (Clip) with its
/// Spanish subtitle, which is the text that rules; the Japanese has no native review. The silences go before and
/// after the line, so two lines never run together. StorySetup creates them from the script (guion.tsv).
/// </summary>
[CreateAssetMenu(fileName = "Linea", menuName = "WarriorWoke/Narration Line")]
public class NarrationLine : ScriptableObject
{
    public string Id = "";
    [TextArea] public string Japanese = "";
    [TextArea] public string Spanish = "";
    public AudioClip Clip;
    public NarrationPriority Priority = NarrationPriority.Story;

    [Tooltip("Seconds of silence before the line starts.")]
    public float SilenceBefore = 0.3f;

    [Tooltip("Seconds of silence after the line, before the next one may start.")]
    public float SilenceAfter = 0.6f;

    [Tooltip("Pitch of the speaker's voice blips while the line is written (Subtitles): each character his own; 1 is the narrator.")]
    [Range(0.4f, 2f)] public float VoicePitch = 1f;

    /// <summary>Seconds the line lasts: its clip, or an estimate from the subtitle while it has no voice.</summary>
    public float Duration => Clip != null ? Clip.length : 2.5f + (Spanish?.Length ?? 0) * 0.06f;
}
