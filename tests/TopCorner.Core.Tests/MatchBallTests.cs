using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class MatchBallTests
    {
        static readonly float R = Pitch.BallRadius;

        static MatchBall Rolling(Vector3 pos, Vector3 vel) => new MatchBall { State = new BallState { Position = pos, Velocity = vel } };

        [Test]
        public void ToEnd_IsItsOwnInverse()
        {
            var p = new Vector3(3f, 1f, -20f);
            Assert.That(MatchField.ToEnd(MatchField.ToEnd(p, 1), 1), Is.EqualTo(p));
            Assert.That(MatchField.ToEnd(p, 0), Is.EqualTo(p));
            Assert.That(MatchField.ToEnd(new Vector3(0f, 0f, MatchField.FarGoalZ), 1), Is.EqualTo(Vector3.Zero));
        }

        [Test]
        public void TeamFrame_MirrorsForTheOtherTeam()
        {
            Vector3 a = MatchField.FromTeamFrame(0, 10f, 0.2f);
            Vector3 b = MatchField.FromTeamFrame(1, 10f, 0.2f);
            Assert.That(b.X, Is.EqualTo(-a.X).Within(1e-4));
            Assert.That(b.Z, Is.EqualTo(MatchField.FarGoalZ - a.Z).Within(1e-4));
            Assert.That(MatchField.Depth(a, 0), Is.EqualTo(0.2f).Within(1e-4));
            Assert.That(MatchField.Depth(b, 1), Is.EqualTo(0.2f).Within(1e-4));
        }

        [Test]
        public void RollingBall_Stops()
        {
            MatchBall b = Rolling(new Vector3(0f, R, -52.5f), new Vector3(12f, 0f, 0f));
            var ev = new List<MatchEvent>();
            for (int i = 0; i < 600; i++) b.Step(1f / 60f, ev);
            Assert.That(b.State.Velocity.Length(), Is.LessThan(0.1f));
            Assert.That(b.State.Position.Y, Is.EqualTo(R).Within(0.01f));
        }

        [TestCase(8f)]
        [TestCase(15f)]
        [TestCase(25f)]
        [TestCase(34f)]
        public void GroundPass_ArrivesAtTheChosenSpeed(float distance)
        {
            const float arrive = 4f;
            float v0 = Kicks.GroundSpeed(distance, arrive);
            MatchBall b = Rolling(new Vector3(0f, R, -80f), new Vector3(0f, 0f, v0));
            var ev = new List<MatchEvent>();
            float travelled = 0f;
            for (int i = 0; i < 1200 && b.State.Velocity.Length() > arrive; i++)
            {
                b.Step(1f / 240f, ev);
                travelled = b.State.Position.Z + 80f;
            }
            Assert.That(travelled, Is.EqualTo(distance).Within(1f));
        }

        [Test]
        public void LoftedBall_LandsNearTarget()
        {
            var from = new Vector3(0f, R, -60f);
            var to = new Vector3(8f, R, -32f);
            Vector3 v = Kicks.Lofted(from, to, 1.6f);
            var s = new BallState { Position = from, Velocity = v };
            float t = 0f;
            while (t < 5f)
            {
                s = BallPhysics.Step(s, 1f / 240f, Vector3.Zero);
                t += 1f / 240f;
                if (s.Velocity.Y < 0f && s.Position.Y <= R) break;
            }
            Assert.That(t, Is.EqualTo(1.6f).Within(0.1f));
            Assert.That(Vector2.Distance(new Vector2(s.Position.X, s.Position.Z), new Vector2(to.X, to.Z)), Is.LessThan(1.5f));
        }

        [Test]
        public void ShotAtTheFarGoal_GoesInBetweenThePosts()
        {
            BallState s = Kicks.Shot(new Vector3(-4f, R, -85f), 1, 1.5f, 1.2f, 0.6f, 0f);
            Assert.That(s.Velocity.Z, Is.LessThan(0f));
            var b = new MatchBall { State = s };
            var ev = new List<MatchEvent>();
            for (int i = 0; i < 240 && b.State.Position.Z > MatchField.FarGoalZ - 0.3f; i++) b.Step(1f / 240f, ev);
            Vector3 local = MatchField.ToEnd(b.State.Position, 1);
            Assert.That(local.Z, Is.GreaterThan(0.2f));
            Assert.That(Math.Abs(local.X), Is.LessThan(Pitch.GoalHalfWidth));
            Assert.That(local.Y, Is.LessThan(Pitch.GoalHeight));
            Assert.That(local.X, Is.EqualTo(1.5f).Within(0.5f));
        }

        [Test]
        public void BallHittingTheFarPost_BouncesBack()
        {
            float postX = -(Pitch.GoalHalfWidth + Pitch.PostRadius);
            Vector3 world = MatchField.ToEnd(new Vector3(postX, 1.2f, -6f), 1);
            MatchBall b = Rolling(world, MatchField.DirToEnd(new Vector3(0f, 0f, 24f), 1));
            var ev = new List<MatchEvent>();
            for (int i = 0; i < 60; i++) b.Step(1f / 60f, ev);
            Assert.That(MatchField.DirToEnd(b.State.Velocity, 1).Z, Is.LessThan(0f));
            Assert.That(ev.Exists(e => e.Kind == MatchEventKind.Post), Is.True);
        }

        [Test]
        public void BallInTheNet_StaysBehindTheLine()
        {
            MatchBall b = Rolling(new Vector3(0f, 1f, -3f), new Vector3(0f, 0f, 25f));
            var ev = new List<MatchEvent>();
            for (int i = 0; i < 240; i++) b.Step(1f / 60f, ev);
            Assert.That(b.State.Position.Z, Is.InRange(0f, Pitch.NetDepth));
            Assert.That(ev.Exists(e => e.Kind == MatchEventKind.Net), Is.True);
        }
    }
}
