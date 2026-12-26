#pragma once

#include <array>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Career/CareerTypes.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Rng.h"

namespace Swerve {

struct TransferOutcome {
  TransferResult Result = TransferResult::Ok;
  /** The coins you have afterwards. */
  int Coins = 0;
};

/**
 * Your squad, your starting eleven and the transfer market. The PlayerData pointers handed out point into the
 * career's own lists: buying, selling, a new market or a new season makes them stale.
 */
namespace Transfers {

inline constexpr int MaxSquad = 18;
inline constexpr int MinSquad = 14;
inline constexpr int MarketSize = 12;
/** How many rounds a market lasts. */
inline constexpr int RefreshEvery = 3;
inline constexpr double SellShare = 0.7;
/** A 4-4-2: GK, DEF, MID, FWD. */
inline constexpr std::array<int, 4> Needed{1, 4, 4, 2};
inline constexpr int LineupSize = 11;

/** A player's rating on the scale the match engine uses. */
constexpr double EngineSkill(int Overall) { return 0.5 + (Overall - 50) / 90.0; }
/** What a player costs, in coins. */
SWERVECORE_API int ValueOf(const PlayerData& P);
SWERVECORE_API int SellPrice(const PlayerData& P);

/** Gives a player in your squad or on the market a new name, cleaned up as in a team file. Two players can't share one; capitals don't count. */
SWERVECORE_API RenameResult Rename(CareerData& C, int Id, std::string_view Raw);

SWERVECORE_API void NewSquad(CareerData& C, Rng& Random);
SWERVECORE_API void PickBestXI(CareerData& C);
/** Best first. */
SWERVECORE_API std::vector<const PlayerData*> ByPosition(const std::vector<PlayerData>& Players, int Position);
SWERVECORE_API const PlayerData* Find(const std::vector<PlayerData>& List, int Id);
SWERVECORE_API bool IsStarter(const CareerData& C, int Id);
SWERVECORE_API bool LineupValid(const CareerData& C);
/** The starting eleven in formation-slot order (keeper, defenders, midfielders, forwards; best first). Picks one if there is none. */
SWERVECORE_API std::array<const PlayerData*, LineupSize> Lineup(CareerData& C);
/** The eleven's skills, as MatchConfig takes them. */
SWERVECORE_API std::vector<double> Skills(CareerData& C);
SWERVECORE_API int TeamOverall(CareerData& C);
/** Puts a bench player in for the weakest starter in the same position. */
SWERVECORE_API bool Start(CareerData& C, int BenchId);

SWERVECORE_API TransferOutcome Buy(CareerData& C, int Id, int Coins);
SWERVECORE_API TransferResult CanSell(const CareerData& C, int Id);
SWERVECORE_API TransferOutcome Sell(CareerData& C, int Id, int Coins);

/** Which market belongs to this point of the career. */
constexpr int Stamp(const CareerData& C) { return C.Season * 100 + C.Round / RefreshEvery; }
/** Brings in a new market if it is time for one. True if it did. */
SWERVECORE_API bool EnsureMarket(CareerData& C);
SWERVECORE_API void AgeSquad(CareerData& C, Rng& Random);
/** Fills in a loaded career's squad, eleven and market from the save, replacing what can't be used. */
SWERVECORE_API void Repair(CareerData& C, const Value& Raw);

}  // namespace Transfers
}  // namespace Swerve
