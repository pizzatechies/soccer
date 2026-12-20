namespace TopCorner.Core
{
    /// <summary>
    /// World frame shared by the core and the game: the goal line is z = 0, the goal mouth faces -z,
    /// shots travel toward +z, x is right and y is up. Distances in metres.
    /// </summary>
    public static class Pitch
    {
        public const float GoalHalfWidth = 3.66f;
        public const float GoalHeight = 2.44f;
        public const float PostRadius = 0.06f;
        public const float BallRadius = 0.11f;
        public const float NetDepth = 2.0f;
        public const float WallDistance = 9.15f;
        public const float KeeperLineZ = -0.35f;
    }
}
