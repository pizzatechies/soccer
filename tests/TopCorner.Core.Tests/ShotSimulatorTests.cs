using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;
using static TopCorner.Core.Tests.SimTestUtil;

namespace TopCorner.Core.Tests
{
    public class ShotSimulatorTests
    {
        [Test]
        public void StraightShotIntoOpening_IsGoal()
        {
            var sim = Shoot(Open(Spot20), new Vector3(1f, 1.2f, 0f), 25f);
            Assert.IsTrue(sim.IsResolved);
            Assert.IsTrue(sim.Report.IsGoal);
            Assert.AreEqual(MissKind.None, sim.Report.Miss);
            Assert.IsTrue(HasEvent(sim, ShotEventKind.Kick));
            Assert.IsTrue(HasEvent(sim, ShotEventKind.Goal));
            Assert.IsTrue(HasEvent(sim, ShotEventKind.NetHit), "the ball should hit the net after a goal");
        }

        [Test]
        public void ShotWideOfPost_IsWide()
        {
            var sim = Shoot(Open(Spot20), new Vector3(5f, 1f, 0f), 25f);
            Assert.IsTrue(sim.IsResolved);
            Assert.IsFalse(sim.Report.IsGoal);
            Assert.AreEqual(MissKind.Wide, sim.Report.Miss);
        }

        [Test]
        public void ShotOverBar_IsOver()
        {
            var sim = Shoot(Open(Spot20), new Vector3(0f, 3.5f, 0f), 25f);
            Assert.IsFalse(sim.Report.IsGoal);
            Assert.AreEqual(MissKind.Over, sim.Report.Miss);
        }

        [Test]
        public void ShotAtPost_BouncesAndRecordsPost()
        {
            var sim = Shoot(Open(Spot20), new Vector3(Pitch.GoalHalfWidth + Pitch.PostRadius, 1.2f, 0f), 25f);
            Assert.IsTrue(sim.IsResolved);
            Assert.IsTrue(sim.Report.TouchedPost);
            Assert.IsTrue(HasEvent(sim, ShotEventKind.Post));
            if (!sim.Report.IsGoal) Assert.AreEqual(MissKind.Post, sim.Report.Miss);
        }

        [Test]
        public void ShotAtCrossbar_RecordsCrossbar()
        {
            var sim = Shoot(Open(Spot20), new Vector3(0f, Pitch.GoalHeight + Pitch.PostRadius, 0f), 25f);
            Assert.IsTrue(sim.Report.TouchedPost);
            Assert.IsTrue(HasEvent(sim, ShotEventKind.Crossbar));
        }

        [Test]
        public void ShotIntoWall_IsBlocked()
        {
            var setup = Open(Spot20);
            setup.Wall = Wall(Spot20.Z + Pitch.WallDistance, -0.55f, 0f, 0.55f);
            // A hard, flat drive straight at the wall (a soft one would loop over it and dip).
            var sim = Shoot(setup, new Vector3(0f, 0.5f, 0f), 30f);
            Assert.IsTrue(sim.IsResolved);
            Assert.IsTrue(sim.Report.HitWall);
            Assert.IsFalse(sim.Report.IsGoal);
            Assert.AreEqual(MissKind.Blocked, sim.Report.Miss);
            Assert.IsTrue(HasEvent(sim, ShotEventKind.WallBlock));
        }

        [Test]
        public void CurledShot_GoesAroundTheWall()
        {
            var setup = Open(Spot20);
            setup.Wall = Wall(Spot20.Z + Pitch.WallDistance, -1.1f, -0.55f, 0f);
            // Bend it out around the right end of the wall and back into the left side of the goal.
            var sim = Shoot(setup, new Vector3(-1.5f, 1.3f, 0f), 24f, 1f);
            Assert.IsFalse(sim.Report.HitWall);
            Assert.IsTrue(sim.Report.IsGoal);
        }

        [Test]
        public void GoalCrossing_ReportsCrossingPointSpeedAndBend()
        {
            var sim = Shoot(Open(Spot20), new Vector3(-2f, 1.6f, 0f), 25f);
            Assert.That(sim.Report.Crossing.X, Is.EqualTo(-2f).Within(0.2f));
            Assert.That(sim.Report.Crossing.Y, Is.EqualTo(1.6f).Within(0.2f));
            Assert.That(sim.Report.SpeedAtLine, Is.InRange(15f, 25f));
            Assert.That(sim.Report.CurlBend, Is.LessThan(0.3f));

            var curled = Shoot(Open(Spot20), new Vector3(2f, 1.4f, 0f), 25f, 1f);
            Assert.That(curled.Report.CurlBend, Is.GreaterThan(1.0f));
        }

        [Test]
        public void Shot_AlwaysResolvesWithinTimeLimit()
        {
            var setup = Open(new Vector3(0f, Pitch.BallRadius, -25f));
            var sim = new ShotSimulator(setup);
            sim.Kick(new BallState { Position = setup.BallStart, Velocity = new Vector3(0f, 0f, 3f) });
            for (int i = 0; i < 60 * 5; i++) sim.Advance(1f / 60f);
            Assert.IsTrue(sim.IsResolved);
            Assert.AreEqual(MissKind.Short, sim.Report.Miss);
            Assert.That(sim.ResolvedAt, Is.LessThanOrEqualTo(ShotSimulator.TimeLimit + 0.01f));

            // A ball dropped onto the roof of the net never crosses the line: still resolves.
            var roof = new ShotSimulator(Open(new Vector3(0f, 3.5f, 0.8f)));
            roof.Kick(new BallState { Position = new Vector3(0f, 3.5f, 0.8f) });
            for (int i = 0; i < 60 * 5; i++) roof.Advance(1f / 60f);
            Assert.IsTrue(roof.IsResolved);
            Assert.IsFalse(roof.Report.IsGoal);
        }

        [Test]
        public void TargetHit_IsReported()
        {
            var setup = Open(Spot20);
            setup.Targets = new List<Target> { new Target { X = 3.1f, Y = 1.95f, Radius = 0.5f } };
            var hit = Shoot(setup, new Vector3(3.1f, 1.95f, 0f), 28f);
            Assert.IsTrue(hit.Report.IsGoal);
            Assert.AreEqual(0, hit.Report.TargetHit);

            var setup2 = Open(Spot20);
            setup2.Targets = new List<Target> { new Target { X = 3.1f, Y = 1.95f, Radius = 0.5f } };
            var miss = Shoot(setup2, new Vector3(-2f, 1f, 0f), 28f);
            Assert.IsTrue(miss.Report.IsGoal);
            Assert.AreEqual(-1, miss.Report.TargetHit);
        }

        [Test]
        public void WallJump_RisesAfterTheKickAndLands()
        {
            Assert.AreEqual(0f, ShotSimulator.WallJump(0f));
            Assert.That(ShotSimulator.WallJump(0.4f), Is.GreaterThan(0.3f));
            Assert.AreEqual(0f, ShotSimulator.WallJump(1f));
        }

        [Test]
        public void BeforeKick_NothingHappens()
        {
            var sim = new ShotSimulator(Open(Spot20));
            sim.Advance(1f);
            Assert.IsFalse(sim.IsResolved);
            Assert.AreEqual(0, sim.Events.Count);
            Assert.AreEqual(Spot20, sim.Ball.Position);
        }
    }
}
