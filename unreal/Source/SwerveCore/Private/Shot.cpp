#include "SwerveCore/Config.h"

#include "SwerveCore/Shot.h"

#include <cmath>
#include <numbers>

namespace Swerve {

const char* ToString(ShotEventKind Kind) {
  switch (Kind) {
    case ShotEventKind::Kick: return "kick";
    case ShotEventKind::Post: return "post";
    case ShotEventKind::Crossbar: return "crossbar";
    case ShotEventKind::KeeperParry: return "keeperParry";
    case ShotEventKind::KeeperCatch: return "keeperCatch";
    case ShotEventKind::WallBlock: return "wallBlock";
    case ShotEventKind::Bounce: return "bounce";
    case ShotEventKind::Goal: return "goal";
    case ShotEventKind::NetHit: return "netHit";
    case ShotEventKind::Wide: return "wide";
    case ShotEventKind::Over: return "over";
  }
  return "";
}

const char* ToString(MissKind Kind) {
  switch (Kind) {
    case MissKind::None: return "none";
    case MissKind::Saved: return "saved";
    case MissKind::Blocked: return "blocked";
    case MissKind::Post: return "post";
    case MissKind::Wide: return "wide";
    case MissKind::Over: return "over";
    case MissKind::Short: return "short";
  }
  return "";
}

ShotSimulator::ShotSimulator(ShotSetup InSetup) : Setup(std::move(InSetup)), Ball(MakeBall(Setup.BallStart)) {}

double ShotSimulator::WallJump(double T) {
  if (T < JumpStart || T > JumpStart + JumpTime) return 0;
  return JumpHeight * JsMath::Sin(std::numbers::pi * (T - JumpStart) / JumpTime);
}

Capsule ShotSimulator::WallCapsule(size_t I) const {
  const WallPlayer& P = Setup.Wall[I];
  const double J = bKicked ? WallJump(Time) : 0;
  return MakeCapsule(V3(P.X, WallLow + J, P.Z), V3(P.X, WallHigh + J, P.Z), WallRadius);
}

void ShotSimulator::Kick(BallState Launch) {
  if (bKicked) return;
  if (!Launch.P.IsFinite() || !Launch.V.IsFinite() || !Launch.Spin.IsFinite()) Launch = MakeBall(Setup.BallStart);
  bKicked = true;
  Ball = Launch;
  Start = Launch.P;
  Trail.push_back(Start.Flat());
  AddEvent(ShotEventKind::Kick, Launch.V.Length());
}

void ShotSimulator::Advance(double Dt) {
  if (!bKicked || Dt <= 0) return;
  Acc += JsMath::Min(Dt, 0.1);
  while (Acc >= Substep) {
    Acc -= Substep;
    StepOnce(Substep);
  }
}

void ShotSimulator::RunToEnd() {
  while (!bResolved && Time < TimeLimit + 0.5) Advance(0.05);
}

void ShotSimulator::StepOnce(double H) {
  Time += H;
  StepN++;
  if (Setup.Keeper) Setup.Keeper->Update(Time, H, Ball, Setup.Wind);
  if (bBallHeld && Setup.Keeper) {
    Ball = MakeBall(Setup.Keeper->HandsCenter());
    Settle();
    return;
  }
  const BallState Prev = Ball;
  Ball = BallPhysics::Step(Ball, H, Setup.Wind);
  Ground(H);
  Frame();
  Net(Prev);
  WallHits();
  KeeperHits();
  if (!bCrossedFront && StepN % 4 == 0) Trail.push_back(Ball.P.Flat());
  Lines(Prev);
  Settle();
}

void ShotSimulator::Ground(double H) {
  const double R = Pitch::BallRadius;
  if (Ball.P.Y > R) return;
  const V3 P = Ball.P.WithY(R);
  double Vx = Ball.V.X, Vy = Ball.V.Y, Vz = Ball.V.Z;
  V3 Spin = Ball.Spin;
  if (Vy < 0) {
    const double Impact = -Vy;
    if (Impact > 2.5) AddEvent(ShotEventKind::Bounce, Impact);
    if (Impact > 0.9) {
      Vy = Impact * 0.55;
      Vx *= 0.9;
      Vz *= 0.9;
    } else {
      Vy = 0;
    }
  }
  if (std::fabs(Vy) < 0.5) {
    const double Roll = JsMath::Exp(-0.8 * H);
    Vx *= Roll;
    Vz *= Roll;
    Spin = Spin.Mul(JsMath::Exp(-4 * H));
  }
  Ball = {P, V3(Vx, Vy, Vz), Spin};
}

void ShotSimulator::Frame() {
  const double Px = Pitch::GoalHalfWidth + Pitch::PostRadius;
  const double BarY = Pitch::GoalHeight + Pitch::PostRadius;
  const double Pz = Pitch::PostRadius;
  const std::array<Capsule, 3> Caps{
      MakeCapsule(V3(-Px, 0, Pz), V3(-Px, BarY, Pz), Pitch::PostRadius),
      MakeCapsule(V3(Px, 0, Pz), V3(Px, BarY, Pz), Pitch::PostRadius),
      MakeCapsule(V3(-Px, BarY, Pz), V3(Px, BarY, Pz), Pitch::PostRadius),
  };
  for (size_t I = 0; I < Caps.size(); I++) {
    const std::optional<Contact> C = Collide::SphereCapsule(Ball.P, Pitch::BallRadius, Caps[I]);
    if (C) {
      if (!FrameContact[I]) AddEvent(I == 2 ? ShotEventKind::Crossbar : ShotEventKind::Post, Ball.V.Length());
      FrameContact[I] = true;
      Report.bTouchedPost = true;
      Ball = Collide::Bounce(Ball, *C, 0.6, 0.9);
      Ball.Spin = Ball.Spin.Mul(0.5);
    } else {
      FrameContact[I] = false;
    }
  }
}

void ShotSimulator::Net(const BallState& Prev) {
  const double Px = Pitch::GoalHalfWidth + Pitch::PostRadius;
  const double BarY = Pitch::GoalHeight + Pitch::PostRadius;
  const double Front = Pitch::PostRadius, Back = Pitch::NetDepth;
  NetPlane(Prev, 2, Back, 0, -Px, Px, 1, 0, BarY);
  NetPlane(Prev, 0, -Px, 2, Front, Back, 1, 0, BarY);
  NetPlane(Prev, 0, Px, 2, Front, Back, 1, 0, BarY);
  NetPlane(Prev, 1, BarY, 0, -Px, Px, 2, Front, Back);
}

void ShotSimulator::NetPlane(const BallState& Prev, int Axis, double Value, int AxisU, double MinU, double MaxU,
                             int AxisV, double MinV, double MaxV) {
  const double R = Pitch::BallRadius;
  const V3 P = Ball.P;
  const double Dist = P.Get(Axis) - Value;
  if (std::fabs(Dist) >= R) return;
  const double U = P.Get(AxisU), W = P.Get(AxisV);
  if (U < MinU - R * 0.5 || U > MaxU + R * 0.5 || W < MinV - R * 0.5 || W > MaxV + R * 0.5) return;
  const double Before = Prev.P.Get(Axis) - Value;
  const double Side = Before != 0 ? JsMath::Sign(Before) : Dist != 0 ? JsMath::Sign(Dist) : -1;
  const V3 Normal = V3().Set(Axis, Side);
  BallState Next{P.Set(Axis, Value + Side * R), Ball.V, Ball.Spin};
  const V3 V = Next.V;
  const double Vn = V.Dot(Normal);
  if (Vn < 0) {
    const double Speed = V.Length();
    const V3 Tangent = V.Sub(Normal.Mul(Vn));
    Next.V = Tangent.Mul(0.35).Sub(Normal.Mul(Vn * 0.08));
    Next.Spin = Next.Spin.Mul(0.3);
    if (!bNetHit && Speed > 2) {
      bNetHit = true;
      Ball = Next;
      AddEvent(ShotEventKind::NetHit, Speed);
    }
  }
  Ball = Next;
}

void ShotSimulator::WallHits() {
  bool bTouching = false;
  for (size_t I = 0; I < Setup.Wall.size(); I++) {
    const std::optional<Contact> C = Collide::SphereCapsule(Ball.P, Pitch::BallRadius, WallCapsule(I));
    if (!C) continue;
    bTouching = true;
    if (!bWallContact) AddEvent(ShotEventKind::WallBlock, Ball.V.Length());
    Report.bHitWall = true;
    Ball = Collide::Bounce(Ball, *C, 0.3, 0.6);
    Ball.Spin = Ball.Spin.Mul(0.3);
  }
  bWallContact = bTouching;
}

void ShotSimulator::KeeperHits() {
  if (!Setup.Keeper) return;
  KeeperBrain& Keeper = *Setup.Keeper;
  const KeeperBrain::Colliders Parts = Keeper.GetColliders();
  const std::optional<Contact> HitBody = Collide::SphereCapsule(Ball.P, Pitch::BallRadius, Parts.Body);
  const std::optional<Contact> HitArms = HitBody ? std::nullopt : Collide::SphereCapsule(Ball.P, Pitch::BallRadius, Parts.Arms);
  if (!HitBody && !HitArms) {
    bKeeperContact = false;
    return;
  }
  const Contact C = HitBody ? *HitBody : *HitArms;
  Report.bTouchedKeeper = true;
  const double Speed = Ball.V.Length();
  const double CatchLimit = HitBody ? KeeperBrain::CatchSpeed : KeeperBrain::ArmCatchSpeed;
  if (!bResolved && !bKeeperContact && Speed < CatchLimit) {
    bBallHeld = true;
    Keeper.NotifyCatch();
    AddEvent(ShotEventKind::KeeperCatch, Speed);
    Ball = MakeBall(Keeper.HandsCenter());
    ResolveMiss(MissKind::Saved);
    return;
  }
  if (!bKeeperContact) AddEvent(ShotEventKind::KeeperParry, Speed);
  bKeeperContact = true;
  if (HitArms && Speed > 28) {
    // Fingertips: takes the edge off a rocket but may not stop it.
    Ball.P = Ball.P.Add(C.Normal.Mul(C.Depth));
    Ball.V = Ball.V.Mul(0.75).Add(C.Normal.Mul(2.5));
  } else {
    Ball = Collide::Bounce(Ball, C, 0.3, 0.5);
    Ball.V = Ball.V.Add(C.Normal.Mul(3));
  }
  Ball.Spin = Ball.Spin.Mul(0.3);
}

void ShotSimulator::Lines(const BallState& Prev) {
  const V3 A = Prev.P, B = Ball.P;
  if (!bCrossedFront && A.Z < 0 && B.Z >= 0) {
    bCrossedFront = true;
    const double U = -A.Z / JsMath::Max(B.Z - A.Z, 1e-6);
    const V2 Cross(A.X + (B.X - A.X) * U, A.Y + (B.Y - A.Y) * U);
    Report.Crossing = Cross;
    Report.SpeedAtLine = Ball.V.Length();
    Report.CurlBend = Bend(Cross.X);
    FrontTarget = -1;
    for (size_t I = 0; I < Setup.Targets.size(); I++) {
      const Target& T = Setup.Targets[I];
      if (Cross.Dist(V2(T.X, T.Y)) > T.Radius + Pitch::BallRadius * 0.5) continue;
      FrontTarget = static_cast<int>(I);
      break;
    }
  }
  const double Gz = GoalLineDepth + Pitch::BallRadius;
  if (bResolved || !(A.Z < Gz && B.Z >= Gz)) return;
  if (std::fabs(B.X) <= Pitch::GoalHalfWidth && B.Y <= Pitch::GoalHeight) {
    Report.bIsGoal = true;
    Report.Miss = MissKind::None;
    Report.TargetHit = FrontTarget;
    AddEvent(ShotEventKind::Goal, Ball.V.Length());
    Resolve();
  } else {
    const bool bWide = std::fabs(B.X) > Pitch::GoalHalfWidth;
    AddEvent(bWide ? ShotEventKind::Wide : ShotEventKind::Over, Ball.V.Length());
    ResolveMiss(bWide ? MissKind::Wide : MissKind::Over);
  }
}

void ShotSimulator::Settle() {
  if (bResolved) return;
  const V3 P = Ball.P;
  const bool bOnGround = P.Y <= Pitch::BallRadius + 0.02;
  if (bOnGround && Ball.V.Length() < StopSpeed) ResolveMiss(MissKind::Short);
  else if (P.Z < Start.Z - 6) ResolveMiss(MissKind::Short);
  else if (std::fabs(P.X) > 30 || P.Z > 8) ResolveMiss(MissKind::Wide);
  else if (Time >= TimeLimit) ResolveMiss(MissKind::Short);
}

void ShotSimulator::ResolveMiss(MissKind Fallback) {
  MissKind Kind = Fallback;
  if (Report.bTouchedKeeper) Kind = MissKind::Saved;
  else if (Report.bHitWall) Kind = MissKind::Blocked;
  else if (Report.bTouchedPost) Kind = MissKind::Post;
  Report.bIsGoal = false;
  Report.Miss = Kind;
  Report.TargetHit = -1;
  Resolve();
}

void ShotSimulator::Resolve() {
  bResolved = true;
  ResolvedAt = Time;
}

double ShotSimulator::Bend(double CrossX) const {
  const V2 S = Start.Flat();
  const V2 D = V2(CrossX, 0).Sub(S);
  const double Len = D.Length();
  if (Len < 1e-3) return 0;
  double Best = 0;
  for (const V2& P : Trail) {
    const V2 Q = P.Sub(S);
    Best = JsMath::Max(Best, std::fabs(D.X * Q.Y - D.Y * Q.X) / Len);
  }
  return Best;
}

void ShotSimulator::AddEvent(ShotEventKind Kind, double Speed) { Events.push_back({Kind, Ball.P, Speed, Time}); }

}  // namespace Swerve
