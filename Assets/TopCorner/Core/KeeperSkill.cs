namespace TopCorner.Core
{
    /// <summary>How good the goalkeeper is on this kick.</summary>
    public struct KeeperSkill
    {
        /// <summary>Seconds after the kick before he moves.</summary>
        public float Reaction;
        /// <summary>How fast his hips travel sideways, m/s.</summary>
        public float DiveSpeed;
        /// <summary>How far his hips can travel from where he stands, m.</summary>
        public float SlideMax;
        /// <summary>How high his hips can jump, m.</summary>
        public float JumpReach;
        /// <summary>Spread of his misread of the ball's path, m (fades as the ball arrives).</summary>
        public float ErrorStd;
        /// <summary>0 = assumes no curl or wind, 1 = reads them perfectly.</summary>
        public float CurlRead;
    }
}
