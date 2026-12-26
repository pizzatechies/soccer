#include "SwerveCore/Config.h"

#include "SwerveCore/Save.h"

#include <algorithm>

#include "SwerveCore/Balls.h"

namespace Swerve {

SaveData NewSave() {
  SaveData D;
  D.Owned = {BallCatalog::DefaultId};
  D.Equipped = BallCatalog::DefaultId;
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
