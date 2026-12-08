using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// What the player has finished (P58, 2026-11-27): the levels completed and whether the whole campaign was, as JSON in
/// Application.persistentDataPath/progreso.json. Apart from SaveGame on purpose: the credits delete the saved game
/// (there is nothing left to continue) but never this, and replaying a level writes the saved game but never takes a
/// level off this list. LevelExit records each level as it is passed; the main menu's Capítulos (ChapterSelectPanel)
/// reads it. A level is named by its ChapterData asset (stable if the chapters are reordered). A missing or damaged file
/// is no progress. While ParkourPlayModeTest runs, the file is Logs/progreso_prueba.json.
/// </summary>
public static class CampaignProgress
{
    [System.Serializable]
    public class Data
    {
        public List<string> Completed = new List<string>();
        public bool CampaignDone;
    }

    public const string FileName = "progreso.json";
    private const string TestPath = "Logs/progreso_prueba.json";

    /// <summary>A path to use instead of the default one (null: the default).</summary>
    public static string PathOverride;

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

    /// <summary>The progress on disk (empty if there is none or it cannot be read).</summary>
    public static Data Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Data();
            Data data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
            if (data == null) return new Data();
            if (data.Completed == null) data.Completed = new List<string>();
            return data;
        }
        catch (System.Exception)
        {
            return new Data(); // damaged: no progress
        }
    }

    /// <summary>The whole campaign was finished once (the main menu's Capítulos opens).</summary>
    public static bool CampaignDone => Load().CampaignDone;

    public static bool IsCompleted(string chapter) => !string.IsNullOrEmpty(chapter) && Load().Completed.Contains(chapter);

    /// <summary>
    /// <paramref name="chapter"/> was passed (LevelExit); with <paramref name="last"/> the campaign is finished too. Only
    /// ever adds: a replay never takes anything away.
    /// </summary>
    public static void MarkCompleted(string chapter, bool last)
    {
        Data data = Load();
        bool changed = false;
        if (!string.IsNullOrEmpty(chapter) && !data.Completed.Contains(chapter)) { data.Completed.Add(chapter); changed = true; }
        if (last && !data.CampaignDone) { data.CampaignDone = true; changed = true; }
        if (changed) Write(data);
    }

    private static void Write(Data data)
    {
        try
        {
            string folder = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(FilePath, JsonUtility.ToJson(data));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Progreso] No se pudo guardar el progreso: {e.Message}");
        }
    }

    /// <summary>Forgets the progress (the tests).</summary>
    public static void Delete()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); }
        catch (System.Exception e) { Debug.LogWarning($"[Progreso] No se pudo borrar el progreso: {e.Message}"); }
    }
}
