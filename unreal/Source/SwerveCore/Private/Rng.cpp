#include "SwerveCore/Config.h"

#include "SwerveCore/Rng.h"

#include <numbers>

#include "SwerveCore/JsMath.h"

namespace Swerve {

Rng::Rng(uint32_t Seed) : State(Seed == 0 ? 0x9e3779b9u : Seed) {}

uint32_t Rng::NextUInt() {
  uint32_t X = State;
  X ^= X << 13;
  X ^= X >> 17;
  X ^= X << 5;
  State = X;
  return X;
}

double Rng::NextFloat() { return (NextUInt() >> 8) / 16777216.0; }

double Rng::Range(double Min, double Max) { return Min + (Max - Min) * NextFloat(); }

int Rng::Int(int MinInclusive, int MaxExclusive) {
  if (MaxExclusive <= MinInclusive) return MinInclusive;
  return MinInclusive + static_cast<int>(NextUInt() % static_cast<uint32_t>(MaxExclusive - MinInclusive));
}

bool Rng::Chance(double P) { return NextFloat() < P; }

double Rng::Gaussian() {
  const double U1 = JsMath::Max(NextFloat(), 1e-7);
  const double U2 = NextFloat();
  return JsMath::Sqrt(-2 * JsMath::Log(U1)) * JsMath::Cos(2 * std::numbers::pi * U2);
}

}  // namespace Swerve
