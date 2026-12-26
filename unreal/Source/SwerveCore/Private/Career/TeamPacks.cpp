#include "SwerveCore/Config.h"

#include "SwerveCore/Career/TeamPacks.h"

#include <algorithm>
#include <array>
#include <set>

#include "../ReadValue.h"
#include "SwerveCore/JsMath.h"
#include "SwerveCore/Text.h"

namespace Swerve::TeamPacksDetail {

using Text = std::optional<std::string>;

static constexpr std::array<const char*, 4> PositionNames{"GK", "DEF", "MID", "FWD"};

/** What the active team files set besides the clubs themselves. */
struct Active {
  std::vector<std::string> NamePool;
  std::vector<SquadEntry> Squad;
  Text Title;
};
static Active& Current() {
  static Active State;
  return State;
}

static std::string Upper(std::string_view Raw) {
  std::string Out(JsTrim(Raw));
  for (char& C : Out)
    if (C >= 'a' && C <= 'z') C = static_cast<char>(C - 'a' + 'A');
  return Out;
}

static bool IsDigit(char C) { return C >= '0' && C <= '9'; }

/** The length in bytes of the character at the start of the text, or 0 if it isn't valid UTF-8. */
static size_t CharacterLength(std::string_view In) {
  const auto Byte = [&In](size_t I) { return static_cast<unsigned char>(In[I]); };
  const unsigned char First = Byte(0);
  const size_t Length = First < 0x80 ? 1 : First >= 0xC2 && First < 0xE0 ? 2 : First >= 0xE0 && First < 0xF0 ? 3 : First >= 0xF0 && First < 0xF5 ? 4 : 0;
  if (Length == 0 || Length > In.size()) return 0;
  for (size_t I = 1; I < Length; I++)
    if ((Byte(I) & 0xC0) != 0x80) return 0;
  // Overlong forms, halves of a surrogate pair, and numbers past the last character.
  if ((First == 0xE0 && Byte(1) < 0xA0) || (First == 0xED && Byte(1) >= 0xA0) || (First == 0xF0 && Byte(1) < 0x90) || (First == 0xF4 && Byte(1) >= 0x90)) return 0;
  return Length;
}

static Text TextOf(const Value& Raw, const char* Key) { return ReadDetail::Field(Raw, Key).String(); }

/** Reads one text field with one of the checks below. bBad becomes true if there was text and none of it was usable. */
static Text Read(const Value& Raw, const char* Key, Text (*Check)(std::string_view), bool& bBad) {
  const Text Given = TextOf(Raw, Key);
  if (!Given) return std::nullopt;
  Text Out = Check(*Given);
  if (!Out && !JsTrim(*Given).empty()) bBad = true;
  return Out;
}

}  // namespace Swerve::TeamPacksDetail

