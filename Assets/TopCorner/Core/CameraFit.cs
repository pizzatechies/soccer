using System;

namespace TopCorner.Core
{
    /// <summary>Picks a vertical field of view that keeps the goal in frame on any screen shape.</summary>
    public static class CameraFit
    {
        public const float MinFov = 38f;
        public const float MaxFov = 75f;
        /// <summary>Floor for the aim camera, which can zoom tighter on wide screens.</summary>
        public const float AimMinFov = 26f;
        /// <summary>Degrees of FOV per degree between the ball and the crossbar: room for the HUD above and the swipe below.</summary>
        public const float SpanToFov = 1.9f;
        const float DefaultFov = 50f;

        /// <summary>Vertical FOV in degrees that shows halfWidth either side of centre at the given distance.</summary>
        public static float VerticalFov(float aspect, float halfWidth, float distance)
        {
            if (!TryFit(aspect, halfWidth, distance, out float fov)) return DefaultFov;
            return Clamp(fov, MinFov);
        }

        /// <summary>
        /// Aim-camera FOV: wide enough for the whole goal mouth, and for spanDegrees
        /// (the angle from the ball up to the crossbar) with room around it.
        /// </summary>
        public static float AimFov(float aspect, float halfWidth, float distance, float spanDegrees)
        {
            if (!TryFit(aspect, halfWidth, distance, out float fov)) return DefaultFov;
            if (spanDegrees > 0f && !float.IsInfinity(spanDegrees)) fov = Math.Max(fov, spanDegrees * SpanToFov);
            return Clamp(fov, AimMinFov);
        }

        static bool TryFit(float aspect, float halfWidth, float distance, out float fov)
        {
            fov = 0f;
            if (!(aspect > 0.01f) || !(distance > 0.01f) || !(halfWidth > 0f) || float.IsInfinity(aspect)) return false;
            double vHalf = Math.Atan(halfWidth / distance / aspect);
            fov = (float)(vHalf * 360.0 / Math.PI);
            return true;
        }

        static float Clamp(float fov, float min) => Math.Max(min, Math.Min(MaxFov, fov));
    }
}
