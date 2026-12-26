#pragma once

#include <array>
#include <cstdint>
#include <vector>

#include "SwerveCore/Config.h"
#include "SwerveCore/Match/Formation.h"
#include "SwerveCore/Match/MatchBall.h"
#include "SwerveCore/Match/MatchTypes.h"
#include "SwerveCore/Rng.h"

namespace Swerve {

/**
 * A whole 11-a-side match, stepped at a fixed 1/60 s. Deterministic for a seed: the same inputs give
 * the same match. Team 0 is yours and attacks the goal at z=0; team 1 attacks the goal at z=-105.
 *
 * MatchSim.cpp holds the set-up, queries, movement and your controls; MatchSimRules.cpp the stepping,
 * rules and restarts; MatchSimAi.cpp the kicks, keepers and player AI.
 */
class SWERVECORE_API MatchSim {
public:
  static constexpr double Dt = 1.0 / 60;
  static constexpr double JogSpeed = 5.6;
  static constexpr double SprintSpeed = 7.6;
  static constexpr int PlayerCount = 2 * Formation::Slots;

  MatchConfig Config;
  /** Both teams, indexed by PlayerId. */
  std::array<Footballer, PlayerCount> Players;
  MatchBall Ball;
  std::array<int, 2> Score{};
  MatchStats Stats;
  /** What happened during the last step. */
  std::vector<MatchEvent> Events;
  MatchPhase Phase = MatchPhase::KickOff;
  double PhaseTime = 0;
  int Half = 1;
  /** Seconds played in this half. */
  double Clock = 0;
  double Time = 0;
  /** The player with the ball, or -1. */
  int Owner = -1;
  int LastTouch = -1;
  RestartInfo Restart;
  SetPiece PendingSetPiece;

  static constexpr int PlayerId(int Team, int Slot) { return Team * Formation::Slots + Slot; }

  explicit MatchSim(MatchConfig InConfig, uint32_t Seed);

  /** How charged the home player's shot is, 0..1, while they hold shoot. */
  double ShootCharge() const { return Charge[0]; }
  /** The team 0 player you control; -1 when the AI plays team 0. */
  int Controlled() const { return Ctl[0]; }
  void SetControlled(int Id) { Ctl[0] = Id; }
  int ControlledOf(int Team) const { return Ctl[Team]; }
  /** True when a person plays this team. */
  bool Human(int Team) const { return Team == 0 && Config.bUserControlled; }
  bool HasBall(int Team) const { return Human(Team) && Owner >= 0 && Owner == Ctl[Team]; }
  bool Defending(int Team) const { return Owner >= 0 && Players[Owner].Team == 1 - Team; }
  bool TakingRestart(int Team) const;
  Footballer& Keeper(int Team) { return Players[PlayerId(Team, 0)]; }
  const Footballer& Keeper(int Team) const { return Players[PlayerId(Team, 0)]; }
  double TeamRating(int Team) const { return Rating[Team]; }
  double SkillOf(int Id) const { return Skill[Id]; }
  const Club& ClubOf(int Team) const { return Team == 0 ? Config.Home : Config.Away; }
  int LastTouchTeam() const { return LastTouch < 0 ? -1 : Players[LastTouch].Team; }
  int PossessionTeam() const { return PossTeam; }
  int CurrentPassTarget() const { return PassTarget; }
  /** The minute on the scoreboard, 0 to 90. */
  int Minute() const;
  bool UserHasBall() const { return HasBall(0); }
  bool UserDefending() const { return Defending(0); }
  bool UserTakingRestart() const { return TakingRestart(0); }

  /** Moves the match on by Dt. */
  void Step(const MatchInput& Input = {});
  void ContinueAfterGoal();
  void ContinueAfterHalfTime();
  /** How your swipe free kick or penalty went. */
  void ResolveSetPiece(SetPieceOutcome Outcome);
  static bool InShootingRange(const V3& Spot);

  // Test and debugging hooks.
  void DebugPlaceBall(const V3& Pos, const V3& Vel, int LastTouchPlayer);
  void DebugGiveBall(int Id);
  void DebugFoul(int FouledId, int FoulerId);
  void DebugKick(int Id, const BallState& Launch, MatchEventKind Kind);

private:
  static constexpr double Accel = 16;
  static constexpr double GoalPause = 3;
  static constexpr double HalfTimePause = 2.5;
  static constexpr double PickupReach = 0.75;
  static constexpr double SetupTime = 1.2;
  static constexpr double AiRestartDelay = 2;
  static constexpr double UserRestartTimeout = 6;

