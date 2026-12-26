#include <algorithm>
#include <set>

#include "SwerveCoreTests/CareerTestUtil.h"

namespace Swerve::TransferTests {

SW_TEST("Transfers", "starts with a 16-player squad and a valid eleven") {
  CareerData C = CareerRules::Create(5);
  SW_EQ(C.Squad.size(), 16);
  SW_EQ(Transfers::ByPosition(C.Squad, 0).size(), 2);
  SW_TRUE(Transfers::LineupValid(C));
  std::vector<int> Positions;
  for (const PlayerData* P : Transfers::Lineup(C)) {
    SW_REQUIRE(P != nullptr);
    Positions.push_back(P->Position);
  }
  SW_EQ(Positions, std::vector<int>{0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3});
  SW_TRUE(Transfers::TeamOverall(C) >= 72);
  SW_TRUE(Transfers::TeamOverall(C) <= 80);
  SW_EQ(C.Market.size(), Transfers::MarketSize);
  std::set<int> Ids;
  for (const PlayerData& P : C.Squad) Ids.insert(P.Id);
  for (const PlayerData& P : C.Market) Ids.insert(P.Id);
  SW_EQ(Ids.size(), 28);
}

SW_TEST("Transfers", "lets you rename your players and the ones on the market") {
  CareerData C = CareerRules::Create(5);
  const int Mine = C.Squad[3].Id, Theirs = C.Market[2].Id;
  SW_TRUE(Transfers::Rename(C, Mine, "  Captain\n Fantastic ") == RenameResult::Ok);
  SW_EQ(Transfers::Find(C.Squad, Mine)->Name, "Captain Fantastic");
  SW_TRUE(Transfers::Rename(C, Theirs, "New Star") == RenameResult::Ok);
  SW_TRUE(Transfers::Buy(C, Theirs, 1000000).Result == TransferResult::Ok);
  SW_EQ(Transfers::Find(C.Squad, Theirs)->Name, "New Star");
}

SW_TEST("Transfers", "refuses an empty name, a name in use and a player who is gone") {
  CareerData C = CareerRules::Create(5);
  const int Id = C.Squad[0].Id;
  const std::string Before = C.Squad[0].Name, Other = C.Squad[1].Name;
  const auto Upper = [](std::string S) {
    for (char& L : S)
      if (L >= 'a' && L <= 'z') L = static_cast<char>(L - ('a' - 'A'));
    return S;
  };
  SW_TRUE(Transfers::Rename(C, Id, "   ") == RenameResult::NoName);
  SW_TRUE(Transfers::Rename(C, Id, "") == RenameResult::NoName);
  SW_TRUE(Transfers::Rename(C, Id, Other) == RenameResult::NameTaken);
  SW_TRUE(Transfers::Rename(C, Id, " " + Upper(Other) + " ") == RenameResult::NameTaken);
  SW_TRUE(Transfers::Rename(C, Id, C.Market[0].Name) == RenameResult::NameTaken);
  SW_TRUE(Transfers::Rename(C, 99999, "Nobody") == RenameResult::NotFound);
  SW_EQ(C.Squad[0].Name, Before);
  SW_TRUE(Transfers::Rename(C, Id, Upper(Before)) == RenameResult::Ok);
}

SW_TEST("Transfers", "keeps a new name through saving, and at most 24 characters of it") {
  CareerData C = CareerRules::Create(5);
  const int Id = C.Squad[0].Id;
  SW_TRUE(Transfers::Rename(C, Id, "ABCDEFGHIJKLMNOPQRSTUVWXYZ") == RenameResult::Ok);
  const std::optional<CareerData> Loaded = CareerRules::Repair(ToValue(C));
  SW_REQUIRE(Loaded.has_value());
  SW_EQ(Transfers::Find(Loaded->Squad, Id)->Name, "ABCDEFGHIJKLMNOPQRSTUVWX");
}

SW_TEST("Transfers", "values players steeply by rating and favours youth") {
  SW_EQ(Transfers::ValueOf(MakePlayer(60, 26)), 150);
  SW_TRUE(Transfers::ValueOf(MakePlayer(90, 26)) >= 2500);
  SW_TRUE(Transfers::ValueOf(MakePlayer(90, 26)) <= 2700);
  SW_TRUE(Transfers::ValueOf(MakePlayer(75, 20)) > Transfers::ValueOf(MakePlayer(75, 33)));
  SW_TRUE(Transfers::SellPrice(MakePlayer(90, 26)) < Transfers::ValueOf(MakePlayer(90, 26)));
}

SW_TEST("Transfers", "charges for a signing and starts a stronger one") {
  CareerData C = CareerRules::Create(6);
  PlayerData& Star = *std::max_element(C.Market.begin(), C.Market.end(), [](const PlayerData& A, const PlayerData& B) { return A.Overall < B.Overall; });
  Star.Overall = 94;
  const int Id = Star.Id, Price = Transfers::ValueOf(Star);
  const TransferOutcome Poor = Transfers::Buy(C, Id, Price - 1);
  SW_TRUE(Poor.Result == TransferResult::NoMoney);
  SW_EQ(Poor.Coins, Price - 1);
  const TransferOutcome Done = Transfers::Buy(C, Id, Price + 50);
  SW_TRUE(Done.Result == TransferResult::Ok);
  SW_EQ(Done.Coins, 50);
  SW_TRUE(Transfers::Find(C.Squad, Id) != nullptr);
  SW_TRUE(Transfers::Find(C.Market, Id) == nullptr);
  SW_TRUE(Transfers::IsStarter(C, Id));
  SW_TRUE(Transfers::LineupValid(C));
}

SW_TEST("Transfers", "caps the squad at 18") {
  CareerData C = CareerRules::Create(7);
  int Coins = 1000000, Bought = 0;
  const std::vector<PlayerData> Offered = C.Market;
  for (const PlayerData& P : Offered) {
    const TransferOutcome R = Transfers::Buy(C, P.Id, Coins);
    Coins = R.Coins;
    if (R.Result == TransferResult::Ok) Bought++;
  }
  SW_EQ(Bought, 2);
  SW_TRUE(Transfers::Buy(C, C.Market[0].Id, Coins).Result == TransferResult::SquadFull);
}

SW_TEST("Transfers", "keeps enough players for a 4-4-2 when selling") {
  CareerData C = CareerRules::Create(8);
  const auto IdAt = [&C](int Position, size_t Index) { return Transfers::ByPosition(C.Squad, Position)[Index]->Id; };
  const PlayerData Keeper2 = *Transfers::ByPosition(C.Squad, 0)[1];
  const TransferOutcome Sold = Transfers::Sell(C, Keeper2.Id, 0);
  SW_TRUE(Sold.Result == TransferResult::Ok);
  SW_EQ(Sold.Coins, Transfers::SellPrice(Keeper2));
  SW_TRUE(Transfers::Sell(C, IdAt(0, 0), 0).Result == TransferResult::NeedPosition);
  SW_TRUE(Transfers::Sell(C, IdAt(3, 2), 0).Result == TransferResult::Ok);
  SW_EQ(C.Squad.size(), 14);
  SW_TRUE(Transfers::Sell(C, IdAt(2, 4), 0).Result == TransferResult::TooFewPlayers);
  SW_TRUE(Transfers::LineupValid(C));
}

SW_TEST("Transfers", "brings in the best bench player when a starter is sold") {
  CareerData C = CareerRules::Create(9);
  const int Striker = Transfers::Lineup(C)[9]->Id;
  int Bench = 0;
  for (const PlayerData* P : Transfers::ByPosition(C.Squad, 3))
    if (Bench == 0 && !Transfers::IsStarter(C, P->Id)) Bench = P->Id;
  SW_REQUIRE(Bench > 0);
  SW_TRUE(Transfers::Sell(C, Striker, 0).Result == TransferResult::Ok);
  SW_TRUE(Transfers::IsStarter(C, Bench));
}

SW_TEST("Transfers", "swaps out the weakest starter in that position") {
  CareerData C = CareerRules::Create(10);
  const int BenchMid = Transfers::ByPosition(C.Squad, 2).back()->Id;
  const PlayerData* Weakest = nullptr;
  const auto Eleven = Transfers::Lineup(C);
  for (size_t Slot = 5; Slot < 9; Slot++)
    if (!Weakest || Eleven[Slot]->Overall < Weakest->Overall) Weakest = Eleven[Slot];
  SW_EQ(Transfers::Start(C, BenchMid), true);
  SW_TRUE(!Transfers::IsStarter(C, Weakest->Id));
  SW_EQ(Transfers::Start(C, BenchMid), false);
}

SW_TEST("Transfers", "refreshes the market every three rounds") {
  CareerData C = CareerRules::Create(12);
  const int First = C.Market[0].Id;
  for (int R = 0; R < 2; R++) {
    CareerRules::RecordUser(C, 1, 0);
    CareerRules::FinishRound(C);
  }
  SW_EQ(Transfers::EnsureMarket(C), false);
  CareerRules::RecordUser(C, 1, 0);
  CareerRules::FinishRound(C);
  SW_EQ(Transfers::EnsureMarket(C), true);
  SW_TRUE(C.Market[0].Id != First);
}

SW_TEST("Transfers", "ages players between seasons") {
  CareerData C = CareerRules::Create(14);
  C.Squad[0].Age = 19;
  C.Squad[0].Overall = 70;
  C.Squad[1].Age = 33;
  C.Squad[1].Overall = 80;
  PlaySeason(C, 2, 0);
  CareerRules::EndSeason(C);
  SW_EQ(C.Squad[0].Age, 20);
  SW_TRUE(C.Squad[0].Overall >= 71 && C.Squad[0].Overall <= 73);
  SW_TRUE(C.Squad[1].Overall >= 77 && C.Squad[1].Overall <= 79);
}

SW_TEST("Transfers", "gives old careers a squad when loaded") {
  Value Old = ToValue(CareerRules::Create(15));
  Old.Set("squad", Value::Null()).Set("starters", Value::Null()).Set("market", Value::Null());
  const std::optional<CareerData> C = CareerRules::Repair(Old);
  SW_REQUIRE(C.has_value());
  SW_EQ(C->Squad.size(), 16);
  SW_TRUE(Transfers::LineupValid(*C));
  SW_EQ(C->Market.size(), Transfers::MarketSize);
}

SW_TEST("Transfers", "lets better players win more on the engine") {
  const std::vector<double> Stars(11, Transfers::EngineSkill(92)), Weak(11, Transfers::EngineSkill(58));
  int S = 0, W = 0;
  for (uint32_t Seed = 1; Seed <= 6; Seed++) {
    const MatchScore R = CareerRules::PlaySimMatch(*Clubs::ById("THW"), *Clubs::ById("GRW"), Seed, Stars, Weak);
    S += R.HomeGoals;
    W += R.AwayGoals;
  }
  SW_TRUE(S > W);
}

}  // namespace Swerve::TransferTests
