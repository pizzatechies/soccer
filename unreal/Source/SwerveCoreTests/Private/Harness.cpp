#include "SwerveCoreTests/Harness.h"

#include <cmath>
#include <cstring>

namespace Swerve {

void TestContext::Fail(const char* File, int Line, const std::string& What) {
  const char* Short = File;
  for (const char* C = File; *C; C++)
    if (*C == '/' || *C == '\\') Short = C + 1;
  Failures.push_back(std::string(Short) + ":" + std::to_string(Line) + ": " + What + (Row.empty() ? "" : "  [" + Row + "]"));
}

std::vector<TestCase>& AllTests() {
  static std::vector<TestCase> Tests;
  return Tests;
}

int RunTests(std::string_view Filter, int Part, int Parts) {
  int Matched = 0, Passed = 0, Failed = 0;
  size_t Skipped = 0;
  constexpr size_t Shown = 8;
  for (const TestCase& Test : AllTests()) {
    const std::string Name = std::string(Test.Suite) + ": " + Test.Name;
    if (Name.find(Filter) == std::string::npos) continue;
    if (Matched++ % Parts != Part - 1) continue;
    TestContext Ctx;
    Test.Fn(Ctx);
    for (const std::string& Case : Ctx.SkippedCases) std::printf("  edge case, not checked: %s\n", Case.c_str());
    Skipped += Ctx.SkippedCases.size();
    if (Ctx.Failures.empty()) {
      Passed++;
      continue;
    }
    Failed++;
    std::printf("FAIL %s\n", Name.c_str());
    for (size_t I = 0; I < Ctx.Failures.size() && I < Shown; I++) std::printf("     %s\n", Ctx.Failures[I].c_str());
    if (Ctx.Failures.size() > Shown) std::printf("     and %zu more\n", Ctx.Failures.size() - Shown);
  }
  if (Matched == 0) {
    std::printf("no test matches \"%s\"\n", std::string(Filter).c_str());
    return 1;
  }
  std::printf("%d passed, %d failed, %zu skipped edge cases\n", Passed, Failed, Skipped);
  return Failed;
}

namespace HarnessDetail {

void ExpectNear(TestContext& Ctx, const char* File, int Line, const char* Text, double X, double Y, double Tolerance) {
  // Written so that NaN fails.
  if (!(std::fabs(X - Y) <= Tolerance))
    Ctx.Fail(File, Line, std::string(Text) + ": got " + Show(X) + ", expected " + Show(Y) + " within " + Show(Tolerance));
}

}  // namespace HarnessDetail
}  // namespace Swerve
