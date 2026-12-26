# Swerve FC in Unreal Engine: design

## Intent

Swerve FC's phone apps move to Unreal Engine 5 so the game can look and play like a console football
game: real lighting, real animation, a living stadium. The current engine is three.js running in a
phone's web view, and it can't reach that look. The owner chose this, and chose to build it through
Unreal's editor connection (the Model Context Protocol plugin), so Claude does the editor work.

The detailed plan, with every number to carry over, is `docs/unreal-rebuild.md`. This document records
the decisions taken on top of it and how the work is split between the cloud and the owner's PC.

## Goals

- Everything a player can do today comes across: free kicks, Quick Match, career with transfers,
  team files, ball shop, daily challenge, splash, settings.
- The rules behave the same as today. A kick from the same spot with the same swipe flies the same
  way, and a seeded season gives the same table. Golden files from the TypeScript game prove it.
- Each stage ends with something playable on an Android phone.
- It ships as an update to the existing app: same app ID (`com.pizzatechies.topcorner`), same upload
  key, a higher version code than 1.2.0's 7.

## Non-goals

- A web version from Unreal. Unreal no longer builds browser games, so the three.js game stays
  as the web and demo build, unchanged by this work.
- Carrying saves across. Today's saves live in the web view's storage, which the Unreal app can't read.
- Online play, accounts, ads or purchases. The game stays offline and free.

## Anti-goals

- **Rules that drift from the current game.** The C++ port must match the golden files; a kick that
  scores in one version and misses in the other is a bug.
- **A slow or hot phone.** Unreal on mid-range Android needs care from the first stage; it is
  profiled on a real phone at every stage, not only in the editor.
- **Unlicensed assets.** No real clubs, players, badges or sponsors (the game repository is public),
  and every mesh and animation is either ours or licensed for shipping in a mobile game.
- **Photoreal faces.** Stylised realism (real proportions, animation and light, clean bright colours)
  over the uncanny valley.

## Constraints

- **The editor connection only works on the owner's PC.** The Unreal Editor's MCP server listens on
  `127.0.0.1` on the Windows PC where Unreal is installed. A cloud session can't reach it.
- **Unreal's C++ rules:** modules build without exceptions or run-time type information, and
  shadowed variable names are errors. Unreal compiles with MSVC on Windows.
- **The cloud session** can push only to repositories attached to it, and can't create GitHub
  releases or tags.
- **The owner's PC** has Unreal Engine 5 installed (Windows). Whether its version includes the
  Model Context Protocol plugin is checked in M0; if not, the engine is updated first.

## Approaches considered

1. **Split the work (chosen).** The cloud session ports the game rules to plain C++ with tests (M1 in
   the plan), since that needs no editor. A Claude session on the owner's PC, opened in the Unreal
   project folder, does the editor stages through the MCP connection.
   *Trade-off:* two sessions hand over through the repository, but the 4 to 6 days of rules work
   starts at once and the editor work runs where Unreal's tools are wired in.
2. **Everything on the PC.** One session does all of it. Simpler to follow, but nothing starts until
   the PC is set up, and compiling and testing the rules ties up the owner's machine.
3. **This session drives the PC remotely.** The PC's folder is shared with the cloud session. The
   cloud session's tools don't include the editor's, so it would talk to the editor through raw HTTP
   requests: slow and fragile. Only worth it if Claude can't run on the PC.

## Decisions

| Question | Decision |
|---|---|
| Where the Unreal project lives | The `unreal/` folder of this repository (the owner's choice, in place of a separate private repository), with Git LFS for `.uasset` and `.umap` files inside that folder only. |
| Third-party assets | This repository is public, so assets we may ship but not redistribute (Epic's samples, Fab purchases) stay out of it: they live in `unreal/Content/ThirdParty/`, which git ignores, on the owner's PC. Making the repository private would lift this. |
| App identity | Keep `com.pizzatechies.topcorner` and the existing upload key. First Unreal version code: 8 or higher. |
| Engine version | The version on the owner's PC, if it has the Model Context Protocol plugin; stay on it until launch. |
| Look | Stylised realism, per the art direction in `docs/unreal-rebuild.md`. |
| Web version | The three.js game stays live as the web and demo build. |

## How the split works

### In the cloud: the rules (M1)

- **Code:** `unreal/Source/SwerveCore/`. It is plain C++20 using only the standard
  library: no Unreal types, no exceptions, no RTTI, no shadowed names. It is a line-by-line port of
  `src/core/` (about 3,700 lines of TypeScript): vec, rng, pitch, ball, swipe, solver, shot, keeper,
  difficulty, run, progression, daily, balls, save (as data), `match/*` and `career/*`.
- **The same build rules as Unreal.** The cloud build uses CMake with
  `-std=c++20 -fno-exceptions -fno-rtti -Wall -Wextra -Wshadow -Werror`, so code that passes here
  should also compile in Unreal. The PC session confirms it in M0 by building it as a module.
- **Tests that run in both places.** Tests are plain functions in a small registry, with no test
  library. A command-line runner runs them in the cloud; in Unreal one automation test runs the same
  list. Every test in `src/core/**/test/` is ported.
- **Golden files.** `tools/golden.ts` writes JSON fixtures from the
  TypeScript code (the list in `docs/unreal-rebuild.md`). The fixtures go in
  `unreal/Tests/Golden/`, and a small JSON reader in the test code (not in the game code) loads them. Discrete
  results must match exactly and decimals within 1e-6; whole matches are checked statistically.
  If a discrete result differs and the cause is traced to a last-digit difference in a maths function
  (JavaScript's `Math.sin` and C++'s `sin` can differ) right at a threshold, that case is listed as a
  known edge case; any other difference is a bug to fix.
- **Done when:** every ported test and golden check passes in the cloud build. The rules are then
  ready for the PC to build into Unreal.

### On the PC: the editor stages (M0, M2 to M8)

- The owner opens the Claude desktop app on the Windows PC, in the `unreal/` folder of a clone of this repository.
- **M0** creates the Unreal C++ project `SwerveFC` in that folder; enables the
  `ModelContextProtocol` and `AllToolsets` plugins, with the server starting with the editor; writes
  `.mcp.json`; adds `SwerveCore` as a module; runs its tests as an automation test; and puts an
  empty level on a phone in landscape.
- **M2 to M8** follow `docs/unreal-rebuild.md`: free kicks, look and feel, Quick Match, career and
  teams, menus and saving, phones and release, store refresh.
- **Starting assets:** the player and stadium models built in Blender for 1.2.0
  (`tools/blender/`, `public/models/*.glb`) are ours and can be imported as a starting point.
  Animations have to be sourced (for example Epic's Game Animation Sample, retargeted) with their
  licences checked in M3.

### The hand-off

- This repository gets a short `unreal/docs/start-on-your-pc.md`. That file tells the owner how to clone the repository and open Claude
  there, and tells the PC session what is done, what M0 is, and where the plan is.
- Each editor stage gets its own written plan when it starts, made by the session on the PC.

## Left to the builder

- File layout inside `Source/SwerveCore/` and the names of C++ types, following Unreal's style
  (`F` prefixes are not needed in a module without engine types).
- How the JSON fixtures are split into files, and the exact tolerance helpers.
- How the command-line test runner reports results.
