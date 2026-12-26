#include "SwerveCore/Config.h"

#include "SwerveCore/Ball.h"

namespace Swerve::BallPhysics {

V3 Acceleration(const BallState& S, const V3& Wind) {
  const V3 Rel = S.V.Sub(Wind);
  return V3(0, -Gravity, 0)
      .Sub(Rel.Mul(DragK * Rel.Length()))
      .Add(S.Spin.Cross(S.V).Mul(MagnusK));
}

BallState Step(const BallState& S, double Dt, const V3& Wind) {
  const V3 V = S.V.Add(Acceleration(S, Wind).Mul(Dt));
  return {S.P.Add(V.Mul(Dt)), V, S.Spin.Mul(JsMath::Exp(-SpinDecay * Dt))};
}

}  // namespace Swerve::BallPhysics

namespace Swerve::Collide {

V3 ClosestPointOnSegment(const V3& P, const V3& A, const V3& B) {
  const V3 Ab = B.Sub(A);
  const double Len2 = Ab.LengthSq();
  if (Len2 < 1e-8) return A;
  const double T = Clamp(P.Sub(A).Dot(Ab) / Len2, 0, 1);
  return A.Add(Ab.Mul(T));
}

std::optional<Contact> SphereCapsule(const V3& C, double R, const Capsule& Cap) {
  const V3 Q = ClosestPointOnSegment(C, Cap.A, Cap.B);
  const V3 D = C.Sub(Q);
  const double Dist = D.Length();
  const double Reach = R + Cap.R;
  if (Dist >= Reach) return std::nullopt;
  return Contact{Dist > 1e-5 ? D.Div(Dist) : V3::UnitY(), Reach - Dist};
}

BallState Bounce(const BallState& S, const Contact& C, double Restitution, double Friction) {
  const V3 P = S.P.Add(C.Normal.Mul(C.Depth));
  const double Vn = S.V.Dot(C.Normal);
  if (Vn >= 0) return {P, S.V, S.Spin};
  const V3 NormalPart = C.Normal.Mul(Vn);
  const V3 Tangent = S.V.Sub(NormalPart);
  return {P, Tangent.Mul(Friction).Sub(NormalPart.Mul(Restitution)), S.Spin};
}

}  // namespace Swerve::Collide
