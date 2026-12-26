#pragma once

#include "SwerveCore/Ball.h"
#include "SwerveCore/Config.h"

/**
 * Finds the launch that carries the ball from its spot to the aimed point on the goal plane (z = 0),
 * accounting for drag and the requested curl but not wind (the player reads the wind).
 */
namespace Swerve::ShotSolver {

inline constexpr double MinSpeed = 15;
inline constexpr double MaxSpeed = 32;
inline constexpr double MaxPitch = 0.75;

SWERVECORE_API double SpeedFor(double Power01);
/** Keeps an aim point sane: on the goal plane, within 10 m sideways, between the grass and 6 m up. */
SWERVECORE_API V3 ClampTarget(const V3& T);
SWERVECORE_API V3 SpinFor(double Curl);
SWERVECORE_API BallState Solve(const V3& BallPos, const V3& Target, double Speed, double Curl);
/** Where the ball crosses the plane z = PlaneZ in free flight with no wind; y may go below the grass. */
SWERVECORE_API V2 CrossingAt(BallState S, double PlaneZ);

}  // namespace Swerve::ShotSolver
