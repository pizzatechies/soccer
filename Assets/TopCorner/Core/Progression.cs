using System;

namespace TopCorner.Core
{
    /// <summary>What a finished run paid out, with the before and after the game-over screen animates.</summary>
    public struct RunRewards
    {
        public int Coins;
        public int Xp;
        public int StartLevel;
        public int StartXp;
        public int LevelsGained;
        public int LevelCoins;
        public bool NewBest;
        public int PreviousBest;
        public bool ChallengeCompleted;
        public int ChallengeCoins;
    }

    /// <summary>Coins, experience and levels, and banking a finished run into the save.</summary>
    public static class Progression
    {
        public static int CoinsForScore(int score)
        {
            return Math.Max(0, score) / 50;
        }

        public static int XpForRun(RunState run)
        {
            return run == null ? 0 : Math.Max(0, run.Score) / 10 + run.Goals * 5;
        }

        /// <summary>Experience needed to go from this level to the next.</summary>
        public static int XpToNext(int level)
        {
            return 150 + 75 * (Math.Max(1, level) - 1);
        }

        /// <summary>Coins for reaching this level.</summary>
        public static int LevelReward(int level)
        {
            return 50 * level;
        }

        /// <summary>Starts a fresh challenge when the calendar day has changed.</summary>
        public static void RollDay(SaveData d, int dayKey)
        {
            if (d.challengeDay == dayKey) return;
            d.challengeDay = dayKey;
            d.challengeProgress = 0;
            d.challengeDone = false;
        }

        public static RunRewards Apply(SaveData d, RunState run, Challenge today, int dayKey)
        {
            d.Sanitize();
            var r = new RunRewards { PreviousBest = d.best, StartLevel = d.level, StartXp = d.xp };

            if (run.Score > d.best)
            {
                r.NewBest = true;
                d.best = run.Score;
            }

            r.Coins = CoinsForScore(run.Score);
            d.coins += r.Coins;

            r.Xp = XpForRun(run);
            d.xp += r.Xp;
            while (d.xp >= XpToNext(d.level))
            {
                d.xp -= XpToNext(d.level);
                d.level++;
                r.LevelsGained++;
                r.LevelCoins += LevelReward(d.level);
            }
            d.coins += r.LevelCoins;

            d.totalGoals += run.Goals;
            d.runs++;

            RollDay(d, dayKey);
            if (!d.challengeDone)
            {
                int progress = DailyChallenge.Measure(today, run);
                d.challengeProgress = Math.Max(d.challengeProgress, progress);
                if (progress >= today.Goal)
                {
                    d.challengeDone = true;
                    r.ChallengeCompleted = true;
                    r.ChallengeCoins = today.Reward;
                    d.coins += today.Reward;
                }
            }

            return r;
        }
    }
}
