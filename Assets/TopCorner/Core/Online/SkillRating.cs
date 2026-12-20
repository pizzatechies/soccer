using System;

namespace TopCorner.Core.Online
{
    /// <summary>
    /// The PLAY ONLINE skill rating: Elo, starting at 1000. Beating someone rated higher earns more than beating
    /// someone rated lower. New players move faster until they've settled. Friend matches don't count.
    /// </summary>
    public static class SkillRating
    {
        public const int Start = 1000;
        public const int Min = 100;
        public const int Max = 3000;
        /// <summary>Rated matches before a player counts as settled.</summary>
        public const int Placement = 10;
        public const int PlacementK = 40;
        public const int SettledK = 24;

        public static int Clamp(int r) => Math.Clamp(r, Min, Max);

        /// <summary>The chance, 0 to 1, that a player rated me beats a player rated them.</summary>
        public static float Expected(int me, int them) => 1f / (1f + MathF.Pow(10f, (them - me) / 400f));

        /// <summary>The rating change for a result: score 1 for a win, 0.5 a draw, 0 a loss.</summary>
        public static int Change(int me, int them, float score, int gamesPlayed)
        {
            int k = gamesPlayed < Placement ? PlacementK : SettledK;
            int delta = (int)MathF.Round(k * (score - Expected(me, them)));
            return Clamp(me + delta) - me;
        }

        public static float Score(int goalsFor, int goalsAgainst) => goalsFor > goalsAgainst ? 1f : goalsFor == goalsAgainst ? 0.5f : 0f;

        /// <summary>
        /// How far from your rating an opponent may be, after searching this long. It starts close and widens,
        /// so a quiet time of day still finds a game. int.MaxValue means anyone.
        /// </summary>
        public static int Window(float secondsSearching)
        {
            if (secondsSearching < 15f) return 100;
            if (secondsSearching < 30f) return 200;
            if (secondsSearching < 60f) return 400;
            return int.MaxValue;
        }

        /// <summary>Whether a player rated them is close enough to a player rated me, within the window.</summary>
        public static bool InWindow(int me, int them, int window) => window == int.MaxValue || Math.Abs(me - them) <= window;

        /// <summary>
        /// Starts a rated match: it counts as a loss until it's settled, so closing the app mid-match doesn't dodge one.
        /// Settles any match still pending first.
        /// </summary>
        public static void Begin(SaveData save, int opponent)
        {
            SettlePending(save);
            save.pendingRatingOpponent = Clamp(opponent);
        }

        /// <summary>Settles the rated match in progress with this score. Returns the rating change, or 0 when none was in progress.</summary>
        public static int Settle(SaveData save, float score)
        {
            if (save.pendingRatingOpponent <= 0) return 0;
            int delta = Change(save.onlineRating, save.pendingRatingOpponent, score, save.onlineGames);
            save.onlineRating += delta;
            save.onlineGames++;
            save.pendingRatingOpponent = 0;
            return delta;
        }

        /// <summary>A rated match left unfinished (the app was closed, the connection lost, or you left) counts as a loss.</summary>
        public static int SettlePending(SaveData save) => Settle(save, 0f);
    }
}
