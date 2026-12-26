// Shared set-up for the match tests.
#pragma once

#include <functional>

#include "SwerveCore/Match/MatchSim.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve {

struct SimOptions {
  bool bUser = true;
  uint32_t Seed = 1;
  bool bHold = false;
  double Half = 180;
};
MatchSim NewSim(const SimOptions& Options = {});
/** Steps until Done says so, or for MaxSeconds of play. */
void RunUntil(MatchSim& Sim, const std::function<bool()>& Done, double MaxSeconds);
void RunUntilLive(MatchSim& Sim);
/** A match with both sides played by the AI, checked for players in impossible places on the way. */
MatchSim PlayWholeMatch(TestContext& Ctx, uint32_t Seed, double Half, const Club& Away = *Clubs::Opponents()[1]);

}  // namespace Swerve
