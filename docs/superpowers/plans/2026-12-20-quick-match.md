# Quick Match Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add an 11-a-side Quick Match mode for phones to Top Corner.

**Architecture:** An engine-free, deterministic match simulation goes in `Assets/TopCorner/Core/Match` (namespace `TopCorner.Core.Match`), tested with `dotnet test`. A Unity layer in `Assets/TopCorner/Game/Match` renders it, reads multi-touch input, runs the camera and replays, and hands direct free kicks and penalties to the existing swipe shot.

**Tech Stack:** Unity 6000.7.1f1, URP, Input System (Touchscreen, Keyboard, Gamepad), uGUI, C# 9, System.Numerics in Core, and NUnit 3.

**Spec:** `docs/superpowers/specs/2026-12-20-quick-match-design.md`

## Global Constraints

- Core has no `UnityEngine` references and uses `System.Numerics.Vector3`.
- Fixed simulation step 1/60 s, with 4 ball substeps (1/240 s).
- World frame:
  - The goal team 0 (you) attacks is at z=0; the goal team 1 attacks is at z=-105.
  - Touchlines are at x=±34; the halfway line is at z=-52.5.
- Half length is 180 s of simulation time, shown as 45 minutes.
- Rewards: win 60, draw 30, loss 10, plus 10 coins per goal scored.
- Every new `.cs` file under Assets gets a `.meta` (scratchpad `tools/metas.py`).
- No real club, player or Konami names.

## Review Focus

1. A ball wedged in the corner of the net or post must still resolve as a goal or out of play, never get stuck. The ball-stuck watchdog test pins this.
2. A half ending during a restart or a swipe set piece must still reach HalfTime or FullTime. Pinned by the clock test with a pending restart.
3. Two players reaching a loose ball on the same step: exactly one gets it. Pinned by the possession test.
4. A NaN or runaway position from a degenerate kick (zero distance, target behind the kicker) must not happen. The AI-vs-AI soak asserts finite positions inside bounds.
5. Multi-touch: holding the stick while tapping a button must register both. Handled in `MatchControls` by tracking touch ids; checked in the Editor (it can't be unit tested).

---

### Task 1: Full-length stadium

**Files:** Modify `Game/Stadium.cs`.

**Interfaces:** `Stadium.Build(parent)` now builds both ends. The second goal, net, end stand, boards and floodlights are mirrored by (x, z) → (-x, -105 - z). It also exposes `NetView FarNet`.

- [ ] Grass to z=-114, full markings, a second goal and net, end stand, boards, towers and corner flags. Touchline stands run the full length.
- [ ] Preview render from the side; compile check.

### Task 2: Field, ball and kicks

**Files:** Create `Core/Match/MatchField.cs`, `MatchBall.cs` and `Kicks.cs`. Test: `tests/.../MatchBallTests.cs`.

**Interfaces:**
- `MatchField.ToEnd(Vector3 p, int end)` / `DirToEnd`, where end 0 is z=0 and end 1 is z=-105 (an involution).
- `MatchField.InBox(Vector3 p, int end)` and `MatchField.AttackEnd(int team)`, which equals team.
- `MatchBall.Step(float dt, List<MatchEvent> events)` handles ground, roll, frames and nets at both ends.
- `Kicks.GroundSpeed(float distance, float arriveSpeed)`, `Kicks.Lofted(Vector3 from, Vector3 to, float flightTime)` → velocity, and `Kicks.Shot(Vector3 from, int end, float aimX, float aimY, float power01)` → BallState.

- [ ] Tests:
  - A rolling ball stops.
  - A ground pass of 8/15/25 m arrives within 1 m.
  - A lofted ball lands within 1.5 m.
  - A team-1 shot at end 1 crosses z<-105 inside the posts.
  - A ball hitting a far post bounces back.
  - `ToEnd` ∘ `ToEnd` is the identity.

### Task 3: Teams, players, formation

**Files:** `Core/Match/Club.cs`, `Footballer.cs` and `Formation.cs`. Test: `FormationTests.cs`.

**Interfaces:**
- `Club { Name, Short, Kit, Trim, Rating }` with `Clubs.Home` and `Clubs.Opponents[3]`.
- `Footballer` holds Team, Slot, Role, Pos, Vel, Dir, Stun, KickCooldown, TackleCooldown, Kick/Tackle/Dive anim timers and Celebrate.
- `Formation.Target(team, slot, ballPos, attacking)` → Vector3, and `Formation.KickoffSpot(team, slot, kicking)`.

- [ ] Tests:
  - Targets stay inside the pitch for any ball position.
  - Team 1 is team 0 mirrored.
  - Kickoff spots are in the team's own half, and only the kicking team is in the centre circle.

### Task 4: Match simulation and rules

**Files:** `Core/Match/MatchSim.cs`, `MatchEvent.cs`, `MatchInput.cs` and `Keeper.cs`. Test: `MatchRulesTests.cs`.

**Interfaces:**
- `new MatchSim(MatchConfig, uint seed)`.
- `Step(in MatchInput)` and `Phase`.
- `Score[2]`, `Clock`, `Half`, `Minute`, `Players[22]`, `Ball`, `Owner` and `Controlled`.
- `Events`, `Stats`.
- `ContinueAfterGoal()`, `ContinueAfterHalfTime()` and `ResolveSetPiece(SetPieceOutcome)`.

- [ ] Tests:
  - Over the touchline → throw-in to the other team.
  - Over the goal line by the attacker → goal kick; by the defender → corner.
  - Goal → score and a kickoff for the conceding team.
  - Clock → HalfTime → second half → FullTime.
  - A loose ball is taken by exactly one player.
  - A failed tackle from behind fouls often; a foul in the box gives a penalty.
  - Your free kick in range → SwipeSetPiece, and `ResolveSetPiece(Goal)` scores.
  - The keeper saves a shot straight at him.

### Task 5: AI and user control

**Files:** `Core/Match/TeamAi.cs`, plus changes to `MatchSim`. Test: `MatchAiTests.cs`.

**Interfaces:** `MatchConfig.UserControlled` (false = AI plays team 0 too) and `MatchInput { Move, Sprint, Pass, Through, ShootHeld, Tackle, PressHeld, Switch }`.

- [ ] Tests:
  - Stick input moves the controlled player.
  - A pass towards a free teammate is received.
  - Switching picks the nearest to the ball.
  - A 20-seed AI soak: every match finishes; positions stay finite and in bounds; average goals are 1–8; both teams shoot; possession is 30–70%.
  - The same seed gives the same result.

### Task 6: Unity match layer

**Files:** `Game/Match/FootballerView.cs`, `MatchCamera.cs`, `MatchControls.cs`, `MatchHud.cs`, `MatchScreens.cs`, `MatchReplay.cs` and `MatchDirector.cs`. Modify `GameDirector.cs` (GameState.Match), `CameraRig.cs` (External mode), `Shell.cs` and `Screens.cs` (QUICK MATCH button).

- [ ] Opponent picker, kickoff, play, half-time and full time with rewards, then back to the title.
- [ ] Swipe set pieces through ShotSimulator, goal replays, landscape orientation.
- [ ] Compile check; preview render of a match frame.

### Task 7: Finish

- [ ] Metas, README (controls and the match mode), tests, compile, commit, push, update the PR description.
