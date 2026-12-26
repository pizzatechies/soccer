#include <cmath>
#include <limits>

#include "SwerveCore/Pitch.h"
#include "SwerveCore/Solver.h"
#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::SolverTests {

constexpr double NaN = std::numeric_limits<double>::quiet_NaN();
constexpr V3 Spot(0, Pitch::BallRadius, -20);

struct Crossing { V2 C; double XAtProbe; };

static Crossing Cross(BallState S, double ZProbe) {
  double XAtProbe = NaN;
  const double Dt = 1.0 / 480;
  for (int I = 0; I < 480 * 4; I++) {
    const BallState N = BallPhysics::Step(S, Dt, V3());
    if (std::isnan(XAtProbe) && N.P.Z >= ZProbe) XAtProbe = N.P.X;
    if (N.P.Z >= 0) {
      const double U = -S.P.Z / (N.P.Z - S.P.Z);
      return {V2(S.P.X + (N.P.X - S.P.X) * U, S.P.Y + (N.P.Y - S.P.Y) * U), XAtProbe};
    }
    S = N;
  }
  return {V2(NaN, NaN), XAtProbe};
}

SW_TEST("ShotSolver", "maps power to 15..32 m/s") {
  SW_EQ(ShotSolver::SpeedFor(0), 15.0);
  SW_EQ(ShotSolver::SpeedFor(1), 32.0);
  SW_EQ(ShotSolver::SpeedFor(2), 32.0);
  SW_EQ(ShotSolver::SpeedFor(-1), 15.0);
}

SW_TEST("ShotSolver", "lands a straight shot on target") {
  struct Aim { double X, Y, Speed; };
  for (const Aim& A : {Aim{0, 1.2, 25}, Aim{3.2, 2.1, 30}, Aim{-3.3, 0.3, 18}}) {
    Ctx.Row = std::to_string(A.X) + ", " + std::to_string(A.Y) + " at " + std::to_string(A.Speed) + " m/s";
    const BallState Launch = ShotSolver::Solve(Spot, V3(A.X, A.Y, 0), A.Speed, 0);
    SW_TRUE(std::fabs(Launch.V.Length() - A.Speed) < 0.01);
    const V2 C = Cross(Launch, -10).C;
    SW_TRUE(std::fabs(C.X - A.X) < 0.15);
    SW_TRUE(std::fabs(C.Y - A.Y) < 0.15);
  }
}

SW_TEST("ShotSolver", "lands a curled shot on target, bulging right") {
  const V3 Target(2, 1.5, 0);
  const BallState Launch = ShotSolver::Solve(Spot, Target, 25, 1);
  const Crossing At = Cross(Launch, -10);
  SW_TRUE(std::fabs(At.C.X - Target.X) < 0.15);
  SW_TRUE(std::fabs(At.C.Y - Target.Y) < 0.15);
  SW_TRUE(At.XAtProbe - (Spot.X + Target.X) * 0.5 > 0.5);
  SW_TRUE(Launch.Spin.Y < 0);
}

SW_TEST("ShotSolver", "returns a finite launch for an unreachable target") {
  const BallState Launch = ShotSolver::Solve(V3(0, Pitch::BallRadius, -35), V3(10, 6, 0), 15, -1);
  SW_TRUE(Launch.V.IsFinite() && Launch.Spin.IsFinite() && Launch.P.IsFinite());
  SW_TRUE(std::fabs(Launch.V.Length() - 15) < 0.01);
}

SW_TEST("ShotSolver", "clamps the aim") {
  SW_EQ(ShotSolver::ClampTarget(V3(100, -5, 3)), V3(10, Pitch::BallRadius, 0));
  SW_EQ(ShotSolver::ClampTarget(V3(-100, 50, 0)), V3(-10, 6, 0));
  SW_EQ(ShotSolver::ClampTarget(V3(NaN, 1, 0)), V3(0, 1.2, 0));
  SW_EQ(ShotSolver::ClampTarget(V3(std::numeric_limits<double>::infinity(), 1, 0)), V3(0, 1.2, 0));
}

SW_TEST("Golden", "solver") {
  const Value* Fixture = LoadFixture(Ctx, "solver.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 900);
  int Index = 0;
  for (const Value& Entry : Fixture->Items()) {
    const int I = Index++;
    if (SkipEdgeCase(Ctx, "solver.json", I)) continue;
    const BallState Launch = ShotSolver::Solve(ReadV3(*Entry.Get("ball")), ReadV3(*Entry.Get("target")),
        ShotSolver::SpeedFor(*Entry.Get("power")->Number()), *Entry.Get("curl")->Number());
    ExpectSame(Ctx, ToValue(Launch), *Entry.Get("launch"), "solver[" + std::to_string(I) + "].launch");
  }
}

}  // namespace Swerve::SolverTests
