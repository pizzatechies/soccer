using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class MatchRulesTests
    {
        static readonly float R = Pitch.BallRadius;

        internal static MatchSim NewSim(bool user = true, uint seed = 1, bool hold = false, float half = 180f)
        {
            var cfg = new MatchConfig { UserControlled = user, HoldPauses = hold, HalfLength = half };
            return new MatchSim(cfg, seed);
        }

        static void Run(MatchSim sim, float seconds, MatchInput input = default)
        {
            int n = (int)(seconds / MatchSim.Dt);
            for (int i = 0; i < n; i++) sim.Step(input);
        }

        static void RunUntil(MatchSim sim, Func<bool> done, float maxSeconds)
        {
            int n = (int)(maxSeconds / MatchSim.Dt);
            for (int i = 0; i < n && !done(); i++) sim.Step(default);
        }

        static void SendKeepersAway(MatchSim sim)
        {
            for (int t = 0; t < 2; t++)
            {
                Footballer k = sim.Keeper(t);
                k.Pos = new Vector3(30f, 0f, MatchField.HalfwayZ);
                k.Stun = 10f;
            }
        }

        [Test]
        public void OverTheTouchline_ThrowInToTheOtherTeam()
        {
            MatchSim sim = NewSim();
            sim.DebugPlaceBall(new Vector3(33.5f, R, -50f), new Vector3(9f, 0f, 0f), MatchSim.PlayerId(1, 5));
            RunUntil(sim, () => sim.Phase == MatchPhase.Restart, 2f);
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.Restart));
            Assert.That(sim.Restart.Kind, Is.EqualTo(RestartKind.ThrowIn));
            Assert.That(sim.Restart.Team, Is.EqualTo(0));
            Assert.That(sim.Restart.Spot.X, Is.EqualTo(MatchField.HalfWidth).Within(0.01f));
        }

        [TestCase(0, RestartKind.GoalKick, 1)]
        [TestCase(1, RestartKind.Corner, 0)]
        public void OverTheGoalLine_AtYourEnd(int lastTouchTeam, RestartKind kind, int team)
        {
            MatchSim sim = NewSim();
            SendKeepersAway(sim);
            sim.DebugPlaceBall(new Vector3(12f, R, -1f), new Vector3(0f, 0f, 10f), MatchSim.PlayerId(lastTouchTeam, 6));
            RunUntil(sim, () => sim.Phase == MatchPhase.Restart, 2f);
            Assert.That(sim.Restart.Kind, Is.EqualTo(kind));
            Assert.That(sim.Restart.Team, Is.EqualTo(team));
            if (kind == RestartKind.Corner) Assert.That(Math.Abs(sim.Restart.Spot.X), Is.GreaterThan(MatchField.HalfWidth - 1f));
        }

        [Test]
        public void OverTheFarGoalLine_ByTheAttacker_GoalKick()
        {
            MatchSim sim = NewSim();
            SendKeepersAway(sim);
            sim.DebugPlaceBall(new Vector3(-12f, R, -104f), new Vector3(0f, 0f, -10f), MatchSim.PlayerId(1, 9));
            RunUntil(sim, () => sim.Phase == MatchPhase.Restart, 2f);
            Assert.That(sim.Restart.Kind, Is.EqualTo(RestartKind.GoalKick));
            Assert.That(sim.Restart.Team, Is.EqualTo(0));
            Assert.That(sim.Restart.Spot.Z, Is.LessThan(-95f));
        }

        [Test]
        public void Goal_CountsAndTheOtherTeamKicksOff()
        {
            MatchSim sim = NewSim();
            SendKeepersAway(sim);
            sim.DebugPlaceBall(new Vector3(1f, 1f, -2f), new Vector3(0f, 0f, 15f), MatchSim.PlayerId(0, 9));
            RunUntil(sim, () => sim.Phase == MatchPhase.Goal, 1f);
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.Goal));
            Assert.That(sim.Score[0], Is.EqualTo(1));
            Assert.That(sim.Stats.Goals.Count, Is.EqualTo(1));
            RunUntil(sim, () => sim.Phase == MatchPhase.KickOff, 6f);
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.KickOff));
            Assert.That(sim.Restart.Team, Is.EqualTo(1));
        }

        [Test]
        public void GoalAtTheFarEnd_CountsForTheAwayTeam()
        {
            MatchSim sim = NewSim();
            SendKeepersAway(sim);
            sim.DebugPlaceBall(new Vector3(-1f, 1f, -103f), new Vector3(0f, 0f, -15f), MatchSim.PlayerId(1, 9));
            RunUntil(sim, () => sim.Phase == MatchPhase.Goal, 1f);
            Assert.That(sim.Score[1], Is.EqualTo(1));
        }

        [Test]
        public void Clock_RunsThroughBothHalves()
        {
            MatchSim sim = NewSim(user: false, half: 6f);
            bool sawHalfTime = false;
            for (int i = 0; i < 60 * 60 && sim.Phase != MatchPhase.FullTime; i++)
            {
                sim.Step(default);
                if (sim.Phase == MatchPhase.HalfTime) sawHalfTime = true;
            }
            Assert.That(sawHalfTime, Is.True);
            Assert.That(sim.Half, Is.EqualTo(2));
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(sim.Minute, Is.EqualTo(90));
        }

        [Test]
        public void Clock_EndsTheHalfDuringARestart()
        {
            MatchSim sim = NewSim(user: true, half: 3f);
            RunUntil(sim, () => sim.Phase == MatchPhase.Live, 10f);
            sim.DebugPlaceBall(new Vector3(33.5f, R, -50f), new Vector3(9f, 0f, 0f), MatchSim.PlayerId(1, 5));
            RunUntil(sim, () => sim.Phase == MatchPhase.HalfTime, 10f);
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.HalfTime));
        }

        [Test]
        public void LooseBall_IsTakenByExactlyOnePlayer()
        {
            MatchSim sim = NewSim(user: false);
            var spot = new Vector3(0f, R, -40f);
            sim.DebugPlaceBall(spot, Vector3.Zero, -1);
            Footballer a = sim.Players[MatchSim.PlayerId(0, 6)];
            Footballer b = sim.Players[MatchSim.PlayerId(1, 6)];
            a.Pos = spot + new Vector3(-0.5f, -R, 0f);
            b.Pos = spot + new Vector3(0.5f, -R, 0f);
            sim.Step(default);
            Assert.That(sim.Owner, Is.EqualTo(a.Id).Or.EqualTo(b.Id));
            Assert.That(sim.Events.Count(e => e.Kind == MatchEventKind.Possession), Is.EqualTo(1));
        }

        [Test]
        public void FailedTacklesFromBehind_OftenFoul()
        {
            int fouls = 0, wins = 0, tries = 0;
            for (uint seed = 1; seed <= 200; seed++)
            {
                MatchSim sim = NewSim(seed: seed);
                RunUntil(sim, () => sim.Phase == MatchPhase.Live, 10f);
                Footballer carrier = sim.Players[MatchSim.PlayerId(1, 6)];
                Footballer tackler = sim.Players[MatchSim.PlayerId(0, 6)];
                carrier.Pos = new Vector3(0f, 0f, -50f);
                carrier.Dir = -Vector3.UnitZ;
                tackler.Pos = new Vector3(0f, 0f, -49.2f);
                tackler.TackleCooldown = 0f;
                sim.DebugGiveBall(carrier.Id);
                sim.Controlled = tackler.Id;
                sim.Step(new MatchInput { Tackle = true });
                tries++;
                if (sim.Events.Any(e => e.Kind == MatchEventKind.Foul)) fouls++;
                else if (sim.Owner != carrier.Id) wins++;
            }
            Assert.That(fouls, Is.GreaterThan(tries / 4));
            Assert.That(wins, Is.GreaterThan(tries / 10));
        }

        [Test]
        public void FoulInTheBox_IsAPenalty()
        {
            MatchSim sim = NewSim();
            RunUntil(sim, () => sim.Phase == MatchPhase.Live, 10f);
            Footballer carrier = sim.Players[MatchSim.PlayerId(1, 9)];
            carrier.Pos = new Vector3(3f, 0f, -96f);
            sim.DebugGiveBall(carrier.Id);
            sim.DebugFoul(carrier.Id, MatchSim.PlayerId(0, 2));
            Assert.That(sim.Restart.Kind, Is.EqualTo(RestartKind.Penalty));
            Assert.That(sim.Restart.Team, Is.EqualTo(1));
            Assert.That(sim.Restart.Spot.Z, Is.EqualTo(MatchField.FarGoalZ + MatchField.PenaltySpot).Within(0.01f));
        }

        [Test]
        public void YourFreeKickInRange_GoesToTheSwipe_AndScores()
        {
            MatchSim sim = NewSim(hold: true);
            RunUntil(sim, () => sim.Phase == MatchPhase.Live, 10f);
            Footballer carrier = sim.Players[MatchSim.PlayerId(0, 9)];
            carrier.Pos = new Vector3(5f, 0f, -24f);
            sim.DebugGiveBall(carrier.Id);
            sim.DebugFoul(carrier.Id, MatchSim.PlayerId(1, 2));
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.SwipeSetPiece));
            Assert.That(sim.PendingSetPiece.Kind, Is.EqualTo(RestartKind.FreeKick));
            Assert.That(sim.PendingSetPiece.BallPos.Z, Is.EqualTo(-24f).Within(1f));
            Assert.That(sim.PendingSetPiece.WallCount, Is.GreaterThan(0));
            sim.ResolveSetPiece(SetPieceOutcome.Goal);
            Assert.That(sim.Score[0], Is.EqualTo(1));
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.Goal));
        }

        [Test]
        public void YourSavedSetPiece_GivesTheKeeperTheBall()
        {
            MatchSim sim = NewSim(hold: true);
            RunUntil(sim, () => sim.Phase == MatchPhase.Live, 10f);
            Footballer carrier = sim.Players[MatchSim.PlayerId(0, 9)];
            carrier.Pos = new Vector3(0f, 0f, -8f);
            sim.DebugGiveBall(carrier.Id);
            sim.DebugFoul(carrier.Id, MatchSim.PlayerId(1, 2));
            Assert.That(sim.PendingSetPiece.Kind, Is.EqualTo(RestartKind.Penalty));
            sim.ResolveSetPiece(SetPieceOutcome.Saved);
            Assert.That(sim.Phase, Is.EqualTo(MatchPhase.Restart));
            Assert.That(sim.Restart.Kind, Is.EqualTo(RestartKind.KeeperBall));
            Assert.That(sim.Restart.Team, Is.EqualTo(1));
        }

        [Test]
        public void Keeper_SavesAShotStraightAtHim()
        {
            int saved = 0;
            for (uint seed = 1; seed <= 20; seed++)
            {
                MatchSim sim = NewSim(seed: seed);
                RunUntil(sim, () => sim.Phase == MatchPhase.Live, 10f);
                Footballer k = sim.Keeper(1);
                k.Pos = new Vector3(0f, 0f, -0.8f);
                var from = new Vector3(0f, R, -16f);
                sim.DebugKick(MatchSim.PlayerId(0, 9), Kicks.Shot(from, 0, 0f, 1.0f, 0.3f, 0f), MatchEventKind.Shot);
                RunUntil(sim, () => sim.Phase != MatchPhase.Live || sim.Keeper(1).Holding, 2.5f);
                if (sim.Score[0] == 0) saved++;
            }
            Assert.That(saved, Is.GreaterThanOrEqualTo(18));
        }
    }
}
