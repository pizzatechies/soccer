// Reading numbers out of saves and team files, which can hold anything.
#pragma once

#include <limits>
#include <string_view>
#include <vector>

#include "SwerveCore/Value.h"

namespace Swerve::ReadDetail {

/** The most a saved count may be: far above anything real, with room to add to it without overflowing. */
inline constexpr int MostCounted = 1'000'000'000;
/** The same for numbers the rules multiply or add up. */
inline constexpr int MostMultiplied = 1'000'000;

/** An object's field, or null if it isn't there. */
inline const Value& Field(const Value& V, std::string_view Key) {
  static const Value Missing;
  const Value* Found = V.Get(Key);
  return Found ? *Found : Missing;
}

/** An array's items; nothing for anything else. */
inline const std::vector<Value>& ItemsOf(const Value* V) {
  static const std::vector<Value> None;
  return V && V->IsArray() ? V->Items() : None;
}

/** What JavaScript's Number() makes of a field; NaN if it isn't there. */
inline double NumberOf(const Value& V, std::string_view Key) {
  const Value* Found = V.Get(Key);
  return Found ? Found->ToNumber() : std::numeric_limits<double>::quiet_NaN();
}

/** The whole part, brought into Min..Max (neither below 0); NaN gives Min. */
inline int ToCount(double X, int Min, int Max) { return !(X >= Min) ? Min : X >= Max ? Max : static_cast<int>(X); }

}  // namespace Swerve::ReadDetail
