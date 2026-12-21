using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TopCorner.EditorSetup
{
    /// <summary>
    /// The settings every store build needs, applied before each build so a build made on GitHub and one
    /// made in the Editor come out the same: the publisher, the app ID, the icon, 64-bit Android, the iOS
    /// minimum version and signing, and WebGL files that any web host can serve. It also marks the iOS
    /// build as using only standard encryption, so App Store Connect doesn't ask on every upload.
    ///
    /// iOS signing comes from the command line, so the team and profile never live in the project:
    /// -iosTeamId TEAMID and -iosProfileId PROFILE-UUID (the GitHub workflow passes both when it has them).
    /// Without them the Xcode project is left unsigned, for a person to sign in Xcode.
    /// </summary>
    public sealed class ReleaseSettings : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public const string Company = "Pizza Techies";
        public const string Product = "Top Corner";
        public const string AppId = "com.pizzatechies.topcorner";
        public const string IconPath = "Assets/TopCorner/Art/AppIcon.png";
        public const string SplashPath = "Assets/TopCorner/Art/PoweredBySplash.png";
        public const string MinIos = "16.0";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => Apply();

        [MenuItem("Top Corner/Release/Apply store settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = Product;
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone, NamedBuildTarget.WebGL })
                PlayerSettings.SetApplicationIdentifier(target, AppId);

            // Android: Google Play only takes 64-bit builds, which need IL2CPP.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.forceInternetPermission = true; // online play, cloud save and team updates

            // iOS
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = MinIos;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            var team = Arg("-iosTeamId");
            var profile = Arg("-iosProfileId");
            if (!string.IsNullOrEmpty(team)) PlayerSettings.iOS.appleDeveloperTeamID = team;
            if (!string.IsNullOrEmpty(team) && !string.IsNullOrEmpty(profile))
            {
                PlayerSettings.iOS.appleEnableAutomaticSigning = false;
                PlayerSettings.iOS.iOSManualProvisioningProfileID = profile;
                PlayerSettings.iOS.iOSManualProvisioningProfileType = ProvisioningProfileType.Distribution;
            }

            // WebGL: gzip with a fallback, so plain static hosts (GitHub Pages, itch.io) serve it without
            // special headers.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            else Debug.LogWarning("Top Corner: app icon not found at " + IconPath);

            // Startup splash: the Pizza Technologies logo with "Powered by Pizza Technologies",
            // on the game's night-blue background, without the Unity logo.
            var splash = AssetDatabase.LoadAssetAtPath<Sprite>(SplashPath);
            if (splash != null)
            {
                PlayerSettings.SplashScreen.show = true;
                PlayerSettings.SplashScreen.showUnityLogo = false;
                PlayerSettings.SplashScreen.backgroundColor = new Color32(7, 11, 28, 255);
                PlayerSettings.SplashScreen.overlayOpacity = 0f;
                PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
                PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
                PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, splash) };
            }
            else Debug.LogWarning("Top Corner: splash image not found at " + SplashPath);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;
            var plist = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(plist)) return;
            var text = File.ReadAllText(plist);
            if (text.Contains("ITSAppUsesNonExemptEncryption")) return;
            var end = text.LastIndexOf("</dict>", StringComparison.Ordinal);
            if (end < 0) return;
            text = text.Insert(end, "  <key>ITSAppUsesNonExemptEncryption</key>\n  <false/>\n");
            File.WriteAllText(plist, text);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1].Trim();
            return null;
        }
    }
}
