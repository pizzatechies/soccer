using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public enum MatchPhase { KickOff, Live, Restart, Goal, HalfTime, FullTime, SwipeSetPiece }

    public enum RestartKind { KickOff, ThrowIn, Corner, GoalKick, FreeKick, Penalty, KeeperBall }

    public enum SetPieceOutcome { Goal, Saved, Missed }

    public sealed class MatchConfig
    {
        public Club Home = Clubs.Home;
        public Club Away = Clubs.Opponents[1];
        /// <summary>Seconds of simulation per half; shown as 45 minutes.</summary>
        public float HalfLength = 180f;
        /// <summary>False lets the AI play your team too (soak tests, attract mode).</summary>
        public bool UserControlled = true;
        /// <summary>A second person plays the away team (an online match). Their input goes in Step's second argument.</summary>
        public bool AwayHuman;
        /// <summary>True: Goal, HalfTime and SwipeSetPiece wait for the Continue/Resolve calls. False: they move on by themselves.</summary>
        public bool HoldPauses;
        /// <summary>Your direct free kicks in range and your penalties are taken with the swipe.</summary>
        public bool SwipeSetPieces = true;
        /// <summary>Optional per-player skills by formation slot (0 keeper, 1-4 defence, 5-8 midfield, 9-10 attack), on the 0..1 rating scale.</summary>
        public float[] HomeSkills;
        public float[] AwaySkills;
    }

    /// <summary>One step of your controls. Move is a ground direction in world space, length 0..1.</summary>
    public struct MatchInput
    {
        public Vector3 Move;
        public bool Sprint;
        /// <summary>Pressed this step.</summary>
        public bool Pass;
        public bool Through;
        public bool Tackle;
        public bool Switch;
        /// <summary>Held: charging a shot; letting go shoots.</summary>
        public bool ShootHeld;
        /// <summary>Held: your player chases the ball carrier.</summary>
        public bool PressHeld;
    }

    public struct RestartInfo
    {
        public RestartKind Kind;
        public int Team;
        public Vector3 Spot;
        public int Taker;
    }

    /// <summary>A free kick or penalty you take with the swipe. BallPos is in the frame of the goal at z=0.</summary>
    public struct SetPiece
    {
        public RestartKind Kind;
        public Vector3 BallPos;
        public int WallCount;
        public int Taker;
    }

    public struct GoalRecord
    {
        public int Team;
        public int Minute;
        public int Number;
    }

    public sealed class MatchStats
    {
        public readonly int[] Shots = new int[2];
        public readonly int[] OnTarget = new int[2];
        public readonly int[] Fouls = new int[2];
        public readonly int[] Corners = new int[2];
        /// <summary>Seconds in possession.</summary>
        public readonly float[] Possession = new float[2];
        public readonly List<GoalRecord> Goals = new List<GoalRecord>();

        public int PossessionPercent(int team)
        {
            float total = Possession[0] + Possession[1];
            return total <= 0f ? 50 : (int)System.Math.Round(Possession[team] / total * 100f);
        }
    }
}
