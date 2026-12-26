# Swerve FC in Unreal Engine: rebuild plan

This is the plan for rebuilding Swerve FC in Unreal Engine 5. The game stays on the device: no servers, no accounts, no ads, nothing to buy, and it plays completely offline. Everything a player can do in the current version (free kicks, quick match, career with transfers, team files, ball shop, daily challenge) comes across. What changes is how it looks and feels.

The current game is the specification. Its rules live in `src/core/` (pure TypeScript, about 3,700 lines, no rendering) and are covered by 146 tests. The Unreal version ports that code rule for rule, so a free kick taken from the same spot with the same swipe flies the same way in both.

## What you need before starting

- **Unreal Engine 5** (the latest 5.x from the Epic Games Launcher) on a Windows PC, with the Android target platform installed. A Mac is needed only for the iPhone build.
- **Android Studio** and the SDK and NDK versions Epic lists for that engine version ("Setting up Android SDK and NDK" in Epic's documentation).
- **The Model Context Protocol plugin** in the editor (Edit → Plugins). Claude drives the editor through it.
- **Claude Code running on the same computer**, opened in the Unreal project folder (the Claude desktop app, or `claude` in a terminal there). The editor's connection only listens on that computer, so a cloud session can't use it.
- About 150 GB free disk space.

## Decisions to make before Milestone 0

| Question | Recommendation | Why |
|---|---|---|
| Where the Unreal project lives | The `unreal/` folder of this repository, with Git LFS for `.uasset` and `.umap` files (decided) | One place for both versions, and the golden files come straight from the TypeScript code beside them. The repository is public, so third-party assets we can't redistribute stay on the PC in `unreal/Content/ThirdParty/`, which git ignores. |
| App identity | Keep `com.pizzatechies.topcorner` and the same upload keystore | The Unreal build then ships as an update to the existing app instead of a new listing. Saves can't carry over, because the current game keeps them in the WebView's storage. |
| Engine version | The newest 5.x that has the Model Context Protocol plugin, and stay on it until launch | An engine upgrade mid-project costs days. |
| Look | A realistic floodlit night, as in the concept picture `unreal/docs/concept-free-kick.png`, with players as close to real as a phone allows (decided). The pieces are made: `unreal/Art/`. | It is what the owner chose. Lighter versions of everything keep mid-range phones at 60 fps. |
| Web version | Keep the three.js version live as the web and demo build | Unreal no longer builds games that run in a browser. |

## How the Unreal project is organised

```
unreal/
  Source/
    SwerveCore/      Pure C++ port of src/core: no UObjects, no engine types, testable on its own
    SwerveFC/        The game: actors, camera, input, UI glue, audio, save
    SwerveCoreTests/ The ported TypeScript tests plus golden-file checks, run by one automation test
  Content/
    Characters/      Player mesh, kit materials, animation blueprint
    Stadium/         Pitch, stands, crowd, floodlights, goals and nets
    Ball/            Ball mesh and the eight skins
    UI/              UMG widgets, fonts (Barlow, Barlow Condensed), icons
    Audio/           Sound cues, commentary, players' voices and the music bed
```

**Rule: all game rules live in SwerveCore.** Actors only read state from the simulations and draw it. That keeps the rules testable without starting the editor, and keeps the two versions in step.

**Coordinates.** The core uses metres, with x to the right, y up and z toward the goal. Unreal uses centimetres, with X forward, Y right and Z up. Both are left-handed, so one mapping is enough:

```
Unreal (X, Y, Z) = 100 × (core z, core x, core y)
```

Put it in one place (`ToUnreal` / `FromUnreal`, in the `SwerveFC` module) and use it everywhere.

**Physics.** The ball never uses Chaos physics. The core simulations step themselves at fixed rates: 1/480 s for free kicks (`ShotSimulator.substep`) and 1/240 s for matches (`MatchBall.substep`). The match players step at 1/60 s (`MatchSim.dt`). Run them from a fixed-timestep accumulator in `Tick` and interpolate the drawn positions between steps.

**Randomness.** Port `Rng` (xorshift32) exactly, including `nextFloat` = `(nextUInt >>> 8) / 2^24`. Every random choice in the game goes through it, which is what makes seeded kicks, matches and seasons reproducible. Use `uint32` arithmetic.

## Proving the port matches: golden files

`tools/golden.ts` (run with `npm run golden`) writes JSON fixtures from the TypeScript code:

1. The first 1,000 outputs of `Rng` for five seeds.
2. `ShotSolver.solve` launches for a grid of ball spots, targets, powers and curls.
3. Full `ShotSimulator` reports (outcome, crossing point, speed at the line, curl bend, events) for 500 seeded kicks with walls, keepers and wind.
4. `Difficulty.plan` and `buildWall` for goals 0 to 30, for three seeds.
5. `RunState` scoring for scripted sequences of goals and misses; `Progression.apply`; `DailyChallenge.forDay` for a year of days.
6. The first 10 simulated seconds of three seeded matches (positions of every player and the ball, every 0.5 s), and 24 whole matches with a scripted player on the controls (every event, the score and the stats).
7. A full seeded career season: fixtures, results, final tables, promotion and relegation, transfer market contents.

The C++ tests load these files and compare:
- Integer and discrete results (outcomes, events, tables, market contents) must match exactly.
- Floating-point values must match within 1e-6. JavaScript's `Math.sin` and C++'s `sin` can differ in the last bit.
- Full matches are also checked with the statistical tests already in `src/core/match/test/match.test.ts` (goals per match, possession balance, no stuck states).

Also port every test in `src/core/**/test/` as an automation test. A milestone is done only when all of them pass.

## Milestones

Each milestone ends with something you can play on an Android phone.

### M0. Project and pipeline (about 1 day)
- A blank C++ project `SwerveFC`, Mobile target, landscape only, Vulkan and OpenGL ES 3.2.
- The Model Context Protocol and AllToolsets plugins enabled, the server set to start with the editor, and `.mcp.json` generated.
- The repository with Git LFS.
- An Android development build that opens on a phone.
- **Done when:** an empty level runs on a phone in landscape at 60 fps.

### M1. SwerveCore: done

In `unreal/Source/SwerveCore`, with its tests in `unreal/Source/SwerveCoreTests`. Every ported test and golden check passes from the command line. Running them inside Unreal is part of M0.

- Port `vec`, `rng`, `pitch`, `ball`, `swipe`, `solver`, `shot`, `keeper`, `difficulty`, `run`, `progression`, `daily`, `balls`, `save` (as data only), `match/*` and `career/*`.
- Add the golden-file tests and the ported unit tests.
- **Done when:** every golden and unit test passes from the command line.

### M2. Free kicks, playable (about 5 days)
- A level with the pitch, one goal with a net, a wall, a keeper, the ball and the taker, all driven by `ShotSimulator` and `KeeperBrain`.
- Touch input feeding `SwipeReader` with samples in pixels (y up) and seconds. Where the finger lifts, projected onto the goal plane, is the aim; the same as `FreeKickScene.up` in `src/game/freekick.ts`.
- The camera framing from `FreeKickScene.frame()`: behind the ball, fitted so the goal, the wall and the ball are all in view on any screen shape (numbers below).
- The run flow from `src/game/fkrun.ts`: three lives, streak multiplier, bonuses, a life back every five goals in a row, the results screen and rewards.
- **Done when:** a full run can be played on a phone, and seeded kicks give the same results as the web version.

### M3. Look and feel (about 6 to 8 days)
- **The models and textures are done:** `unreal/Art/`, with the import steps and material recipes in its `README.md`. What is left in M3 is the materials, the light, the movement and the effects.
- **Players:** one body, one keeper and eight heads on a skeleton with the mannequin's bone names; one kit material coloured from the club table. For the animations, Epic's mannequins and the Game Animation Sample are licensed for Unreal projects; check the licence on anything else.
- **Animation:** an Animation Blueprint with idle, jog, sprint, run-up and strike (curled and driven), wall jump, keeper set, dive left and right, catch, parry, celebration, dejection, tackle and header. Time the strike so the foot meets the ball at 0.45 s into the run-up, when the core launches it.
- **Stadium:** an open night stadium, two tiers and no roof, with floodlight towers and LED advertising boards ("SWERVE FC", "PIZZA TECHNOLOGIES", "HARBOUR CITY").
- **Crowd:** a card per person (about 23,000), which stand, cheer in waves and set off camera flashes on goals.
- **Pitch and ball:** grass with mowing stripes, wear in the goalmouths and lines in paint. The ball's eight skins (pattern and colours below) with a trail on hard shots.
- **Nets:** that ripple where the ball hits.
- **Effects:** a light bloom and vignette (both cheap on mobile), turf kicked up on strikes, and confetti on a new best score.
- **Done when:** the M2 run looks like the store art, and holds 60 fps on a mid-range phone at the "High" scalability preset.

### M4. Quick Match (about 8 to 10 days)
- Twenty-two players driven by the `MatchSim` port, the 4-4-2 shape from `Formation`, kits from `Clubs`, and the kit-clash rule from `src/game/match.ts` (the away side changes to a contrasting kit).
- Controls: a virtual stick plus Pass, Shoot (hold to charge), Through, Sprint, Tackle and Switch. Use the Enhanced Input plugin, with the keyboard map from `src/game/match.ts` for testing in the editor.
- The landscape match camera: behind and above the ball, following it, with the numbers below.
- Direct free kicks in range and penalties switch to the swipe, as `MatchSim` already arranges.
- Scoreboard, clock, half time, full time and rewards.
- **Done when:** a match can be played against each of the three Quick Match opponents, and the statistical match tests pass.

### M5. Career and Teams (about 5 days)
- UMG screens for the career hub's tabs (Next match, Table, Squad, Transfers, History), playing or simulating a round, and the end of season with promotion and relegation.
- Career names can be edited: tap a player in Squad or Transfers (`Transfers::Rename`, which refuses an empty name or one in use), a club in the table, or Rename club before starting.
- The Teams editor: rename clubs, change kits, import and export the team file in the format in `docs/team-file.md`, using the platform's file picker.
- **Done when:** a full season can be played and simulated, and an exported team file loads in both versions.

### M6. Menus, shop, saving and sound (about 4 days)
- The main menu, the ball shop, the daily challenge card, settings (sound on or off, graphics quality) and About.
- A splash screen: "Powered by Pizza Technologies".
- Saving with `USaveGame`, using the same fields and repair rules as `sanitize` in `src/core/save.ts`.
- **Sound:** ball strike, post, net, save, whistle and crowd are ready as real recordings in `unreal/Audio`. Still to make: coins and clicks, and a music bed for the menus.
- **Sounds:** import `unreal/Audio/Export` and follow `unreal/Audio/README.md` for the crowd's layers, volumes and distances.
- **Commentary and players' voices** (asked for by the owner): 216 recorded lines, the moments and the rules for who speaks when are in `unreal/Audio/`. `src/game/speech.ts` is a working example of the rules. Move the players' mouths with the sound, and give commentary, voices and subtitles a switch each.
- **Done when:** progress survives closing the app, a hand-damaged save file loads without crashing, and a whole match has commentary without a repeated line or two lines at once.

### M7. Phones and release (about 4 to 5 days)
- **Scalability presets:**
  - Low: no shadows, static crowd, 30 fps.
  - Medium: shadows on the main light only.
  - High: full crowd and effects.
  - Pick the preset automatically from the device on first launch.
- **Size:** compress textures with ASTC, strip unused engine content, and aim for under 150 MB downloaded.
- **Android:** a signed AAB with the existing upload key, version code 8 or higher (1.2.0 is 7), landscape lock and immersive mode.
- **iPhone (on a Mac):** landscape only, full-screen, with the export-compliance flag as in the current `ios/` project.
- **Done when:** the AAB installs over the current app on a test phone, and the game runs a 10-minute session without overheating warnings on a mid-range phone.

### M8. Store refresh (about 1 to 2 days)
- New screenshots and trailer, made the same way as `docs/store/media` (scripted, seeded captures of the real game).
- Update `docs/store/listing.md`: download size, and the data-safety answers, which stay "no data collected".

Total: roughly 7 to 9 weeks of focused work.

## The numbers to carry over

These come straight from `src/core`. If a number here and the code disagree, the code wins.

### Pitch and ball

| What | Value |
|---|---|
| Goal | 7.32 m wide (half-width 3.66), 2.44 m high, posts 0.06 m radius, net 2.0 m deep |
| Ball radius | 0.11 m |
| Wall distance | 9.15 m |
| Keeper's line | 0.35 m in front of the goal line |
| Gravity | 9.81 m/s² |
| Air drag | acceleration = −0.013 × \|v − wind\| × (v − wind) |
| Curl (Magnus) | acceleration = 0.011 × (spin × v); maximum spin 60 rad/s, decaying at 0.25 per second |
| Match pitch | 105 × 68 m; box 40.32 × 16.5 m; six-yard box 18.32 × 5.5 m; penalty spot 11 m; centre circle 9.15 m |
| Ball rolling in matches | speed × e^(−0.35 t) minus 0.9 m/s²; bounces above 0.9 m/s keep 55% of the vertical speed and 88% of the horizontal |

### Swipe and shot

| What | Value |
|---|---|
| Shortest swipe | 6% of the screen height, and at least 35% of it upward |
| Power | swipe speed from 0.6 to 3.2 screen heights per second gives 0 to 100%. Speed is the larger of the whole-swipe average and the last 0.15 s |
| Curl | the swipe's greatest sideways bow over its length: under 3% is straight, 30% is full curl |
| Shot speed | 15 to 32 m/s with power; launch angle at most 0.75 rad |
| Aim | solved by iterating the launch (14 passes) until the ball crosses the goal plane at the aimed point, allowing for drag and curl but not wind (the player reads the wind) |
| Kick moment | 0.45 s after the swipe (the run-up) |

### Goalkeeper (free kicks)

| What | Value |
|---|---|
| Hip height | 1.0 m; body radius 0.24 m; arm radius 0.1 m |
| Catches | shots under 22 m/s into his body, or under 14 m/s into his hands |
| Dive | roll up to 1.45 rad at 7 rad/s; lift rate 3.5; dive rate 5 |
| Re-reads the ball | every 1/30 s, predicting in 1/240 s steps |
| Skill over a run | reaction 0.5 → 0.16 s; dive speed 2.6 → 6 m/s; reach from home 0.8 → 1.5 m; jump reach 0.55 m; misread 0.8 → 0.15 m; reading curl and wind 0 → 60% |

### Difficulty curve (free kicks)

Everything moves from easy to hard as goals go from 0 to 25:
- **Distance:** 16 → 30 m (±1.5 m, kept between 14 and 32 m).
- **Angle:** 0° → up to ±35°.
- **Wall:** none for the first 4 goals. Then 2 players, one more every 4 goals, up to 5, spaced 0.55 m. The outer man is on the line to the near post.
- **Keeper's starting spot:** edges 12% of the way toward the ball's side; 0.4 m back toward the far post when a wall covers the near one.
- **Targets:** 0.5 m radius rings in the corners (±3.1 m across, 1.95 m or 0.5 m high): one from 3 goals, two from 10.
- **Wind:** from 12 goals, sideways, 1 to 2 → 6 m/s.

### Scoring, progress and rewards

- **Run:** 3 lives. A goal is 100 points.
- **Bonuses:**
  - Top corner (at least 2.6 m across and 1.65 m high): +100.
  - Target: +150.
  - Curler (bends at least 1 m): +50.
  - In off the post: +75.
  - Rocket (27 m/s or more at the line): +50.
- **Multiplier on the streak:** ×2 from 2 goals, ×3 from 4, ×4 from 6, ×5 from 8. "On fire" at ×3.
- **Lives:** a miss costs one; every 5 goals in a row gives one back (up to 3).
- **Coins:** score ÷ 50. **XP:** score ÷ 10 + 5 per goal.
- **Levels:** the next level needs 150 + 75 × (level − 1) XP; reaching a level pays 50 × the new level.
- **Daily challenge:** one of six kinds, picked from the date, worth 100 coins. The kinds are top corners, targets, curlers, goals, multiplier and score, with the goals in `src/core/daily.ts`.
- **Ball shop (price in coins):** Classic 0, Midnight 150, Sunset 300, Watermelon 500, Ice 800, Lava 1,200 (glows), Gold 2,000 (glows), Galaxy 3,000 (glows). Colours and patterns are in `src/core/balls.ts`.
- **Match rewards:** a win 60, a draw 30, a loss 10, plus 10 per goal scored.

### Matches

- **Halves:** 180 simulated seconds each, shown as 45 minutes.
- **Speeds:** jog 5.6 m/s, sprint 7.6 m/s, acceleration 16 m/s². Passes are at most 30 m/s; lofted balls at most 34 m/s.
- **Pauses:** 3 s after a goal, 2.5 s at half time, 1.2 s to set up a restart. The AI takes its restarts after 2 s; yours wait up to 6 s.
- **Tackles:**
  - 0.8 s cooldown; a miss stuns the tackler for 0.7 s.
  - Success chance 0.38 + 0.35 × tackler skill − 0.2 × carrier skill + 0.22 × how much the tackle comes from the front.
  - Foul chance on a miss: 60% from behind, 25% from the side, 10% from the front.
- **Shooting error:** 0.25 + 0.9 × (1 − skill) + 0.03 × distance + 0.35 under pressure (an opponent within 2 m), in metres at the goal.

### Career

- **Divisions:** two divisions of 8 clubs, double round robin (14 rounds). 2 go up and 2 go down.
- **Prize money by final position:** 400, 250, 180, 140, 110, 90, 70, 50 coins (×1.5 in Division One).
- **Squad:** 14 to 18 players in a 4-4-2 (1 keeper, 4 defenders, 4 midfielders, 2 forwards).
- **Market:** 12 players, refreshed every 3 rounds. Selling returns 70% of a player's value.
- **Value:** 150 × 1.1^(overall − 60), ×1.25 under 24.
- **Clubs:** all 16 are made up, with their colours and ratings in `src/core/match/club.ts`. You are Harbour City (blue and gold). Keep every club fictional: real club and player names need licences the game doesn't have.

### Camera and timing (the feel)

| What | Value |
|---|---|
| Free-kick camera | 6 m behind the ball and 2.5 m up. Field of view fitted so the ball and the top of the goal (+0.5 m) take up 1/1.32 of the height, and the goal plus 2.5 m each side fits the width; kept between 20° and 75°. It looks between the two, 30% of the way toward the ball's side. |
| After the kick | The camera holds its framing and drifts 15% toward the ball sideways. |
| Taker | Starts 1.7 m behind and 1.25 m left of the ball. After the kick he jogs 1.9 m further left so he doesn't block the goal. |
| Goal celebration | 1.6 s, then GOAL! with the points for 1.3 s. A miss shows after 1.2 s. The next kick sets up 1.1 s later. |
| Match camera (landscape) | 13.5 m behind and 9.5 m above the ball, field of view 44°. |

## Art direction

- **Colours:**
  - Deep blue `#0F1D66` (backgrounds).
  - Harbour City blue `#2F6BFF`.
  - Gold `#FFC928` / `#FFD23F` (highlights, the "FC", the curl trail).
  - Off-white `#F4F6F0`.
  - Ink `#1B1F3B`.
- **Type:** Barlow Condensed ExtraBold for titles and numbers, Barlow SemiBold for text. Both are under the SIL Open Font License and can be bundled.
- **Mood:** a floodlit night match. Bright pitch, dark stands full of colour, gold accents. The icon shows it all: a gold trail curling the ball into the top corner.
- **The current store art** in `docs/store/` (icon, feature graphic, screenshots, trailer) is the reference for colours, framing and tone.

## Risks

- **Phone performance.** Unreal on mid-range Android phones needs care from the first week. Profile on a real phone in every milestone, not only in the editor.
- **Download size.** Expect around 100 to 150 MB, against about 3 MB today. The store listing should say so.
- **Animation assets.** Good football animations are the biggest single quality lever and the most likely licensing trap. Choose sources in M3 before building on them.
- **Royalty.** Unreal is free until a game earns USD 1 million in gross revenue; then Epic takes 5% above that. Swerve FC currently sells nothing, so this applies only if that changes.
