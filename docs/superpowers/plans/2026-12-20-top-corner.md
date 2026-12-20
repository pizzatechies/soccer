# Top Corner Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Unity 6.7 URP swipe-to-shoot soccer game ("Top Corner") whose rules are a unit-tested pure C# core and whose world, feel and screens are built from code at runtime.

**Architecture:** `Assets/TopCorner/Core` is an engine-free assembly (`noEngineReferences`, `System.Numerics.Vector3`) holding physics, collisions, keeper AI, aim solving, swipe reading, rules, progression and saves; `tests/` runs it with `dotnet test`. `Assets/TopCorner/Game` (Assembly-CSharp) renders and plays the core: a bootstrap builds the stadium, actors, camera, effects, sound and uGUI screens into the template's `SampleScene`.

**Tech Stack:** Unity 6000.7.1f1, URP 17.7 (template `com.unity.template.urp-blank` 17.3.2), Input System 6.7.0 (pointer only), uGUI 2.7.0 with the built-in `LegacyRuntime.ttf` font; .NET 8 + NUnit 3 for core tests.

**Spec:** `docs/superpowers/specs/2026-12-20-top-corner-design.md`

## Global Constraints

- Core code is C# 9 (Unity's language level): no file-scoped namespaces, global usings, records or `required`. The test project sets `<LangVersion>9.0</LangVersion>` to enforce it.
- Core never references `UnityEngine`; game code converts with `ToUnity()` / `ToNumerics()` extension methods.
- World frame: goal line on z = 0, goal mouth faces -z, shots travel toward +z, x right, y up. Goal 7.32 m x 2.44 m, ball radius 0.11 m.
- Input reads only the Input System (`Pointer.current`); the legacy `UnityEngine.Input` class throws in this template.
- Every color comes from `Palette`; no `Color.` literals elsewhere.
- No packages added or removed; `Packages/manifest.json` stays the template's.
- Shot speed 15-32 m/s; scoring 100 + top corner 100, target 150, curl 50, post-in 75, rocket 50, times multiplier (x2 at streak 2, x3 at 4, x4 at 6, x5 at 8); 3 lives; every 5 in a row returns a life (max 3); coins = score / 50.

## Review Focus

1. A tap, a sideways or downward drag, or a tap on a screen button must not fire a shot (Task 5 `Read_RejectsTapsAndDownwardDrags`; Task 10 buttons consume their press).
2. A swipe ending far off the goal or off-screen must give a finite, clamped target and a clean wide/over miss, never NaN (Task 5 `Solve_UnreachableTarget_ReturnsFiniteLaunch`, `ClampTarget_KeepsAimInRange`).
3. Every shot resolves within 4 s even if the ball rolls slowly, rests on the net or bounces around the posts (Task 3 `Shot_AlwaysResolvesWithinTimeLimit`).
4. Missing, corrupt or older save data (unknown equipped ball, negative coins) loads as safe defaults (Task 8 `Sanitize_RepairsBadData`, `Load_CorruptJson_ReturnsDefaults` in game layer guarded by try/catch).
5. Portrait phones and wide monitors both show the whole goal (Task 9 `CameraFit_GoalFitsAcrossAspects`).

---

### Task 1: Project scaffold and core test harness

**Files:**
- Create: Unity project root from the template's `ProjectData~` (Assets, Packages, ProjectSettings) minus `Library/` and the template's `TutorialInfo/` + `Readme.asset`
- Create: `ProjectSettings/ProjectVersion.txt` (`m_EditorVersion: 6000.7.1f1`, revision `d6f3d73be958`)
- Modify: `ProjectSettings/ProjectSettings.asset` (`productName: Top Corner`)
- Create: `.gitignore` (Unity), `Assets/TopCorner/Core/TopCorner.Core.asmdef` (`noEngineReferences: true`, `autoReferenced: true`)
- Create: `Assets/TopCorner/Core/Rng.cs`, `Assets/TopCorner/Core/Pitch.cs`
- Create: `tests/TopCorner.Core.Tests/TopCorner.Core.Tests.csproj` (net8.0, NUnit, links `../../Assets/TopCorner/Core/**/*.cs`), `tests/TopCorner.Core.Tests/RngTests.cs`

