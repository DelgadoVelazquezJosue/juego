using System.Collections.Generic;

/// <summary>
/// The order of the narration (decision P51), on a clock the caller gives (Narrator: Time.time, which a pause stops):
/// one line at a time; story lines wait in order; an optional line is dropped if anything is playing or waiting.
/// A line starts once the last one has ended and its SilenceAfter has passed, and its own SilenceBefore has passed
/// since it reached the head of the queue (or since then, if that was later). Plain C# so it can be tested alone.
/// </summary>
public class NarrationQueue
{
    private readonly Queue<NarrationLine> _waiting = new Queue<NarrationLine>();
    private float _end, _lastEnd = float.NegativeInfinity, _lastSilenceAfter, _headSince = float.NaN;

    /// <summary>The line playing, or null in a silence.</summary>
    public NarrationLine Current { get; private set; }

    /// <summary>A line is playing or waiting.</summary>
    public bool Busy => Current != null || _waiting.Count > 0;

    /// <summary>Adds <paramref name="line"/> at the end; false if it is optional and anything plays or waits.</summary>
    public bool Enqueue(NarrationLine line)
    {
        if (line == null) return false;
        if (line.Priority == NarrationPriority.Optional && Busy) return false;
        _waiting.Enqueue(line);
        return true;
    }

    /// <summary>
    /// Advances to <paramref name="now"/>: ends the current line once its duration has passed and returns the line
    /// that starts now, or null.
    /// </summary>
    public NarrationLine Tick(float now)
    {
        if (Current != null && now >= _end)
        {
            _lastEnd = _end;
            Current = null;
        }
        if (Current != null || _waiting.Count == 0) return null;

        NarrationLine next = _waiting.Peek();
        if (float.IsNaN(_headSince)) _headSince = now;
        float from = System.Math.Max(_lastEnd + _lastSilenceAfter, _headSince);
        if (now < from + next.SilenceBefore) return null;

        _waiting.Dequeue();
        _headSince = float.NaN;
        Current = next;
        _end = now + next.Duration;
        _lastSilenceAfter = next.SilenceAfter;
        return next;
    }

    /// <summary>Drops the line playing and every line waiting.</summary>
    public void Clear()
    {
        _waiting.Clear();
        Current = null;
        _lastEnd = float.NegativeInfinity;
        _lastSilenceAfter = 0f;
        _headSince = float.NaN;
    }
}
