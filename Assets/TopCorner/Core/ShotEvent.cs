using System.Numerics;

namespace TopCorner.Core
{
    public enum ShotEventKind
    {
        Kick,
        Post,
        Crossbar,
        KeeperParry,
        KeeperCatch,
        WallBlock,
        Bounce,
        Goal,
        NetHit,
        Wide,
        Over,
    }

    /// <summary>Something the player should see and hear: where, how fast the ball was going, and when (seconds after the kick).</summary>
    public struct ShotEvent
    {
        public ShotEventKind Kind;
        public Vector3 Position;
        public float Speed;
        public float Time;
    }
}
