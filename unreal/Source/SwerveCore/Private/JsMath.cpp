#include "SwerveCore/Config.h"

#include "SwerveCore/JsMath.h"

#include <cmath>
#include <initializer_list>
#include <limits>

namespace Swerve::JsMathDetail {

/** The browser engine's own algorithm: scale by the largest value, then add the squares with their rounding errors. */
static double ScaledHypot(std::initializer_list<double> Values) {
  double Largest = 0;
  for (const double V : Values) {
    if (std::isnan(V)) return std::numeric_limits<double>::quiet_NaN();
    if (std::fabs(V) > Largest) Largest = std::fabs(V);
  }
  if (Largest == 0 || std::isinf(Largest)) return Largest;
  double Sum = 0, Compensation = 0;
  for (const double V : Values) {
    const double N = std::fabs(V) / Largest;
    const double Y = N * N - Compensation;
    const double T = Sum + Y;
    Compensation = (T - Sum) - Y;
    Sum = T;
  }
  return std::sqrt(Sum) * Largest;
}

}  // namespace Swerve::JsMathDetail

namespace Swerve::JsMath {

double Hypot(double X, double Y) { return JsMathDetail::ScaledHypot({X, Y}); }
double Hypot(double X, double Y, double Z) { return JsMathDetail::ScaledHypot({X, Y, Z}); }

double Round(double X) {
  const double Below = std::floor(X);
  return X - Below >= 0.5 ? Below + 1 : Below;
}

double Sign(double X) { return X > 0 ? 1 : X < 0 ? -1 : X; }

double Max(double A, double B) {
  if (std::isnan(A) || std::isnan(B)) return std::numeric_limits<double>::quiet_NaN();
  if (A == B) return std::signbit(A) ? B : A;
  return A > B ? A : B;
}

double Min(double A, double B) {
  if (std::isnan(A) || std::isnan(B)) return std::numeric_limits<double>::quiet_NaN();
  if (A == B) return std::signbit(A) ? A : B;
  return A < B ? A : B;
}

double Sin(double X) { return std::sin(X); }
double Cos(double X) { return std::cos(X); }
double Tan(double X) { return std::tan(X); }
double Atan(double X) { return std::atan(X); }
double Atan2(double Y, double X) { return std::atan2(Y, X); }
double Exp(double X) { return std::exp(X); }
double Log(double X) { return std::log(X); }
double Pow(double X, double Y) { return std::pow(X, Y); }
double Sqrt(double X) { return std::sqrt(X); }
double Floor(double X) { return std::floor(X); }

uint32_t ToUint32(double X) {
  if (!std::isfinite(X)) return 0;
  double Wrapped = std::fmod(std::trunc(X), 4294967296.0);
  if (Wrapped < 0) Wrapped += 4294967296.0;
  return static_cast<uint32_t>(Wrapped);
}

}  // namespace Swerve::JsMath
