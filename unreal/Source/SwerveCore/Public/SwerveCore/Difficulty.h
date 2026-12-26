#pragma once

#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Keeper.h"
#include "SwerveCore/Rng.h"
#include "SwerveCore/Shot.h"

namespace Swerve {

/** One kick's challenge: where the ball sits and what stands between it and the net. */
struct KickPlan {
  V3 BallPos;
  int WallCount = 0;
  KeeperSkill Keeper;
  double KeeperHomeX = 0;
  std::vector<Target> Targets;
  V3 Wind;
};

/** The difficulty curve: everything gets harder as the run's goals pile up. */
namespace Difficulty {

inline constexpr int FullDifficultyGoals = 25;
inline constexpr double WallSpacing = 0.55;
inline constexpr double TargetRadius = 0.5;
/** The first few kicks are open, so a new player scores before meeting a wall. */
inline constexpr int FirstWallGoals = 4;

SWERVECORE_API KickPlan Plan(int Goals, Rng& Random);
SWERVECORE_API int WallCountFor(int Goals);
/**
 * A wall 9.15 m from the ball, square to the line to the goal's centre, its outer man on the
 * line from the ball to the near post and the rest stepping across toward the far post.
 */
SWERVECORE_API std::vector<WallPlayer> BuildWall(const V3& BallPos, int Count);
SWERVECORE_API ShotSetup ToSetup(const KickPlan& Plan, Rng& Random);

}  // namespace Difficulty
}  // namespace Swerve
