# SwerveCore C++ Port Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Port Swerve FC's game rules (`src/core/`) to a plain C++20 module that Unreal can build, proven to match the TypeScript game by its own tests and golden files, plus the hand-off notes for the owner's PC.

**Architecture:** `tools/golden.ts` writes JSON fixtures from the TypeScript code. The `unreal/` folder of the same repo holds `Source/SwerveCore` (the port, one file per TypeScript file) and `Source/SwerveCoreTests` (ported tests, a JSON reader and fixture checks, in a small registry that a command-line runner uses here and an Unreal automation test will use on the PC). Every task ports a layer and passes that layer's tests and fixtures before the next one starts.

**Tech Stack:** TypeScript + tsx (fixtures); C++20, CMake 3.28, g++ 13.3 and clang++ 18 (port); Git LFS.

**Spec:** `docs/superpowers/specs/2026-12-26-unreal-rebuild-design.md`. Behaviour source of truth: `src/core/**` at the commit this plan is on. Fixture list: "Proving the port matches" in `docs/unreal-rebuild.md`.

## Global Constraints

- `Source/SwerveCore/` is plain C++20 using only the standard library: no Unreal types, no exceptions, no RTTI, no shadowed names.
- Every build uses `-std=c++20 -fno-exceptions -fno-rtti -Wall -Wextra -Wshadow -Werror` (CMake `CXX_EXTENSIONS OFF`).
- No test library. The JSON **parser** lives in `Source/SwerveCoreTests/` only, never in `Source/SwerveCore/`.
- Discrete results match exactly; decimals within `1e-6`; whole matches are checked statistically. A discrete mismatch traced to a last-digit maths difference at a threshold is listed as a known edge case; any other mismatch is a bug to fix.
- Every test in `src/core/**/test/` is ported (113 `it` / `it.each` blocks: keeper 6, difficulty 6, misc 27, solver 5, shot 12, career 25, match 32).
- The three.js game's behaviour does not change: `src/` is not edited.
- The repository is public: no real club or player names, no secrets, no third-party assets we can't redistribute. No model names in commits or files.
- Everything goes in `pizzatechies/soccer` on branch `claude/tender-euler-2hl1g6`, the Unreal project in `unreal/`.

## Review Focus

1. **Team files with accents or emoji in names.** A player expects the same 24-character name the web game shows, never a broken character. (Test in Task 8.)
2. **Phones fuse multiply-add.** ARM64 clang would change last digits, so the same kick could end differently on a phone than here. (The `clang-fma` build in `tools/check.sh`, Task 2.)
3. **Missing fixtures, or Git LFS pointer files in their place, on the PC.** The runner names the file and fails; it doesn't crash or pass with nothing checked. (Test in Task 2.)
4. **Unreal merges .cpp files into one unit and defines macros named `check`, `verify`, `ensure`, `TEXT` and `PI`.** File-local helpers and names must survive both. (The `unity-macros` build in `tools/check.sh`, Task 2.)
5. **A saved career whose market or squad entries are junk** (wrong types, missing fields). The career is repaired or dropped exactly as the web game does it, never crashes. (Test in Task 8.)

## Porting rules (apply to every task)

