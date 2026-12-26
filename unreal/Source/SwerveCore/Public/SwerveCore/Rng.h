#pragma once

#include <cstdint>

#include "SwerveCore/Config.h"

namespace Swerve {

/** Small deterministic xorshift32 random source, so kicks, matches and seasons are reproducible. */
class SWERVECORE_API Rng {
public:
  explicit Rng(uint32_t Seed);
  uint32_t NextUInt();
  /** Uniform number in [0, 1). */
  double NextFloat();
  double Range(double Min, double Max);
  /** Whole number in [Min, Max). */
  int Int(int MinInclusive, int MaxExclusive);
  bool Chance(double P);
  /** Standard normal sample (Box-Muller). */
  double Gaussian();

private:
  uint32_t State;
};

}  // namespace Swerve
