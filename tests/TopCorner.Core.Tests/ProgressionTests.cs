using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class ProgressionTests
    {
        static RunState RunWith(int goals)
        {
            var run = new RunState();
            for (int i = 0; i < goals; i++)
                run.RegisterGoal(new ShotReport { IsGoal = true, Crossing = new Vector2(0f, 1f), SpeedAtLine = 20f });
            run.RegisterMiss();
            run.RegisterMiss();
            run.RegisterMiss();
            return run;
        }

        static Challenge Impossible => new Challenge { Kind = ChallengeKind.Goals, Goal = 999, Reward = 100, Text = "x" };

        [Test]
        public void Coins_AreScoreOverFifty()
        {
            Assert.AreEqual(0, Progression.CoinsForScore(49));
            Assert.AreEqual(1, Progression.CoinsForScore(50));
            Assert.AreEqual(61, Progression.CoinsForScore(3070));
            Assert.AreEqual(0, Progression.CoinsForScore(-10));
        }

        [Test]
        public void Xp_LevelsUpAndCarriesOver()
        {
            Assert.AreEqual(150, Progression.XpToNext(1));
            Assert.AreEqual(225, Progression.XpToNext(2));
            var d = new SaveData();
            RunState run = RunWith(4); // score 100+200+200+300 = 800 -> xp 80 + 20 = 100
            Assert.AreEqual(100, Progression.XpForRun(run));
            d.xp = 120;
            RunRewards r = Progression.Apply(d, run, Impossible, 20261220);
            Assert.AreEqual(1, r.LevelsGained);
            Assert.AreEqual(2, d.level);
            Assert.AreEqual(70, d.xp);
            Assert.AreEqual(100, r.LevelCoins); // 50 x new level 2
            Assert.AreEqual(1, r.StartLevel);
            Assert.AreEqual(120, r.StartXp);
        }

        [Test]
        public void Apply_RecordsBestAndCoins()
        {
            var d = new SaveData { best = 500, coins = 10 };
            RunRewards r = Progression.Apply(d, RunWith(4), Impossible, 20261220);
            Assert.IsTrue(r.NewBest);
            Assert.AreEqual(500, r.PreviousBest);
            Assert.AreEqual(800, d.best);
            Assert.AreEqual(16, r.Coins);
            Assert.AreEqual(10 + 16, d.coins);
            Assert.AreEqual(4, d.totalGoals);
            Assert.AreEqual(1, d.runs);

            RunRewards worse = Progression.Apply(d, RunWith(1), Impossible, 20261220);
            Assert.IsFalse(worse.NewBest);
            Assert.AreEqual(800, d.best);
        }

        [Test]
        public void Sanitize_RepairsBadData()
        {
            var d = new SaveData
            {
                best = -5, coins = -100, level = 0, xp = -1, totalGoals = -3, runs = -2,
                owned = null, equipped = "no-such-ball", version = 0,
            };
            d.Sanitize();
            Assert.AreEqual(0, d.best);
            Assert.AreEqual(0, d.coins);
            Assert.AreEqual(1, d.level);
            Assert.AreEqual(0, d.xp);
            Assert.AreEqual(0, d.totalGoals);
            Assert.AreEqual(0, d.runs);
            CollectionAssert.AreEqual(new[] { BallCatalog.DefaultId }, d.owned);
            Assert.AreEqual(BallCatalog.DefaultId, d.equipped);
            Assert.AreEqual(SaveData.CurrentVersion, d.version);

            var e = new SaveData { owned = new List<string> { "gold", "gold", "bogus" }, equipped = "midnight" };
            e.Sanitize();
            CollectionAssert.AreEquivalent(new[] { BallCatalog.DefaultId, "gold" }, e.owned);
            Assert.AreEqual(BallCatalog.DefaultId, e.equipped, "can't have a ball equipped that isn't owned");
        }
    }
}
