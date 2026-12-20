using System;
using System.Collections.Generic;

namespace TopCorner.Core
{
    /// <summary>Everything kept between sessions. Public fields so Unity's JsonUtility can store it.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int best;
        public int coins;
        public int level = 1;
        public int xp;
        public int totalGoals;
        public int runs;
        public int challengeDay;
        public int challengeProgress;
        public bool challengeDone;
        public bool tutorialDone;
        public bool muted;
        public List<string> owned = new List<string> { BallCatalog.DefaultId };
        public string equipped = BallCatalog.DefaultId;
        /// <summary>The league career. JsonUtility writes an empty one when there is none; Sanitize turns that back into null.</summary>
        public Career.CareerData career;
        /// <summary>Where to download a team file from; empty for none.</summary>
        public string teamDataUrl = "";
        /// <summary>When the team file was last checked, in UTC ticks.</summary>
        public long teamDataChecked;
        /// <summary>When this save was last written, in UTC ticks. Cloud sync keeps the newer save.</summary>
        public long updatedAt;
        /// <summary>Skill rating for PLAY ONLINE, Elo style. Starts at 1000.</summary>
        public int onlineRating = Online.SkillRating.Start;
        /// <summary>Rated online matches finished (or abandoned).</summary>
        public int onlineGames;
        /// <summary>The opponent's rating while a rated match is in progress, else 0. A match that never finishes counts as a loss.</summary>
        public int pendingRatingOpponent;
        /// <summary>The Relay region for online matches, or empty for AUTO (the closest).</summary>
        public string onlineRegion = "";
        /// <summary>Player ids blocked in PLAY ONLINE.</summary>
        public List<string> blockedPlayers = new List<string>();

        public bool Owns(string id)
        {
            return owned != null && owned.Contains(id);
        }

        /// <summary>Repairs anything a corrupt, edited or older save could hold.</summary>
        public void Sanitize()
        {
            version = CurrentVersion;
            best = Math.Max(0, best);
            coins = Math.Max(0, coins);
            level = Math.Max(1, level);
            xp = Math.Max(0, xp);
            totalGoals = Math.Max(0, totalGoals);
            runs = Math.Max(0, runs);
            challengeProgress = Math.Max(0, challengeProgress);

            var clean = new List<string> { BallCatalog.DefaultId };
            if (owned != null)
            {
                foreach (string id in owned)
                    if (id != null && BallCatalog.Exists(id) && !clean.Contains(id)) clean.Add(id);
            }
            owned = clean;
            if (equipped == null || !owned.Contains(equipped)) equipped = BallCatalog.DefaultId;
            career = Career.CareerRules.Repair(career);
            if (teamDataUrl == null || teamDataUrl.Length > 2048) teamDataUrl = "";
            if (teamDataChecked < 0) teamDataChecked = 0;
            onlineRating = onlineRating <= 0 ? Online.SkillRating.Start : Online.SkillRating.Clamp(onlineRating);
            onlineGames = Math.Max(0, onlineGames);
            pendingRatingOpponent = pendingRatingOpponent <= 0 ? 0 : Online.SkillRating.Clamp(pendingRatingOpponent);
            onlineRegion = Online.Regions.Clean(onlineRegion);
            blockedPlayers = Online.PlayerBlocks.Repair(blockedPlayers);
        }
    }
}
