#pragma once

#include "SwerveCore/Config.h"
#include "SwerveCore/Daily.h"
#include "SwerveCore/Run.h"
#include "SwerveCore/Save.h"

namespace Swerve {

struct RunRewards {
  int Coins = 0, Xp = 0, StartLevel = 0, StartXp = 0, LevelsGained = 0, LevelCoins = 0;
  bool bNewBest = false;
  int PreviousBest = 0;
  bool bChallengeCompleted = false;
  int ChallengeCoins = 0;
};

/** Coins, experience and levels earned by free-kick runs. */
namespace Progression {

SWERVECORE_API int CoinsForScore(int Score);
SWERVECORE_API int XpForRun(const RunState& Run);
SWERVECORE_API int XpToNext(int Level);
SWERVECORE_API int LevelReward(int Level);
SWERVECORE_API void RollDay(SaveData& D, int DayKey);
/** Pays a finished run into the save and says what it earned. */
SWERVECORE_API RunRewards Apply(SaveData& D, const RunState& Run, const Challenge& Today, int DayKey);

}  // namespace Progression
}  // namespace Swerve