- **Files.** `src/core/x.ts` → `Public/SwerveCore/X.h` + `Private/X.cpp`; `match/` → `Match/`, `career/` → `Career/`. `match/ball.ts` → `Match/MatchBall`, `match/club.ts` → `Match/Clubs`, `career/career.ts` splits into `Career/CareerTypes.h`, `Career/Transfers` and `Career/CareerRules`. Port top to bottom, in the same order, keeping the comments that explain a rule.
- **Names.** Everything is in `namespace Swerve`. Same names, PascalCase (`nextUInt` → `NextUInt`, `ballPos` → `BallPos`), booleans get a `b` prefix (`isGoal` → `bIsGoal`). A TypeScript object used as a namespace (`BallPhysics`, `Difficulty`, `CareerRules`, …) is a C++ namespace of the same name. The function `ball()` is `MakeBall`, `capsule()` is `MakeCapsule`, `shotSetup()` and `matchConfig()` are default member initialisers.
- **Exports.** Public classes and free functions carry `SWERVECORE_API`; CMake defines it empty, Unreal defines it for the module.
- **File-local helpers** go in a named namespace per file (`namespace Swerve::ShotDetail`), never an anonymous one, so merged builds don't clash. No identifier is named `check`, `verify`, `ensure`, `TEXT` or `PI`; use `std::numbers::pi`.
- **Every `.cpp`** includes `SwerveCore/Config.h` first.
- **Types.** `number` is `double`, except ids, counts, indices, goals, coins, rounds and other values TypeScript only treats as whole numbers, which are `int`; seeds and `>>> 0` values are `uint32_t`. `x | null` is `std::optional`, except lookups into live lists, which return a pointer or `nullptr` (`Clubs::ById`, `Transfers::Find`, `CareerRules::UserFixture`).
- **String unions** become `enum class` in the same order, each with `const char* ToString(...)` returning the TypeScript string exactly (fixtures use those strings).
- **`unknown`** becomes `const Value&` (Task 2). A port that takes junk must return what the TypeScript returns for the same junk.
- **Sorting.** Every `.sort()` is `std::stable_sort` over a vector in the same insertion order. A `Map` that is iterated keeps insertion order.
- **Maths.** All maths functions go through `JsMath::` (Task 2), never `std::` directly.
- **Tests.** Each `it(name)` becomes `SW_TEST("<describe>", "<it>")` with the same assertions; `it.each` is one test looping over its rows, with the row in the failure message. `toBe` and `toEqual` are exact. `toBeCloseTo(x, d)` is `SW_NEAR(a, x, 0.5 * pow(10, -d))` (default `d` is 2).

## Fixture comparison and edge cases

- Fixtures live in `unreal/Tests/Golden/*.json`, written there by the generator and never edited by hand.
- `Tests/Golden/known-edge-cases.json` starts as `[]`. Each entry is `{ "file": "shots.json", "index": 17, "reason": "..." }`; that case is skipped and printed by name.
- Measured here: glibc and the browser engine differ in the last digit in about 3% of `sin`/`cos`, 10% of `exp` and 18% of `atan2` calls. So when a case fails: find the first value that differs. If it is a last digit from one `JsMath` function and 1% or less of that fixture's cases fail for that reason, list them. If more fail, replace that one `JsMath` function with fdlibm 5.3's version (keep its notice) so every platform agrees. Anything else is a porting bug.

---

### Task 1: Golden file generator

**Files:**
- Create: `tools/golden.ts`
- Modify: `package.json` (dev dependency `tsx`, script `"golden": "tsx tools/golden.ts"`), `package-lock.json`

**Interfaces:**
- Produces: `npm run golden -- <outDir>` writes the eight files below (default folder `unreal/Tests/Golden`). Vectors are `[x, y, z]`, `crossing` is `[x, y]` or `null`, enums are their TypeScript strings, field names are the TypeScript names.

| File | Contents |
|---|---|
| `rng.json` | For seeds 0, 1, 42, 123456789, 4294967295: `{seed, uints, ints, floats, gauss}`. Each list comes from its own fresh `Rng(seed)`: 1,000 `nextUInt()`, then 100 each of `int(0, 7)`, `range(-1, 1)`, `gaussian()`. |
| `solver.json` | Every combination of ball spots (0,R,-20), (-8,R,-22), (10,R,-26), (0,R,-11); aims x ∈ {-3.4,-1.8,0,1.8,3.4}, y ∈ {0.3,1.2,2.2}, z = 0; power ∈ {0,0.5,1}; curl ∈ {-1,-0.4,0,0.4,1}: `{ball, target, power, curl, launch: {p, v, spin}}`, speed from `speedFor(power)`. 900 entries. |
| `shots.json` | For i in 0..499: one `rng = new Rng(1000 + i)`; `goals = i % 31`; `plan = Difficulty.plan(goals, rng)`; `setup = Difficulty.toSetup(plan, rng)`; `side = rng.chance(0.5) ? 1 : -1`; `target = (side * rng.range(1.4, 3.9), rng.range(0.1, 2.7), 0)` (aimed away from the keeper, or there are too few goals); `power = rng.nextFloat()`; `curl = rng.range(-1, 1)`; solve, `kick`, `runToEnd()`. Record `{seed, goals, target, power, curl, report, events, time}`. |
| `difficulty.json` | For seeds 1, 2, 3, one `Rng` per seed: `plan(goals, rng)` for goals 0 to 30 in order, each with `wall = buildWall(plan.ballPos, plan.wallCount)`. |
| `run.json` | 25 runs of 20 kicks, each a new `RunState`. Even runs take the 500 reports of `shots.json` in order (run k starts at report 20k): goal → `registerGoal`, otherwise `registerMiss`. Odd runs miss kicks 0 and 13 and otherwise take the goals of `shots.json` in turn, carrying on where the last odd run stopped, so streaks, multipliers and the earned life come up. Record `{shot, result, state}` per kick: the report's index (-1 for a miss), the `GoalResult` (or `null`) and the whole run state. After run k: `dayKey = 20270101 + k`, `Progression.apply` on one `SaveData` that starts as `newSave()` and carries through; record the rewards and the save after it. |
| `daily.json` | `forDay` for every date of 2027: `{dayKey, kind, goal, reward, text}`. 365 entries. |
| `match.json` | Seeds 1, 7, 2024 with `{userControlled: false}`: every 30th step of the first 600 (plus step 0): `phase, clock, score, owner, ball {p, v}`, and each player's `pos` and `vel`. Also every event of those 600 steps: `{step, kind, team, player}`. |
| `career.json` | `{seasons, repairCases}`; the repair cases are described in Task 8. Seasons are seeds 12345 and 98765: `create(seed)`, then for rounds 0 to 13: record the user fixture; on rounds 3 and 8 `Transfers.buy(c, c.market[0].id, 1000000)`; on round 5 `Transfers.sell` the last squad player who isn't a starter; `recordUser(c, (round * 3) % 4, (round * 5) % 3)`; `finishRound(c)`; `ensureMarket(c)`; record the transfer results, round results, both tables and the market. Then `endSeason(c)` and record the summary and the whole career data after it. |

