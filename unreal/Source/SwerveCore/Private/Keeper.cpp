#include "SwerveCore/Config.h"

#include "SwerveCore/Keeper.h"

#include <cmath>

#include "SwerveCore/Pitch.h"

namespace Swerve::KeeperDetail {

static double MoveTowards(double From, double To, double Step) {
  return std::fabs(To - From) <= Step ? To : From + Sign(To - From) * Step;
}

}  // namespace Swerve::KeeperDetail

namespace Swerve {

KeeperBrain::KeeperBrain(const KeeperSkill& InSkill, double InHomeX, std::optional<Rng> InRandom)
    : Skill(InSkill), HomeX(InHomeX), Pose{InHomeX, 0, 0, 0}, Aim(InHomeX, HipHeight), Random(InRandom ? *InRandom : Rng(1)) {}

V3 KeeperBrain::Hip() const { return V3(Pose.X, HipHeight + Pose.Lift, Pitch::KeeperLineZ); }
V3 KeeperBrain::HandsCenter() const { return ToWorld(0, 0.4).Add(V3(0, 0, -0.3)); }

void KeeperBrain::Update(double TimeSinceKick, double Dt, const BallState& Ball, const V3& Wind) {
  if (bCaught || TimeSinceKick < Skill.Reaction) return;
  if (!bReacting) {
    bReacting = true;
    ErrX = Random.Gaussian() * Skill.ErrorStd;
    ErrY = Random.Gaussian() * Skill.ErrorStd * 0.5;
    SincePredict = PredictEvery;
  }
  SincePredict += Dt;
  if (SincePredict >= PredictEvery) {
    SincePredict = 0;
    Predict(Ball, Wind);
  }
  Move(Dt);
}

KeeperBrain::Colliders KeeperBrain::GetColliders() const {
  const double D = Pose.Dive01;
  const double Ax = Lerp(-0.75, 0, D), Ay = Lerp(0.35, 0.5, D);
  const double Bx = Lerp(0.75, 0, D), By = Lerp(0.35, 1.25, D);
  return {MakeCapsule(ToWorld(0, -0.9), ToWorld(0, 0.65), BodyRadius), MakeCapsule(ToWorld(Ax, Ay), ToWorld(Bx, By), ArmRadius)};
}

V3 KeeperBrain::ToWorld(double Lx, double Ly) const {
  const double C = JsMath::Cos(Pose.Roll), S = JsMath::Sin(Pose.Roll);
  return Hip().Add(V3(Lx * C + Ly * S, -Lx * S + Ly * C, 0));
}

void KeeperBrain::Predict(const BallState& Ball, const V3& Wind) {
  if (Ball.P.Z >= Pitch::KeeperLineZ || Ball.V.Z <= 0.5) return;
  BallState S{Ball.P, Ball.V, Ball.Spin.Mul(Skill.CurlRead)};
  const V3 W = Wind.Mul(Skill.CurlRead);
  const double R = Pitch::BallRadius;
  double T = 0;
  V2 Hit(S.P.X, S.P.Y);
  for (int I = 0; I < 240 * 3; I++) {
    BallState N = BallPhysics::Step(S, PredictStep, W);
    if (N.P.Y < R && N.V.Y < 0) N = {N.P.WithY(R), N.V.WithY(-N.V.Y * 0.55), N.Spin};
    T += PredictStep;
    if (N.P.Z >= Pitch::KeeperLineZ) {
      const double U = (Pitch::KeeperLineZ - S.P.Z) / JsMath::Max(N.P.Z - S.P.Z, 1e-6);
      Hit = V2(S.P.X + (N.P.X - S.P.X) * U, S.P.Y + (N.P.Y - S.P.Y) * U);
      break;
    }
    if (N.V.Z <= 0.1) break;
    S = N;
    Hit = V2(S.P.X, S.P.Y);
  }
  const double Fade = Clamp(T / 0.6, 0, 1);
  Aim = V2(Hit.X + ErrX * Fade, Clamp(Hit.Y + ErrY * Fade, 0.15, 2.9));
}

void KeeperBrain::Move(double Dt) {
  using KeeperDetail::MoveTowards;
  KeeperPose& P = Pose;
  const bool bDive = std::fabs(Aim.X - P.X) > 0.45 || Aim.Y > 2.0 || Aim.Y < 0.35;
  const double Lo = HomeX - Skill.SlideMax, Hi = HomeX + Skill.SlideMax;
  const double HipTargetX = Clamp(Aim.X, Lo, Hi);
  double LiftTarget = 0;
  if (Aim.Y > 1.7) LiftTarget = Clamp(Aim.Y - 1.75, 0, Skill.JumpReach);
  else if (bDive && Aim.Y < 0.6) LiftTarget = -0.55;
  else if (bDive) LiftTarget = -0.2;
  P.X = Clamp(MoveTowards(P.X, HipTargetX, Skill.DiveSpeed * Dt), Lo, Hi);
  const double Rate = LiftTarget < P.Lift ? LiftRate * 1.3 : LiftRate;
  P.Lift = MoveTowards(P.Lift, LiftTarget, Rate * Dt);
  double RollTarget = 0;
  if (bDive) {
    const V3 From = Hip();
    RollTarget = Clamp(JsMath::Atan2(Aim.X - From.X, Aim.Y - From.Y), -MaxRoll, MaxRoll);
  }
  P.Roll = Clamp(MoveTowards(P.Roll, RollTarget, RollRate * Dt), -MaxRoll, MaxRoll);
  P.Dive01 = MoveTowards(P.Dive01, bDive ? 1 : 0, DiveRate * Dt);
}

}  // namespace Swerve