**Interfaces:**
- Produces: `struct Rng(uint seed)` with `uint NextUInt()`, `float NextFloat()` in [0,1), `float Range(float min, float max)`, `int Range(int minInclusive, int maxExclusive)`, `float Gaussian()`, `bool Chance(float p)`.
- Produces: `static class Pitch` constants `GoalHalfWidth=3.66f`, `GoalHeight=2.44f`, `PostRadius=0.06f`, `BallRadius=0.11f`, `NetDepth=2.0f`, `WallDistance=9.15f`, `KeeperLineZ=-0.35f`.

- [ ] Step 1: Tests `SameSeed_SameSequence`, `Range_StaysInBounds` (10k draws of `Range(-2f,3f)` within bounds), `Gaussian_HasRoughlyUnitSpread` (std of 10k in [0.9,1.1]).
- [ ] Step 2: `dotnet test tests/TopCorner.Core.Tests` fails (types missing).
- [ ] Step 3: Implement xorshift32 `Rng` (seed 0 remapped to a constant) and `Pitch`.
- [ ] Step 4: `dotnet test` passes.
- [ ] Step 5: Commit.

### Task 2: Ball flight

**Files:** Create `Assets/TopCorner/Core/BallState.cs`, `Assets/TopCorner/Core/BallPhysics.cs`; Test `tests/TopCorner.Core.Tests/BallPhysicsTests.cs`

**Interfaces:**
- Produces: `struct BallState { Vector3 Position; Vector3 Velocity; Vector3 Spin; }` (spin = angular velocity, rad/s).
- Produces: `static class BallPhysics` with `Gravity=9.81f`, `DragK=0.013f` (a = -k|v-w|(v-w)), `MagnusK=0.011f` (a = k (spin x v)), `MaxSpin=60f`, `SpinDecay=0.25f` (per second, exponential), `static BallState Step(BallState s, float dt, Vector3 wind)` (semi-implicit Euler, free flight only).

- [ ] Step 1: Tests `NoSpin_FallsUnderGravity`, `Drag_SlowsTheBall`, `NegativeYSpin_CurlsTowardMinusX_WhenMovingPlusZ`, `Wind_DriftsBallDownwind`, `Spin_Decays`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 3: Shot simulator (collisions, outcomes)

**Files:** Create `Assets/TopCorner/Core/Collide.cs`, `ShotSetup.cs`, `ShotEvent.cs`, `ShotReport.cs`, `WallPlayer.cs`, `ShotSimulator.cs`; Test `ShotSimulatorTests.cs`

**Interfaces:**
- Consumes: `BallPhysics.Step`, `Pitch`, `KeeperBrain` (Task 4; until then the simulator accepts `keeper: null`).
- Produces: `static bool Collide.SphereCapsule(Vector3 c, float r, Vector3 a, Vector3 b, float capR, out Vector3 normal, out float depth)`.
- Produces: `sealed class ShotSetup { Vector3 BallStart; Vector3 Wind; List<WallPlayer> Wall; List<Target> Targets; KeeperBrain Keeper; }`, `struct WallPlayer { float X; float Z; }` (capsule radius 0.24, feet 0.1 to head 1.75, jumps 0.4 m starting 0.12 s after the kick for 0.55 s), `struct Target { float X; float Y; float Radius; }`.
- Produces: `enum ShotEventKind { Kick, Post, Crossbar, KeeperParry, KeeperCatch, WallBlock, Bounce, Goal, NetHit, Wide, Over }`, `struct ShotEvent { Kind; Vector3 Position; float Speed; float Time; }`.
- Produces: `enum MissKind { None, Saved, Blocked, Post, Wide, Over, Short }`, `sealed class ShotReport { bool IsGoal; Vector2 Crossing; float SpeedAtLine; float CurlBend; bool TouchedPost; bool TouchedKeeper; bool HitWall; MissKind Miss; int TargetHit (-1 none); }`.
- Produces: `sealed class ShotSimulator(ShotSetup setup)` with `BallState Ball`, `float Time`, `bool IsResolved`, `ShotReport Report`, `IReadOnlyList<ShotEvent> Events`, `int EventCount`, `void Kick(BallState launch)`, `void Advance(float dt)` (fixed 1/480 s substeps; ground bounce restitution 0.55 with rolling friction; posts and bar restitution 0.6; wall 0.3; net absorbs to 15% speed at the back plane; goal when the center passes z = +r inside the opening; wide/over when it passes z = 0 outside; resolves on goal, miss, catch, speed < 1.2 m/s on the ground, z behind start - 6 m, or 4 s).