- [ ] **Step 1:** Add `tsx` and the script, and write `tools/golden.ts` to the table above, importing only from `src/core`. End by printing each file's name and entry count.
- [ ] **Step 2:** Run it twice into two folders in the scratchpad. Run: `npm run golden -- <a> && npm run golden -- <b> && diff -r <a> <b>`. Expected: no differences; entry counts, in table order: 5, 900, 500, 93, 25, 365, 3, 2.
- [ ] **Step 3:** Check the fixtures exercise the rules. `shots.json` must hold at least one of every `MissKind` except `none` and at least 100 goals; `career.json` must hold at least one `ok` transfer. If not, change the sampling in the table (and this plan) rather than hand-editing a fixture.
- [ ] **Step 4:** Run `npx vitest run` and `npx tsc --noEmit`. Expected: 152 passed, no errors.
- [ ] **Step 5:** Commit `package.json package-lock.json tools/golden.ts` as "Golden files: write JSON fixtures from the game rules" and push.

---

### Task 2: Unreal folder, build, test harness, maths and random numbers

**Files (under `unreal/`, as are all paths from here on unless they say otherwise):**
- Create: `.gitattributes`, `.gitignore`, `README.md`, `CMakeLists.txt`, `tools/run_tests.cpp`, `tools/check.sh`, `tools/unreal_macros.h`
- Create: `Source/SwerveCore/Public/SwerveCore/{Config,JsMath,Value,Vec,Rng,Pitch}.h`, `Source/SwerveCore/Private/{JsMath,Value,Vec,Rng}.cpp`
- Create: `Source/SwerveCoreTests/Public/SwerveCoreTests/{Harness,Json,Fixtures}.h`, `Source/SwerveCoreTests/Private/{Harness,Json,Fixtures,JsonTests,JsMathTests,RngTests}.cpp`
- Create: `Tests/Golden/known-edge-cases.json` (the fixtures are there from Task 1)

