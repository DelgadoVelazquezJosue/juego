using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The narrator (decision P51, spec §7): one in the Viaje scene. Say queues a line (NarrationQueue) and the narrator
/// plays it on its own 2D AudioSource (not the AudioManager's pool, so a fight never cuts the voice). It runs on
/// Time.time, so a pause (Time.timeScale = 0) holds the line where it was, and the AudioSource follows
/// AudioListener.pause. LineStarted and LineEnded drive the subtitles; never two lines at once.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class Narrator : MonoBehaviour
{
    public static Narrator Instance { get; private set; }

    public event Action<NarrationLine> LineStarted;
    public event Action<NarrationLine> LineEnded;

    private readonly NarrationQueue _queue = new NarrationQueue();
    private AudioSource _source;
    private Coroutine _fade;
    private float _volume = 1f;

    /// <summary>The line playing, or null.</summary>
    public NarrationLine Current => _queue.Current;

    /// <summary>A line sounds or waits its turn.</summary>
    public bool Busy => _queue.Busy;

    /// <summary>Queues <paramref name="line"/> on the scene's narrator (optional lines are dropped if it is busy).</summary>
    public static void Say(NarrationLine line)
    {
        if (Instance == null)
        {
            Debug.LogWarning($"[Narrator] No hay narrador en la escena para la línea {line?.Id}.");
            return;
        }
        Instance._queue.Enqueue(line);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = false;
        _source.spatialBlend = 0f;
        _source.ignoreListenerPause = false;
        _volume = _source.volume;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        NarrationLine before = _queue.Current;
        NarrationLine started = _queue.Tick(Time.time);
        if (before != null && _queue.Current != before) LineEnded?.Invoke(before);
        if (started == null) return;

        if (_fade != null) StopCoroutine(_fade);
        _fade = null;
        _source.volume = _volume;
        _source.clip = started.Clip;
        if (started.Clip != null) _source.Play();
        LineStarted?.Invoke(started);
    }

    /// <summary>Silences the line playing (fading out in <paramref name="fade"/> s) and drops every line waiting.</summary>
    public void StopAll(float fade = 0.2f)
    {
        NarrationLine current = _queue.Current;
        _queue.Clear();
        if (current != null) LineEnded?.Invoke(current);
        if (_fade != null) StopCoroutine(_fade);
        _fade = null;
        if (fade <= 0f || !_source.isPlaying || !isActiveAndEnabled) _source.Stop();
        else _fade = StartCoroutine(FadeOut(fade));
    }

    private IEnumerator FadeOut(float seconds)
    {
        float start = _source.volume;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            _source.volume = Mathf.Lerp(start, 0f, t / seconds);
            yield return null;
        }
        _source.Stop();
        _source.volume = _volume;
        _fade = null;
    }
}
