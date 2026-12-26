#include "SwerveCore/Config.h"

#include "SwerveCore/Career/CareerRules.h"

#include <algorithm>
#include <array>
#include <set>

#include "../ReadValue.h"
#include "SwerveCore/Career/Transfers.h"
#include "SwerveCore/JsMath.h"
#include "SwerveCore/Match/MatchSim.h"

namespace Swerve::CareerRulesDetail {

static constexpr std::array<int, 8> PositionCoins{400, 250, 180, 140, 110, 90, 70, 50};

static uint32_t SeedFor(const CareerData& C, int Salt) {
  using JsMath::Imul;
  const uint32_t S = Imul(C.Seed, 2654435761u) + Imul(static_cast<uint32_t>(C.Season), 40503u) + Imul(static_cast<uint32_t>(Salt), 9176u) +
                     Imul(static_cast<uint32_t>(C.Round), 131u);
  return S == 0 ? 1 : S;
}

static bool Contains(const std::vector<std::string>& List, std::string_view Id) { return std::find(List.begin(), List.end(), Id) != List.end(); }

/** A goal count drawn around an average. */
static int Poisson(double Average, Rng& Random) {
  const double Limit = JsMath::Exp(-Average);
  double P = 1;
  int K = 0;
  do {
    K++;
    P *= Random.NextFloat();
  } while (P > Limit && K < 12);
  return K - 1;
}

static double AverageGoals(double Attack, double Defence) {
  return JsMath::Max(0.15, JsMath::Min(3.5, 0.72 * JsMath::Exp(2.4 * (Attack - Defence))));
}

static bool ReadDivision(const Value& Raw, DivisionData& Out) {
  const Value* ClubIds = Raw.Get("clubs");
  const Value* Fixtures = Raw.Get("fixtures");
  if (!ClubIds || !ClubIds->IsArray() || !Fixtures || !Fixtures->IsArray()) return false;
  for (const Value& Item : ClubIds->Items()) Out.Clubs.push_back(Item.String().value_or(""));
  for (const Value& Item : Fixtures->Items()) {
    const double Round = ReadDetail::NumberOf(Item, "round");
    const double HomeGoals = ReadDetail::NumberOf(Item, "homeGoals"), AwayGoals = ReadDetail::NumberOf(Item, "awayGoals");
    if (!(Round >= 0) || !(HomeGoals >= 0) || !(AwayGoals >= 0)) return false;
    FixtureData F;
    F.Round = ReadDetail::ToCount(Round, 0, ReadDetail::MostMultiplied);
    F.Home = ReadDetail::Field(Item, "home").String().value_or("");
    F.Away = ReadDetail::Field(Item, "away").String().value_or("");
    F.bPlayed = ReadDetail::Field(Item, "played").Bool().value_or(false);
    F.HomeGoals = ReadDetail::ToCount(HomeGoals, 0, ReadDetail::MostMultiplied);
    F.AwayGoals = ReadDetail::ToCount(AwayGoals, 0, ReadDetail::MostMultiplied);
    Out.Fixtures.push_back(std::move(F));
  }
  return true;
}

static SeasonRecord ReadRecord(const Value& Raw) {
  const auto Count = [&Raw](const char* Key) { return ReadDetail::ToCount(ReadDetail::NumberOf(Raw, Key), 0, ReadDetail::MostMultiplied); };
  return {Count("season"), Count("division"), Count("position"), Count("points"),   Count("won"),
          Count("drawn"),  Count("lost"),     Count("goalsFor"), Count("goalsAgainst")};
}

}  // namespace Swerve::CareerRulesDetail

