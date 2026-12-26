#include <set>

#include "SwerveCore/Daily.h"
#include "SwerveCore/Progression.h"
#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/TestUtil.h"

namespace Swerve::ProgressionTests {

static Challenge MakeChallenge(ChallengeKind Kind, int Goal = 1) { return {Kind, Goal, 100, "x"}; }

SW_TEST("DailyChallenge and Progression", "keys days as yyyymmdd and is stable per day") {
  SW_EQ(DailyChallenge::DayKey(2026, 12, 20), 20261220);
  const Challenge A = DailyChallenge::ForDay(20261220), B = DailyChallenge::ForDay(20261220);
  SW_TRUE(A.Kind == B.Kind && A.Goal == B.Goal && A.Reward == B.Reward && A.Text == B.Text);
  std::set<ChallengeKind> Kinds;
  for (int Day = 1; Day <= 28; Day++) {
    const Challenge C = DailyChallenge::ForDay(DailyChallenge::DayKey(2027, 2, Day));
    Kinds.insert(C.Kind);
    SW_TRUE(C.Goal > 0);
    SW_TRUE(C.Text.find("one run") != std::string::npos);
  }
  SW_TRUE(Kinds.size() >= 4);
}

SW_TEST("DailyChallenge and Progression", "measures the run") {
  RunState Run;
  ShotReport R = PlainGoal();
  R.Crossing = V2(3, 2);
  R.CurlBend = 1.5;
  R.TargetHit = 0;
  Run.RegisterGoal(R);
  Run.RegisterGoal(PlainGoal());
  SW_EQ(DailyChallenge::Measure(MakeChallenge(ChallengeKind::TopCorners), Run), 1);
  SW_EQ(DailyChallenge::Measure(MakeChallenge(ChallengeKind::Goals), Run), 2);
  SW_EQ(DailyChallenge::Measure(MakeChallenge(ChallengeKind::Multiplier), Run), 2);
  SW_EQ(DailyChallenge::Measure(MakeChallenge(ChallengeKind::Score), Run), Run.Score);
}

SW_TEST("DailyChallenge and Progression", "completes once and pays") {
  SaveData D = NewSave();
  RunState Run;
  Run.RegisterGoal(PlainGoal());
  Run.RegisterGoal(PlainGoal());
  const RunRewards First = Progression::Apply(D, Run, MakeChallenge(ChallengeKind::Goals, 2), 20261220);
  SW_EQ(First.bChallengeCompleted, true);
  SW_EQ(First.ChallengeCoins, 100);
  const int Coins = D.Coins;
  const RunRewards Again = Progression::Apply(D, Run, MakeChallenge(ChallengeKind::Goals, 2), 20261220);
  SW_EQ(Again.bChallengeCompleted, false);
  SW_EQ(D.Coins, Coins + Again.Coins + Again.LevelCoins);
}

SW_TEST("DailyChallenge and Progression", "levels up and keeps the best") {
  SaveData D = NewSave();
  RunState Run;
  for (int I = 0; I < 10; I++) Run.RegisterGoal(PlainGoal());
  const RunRewards R = Progression::Apply(D, Run, MakeChallenge(ChallengeKind::Score, 1000000000), 1);
  SW_EQ(R.bNewBest, true);
  SW_EQ(D.Best, Run.Score);
  SW_TRUE(R.LevelsGained > 0);
  SW_EQ(D.Level, 1 + R.LevelsGained);
}

SW_TEST("DailyChallenge and Progression", "rolls the day over") {
  SaveData D = NewSave();
  D.ChallengeDay = 20261219;
  D.bChallengeDone = true;
  D.ChallengeProgress = 4;
  Progression::RollDay(D, 20261220);
  SW_EQ(D.ChallengeDay, 20261220);
  SW_EQ(D.bChallengeDone, false);
  SW_EQ(D.ChallengeProgress, 0);
}

SW_TEST("Golden", "daily") {
  const Value* Fixture = LoadFixture(Ctx, "daily.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 365);
  for (const Value& Entry : Fixture->Items()) {
    const int DayKey = static_cast<int>(*Entry.Get("dayKey")->Number());
    const Challenge C = DailyChallenge::ForDay(DayKey);
    const Value Ours = Value::Object()
        .Set("dayKey", Value::FromNumber(DayKey))
        .Set("kind", Value::FromString(ToString(C.Kind)))
        .Set("goal", Value::FromNumber(C.Goal))
        .Set("reward", Value::FromNumber(C.Reward))
        .Set("text", Value::FromString(C.Text));
    ExpectSame(Ctx, Ours, Entry, "daily " + std::to_string(DayKey));
  }
}

}  // namespace Swerve::ProgressionTests
