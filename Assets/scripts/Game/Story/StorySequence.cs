using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A transition of Dorian's journey as steps in order (decision P51, spec §6): lock and unlock the player, camera
/// shots, waits, his age, the valley's look, narration, the fade, moving him, loading and unloading scenery, beginning
/// a chapter, a sound, a free event and a weapon in his hand (Equip: a scenery scene's event cannot reach the player
/// of Viaje). Steps that take time (Shot, FollowShot, EndShot, Wait, WaitNarration, Fade,
/// Preload) wait for it in scaled time, so the pause holds a sequence where it is; the rest are instant. One plays at
/// a time (Active). While it plays the player cannot die from damage (HealthSystem.Floor = 1; a fall out of the world
/// still kills, and a death stops it). Stop (Reiniciar capítulo, StoryDirector) ends it at once and leaves the
/// player free: no lock, no shot, no fade.
/// </summary>
public class StorySequence : MonoBehaviour
{
    public enum StepKind
    {
        Lock, Unlock, Shot, FollowShot, EndShot, Wait, Age, State, Say, WaitNarration, Fade, Teleport, Preload,
        BeginChapter, Unload, PlayCue, Event, Equip
    }

    [Serializable]
    public class Step
    {
        public StepKind Kind;
        [Tooltip("Shot, FollowShot, EndShot: blend; Wait and Fade: duration; State: blend.")]
        public float Seconds;
        [Tooltip("Fade: the alpha to reach (0 clear, 1 black). BeginChapter: 1 moves the player to the chapter's start.")]
        public float Value;
        [Tooltip("Shot: camera position. FollowShot: offset from the target. Teleport: position (if no Target). PlayCue: where it sounds (zero: at the player).")]
        public Vector3 Position;
        [Tooltip("Shot: the point looked at. Teleport: the facing (Euler).")]
        public Vector3 LookAt;
        [Tooltip("FollowShot and Teleport: an object's name (Player for the player). Unload: a scene.")]
        public string Target = "";
        public AgeProfile Age;
        public EnvironmentState State;
        public NarrationLine Line;
        public SoundCue Cue;
        [Tooltip("Equip: the weapon put in the player's hand (null: unarmed).")]
        public WeaponData Weapon;
        [Tooltip("Preload and BeginChapter: the chapter's index in the StoryDirector.")]
        public int Chapter;
        public UnityEvent OnEvent;
    }

    /// <summary>The sequence playing now, or null.</summary>
    public static StorySequence Active { get; private set; }

    public Step[] Steps = new Step[0];

    public bool Playing => Active == this;

    private int _run;
    private Coroutine _routine;
    private HealthSystem _health;
    private int _savedFloor;

    /// <summary>Plays it on this object (stopping any other).</summary>
    public void Begin()
    {
        if (Active != null) Active.Stop();
        _routine = StartCoroutine(Play());
    }

    /// <summary>Stops the sequence playing, if any.</summary>
    public static void StopActive()
    {
        if (Active != null) Active.Stop();
    }

    public void Stop()
    {
        if (!Playing) return;
        _run++;
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        GamePause.CinematicLock = false;
        var camera = FindAnyObjectByType<CameraFollow>();
        if (camera != null && camera.InShot) camera.ClearShot();
        ScreenFade.Clear();
        Release();
    }

    /// <summary>The steps in order; it can also be nested in another coroutine.</summary>
    public IEnumerator Play()
    {
        if (Active != null) Active.Stop(); // this one too: a second Play must not save the raised floor as the old one
        int run = ++_run;
        Active = this;
        _health = Player.Instance != null ? Player.Instance.GetComponent<HealthSystem>() : null;
        if (_health != null)
        {
            _savedFloor = _health.Floor;
            _health.Floor = Mathf.Max(_health.Floor, 1);
            _health.OnDeath += Stop;
        }
        foreach (Step step in Steps)
        {
            if (run != _run) yield break;
            IEnumerator wait = Run(step);
            while (wait != null && run == _run && wait.MoveNext()) yield return wait.Current;
        }
        if (run == _run) Release();
    }

    private void Release()
    {
        if (_health != null)
        {
            _health.Floor = _savedFloor;
            _health.OnDeath -= Stop;
            _health = null;
        }
        if (Active == this) Active = null;
    }

    private void OnDestroy()
    {
        if (Playing) Stop();
    }

    /// <summary>One step: null if instant, else what to wait on.</summary>
    private IEnumerator Run(Step s)
    {
        var camera = FindAnyObjectByType<CameraFollow>();
        PlayerMovement player = Player.Instance != null ? Player.Instance.GetComponent<PlayerMovement>() : null;
        StoryDirector director = StoryDirector.Instance;
        switch (s.Kind)
        {
            case StepKind.Lock: GamePause.CinematicLock = true; return null;
            case StepKind.Unlock: GamePause.CinematicLock = false; return null;
            case StepKind.Shot:
                if (camera != null) camera.BeginShot(s.Position, s.LookAt, s.Seconds);
                return Wait(s.Seconds);
            case StepKind.FollowShot:
                if (camera != null) camera.FollowShot(Find(s.Target), s.Position, s.Seconds);
                return Wait(s.Seconds);
            case StepKind.EndShot:
                if (camera != null) camera.EndShot(s.Seconds);
                return Wait(s.Seconds);
            case StepKind.Wait: return Wait(s.Seconds);
            case StepKind.Age:
                PlayerAge age = player != null ? player.GetComponent<PlayerAge>() : null;
                if (age != null) age.Apply(s.Age);
                return null;
            case StepKind.State:
                if (EnvironmentDirector.Instance != null) EnvironmentDirector.Instance.Apply(s.State, s.Seconds);
                return null;
            case StepKind.Say: Narrator.Say(s.Line); return null;
            case StepKind.WaitNarration: return WaitNarration();
            case StepKind.Fade: return ScreenFade.To(s.Value, s.Seconds);
            case StepKind.Teleport:
                if (player == null) return null;
                Transform at = string.IsNullOrEmpty(s.Target) ? null : Find(s.Target);
                player.Teleport(at != null ? at.position : s.Position, at != null ? at.rotation : Quaternion.Euler(s.LookAt));
                if (camera != null && !camera.InShot) camera.SnapToTarget();
                return null;
            case StepKind.Preload:
                return director != null && s.Chapter >= 0 && s.Chapter < director.Chapters.Length ? director.Preload(director.Chapters[s.Chapter]) : null;
            case StepKind.BeginChapter:
                if (director != null) director.BeginChapter(s.Chapter, s.Value > 0f);
                return null;
            case StepKind.Unload:
                if (director != null) director.Unload(s.Target);
                return null;
            case StepKind.PlayCue:
                if (s.Cue != null) AudioManager.Play(s.Cue, s.Position != Vector3.zero || player == null ? s.Position : player.transform.position);
                return null;
            case StepKind.Event: s.OnEvent?.Invoke(); return null;
            case StepKind.Equip:
                WeaponHolder holder = player != null ? player.GetComponent<WeaponHolder>() : null;
                if (holder != null && holder.CurrentWeapon != s.Weapon) holder.Equip(s.Weapon);
                return null;
        }
        return null;
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
    }

    private static IEnumerator WaitNarration()
    {
        while (Narrator.Instance != null && Narrator.Instance.Busy) yield return null;
    }

    private static Transform Find(string name)
    {
        if (name == "Player") return Player.Instance != null ? Player.Instance.transform : null;
        GameObject go = string.IsNullOrEmpty(name) ? null : GameObject.Find(name);
        return go != null ? go.transform : null;
    }
}
