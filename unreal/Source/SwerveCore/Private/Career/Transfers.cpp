#include "SwerveCore/Config.h"

#include "SwerveCore/Career/Transfers.h"

#include <algorithm>
#include <set>

#include "../ReadValue.h"
#include "SwerveCore/Career/CareerRules.h"
#include "SwerveCore/Career/TeamPacks.h"
#include "SwerveCore/JsMath.h"

namespace Swerve::TransfersDetail {

static constexpr std::array<const char*, 22> Initials{"A.", "B.", "C.", "D.", "E.", "F.", "G.", "H.", "I.", "J.", "K.",
                                                      "L.", "M.", "N.", "O.", "P.", "R.", "S.", "T.", "V.", "Y.", "Z."};
static constexpr std::array<const char*, 28> Front{"Mar", "Kel", "Dor", "Bran", "Ash", "Tor", "Vel",  "Hal",  "Rad", "Sel",  "Fen", "Gar", "Lin", "Mor",
                                                   "Cal", "Den", "Ost", "Pel",  "Ren", "Sut", "Ober", "Quin", "Wes", "Ibar", "Nok", "Tam", "Zor", "Eld"};
static constexpr std::array<const char*, 22> Back{"wick", "ford", "ani",  "ez",  "ov",  "sen", "ley", "ini",  "oya", "aro", "ell",
                                                  "inho", "ski",  "ard",  "ton", "ic",  "berg", "ado", "ek",  "ura", "and", "ois"};

static constexpr int MinOverall = 45, MaxOverall = 95, MinAge = 17, MaxAge = 38;

template <typename List>
static const auto& PickFrom(const List& All, Rng& Random) {
  return All[static_cast<size_t>(Random.Int(0, static_cast<int>(All.size())))];
}

static bool InUse(const CareerData& C, const std::string& Name) {
  const auto bNamed = [&Name](const PlayerData& P) { return P.Name == Name; };
  return std::any_of(C.Squad.begin(), C.Squad.end(), bNamed) || std::any_of(C.Market.begin(), C.Market.end(), bNamed);
}

static std::string NewName(const CareerData& C, Rng& Random) {
  const std::vector<std::string>& Pool = TeamPacks::NamePool();
  if (!Pool.empty()) {
    std::string Pick = Pool[0];
    for (int Tries = 0; Tries < 8; Tries++) {
      Pick = PickFrom(Pool, Random);
      if (!InUse(C, Pick)) break;
    }
    return Pick;
  }
  std::string Name = PickFrom(Initials, Random);
  Name += ' ';
  Name += PickFrom(Front, Random);
  Name += PickFrom(Back, Random);
  return Name;
}

static PlayerData Make(CareerData& C, Rng& Random, int Position, int Overall, int Age, std::string ClubId) {
  PlayerData P;
  P.Id = C.NextPlayerId++;
  P.Name = NewName(C, Random);
  P.Position = Position;
  P.Overall = std::clamp(Overall, MinOverall, MaxOverall);
  P.Age = std::clamp(Age, MinAge, MaxAge);
  P.Club = std::move(ClubId);
  return P;
}

static void RefreshMarket(CareerData& C, Rng& Random) {
  C.Market.clear();
  C.MarketStamp = Transfers::Stamp(C);
  static constexpr std::array<int, Transfers::MarketSize> Mix{0, 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3};
  const bool bTop = C.UserDivision == 0;
  std::vector<std::string> Others;
  for (const DivisionData& D : C.Divisions)
    for (const std::string& Id : D.Clubs)
      if (Id != CareerRules::UserId()) Others.push_back(Id);
  for (const int Position : Mix) {
    // Mostly squad players, with a few stars that need saving up for.
    const double Roll = Random.NextFloat();
    const int Overall = Roll < 0.55   ? Random.Int(bTop ? 66 : 60, bTop ? 78 : 74)
                        : Roll < 0.88 ? Random.Int(bTop ? 76 : 72, bTop ? 86 : 82)
                                      : Random.Int(bTop ? 85 : 80, bTop ? 93 : 88);
    const int Age = Roll < 0.3 ? Random.Int(17, 23) : Random.Int(21, 35);
    const std::string From = PickFrom(Others, Random);
    C.Market.push_back(Make(C, Random, Position, Overall, Age, From));
  }
}

// ------------------------------------------------------------------ loading

/** A rating, age or position from a save: rounded and brought into range. Missing, broken and 0 give the usual value. */
static int Rounded(const Value& Raw, const char* Key, int Usual, int Min, int Max) {
  const double N = ReadDetail::NumberOf(Raw, Key);
  return N < 0 || N > 0 ? ReadDetail::ToCount(JsMath::Round(N), Min, Max) : Usual;
}

/** A whole number above 0 from a save, or 0. */
static int IdFrom(const Value& Raw) {
  const double N = Raw.Number().value_or(0);
  return N > 0 && N <= ReadDetail::MostCounted && JsMath::Floor(N) == N ? static_cast<int>(N) : 0;
}

/** The players in a saved list. One without a usable id gets id 0, and one without a name gets none. */
static std::vector<PlayerData> ReadPlayers(const Value* List) {
  std::vector<PlayerData> Out;
  for (const Value& Item : ReadDetail::ItemsOf(List)) {
    if (!Item.IsObject() && !Item.IsArray()) continue;
    PlayerData P;
    P.Id = IdFrom(ReadDetail::Field(Item, "id"));
    P.Name = ReadDetail::Field(Item, "name").String().value_or("");
    P.Position = Rounded(Item, "position", 0, 0, 3);
    P.Overall = Rounded(Item, "overall", 70, MinOverall, MaxOverall);
    P.Age = Rounded(Item, "age", 25, MinAge, MaxAge);
    P.Club = ReadDetail::Field(Item, "club").String().value_or("");
    Out.push_back(std::move(P));
  }
  return Out;
}

/** How many players in a saved list really say they play in each position. */
static std::array<int, 4> CountPositions(const Value* List) {
  std::array<int, 4> Counts{};
  for (const Value& Item : ReadDetail::ItemsOf(List)) {
    const Value& Raw = ReadDetail::Field(Item, "position");
    if (!Raw.IsNumber() && !Raw.IsString()) continue;
    for (size_t I = 0; I < Counts.size(); I++)
      if (Raw.ToNumber() == static_cast<double>(I)) Counts[I]++;
  }
  return Counts;
}

static void Tidy(CareerData& C, PlayerData& P) {
  if (P.Id <= 0) P.Id = C.NextPlayerId++;
  if (P.Name.empty()) P.Name = "Player " + std::to_string(P.Id);
  if (P.Id >= C.NextPlayerId) C.NextPlayerId = P.Id + 1;
}

}  // namespace Swerve::TransfersDetail

