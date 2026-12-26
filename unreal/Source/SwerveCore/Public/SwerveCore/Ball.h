#pragma once

#include <optional>

#include "SwerveCore/Config.h"
#include "SwerveCore/Vec.h"

namespace Swerve {

/** The ball at one instant. Spin is angular velocity in rad/s. */
struct BallState {
  V3 P, V, Spin;
};
constexpr BallState MakeBall(V3 P = {}, V3 V = {}, V3 Spin = {}) { return {P, V, Spin}; }

/** Free flight of the ball: gravity, air drag (relative to the wind) and Magnus curl. */
namespace BallPhysics {

inline constexpr double Gravity = 9.81;
/** Drag acceleration = -DragK * |v - wind| * (v - wind). */
inline constexpr double DragK = 0.013;
/** Magnus acceleration = MagnusK * (spin x v). */
inline constexpr double MagnusK = 0.011;
inline constexpr double MaxSpin = 60;
/** Exponential spin decay rate, per second. */
inline constexpr double SpinDecay = 0.25;

SWERVECORE_API V3 Acceleration(const BallState& S, const V3& Wind);
/** One semi-implicit Euler step of free flight (no collisions). */
SWERVECORE_API BallState Step(const BallState& S, double Dt, const V3& Wind);

}  // namespace BallPhysics

/** A line segment with a radius: posts, the bar, wall players and the keeper's body and arms. */
struct Capsule {
  V3 A, B;
  double R = 0;
};
constexpr Capsule MakeCapsule(V3 A, V3 B, double R) { return {A, B, R}; }

struct Contact {
  V3 Normal;
  double Depth = 0;
};

namespace Collide {

SWERVECORE_API V3 ClosestPointOnSegment(const V3& P, const V3& A, const V3& B);
/** Overlap of a sphere and a capsule, or nothing. The normal points from the capsule toward the sphere. */
SWERVECORE_API std::optional<Contact> SphereCapsule(const V3& C, double R, const Capsule& Cap);
/**
 * Pushes the ball out along the normal and reflects the approaching part of its velocity.
 * Restitution scales the bounce; friction scales the sliding part (1 = frictionless).
 */
SWERVECORE_API BallState Bounce(const BallState& S, const Contact& C, double Restitution, double Friction);

}  // namespace Collide
}  // namespace Swerve
