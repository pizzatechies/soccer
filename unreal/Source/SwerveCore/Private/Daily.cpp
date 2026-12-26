#include "SwerveCore/Config.h"

#include "SwerveCore/Daily.h"

#include "SwerveCore/JsMath.h"
#include "SwerveCore/Rng.h"

namespace Swerve {

const char* ToString(ChallengeKind Kind) {
  switch (Kind) {
    case ChallengeKind::TopCorners: return "topCorners";
    case ChallengeKind::Targets: return "targets";
    case ChallengeKind::Curlers: return "curlers";
    case ChallengeKind::Goals: return "goals";
    case ChallengeKind::Multiplier: return "multiplier";
    case ChallengeKind::Score: return "score";
  }
  return "";
}

}  // namespace Swerve

namespace Swerve::DailyDetail {

/** A whole number with commas between the thousands: 2500 is "2,500". */
static std::string WithCommas(int N) {
  std::string Text = std::to_string(N);
  for (int At = static_cast<int>(Text.size()) - 3; At > 0; At -= 3) Text.insert(static_cast<size_t>(At), ",");
  return Text;
}

}  // namespace Swerve::DailyDetail

namespace Swerve::DailyChallenge {

Challenge ForDay(int Day) {
  Rng Random(JsMath::Imul(static_cast<uint32_t>(Day), 2654435761u) ^ 0x5bd1e995u);
  Random.NextUInt();
  Challenge C;
  C.Kind = static_cast<ChallengeKind>(Random.Int(0, 6));
  C.Reward = Reward;
  switch (C.Kind) {
    case ChallengeKind::TopCorners:
      C.Goal = Random.Int(2, 4);
      C.Text = "Score " + std::to_string(C.Goal) + " top-corner goals in one run";
      break;
    case ChallengeKind::Targets:
      C.Goal = Random.Int(2, 4);
      C.Text = "Hit " + std::to_string(C.Goal) + " targets in one run";
      break;
    case ChallengeKind::Curlers:
      C.Goal = Random.Int(3, 5);
      C.Text = "Score " + std::to_string(C.Goal) + " curled goals in one run";
      break;
    case ChallengeKind::Goals:
      C.Goal = Random.Int(8, 13);
      C.Text = "Score " + std::to_string(C.Goal) + " goals in one run";
      break;
    case ChallengeKind::Multiplier:
      C.Goal = Random.Int(3, 5);
      C.Text = "Reach a x" + std::to_string(C.Goal) + " multiplier in one run";
      break;
    case ChallengeKind::Score:
      C.Goal = 2000 + 500 * Random.Int(0, 5);
      C.Text = "Score " + DailyDetail::WithCommas(C.Goal) + " points in one run";
      break;
  }
  return C;
}

int Measure(const Challenge& C, const RunState& Run) {
  switch (C.Kind) {
    case ChallengeKind::TopCorners: return Run.TopCorners;
    case ChallengeKind::Targets: return Run.TargetsHit;
    case ChallengeKind::Curlers: return Run.Curlers;
    case ChallengeKind::Goals: return Run.Goals;
    case ChallengeKind::Multiplier: return Run.MaxMultiplier;
    case ChallengeKind::Score: return Run.Score;
  }
  return 0;
}

}  // namespace Swerve::DailyChallenge
