using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    /// <summary>
    /// The full pitch in Top Corner's world frame. End 0 is the goal at z=0, which team 0 (you) attacks;
    /// end 1 is the goal at z=-105, which team 1 attacks. Touchlines are at x=±34.
    /// </summary>
    public static class MatchField
    {
        public const float Length = 105f;
        public const float HalfWidth = 34f;
        public const float HalfwayZ = -52.5f;
        public const float FarGoalZ = -105f;
        public const float BoxHalfWidth = 20.16f;
        public const float BoxDepth = 16.5f;
        public const float GoalAreaHalfWidth = 9.16f;
        public const float GoalAreaDepth = 5.5f;
        public const float PenaltySpot = 11f;
        public const float CircleRadius = 9.15f;

        public static int AttackEnd(int team) => team;
        public static int DefendEnd(int team) => 1 - team;

        /// <summary>Maps a point into the frame of an end (its goal at z=0, mouth facing -z), and back: the map is its own inverse.</summary>
        public static Vector3 ToEnd(Vector3 p, int end) => end == 0 ? p : new Vector3(-p.X, p.Y, FarGoalZ - p.Z);

        /// <summary>The same map for directions, velocities and spins.</summary>
        public static Vector3 DirToEnd(Vector3 d, int end) => end == 0 ? d : new Vector3(-d.X, d.Y, -d.Z);

        public static BallState ToEnd(BallState s, int end)
        {
            if (end == 0) return s;
            return new BallState { Position = ToEnd(s.Position, end), Velocity = DirToEnd(s.Velocity, end), Spin = DirToEnd(s.Spin, end) };
        }

        public static Vector3 GoalCenter(int end) => end == 0 ? Vector3.Zero : new Vector3(0f, 0f, FarGoalZ);

        /// <summary>Inside the penalty area at this end (ground position).</summary>
        public static bool InBox(Vector3 p, int end)
        {
            Vector3 q = ToEnd(p, end);
            return q.Z <= 0.5f && q.Z >= -BoxDepth && Math.Abs(q.X) <= BoxHalfWidth;
        }

        /// <summary>Unit direction a team attacks in.</summary>
        public static Vector3 Forward(int team) => team == 0 ? Vector3.UnitZ : -Vector3.UnitZ;

        /// <summary>How far up the pitch a point is for a team: 0 at its own goal line, 1 at the goal it attacks.</summary>
        public static float Depth(Vector3 p, int team) => team == 0 ? (p.Z - FarGoalZ) / Length : -p.Z / Length;

        /// <summary>A ground point from a team's view: across is metres to its right-hand side when attacking, depth as in Depth.</summary>
        public static Vector3 FromTeamFrame(int team, float across, float depth)
        {
            return team == 0
                ? new Vector3(across, 0f, FarGoalZ + depth * Length)
                : new Vector3(-across, 0f, -depth * Length);
        }

        /// <summary>The across coordinate of a point from a team's view.</summary>
        public static float Across(Vector3 p, int team) => team == 0 ? p.X : -p.X;

        public static Vector3 Flat(Vector3 v) => new Vector3(v.X, 0f, v.Z);

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static Vector3 ClampToPitch(Vector3 p, float margin)
        {
            float x = Math.Max(-HalfWidth + margin, Math.Min(HalfWidth - margin, p.X));
            float z = Math.Max(FarGoalZ + margin, Math.Min(-margin, p.Z));
            return new Vector3(x, p.Y, z);
        }
    }
}
