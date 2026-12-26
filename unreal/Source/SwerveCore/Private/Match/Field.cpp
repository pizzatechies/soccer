#include "SwerveCore/Config.h"

#include "SwerveCore/Match/Field.h"

#include <cmath>

namespace Swerve::MatchField {

bool InBox(const V3& P, int End) {
  const V3 Q = ToEnd(P, End);
  return Q.Z <= 0.5 && Q.Z >= -BoxDepth && std::fabs(Q.X) <= BoxHalfWidth;
}

double FlatDistance(const V3& A, const V3& B) { return JsMath::Hypot(A.X - B.X, A.Z - B.Z); }

V3 ClampToPitch(const V3& P, double Margin) {
  return V3(JsMath::Max(-34 + Margin, JsMath::Min(34 - Margin, P.X)), P.Y,
            JsMath::Max(-105 + Margin, JsMath::Min(-Margin, P.Z)));
}

}  // namespace Swerve::MatchField
