// Small helpers for the three MatchSim files.
#pragma once

#include "SwerveCore/Match/Field.h"
#include "SwerveCore/Pitch.h"
#include "SwerveCore/Vec.h"

namespace Swerve::MatchSimDetail {

namespace F = MatchField;

/** The direction of a vector, or up the pitch if it has none. */
inline V3 Heading(const V3& V) {
  const double L = V.Length();
  return L > 1e-5 ? V.Div(L) : V3(0, 0, 1);
}

inline V3 RotateY(const V3& V, double A) {
  const double C = JsMath::Cos(A), S = JsMath::Sin(A);
  return V3(V.X * C + V.Z * S, V.Y, -V.X * S + V.Z * C);
}

inline V3 LerpV(const V3& A, const V3& B, double T) { return A.Add(B.Sub(A).Mul(T)); }

inline V3 TurnToward(const V3& From, const V3& To, double K) {
  const V3 V = From.Add(To.Sub(From).Mul(JsMath::Min(1, K)));
  const double L = V.Length();
  return L > 1e-4 ? V.Div(L) : To;
}

}  // namespace Swerve::MatchSimDetail
