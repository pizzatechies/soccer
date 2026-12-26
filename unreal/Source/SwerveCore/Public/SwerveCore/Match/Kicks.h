#pragma once

#include "SwerveCore/Ball.h"
#include "SwerveCore/Config.h"

/** Launch velocities for passes, lofted balls and shots. */
namespace Swerve::Kicks {

inline constexpr double MaxPassSpeed = 30;

/** Distance a ball rolls while slowing from speed From to speed To. */
SWERVECORE_API double RollDistance(double From, double To);
/** The speed to roll a ball so it is still moving at ArriveSpeed after Distance metres. */
SWERVECORE_API double GroundSpeed(double Distance, double ArriveSpeed);
/** Velocity that carries the ball from From to To in about FlightTime seconds, allowing for drag. */
SWERVECORE_API V3 Lofted(const V3& From, const V3& To, double FlightTime);
/** A shot at the goal at End, aimed at (AimX, AimY) on its goal line, with the solver's power and curl. */
SWERVECORE_API BallState Shot(const V3& From, int End, double AimX, double AimY, double Power01, double Curl);

}  // namespace Swerve::Kicks
