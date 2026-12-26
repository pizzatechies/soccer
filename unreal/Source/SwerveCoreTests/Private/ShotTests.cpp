#include <cmath>

#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/TestUtil.h"

namespace Swerve::ShotTests {

SW_TEST("ShotSimulator", "scores a straight shot into the opening") {
  const ShotSimulator Sim = Shoot(OpenGoal(Spot20), V3(1, 1.2, 0), 25);
  SW_EQ(Sim.bResolved, true);
  SW_EQ(Sim.Report.bIsGoal, true);
  SW_EQ(Sim.Report.Miss, MissKind::None);
  SW_EQ(HasEvent(Sim, ShotEventKind::Kick), true);
  SW_EQ(HasEvent(Sim, ShotEventKind::Goal), true);
  SW_EQ(HasEvent(Sim, ShotEventKind::NetHit), true);
}

SW_TEST("ShotSimulator", "calls a shot wide of the post wide") {
  const ShotSimulator Sim = Shoot(OpenGoal(Spot20), V3(5, 1, 0), 25);
  SW_EQ(Sim.Report.bIsGoal, false);
  SW_EQ(Sim.Report.Miss, MissKind::Wide);
}

SW_TEST("ShotSimulator", "calls a shot over the bar over") {
  SW_EQ(Shoot(OpenGoal(Spot20), V3(0, 3.5, 0), 25).Report.Miss, MissKind::Over);
}

SW_TEST("ShotSimulator", "records the post") {
  const ShotSimulator Sim = Shoot(OpenGoal(Spot20), V3(Pitch::GoalHalfWidth + Pitch::PostRadius, 1.2, 0), 25);
  SW_EQ(Sim.bResolved, true);
  SW_EQ(Sim.Report.bTouchedPost, true);
  SW_EQ(HasEvent(Sim, ShotEventKind::Post), true);
  if (!Sim.Report.bIsGoal) SW_EQ(Sim.Report.Miss, MissKind::Post);
}

SW_TEST("ShotSimulator", "records the crossbar") {
  const ShotSimulator Sim = Shoot(OpenGoal(Spot20), V3(0, Pitch::GoalHeight + Pitch::PostRadius, 0), 25);
  SW_EQ(Sim.Report.bTouchedPost, true);
  SW_EQ(HasEvent(Sim, ShotEventKind::Crossbar), true);
}

SW_TEST("ShotSimulator", "blocks a drive into the wall") {
  ShotSetup Setup = OpenGoal(Spot20);
  Setup.Wall = Wall(Spot20.Z + Pitch::WallDistance, {-0.55, 0, 0.55});
  const ShotSimulator Sim = Shoot(Setup, V3(0, 0.5, 0), 30);
  SW_EQ(Sim.Report.bHitWall, true);
  SW_EQ(Sim.Report.bIsGoal, false);
  SW_EQ(Sim.Report.Miss, MissKind::Blocked);
  SW_EQ(HasEvent(Sim, ShotEventKind::WallBlock), true);
}

SW_TEST("ShotSimulator", "curls a shot around the wall") {
  ShotSetup Setup = OpenGoal(Spot20);
  Setup.Wall = Wall(Spot20.Z + Pitch::WallDistance, {-1.1, -0.55, 0});
  const ShotSimulator Sim = Shoot(Setup, V3(-1.5, 1.3, 0), 24, 1);
  SW_EQ(Sim.Report.bHitWall, false);
  SW_EQ(Sim.Report.bIsGoal, true);
}

SW_TEST("ShotSimulator", "reports crossing point, speed and bend") {
  const ShotSimulator Sim = Shoot(OpenGoal(Spot20), V3(-2, 1.6, 0), 25);
  SW_REQUIRE(Sim.Report.Crossing.has_value());
  SW_NEAR(Sim.Report.Crossing->X, -2, 0.5);
  SW_TRUE(std::fabs(Sim.Report.Crossing->X + 2) < 0.2);
  SW_TRUE(std::fabs(Sim.Report.Crossing->Y - 1.6) < 0.2);
  SW_TRUE(Sim.Report.SpeedAtLine > 15);
  SW_TRUE(Sim.Report.SpeedAtLine < 25);
  SW_TRUE(Sim.Report.CurlBend < 0.3);
  SW_TRUE(Shoot(OpenGoal(Spot20), V3(2, 1.4, 0), 25, 1).Report.CurlBend > 1);
}

SW_TEST("ShotSimulator", "always resolves within the time limit") {
  const ShotSetup Setup = OpenGoal(V3(0, Pitch::BallRadius, -25));
  ShotSimulator Sim(Setup);
  Sim.Kick(MakeBall(Setup.BallStart, V3(0, 0, 3)));
  for (int I = 0; I < 300; I++) Sim.Advance(1.0 / 60);
  SW_EQ(Sim.bResolved, true);
  SW_EQ(Sim.Report.Miss, MissKind::Short);
  SW_TRUE(Sim.ResolvedAt <= ShotSimulator::TimeLimit + 0.01);
  ShotSimulator Roof(OpenGoal(V3(0, 3.5, 0.8)));
  Roof.Kick(MakeBall(V3(0, 3.5, 0.8)));
  for (int I = 0; I < 300; I++) Roof.Advance(1.0 / 60);
  SW_EQ(Roof.bResolved, true);
  SW_EQ(Roof.Report.bIsGoal, false);
}

SW_TEST("ShotSimulator", "reports a target hit") {
  ShotSetup Setup = OpenGoal(Spot20);
  Setup.Targets = {{3.1, 1.95, 0.5}};
  const ShotSimulator Hit = Shoot(Setup, V3(3.1, 1.95, 0), 28);
  SW_EQ(Hit.Report.bIsGoal, true);
  SW_EQ(Hit.Report.TargetHit, 0);
  const ShotSimulator Miss = Shoot(Setup, V3(-2, 1, 0), 28);
  SW_EQ(Miss.Report.bIsGoal, true);
  SW_EQ(Miss.Report.TargetHit, -1);
}

SW_TEST("ShotSimulator", "makes the wall jump and land") {
  SW_EQ(ShotSimulator::WallJump(0), 0.0);
  SW_TRUE(ShotSimulator::WallJump(0.4) > 0.3);
  SW_EQ(ShotSimulator::WallJump(1), 0.0);
}

SW_TEST("ShotSimulator", "does nothing before the kick") {
  ShotSimulator Sim(OpenGoal(Spot20));
  Sim.Advance(1);
  SW_EQ(Sim.bResolved, false);
  SW_EQ(Sim.Events.size(), 0);
  SW_EQ(Sim.Ball.P, Spot20);
}

SW_TEST("Golden", "shots") {
  const Value* Fixture = LoadFixture(Ctx, "shots.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 500);
  for (int I = 0; I < static_cast<int>(Fixture->Items().size()); I++) {
    if (SkipEdgeCase(Ctx, "shots.json", I)) continue;
    const Value& Entry = Fixture->Items()[static_cast<size_t>(I)];
    const std::string Path = "shots[" + std::to_string(I) + "]";
    const GoldenKick Kick = ReplayGoldenKick(I);
    // The way there first, so a difference points at the step it starts in.
    ExpectSame(Ctx, ToValue(Kick.Target), *Entry.Get("target"), Path + ".target");
    SW_EQ(Kick.Power, *Entry.Get("power")->Number());
    SW_EQ(Kick.Curl, *Entry.Get("curl")->Number());
    ExpectSame(Ctx, ToValue(Kick.Sim.Report), *Entry.Get("report"), Path + ".report");
    Value Events = Value::Array();
    for (const ShotEvent& E : Kick.Sim.Events) Events.Add(ToValue(E));
    ExpectSame(Ctx, Events, *Entry.Get("events"), Path + ".events");
    SW_NEAR(Kick.Sim.Time, *Entry.Get("time")->Number(), 1e-6);
  }
}

}  // namespace Swerve::ShotTests
