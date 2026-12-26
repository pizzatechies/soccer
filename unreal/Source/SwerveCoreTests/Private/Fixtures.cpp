#include "SwerveCoreTests/Fixtures.h"

#include <cmath>
#include <cstdio>
#include <filesystem>
#include <map>
#include <memory>

#include "SwerveCoreTests/Json.h"

namespace Swerve::FixturesDetail {

static std::string& Dir() {
  static std::string Folder;
  return Folder;
}

static bool ReadFile(const std::string& Path, std::string& Out) {
  std::FILE* File = std::fopen(Path.c_str(), "rb");
  if (!File) return false;
  char Buffer[65536];
  size_t Read = 0;
  while ((Read = std::fread(Buffer, 1, sizeof Buffer, File)) > 0) Out.append(Buffer, Read);
  std::fclose(File);
  return true;
}

static const char* KindName(const Value& V) {
  switch (V.Kind()) {
    case Value::Type::Null: return "null";
    case Value::Type::Bool: return "a boolean";
    case Value::Type::Number: return "a number";
    case Value::Type::String: return "text";
    case Value::Type::Array: return "a list";
    default: return "an object";
  }
}

}  // namespace Swerve::FixturesDetail

namespace Swerve {

void SetFixtureDir(std::string InDir) { FixturesDetail::Dir() = std::move(InDir); }
const std::string& FixtureDir() { return FixturesDetail::Dir(); }

const Value* LoadFixture(TestContext& Ctx, const char* File) {
  static std::map<std::string, std::unique_ptr<Value>> Loaded;
  const std::string Path = FixtureDir() + "/" + File;
  if (const auto Found = Loaded.find(Path); Found != Loaded.end()) return Found->second.get();
  std::string Text, Why;
  if (!FixturesDetail::ReadFile(Path, Text)) {
    Ctx.Fail(__FILE__, __LINE__, "can't open golden file " + Path);
    return nullptr;
  }
  auto Parsed = ParseJson(Text, &Why);
  if (!Parsed) {
    if (Text.rfind("version https://git-lfs", 0) == 0) Why = "it is a Git LFS pointer; run: git lfs pull";
    Ctx.Fail(__FILE__, __LINE__, "can't read golden file " + Path + ": " + Why);
    return nullptr;
  }
  return (Loaded[Path] = std::make_unique<Value>(std::move(*Parsed))).get();
}

bool SkipEdgeCase(TestContext& Ctx, const char* File, int Index) {
  const Value* List = LoadFixture(Ctx, "known-edge-cases.json");
  if (!List) return false;
  for (const Value& Entry : List->Items()) {
    const Value *InFile = Entry.Get("file"), *At = Entry.Get("index"), *Reason = Entry.Get("reason");
    if (!InFile || !At || InFile->String() != File || At->Number() != Index) continue;
    Ctx.SkippedCases.push_back(std::string(File) + " " + std::to_string(Index) + ": " + (Reason ? Reason->String().value_or("") : ""));
    return true;
  }
  return false;
}

void ExpectSame(TestContext& Ctx, const Value& Actual, const Value& Expected, const std::string& Path) {
  if (Actual.Kind() != Expected.Kind()) {
    Ctx.Fail(__FILE__, __LINE__, Path + ": got " + FixturesDetail::KindName(Actual) + ", expected " + FixturesDetail::KindName(Expected));
    return;
  }
  switch (Expected.Kind()) {
    case Value::Type::Null: return;
    case Value::Type::Bool:
      HarnessDetail::ExpectEqual(Ctx, __FILE__, __LINE__, Path.c_str(), *Actual.Bool(), *Expected.Bool());
      return;
    case Value::Type::Number:
      HarnessDetail::ExpectNear(Ctx, __FILE__, __LINE__, Path.c_str(), *Actual.Number(), *Expected.Number(), 1e-6);
      return;
    case Value::Type::String:
      HarnessDetail::ExpectEqual(Ctx, __FILE__, __LINE__, Path.c_str(), *Actual.String(), *Expected.String());
      return;
    case Value::Type::Array: {
      const size_t N = Expected.Items().size();
      HarnessDetail::ExpectEqual(Ctx, __FILE__, __LINE__, (Path + " length").c_str(), Actual.Items().size(), N);
      for (size_t I = 0; I < N && I < Actual.Items().size(); I++)
        ExpectSame(Ctx, Actual.Items()[I], Expected.Items()[I], Path + "[" + std::to_string(I) + "]");
      return;
    }
    case Value::Type::Object:
      for (const std::string& Key : Expected.Keys()) {
        const Value* Ours = Actual.Get(Key);
        if (Ours) ExpectSame(Ctx, *Ours, *Expected.Get(Key), Path + "." + Key);
        else Ctx.Fail(__FILE__, __LINE__, Path + "." + Key + ": missing");
      }
      for (const std::string& Key : Actual.Keys())
        if (!Expected.Get(Key)) Ctx.Fail(__FILE__, __LINE__, Path + "." + Key + ": not in the golden file");
      return;
  }
}

Value ToValue(const V2& V) { return Value::Array({Value::FromNumber(V.X), Value::FromNumber(V.Y)}); }
Value ToValue(const V3& V) { return Value::Array({Value::FromNumber(V.X), Value::FromNumber(V.Y), Value::FromNumber(V.Z)}); }
Value ToValue(const BallState& S) { return Value::Object().Set("p", ToValue(S.P)).Set("v", ToValue(S.V)).Set("spin", ToValue(S.Spin)); }

V2 ReadV2(const Value& V) { return {*V.Items()[0].Number(), *V.Items()[1].Number()}; }
V3 ReadV3(const Value& V) { return {*V.Items()[0].Number(), *V.Items()[1].Number(), *V.Items()[2].Number()}; }

std::string MakeTempDirWith(const char* File, std::string_view Text) {
  static int Count = 0;
  std::error_code Ignored;
  const auto Folder = std::filesystem::temp_directory_path(Ignored) /
      ("swerve-tests-" + std::to_string(reinterpret_cast<uintptr_t>(&Count) & 0xffffff) + "-" + std::to_string(Count++));
  std::filesystem::create_directories(Folder, Ignored);
  if (std::FILE* Out = std::fopen((Folder / File).string().c_str(), "wb")) {
    std::fwrite(Text.data(), 1, Text.size(), Out);
    std::fclose(Out);
  }
  return Folder.string();
}

void RemoveTempDir(const std::string& TempDir) {
  std::error_code Ignored;
  if (TempDir.find("swerve-tests-") != std::string::npos) std::filesystem::remove_all(TempDir, Ignored);
}

}  // namespace Swerve
