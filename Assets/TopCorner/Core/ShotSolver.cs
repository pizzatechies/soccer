using System;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>
    /// Finds the launch that carries the ball from its spot to the aimed point on the goal plane (z = 0),
    /// accounting for drag and the requested curl but not wind (the player reads the wind).
    /// </summary>
    public static class ShotSolver
    {
        public const float MinSpeed = 15f;
        public const float MaxSpeed = 32f;
        public const float MaxPitch = 0.75f;
        const float SimStep = 1f / 240f;
        const int Iterations = 14;

        public static float SpeedFor(float power01)
        {
            float p = power01 < 0f ? 0f : power01 > 1f ? 1f : power01;
            return MinSpeed + (MaxSpeed - MinSpeed) * p;
        }

        /// <summary>Keeps an aim point sane: on the goal plane, within 10 m sideways, between the grass and 6 m up.</summary>
        public static Vector3 ClampTarget(Vector3 t)
        {
            if (!IsFinite(t.X) || !IsFinite(t.Y)) return new Vector3(0f, 1.2f, 0f);
            float x = Math.Max(-10f, Math.Min(10f, t.X));
            float y = Math.Max(Pitch.BallRadius, Math.Min(6f, t.Y));
            return new Vector3(x, y, 0f);
        }

        public static Vector3 SpinFor(float curl)
        {
            float c = Math.Max(-1f, Math.Min(1f, IsFinite(curl) ? curl : 0f));
            return new Vector3(0f, -c * BallPhysics.MaxSpin, 0f);
        }

        public static BallState Solve(Vector3 ballPos, Vector3 target, float speed, float curl)
        {
            Vector3 spin = SpinFor(curl);
            float dx = target.X - ballPos.X;
            float dz = target.Z - ballPos.Z;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            float yaw = (float)Math.Atan2(dx, Math.Max(dz, 0.01f));
            float pitch = 0.12f;

            if (dz > 0.5f && speed > 0.1f)
            {
                for (int i = 0; i < Iterations; i++)
                {
                    Vector2 hit = CrossingAt(Launch(ballPos, speed, yaw, pitch, spin), target.Z);
                    float ex = target.X - hit.X;
                    float ey = target.Y - hit.Y;
                    if (Math.Abs(ex) < 0.01f && Math.Abs(ey) < 0.01f) break;
                    yaw += ex / dist;
                    pitch += ey / dist;
                    if (pitch < 0f) pitch = 0f;
                    if (pitch > MaxPitch) pitch = MaxPitch;
                }
            }

            return Launch(ballPos, speed, yaw, pitch, spin);
        }

        static BallState Launch(Vector3 pos, float speed, float yaw, float pitch, Vector3 spin)
        {
            float cp = (float)Math.Cos(pitch);
            var v = new Vector3((float)Math.Sin(yaw) * cp, (float)Math.Sin(pitch), (float)Math.Cos(yaw) * cp) * speed;
            return new BallState { Position = pos, Velocity = v, Spin = spin };
        }

        /// <summary>Where the ball crosses the plane z = planeZ in free flight with no wind; y may go below the grass.</summary>
        static Vector2 CrossingAt(BallState s, float planeZ)
        {
            for (int i = 0; i < 240 * 5; i++)
            {
                BallState n = BallPhysics.Step(s, SimStep, Vector3.Zero);
                if (n.Position.Z >= planeZ)
                {
                    float u = (planeZ - s.Position.Z) / Math.Max(n.Position.Z - s.Position.Z, 1e-6f);
                    return new Vector2(s.Position.X + (n.Position.X - s.Position.X) * u,
                                       s.Position.Y + (n.Position.Y - s.Position.Y) * u);
                }
                if (n.Velocity.Z <= 0.01f) break;
                s = n;
            }
            return new Vector2(s.Position.X, -10f);
        }

        static bool IsFinite(float f)
        {
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }
    }
}
