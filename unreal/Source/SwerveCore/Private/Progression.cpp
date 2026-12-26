#include "SwerveCore/Config.h"

#include "SwerveCore/Progression.h"

#include <algorithm>

namespace Swerve::Progression {

int CoinsForScore(int Score) { return std::max(0, Score) / 50; }
int XpForRun(const RunState& Run) { return std::max(0, Run.Score) / 10 + Run.Goals * 5; }
int XpToNext(int Level) { return 150 + 75 * (std::max(1, Level) - 1); }
int LevelReward(int Level) { return 50 * Level; }

void RollDay(SaveData& D, int DayKey) {
  if (D.ChallengeDay == DayKey) return;
  D.ChallengeDay = DayKey;
  D.ChallengeProgress = 0;
  D.bChallengeDone = false;
}

RunRewards Apply(SaveData& D, const RunState& Run, const Challenge& Today, int DayKey) {
  RunRewards R;
  R.StartLevel = D.Level;
  R.StartXp = D.Xp;
  R.PreviousBest = D.Best;
  if (Run.Score > D.Best) {
    R.bNewBest = true;
    D.Best = Run.Score;
  }
  R.Coins = CoinsForScore(Run.Score);
  D.Coins += R.Coins;
  R.Xp = XpForRun(Run);
  D.Xp += R.Xp;
  while (D.Xp >= XpToNext(D.Level)) {
    D.Xp -= XpToNext(D.Level);
    D.Level++;
    R.LevelsGained++;
    R.LevelCoins += LevelReward(D.Level);
  }
  D.Coins += R.LevelCoins;
  D.TotalGoals += Run.Goals;
  D.Runs++;
  RollDay(D, DayKey);
  if (!D.bChallengeDone) {
    const int Progress = DailyChallenge::Measure(Today, Run);
    D.ChallengeProgress = std::max(D.ChallengeProgress, Progress);
    if (Progress >= Today.Goal) {
      D.bChallengeDone = true;
      R.bChallengeCompleted = true;
      R.ChallengeCoins = Today.Reward;
      D.Coins += Today.Reward;
    }
  }
  return R;
}

}  // namespace Swerve::Progression
