#include "SwerveCore/Config.h"

#include "SwerveCore/Match/MatchTypes.h"

#include <algorithm>

namespace Swerve {

const char* ToString(Role R) {
  switch (R) {
    case Role::Keeper: return "keeper";
    case Role::Defender: return "defender";
    case Role::Midfielder: return "midfielder";
    case Role::Forward: return "forward";
  }
  return "";
}

const char* ToString(MatchPhase Phase) {
  switch (Phase) {
    case MatchPhase::KickOff: return "kickOff";
    case MatchPhase::Live: return "live";
    case MatchPhase::Restart: return "restart";
    case MatchPhase::Goal: return "goal";
    case MatchPhase::HalfTime: return "halfTime";
    case MatchPhase::FullTime: return "fullTime";
    case MatchPhase::SwipeSetPiece: return "swipeSetPiece";
  }
  return "";
}

const char* ToString(RestartKind Kind) {
  switch (Kind) {
    case RestartKind::KickOff: return "kickOff";
    case RestartKind::ThrowIn: return "throwIn";
    case RestartKind::Corner: return "corner";
    case RestartKind::GoalKick: return "goalKick";
    case RestartKind::FreeKick: return "freeKick";
    case RestartKind::Penalty: return "penalty";
    case RestartKind::KeeperBall: return "keeperBall";
  }
  return "";
}

const char* ToString(SetPieceOutcome Outcome) {
  switch (Outcome) {
    case SetPieceOutcome::Goal: return "goal";
    case SetPieceOutcome::Saved: return "saved";
    case SetPieceOutcome::Missed: return "missed";
  }
  return "";
}

const char* ToString(MatchEventKind Kind) {
  switch (Kind) {
    case MatchEventKind::Whistle: return "whistle";
    case MatchEventKind::KickOff: return "kickOff";
    case MatchEventKind::Pass: return "pass";
    case MatchEventKind::Shot: return "shot";
    case MatchEventKind::Clearance: return "clearance";
    case MatchEventKind::Header: return "header";
    case MatchEventKind::Tackle: return "tackle";
    case MatchEventKind::Foul: return "foul";
    case MatchEventKind::Save: return "save";
    case MatchEventKind::Catch: return "catch";
    case MatchEventKind::Post: return "post";
    case MatchEventKind::Net: return "net";
    case MatchEventKind::Bounce: return "bounce";
    case MatchEventKind::Goal: return "goal";
    case MatchEventKind::ThrowIn: return "throwIn";
    case MatchEventKind::Corner: return "corner";
    case MatchEventKind::GoalKick: return "goalKick";
    case MatchEventKind::FreeKick: return "freeKick";
    case MatchEventKind::Penalty: return "penalty";
    case MatchEventKind::HalfTime: return "halfTime";
    case MatchEventKind::FullTime: return "fullTime";
    case MatchEventKind::SetPieceSwipe: return "setPieceSwipe";
    case MatchEventKind::Possession: return "possession";
  }
  return "";
}

int MatchStats::PossessionPercent(int Team) const {
  const double Total = Possession[0] + Possession[1];
  return Total <= 0 ? 50 : static_cast<int>(JsMath::Round(Possession[static_cast<size_t>(Team)] / Total * 100));
}

int MatchRewards::Coins(int GoalsFor, int GoalsAgainst) {
  const int Result = GoalsFor > GoalsAgainst ? Win : GoalsFor == GoalsAgainst ? Draw : Loss;
  return Result + PerGoal * std::max(0, GoalsFor);
}

}  // namespace Swerve
