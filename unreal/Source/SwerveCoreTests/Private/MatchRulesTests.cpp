#include <algorithm>
#include <cmath>

#include "SwerveCore/Match/Field.h"
#include "SwerveCore/Match/Kicks.h"
#include "SwerveCore/Pitch.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/MatchTestUtil.h"

namespace Swerve::MatchRulesTests {

namespace F = MatchField;
static constexpr double R = Pitch::BallRadius;

static void SendKeepersAway(MatchSim& Sim) {
  for (int T = 0; T < 2; T++) {
    Footballer& K = Sim.Keeper(T);
    K.Pos = V3(30, 0, F::HalfwayZ);
    K.Stun = 10;
  }
}

static long Count(const MatchSim& Sim, MatchEventKind Kind) {
  return static_cast<long>(std::count_if(Sim.Events.begin(), Sim.Events.end(), [Kind](const MatchEvent& E) { return E.Kind == Kind; }));
}

static void RunUntilPhase(MatchSim& Sim, MatchPhase Phase, double MaxSeconds) {
  RunUntil(Sim, [&Sim, Phase] { return Sim.Phase == Phase; }, MaxSeconds);
}

SW_TEST("Match rules", "gives a throw-in to the other team") {
  MatchSim Sim = NewSim();
  Sim.DebugPlaceBall(V3(33.5, R, -50), V3(9, 0, 0), MatchSim::PlayerId(1, 5));
  RunUntilPhase(Sim, MatchPhase::Restart, 2);
  SW_EQ(Sim.Restart.Kind, RestartKind::ThrowIn);
  SW_EQ(Sim.Restart.Team, 0);
  SW_NEAR(Sim.Restart.Spot.X, F::HalfWidth, 0.005);
}

SW_TEST("Match rules", "gives a goal kick or a corner for a ball over your goal line") {
  struct Row { int LastTeam; RestartKind Kind; int Team; };
  for (const Row& Case : {Row{0, RestartKind::GoalKick, 1}, Row{1, RestartKind::Corner, 0}}) {
    Ctx.Row = "after team " + std::to_string(Case.LastTeam) + " touched: " + ToString(Case.Kind);
    MatchSim Sim = NewSim();
    SendKeepersAway(Sim);
    Sim.DebugPlaceBall(V3(12, R, -1), V3(0, 0, 10), MatchSim::PlayerId(Case.LastTeam, 6));
    RunUntilPhase(Sim, MatchPhase::Restart, 2);
    SW_EQ(Sim.Restart.Kind, Case.Kind);
    SW_EQ(Sim.Restart.Team, Case.Team);
  }
}

SW_TEST("Match rules", "gives a goal kick at the far end") {
  MatchSim Sim = NewSim();
  SendKeepersAway(Sim);
  Sim.DebugPlaceBall(V3(-12, R, -104), V3(0, 0, -10), MatchSim::PlayerId(1, 9));
  RunUntilPhase(Sim, MatchPhase::Restart, 2);
  SW_EQ(Sim.Restart.Kind, RestartKind::GoalKick);
  SW_EQ(Sim.Restart.Team, 0);
  SW_TRUE(Sim.Restart.Spot.Z < -95);
}

SW_TEST("Match rules", "counts a goal, then the other team kicks off") {
  MatchSim Sim = NewSim();
  SendKeepersAway(Sim);
  Sim.DebugPlaceBall(V3(1, 1, -2), V3(0, 0, 15), MatchSim::PlayerId(0, 9));
  RunUntilPhase(Sim, MatchPhase::Goal, 1);
  SW_EQ(Sim.Score[0], 1);
  SW_EQ(Sim.Stats.Goals.size(), 1);
  RunUntilPhase(Sim, MatchPhase::KickOff, 6);
  SW_EQ(Sim.Phase, MatchPhase::KickOff);
  SW_EQ(Sim.Restart.Team, 1);
}

SW_TEST("Match rules", "counts a goal at the far end for the away team") {
  MatchSim Sim = NewSim();
  SendKeepersAway(Sim);
  Sim.DebugPlaceBall(V3(-1, 1, -103), V3(0, 0, -15), MatchSim::PlayerId(1, 9));
  RunUntilPhase(Sim, MatchPhase::Goal, 1);
  SW_EQ(Sim.Score[1], 1);
}

SW_TEST("Match rules", "runs the clock through both halves") {
  MatchSim Sim = NewSim({.bUser = false, .Half = 6});
  bool bSawHalfTime = false;
  for (int I = 0; I < 3600 && Sim.Phase != MatchPhase::FullTime; I++) {
    Sim.Step();
    if (Sim.Phase == MatchPhase::HalfTime) bSawHalfTime = true;
  }
  SW_EQ(bSawHalfTime, true);
  SW_EQ(Sim.Half, 2);
  SW_EQ(Sim.Minute(), 90);
}

SW_TEST("Match rules", "ends the half during a restart") {
  MatchSim Sim = NewSim({.Half = 3});
  RunUntilLive(Sim);
  Sim.DebugPlaceBall(V3(33.5, R, -50), V3(9, 0, 0), MatchSim::PlayerId(1, 5));
  RunUntilPhase(Sim, MatchPhase::HalfTime, 10);
  SW_EQ(Sim.Phase, MatchPhase::HalfTime);
}

SW_TEST("Match rules", "gives a loose ball to exactly one player") {
  MatchSim Sim = NewSim({.bUser = false});
  Sim.DebugPlaceBall(V3(0, R, -40), V3(), -1);
  const int A = MatchSim::PlayerId(0, 6), B = MatchSim::PlayerId(1, 6);
  Sim.Players[A].Pos = V3(-0.5, 0, -40);
  Sim.Players[B].Pos = V3(0.5, 0, -40);
  Sim.Step();
  SW_TRUE(Sim.Owner == A || Sim.Owner == B);
  SW_EQ(Count(Sim, MatchEventKind::Possession), 1);
}

SW_TEST("Match rules", "often fouls on tackles from behind") {
  int Fouls = 0, Wins = 0, Tries = 0;
  for (uint32_t Seed = 1; Seed <= 200; Seed++) {
    MatchSim Sim = NewSim({.Seed = Seed});
    RunUntilLive(Sim);
    Footballer& Carrier = Sim.Players[MatchSim::PlayerId(1, 6)];
    Footballer& Tackler = Sim.Players[MatchSim::PlayerId(0, 6)];
    Carrier.Pos = V3(0, 0, -50);
    Carrier.Dir = V3(0, 0, -1);
    Tackler.Pos = V3(0, 0, -49.2);
    Tackler.TackleCooldown = 0;
    Sim.DebugGiveBall(Carrier.Id);
    Sim.SetControlled(Tackler.Id);
    MatchInput Input;
    Input.bTackle = true;
    Sim.Step(Input);
    Tries++;
    if (Count(Sim, MatchEventKind::Foul) > 0) Fouls++;
    else if (Sim.Owner != Carrier.Id) Wins++;
  }
  SW_TRUE(Fouls > Tries / 4);
  SW_TRUE(Wins > Tries / 10);
}

SW_TEST("Match rules", "gives a penalty for a foul in the box") {
  MatchSim Sim = NewSim();
  RunUntilLive(Sim);
  Footballer& Carrier = Sim.Players[MatchSim::PlayerId(1, 9)];
  Carrier.Pos = V3(3, 0, -96);
  Sim.DebugGiveBall(Carrier.Id);
  Sim.DebugFoul(Carrier.Id, MatchSim::PlayerId(0, 2));
  SW_EQ(Sim.Restart.Kind, RestartKind::Penalty);
  SW_EQ(Sim.Restart.Team, 1);
  SW_NEAR(Sim.Restart.Spot.Z, F::FarGoalZ + F::PenaltySpot, 0.005);
}

SW_TEST("Match rules", "sends your free kick in range to the swipe") {
  MatchSim Sim = NewSim({.bHold = true});
  RunUntilLive(Sim);
  Footballer& Carrier = Sim.Players[MatchSim::PlayerId(0, 9)];
  Carrier.Pos = V3(5, 0, -24);
  Sim.DebugGiveBall(Carrier.Id);
  Sim.DebugFoul(Carrier.Id, MatchSim::PlayerId(1, 2));
  SW_EQ(Sim.Phase, MatchPhase::SwipeSetPiece);
  SW_EQ(Sim.PendingSetPiece.Kind, RestartKind::FreeKick);
  SW_TRUE(std::fabs(Sim.PendingSetPiece.BallPos.Z + 24) < 1);
  SW_TRUE(Sim.PendingSetPiece.WallCount > 0);
  Sim.ResolveSetPiece(SetPieceOutcome::Goal);
  SW_EQ(Sim.Score[0], 1);
  SW_EQ(Sim.Phase, MatchPhase::Goal);
}

SW_TEST("Match rules", "gives the keeper the ball after a saved set piece") {
  MatchSim Sim = NewSim({.bHold = true});
  RunUntilLive(Sim);
  Footballer& Carrier = Sim.Players[MatchSim::PlayerId(0, 9)];
  Carrier.Pos = V3(0, 0, -8);
  Sim.DebugGiveBall(Carrier.Id);
  Sim.DebugFoul(Carrier.Id, MatchSim::PlayerId(1, 2));
  SW_EQ(Sim.PendingSetPiece.Kind, RestartKind::Penalty);
  Sim.ResolveSetPiece(SetPieceOutcome::Saved);
  SW_EQ(Sim.Phase, MatchPhase::Restart);
  SW_EQ(Sim.Restart.Kind, RestartKind::KeeperBall);
  SW_EQ(Sim.Restart.Team, 1);
}

SW_TEST("Match rules", "lets the keeper save a shot straight at him") {
  int Saved = 0;
  for (uint32_t Seed = 1; Seed <= 20; Seed++) {
    MatchSim Sim = NewSim({.Seed = Seed});
    RunUntilLive(Sim);
    Sim.Keeper(1).Pos = V3(0, 0, -0.8);
    Sim.DebugKick(MatchSim::PlayerId(0, 9), Kicks::Shot(V3(0, R, -16), 0, 0, 1, 0.3, 0), MatchEventKind::Shot);
    RunUntil(Sim, [&Sim] { return Sim.Phase != MatchPhase::Live || Sim.Keeper(1).bHolding; }, 2.5);
    if (Sim.Score[0] == 0) Saved++;
  }
  SW_TRUE(Saved >= 18);
}

}  // namespace Swerve::MatchRulesTests
