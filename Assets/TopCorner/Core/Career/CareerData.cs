using System;
using System.Collections.Generic;

namespace TopCorner.Core.Career
{
    /// <summary>One league game. Goals are only meaningful once played.</summary>
    [Serializable]
    public sealed class FixtureData
    {
        public int round;
        public string home;
        public string away;
        public bool played;
        public int homeGoals;
        public int awayGoals;

        public bool Involves(string id) => home == id || away == id;
        public string OpponentOf(string id) => home == id ? away : away == id ? home : null;
    }

    /// <summary>A division's eight clubs and this season's fixtures.</summary>
    [Serializable]
    public sealed class DivisionData
    {
        public List<string> clubs = new List<string>();
        public List<FixtureData> fixtures = new List<FixtureData>();
    }

    /// <summary>How one finished season went for you.</summary>
    [Serializable]
    public sealed class SeasonRecord
    {
        public int season;
        public int division;
        public int position;
        public int points;
        public int won;
        public int drawn;
        public int lost;
        public int goalsFor;
        public int goalsAgainst;
    }

    /// <summary>
    /// The whole career, kept inside the save: both divisions, the round you're on, and past seasons.
    /// Division 0 is Division One (top), 1 is Division Two. Use <see cref="CareerRules"/> to change it.
    /// </summary>
    [Serializable]
    public sealed class CareerData
    {
        public int season = 1;
        /// <summary>The next round to play, 0 to 13. 14 means the season is over and waiting to be closed.</summary>
        public int round;
        public int userDivision = 1;
        public uint seed = 1;
        public List<DivisionData> divisions = new List<DivisionData>();
        public List<SeasonRecord> history = new List<SeasonRecord>();
        public int titles;
        public int promotions;

        // Your squad and the transfer market (see Transfers).
        public List<PlayerData> squad = new List<PlayerData>();
        public List<int> starters = new List<int>();
        public List<PlayerData> market = new List<PlayerData>();
        public int marketStamp;
        public int nextPlayerId = 1;
    }
}
