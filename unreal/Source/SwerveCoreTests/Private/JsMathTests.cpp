#include <cmath>
#include <limits>

#include "SwerveCore/JsMath.h"
#include "SwerveCore/Text.h"
#include "SwerveCore/Value.h"
#include "SwerveCore/Vec.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::JsMathTests {

constexpr double NaN = std::numeric_limits<double>::quiet_NaN();

SW_TEST("JsMath", "round and hypot follow JavaScript") {
  SW_EQ(JsMath::Round(-2.5), -2.0);
  SW_EQ(JsMath::Round(2.5), 3.0);
  SW_EQ(JsMath::Round(-2.6), -3.0);
  SW_EQ(JsMath::Round(0.49999999999999994), 0.0);
  SW_EQ(JsMath::Hypot(3, 4), 5.0);
  SW_EQ(JsMath::Hypot(0, 0, 0), 0.0);
  // Values where the plain square root gives a different last digit.
  SW_EQ(JsMath::Hypot(0.9, 2.3), 2.4698178070456933);
  SW_EQ(JsMath::Hypot(-0.9, 2.3, 12.9), 13.134306224540374);
  SW_EQ(JsMath::Imul(20270101u, 2654435761u), 20270101u * 2654435761u);
}

SW_TEST("JsMath", "max, min and sign follow JavaScript for NaN") {
  SW_TRUE(std::isnan(JsMath::Max(NaN, 1)) && std::isnan(JsMath::Max(1, NaN)));
  SW_TRUE(std::isnan(JsMath::Min(NaN, 1)) && std::isnan(JsMath::Min(1, NaN)));
  SW_EQ(JsMath::Max(-3, 2), 2.0);
  SW_EQ(JsMath::Min(-3, 2), -3.0);
  SW_EQ(JsMath::Sign(-0.2), -1.0);
  SW_EQ(JsMath::Sign(0), 0.0);
  SW_TRUE(std::isnan(Clamp(NaN, 0, 1)));
}

SW_TEST("Value", "turns into a number the way JavaScript does") {
  SW_EQ(Value::FromNumber(2.5).ToNumber(), 2.5);
  SW_EQ(Value::FromBool(true).ToNumber(), 1.0);
  SW_EQ(Value::Null().ToNumber(), 0.0);
  SW_EQ(Value::FromString(" 83 ").ToNumber(), 83.0);
  SW_EQ(Value::FromString("-1.5e1").ToNumber(), -15.0);
  SW_EQ(Value::FromString("").ToNumber(), 0.0);
  for (const char* Bad : {"3x", "1 2", "nan", "inf", "0x", "."}) {
    Ctx.Row = Bad;
    SW_TRUE(std::isnan(Value::FromString(Bad).ToNumber()));
  }
  SW_TRUE(std::isnan(Value::Object().ToNumber()));
}

SW_TEST("Text", "trims what JavaScript trims") {
  SW_EQ(JsTrim("  a b\t\r\n"), std::string_view("a b"));
  SW_EQ(JsTrim("\xc2\xa0\xef\xbb\xbf\xe2\x80\xa8x\xe3\x80\x80"), std::string_view("x"));
  SW_EQ(JsTrim("\xc2\xa0 \t"), std::string_view(""));
  SW_EQ(JsTrim("\xc3\xa9"), std::string_view("\xc3\xa9"));
}

}  // namespace Swerve::JsMathTests
