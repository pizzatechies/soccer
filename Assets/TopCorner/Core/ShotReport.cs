using System.Numerics;

namespace TopCorner.Core
{
    public enum MissKind
    {
        None,
        Saved,
        Blocked,
        Post,
        Wide,
        Over,
        Short,
    }

    /// <summary>How a shot turned out, filled in when the simulator resolves it.</summary>
    public sealed class ShotReport
    {
        public bool IsGoal;
        /// <summary>Where the ball crossed the goal plane (x, y); meaningful when it reached the line.</summary>
        public Vector2 Crossing;
        public float SpeedAtLine;
        /// <summary>Largest sideways distance (m) of the flight from the straight line between the spot and the crossing.</summary>
        public float CurlBend;
        public bool TouchedPost;
        public bool TouchedKeeper;
        public bool HitWall;
        public MissKind Miss = MissKind.None;
        /// <summary>Index into the setup's targets, or -1.</summary>
        public int TargetHit = -1;
    }
}
