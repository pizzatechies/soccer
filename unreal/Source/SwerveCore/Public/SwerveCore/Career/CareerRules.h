#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Career/CareerTypes.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Match/Clubs.h"
#include "SwerveCore/Rng.h"

namespace Swerve {

struct MatchScore {
  int HomeGoals = 0;
  int AwayGoals = 0;
};

/** A league match to play on the match engine. It has its own copy of the clubs, so it can run on another thread. */
struct SimJob {
  /** Where the result goes; it stays valid until the season ends. */
  FixtureData* Fixture = nullptr;
  Club Home, Away;
  uint32_t Seed = 1;
  /** Your eleven's skills when your club plays; the other clubs go by their rating. */
  std::optional<std::vector<double>> HomeSkills, AwaySkills;
};

/** Where each club stands in the table, by id; 1 is the top. */
using ClubPositions = std::map<std::string, int, std::less<>>;

struct RoundReport {
  int Round = 0;
  /** The results in your division. */
  std::vector<FixtureData> Results;
  ClubPositions PositionsBefore;
  bool bSeasonOver = false;
};

/** The league: two divisions of eight, home and away, two up and two down. */
namespace CareerRules {

inline constexpr int Rounds = 2 * (Clubs::DivisionSize - 1);
inline constexpr int PromotionPlaces = 2;
inline constexpr double TopDivisionBonus = 1.5;

/** Plays a whole match between two clubs, both sides by the AI. */
SWERVECORE_API MatchScore PlaySimMatch(const Club& Home, const Club& Away, uint32_t Seed, const std::optional<std::vector<double>>& HomeSkills = {},
                                       const std::optional<std::vector<double>>& AwaySkills = {});

SWERVECORE_API const std::string& UserId();
SWERVECORE_API const char* DivisionName(int Division);
SWERVECORE_API CareerData Create(uint32_t Seed);
/** A double round robin by the circle method, in a shuffled order. Empty unless there is an even number of clubs. */
SWERVECORE_API std::vector<FixtureData> Schedule(const std::vector<std::string>& ClubIds, Rng& Random);
SWERVECORE_API std::vector<Standing> Table(const DivisionData& Div);
/** 1 for the top; 0 if the club isn't in this division. */
SWERVECORE_API int PositionOf(const DivisionData& Div, std::string_view Id);
constexpr bool SeasonOver(const CareerData& C) { return C.Round >= Rounds; }
SWERVECORE_API DivisionData& UserDivision(CareerData& C);
SWERVECORE_API const DivisionData& UserDivision(const CareerData& C);
/** Your match this round, or nullptr once the season is over. */
SWERVECORE_API FixtureData* UserFixture(CareerData& C);
SWERVECORE_API std::vector<FixtureData*> RoundFixtures(DivisionData& Div, int Round);
/** The matches in your division still to play this round. */
SWERVECORE_API std::vector<SimJob> PlanRound(CareerData& C, bool bIncludeUser);
/** Writes your result into this round's match, once. */
SWERVECORE_API void RecordUser(CareerData& C, int GoalsFor, int GoalsAgainst);
SWERVECORE_API void Record(FixtureData& F, int HomeGoals, int AwayGoals);
/** Gives every match still open this round a quick result and moves on to the next round. */
SWERVECORE_API RoundReport FinishRound(CareerData& C, ClubPositions PositionsBefore = {});
SWERVECORE_API ClubPositions Positions(const CareerData& C);
/** A score drawn from the two ratings; a missing club counts as average. */
SWERVECORE_API MatchScore QuickResult(const Club* Home, const Club* Away, Rng& Random);
SWERVECORE_API int SeasonCoins(int Position, int Division);
/** Promotions, relegations, a year on every player and the next season's fixtures. Nothing if the season isn't over. */
SWERVECORE_API std::optional<SeasonSummary> EndSeason(CareerData& C);
SWERVECORE_API bool IsValid(const CareerData& C);
/** A loaded career made safe to use, or nothing if it can't be. */
SWERVECORE_API std::optional<CareerData> Repair(const Value& Raw);

}  // namespace CareerRules
}  // namespace Swerve
