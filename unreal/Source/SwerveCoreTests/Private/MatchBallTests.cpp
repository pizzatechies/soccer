#include <algorithm>
#include <array>
#include <cmath>

#include "SwerveCore/Match/Field.h"
#include "SwerveCore/Match/Kicks.h"
#include "SwerveCore/Match/MatchBall.h"
#include "SwerveCore/Match/MatchTypes.h"
#include "SwerveCore/Pitch.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::MatchBallTests {

namespace F = MatchField;
static constexpr double R = Pitch::BallRadius;

static MatchBall Rolling(const V3& P, const V3& V) {
  MatchBall B;
  B.State = MakeBall(P, V);
  return B;
}

static bool Contains(const std::vector<MatchEvent>& Events, MatchEventKind Kind) {
  return std::any_of(Events.begin(), Events.end(), [Kind](const MatchEvent& E) { return E.Kind == Kind; });
}

SW_TEST("MatchBall and kicks", "stops a rolling ball") {
  MatchBall B = Rolling(V3(0, R, -52.5), V3(12, 0, 0));
  std::vector<MatchEvent> Events;
  for (int I = 0; I < 600; I++) B.Step(1.0 / 60, &Events);
  SW_TRUE(B.State.V.Length() < 0.1);
  SW_NEAR(B.State.P.Y, R, 0.005);
}

SW_TEST("MatchBall and kicks", "rolls a pass to arrive at 4 m/s") {
  for (const double Distance : {8.0, 15.0, 25.0, 34.0}) {
    Ctx.Row = std::to_string(Distance) + " m";
    MatchBall B = Rolling(V3(0, R, -80), V3(0, 0, Kicks::GroundSpeed(Distance, 4)));
    double Travelled = 0;
    for (int I = 0; I < 1200 && B.State.V.Length() > 4; I++) {
      B.Step(1.0 / 240, nullptr);
      Travelled = B.State.P.Z + 80;
    }
    SW_TRUE(std::fabs(Travelled - Distance) < 1);
  }
}

SW_TEST("MatchBall and kicks", "lands a lofted ball near its target") {
  const V3 From(0, R, -60), To(8, R, -32);
  BallState S = MakeBall(From, Kicks::Lofted(From, To, 1.6));
  double T = 0;
  while (T < 5) {
    S = BallPhysics::Step(S, 1.0 / 240, V3());
    T += 1.0 / 240;
    if (S.V.Y < 0 && S.P.Y <= R) break;
  }
  SW_TRUE(std::fabs(T - 1.6) < 0.1);
  SW_TRUE(V2(S.P.X, S.P.Z).Dist(V2(To.X, To.Z)) < 1.5);
}

SW_TEST("MatchBall and kicks", "puts a shot at the far goal between the posts") {
  MatchBall B;
  B.State = Kicks::Shot(V3(-4, R, -85), 1, 1.5, 1.2, 0.6, 0);
  SW_TRUE(B.State.V.Z < 0);
  for (int I = 0; I < 240 && B.State.P.Z > F::FarGoalZ - 0.3; I++) B.Step(1.0 / 240, nullptr);
  const V3 Local = F::ToEnd(B.State.P, 1);
  SW_TRUE(Local.Z > 0.2);
  SW_TRUE(std::fabs(Local.X - 1.5) < 0.5);
  SW_TRUE(Local.Y < Pitch::GoalHeight);
}

SW_TEST("MatchBall and kicks", "bounces off the far post") {
  const double PostX = -(Pitch::GoalHalfWidth + Pitch::PostRadius);
  MatchBall B = Rolling(F::ToEnd(V3(PostX, 1.2, -6), 1), F::DirToEnd(V3(0, 0, 24), 1));
  std::vector<MatchEvent> Events;
  for (int I = 0; I < 60; I++) B.Step(1.0 / 60, &Events);
  SW_TRUE(F::DirToEnd(B.State.V, 1).Z < 0);
  SW_TRUE(Contains(Events, MatchEventKind::Post));
}

SW_TEST("MatchBall and kicks", "keeps the ball in the net") {
  MatchBall B = Rolling(V3(0, 1, -3), V3(0, 0, 25));
  std::vector<MatchEvent> Events;
  for (int I = 0; I < 240; I++) B.Step(1.0 / 60, &Events);
  SW_TRUE(B.State.P.Z >= 0);
  SW_TRUE(B.State.P.Z <= Pitch::NetDepth);
  SW_TRUE(Contains(Events, MatchEventKind::Net));
}

SW_TEST("MatchBall and kicks", "pays coins for results") {
  SW_EQ(MatchRewards::Coins(2, 1), 80);
  SW_EQ(MatchRewards::Coins(1, 1), 40);
  SW_EQ(MatchRewards::Coins(0, 0), 30);
  SW_EQ(MatchRewards::Coins(0, 3), 10);
  SW_EQ(MatchRewards::Coins(1, 2), 20);
}

}  // namespace Swerve::MatchBallTests