- [ ] Step 1: Tests `StraightShotIntoOpening_IsGoal`, `ShotWideOfPost_IsWide`, `ShotOverBar_IsOver`, `ShotAtPost_BouncesAndRecordsPost`, `ShotIntoWall_IsBlocked`, `GoalCrossing_ReportsCrossingPoint`, `Shot_AlwaysResolvesWithinTimeLimit` (soft roll at 3 m/s from 25 m resolves Short by 4 s), `TargetHit_IsReported`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 4: Keeper brain

**Files:** Create `Assets/TopCorner/Core/KeeperSkill.cs`, `KeeperBrain.cs`; Test `KeeperBrainTests.cs`

**Interfaces:**
- Produces: `struct KeeperSkill { float Reaction; float DiveSpeed; float SlideMax; float JumpReach; float ErrorStd; float CurlRead; }`.
- Produces: `struct KeeperPose { float X; float Lift; float Roll; float Dive01; }` and `sealed class KeeperBrain(KeeperSkill skill, float homeX, Rng rng)` with `KeeperPose Pose`, `void Update(float timeSinceKick, float dt, BallState ball, Vector3 wind)`, `void GetColliders(out Capsule body, out Capsule arms)` (`struct Capsule { Vector3 A; Vector3 B; float Radius; }` in Collide.cs), `bool Caught`.
- Rules: hip at (X, 1.0 + Lift, KeeperLineZ); body capsule hip-local (0,-0.9)..(0,0.65) r 0.24; arms blend from ready (-0.75,0.35)..(0.75,0.35) to overhead (0,0.5)..(0,1.25) r 0.1 by Dive01, all rotated by Roll. After `Reaction`, predicts the crossing at KeeperLineZ by simulating with spin scaled by `CurlRead`, adds one Gaussian error x `ErrorStd`, and moves hip toward it at `DiveSpeed` within `SlideMax`, roll rate 7 rad/s, max 1.45 rad. Catch when the body capsule is hit below 22 m/s; otherwise parry.

- [ ] Step 1: Tests `BeforeReaction_KeeperHoldsPosition`, `SoftCentralShot_IsSaved` (via ShotSimulator), `FullPowerTopCorner_BeatsMidSkillKeeper`, `Keeper_NeverExceedsSlideMax`, `HighCurlRead_TracksCurlerBetter`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 5: Swipe reader and aim solver

**Files:** Create `Assets/TopCorner/Core/SwipeReader.cs`, `ShotSolver.cs`; Test `SwipeReaderTests.cs`, `ShotSolverTests.cs`

**Interfaces:**
- Produces: `struct SwipeSample { Vector2 Position; float Time; }` (pixels, seconds), `struct SwipeShot { Vector2 End; float Power01; float Curl; }`, `static bool SwipeReader.Read(IReadOnlyList<SwipeSample> s, float screenHeight, out SwipeShot shot)`: valid when chord >= 0.06 screen heights and chord.y >= 0.35 |chord|; speed = chord / duration (screen heights/s), `Power01 = clamp01((speed-0.6)/2.6)`; curl = signed max perpendicular deviation / chord (right = +), dead zone 0.03, `Curl = clamp(c/0.3, -1, 1)`.
- Produces: `static float ShotSolver.SpeedFor(float power01)` = lerp(15, 32); `static Vector3 ShotSolver.ClampTarget(Vector3 t)` (x in [-10,10], y in [0.11,6], z = 0); `static BallState ShotSolver.Solve(Vector3 ballPos, Vector3 target, float speed, float curl)` iterating yaw and pitch against a no-wind, no-ground flight sim (pitch clamped [0, 0.75] rad) with spin y = -curl x MaxSpin.

