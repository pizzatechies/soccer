#pragma once

#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Config.h"

namespace Swerve {

enum class BallPattern : uint8_t { Panels, Stripes, Spots, Swirl };

/** A ball the player can buy. Colours are #RRGGBB. */
struct BallSkin {
  std::string Id;
  std::string Name;
  int Price = 0;
  std::string Primary;
  std::string Secondary;
  BallPattern Pattern = BallPattern::Panels;
  bool bGlow = false;
};

namespace BallCatalog {

inline constexpr const char* DefaultId = "classic";
SWERVECORE_API const std::vector<BallSkin>& All();
SWERVECORE_API bool Exists(std::string_view Id);
/** The skin with this id, or the default one. */
SWERVECORE_API const BallSkin& Get(std::string_view Id);

}  // namespace BallCatalog
}  // namespace Swerve
