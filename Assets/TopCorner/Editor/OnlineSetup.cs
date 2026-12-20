using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace TopCorner.EditorSetup
{
    /// <summary>
    /// Menu: Top Corner > Online services. Turning them on adds the Unity Gaming Services packages through
    /// the Package Manager and then sets the TOPCORNER_ONLINE switch, which compiles the online code in.
    /// Turning them off only clears the switch, so the game builds without any online code.
    /// The project also has to be linked to a Unity Cloud project (Edit > Project Settings > Services).
    /// </summary>
    static class OnlineSetup
    {
        public const string Define = "TOPCORNER_ONLINE";

        static readonly string[] Packages =
        {
            "com.unity.services.authentication",
            "com.unity.services.cloudsave",
            "com.unity.services.leaderboards",
            // Relay, for friend matches. It brings Unity Transport with it.
            "com.unity.services.multiplayer",
            // Reporting players from PLAY ONLINE.
            "com.unity.services.moderation",
        };

        static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS };

        static AddAndRemoveRequest _add;

        [MenuItem("Top Corner/Online services/Turn on")]
        static void TurnOn()
        {
            if (_add != null) return;
            Debug.Log("Top Corner: adding the online service packages...");
            _add = Client.AddAndRemove(Packages, null);
            EditorApplication.update += WaitForAdd;
        }

        [MenuItem("Top Corner/Online services/Turn on", true)]
        static bool CanTurnOn() => !IsOn() && _add == null;

        [MenuItem("Top Corner/Online services/Turn off")]
        static void TurnOff()
        {
            SetDefine(false);
            Debug.Log("Top Corner: online services are off. The game builds without the online code. The packages stay installed; remove them in the Package Manager if you like.");
        }

        [MenuItem("Top Corner/Online services/Turn off", true)]
        static bool CanTurnOff() => IsOn();

        static void WaitForAdd()
        {
            if (!_add.IsCompleted) return;
            EditorApplication.update -= WaitForAdd;
            bool ok = _add.Status == StatusCode.Success;
            string error = _add.Error?.message;
            _add = null;
            if (!ok)
            {
                Debug.LogError("Top Corner: could not add the online service packages. " + error);
                return;
            }
            SetDefine(true);
            Debug.Log("Top Corner: online services are on. Link the project in Edit > Project Settings > Services, then create a leaderboard with the id best-run (see the README).");
        }

        static bool IsOn()
        {
            string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
            return defines.Split(';').Contains(Define);
        }

        static void SetDefine(bool on)
        {
            foreach (NamedBuildTarget target in Targets)
            {
                var list = new List<string>(PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(s => s.Length > 0));
                list.Remove(Define);
                if (on) list.Add(Define);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
            }
        }
    }
}
