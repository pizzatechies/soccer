// Runs the rules tests from the command line: run_tests [--fixtures <folder>] [--part 1/3] [part of a test's name]
#include <cstdio>
#include <string_view>

#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"

int main(int Argc, char** Argv) {
  std::string_view Filter;
  int Part = 1, Parts = 1;
  Swerve::SetFixtureDir(SW_FIXTURE_DIR);
  for (int I = 1; I < Argc; I++) {
    if (std::string_view(Argv[I]) == "--fixtures" && I + 1 < Argc) Swerve::SetFixtureDir(Argv[++I]);
    else if (std::string_view(Argv[I]) == "--part" && I + 1 < Argc) {
      if (std::sscanf(Argv[++I], "%d/%d", &Part, &Parts) != 2 || Part < 1 || Part > Parts) {
        std::printf("--part takes a number out of a number, such as 1/3\n");
        return 1;
      }
    } else Filter = Argv[I];
  }
  const int Failed = Swerve::RunTests(Filter, Part, Parts);
  return Failed > 0 ? 1 : 0;
}