  std::array<int, 2> Ctl{-1, -1};
  std::array<double, 2> Charge{};
  Rng Random;
  std::array<double, 2> Rating{};
  std::array<double, PlayerCount> Skill{};
  int FirstKickoff = 0;
  int LastGoalTeam = 0;
  int PossTeam = -1;
  int PassTarget = -1;
  V3 PassPoint;
  bool bShotLive = false;
  int ShotTeam = 0;
  double SinceShot = 10;
  std::array<double, 2> KeeperError{};
  std::array<double, 2> HoldTime{};
  std::array<double, 2> Idle{};
  std::array<int, 2> Chaser{-1, -1};
  std::array<int, 2> Presser{-1, -1};
  std::array<int, 2> Cover{-1, -1};
  std::array<double, PlayerCount> NextDecision{};
  std::array<double, PlayerCount> RunUntil{};
  std::array<V3, PlayerCount> RunTarget{};
  std::array<V3, PlayerCount> DribbleDir{};

  struct PassChoice {
    Footballer* Best = nullptr;
    bool bThrough = false;
    double Score = 0;
  };

  // MatchSim.cpp
  bool IsUser(const Footballer& P) const { return Human(P.Team) && P.Id == Ctl[P.Team]; }
  void Emit(MatchEventKind Kind, int Team, int Player, const V3& Pos, double Amount = 0);
  void MovePlayers();
  void Move(Footballer& P);
  static void ClampPlayer(Footballer& P);
  void Separate();
  Footballer* NearestToBall(int Team, int Exclude);
  double NearestOpponentDistance(const Footballer& P) const;
  V3 BallFrom(const Footballer& P) const;
  void UserControl(int T, const MatchInput& Input);
  void UserShoot(Footballer& C, double Power, const V3& MoveDir, double Stick);

  // MatchSimRules.cpp
  void StepLive(const MatchInput& Input);
  void IdleStep();
  void SetPhase(MatchPhase Next);
  void CheckOut();
  void ScoreGoal(int Team);
  void EndHalf();
  void AwardFoul(const Footballer& Fouled, const Footballer& Fouler);
  void StartKickOff(int Team);
  void StartRestart(RestartKind Kind, int Team, V3 Spot);
  static int WallFor(const V3& Spot);
  int ChooseTaker(RestartKind Kind, int Team, const V3& Spot) const;
  void PlaceForSetPiece();
  V3 AimOf() const;
  V3 TakePosition() const;
  V3 RestartTarget(const Footballer& P) const;
  void StepRestart(const MatchInput& Input);
  void GoLive();
  void UserRestartKick(Footballer& Taker, const V3& Aim, bool bThrough, bool bShoot, double Power);
  void AiRestart(Footballer& Taker);
  Footballer& NearestMate(const Footballer& P);
  Footballer& BestThrowTarget(const Footballer& Taker);
  void ThrowBall(Footballer& Taker, const Footballer& To);
  void CrossBall(Footballer& Taker, const Footballer* To);

  // MatchSimAi.cpp
  void StepBall();
  void Pickup();
  void TakeBall(Footballer& P);
  void Deflect(Footballer& P);
  void Header(Footballer& P);
  void KickBall(Footballer& P, V3 Velocity, V3 Spin, MatchEventKind Kind, int Target, bool bShot = false);
  void PassTo(Footballer& P, const Footballer& To, bool bThrough, MatchEventKind Kind = MatchEventKind::Pass);
  void PassToPoint(Footballer& P, V3 Dest, int Target, MatchEventKind Kind, bool bLoft);
  bool LaneBlocked(const V3& From, const V3& To, int Team) const;
  void Shoot(Footballer& P, double Power, double AimX, double AimY);
  void Tackle(Footballer& P);
  Footballer* PickReceiver(const Footballer& From, V3 Dir, double MaxDistance = 45);
  void KeeperStep(int Team);
  bool KeeperIsNearest(const Footballer& K) const;
  void TrySave(Footballer& K, int Team, int End, const V3& Lb, const V3& Lv, const V3& Lk);
  void KeeperDistribute(Footballer& K);
  void AssignRoles();
  void Think(Footballer& P);
  V3 ReceivePoint(const Footballer& P) const;
  V3 InterceptPoint(const Footballer& P) const;
  void Support(Footballer& P, const Footballer& Carrier);
  double LastLineDepth(int T) const;
  void Defend(Footballer& P, const Footballer& Carrier);
  void CarrierThink(Footballer& P);
  void AiShoot(Footballer& P);
  void ClearBall(Footballer& P);
  PassChoice EvaluatePasses(const Footballer& P);
  double FreeAhead(const Footballer& P) const;
  V3 DribbleDirFor(const Footballer& P) const;
};

}  // namespace Swerve
