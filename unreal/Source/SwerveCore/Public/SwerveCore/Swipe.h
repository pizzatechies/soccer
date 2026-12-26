#pragma once

#include <optional>
#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Vec.h"

namespace Swerve {

/** One pointer sample: screen position in pixels (y up) and time in seconds. */
struct SwipeSample {
  V2 Position;
  double Time = 0;
};
/** What a swipe asks for: where it ended (pixels), how hard (0-1) and how much bend (-1 left .. +1 right). */
struct SwipeShot {
  V2 End;
  double Power01 = 0;
  double Curl = 0;
};

/** Turns a finger or mouse swipe into a shot request. */
namespace SwipeReader {

/** Shortest swipe that counts, in screen heights. */
inline constexpr double MinLength = 0.06;
/** The swipe must point at least this much upward (fraction of its length). */
inline constexpr double MinUpward = 0.35;
/** Swipe speed (screen heights per second) for zero and for full power. */
inline constexpr double SlowSpeed = 0.6;
inline constexpr double FastSpeed = 3.2;
inline constexpr double CurlDeadZone = 0.03;
inline constexpr double FullCurl = 0.3;
/** The flick speed is measured over this final stretch of the swipe. */
inline constexpr double FlickWindow = 0.15;

SWERVECORE_API std::optional<SwipeShot> Read(const std::vector<SwipeSample>& S, double ScreenHeight);
SWERVECORE_API double FlickSpeed(const std::vector<SwipeSample>& S, double ScreenHeight);

}  // namespace SwipeReader
}  // namespace Swerve