- [ ] Step 1: Tests `Read_RejectsTapsAndDownwardDrags`, `Read_FastFlickIsFullPower`, `Read_RightBulge_IsPositiveCurl`, `Solve_StraightShot_LandsOnTarget` (within 0.15 m), `Solve_CurledShot_LandsOnTarget_AndBulgesRight`, `Solve_UnreachableTarget_ReturnsFiniteLaunch`, `ClampTarget_KeepsAimInRange`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 6: Difficulty and kick setup

**Files:** Create `Assets/TopCorner/Core/Difficulty.cs`; Test `DifficultyTests.cs`

**Interfaces:**
- Produces: `sealed class KickPlan { Vector3 BallPos; int WallCount; KeeperSkill Keeper; List<Target> Targets; Vector3 Wind; float KeeperHomeX; }`, `static KickPlan Difficulty.Plan(int goals, Rng rng)`, `static List<WallPlayer> Difficulty.BuildWall(Vector3 ballPos, int count)`, `static ShotSetup Difficulty.ToSetup(KickPlan plan, Rng rng)`.
- Values: t = clamp01(goals/25); distance lerp(16,30,t) +/- 1.5 within [14,32]; angle within +/- lerp(0,35 deg,t); wall 0 below 2 goals then min(5, 2 + (goals-2)/4), 0.55 m apart, 9.15 m from the ball on the ball-to-goal line, outer man on the near-post line; reaction lerp(0.42,0.16,t), dive speed lerp(3.2,6,t), slide lerp(1.0,1.5,t), jump 0.55, error lerp(0.6,0.15,t), curl read lerp(0,0.6,t); targets 1 from 3 goals, 2 from 10 (radius 0.5, corners at x +/-3.1, y 1.95 or 0.5); wind from 12 goals, |x| in [1, lerp(2,6,t)].

- [ ] Step 1: Tests `EarlyKicks_AreCloseCentralAndOpen`, `Difficulty_RisesWithGoals`, `Wall_StandsAtNineFifteen_AndCoversNearPost`, `TargetsAndWind_UnlockOnSchedule`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 7: Run rules

**Files:** Create `Assets/TopCorner/Core/RunState.cs`; Test `RunStateTests.cs`

**Interfaces:**
- Produces: `enum Bonus { TopCorner, Target, Curl, PostIn, Rocket }`, `struct GoalResult { int Points; int Multiplier; List<Bonus> Bonuses; bool LifeRestored; }`, `sealed class RunState` with `Score, Goals, Streak, BestStreak, Lives, Kicks, TopCorners, TargetsHit, Curlers, PostIns, Rockets, MaxMultiplier`, `int Multiplier`, `bool OnFire` (multiplier >= 3), `bool IsOver`, `GoalResult RegisterGoal(ShotReport r)`, `void RegisterMiss()`, `static int MultiplierFor(int streak)`, `static int BonusPoints(Bonus b)`.
- Thresholds: top corner |x| >= 2.6 and y >= 1.65; curl |CurlBend| >= 1.0 m; rocket SpeedAtLine >= 27 m/s; post-in TouchedPost.

- [ ] Step 1: Tests `Goal_Scores100`, `Multiplier_FollowsStreak`, `Bonuses_AddBeforeMultiplier`, `Miss_ResetsStreakAndCostsLife`, `EveryFifthInARow_RestoresLife_CappedAtThree`, `ThreeMisses_EndTheRun`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 8: Progression, challenges, shop, saves

**Files:** Create `Assets/TopCorner/Core/SaveData.cs`, `Progression.cs`, `DailyChallenge.cs`, `BallCatalog.cs`; Test `ProgressionTests.cs`, `DailyChallengeTests.cs`, `ShopTests.cs`

