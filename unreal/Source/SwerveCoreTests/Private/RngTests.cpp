#include "SwerveCore/Rng.h"
#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::RngTests {

SW_TEST("Rng", "is deterministic and in range") {
  Rng A(42), B(42);
  for (int I = 0; I < 100; I++) SW_EQ(A.NextUInt(), B.NextUInt());
  Rng R(7);
  for (int I = 0; I < 1000; I++) {
    const double F = R.NextFloat();
    SW_TRUE(F >= 0);
    SW_TRUE(F < 1);
    const int N = R.Int(3, 9);
    SW_TRUE(N >= 3);
    SW_TRUE(N < 9);
  }
  SW_TRUE(Rng(0).NextUInt() != 0);
}

SW_TEST("Golden", "rng") {
  const Value* Fixture = LoadFixture(Ctx, "rng.json");
  SW_REQUIRE(Fixture != nullptr);
  SW_EQ(Fixture->Items().size(), 5);
  for (const Value& Entry : Fixture->Items()) {
    const uint32_t Seed = static_cast<uint32_t>(*Entry.Get("seed")->Number());
    Ctx.Row = "seed " + std::to_string(Seed);
    Rng A(Seed), B(Seed), C(Seed), D(Seed);
    SW_EQ(Entry.Get("uints")->Items().size(), 1000);
    for (const Value& V : Entry.Get("uints")->Items()) SW_EQ(A.NextUInt(), *V.Number());
    for (const Value& V : Entry.Get("ints")->Items()) SW_EQ(B.Int(0, 7), *V.Number());
    for (const Value& V : Entry.Get("floats")->Items()) SW_EQ(C.Range(-1, 1), *V.Number());
    for (const Value& V : Entry.Get("gauss")->Items()) SW_NEAR(D.Gaussian(), *V.Number(), 1e-6);
  }
}

}  // namespace Swerve::RngTests
