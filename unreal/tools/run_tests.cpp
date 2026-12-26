// Runs the rules tests from the command line: run_tests [--fixtures <folder>] [part of a test's name]
#include <cstdio>
#include <string_view>

#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"

int main(int Argc, char** Argv) {
  std::string_view Filter;
  Swerve::SetFixtureDir(SW_FIXTURE_DIR);
  for (int I = 1; I < Argc; I++) {
    if (std::string_view(Argv[I]) == "--fixtures" && I + 1 < Argc) Swerve::SetFixtureDir(Argv[++I]);
    else Filter = Argv[I];
  }
  const int Failed = Swerve::RunTests(Filter);
  return Failed > 0 ? 1 : 0;
}