**Interfaces:**
- Produces, `Config.h`: `#pragma clang fp contract(off)` / `#pragma fp_contract(off)` for clang / MSVC, and an empty `SWERVECORE_API` if it isn't defined.
- Produces, `JsMath.h` (`namespace Swerve::JsMath`): `double Hypot(double, double)`, `double Hypot(double, double, double)`, `double Round(double)` (halves go up, so `Round(-2.5) == -2`), `double Sign(double)`, `uint32_t Imul(uint32_t, uint32_t)`, and `Sin Cos Tan Atan Atan2 Exp Log Pow Sqrt Floor` as thin wrappers over `std::`.
- Produces, `Value.h`: `struct Value` — a JSON-shaped value (null, bool, number, string, array, object with keys in order) standing for TypeScript's `unknown`. `Kind()`, `bool IsX()` for each kind, `const Value* Get(std::string_view Key) const` (nullptr if absent or not an object), `const std::vector<Value>& Items() const` (empty if not an array), `std::optional<double> Number() const`, `std::optional<std::string> String() const`, `std::optional<bool> Bool() const`, `double ToNumber() const` (what JavaScript's `Number()` gives for a number, bool, null or decimal string; NaN for anything else), and factory functions (`Value::Null()`, …) to build one.
- Produces, `Vec.h`: `struct V2`, `struct V3` with `X, Y, Z` and the methods of `vec.ts`. `Rng.h`: `class Rng` with `explicit Rng(uint32_t Seed)`, `NextUInt`, `NextFloat`, `Range`, `Int`, `Chance`, `Gaussian`.
- Produces, `Harness.h`: `struct TestContext { std::vector<std::string> Failures; }` (each test gets one, named `Ctx`); `struct TestCase { const char* Suite; const char* Name; void (*Fn)(TestContext&); }`; `std::vector<TestCase>& AllTests()`; `int RunTests(std::string_view Filter)` (prints each failure with file and line, then `N passed, M failed, K skipped edge cases`; returns the number failed, and 1 if the filter matched nothing); macros `SW_TEST`, `SW_TRUE`, `SW_EQ`, `SW_NEAR`, `SW_REQUIRE` (returns from the test).
- Produces, `Json.h`: `std::optional<Value> ParseJson(std::string_view Text, std::string* Error)`, numbers read with `std::from_chars`. `Fixtures.h`: `void SetFixtureDir(std::string)`, `const std::string& FixtureDir()`, `std::string MakeTempDirWith(const char* File, std::string_view Text)`, `const Value* LoadFixture(TestContext&, const char* File)` (on a missing or unreadable file, records a failure naming it and returns nullptr), `bool IsEdgeCase(const char* File, int Index)`, `void ExpectSame(TestContext&, const Value& Actual, const Value& Expected, const std::string& Path)` (deep compare: whole numbers, strings, bools exact; others within 1e-6; the path names the field).

- [ ] **Step 1:** `unreal/.gitattributes`: Git LFS for `*.uasset *.umap *.fbx *.glb *.blend *.png *.tga *.exr *.wav *.ogg *.mp4` (this folder only). `unreal/.gitignore`: Unreal's `/Binaries/ /DerivedDataCache/ /Intermediate/ /Saved/`, `/Content/ThirdParty/`, `/.cmake-build/` (not `build/`: on Windows that would also hide Unreal's `Build/`), and `*.keystore *.jks *.p12 keystore.properties`. `unreal/README.md`: what the folder is, the folder layout, and `tools/check.sh`.
- [ ] **Step 2:** `CMakeLists.txt`: library `SwerveCore` (globbed from its folders), executable `run_tests` built straight from the test sources plus `tools/run_tests.cpp` (not a static library, which would drop the self-registering tests), with `SW_FIXTURE_DIR` defined as the absolute `Tests/Golden` path and overridable by `run_tests --fixtures <dir>`; `run_tests <filter>` runs matching tests.
- [ ] **Step 3:** `tools/check.sh` configures, builds and runs all tests in four builds at the same time, prints each one's result and fails if any fails: `release` (g++ `-O2`), `sanitize` (g++ `-g -O1 -fsanitize=address,undefined -fno-sanitize-recover=all`), `clang-fma` (clang++ `-O2 -march=x86-64-v3 -ffp-contract=on`), `unity-macros` (`CMAKE_UNITY_BUILD=ON`, every file compiled with `-include tools/unreal_macros.h`, which defines `check(x)`, `verify(x)`, `ensure(x)`, `TEXT(x)` and `PI` the way Unreal does).
- [ ] **Step 4:** Write the failing harness and JSON tests:

