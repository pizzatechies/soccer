# Swerve FC in Unreal Engine

The Unreal Engine 5 version of the phone game, being built next to the web version in this repository.
The plan is in [`docs/unreal-rebuild.md`](../docs/unreal-rebuild.md).

**Next step:** the editor work, on the PC that has Unreal. Follow [`docs/start-on-your-pc.md`](docs/start-on-your-pc.md).

| Folder | What is in it |
|---|---|
| `Source/SwerveCore/` | The game rules in plain C++, ported from `src/core/`: ball flight, keeper, matches, career. No Unreal types. |
| `Source/SwerveCoreTests/` | The tests, ported from `src/core/**/test/`, and the golden-file checks. |
| `Tests/Golden/` | Results saved from the web version. The C++ rules have to reproduce them. Written by `npm run golden` in the top folder; never edited by hand. |
| `Art/` | The look: every model and texture, the scripts that make them, and [how to import them](Art/README.md). |
| `Audio/` | [The sounds](Audio/README.md): crowd, ball, net, posts, whistle, all from real recordings. And the voices of the commentator, the players and the keepers. |
| `tools/` | The command-line test runners: `check.sh` for the rules, `art.sh` for the art. |
| `docs/` | How to start the editor work, the concept picture and two previews. |

## Checking the rules without Unreal

On Linux, with CMake, g++ 13, clang++ 18 and `libc++-18-dev`:

```bash
tools/check.sh
```

It builds the rules four ways (the last two stand in for phones and for Unreal's own build) and runs every test in each. The first run takes one to two minutes, later ones about 15 seconds. Add part of a test's name to run only that,
for example `tools/check.sh Golden`.

**If a rule changes in `src/core/`:** change it here too, run `npm run golden` in the top folder, then `tools/check.sh`.

**Assets from others** (Epic's samples, Fab purchases) go in `Content/ThirdParty/`, which git ignores. This repository is
public, and their licences let us ship them in the game but not share the files.
