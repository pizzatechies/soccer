#include <cmath>
#include <limits>

#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/TestUtil.h"

namespace Swerve::DifficultyTests {

static double Distance(const V3& B) { return JsMath::Hypot(B.X, B.Z); }

SW_TEST("Difficulty", "starts close, central and open") {
  Rng R(11);
  for (int I = 0; I < 50; I++) {
    const KickPlan P = Difficulty::Plan(0, R);
    SW_TRUE(Distance(P.BallPos) >= 14.4);
    SW_TRUE(Distance(P.BallPos) <= 17.6);
    SW_TRUE(std::fabs(P.BallPos.X) < 0.01);
    SW_EQ(P.BallPos.Y, Pitch::BallRadius);
    SW_EQ(P.WallCount, 0);
    SW_EQ(P.Targets.size(), 0);
    SW_EQ(P.Wind, V3());
  }
}

SW_TEST("Difficulty", "rises with goals") {
  Rng R(5);
  const KickPlan Easy = Difficulty::Plan(0, R);
  const KickPlan Hard = Difficulty::Plan(25, R);
  SW_TRUE(Hard.Keeper.Reaction < Easy.Keeper.Reaction);
  SW_TRUE(Hard.Keeper.DiveSpeed > Easy.Keeper.DiveSpeed);
  SW_TRUE(Hard.Keeper.ErrorStd < Easy.Keeper.ErrorStd);
  SW_TRUE(Hard.Keeper.CurlRead > Easy.Keeper.CurlRead);
  SW_NEAR(Easy.Keeper.Reaction, 0.5, 0.00005);
  SW_NEAR(Hard.Keeper.Reaction, 0.16, 0.00005);
  double Sum = 0;
  for (int I = 0; I < 50; I++) Sum += Distance(Difficulty::Plan(25, R).BallPos);
  SW_TRUE(Sum / 50 > 27);
}

SW_TEST("Difficulty", "wall count at each number of goals") {
  struct Row { int Goals, Count; };
  for (const Row& W : {Row{0, 0}, Row{3, 0}, Row{4, 2}, Row{7, 2}, Row{8, 3}, Row{12, 4}, Row{16, 5}, Row{40, 5}}) {
    Ctx.Row = std::to_string(W.Goals) + " goals";
    SW_EQ(Difficulty::WallCountFor(W.Goals), W.Count);
  }
}

SW_TEST("Difficulty", "stands the wall at 9.15 m covering the near post") {
  const V3 B3(8, Pitch::BallRadius, -20);
  const std::vector<WallPlayer> W = Difficulty::BuildWall(B3, 4);
  SW_REQUIRE(W.size() == 4);
  const V2 B(B3.X, B3.Z);
  const V2 Dir = B.Mul(-1).Normalized();
  for (const WallPlayer& P : W) SW_NEAR(V2(P.X, P.Z).Sub(B).Dot(Dir), Pitch::WallDistance, 0.005);
  for (size_t I = 1; I < W.size(); I++) SW_NEAR(V2(W[I].X, W[I].Z).Dist(V2(W[I - 1].X, W[I - 1].Z)), 0.55, 0.005);
  const V2 ToPost = V2(Pitch::GoalHalfWidth, 0).Sub(B).Normalized();
  double Best = std::numeric_limits<double>::infinity();
  for (const WallPlayer& P : W) {
    const V2 Q = V2(P.X, P.Z).Sub(B);
    Best = JsMath::Min(Best, std::fabs(ToPost.X * Q.Y - ToPost.Y * Q.X));
  }
  SW_TRUE(Best < ShotSimulator::WallRadius);
}

SW_TEST("Difficulty", "unlocks targets and wind on schedule") {
  Rng R(3);
  SW_EQ(Difficulty::Plan(2, R).Targets.size(), 0);
  SW_EQ(Difficulty::Plan(3, R).Targets.size(), 1);
  const KickPlan Two = Difficulty::Plan(10, R);
  SW_REQUIRE(Two.Targets.size() == 2);
  SW_TRUE(Two.Targets[0].X != Two.Targets[1].X || Two.Targets[0].Y != Two.Targets[1].Y);
  for (const Target& T : Two.Targets) {
    SW_NEAR(std::fabs(T.X), 3.1, 0.00005);
    SW_EQ(T.Radius, 0.5);
  }
  SW_EQ(Difficulty::Plan(11, R).Wind, V3());
  for (int I = 0; I < 20; I++) {
    const V3 W = Difficulty::Plan(12, R).Wind;
    SW_TRUE(std::fabs(W.X) >= 1);
    SW_EQ(W.Y, 0.0);
    SW_EQ(W.Z, 0.0);
  }
}

SW_TEST("Difficulty", "carries the plan into the setup") {
  Rng R(9);
  const KickPlan P = Difficulty::Plan(16, R);
  const ShotSetup S = Difficulty::ToSetup(P, R);
  SW_EQ(S.BallStart, P.BallPos);
  SW_EQ(S.Wind, P.Wind);
  SW_EQ(S.Wall.size(), P.WallCount);
  SW_EQ(S.Targets.size(), P.Targets.size());
  SW_REQUIRE(S.Keeper.has_value());
  SW_EQ(S.Keeper->HomeX, P.KeeperHomeX);
  SW_TRUE(std::fabs(P.KeeperHomeX) <= 1.2);
}

SW_TEST("Golden", "difficulty") {
  const Value* Fixture = LoadFixture(Ctx, "difficulty.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_REQUIRE(Fixture->Items().size() == 93);
  // One random source per seed, running on through all 31 plans.
  Rng R(1);
  for (int I = 0; I < 93; I++) {
    if (I % 31 == 0) R = Rng(static_cast<uint32_t>(1 + I / 31));
    const KickPlan Plan = Difficulty::Plan(I % 31, R);
    if (SkipEdgeCase(Ctx, "difficulty.json", I)) continue;
    const Value& Entry = Fixture->Items()[static_cast<size_t>(I)];
    const std::string Path = "difficulty[" + std::to_string(I) + "]";
    ExpectSame(Ctx, ToValue(Plan), *Entry.Get("plan"), Path + ".plan");
    ExpectSame(Ctx, ToValue(Difficulty::BuildWall(Plan.BallPos, Plan.WallCount)), *Entry.Get("wall"), Path + ".wall");
  }
}

}  // namespace Swerve::DifficultyTests
