using System;
using System.Collections.Generic;
using TopCorner.Core.Match;

namespace TopCorner.Core.Career
{
    /// <summary>A row of the league table.</summary>
    public sealed class Standing
    {
        public string Id;
        public int Played, Won, Drawn, Lost, GoalsFor, GoalsAgainst;
        public int GoalDifference => GoalsFor - GoalsAgainst;
        public int Points => Won * 3 + Drawn;
    }

    /// <summary>A game the engine should play in the background, and where its result goes.</summary>
    public sealed class SimJob
    {
        public FixtureData Fixture;
        public Club Home;
        public Club Away;
        public uint Seed;
        /// <summary>Your squad's skills when your own game is simulated (null for AI clubs).</summary>
        public float[] HomeSkills;
        public float[] AwaySkills;
    }

    /// <summary>What a round changed, for the results screen.</summary>
    public sealed class RoundReport
    {
        public int Round;
        public List<FixtureData> Results = new List<FixtureData>();
        public Dictionary<string, int> PositionsBefore = new Dictionary<string, int>();
        public bool SeasonOver;
    }

    /// <summary>How a season ended for you, and what changed for the next one.</summary>
    public sealed class SeasonSummary
    {
        public int Season;
        public int Division;
        public int Position;
        public bool Champions;
        public bool Promoted;
        public bool Relegated;
        public int Coins;
        public List<Standing> FinalTable;
        public List<string> Up = new List<string>();
        public List<string> Down = new List<string>();
    }

    /// <summary>
    /// The league: fixtures, the table, results, and promotion and relegation between two divisions of
    /// eight. Everything is plain data, so a career can be saved after every round.
    /// </summary>
    public static class CareerRules
    {
        public const int Rounds = 2 * (Clubs.DivisionSize - 1);
        public const int PromotionPlaces = 2;
        public static readonly int[] PositionCoins = { 400, 250, 180, 140, 110, 90, 70, 50 };
        public const float TopDivisionBonus = 1.5f;

        public static string UserId => Clubs.Home.Short;

        public static string DivisionName(int division) => division == 0 ? "DIVISION ONE" : "DIVISION TWO";

        // ------------------------------------------------------------------ setup

        public static CareerData New(uint seed)
        {
            var c = new CareerData { seed = seed == 0 ? 1u : seed, season = 1, round = 0, userDivision = 1 };
            for (int d = 0; d < 2; d++)
            {
                var div = new DivisionData { clubs = Clubs.StartingDivision(d) };
                div.fixtures = Schedule(div.clubs, new Rng(SeedFor(c, d)));
                c.divisions.Add(div);
            }
            Transfers.NewSquad(c, new Rng(SeedFor(c, 3)));
            Transfers.EnsureMarket(c);
            return c;
        }

        static uint SeedFor(CareerData c, int salt)
        {
            uint s = c.seed * 2654435761u + (uint)c.season * 40503u + (uint)salt * 9176u + (uint)c.round * 131u;
            return s == 0 ? 1u : s;
        }

        /// <summary>
        /// A double round robin: every club plays every other twice, once at home and once away, and
        /// plays exactly once in each of the 14 rounds. The order of clubs is shuffled by the seed.
        /// </summary>
        public static List<FixtureData> Schedule(IList<string> clubs, Rng rng)
        {
            int n = clubs.Count;
            if (n < 2 || n % 2 != 0) throw new ArgumentException("A division needs an even number of clubs.");
            var order = new List<string>(clubs);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            var first = new List<FixtureData>();
            int half = n - 1;
            for (int r = 0; r < half; r++)
            {
                for (int i = 0; i < n / 2; i++)
                {
                    string a = order[i], b = order[n - 1 - i];
                    bool swap = i == 0 ? r % 2 == 1 : i % 2 == 1;
                    first.Add(new FixtureData { round = r, home = swap ? b : a, away = swap ? a : b });
                }
                // Circle method: keep the first club still and rotate the rest one place.
                string last = order[n - 1];
                order.RemoveAt(n - 1);
                order.Insert(1, last);
            }
            var all = new List<FixtureData>(first);
            foreach (FixtureData f in first) all.Add(new FixtureData { round = f.round + half, home = f.away, away = f.home });
            return all;
        }

