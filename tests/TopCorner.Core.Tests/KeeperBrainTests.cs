using System;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;
using static TopCorner.Core.Tests.SimTestUtil;

namespace TopCorner.Core.Tests
{
    public class KeeperBrainTests
    {
        [Test]
        public void BeforeReaction_KeeperHoldsPosition()
        {
            var brain = new KeeperBrain(MidKeeper, 0.4f, new Rng(1));
            var ball = new BallState { Position = Spot20, Velocity = new Vector3(3f, 2f, 25f) };
            brain.Update(0.2f, 1f / 480f, ball, Vector3.Zero);
            Assert.AreEqual(0.4f, brain.Pose.X);
            Assert.AreEqual(0f, brain.Pose.Dive01);
            Assert.IsFalse(brain.Reacting);
        }

        [Test]
        public void SoftCentralShot_IsSaved([Range(1u, 10u)] uint seed)
        {
            var sim = Shoot(WithKeeper(new Vector3(0f, Pitch.BallRadius, -18f), MidKeeper, seed), new Vector3(0.5f, 1.0f, 0f), 15f);
            Assert.IsTrue(sim.IsResolved);
            Assert.IsFalse(sim.Report.IsGoal);
            Assert.AreEqual(MissKind.Saved, sim.Report.Miss);
            Assert.IsTrue(sim.Report.TouchedKeeper);
        }

        [Test]
        public void FullPowerTopCorner_BeatsMidSkillKeeper([Range(1u, 10u)] uint seed)
        {
            var sim = Shoot(WithKeeper(Spot20, MidKeeper, seed), new Vector3(3.25f, 2.15f, 0f), 32f);
            Assert.IsTrue(sim.Report.IsGoal);
        }

        [Test]
        public void Keeper_NeverExceedsSlideMax()
        {
            var setup = WithKeeper(Spot20, MidKeeper, 3);
            var sim = new ShotSimulator(setup);
            sim.Kick(ShotSolver.Solve(Spot20, new Vector3(-3.4f, 0.4f, 0f), 26f, 0f));
            for (int i = 0; i < 240; i++)
            {
                sim.Advance(1f / 120f);
                Assert.That(Math.Abs(setup.Keeper.Pose.X - setup.Keeper.HomeX), Is.LessThanOrEqualTo(MidKeeper.SlideMax + 1e-4f));
                Assert.That(Math.Abs(setup.Keeper.Pose.Roll), Is.LessThanOrEqualTo(KeeperBrain.MaxRoll + 1e-4f));
            }
        }

        [Test]
        public void HighCurlRead_TracksCurlerBetter()
        {
            float ErrorFor(float curlRead)
            {
                var skill = MidKeeper;
                skill.ErrorStd = 0f;
                skill.CurlRead = curlRead;
                var setup = WithKeeper(Spot20, skill, 5);
                var sim = new ShotSimulator(setup);
                sim.Kick(ShotSolver.Solve(Spot20, new Vector3(2.5f, 1.4f, 0f), 22f, 1f));
                // Sample the keeper's read just after it reacts, long before the ball arrives.
                for (int i = 0; i < 24; i++) sim.Advance(1f / 60f);
                Assert.IsTrue(setup.Keeper.Reacting);
                return Math.Abs(setup.Keeper.Aim.X - 2.5f);
            }

            Assert.That(ErrorFor(1f), Is.LessThan(ErrorFor(0f) - 0.5f));
        }

        [Test]
        public void Keeper_CatchesSoftShotAtHisBody()
        {
            var sim = Shoot(WithKeeper(new Vector3(0f, Pitch.BallRadius, -16f), MidKeeper, 2), new Vector3(0f, 1.1f, 0f), 15f);
            Assert.IsTrue(HasEvent(sim, ShotEventKind.KeeperCatch));
            Assert.IsTrue(sim.Keeper.Caught);
        }
    }
}
