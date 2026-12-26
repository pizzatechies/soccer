#pragma once

#include <optional>

#include "SwerveCore/Config.h"

/** Picks a vertical field of view that keeps the goal (or the aim span) on screen at any aspect. */
namespace Swerve::CameraFit {

inline constexpr double MinFov = 38;
inline constexpr double MaxFov = 75;
inline constexpr double AimMinFov = 26;
inline constexpr double SpanToFov = 1.9;
inline constexpr double DefaultFov = 50;

SWERVECORE_API std::optional<double> Fit(double Aspect, double HalfWidth, double Distance);
SWERVECORE_API double VerticalFov(double Aspect, double HalfWidth, double Distance);
SWERVECORE_API double AimFov(double Aspect, double HalfWidth, double Distance, double SpanDegrees);

}  // namespace Swerve::CameraFit
