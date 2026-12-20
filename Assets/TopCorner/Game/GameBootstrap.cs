using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// Starts the game in whatever scene is playing: everything (stadium, players, screens) is
    /// built from code, so pressing Play in the template's SampleScene is all it takes.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<GameDirector>() != null) return;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            new GameObject("Top Corner").AddComponent<GameDirector>();
        }
    }
}
