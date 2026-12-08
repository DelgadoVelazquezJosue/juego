using UnityEngine;

/// <summary>
/// Plays the game's sound effects (GDD §23, decision P41) from a pool of AudioSources made once (D6): no
/// AudioSource is created or destroyed while playing. Each <see cref="SoundCue"/> limits its own copies and
/// how close together they start; when every voice is busy a new sound takes the least important one
/// (higher Unity priority number, then the oldest) or is dropped if it matters less than all of them.
/// Strong impacts duck Movement and Ambience for a moment so the important sounds stay clear in a crowded
/// fight. 3D sounds roll off logarithmically with distance (SoundCue min/max distance).
/// Lives on the GameManager prefab; if a scene has none, the first sound creates it. No allocations
/// when playing.
/// </summary>
public class AudioManager : MonoBehaviour
{
    [Tooltip("Voices (AudioSources) of the pool. The project allows 32 real voices (AudioManager settings).")]
    [SerializeField, Min(4)] private int voices = 24;
    [Tooltip("Volume of every effect.")]
    [SerializeField, Range(0f, 1f)] private float effectsVolume = 1f;
    [Tooltip("Volume of Movement and Ambience while a ducking sound plays.")]
    [SerializeField, Range(0f, 1f)] private float duckLevel = 0.55f;
    [Tooltip("Seconds the ducked sounds take to come back.")]
    [SerializeField, Min(0.01f)] private float duckRelease = 0.4f;

    private struct Voice
    {
        public AudioSource Source;
        public SoundCue Cue;
        public Transform Follow;
        public float Started, Volume, FadeOut, FadeFrom, FadeStart;
        public int Id;
    }

    private Voice[] _voices;
    private float _duck = 1f;
    private int _nextId = 1;

    private static AudioManager _instance;

