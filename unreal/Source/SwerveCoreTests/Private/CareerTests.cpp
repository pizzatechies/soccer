#include <algorithm>
#include <cstdlib>

#include "SwerveCore/Save.h"
#include "SwerveCoreTests/CareerTestUtil.h"
#include "SwerveCoreTests/Fixtures.h"

namespace Swerve::CareerTests {

static FixtureData Fx(const char* Home, const char* Away, bool bPlayed, int HomeGoals = 0, int AwayGoals = 0) {
  return {0, Home, Away, bPlayed, HomeGoals, AwayGoals};
}

static std::vector<std::string> Ids(const std::vector<Standing>& Table) {
  std::vector<std::string> Out;
  for (const Standing& S : Table) Out.push_back(S.Id);
  return Out;
}

static bool Contains(const std::vector<std::string>& List, std::string_view Id) { return std::find(List.begin(), List.end(), Id) != List.end(); }

SW_TEST("Career", "has sixteen unique clubs and only you wear blue") {
  SW_EQ(Clubs::League().size(), 16);
  for (const Club& C : Clubs::League()) {
    SW_TRUE(Clubs::ById(C.Id) == &C);
    if (&C == &Clubs::Home()) continue;
    const auto Channel = [&C](size_t At) { return std::strtol(C.Kit.substr(At, 2).c_str(), nullptr, 16); };
    const long R = Channel(1), G = Channel(3), B = Channel(5);
    SW_TRUE(!(B > R + 40 && B > G + 40));
  }
  SW_TRUE(Contains(Clubs::StartingDivision(1), "HBC"));
}

SW_TEST("Career", "schedules a double round robin") {
  const std::vector<std::string> Names = Clubs::StartingDivision(1);
  Rng Random(5);
  const std::vector<FixtureData> All = CareerRules::Schedule(Names, Random);
  SW_EQ(All.size(), 56);
  std::vector<std::string> Sorted = Names;
  std::sort(Sorted.begin(), Sorted.end());
  for (int R = 0; R < CareerRules::Rounds; R++) {
    std::vector<std::string> Playing;
    for (const FixtureData& F : All) {
      if (F.Round != R) continue;
      Playing.push_back(F.Home);
      Playing.push_back(F.Away);
    }
    std::sort(Playing.begin(), Playing.end());
    SW_EQ(Playing, Sorted);
  }
  for (const std::string& A : Names) {
    SW_EQ(std::count_if(All.begin(), All.end(), [&](const FixtureData& F) { return F.Home == A; }), 7);
    for (const std::string& B : Names)
      if (A != B) SW_EQ(std::count_if(All.begin(), All.end(), [&](const FixtureData& F) { return F.Home == A && F.Away == B; }), 1);
  }
}

SW_TEST("Career", "sorts the table by points, goal difference, goals, then id") {
  const DivisionData Div{{"AAA", "BBB", "CCC", "DDD"},
                         {Fx("AAA", "BBB", true, 1, 0), Fx("CCC", "DDD", true, 3, 2), Fx("BBB", "DDD", true, 2, 2), Fx("AAA", "CCC", false)}};
  const std::vector<Standing> T = CareerRules::Table(Div);
  SW_EQ(Ids(T), std::vector<std::string>{"CCC", "AAA", "DDD", "BBB"});
  SW_EQ(T[0].Played, 1);
  SW_EQ(Ids(CareerRules::Table({{"ZZZ", "MMM", "AAA"}, {}})), std::vector<std::string>{"AAA", "MMM", "ZZZ"});
}

SW_TEST("Career", "writes your result from your side, once") {
  CareerData C = CareerRules::Create(3);
  const FixtureData* F = CareerRules::UserFixture(C);
  SW_REQUIRE(F != nullptr);
  CareerRules::RecordUser(C, 2, 1);
  const bool bHome = F->Home == "HBC";
  SW_EQ(bHome ? F->HomeGoals : F->AwayGoals, 2);
  SW_EQ(bHome ? F->AwayGoals : F->HomeGoals, 1);
  CareerRules::RecordUser(C, 0, 3);
  SW_EQ(bHome ? F->HomeGoals : F->AwayGoals, 2);
}

SW_TEST("Career", "finishes a round") {
  CareerData C = CareerRules::Create(9);
  SW_EQ(CareerRules::PlanRound(C, false).size(), 3);
  SW_EQ(CareerRules::PlanRound(C, true).size(), 4);
  CareerRules::RecordUser(C, 1, 1);
  const RoundReport R = CareerRules::FinishRound(C, CareerRules::Positions(C));
  SW_EQ(R.Results.size(), 4);
  SW_EQ(R.PositionsBefore.size(), 8);
  SW_EQ(C.Round, 1);
  for (DivisionData& D : C.Divisions)
    for (const FixtureData* F : CareerRules::RoundFixtures(D, 0)) SW_TRUE(F->bPlayed);
}

SW_TEST("Career", "promotes a winning side and relegates a losing one") {
  CareerData C = CareerRules::Create(11);
  PlaySeason(C, 3, 0);
  SW_TRUE(CareerRules::UserFixture(C) == nullptr);
  const std::vector<std::string> OldTop = C.Divisions[0].Clubs;
  const std::optional<SeasonSummary> S = CareerRules::EndSeason(C);
  SW_REQUIRE(S.has_value());
  SW_EQ(S->Position, 1);
  SW_TRUE(S->bChampions && S->bPromoted);
  SW_EQ(S->Coins, 400);
  SW_EQ(std::vector<int>{C.UserDivision, C.Season, C.Round, C.Promotions}, std::vector<int>{0, 2, 0, 1});
  SW_EQ(C.History[0].Points, 42);
  for (const std::string& Id : S->Down) SW_TRUE(Contains(OldTop, Id));
  SW_TRUE(CareerRules::IsValid(C));
  SW_TRUE(!CareerRules::EndSeason(C).has_value());
  PlaySeason(C, 0, 5);
  const std::optional<SeasonSummary> S2 = CareerRules::EndSeason(C);
  SW_REQUIRE(S2.has_value());
  SW_EQ(S2->Position, 8);
  SW_TRUE(S2->bRelegated);
  SW_EQ(S2->Coins, 75);
  SW_EQ(C.UserDivision, 1);
}

SW_TEST("Career", "makes quick results favour the stronger side") {
  Rng Random(21);
  int StrongWins = 0, WeakWins = 0, Goals = 0;
  for (int I = 0; I < 2000; I++) {
    const MatchScore A = CareerRules::QuickResult(Clubs::ById("OBS"), Clubs::ById("FRN"), Random);
    if (A.HomeGoals > A.AwayGoals) StrongWins++;
    if (A.AwayGoals > A.HomeGoals) WeakWins++;
    const MatchScore E = CareerRules::QuickResult(Clubs::ById("THW"), Clubs::ById("THW"), Random);
    Goals += E.HomeGoals + E.AwayGoals;
  }
  SW_TRUE(StrongWins > WeakWins * 3);
  SW_TRUE(Goals / 2000.0 > 1.2);
  SW_TRUE(Goals / 2000.0 < 2.2);
}

SW_TEST("Career", "repairs broken saves to no career") {
  SW_TRUE(!CareerRules::Repair(Value::Object()).has_value());
  CareerData C = CareerRules::Create(4);
  C.Divisions[1].Clubs[0] = "XXX";
  SW_TRUE(!CareerRules::Repair(ToValue(C)).has_value());
  Value NoHistory = ToValue(CareerRules::Create(4));
  NoHistory.Set("history", Value::Null());
  SW_TRUE(CareerRules::Repair(NoHistory).has_value());
  CareerData Bad = CareerRules::Create(4);
  Bad.Round = 99;
  SW_TRUE(!CareerRules::IsValid(Bad));
  SW_TRUE(!Sanitize(Value::Object().Set("career", Value::Object())).Career.has_value());
  const SaveData Loaded = Sanitize(Value::Object().Set("career", ToValue(CareerRules::Create(8))));
  SW_REQUIRE(Loaded.Career.has_value());
  SW_TRUE(CareerRules::IsValid(*Loaded.Career));
}

SW_TEST("Career", "a career with junk squad and market entries is repaired") {
  const Value* Fixture = LoadFixture(Ctx, "career.json");
  SW_REQUIRE(Fixture != nullptr);
  int Index = 0;
  for (const Value& Case : Fixture->Get("repairCases")->Items()) {
    const auto Fixed = CareerRules::Repair(*Case.Get("input"));
    ExpectSame(Ctx, Fixed ? ToValue(*Fixed) : Value::Null(), *Case.Get("result"), "repairCases[" + std::to_string(Index++) + "]");
  }
  SW_EQ(Index, 5);
}

SW_TEST("Career", "a career saved midway loads back unchanged") {
  CareerData C = CareerRules::Create(31);
  PlaySeason(C, 2, 1);
  CareerRules::EndSeason(C);
  for (int R = 0; R < 4; R++) {
    CareerRules::RecordUser(C, 1, R);
    CareerRules::FinishRound(C);
  }
  Transfers::EnsureMarket(C);
  const std::optional<CareerData> Loaded = CareerRules::Repair(ToValue(C));
  SW_REQUIRE(Loaded.has_value());
  ExpectSame(Ctx, ToValue(*Loaded), ToValue(C), "career");
}

SW_TEST("Career", "absurd numbers and wrong types in a career are dropped or brought into range") {
  // Every field in turn gets every kind of junk. The rest of the career stays good, so whatever survives must be playable.
  const Value Good = ToValue(CareerRules::Create(17));
  const Value Junk[] = {Value::Null(), Value::FromBool(true), Value::FromNumber(1e300), Value::FromNumber(-1e300), Value::FromNumber(2147483647),
                        Value::FromNumber(1.5), Value::FromNumber(std::strtod("nan", nullptr)), Value::FromString("x"), Value::Array(), Value::Object()};
  const auto Try = [&Ctx](const Value& Broken) {
    std::optional<CareerData> C = CareerRules::Repair(Broken);
    if (!C) return;
    SW_TRUE(CareerRules::IsValid(*C));
    SW_TRUE(Transfers::LineupValid(*C));
    SW_EQ(C->Market.size(), Transfers::MarketSize);
    for (const PlayerData& P : C->Market) SW_TRUE(P.Id > 0 && Transfers::ValueOf(P) >= 20);
    PlaySeason(*C, 1, 0);
    CareerRules::EndSeason(*C);
    SW_TRUE(CareerRules::IsValid(*C));
  };
  for (const Value& Bad : Junk) {
    for (const std::string& Key : Good.Keys()) {
      Value Broken = Good;
      Broken.Set(Key, Bad);
      Ctx.Row = Key;
      Try(Broken);
    }
    for (const char* List : {"squad", "market"}) {
      for (const std::string& Key : Good.Get(List)->Items()[0].Keys()) {
        Value Broken = Good;
        Broken.Get(List)->Items()[1].Set(Key, Bad);
        Ctx.Row = std::string(List) + "." + Key;
        Try(Broken);
      }
    }
    for (const std::string& Key : Good.Get("divisions")->Items()[0].Get("fixtures")->Items()[0].Keys()) {
      Value Broken = Good;
      Broken.Get("divisions")->Items()[1].Get("fixtures")->Items()[2].Set(Key, Bad);
      Ctx.Row = "fixture." + Key;
      Try(Broken);
    }
  }
  Ctx.Row.clear();
}

SW_TEST("Career", "plays a league game on the engine, the same for the same seed") {
  const MatchScore A = CareerRules::PlaySimMatch(*Clubs::ById("ASH"), *Clubs::ById("LNH"), 77);
  const MatchScore B = CareerRules::PlaySimMatch(*Clubs::ById("ASH"), *Clubs::ById("LNH"), 77);
  SW_EQ(A.HomeGoals, B.HomeGoals);
  SW_EQ(A.AwayGoals, B.AwayGoals);
  SW_TRUE(A.HomeGoals <= 12);
}

SW_TEST("Golden", "career") {
  const Value* Fixture = LoadFixture(Ctx, "career.json");
  SW_REQUIRE(Fixture != nullptr);
  int Rounds = 0;
  for (const Value& Season : Fixture->Get("seasons")->Items()) {
    const uint32_t Seed = static_cast<uint32_t>(*Season.Get("seed")->Number());
    const std::string Path = "seed " + std::to_string(Seed);
    CareerData C = CareerRules::Create(Seed);
    ExpectSame(Ctx, ToValue(C), *Season.Get("start"), Path + ".start");
    for (int Round = 0; Round < CareerRules::Rounds; Round++, Rounds++) {
      const FixtureData* User = CareerRules::UserFixture(C);
      SW_REQUIRE(User != nullptr);
      Value Out = Value::Object().Set("round", Value::FromNumber(Round)).Set("user", ToValue(*User));
      Value Deals = Value::Array(), Results = Value::Array(), Tables = Value::Array(), Market = Value::Array(), Starters = Value::Array();
      const auto AddDeal = [&Deals](const TransferOutcome& Deal) {
        Deals.Add(Value::Object().Set("result", Value::FromString(ToString(Deal.Result))).Set("coins", Value::FromNumber(Deal.Coins)));
      };
      if (Round == 3 || Round == 8) AddDeal(Transfers::Buy(C, C.Market[0].Id, 1000000));
      if (Round == 5) {
        int LastOnBench = 0;
        for (const PlayerData& P : C.Squad)
          if (!Transfers::IsStarter(C, P.Id)) LastOnBench = P.Id;
        AddDeal(Transfers::Sell(C, LastOnBench, 0));
      }
      CareerRules::RecordUser(C, (Round * 3) % 4, (Round * 5) % 3);
      const RoundReport Done = CareerRules::FinishRound(C);
      Transfers::EnsureMarket(C);
      for (const FixtureData& F : Done.Results) Results.Add(ToValue(F));
      for (const DivisionData& D : C.Divisions) {
        Value Rows = Value::Array();
        for (const Standing& S : CareerRules::Table(D)) Rows.Add(ToValue(S));
        Tables.Add(std::move(Rows));
      }
      for (const PlayerData& P : C.Market) Market.Add(ToValue(P));
      for (const int Id : C.Starters) Starters.Add(Value::FromNumber(Id));
      Out.Set("transfers", std::move(Deals))
          .Set("results", std::move(Results))
          .Set("seasonOver", Value::FromBool(Done.bSeasonOver))
          .Set("tables", std::move(Tables))
          .Set("market", std::move(Market))
          .Set("starters", std::move(Starters));
      ExpectSame(Ctx, Out, Season.Get("rounds")->Items()[static_cast<size_t>(Round)], Path + ".round " + std::to_string(Round));
    }
    const std::optional<SeasonSummary> Summary = CareerRules::EndSeason(C);
    SW_REQUIRE(Summary.has_value());
    ExpectSame(Ctx, ToValue(*Summary), *Season.Get("summary"), Path + ".summary");
    ExpectSame(Ctx, ToValue(C), *Season.Get("end"), Path + ".end");
  }
  SW_EQ(Rounds, 28);
}

}  // namespace Swerve::CareerTests
