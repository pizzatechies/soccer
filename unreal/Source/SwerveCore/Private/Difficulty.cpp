#include "SwerveCore/Config.h"

#include "SwerveCore/Difficulty.h"

#include <algorithm>
#include <cmath>
#include <numbers>

namespace Swerve::Difficulty {

KickPlan Plan(int Goals, Rng& Random) {
  const double T = Clamp01(Goals / static_cast<double>(FullDifficultyGoals));
  const double Distance = Clamp(Lerp(16, 30, T) + Random.Range(-1.5, 1.5), 14, 32);
  const double MaxAngle = Lerp(0, 35, T) * std::numbers::pi / 180;
  const double Angle = MaxAngle > 0 ? Random.Range(-MaxAngle, MaxAngle) : 0;
  KickPlan Out;
  Out.BallPos = V3(Distance * JsMath::Sin(Angle), Pitch::BallRadius, -Distance * JsMath::Cos(Angle));
  Out.WallCount = WallCountFor(Goals);
  Out.Keeper = {
      .Reaction = Lerp(0.5, 0.16, T),
      .DiveSpeed = Lerp(2.6, 6, T),
      .SlideMax = Lerp(0.8, 1.5, T),
      .JumpReach = 0.55,
      .ErrorStd = Lerp(0.8, 0.15, T),
      .CurlRead = Lerp(0, 0.6, T),
  };
  // The keeper edges toward the ball's side, and back toward the far post when a wall guards the near one.
  double Home = Clamp(Out.BallPos.X * 0.12, -0.9, 0.9);
  if (Out.WallCount > 0 && std::fabs(Out.BallPos.X) > 0.5) Home -= Sign(Out.BallPos.X) * 0.4;
  const int N = Goals >= 10 ? 2 : Goals >= 3 ? 1 : 0;
  std::vector<V2> Corners{V2(-3.1, 1.95), V2(3.1, 1.95), V2(-3.1, 0.5), V2(3.1, 0.5)};
  for (int I = 0; I < N; I++) {
    const int Pick = Random.Int(0, static_cast<int>(Corners.size()));
    const V2 Corner = Corners[static_cast<size_t>(Pick)];
    Out.Targets.push_back({Corner.X, Corner.Y, TargetRadius});
    Corners.erase(Corners.begin() + Pick);
  }
  if (Goals >= 12) {
    const double Speed = Random.Range(1, Lerp(2, 6, T));
    Out.Wind = V3(Random.Chance(0.5) ? Speed : -Speed, 0, 0);
  }
  Out.KeeperHomeX = Clamp(Home, -1.2, 1.2);
  return Out;
}

int WallCountFor(int Goals) {
  if (Goals < FirstWallGoals) return 0;
  return std::min(5, 2 + (Goals - FirstWallGoals) / 4);
}

std::vector<WallPlayer> BuildWall(const V3& BallPos, int Count) {
  std::vector<WallPlayer> Wall;
  if (Count <= 0) return Wall;
  const V2 B(BallPos.X, BallPos.Z);
  const V2 Dir = B.Mul(-1).Normalized();
  const V2 Right(Dir.Y, -Dir.X);
  const V2 Center = B.Add(Dir.Mul(Pitch::WallDistance));
  V2 First, Step;
  if (std::fabs(BallPos.X) < 1) {
    First = Center.Sub(Right.Mul(WallSpacing * (Count - 1) * 0.5));
    Step = Right.Mul(WallSpacing);
  } else {
    const double Side = Sign(BallPos.X);
    const V2 Post(Side * Pitch::GoalHalfWidth, 0);
    const V2 ToPost = Post.Sub(B).Normalized();
    const double Along = Pitch::WallDistance / ToPost.Dot(Dir);
    const V2 OnLine = B.Add(ToPost.Mul(Along));
    const double Outward = Post.Sub(Center).Dot(Right) >= 0 ? 1 : -1;
    First = OnLine.Add(Right.Mul(Outward * 0.15));
    Step = Right.Mul(-Outward * WallSpacing);
  }
  for (int I = 0; I < Count; I++) {
    const V2 P = First.Add(Step.Mul(I));
    Wall.push_back({P.X, P.Y});
  }
  return Wall;
}

ShotSetup ToSetup(const KickPlan& Plan, Rng& Random) {
  ShotSetup Setup;
  Setup.BallStart = Plan.BallPos;
  Setup.Wind = Plan.Wind;
  Setup.Wall = BuildWall(Plan.BallPos, Plan.WallCount);
  Setup.Targets = Plan.Targets;
  Setup.Keeper = KeeperBrain(Plan.Keeper, Plan.KeeperHomeX, Rng(Random.NextUInt()));
  return Setup;
}

}  // namespace Swerve::Difficulty