    /// <summary>The scene's audio manager (created on first use if the scene has none).</summary>
    public static AudioManager Instance
    {
        get
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<AudioManager>();
            if (_instance == null) _instance = new GameObject("AudioManager").AddComponent<AudioManager>();
            return _instance;
        }
    }

    /// <summary>Fires for every sound that starts (cue, where): the Play Mode test counts them.</summary>
    public static event System.Action<SoundCue, Vector3> CuePlayed;

    /// <summary>Voices playing now.</summary>
    public int ActiveVoices
    {
        get
        {
            int n = 0;
            if (_voices != null) foreach (Voice v in _voices) if (v.Source.isPlaying) n++;
            return n;
        }
    }

    /// <summary>Copies of <paramref name="cue"/> playing now.</summary>
    public int Playing(SoundCue cue)
    {
        int n = 0;
        if (_voices != null) foreach (Voice v in _voices) if (v.Cue == cue && v.Source.isPlaying) n++;
        return n;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(this); return; }
        _instance = this;
        _voices = new Voice[voices];
        for (int i = 0; i < voices; i++)
        {
            var go = new GameObject("Voice " + i);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0f;
            _voices[i].Source = src;
        }
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // ─── Playing ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Plays <paramref name="cue"/> (and its layer) at <paramref name="position"/>, following
    /// <paramref name="follow"/> if given. Returns a handle for <see cref="Stop"/> (0: not played).
    /// </summary>
    public static int Play(SoundCue cue, Vector3 position, float volumeScale = 1f, Transform follow = null,
                           float pitchScale = 1f, bool loop = false)
    {
        if (cue == null) return 0;
        int id = Instance.StartVoice(cue, position, volumeScale, follow, pitchScale, loop);
        if (cue.layer != null && id != 0) Instance.StartVoice(cue.layer, position, volumeScale, follow, pitchScale, false);
        return id;
    }

    /// <summary>Stops the sound of <paramref name="handle"/>, fading it out over <paramref name="fade"/> s.</summary>
    public static void Stop(int handle, float fade = 0.15f)
    {
        if (handle == 0 || _instance == null || _instance._voices == null) return;
        Voice[] voices = _instance._voices;
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i].Id != handle || !voices[i].Source.isPlaying) continue;
            if (fade <= 0f) { voices[i].Source.Stop(); return; }
            voices[i].FadeOut = fade;
            voices[i].FadeStart = Time.time;
            voices[i].FadeFrom = voices[i].Source.volume;
            return;
        }
    }

    /// <summary>The sound of <paramref name="handle"/> is still playing.</summary>
    public static bool IsPlaying(int handle)
    {
        if (handle == 0 || _instance == null || _instance._voices == null) return false;
        foreach (Voice v in _instance._voices) if (v.Id == handle) return v.Source.isPlaying;
        return false;
    }

    private int StartVoice(SoundCue cue, Vector3 position, float volumeScale, Transform follow, float pitchScale, bool loop)
    {
        float now = Time.time;
        // The same sound twice in one instant is one (lastStart from an earlier Play session is in the future)
        if (cue.lastStart >= 0f && now >= cue.lastStart && now - cue.lastStart < cue.minInterval) return 0;
        AudioClip clip = cue.Pick();
        if (clip == null) return 0;

        int slot = FindVoice(cue);
        if (slot < 0) return 0;

        ref Voice v = ref _voices[slot];
        AudioSource src = v.Source;
        src.Stop();
        src.clip = clip;
        src.loop = loop;
        src.priority = cue.priority;
        src.spatialBlend = cue.spatialBlend;
        src.minDistance = cue.minDistance;
        src.maxDistance = cue.maxDistance;
        src.pitch = Random.Range(cue.pitch.x, cue.pitch.y) * pitchScale;
        v.Volume = cue.volume * (1f - Random.Range(0f, cue.volumeJitter)) * volumeScale * effectsVolume;
        src.volume = v.Volume * Duck(cue);
        src.transform.position = follow != null ? follow.position : position;
        v.Cue = cue;
        v.Follow = follow;
        v.Started = now;
        v.FadeOut = 0f;
        v.Id = _nextId++;
        if (_nextId == int.MaxValue) _nextId = 1;
        src.Play();

        cue.lastStart = now;
        if (cue.ducks) _duck = duckLevel;
        CuePlayed?.Invoke(cue, src.transform.position);
        return v.Id;
    }

    /// <summary>
    /// A voice for <paramref name="cue"/>: the oldest of its own copies if it reached its limit, otherwise a
    /// free one, otherwise the least important busy one if the new sound matters as much; −1 to drop it.
    /// </summary>
    private int FindVoice(SoundCue cue)
    {
        int copies = 0, oldestCopy = -1, free = -1, weakest = -1;
        for (int i = 0; i < _voices.Length; i++)
        {
            ref Voice v = ref _voices[i];
            if (!v.Source.isPlaying) { if (free < 0) free = i; continue; }
            if (v.Cue == cue)
            {
                copies++;
                if (oldestCopy < 0 || v.Started < _voices[oldestCopy].Started) oldestCopy = i;
            }
            if (v.Source.loop) continue; // a loop (the breathing, a slide) is never taken by another sound
            if (weakest < 0 || v.Source.priority > _voices[weakest].Source.priority ||
                (v.Source.priority == _voices[weakest].Source.priority && v.Started < _voices[weakest].Started))
                weakest = i;
        }
        if (copies >= cue.maxVoices) return oldestCopy;
        if (free >= 0) return free;
        if (weakest >= 0 && _voices[weakest].Source.priority >= cue.priority) return weakest;
        return -1;
    }

    private float Duck(SoundCue cue) =>
        cue.category == SoundCategory.Movement || cue.category == SoundCategory.Ambience ? _duck : 1f;

    // ─── Per frame: follow, fades, ducking ───────────────────────────────────────

    private void LateUpdate()
    {
        if (_voices == null) return;
        if (_duck < 1f) _duck = Mathf.MoveTowards(_duck, 1f, (1f - duckLevel) / duckRelease * Time.deltaTime);
        float now = Time.time;
        for (int i = 0; i < _voices.Length; i++)
        {
            ref Voice v = ref _voices[i];
            AudioSource src = v.Source;
            if (!src.isPlaying) continue;
            if (v.Follow != null) src.transform.position = v.Follow.position;
            if (v.FadeOut > 0f)
            {
                float k = (now - v.FadeStart) / v.FadeOut;
                if (k >= 1f) { src.Stop(); v.FadeOut = 0f; continue; }
                src.volume = v.FadeFrom * (1f - k);
                continue;
            }
            src.volume = v.Volume * Duck(v.Cue);
        }
    }

    /// <summary>Sets the volume of a playing loop (the breathing follows the health).</summary>
    public static void SetVolume(int handle, float volumeScale)
    {
        if (handle == 0 || _instance == null || _instance._voices == null) return;
        Voice[] voices = _instance._voices;
        for (int i = 0; i < voices.Length; i++)
            if (voices[i].Id == handle && voices[i].Cue != null)
                voices[i].Volume = voices[i].Cue.volume * volumeScale * _instance.effectsVolume;
    }
}
