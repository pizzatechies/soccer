using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>The ball at one instant. Spin is angular velocity in rad/s.</summary>
    public struct BallState
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public Vector3 Spin;
    }
}