        // ------------------------------------------------------------------ table

        public static List<Standing> Table(DivisionData div)
        {
            var rows = new Dictionary<string, Standing>();
            foreach (string id in div.clubs) rows[id] = new Standing { Id = id };
            foreach (FixtureData f in div.fixtures)
            {
                if (!f.played || !rows.TryGetValue(f.home, out Standing h) || !rows.TryGetValue(f.away, out Standing a)) continue;
                h.Played++;
                a.Played++;
                h.GoalsFor += f.homeGoals;
                h.GoalsAgainst += f.awayGoals;
                a.GoalsFor += f.awayGoals;
                a.GoalsAgainst += f.homeGoals;
                if (f.homeGoals > f.awayGoals) { h.Won++; a.Lost++; }
                else if (f.homeGoals < f.awayGoals) { a.Won++; h.Lost++; }
                else { h.Drawn++; a.Drawn++; }
            }
            var list = new List<Standing>(rows.Values);
            list.Sort(Compare);
            return list;
        }

        static int Compare(Standing x, Standing y)
        {
            if (x.Points != y.Points) return y.Points.CompareTo(x.Points);
            if (x.GoalDifference != y.GoalDifference) return y.GoalDifference.CompareTo(x.GoalDifference);
            if (x.GoalsFor != y.GoalsFor) return y.GoalsFor.CompareTo(x.GoalsFor);
            return string.CompareOrdinal(x.Id, y.Id);
        }

        /// <summary>1-based table position of a club, or 0 if it isn't in the division.</summary>
        public static int PositionOf(DivisionData div, string id)
        {
            List<Standing> t = Table(div);
            for (int i = 0; i < t.Count; i++)
                if (t[i].Id == id) return i + 1;
            return 0;
        }

        // ------------------------------------------------------------------ rounds

        public static bool SeasonOver(CareerData c) => c.round >= Rounds;

        public static DivisionData UserDivision(CareerData c) => c.divisions[c.userDivision];

        /// <summary>Your game this round, or null when the season is over.</summary>
        public static FixtureData UserFixture(CareerData c)
        {
            if (SeasonOver(c)) return null;
            foreach (FixtureData f in UserDivision(c).fixtures)
                if (f.round == c.round && f.Involves(UserId)) return f;
            return null;
        }

        public static List<FixtureData> RoundFixtures(DivisionData div, int round)
        {
            var list = new List<FixtureData>();
            foreach (FixtureData f in div.fixtures)
                if (f.round == round) list.Add(f);
            return list;
        }

        /// <summary>
        /// The other games in your division this round, for the match engine to play. Include your own
        /// game when you'd rather simulate it.
        /// </summary>
        public static List<SimJob> PlanRound(CareerData c, bool includeUser)
        {
            var jobs = new List<SimJob>();
            if (SeasonOver(c)) return jobs;
            int k = 0;
            foreach (FixtureData f in RoundFixtures(UserDivision(c), c.round))
            {
                k++;
                if (f.played || (!includeUser && f.Involves(UserId))) continue;
                jobs.Add(new SimJob
                {
                    Fixture = f, Home = Clubs.ById(f.home), Away = Clubs.ById(f.away), Seed = SeedFor(c, 100 + k),
                    HomeSkills = f.home == UserId ? Transfers.Skills(c) : null,
                    AwaySkills = f.away == UserId ? Transfers.Skills(c) : null,
                });
            }
            return jobs;
        }

