// What a career remembers, and the results read from it.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Value.h"

namespace Swerve {

struct FixtureData {
  int Round = 0;
  std::string Home;
  std::string Away;
  bool bPlayed = false;
  int HomeGoals = 0;
  int AwayGoals = 0;
};

struct DivisionData {
  std::vector<std::string> Clubs;
  std::vector<FixtureData> Fixtures;
};

struct SeasonRecord {
  int Season = 0, Division = 0, Position = 0, Points = 0;
  int Won = 0, Drawn = 0, Lost = 0, GoalsFor = 0, GoalsAgainst = 0;
};

struct PlayerData {
  int Id = 0;
  std::string Name;
  /** 0 GK, 1 DEF, 2 MID, 3 FWD. */
  int Position = 0;
  int Overall = 0;
  int Age = 0;
  std::string Club;
};

struct CareerData {
  int Season = 1;
  int Round = 0;
  int UserDivision = 1;
  uint32_t Seed = 1;
  std::vector<DivisionData> Divisions;
  std::vector<SeasonRecord> History;
  int Titles = 0;
  int Promotions = 0;
  std::vector<PlayerData> Squad;
  std::vector<int> Starters;
  std::vector<PlayerData> Market;
  int MarketStamp = 0;
  int NextPlayerId = 1;
};

SWERVECORE_API bool Involves(const FixtureData& F, std::string_view Id);
/** The other club in a fixture, or nothing if this club isn't in it. */
SWERVECORE_API std::optional<std::string> OpponentOf(const FixtureData& F, std::string_view Id);

/** One row of a league table. */
struct Standing {
  std::string Id;
  int Played = 0, Won = 0, Drawn = 0, Lost = 0, GoalsFor = 0, GoalsAgainst = 0;
};
constexpr int GoalDifference(const Standing& S) { return S.GoalsFor - S.GoalsAgainst; }
constexpr int Points(const Standing& S) { return S.Won * 3 + S.Drawn; }

struct SeasonSummary {
  int Season = 0, Division = 0, Position = 0;
  bool bChampions = false, bPromoted = false, bRelegated = false;
  int Coins = 0;
  std::vector<Standing> FinalTable;
  std::vector<std::string> Up, Down;
};

enum class RenameResult : uint8_t { Ok, NotFound, NoName, NameTaken };

enum class TransferResult : uint8_t { Ok, NotFound, NoMoney, SquadFull, TooFewPlayers, NeedPosition };
SWERVECORE_API const char* ToString(TransferResult Result);

/** The career in the shape it is saved in, with the field names the web version uses. */
SWERVECORE_API Value ToValue(const FixtureData& F);
SWERVECORE_API Value ToValue(const PlayerData& P);
SWERVECORE_API Value ToValue(const CareerData& C);

}  // namespace Swerve
