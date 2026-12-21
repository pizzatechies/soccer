# Career Mode Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A two-division league career for Quick Match, with a league table, promotion and relegation, saved between sessions.

**Architecture:** League rules live in engine-free `Core/Career` (tested with `dotnet test`); the save stores a `CareerData`. The Unity layer adds a `CareerDirector` with hub, results and season screens, and reuses `MatchDirector` for your match.

**Tech Stack:** Unity 6000.7.1f1, C# 9, uGUI, NUnit on .NET 8.

**Spec:** `docs/superpowers/specs/2026-12-20-career-mode-design.md`

## Global Constraints

- Original club names only; no club is blue.
- `Core` stays free of UnityEngine.
- Save format stays JsonUtility-friendly: public fields, `List<T>`, `[Serializable]`.
- Background simulations touch only `Core` objects.

## Review Focus

- A corrupt or old save (career missing, wrong club ids, bad round index) must repair to a fresh career, not crash.
- Quitting mid-match must record exactly one 0-3 loss and never double-record.
- Leaving the career while background sims run must not apply results to a stale season.
- A season must end after round 14 and start the next with promotion and relegation applied once.
- Ties in the table must order the same way every time.

---

### Task 1: Clubs

**Files:** Modify `Core/Match/Club.cs`; Test `tests/.../LeagueTests.cs`

- [ ] `Clubs.League` (16 clubs incl. Home), `Clubs.ById(string short)`, `Clubs.DivisionOne/DivisionTwo` start lists (ids). Rename Atlas FC to Obsidian FC (OBS).
- [ ] Test: 16 unique ids, none blue-ish (hue near Home's), Home in Division Two.

### Task 2: League rules

**Files:** Create `Core/Career/League.cs`, `Core/Career/CareerData.cs`; Test `LeagueTests.cs`

- [ ] `League.Schedule(IList<string> clubs) -> List<FixtureData>`: 14 rounds, every pair twice, each club once per round.
- [ ] `League.Table(DivisionSeason) -> List<Standing>` sorted by points, GD, GF, id.
- [ ] `League.QuickResult(Club a, Club b, Rng) -> (int, int)` Poisson model.
- [ ] `Career.New(seed)`, `Career.UserFixture`, `Career.RecordUser(us, them)`, `Career.ApplyRound(results)`, `Career.EndSeason() -> SeasonSummary` with promotion and relegation, `SeasonRewards.Coins(position, division)`.
- [ ] `CareerData.Sanitize()` repairs bad data.
- [ ] Tests for each, including a whole season with a fake simulator.

### Task 3: Save

- [ ] `SaveData.career` (CareerData, may be null); Sanitize calls through.

### Task 4: Unity

**Files:** Create `Game/Career/CareerDirector.cs`, `Game/Career/CareerScreens.cs`; Modify `MatchDirector` (career matches, forfeit, CONTINUE), `MatchScreens`, `GameDirector` (StartCareer), `Screens` (CAREER button), `Shell`.

- [ ] Background sims via `Task.Run` of `CareerSim.Play(home, away, seed)`; poll completion.
- [ ] Compile against Unity, metas, README, commit, push, PR description.
