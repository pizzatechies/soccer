#include "SwerveCoreTests/MatchTestUtil.h"

#include <cmath>

namespace Swerve {

MatchSim NewSim(const SimOptions& Options) {
  MatchConfig Config;
  Config.bUserControlled = Options.bUser;
  Config.bHoldPauses = Options.bHold;
  Config.HalfLength = Options.Half;
  return MatchSim(Config, Options.Seed);
}

void RunUntil(MatchSim& Sim, const std::function<bool()>& Done, double MaxSeconds) {
  const int N = static_cast<int>(std::floor(MaxSeconds / MatchSim::Dt));
  for (int I = 0; I < N && !Done(); I++) Sim.Step();
}

void RunUntilLive(MatchSim& Sim) {
  RunUntil(Sim, [&Sim] { return Sim.Phase == MatchPhase::Live; }, 10);
}

MatchSim PlayWholeMatch(TestContext& Ctx, uint32_t Seed, double Half, const Club& Away) {
  MatchConfig Config;
  Config.bUserControlled = false;
  Config.HalfLength = Half;
  Config.Away = Away;
  MatchSim Sim(Config, Seed);
  for (int I = 0; I < 200000 && Sim.Phase != MatchPhase::FullTime; I++) {
    Sim.Step();
    if (I % 30 != 0) continue;
    for (const Footballer& P : Sim.Players) {
      SW_TRUE(std::isfinite(P.Pos.X) && std::isfinite(P.Pos.Z));
      SW_TRUE(std::fabs(P.Pos.X) < 40);
      SW_TRUE(P.Pos.Z >= -112);
      SW_TRUE(P.Pos.Z <= 7);
    }
  }
  SW_EQ(Sim.Phase, MatchPhase::FullTime);
  return Sim;
}

}  // namespace Swerve
