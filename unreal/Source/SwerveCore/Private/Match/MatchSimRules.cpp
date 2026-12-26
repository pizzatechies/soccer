#include "SwerveCore/Config.h"

#include "SwerveCore/Match/MatchSim.h"

#include <algorithm>
#include <cmath>
#include <limits>

#include "MatchSimShared.h"
#include "SwerveCore/Match/Kicks.h"

namespace Swerve::MatchSimDetail {

struct CornerSpot {
  int Slot;
  double X, Z;
};
/** Where the attackers run for a corner, in the frame of the goal they attack. */
static constexpr std::array<CornerSpot, 6> CornerAttack{
    CornerSpot{2, -4, -7}, CornerSpot{3, 4, -6}, CornerSpot{6, 0, -11}, CornerSpot{7, -2, -4}, CornerSpot{9, 3, -9.5}, CornerSpot{10, -6, -12}};
static constexpr std::array<V2, 8> CornerDefend{V2(-3, -3), V2(3, -3), V2(0, -6), V2(-5, -8), V2(5, -8), V2(0, -10), V2(-7, -5), V2(7, -5)};

static MatchEventKind EventFor(RestartKind Kind) {
  switch (Kind) {
    case RestartKind::ThrowIn: return MatchEventKind::ThrowIn;
    case RestartKind::Corner: return MatchEventKind::Corner;
    case RestartKind::GoalKick: return MatchEventKind::GoalKick;
    case RestartKind::FreeKick: return MatchEventKind::FreeKick;
    case RestartKind::Penalty: return MatchEventKind::Penalty;
    case RestartKind::KickOff:
    case RestartKind::KeeperBall: break;
  }
  return MatchEventKind::KickOff;
}

}  // namespace Swerve::MatchSimDetail

