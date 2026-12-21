using System;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class FormationTests
    {
        static readonly Vector3[] Balls =
        {
            new Vector3(0f, 0f, -52.5f), new Vector3(-33f, 0f, -1f), new Vector3(33f, 0f, -104f),
            new Vector3(10f, 0f, -20f), new Vector3(-20f, 0f, -90f), new Vector3(60f, 0f, 30f),
        };

        [Test]
        public void Targets_StayOnThePitch()
        {
            foreach (Vector3 ball in Balls)
            for (int team = 0; team < 2; team++)
            for (int slot = 0; slot < Formation.Slots; slot++)
            foreach (bool attacking in new[] { true, false })
            {
                Vector3 t = Formation.Target(team, slot, ball, attacking);
                Assert.That(Math.Abs(t.X), Is.LessThanOrEqualTo(MatchField.HalfWidth - 1f));
                Assert.That(t.Z, Is.InRange(MatchField.FarGoalZ + 0.4f, -0.4f));
            }
        }

        [Test]
        public void TeamOne_MirrorsTeamZero()
        {
            foreach (Vector3 ball in Balls)
            for (int slot = 0; slot < Formation.Slots; slot++)
            {
                Vector3 a = MatchField.ToEnd(Formation.Target(0, slot, ball, true), 1);
                Vector3 b = Formation.Target(1, slot, MatchField.ToEnd(ball, 1), true);
                Assert.That(Vector3.Distance(a, b), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void Attacking_PushesTheTeamUp()
        {
            var ball = new Vector3(0f, 0f, -52.5f);
            float attack = 0f, defend = 0f;
            for (int slot = 1; slot < Formation.Slots; slot++)
            {
                attack += MatchField.Depth(Formation.Target(0, slot, ball, true), 0);
                defend += MatchField.Depth(Formation.Target(0, slot, ball, false), 0);
            }
            Assert.That(attack, Is.GreaterThan(defend));
        }

        [Test]
        public void Kickoff_EachTeamInItsOwnHalf_OnlyKickersInTheCircle()
        {
            for (int kicking = 0; kicking < 2; kicking++)
            for (int team = 0; team < 2; team++)
            for (int slot = 0; slot < Formation.Slots; slot++)
            {
                Vector3 p = Formation.KickoffSpot(team, slot, team == kicking);
                Assert.That(MatchField.Depth(p, team), Is.LessThanOrEqualTo(0.5f + 1e-4f));
                float fromCentre = MatchField.FlatDistance(p, new Vector3(0f, 0f, MatchField.HalfwayZ));
                if (team != kicking) Assert.That(fromCentre, Is.GreaterThan(MatchField.CircleRadius));
            }
            Assert.That(MatchField.FlatDistance(Formation.KickoffSpot(0, Formation.KickoffTaker, true), new Vector3(0f, 0f, MatchField.HalfwayZ)), Is.LessThan(1f));
        }

        [Test]
        public void Clubs_AreFictionalAndOrderedByStrength()
        {
            Assert.That(Clubs.Opponents.Length, Is.EqualTo(3));
            Assert.That(Clubs.Opponents[0].Rating, Is.LessThan(Clubs.Opponents[1].Rating));
            Assert.That(Clubs.Opponents[1].Rating, Is.LessThan(Clubs.Opponents[2].Rating));
        }
    }
}
