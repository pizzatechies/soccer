#include "SwerveCore/Balls.h"
#include "SwerveCore/Progression.h"
#include "SwerveCore/Save.h"
#include "SwerveCoreTests/CareerTestUtil.h"
#include "SwerveCoreTests/Fixtures.h"

namespace Swerve::SaveTests {

SW_TEST("Save and shop", "sanitizes junk") {
  const SaveData D = Sanitize(FromJson(Ctx, R"({"coins":-5,"level":0,"owned":["gold","nope","gold"],"equipped":"ice","best":"x"})"));
  SW_EQ(D.Coins, 0);
  SW_EQ(D.Level, 1);
  SW_EQ(D.Owned, std::vector<std::string>{"classic", "gold"});
  SW_EQ(D.Equipped, "classic");
  SW_EQ(D.Best, 0);
  SW_EQ(Sanitize(Value::Null()).Owned, std::vector<std::string>{"classic"});
}

SW_TEST("Save and shop", "a save loads back unchanged") {
  SaveData D = NewSave();
  D.Best = 4210;
  D.Coins = 350;
  D.Level = 7;
  D.Xp = 90;
  D.TotalGoals = 61;
  D.Runs = 12;
  D.ChallengeDay = 20261226;
  D.ChallengeProgress = 3;
  D.bChallengeDone = D.bTutorialDone = D.bMuted = true;
  D.Owned = {"classic", "gold"};
  D.Equipped = "gold";
  D.Career = CareerRules::Create(2);
  D.UpdatedAt = 1798243200123;
  ExpectSame(Ctx, ToValue(Sanitize(ToValue(D))), ToValue(D), "save");
}

SW_TEST("Save and shop", "absurd numbers in a save can't overflow") {
  Value Raw = Value::Object();
  for (const char* Key : {"best", "coins", "level", "xp", "totalGoals", "runs", "challengeDay", "challengeProgress", "updatedAt"}) Raw.Set(Key, Value::FromNumber(1e300));
  SaveData D = Sanitize(Raw);
  RunState Run;
  Run.Score = 100000;
  Run.Goals = 50;
  const int Before = D.Coins;
  Progression::Apply(D, Run, DailyChallenge::ForDay(20261226), 20261226);
  SW_TRUE(D.Coins > Before);
  SW_TRUE(D.Level > 0 && D.Xp >= 0 && D.UpdatedAt > 0);
}

SW_TEST("Save and shop", "buys and equips") {
  SaveData D = NewSave();
  SW_EQ(Shop::TryBuy(D, "midnight"), false);
  D.Coins = 200;
  SW_EQ(Shop::TryBuy(D, "midnight"), true);
  SW_EQ(D.Coins, 50);
  SW_EQ(Shop::TryBuy(D, "midnight"), false);
  SW_EQ(Shop::Equip(D, "midnight"), true);
  SW_EQ(Shop::Equip(D, "gold"), false);
  SW_EQ(BallCatalog::Get("nope").Id, "classic");
}

}  // namespace Swerve::SaveTests