```cpp
SW_TEST("Json", "reads nested values and escapes") {
  std::string Err;
  auto V = ParseJson(R"({"a":[1,-2.5e1,true,null],"b":{"c":"x\u00e9\n"}})", &Err);
  SW_REQUIRE(V.has_value());
  SW_EQ(V->Get("a")->Items().size(), size_t{4});
  SW_EQ(*V->Get("a")->Items()[1].Number(), -25.0);
  SW_EQ(*V->Get("b")->Get("c")->String(), std::string("x\xc3\xa9\n"));
}
SW_TEST("Json", "reports broken text instead of crashing") {
  std::string Err;
  for (const char* Bad : {"", "{", "[1,]", "{\"a\" 1}", "nul", "version https://git-lfs.github.com/spec/v1\n"})
    SW_TRUE(!ParseJson(Bad, &Err).has_value() && !Err.empty());
}
SW_TEST("Fixtures", "a missing or LFS pointer fixture fails and names the file") {
  const std::string Old = FixtureDir();
  SetFixtureDir(MakeTempDirWith("rng.json", "version https://git-lfs.github.com/spec/v1\noid sha256:0\nsize 9\n"));
  for (const char* File : {"rng.json", "absent.json"}) {
    TestContext Scratch;
    SW_TRUE(LoadFixture(Scratch, File) == nullptr);
    SW_REQUIRE(Scratch.Failures.size() == 1);
    SW_TRUE(Scratch.Failures[0].find(File) != std::string::npos);
  }
  SetFixtureDir(Old);
}
SW_TEST("JsMath", "round and hypot follow JavaScript") {
  SW_EQ(JsMath::Round(-2.5), -2.0); SW_EQ(JsMath::Round(2.5), 3.0); SW_EQ(JsMath::Round(0.49999999999999994), 0.0);
  SW_EQ(JsMath::Hypot(3, 4), 5.0); SW_EQ(JsMath::Hypot(0, 0, 0), 0.0);
  SW_EQ(JsMath::Imul(20270101u, 2654435761u), 20270101u * 2654435761u);
}
```

- [ ] **Step 5:** Run `cmake -B .cmake-build/release && cmake --build .cmake-build/release`. Expected: FAIL, headers not found.
- [ ] **Step 6:** Implement the harness, `Value`, `Json`, `Fixtures`, `JsMath` and `run_tests.cpp`. `Hypot` must be the browser engine's algorithm (checked: 200,000 of 200,000 match): `m` = largest absolute value (0 → return 0); then for each value in order `n = |v| / m; y = n*n - comp; t = sum + y; comp = (t - sum) - y; sum = t;` and return `sqrt(sum) * m`.
- [ ] **Step 7:** Port `vec`, `rng` and `pitch`; port the `Rng` tests from `misc.test.ts`. Write `SW_TEST("Golden", "rng")`: every list in `rng.json` equals the port's exactly for `uints` and `ints`, and with `SW_EQ` (not 1e-6) for `floats`; `gauss` within 1e-6.
- [ ] **Step 8:** Run `tools/check.sh`. Expected: all four builds pass, 0 failed.
- [ ] **Step 9:** Commit "Rules module: build, test harness, vectors and random numbers", push.

---

### Task 3: Ball flight, swipe, solver and camera fit

**Files:** `Public/SwerveCore/{Ball,Swipe,Solver,Camera}.h` + `Private/`; tests `Source/SwerveCoreTests/Private/{BallTests,SwipeTests,SolverTests,CameraTests}.cpp`

**Interfaces:**
- Consumes: Task 2.
- Produces: `struct BallState { V3 P, V, Spin; }`, `BallState MakeBall(V3 P = {}, V3 V = {}, V3 Spin = {})`, `namespace BallPhysics` (constants, `Acceleration`, `Step`), `struct Capsule`, `MakeCapsule`, `struct Contact { V3 Normal; double Depth; }`, `namespace Collide` (`ClosestPointOnSegment`, `std::optional<Contact> SphereCapsule`, `Bounce`); `namespace SwipeReader` (`std::optional<SwipeShot> Read(const std::vector<SwipeSample>&, double ScreenHeight)`, `FlickSpeed`); `namespace ShotSolver` (`SpeedFor`, `ClampTarget`, `SpinFor`, `BallState Solve(V3 BallPos, V3 Target, double Speed, double Curl)`, `CrossingAt`); `namespace CameraFit`.

- [ ] **Step 1:** Port the `BallPhysics`, `SwipeReader` and `CameraFit` tests from `misc.test.ts` and all of `solver.test.ts`. Write `SW_TEST("Golden", "solver")` comparing `Solve(...)` to every entry of `solver.json` with `ExpectSame`.
- [ ] **Step 2:** Build. Expected: FAIL, headers not found.
- [ ] **Step 3:** Port the four files.
- [ ] **Step 4:** Run `tools/check.sh`. Expected: 0 failed in all four builds, 900 solver entries checked.
- [ ] **Step 5:** Commit "Rules module: ball flight, swipes, shot solver and camera fit", push.

