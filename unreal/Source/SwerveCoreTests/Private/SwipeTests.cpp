#include "SwerveCore/Swipe.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::SwipeTests {

constexpr double H = 1000;

static std::vector<SwipeSample> Line(V2 From, V2 To, double Seconds, int N = 12, double Bulge = 0) {
  const V2 Dir = To.Sub(From).Normalized();
  const V2 Right(Dir.Y, -Dir.X);
  std::vector<SwipeSample> Out;
  for (int I = 0; I < N; I++) {
    const double U = I / static_cast<double>(N - 1);
    Out.push_back({From.Add(To.Sub(From).Mul(U)).Add(Right.Mul(Bulge * 4 * U * (1 - U))), U * Seconds});
  }
  return Out;
}

SW_TEST("SwipeReader", "rejects taps, downward and sideways drags") {
  SW_TRUE(!SwipeReader::Read(Line(V2(500, 200), V2(505, 220), 0.1), H));
  SW_TRUE(!SwipeReader::Read(Line(V2(500, 600), V2(500, 200), 0.2), H));
  SW_TRUE(!SwipeReader::Read(Line(V2(200, 300), V2(800, 320), 0.2), H));
  SW_TRUE(!SwipeReader::Read({}, H));
  SW_TRUE(!SwipeReader::Read({{V2(1, 1), 0}}, H));
}

SW_TEST("SwipeReader", "reads a flick as full power and a slow drag as weak") {
  const auto Fast = SwipeReader::Read(Line(V2(500, 150), V2(520, 750), 0.15), H);
  SW_REQUIRE(Fast.has_value());
  SW_NEAR(Fast->Power01, 1, 0.0005);
  SW_TRUE(Fast->End == V2(520, 750));
  const auto Slow = SwipeReader::Read(Line(V2(500, 150), V2(520, 450), 0.9), H);
  SW_REQUIRE(Slow.has_value());
  SW_TRUE(Slow->Power01 < 0.15);
}

SW_TEST("SwipeReader", "reads bulges as curl") {
  const auto Right = SwipeReader::Read(Line(V2(500, 150), V2(500, 750), 0.25, 16, 150), H);
  const auto Left = SwipeReader::Read(Line(V2(500, 150), V2(500, 750), 0.25, 16, -150), H);
  const auto Straight = SwipeReader::Read(Line(V2(500, 150), V2(560, 750), 0.25, 16, 5), H);
  SW_REQUIRE(Right && Left && Straight);
  SW_TRUE(Right->Curl > 0.5);
  SW_TRUE(Right->Curl <= 1);
  SW_TRUE(Left->Curl < -0.5);
  SW_EQ(Straight->Curl, 0.0);
}

SW_TEST("SwipeReader", "uses the flick speed after a pause") {
  std::vector<SwipeSample> S;
  for (int I = 0; I < 10; I++) S.push_back({V2(500, 150), I * 0.05});
  for (const SwipeSample& P : Line(V2(500, 150), V2(510, 700), 0.15)) S.push_back({P.Position, P.Time + 0.5});
  const auto Shot = SwipeReader::Read(S, H);
  SW_REQUIRE(Shot.has_value());
  SW_TRUE(Shot->Power01 > 0.8);
}

}  // namespace Swerve::SwipeTests
