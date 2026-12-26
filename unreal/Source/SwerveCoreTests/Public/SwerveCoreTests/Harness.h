// A test registry with no library behind it, so the same tests run from the command line and inside Unreal.
#pragma once

#include <concepts>
#include <cstdio>
#include <string>
#include <string_view>
#include <type_traits>
#include <utility>
#include <vector>

namespace Swerve {

/** What one test has found. Every test gets its own, named Ctx. */
struct TestContext {
  std::vector<std::string> Failures;
  /** Golden cases left out because they are listed in known-edge-cases.json. */
  std::vector<std::string> SkippedCases;
  /** Set it to the case being checked; failures mention it. */
  std::string Row;

  void Fail(const char* File, int Line, const std::string& What);
};

struct TestCase {
  const char* Suite;
  const char* Name;
  void (*Fn)(TestContext&);
};

std::vector<TestCase>& AllTests();

struct TestRegistrar {
  TestRegistrar(const char* Suite, const char* Name, void (*Fn)(TestContext&)) { AllTests().push_back({Suite, Name, Fn}); }
};

/**
 * Runs the tests whose "suite: name" contains the filter and prints the result. Returns how many failed; 1 if none matched.
 * To share the work between programs, give each one its own part, from 1 to Parts: together they run every test once.
 */
int RunTests(std::string_view Filter, int Part = 1, int Parts = 1);

namespace HarnessDetail {

template <typename T>
std::string Show(const T& V) {
  if constexpr (std::is_same_v<T, bool>) {
    return V ? "true" : "false";
  } else if constexpr (std::is_enum_v<T>) {
    return "enum " + std::to_string(static_cast<long long>(V));
  } else if constexpr (std::is_integral_v<T>) {
    return std::to_string(V);
  } else if constexpr (std::is_floating_point_v<T>) {
    char Buffer[40];
    std::snprintf(Buffer, sizeof Buffer, "%.17g", static_cast<double>(V));
    return Buffer;
  } else if constexpr (std::is_convertible_v<T, std::string_view>) {
    return "\"" + std::string(std::string_view(V)) + "\"";
  } else if constexpr (requires { V.begin(); V.end(); }) {
    std::string Text = "[";
    for (const auto& Item : V) Text += (Text.size() > 1 ? ", " : "") + Show(Item);
    return Text + "]";
  } else if constexpr (requires { V.X; V.Y; V.Z; }) {
    return "(" + Show(V.X) + ", " + Show(V.Y) + ", " + Show(V.Z) + ")";
  } else {
    return "a value";
  }
}

template <typename T>
inline constexpr bool bIsWhole = std::is_integral_v<T> && !std::is_same_v<T, bool>;

template <typename A, typename B>
bool Same(const A& X, const B& Y) {
  if constexpr (bIsWhole<A> && bIsWhole<B>) return std::cmp_equal(X, Y);
  else return X == Y;
}

template <typename A, typename B>
void ExpectEqual(TestContext& Ctx, const char* File, int Line, const char* Text, const A& X, const B& Y) {
  if (!Same(X, Y)) Ctx.Fail(File, Line, std::string(Text) + ": got " + Show(X) + ", expected " + Show(Y));
}

void ExpectNear(TestContext& Ctx, const char* File, int Line, const char* Text, double X, double Y, double Tolerance);

}  // namespace HarnessDetail
}  // namespace Swerve

#define SW_JOIN_IMPL(A, B) A##B
#define SW_JOIN(A, B) SW_JOIN_IMPL(A, B)
#define SW_TEST_IMPL(Id, Suite, Name)                                                                        \
  static void SW_JOIN(SwTest, Id)(::Swerve::TestContext & Ctx);                                              \
  static const ::Swerve::TestRegistrar SW_JOIN(SwTestEntry, Id)(Suite, Name, &SW_JOIN(SwTest, Id));          \
  static void SW_JOIN(SwTest, Id)([[maybe_unused]] ::Swerve::TestContext & Ctx)

/** SW_TEST("Suite", "what it checks") { ... } */
#define SW_TEST(Suite, Name) SW_TEST_IMPL(__COUNTER__, Suite, Name)
#define SW_TRUE(...) do { if (!(__VA_ARGS__)) Ctx.Fail(__FILE__, __LINE__, #__VA_ARGS__); } while (false)
#define SW_EQ(Actual, ...) ::Swerve::HarnessDetail::ExpectEqual(Ctx, __FILE__, __LINE__, #Actual, Actual, __VA_ARGS__)
#define SW_NEAR(Actual, Expected, Tolerance) ::Swerve::HarnessDetail::ExpectNear(Ctx, __FILE__, __LINE__, #Actual, Actual, Expected, Tolerance)
/** Ends the test if it doesn't hold. */
#define SW_REQUIRE(...) do { if (!(__VA_ARGS__)) { Ctx.Fail(__FILE__, __LINE__, #__VA_ARGS__); return; } } while (false)