---

### Task 4: Free kicks — keeper, shot simulator, difficulty

**Files:** `Public/SwerveCore/{Keeper,Shot,Difficulty}.h` + `Private/`; tests `{TestUtil.h,TestUtil.cpp,KeeperTests,ShotTests,DifficultyTests}.cpp`

**Interfaces:**
- Consumes: Tasks 2–3.
- Produces: `struct KeeperSkill`, `struct KeeperPose`, `class KeeperBrain` (constructor `(KeeperSkill, double HomeX, std::optional<Rng>)`); `struct WallPlayer`, `struct Target`, `struct ShotSetup` (its `std::optional<KeeperBrain> Keeper` is owned by the setup and updated in place), `enum class ShotEventKind`, `struct ShotEvent`, `enum class MissKind`, `struct ShotReport`, `class ShotSimulator` (public `Setup`, `Report`, `Events`, `Ball`, `Time`, and `Kick`, `Advance`, `RunToEnd`); `namespace Difficulty` (`Plan`, `WallCountFor`, `BuildWall`, `ToSetup`), `struct KickPlan`. `TestUtil.h` ports `test/util.ts`.

- [ ] **Step 1:** Port `test/util.ts`, `keeper.test.ts`, `shot.test.ts` and `difficulty.test.ts`. Write `SW_TEST("Golden", "shots")`, which rebuilds each kick from its seed the way Task 1's table does and compares report, events and time; and `SW_TEST("Golden", "difficulty")`, one `Rng` per seed, plan and wall for goals 0 to 30.
- [ ] **Step 2:** Build. Expected: FAIL, headers not found.
- [ ] **Step 3:** Port `keeper.ts`, `shot.ts`, `difficulty.ts`.
- [ ] **Step 4:** Run `tools/check.sh`. Expected: 0 failed; any skipped edge cases listed with their reason, at most 5 of 500 shots, following the edge-case rule above.
- [ ] **Step 5:** Commit "Rules module: goalkeeper, shot simulator and difficulty", push.

---

### Task 5: Scoring, progress, daily challenge and shop

**Files:** `Public/SwerveCore/{Run,Progression,Daily,Balls,Save}.h` + `Private/`; `Public/SwerveCore/Career/CareerTypes.h`; tests `{RunTests,ProgressionTests,ShopTests}.cpp`

**Interfaces:**
- Consumes: Task 4 (`ShotReport`).
- Produces: `class RunState`, `struct GoalResult`, `enum class Bonus`, `const char* BonusLabel(Bonus)`; `namespace DailyChallenge` (`int DayKey(int Year, int Month, int Day)`, `Challenge ForDay(int DayKey)`, `Measure`; `today()` is not ported, the Unreal side passes the date); `namespace Progression` (`Apply(SaveData&, const RunState&, const Challenge&, int DayKey)`, …); `namespace BallCatalog`, `struct BallSkin`; `struct SaveData`, `SaveData NewSave()`, `bool Owns(const SaveData&, std::string_view)`, `namespace Shop`, `Value ToValue(const SaveData&)`; `CareerTypes.h`: every data struct in `career.ts` (`PlayerData`, `FixtureData`, `DivisionData`, `SeasonRecord`, `CareerData`, …) and `Value ToValue(const CareerData&)` with the TypeScript field names. `Sanitize` comes in Task 8.

- [ ] **Step 1:** Port the `RunState`, `DailyChallenge and Progression` and "buys and equips" tests. Write `SW_TEST("Golden", "run")` (feeds the reports of `shots.json` to `RunState` and `Progression::Apply` as Task 1 describes, comparing every step) and `SW_TEST("Golden", "daily")` (365 days, text included, e.g. thousands separated as `2,500`).
- [ ] **Step 2:** Build. Expected: FAIL, headers not found.
- [ ] **Step 3:** Port `run.ts`, `progression.ts`, `daily.ts`, `balls.ts`, the data half of `save.ts`, and `CareerTypes.h`.
- [ ] **Step 4:** Run `tools/check.sh`. Expected: 0 failed.
- [ ] **Step 5:** Commit "Rules module: scoring, progress, daily challenge and ball shop", push.

---

### Task 6: Match building blocks

**Files:** `Public/SwerveCore/Match/{Clubs,Field,Formation,Kicks,MatchBall,MatchTypes}.h` + `Private/Match/`; tests `{MatchFieldTests,MatchBallTests}.cpp`

