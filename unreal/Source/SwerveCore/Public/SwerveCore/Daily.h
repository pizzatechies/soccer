#pragma once

#include <cstdint>
#include <string>

#include "SwerveCore/Config.h"
#include "SwerveCore/Run.h"

namespace Swerve {

enum class ChallengeKind : uint8_t { TopCorners, Targets, Curlers, Goals, Multiplier, Score };
SWERVECORE_API const char* ToString(ChallengeKind Kind);

struct Challenge {
  ChallengeKind Kind = ChallengeKind::Goals;
  int Goal = 0;
  int Reward = 0;
  std::string Text;
};

/** One challenge a day, the same for everyone. The caller passes the player's local date. */
namespace DailyChallenge {

inline constexpr int Reward = 100;

/** A date as one number: 20 December 2026 is 20261220. */
constexpr int DayKey(int Year, int Month, int Day) { return Year * 10000 + Month * 100 + Day; }
SWERVECORE_API Challenge ForDay(int DayKey);
/** How far a run got toward a challenge. */
SWERVECORE_API int Measure(const Challenge& C, const RunState& Run);

}  // namespace DailyChallenge
}  // namespace Swerve
