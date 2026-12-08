using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays the journey chapter by chapter (decision P51; since P52 its chapters are the GDD's three levels, built by
/// CampaignSetup, and a LevelExit passes from one to the next), one in the Viaje scene, the persistent one with the
/// player, the camera, the pause, the narration and the only sun. The scenery scenes (Dojo, Bosque, Aldea, Fortaleza)
/// come in additively and Viaje stays the active scene (its RenderSettings are the ones Unity uses). On starting it
/// loads the first playable chapter's scenes behind the loading screen, begins it and draws it once (WarmUpLevel); later chapters
/// are preloaded in the background (Preload) while the player plays. Beginning a chapter applies its age, its
/// look, its weapon and its start as the respawn point, and says its intro. A death brings the player back to the
/// chapter's start (PlayerMovement.Respawn) and the director gives back the chapter's weapon and look; Reiniciar
/// capítulo does the same without the death. A chapter whose scenes are not in the build yet is skipped.
/// </summary>
public class StoryDirector : MonoBehaviour
{
    public static StoryDirector Instance { get; private set; }

    public ChapterData[] Chapters = new ChapterData[0];

    [Tooltip("The weapons a saved game can name (SaveGame.Data.Weapon is their WeaponId).")]
    public WeaponData[] Weapons = new WeaponData[0];

    public int Index { get; private set; } = -1;
    public ChapterData Current => Index >= 0 && Index < Chapters.Length ? Chapters[Index] : null;

    /// <summary>Scenes are loading.</summary>
    public bool Busy => _loading > 0;

    /// <summary>
    /// Fires when a chapter begins and when a new attempt of it starts (after a death or Reiniciar capítulo): its
    /// index. StoryTrigger re-arms with it.
    /// </summary>
    public event Action<int> ChapterBegan;

    /// <summary>The levels whose intro was told in this session (once each, 2026-12-02).</summary>
    private readonly System.Collections.Generic.HashSet<int> _introTold = new System.Collections.Generic.HashSet<int>();

    /// <summary>The id of the last checkpoint reached in the current level (empty: its start, P52).</summary>
    public string LastCheckpoint { get; private set; } = "";

    /// <summary>The weapon the player gets back after a death: the one held at the last checkpoint, or the level's own.</summary>
    public WeaponData RespawnWeapon { get; private set; }

    /// <summary>Fires when a checkpoint is reached (the save listens).</summary>
    public event Action CheckpointReached;

    private int _loading;
    private bool _beginning;
    private PlayerMovement _player;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnEnable() => Enemy.Died += OnEnemyDied;
    private void OnDisable() => Enemy.Died -= OnEnemyDied;

    /// <summary>
    /// The enemies of the current level defeated so far (P59, 2026-11-27, with Axel): saved with the game, so Continuar
    /// leaves them defeated, as a death and retry does (the scenes are not reloaded then). Forgotten when a level begins.
    /// </summary>
    private readonly List<string> _defeated = new List<string>();

    /// <summary><paramref name="enemy"/> was defeated in this level (this attempt or before Continuar).</summary>
    public bool WasDefeated(Enemy enemy) => enemy != null && _defeated.Contains(enemy.PersistentId);

    private void OnEnemyDied(Enemy enemy)
    {
        if (Current == null || enemy == null || System.Array.IndexOf(Current.Scenes, enemy.gameObject.scene.name) < 0) return;
        if (_defeated.Contains(enemy.PersistentId)) return;
        _defeated.Add(enemy.PersistentId);
        Save();
    }

    /// <summary>
    /// Continuar (P59): the saved game's defeated enemies leave the level before the attempt begins (as their bodies do
    /// after a death in the same session); a boss stays, and his BossAftermath has him fall (his arena needs him).
    /// </summary>
    private void RemoveDefeated(List<string> saved)
    {
        _defeated.Clear();
        if (saved != null) _defeated.AddRange(saved);
        if (_defeated.Count == 0) return;
        foreach (Enemy enemy in UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
            if (!enemy.IsBoss && System.Array.IndexOf(Current.Scenes, enemy.gameObject.scene.name) >= 0 && _defeated.Contains(enemy.PersistentId))
                Destroy(enemy.gameObject);
    }

#if UNITY_EDITOR
    /// <summary>SessionState key where the editor's scene admin leaves the level to start at (SceneAdminWindow).</summary>
    public const string EditorStartChapterKey = "WarriorWoke.AdminStartChapter";
#endif

    /// <summary>
    /// The level the editor's scene admin asked for (-1: none, and always -1 in a build). Taking it also marks the run as
    /// a test one, so the saved game is neither written nor deleted (SaveGame.EditorAdminSession).
    /// </summary>
    private static int ConsumeEditorChapter()
    {
#if UNITY_EDITOR
        int chapter = UnityEditor.SessionState.GetInt(EditorStartChapterKey, -1);
        if (chapter < 0) return -1;
        UnityEditor.SessionState.EraseInt(EditorStartChapterKey);
        SaveGame.EditorAdminSession = true;
        return chapter;
#else
        return -1;
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_player != null) _player.Respawned -= OnRespawned;
    }

    private IEnumerator Start()
    {
        // The editor's scene admin (SceneAdminWindow, Josue, 2026-11-30): its level wins over Continuar and Capítulos
        int admin = ConsumeEditorChapter();
        // Continuar (P52): the saved level if it can still be played, else a new game
        bool continueAsked = SceneFlow.ConsumeContinue();
        SaveGame.Data resume = continueAsked && admin < 0 ? SaveGame.Load() : null;
        if (resume != null && NextPlayable(resume.Level) != resume.Level) resume = null;
        // Capítulos (P58): the chosen level from its start, if it can be played
        int chosen = SceneFlow.ConsumeChapter();
        if (admin >= 0)
        {
            if (admin >= Chapters.Length || NextPlayable(admin) != admin)
            {
                Debug.LogError($"[Viaje] El nivel elegido en el administrador de escenas ({admin + 1}) no tiene todas sus escenas en Build Settings.");
                yield break;
            }
            chosen = admin;
        }
        if (chosen >= 0 && NextPlayable(chosen) != chosen) chosen = -1;
        int first = resume != null ? resume.Level : chosen >= 0 ? chosen : NextPlayable(0);
        if (first < 0)
        {
            Debug.LogError("[Viaje] Ningún capítulo tiene sus escenas en Build Settings.");
            yield break;
        }
        // The first chapter behind the loading screen (2026-11-18), at least its minimum, holding the player. Since
        // 2026-11-29 the scenes load in the background (the bar follows them) with the time stopped, so the player
        // waiting in Viaje does not fall into nothing, and the level is drawn once before the screen goes
        _loading++;
        LoadingScreen.Show(Chapters[first]);
        GamePause.CinematicLock = true;
        float timeScale = Time.timeScale;
        Time.timeScale = 0f;
        yield return Preload(Chapters[first]);
        Time.timeScale = timeScale;
        yield return null;   // the loaded scenes' Start runs before the chapter begins
        while (Player.Instance == null) yield return null;
        BeginChapter(first, true, resume == null);
        if (resume != null) Resume(resume);
        yield return WarmUpLevel();
        yield return LoadingScreen.Hide();
        GamePause.CinematicLock = false;
        _loading--;
    }

    /// <summary>
    /// Puts the player where the saved game left him: at its checkpoint with its weapon, or, if that checkpoint no
    /// longer exists (the level was rebuilt), at the level's start with that weapon.
    /// </summary>
    private void Resume(SaveGame.Data saved)
    {
        WeaponData weapon = WeaponById(saved.Weapon);
        Checkpoint checkpoint = Checkpoint.Find(saved.Checkpoint);
        RespawnWeapon = weapon;
        RemoveDefeated(saved.Defeated);
        if (checkpoint != null)
        {
            Checkpoint.MarkReached(checkpoint.Id);
            LastCheckpoint = checkpoint.Id;
            _player.SetRespawnPoint(checkpoint.transform.position + Vector3.up * 1.2f, checkpoint.transform.rotation);
            _player.Respawn(); // there, with the kit (the weapon above)
        }
        else
            NewAttempt(); // at the level's start with that weapon, and a defeated boss falls (BossAftermath)
        Save();
    }

    /// <summary>The weapon with this id among Weapons, or null (unarmed).</summary>
    public WeaponData WeaponById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (WeaponData w in Weapons)
            if (w != null && w.WeaponId == id) return w;
        return null;
    }

    /// <summary>Writes the game as it is: this level, the last checkpoint and the weapon the player gets back there.</summary>
    private void Save()
    {
        SaveGame.Write(new SaveGame.Data { Level = Index, Checkpoint = LastCheckpoint, Weapon = RespawnWeapon != null ? RespawnWeapon.WeaponId : "",
                                           Defeated = new List<string>(_defeated) });
    }

    /// <summary>The first chapter from <paramref name="from"/> on whose scenes can all be loaded, or −1.</summary>
    public int NextPlayable(int from)
    {
        for (int i = Mathf.Max(from, 0); i < Chapters.Length; i++)
            if (Playable(Chapters[i])) return i;
        return -1;
    }

    private static bool Playable(ChapterData chapter)
    {
        if (chapter == null) return false;
        foreach (string scene in chapter.Scenes)
            if (!Application.CanStreamedLevelBeLoaded(scene)) return false;
        return true;
    }

    /// <summary>
    /// Loads in the background the scenes of <paramref name="next"/> not loaded yet (one already loading is waited for,
    /// not loaded twice); Viaje stays active.
    /// </summary>
    public IEnumerator Preload(ChapterData next)
    {
        if (next == null) yield break;
        var loads = new List<AsyncOperation>();
        _loading++;
        foreach (string scene in next.Scenes)
            if (!SceneManager.GetSceneByName(scene).IsValid()) loads.Add(SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive));
        // (the loading screen, when it shows, follows them: 2026-11-18)
        for (bool done = false; !done; )
        {
            done = true;
            float progress = 0f;
            foreach (AsyncOperation load in loads)
            {
                if (load != null && !load.isDone) done = false;
                progress += load != null ? load.progress / 0.9f : 1f;
            }
            if (loads.Count > 0) LoadingScreen.Progress(progress / loads.Count * LoadingScreen.LoadShare);
            if (!done) yield return null;
        }
        // A scene another Preload started is valid but not loaded yet: wait for it instead of loading it twice
        foreach (string scene in next.Scenes)
            while (SceneManager.GetSceneByName(scene).IsValid() && !SceneManager.GetSceneByName(scene).isLoaded) yield return null;
        _loading--;
    }

    /// <summary>
    /// Draws the level around the camera once (SceneWarmup, 2026-11-29), after the chapter began and before the loading
    /// screen goes: its shaders, meshes and textures are ready when the player sees it. The loading bar follows it.
    /// </summary>
    public IEnumerator WarmUpLevel()
    {
        yield return null;   // the camera has placed itself behind the player at the chapter's start
        Camera main = Camera.main;
        if (main != null) yield return SceneWarmup.Run(main.transform.position, LoadingScreen.Preparing);
    }

    /// <summary>Unloads a scenery scene no longer seen.</summary>
    public void Unload(string scene)
    {
        if (SceneManager.GetSceneByName(scene).isLoaded) SceneManager.UnloadSceneAsync(scene);
    }

    /// <summary>
    /// Begins chapter <paramref name="index"/>: its age, look, weapon and start (the respawn point) and its intro.
    /// With <paramref name="teleport"/> the player is moved to the start; without it he goes on from where he is (a
    /// chapter reached on foot).
    /// </summary>
    public void BeginChapter(int index, bool teleport, bool tellIntro = true)
    {
        if (index < 0 || index >= Chapters.Length) return;
        Index = index;
        ChapterData chapter = Chapters[index];
        if (!Bind()) return;
        Checkpoint.ResetReached();
        LastCheckpoint = "";
        _defeated.Clear();   // a new level: its enemies all stand
        RespawnWeapon = chapter.StartWeapon;
        ChapterStart start = ChapterStart.Find(chapter.StartPoint);
        if (start != null) _player.SetRespawnPoint(start.transform.position, start.transform.rotation);
        else Debug.LogError($"[Viaje] No hay un ChapterStart '{chapter.StartPoint}' para {chapter.name}.");
        _beginning = true;
        if (teleport && start != null) _player.Respawn(); // full health, at the start, idle
        _beginning = false;
        NewAttempt();
        Save(); // a level begun is saved (GDD §26: on completing a level the next one is where Continuar goes)
        // (2026-12-02, Axel: "la narración del inicio, una sola vez") the intro is told once per level: not again when the
        // level is taken up from a save (Continuar) nor if it began again in this session
        if (tellIntro && chapter.Intro != null && _introTold.Add(index))
            foreach (NarrationLine line in chapter.Intro) Narrator.Say(line);
    }

    /// <summary>
    /// A checkpoint reached (P52): the respawn point moves there (standing on it) and the weapon held now is the one the
    /// player gets back after a death.
    /// </summary>
    public void ReachCheckpoint(Checkpoint checkpoint)
    {
        if (checkpoint == null || !Bind()) return;
        LastCheckpoint = checkpoint.Id;
        _player.SetRespawnPoint(checkpoint.transform.position + Vector3.up * 1.2f, checkpoint.transform.rotation);
        var weapons = _player.GetComponent<WeaponHolder>();
        RespawnWeapon = weapons != null ? weapons.CurrentWeapon : null;
        Save();
        CheckpointReached?.Invoke();
    }

    /// <summary>
    /// Reiniciar desde checkpoint: back to the last checkpoint (or the level's start), as after a death but without it
    /// (the scenes stay loaded): a sequence playing stops and the narration goes quiet.
    /// </summary>
    public void RestartChapter()
    {
        if (Current == null || !Bind()) return;
        StorySequence.StopActive();
        if (Narrator.Instance != null) Narrator.Instance.StopAll();
        _player.Respawn();
    }

    private bool Bind()
    {
        if (_player != null) return true;
        _player = Player.Instance != null ? Player.Instance.GetComponent<PlayerMovement>() : null;
        if (_player == null) return false;
        _player.Respawned += OnRespawned;
        return true;
    }

    private void OnRespawned()
    {
        if (!_beginning) NewAttempt();
    }

    /// <summary>A new attempt of the chapter: its kit, and the triggers re-armed.</summary>
    private void NewAttempt()
    {
        GiveKit();
        ChapterBegan?.Invoke(Index);
    }

    /// <summary>What the chapter gives at its start and after each death: the age, the look and the weapon (the last checkpoint's).</summary>
    private void GiveKit()
    {
        ChapterData chapter = Current;
        if (chapter == null || _player == null) return;
        var age = _player.GetComponent<PlayerAge>();
        if (age != null) age.Apply(chapter.Age);
        if (EnvironmentDirector.Instance != null && chapter.State != null) EnvironmentDirector.Instance.Apply(chapter.State, 0f);
        var weapons = _player.GetComponent<WeaponHolder>();
        if (weapons != null && weapons.CurrentWeapon != RespawnWeapon) weapons.Equip(RespawnWeapon);
    }
}