**Interfaces:**
- Consumes: Tasks 2–3.
- Produces: `struct Club`; `namespace Clubs` (`DivisionSize`, `std::vector<Club>& League()`, `Club& Home()`, `const std::vector<Club*>& Opponents()`, `Club* ById(std::string_view)`, `std::vector<std::string> StartingDivision(int)`; `Home` and `Opponents` point into `League` so team files change them too, as in TypeScript); `namespace MatchField`, `namespace Formation`, `namespace Kicks`, `class MatchBall`, and everything in `match/types.ts` (`MatchConfig`, `MatchInput`, `Footballer`, `MatchStats`, `MatchEvent`, `MatchRewards`, the enums).

- [ ] **Step 1:** Port the `Formation and field` and `MatchBall and kicks` tests from `match.test.ts`.
- [ ] **Step 2:** Build. Expected: FAIL, headers not found.
- [ ] **Step 3:** Port the six files.
- [ ] **Step 4:** Run `tools/check.sh`. Expected: 0 failed.
- [ ] **Step 5:** Commit "Rules module: pitch, formation, passes and match ball", push.

---

### Task 7: Match simulator

**Files:** `Public/SwerveCore/Match/MatchSim.h`, `Private/Match/{MatchSim,MatchSimAi,MatchSimRules}.cpp`; tests `{MatchRulesTests,MatchAiTests}.cpp`

**Interfaces:**
- Consumes: Task 6.
- Produces: `class MatchSim` with `explicit MatchSim(MatchConfig Config, uint32_t Seed)`, `void Step(const MatchInput& = {})`, `ContinueAfterGoal`, `ContinueAfterHalfTime`, `ResolveSetPiece(SetPieceOutcome)`, and public `Config, Players, Ball, Score, Stats, Events, Phase, PhaseTime, Half, Clock, Time, Owner, LastTouch, Restart, PendingSetPiece`; the tests also use every query method `sim.ts` has. `sim.ts` is 1,350 lines, so split the methods across the three `.cpp` files by its own section comments: stepping, restarts and set pieces in `MatchSimRules.cpp`, player AI and kicks in `MatchSimAi.cpp`, the rest in `MatchSim.cpp`.

- [ ] **Step 1:** Port the `Match rules` and `Match AI and controls` tests, `playWholeMatch` included. Write `SW_TEST("Golden", "match")`: run each seed for 600 steps, compare every sampled state and the whole event list.
- [ ] **Step 2:** Build. Expected: FAIL, headers not found.
- [ ] **Step 3:** Port `sim.ts`, in order, method by method.
- [ ] **Step 4:** Run `tools/check.sh`. Expected: 0 failed. The match golden is the most likely place for last-digit drift: apply the edge-case rule, and never loosen the tolerance.
- [ ] **Step 5:** Commit "Rules module: match simulator", push.

---

### Task 8: Career, transfers, team files and save repair

**Files:** `Public/SwerveCore/Career/{CareerRules,Transfers,TeamPacks}.h` + `Private/Career/`; `Sanitize` in `Save.h`/`Save.cpp`; tests `{CareerTests,TransferTests,TeamPackTests,SaveTests}.cpp`

**Interfaces:**
- Consumes: Tasks 5 and 7.
- Produces: `namespace CareerRules` and `namespace Transfers` (all of `career.ts`, with `std::optional<CareerData> CareerRules::Repair(const Value&)` and `struct MatchScore { int HomeGoals, AwayGoals; } PlaySimMatch(...)`), `namespace TeamPacks` (`TeamPack Clean(const Value&, std::vector<std::string>* Problems = nullptr)`, `Apply(const std::vector<Value>& Layers)`, `Reset`, `ExportPack`, `UsableSquad`, `Name`, `Code`, `Colour`, `PositionIndex`), `SaveData Sanitize(const Value&)`.

- [ ] **Step 1:** Port `career.test.ts` and "sanitizes junk". The tests that pass broken data build a `Value` with the same junk. Write `SW_TEST("Golden", "career")` replaying Task 1's script and comparing every recorded round, the summary and the final career through `ToValue`.
- [ ] **Step 2:** Write the two review-focus tests:

