#include <algorithm>

#include "SwerveCoreTests/CareerTestUtil.h"

namespace Swerve::TeamPackTests {

static std::vector<std::string> Look(const Club& C) { return {C.Name, C.Short, C.Kit, C.Id}; }

SW_TEST("Team packs", "renames a club but keeps its id") {
  const PackReset Reset;
  const Club& Red = *Clubs::ById("RED");
  TeamPacks::Apply({FromJson(Ctx, R"({"clubs":[{"id":"red","name":"River Town","code":"RVT","kit":"00aa44","rating":0.9}]})")});
  SW_EQ(Look(Red), std::vector<std::string>{"River Town", "RVT", "#00AA44", "RED"});
  SW_EQ(Red.Rating, 0.9);
  SW_TRUE(Clubs::ById("RVT") == nullptr);
}

SW_TEST("Team packs", "keeps built-in values for empty fields and resets") {
  const PackReset Reset;
  const Club& Red = *Clubs::ById("RED");
  const Club Before = Red;
  TeamPacks::Apply({FromJson(Ctx, R"({"clubs":[{"id":"RED","name":"River Town","rating":0}]})")});
  SW_EQ(Red.Kit, Before.Kit);
  SW_EQ(Red.Short, Before.Short);
  SW_EQ(Red.Rating, Before.Rating);
  TeamPacks::Apply({FromJson(Ctx, R"({"clubs":[{"id":"RED","name":"Downloaded","code":"DLN"}]})"), FromJson(Ctx, R"({"clubs":[{"id":"RED","name":"Mine"}]})")});
  SW_EQ(Red.Name, "Mine");
  SW_EQ(Red.Short, "DLN");
  TeamPacks::Reset();
  SW_EQ(Red.Name, Before.Name);
  const Club* Default = TeamPacks::DefaultOf("RED");
  SW_REQUIRE(Default != nullptr);
  SW_EQ(Default->Name, Before.Name);
  SW_TRUE(TeamPacks::DefaultOf("XXX") == nullptr);
}

SW_TEST("Team packs", "drops bad entries") {
  std::vector<std::string> Problems;
  const TeamPack P = TeamPacks::Clean(FromJson(Ctx, R"({
    "clubs": [{"id":"NOPE","name":"x"}, {"id":"RED","kit":"zzzzzz","code":"TOO-LONG"}, {"id":"RED","name":"twice"}],
    "playerNames": ["  Ana Rossi ", "", "Ana Rossi", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", 7],
    "squad": [{"name":"Kim","position":"striker","overall":200,"age":5}, {"name":"X","position":"coach"}]
  })"), &Problems);
  SW_REQUIRE(P.Clubs.size() == 1);
  SW_TRUE(!P.Clubs[0].Kit.has_value());
  SW_TRUE(!P.Clubs[0].Code.has_value());
  SW_EQ(P.PlayerNames, std::vector<std::string>{"Ana Rossi", std::string(24, 'A')});
  SW_REQUIRE(P.Squad.size() == 1);
  SW_EQ(P.Squad[0].Name, "Kim");
  SW_EQ(P.Squad[0].Position, "FWD");
  SW_EQ(P.Squad[0].Overall, 95);
  SW_EQ(P.Squad[0].Age, 17);
  SW_EQ(Problems, std::vector<std::string>{"unknown club NOPE", "bad code for RED", "bad colour for RED", "club RED twice", "bad squad player X"});
  SW_TRUE(TeamPacks::IsEmpty(TeamPacks::Clean(Value::Null())));
  SW_TRUE(TeamPacks::IsEmpty(TeamPacks::Clean(Value::FromString("junk"))));
}

SW_TEST("Team packs", "adds, removes and checks shirt stripes") {
  const PackReset Reset;
  const Club& Red = *Clubs::ById("RED");
  const Club& Hbc = *Clubs::ById("HBC");
  SW_EQ(Red.Stripes, "#FFFFFF");
  SW_EQ(Hbc.Stripes, "");
  TeamPacks::Apply({FromJson(Ctx, R"({"clubs":[{"id":"HBC","stripes":"ffd23f"},{"id":"RED","stripes":""}]})")});
  SW_EQ(Hbc.Stripes, "#FFD23F");
  SW_EQ(Red.Stripes, "");
  TeamPacks::Apply({FromJson(Ctx, R"({"clubs":[{"id":"RED","stripes":"none"},{"id":"HBC"}]})")});
  SW_EQ(Red.Stripes, "");
  SW_EQ(Hbc.Stripes, "");
  std::vector<std::string> Problems;
  const TeamPack P = TeamPacks::Clean(FromJson(Ctx, R"({"clubs":[{"id":"RED","stripes":"tartan"},{"id":"HBC","stripes":7}]})"), &Problems);
  SW_EQ(P.Clubs.size(), 2);
  for (const ClubEntry& C : P.Clubs) SW_TRUE(!C.Stripes.has_value());
  SW_EQ(Problems, std::vector<std::string>{"bad colour for RED", "bad colour for HBC"});
  TeamPacks::Reset();
  SW_EQ(Red.Stripes, "#FFFFFF");
  const TeamPack Out = TeamPacks::ExportPack();
  const auto StripesOf = [&Out](std::string_view Id) {
    for (const ClubEntry& C : Out.Clubs)
      if (C.Id == Id) return C.Stripes.value_or("left out");
    return std::string("no such club");
  };
  SW_EQ(StripesOf("RED"), "#FFFFFF");
  SW_EQ(StripesOf("HBC"), "");
}

SW_TEST("Team packs", "uses a file squad and name pool for a new career") {
  const PackReset Reset;
  Value Squad = Value::Array();
  std::vector<std::string> Names;
  const auto Add = [&](const char* Letter, const char* Position, int Count) {
    for (int I = 1; I <= Count; I++) {
      Names.push_back(Letter + std::to_string(I));
      Squad.Add(Value::Object().Set("name", Value::FromString(Names.back())).Set("position", Value::FromString(Position))
                    .Set("overall", Value::FromNumber(70)).Set("age", Value::FromNumber(25)));
    }
  };
  Add("G", "GK", 2);
  Add("D", "DEF", 5);
  Add("M", "MID", 5);
  Add("F", "FWD", 3);
  Value Pack = Value::Object().Set("squad", std::move(Squad)).Set("playerNames", FromJson(Ctx, R"(["Pool One","Pool Two"])"));
  TeamPacks::Apply({std::move(Pack)});
  const CareerData C = CareerRules::Create(1);
  std::vector<std::string> Got;
  for (const PlayerData& P : C.Squad) Got.push_back(P.Name);
  SW_EQ(Got, Names);
  for (const PlayerData& P : C.Market) SW_TRUE(P.Name == "Pool One" || P.Name == "Pool Two");
  const TeamPack Exported = TeamPacks::ExportPack();
  SW_EQ(Exported.Clubs.size(), 16);
  SW_EQ(Exported.Squad.size(), 15);
  SW_EQ(Exported.PlayerNames.size(), 2);
}

SW_TEST("Team packs", "accents and emoji keep whole characters") {
  // 30 letters "é": the web game keeps 24 UTF-16 units, so 24 "é" (48 bytes in UTF-8).
  std::string E;
  for (int I = 0; I < 30; I++) E += "\xc3\xa9";
  SW_REQUIRE(TeamPacks::Name(E).has_value());
  SW_EQ(TeamPacks::Name(E)->size(), size_t{48});
  // A 4-byte emoji is two units; one that would be cut in half is dropped.
  SW_EQ(TeamPacks::Name(std::string(23, 'A') + "\xe2\x9a\xbd").value_or(""), std::string(23, 'A') + "\xe2\x9a\xbd");
  SW_EQ(TeamPacks::Name(std::string(22, 'A') + "\xf0\x9f\x8f\x86").value_or(""), std::string(22, 'A') + "\xf0\x9f\x8f\x86");
  SW_EQ(TeamPacks::Name(std::string(23, 'A') + "\xf0\x9f\x8f\x86").value_or(""), std::string(23, 'A'));
  SW_TRUE(!TeamPacks::Name("\xc2\xa0 \t").has_value());
  // Control characters go, from both ranges, and so does a space left at the cut.
  SW_EQ(TeamPacks::Name("A\x01na\n\xc2\x85 R\x7f").value_or(""), "Ana R");
  SW_EQ(TeamPacks::Name(std::string(23, 'A') + " B").value_or(""), std::string(23, 'A'));
  // Bytes that aren't UTF-8 are left out, wherever they stand.
  SW_EQ(TeamPacks::Name("\x80" "A\xff" "B\xc3").value_or(""), "AB");
  SW_EQ(TeamPacks::Name("C\xf0\x9f\x8f").value_or(""), "C");
}

}  // namespace Swerve::TeamPackTests
