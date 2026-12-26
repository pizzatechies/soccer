#include <algorithm>
#include <array>

#include "SwerveCore/Daily.h"
#include "SwerveCore/Progression.h"
#include "SwerveCore/Run.h"
#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/TestUtil.h"

namespace Swerve::RunStateTests {

static bool Contains(const std::vector<Bonus>& List, Bonus B) { return std::find(List.begin(), List.end(), B) != List.end(); }

SW_TEST("RunState", "starts with three lives and scores 100 a goal") {
  RunState Run;
  SW_EQ(Run.Lives, 3);
  SW_EQ(Run.Multiplier(), 1);
  const GoalResult G = Run.RegisterGoal(PlainGoal());
  SW_EQ(G.Points, 100);
  SW_EQ(G.Bonuses.size(), 0);
  SW_EQ(Run.Kicks, 1);
}

SW_TEST("RunState", "follows the streak multiplier") {
  int Streak = 0;
  for (const int M : {1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 5}) SW_EQ(RunState::MultiplierFor(Streak++), M);
  RunState Run;
  Run.RegisterGoal(PlainGoal());
  SW_EQ(Run.RegisterGoal(PlainGoal()).Points, 200);
  SW_EQ(Run.Score, 300);
}

SW_TEST("RunState", "adds bonuses before the multiplier") {
  RunState Run;
  Run.RegisterGoal(PlainGoal());
  ShotReport R = PlainGoal();
  R.Crossing = V2(3, 2);
  R.SpeedAtLine = 29;
  R.CurlBend = 1.4;
  R.bTouchedPost = true;
  R.TargetHit = 0;
  const GoalResult G = Run.RegisterGoal(R);
  SW_EQ(G.Bonuses.size(), 5);
  for (const Bonus B : {Bonus::TopCorner, Bonus::Target, Bonus::Curl, Bonus::PostIn, Bonus::Rocket}) SW_TRUE(Contains(G.Bonuses, B));
  SW_EQ(G.Points, (100 + 100 + 150 + 50 + 75 + 50) * 2);
  SW_EQ(std::array{Run.TopCorners, Run.TargetsHit, Run.Curlers, Run.PostIns, Run.Rockets}, std::array{1, 1, 1, 1, 1});
}

SW_TEST("RunState", "needs wide and high for a top corner") {
  ShotReport R = PlainGoal();
  R.Crossing = V2(3, 1);
  SW_TRUE(!Contains(RunState::BonusesFor(R), Bonus::TopCorner));
  R.Crossing = V2(1, 2.2);
  SW_TRUE(!Contains(RunState::BonusesFor(R), Bonus::TopCorner));
}

SW_TEST("RunState", "loses a life and the streak on a miss; three misses end it") {
  RunState Run;
  Run.RegisterGoal(PlainGoal());
  Run.RegisterGoal(PlainGoal());
  Run.RegisterMiss();
  SW_EQ(std::array{Run.Streak, Run.Lives, Run.BestStreak, Run.Kicks}, std::array{0, 2, 2, 3});
  Run.RegisterMiss();
  SW_EQ(Run.IsOver(), false);
  Run.RegisterMiss();
  SW_EQ(Run.IsOver(), true);
  Run.RegisterMiss();
  SW_EQ(Run.Lives, 0);
}

SW_TEST("RunState", "restores a life every fifth in a row, capped at three") {
  RunState Run;
  Run.RegisterMiss();
  for (int I = 0; I < 4; I++) SW_EQ(Run.RegisterGoal(PlainGoal()).bLifeRestored, false);
  SW_EQ(Run.RegisterGoal(PlainGoal()).bLifeRestored, true);
  for (int I = 0; I < 4; I++) Run.RegisterGoal(PlainGoal());
  SW_EQ(Run.RegisterGoal(PlainGoal()).bLifeRestored, false);
  SW_EQ(Run.Lives, 3);
}

SW_TEST("RunState", "is on fire from x3") {
  RunState Run;
  for (int I = 0; I < 3; I++) Run.RegisterGoal(PlainGoal());
  SW_EQ(Run.OnFire(), false);
  Run.RegisterGoal(PlainGoal());
  SW_EQ(Run.OnFire(), true);
}

static Value RunToValue(const RunState& R) {
  const auto N = [](int V) { return Value::FromNumber(V); };
  return Value::Object()
      .Set("score", N(R.Score)).Set("goals", N(R.Goals)).Set("streak", N(R.Streak)).Set("bestStreak", N(R.BestStreak))
      .Set("lives", N(R.Lives)).Set("kicks", N(R.Kicks)).Set("topCorners", N(R.TopCorners)).Set("targetsHit", N(R.TargetsHit))
      .Set("curlers", N(R.Curlers)).Set("postIns", N(R.PostIns)).Set("rockets", N(R.Rockets)).Set("maxMultiplier", N(R.MaxMultiplier));
}

static Value ResultToValue(const GoalResult& G) {
  Value Bonuses = Value::Array();
  for (const Bonus B : G.Bonuses) Bonuses.Add(Value::FromString(ToString(B)));
  return Value::Object()
      .Set("points", Value::FromNumber(G.Points))
      .Set("multiplier", Value::FromNumber(G.Multiplier))
      .Set("bonuses", std::move(Bonuses))
      .Set("lifeRestored", Value::FromBool(G.bLifeRestored));
}

static Value RewardsToValue(const RunRewards& R) {
  const auto N = [](int V) { return Value::FromNumber(V); };
  return Value::Object()
      .Set("coins", N(R.Coins)).Set("xp", N(R.Xp)).Set("startLevel", N(R.StartLevel)).Set("startXp", N(R.StartXp))
      .Set("levelsGained", N(R.LevelsGained)).Set("levelCoins", N(R.LevelCoins)).Set("newBest", Value::FromBool(R.bNewBest))
      .Set("previousBest", N(R.PreviousBest)).Set("challengeCompleted", Value::FromBool(R.bChallengeCompleted))
      .Set("challengeCoins", N(R.ChallengeCoins));
}

SW_TEST("Golden", "run") {
  const Value* Fixture = LoadFixture(Ctx, "run.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 25);
  std::vector<ShotReport> Reports;
  for (int I = 0; I < 500; I++) Reports.push_back(ReplayGoldenKick(I).Sim.Report);
  SaveData Save = NewSave();
  int K = 0;
  for (const Value& Entry : Fixture->Items()) {
    const std::string Path = "run[" + std::to_string(K++) + "]";
    RunState Run;
    int I = 0;
    for (const Value& Kick : Entry.Get("kicks")->Items()) {
      const std::string At = Path + ".kicks[" + std::to_string(I++) + "]";
      const int Shot = static_cast<int>(*Kick.Get("shot")->Number());
      Value Result = Value::Null();
      if (Shot >= 0) Result = ResultToValue(Run.RegisterGoal(Reports[static_cast<size_t>(Shot)]));
      else Run.RegisterMiss();
      ExpectSame(Ctx, Result, *Kick.Get("result"), At + ".result");
      ExpectSame(Ctx, RunToValue(Run), *Kick.Get("state"), At + ".state");
    }
    SW_EQ(I, 20);
    const int DayKey = static_cast<int>(*Entry.Get("dayKey")->Number());
    const RunRewards Rewards = Progression::Apply(Save, Run, DailyChallenge::ForDay(DayKey), DayKey);
    ExpectSame(Ctx, RewardsToValue(Rewards), *Entry.Get("rewards"), Path + ".rewards");
    ExpectSame(Ctx, ToValue(Save), *Entry.Get("save"), Path + ".save");
  }
}

}  // namespace Swerve::RunStateTests
