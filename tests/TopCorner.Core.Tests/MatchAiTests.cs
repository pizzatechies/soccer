using System;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class MatchAiTests
    {
        static void RunUntilLive(MatchSim sim)
        {
            for (int i = 0; i < 600 && sim.Phase != MatchPhase.Live; i++) sim.Step(default);
        }

        static void ParkTeam(MatchSim sim, int team)
        {
            for (int s = 0; s < 11; s++)
            {
                Footballer p = sim.Players[MatchSim.PlayerId(team, s)];
                p.Pos = new Vector3(-30f + s * 2f, 0f, -100f);
                p.Stun = 30f;
            }
        }

        [Test]
        public void Stick_MovesYourPlayer()
        {
            MatchSim sim = MatchRulesTests.NewSim();
            RunUntilLive(sim);
            Footballer c = sim.Players[sim.Controlled];
            float x0 = c.Pos.X;
            for (int i = 0; i < 60; i++) sim.Step(new MatchInput { Move = Vector3.UnitX });
            Assert.That(c.Pos.X - x0, Is.GreaterThan(3f));
        }

        [Test]
        public void PassTowardsAFreeTeammate_IsReceived()
        {
            MatchSim sim = MatchRulesTests.NewSim();
            RunUntilLive(sim);
            ParkTeam(sim, 1);
            Footballer c = sim.Players[MatchSim.PlayerId(0, 6)];
            Footballer m = sim.Players[MatchSim.PlayerId(0, 9)];
            c.Pos = new Vector3(0f, 0f, -50f);
            m.Pos = new Vector3(0f, 0f, -36f);
            sim.DebugGiveBall(c.Id);
            sim.Controlled = c.Id;
            sim.Step(new MatchInput { Move = Vector3.UnitZ, Pass = true });
            for (int i = 0; i < 240 && sim.Owner != m.Id; i++) sim.Step(default);
            Assert.That(sim.Owner, Is.EqualTo(m.Id));
            Assert.That(sim.Controlled, Is.EqualTo(m.Id));
        }

        [Test]
        public void Switch_PicksYourPlayerNearestTheBall()
        {
            MatchSim sim = MatchRulesTests.NewSim();
            RunUntilLive(sim);
            Footballer carrier = sim.Players[MatchSim.PlayerId(1, 9)];
            carrier.Pos = new Vector3(10f, 0f, -70f);
            sim.DebugGiveBall(carrier.Id);
            Footballer near = sim.Players[MatchSim.PlayerId(0, 3)];
            near.Pos = new Vector3(11f, 0f, -72f);
            sim.Controlled = MatchSim.PlayerId(0, 10);
            sim.Step(new MatchInput { Switch = true });
            Assert.That(sim.Controlled, Is.EqualTo(near.Id));
        }

        [Test]
        public void HoldingShoot_ThenLettingGo_Shoots()
        {
            MatchSim sim = MatchRulesTests.NewSim();
            RunUntilLive(sim);
            ParkTeam(sim, 1);
            Footballer c = sim.Players[MatchSim.PlayerId(0, 9)];
            c.Pos = new Vector3(0f, 0f, -18f);
            c.Dir = Vector3.UnitZ;
            sim.DebugGiveBall(c.Id);
            sim.Controlled = c.Id;
            for (int i = 0; i < 30; i++) sim.Step(new MatchInput { ShootHeld = true });
            Assert.That(sim.ShootCharge, Is.GreaterThan(0.3f));
            sim.Step(default);
            Assert.That(sim.Owner, Is.EqualTo(-1));
            Assert.That(sim.Stats.Shots[0], Is.EqualTo(1));
            Assert.That(sim.Ball.Velocity.Z, Is.GreaterThan(10f));
        }

        [Test]
        public void SameSeed_SameMatch()
        {
            MatchSim a = PlayWholeMatch(42, 60f);
            MatchSim b = PlayWholeMatch(42, 60f);
            Assert.That(a.Score, Is.EqualTo(b.Score));
            Assert.That(a.Ball.Position, Is.EqualTo(b.Ball.Position));
        }

        internal static MatchSim PlayWholeMatch(uint seed, float half, Club away = null)
        {
            var cfg = new MatchConfig { UserControlled = false, HalfLength = half, Away = away ?? Clubs.Opponents[1] };
            var sim = new MatchSim(cfg, seed);
            for (int i = 0; i < 200000 && sim.Phase != MatchPhase.FullTime; i++)
            {
                sim.Step(default);
                if (i % 30 != 0) continue;
                foreach (Footballer p in sim.Players)
                {
                    Assert.That(float.IsFinite(p.Pos.X) && float.IsFinite(p.Pos.Z), Is.True, "player position is finite");
                    Assert.That(Math.Abs(p.Pos.X), Is.LessThan(40f));
                    Assert.That(p.Pos.Z, Is.InRange(-112f, 7f));
                }
                Assert.That(float.IsFinite(sim.Ball.Position.X), Is.True);
            }
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.FullTime));
            return sim;
        }

        [Test]
        public void AiMatches_ArePlausible()
        {
            int goals = 0, shots0 = 0, shots1 = 0, maxGoals = 0;
            float poss0 = 0f, poss1 = 0f;
            const int n = 20;
            for (uint seed = 1; seed <= n; seed++)
            {
                MatchSim sim = PlayWholeMatch(seed, 180f);
                int g = sim.Score[0] + sim.Score[1];
                goals += g;
                maxGoals = Math.Max(maxGoals, g);
                shots0 += sim.Stats.Shots[0];
                shots1 += sim.Stats.Shots[1];
                poss0 += sim.Stats.Possession[0];
                poss1 += sim.Stats.Possession[1];
            }
            TestContext.WriteLine($"goals/match {goals / (float)n:0.0} max {maxGoals} shots {shots0 / (float)n:0.0} v {shots1 / (float)n:0.0} possession {poss0 / (poss0 + poss1):0.00}");
            Assert.That(goals / (float)n, Is.InRange(1f, 8f));
            Assert.That(maxGoals, Is.LessThanOrEqualTo(15));
            Assert.That(shots0 / (float)n, Is.GreaterThanOrEqualTo(2f));
            Assert.That(shots1 / (float)n, Is.GreaterThanOrEqualTo(2f));
            Assert.That(poss0 / (poss0 + poss1), Is.InRange(0.3f, 0.7f));
        }
    }
}
