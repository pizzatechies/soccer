using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TopCorner.Core;
using TopCorner.Core.Career;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class CareerTests
    {
        [Test]
        public void SixteenUniqueClubsAndOnlyYouWearBlue()
        {
            Assert.That(Clubs.League.Length, Is.EqualTo(16));
            Assert.That(Clubs.League.Select(c => c.Short).Distinct().Count(), Is.EqualTo(16));
            foreach (Club c in Clubs.League)
            {
                Assert.That(Clubs.ById(c.Short), Is.SameAs(c));
                if (c == Clubs.Home) continue;
                int r = System.Convert.ToInt32(c.Kit.Substring(1, 2), 16), g = System.Convert.ToInt32(c.Kit.Substring(3, 2), 16), b = System.Convert.ToInt32(c.Kit.Substring(5, 2), 16);
                Assert.That(b > r + 40 && b > g + 40, Is.False, c.Name + " has a blue kit");
            }
            Assert.That(Clubs.StartingDivision(1), Does.Contain("HBC"));
            Assert.That(Clubs.Opponents.Select(c => c.Name), Does.Not.Contain("Atlas FC"));
        }

        [Test]
        public void ScheduleIsADoubleRoundRobin()
        {
            List<string> clubs = Clubs.StartingDivision(1);
            List<FixtureData> f = CareerRules.Schedule(clubs, new Rng(5));
            Assert.That(f.Count, Is.EqualTo(56));
            for (int r = 0; r < CareerRules.Rounds; r++)
            {
                var inRound = f.Where(x => x.round == r).SelectMany(x => new[] { x.home, x.away }).ToList();
                Assert.That(inRound, Is.EquivalentTo(clubs), "round " + r);
            }
            foreach (string a in clubs)
            foreach (string b in clubs)
            {
                if (a == b) continue;
                Assert.That(f.Count(x => x.home == a && x.away == b), Is.EqualTo(1), a + " v " + b);
            }
            foreach (string a in clubs)
                Assert.That(f.Count(x => x.home == a), Is.EqualTo(7));
        }

        [Test]
        public void TableSortsByPointsThenGoalDifferenceThenGoals()
        {
            var div = new DivisionData { clubs = new List<string> { "AAA", "BBB", "CCC", "DDD" } };
            div.fixtures.Add(new FixtureData { home = "AAA", away = "BBB", played = true, homeGoals = 1, awayGoals = 0 });
            div.fixtures.Add(new FixtureData { home = "CCC", away = "DDD", played = true, homeGoals = 3, awayGoals = 2 });
            div.fixtures.Add(new FixtureData { home = "BBB", away = "DDD", played = true, homeGoals = 2, awayGoals = 2 });
            div.fixtures.Add(new FixtureData { home = "AAA", away = "CCC", played = false });
            List<Standing> t = CareerRules.Table(div);
            Assert.That(t.Select(s => s.Id), Is.EqualTo(new[] { "CCC", "AAA", "DDD", "BBB" }), "DDD and BBB level on points and difference; DDD scored more");
            Assert.That(t[0].Points, Is.EqualTo(3));
            Assert.That(t[0].Played, Is.EqualTo(1));
            Assert.That(t[2].Points, Is.EqualTo(1));
            Assert.That(t[3].GoalDifference, Is.EqualTo(-1));
        }

        [Test]
        public void TiesOrderTheSameWayEveryTime()
        {
            var div = new DivisionData { clubs = new List<string> { "ZZZ", "MMM", "AAA" } };
            Assert.That(CareerRules.Table(div).Select(s => s.Id), Is.EqualTo(new[] { "AAA", "MMM", "ZZZ" }));
        }

        [Test]
        public void YourResultIsWrittenFromYourSide()
        {
            CareerData c = CareerRules.New(3);
            FixtureData f = CareerRules.UserFixture(c);
            CareerRules.RecordUser(c, 2, 1);
            bool home = f.home == "HBC";
            Assert.That(f.played, Is.True);
            Assert.That(home ? f.homeGoals : f.awayGoals, Is.EqualTo(2));
            Assert.That(home ? f.awayGoals : f.homeGoals, Is.EqualTo(1));

            // A second report for the same round is ignored.
            CareerRules.RecordUser(c, 0, 3);
            Assert.That(home ? f.homeGoals : f.awayGoals, Is.EqualTo(2));
        }

        [Test]
        public void FinishRoundPlaysEveryRemainingGameAndMovesOn()
        {
            CareerData c = CareerRules.New(9);
            List<SimJob> jobs = CareerRules.PlanRound(c, includeUser: false);
            Assert.That(jobs.Count, Is.EqualTo(3));
            Assert.That(jobs.All(j => !j.Fixture.Involves("HBC")), Is.True);
            Assert.That(CareerRules.PlanRound(c, includeUser: true).Count, Is.EqualTo(4));

            CareerRules.RecordUser(c, 1, 1);
            RoundReport r = CareerRules.FinishRound(c, CareerRules.Positions(c));
            Assert.That(r.Results.Count, Is.EqualTo(4));
            Assert.That(c.round, Is.EqualTo(1));
            foreach (DivisionData d in c.divisions)
                Assert.That(CareerRules.RoundFixtures(d, 0).All(f => f.played), Is.True);
            Assert.That(CareerRules.RoundFixtures(c.divisions[1], 1).Any(f => f.played), Is.False);
        }

        [Test]
        public void AWholeSeasonEndsWithPromotionAndRelegation()
        {
            CareerData c = CareerRules.New(11);
            for (int r = 0; r < CareerRules.Rounds; r++)
            {
                CareerRules.RecordUser(c, 3, 0); // win every game
                RoundReport report = CareerRules.FinishRound(c);
                Assert.That(report.SeasonOver, Is.EqualTo(r == CareerRules.Rounds - 1));
            }
            Assert.That(CareerRules.UserFixture(c), Is.Null);
            List<string> oldTop = new List<string>(c.divisions[0].clubs);

            SeasonSummary s = CareerRules.EndSeason(c);
            Assert.That(s.Position, Is.EqualTo(1));
            Assert.That(s.Champions && s.Promoted, Is.True);
            Assert.That(s.Coins, Is.EqualTo(400));
            Assert.That(c.userDivision, Is.EqualTo(0));
            Assert.That(c.season, Is.EqualTo(2));
            Assert.That(c.round, Is.EqualTo(0));
            Assert.That(c.promotions, Is.EqualTo(1));
            Assert.That(c.history.Count, Is.EqualTo(1));
            Assert.That(c.history[0].points, Is.EqualTo(42));
            Assert.That(s.Up, Does.Contain("HBC"));
            Assert.That(s.Down.All(oldTop.Contains), Is.True);
            Assert.That(c.divisions[0].clubs, Does.Contain("HBC"));
            Assert.That(c.divisions[0].clubs.Intersect(s.Down), Is.Empty);
            Assert.That(CareerRules.IsValid(c), Is.True);
            Assert.That(c.divisions.All(d => d.fixtures.All(f => !f.played)), Is.True);

            // Ending again before the new season is played changes nothing.
            Assert.That(CareerRules.EndSeason(c), Is.Null);
            Assert.That(c.season, Is.EqualTo(2));
        }

        [Test]
        public void LosingEveryTopFlightGameGetsYouRelegated()
        {
            CareerData c = CareerRules.New(13);
            for (int r = 0; r < CareerRules.Rounds; r++) { CareerRules.RecordUser(c, 3, 0); CareerRules.FinishRound(c); }
            CareerRules.EndSeason(c);
            for (int r = 0; r < CareerRules.Rounds; r++) { CareerRules.RecordUser(c, 0, 5); CareerRules.FinishRound(c); }
            SeasonSummary s = CareerRules.EndSeason(c);
            Assert.That(s.Position, Is.EqualTo(8));
            Assert.That(s.Relegated, Is.True);
            Assert.That(s.Coins, Is.EqualTo(75));
            Assert.That(c.userDivision, Is.EqualTo(1));
            Assert.That(CareerRules.IsValid(c), Is.True);
        }

        [Test]
        public void QuickResultsFavourTheStrongerSideAndAverageAroundOneAndAHalfGoals()
        {
            var rng = new Rng(21);
            Club strong = Clubs.ById("OBS"), weak = Clubs.ById("FRN"), even = Clubs.ById("THW");
            int strongWins = 0, weakWins = 0, goals = 0;
            const int n = 2000;
            for (int i = 0; i < n; i++)
            {
                CareerRules.QuickResult(strong, weak, rng, out int a, out int b);
                if (a > b) strongWins++;
                if (b > a) weakWins++;
                CareerRules.QuickResult(even, even, rng, out int c, out int d);
                goals += c + d;
            }
            Assert.That(strongWins, Is.GreaterThan(weakWins * 3));
            Assert.That(goals / (float)n, Is.InRange(1.2f, 2.2f));
        }

        [Test]
        public void BrokenOrEmptySavesRepairToNoCareer()
        {
            Assert.That(CareerRules.Repair(new CareerData()), Is.Null);
            CareerData c = CareerRules.New(4);
            c.divisions[1].clubs[0] = "XXX";
            Assert.That(CareerRules.Repair(c), Is.Null);
            CareerData ok = CareerRules.New(4);
            ok.history = null;
            Assert.That(CareerRules.Repair(ok), Is.SameAs(ok));
            Assert.That(ok.history, Is.Not.Null);
            CareerData badRound = CareerRules.New(4);
            badRound.round = 99;
            Assert.That(CareerRules.IsValid(badRound), Is.False);

            var save = new SaveData { career = new CareerData() };
            save.Sanitize();
            Assert.That(save.career, Is.Null);
        }

        [Test]
        public void TheEngineFinishesALeagueGame()
        {
            CareerSim.Play(Clubs.ById("ASH"), Clubs.ById("LNH"), 77, out int h, out int a);
            Assert.That(h, Is.InRange(0, 12));
            Assert.That(a, Is.InRange(0, 12));
            CareerSim.Play(Clubs.ById("ASH"), Clubs.ById("LNH"), 77, out int h2, out int a2);
            Assert.That((h2, a2), Is.EqualTo((h, a)), "same seed, same score");
        }
    }
}
