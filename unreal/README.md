# Swerve FC in Unreal Engine

The Unreal Engine 5 version of the phone game, being built next to the web version in this repository.
The plan is in [`docs/unreal-rebuild.md`](../docs/unreal-rebuild.md).

| Folder | What is in it |
|---|---|
| `Source/SwerveCore/` | The game rules in plain C++, ported from `src/core/`: ball flight, keeper, matches, career. No Unreal types. |
| `Source/SwerveCoreTests/` | The tests, ported from `src/core/**/test/`, and the golden-file checks. |
| `Tests/Golden/` | Results saved from the web version. The C++ rules have to reproduce them. Written by `npm run golden` in the top folder; never edited by hand. |
| `tools/` | The command-line test runner. |

## Checking the rules without Unreal

On Linux, with CMake, g++ 13 and clang++ 18:

```bash
tools/check.sh
```

It builds the rules four ways, runs every test in each, and takes a minute or less. Add part of a test's name to run only that,
for example `tools/check.sh Golden`.

**If a rule changes in `src/core/`:** change it here too, run `npm run golden` in the top folder, then `tools/check.sh`.

**Assets from others** (Epic's samples, Fab purchases) go in `Content/ThirdParty/`, which git ignores. This repository is
public, and their licences let us ship them in the game but not share the files.
