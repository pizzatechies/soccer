// Small 2D and 3D vectors. Every operation returns a new vector.
#pragma once

#include <cmath>

#include "SwerveCore/Config.h"
#include "SwerveCore/JsMath.h"

namespace Swerve {

struct V2 {
  double X = 0, Y = 0;

  constexpr V2() = default;
  constexpr V2(double InX, double InY) : X(InX), Y(InY) {}
  constexpr V2 Add(const V2& O) const { return {X + O.X, Y + O.Y}; }
  constexpr V2 Sub(const V2& O) const { return {X - O.X, Y - O.Y}; }
  constexpr V2 Mul(double S) const { return {X * S, Y * S}; }
  constexpr V2 Div(double S) const { return {X / S, Y / S}; }
  constexpr double Dot(const V2& O) const { return X * O.X + Y * O.Y; }
  double Length() const { return JsMath::Hypot(X, Y); }
  constexpr double LengthSq() const { return X * X + Y * Y; }
  V2 Normalized() const { const double L = Length(); return L > 1e-9 ? Div(L) : V2(); }
  double Dist(const V2& O) const { return JsMath::Hypot(X - O.X, Y - O.Y); }
  bool operator==(const V2&) const = default;
};

struct V3 {
  double X = 0, Y = 0, Z = 0;

  constexpr V3() = default;
  constexpr V3(double InX, double InY, double InZ) : X(InX), Y(InY), Z(InZ) {}
  static constexpr V3 UnitY() { return {0, 1, 0}; }
  constexpr V3 Add(const V3& O) const { return {X + O.X, Y + O.Y, Z + O.Z}; }
  constexpr V3 Sub(const V3& O) const { return {X - O.X, Y - O.Y, Z - O.Z}; }
  constexpr V3 Mul(double S) const { return {X * S, Y * S, Z * S}; }
  constexpr V3 Div(double S) const { return {X / S, Y / S, Z / S}; }
  constexpr V3 Neg() const { return {-X, -Y, -Z}; }
  constexpr double Dot(const V3& O) const { return X * O.X + Y * O.Y + Z * O.Z; }
  constexpr V3 Cross(const V3& O) const { return {Y * O.Z - Z * O.Y, Z * O.X - X * O.Z, X * O.Y - Y * O.X}; }
  double Length() const { return JsMath::Hypot(X, Y, Z); }
  constexpr double LengthSq() const { return X * X + Y * Y + Z * Z; }
  V3 Normalized() const { const double L = Length(); return L > 1e-9 ? Div(L) : V3(); }
  double Dist(const V3& O) const { return JsMath::Hypot(X - O.X, Y - O.Y, Z - O.Z); }
  constexpr V3 WithX(double In) const { return {In, Y, Z}; }
  constexpr V3 WithY(double In) const { return {X, In, Z}; }
  constexpr V3 WithZ(double In) const { return {X, Y, In}; }
  constexpr double Get(int Axis) const { return Axis == 0 ? X : Axis == 1 ? Y : Z; }
  constexpr V3 Set(int Axis, double In) const { return Axis == 0 ? WithX(In) : Axis == 1 ? WithY(In) : WithZ(In); }
  bool IsFinite() const { return std::isfinite(X) && std::isfinite(Y) && std::isfinite(Z); }
  /** The flat (x, z) part of the vector, as a 2D vector. */
  constexpr V2 Flat() const { return {X, Z}; }
  bool operator==(const V3&) const = default;
};

inline double Clamp(double V, double Lo, double Hi) { return JsMath::Max(Lo, JsMath::Min(Hi, V)); }
constexpr double Clamp01(double V) { return V < 0 ? 0 : V > 1 ? 1 : V; }
constexpr double Lerp(double A, double B, double T) { return A + (B - A) * T; }
constexpr double Sign(double V) { return V > 0 ? 1 : V < 0 ? -1 : 0; }

}  // namespace Swerve
