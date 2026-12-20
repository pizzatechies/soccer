using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class RunStateTests
    {
        static ShotReport Plain()
        {
            return new ShotReport { IsGoal = true, Crossing = new Vector2(0f, 1f), SpeedAtLine = 20f, CurlBend = 0.2f };
        }

        static ShotReport Everything()
        {
            return new ShotReport
            {
                IsGoal = true, Crossing = new Vector2(3.0f, 2.0f), SpeedAtLine = 29f, CurlBend = 1.4f, TouchedPost = true, TargetHit = 0,
            };
        }

        [Test]
        public void NewRun_StartsWithThreeLives()
        {
            var run = new RunState();
            Assert.AreEqual(3, run.Lives);
            Assert.AreEqual(0, run.Score);
            Assert.AreEqual(1, run.Multiplier);
            Assert.IsFalse(run.IsOver);
        }

        [Test]
        public void Goal_Scores100()
        {
            var run = new RunState();
            GoalResult g = run.RegisterGoal(Plain());
            Assert.AreEqual(100, g.Points);
            Assert.AreEqual(1, g.Multiplier);
            Assert.IsEmpty(g.Bonuses);
            Assert.AreEqual(100, run.Score);
            Assert.AreEqual(1, run.Goals);
            Assert.AreEqual(1, run.Streak);
            Assert.AreEqual(1, run.Kicks);
        }

        [Test]
        public void Multiplier_FollowsStreak()
        {
            int[] expected = { 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 5 };
            for (int s = 0; s < expected.Length; s++) Assert.AreEqual(expected[s], RunState.MultiplierFor(s), "streak " + s);

            var run = new RunState();
            run.RegisterGoal(Plain());
            GoalResult second = run.RegisterGoal(Plain());
            Assert.AreEqual(2, second.Multiplier);
            Assert.AreEqual(200, second.Points);
            Assert.AreEqual(300, run.Score);
        }

        [Test]
        public void Bonuses_AddBeforeMultiplier()
        {
            var run = new RunState();
            run.RegisterGoal(Plain());
            GoalResult g = run.RegisterGoal(Everything());
            CollectionAssert.AreEquivalent(new[] { Bonus.TopCorner, Bonus.Target, Bonus.Curl, Bonus.PostIn, Bonus.Rocket }, g.Bonuses);
            Assert.AreEqual((100 + 100 + 150 + 50 + 75 + 50) * 2, g.Points);
            Assert.AreEqual(1, run.TopCorners);
            Assert.AreEqual(1, run.TargetsHit);
            Assert.AreEqual(1, run.Curlers);
            Assert.AreEqual(1, run.PostIns);
            Assert.AreEqual(1, run.Rockets);
        }

        [Test]
        public void TopCorner_NeedsBothWideAndHigh()
        {
            var low = Plain();
            low.Crossing = new Vector2(3.0f, 1.0f);
            var central = Plain();
            central.Crossing = new Vector2(1.0f, 2.2f);
            CollectionAssert.DoesNotContain(RunState.BonusesFor(low), Bonus.TopCorner);
            CollectionAssert.DoesNotContain(RunState.BonusesFor(central), Bonus.TopCorner);
        }

        [Test]
        public void Miss_ResetsStreakAndCostsLife()
        {
            var run = new RunState();
            run.RegisterGoal(Plain());
            run.RegisterGoal(Plain());
            run.RegisterMiss();
            Assert.AreEqual(0, run.Streak);
            Assert.AreEqual(2, run.Lives);
            Assert.AreEqual(1, run.Multiplier);
            Assert.AreEqual(2, run.BestStreak);
            Assert.AreEqual(3, run.Kicks);
        }

        [Test]
        public void EveryFifthInARow_RestoresLife_CappedAtThree()
        {
            var run = new RunState();
            run.RegisterMiss();
            for (int i = 0; i < 4; i++) Assert.IsFalse(run.RegisterGoal(Plain()).LifeRestored);
            Assert.IsTrue(run.RegisterGoal(Plain()).LifeRestored);
            Assert.AreEqual(3, run.Lives);
            for (int i = 0; i < 4; i++) run.RegisterGoal(Plain());
            Assert.IsFalse(run.RegisterGoal(Plain()).LifeRestored, "already at full lives");
            Assert.AreEqual(3, run.Lives);
        }

        [Test]
        public void ThreeMisses_EndTheRun()
        {
            var run = new RunState();
            run.RegisterMiss();
            run.RegisterMiss();
            Assert.IsFalse(run.IsOver);
            run.RegisterMiss();
            Assert.IsTrue(run.IsOver);
            run.RegisterMiss();
            Assert.AreEqual(0, run.Lives);
        }

        [Test]
        public void OnFire_FromMultiplierThree()
        {
            var run = new RunState();
            for (int i = 0; i < 3; i++) run.RegisterGoal(Plain());
            Assert.IsFalse(run.OnFire);
            run.RegisterGoal(Plain());
            Assert.IsTrue(run.OnFire);
            Assert.AreEqual(3, run.MaxMultiplier);
        }
    }
}
