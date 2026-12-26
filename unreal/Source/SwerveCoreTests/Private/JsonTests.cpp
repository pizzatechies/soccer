#include "SwerveCoreTests/Fixtures.h"
#include "SwerveCoreTests/Harness.h"
#include "SwerveCoreTests/Json.h"

namespace Swerve::JsonTests {

SW_TEST("Json", "reads nested values and escapes") {
  std::string Err;
  const auto V = ParseJson(R"({"a":[1,-2.5e1,true,null],"b":{"c":"x\u00e9\n\ud83c\udfc6"}})", &Err);
  SW_REQUIRE(V.has_value());
  SW_EQ(V->Get("a")->Items().size(), 4);
  SW_EQ(*V->Get("a")->Items()[1].Number(), -25.0);
  SW_EQ(*V->Get("a")->Items()[2].Bool(), true);
  SW_TRUE(V->Get("a")->Items()[3].IsNull());
  SW_EQ(*V->Get("b")->Get("c")->String(), std::string("x\xc3\xa9\n\xf0\x9f\x8f\x86"));
  SW_TRUE(V->Get("z") == nullptr);
}

SW_TEST("Json", "reads numbers to the last digit") {
  std::string Err;
  const auto V = ParseJson("[0.1,2.7015115293406988,4294967295,-1e-7]", &Err);
  SW_REQUIRE(V.has_value());
  SW_EQ(*V->Items()[0].Number(), 0.1);
  SW_EQ(*V->Items()[1].Number(), 2.7015115293406988);
  SW_EQ(*V->Items()[2].Number(), 4294967295.0);
  SW_EQ(*V->Items()[3].Number(), -1e-7);
}

SW_TEST("Json", "reports broken text instead of crashing") {
  for (const char* Bad : {"", "{", "[1,]", "{\"a\" 1}", "nul", "[1] 2", "\"\\u12\"", "\"open", "[01x]", "[0x10]", "[1e999]", "-",
                          "version https://git-lfs.github.com/spec/v1\n"}) {
    std::string Err;
    Ctx.Row = Bad;
    SW_TRUE(!ParseJson(Bad, &Err).has_value() && !Err.empty());
  }
  // Far deeper than any fixture: an error, not a stack overflow.
  std::string Err;
  SW_TRUE(!ParseJson(std::string(100000, '['), &Err).has_value() && !Err.empty());
}

SW_TEST("Fixtures", "a missing or LFS pointer fixture fails and names the file") {
  const std::string Old = FixtureDir();
  const std::string Temp = MakeTempDirWith("rng.json", "version https://git-lfs.github.com/spec/v1\noid sha256:0\nsize 9\n");
  SetFixtureDir(Temp);
  for (const char* File : {"rng.json", "absent.json"}) {
    TestContext Scratch;
    SW_TRUE(LoadFixture(Scratch, File) == nullptr);
    SW_REQUIRE(Scratch.Failures.size() == 1);
    SW_TRUE(Scratch.Failures[0].find(File) != std::string::npos);
  }
  SetFixtureDir(Old);
  RemoveTempDir(Temp);
}

SW_TEST("Fixtures", "a difference is reported with its path") {
  std::string Err;
  const auto A = ParseJson(R"({"rows":[{"x":1,"s":"a"}],"n":null})", &Err);
  const auto B = ParseJson(R"({"rows":[{"x":1.00001,"s":"a"}],"n":null})", &Err);
  const auto C = ParseJson(R"({"rows":[{"x":1.0000001,"s":"a"}],"n":null})", &Err);
  const auto D = ParseJson(R"({"rows":[{"x":1,"s":"a","extra":1}],"n":0})", &Err);
  SW_REQUIRE(A && B && C && D);
  TestContext Close, Far, Shape;
  ExpectSame(Close, *A, *C, "f");
  SW_EQ(Close.Failures.size(), 0);
  ExpectSame(Far, *A, *B, "f");
  SW_REQUIRE(Far.Failures.size() == 1);
  SW_TRUE(Far.Failures[0].find("f.rows[0].x") != std::string::npos);
  // A missing field and a null that should be a number.
  ExpectSame(Shape, *A, *D, "f");
  SW_EQ(Shape.Failures.size(), 2);
  // An extra field on our side counts too.
  TestContext Extra;
  ExpectSame(Extra, *D, *A, "f");
  SW_EQ(Extra.Failures.size(), 2);
}

SW_TEST("Harness", "a filter that matches nothing is a failure") {
  SW_EQ(RunTests("no test has this name"), 1);
}

}  // namespace Swerve::JsonTests
