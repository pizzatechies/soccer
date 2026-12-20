using System.Numerics;

namespace TopCorner.Core.Match
{
    public enum MatchEventKind
    {
        Whistle,
        KickOff,
        Pass,
        Shot,
        Clearance,
        Header,
        Tackle,
        Foul,
        Save,
        Catch,
        Post,
        Net,
        Bounce,
        Goal,
        ThrowIn,
        Corner,
        GoalKick,
        FreeKick,
        Penalty,
        HalfTime,
        FullTime,
        SetPieceSwipe,
        Possession,
    }

    /// <summary>Something that happened this step, for sound, popups and the crowd. Team and Player are -1 when not relevant.</summary>
    public struct MatchEvent
    {
        public MatchEventKind Kind;
        public int Team;
        public int Player;
        public Vector3 Pos;
        public float Value;

        public MatchEvent(MatchEventKind kind, int team, int player, Vector3 pos, float value = 0f)
        {
            Kind = kind;
            Team = team;
            Player = player;
            Pos = pos;
            Value = value;
        }
    }
}
