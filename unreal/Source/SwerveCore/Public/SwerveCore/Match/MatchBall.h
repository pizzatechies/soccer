#pragma once

#include <array>
#include <cmath>
#include <vector>

#include "SwerveCore/Ball.h"
#include "SwerveCore/Config.h"
#include "SwerveCore/Match/MatchTypes.h"
#include "SwerveCore/Pitch.h"

namespace Swerve {

/**
 * The ball over the whole pitch: free flight, bouncing and rolling on the grass, and the posts, bars
 * and nets of both goals. Each goal is handled in its own end frame (see MatchField::ToEnd).
 */
class SWERVECORE_API MatchBall {
public:
  static constexpr double Substep = 1.0 / 240;
  /** Rolling friction: an exponential part per second plus a constant deceleration in m/s². */
  static constexpr double RollDecay = 0.35;
  static constexpr double RollFriction = 0.9;

  BallState State = MakeBall();

  const V3& Position() const { return State.P; }
  const V3& Velocity() const { return State.V; }
  bool OnGround() const { return State.P.Y <= Pitch::BallRadius + 0.03 && std::fabs(State.V.Y) < 0.6; }

  /** Moves the ball on. Adds what it hit to Events, if given. */
  void Step(double Dt, std::vector<MatchEvent>* Events);

private:
  std::array<bool, 6> FrameContact{};

  void Ground(double H, std::vector<MatchEvent>* Events);
  BallState Frame(BallState S, int End, std::vector<MatchEvent>* Events);
  static BallState Net(BallState S, const BallState& Prev, int End, std::vector<MatchEvent>* Events);
  static BallState NetPlane(const BallState& S, const BallState& Prev, int End, std::vector<MatchEvent>* Events, int Axis, double Value,
                            int AxisU, double MinU, double MaxU, int AxisV, double MinV, double MaxV);
};

}  // namespace Swerve
