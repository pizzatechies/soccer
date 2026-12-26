#include "SwerveCore/Config.h"

#include "SwerveCore/Career/CareerTypes.h"

namespace Swerve {

bool Involves(const FixtureData& F, std::string_view Id) { return F.Home == Id || F.Away == Id; }

std::optional<std::string> OpponentOf(const FixtureData& F, std::string_view Id) {
  if (F.Home == Id) return F.Away;
  if (F.Away == Id) return F.Home;
  return std::nullopt;
}

const char* ToString(TransferResult Result) {
  switch (Result) {
    case TransferResult::Ok: return "ok";
    case TransferResult::NotFound: return "notFound";
    case TransferResult::NoMoney: return "noMoney";
    case TransferResult::SquadFull: return "squadFull";
    case TransferResult::TooFewPlayers: return "tooFewPlayers";
    case TransferResult::NeedPosition: return "needPosition";
  }
  return "";
}

Value ToValue(const FixtureData& F) {
  return Value::Object()
      .Set("round", Value::FromNumber(F.Round))
      .Set("home", Value::FromString(F.Home))
      .Set("away", Value::FromString(F.Away))
      .Set("played", Value::FromBool(F.bPlayed))
      .Set("homeGoals", Value::FromNumber(F.HomeGoals))
      .Set("awayGoals", Value::FromNumber(F.AwayGoals));
}

Value ToValue(const PlayerData& P) {
  return Value::Object()
      .Set("id", Value::FromNumber(P.Id))
      .Set("name", Value::FromString(P.Name))
      .Set("position", Value::FromNumber(P.Position))
      .Set("overall", Value::FromNumber(P.Overall))
      .Set("age", Value::FromNumber(P.Age))
      .Set("club", Value::FromString(P.Club));
}

Value ToValue(const CareerData& C) {
  Value Divisions = Value::Array(), History = Value::Array(), Squad = Value::Array(), Starters = Value::Array(), Market = Value::Array();
  for (const DivisionData& Division : C.Divisions) {
    Value Clubs = Value::Array(), Fixtures = Value::Array();
    for (const std::string& Id : Division.Clubs) Clubs.Add(Value::FromString(Id));
    for (const FixtureData& F : Division.Fixtures) Fixtures.Add(ToValue(F));
    Divisions.Add(Value::Object().Set("clubs", std::move(Clubs)).Set("fixtures", std::move(Fixtures)));
  }
  for (const SeasonRecord& R : C.History) {
    History.Add(Value::Object()
        .Set("season", Value::FromNumber(R.Season))
        .Set("division", Value::FromNumber(R.Division))
        .Set("position", Value::FromNumber(R.Position))
        .Set("points", Value::FromNumber(R.Points))
        .Set("won", Value::FromNumber(R.Won))
        .Set("drawn", Value::FromNumber(R.Drawn))
        .Set("lost", Value::FromNumber(R.Lost))
        .Set("goalsFor", Value::FromNumber(R.GoalsFor))
        .Set("goalsAgainst", Value::FromNumber(R.GoalsAgainst)));
  }
  for (const PlayerData& P : C.Squad) Squad.Add(ToValue(P));
  for (const int Id : C.Starters) Starters.Add(Value::FromNumber(Id));
  for (const PlayerData& P : C.Market) Market.Add(ToValue(P));
  return Value::Object()
      .Set("season", Value::FromNumber(C.Season))
      .Set("round", Value::FromNumber(C.Round))
      .Set("userDivision", Value::FromNumber(C.UserDivision))
      .Set("seed", Value::FromNumber(C.Seed))
      .Set("divisions", std::move(Divisions))
      .Set("history", std::move(History))
      .Set("titles", Value::FromNumber(C.Titles))
      .Set("promotions", Value::FromNumber(C.Promotions))
      .Set("squad", std::move(Squad))
      .Set("starters", std::move(Starters))
      .Set("market", std::move(Market))
      .Set("marketStamp", Value::FromNumber(C.MarketStamp))
      .Set("nextPlayerId", Value::FromNumber(C.NextPlayerId));
}

}  // namespace Swerve
