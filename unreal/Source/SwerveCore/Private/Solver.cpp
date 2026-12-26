#include "SwerveCore/Config.h"

#include "SwerveCore/Solver.h"

#include <cmath>

#include "SwerveCore/Pitch.h"

namespace Swerve::SolverDetail {

constexpr double SimStep = 1.0 / 240;
constexpr int Iterations = 14;

static BallState Launch(const V3& P, double Speed, double Yaw, double Pitch, const V3& Spin) {
  const double Cp = JsMath::Cos(Pitch);
  return {P, V3(JsMath::Sin(Yaw) * Cp, JsMath::Sin(Pitch), JsMath::Cos(Yaw) * Cp).Mul(Speed), Spin};
}

}  // namespace Swerve::SolverDetail

namespace Swerve::ShotSolver {

V2 CrossingAt(BallState S, double PlaneZ) {
  for (int I = 0; I < 240 * 5; I++) {
    const BallState N = BallPhysics::Step(S, SolverDetail::SimStep, V3());
    if (N.P.Z >= PlaneZ) {
      const double U = (PlaneZ - S.P.Z) / JsMath::Max(N.P.Z - S.P.Z, 1e-6);
      return V2(S.P.X + (N.P.X - S.P.X) * U, S.P.Y + (N.P.Y - S.P.Y) * U);
    }
    if (N.V.Z <= 0.01) break;
    S = N;
  }
  return V2(S.P.X, -10);
}

double SpeedFor(double Power01) { return MinSpeed + (MaxSpeed - MinSpeed) * Clamp01(Power01); }

V3 ClampTarget(const V3& T) {
  if (!std::isfinite(T.X) || !std::isfinite(T.Y)) return V3(0, 1.2, 0);
  return V3(Clamp(T.X, -10, 10), Clamp(T.Y, Pitch::BallRadius, 6), 0);
}

V3 SpinFor(double Curl) {
  const double C = Clamp(std::isfinite(Curl) ? Curl : 0, -1, 1);
  return V3(0, -C * BallPhysics::MaxSpin, 0);
}

BallState Solve(const V3& BallPos, const V3& Target, double Speed, double Curl) {
  const V3 Spin = SpinFor(Curl);
  const double Dx = Target.X - BallPos.X, Dz = Target.Z - BallPos.Z;
  const double Dist = JsMath::Hypot(Dx, Dz);
  double Yaw = JsMath::Atan2(Dx, JsMath::Max(Dz, 0.01));
  double Pitch = 0.12;
  if (Dz > 0.5 && Speed > 0.1) {
    for (int I = 0; I < SolverDetail::Iterations; I++) {
      const V2 Hit = CrossingAt(SolverDetail::Launch(BallPos, Speed, Yaw, Pitch, Spin), Target.Z);
      const double Ex = Target.X - Hit.X, Ey = Target.Y - Hit.Y;
      if (std::fabs(Ex) < 0.01 && std::fabs(Ey) < 0.01) break;
      Yaw += Ex / Dist;
      Pitch = Clamp(Pitch + Ey / Dist, 0, MaxPitch);
    }
  }
  return SolverDetail::Launch(BallPos, Speed, Yaw, Pitch, Spin);
}

}  // namespace Swerve::ShotSolver