namespace Swerve::Transfers {

int ValueOf(const PlayerData& P) {
  double V = 150 * JsMath::Pow(1.1, P.Overall - 60);
  if (P.Age < 24) V *= 1.25;
  else if (P.Age > 30) V *= 0.7;
  return std::max(20, static_cast<int>(JsMath::Round(V / 10)) * 10);
}

int SellPrice(const PlayerData& P) { return std::max(10, static_cast<int>(JsMath::Round(ValueOf(P) * SellShare / 10)) * 10); }

void NewSquad(CareerData& C, Rng& Random) {
  C.Squad.clear();
  if (const auto FromFile = TeamPacks::UsableSquad()) {
    for (const SquadPlayer& S : *FromFile) {
      PlayerData P = TransfersDetail::Make(C, Random, S.Position, S.Overall, S.Age, CareerRules::UserId());
      P.Name = S.Name;
      C.Squad.push_back(std::move(P));
    }
    PickBestXI(C);
    return;
  }
  static constexpr std::array<int, 4> Counts{2, 5, 5, 4};
  for (int Position = 0; Position < 4; Position++) {
    for (int I = 0; I < Counts[static_cast<size_t>(Position)]; I++) {
      const bool bStarter = I < Needed[static_cast<size_t>(Position)];
      const int Overall = bStarter ? Random.Int(72, 81) : Random.Int(62, 71);
      const int Age = Random.Int(19, 33);
      C.Squad.push_back(TransfersDetail::Make(C, Random, Position, Overall, Age, CareerRules::UserId()));
    }
  }
  PickBestXI(C);
}

void PickBestXI(CareerData& C) {
  C.Starters.clear();
  for (int Position = 0; Position < 4; Position++) {
    const std::vector<const PlayerData*> Group = ByPosition(C.Squad, Position);
    const size_t Count = std::min(Group.size(), static_cast<size_t>(Needed[static_cast<size_t>(Position)]));
    for (size_t I = 0; I < Count; I++) C.Starters.push_back(Group[I]->Id);
  }
}

std::vector<const PlayerData*> ByPosition(const std::vector<PlayerData>& Players, int Position) {
  std::vector<const PlayerData*> Out;
  for (const PlayerData& P : Players)
    if (P.Position == Position) Out.push_back(&P);
  std::stable_sort(Out.begin(), Out.end(),
                   [](const PlayerData* A, const PlayerData* B) { return A->Overall != B->Overall ? A->Overall > B->Overall : A->Id < B->Id; });
  return Out;
}

const PlayerData* Find(const std::vector<PlayerData>& List, int Id) {
  for (const PlayerData& P : List)
    if (P.Id == Id) return &P;
  return nullptr;
}

bool IsStarter(const CareerData& C, int Id) { return std::find(C.Starters.begin(), C.Starters.end(), Id) != C.Starters.end(); }

bool LineupValid(const CareerData& C) {
  if (C.Starters.size() != static_cast<size_t>(LineupSize)) return false;
  std::array<int, 4> Counts{};
  std::set<int> Seen;
  for (const int Id : C.Starters) {
    const PlayerData* P = Find(C.Squad, Id);
    if (!P || !Seen.insert(Id).second) return false;
    Counts[static_cast<size_t>(P->Position)]++;
  }
  return Counts == Needed;
}

std::array<const PlayerData*, LineupSize> Lineup(CareerData& C) {
  if (!LineupValid(C)) PickBestXI(C);
  std::vector<const PlayerData*> Order;
  for (const int Id : C.Starters)
    if (const PlayerData* P = Find(C.Squad, Id)) Order.push_back(P);
  std::stable_sort(Order.begin(), Order.end(),
                   [](const PlayerData* A, const PlayerData* B) { return A->Position != B->Position ? A->Position < B->Position : A->Overall > B->Overall; });
  std::array<const PlayerData*, LineupSize> Slots{};
  std::copy_n(Order.begin(), std::min(Order.size(), Slots.size()), Slots.begin());
  return Slots;
}

std::vector<double> Skills(CareerData& C) {
  std::vector<double> Out;
  for (const PlayerData* P : Lineup(C)) Out.push_back(P ? EngineSkill(P->Overall) : 0.6);
  return Out;
}

int TeamOverall(CareerData& C) {
  int Sum = 0, Count = 0;
  for (const PlayerData* P : Lineup(C)) {
    if (!P) continue;
    Sum += P->Overall;
    Count++;
  }
  return Count == 0 ? 0 : static_cast<int>(JsMath::Round(static_cast<double>(Sum) / Count));
}

bool Start(CareerData& C, int BenchId) {
  if (!LineupValid(C)) PickBestXI(C);
  const PlayerData* P = Find(C.Squad, BenchId);
  if (!P || IsStarter(C, BenchId)) return false;
  const PlayerData* Weakest = nullptr;
  for (const int Id : C.Starters) {
    const PlayerData* S = Find(C.Squad, Id);
    if (S && S->Position == P->Position && (!Weakest || S->Overall < Weakest->Overall)) Weakest = S;
  }
  if (!Weakest) return false;
  *std::find(C.Starters.begin(), C.Starters.end(), Weakest->Id) = BenchId;
  return true;
}

TransferOutcome Buy(CareerData& C, int Id, int Coins) {
  const PlayerData* Offered = Find(C.Market, Id);
  if (!Offered) return {TransferResult::NotFound, Coins};
  if (C.Squad.size() >= static_cast<size_t>(MaxSquad)) return {TransferResult::SquadFull, Coins};
  const int Price = ValueOf(*Offered);
  if (Coins < Price) return {TransferResult::NoMoney, Coins};
  PlayerData P = *Offered;
  P.Club = CareerRules::UserId();
  C.Market.erase(C.Market.begin() + (Offered - C.Market.data()));
  C.Squad.push_back(P);
  // A signing better than a starter in the same position walks straight into the team.
  if (!LineupValid(C)) {
    PickBestXI(C);
  } else {
    const bool bBetter = std::any_of(C.Starters.begin(), C.Starters.end(), [&](int StarterId) {
      const PlayerData* S = Find(C.Squad, StarterId);
      return S && S->Position == P.Position && S->Overall < P.Overall;
    });
    if (bBetter) Start(C, P.Id);
  }
  return {TransferResult::Ok, Coins - Price};
}

RenameResult Rename(CareerData& C, int Id, std::string_view Raw) {
  const auto Same = [](std::string_view A, std::string_view B) {
    const auto Lower = [](char Letter) { return Letter >= 'A' && Letter <= 'Z' ? static_cast<char>(Letter + ('a' - 'A')) : Letter; };
    return std::equal(A.begin(), A.end(), B.begin(), B.end(), [&](char X, char Y) { return Lower(X) == Lower(Y); });
  };
  PlayerData* Found = nullptr;
  for (std::vector<PlayerData>* List : {&C.Squad, &C.Market})
    for (PlayerData& P : *List)
      if (!Found && P.Id == Id) Found = &P;
  if (!Found) return RenameResult::NotFound;
  const std::optional<std::string> Name = TeamPacks::Name(Raw);
  if (!Name) return RenameResult::NoName;
  for (const std::vector<PlayerData>* List : {&C.Squad, &C.Market})
    for (const PlayerData& P : *List)
      if (&P != Found && Same(P.Name, *Name)) return RenameResult::NameTaken;
  Found->Name = *Name;
  return RenameResult::Ok;
}

TransferResult CanSell(const CareerData& C, int Id) {
  const PlayerData* P = Find(C.Squad, Id);
  if (!P) return TransferResult::NotFound;
  if (C.Squad.size() <= static_cast<size_t>(MinSquad)) return TransferResult::TooFewPlayers;
  if (ByPosition(C.Squad, P->Position).size() <= static_cast<size_t>(Needed[static_cast<size_t>(P->Position)])) return TransferResult::NeedPosition;
  return TransferResult::Ok;
}

TransferOutcome Sell(CareerData& C, int Id, int Coins) {
  const TransferResult Why = CanSell(C, Id);
  if (Why != TransferResult::Ok) return {Why, Coins};
  const PlayerData* Leaving = Find(C.Squad, Id);
  const PlayerData P = *Leaving;
  C.Squad.erase(C.Squad.begin() + (Leaving - C.Squad.data()));
  const auto Slot = std::find(C.Starters.begin(), C.Starters.end(), Id);
  if (Slot != C.Starters.end()) {
    const std::vector<const PlayerData*> Group = ByPosition(C.Squad, P.Position);
    const auto Sub = std::find_if(Group.begin(), Group.end(), [&C](const PlayerData* Q) { return !IsStarter(C, Q->Id); });
    if (Sub != Group.end()) *Slot = (*Sub)->Id;
    else PickBestXI(C);
  }
  return {TransferResult::Ok, Coins + SellPrice(P)};
}

bool EnsureMarket(CareerData& C) {
  if (!C.Market.empty() && C.MarketStamp == Stamp(C)) return false;
  Rng Random(JsMath::Imul(static_cast<uint32_t>(Stamp(C)), 2246822519u) + C.Seed);
  TransfersDetail::RefreshMarket(C, Random);
  return true;
}

void AgeSquad(CareerData& C, Rng& Random) {
  for (PlayerData& P : C.Squad) {
    P.Age++;
    const int Change = P.Age < 24 ? Random.Int(1, 4) : P.Age <= 30 ? Random.Int(-1, 2) : -Random.Int(1, 4);
    P.Overall = std::clamp(P.Overall + Change, TransfersDetail::MinOverall, TransfersDetail::MaxOverall);
  }
  if (!LineupValid(C)) PickBestXI(C);
}

void Repair(CareerData& C, const Value& Raw) {
  using namespace TransfersDetail;
  C.NextPlayerId = ReadDetail::ToCount(ReadDetail::NumberOf(Raw, "nextPlayerId"), 1, ReadDetail::MostCounted);
  C.Squad = ReadPlayers(Raw.Get("squad"));
  C.Market = ReadPlayers(Raw.Get("market"));
  const double SavedStamp = ReadDetail::Field(Raw, "marketStamp").Number().value_or(-1);
  // Any other stamp only means the market is replaced below.
  C.MarketStamp = SavedStamp == Stamp(C) ? Stamp(C) : -1;
  C.Starters.clear();
  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("starters")))
    if (Item.IsNumber()) C.Starters.push_back(IdFrom(Item));

  const std::array<int, 4> Counts = CountPositions(Raw.Get("squad"));
  bool bShort = C.Squad.size() < static_cast<size_t>(MinSquad);
  for (size_t I = 0; I < Counts.size(); I++) bShort = bShort || Counts[I] < Needed[I];
  if (bShort) {
    Rng Random(JsMath::Imul(C.Seed, 7919u) + 17u);
    NewSquad(C, Random);
    C.Market.clear();
  }
  std::set<int> Ids;
  for (PlayerData& P : C.Squad) {
    if (Ids.count(P.Id) > 0) P.Id = 0;
    Tidy(C, P);
    Ids.insert(P.Id);
  }
  for (const PlayerData& P : C.Market)
    if (P.Id >= C.NextPlayerId) C.NextPlayerId = P.Id + 1;
  std::erase_if(C.Market, [&Ids](const PlayerData& P) { return Ids.count(P.Id) > 0; });
  for (PlayerData& P : C.Market) Tidy(C, P);
  if (!LineupValid(C)) PickBestXI(C);
  EnsureMarket(C);
}

}  // namespace Swerve::Transfers
