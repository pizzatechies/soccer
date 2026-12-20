using System;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class DifficultyTests
    {
        static float Distance(Vector3 ball)
        {
            return new Vector2(ball.X, ball.Z).Length();
        }

        [Test]
        public void EarlyKicks_AreCloseCentralAndOpen()
        {
            var rng = new Rng(11);
            for (int i = 0; i < 50; i++)
            {
                KickPlan p = Difficulty.Plan(0, rng);
                Assert.That(Distance(p.BallPos), Is.InRange(14.4f, 17.6f));
                Assert.That(Math.Abs(p.BallPos.X), Is.LessThan(0.01f));
                Assert.That(p.BallPos.Y, Is.EqualTo(Pitch.BallRadius));
                Assert.AreEqual(0, p.WallCount);
                Assert.AreEqual(0, p.Targets.Count);
                Assert.AreEqual(Vector3.Zero, p.Wind);
            }
        }

        [Test]
        public void Difficulty_RisesWithGoals()
        {
            var rng = new Rng(5);
            KickPlan easy = Difficulty.Plan(0, rng);
            KickPlan hard = Difficulty.Plan(25, rng);
            Assert.That(hard.Keeper.Reaction, Is.LessThan(easy.Keeper.Reaction));
            Assert.That(hard.Keeper.DiveSpeed, Is.GreaterThan(easy.Keeper.DiveSpeed));
            Assert.That(hard.Keeper.ErrorStd, Is.LessThan(easy.Keeper.ErrorStd));
            Assert.That(hard.Keeper.CurlRead, Is.GreaterThan(easy.Keeper.CurlRead));
            Assert.That(easy.Keeper.Reaction, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(hard.Keeper.Reaction, Is.EqualTo(0.16f).Within(1e-4f));

            float sum = 0f;
            for (int i = 0; i < 50; i++) sum += Distance(Difficulty.Plan(25, rng).BallPos);
            Assert.That(sum / 50f, Is.GreaterThan(27f));
        }

        [TestCase(0, 0)]
        [TestCase(3, 0)]
        [TestCase(4, 2)]
        [TestCase(7, 2)]
        [TestCase(8, 3)]
        [TestCase(12, 4)]
        [TestCase(16, 5)]
        [TestCase(40, 5)]
        public void WallCount_FollowsSchedule(int goals, int expected)
        {
            Assert.AreEqual(expected, Difficulty.WallCountFor(goals));
        }

        [Test]
        public void Wall_StandsAtNineFifteen_AndCoversNearPost()
        {
            var ball = new Vector3(8f, Pitch.BallRadius, -20f);
            var wall = Difficulty.BuildWall(ball, 4);
            Assert.AreEqual(4, wall.Count);
            Vector2 b = new Vector2(ball.X, ball.Z);
            Vector2 dir = Vector2.Normalize(-b);
            foreach (var w in wall)
            {
                float along = Vector2.Dot(new Vector2(w.X, w.Z) - b, dir);
                Assert.That(along, Is.EqualTo(Pitch.WallDistance).Within(0.01f));
            }
            for (int i = 1; i < wall.Count; i++)
                Assert.That(Vector2.Distance(new Vector2(wall[i].X, wall[i].Z), new Vector2(wall[i - 1].X, wall[i - 1].Z)), Is.EqualTo(0.55f).Within(0.01f));

            // The line from the ball to the near (right) post passes through the wall.
            Vector2 post = new Vector2(Pitch.GoalHalfWidth, 0f);
            Vector2 toPost = Vector2.Normalize(post - b);
            float best = float.MaxValue;
            foreach (var w in wall)
            {
                Vector2 q = new Vector2(w.X, w.Z) - b;
                best = Math.Min(best, Math.Abs(toPost.X * q.Y - toPost.Y * q.X));
            }
            Assert.That(best, Is.LessThan(ShotSimulator.WallRadius));
        }

        [Test]
        public void TargetsAndWind_UnlockOnSchedule()
        {
            var rng = new Rng(3);
            Assert.AreEqual(0, Difficulty.Plan(2, rng).Targets.Count);
            Assert.AreEqual(1, Difficulty.Plan(3, rng).Targets.Count);
            KickPlan two = Difficulty.Plan(10, rng);
            Assert.AreEqual(2, two.Targets.Count);
            Assert.AreNotEqual(new Vector2(two.Targets[0].X, two.Targets[0].Y), new Vector2(two.Targets[1].X, two.Targets[1].Y));
            foreach (var t in two.Targets)
            {
                Assert.That(Math.Abs(t.X), Is.EqualTo(3.1f).Within(1e-4f));
                Assert.That(t.Radius, Is.EqualTo(0.5f));
            }
            Assert.AreEqual(Vector3.Zero, Difficulty.Plan(11, rng).Wind);
            for (int i = 0; i < 20; i++)
            {
                Vector3 w = Difficulty.Plan(12, rng).Wind;
                Assert.That(Math.Abs(w.X), Is.GreaterThanOrEqualTo(1f));
                Assert.AreEqual(0f, w.Y);
                Assert.AreEqual(0f, w.Z);
            }
        }

        [Test]
        public void ToSetup_CarriesThePlan()
        {
            var rng = new Rng(9);
            KickPlan p = Difficulty.Plan(16, rng);
            ShotSetup s = Difficulty.ToSetup(p, rng);
            Assert.AreEqual(p.BallPos, s.BallStart);
            Assert.AreEqual(p.Wind, s.Wind);
            Assert.AreEqual(p.WallCount, s.Wall.Count);
            Assert.AreEqual(p.Targets.Count, s.Targets.Count);
            Assert.IsNotNull(s.Keeper);
            Assert.AreEqual(p.KeeperHomeX, s.Keeper.HomeX);
            Assert.That(Math.Abs(p.KeeperHomeX), Is.LessThanOrEqualTo(1.2f));
        }
    }
}
