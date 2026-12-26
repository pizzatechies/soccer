#include <array>
#include <cmath>
#include <set>
#include <string>

#include "SwerveCore/Match/Clubs.h"
#include "SwerveCore/Match/Field.h"
#include "SwerveCore/Match/Formation.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::MatchFieldTests {

namespace F = MatchField;

static constexpr std::array<V3, 6> Balls{V3(0, 0, -52.5), V3(-33, 0, -1), V3(33, 0, -104), V3(10, 0, -20), V3(-20, 0, -90), V3(60, 0, 30)};

SW_TEST("Formation and field", "keeps targets on the pitch") {
  for (const V3& B : Balls) {
    for (int Team = 0; Team < 2; Team++) {
      for (int Slot = 0; Slot < 11; Slot++) {
        for (const bool bAttacking : {true, false}) {
          const V3 T = Formation::Target(Team, Slot, B, bAttacking);
          SW_TRUE(std::fabs(T.X) <= F::HalfWidth - 1);
          SW_TRUE(T.Z >= F::FarGoalZ + 0.4);
          SW_TRUE(T.Z <= -0.4);
        }
      }
    }
  }
}

SW_TEST("Formation and field", "mirrors team one") {
  for (const V3& B : Balls) {
    for (int Slot = 0; Slot < 11; Slot++) {
      const V3 A = F::ToEnd(Formation::Target(0, Slot, B, true), 1);
      const V3 C = Formation::Target(1, Slot, F::ToEnd(B, 1), true);
      SW_TRUE(A.Dist(C) < 1e-3);
    }
  }
}

SW_TEST("Formation and field", "pushes up when attacking") {
  const V3 B(0, 0, -52.5);
  double Attack = 0, Defend = 0;
  for (int S = 1; S < 11; S++) {
    Attack += F::Depth(Formation::Target(0, S, B, true), 0);
    Defend += F::Depth(Formation::Target(0, S, B, false), 0);
  }
  SW_TRUE(Attack > Defend);
}

SW_TEST("Formation and field", "lines up for kickoff in own halves") {
  for (int K = 0; K < 2; K++) {
    for (int Team = 0; Team < 2; Team++) {
      for (int S = 0; S < 11; S++) {
        const V3 P = Formation::KickoffSpot(Team, S, Team == K);
        SW_TRUE(F::Depth(P, Team) <= 0.5 + 1e-4);
        if (Team != K) SW_TRUE(F::FlatDistance(P, V3(0, 0, F::HalfwayZ)) > F::CircleRadius);
      }
    }
  }
}

SW_TEST("Formation and field", "orders the opponents by strength") {
  const std::vector<Club*>& Opponents = Clubs::Opponents();
  SW_REQUIRE(Opponents.size() == 3);
  SW_TRUE(Opponents[0]->Rating < Opponents[1]->Rating);
  SW_TRUE(Opponents[1]->Rating < Opponents[2]->Rating);
  SW_EQ(Clubs::League().size(), 16);
  std::set<std::string> Ids;
  for (const Club& C : Clubs::League()) Ids.insert(C.Id);
  SW_EQ(Ids.size(), 16);
}

SW_TEST("Formation and field", "maps ends and team frames") {
  const V3 P(3, 1, -20);
  SW_EQ(F::ToEnd(F::ToEnd(P, 1), 1), P);
  SW_EQ(F::ToEnd(V3(0, 0, F::FarGoalZ), 1).Length(), 0.0);
  const V3 A = F::FromTeamFrame(0, 10, 0.2), B = F::FromTeamFrame(1, 10, 0.2);
  SW_NEAR(B.X, -A.X, 0.00005);
  SW_NEAR(B.Z, F::FarGoalZ - A.Z, 0.00005);
  SW_NEAR(F::Depth(A, 0), 0.2, 0.00005);
  SW_NEAR(F::Depth(B, 1), 0.2, 0.00005);
}

SW_TEST("Clubs", "finds clubs and starting divisions, and shares them with Quick Match") {
  SW_REQUIRE(Clubs::ById("NTH") != nullptr);
  SW_EQ(Clubs::ById("NTH")->Name, "Northgate Athletic");
  SW_TRUE(Clubs::ById("NTH") == Clubs::Opponents()[1]);
  SW_TRUE(Clubs::ById("HBC") == &Clubs::Home());
  SW_TRUE(Clubs::ById("XXX") == nullptr);
  SW_TRUE(Clubs::ById("") == nullptr);
  SW_EQ(Clubs::StartingDivision(0), std::vector<std::string>{"OBS", "KGM", "IRV", "HMR", "SAL", "WHW", "CPT", "NTH"});
  SW_EQ(Clubs::StartingDivision(1), std::vector<std::string>{"HBC", "ASH", "THW", "GRW", "PTE", "RED", "LNH", "FRN"});
}

}  // namespace Swerve::MatchFieldTests
