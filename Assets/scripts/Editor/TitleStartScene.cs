using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Play in the Editor starts at the game's start screen, the main menu (MainMenu.unity; until P49 it was the title
    /// screen), as the built game does, whatever scene is open for editing; leaving Play Mode comes back to that
    /// scene. Menu: Tools → Warrior Woke → Play desde el menú principal (on by default, remembered per user in
    /// EditorPrefs) turns it off to test a level directly: then Play starts in the open scene and the player can move
    /// at once. The tools that open their own scene and enter Play Mode (ParkourPlayModeTest, MxMLocomotionProbe) keep
    /// their scene: they flag their run in SessionState before entering, and batch mode is never touched.
    /// </summary>
    [InitializeOnLoad]
    internal static class TitleStartScene
    {
        private const string MenuPath = "Tools/Warrior Woke/Play desde el menú principal";
        private const string PrefKey = "WarriorWoke.PlayFromTitle";
        private static readonly string[] ToolRunKeys = { "WW_PlayModeTest_Running", "WW_MxMProbe_Running" };

        static TitleStartScene()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        internal static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Menu.SetChecked(MenuPath, Enabled);
            Debug.Log($"[Inicio] Play desde el menú principal: {(Enabled ? "activado" : "desactivado")}.");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
                EditorSceneManager.playModeStartScene = StartAtMenu() ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuSetup.MenuScenePath) : null;
            else if (change == PlayModeStateChange.EnteredEditMode)
                EditorSceneManager.playModeStartScene = null;
        }

        private static bool StartAtMenu()
        {
            if (Application.isBatchMode) return false;
            if (SceneAdminWindow.HasPendingChapter) return true; // the scene admin goes through the menu even if this is off
            if (!Enabled) return false;
            foreach (string key in ToolRunKeys)
                if (SessionState.GetBool(key, false)) return false;
            return true;
        }
    }
}
