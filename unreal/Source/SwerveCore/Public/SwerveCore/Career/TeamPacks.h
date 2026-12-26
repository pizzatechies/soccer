#pragma once

#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Match/Clubs.h"
#include "SwerveCore/Value.h"

namespace Swerve {

/** Changes to one club, found by its fixed id. A field that is missing (and a rating of 0) keeps what was there. */
struct ClubEntry {
  std::string Id;
  std::optional<std::string> Name, Code, Kit, Trim, Shorts, Keeper;
  double Rating = 0;
  /** The stripe colour; empty for a plain shirt. */
  std::optional<std::string> Stripes;
};

/** One player of a starting squad. Position is GK, DEF, MID or FWD. */
struct SquadEntry {
  std::string Name;
  std::string Position;
  int Overall = 0;
  int Age = 0;
};

/** The same player with the position as a number: 0 GK, 1 DEF, 2 MID, 3 FWD. */
struct SquadPlayer {
  int Position = 0;
  std::string Name;
  int Overall = 0;
  int Age = 0;
};

/** A team file: changes to the clubs, a pool of player names and an optional starting squad for your club. */
struct TeamPack {
  int Version = 1;
  std::optional<std::string> Title;
  std::vector<ClubEntry> Clubs;
  std::vector<std::string> PlayerNames;
  std::vector<SquadEntry> Squad;
};

/** Checks team files and lays them over the built-in clubs. */
namespace TeamPacks {

inline constexpr int MaxNameLength = 24;
inline constexpr int MaxClubs = 64;
inline constexpr int MaxNames = 2000;
inline constexpr int MaxSquadEntries = 30;
inline constexpr double MinRating = 0.5;
inline constexpr double MaxRating = 1.05;

/** Names from the active team file; empty to use made-up names. */
SWERVECORE_API const std::vector<std::string>& NamePool();
/** The active team file's starting squad, or empty. */
SWERVECORE_API const std::vector<SquadEntry>& Squad();
/** The title of the newest layer that has one. */
SWERVECORE_API const std::optional<std::string>& Title();

SWERVECORE_API bool IsEmpty(const TeamPack& Pack);
/** A copy of the file with everything unusable dropped. Problems lists what was dropped. */
SWERVECORE_API TeamPack Clean(const Value& Raw, std::vector<std::string>* Problems = nullptr);
/** Puts every club back to its built-in values, then lays each file over them in order: later ones win. */
SWERVECORE_API void Apply(const std::vector<Value>& Layers);
SWERVECORE_API void Reset();
/** The built-in values of a club, or nullptr for an unknown id. */
SWERVECORE_API const Club* DefaultOf(std::string_view Id);
/** The clubs as they are now, plus the active names and squad, as one team file. */
SWERVECORE_API TeamPack ExportPack();
/** The active file's squad, if it can fill a 4-4-2 and has 14 to 18 players. */
SWERVECORE_API std::optional<std::vector<SquadPlayer>> UsableSquad();

/** A trimmed, single-line name of at most 24 characters (UTF-16 units, as the web version counts), or nothing. */
SWERVECORE_API std::optional<std::string> Name(std::string_view Raw);
/** 2 to 4 letters or digits, in capitals, or nothing. */
SWERVECORE_API std::optional<std::string> Code(std::string_view Raw);
/** A colour as #RRGGBB in capitals, or nothing. Accepts it without the #. */
SWERVECORE_API std::optional<std::string> Colour(std::string_view Raw);
/** 0 to 3 for GK, DEF, MID, FWD (a few spellings), or -1. */
SWERVECORE_API int PositionIndex(std::string_view Raw);

}  // namespace TeamPacks
}  // namespace Swerve
