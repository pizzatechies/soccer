using System;

namespace TopCorner.Core.Match
{
    /// <summary>Coins paid at full time: a win, draw or loss, plus a bonus for each goal you scored.</summary>
    public static class MatchRewards
    {
        public const int Win = 60;
        public const int Draw = 30;
        public const int Loss = 10;
        public const int PerGoal = 10;

        public static int Coins(int goalsFor, int goalsAgainst)
        {
            int result = goalsFor > goalsAgainst ? Win : goalsFor == goalsAgainst ? Draw : Loss;
            return result + PerGoal * Math.Max(0, goalsFor);
        }
    }
}
