using System.IO;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The scene admin (Josue, 2026-11-30; editor only, never in the build): picks one of the campaign's three levels and
    /// enters Play through the main menu; Nueva partida then starts at that level's start through Viaje, as the game
    /// does (StoryDirector.EditorStartChapterKey). The run neither writes nor deletes the saved game
    /// (SaveGame.EditorAdminSession). Menu: Tools → Warrior Woke → Administrador de escenas (solo Editor).
    /// </summary>
    internal sealed class SceneAdminWindow : EditorWindow
    {
        private static readonly string[] ChapterPaths =
        {
            "Assets/Data/Campaign/Nivel1_Campos.asset",
            "Assets/Data/Campaign/Nivel2_Aldea.asset",
            "Assets/Data/Campaign/Nivel3_Capital.asset",
        };

        internal static bool HasPendingChapter => SessionState.GetInt(StoryDirector.EditorStartChapterKey, -1) >= 0;

        [MenuItem("Tools/Warrior Woke/Administrador de escenas (solo Editor)")]
        private static void Open() => GetWindow<SceneAdminWindow>("Admin de escenas");

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Administrador de escenas", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Herramienta solo del Editor. Elige un nivel y entra por el menú principal; Nueva partida comenzará en ese nivel con el flujo normal de Viaje. No altera el guardado y no se incluye en el juego compilado.",
                MessageType.Info);

            for (int i = 0; i < ChapterPaths.Length; i++)
            {
                ChapterData chapter = AssetDatabase.LoadAssetAtPath<ChapterData>(ChapterPaths[i]);
                EditorGUILayout.Space();
                if (chapter == null)
                {
                    EditorGUILayout.HelpBox($"Falta el asset de capítulo: {ChapterPaths[i]}", MessageType.Error);
                    continue;
                }

                bool playable = IsPlayable(chapter, out string missing);
                EditorGUILayout.LabelField($"Nivel {i + 1}: {chapter.Title}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Escenas: " + string.Join(", ", chapter.Scenes ?? new string[0]));
                using (new EditorGUI.DisabledScope(!playable || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Probar desde este nivel")) StartPlay(i);
                }
                if (!playable) EditorGUILayout.HelpBox($"Escena no habilitada en Build Settings: {missing}", MessageType.Warning);
            }
        }

        private static bool IsPlayable(ChapterData chapter, out string missing)
        {
            missing = "";
            if (chapter.Scenes == null || chapter.Scenes.Length == 0)
            {
                missing = chapter.name + " no tiene escenas asignadas.";
                return false;
            }

            foreach (string sceneName in chapter.Scenes)
            {
                bool enabled = false;
                foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                {
                    if (scene.enabled && Path.GetFileNameWithoutExtension(scene.path) == sceneName)
                    {
                        enabled = true;
                        break;
                    }
                }
                if (enabled) continue;
                missing = sceneName;
                return false;
            }
            return true;
        }

        private static void StartPlay(int chapter)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetInt(StoryDirector.EditorStartChapterKey, chapter);
            EditorApplication.EnterPlaymode();
        }
    }

    /// <summary>Forgets the admin's level and its test-run flag when Play ends.</summary>
    [InitializeOnLoad]
    internal static class SceneAdminSession
    {
        static SceneAdminSession() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseInt(StoryDirector.EditorStartChapterKey);
            SaveGame.EditorAdminSession = false;
        }
    }
}
