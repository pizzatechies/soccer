using System;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>Free flight of the ball: gravity, air drag (relative to the wind) and Magnus curl.</summary>
    public static class BallPhysics
    {
        public const float Gravity = 9.81f;
        /// <summary>Drag acceleration = -DragK * |v - wind| * (v - wind).</summary>
        public const float DragK = 0.013f;
        /// <summary>Magnus acceleration = MagnusK * (spin x v).</summary>
        public const float MagnusK = 0.011f;
        public const float MaxSpin = 60f;
        /// <summary>Exponential spin decay rate, per second.</summary>
        public const float SpinDecay = 0.25f;

        public static Vector3 Acceleration(in BallState s, Vector3 wind)
        {
            Vector3 rel = s.Velocity - wind;
            Vector3 a = new Vector3(0f, -Gravity, 0f);
            a -= DragK * rel.Length() * rel;
            a += MagnusK * Vector3.Cross(s.Spin, s.Velocity);
            return a;
        }

        /// <summary>One semi-implicit Euler step of free flight (no collisions).</summary>
        public static BallState Step(BallState s, float dt, Vector3 wind)
        {
            Vector3 a = Acceleration(s, wind);
            s.Velocity += a * dt;
            s.Position += s.Velocity * dt;
            s.Spin *= (float)Math.Exp(-SpinDecay * dt);
            return s;
        }
    }
}
