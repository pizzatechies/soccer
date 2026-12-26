#include <cmath>

#include "SwerveCore/Solver.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/TestUtil.h"

namespace Swerve::KeeperTests {

SW_TEST("KeeperBrain", "holds position before reacting") {
  KeeperBrain Brain(MidKeeper(), 0.4, Rng(1));
  Brain.Update(0.2, 1.0 / 480, MakeBall(Spot20, V3(3, 2, 25)), V3());
  SW_EQ(Brain.Pose.X, 0.4);
  SW_EQ(Brain.Pose.Dive01, 0.0);
  SW_EQ(Brain.bReacting, false);
}

SW_TEST("KeeperBrain", "saves a soft central shot") {
  for (uint32_t Seed = 1; Seed <= 10; Seed++) {
    Ctx.Row = "seed " + std::to_string(Seed);
    const ShotSimulator Sim = Shoot(WithKeeper(V3(0, Pitch::BallRadius, -18), MidKeeper(), Seed), V3(0.5, 1, 0), 15);
    SW_EQ(Sim.Report.bIsGoal, false);
    SW_EQ(Sim.Report.Miss, MissKind::Saved);
    SW_EQ(Sim.Report.bTouchedKeeper, true);
  }
}

SW_TEST("KeeperBrain", "is beaten by a full-power top corner") {
  for (uint32_t Seed = 1; Seed <= 10; Seed++) {
    Ctx.Row = "seed " + std::to_string(Seed);
    SW_EQ(Shoot(WithKeeper(Spot20, MidKeeper(), Seed), V3(3.25, 2.15, 0), 32).Report.bIsGoal, true);
  }
}

SW_TEST("KeeperBrain", "never slides or rolls past his limits") {
  ShotSimulator Sim(WithKeeper(Spot20, MidKeeper(), 3));
  Sim.Kick(ShotSolver::Solve(Spot20, V3(-3.4, 0.4, 0), 26, 0));
  for (int I = 0; I < 240; I++) {
    Sim.Advance(1.0 / 120);
    const KeeperBrain& K = *Sim.Setup.Keeper;
    SW_TRUE(std::fabs(K.Pose.X - K.HomeX) <= MidKeeper().SlideMax + 1e-4);
    SW_TRUE(std::fabs(K.Pose.Roll) <= KeeperBrain::MaxRoll + 1e-4);
  }
}

SW_TEST("KeeperBrain", "tracks a curler better with a high curl read") {
  const auto ErrorFor = [&Ctx](double CurlRead) {
    KeeperSkill Skill = MidKeeper();
    Skill.ErrorStd = 0;
    Skill.CurlRead = CurlRead;
    ShotSimulator Sim(WithKeeper(Spot20, Skill, 5));
    Sim.Kick(ShotSolver::Solve(Spot20, V3(2.5, 1.4, 0), 22, 1));
    for (int I = 0; I < 24; I++) Sim.Advance(1.0 / 60);
    SW_EQ(Sim.Setup.Keeper->bReacting, true);
    return std::fabs(Sim.Setup.Keeper->Aim.X - 2.5);
  };
  SW_TRUE(ErrorFor(1) < ErrorFor(0) - 0.5);
}

SW_TEST("KeeperBrain", "catches a soft shot at his body") {
  const ShotSimulator Sim = Shoot(WithKeeper(V3(0, Pitch::BallRadius, -16), MidKeeper(), 2), V3(0, 1.1, 0), 15);
  SW_EQ(HasEvent(Sim, ShotEventKind::KeeperCatch), true);
  SW_EQ(Sim.Setup.Keeper->bCaught, true);
}

}  // namespace Swerve::KeeperTests
