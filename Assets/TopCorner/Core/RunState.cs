using System;
using System.Collections.Generic;

namespace TopCorner.Core
{
    public enum Bonus
    {
        TopCorner,
        Target,
        Curl,
        PostIn,
        Rocket,
    }

    /// <summary>What one goal was worth.</summary>
    public struct GoalResult
    {
        public int Points;
        public int Multiplier;
        public List<Bonus> Bonuses;
        public bool LifeRestored;
    }

    /// <summary>One run: score, streak and multiplier, lives, and the tallies daily challenges measure.</summary>
    public sealed class RunState
    {
        public const int MaxLives = 3;
        public const int GoalPoints = 100;
        /// <summary>Every this many goals in a row gives a life back.</summary>
        public const int LifeEvery = 5;
        public const float TopCornerX = 2.6f;
        public const float TopCornerY = 1.65f;
        public const float CurlBendMin = 1.0f;
        public const float RocketSpeed = 27f;

        public int Score;
        public int Goals;
        public int Streak;
        public int BestStreak;
        public int Lives = MaxLives;
        public int Kicks;
        public int TopCorners;
        public int TargetsHit;
        public int Curlers;
        public int PostIns;
        public int Rockets;
        public int MaxMultiplier = 1;

        public int Multiplier => MultiplierFor(Streak);
        public bool OnFire => Multiplier >= 3;
        public bool IsOver => Lives <= 0;

        /// <summary>x1, then x2 at 2 in a row, x3 at 4, x4 at 6, x5 at 8.</summary>
        public static int MultiplierFor(int streak)
        {
            if (streak >= 8) return 5;
            if (streak >= 6) return 4;
            if (streak >= 4) return 3;
            if (streak >= 2) return 2;
            return 1;
        }

        public static int BonusPoints(Bonus b)
        {
            switch (b)
            {
                case Bonus.TopCorner: return 100;
                case Bonus.Target: return 150;
                case Bonus.Curl: return 50;
                case Bonus.PostIn: return 75;
                case Bonus.Rocket: return 50;
                default: return 0;
            }
        }

        public static List<Bonus> BonusesFor(ShotReport r)
        {
            var list = new List<Bonus>();
            if (r == null) return list;
            if (Math.Abs(r.Crossing.X) >= TopCornerX && r.Crossing.Y >= TopCornerY) list.Add(Bonus.TopCorner);
            if (r.TargetHit >= 0) list.Add(Bonus.Target);
            if (r.CurlBend >= CurlBendMin) list.Add(Bonus.Curl);
            if (r.TouchedPost) list.Add(Bonus.PostIn);
            if (r.SpeedAtLine >= RocketSpeed) list.Add(Bonus.Rocket);
            return list;
        }

        public GoalResult RegisterGoal(ShotReport r)
        {
            Kicks++;
            Goals++;
            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);

            List<Bonus> bonuses = BonusesFor(r);
            int basePoints = GoalPoints;
            foreach (Bonus b in bonuses)
            {
                basePoints += BonusPoints(b);
                if (b == Bonus.TopCorner) TopCorners++;
                else if (b == Bonus.Target) TargetsHit++;
                else if (b == Bonus.Curl) Curlers++;
                else if (b == Bonus.PostIn) PostIns++;
                else if (b == Bonus.Rocket) Rockets++;
            }

            int multiplier = MultiplierFor(Streak);
            MaxMultiplier = Math.Max(MaxMultiplier, multiplier);
            int points = basePoints * multiplier;
            Score += points;

            bool restored = false;
            if (Streak % LifeEvery == 0 && Lives < MaxLives)
            {
                Lives++;
                restored = true;
            }

            return new GoalResult { Points = points, Multiplier = multiplier, Bonuses = bonuses, LifeRestored = restored };
        }

        public void RegisterMiss()
        {
            if (IsOver) return;
            Kicks++;
            Streak = 0;
            Lives--;
        }
    }
}
