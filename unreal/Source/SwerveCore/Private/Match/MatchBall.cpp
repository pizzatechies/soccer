#include "SwerveCore/Config.h"

#include "SwerveCore/Match/MatchBall.h"

#include "SwerveCore/Match/Field.h"

namespace Swerve {

void MatchBall::Step(double Dt, std::vector<MatchEvent>* Events) {
  const double N = JsMath::Max(1, JsMath::Round(Dt / Substep));
  const double H = Dt / N;
  for (int I = 0; I < N; I++) {
    const BallState Prev = State;
    State = BallPhysics::Step(State, H, V3());
    Ground(H, Events);
    for (int End = 0; End < 2; End++) {
      const V3 Local = MatchField::ToEnd(State.P, End);
      if (Local.Z < -4 || Local.Z > Pitch::NetDepth + 1 || std::fabs(Local.X) > Pitch::GoalHalfWidth + 2) continue;
      BallState S = MatchField::StateToEnd(State, End);
      const BallState P = MatchField::StateToEnd(Prev, End);
      S = Frame(S, End, Events);
      S = Net(S, P, End, Events);
      State = MatchField::StateToEnd(S, End);
    }
  }
  if (!State.P.IsFinite() || !State.V.IsFinite()) State = MakeBall(V3(0, Pitch::BallRadius, MatchField::HalfwayZ));
}

void MatchBall::Ground(double H, std::vector<MatchEvent>* Events) {
  const double R = Pitch::BallRadius;
  if (State.P.Y > R) return;
  const V3 P = State.P.WithY(R);
  double Vx = State.V.X, Vy = State.V.Y, Vz = State.V.Z;
  V3 Spin = State.Spin;
  if (Vy < 0) {
    const double Impact = -Vy;
    if (Impact > 2.5 && Events) Events->push_back({MatchEventKind::Bounce, -1, -1, P, Impact});
    if (Impact > 0.9) {
      Vy = Impact * 0.55;
      Vx *= 0.88;
      Vz *= 0.88;
    } else {
      Vy = 0;
    }
  }
  if (std::fabs(Vy) < 0.5) {
    const double Speed = JsMath::Hypot(Vx, Vz);
    if (Speed > 0) {
      const double Next = Speed * JsMath::Exp(-RollDecay * H) - RollFriction * H;
      const double K = Next > 0 ? Next / Speed : 0;
      Vx *= K;
      Vz *= K;
    }
    Spin = Spin.Mul(JsMath::Exp(-4 * H));
  }
  State = {P, V3(Vx, Vy, Vz), Spin};
}

BallState MatchBall::Frame(BallState S, int End, std::vector<MatchEvent>* Events) {
  const double Px = Pitch::GoalHalfWidth + Pitch::PostRadius;
  const double BarY = Pitch::GoalHeight + Pitch::PostRadius;
  const double Pz = Pitch::PostRadius;
  const std::array<Capsule, 3> Caps{
      MakeCapsule(V3(-Px, 0, Pz), V3(-Px, BarY, Pz), Pitch::PostRadius),
      MakeCapsule(V3(Px, 0, Pz), V3(Px, BarY, Pz), Pitch::PostRadius),
      MakeCapsule(V3(-Px, BarY, Pz), V3(Px, BarY, Pz), Pitch::PostRadius),
  };
  for (size_t I = 0; I < Caps.size(); I++) {
    const size_t Slot = static_cast<size_t>(End) * 3 + I;
    const std::optional<Contact> C = Collide::SphereCapsule(S.P, Pitch::BallRadius, Caps[I]);
    if (C) {
      if (!FrameContact[Slot] && Events) Events->push_back({MatchEventKind::Post, End, -1, MatchField::ToEnd(S.P, End), S.V.Length()});
      FrameContact[Slot] = true;
      S = Collide::Bounce(S, *C, 0.6, 0.9);
      S.Spin = S.Spin.Mul(0.5);
    } else {
      FrameContact[Slot] = false;
    }
  }
  return S;
}

BallState MatchBall::Net(BallState S, const BallState& Prev, int End, std::vector<MatchEvent>* Events) {
  const double Px = Pitch::GoalHalfWidth + Pitch::PostRadius;
  const double BarY = Pitch::GoalHeight + Pitch::PostRadius;
  const double Front = Pitch::PostRadius, Back = Pitch::NetDepth;
  S = NetPlane(S, Prev, End, Events, 2, Back, 0, -Px, Px, 1, 0, BarY);
  S = NetPlane(S, Prev, End, Events, 0, -Px, 2, Front, Back, 1, 0, BarY);
  S = NetPlane(S, Prev, End, Events, 0, Px, 2, Front, Back, 1, 0, BarY);
  return NetPlane(S, Prev, End, Events, 1, BarY, 0, -Px, Px, 2, Front, Back);
}

BallState MatchBall::NetPlane(const BallState& S, const BallState& Prev, int End, std::vector<MatchEvent>* Events, int Axis, double Value,
                              int AxisU, double MinU, double MaxU, int AxisV, double MinV, double MaxV) {
  const double R = Pitch::BallRadius;
  const V3 P = S.P;
  const double Dist = P.Get(Axis) - Value;
  if (std::fabs(Dist) >= R) return S;
  const double U = P.Get(AxisU), W = P.Get(AxisV);
  if (U < MinU - R * 0.5 || U > MaxU + R * 0.5 || W < MinV - R * 0.5 || W > MaxV + R * 0.5) return S;
  const double Before = Prev.P.Get(Axis) - Value;
  const double Side = Before != 0 ? JsMath::Sign(Before) : Dist != 0 ? JsMath::Sign(Dist) : -1;
  const V3 Normal = V3().Set(Axis, Side);
  BallState Out{P.Set(Axis, Value + Side * R), S.V, S.Spin};
  const double Vn = Out.V.Dot(Normal);
  if (Vn < 0) {
    const double Speed = Out.V.Length();
    const V3 Tangent = Out.V.Sub(Normal.Mul(Vn));
    Out.V = Tangent.Mul(0.35).Sub(Normal.Mul(Vn * 0.03));
    Out.Spin = Out.Spin.Mul(0.3);
    if (Speed > 2 && Events) Events->push_back({MatchEventKind::Net, End, -1, MatchField::ToEnd(Out.P, End), Speed});
  }
  return Out;
}

}  // namespace Swerve
