#include "SwerveCoreTests/CareerTestUtil.h"

#include "SwerveCoreTests/Json.h"

namespace Swerve {

void PlaySeason(CareerData& C, int GoalsFor, int GoalsAgainst) {
  for (int R = 0; R < CareerRules::Rounds; R++) {
    CareerRules::RecordUser(C, GoalsFor, GoalsAgainst);
    CareerRules::FinishRound(C);
  }
}

PlayerData MakePlayer(int Overall, int Age) {
  PlayerData P;
  P.Overall = Overall;
  P.Age = Age;
  return P;
}

Value ToValue(const Standing& S) {
  return Value::Object()
      .Set("id", Value::FromString(S.Id))
      .Set("played", Value::FromNumber(S.Played))
      .Set("won", Value::FromNumber(S.Won))
      .Set("drawn", Value::FromNumber(S.Drawn))
      .Set("lost", Value::FromNumber(S.Lost))
      .Set("goalsFor", Value::FromNumber(S.GoalsFor))
      .Set("goalsAgainst", Value::FromNumber(S.GoalsAgainst));
}

Value ToValue(const SeasonSummary& S) {
  Value Table = Value::Array(), Up = Value::Array(), Down = Value::Array();
  for (const Standing& Row : S.FinalTable) Table.Add(ToValue(Row));
  for (const std::string& Id : S.Up) Up.Add(Value::FromString(Id));
  for (const std::string& Id : S.Down) Down.Add(Value::FromString(Id));
  return Value::Object()
      .Set("season", Value::FromNumber(S.Season))
      .Set("division", Value::FromNumber(S.Division))
      .Set("position", Value::FromNumber(S.Position))
      .Set("champions", Value::FromBool(S.bChampions))
      .Set("promoted", Value::FromBool(S.bPromoted))
      .Set("relegated", Value::FromBool(S.bRelegated))
      .Set("coins", Value::FromNumber(S.Coins))
      .Set("finalTable", std::move(Table))
      .Set("up", std::move(Up))
      .Set("down", std::move(Down));
}

Value FromJson(TestContext& Ctx, std::string_view Text) {
  std::string Error;
  std::optional<Value> Parsed = ParseJson(Text, &Error);
  if (Parsed) return *std::move(Parsed);
  Ctx.Fail(__FILE__, __LINE__, "broken JSON in a test: " + Error);
  return Value::Null();
}

}  // namespace Swerve
