using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The music and the ambience of the journey (GDD §23, decision P52). Three music loops: exploration, combat (some enemy
/// chases or fights the player) and the boss's (a BossArena is closed); the music crossfades between them in 1.5 s on two
/// sources, and combat holds a moment after the last enemy lets go so a short gap in a fight does not bring the
/// exploration back. The level's ambience (ChapterData.Ambience) plays on its own source and changes with the level.
/// The volume follows the options through AudioListener.volume (GameSettings). In the pause the ambience stops with
/// the rest of the audio (GamePause sets AudioListener.pause) and the music keeps playing at half its volume. Lives in
/// Viaje; StorySetup assigns its clips. No allocations per frame.
/// (2026-12-02, Axel: "mientras escapes, que suene una música de suspenso") a level may put its own music over the moods
/// (<see cref="PlayOverride"/>: level 2's escape after its leader) until its scene is unloaded or it is cleared.
/// </summary>
public class MusicDirector : MonoBehaviour
{
    public enum Mood { Explore, Combat, Boss, Override }

    public const float CrossfadeSeconds = 1.5f;

    public AudioClip Exploration, Combat, Boss;

    [Tooltip("Volume of the music (before the options' volume).")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.55f;
    [Tooltip("Volume of the level's ambience (before the options' volume).")]
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.45f;
    [Tooltip("Seconds the combat music holds after the last enemy stops fighting the player.")]
    [SerializeField, Min(0f)] private float combatHold = 2f;
    [Tooltip("Seconds between two looks at the enemies and the arenas.")]
    [SerializeField, Min(0.05f)] private float checkInterval = 0.25f;

    public static MusicDirector Instance { get; private set; }

    public Mood Current { get; private set; } = Mood.Explore;

    /// <summary>The music clip fading in (or playing).</summary>
    public AudioClip PlayingMusic => _music[_active].clip;
    public bool MusicPlaying => _music[_active].isPlaying;
    /// <summary>The level's ambience playing now.</summary>
    public AudioClip PlayingAmbience => _ambience.clip;
    public bool AmbiencePlaying => _ambience.isPlaying;
    /// <summary>The music's volume now (the pause halves it), before the options' volume.</summary>
    public float MusicVolume => _music[_active].volume;
    /// <summary>The music ignores AudioListener.volume (it never should: the options' volume must reach it).</summary>
    public bool IgnoresListenerVolume => _music[0].ignoreListenerVolume || _music[1].ignoreListenerVolume;

    private readonly AudioSource[] _music = new AudioSource[2];
    private AudioSource _ambience;
    private int _active;
    private float _fade = 1f; // 0..1 from the old source to the active one
    private float _nextCheck, _lastFight = float.NegativeInfinity;
    private readonly List<BossArena> _arenas = new List<BossArena>(4);
    private AudioClip _override;
    private Scene _overrideOwner;

    /// <summary>The music a level put over the moods (null: none).</summary>
    public AudioClip Override => _override;

    /// <summary>
    /// Plays <paramref name="clip"/> over the moods, crossfading, until <see cref="ClearOverride"/> or until
    /// <paramref name="owner"/> (the scene that asked for it) is unloaded. The same clip again goes on.
    /// </summary>
    public void PlayOverride(AudioClip clip, Scene owner)
    {
        if (clip == null) return;
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();   // a clip not preloaded plays too
        _override = clip;
        _overrideOwner = owner;
        if (Current != Mood.Override || PlayingMusic != clip) Play(Mood.Override, false);
    }

    /// <summary>Gives the music back to the moods.</summary>
    public void ClearOverride()
    {
        _override = null;
        _overrideOwner = default;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        for (int i = 0; i < 2; i++) _music[i] = Source("Musica " + (i + 1), true);
        _ambience = Source("Ambiente", false);
    }

    private AudioSource Source(string name, bool music)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = true;
        s.spatialBlend = 0f;
        s.priority = 0; // never stolen by an effect
        s.volume = 0f;
        s.ignoreListenerPause = music; // the music goes on in the pause, at half volume
        return s;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (StoryDirector.Instance != null) StoryDirector.Instance.ChapterBegan -= OnChapterBegan;
    }

    private bool _bound;

    private void Start()
    {
        FindArenas();
        Play(Mood.Explore, true);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => FindArenas();
    private void OnSceneUnloaded(Scene scene)
    {
        FindArenas();
        if (_override != null && scene == _overrideOwner) ClearOverride();
    }

    private void FindArenas()
    {
        _arenas.Clear();
        _arenas.AddRange(FindObjectsByType<BossArena>());
    }

    private void OnChapterBegan(int index)
    {
        ChapterData chapter = StoryDirector.Instance != null ? StoryDirector.Instance.Current : null;
        SetAmbience(chapter != null ? chapter.Ambience : null);
    }

    /// <summary>Plays <paramref name="clip"/> as the ambience (null: silence); the same clip goes on.</summary>
    public void SetAmbience(AudioClip clip)
    {
        if (_ambience.clip == clip && (clip == null || _ambience.isPlaying)) return;
        _ambience.Stop();
        _ambience.clip = clip;
        _ambience.volume = ambienceVolume;
        if (clip != null) _ambience.Play();
    }

    private void Update()
    {
        // The director may come after this (same scene): bind once it exists, and take the level already begun
        if (!_bound && StoryDirector.Instance != null)
        {
            StoryDirector.Instance.ChapterBegan += OnChapterBegan;
            _bound = true;
            if (StoryDirector.Instance.Current != null) OnChapterBegan(StoryDirector.Instance.Index);
        }

        float now = Time.unscaledTime;
        if (now >= _nextCheck)
        {
            _nextCheck = now + checkInterval;
            Mood mood = Evaluate(now);
            if (mood != Current) Play(mood, false);
        }

        float pause = GamePause.IsPaused ? 0.5f : 1f;
        _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime / CrossfadeSeconds);
        AudioSource on = _music[_active], off = _music[1 - _active];
        on.volume = musicVolume * pause * _fade;
        off.volume = musicVolume * pause * (1f - _fade);
        if (_fade >= 1f && off.isPlaying) off.Stop();
    }

    private Mood Evaluate(float now)
    {
        if (_override != null) return Mood.Override;
        foreach (BossArena arena in _arenas)
            if (arena != null && arena.isActiveAndEnabled && arena.Closed && !arena.Cleared) return Mood.Boss;
        bool fighting = false;
        IReadOnlyList<Enemy> enemies = EnemyCoordinator.All;
        for (int i = 0; i < enemies.Count && !fighting; i++)
        {
            Enemy e = enemies[i];
            fighting = e != null && !e.IsDead && e.IsEngaged;
        }
        if (fighting) _lastFight = now;
        return now - _lastFight < combatHold ? Mood.Combat : Mood.Explore;
    }

    private void Play(Mood mood, bool instant)
    {
        Current = mood;
        AudioClip clip = mood == Mood.Override ? _override : mood == Mood.Boss ? Boss : mood == Mood.Combat ? Combat : Exploration;
        if (_music[_active].clip == clip && _music[_active].isPlaying) return;
        _active = 1 - _active;
        AudioSource s = _music[_active];
        s.Stop();
        s.clip = clip;
        s.volume = 0f;
        if (clip != null) s.Play();
        _fade = instant ? 1f : 1f - _fade; // a fade cut halfway turns back from where it was
    }
}
