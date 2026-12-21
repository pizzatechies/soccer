using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class DailyChallengeTests
    {
        [Test]
        public void DayKey_IsYyyymmdd()
        {
            Assert.AreEqual(20261220, DailyChallenge.DayKey(2026, 12, 20));
        }

        [Test]
        public void Challenge_IsStablePerDay_AndVariesAcrossDays()
        {
            Challenge a = DailyChallenge.ForDay(20261220);
            Challenge b = DailyChallenge.ForDay(20261220);
            Assert.AreEqual(a.Kind, b.Kind);
            Assert.AreEqual(a.Goal, b.Goal);
            Assert.AreEqual(a.Text, b.Text);

            var kinds = new HashSet<ChallengeKind>();
            for (int day = 1; day <= 28; day++)
            {
                Challenge c = DailyChallenge.ForDay(DailyChallenge.DayKey(2027, 2, day));
                kinds.Add(c.Kind);
                Assert.That(c.Goal, Is.GreaterThan(0));
                Assert.AreEqual(DailyChallenge.Reward, c.Reward);
                Assert.IsFalse(string.IsNullOrEmpty(c.Text));
                StringAssert.Contains("one run", c.Text);
            }
            Assert.That(kinds.Count, Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void Measure_ReadsTheRun()
        {
            var run = new RunState();
            run.RegisterGoal(new ShotReport { IsGoal = true, Crossing = new Vector2(3f, 2f), SpeedAtLine = 20f, CurlBend = 1.5f, TargetHit = 0 });
            run.RegisterGoal(new ShotReport { IsGoal = true, Crossing = new Vector2(0f, 1f), SpeedAtLine = 20f });
            Assert.AreEqual(1, DailyChallenge.Measure(new Challenge { Kind = ChallengeKind.TopCorners }, run));
            Assert.AreEqual(1, DailyChallenge.Measure(new Challenge { Kind = ChallengeKind.Targets }, run));
            Assert.AreEqual(1, DailyChallenge.Measure(new Challenge { Kind = ChallengeKind.Curlers }, run));
            Assert.AreEqual(2, DailyChallenge.Measure(new Challenge { Kind = ChallengeKind.Goals }, run));
            Assert.AreEqual(2, DailyChallenge.Measure(new Challenge { Kind = ChallengeKind.Multiplier }, run));
            Assert.AreEqual(run.Score, DailyChallenge.Measure(new Challenge { Kind = ChallengeKind.Score }, run));
        }

        [Test]
        public void Challenge_CompletesOnceAndPays()
        {
            var d = new SaveData();
            var today = new Challenge { Kind = ChallengeKind.Goals, Goal = 2, Reward = 100, Text = "Score 2 goals in one run" };
            var run = new RunState();
            run.RegisterGoal(new ShotReport { IsGoal = true, Crossing = new Vector2(0f, 1f), SpeedAtLine = 20f });
            run.RegisterGoal(new ShotReport { IsGoal = true, Crossing = new Vector2(0f, 1f), SpeedAtLine = 20f });
            RunRewards first = Progression.Apply(d, run, today, 20261220);
            Assert.IsTrue(first.ChallengeCompleted);
            Assert.AreEqual(100, first.ChallengeCoins);
            Assert.IsTrue(d.challengeDone);
            int coins = d.coins;

            RunRewards again = Progression.Apply(d, run, today, 20261220);
            Assert.IsFalse(again.ChallengeCompleted);
            Assert.AreEqual(0, again.ChallengeCoins);
            Assert.AreEqual(coins + again.Coins + again.LevelCoins, d.coins);
        }

        [Test]
        public void Progress_KeepsTheBestRunOfTheDay()
        {
            var d = new SaveData();
            var today = new Challenge { Kind = ChallengeKind.Goals, Goal = 5, Reward = 100, Text = "x" };
            var run = new RunState();
            for (int i = 0; i < 3; i++) run.RegisterGoal(new ShotReport { IsGoal = true, Crossing = new Vector2(0f, 1f), SpeedAtLine = 20f });
            Progression.Apply(d, run, today, 20261220);
            Assert.AreEqual(3, d.challengeProgress);
            Progression.Apply(d, new RunState(), today, 20261220);
            Assert.AreEqual(3, d.challengeProgress);
        }

        [Test]
        public void NewDay_ResetsChallenge()
        {
            var d = new SaveData { challengeDay = 20261219, challengeDone = true, challengeProgress = 4 };
            Progression.RollDay(d, 20261220);
            Assert.AreEqual(20261220, d.challengeDay);
            Assert.IsFalse(d.challengeDone);
            Assert.AreEqual(0, d.challengeProgress);

            Progression.RollDay(d, 20261220);
            Assert.AreEqual(20261220, d.challengeDay);
        }
    }
}