**Interfaces:**
- Produces: `[Serializable] sealed class SaveData { int version=1, best, coins, level=1, xp, totalGoals, challengeDay, challengeProgress; bool challengeDone, tutorialDone, muted; List<string> owned={"classic"}; string equipped="classic"; void Sanitize(); }`.
- Produces: `static class Progression` with `CoinsForScore(int)` = score/50, `XpForRun(RunState)` = score/10 + goals*5, `XpToNext(int level)` = 150 + 75*(level-1), `LevelReward(int level)` = 50*level, `RunRewards Apply(SaveData d, RunState run, Challenge today, int dayKey)`; `struct RunRewards { int Coins; int Xp; int LevelsGained; int LevelCoins; bool NewBest; bool ChallengeCompleted; int ChallengeCoins; }`.
- Produces: `enum ChallengeKind { TopCorners, Targets, Curlers, Goals, Multiplier, Score }`, `struct Challenge { ChallengeKind Kind; int Goal; int Reward; string Text; }`, `static Challenge DailyChallenge.ForDay(int dayKey)` (yyyymmdd, deterministic), `static int DailyChallenge.Measure(Challenge c, RunState run)`.
- Produces: `enum BallPattern { Panels, Stripes, Spots, Swirl }`, `sealed class BallSkin { string Id, Name; int Price; string Primary, Secondary; BallPattern Pattern; bool Glow; }`, `static IReadOnlyList<BallSkin> BallCatalog.All` (classic 0, midnight 150, sunset 300, watermelon 500, ice 800, lava 1200 glow, gold 2000 glow, galaxy 3000 glow), `BallCatalog.Get(string id)` (falls back to classic), `static bool Shop.TryBuy(SaveData d, string id)`, `static bool Shop.Equip(SaveData d, string id)`.

- [ ] Step 1: Tests `Coins_AreScoreOverFifty`, `Xp_LevelsUpAndCarriesOver`, `Apply_RecordsBestAndCoins`, `Challenge_IsStablePerDay_AndVariesAcrossDays`, `Challenge_CompletesOnceAndPays`, `NewDay_ResetsChallenge`, `TryBuy_NeedsCoins_AndOwnsOnce`, `Equip_RequiresOwnership`, `Sanitize_RepairsBadData`.
- [ ] Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass. Step 5: Commit.

### Task 9: Unity world (art bible, stadium, camera fit)

**Files:** Create `Assets/TopCorner/Core/CameraFit.cs` (+ test `CameraFitTests.cs`); `Assets/TopCorner/Game/` `Palette.cs`, `Conv.cs`, `Mats.cs`, `MeshKit.cs`, `Stadium.cs`, `NetView.cs`, `Crowd.cs`, `Sky.cs`, `GameBootstrap.cs`; Modify `Assets/Settings/SampleSceneProfile.asset` (bloom, tonemapping, vignette per the art bible)

**Interfaces:**
- Produces: `static float CameraFit.VerticalFov(float aspect, float halfWidthToShow, float distance, float minFov=38f, float maxFov=75f)` (degrees).
- Produces: `GameBootstrap` (`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`, builds once), `Mats.Lit(Color)`, `Mats.Unlit(Color)` (Sprites/Default, HDR colors allowed), `Stadium.Build(Transform root)`, `NetView.Punch(Vector3 worldPoint, float strength)`, `Crowd.Cheer(float intensity)`.
- Art bible (written into `Palette.cs` header): "Bright, chunky stadium toy at dusk: flat-colored primitives under floodlights; everything that scores glows." Palette: pitch `#3FA34D`/`#358F42`, chalk `#F4F6F0`, frame `#FFFFFF`, net `#DDE6EE`, home `#1E6FE8`, rival `#E0483E`, rival shorts `#1B1F3B`, keeper `#F2C230`, stands `#2B3150`, sky top `#16224D`, horizon `#F49A5C`, shadow `#1A1F33`, accent `#FFD23F`, fire `#FF6B2C`. Mood: low warm key `#FFE2C4` 1.2 at 38 deg elevation from the left of the play axis, cool gradient ambient, floodlight glow.

