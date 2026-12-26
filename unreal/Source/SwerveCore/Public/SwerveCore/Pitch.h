#pragma once

/**
 * World frame for free kicks: the goal line is z = 0, the goal mouth faces -z, shots travel toward +z,
 * x is right and y is up. Distances in metres.
 */
namespace Swerve::Pitch {

inline constexpr double GoalHalfWidth = 3.66;
inline constexpr double GoalHeight = 2.44;
inline constexpr double PostRadius = 0.06;
inline constexpr double BallRadius = 0.11;
inline constexpr double NetDepth = 2.0;
inline constexpr double WallDistance = 9.15;
inline constexpr double KeeperLineZ = -0.35;

}  // namespace Swerve::Pitch
