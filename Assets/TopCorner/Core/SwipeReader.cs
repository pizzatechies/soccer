using System;
using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>One pointer sample: screen position in pixels (y up) and time in seconds.</summary>
    public struct SwipeSample
    {
        public Vector2 Position;
        public float Time;
    }

    /// <summary>What a swipe asks for: where it ended (pixels), how hard (0-1) and how much bend (-1 left .. +1 right).</summary>
    public struct SwipeShot
    {
        public Vector2 End;
        public float Power01;
        public float Curl;
    }

    /// <summary>Turns a finger or mouse swipe into a shot request.</summary>
    public static class SwipeReader
    {
        /// <summary>Shortest swipe that counts, in screen heights.</summary>
        public const float MinLength = 0.06f;
        /// <summary>The swipe must point at least this much upward (fraction of its length).</summary>
        public const float MinUpward = 0.35f;
        /// <summary>Swipe speed (screen heights per second) for zero and for full power.</summary>
        public const float SlowSpeed = 0.6f;
        public const float FastSpeed = 3.2f;
        /// <summary>Bend (max sideways deviation / length) below this is treated as straight; FullCurl gives Curl = 1.</summary>
        public const float CurlDeadZone = 0.03f;
        public const float FullCurl = 0.3f;
        /// <summary>The flick speed is measured over this final stretch of the swipe.</summary>
        public const float FlickWindow = 0.15f;

        public static bool Read(IReadOnlyList<SwipeSample> s, float screenHeight, out SwipeShot shot)
        {
            shot = default;
            if (s == null || s.Count < 2 || screenHeight <= 0f) return false;

            Vector2 p0 = s[0].Position;
            Vector2 pn = s[s.Count - 1].Position;
            Vector2 chord = (pn - p0) / screenHeight;
            float len = chord.Length();
            if (len < MinLength || chord.Y < MinUpward * len) return false;

            float duration = Math.Max(s[s.Count - 1].Time - s[0].Time, 1f / 60f);
            float overall = len / duration;
            float flick = FlickSpeed(s, screenHeight);
            float speed = Math.Max(overall, flick);
            float power = Clamp01((speed - SlowSpeed) / (FastSpeed - SlowSpeed));

            Vector2 dir = chord / len;
            float best = 0f;
            for (int i = 1; i < s.Count - 1; i++)
            {
                Vector2 d = (s[i].Position - p0) / screenHeight;
                float perp = d.X * dir.Y - d.Y * dir.X; // + when the point is right of the chord
                if (Math.Abs(perp) > Math.Abs(best)) best = perp;
            }
            float bend = best / len;
            float curl = Math.Abs(bend) < CurlDeadZone ? 0f : Math.Max(-1f, Math.Min(1f, bend / FullCurl));

            shot = new SwipeShot { End = pn, Power01 = power, Curl = curl };
            return true;
        }

        static float FlickSpeed(IReadOnlyList<SwipeSample> s, float screenHeight)
        {
            float endTime = s[s.Count - 1].Time;
            float path = 0f;
            float start = endTime;
            for (int i = s.Count - 1; i > 0; i--)
            {
                path += (s[i].Position - s[i - 1].Position).Length();
                start = s[i - 1].Time;
                if (endTime - start >= FlickWindow) break;
            }
            float span = Math.Max(endTime - start, 1f / 60f);
            return path / screenHeight / span;
        }

        static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }
    }
}