namespace Swerve::TeamPacks {

const std::vector<std::string>& NamePool() { return TeamPacksDetail::Current().NamePool; }
const std::vector<SquadEntry>& Squad() { return TeamPacksDetail::Current().Squad; }
const std::optional<std::string>& Title() { return TeamPacksDetail::Current().Title; }

bool IsEmpty(const TeamPack& Pack) { return Pack.Clubs.empty() && Pack.PlayerNames.empty() && Pack.Squad.empty(); }

TeamPack Clean(const Value& Raw, std::vector<std::string>* Problems) {
  using namespace TeamPacksDetail;
  TeamPack Out;
  const auto Report = [Problems](std::string What) {
    if (Problems) Problems->push_back(std::move(What));
  };
  bool bIgnored = false;
  Out.Title = Read(Raw, "title", Name, bIgnored);

  std::set<std::string> SeenClubs;
  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("clubs"))) {
    if (static_cast<int>(Out.Clubs.size()) >= MaxClubs) {
      Report("too many clubs");
      break;
    }
    const Text RawId = TextOf(Item, "id");
    ClubEntry C;
    C.Id = Upper(RawId.value_or(""));
    if (!Clubs::ById(C.Id)) {
      Report("unknown club " + RawId.value_or("(no id)"));
      continue;
    }
    if (!SeenClubs.insert(C.Id).second) {
      Report("club " + C.Id + " twice");
      continue;
    }
    bool bBadCode = false, bBadColour = false;
    C.Name = Read(Item, "name", Name, bIgnored);
    C.Code = Read(Item, "code", Code, bBadCode);
    C.Kit = Read(Item, "kit", Colour, bBadColour);
    C.Trim = Read(Item, "trim", Colour, bBadColour);
    C.Shorts = Read(Item, "shorts", Colour, bBadColour);
    C.Keeper = Read(Item, "keeper", Colour, bBadColour);
    const double Rating = ReadDetail::Field(Item, "rating").Number().value_or(0);
    if (Rating > 0) C.Rating = std::clamp(Rating, MinRating, MaxRating);
    if (const Value* Stripes = Item.Get("stripes")) {
      const Text Given = Stripes->String();
      const std::string Wanted = Upper(Given.value_or("?"));
      if (Wanted.empty() || Wanted == "NONE") C.Stripes = "";
      else C.Stripes = Colour(Wanted);
      if (!C.Stripes) bBadColour = true;
    }
    if (bBadCode) Report("bad code for " + C.Id);
    if (bBadColour) Report("bad colour for " + C.Id);
    Out.Clubs.push_back(std::move(C));
  }

  std::set<std::string> SeenNames;
  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("playerNames"))) {
    if (static_cast<int>(Out.PlayerNames.size()) >= MaxNames) break;
    const Text Player = Name(Item.String().value_or(""));
    if (Player && SeenNames.insert(*Player).second) Out.PlayerNames.push_back(*Player);
  }

  for (const Value& Item : ReadDetail::ItemsOf(Raw.Get("squad"))) {
    if (static_cast<int>(Out.Squad.size()) >= MaxSquadEntries) break;
    const std::string RawName = TextOf(Item, "name").value_or("");
    const Text Player = Name(RawName);
    const int Position = PositionIndex(TextOf(Item, "position").value_or(""));
    if (!Player || Position < 0) {
      Report("bad squad player " + RawName);
      continue;
    }
    const auto Whole = [&Item](const char* Key, int Min, int Max, int Otherwise) {
      const double N = ReadDetail::Field(Item, Key).Number().value_or(0);
      return N > 0 ? ReadDetail::ToCount(JsMath::Round(N), Min, Max) : Otherwise;
    };
    Out.Squad.push_back({*Player, PositionNames[static_cast<size_t>(Position)], Whole("overall", 45, 95, 70), Whole("age", 17, 38, 25)});
  }
  return Out;
}

void Apply(const std::vector<Value>& Layers) {
  using namespace TeamPacksDetail;
  Clubs::League() = Clubs::BuiltIn();
  Active& Now = Current();
  Now = Active();
  const auto Lay = [](std::string& Field, const Text& New) {
    if (New) Field = *New;
  };
  for (const Value& Raw : Layers) {
    TeamPack Pack = Clean(Raw);
    for (const ClubEntry& E : Pack.Clubs) {
      Club& C = *Clubs::ById(E.Id);
      Lay(C.Name, E.Name);
      Lay(C.Short, E.Code);
      Lay(C.Kit, E.Kit);
      Lay(C.Trim, E.Trim);
      Lay(C.Shorts, E.Shorts);
      Lay(C.KeeperKit, E.Keeper);
      Lay(C.Stripes, E.Stripes);
      if (E.Rating > 0) C.Rating = E.Rating;
    }
    if (!Pack.PlayerNames.empty()) Now.NamePool = std::move(Pack.PlayerNames);
    if (!Pack.Squad.empty()) Now.Squad = std::move(Pack.Squad);
    if (Pack.Title) Now.Title = std::move(Pack.Title);
  }
}

void Reset() { Apply({}); }

