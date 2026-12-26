// The golden files: results saved from the TypeScript game by tools/golden.ts, which the port has to reproduce.
#pragma once

#include <string>
#include <string_view>

#include "SwerveCore/Ball.h"
#include "SwerveCore/Value.h"
#include "SwerveCore/Vec.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve {

void SetFixtureDir(std::string Dir);
const std::string& FixtureDir();

/** A golden file, or nullptr after recording a failure that names it. */
const Value* LoadFixture(TestContext& Ctx, const char* File);

/** True if this case is listed in known-edge-cases.json. It is then reported as skipped. */
bool SkipEdgeCase(TestContext& Ctx, const char* File, int Index);

/**
 * Compares two values field by field and records every difference with its path. Numbers may differ by 1e-6,
 * which still catches any difference between whole numbers. Both sides must have the same fields.
 */
void ExpectSame(TestContext& Ctx, const Value& Actual, const Value& Expected, const std::string& Path);

/** Vectors as the golden files store them, [x, y] and [x, y, z], and the ball as {p, v, spin}. */
Value ToValue(const V2& V);
Value ToValue(const V3& V);
Value ToValue(const BallState& S);
V2 ReadV2(const Value& V);
V3 ReadV3(const Value& V);

/** Writes one file into a new temporary folder and returns the folder; RemoveTempDir deletes it again. */
std::string MakeTempDirWith(const char* File, std::string_view Text);
void RemoveTempDir(const std::string& Dir);

}  // namespace Swerve
