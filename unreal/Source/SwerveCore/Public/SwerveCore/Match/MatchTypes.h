// What a match is made of: its settings, the controls, the players and what gets reported back.
#pragma once

#include <array>
#include <cstdint>
#include <optional>
#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Match/Clubs.h"
#include "SwerveCore/Vec.h"

namespace Swerve {

enum class Role : uint8_t { Keeper, Defender, Midfielder, Forward };
SWERVECORE_API const char* ToString(Role R);

enum class MatchPhase : uint8_t { KickOff, Live, Restart, Goal, HalfTime, FullTime, SwipeSetPiece };
SWERVECORE_API const char* ToString(MatchPhase Phase);

enum class RestartKind : uint8_t { KickOff, ThrowIn, Corner, GoalKick, FreeKick, Penalty, KeeperBall };
SWERVECORE_API const char* ToString(RestartKind Kind);

enum class SetPieceOutcome : uint8_t { Goal, Saved, Missed };
SWERVECORE_API const char* ToString(SetPieceOutcome Outcome);

struct MatchConfig {
  Club Home = Clubs::Home();
  Club Away = *Clubs::Opponents()[1];
  /** Seconds of simulation per half; shown as 45 minutes. */
  double HalfLength = 180;
  /** False lets the AI play your team too (soak tests, attract mode). */
  bool bUserControlled = true;
  /** True: goal, half time and swipe set pieces wait for continue/resolve calls. False: they move on by themselves. */
  bool bHoldPauses = false;
  /** Your direct free kicks in range and your penalties are taken with the swipe. */
  bool bSwipeSetPieces = true;
  /** Optional per-player skills by formation slot, on the 0..1 rating scale. */
  std::optional<std::vector<double>> HomeSkills{};
  std::optional<std::vector<double>> AwaySkills{};
};

/** One step of your controls. Move is a ground direction in world space, length 0..1. */
struct MatchInput {
  V3 Move;
  bool bSprint = false;
  /** Pressed this step. */
  bool bPass = false;
  bool bThrough = false;
  bool bTackle = false;
  bool bSwitch = false;
  /** Held: charging a shot; letting go shoots. */
  bool bShootHeld = false;
  /** Held: your player chases the ball carrier. */
  bool bPressHeld = false;
};

struct RestartInfo {
  RestartKind Kind = RestartKind::KickOff;
  int Team = 0;
  V3 Spot;
  int Taker = 0;
};

/** A free kick or penalty you take with the swipe. BallPos is in the frame of the goal at z=0. */
struct SetPiece {
  RestartKind Kind = RestartKind::FreeKick;
  V3 BallPos;
  int WallCount = 0;
  int Taker = 0;
};

struct GoalRecord {
  int Team = 0;
  int Minute = 0;
  int Number = 0;
};

struct SWERVECORE_API MatchStats {
  std::array<int, 2> Shots{};
  std::array<int, 2> OnTarget{};
  std::array<int, 2> Fouls{};
  std::array<int, 2> Corners{};
  /** Seconds in possession. */
  std::array<double, 2> Possession{};
  std::vector<GoalRecord> Goals;

  int PossessionPercent(int Team) const;
};

enum class MatchEventKind : uint8_t {
  Whistle, KickOff, Pass, Shot, Clearance, Header, Tackle, Foul, Save, Catch,
  Post, Net, Bounce, Goal, ThrowIn, Corner, GoalKick, FreeKick, Penalty,
  HalfTime, FullTime, SetPieceSwipe, Possession,
};
SWERVECORE_API const char* ToString(MatchEventKind Kind);

/** Something that happened this step, for sound, popups and the crowd. Team and Player are -1 when not relevant. */
struct MatchEvent {
  MatchEventKind Kind = MatchEventKind::Whistle;
  int Team = -1;
  int Player = -1;
  V3 Pos;
  double Value = 0;
};

/** Coins paid at full time: a win, draw or loss, plus a bonus for each goal you scored. */
namespace MatchRewards {

inline constexpr int Win = 60;
inline constexpr int Draw = 30;
inline constexpr int Loss = 10;
inline constexpr int PerGoal = 10;
SWERVECORE_API int Coins(int GoalsFor, int GoalsAgainst);

}  // namespace MatchRewards

/** One player on the pitch: where they are and what they're doing, for the simulation and the view. */
struct Footballer {
  int Id = 0;
  int Team = 0;
  int Slot = 0;
  int Number = 0;
  Swerve::Role Role = Swerve::Role::Midfielder;
  /** Top speed multiplier, from the club's rating. */
  double Pace = 1;
  V3 Pos;
  V3 Vel;
  /** Unit facing on the ground. */
  V3 Dir = V3(0, 0, 1);
  /** Where the player wants to be this step, and how fast to get there (m/s). */
  V3 Target;
  double TargetSpeed = 0;
  bool bSprinting = false;
  double Stun = 0;
  double KickCooldown = 0;
  double TackleCooldown = 0;
  // Animation cues for the view, counting down in seconds.
  double KickAnim = 0;
  double TackleAnim = 0;
  double HeaderAnim = 0;
  double DiveAnim = 0;
  /** Keeper dive: sideways direction (-1 left, +1 right, in the keeper's goal frame) and height 0..1. */
  double DiveSide = 0;
  double DiveHeight = 0;
  bool bHolding = false;
  bool bCelebrating = false;
  double RunPhase = 0;

  bool IsKeeper() const { return Role == Swerve::Role::Keeper; }
  bool CanAct() const { return Stun <= 0; }
};

}  // namespace Swerve
