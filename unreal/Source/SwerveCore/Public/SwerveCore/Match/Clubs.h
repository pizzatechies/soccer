#pragma once

#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Config.h"

namespace Swerve {

/** A club: names, kit colours (#RRGGBB) and an overall rating from about 0.55 to 1. A team file can change all but the id. */
struct Club {
  /** The fixed id saves and fixtures use. It never changes, even when the club is renamed. */
  std::string Id;
  std::string Name;
  /** The code shown on the scoreboard. */
  std::string Short;
  std::string Level;
  std::string Kit;
  std::string Trim;
  std::string Shorts;
  /** The colour of the shirt's vertical stripes, or empty for a plain shirt. */
  std::string Stripes;
  std::string KeeperKit;
  double Rating = 0;
};

/** Every club in the game. The built-in ones are made up. You are Harbour City, the only blue side. */
namespace Clubs {

inline constexpr int DivisionSize = 8;

/**
 * All sixteen league clubs, Harbour City included: Division One's starting eight, then Division Two's.
 * Team files change the clubs in place, but never add, remove or reorder them: the functions below point into this list.
 */
SWERVECORE_API std::vector<Club>& League();
/** The same clubs as the game ships them, whatever a team file has changed. */
SWERVECORE_API const std::vector<Club>& BuiltIn();
SWERVECORE_API Club& Home();
/** Quick Match's three opponents, easy to hard. */
SWERVECORE_API const std::vector<Club*>& Opponents();
/** The league club with this id, or nullptr. */
SWERVECORE_API Club* ById(std::string_view Id);
/** The club ids in a division at the start of a career (0 = Division One, 1 = Division Two). */
SWERVECORE_API std::vector<std::string> StartingDivision(int Division);

}  // namespace Clubs
}  // namespace Swerve
