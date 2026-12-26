// Shared set-up for the free kick tests, and the shot types as the golden files store them.
#pragma once

#include <initializer_list>

#include "SwerveCore/Difficulty.h"
#include "SwerveCore/Keeper.h"
#include "SwerveCore/Pitch.h"
#include "SwerveCore/Shot.h"
#include "SwerveCore/Value.h"

namespace Swerve {

inline constexpr V3 Spot20(0, Pitch::BallRadius, -20);
KeeperSkill MidKeeper();
ShotSimulator Shoot(const ShotSetup& Setup, const V3& Target, double Speed, double Curl = 0, double Seconds = 5);
bool HasEvent(const ShotSimulator& Sim, ShotEventKind Kind);
ShotSetup OpenGoal(const V3& Start);
ShotSetup WithKeeper(const V3& Start, const KeeperSkill& Skill, uint32_t Seed);
std::vector<WallPlayer> Wall(double Z, std::initializer_list<double> Xs);

/** A goal down the middle with no bonuses. */
ShotReport PlainGoal();

/** Replays the kick with this number in shots.json from its seed, the way tools/golden.ts makes it. */
struct GoldenKick {
  V3 Target;
  double Power = 0, Curl = 0;
  ShotSimulator Sim;
};
GoldenKick ReplayGoldenKick(int Index);

Value ToValue(const ShotReport& R);
Value ToValue(const ShotEvent& E);
Value ToValue(const KickPlan& P);
Value ToValue(const std::vector<WallPlayer>& W);

}  // namespace Swerve
