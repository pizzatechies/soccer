# Top Corner: design

Date: 2026-12-20. Status: approved ("Build Top Corner").

## Intent

A 3D soccer game in Unity that is hard to put down: one-minute runs, an instant restart, and
a constant "one more go" pull. The person asked for an "extremely addictive" soccer game
and approved the arcade-shooting design below as proposed.

## The game as the player meets it

- **Shoot by swiping** on the ball (finger, or mouse drag on a computer). Where the swipe
  ends is where you aim, how fast you swipe sets the power, and curving the swipe bends the ball.
- **A run** is shot after shot from changing spots against a goalkeeper, a defensive wall
  that grows and jumps, and glowing targets in the corners worth bonus points. Three misses
  end the run. Restart is one tap.
- **The pull:** goals in a row raise a multiplier (x2, x3 ... then "ON FIRE" with a burning
  trail); top-corner goals get slow motion, camera shake, a rippling net and a crowd roar;
  shots off the post clang with "SO CLOSE!"; the best score is always on screen.
- **Coming back:** coins from each run unlock new balls (looks only), a level bar fills after
  every run, and a daily challenge (for example "score 3 curlers") pays a bonus. Progress
  saves on the device.
- **Look:** a bright, low-poly stadium at dusk (striped pitch, nets, floodlights, a crowd that
  jumps on goals), all built from code, so it runs as soon as you press Play.
- **Not in v1:** full matches, online play, ads or purchases, real teams or players.

Phones and computers, from the same project.

## Approaches considered

1. **Swipe-to-shoot arcade shooting (chosen).** Short runs, a skill you can feel improving,
   and every shot is a small win or near miss. Small enough to make feel good.
2. Full 11-a-side match against AI: far bigger (team AI, animation, rules), and a match is
   too long a loop for this kind of pull.
3. Arcade 3-a-side: a middle ground, but still needs team AI and character control before
   it's fun.

## Constraints and my calls (the person handed me the how)

- **Repository:** `pizzatechies/soccer` only. The LTE website repository is not touched.
- **Unity 6.7 LTS (6000.7.1f1), URP.** The project is based on Unity's own "3D URP" template
  (`com.unity.template.urp-blank` 17.3.2, for 6000.7), so render settings, post-processing and
  input settings are the real template's, not hand-made.
- **No Unity Editor runs in this cloud session** (it needs the person's Unity sign-in and
  license). So the game is built entirely from C# at runtime: the template's scene keeps its
  camera, light and post-processing volume, and a bootstrap script builds everything else.
  Nothing depends on hand-written scene or prefab files.
- **All game rules live in a pure C# core** (`TopCorner.Core`, no engine references, using
  `System.Numerics`): ball flight (gravity, drag, spin curl, wind), collisions with posts,
  crossbar, keeper, wall, ground and net, the aim solver, the swipe reader, the keeper's
  brain, scoring, difficulty, coins, levels, the daily challenge and the ball shop. It is
  unit-tested here with `dotnet test`, outside Unity.
- **The Unity layer** only renders and plays the core: stadium, ball, keeper, wall, targets,
  camera, effects, sound and screens. It is compile-checked here against the Unity
  6000.7.1f1 libraries, but not run.
- **Input:** the template uses the Input System package only, so input reads the Input System
  pointer (touch and mouse). Screen buttons are hit-tested by the game itself, so no
  EventSystem setup is needed.
- **UI:** uGUI built from code with Unity's built-in runtime font (no TextMeshPro import step).
- **Sound:** synthesized in code at startup (kick, net, post clang, crowd, whistle, coins,
  level-up). No audio files.
- **Saves:** `PlayerPrefs` holding one JSON blob.

## Rules (tunable starting values)

- Goal 7.32 m x 2.44 m on the line z = 0; shots travel toward +z. Ball radius 0.11 m.
- Shot speed 15-32 m/s from swipe speed. The aim solver finds the launch angles that make the
  ball reach the swiped point on the goal plane (with drag and spin, without wind), so a curved
  swipe bends around the wall and still lands where you swiped.
- Keeper reads the ball after a reaction delay, assumes no curl (reads it better at higher
  difficulty), and dives at a limited speed and reach: soft central shots get saved; fast,
  placed or curled shots beat him.
- Scoring per goal: 100, plus top corner +100, target +150, curl +50, off the post and in +75,
  rocket (fast) +50; times the multiplier. Multiplier: x1, then x2 at 2 in a row, x3 at 4,
  x4 at 6, x5 at 8 ("ON FIRE" from x3). A miss resets the streak and costs a life. Every 5
  goals in a row gives back a life (max 3).
- Difficulty rises with goals scored: distance 16 -> 30 m, angle 0 -> 35 degrees, wall from goal 4
  (2 players, up to 5), keeper reaction 0.5 -> 0.16 s, targets from goal 3, wind from goal 12.
  (Tuned by simulation: on the first kick a placed shot scores about 60% of the time, a soft
  central one almost never; a skilled player who picks the best shot scores about 85% early and
  about 70% at full difficulty, and every kick has a way in.)
- Coins = score / 50 per run, plus daily challenge (100) and level-up rewards.

## Left to the builder

Exact tuning numbers, the stadium's dressing, the ball designs and prices, the screens'
layout, and the effect timings, all within the art bible written at the start of the build.

## Verification available here

Core: unit tests. Unity layer: a compile check against the real Unity libraries. Not
available: playing it, screenshots, the Editor console. The person's first play in Unity is
the first real playtest; feel tuning follows from what they report.
