using System.Numerics;

namespace TopCorner.Core.Match
{
    public enum Role { Keeper, Defender, Midfielder, Forward }

    /// <summary>One player on the pitch: where they are and what they're doing, for the simulation and the view.</summary>
    public sealed class Footballer
    {
        public int Id;
        public int Team;
        public int Slot;
        public int Number;
        public Role Role;
        /// <summary>Top speed multiplier, from the club's rating.</summary>
        public float Pace = 1f;

        public Vector3 Pos;
        public Vector3 Vel;
        /// <summary>Unit facing on the ground.</summary>
        public Vector3 Dir = Vector3.UnitZ;

        /// <summary>Where the player wants to be this step, and how fast to get there (m/s).</summary>
        public Vector3 Target;
        public float TargetSpeed;
        public bool Sprinting;

        public float Stun;
        public float KickCooldown;
        public float TackleCooldown;

        // Animation cues for the view, counting down in seconds.
        public float KickAnim;
        public float TackleAnim;
        public float HeaderAnim;
        public float DiveAnim;
        /// <summary>Keeper dive: sideways direction (-1 left, +1 right, in the keeper's own goal frame) and height 0..1.</summary>
        public float DiveSide;
        public float DiveHeight;
        public bool Holding;
        public bool Celebrating;
        public float RunPhase;

        public bool IsKeeper => Role == Role.Keeper;
        public bool CanAct => Stun <= 0f;
    }
}
