#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Career/CareerTypes.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Value.h"

namespace Swerve {

inline constexpr int SaveVersion = 1;

/** Everything the game keeps between sessions. */
struct SaveData {
  int Version = SaveVersion;
  int Best = 0;
  int Coins = 0;
  int Level = 1;
  int Xp = 0;
  int TotalGoals = 0;
  int Runs = 0;
  /** The day the daily challenge progress belongs to, as yyyymmdd. */
  int ChallengeDay = 0;
  int ChallengeProgress = 0;
  bool bChallengeDone = false;
  bool bTutorialDone = false;
  bool bMuted = false;
  std::vector<std::string> Owned;
  std::string Equipped;
  std::optional<CareerData> Career;
  /** Milliseconds since 1970. */
  int64_t UpdatedAt = 0;
};

SWERVECORE_API SaveData NewSave();
/** Brings a loaded or hand-edited save back into a valid state; unknown fields are dropped. */
SWERVECORE_API SaveData Sanitize(const Value& Raw);
SWERVECORE_API bool Owns(const SaveData& D, std::string_view Id);
/** The save in the shape it is stored in, with the field names the web version uses. */
SWERVECORE_API Value ToValue(const SaveData& D);

namespace Shop {

/** False if there is no such ball, it is already owned, or it costs too much. */
SWERVECORE_API bool TryBuy(SaveData& D, std::string_view Id);
SWERVECORE_API bool Equip(SaveData& D, std::string_view Id);

}  // namespace Shop
}  // namespace Swerve
