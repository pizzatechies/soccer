#include "SwerveCore/Config.h"

#include "SwerveCore/Run.h"

#include <algorithm>
#include <cmath>

namespace Swerve {

const char* ToString(Bonus B) {
  switch (B) {
    case Bonus::TopCorner: return "topCorner";
    case Bonus::Target: return "target";
    case Bonus::Curl: return "curl";
    case Bonus::PostIn: return "postIn";
    case Bonus::Rocket: return "rocket";
  }
  return "";
}

const char* BonusLabel(Bonus B) {
  switch (B) {
    case Bonus::TopCorner: return "TOP CORNER";
    case Bonus::Target: return "TARGET";
    case Bonus::Curl: return "CURLER";
    case Bonus::PostIn: return "OFF THE POST";
    case Bonus::Rocket: return "ROCKET";
  }
  return "";
}

int RunState::MultiplierFor(int Streak) {
  if (Streak >= 8) return 5;
  if (Streak >= 6) return 4;
  if (Streak >= 4) return 3;
  if (Streak >= 2) return 2;
  return 1;
}

int RunState::BonusPoints(Bonus B) {
  switch (B) {
    case Bonus::TopCorner: return 100;
    case Bonus::Target: return 150;
    case Bonus::Curl: return 50;
    case Bonus::PostIn: return 75;
    case Bonus::Rocket: return 50;
  }
  return 0;
}

std::vector<Bonus> RunState::BonusesFor(const ShotReport& R) {
  std::vector<Bonus> List;
  if (R.Crossing && std::fabs(R.Crossing->X) >= TopCornerX && R.Crossing->Y >= TopCornerY) List.push_back(Bonus::TopCorner);
  if (R.TargetHit >= 0) List.push_back(Bonus::Target);
  if (R.CurlBend >= CurlBendMin) List.push_back(Bonus::Curl);
  if (R.bTouchedPost) List.push_back(Bonus::PostIn);
  if (R.SpeedAtLine >= RocketSpeed) List.push_back(Bonus::Rocket);
  return List;
}

GoalResult RunState::RegisterGoal(const ShotReport& R) {
  Kicks++;
  Goals++;
  Streak++;
  BestStreak = std::max(BestStreak, Streak);
  GoalResult Out;
  Out.Bonuses = BonusesFor(R);
  int Base = GoalPoints;
  for (const Bonus B : Out.Bonuses) {
    Base += BonusPoints(B);
    switch (B) {
      case Bonus::TopCorner: TopCorners++; break;
      case Bonus::Target: TargetsHit++; break;
      case Bonus::Curl: Curlers++; break;
      case Bonus::PostIn: PostIns++; break;
      case Bonus::Rocket: Rockets++; break;
    }
  }
  Out.Multiplier = MultiplierFor(Streak);
  MaxMultiplier = std::max(MaxMultiplier, Out.Multiplier);
  Out.Points = Base * Out.Multiplier;
  Score += Out.Points;
  if (Streak % LifeEvery == 0 && Lives < MaxLives) {
    Lives++;
    Out.bLifeRestored = true;
  }
  return Out;
}

void RunState::RegisterMiss() {
  if (IsOver()) return;
  Kicks++;
  Streak = 0;
  Lives--;
}

}  // namespace Swerve
