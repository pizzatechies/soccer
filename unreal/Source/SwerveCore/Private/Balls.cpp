#include "SwerveCore/Config.h"

#include "SwerveCore/Balls.h"

namespace Swerve::BallCatalog {

const std::vector<BallSkin>& All() {
  static const std::vector<BallSkin> Skins{
      {"classic", "Classic", 0, "#F4F6F0", "#1B1F3B", BallPattern::Panels, false},
      {"midnight", "Midnight", 150, "#1B1F3B", "#4C7DFF", BallPattern::Panels, false},
      {"sunset", "Sunset", 300, "#FF8A3D", "#FFD23F", BallPattern::Stripes, false},
      {"watermelon", "Watermelon", 500, "#2F8A3E", "#9BE07A", BallPattern::Stripes, false},
      {"ice", "Ice", 800, "#E3F5FF", "#6FC8FF", BallPattern::Spots, false},
      {"lava", "Lava", 1200, "#2A0E08", "#FF6B2C", BallPattern::Swirl, true},
      {"gold", "Gold", 2000, "#FFD23F", "#FFF2B0", BallPattern::Panels, true},
      {"galaxy", "Galaxy", 3000, "#1A1240", "#B57BFF", BallPattern::Spots, true},
  };
  return Skins;
}

bool Exists(std::string_view Id) {
  for (const BallSkin& Skin : All())
    if (Skin.Id == Id) return true;
  return false;
}

const BallSkin& Get(std::string_view Id) {
  for (const BallSkin& Skin : All())
    if (Skin.Id == Id) return Skin;
  return All().front();
}

}  // namespace Swerve::BallCatalog
