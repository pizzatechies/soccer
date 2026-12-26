#pragma once

#include "SwerveCore/Ball.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Vec.h"

/**
 * The full pitch in the world frame. End 0 is the goal at z=0, which team 0 (you) attacks;
 * end 1 is the goal at z=-105, which team 1 attacks. Touchlines are at x=±34.
 */
namespace Swerve::MatchField {

inline constexpr double Length = 105;
inline constexpr double HalfWidth = 34;
inline constexpr double HalfwayZ = -52.5;
inline constexpr double FarGoalZ = -105;
inline constexpr double BoxHalfWidth = 20.16;
inline constexpr double BoxDepth = 16.5;
inline constexpr double GoalAreaHalfWidth = 9.16;
inline constexpr double GoalAreaDepth = 5.5;
inline constexpr double PenaltySpot = 11;
inline constexpr double CircleRadius = 9.15;

constexpr int AttackEnd(int Team) { return Team; }
constexpr int DefendEnd(int Team) { return 1 - Team; }
/** Maps a point into the frame of an end (its goal at z=0, mouth facing -z), and back: its own inverse. */
constexpr V3 ToEnd(const V3& P, int End) { return End == 0 ? P : V3(-P.X, P.Y, -105 - P.Z); }
/** The same map for directions, velocities and spins. */
constexpr V3 DirToEnd(const V3& D, int End) { return End == 0 ? D : V3(-D.X, D.Y, -D.Z); }
constexpr BallState StateToEnd(const BallState& S, int End) {
  if (End == 0) return S;
  return {ToEnd(S.P, End), DirToEnd(S.V, End), DirToEnd(S.Spin, End)};
}
constexpr V3 GoalCenter(int End) { return End == 0 ? V3() : V3(0, 0, -105); }
/** Inside the penalty area at this end (ground position). */
SWERVECORE_API bool InBox(const V3& P, int End);
/** Unit direction a team attacks in. */
constexpr V3 Forward(int Team) { return Team == 0 ? V3(0, 0, 1) : V3(0, 0, -1); }
/** How far up the pitch a point is for a team: 0 at its own goal line, 1 at the goal it attacks. */
constexpr double Depth(const V3& P, int Team) { return Team == 0 ? (P.Z + 105) / 105 : -P.Z / 105; }
/** A ground point from a team's view: across is metres to its right when attacking, depth as in Depth(). */
constexpr V3 FromTeamFrame(int Team, double InAcross, double InDepth) {
  return Team == 0 ? V3(InAcross, 0, -105 + InDepth * 105) : V3(-InAcross, 0, -InDepth * 105);
}
constexpr double Across(const V3& P, int Team) { return Team == 0 ? P.X : -P.X; }
constexpr V3 Flat(const V3& V) { return {V.X, 0, V.Z}; }
SWERVECORE_API double FlatDistance(const V3& A, const V3& B);
SWERVECORE_API V3 ClampToPitch(const V3& P, double Margin);

}  // namespace Swerve::MatchField