- [ ] Step 1: Test `CameraFit_GoalFitsAcrossAspects` (aspects 0.45, 0.75, 1.78, 2.4: the returned FOV shows the half width at the distance, within [38,75]).
- [ ] Step 2: Run, fail; implement; pass.
- [ ] Step 3: Implement the world files; compile check against Unity 6000.7.1f1 libraries passes with zero errors.
- [ ] Step 4: Commit.

### Task 10: Unity gameplay

**Files:** Create `Assets/TopCorner/Game/` `SwipeInput.cs`, `BallView.cs`, `KeeperView.cs`, `WallView.cs`, `TargetView.cs`, `CameraRig.cs`, `GameDirector.cs`

**Interfaces:**
- Consumes: all core types; `Stadium`, `Mats`, `Palette`.
- Produces: `GameDirector` states `Title, Aim, Flight, Result, GameOver, Locker`; events `Action<ShotEvent> OnShotEvent`, `Action<GoalResult> OnGoal`, `Action<MissKind> OnMiss`, `Action OnRunOver`; `SwipeInput.TryTakeSwipe(out List<SwipeSample>)`, `SwipeInput.Blocked` (set by UI while a button is pressed); `CameraRig.Shake(float)`, `CameraRig.FollowBall(bool)`.

- [ ] Step 1: Implement; compile check passes.
- [ ] Step 2: Commit.

### Task 11: Feel (effects, sound, time)

**Files:** Create `Assets/TopCorner/Game/` `Ease.cs`, `TimeFx.cs`, `Fx.cs`, `Sfx.cs`

**Interfaces:**
- Produces: `TimeFx.SlowMo(float scale, float seconds)`, `TimeFx.HitStop(float seconds)`; `Fx.Confetti(Vector3)`, `Fx.Dust(Vector3)`, `Fx.Sparks(Vector3)`, `Fx.Burst(Vector3, Color)`; `Sfx.Play(SfxId, float volume=1, float pitch=1)` with synthesized `Kick, Net, Post, Whistle, Roar, Groan, Coin, LevelUp, Click, Save` and a looping crowd bed.
- Every shot event and screen change answers with sight and sound within 100 ms (game-feel floor).

- [ ] Step 1: Implement and wire to `GameDirector` events; compile check passes.
- [ ] Step 2: Commit.

### Task 12: Shell (HUD, screens, saves)

**Files:** Create `Assets/TopCorner/Game/` `Ui.cs` (uGUI builders + button hit-testing), `Hud.cs`, `Screens.cs` (title, game over, locker), `Popups.cs`, `SaveStore.cs`, `BallSkins.cs` (texture per `BallSkin`)

**Interfaces:**
- Produces: `SaveStore.Load()` (PlayerPrefs key `topcorner.save`, JSON, corrupt -> defaults, then `Sanitize`), `SaveStore.Save(SaveData)`; `BallSkins.Texture(BallSkin)`.
- Screens: title (logo, tap to play, best, coins, level, daily challenge, locker), HUD (score counting up, multiplier badge, lives, best, wind arrow), popups (GOAL!, TOP BINS!, BULLSEYE!, BANANA!, OFF THE POST!, ROCKET!, SAVED!, BLOCKED!, SO CLOSE!, WIDE!, OVER!), game over (score, NEW BEST, coins, XP bar, level-up, challenge, PLAY AGAIN), locker (balls, prices, buy/equip), first-run swipe hint until the first goal.

- [ ] Step 1: Implement; compile check passes.
- [ ] Step 2: Commit.

### Task 13: Final verification and handoff

- [ ] Step 1: `dotnet test tests/TopCorner.Core.Tests` passes; compile check of all `Assets/**/*.cs` against Unity 6000.7.1f1 passes with zero errors.
- [ ] Step 2: Write `README.md` (open in Unity Hub with 6000.7.1f1, press Play in `SampleScene`, controls, how to build for phone, how to run core tests, what was and wasn't verified).
- [ ] Step 3: Commit and push `claude/tender-euler-2hl1g6`.
