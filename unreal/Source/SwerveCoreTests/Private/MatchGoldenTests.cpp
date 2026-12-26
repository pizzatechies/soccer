#include <algorithm>
#include <array>
#include <cmath>
#include <string>

#include "SwerveCore/Match/Field.h"
#include "SwerveCore/Match/Kicks.h"
#include "SwerveCore/Match/MatchSim.h"
#include "SwerveCore/Rng.h"
#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::MatchGoldenTests {

static Value Pair(const std::array<int, 2>& Counts) { return Value::Array().Add(Value::FromNumber(Counts[0])).Add(Value::FromNumber(Counts[1])); }

static Value Spot(int Step, const V3& P) {
  return Value::Array().Add(Value::FromNumber(Step)).Add(Value::FromNumber(P.X)).Add(Value::FromNumber(P.Y)).Add(Value::FromNumber(P.Z));
}

/** Plays match N of matches() in tools/golden.ts. The made-up thumb draws its random numbers in the same order. */
static Value Play(int N) {
  Rng Thumb(5000u + static_cast<uint32_t>(N));
  const auto Pick = [&Thumb](uint32_t Count) { return static_cast<int>(Thumb.NextUInt() % Count); };
  MatchConfig Config;
  Config.Home = Clubs::League()[static_cast<size_t>(Pick(16))];
  Config.Away = Clubs::League()[static_cast<size_t>(Pick(16))];
  if (N % 2 != 0) {
    std::vector<double> Skills;
    for (int I = 0; I < 11; I++) Skills.push_back(0.4 + Pick(60) / 100.0);
    Config.HomeSkills = Skills;
  }
  const bool bHoldPauses = N % 3 == 0;
  Config.HalfLength = 60;
  Config.bHoldPauses = bHoldPauses;
  Config.bSwipeSetPieces = N % 4 != 3;
  MatchSim Sim(Config, 100u + static_cast<uint32_t>(N));

  Value Log = Value::Array(), Balls = Value::Array();
  MatchInput Input;
  int Charge = 0, Wait = 0, Step = 0;
  for (; Step < 20000 && Sim.Phase != MatchPhase::FullTime; Step++) {
    if (Step % 20 == 0) {
      const double X = Pick(201) - 100;
      const double Z = Pick(201) - 70;
      Input.Move = V3(X, 0, Z).Mul(1 / std::max(100.0, std::sqrt(X * X + Z * Z)));
      Input.bSprint = Pick(2) == 0;
      Input.bPressHeld = Pick(3) == 0;
    }
    Input.bPass = Pick(70) == 0;
    Input.bThrough = Pick(110) == 0;
    Input.bTackle = Pick(30) == 0;
    Input.bSwitch = Pick(90) == 0;
    if (Charge > 0) Charge--;
    else if (Pick(80) == 0) Charge = 5 + Pick(60);
    Input.bShootHeld = Charge > 0;
    const bool bHeld = bHoldPauses && (Sim.Phase == MatchPhase::Goal || Sim.Phase == MatchPhase::HalfTime);
    Wait = Sim.Phase == MatchPhase::SwipeSetPiece || bHeld ? Wait + 1 : 0;
    if (Wait == 40) {
      Wait = 0;
      if (Sim.Phase == MatchPhase::SwipeSetPiece) {
        const SetPiece& S = Sim.PendingSetPiece;
        Balls.Add(Spot(Step, S.BallPos));
        Log.Add(Value::FromString(std::to_string(Step) + " swipe " + ToString(S.Kind) + " wall " + std::to_string(S.WallCount) +
                                  " taker " + std::to_string(S.Taker)));
        constexpr SetPieceOutcome Outcomes[] = {SetPieceOutcome::Goal, SetPieceOutcome::Saved, SetPieceOutcome::Missed};
        Sim.ResolveSetPiece(Outcomes[Pick(3)]);
      } else if (Sim.Phase == MatchPhase::Goal) {
        Sim.ContinueAfterGoal();
      } else {
        Sim.ContinueAfterHalfTime();
      }
    }
    if (Step % 450 == 449 && Sim.Phase == MatchPhase::Live) {
      const int Situation = Pick(6);
      const int Team = Pick(2);
      const int Side = Pick(2) != 0 ? 1 : -1;
      const int Across = Pick(37) - 18;
      const int Out = 4 + Pick(27);
      Footballer& Striker = Sim.Players[MatchSim::PlayerId(Team, 9)];
      if (Situation == 0) {
        const int Last = Pick(2);
        Sim.DebugPlaceBall(MatchField::ToEnd(V3(Side * 12, 0.11, -1), Team), MatchField::DirToEnd(V3(0, 0, 10), Team),
                           MatchSim::PlayerId(Last, 6));
      } else if (Situation == 1) {
        const int Down = Pick(85);
        Sim.DebugPlaceBall(V3(Side * 33.5, 0.11, -10 - Down), V3(Side * 9, 0, 0), MatchSim::PlayerId(Team, 5));
      } else {
        Striker.Pos = MatchField::ToEnd(V3(Across, 0, -Out), Team);
        if (Situation == 5) {
          const int AimX = Pick(61);
          const int AimY = Pick(24);
          const int Power = Pick(101);
          Sim.DebugKick(Striker.Id, Kicks::Shot(MatchField::ToEnd(V3(Across, 0.11, -Out), Team), Team, (AimX - 30) / 10.0, AimY / 10.0, Power / 100.0, 0),
                        MatchEventKind::Shot);
        } else {
          Sim.DebugGiveBall(Striker.Id);
        }
        if (Situation == 2 || Situation == 3) Sim.DebugFoul(Striker.Id, MatchSim::PlayerId(1 - Team, 2));
      }
      Log.Add(Value::FromString(std::to_string(Step) + " situation " + std::to_string(Situation)));
    }
    Sim.Step(Input);
    for (const MatchEvent& E : Sim.Events) {
      Log.Add(Value::FromString(std::to_string(Step) + " " + ToString(E.Kind) + " " + std::to_string(E.Team) + " " +
                                std::to_string(E.Player) + " " + std::to_string(Sim.Controlled())));
    }
    if (Step % 240 == 0) Balls.Add(Spot(Step, Sim.Ball.Position()));
  }

  Value Goals = Value::Array();
  for (const GoalRecord& G : Sim.Stats.Goals)
    Goals.Add(Value::Array().Add(Value::FromNumber(G.Team)).Add(Value::FromNumber(G.Minute)).Add(Value::FromNumber(G.Number)));
  return Value::Object()
      .Set("n", Value::FromNumber(N))
      .Set("steps", Value::FromNumber(Step))
      .Set("score", Value::Array().Add(Value::FromNumber(Sim.Score[0])).Add(Value::FromNumber(Sim.Score[1])))
      .Set("shots", Pair(Sim.Stats.Shots))
      .Set("onTarget", Pair(Sim.Stats.OnTarget))
      .Set("fouls", Pair(Sim.Stats.Fouls))
      .Set("corners", Pair(Sim.Stats.Corners))
      .Set("possession", Value::Array().Add(Value::FromNumber(Sim.Stats.Possession[0])).Add(Value::FromNumber(Sim.Stats.Possession[1])))
      .Set("goals", std::move(Goals))
      .Set("balls", std::move(Balls))
      .Set("log", std::move(Log));
}

SW_TEST("Golden", "whole matches with your controls") {
  const Value* Fixture = LoadFixture(Ctx, "matches.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 24);
  for (int N = 0; N < static_cast<int>(Fixture->Items().size()); N++) {
    if (SkipEdgeCase(Ctx, "matches.json", N)) continue;
    ExpectSame(Ctx, Play(N), Fixture->Items()[static_cast<size_t>(N)], "matches[" + std::to_string(N) + "]");
  }
}

}  // namespace Swerve::MatchGoldenTests
