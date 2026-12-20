using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>A defender standing in the wall, by the position of his feet on the pitch.</summary>
    public struct WallPlayer
    {
        public float X;
        public float Z;
    }

    /// <summary>A bonus ring on the goal plane (z = 0).</summary>
    public struct Target
    {
        public float X;
        public float Y;
        public float Radius;
    }

    /// <summary>Everything about one kick that the simulator needs.</summary>
    public sealed class ShotSetup
    {
        public Vector3 BallStart;
        public Vector3 Wind;
        public List<WallPlayer> Wall = new List<WallPlayer>();
        public List<Target> Targets = new List<Target>();
        /// <summary>Optional; with no keeper the goal is open.</summary>
        public KeeperBrain Keeper;
    }
}
