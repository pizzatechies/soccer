#include "SwerveCore/Config.h"

#include "SwerveCore/Match/Formation.h"

#include <array>

#include "SwerveCore/Match/Field.h"

namespace Swerve::FormationDetail {

static constexpr std::array<double, 11> AcrossOf{0, -22, -8, 8, 22, -22, -8, 8, 22, -7, 7};
static constexpr std::array<double, 11> DepthOf{0.02, 0.2, 0.17, 0.17, 0.2, 0.42, 0.38, 0.38, 0.42, 0.6, 0.62};
static constexpr std::array<int, 11> Numbers{1, 3, 5, 4, 2, 11, 8, 6, 7, 9, 10};

}  // namespace Swerve::FormationDetail

namespace Swerve::Formation {

int NumberOf(int Slot) { return FormationDetail::Numbers[static_cast<size_t>(Slot)]; }

V3 Target(int Team, int Slot, const V3& Ball, bool bAttacking) {
  const double Hw = MatchField::HalfWidth;
  const double BallDepth = Clamp(MatchField::Depth(Ball, Team), 0, 1);
  const double BallAcross = Clamp(MatchField::Across(Ball, Team), -Hw, Hw);
  if (Slot == 0) return MatchField::FromTeamFrame(Team, Clamp(BallAcross * 0.1, -2.5, 2.5), 0.012 + 0.04 * BallDepth);
  const Role R = RoleOf(Slot);
  double Depth = FormationDetail::DepthOf[static_cast<size_t>(Slot)] + (BallDepth - 0.45) * 0.62 + (bAttacking ? 0.07 : -0.05);
  if (R == Role::Defender) Depth = Clamp(Depth, 0.07, 0.6);
  else if (R == Role::Midfielder) Depth = Clamp(Depth, 0.14, 0.8);
  else Depth = Clamp(Depth, 0.3, 0.9);
  const double Across =
      Clamp(FormationDetail::AcrossOf[static_cast<size_t>(Slot)] * (bAttacking ? 1.1 : 0.82) + BallAcross * 0.3, -Hw + 2, Hw - 2);
  return MatchField::FromTeamFrame(Team, Across, Depth);
}

V3 KickoffSpot(int Team, int Slot, bool bKicking) {
  if (bKicking && Slot == KickoffTaker) return MatchField::FromTeamFrame(Team, 0, 0.4995);
  if (bKicking && Slot == 10) return MatchField::FromTeamFrame(Team, 5, 0.49);
  if (Slot == 0) return MatchField::FromTeamFrame(Team, 0, 0.02);
  double Depth = JsMath::Min(FormationDetail::DepthOf[static_cast<size_t>(Slot)] * 0.8, 0.42);
  double Across = FormationDetail::AcrossOf[static_cast<size_t>(Slot)];
  if (!bKicking && RoleOf(Slot) == Role::Forward) {
    Depth = 0.47;
    Across = Slot == 9 ? -11 : 11;
  }
  return MatchField::FromTeamFrame(Team, Across, Depth);
}

}  // namespace Swerve::Formation