namespace Swerve::CareerRules {

MatchScore PlaySimMatch(const Club& Home, const Club& Away, uint32_t Seed, const std::optional<std::vector<double>>& HomeSkills,
                        const std::optional<std::vector<double>>& AwaySkills) {
  // Named here, not assigned after: the default clubs come from the shared list, which a team file may be changing
  // while this match plays on another thread.
  MatchConfig Config{.Home = Home, .Away = Away};
  Config.bUserControlled = false;
  Config.bHoldPauses = false;
  Config.bSwipeSetPieces = false;
  Config.HomeSkills = HomeSkills;
  Config.AwaySkills = AwaySkills;
  MatchSim Sim(std::move(Config), Seed);
  for (int I = 0; I < 60 * 60 * 12 && Sim.Phase != MatchPhase::FullTime; I++) Sim.Step();
  return {Sim.Score[0], Sim.Score[1]};
}

const std::string& UserId() { return Clubs::Home().Id; }

const char* DivisionName(int Division) { return Division == 0 ? "DIVISION ONE" : "DIVISION TWO"; }

CareerData Create(uint32_t Seed) {
  CareerData C;
  C.Seed = Seed == 0 ? 1 : Seed;
  for (int D = 0; D < 2; D++) {
    DivisionData Div;
    Div.Clubs = Clubs::StartingDivision(D);
    Rng Random(CareerRulesDetail::SeedFor(C, D));
    Div.Fixtures = Schedule(Div.Clubs, Random);
    C.Divisions.push_back(std::move(Div));
  }
  Rng Random(CareerRulesDetail::SeedFor(C, 3));
  Transfers::NewSquad(C, Random);
  Transfers::EnsureMarket(C);
  return C;
}

std::vector<FixtureData> Schedule(const std::vector<std::string>& ClubIds, Rng& Random) {
  const int N = static_cast<int>(ClubIds.size());
  if (N < 2 || N % 2 != 0) return {};
  std::vector<std::string> Order = ClubIds;
  const auto At = [&Order](int I) -> std::string& { return Order[static_cast<size_t>(I)]; };
  for (int I = N - 1; I > 0; I--) std::swap(At(I), At(Random.Int(0, I + 1)));
  std::vector<FixtureData> All;
  const int Half = N - 1;
  for (int R = 0; R < Half; R++) {
    for (int I = 0; I < N / 2; I++) {
      const std::string& A = At(I);
      const std::string& B = At(N - 1 - I);
      const bool bSwap = I == 0 ? R % 2 == 1 : I % 2 == 1;
      All.push_back({R, bSwap ? B : A, bSwap ? A : B, false, 0, 0});
    }
    // The first club stays put and the last one moves in behind it.
    std::rotate(Order.begin() + 1, Order.end() - 1, Order.end());
  }
  const size_t FirstHalf = All.size();
  for (size_t I = 0; I < FirstHalf; I++) {
    const FixtureData F = All[I];
    All.push_back({F.Round + Half, F.Away, F.Home, false, 0, 0});
  }
  return All;
}

std::vector<Standing> Table(const DivisionData& Div) {
  std::vector<Standing> Rows;
  for (const std::string& Id : Div.Clubs) Rows.push_back({Id});
  const auto RowOf = [&Rows](std::string_view Id) -> Standing* {
    for (Standing& S : Rows)
      if (S.Id == Id) return &S;
    return nullptr;
  };
  for (const FixtureData& F : Div.Fixtures) {
    Standing* H = RowOf(F.Home);
    Standing* A = RowOf(F.Away);
    if (!F.bPlayed || !H || !A) continue;
    H->Played++;
    A->Played++;
    H->GoalsFor += F.HomeGoals;
    H->GoalsAgainst += F.AwayGoals;
    A->GoalsFor += F.AwayGoals;
    A->GoalsAgainst += F.HomeGoals;
    if (F.HomeGoals > F.AwayGoals) {
      H->Won++;
      A->Lost++;
    } else if (F.HomeGoals < F.AwayGoals) {
      A->Won++;
      H->Lost++;
    } else {
      H->Drawn++;
      A->Drawn++;
    }
  }
  std::stable_sort(Rows.begin(), Rows.end(), [](const Standing& X, const Standing& Y) {
    if (Points(X) != Points(Y)) return Points(X) > Points(Y);
    if (GoalDifference(X) != GoalDifference(Y)) return GoalDifference(X) > GoalDifference(Y);
    if (X.GoalsFor != Y.GoalsFor) return X.GoalsFor > Y.GoalsFor;
    return X.Id < Y.Id;
  });
  return Rows;
}

int PositionOf(const DivisionData& Div, std::string_view Id) {
  const std::vector<Standing> Rows = Table(Div);
  for (size_t I = 0; I < Rows.size(); I++)
    if (Rows[I].Id == Id) return static_cast<int>(I) + 1;
  return 0;
}

DivisionData& UserDivision(CareerData& C) { return C.Divisions[static_cast<size_t>(C.UserDivision)]; }
const DivisionData& UserDivision(const CareerData& C) { return C.Divisions[static_cast<size_t>(C.UserDivision)]; }

FixtureData* UserFixture(CareerData& C) {
  if (SeasonOver(C)) return nullptr;
  for (FixtureData& F : UserDivision(C).Fixtures)
    if (F.Round == C.Round && Involves(F, UserId())) return &F;
  return nullptr;
}

std::vector<FixtureData*> RoundFixtures(DivisionData& Div, int Round) {
  std::vector<FixtureData*> Out;
  for (FixtureData& F : Div.Fixtures)
    if (F.Round == Round) Out.push_back(&F);
  return Out;
}

std::vector<SimJob> PlanRound(CareerData& C, bool bIncludeUser) {
  std::vector<SimJob> Jobs;
  if (SeasonOver(C)) return Jobs;
  const std::string& User = UserId();
  int K = 0;
  for (FixtureData* F : RoundFixtures(UserDivision(C), C.Round)) {
    K++;
    if (F->bPlayed || (!bIncludeUser && Involves(*F, User))) continue;
    SimJob Job;
    Job.Fixture = F;
    Job.Home = *Clubs::ById(F->Home);
    Job.Away = *Clubs::ById(F->Away);
    Job.Seed = CareerRulesDetail::SeedFor(C, 100 + K);
    if (F->Home == User) Job.HomeSkills = Transfers::Skills(C);
    if (F->Away == User) Job.AwaySkills = Transfers::Skills(C);
    Jobs.push_back(std::move(Job));
  }
  return Jobs;
}

void RecordUser(CareerData& C, int GoalsFor, int GoalsAgainst) {
  FixtureData* F = UserFixture(C);
  if (!F || F->bPlayed) return;
  const bool bHome = F->Home == UserId();
  Record(*F, bHome ? GoalsFor : GoalsAgainst, bHome ? GoalsAgainst : GoalsFor);
}

void Record(FixtureData& F, int HomeGoals, int AwayGoals) {
  F.bPlayed = true;
  F.HomeGoals = std::max(0, HomeGoals);
  F.AwayGoals = std::max(0, AwayGoals);
}

RoundReport FinishRound(CareerData& C, ClubPositions PositionsBefore) {
  RoundReport Report;
  Report.Round = C.Round;
  Report.PositionsBefore = std::move(PositionsBefore);
  if (SeasonOver(C)) {
    Report.bSeasonOver = true;
    return Report;
  }
  Rng Random(CareerRulesDetail::SeedFor(C, 7));
  for (DivisionData& Div : C.Divisions) {
    for (FixtureData* F : RoundFixtures(Div, C.Round)) {
      if (!F->bPlayed) {
        const MatchScore R = QuickResult(Clubs::ById(F->Home), Clubs::ById(F->Away), Random);
        Record(*F, R.HomeGoals, R.AwayGoals);
      }
      if (&Div == &UserDivision(C)) Report.Results.push_back(*F);
    }
  }
  C.Round++;
  Report.bSeasonOver = SeasonOver(C);
  return Report;
}

ClubPositions Positions(const CareerData& C) {
  ClubPositions Out;
  int Position = 0;
  for (const Standing& S : Table(UserDivision(C))) Out[S.Id] = ++Position;
  return Out;
}

MatchScore QuickResult(const Club* Home, const Club* Away, Rng& Random) {
  using namespace CareerRulesDetail;
  const double Rh = Home ? Home->Rating : 0.75, Ra = Away ? Away->Rating : 0.75;
  MatchScore Out;
  Out.HomeGoals = Poisson(AverageGoals(Rh, Ra) + 0.08, Random);
  Out.AwayGoals = Poisson(AverageGoals(Ra, Rh), Random);
  return Out;
}

int SeasonCoins(int Position, int Division) {
  using CareerRulesDetail::PositionCoins;
  if (Position < 1 || Position > static_cast<int>(PositionCoins.size())) return 0;
  return static_cast<int>(JsMath::Round(PositionCoins[static_cast<size_t>(Position - 1)] * (Division == 0 ? TopDivisionBonus : 1)));
}

std::optional<SeasonSummary> EndSeason(CareerData& C) {
  using CareerRulesDetail::Contains;
  if (!SeasonOver(C)) return std::nullopt;
  const std::string& User = UserId();
  const std::vector<Standing> Top = Table(C.Divisions[0]);
  const std::vector<Standing> Bottom = Table(C.Divisions[1]);
  SeasonSummary S;
  S.Season = C.Season;
  S.Division = C.UserDivision;
  S.Position = PositionOf(UserDivision(C), User);
  S.FinalTable = C.UserDivision == 0 ? Top : Bottom;
  S.bChampions = S.Position == 1;
  S.bPromoted = C.UserDivision == 1 && S.Position >= 1 && S.Position <= PromotionPlaces;
  S.bRelegated = C.UserDivision == 0 && S.Position > Clubs::DivisionSize - PromotionPlaces;
  S.Coins = SeasonCoins(S.Position, C.UserDivision);
  if (S.Position >= 1) {
    const Standing& Me = S.FinalTable[static_cast<size_t>(S.Position - 1)];
    C.History.push_back({C.Season, C.UserDivision, S.Position, Points(Me), Me.Won, Me.Drawn, Me.Lost, Me.GoalsFor, Me.GoalsAgainst});
  }
  if (S.bChampions && C.UserDivision == 0) C.Titles++;
  if (S.bPromoted) C.Promotions++;
  for (size_t I = 0; I < static_cast<size_t>(PromotionPlaces); I++) {
    S.Up.push_back(Bottom[I].Id);
    S.Down.push_back(Top[Top.size() - 1 - I].Id);
  }
  std::vector<DivisionData> Next(2);
  for (const Standing& Row : Top)
    if (!Contains(S.Down, Row.Id)) Next[0].Clubs.push_back(Row.Id);
  Next[0].Clubs.insert(Next[0].Clubs.end(), S.Up.begin(), S.Up.end());
  Next[1].Clubs = S.Down;
  for (const Standing& Row : Bottom)
    if (!Contains(S.Up, Row.Id)) Next[1].Clubs.push_back(Row.Id);
  C.Season++;
  C.Round = 0;
  C.Divisions = std::move(Next);
  for (int D = 0; D < 2; D++) {
    DivisionData& Div = C.Divisions[static_cast<size_t>(D)];
    Rng Random(CareerRulesDetail::SeedFor(C, D));
    Div.Fixtures = Schedule(Div.Clubs, Random);
  }
  C.UserDivision = Contains(C.Divisions[0].Clubs, User) ? 0 : 1;
  Rng Random(CareerRulesDetail::SeedFor(C, 5));
  Transfers::AgeSquad(C, Random);
  Transfers::EnsureMarket(C);
  return S;
}

bool IsValid(const CareerData& C) {
  using CareerRulesDetail::Contains;
  if (C.Divisions.size() != 2) return false;
  if (C.Season < 1 || C.Round < 0 || C.Round > Rounds || (C.UserDivision != 0 && C.UserDivision != 1)) return false;
  std::set<std::string_view> Seen;
  for (const DivisionData& Div : C.Divisions) {
    if (Div.Clubs.size() != static_cast<size_t>(Clubs::DivisionSize)) return false;
    for (const std::string& Id : Div.Clubs)
      if (!Clubs::ById(Id) || !Seen.insert(Id).second) return false;
    if (Div.Fixtures.size() != static_cast<size_t>(Rounds * Clubs::DivisionSize / 2)) return false;
    for (const FixtureData& F : Div.Fixtures) {
      if (F.Round < 0 || F.Round >= Rounds) return false;
      if (!Contains(Div.Clubs, F.Home) || !Contains(Div.Clubs, F.Away) || F.Home == F.Away) return false;
      if (F.HomeGoals < 0 || F.AwayGoals < 0) return false;
    }
  }
  return Contains(UserDivision(C).Clubs, UserId());
}

std::optional<CareerData> Repair(const Value& Raw) {
  using namespace CareerRulesDetail;
  using ReadDetail::MostCounted;
  const double Season = ReadDetail::NumberOf(Raw, "season"), Round = ReadDetail::NumberOf(Raw, "round");
  const double Division = ReadDetail::Field(Raw, "userDivision").Number().value_or(-1);
  if (!(Season >= 1) || !(Round >= 0) || Round > Rounds || (Division != 0 && Division != 1)) return std::nullopt;
  CareerData C;
  C.Season = ReadDetail::ToCount(Season, 1, ReadDetail::MostMultiplied);
  C.Round = static_cast<int>(Round);
  C.UserDivision = static_cast<int>(Division);
  C.Seed = JsMath::ToUint32(ReadDetail::NumberOf(Raw, "seed"));
  if (C.Seed == 0) C.Seed = 1;
  C.Titles = ReadDetail::ToCount(ReadDetail::NumberOf(Raw, "titles"), 0, MostCounted);
  C.Promotions = ReadDetail::ToCount(ReadDetail::NumberOf(Raw, "promotions"), 0, MostCounted);
  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("history")))
    if (Item.IsObject()) C.History.push_back(ReadRecord(Item));
  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("divisions"))) {
    DivisionData Div;
    if (!ReadDivision(Item, Div)) return std::nullopt;
    C.Divisions.push_back(std::move(Div));
  }
  if (!IsValid(C)) return std::nullopt;
  Transfers::Repair(C, Raw);
  return C;
}

}  // namespace Swerve::CareerRules
