using System.IO;
using UnityEngine;

/// <summary>
/// The one saved game (GDD §26, decision P52): the level reached, the last checkpoint, the weapon held there and (P59,
/// 2026-11-27) the enemies of that level already defeated (Enemy.PersistentId), as JSON
/// in Application.persistentDataPath/partida.json. The StoryDirector writes it when a level begins and when a checkpoint
/// is reached; the main menu's Continuar reads it. A missing, empty or damaged file is no game (Load returns null and
/// nothing is thrown). While ParkourPlayModeTest runs, the file is Logs/partida_prueba.json, so a test never touches the
/// player's game. A run started from the editor's scene admin neither writes nor deletes it (EditorAdminSession).
/// </summary>
public static class SaveGame
{
    [System.Serializable]
    public class Data
    {
        public int Level;
        public string Checkpoint = "";
        public string Weapon = "";
        /// <summary>The level's enemies defeated so far (P59): Continuar leaves them defeated, as a death and retry does.</summary>
        public System.Collections.Generic.List<string> Defeated = new System.Collections.Generic.List<string>();
    }

    public const string FileName = "partida.json";
    private const string TestPath = "Logs/partida_prueba.json";

    /// <summary>A path to use instead of the default one (null: the default).</summary>
    public static string PathOverride;

    /// <summary>The file in use.</summary>
    public static string FilePath
    {
        get
        {
            if (!string.IsNullOrEmpty(PathOverride)) return PathOverride;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("WW_PlayModeTest_Running", false)) return TestPath;
#endif
            return Path.Combine(Application.persistentDataPath, FileName);
        }
    }

#if UNITY_EDITOR
    private const string EditorAdminSessionKey = "WarriorWoke.AdminSession";

    /// <summary>
    /// A test run started from the editor's scene admin (SceneAdminWindow, 2026-11-30): the saved game is neither written
    /// nor deleted. Cleared when Play ends.
    /// </summary>
    public static bool EditorAdminSession
    {
        get => UnityEditor.SessionState.GetBool(EditorAdminSessionKey, false);
        set
        {
            if (value) UnityEditor.SessionState.SetBool(EditorAdminSessionKey, true);
            else UnityEditor.SessionState.EraseBool(EditorAdminSessionKey);
        }
    }

    private static bool Frozen => EditorAdminSession;
#else
    private static bool Frozen => false;
#endif

    /// <summary>There is a game that can be resumed.</summary>
    public static bool Exists => Load() != null;

    /// <summary>The saved game, or null if there is none or it cannot be read.</summary>
    public static Data Load()
    {
        try
        {
            string path = FilePath;
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            Data data = JsonUtility.FromJson<Data>(json);
            if (data != null && data.Defeated == null) data.Defeated = new System.Collections.Generic.List<string>();   // a game saved before P59
            return data != null && data.Level >= 0 ? data : null;
        }
        catch (System.Exception)
        {
            return null; // damaged: no game
        }
    }

    public static void Write(Data data)
    {
        if (data == null || Frozen) return;
        try
        {
            string path = FilePath;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(path, JsonUtility.ToJson(data));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Guardado] No se pudo guardar la partida: {e.Message}");
        }
    }

    public static void Delete()
    {
        if (Frozen) return;
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Guardado] No se pudo borrar la partida: {e.Message}");
        }
    }
}
