using System.Linq;
using NUnit.Framework;
using TopCorner.Core;
using TopCorner.Core.Career;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class TransferTests
    {
        static int Count(CareerData c, Position p) => c.squad.Count(x => x.Pos == p);

        [Test]
        public void ANewCareerHasA16PlayerSquadAndAValidEleven()
        {
            CareerData c = CareerRules.New(5);
            Assert.That(c.squad.Count, Is.EqualTo(16));
            Assert.That(Count(c, Position.GK), Is.EqualTo(2));
            Assert.That(Transfers.LineupValid(c), Is.True);
            PlayerData[] xi = Transfers.Lineup(c);
            Assert.That(xi[0].Pos, Is.EqualTo(Position.GK));
            Assert.That(xi.Skip(1).Take(4).All(p => p.Pos == Position.DEF), Is.True);
            Assert.That(xi.Skip(5).Take(4).All(p => p.Pos == Position.MID), Is.True);
            Assert.That(xi.Skip(9).All(p => p.Pos == Position.FWD), Is.True);
            Assert.That(Transfers.TeamOverall(c), Is.InRange(72, 80));
            Assert.That(c.market.Count, Is.EqualTo(Transfers.MarketSize));
            Assert.That(c.squad.Select(p => p.id).Concat(c.market.Select(p => p.id)).Distinct().Count(), Is.EqualTo(28));
        }

        [Test]
        public void ValuesRiseSteeplyWithRatingAndFavourYouth()
        {
            var p60 = new PlayerData { overall = 60, age = 26 };
            var p90 = new PlayerData { overall = 90, age = 26 };
            Assert.That(Transfers.Value(p60), Is.EqualTo(150));
            Assert.That(Transfers.Value(p90), Is.InRange(2500, 2700));
            Assert.That(Transfers.Value(new PlayerData { overall = 75, age = 20 }), Is.GreaterThan(Transfers.Value(new PlayerData { overall = 75, age = 33 })));
            Assert.That(Transfers.SellPrice(p90), Is.LessThan(Transfers.Value(p90)));
        }

        [Test]
        public void BuyingCostsCoinsAndAStrongerSigningStarts()
        {
            CareerData c = CareerRules.New(6);
            PlayerData star = c.market.OrderByDescending(p => p.overall).First();
            star.overall = 94;
            int price = Transfers.Value(star);

            int broke = price - 1;
            Assert.That(Transfers.Buy(c, star.id, ref broke), Is.EqualTo(TransferResult.NoMoney));
            Assert.That(broke, Is.EqualTo(price - 1));

            int coins = price + 50;
            Assert.That(Transfers.Buy(c, star.id, ref coins), Is.EqualTo(TransferResult.Ok));
            Assert.That(coins, Is.EqualTo(50));
            Assert.That(c.squad, Does.Contain(star));
            Assert.That(c.market, Does.Not.Contain(star));
            Assert.That(Transfers.IsStarter(c, star.id), Is.True);
            Assert.That(Transfers.LineupValid(c), Is.True);
        }

        [Test]
        public void TheSquadCannotGrowPast18()
        {
            CareerData c = CareerRules.New(7);
            int coins = 1_000_000;
            int bought = 0;
            foreach (PlayerData p in c.market.ToList())
                if (Transfers.Buy(c, p.id, ref coins) == TransferResult.Ok) bought++;
            Assert.That(bought, Is.EqualTo(2));
            Assert.That(c.squad.Count, Is.EqualTo(Transfers.MaxSquad));
            Assert.That(Transfers.Buy(c, c.market[0].id, ref coins), Is.EqualTo(TransferResult.SquadFull));
        }

        [Test]
        public void SellingKeepsEnoughPlayersForA442()
        {
            CareerData c = CareerRules.New(8);
            int coins = 0;
            PlayerData keeper2 = Transfers.ByPosition(c.squad, Position.GK)[1];
            Assert.That(Transfers.Sell(c, keeper2.id, ref coins), Is.EqualTo(TransferResult.Ok));
            Assert.That(coins, Is.EqualTo(Transfers.SellPrice(keeper2)));
            PlayerData lastKeeper = Transfers.ByPosition(c.squad, Position.GK)[0];
            Assert.That(Transfers.Sell(c, lastKeeper.id, ref coins), Is.EqualTo(TransferResult.NeedPosition));

            PlayerData fwd = Transfers.ByPosition(c.squad, Position.FWD)[2];
            Assert.That(Transfers.Sell(c, fwd.id, ref coins), Is.EqualTo(TransferResult.Ok));
            // 14 players now: no more sales.
            Assert.That(c.squad.Count, Is.EqualTo(14));
            PlayerData mid = Transfers.ByPosition(c.squad, Position.MID)[4];
            Assert.That(Transfers.Sell(c, mid.id, ref coins), Is.EqualTo(TransferResult.TooFewPlayers));
            Assert.That(Transfers.LineupValid(c), Is.True);
        }

        [Test]
        public void SellingAStarterBringsInTheBestBenchPlayer()
        {
            CareerData c = CareerRules.New(9);
            PlayerData[] xi = Transfers.Lineup(c);
            PlayerData striker = xi[9];
            PlayerData bench = Transfers.ByPosition(c.squad, Position.FWD).First(p => !Transfers.IsStarter(c, p.id));
            int coins = 0;
            Assert.That(Transfers.Sell(c, striker.id, ref coins), Is.EqualTo(TransferResult.Ok));
            Assert.That(Transfers.IsStarter(c, bench.id), Is.True);
            Assert.That(Transfers.LineupValid(c), Is.True);
        }

        [Test]
        public void StartSwapsOutTheWeakestStarterInThatPosition()
        {
            CareerData c = CareerRules.New(10);
            PlayerData benchMid = Transfers.ByPosition(c.squad, Position.MID).Last();
            PlayerData weakest = Transfers.Lineup(c).Skip(5).Take(4).OrderBy(p => p.overall).First();
            Assert.That(Transfers.Start(c, benchMid.id), Is.True);
            Assert.That(Transfers.IsStarter(c, benchMid.id), Is.True);
            Assert.That(Transfers.IsStarter(c, weakest.id), Is.False);
            Assert.That(Transfers.Start(c, benchMid.id), Is.False, "already starting");
        }

        [Test]
        public void TheMarketRefreshesEveryThreeRoundsAndEachSeason()
        {
            CareerData c = CareerRules.New(12);
            int first = c.market[0].id;
            for (int r = 0; r < 2; r++) { CareerRules.RecordUser(c, 1, 0); CareerRules.FinishRound(c); }
            Assert.That(Transfers.EnsureMarket(c), Is.False);
            CareerRules.RecordUser(c, 1, 0);
            CareerRules.FinishRound(c);
            Assert.That(Transfers.EnsureMarket(c), Is.True);
            Assert.That(c.market[0].id, Is.Not.EqualTo(first));
            Assert.That(c.market.Select(p => p.id).Intersect(c.squad.Select(p => p.id)), Is.Empty);
        }

        [Test]
        public void PlayersAgeBetweenSeasons()
        {
            CareerData c = CareerRules.New(14);
            c.squad[0].age = 19;
            c.squad[0].overall = 70;
            c.squad[1].age = 33;
            c.squad[1].overall = 80;
            for (int r = 0; r < CareerRules.Rounds; r++) { CareerRules.RecordUser(c, 2, 0); CareerRules.FinishRound(c); }
            CareerRules.EndSeason(c);
            Assert.That(c.squad[0].age, Is.EqualTo(20));
            Assert.That(c.squad[0].overall, Is.InRange(71, 73));
            Assert.That(c.squad[1].overall, Is.InRange(77, 79));
            Assert.That(Transfers.LineupValid(c), Is.True);
        }

        [Test]
        public void OldCareersWithoutASquadGetOneWhenLoaded()
        {
            CareerData c = CareerRules.New(15);
            c.squad = null;
            c.starters = null;
            c.market = null;
            Assert.That(CareerRules.Repair(c), Is.SameAs(c));
            Assert.That(c.squad.Count, Is.EqualTo(16));
            Assert.That(Transfers.LineupValid(c), Is.True);
            Assert.That(c.market.Count, Is.EqualTo(Transfers.MarketSize));
        }

        [Test]
        public void BetterPlayersWinMoreOnTheEngine()
        {
            // Same clubs and seeds; one side gets a squad of 90s instead of its team rating.
            Club a = Clubs.ById("THW"), b = Clubs.ById("GRW");
            var stars = Enumerable.Repeat(Transfers.EngineSkill(92), 11).ToArray();
            var weak = Enumerable.Repeat(Transfers.EngineSkill(58), 11).ToArray();
            int starGoals = 0, weakGoals = 0;
            for (uint s = 1; s <= 6; s++)
            {
                CareerSim.Play(a, b, s, out int h1, out int a1, homeSkills: stars, awaySkills: weak);
                starGoals += h1;
                weakGoals += a1;
            }
            Assert.That(starGoals, Is.GreaterThan(weakGoals));
        }
    }
}