```cpp
SW_TEST("Team packs", "accents and emoji keep whole characters") {
  // 30 letters "é": the web game keeps 24 UTF-16 units, so 24 "é" (48 bytes in UTF-8).
  std::string E; for (int I = 0; I < 30; I++) E += "\xc3\xa9";
  SW_EQ(TeamPacks::Name(E)->size(), size_t{48});
  // A 4-byte emoji is two units; one that would be cut in half is dropped.
  SW_EQ(*TeamPacks::Name(std::string(23, 'A') + "\xe2\x9a\xbd"), std::string(23, 'A') + "\xe2\x9a\xbd");
  SW_EQ(*TeamPacks::Name(std::string(23, 'A') + "\xf0\x9f\x8f\x86"), std::string(23, 'A'));
  SW_TRUE(!TeamPacks::Name("\xc2\xa0 \t").has_value());
}
SW_TEST("Career", "a career with junk squad and market entries is repaired") {
  const Value* Fixture = LoadFixture(Ctx, "career.json");
  SW_REQUIRE(Fixture != nullptr);
  int Index = 0;
  for (const Value& Case : Fixture->Get("repairCases")->Items()) {
    const auto Fixed = CareerRules::Repair(*Case.Get("input"));
    ExpectSame(Ctx, Fixed ? ToValue(*Fixed) : Value::Null(), *Case.Get("result"), "repairCases[" + std::to_string(Index++) + "]");
  }
  SW_EQ(Index, 5);
}
```

  Each `repairCases` entry in `career.json` is `{input, result}`, `result` being the TypeScript `CareerRules.repair` output or `null`. The inputs, all made from `CareerRules.create(12345)`: (1) `5` and `null` added to the squad and the market, one squad player's `overall` set to `"83"` and another's `name` removed; (2) `{}`; (3) only one division; (4) one club id changed to `"XXX"`; (5) `titles: "3"` and `starters` missing. The generator repairs a copy of each, since `repair` changes its argument.
- [ ] **Step 3:** Build. Expected: FAIL, headers not found.
- [ ] **Step 4:** Port `career.ts` (in the split above), `teampack.ts` and `sanitize`. `Name` trims what JavaScript's `trim()` trims (Unicode spaces, line ends and U+FEFF) and counts UTF-16 units over UTF-8 text, as the test shows.
- [ ] **Step 5:** Run `tools/check.sh`. Expected: 0 failed, and the runner reports 113 ported tests plus the golden and harness tests.
- [ ] **Step 6:** Commit "Rules module: career, transfers, team files and save repair", push.

---

### Task 9: Hand-off to the PC

**Files:** Create: `docs/start-on-your-pc.md`; Modify: `README.md`; outside `unreal/`: `docs/unreal-rebuild.md` (tick M1), the top-level `README.md` (say what `unreal/` is)

- [ ] **Step 1:** Write `docs/start-on-your-pc.md` in two parts, plain language, under about 90 lines:
  - **For the owner:** install Git with Git LFS, clone the repo with GitHub Desktop or `git clone`, open its `unreal` folder in the Claude desktop app's Code tab, and send the prompt it gives ("Read docs/start-on-your-pc.md and start M0"). Unreal's version check: Edit → Plugins, search "Model Context Protocol"; if it isn't there, tell Claude the version shown in the Epic launcher.
  - **For the PC session:** what is done (M1, with the test counts); M0 as listed in the design; the `SwerveCore.Build.cs` settings to use (`PCHUsage = PCHUsageMode.NoPCHs`, `CppStandard = CppStandardVersion.Cpp20`, exceptions and RTTI left off) and that both source folders are already laid out for UBT; one automation test, `SwerveFC.Core`, that calls `SetFixtureDir(FPaths::ProjectDir() / "Tests/Golden")` and reports each entry of `AllTests()`; `ToUnreal`/`FromUnreal` go in the `SwerveFC` module; the app ID, the version code (8 or higher) and that the upload key stays off the repo; third-party assets go in `Content/ThirdParty/`, never committed, because the repo is public; then a plan of its own for M2.
- [ ] **Step 2:** Follow the owner's part literally from a fresh clone as far as this machine can: clone, `git lfs install`, `tools/check.sh`. Expected: 0 failed from a clean clone.
- [ ] **Step 3:** Commit "Hand-off notes for the editor work", push.

---

## Done when

`tools/check.sh` passes from a fresh clone in all four builds: every ported test, every golden check, and each skipped edge case listed with a reason. The owner has the steps to start M0 on their PC.