const Club* DefaultOf(std::string_view Id) {
  for (const Club& C : Clubs::BuiltIn())
    if (C.Id == Id) return &C;
  return nullptr;
}

TeamPack ExportPack() {
  TeamPack Pack;
  Pack.Title = Title();
  for (const Club& C : Clubs::League())
    Pack.Clubs.push_back({C.Id, C.Name, C.Short, C.Kit, C.Trim, C.Shorts, C.KeeperKit, JsMath::Round(C.Rating * 100) / 100, C.Stripes});
  Pack.PlayerNames = NamePool();
  Pack.Squad = Squad();
  return Pack;
}

std::optional<std::vector<SquadPlayer>> UsableSquad() {
  const std::vector<SquadEntry>& All = Squad();
  if (All.size() < 14 || All.size() > 18) return std::nullopt;
  std::array<int, 4> Counts{};
  std::vector<SquadPlayer> List;
  for (const SquadEntry& S : All) {
    const int Position = PositionIndex(S.Position);
    if (Position < 0) return std::nullopt;
    Counts[static_cast<size_t>(Position)]++;
    List.push_back({Position, S.Name, S.Overall, S.Age});
  }
  if (Counts[0] < 1 || Counts[1] < 4 || Counts[2] < 4 || Counts[3] < 2) return std::nullopt;
  return List;
}

std::optional<std::string> Name(std::string_view Raw) {
  // Leave out control characters and broken bytes first, then trim and cut, as the web version does.
  std::string Kept;
  while (!Raw.empty()) {
    const size_t Length = TeamPacksDetail::CharacterLength(Raw);
    const unsigned char First = static_cast<unsigned char>(Raw[0]);
    const bool bControl = First < 0x20 || First == 0x7F || (Length == 2 && First == 0xC2 && static_cast<unsigned char>(Raw[1]) < 0xA0);
    if (Length > 0 && !bControl) Kept += Raw.substr(0, Length);
    Raw.remove_prefix(std::max<size_t>(1, Length));
  }
  const std::string_view Trimmed = JsTrim(Kept);
  size_t End = 0;
  for (int Units = 0; End < Trimmed.size();) {
    const size_t Length = TeamPacksDetail::CharacterLength(Trimmed.substr(End));
    Units += Length == 4 ? 2 : 1;
    if (Units > MaxNameLength) break;
    End += Length;
  }
  const std::string_view Cut = JsTrim(Trimmed.substr(0, End));
  if (Cut.empty()) return std::nullopt;
  return std::string(Cut);
}

std::optional<std::string> Code(std::string_view Raw) {
  std::string Out = TeamPacksDetail::Upper(Raw);
  if (Out.size() < 2 || Out.size() > 4) return std::nullopt;
  for (const char C : Out)
    if (!TeamPacksDetail::IsDigit(C) && !(C >= 'A' && C <= 'Z')) return std::nullopt;
  return Out;
}

std::optional<std::string> Colour(std::string_view Raw) {
  std::string Out = TeamPacksDetail::Upper(Raw);
  if (Out.empty() || Out[0] != '#') Out.insert(0, "#");
  if (Out.size() != 7) return std::nullopt;
  for (size_t I = 1; I < Out.size(); I++)
    if (!TeamPacksDetail::IsDigit(Out[I]) && !(Out[I] >= 'A' && Out[I] <= 'F')) return std::nullopt;
  return Out;
}

int PositionIndex(std::string_view Raw) {
  const std::string P = TeamPacksDetail::Upper(Raw);
  if (P == "GK" || P == "G" || P == "KEEPER" || P == "GOALKEEPER") return 0;
  if (P == "DEF" || P == "D" || P == "DF" || P == "DEFENDER") return 1;
  if (P == "MID" || P == "M" || P == "MF" || P == "MIDFIELDER") return 2;
  if (P == "FWD" || P == "F" || P == "FW" || P == "ST" || P == "FORWARD" || P == "STRIKER") return 3;
  return -1;
}

}  // namespace Swerve::TeamPacks
