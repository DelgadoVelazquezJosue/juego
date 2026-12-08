using UnityEngine;

/// <summary>
/// What a level shows once its boss falls (decision P52, GDD §8 level 2): one story line through the narrator and the
/// scene's environment state (the village burns). It watches its BossArena and acts once, the first time the arena is
/// cleared. Null references are skipped, so a scene without the line or the state still works.
/// After a death or a restart in the same level (2026-11-17) the chapter's kit puts its starting state back; the boss stays
/// dead, so the state after him is applied again: the village keeps burning and what his fall opened (level 2's north
/// gate, StateGroup "Sellado") stays open, or the player would be shut in. An attempt from a checkpoint past the boss
/// (ClearedAt; Continuar loads the level with the boss alive) has him fall at once, without his line, and so does an
/// attempt resumed with Continuar after he was defeated (P59, StoryDirector.WasDefeated).
/// (2026-12-02, Axel: "cuando la vida del jefe del nivel 2 llegue a cero, debe sonar la trompeta") the optional Horn, the war
/// horn (horagai), sounds once, in 2D, when the boss's health reaches zero in the fight; not when he falls silently.
/// (2026-12-02, Axel: "al morir el jefe diga el diálogo de cenizas, después suene la trompeta de guerra, se desplome el
/// techo y comiencen a caer las piedras con fuego, con música de suspenso mientras escapas") in level 2 the fall is a
/// sequence: his last words (<see cref="DeathLine"/>), the horn that calls the catapults, their stone bringing the dojo
/// down (<see cref="Collapse"/>, and with it the burning rocks of FallingRocks), the escape's music (<see cref="EscapeMusic"/>,
/// until the level's scenes unload) and then <see cref="Line"/>. A silent fall leaves the dojo fallen and the music on.
/// </summary>
public class BossAftermath : MonoBehaviour
{
    public BossArena Arena;
    public NarrationLine Line;
    public EnvironmentState Afterwards;
    [Tooltip("Seconds the environment takes to blend to the state after the boss.")]
    public float BlendSeconds = 2f;

    [Tooltip("Checkpoints past the boss (behind what his fall opens): an attempt from one of them has him already fallen.")]
    public string[] ClearedAt = new string[0];

    [Tooltip("Optional: the war horn that sounds once when the boss falls in the fight (level 2).")]
    public AudioClip Horn;

    [Tooltip("Optional: the boss's last words, said before the horn (level 2).")]
    public NarrationLine DeathLine;

    [Tooltip("Optional: the hall the catapults bring down after the horn (level 2).")]
    public DojoCollapse Collapse;

    [Tooltip("Optional: the music of the escape, from the horn until the level's scenes unload (level 2).")]
    public AudioClip EscapeMusic;

    [Tooltip("Seconds of the horn before the catapult's stone flies (its first, short call).")]
    public float HornLead = 1.6f;

    [Tooltip("Seconds from the dojo's fall to the story line.")]
    public float LineAfterCollapse = 2.5f;

    /// <summary>True once the aftermath has happened.</summary>
    public bool Done { get; private set; }

    private StoryDirector _director;

    private void OnEnable() => Subscribe();   // the director lives in Viaje, loaded before the level's scene

    private void Subscribe()
    {
        if (_director != null || StoryDirector.Instance == null) return;
        _director = StoryDirector.Instance;
        _director.ChapterBegan += OnChapterBegan;
    }

    private void OnDisable()
    {
        if (_director != null) _director.ChapterBegan -= OnChapterBegan;
        _director = null;
    }

    /// <summary>A new attempt (after the kit, which applied the chapter's state): if the boss already fell in this level, his aftermath stays.</summary>
    private void OnChapterBegan(int chapter)
    {
        if (_director == null || _director.Current == null) return;
        if (System.Array.IndexOf(_director.Current.Scenes, gameObject.scene.name) < 0) return;   // another level began
        if (!Done && Arena != null && Arena.Boss != null &&
            (System.Array.IndexOf(ClearedAt, _director.LastCheckpoint) >= 0 || _director.WasDefeated(Arena.Boss)))
        {
            Done = true;   // silently: his line was said in the attempt that beat him
            if (!Arena.Boss.IsDead && Arena.Boss.Health != null) Arena.Boss.Health.InstantKill();
            if (Collapse != null) Collapse.CollapseSilently();
        }
        if (Done)
        {
            StartEscapeMusic();   // the escape goes on after a death past the leader
            if (Collapse != null && !Collapse.Triggered) Collapse.CollapseSilently();   // a death in the middle of his sequence
        }
        if (!Done || Afterwards == null || EnvironmentDirector.Instance == null) return;
        if (EnvironmentDirector.Instance.Current != Afterwards) EnvironmentDirector.Instance.Apply(Afterwards, 0f);
    }

    private void Update()
    {
        Subscribe();
        // (2026-12-02, Axel: "la música no se reproduce") once the leader has fallen, however the attempt began (his fight,
        // a checkpoint past him, Continuar), the escape's music is on: put back if anything took it away
        if (Done && EscapeMusic != null && MusicDirector.Instance != null && MusicDirector.Instance.Override != EscapeMusic) StartEscapeMusic();
        if (Done || Arena == null || !Arena.Cleared) return;
        Done = true;
        StartCoroutine(Sequence());
    }

    private System.Collections.IEnumerator Sequence()
    {
        if (DeathLine != null)
        {
            Narrator.Say(DeathLine);
            // until his words are said (the narrator may hold another line first)
            float until = Time.time + DeathLine.SilenceBefore + DeathLine.Duration + DeathLine.SilenceAfter + 8f;
            yield return null;
            while (Narrator.Instance != null && Narrator.Instance.Busy && Time.time < until) yield return null;
        }
        if (Horn != null) PlayHorn();
        StartEscapeMusic();
        if (EnvironmentDirector.Instance != null && Afterwards != null)
            EnvironmentDirector.Instance.Apply(Afterwards, BlendSeconds);
        if (Collapse != null)
        {
            yield return new WaitForSeconds(HornLead);
            Collapse.Collapse();
            while (!Collapse.Collapsed) yield return null;
            yield return new WaitForSeconds(LineAfterCollapse);
        }
        if (Line != null) Narrator.Say(Line);
    }

    private void StartEscapeMusic()
    {
        if (EscapeMusic != null && MusicDirector.Instance != null) MusicDirector.Instance.PlayOverride(EscapeMusic, gameObject.scene);
    }

    // Its own 2D source, as FallingRocks: the volume follows the options through AudioListener.volume
    private void PlayHorn()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.PlayOneShot(Horn);
    }
}
