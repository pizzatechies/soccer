using System.Globalization;

namespace TopCorner.Core
{
    public enum ChallengeKind
    {
        TopCorners,
        Targets,
        Curlers,
        Goals,
        Multiplier,
        Score,
    }

    /// <summary>Today's goal: reach Goal of Kind within a single run.</summary>
    public struct Challenge
    {
        public ChallengeKind Kind;
        public int Goal;
        public int Reward;
        public string Text;
    }

    /// <summary>One challenge per calendar day, the same for everyone on that day.</summary>
    public static class DailyChallenge
    {
        public const int Reward = 100;

        public static int DayKey(int year, int month, int day)
        {
            return year * 10000 + month * 100 + day;
        }

        public static Challenge ForDay(int dayKey)
        {
            var rng = new Rng(unchecked((uint)dayKey * 2654435761u) ^ 0x5BD1E995u);
            rng.NextUInt();
            var kind = (ChallengeKind)rng.Range(0, 6);
            int goal;
            string text;
            switch (kind)
            {
                case ChallengeKind.TopCorners:
                    goal = rng.Range(2, 4);
                    text = "Score " + goal + " top-corner goals in one run";
                    break;
                case ChallengeKind.Targets:
                    goal = rng.Range(2, 4);
                    text = "Hit " + goal + " targets in one run";
                    break;
                case ChallengeKind.Curlers:
                    goal = rng.Range(3, 5);
                    text = "Score " + goal + " curled goals in one run";
                    break;
                case ChallengeKind.Goals:
                    goal = rng.Range(8, 13);
                    text = "Score " + goal + " goals in one run";
                    break;
                case ChallengeKind.Multiplier:
                    goal = rng.Range(3, 5);
                    text = "Reach a x" + goal + " multiplier in one run";
                    break;
                default:
                    goal = 2000 + 500 * rng.Range(0, 5);
                    text = "Score " + goal.ToString("N0", CultureInfo.InvariantCulture) + " points in one run";
                    break;
            }
            return new Challenge { Kind = kind, Goal = goal, Reward = Reward, Text = text };
        }

        public static int Measure(Challenge c, RunState run)
        {
            if (run == null) return 0;
            switch (c.Kind)
            {
                case ChallengeKind.TopCorners: return run.TopCorners;
                case ChallengeKind.Targets: return run.TargetsHit;
                case ChallengeKind.Curlers: return run.Curlers;
                case ChallengeKind.Goals: return run.Goals;
                case ChallengeKind.Multiplier: return run.MaxMultiplier;
                default: return run.Score;
            }
        }
    }
}
