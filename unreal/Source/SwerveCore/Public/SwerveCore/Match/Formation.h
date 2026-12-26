#pragma once

#include "SwerveCore/Config.h"
#include "SwerveCore/Match/MatchTypes.h"
#include "SwerveCore/Vec.h"

/** A 4-4-2 that slides with the ball: where each slot wants to stand. */
namespace Swerve::Formation {

inline constexpr int Slots = 11;
/** The forward who takes the kickoff. */
inline constexpr int KickoffTaker = 9;

constexpr Role RoleOf(int Slot) {
  return Slot == 0 ? Role::Keeper : Slot <= 4 ? Role::Defender : Slot <= 8 ? Role::Midfielder : Role::Forward;
}
SWERVECORE_API int NumberOf(int Slot);
/** The slot's spot for a ball position; attacking means the team has the ball. */
SWERVECORE_API V3 Target(int Team, int Slot, const V3& Ball, bool bAttacking);
/** Kickoff positions: everyone in their own half; only the kicking team inside the centre circle. */
SWERVECORE_API V3 KickoffSpot(int Team, int Slot, bool bKicking);

}  // namespace Swerve::Formation
