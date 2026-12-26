#include "SwerveCore/Config.h"

#include "SwerveCore/Match/MatchSim.h"

#include <cmath>
#include <limits>

#include "MatchSimShared.h"
#include "SwerveCore/Match/Kicks.h"

namespace Swerve {

using namespace MatchSimDetail;

// ------------------------------------------------------------------ ball play
void MatchSim::StepBall() {
  if (Owner >= 0) {
    const Footballer& O = Players[Owner];
    V3 P;
    if (O.bHolding) {
      P = V3(O.Pos.X + O.Dir.X * 0.35, 1.05, O.Pos.Z + O.Dir.Z * 0.35);
    } else {
      const double Lead = 0.5 + O.Vel.Length() * 0.025;
      P = LerpV(Ball.State.P, V3(O.Pos.X + O.Dir.X * Lead, Pitch::BallRadius, O.Pos.Z + O.Dir.Z * Lead), 0.5).WithY(Pitch::BallRadius);
    }
    Ball.State = {P, O.Vel, V3()};
    return;
  }
  Ball.Step(Dt, &Events);
  Pickup();
}

void MatchSim::Pickup() {
  const V3 B = Ball.Position();
  if (B.Y > 2.5) return;
  const double BallSpeed = Ball.Velocity().Length();
  Footballer* Best = nullptr;
  double BestD = std::numeric_limits<double>::infinity();
  for (Footballer& P : Players) {
    if (P.IsKeeper() || !P.CanAct() || P.KickCooldown > 0) continue;
    const double D = F::FlatDistance(P.Pos, B);
    if (B.Y < 0.9) {
      const double Reach = P.Id == PassTarget ? 1.0 : PickupReach;
      if (D < Reach && D < BestD) {
        Best = &P;
        BestD = D;
      }
    } else if (D < 0.7 && BallSpeed > 3) {
      Header(P);
      return;
    }
  }
  if (!Best) return;
  const double Rel = Ball.Velocity().Sub(Best->Vel).Length();
  if (Rel > 17 && Best->Id != PassTarget) Deflect(*Best);
  else TakeBall(*Best);
}

void MatchSim::TakeBall(Footballer& P) {
  const int Prev = PossTeam;
  Owner = P.Id;
  LastTouch = P.Id;
  PossTeam = P.Team;
  PassTarget = -1;
  bShotLive = false;
  Emit(MatchEventKind::Possession, P.Team, P.Id, Ball.Position(), Prev != P.Team ? 1 : 0);
  if (Human(P.Team) && !P.IsKeeper()) Ctl[P.Team] = P.Id;
}

void MatchSim::Deflect(Footballer& P) {
  const BallState S = Ball.State;
  const V3 V = S.V;
  const double X = -V.X * 0.25 + Random.Range(-2.5, 2.5);
  const double Z = -V.Z * 0.25 + Random.Range(-2.5, 2.5);
  Ball.State.V = V3(X, std::fabs(V.Y) * 0.3 + 1.5, Z);
  LastTouch = P.Id;
  P.KickCooldown = 0.25;
  bShotLive = false;
  Emit(MatchEventKind::Clearance, P.Team, P.Id, S.P, V.Length());
}

void MatchSim::Header(Footballer& P) {
  P.HeaderAnim = 0.45;
  const int End = F::AttackEnd(P.Team);
  const V3 L = F::ToEnd(Ball.Position(), End);
  const double Dist = JsMath::Hypot(L.X, L.Z);
  if (Dist < 16 && L.Z < -1) {
    const double Err = 0.6 + (1 - Skill[P.Id]) * 1.2;
    double AimX = Random.Range(-3, 3);
    AimX += Random.Gaussian() * Err * 0.5;
    double AimY = Random.Range(0.3, 2.2);
    AimY += Random.Gaussian() * Err * 0.4;
    const BallState S = Kicks::Shot(Ball.Position(), End, AimX, JsMath::Max(0.15, AimY), 0.25, 0);
    KickBall(P, S.V, V3(), MatchEventKind::Header, -1, true);
    return;
  }
  const Footballer* Mate = PickReceiver(P, F::Forward(P.Team), 25);
  const V3 Dir = Mate ? Heading(F::Flat(Mate->Pos.Sub(Ball.Position()))) : F::Forward(P.Team);
  if (Mate) PassPoint = Mate->Pos;
  KickBall(P, Dir.Mul(10).Add(V3(0, 3.5, 0)), V3(), MatchEventKind::Header, Mate ? Mate->Id : -1);
}

void MatchSim::KickBall(Footballer& P, V3 Velocity, V3 Spin, MatchEventKind Kind, int Target, bool bShot) {
  const V3 Pos = BallFrom(P);
  Owner = -1;
  P.bHolding = false;
  Ball.State = {Pos, Velocity, Spin};
  P.KickCooldown = 0.3;
  if (Kind != MatchEventKind::Header) P.KickAnim = 0.3;
  LastTouch = P.Id;
  PossTeam = P.Team;
  PassTarget = Target;
  bShotLive = bShot;
  if (bShot) {
    ShotTeam = P.Team;
    SinceShot = 0;
    Stats.Shots[P.Team]++;
    const int Other = 1 - P.Team;
    KeeperError[Other] = std::fabs(Random.Gaussian()) * 0.35 * (1.1 - Skill[Keeper(Other).Id]);
  }
  if (Human(P.Team) && Target >= 0 && !Players[Target].IsKeeper()) Ctl[P.Team] = Target;
  if (P.Id == Ctl[P.Team]) Charge[P.Team] = 0;
  Emit(Kind, P.Team, P.Id, Pos, Velocity.Length());
}

void MatchSim::PassTo(Footballer& P, const Footballer& To, bool bThrough, MatchEventKind Kind) {
  const V3 From = BallFrom(P);
  const double D = F::FlatDistance(From, To.Pos);
  const V3 Dest = bThrough ? To.Pos.Add(F::Forward(To.Team).Mul(5 + D * 0.12)).Add(F::Flat(To.Vel).Mul(0.4))
                           : To.Pos.Add(F::Flat(To.Vel).Mul(D / 18));
  PassToPoint(P, F::ClampToPitch(Dest, 1.5), To.Id, Kind, false);
}

void MatchSim::PassToPoint(Footballer& P, V3 Dest, int Target, MatchEventKind Kind, bool bLoft) {
  const V3 From = BallFrom(P);
  const double D = F::FlatDistance(From, Dest);
  const double Pressure = NearestOpponentDistance(P) < 2 ? 0.05 : 0;
  const double Err = 0.02 + (1 - Skill[P.Id]) * 0.1 + Pressure;
  const bool bLofted = bLoft || D > 32 || LaneBlocked(From, Dest, P.Team);
  V3 V;
  if (bLofted) {
    V = Kicks::Lofted(From, V3(Dest.X, Pitch::BallRadius, Dest.Z), 0.8 + D * 0.032);
  } else {
    const double Speed = Kicks::GroundSpeed(JsMath::Max(1, D), 6) * (1 + Random.Gaussian() * 0.05);
    V = Heading(F::Flat(Dest.Sub(From))).Mul(Speed);
  }
  V = RotateY(V, Random.Gaussian() * Err);
  KickBall(P, V, V3(), Kind, Target);
  PassPoint = Dest;
}

bool MatchSim::LaneBlocked(const V3& From, const V3& To, int Team) const {
  const V3 Seg = F::Flat(To.Sub(From));
  const double Len2 = Seg.LengthSq();
  if (Len2 < 1) return false;
  for (const Footballer& O : Players) {
    if (O.Team == Team) continue;
    const V3 Rel = F::Flat(O.Pos.Sub(From));
    const double T = Rel.Dot(Seg) / Len2;
    if (T < 0.15 || T > 0.9) continue;
    if (Rel.Sub(Seg.Mul(T)).Length() < 1.6) return true;
  }
  return false;
}

void MatchSim::Shoot(Footballer& P, double Power, double AimX, double AimY) {
  const int End = F::AttackEnd(P.Team);
  const V3 From = BallFrom(P);
  const V3 L = F::ToEnd(From, End);
  const double Dist = JsMath::Hypot(L.X, L.Z);
  const double Pressure = NearestOpponentDistance(P) < 2 ? 1 : 0;
  const double Err = 0.25 + (1 - Skill[P.Id]) * 0.9 + Dist * 0.03 + Pressure * 0.35;
  AimX += Random.Gaussian() * Err;
  AimY += Random.Gaussian() * Err * 0.6 + JsMath::Max(0, Power - 0.8) * 3;
  const double Curl = Random.Range(-0.25, 0.25);
  const BallState S = Kicks::Shot(From, End, AimX, JsMath::Max(0.15, AimY), Power, Curl);
  KickBall(P, S.V, S.Spin, MatchEventKind::Shot, -1, true);
}

void MatchSim::Tackle(Footballer& P) {
  if (P.TackleCooldown > 0 || !P.CanAct()) return;
  P.TackleCooldown = 0.8;
  P.TackleAnim = 0.45;
  if (Owner < 0) return;
  Footballer& C = Players[Owner];
  if (C.Team == P.Team) return;
  const double D = F::FlatDistance(P.Pos, C.Pos);
  if (D > 1.7 || C.bHolding) {
    P.Stun = 0.35;
    return;
  }
  const V3 From = D > 1e-3 ? F::Flat(P.Pos.Sub(C.Pos)).Div(D) : C.Dir.Neg();
  const double Front = C.Dir.Dot(From);
  const double Chance = 0.38 + 0.35 * Skill[P.Id] - 0.2 * Skill[C.Id] + 0.22 * Front;
  Emit(MatchEventKind::Tackle, P.Team, P.Id, C.Pos);
  if (Random.NextFloat() < Chance) {
    Owner = -1;
    LastTouch = P.Id;
    const double X = Random.Range(-1, 1);
    const double Z = Random.Range(-1, 1);
    Ball.State = MakeBall(Ball.Position(), F::Flat(P.Dir).Mul(3).Add(V3(X, 0, Z)));
    C.Stun = 0.4;
    C.KickCooldown = 0.5;
    if (Random.Chance(0.5)) TakeBall(P);
    return;
  }
  P.Stun = 0.7;
  const double Foul = Front < -0.3 ? 0.6 : Front < 0.3 ? 0.25 : 0.1;
  if (Random.NextFloat() < Foul) AwardFoul(C, P);
}

Footballer* MatchSim::PickReceiver(const Footballer& From, V3 Dir, double MaxDistance) {
  Dir = Heading(F::Flat(Dir));
  const bool bBackwards = Dir.Dot(F::Forward(From.Team)) < -0.5;
  Footballer* Best = nullptr;
  double BestScore = -std::numeric_limits<double>::infinity();
  for (Footballer& M : Players) {
    if (M.Team != From.Team || M.Id == From.Id) continue;
    if (M.IsKeeper() && !bBackwards) continue;
    const V3 To = F::Flat(M.Pos.Sub(From.Pos));
    const double D = To.Length();
    if (D < 3 || D > MaxDistance) continue;
    const double Cos = To.Div(D).Dot(Dir);
    if (Cos < 0.57) continue;
    const double Worth = Cos * 3 - D / 25;
    if (Worth > BestScore) {
      BestScore = Worth;
      Best = &M;
    }
  }
  return Best;
}

// ------------------------------------------------------------------ keepers
void MatchSim::KeeperStep(int Team) {
  Footballer& K = Keeper(Team);
  if (!K.CanAct()) return;
  const int End = F::DefendEnd(Team);
  const double R = Skill[K.Id];
  if (K.bHolding) {
    K.Target = K.Pos;
    K.TargetSpeed = 0;
    HoldTime[Team] += Dt;
    if (HoldTime[Team] > 1.3) KeeperDistribute(K);
    return;
  }
  HoldTime[Team] = 0;
  const V3 Lb = F::ToEnd(Ball.Position(), End);
  const V3 Lv = F::DirToEnd(Ball.Velocity(), End);
  V3 Lk = F::ToEnd(K.Pos, End);
  bool bThreat = false;
  if (Owner < 0 && Lv.Z > 4 && Lb.Z < Lk.Z + 0.4 && LastTouchTeam() != Team) {
    const double T = (Lk.Z - Lb.Z) / Lv.Z;
    if (T > 0 && T < 2.2) {
      const double Px = Lb.X + Lv.X * T;
      const double Py = JsMath::Max(Pitch::BallRadius, Lb.Y + Lv.Y * T - 0.5 * BallPhysics::Gravity * T * T);
      if (std::fabs(Px) < Pitch::GoalHalfWidth + 1.5 && Py < 3.2) {
        bThreat = true;
        const double Reaction = 0.36 - 0.16 * R;
        if (SinceShot > Reaction) {
          const double Dx = Px - Lk.X;
          if (std::fabs(Dx) > 0.8 && K.DiveAnim <= 0) {
            K.DiveAnim = 1.0;
            K.DiveSide = JsMath::Sign(Dx);
            K.DiveHeight = Clamp(Py / 2.3, 0, 1);
          }
          const double DiveSpeed = 3.0 + 1.9 * R;
          Lk = Lk.WithX(Lk.X + Clamp(Dx, -DiveSpeed * Dt, DiveSpeed * Dt));
          K.Pos = F::ToEnd(V3(Lk.X, 0, Lk.Z), End);
        }
        K.Vel = V3();
        K.Target = K.Pos;
        K.TargetSpeed = 0;
      }
    }
  }
  if (!bThreat) {
    V3 Target;
    const double Dist = JsMath::Hypot(Lb.X, Lb.Z);
    const bool bLoose = Owner < 0;
    const bool bInBox = F::InBox(Ball.Position(), End);
    if (bLoose && bInBox && Lb.Y < 2.4 && KeeperIsNearest(K)) {
      Target = V3(Lb.X, 0, JsMath::Min(-0.3, Lb.Z));
      K.bSprinting = true;
    } else {
      double D = Clamp(0.6 + Dist * 0.05, 0.6, 3.5);
      if (Owner >= 0 && Players[Owner].Team != Team && bInBox && Dist < 12) D = JsMath::Min(Dist * 0.45, 5);
      const V3 Dir = Dist > 0.1 ? V3(Lb.X, 0, Lb.Z).Div(Dist) : V3(0, 0, -1);
      Target = Dir.Mul(D);
      Target = V3(Clamp(Target.X, -3, 3), 0, JsMath::Min(-0.3, Target.Z));
      K.bSprinting = F::FlatDistance(F::ToEnd(Target, End), K.Pos) > 3;
    }
    K.Target = F::ToEnd(Target, End);
    K.TargetSpeed = 0;
  }
  TrySave(K, Team, End, Lb, Lv, Lk);
}

bool MatchSim::KeeperIsNearest(const Footballer& K) const {
  const double Mine = F::FlatDistance(K.Pos, Ball.Position());
  for (const Footballer& P : Players) {
    if (P.Team == K.Team) continue;
    if (F::FlatDistance(P.Pos, Ball.Position()) < Mine + 0.5) return false;
  }
  return true;
}

void MatchSim::TrySave(Footballer& K, int Team, int End, const V3& Lb, const V3& Lv, const V3& Lk) {
  if (Owner >= 0 || (LastTouch == K.Id && K.KickCooldown > 0)) return;
  if (!F::InBox(Ball.Position(), End) && Lb.Z < -F::BoxDepth) return;
  const double R = Skill[K.Id];
  const bool bDiving = K.DiveAnim > 0;
  const double Reach = (bDiving ? 1.15 : 0.8) * (0.85 + 0.25 * R) - (bShotLive ? KeeperError[Team] : 0);
  const double Top = bDiving ? 1.6 + 1.2 * K.DiveHeight : 2.45;
  const double Dz = std::fabs(Lb.Z - Lk.Z), Dx = std::fabs(Lb.X - Lk.X);
  if (Dz > 0.5 || Dx > Reach || Lb.Y > Top) return;
  const double Speed = Lv.Length();
  double CatchChance = (Speed < 14 ? 0.95 : Speed < 22 ? 0.7 : 0.35) * (0.7 + 0.3 * R);
  if (Lb.Y > 2.2 || (bDiving && Dx > 1)) CatchChance *= 0.5;
  if (bShotLive && ShotTeam != Team) Stats.OnTarget[ShotTeam]++;
  bShotLive = false;
  if (Random.NextFloat() < CatchChance) {
    Owner = K.Id;
    K.bHolding = true;
    LastTouch = K.Id;
    PossTeam = Team;
    PassTarget = -1;
    Emit(MatchEventKind::Catch, Team, K.Id, Ball.Position(), Speed);
    return;
  }
  double Side = Lb.X - Lk.X;
  if (std::fabs(Side) < 0.1) Side = Random.Chance(0.5) ? 1 : -1;
  const double X = JsMath::Sign(Side) * Random.Range(3, 7);
  const double Y = Random.Range(1, 4);
  const double Z = -std::fabs(Lv.Z) * Random.Range(0.15, 0.35);
  Ball.State.V = F::DirToEnd(V3(X, Y, Z), End);
  Ball.State.Spin = V3();
  LastTouch = K.Id;
  K.KickCooldown = 0.4;
  Emit(MatchEventKind::Save, Team, K.Id, Ball.Position(), Speed);
}

void MatchSim::KeeperDistribute(Footballer& K) {
  HoldTime[K.Team] = 0;
  const Footballer* ShortBest = nullptr;
  const Footballer* LongBest = nullptr;
  double ShortScore = -std::numeric_limits<double>::infinity(), LongScore = ShortScore;
  for (const Footballer& M : Players) {
    if (M.Team != K.Team || M.IsKeeper()) continue;
    double Space = 99;
    for (const Footballer& O : Players)
      if (O.Team != K.Team) Space = JsMath::Min(Space, F::FlatDistance(O.Pos, M.Pos));
    const double D = F::FlatDistance(M.Pos, K.Pos);
    if (M.Role == Role::Defender && D < 35 && Space > 8) {
      const double S = Space + Random.Range(0, 3);
      if (S > ShortScore) {
        ShortScore = S;
        ShortBest = &M;
      }
    }
    if (M.Role != Role::Defender) {
      const double S = JsMath::Min(Space, 10) + F::Depth(M.Pos, M.Team) * 8 + Random.Range(0, 3);
      if (S > LongScore) {
        LongScore = S;
        LongBest = &M;
      }
    }
  }
  if (ShortBest && Random.Chance(0.6)) PassTo(K, *ShortBest, false);
  else if (LongBest) PassToPoint(K, LongBest->Pos, LongBest->Id, MatchEventKind::Clearance, true);
  else ClearBall(K);
}

// ------------------------------------------------------------------ AI
void MatchSim::AssignRoles() {
  for (int T = 0; T < 2; T++) {
    Chaser[T] = Presser[T] = Cover[T] = -1;
    const int User = Human(T) ? Ctl[T] : -1;
    if (Owner >= 0 && Players[Owner].Team == T) continue;
    const V3 Focus = Owner >= 0 ? Players[Owner].Pos : Ball.Position().Add(F::Flat(Ball.Velocity()).Mul(0.4));
    const Footballer* First = nullptr;
    const Footballer* Second = nullptr;
    double D1 = std::numeric_limits<double>::infinity(), D2 = D1;
    for (const Footballer& P : Players) {
      if (P.Team != T || P.IsKeeper() || !P.CanAct()) continue;
      const double D = F::FlatDistance(P.Pos, Focus) / P.Pace;
      if (D < D1) {
        Second = First;
        D2 = D1;
        First = &P;
        D1 = D;
      } else if (D < D2) {
        Second = &P;
        D2 = D;
      }
    }
    if (!First) continue;
    if (Owner < 0) {
      Chaser[T] = First->Id == User ? -1 : First->Id;
      continue;
    }
    if (First->Id == User) {
      Cover[T] = Second ? Second->Id : -1;
    } else {
      Presser[T] = First->Id;
      Cover[T] = Second && Second->Id != User ? Second->Id : -1;
    }
  }
}

void MatchSim::Think(Footballer& P) {
  if (P.IsKeeper() || !P.CanAct()) return;
  const int T = P.Team;
  if (Owner == P.Id) {
    CarrierThink(P);
    return;
  }
  P.bSprinting = false;
  P.TargetSpeed = 0;
  if (Owner < 0) {
    if (P.Id == PassTarget) {
      P.Target = ReceivePoint(P);
      P.bSprinting = true;
      return;
    }
    if (P.Id == Chaser[T]) {
      P.Target = InterceptPoint(P);
      P.bSprinting = true;
      return;
    }
    P.Target = Formation::Target(T, P.Slot, Ball.Position(), PossTeam == T);
    P.bSprinting = F::FlatDistance(P.Pos, P.Target) > 8;
    return;
  }
  const Footballer& Carrier = Players[Owner];
  if (Carrier.Team == T) Support(P, Carrier);
  else Defend(P, Carrier);
}

V3 MatchSim::ReceivePoint(const Footballer& P) const {
  const V3 B = Ball.Position();
  if (B.Y > 1.2) return PassPoint;
  const V3 V = F::Flat(Ball.Velocity());
  const double S = V.Length();
  if (S < 0.5) return F::Flat(B);
  const V3 Dir = V.Div(S);
  const double Along = JsMath::Max(0, F::Flat(P.Pos.Sub(B)).Dot(Dir));
  return F::Flat(B).Add(Dir.Mul(Along));
}

V3 MatchSim::InterceptPoint(const Footballer& P) const {
  const V3 B = F::Flat(Ball.Position());
  const V3 V = F::Flat(Ball.Velocity());
  const double Speed = SprintSpeed * P.Pace;
  for (int I = 0; I <= 20; I++) {
    const double Tau = I * 0.1;
    const V3 At = B.Add(V.Mul(Tau * JsMath::Max(0.3, 1 - 0.25 * Tau)));
    if (F::FlatDistance(P.Pos, At) <= Speed * Tau + 0.5) return F::ClampToPitch(At, -1);
  }
  return F::ClampToPitch(B.Add(V.Mul(1.2)), -1);
}

void MatchSim::Support(Footballer& P, const Footballer& Carrier) {
  const int T = P.Team;
  V3 Target = Formation::Target(T, P.Slot, Ball.Position(), true);
  const bool bRunner = P.Role == Role::Forward || P.Slot == 5 || P.Slot == 8;
  if (bRunner) {
    if (Time < RunUntil[P.Id]) {
      Target = RunTarget[P.Id];
      P.bSprinting = true;
    } else if (F::Depth(Carrier.Pos, T) > 0.3 && F::Depth(P.Pos, T) > F::Depth(Carrier.Pos, T) - 0.05 &&
               Random.NextFloat() < 0.3 * Dt) {
      const double Line = JsMath::Min(LastLineDepth(T) + 0.06, 0.94);
      RunTarget[P.Id] = F::FromTeamFrame(T, F::Across(P.Pos, T) * 0.8, Line);
      RunUntil[P.Id] = Time + 2.5;
      Target = RunTarget[P.Id];
      P.bSprinting = true;
    }
  }
  const V3 Away = F::Flat(Target.Sub(Carrier.Pos));
  const double D = Away.Length();
  if (D < 7 && D > 0.1) Target = Carrier.Pos.Add(Away.Div(D).Mul(7));
  P.Target = F::ClampToPitch(Target, 1);
  if (!P.bSprinting) P.bSprinting = F::FlatDistance(P.Pos, P.Target) > 10;
}

double MatchSim::LastLineDepth(int T) const {
  double Best = 0;
  for (const Footballer& O : Players)
    if (O.Team != T && !O.IsKeeper()) Best = JsMath::Max(Best, F::Depth(O.Pos, T));
  return Best;
}

void MatchSim::Defend(Footballer& P, const Footballer& Carrier) {
  const int T = P.Team;
  const V3 Goal = F::GoalCenter(F::DefendEnd(T));
  if (P.Id == Presser[T]) {
    const V3 Cp = Carrier.Pos.Add(F::Flat(Carrier.Vel).Mul(0.3));
    P.Target = Cp.Add(Heading(F::Flat(Goal.Sub(Cp))).Mul(0.7));
    const double D = F::FlatDistance(P.Pos, Carrier.Pos);
    P.bSprinting = D > 3;
    if (D < 1.4 && P.TackleCooldown <= 0 && Time >= NextDecision[P.Id]) {
      NextDecision[P.Id] = Time + 0.25 + (1 - Skill[P.Id]) * 0.3;
      const double Will = (0.3 + 0.35 * Skill[P.Id]) * (Human(T) ? 0.6 : 1);
      if (Random.NextFloat() < Will) Tackle(P);
    }
    return;
  }
  if (P.Id == Cover[T]) {
    P.Target = Carrier.Pos.Add(Heading(F::Flat(Goal.Sub(Carrier.Pos))).Mul(6));
    P.bSprinting = F::FlatDistance(P.Pos, P.Target) > 4;
    return;
  }
  V3 Target = Formation::Target(T, P.Slot, Ball.Position(), false);
  const Footballer* Mark = nullptr;
  double Md = 9;
  for (const Footballer& O : Players) {
    if (O.Team == T || O.IsKeeper() || O.Id == Owner) continue;
    const double D = F::FlatDistance(O.Pos, Target);
    if (D < Md) {
      Md = D;
      Mark = &O;
    }
  }
  if (Mark) Target = Mark->Pos.Add(Heading(F::Flat(Goal.Sub(Mark->Pos))).Mul(1.8));
  P.Target = F::ClampToPitch(Target, 0.5);
  P.bSprinting = F::FlatDistance(P.Pos, P.Target) > 6;
}

void MatchSim::CarrierThink(Footballer& P) {
  const int T = P.Team;
  if (Time < NextDecision[P.Id]) {
    P.Target = F::ClampToPitch(P.Pos.Add(DribbleDir[P.Id].Mul(4)), 1.5);
    return;
  }
  NextDecision[P.Id] = Time + 0.25 + (1 - Skill[P.Id]) * 0.35 + Random.Range(0, 0.15);
  const V3 L = F::ToEnd(P.Pos, F::AttackEnd(T));
  const double Dist = JsMath::Hypot(L.X, L.Z);
  const double Pressure = NearestOpponentDistance(P);
  if (F::Depth(P.Pos, T) < 0.2 && Pressure < 3.5) {
    ClearBall(P);
    return;
  }
  if (Dist < 27 && std::fabs(L.X) < 17 && L.Z < -3) {
    double Chance = Dist < 11 ? 0.85 : Dist < 17 ? 0.55 : Dist < 22 ? 0.32 : 0.14;
    if (Pressure < 2.5) Chance += 0.15;
    if (FreeAhead(P) > 8) Chance += 0.1;
    if (Random.NextFloat() < Chance) {
      AiShoot(P);
      return;
    }
  }
  const PassChoice Choice = EvaluatePasses(P);
  const double Dribble = JsMath::Min(FreeAhead(P), 14) * 0.14 + (Dist < 30 ? 0.4 : 0);
  if (Choice.Best && (Choice.Score > Dribble || (Pressure < 2 && Choice.Score > Dribble - 1.2))) {
    PassTo(P, *Choice.Best, Choice.bThrough);
    return;
  }
  const V3 Dir = DribbleDirFor(P);
  DribbleDir[P.Id] = Dir;
  P.Target = F::ClampToPitch(P.Pos.Add(Dir.Mul(4)), 1.5);
  P.bSprinting = FreeAhead(P) > 6;
  P.TargetSpeed = 0;
}

void MatchSim::AiShoot(Footballer& P) {
  const double Kx = F::ToEnd(Keeper(1 - P.Team).Pos, F::AttackEnd(P.Team)).X;
  double Side = Kx > 0 ? -1 : 1;
  if (Random.Chance(0.3)) Side = -Side;
  const double Power = Random.Range(0.5, 0.9);
  const double AimX = Side * Random.Range(1.8, 3.2);
  const double AimY = Random.Range(0.3, 2.0);
  Shoot(P, Power, AimX, AimY);
}

void MatchSim::ClearBall(Footballer& P) {
  const int T = P.Team;
  const double Across = Random.Range(-22, 22);
  const double Depth = JsMath::Min(0.85, F::Depth(P.Pos, T) + Random.Range(0.3, 0.45));
  PassToPoint(P, F::FromTeamFrame(T, Across, Depth), -1, MatchEventKind::Clearance, true);
}

MatchSim::PassChoice MatchSim::EvaluatePasses(const Footballer& P) {
  PassChoice Out;
  Out.Score = -std::numeric_limits<double>::infinity();
  const int T = P.Team;
  const double MyDepth = F::Depth(P.Pos, T);
  const double Pressure = NearestOpponentDistance(P);
  for (Footballer& M : Players) {
    if (M.Team != T || M.Id == P.Id) continue;
    if (M.IsKeeper() && !(MyDepth < 0.35 && Pressure < 3)) continue;
    for (const bool bThrough : {false, true}) {
      if (bThrough && !(Time < RunUntil[M.Id] || M.Vel.Dot(F::Forward(T)) > 3)) continue;
      V3 Dest = bThrough ? M.Pos.Add(F::Forward(T).Mul(6)).Add(F::Flat(M.Vel).Mul(0.4)) : M.Pos;
      Dest = F::ClampToPitch(Dest, 1.5);
      const double D = F::FlatDistance(P.Pos, Dest);
      if (D < 5 || D > 40) continue;
      const double Progress = F::Depth(Dest, T) - MyDepth;
      double Lane = 99, Space = 99;
      const V3 Seg = F::Flat(Dest.Sub(P.Pos));
      const double Len2 = JsMath::Max(1, Seg.LengthSq());
      for (const Footballer& O : Players) {
        if (O.Team == T) continue;
        Space = JsMath::Min(Space, F::FlatDistance(O.Pos, Dest));
        const V3 Rel = F::Flat(O.Pos.Sub(P.Pos));
        const double U = Rel.Dot(Seg) / Len2;
        if (U > 0.05 && U < 1) Lane = JsMath::Min(Lane, Rel.Sub(Seg.Mul(U)).Length());
      }
      double Worth = Progress * 6 + JsMath::Min(Space, 8) * 0.25 + JsMath::Min(Lane, 5) * 0.3 - D * 0.02;
      if (Lane < 1.5) Worth -= 3;
      if (Space < 2) Worth -= 1.5;
      if (F::Depth(Dest, T) > 0.8) Worth += 1;
      Worth += Random.Range(-0.3, 0.3) * (1.4 - Skill[P.Id]);
      if (Worth > Out.Score) Out = {&M, bThrough, Worth};
    }
  }
  return Out;
}

double MatchSim::FreeAhead(const Footballer& P) const {
  const V3 Fwd = Heading(F::Flat(F::GoalCenter(F::AttackEnd(P.Team)).Sub(P.Pos)));
  double Best = 30;
  for (const Footballer& O : Players) {
    if (O.Team == P.Team) continue;
    const V3 Rel = F::Flat(O.Pos.Sub(P.Pos));
    const double D = Rel.Length();
    if (D < 0.1 || D > Best) continue;
    if (Rel.Div(D).Dot(Fwd) > 0.64) Best = D;
  }
  return Best;
}

V3 MatchSim::DribbleDirFor(const Footballer& P) const {
  const V3 Dir = Heading(F::Flat(F::GoalCenter(F::AttackEnd(P.Team)).Sub(P.Pos)));
  V3 Avoid;
  for (const Footballer& O : Players) {
    if (O.Team == P.Team) continue;
    const V3 Rel = F::Flat(O.Pos.Sub(P.Pos));
    const double D = Rel.Length();
    if (D > 6 || D < 0.05 || Rel.Dot(Dir) < 0) continue;
    const V3 Side(Dir.Z, 0, -Dir.X);
    const double S = Rel.Dot(Side) > 0 ? -1 : 1;
    Avoid = Avoid.Add(Side.Mul(S * (6 - D) / 6));
  }
  if (std::fabs(P.Pos.X) > F::HalfWidth - 4) Avoid = Avoid.Add(V3(-JsMath::Sign(P.Pos.X), 0, 0));
  return Heading(Dir.Add(Avoid.Mul(1.2)));
}

}  // namespace Swerve
