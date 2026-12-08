using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The builds of the game. Every enabled scene of Build Settings (MenuSetup orders them: MainMenu first) goes in.
    /// Builds/ is not versioned.
    ///  - Windows (decision P52, GDD: PC): Builds/Windows/AwakenedWarrior.exe, 64 bits, Mono, not a development build.
    ///  - Android (arquitectura.md §7.8 phase 8): IL2CPP, ARM64 only, Builds/Android/AwakenedWarrior.apk to install on a
    ///    phone or AwakenedWarrior.aab for the store. Signed with the debug key while the project has no keystore.
    ///    Building switches the Editor to Android (a long reimport the first time).
    /// Menu: Tools → Warrior Woke → Build de Windows / Build de Android (APK) / Build de Android (AAB).
    /// Batch: -executeMethod WarriorWoke.EditorTools.BuildSetup.BuildWindows, .BuildAndroidApk or .BuildAndroidAab
    /// (they exit by themselves, 0 if the build succeeded).
    /// </summary>
    internal static class BuildSetup
    {
        private const string Tag = "[Build]";
        public const string OutputPath = "Builds/Windows/AwakenedWarrior.exe";
        public const string AndroidApkPath = "Builds/Android/AwakenedWarrior.apk";
        public const string AndroidAabPath = "Builds/Android/AwakenedWarrior.aab";

        [MenuItem("Tools/Warrior Woke/Build de Windows")]
        private static void BuildMenu() => Build();

        [MenuItem("Tools/Warrior Woke/Build de Android (APK)")]
        private static void BuildAndroidApkMenu() => BuildAndroid(appBundle: false);

        [MenuItem("Tools/Warrior Woke/Build de Android (AAB)")]
        private static void BuildAndroidAabMenu() => BuildAndroid(appBundle: true);

        public static void BuildWindows() => RunBatch(Build);
        public static void BuildAndroidApk() => RunBatch(() => BuildAndroid(appBundle: false));
        public static void BuildAndroidAab() => RunBatch(() => BuildAndroid(appBundle: true));

        private static void RunBatch(System.Func<bool> build)
        {
            bool ok = false;
            try { ok = build(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build() => BuildPlayer(OutputPath, BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone);

        public static bool BuildAndroid(bool appBundle)
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = appBundle;
            return BuildPlayer(appBundle ? AndroidAabPath : AndroidApkPath, BuildTarget.Android, BuildTargetGroup.Android);
        }

        private static bool BuildPlayer(string outputPath, BuildTarget target, BuildTargetGroup group)
        {
            string[] scenes = System.Array.ConvertAll(System.Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
            if (scenes.Length == 0 || !scenes[0].EndsWith("MainMenu.unity"))
            {
                Debug.LogError($"{Tag} Build Settings debe empezar por MainMenu (corre MenuSetup): {string.Join(", ", scenes)}");
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            bool ok = summary.result == BuildResult.Succeeded;
            Debug.Log(ok
                ? $"{Tag} {outputPath}: {scenes.Length} escenas, {summary.totalSize / (1024f * 1024f):F0} MB, {summary.totalTime.TotalSeconds:F0} s, {summary.totalWarnings} avisos."
                : $"{Tag} Falló ({summary.result}): {summary.totalErrors} errores (ver arriba).");
            return ok;
        }
    }
}