        /// <summary>Writes your result into this round's fixture, from your side (goals for, goals against).</summary>
        public static void RecordUser(CareerData c, int goalsFor, int goalsAgainst)
        {
            FixtureData f = UserFixture(c);
            if (f == null || f.played) return;
            bool home = f.home == UserId;
            Record(f, home ? goalsFor : goalsAgainst, home ? goalsAgainst : goalsFor);
        }

        public static void Record(FixtureData f, int homeGoals, int awayGoals)
        {
            f.played = true;
            f.homeGoals = Math.Max(0, homeGoals);
            f.awayGoals = Math.Max(0, awayGoals);
        }

        /// <summary>
        /// Closes the round: games still unplayed (all of the other division's, and any engine game that
        /// didn't report) get a quick result from the clubs' ratings, then the round moves on.
        /// </summary>
        public static RoundReport FinishRound(CareerData c, Dictionary<string, int> positionsBefore = null)
        {
            var report = new RoundReport { Round = c.round };
            if (SeasonOver(c))
            {
                report.SeasonOver = true;
                return report;
            }
            if (positionsBefore != null) report.PositionsBefore = positionsBefore;
            var rng = new Rng(SeedFor(c, 7));
            for (int d = 0; d < c.divisions.Count; d++)
            {
                foreach (FixtureData f in RoundFixtures(c.divisions[d], c.round))
                {
                    if (!f.played)
                    {
                        QuickResult(Clubs.ById(f.home), Clubs.ById(f.away), rng, out int hg, out int ag);
                        Record(f, hg, ag);
                    }
                    if (d == c.userDivision) report.Results.Add(f);
                }
            }
            c.round++;
            report.SeasonOver = SeasonOver(c);
            return report;
        }

        /// <summary>Every club's position in your division right now, for movement arrows.</summary>
        public static Dictionary<string, int> Positions(CareerData c)
        {
            var map = new Dictionary<string, int>();
            List<Standing> t = Table(UserDivision(c));
            for (int i = 0; i < t.Count; i++) map[t[i].Id] = i + 1;
            return map;
        }

        /// <summary>A believable score from two ratings: goals drawn from a Poisson spread, about 1.5 a game between equals.</summary>
        public static void QuickResult(Club home, Club away, Rng rng, out int homeGoals, out int awayGoals)
        {
            float rh = home?.Rating ?? 0.75f, ra = away?.Rating ?? 0.75f;
            homeGoals = Poisson(Lambda(rh, ra) + 0.08f, rng);
            awayGoals = Poisson(Lambda(ra, rh), rng);
        }

        static float Lambda(float attack, float defence)
        {
            float l = 0.72f * (float)Math.Exp(2.4 * (attack - defence));
            return Math.Max(0.15f, Math.Min(3.5f, l));
        }

        static int Poisson(float lambda, Rng rng)
        {
            double limit = Math.Exp(-lambda);
            double p = 1.0;
            int k = 0;
            do
            {
                k++;
                p *= rng.NextFloat();
            } while (p > limit && k < 12);
            return k - 1;
        }

        // ------------------------------------------------------------------ season end

        public static int SeasonCoins(int position, int division)
        {
            if (position < 1 || position > PositionCoins.Length) return 0;
            float coins = PositionCoins[position - 1] * (division == 0 ? TopDivisionBonus : 1f);
            return (int)Math.Round(coins);
        }