namespace Swerve {

using namespace MatchSimDetail;

// ------------------------------------------------------------------ stepping
void MatchSim::Step(const MatchInput& Input) {
  Events.clear();
  Time += Dt;
  PhaseTime += Dt;
  switch (Phase) {
    case MatchPhase::Goal:
      IdleStep();
      if (!Config.bHoldPauses && PhaseTime >= GoalPause) ContinueAfterGoal();
      return;
    case MatchPhase::HalfTime:
      if (!Config.bHoldPauses && PhaseTime >= HalfTimePause) ContinueAfterHalfTime();
      return;
    case MatchPhase::FullTime:
      IdleStep();
      return;
    case MatchPhase::SwipeSetPiece:
      if (!Config.bHoldPauses && PhaseTime >= 1) ResolveSetPiece(SetPieceOutcome::Missed);
      return;
    case MatchPhase::KickOff:
      StepRestart(Restart.Team == 0 ? Input : MatchInput());
      break;
    case MatchPhase::Restart:
      Clock += Dt;
      StepRestart(Restart.Team == 0 ? Input : MatchInput());
      break;
    case MatchPhase::Live:
      Clock += Dt;
      StepLive(Input);
      break;
  }
  if (Clock >= Config.HalfLength && (Phase == MatchPhase::Live || Phase == MatchPhase::Restart)) EndHalf();
}

void MatchSim::StepLive(const MatchInput& Input) {
  SinceShot += Dt;
  AssignRoles();
  if (Config.bUserControlled) UserControl(0, Input);
  if (Phase != MatchPhase::Live) return;
  for (Footballer& P : Players) {
    if (IsUser(P)) continue;
    Think(P);
    if (Phase != MatchPhase::Live) return;
  }
  KeeperStep(0);
  KeeperStep(1);
  if (Phase != MatchPhase::Live) return;
  MovePlayers();
  StepBall();
  if (Phase != MatchPhase::Live) return;
  CheckOut();
  if (Owner >= 0) Stats.Possession[Players[Owner].Team] += Dt;
}

void MatchSim::IdleStep() {
  for (Footballer& P : Players) {
    P.Target = P.Pos;
    P.TargetSpeed = 0;
    P.bSprinting = false;
  }
  MovePlayers();
  Ball.Step(Dt, nullptr);
}

void MatchSim::SetPhase(MatchPhase Next) {
  Phase = Next;
  PhaseTime = 0;
  Charge = {0, 0};
}

// ------------------------------------------------------------------ continuing from pauses
void MatchSim::ContinueAfterGoal() {
  if (Phase != MatchPhase::Goal) return;
  for (Footballer& P : Players) P.bCelebrating = false;
  if (Clock >= Config.HalfLength) EndHalf();
  else StartKickOff(1 - LastGoalTeam);
}

void MatchSim::ContinueAfterHalfTime() {
  if (Phase != MatchPhase::HalfTime) return;
  Half = 2;
  Clock = 0;
  StartKickOff(1 - FirstKickoff);
}

void MatchSim::ResolveSetPiece(SetPieceOutcome Outcome) {
  if (Phase != MatchPhase::SwipeSetPiece) return;
  LastTouch = PendingSetPiece.Taker;
  PossTeam = 0;
  Stats.Shots[0]++;
  switch (Outcome) {
    case SetPieceOutcome::Goal:
      bShotLive = true;
      ShotTeam = 0;
      Ball.State = MakeBall(V3(0, 0.8, 1.2));
      ScoreGoal(0);
      break;
    case SetPieceOutcome::Saved:
      Stats.OnTarget[0]++;
      StartRestart(RestartKind::KeeperBall, 1, F::ToEnd(V3(0, 0, -6), F::DefendEnd(1)));
      break;
    case SetPieceOutcome::Missed:
      StartRestart(RestartKind::GoalKick, 1, F::ToEnd(V3(Random.Chance(0.5) ? 5 : -5, 0, -F::GoalAreaDepth), F::DefendEnd(1)));
      break;
  }
}

// ------------------------------------------------------------------ rules
void MatchSim::CheckOut() {
  const V3 B = Ball.Position();
  for (int End = 0; End < 2; End++) {
    const V3 L = F::ToEnd(B, End);
    if (L.Z <= 2 * Pitch::PostRadius + Pitch::BallRadius) continue;
    if (std::fabs(L.X) < Pitch::GoalHalfWidth && L.Y < Pitch::GoalHeight) {
      ScoreGoal(End);
      return;
    }
    const int Attackers = End, Defenders = 1 - End;
    const double Side = L.X >= 0 ? 1 : -1;
    if (LastTouchTeam() == Defenders) {
      Stats.Corners[Attackers]++;
      StartRestart(RestartKind::Corner, Attackers, F::ToEnd(V3(Side * (F::HalfWidth - 0.4), 0, -0.4), End));
    } else {
      StartRestart(RestartKind::GoalKick, Defenders, F::ToEnd(V3(Side * 5, 0, -F::GoalAreaDepth), End));
    }
    return;
  }
  if (std::fabs(B.X) > F::HalfWidth + Pitch::BallRadius) {
    const int Team = LastTouchTeam() == 0 ? 1 : 0;
    StartRestart(RestartKind::ThrowIn, Team, V3(JsMath::Sign(B.X) * F::HalfWidth, 0, Clamp(B.Z, F::FarGoalZ + 1, -1)));
  }
}

void MatchSim::ScoreGoal(int Team) {
  Score[Team]++;
  const int Scorer = LastTouchTeam() == Team ? LastTouch : -1;
  Stats.Goals.push_back({Team, std::clamp(Minute() + 1, 1, 90), Scorer >= 0 ? Players[Scorer].Number : 0});
  if (bShotLive && ShotTeam == Team) Stats.OnTarget[Team]++;
  bShotLive = false;
  LastGoalTeam = Team;
  Owner = -1;
  PassTarget = -1;
  for (Footballer& P : Players) {
    P.bHolding = false;
    P.bCelebrating = P.Team == Team;
  }
  SetPhase(MatchPhase::Goal);
  Emit(MatchEventKind::Goal, Team, Scorer, Ball.Position());
}

void MatchSim::EndHalf() {
  Owner = -1;
  for (Footballer& P : Players) P.bHolding = false;
  if (Half == 1) {
    SetPhase(MatchPhase::HalfTime);
    Emit(MatchEventKind::HalfTime, -1, -1, Ball.Position());
  } else {
    SetPhase(MatchPhase::FullTime);
    Emit(MatchEventKind::FullTime, -1, -1, Ball.Position());
  }
}

void MatchSim::AwardFoul(const Footballer& Fouled, const Footballer& Fouler) {
  Stats.Fouls[Fouler.Team]++;
  Emit(MatchEventKind::Foul, Fouler.Team, Fouler.Id, Fouled.Pos);
  const int Team = Fouled.Team;
  const int End = F::AttackEnd(Team);
  const V3 Spot = F::Flat(Fouled.Pos);
  if (F::InBox(Spot, End)) StartRestart(RestartKind::Penalty, Team, F::ToEnd(V3(0, 0, -F::PenaltySpot), End));
  else StartRestart(RestartKind::FreeKick, Team, F::ClampToPitch(Spot, 0.5));
}

// ------------------------------------------------------------------ restarts
void MatchSim::StartKickOff(int Team) {
  for (Footballer& P : Players) {
    P.Pos = Formation::KickoffSpot(P.Team, P.Slot, P.Team == Team);
    P.Vel = V3();
    P.Dir = F::Forward(P.Team);
    P.Target = P.Pos;
    P.Stun = 0;
    P.KickCooldown = 0;
    P.TackleCooldown = 0;
    P.bHolding = false;
    P.bCelebrating = false;
  }
  const V3 Centre(0, 0, F::HalfwayZ);
  Ball.State = MakeBall(V3(0, Pitch::BallRadius, F::HalfwayZ));
  Owner = -1;
  LastTouch = -1;
  PassTarget = -1;
  bShotLive = false;
  Restart = {RestartKind::KickOff, Team, Centre, PlayerId(Team, Formation::KickoffTaker)};
  for (int T = 0; T < 2; T++)
    if (Human(T)) Ctl[T] = Team == T ? Restart.Taker : PlayerId(T, Formation::KickoffTaker);
  SetPhase(MatchPhase::KickOff);
  Emit(MatchEventKind::KickOff, Team, Restart.Taker, Centre);
}

void MatchSim::StartRestart(RestartKind Kind, int Team, V3 Spot) {
  Spot = Spot.WithY(0);
  Owner = -1;
  for (Footballer& P : Players) P.bHolding = false;
  PassTarget = -1;
  bShotLive = false;
  const int Taker = ChooseTaker(Kind, Team, Spot);
  Restart = {Kind, Team, Spot, Taker};
  Ball.State = MakeBall(V3(Spot.X, Pitch::BallRadius, Spot.Z));
  if (Kind == RestartKind::KeeperBall) {
    Footballer& K = Players[Taker];
    K.Pos = Spot;
    K.bHolding = true;
    Owner = K.Id;
    LastTouch = K.Id;
    PossTeam = Team;
  }
  if (Human(Team) && !Players[Taker].IsKeeper()) Ctl[Team] = Taker;
  if (Kind != RestartKind::KeeperBall) Emit(EventFor(Kind), Team, Taker, Spot);
  if (Config.bUserControlled && Config.bSwipeSetPieces && Team == 0 &&
      (Kind == RestartKind::Penalty || (Kind == RestartKind::FreeKick && InShootingRange(Spot)))) {
    PendingSetPiece = {Kind, Ball.Position(), Kind == RestartKind::Penalty ? 0 : WallFor(Spot), Taker};
    PlaceForSetPiece();
    SetPhase(MatchPhase::SwipeSetPiece);
    Emit(MatchEventKind::SetPieceSwipe, 0, Taker, Ball.Position());
    return;
  }
  SetPhase(MatchPhase::Restart);
}

bool MatchSim::InShootingRange(const V3& Spot) {
  const double D = JsMath::Hypot(Spot.X, Spot.Z);
  return D < 32 && Spot.Z < -F::BoxDepth + 0.5 && std::fabs(Spot.X) < D * 0.7;
}

int MatchSim::WallFor(const V3& Spot) {
  const double D = JsMath::Hypot(Spot.X, Spot.Z);
  return D < 20 ? 4 : D < 26 ? 3 : 2;
}

int MatchSim::ChooseTaker(RestartKind Kind, int Team, const V3& Spot) const {
  if (Kind == RestartKind::KickOff) return PlayerId(Team, Formation::KickoffTaker);
  if (Kind == RestartKind::GoalKick || Kind == RestartKind::KeeperBall) return PlayerId(Team, 0);
  if (Kind == RestartKind::Penalty) return PlayerId(Team, 10);
  int Best = PlayerId(Team, 9);
  double Bd = std::numeric_limits<double>::infinity();
  for (const Footballer& P : Players) {
    if (P.Team != Team || P.IsKeeper()) continue;
    const double D = F::FlatDistance(P.Pos, Spot);
    if (D < Bd) {
      Bd = D;
      Best = P.Id;
    }
  }
  return Best;
}

void MatchSim::PlaceForSetPiece() {
  for (Footballer& P : Players) {
    P.Pos = F::ClampToPitch(RestartTarget(P), 0.5);
    P.Vel = V3();
    P.Target = P.Pos;
  }
  Footballer& Taker = Players[Restart.Taker];
  Taker.Pos = TakePosition();
  Taker.Dir = Heading(F::Flat(Restart.Spot.Neg()));
}

V3 MatchSim::AimOf() const {
  const V3 Spot = Restart.Spot;
  if (Restart.Kind == RestartKind::ThrowIn) return V3(-JsMath::Sign(Spot.X), 0, 0);
  if (Restart.Kind == RestartKind::KickOff)
    return Heading(V3(Restart.Team == 0 ? 1 : -1, 0, 0).Sub(F::Forward(Restart.Team).Mul(0.3)));
  return Heading(F::Flat(F::GoalCenter(F::AttackEnd(Restart.Team)).Sub(Spot)));
}

V3 MatchSim::TakePosition() const {
  const V3 Spot = Restart.Spot;
  if (Restart.Kind == RestartKind::ThrowIn) return V3(Spot.X + JsMath::Sign(Spot.X) * 0.3, 0, Spot.Z);
  return Spot.Sub(AimOf().Mul(0.55));
}

V3 MatchSim::RestartTarget(const Footballer& P) const {
  const V3 Spot = Restart.Spot;
  const bool bAttacking = P.Team == Restart.Team;
  const int End = F::AttackEnd(Restart.Team);
  V3 T = Formation::Target(P.Team, P.Slot, Spot, bAttacking);
  const RestartKind Kind = Restart.Kind;
  if (Kind == RestartKind::KickOff) return Formation::KickoffSpot(P.Team, P.Slot, bAttacking);
  if (Kind == RestartKind::Corner) {
    if (bAttacking) {
      for (const CornerSpot& C : CornerAttack)
        if (C.Slot == P.Slot) T = F::ToEnd(V3(C.X, 0, C.Z), End);
    } else if (!P.IsKeeper() && P.Slot <= 8) {
      const V2 C = CornerDefend[(P.Slot - 1) % static_cast<int>(CornerDefend.size())];
      T = F::ToEnd(V3(C.X, 0, C.Y), End);
    }
  } else if (Kind == RestartKind::Penalty) {
    if (P.IsKeeper() && !bAttacking) return F::ToEnd(V3(0, 0, -0.3), End);
    if (F::InBox(T, End)) {
      const V3 L = F::ToEnd(T, End);
      T = F::ToEnd(V3(L.X, 0, -F::BoxDepth - 2 - (P.Slot % 3)), End);
    }
  } else if (Kind == RestartKind::FreeKick) {
    const V3 Goal = F::GoalCenter(End);
    if (!bAttacking && !P.IsKeeper() && F::FlatDistance(Spot, Goal) < 30 && P.Slot >= 5 && P.Slot <= 7) {
      const V3 Dir = Heading(F::Flat(Goal.Sub(Spot)));
      const V3 Side(Dir.Z, 0, -Dir.X);
      return Spot.Add(Dir.Mul(9.15)).Add(Side.Mul((P.Slot - 6) * 0.6));
    }
  }
  if (!bAttacking && Kind != RestartKind::ThrowIn) {
    const V3 Away = F::Flat(T.Sub(Spot));
    const double D = Away.Length();
    if (D < 9.3) T = Spot.Add((D > 0.1 ? Away.Div(D) : F::Forward(Restart.Team).Neg()).Mul(9.3));
  }
  return F::ClampToPitch(T, 0.5);
}

void MatchSim::StepRestart(const MatchInput& Input) {
  Footballer& Taker = Players[Restart.Taker];
  for (Footballer& P : Players) {
    if (P.Id == Taker.Id) continue;
    P.Target = RestartTarget(P);
    P.TargetSpeed = 0;
    P.bSprinting = F::FlatDistance(P.Pos, P.Target) > 4;
  }
  const V3 Take = TakePosition();
  Taker.Target = Take;
  Taker.bSprinting = true;
  MovePlayers();
  const V3 Hold = Taker.bHolding ? V3(Taker.Pos.X + Taker.Dir.X * 0.35, 1.05, Taker.Pos.Z + Taker.Dir.Z * 0.35)
                                 : V3(Restart.Spot.X, Pitch::BallRadius, Restart.Spot.Z);
  Ball.State = MakeBall(Hold);
  bool bInPlace = F::FlatDistance(Taker.Pos, Take) < 0.6;
  if (!bInPlace && PhaseTime > 3.5) {
    Taker.Pos = Take;
    bInPlace = true;
  }
  if (!bInPlace || PhaseTime < SetupTime) return;
  Taker.Vel = V3();
  Taker.Target = Taker.Pos;
  Taker.Dir = AimOf();
  const int Rt = Restart.Team;
  if (TakingRestart(Rt) && !Taker.IsKeeper()) {
    const V3 MoveDir = F::Flat(Input.Move);
    const V3 Aim = MoveDir.Length() > 0.2 ? Heading(MoveDir) : Taker.Dir;
    if (Input.bPass || Input.bThrough) {
      GoLive();
      UserRestartKick(Taker, Aim, Input.bThrough, false, 0);
      return;
    }
    if (Input.bShootHeld) {
      Charge[Rt] = JsMath::Min(1, Charge[Rt] + Dt / 0.9);
    } else if (Charge[Rt] > 0) {
      const double Power = Charge[Rt];
      GoLive();
      UserRestartKick(Taker, Aim, false, true, Power);
      return;
    }
    if (PhaseTime > UserRestartTimeout + SetupTime) {
      GoLive();
      AiRestart(Taker);
    }
    return;
  }
  if (PhaseTime > AiRestartDelay) {
    GoLive();
    AiRestart(Taker);
  }
}

void MatchSim::GoLive() {
  const RestartKind K = Restart.Kind;
  if (K == RestartKind::KickOff || K == RestartKind::FreeKick || K == RestartKind::Penalty)
    Emit(MatchEventKind::Whistle, Restart.Team, Restart.Taker, Restart.Spot);
  SetPhase(MatchPhase::Live);
}

void MatchSim::UserRestartKick(Footballer& Taker, const V3& Aim, bool bThrough, bool bShoot, double Power) {
  switch (Restart.Kind) {
    case RestartKind::ThrowIn: {
      const Footballer* To = PickReceiver(Taker, Aim, 25);
      ThrowBall(Taker, To ? *To : NearestMate(Taker));
      return;
    }
    case RestartKind::Corner: CrossBall(Taker, PickReceiver(Taker, Aim, 50)); return;
    case RestartKind::Penalty: UserShoot(Taker, bShoot ? Power : 0.7, Aim, 1); return;
    default: break;
  }
  if (bShoot) {
    UserShoot(Taker, Power, Aim, 1);
    return;
  }
  const Footballer* To = PickReceiver(Taker, Aim);
  if (To) PassTo(Taker, *To, bThrough);
  else PassToPoint(Taker, F::ClampToPitch(Taker.Pos.Add(Aim.Mul(14)), 1), -1, MatchEventKind::Pass, false);
}

void MatchSim::AiRestart(Footballer& Taker) {
  switch (Restart.Kind) {
    case RestartKind::KickOff: PassTo(Taker, Players[PlayerId(Taker.Team, 10)], false); return;
    case RestartKind::ThrowIn: ThrowBall(Taker, BestThrowTarget(Taker)); return;
    case RestartKind::Corner: CrossBall(Taker, nullptr); return;
    case RestartKind::GoalKick:
    case RestartKind::KeeperBall: KeeperDistribute(Taker); return;
    case RestartKind::Penalty: {
      const double Power = Random.Range(0.6, 0.85);
      const double Side = Random.Chance(0.5) ? 1 : -1;
      const double AimX = Side * Random.Range(1.6, 3.1);
      const double AimY = Random.Range(0.3, 1.9);
      Shoot(Taker, Power, AimX, AimY);
      return;
    }
    case RestartKind::FreeKick: {
      const V3 L = F::ToEnd(Taker.Pos, F::AttackEnd(Taker.Team));
      const double D = JsMath::Hypot(L.X, L.Z);
      if (D < 28 && std::fabs(L.X) < D * 0.6 && Random.Chance(0.55)) {
        AiShoot(Taker);
        return;
      }
      const PassChoice Choice = EvaluatePasses(Taker);
      if (Choice.Best) PassTo(Taker, *Choice.Best, Choice.bThrough);
      else ClearBall(Taker);
      return;
    }
  }
}

Footballer& MatchSim::NearestMate(const Footballer& P) {
  // Team slot 1 only stands in if no distance is a number, which ClampPlayer rules out.
  Footballer* Best = &Players[PlayerId(P.Team, P.Slot == 1 ? 2 : 1)];
  double Bd = std::numeric_limits<double>::infinity();
  for (Footballer& M : Players) {
    if (M.Team != P.Team || M.Id == P.Id || M.IsKeeper()) continue;
    const double D = F::FlatDistance(M.Pos, P.Pos);
    if (D < Bd) {
      Bd = D;
      Best = &M;
    }
  }
  return *Best;
}

Footballer& MatchSim::BestThrowTarget(const Footballer& Taker) {
  Footballer* Best = nullptr;
  double BestScore = -std::numeric_limits<double>::infinity();
  for (Footballer& M : Players) {
    if (M.Team != Taker.Team || M.Id == Taker.Id || M.IsKeeper()) continue;
    const double D = F::FlatDistance(M.Pos, Taker.Pos);
    if (D > 22 || D < 4) continue;
    double Space = 99;
    for (const Footballer& O : Players)
      if (O.Team != Taker.Team) Space = JsMath::Min(Space, F::FlatDistance(O.Pos, M.Pos));
    const double Worth =
        JsMath::Min(Space, 8) + (F::Depth(M.Pos, M.Team) - F::Depth(Taker.Pos, Taker.Team)) * 10 + Random.Range(0, 1.5);
    if (Worth > BestScore) {
      BestScore = Worth;
      Best = &M;
    }
  }
  return Best ? *Best : NearestMate(Taker);
}

void MatchSim::ThrowBall(Footballer& Taker, const Footballer& To) {
  const V3 From(Restart.Spot.X, 2.1, Restart.Spot.Z);
  const V3 Dest = To.Pos.Add(F::Flat(To.Vel).Mul(0.5)).Add(V3(0, 0.6, 0));
  const double D = F::FlatDistance(From, Dest);
  V3 V = Kicks::Lofted(From, Dest, 0.45 + D * 0.03);
  const double S = V.Length();
  if (S > 17) V = V.Mul(17 / S);
  Ball.State = MakeBall(From);
  KickBall(Taker, V, V3(), MatchEventKind::Pass, To.Id);
  PassPoint = Dest;
}

void MatchSim::CrossBall(Footballer& Taker, const Footballer* To) {
  const int End = F::AttackEnd(Taker.Team);
  if (!To) {
    double BestD = std::numeric_limits<double>::infinity();
    const double X = Random.Range(-3, 3);
    const double Z = -Random.Range(6, 10);
    const V3 Aim = F::ToEnd(V3(X, 0, Z), End);
    for (const Footballer& M : Players) {
      if (M.Team != Taker.Team || M.Id == Taker.Id || M.IsKeeper() || !F::InBox(M.Pos, End)) continue;
      const double D = F::FlatDistance(M.Pos, Aim) + Random.Range(0, 3);
      if (D < BestD) {
        BestD = D;
        To = &M;
      }
    }
  }
  V3 Dest;
  if (To) {
    Dest = To->Pos;
  } else {
    const double X = Random.Range(-5, 5);
    const double Z = -Random.Range(5, 11);
    Dest = F::ToEnd(V3(X, 0, Z), End);
  }
  Dest = Dest.WithY(1.6);
  V3 V = Kicks::Lofted(Ball.Position(), Dest, 1.25);
  V = RotateY(V, Random.Gaussian() * (0.02 + (1 - Skill[Taker.Id]) * 0.05));
  KickBall(Taker, V, V3(), MatchEventKind::Pass, To ? To->Id : -1);
  PassPoint = Dest;
}

}  // namespace Swerve
