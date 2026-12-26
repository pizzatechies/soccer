#include "SwerveCoreTests/TestUtil.h"

#include <algorithm>

#include "SwerveCore/Solver.h"
#include "SwerveCoreTests/Fixtures.h"

namespace Swerve {

KeeperSkill MidKeeper() {
  return {.Reaction = 0.3, .DiveSpeed = 4.5, .SlideMax = 1.25, .JumpReach = 0.55, .ErrorStd = 0.35, .CurlRead = 0.3};
}

ShotSimulator Shoot(const ShotSetup& Setup, const V3& Target, double Speed, double Curl, double Seconds) {
  ShotSimulator Sim(Setup);
  Sim.Kick(ShotSolver::Solve(Setup.BallStart, Target, Speed, Curl));
  for (double T = 0; T < Seconds; T += 1.0 / 60) Sim.Advance(1.0 / 60);
  return Sim;
}

bool HasEvent(const ShotSimulator& Sim, ShotEventKind Kind) {
  return std::any_of(Sim.Events.begin(), Sim.Events.end(), [Kind](const ShotEvent& E) { return E.Kind == Kind; });
}

ShotSetup OpenGoal(const V3& Start) {
  ShotSetup Setup;
  Setup.BallStart = Start;
  return Setup;
}

ShotSetup WithKeeper(const V3& Start, const KeeperSkill& Skill, uint32_t Seed) {
  ShotSetup Setup = OpenGoal(Start);
  Setup.Keeper = KeeperBrain(Skill, 0, Rng(Seed));
  return Setup;
}

std::vector<WallPlayer> Wall(double Z, std::initializer_list<double> Xs) {
  std::vector<WallPlayer> Out;
  for (const double X : Xs) Out.push_back({X, Z});
  return Out;
}

ShotReport PlainGoal() {
  ShotReport R;
  R.bIsGoal = true;
  R.Crossing = V2(0, 1);
  R.SpeedAtLine = 20;
  R.CurlBend = 0.2;
  return R;
}

GoldenKick ReplayGoldenKick(int Index) {
  Rng R(static_cast<uint32_t>(1000 + Index));
  const KickPlan Plan = Difficulty::Plan(Index % 31, R);
  const ShotSetup Setup = Difficulty::ToSetup(Plan, R);
  const double Side = R.Chance(0.5) ? 1 : -1;
  const double X = Side * R.Range(1.4, 3.9);
  const double Y = R.Range(0.1, 2.7);
  const double Power = R.NextFloat();
  const double Curl = R.Range(-1, 1);
  GoldenKick Kick{V3(X, Y, 0), Power, Curl, ShotSimulator(Setup)};
  Kick.Sim.Kick(ShotSolver::Solve(Setup.BallStart, Kick.Target, ShotSolver::SpeedFor(Power), Curl));
  Kick.Sim.RunToEnd();
  return Kick;
}

Value ToValue(const ShotReport& R) {
  return Value::Object()
      .Set("isGoal", Value::FromBool(R.bIsGoal))
      .Set("miss", Value::FromString(ToString(R.Miss)))
      .Set("crossing", R.Crossing ? ToValue(*R.Crossing) : Value::Null())
      .Set("speedAtLine", Value::FromNumber(R.SpeedAtLine))
      .Set("curlBend", Value::FromNumber(R.CurlBend))
      .Set("targetHit", Value::FromNumber(R.TargetHit))
      .Set("touchedPost", Value::FromBool(R.bTouchedPost))
      .Set("touchedKeeper", Value::FromBool(R.bTouchedKeeper))
      .Set("hitWall", Value::FromBool(R.bHitWall));
}

Value ToValue(const ShotEvent& E) {
  return Value::Object()
      .Set("kind", Value::FromString(ToString(E.Kind)))
      .Set("position", ToValue(E.Position))
      .Set("speed", Value::FromNumber(E.Speed))
      .Set("time", Value::FromNumber(E.Time));
}

Value ToValue(const KickPlan& P) {
  Value Targets = Value::Array();
  for (const Target& T : P.Targets)
    Targets.Add(Value::Object().Set("x", Value::FromNumber(T.X)).Set("y", Value::FromNumber(T.Y)).Set("radius", Value::FromNumber(T.Radius)));
  return Value::Object()
      .Set("ballPos", ToValue(P.BallPos))
      .Set("wallCount", Value::FromNumber(P.WallCount))
      .Set("keeper", Value::Object()
          .Set("reaction", Value::FromNumber(P.Keeper.Reaction))
          .Set("diveSpeed", Value::FromNumber(P.Keeper.DiveSpeed))
          .Set("slideMax", Value::FromNumber(P.Keeper.SlideMax))
          .Set("jumpReach", Value::FromNumber(P.Keeper.JumpReach))
          .Set("errorStd", Value::FromNumber(P.Keeper.ErrorStd))
          .Set("curlRead", Value::FromNumber(P.Keeper.CurlRead)))
      .Set("keeperHomeX", Value::FromNumber(P.KeeperHomeX))
      .Set("targets", std::move(Targets))
      .Set("wind", ToValue(P.Wind));
}

Value ToValue(const std::vector<WallPlayer>& W) {
  Value Out = Value::Array();
  for (const WallPlayer& P : W) Out.Add(Value::Object().Set("x", Value::FromNumber(P.X)).Set("z", Value::FromNumber(P.Z)));
  return Out;
}

}  // namespace Swerve
