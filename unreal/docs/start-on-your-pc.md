# Start on your PC

The game rules are done and tested. Everything from here needs the Unreal Editor, so it happens on your Windows PC.

## For you

1. **Install Git with Git LFS.** [GitHub Desktop](https://desktop.github.com) includes both and is the easiest way.
2. **Download the project.** In GitHub Desktop: File → Clone repository → `pizzatechies/soccer`. It takes about 300 MB.
3. **Check that Unreal has the Claude connection.** Open Unreal, then Edit → Plugins, and search for "Model Context Protocol".
   If it isn't there, note your version number from the Epic Games Launcher and tell Claude: the engine needs an update first.
4. **Get the phone tools.** In the Epic Games Launcher, open your engine version's Options and tick Android. Claude will help with Android Studio.
5. **Open Claude on the same PC.** In the Claude desktop app, go to the Code tab and open the `unreal` folder inside the project
   you downloaded. Not the top folder: `unreal`.
6. **Send this:**

   > Read docs/start-on-your-pc.md and start M0.

Have an Android phone and its USB cable ready for the end of M0. Unreal needs about 150 GB free on the PC.

Your upload key and its passwords stay on your PC. Never put them in this folder's Git history or in a chat.

## For the Claude session on the PC

**Read first:** `../docs/superpowers/specs/2026-12-26-unreal-rebuild-design.md` (what was decided) and
`../docs/unreal-rebuild.md` (milestones M0 to M8, with every number to carry over).

**Done: M1, the rules.** `Source/SwerveCore` is all of `../src/core` in plain C++20. 142 tests pass in four builds with g++ and
clang: the 116 tests of the web version, 9 golden-file checks against its saved results, and tests for the C++ side itself.
Not checked yet: Unreal's build tool, the whole of it in Microsoft's compiler, and real phones. The golden files are read on
the PC only; the `phone` build in `../tools/check.sh` stands in for the phones' compiler and maths.

**Done: the look.** `Art/` has every model and texture: pitch, goal, ball, stadium, crowd, players in all 16 kits and eight faces.
`Art/README.md` has the import steps and a recipe for each material, `Art/manifest.json` every file and its place, and
`docs/preview-play.jpg` and `docs/preview-kick.jpg` show how it should come out. 59 tests check sizes, places and budgets.
Not checked yet: the import into Unreal, the materials there, and the frame rate on a phone. Import `SM_AxisCheck` first.
`docs/look-preview.mp4` shows it all moving: the cameras, the slow motion and the crowd's jump are worth copying (`Art/Source/film.py`).
The players' movement in it is made of hand-set poses; here they need real animations.

**Done: the sounds.** `Audio/Export` has 58 real recordings, all public domain. `Audio/sounds.json` says when each one plays and
how loud, `Audio/README.md` how to layer the crowd. The commentator and the players are
recorded too: 216 lines in `Audio/Speech/`, and `Audio/README.md` says who speaks when.

**M0, in this order:**

1. Create the C++ project `SwerveFC` in this folder: `SwerveFC.uproject`, `Config/`, and `Source/` with a `SwerveFC` game module.
   Mobile, landscape only, Vulkan and OpenGL ES 3.2. App ID `com.pizzatechies.topcorner`, version code 8 or higher.
2. Enable the `ModelContextProtocol` and `AllToolsets` plugins, make the server start with the editor, and write `.mcp.json`
   (`ModelContextProtocol.GenerateClientConfig ClaudeCode` in the editor's console). Restart Claude once so it connects.
3. Make `Source/SwerveCore` a runtime module and `Source/SwerveCoreTests` a module of type `Editor`, so it never goes into a
   phone build. Their `Public/` and `Private/` folders are already laid out for Unreal's build tool. In each `Build.cs`:
   `PCHUsage = PCHUsageMode.NoPCHs`, `CppStandard = CppStandardVersion.Cpp20`, `FPSemantics = FPSemanticsMode.Precise`,
   exceptions and RTTI left off. `Precise` matters: Unreal's Windows builds use fast, inexact maths by default, and then
   the PC and the phone would round differently. `SwerveCore/Config.h` asks for the same, as a backup.
4. Put the files that need Unreal's headers (`IMPLEMENT_MODULE`, the automation test) in an `Unreal/` folder beside `Private/`
   in each module. Unreal compiles them there, and the command-line build, which only looks in `Private/`, doesn't see them.
5. Write one automation test, `SwerveFC.Core`, in the `SwerveCoreTests` module. It calls
   `Swerve::SetFixtureDir` with the full path of `FPaths::ProjectDir() / "Tests/Golden"`, runs every entry of
   `Swerve::AllTests()` with a fresh `TestContext`, and reports its `Failures`.
6. Put an empty level on a phone in landscape at 60 fps. That is M0 done.

**Then M2, free kicks.** Write its plan first, and do the same for each milestone after it. Use the real pitch, goal, ball and
players from `Art/` from the start, with plain materials; the recipes come in M3.

**Rules that keep the two versions in step**

- Game rules live in `SwerveCore` only, with no Unreal types. `ToUnreal` and `FromUnreal` belong in the `SwerveFC` module.
- If a rule has to change, change `../src/core` and `SwerveCore` together, then run `npm run golden` in the top folder.
- **If a golden check fails with Microsoft's compiler,** first check that `FPSemantics` is `Precise` in both `Build.cs`
  files. Then find the first value that differs. If it is the last digit
  of one `JsMath` function and at most 1% of that file's cases fail, list them in `Tests/Golden/known-edge-cases.json` as
  `{"file", "index", "reason"}`. If more fail, replace that one function with fdlibm 5.3's version, keeping its notice.
  Anything else is a bug. Never loosen the tolerance.
- `MatchSim::Step` is one 1/60 s step. Run it from an accumulator and draw between steps.
- `PlaySimMatch` plays a whole match in one call, so run it off the game thread. `SimJob` has its own copy of the clubs for that.
- Load saves and team files into a `Value`, then through `Sanitize` or `TeamPacks::Apply`. They never trust what they are given.

**This repository is public.** No keystore, passwords, real clubs or players. Assets we may ship but not share (Epic's samples,
Fab purchases) go in `Content/ThirdParty/`, which git ignores, so back that folder up yourself.
