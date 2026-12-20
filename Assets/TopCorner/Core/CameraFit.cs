using System;

namespace TopCorner.Core
{
    /// <summary>Picks a vertical field of view that keeps the goal in frame on any screen shape.</summary>
    public static class CameraFit
    {
        public const float MinFov = 38f;
        public const float MaxFov = 75f;
        const float DefaultFov = 50f;

        /// <summary>Vertical FOV in degrees that shows halfWidth either side of centre at the given distance.</summary>
        public static float VerticalFov(float aspect, float halfWidth, float distance)
        {
            if (!(aspect > 0.01f) || !(distance > 0.01f) || !(halfWidth > 0f) || float.IsInfinity(aspect)) return DefaultFov;
            double tanH = halfWidth / distance;
            double vHalf = Math.Atan(tanH / aspect);
            float fov = (float)(vHalf * 360.0 / Math.PI);
            return Math.Max(MinFov, Math.Min(MaxFov, fov));
        }
    }
}
