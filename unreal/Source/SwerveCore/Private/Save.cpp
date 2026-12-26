#include "SwerveCore/Config.h"

#include "SwerveCore/Save.h"

#include <algorithm>
#include <cmath>

#include "ReadValue.h"
#include "SwerveCore/Balls.h"
#include "SwerveCore/Career/CareerRules.h"

namespace Swerve::SaveDetail {

/** A whole number from a save. Anything that isn't a number counts as the smallest allowed. */
static int Whole(const Value& Raw, const char* Key, int Min, int Max = ReadDetail::MostCounted) {
  const std::optional<double> N = ReadDetail::Field(Raw, Key).Number();
  return N && std::isfinite(*N) ? ReadDetail::ToCount(*N, Min, Max) : Min;
}

static bool IsTrue(const Value& Raw, const char* Key) { return ReadDetail::Field(Raw, Key).Bool().value_or(false); }

}  // namespace Swerve::SaveDetail

namespace Swerve {

SaveData NewSave() {
  SaveData D;
  D.Owned = {BallCatalog::DefaultId};
  D.Equipped = BallCatalog::DefaultId;
  return D;
}

SaveData Sanitize(const Value& Raw) {
  using namespace SaveDetail;
  SaveData D = NewSave();
  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("owned"))) {
    const std::optional<std::string> Id = Item.String();
    if (Id && BallCatalog::Exists(*Id) && !Owns(D, *Id)) D.Owned.push_back(*Id);
  }
  const std::optional<std::string> Equipped = ReadDetail::Field(Raw, "equipped").String();
  if (Equipped && Owns(D, *Equipped)) D.Equipped = *Equipped;
  D.Best = Whole(Raw, "best", 0);
  D.Coins = Whole(Raw, "coins", 0);
  D.Level = Whole(Raw, "level", 1, ReadDetail::MostMultiplied);
  D.Xp = Whole(Raw, "xp", 0);
  D.TotalGoals = Whole(Raw, "totalGoals", 0);
  D.Runs = Whole(Raw, "runs", 0);
  D.ChallengeDay = Whole(Raw, "challengeDay", 0);
  D.ChallengeProgress = Whole(Raw, "challengeProgress", 0);
  D.bChallengeDone = IsTrue(Raw, "challengeDone");
  D.bTutorialDone = IsTrue(Raw, "tutorialDone");
  D.bMuted = IsTrue(Raw, "muted");
  if (const Value* Career = Raw.Get("career")) D.Career = CareerRules::Repair(*Career);
  // The largest whole number a JSON number holds exactly.
  constexpr double Latest = 9007199254740991.0;
  const double At = ReadDetail::Field(Raw, "updatedAt").Number().value_or(0);
  D.UpdatedAt = At >= Latest ? static_cast<int64_t>(Latest) : At > 0 ? static_cast<int64_t>(At) : 0;
  return D;
}

bool Owns(const SaveData& D, std::string_view Id) { return std::find(D.Owned.begin(), D.Owned.end(), Id) != D.Owned.end(); }

Value ToValue(const SaveData& D) {
  Value Owned = Value::Array();
  for (const std::string& Id : D.Owned) Owned.Add(Value::FromString(Id));
  return Value::Object()
      .Set("version", Value::FromNumber(D.Version))
      .Set("best", Value::FromNumber(D.Best))
      .Set("coins", Value::FromNumber(D.Coins))
      .Set("level", Value::FromNumber(D.Level))
      .Set("xp", Value::FromNumber(D.Xp))
      .Set("totalGoals", Value::FromNumber(D.TotalGoals))
      .Set("runs", Value::FromNumber(D.Runs))
      .Set("challengeDay", Value::FromNumber(D.ChallengeDay))
      .Set("challengeProgress", Value::FromNumber(D.ChallengeProgress))
      .Set("challengeDone", Value::FromBool(D.bChallengeDone))
      .Set("tutorialDone", Value::FromBool(D.bTutorialDone))
      .Set("muted", Value::FromBool(D.bMuted))
      .Set("owned", std::move(Owned))
      .Set("equipped", Value::FromString(D.Equipped))
      .Set("career", D.Career ? ToValue(*D.Career) : Value::Null())
      .Set("updatedAt", Value::FromNumber(static_cast<double>(D.UpdatedAt)));
}

}  // namespace Swerve

namespace Swerve::Shop {

bool TryBuy(SaveData& D, std::string_view Id) {
  if (!BallCatalog::Exists(Id) || Owns(D, Id)) return false;
  const BallSkin& Skin = BallCatalog::Get(Id);
  if (D.Coins < Skin.Price) return false;
  D.Coins -= Skin.Price;
  D.Owned.emplace_back(Id);
  return true;
}

bool Equip(SaveData& D, std::string_view Id) {
  if (!Owns(D, Id)) return false;
  D.Equipped = Id;
  return true;
}

}  // namespace Swerve::Shop
