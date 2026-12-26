#include "SwerveCore/Ball.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::BallTests {

static BallState Fly(BallState S, double Seconds, V3 Wind) {
  const double Dt = 1.0 / 480;
  for (int I = 0; I < JsMath::Floor(Seconds / Dt); I++) S = BallPhysics::Step(S, Dt, Wind);
  return S;
}

SW_TEST("BallPhysics", "falls under gravity with a little drag") {
  const BallState S = Fly(MakeBall(V3(0, 10, 0)), 1, V3());
  SW_TRUE(10 - S.P.Y > 4.5);
  SW_TRUE(10 - S.P.Y < 4.905);
}

SW_TEST("BallPhysics", "slows with drag") {
  const BallState S = Fly(MakeBall(V3(0, 50, 0), V3(0, 0, 30)), 1, V3());
  SW_TRUE(S.V.Z < 25);
  SW_TRUE(S.V.Z > 15);
}

SW_TEST("BallPhysics", "curls toward -x with negative y spin") {
  const BallState S = Fly(MakeBall(V3(0, 50, 0), V3(0, 0, 25), V3(0, -BallPhysics::MaxSpin, 0)), 0.8, V3());
  SW_TRUE(S.P.X < -2);
  SW_TRUE(S.P.X > -8);
}

SW_TEST("BallPhysics", "drifts downwind") {
  SW_TRUE(Fly(MakeBall(V3(0, 50, 0), V3(0, 0, 25)), 1, V3(5, 0, 0)).P.X > 0.3);
}

SW_TEST("BallPhysics", "loses spin over time") {
  const BallState S = Fly(MakeBall(V3(0, 50, 0), V3(), V3(0, 40, 0)), 2, V3());
  SW_TRUE(S.Spin.Y < 28);
  SW_TRUE(S.Spin.Y > 0);
}

}  // namespace Swerve::BallTests