        /// <summary>
        /// Ends a finished season: records your finish, swaps the bottom two of Division One with the
        /// top two of Division Two, and draws up next season's fixtures. Does nothing mid-season.
        /// </summary>
        public static SeasonSummary EndSeason(CareerData c)
        {
            if (!SeasonOver(c)) return null;
            List<Standing> top = Table(c.divisions[0]);
            List<Standing> bottom = Table(c.divisions[1]);
            List<Standing> mine = c.userDivision == 0 ? top : bottom;
            int pos = 0;
            Standing me = null;
            for (int i = 0; i < mine.Count; i++)
                if (mine[i].Id == UserId) { pos = i + 1; me = mine[i]; }

            var s = new SeasonSummary
            {
                Season = c.season, Division = c.userDivision, Position = pos, FinalTable = mine,
                Champions = pos == 1,
                Promoted = c.userDivision == 1 && pos >= 1 && pos <= PromotionPlaces,
                Relegated = c.userDivision == 0 && pos > Clubs.DivisionSize - PromotionPlaces,
                Coins = SeasonCoins(pos, c.userDivision),
            };
            if (me != null)
            {
                c.history.Add(new SeasonRecord
                {
                    season = c.season, division = c.userDivision, position = pos, points = me.Points,
                    won = me.Won, drawn = me.Drawn, lost = me.Lost, goalsFor = me.GoalsFor, goalsAgainst = me.GoalsAgainst,
                });
            }
            if (s.Champions && c.userDivision == 0) c.titles++;
            if (s.Promoted) c.promotions++;

            for (int i = 0; i < PromotionPlaces; i++)
            {
                s.Up.Add(bottom[i].Id);
                s.Down.Add(top[top.Count - 1 - i].Id);
            }
            var newTop = new List<string>();
            foreach (Standing st in top)
                if (!s.Down.Contains(st.Id)) newTop.Add(st.Id);
            newTop.AddRange(s.Up);
            var newBottom = new List<string>(s.Down);
            foreach (Standing st in bottom)
                if (!s.Up.Contains(st.Id)) newBottom.Add(st.Id);

            c.season++;
            c.round = 0;
            c.divisions[0] = new DivisionData { clubs = newTop };
            c.divisions[1] = new DivisionData { clubs = newBottom };
            for (int d = 0; d < 2; d++) c.divisions[d].fixtures = Schedule(c.divisions[d].clubs, new Rng(SeedFor(c, d)));
            c.userDivision = newTop.Contains(UserId) ? 0 : 1;
            Transfers.AgeSquad(c, new Rng(SeedFor(c, 5)));
            Transfers.EnsureMarket(c);
            return s;
        }

        // ------------------------------------------------------------------ validation

        /// <summary>True when the data is a whole, consistent career that can be played on.</summary>
        public static bool IsValid(CareerData c)
        {
            if (c == null || c.divisions == null || c.divisions.Count != 2) return false;
            if (c.season < 1 || c.round < 0 || c.round > Rounds || c.userDivision < 0 || c.userDivision > 1) return false;
            var seen = new HashSet<string>();
            for (int d = 0; d < 2; d++)
            {
                DivisionData div = c.divisions[d];
                if (div == null || div.clubs == null || div.fixtures == null) return false;
                if (div.clubs.Count != Clubs.DivisionSize) return false;
                foreach (string id in div.clubs)
                    if (Clubs.ById(id) == null || !seen.Add(id)) return false;
                if (div.fixtures.Count != Rounds * Clubs.DivisionSize / 2) return false;
                foreach (FixtureData f in div.fixtures)
                {
                    if (f == null || f.round < 0 || f.round >= Rounds) return false;
                    if (!div.clubs.Contains(f.home) || !div.clubs.Contains(f.away) || f.home == f.away) return false;
                    if (f.homeGoals < 0 || f.awayGoals < 0) return false;
                }
            }
            return c.divisions[c.userDivision].clubs.Contains(UserId);
        }

        /// <summary>Fills in lists an older save left out. Returns the career, or null if it can't be played on.</summary>
        public static CareerData Repair(CareerData c)
        {
            if (c == null) return null;
            if (c.history == null) c.history = new List<SeasonRecord>();
            c.titles = Math.Max(0, c.titles);
            c.promotions = Math.Max(0, c.promotions);
            if (c.seed == 0) c.seed = 1;
            if (!IsValid(c)) return null;
            Transfers.Repair(c);
            return c;
        }
    }
}
