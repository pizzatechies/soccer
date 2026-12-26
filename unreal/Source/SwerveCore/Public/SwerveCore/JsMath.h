// Maths that gives the same answers as the browser the game was first written for. All of the rules go
// through here instead of calling the standard library, so a function that turns out to differ between
// platforms can be replaced in one place.
#pragma once

#include <cstdint>

#include "SwerveCore/Config.h"

namespace Swerve::JsMath {

SWERVECORE_API double Hypot(double X, double Y);
SWERVECORE_API double Hypot(double X, double Y, double Z);
/** Halves go up, so -2.5 becomes -2. */
SWERVECORE_API double Round(double X);
SWERVECORE_API double Sign(double X);
/** NaN if either is NaN, unlike std::max and std::min. */
SWERVECORE_API double Max(double A, double B);
SWERVECORE_API double Min(double A, double B);
SWERVECORE_API double Sin(double X);
SWERVECORE_API double Cos(double X);
SWERVECORE_API double Tan(double X);
SWERVECORE_API double Atan(double X);
SWERVECORE_API double Atan2(double Y, double X);
SWERVECORE_API double Exp(double X);
SWERVECORE_API double Log(double X);
SWERVECORE_API double Pow(double X, double Y);
SWERVECORE_API double Sqrt(double X);
SWERVECORE_API double Floor(double X);

/** 32-bit multiplication that wraps around. */
constexpr uint32_t Imul(uint32_t A, uint32_t B) { return static_cast<uint32_t>(static_cast<uint64_t>(A) * B); }

/** What JavaScript's `x >>> 0` gives: the whole part, wrapped into 32 bits; 0 for NaN and infinity. */
SWERVECORE_API uint32_t ToUint32(double X);

}  // namespace Swerve::JsMath
