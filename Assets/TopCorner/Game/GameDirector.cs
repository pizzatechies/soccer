using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>Runs the game. (World only for now; gameplay arrives in the next step.)</summary>
    public sealed class GameDirector : MonoBehaviour
    {
        Stadium _stadium;

        void Awake()
        {
            _stadium = Stadium.Build(transform);
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Palette.Fog;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 900f;
                cam.transform.SetPositionAndRotation(new Vector3(0f, 1.65f, -24f), Quaternion.LookRotation(new Vector3(0f, 1.2f, 0f) - new Vector3(0f, 1.65f, -24f)));
            }
        }
    }
}
