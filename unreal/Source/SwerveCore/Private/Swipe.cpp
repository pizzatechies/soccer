#include "SwerveCore/Config.h"

#include "SwerveCore/Swipe.h"

#include <cmath>

namespace Swerve::SwipeReader {

std::optional<SwipeShot> Read(const std::vector<SwipeSample>& S, double ScreenHeight) {
  if (S.size() < 2 || ScreenHeight <= 0) return std::nullopt;
  const V2 P0 = S.front().Position, Pn = S.back().Position;
  const V2 Chord = Pn.Sub(P0).Div(ScreenHeight);
  const double Len = Chord.Length();
  if (Len < MinLength || Chord.Y < MinUpward * Len) return std::nullopt;
  const double Duration = JsMath::Max(S.back().Time - S.front().Time, 1.0 / 60);
  const double Speed = JsMath::Max(Len / Duration, FlickSpeed(S, ScreenHeight));
  const double Power01 = Clamp01((Speed - SlowSpeed) / (FastSpeed - SlowSpeed));
  const V2 Dir = Chord.Div(Len);
  double Best = 0;
  for (size_t I = 1; I + 1 < S.size(); I++) {
    const V2 D = S[I].Position.Sub(P0).Div(ScreenHeight);
    const double Perp = D.X * Dir.Y - D.Y * Dir.X;  // + when the point is right of the chord
    if (std::fabs(Perp) > std::fabs(Best)) Best = Perp;
  }
  const double Bend = Best / Len;
  const double Curl = std::fabs(Bend) < CurlDeadZone ? 0 : Clamp(Bend / FullCurl, -1, 1);
  return SwipeShot{Pn, Power01, Curl};
}

double FlickSpeed(const std::vector<SwipeSample>& S, double ScreenHeight) {
  if (S.empty()) return 0;
  const double EndTime = S.back().Time;
  double Path = 0, Start = EndTime;
  for (size_t I = S.size() - 1; I > 0; I--) {
    Path += S[I].Position.Dist(S[I - 1].Position);
    Start = S[I - 1].Time;
    if (EndTime - Start >= FlickWindow) break;
  }
  return Path / ScreenHeight / JsMath::Max(EndTime - Start, 1.0 / 60);
}

}  // namespace Swerve::SwipeReader
