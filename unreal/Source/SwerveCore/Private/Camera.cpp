#include "SwerveCore/Config.h"

#include "SwerveCore/Camera.h"

#include <cmath>
#include <numbers>

#include "SwerveCore/JsMath.h"

namespace Swerve::CameraFit {

std::optional<double> Fit(double Aspect, double HalfWidth, double Distance) {
  if (!(Aspect > 0.01) || !(Distance > 0.01) || !(HalfWidth > 0) || !std::isfinite(Aspect)) return std::nullopt;
  return JsMath::Atan(HalfWidth / Distance / Aspect) * 360 / std::numbers::pi;
}

double VerticalFov(double Aspect, double HalfWidth, double Distance) {
  const std::optional<double> Fov = Fit(Aspect, HalfWidth, Distance);
  return Fov ? JsMath::Max(MinFov, JsMath::Min(MaxFov, *Fov)) : DefaultFov;
}

double AimFov(double Aspect, double HalfWidth, double Distance, double SpanDegrees) {
  const std::optional<double> Fitted = Fit(Aspect, HalfWidth, Distance);
  if (!Fitted) return DefaultFov;
  double Fov = *Fitted;
  if (SpanDegrees > 0 && std::isfinite(SpanDegrees)) Fov = JsMath::Max(Fov, SpanDegrees * SpanToFov);
  return JsMath::Max(AimMinFov, JsMath::Min(MaxFov, Fov));
}

}  // namespace Swerve::CameraFit
