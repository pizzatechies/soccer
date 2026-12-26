// Set-up shared by the career, transfer, team file and save tests.
#pragma once

#include <string_view>

#include "SwerveCore/Career/CareerRules.h"
#include "SwerveCore/Career/TeamPacks.h"
#include "SwerveCore/Career/Transfers.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve {

/** Plays every round of a season with the same result for your club, then leaves it ready for EndSeason. */
void PlaySeason(CareerData& C, int GoalsFor, int GoalsAgainst);
PlayerData MakePlayer(int Overall, int Age);
Value ToValue(const Standing& S);
Value ToValue(const SeasonSummary& S);

/** A value written as JSON; a broken one fails the test and gives null. */
Value FromJson(TestContext& Ctx, std::string_view Text);

/** Puts the built-in clubs back when a test that uses a team file ends. */
struct PackReset {
  PackReset() = default;
  PackReset(const PackReset&) = delete;
  PackReset& operator=(const PackReset&) = delete;
  ~PackReset() { TeamPacks::Reset(); }
};

}  // namespace Swerve
