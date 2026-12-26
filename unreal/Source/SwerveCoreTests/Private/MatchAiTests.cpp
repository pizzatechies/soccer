#include <algorithm>
#include <cstdio>

#include "SwerveCore/Match/Field.h"
#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/MatchTestUtil.h"

namespace Swerve::MatchAiTests {

static void ParkTeam(MatchSim& Sim, int Team) {
  for (int S = 0; S < 11; S++) {
    Footballer& P = Sim.Players[MatchSim::PlayerId(Team, S)];
    P.Pos = V3(-30 + S * 2, 0, -100);
    P.Stun = 30;
  }
}

SW_TEST("Match AI and controls", "moves your player with the stick") {
  MatchSim Sim = NewSim();
  RunUntilLive(Sim);
  const Footballer& C = Sim.Players[Sim.Controlled()];
  const double X0 = C.Pos.X;
  MatchInput Input;
  Input.Move = V3(1, 0, 0);
  for (int I = 0; I < 60; I++) Sim.Step(Input);
  SW_TRUE(C.Pos.X - X0 > 3);
}

SW_TEST("Match AI and controls", "completes a pass to a free teammate") {
  MatchSim Sim = NewSim();
  RunUntilLive(Sim);
  ParkTeam(Sim, 1);
  Footballer& C = Sim.Players[MatchSim::PlayerId(0, 6)];
  Footballer& M = Sim.Players[MatchSim::PlayerId(0, 9)];
  C.Pos = V3(0, 0, -50);
  M.Pos = V3(0, 0, -36);
  Sim.DebugGiveBall(C.Id);
  Sim.SetControlled(C.Id);
  MatchInput Input;
  Input.Move = V3(0, 0, 1);
  Input.bPass = true;
  Sim.Step(Input);
  for (int I = 0; I < 240 && Sim.Owner != M.Id; I++) Sim.Step();
  SW_EQ(Sim.Owner, M.Id);
  SW_EQ(Sim.Controlled(), M.Id);
}

SW_TEST("Match AI and controls", "switches to the player nearest the ball") {
  MatchSim Sim = NewSim();
  RunUntilLive(Sim);
  Footballer& Carrier = Sim.Players[MatchSim::PlayerId(1, 9)];
  Carrier.Pos = V3(10, 0, -70);
  Sim.DebugGiveBall(Carrier.Id);
  Footballer& Near = Sim.Players[MatchSim::PlayerId(0, 3)];
  Near.Pos = V3(11, 0, -72);
  Sim.SetControlled(MatchSim::PlayerId(0, 10));
  MatchInput Input;
  Input.bSwitch = true;
  Sim.Step(Input);
  SW_EQ(Sim.Controlled(), Near.Id);
}

SW_TEST("Match AI and controls", "shoots when you let go of shoot") {
  MatchSim Sim = NewSim();
  RunUntilLive(Sim);
  ParkTeam(Sim, 1);
  Footballer& C = Sim.Players[MatchSim::PlayerId(0, 9)];
  C.Pos = V3(0, 0, -18);
  C.Dir = V3(0, 0, 1);
  Sim.DebugGiveBall(C.Id);
  Sim.SetControlled(C.Id);
  MatchInput Input;
  Input.bShootHeld = true;
  for (int I = 0; I < 30; I++) Sim.Step(Input);
  SW_TRUE(Sim.ShootCharge() > 0.3);
  Sim.Step();
  SW_EQ(Sim.Owner, -1);
  SW_EQ(Sim.Stats.Shots[0], 1);
  SW_TRUE(Sim.Ball.Velocity().Z > 10);
}

SW_TEST("Match AI and controls", "plays the same match for the same seed") {
  const MatchSim A = PlayWholeMatch(Ctx, 42, 60), B = PlayWholeMatch(Ctx, 42, 60);
  SW_EQ(A.Score, B.Score);
  SW_EQ(A.Ball.Position(), B.Ball.Position());
}

SW_TEST("Match AI and controls", "plays plausible AI matches") {
  constexpr int N = 20;
  double Goals = 0, Shots0 = 0, Shots1 = 0, Poss0 = 0, Poss1 = 0;
  int MaxGoals = 0;
  for (uint32_t Seed = 1; Seed <= N; Seed++) {
    const MatchSim Sim = PlayWholeMatch(Ctx, Seed, 180);
    const int G = Sim.Score[0] + Sim.Score[1];
    Goals += G;
    MaxGoals = std::max(MaxGoals, G);
    Shots0 += Sim.Stats.Shots[0];
    Shots1 += Sim.Stats.Shots[1];
    Poss0 += Sim.Stats.Possession[0];
    Poss1 += Sim.Stats.Possession[1];
  }
  const double Share = Poss0 / (Poss0 + Poss1);
  std::printf("  goals/match %.1f max %d shots %.1f v %.1f possession %.2f\n", Goals / N, MaxGoals, Shots0 / N, Shots1 / N, Share);
  SW_TRUE(Goals / N >= 1);
  SW_TRUE(Goals / N <= 8);
  SW_TRUE(MaxGoals <= 15);
  SW_TRUE(Shots0 / N >= 2);
  SW_TRUE(Shots1 / N >= 2);
  SW_TRUE(Share > 0.3);
  SW_TRUE(Share < 0.7);
}

static Value Sample(const MatchSim& Sim, int Step) {
  Value Players = Value::Array();
  for (const Footballer& P : Sim.Players) Players.Add(Value::Object().Set("pos", ToValue(P.Pos)).Set("vel", ToValue(P.Vel)));
  return Value::Object()
      .Set("step", Value::FromNumber(Step))
      .Set("phase", Value::FromString(ToString(Sim.Phase)))
      .Set("clock", Value::FromNumber(Sim.Clock))
      .Set("score", Value::Array().Add(Value::FromNumber(Sim.Score[0])).Add(Value::FromNumber(Sim.Score[1])))
      .Set("owner", Value::FromNumber(Sim.Owner))
      .Set("ball", Value::Object().Set("p", ToValue(Sim.Ball.Position())).Set("v", ToValue(Sim.Ball.Velocity())))
      .Set("players", std::move(Players));
}

SW_TEST("Golden", "match") {
  const Value* Fixture = LoadFixture(Ctx, "match.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 3);
  for (int I = 0; I < static_cast<int>(Fixture->Items().size()); I++) {
    if (SkipEdgeCase(Ctx, "match.json", I)) continue;
    const Value& Entry = Fixture->Items()[static_cast<size_t>(I)];
    const uint32_t Seed = static_cast<uint32_t>(*Entry.Get("seed")->Number());
    MatchConfig Config;
    Config.bUserControlled = false;
    MatchSim Sim(Config, Seed);
    Value Samples = Value::Array(), Events = Value::Array();
    Samples.Add(Sample(Sim, 0));
    for (int Step = 1; Step <= 600; Step++) {
      Sim.Step();
      for (const MatchEvent& E : Sim.Events) {
        Events.Add(Value::Object()
            .Set("step", Value::FromNumber(Step))
            .Set("kind", Value::FromString(ToString(E.Kind)))
            .Set("team", Value::FromNumber(E.Team))
            .Set("player", Value::FromNumber(E.Player)));
      }
      if (Step % 30 == 0) Samples.Add(Sample(Sim, Step));
    }
    const std::string Path = "match seed " + std::to_string(Seed);
    ExpectSame(Ctx, Events, *Entry.Get("events"), Path + ".events");
    ExpectSame(Ctx, Samples, *Entry.Get("samples"), Path + ".samples");
  }
}

}  // namespace Swerve::MatchAiTests
