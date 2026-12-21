using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TopCorner.EditorSetup
{
    /// <summary>
    /// One-click builds on your own computer: Top Corner › Release › Build …
    /// Each one uses the same store settings as the GitHub builds (ReleaseSettings runs before every build)
    /// and puts the result in the project's Builds folder, which git ignores. The methods are public so a
    /// build can also be started from the command line with -executeMethod, for example
    /// Unity -batchmode -quit -projectPath . -executeMethod TopCorner.EditorSetup.BuildMenu.AndroidApk
    /// </summary>
    public static class BuildMenu
    {
        const string Root = "Builds";

        [MenuItem("Top Corner/Release/Build Android APK (install on a phone)", priority = 1)]
        public static void AndroidApk() => BuildAndroid(appBundle: false);

        [MenuItem("Top Corner/Release/Build Android AAB (for Google Play)", priority = 2)]
        public static void AndroidAab() => BuildAndroid(appBundle: true);

        [MenuItem("Top Corner/Release/Build Web", priority = 3)]
        public static void Web() =>
            Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, Path.Combine(Root, "Web", "TopCorner"), "WebGL Build Support");

        [MenuItem("Top Corner/Release/Build iOS Xcode project", priority = 4)]
        public static void Ios() =>
            Build(BuildTarget.iOS, BuildTargetGroup.iOS, Path.Combine(Root, "iOS", "TopCorner"), "iOS Build Support");

        [MenuItem("Top Corner/Release/Open the Builds folder", priority = 20)]
        public static void OpenFolder()
        {
            Directory.CreateDirectory(Root);
            EditorUtility.RevealInFinder(Path.GetFullPath(Root));
        }

        static void BuildAndroid(bool appBundle)
        {
            if (appBundle && !PlayerSettings.Android.useCustomKeystore && !Application.isBatchMode)
            {
                if (!EditorUtility.DisplayDialog("Top Corner",
                        "No upload key is set, so this AAB will be signed with a debug key, which Google Play won't accept.\n\n" +
                        "To sign it: Edit › Project Settings › Player › Android › Publishing Settings › Custom Keystore " +
                        "(the key from step 3 of docs/publishing.md).",
                        "Build anyway", "Cancel")) return;
            }
            if (PlayerSettings.Android.useCustomKeystore && (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)))
            {
                Fail("The keystore passwords are empty. Unity forgets them each time it restarts: type them again in " +
                     "Edit › Project Settings › Player › Android › Publishing Settings, then build again.");
                return;
            }
            if (appBundle) PlayerSettings.Android.bundleVersionCode = Math.Max(1, PlayerSettings.Android.bundleVersionCode) + 1; // Google Play needs a new number for every upload

            EditorUserBuildSettings.buildAppBundle = appBundle;
            string file = $"TopCorner-{PlayerSettings.bundleVersion}.{(appBundle ? "aab" : "apk")}";
            Build(BuildTarget.Android, BuildTargetGroup.Android, Path.Combine(Root, "Android", file), "Android Build Support");
        }

        static void Build(BuildTarget target, BuildTargetGroup group, string path, string module)
        {
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Fail($"This Unity install can't build for {target}. In Unity Hub › Installs › Unity {Application.unityVersion} › ⚙ › Add modules, " +
                     $"tick \"{module}\" (for Android, also the OpenJDK and Android SDK & NDK tools), then restart Unity.");
                return;
            }
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Fail("No scenes are ticked in File › Build Profiles › Scene List.");
                return;
            }
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            });

            BuildSummary s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Fail($"The {target} build {s.result.ToString().ToLowerInvariant()} with {s.totalErrors} error(s). The Console window lists them.");
                return;
            }
            string size = s.totalSize > 0 ? $" ({s.totalSize / (1024f * 1024f):0.0} MB)" : "";
            string done = $"Built {Path.GetFullPath(path)}{size} in {s.totalTime.TotalMinutes:0.0} minutes.";
            Debug.Log("Top Corner: " + done);
            if (Application.isBatchMode) return;
            EditorUtility.DisplayDialog("Top Corner", done, "OK");
            EditorUtility.RevealInFinder(Path.GetFullPath(path));
        }

        static void Fail(string message)
        {
            Debug.LogError("Top Corner: " + message);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else EditorUtility.DisplayDialog("Top Corner", message, "OK");
        }
    }
}
