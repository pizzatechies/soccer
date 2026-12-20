# Transfer Market: design

Approved in conversation ("sounds right, build it"). Reverses the Career design's "no transfers" non-goal.

## Intent

Give a career something to plan and spend on between matches: build Harbour City's squad.

## What the player gets

- Harbour City has 16 named, made-up players (11 starters, 5 on the bench): position (GK, DEF, MID, FWD), overall 50-95, age, value.
- Each starter's overall drives their pace, passing, shooting, tackling or saving in the match engine (engine skill = 0.5 + (overall - 50) / 90). AI clubs keep a single team strength.
- **TRANSFERS** on the career hub: **Market** (about 12 players, filter by position, BUY) and **My squad** (SELL at 70% of value, START to swap a bench player in for the weakest starter in the same position, so the 4-4-2 is always valid).
- Prices in the coins you already earn: value = 150 × 1.10^(overall − 60), ×1.25 under 24, ×0.7 over 30, rounded to 10.
- Limits: at most 18 players; you can't sell below 14, or below one keeper, four defenders, four midfielders and two forwards.
- The market refreshes every 3 rounds and between seasons, stronger in Division One.
- Between seasons players age: under 24 improve 1-3, 24-30 change −1 to +1, 31 and over decline 1-3.
- Saved with the career. Careers saved before this get a squad when loaded.

## Approaches

1. Per-player skill in the engine (chosen): a signing really changes how the team plays.
2. Squad average only feeding the team rating: simpler, but every player would still play alike.

## Order of the remaining requests

Agreed as separate projects: (2) editable team file + online data updates, (3) cloud save and leaderboards on Unity Gaming Services, (4) online multiplayer.
