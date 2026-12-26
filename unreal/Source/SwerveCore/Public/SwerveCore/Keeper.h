#pragma once

#include <optional>

#include "SwerveCore/Ball.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Rng.h"

namespace Swerve {

/** How good a goalkeeper is. */
struct KeeperSkill {
  /** Seconds after the kick before he moves. */
  double Reaction = 0;
  /** Sideways speed, m/s. */
  double DiveSpeed = 0;
  /** How far from his home spot his hips can travel. */
  double SlideMax = 0;
  /** Extra hip lift for high shots. */
  double JumpReach = 0;
  /** Standard deviation of his first misread, metres. */
  double ErrorStd = 0;
  /** 0 = ignores curl and wind, 1 = reads them perfectly. */
  double CurlRead = 0;
};

struct KeeperPose {
  double X = 0, Lift = 0, Roll = 0, Dive01 = 0;
};

/**
 * A goalkeeper who reacts after a delay, reads the ball's path (curl and wind only as well as his
 * skill allows, plus a misread that fades as the ball arrives) and moves his body within limits.
 */
class SWERVECORE_API KeeperBrain {
public:
  static constexpr double HipHeight = 1.0;
  static constexpr double BodyRadius = 0.24;
  static constexpr double ArmRadius = 0.1;
  /** Shots slower than this into his body are caught. */
  static constexpr double CatchSpeed = 22;
  /** Shots slower than this into his hands are caught. */
  static constexpr double ArmCatchSpeed = 14;
  static constexpr double MaxRoll = 1.45;
  static constexpr double RollRate = 7;
  static constexpr double LiftRate = 3.5;
  static constexpr double DiveRate = 5;

  KeeperSkill Skill;
  double HomeX;
  KeeperPose Pose;
  V2 Aim;
  bool bReacting = false;
  bool bCaught = false;

  KeeperBrain(const KeeperSkill& InSkill, double InHomeX, std::optional<Rng> InRandom = std::nullopt);

  V3 Hip() const;
  /** Where a caught ball sits: in front of his chest. */
  V3 HandsCenter() const;
  void NotifyCatch() { bCaught = true; }
  void Update(double TimeSinceKick, double Dt, const BallState& Ball, const V3& Wind);

  struct Colliders { Capsule Body, Arms; };
  Colliders GetColliders() const;
  /** Hip-local (x right, y up) to world, rotated by the roll. */
  V3 ToWorld(double Lx, double Ly) const;

private:
  static constexpr double PredictEvery = 1.0 / 30;
  static constexpr double PredictStep = 1.0 / 240;

  double ErrX = 0, ErrY = 0;
  double SincePredict = 0;
  Rng Random;

  void Predict(const BallState& Ball, const V3& Wind);
  void Move(double Dt);
};

}  // namespace Swerve
