#pragma once

#include <cstdint>
#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Shot.h"

namespace Swerve {

enum class Bonus : uint8_t { TopCorner, Target, Curl, PostIn, Rocket };
SWERVECORE_API const char* ToString(Bonus B);
/** What the player sees when they earn it. */
SWERVECORE_API const char* BonusLabel(Bonus B);

struct GoalResult {
  int Points = 0;
  int Multiplier = 1;
  std::vector<Bonus> Bonuses;
  bool bLifeRestored = false;
};

/** One free-kick run: score, streak multiplier and three lives. */
class SWERVECORE_API RunState {
public:
  static constexpr int MaxLives = 3;
  static constexpr int GoalPoints = 100;
  static constexpr int LifeEvery = 5;
  static constexpr double TopCornerX = 2.6;
  static constexpr double TopCornerY = 1.65;
  static constexpr double CurlBendMin = 1.0;
  static constexpr double RocketSpeed = 27;

  int Score = 0;
  int Goals = 0;
  int Streak = 0;
  int BestStreak = 0;
  int Lives = MaxLives;
  int Kicks = 0;
  int TopCorners = 0;
  int TargetsHit = 0;
  int Curlers = 0;
  int PostIns = 0;
  int Rockets = 0;
  int MaxMultiplier = 1;

  int Multiplier() const { return MultiplierFor(Streak); }
  bool OnFire() const { return Multiplier() >= 3; }
  bool IsOver() const { return Lives <= 0; }

  static int MultiplierFor(int Streak);
  static int BonusPoints(Bonus B);
  static std::vector<Bonus> BonusesFor(const ShotReport& R);

  GoalResult RegisterGoal(const ShotReport& R);
  void RegisterMiss();
};

}  // namespace Swerve
