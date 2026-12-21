using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    /// <summary>A 4-4-2 that slides with the ball: where each slot wants to stand.</summary>
    public static class Formation
    {
        public const int Slots = 11;
        /// <summary>The forward who takes the kickoff.</summary>
        public const int KickoffTaker = 9;

        // Across (metres, + is the team's right when attacking) and depth (0 own goal line, 1 the goal it attacks).
        static readonly float[] Across = { 0f, -22f, -8f, 8f, 22f, -22f, -8f, 8f, 22f, -7f, 7f };
        static readonly float[] DepthOf = { 0.02f, 0.2f, 0.17f, 0.17f, 0.2f, 0.42f, 0.38f, 0.38f, 0.42f, 0.6f, 0.62f };
        static readonly int[] Numbers = { 1, 3, 5, 4, 2, 11, 8, 6, 7, 9, 10 };

        public static Role RoleOf(int slot) => slot == 0 ? Role.Keeper : slot <= 4 ? Role.Defender : slot <= 8 ? Role.Midfielder : Role.Forward;
        public static int NumberOf(int slot) => Numbers[slot];

        /// <summary>The slot's spot for a ball position; attacking means the team has the ball.</summary>
        public static Vector3 Target(int team, int slot, Vector3 ball, bool attacking)
        {
            float ballDepth = Clamp(MatchField.Depth(ball, team), 0f, 1f);
            float ballAcross = Clamp(MatchField.Across(ball, team), -MatchField.HalfWidth, MatchField.HalfWidth);

            if (slot == 0)
            {
                float d = 0.012f + 0.04f * ballDepth;
                float a = Clamp(ballAcross * 0.1f, -2.5f, 2.5f);
                return MatchField.FromTeamFrame(team, a, d);
            }

            Role role = RoleOf(slot);
            float depth = DepthOf[slot] + (ballDepth - 0.45f) * 0.62f + (attacking ? 0.07f : -0.05f);
            if (role == Role.Defender) depth = Clamp(depth, 0.07f, 0.6f);
            else if (role == Role.Midfielder) depth = Clamp(depth, 0.14f, 0.8f);
            else depth = Clamp(depth, 0.3f, 0.9f);

            float across = Across[slot] * (attacking ? 1.1f : 0.82f) + ballAcross * 0.3f;
            across = Clamp(across, -MatchField.HalfWidth + 2f, MatchField.HalfWidth + -2f);
            return MatchField.FromTeamFrame(team, across, depth);
        }

        /// <summary>Kickoff positions: everyone in their own half; only the kicking team inside the centre circle.</summary>
        public static Vector3 KickoffSpot(int team, int slot, bool kicking)
        {
            if (kicking && slot == KickoffTaker) return MatchField.FromTeamFrame(team, 0f, 0.4995f);
            if (kicking && slot == 10) return MatchField.FromTeamFrame(team, 5f, 0.49f);
            if (slot == 0) return MatchField.FromTeamFrame(team, 0f, 0.02f);
            float depth = Math.Min(DepthOf[slot] * 0.8f, 0.42f);
            float across = Across[slot];
            if (!kicking && RoleOf(slot) == Role.Forward)
            {
                depth = 0.47f;
                across = slot == 9 ? -11f : 11f;
            }
            return MatchField.FromTeamFrame(team, across, depth);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
