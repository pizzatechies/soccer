#pragma once

#include <array>
#include <cstdint>
#include <optional>
#include <vector>

#include "SwerveCore/Ball.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Keeper.h"
#include "SwerveCore/Pitch.h"

namespace Swerve {

struct WallPlayer {
  double X = 0, Z = 0;
};
struct Target {
  double X = 0, Y = 0, Radius = 0;
};

/** Everything on the pitch for one free kick. The keeper in it moves as the shot runs. */
struct ShotSetup {
  V3 BallStart = V3(0, Pitch::BallRadius, -20);
  V3 Wind;
  std::vector<WallPlayer> Wall;
  std::vector<Target> Targets;
  std::optional<KeeperBrain> Keeper;
};

enum class ShotEventKind : uint8_t { Kick, Post, Crossbar, KeeperParry, KeeperCatch, WallBlock, Bounce, Goal, NetHit, Wide, Over };
SWERVECORE_API const char* ToString(ShotEventKind Kind);

struct ShotEvent {
  ShotEventKind Kind = ShotEventKind::Kick;
  V3 Position;
  double Speed = 0;
  double Time = 0;
};

enum class MissKind : uint8_t { None, Saved, Blocked, Post, Wide, Over, Short };
SWERVECORE_API const char* ToString(MissKind Kind);

struct ShotReport {
  bool bIsGoal = false;
  MissKind Miss = MissKind::None;
  /** Where the ball crossed the goal-mouth plane (x, y), if it did. */
  std::optional<V2> Crossing;
  double SpeedAtLine = 0;
  /** Greatest sideways bend of the path from the straight line, metres. */
  double CurlBend = 0;
  /** Index of the target the goal went through, or -1. */
  int TargetHit = -1;
  bool bTouchedPost = false;
  bool bTouchedKeeper = false;
  bool bHitWall = false;
};

/** One free kick from the strike until the ball is in, saved, blocked or gone. */
class SWERVECORE_API ShotSimulator {
public:
  static constexpr double Substep = 1.0 / 480;
  static constexpr double TimeLimit = 4;
  static constexpr double GoalLineDepth = 2 * Pitch::PostRadius;
  static constexpr double WallRadius = 0.24;
  static constexpr double WallLow = 0.3;
  static constexpr double WallHigh = 1.55;
  static constexpr double JumpStart = 0.12;
  static constexpr double JumpTime = 0.55;
  static constexpr double JumpHeight = 0.4;
  static constexpr double StopSpeed = 1.2;

  ShotSetup Setup;
  ShotReport Report;
  std::vector<ShotEvent> Events;
  BallState Ball;
  double Time = 0;
  bool bKicked = false;
  bool bResolved = false;
  double ResolvedAt = 0;
  bool bBallHeld = false;

  explicit ShotSimulator(ShotSetup InSetup = {});

  /** How far off the ground the wall is, T seconds after the kick. */
  static double WallJump(double T);
  Capsule WallCapsule(size_t I) const;
  void Kick(BallState Launch);
  void Advance(double Dt);
  /** Runs the whole shot to its end (for tests and the solver's checks). */
  void RunToEnd();

private:
  std::vector<V2> Trail;
  std::array<bool, 3> FrameContact{};
  V3 Start;
  double Acc = 0;
  int StepN = 0;
  bool bCrossedFront = false;
  int FrontTarget = -1;
  bool bWallContact = false;
  bool bKeeperContact = false;
  bool bNetHit = false;

  void StepOnce(double H);
  void Ground(double H);
  void Frame();
  void Net(const BallState& Prev);
  void NetPlane(const BallState& Prev, int Axis, double Value, int AxisU, double MinU, double MaxU, int AxisV, double MinV, double MaxV);
  void WallHits();
  void KeeperHits();
  void Lines(const BallState& Prev);
  void Settle();
  void ResolveMiss(MissKind Fallback);
  void Resolve();
  double Bend(double CrossX) const;
  void AddEvent(ShotEventKind Kind, double Speed);
};

}  // namespace Swerve
