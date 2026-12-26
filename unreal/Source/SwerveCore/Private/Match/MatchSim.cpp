#include "SwerveCore/Config.h"

#include "SwerveCore/Match/MatchSim.h"

#include <cmath>
#include <limits>

#include "MatchSimShared.h"

namespace Swerve {

using namespace MatchSimDetail;

MatchSim::MatchSim(MatchConfig InConfig, uint32_t Seed) : Config(std::move(InConfig)), Random(Seed == 0 ? 1 : Seed) {
  for (int T = 0; T < 2; T++) {
    const std::optional<std::vector<double>>& Skills = T == 0 ? Config.HomeSkills : Config.AwaySkills;
    const double Team = ClubOf(T).Rating;
    double Sum = 0;
    for (int S = 0; S < Formation::Slots; S++) {
      double V = Skills && S < static_cast<int>(Skills->size()) ? (*Skills)[S] : Team;
      V = std::isnan(V) ? Team : Clamp(V, 0.3, 1.1);
      Skill[PlayerId(T, S)] = V;
      Sum += V;
    }
    Rating[T] = Sum / Formation::Slots;
  }
  for (int T = 0; T < 2; T++) {
    for (int S = 0; S < Formation::Slots; S++) {
      const int Id = PlayerId(T, S);
      Footballer& P = Players[Id];
      P.Id = Id;
      P.Team = T;
      P.Slot = S;
      P.Role = Formation::RoleOf(S);
      P.Number = Formation::NumberOf(S);
      P.Pace = (0.86 + 0.16 * Skill[Id]) * (P.Role == Role::Forward ? 1.03 : 1);
    }
  }
  FirstKickoff = Random.Chance(0.5) ? 0 : 1;
  StartKickOff(FirstKickoff);
}

bool MatchSim::TakingRestart(int Team) const {
  return Human(Team) && (Phase == MatchPhase::Restart || Phase == MatchPhase::KickOff) && Restart.Team == Team &&
         Restart.Taker == Ctl[Team];
}

int MatchSim::Minute() const {
  const double Played = JsMath::Floor(Clock / Config.HalfLength * 45);
  return (Played >= 45 ? 45 : Played > 0 ? static_cast<int>(Played) : 0) + (Half == 2 ? 45 : 0);
}

void MatchSim::Emit(MatchEventKind Kind, int Team, int Player, const V3& Pos, double Amount) {
  Events.push_back({Kind, Team, Player, Pos, Amount});
}

// ------------------------------------------------------------------ movement
void MatchSim::MovePlayers() {
  for (Footballer& P : Players) Move(P);
  Separate();
}

void MatchSim::Move(Footballer& P) {
  P.KickCooldown = JsMath::Max(0, P.KickCooldown - Dt);
  P.TackleCooldown = JsMath::Max(0, P.TackleCooldown - Dt);
  P.KickAnim = JsMath::Max(0, P.KickAnim - Dt);
  P.TackleAnim = JsMath::Max(0, P.TackleAnim - Dt);
  P.HeaderAnim = JsMath::Max(0, P.HeaderAnim - Dt);
  P.DiveAnim = JsMath::Max(0, P.DiveAnim - Dt);
  if (P.Stun > 0) {
    P.Stun = JsMath::Max(0, P.Stun - Dt);
    P.Vel = P.Vel.Mul(JsMath::Exp(-6 * Dt));
    P.Pos = P.Pos.Add(P.Vel.Mul(Dt));
    ClampPlayer(P);
    return;
  }
  const V3 To = F::Flat(P.Target.Sub(P.Pos));
  const double D = To.Length();
  double Top = (P.bSprinting ? SprintSpeed : JogSpeed) * P.Pace;
  if (Owner == P.Id) Top *= 0.9;
  if (IsUser(P) && Charge[P.Team] > 0) Top *= 0.6;
  const double Speed = P.TargetSpeed > 0 ? JsMath::Min(P.TargetSpeed, Top) : Top;
  const V3 Want = D > 0.15 ? To.Div(D).Mul(JsMath::Min(Speed, D * 3)) : V3();
  V3 Dv = Want.Sub(P.Vel);
  const double Max = Accel * Dt * (P.IsKeeper() ? 1.4 : 1);
  const double Dvl = Dv.Length();
  if (Dvl > Max) Dv = Dv.Mul(Max / Dvl);
  P.Vel = P.Vel.Add(Dv);
  P.Pos = P.Pos.Add(P.Vel.Mul(Dt));
  ClampPlayer(P);
  const double Sp = P.Vel.Length();
  const V3 Face = Sp > 0.5 ? P.Vel.Div(Sp) : F::Flat(Ball.Position().Sub(P.Pos));
  const double Fl = Face.Length();
  if (Fl > 1e-3) P.Dir = TurnToward(P.Dir, Face.Div(Fl), (Sp > 0.5 ? 10 : 5) * Dt);
  P.RunPhase += Sp * Dt * 1.45;
}

void MatchSim::ClampPlayer(Footballer& P) {
  P.Pos = V3(Clamp(P.Pos.X, -F::HalfWidth - 3, F::HalfWidth + 3), 0, Clamp(P.Pos.Z, F::FarGoalZ - 3, 3));
  if (!P.Pos.IsFinite()) P.Pos = V3(0, 0, F::HalfwayZ);
  if (!P.Vel.IsFinite()) P.Vel = V3();
}

void MatchSim::Separate() {
  const double Min = 0.7;
  for (int I = 0; I < PlayerCount; I++) {
    for (int J = I + 1; J < PlayerCount; J++) {
      Footballer& A = Players[I];
      Footballer& B = Players[J];
      const V3 D = F::Flat(B.Pos.Sub(A.Pos));
      const double L = D.Length();
      if (L >= Min || L < 1e-4) continue;
      const V3 Push = D.Div(L).Mul((Min - L) * 0.5);
      A.Pos = A.Pos.Sub(Push);
      B.Pos = B.Pos.Add(Push);
    }
  }
}

// ------------------------------------------------------------------ helpers
Footballer* MatchSim::NearestToBall(int Team, int Exclude) {
  Footballer* Best = nullptr;
  double Bd = std::numeric_limits<double>::infinity();
  const V3 B = Ball.Position();
  for (Footballer& P : Players) {
    if (P.Team != Team || P.IsKeeper() || P.Id == Exclude) continue;
    const double D = F::FlatDistance(P.Pos, B);
    if (D < Bd) {
      Bd = D;
      Best = &P;
    }
  }
  return Best;
}

double MatchSim::NearestOpponentDistance(const Footballer& P) const {
  double Best = 99;
  for (const Footballer& O : Players)
    if (O.Team != P.Team) Best = JsMath::Min(Best, F::FlatDistance(O.Pos, P.Pos));
  return Best;
}

V3 MatchSim::BallFrom(const Footballer& P) const {
  if (Owner == P.Id && !P.bHolding) return V3(P.Pos.X + P.Dir.X * 0.45, Pitch::BallRadius, P.Pos.Z + P.Dir.Z * 0.45);
  return Ball.Position();
}

// ------------------------------------------------------------------ your controls
void MatchSim::UserControl(int T, const MatchInput& Input) {
  if (Ctl[T] < 0 || Players[Ctl[T]].Team != T || Players[Ctl[T]].IsKeeper()) Ctl[T] = NearestToBall(T, -1)->Id;
  V3 MoveDir = F::Flat(Input.Move);
  double M = MoveDir.Length();
  if (M > 1) {
    MoveDir = MoveDir.Div(M);
    M = 1;
  }
  Idle[T] = M < 0.15 ? Idle[T] + Dt : 0;
  const bool bHaveBall = Owner == Ctl[T];
  const bool bDefending = Defending(T);
  if (!bHaveBall) {
    const Footballer& Current = Players[Ctl[T]];
    const Footballer* Nearest = NearestToBall(T, -1);
    if (Input.bSwitch) {
      const Footballer* Next = NearestToBall(T, Current.Id);
      if (Next) Ctl[T] = Next->Id;
    } else if ((bDefending || Owner < 0) && Idle[T] > 0.5 && Nearest && Nearest->Id != Current.Id &&
               F::FlatDistance(Nearest->Pos, Ball.Position()) + 3 < F::FlatDistance(Current.Pos, Ball.Position()) &&
               Nearest->Id != PassTarget) {
      Ctl[T] = Nearest->Id;
    }
  }
  Footballer& C = Players[Ctl[T]];
  if (!C.CanAct()) return;
  if (Input.bPressHeld && bDefending) {
    const Footballer& Carrier = Players[Owner];
    C.Target = Carrier.Pos.Add(F::Flat(Carrier.Vel).Mul(0.25));
    C.bSprinting = true;
    C.TargetSpeed = 0;
    if (F::FlatDistance(C.Pos, Carrier.Pos) < 1.1 && C.TackleCooldown <= 0) Tackle(C);
  } else if (M > 0.1) {
    C.Target = C.Pos.Add(MoveDir.Mul(4));
    C.bSprinting = Input.bSprint;
    C.TargetSpeed = M * (Input.bSprint ? SprintSpeed : JogSpeed) * C.Pace;
  } else {
    C.Target = C.Pos;
    C.bSprinting = false;
    C.TargetSpeed = 0;
  }
  if (Input.bTackle && bDefending) Tackle(C);
  if (Phase != MatchPhase::Live) return;
  if (!bHaveBall) {
    Charge[T] = 0;
    return;
  }
  const V3 Aim = M > 0.2 ? MoveDir : C.Dir;
  if (Input.bPass || Input.bThrough) {
    const Footballer* To = PickReceiver(C, Aim);
    if (To) PassTo(C, *To, Input.bThrough);
    else PassToPoint(C, F::ClampToPitch(C.Pos.Add(Aim.Mul(14)), 1), -1, MatchEventKind::Pass, false);
    return;
  }
  if (Input.bShootHeld) {
    Charge[T] = JsMath::Min(1, Charge[T] + Dt / 0.9);
  } else if (Charge[T] > 0) {
    const double Power = Charge[T];
    Charge[T] = 0;
    UserShoot(C, Power, MoveDir, M);
  }
}

void MatchSim::UserShoot(Footballer& C, double Power, const V3& MoveDir, double Stick) {
  const int End = F::AttackEnd(C.Team);
  double AimX;
  if (Stick > 0.2) AimX = Clamp(F::DirToEnd(MoveDir, End).X / JsMath::Max(0.2, Stick) * 3.2, -3.2, 3.2);
  else AimX = F::ToEnd(Keeper(1 - C.Team).Pos, End).X > 0 ? -2.4 : 2.4;
  Shoot(C, 0.2 + 0.8 * Power, AimX, 0.3 + Power * 1.7);
}

// ------------------------------------------------------------------ test and debugging hooks
void MatchSim::DebugPlaceBall(const V3& Pos, const V3& Vel, int LastTouchPlayer) {
  SetPhase(MatchPhase::Live);
  Owner = -1;
  for (Footballer& P : Players) P.bHolding = false;
  Ball.State = MakeBall(Pos, Vel);
  LastTouch = LastTouchPlayer;
  PassTarget = -1;
  bShotLive = false;
}

void MatchSim::DebugGiveBall(int Id) {
  if (Phase != MatchPhase::Live) SetPhase(MatchPhase::Live);
  Footballer& P = Players[Id];
  Ball.State = MakeBall(V3(P.Pos.X + P.Dir.X * 0.45, Pitch::BallRadius, P.Pos.Z + P.Dir.Z * 0.45));
  TakeBall(P);
}

void MatchSim::DebugFoul(int FouledId, int FoulerId) { AwardFoul(Players[FouledId], Players[FoulerId]); }

void MatchSim::DebugKick(int Id, const BallState& Launch, MatchEventKind Kind) {
  if (Phase != MatchPhase::Live) SetPhase(MatchPhase::Live);
  Footballer& P = Players[Id];
  P.Pos = F::Flat(Launch.P);
  Owner = -1;
  Ball.State = Launch;
  KickBall(P, Launch.V, Launch.Spin, Kind, -1, Kind == MatchEventKind::Shot);
}

}  // namespace Swerve
