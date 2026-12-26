#include <limits>
#include <numbers>

#include "SwerveCore/Camera.h"
#include "SwerveCore/JsMath.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::CameraTests {

constexpr double NaN = std::numeric_limits<double>::quiet_NaN();

SW_TEST("CameraFit", "fits the goal at any aspect") {
  for (const double Aspect : {0.45, 0.75, 1.78, 2.4})
    for (const double Distance : {16.0, 22.0, 32.0}) {
      Ctx.Row = "aspect " + std::to_string(Aspect) + ", " + std::to_string(Distance) + " m";
      const double Fov = CameraFit::VerticalFov(Aspect, 5, Distance);
      SW_TRUE(Fov >= CameraFit::MinFov);
      SW_TRUE(Fov <= CameraFit::MaxFov);
      if (Fov < CameraFit::MaxFov) SW_TRUE(JsMath::Tan(Fov * std::numbers::pi / 360) * Aspect * Distance >= 4.99);
    }
}

SW_TEST("CameraFit", "handles bad input") {
  SW_EQ(CameraFit::VerticalFov(0, 5, 18), 50.0);
  SW_EQ(CameraFit::VerticalFov(NaN, 5, 18), 50.0);
  SW_TRUE(CameraFit::AimFov(1.78, 6.26, 20, NaN) >= CameraFit::AimMinFov);
}

SW_TEST("CameraFit", "aims tighter in landscape and leaves portrait alone") {
  SW_TRUE(CameraFit::AimFov(1.78, 6.26, 28.3, 15.4) < CameraFit::MinFov);
  SW_NEAR(CameraFit::AimFov(0.5625, 6.26, 18.7, 23.1), CameraFit::VerticalFov(0.5625, 6.26, 18.7), 0.005);
}

}  // namespace Swerve::CameraTests
