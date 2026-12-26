#include "SwerveCore/Config.h"

#include "SwerveCore/Match/Kicks.h"

#include <vector>

#include "SwerveCore/Match/Field.h"
#include "SwerveCore/Match/MatchBall.h"
#include "SwerveCore/Pitch.h"
#include "SwerveCore/Solver.h"

namespace Swerve::KicksDetail {

static constexpr double TableTop = 40;

/** Rolling from TableTop m/s: Speeds[i] is the speed after rolling Dists[i] metres. */
struct RollTable {
  std::vector<double> Speeds, Dists;
};

static RollTable BuildTable() {
  RollTable Out;
  MatchBall B;
  B.State = MakeBall(V3(0, Pitch::BallRadius, MatchField::HalfwayZ), V3(TableTop, 0, 0));
  const double X0 = B.State.P.X;
  for (int I = 0; I < 240 * 60; I++) {
    const double V = B.State.V.Length();
    Out.Speeds.push_back(V);
    Out.Dists.push_back(B.State.P.X - X0);
    if (V < 0.02) break;
    B.Step(MatchBall::Substep, nullptr);
  }
  return Out;
}

static const RollTable& Table() {
  static const RollTable Built = BuildTable();
  return Built;
}

static double DistAt(double Speed) {
  const std::vector<double>& S = Table().Speeds;
  const std::vector<double>& D = Table().Dists;
  if (Speed >= S.front()) return 0;
  size_t Lo = 0, Hi = S.size() - 1;
  if (Speed <= S[Hi]) return D[Hi];
  while (Hi - Lo > 1) {
    const size_t Mid = (Lo + Hi) / 2;
    if (S[Mid] > Speed) Lo = Mid;
    else Hi = Mid;
  }
  const double T = (S[Lo] - Speed) / JsMath::Max(1e-6, S[Lo] - S[Hi]);
  return D[Lo] + (D[Hi] - D[Lo]) * T;
}

}  // namespace Swerve::KicksDetail

namespace Swerve::Kicks {

double RollDistance(double From, double To) { return KicksDetail::DistAt(To) - KicksDetail::DistAt(From); }

double GroundSpeed(double Distance, double ArriveSpeed) {
  if (!(Distance > 0)) return JsMath::Max(0, ArriveSpeed);
  const std::vector<double>& S = KicksDetail::Table().Speeds;
  const std::vector<double>& D = KicksDetail::Table().Dists;
  const double Need = KicksDetail::DistAt(JsMath::Max(0, ArriveSpeed)) - Distance;
  if (Need <= 0) return MaxPassSpeed;
  size_t Lo = 0, Hi = D.size() - 1;
  while (Hi - Lo > 1) {
    const size_t Mid = (Lo + Hi) / 2;
    if (D[Mid] < Need) Lo = Mid;
    else Hi = Mid;
  }
  const double T = (Need - D[Lo]) / JsMath::Max(1e-6, D[Hi] - D[Lo]);
  return JsMath::Min(MaxPassSpeed, S[Lo] + (S[Hi] - S[Lo]) * T);
}

V3 Lofted(const V3& From, const V3& To, double FlightTime) {
  const double T = JsMath::Max(0.3, FlightTime);
  V3 V = To.Sub(From).Div(T).Add(V3(0, 0.5 * BallPhysics::Gravity * T, 0));
  const double Steps = JsMath::Round(T / MatchBall::Substep);
  for (int Iter = 0; Iter < 5; Iter++) {
    BallState S = MakeBall(From, V);
    for (int I = 0; I < Steps; I++) S = BallPhysics::Step(S, MatchBall::Substep, V3());
    V = V.Add(To.Sub(S.P).Div(T));
  }
  const double Speed = V.Length();
  return Speed > 34 ? V.Mul(34 / Speed) : V;
}

BallState Shot(const V3& From, int End, double AimX, double AimY, double Power01, double Curl) {
  const V3 Local = MatchField::ToEnd(From, End);
  const BallState S = ShotSolver::Solve(Local, V3(AimX, AimY, 0), ShotSolver::SpeedFor(Power01), Curl);
  return MatchField::StateToEnd(S, End);
}

}  // namespace Swerve::Kicks
