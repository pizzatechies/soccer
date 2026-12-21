using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace TopCorner.EditorSetup
{
    /// <summary>
    /// Adds the built-in Unity modules the game needs (sound, particles and web downloads) if the project
    /// doesn't have them yet. It runs once when the project opens, through the Package Manager, so the
    /// package list is never edited by hand. It lives in its own Editor-only assembly so it still compiles
    /// and runs while the game's own scripts are waiting for these modules.
    /// </summary>
    [InitializeOnLoad]
    static class ModuleSetup
    {
        static readonly string[] Needed =
        {
            "com.unity.modules.audio",
            "com.unity.modules.particlesystem",
            "com.unity.modules.unitywebrequest",
        };

        const string AskedKey = "TopCorner.ModuleSetup.Requested";
        static ListRequest _list;
        static AddAndRemoveRequest _add;

        static ModuleSetup()
        {
            if (SessionState.GetBool(AskedKey, false)) return;
            SessionState.SetBool(AskedKey, true);
            _list = Client.List(offlineMode: true, includeIndirectDependencies: true);
            EditorApplication.update += WaitForList;
        }

        static void WaitForList()
        {
            if (!_list.IsCompleted) return;
            EditorApplication.update -= WaitForList;
            if (_list.Status != StatusCode.Success)
            {
                Debug.LogWarning("Top Corner: could not read the package list. " + _list.Error?.message);
                return;
            }

            var have = new HashSet<string>();
            foreach (UnityEditor.PackageManager.PackageInfo p in _list.Result) have.Add(p.name);
            var missing = new List<string>();
            foreach (string id in Needed)
                if (!have.Contains(id)) missing.Add(id);
            if (missing.Count == 0) return;

            Debug.Log("Top Corner: adding the built-in modules the game needs: " + string.Join(", ", missing));
            _add = Client.AddAndRemove(missing.ToArray(), null);
            EditorApplication.update += WaitForAdd;
        }

        static void WaitForAdd()
        {
            if (!_add.IsCompleted) return;
            EditorApplication.update -= WaitForAdd;
            if (_add.Status == StatusCode.Success) Debug.Log("Top Corner: built-in modules added.");
            else Debug.LogError("Top Corner: could not add the built-in modules. Add Audio, Particle System and UnityWebRequest in Window > Package Manager > Built-in. " + _add.Error?.message);
        }
    }
}
