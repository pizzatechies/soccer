# Career Mode: design

## Intent

Give the match game a reason to keep playing: take Harbour City through league seasons, with a table to climb, a title to win, and promotion and relegation between two divisions. Approved in conversation ("sounds right, build it") on the proposal below.

## What the player sees

- **CAREER** button on the title, next to QUICK MATCH.
- **Hub** (landscape): the division's league table (P, W, D, L, GF, GA, GD, Pts) with your row highlighted and the promotion and relegation places tinted; your next fixture with the opponent's strength; last round's results; **PLAY MATCH**, **SIMULATE** and **BACK**.
- **Playing a round:** your match is a normal Quick Match against that opponent. The other three games in your division are simulated by the real match engine (AI against AI) on a background thread while you play. The other division's games use a quick rating-based result.
- **After each round:** a results screen with every score in your division and the table, with arrows for movement.
- **Season end:** final position, then CHAMPIONS / PROMOTED / RELEGATED / a plain finish. Coins paid by position. History of all seasons (titles, promotions).

## Rules

- Two divisions of 8 clubs: Division One (top) and Division Two. You start in Division Two.
- Double round robin: 14 rounds. 3 points for a win, 1 for a draw. Ties are split by goal difference, then goals scored, then name.
- Top 2 of Division Two go up, bottom 2 of Division One go down (AI clubs move too).
- Quitting your match counts as a 0-3 loss. SIMULATE plays your match AI against AI.
- Match coins as in Quick Match (MatchRewards). Season coins by position: 400, 250, 180, 140, 110, 90, 70, 50, ×1.5 in Division One.
- The career is saved after every round, inside the existing save.

## Clubs

16 fictional clubs, none blue (you are blue). Ratings: Division One 0.82 to 1.0, Division Two 0.58 to 0.74; Harbour City stays 0.85. The Quick Match club "Atlas FC" is renamed "Obsidian FC" because a real club uses the Atlas name.

## Approaches

1. **Real engine for every AI game, synchronously:** honest, but 7 games a round would stall the phone for seconds.
2. **Rating-based results for everything:** instant, but results don't come from the game's football.
3. **(Chosen)** Real engine for your division's games on a background thread during your match; quick model for the other division, which you only see in its final standings.

## Left to the builder

Exact layout of screens, the quick-result model (calibrated near the engine's 1.2 to 1.7 goals a match), kit colours.

## Non-goals

Transfers, player stats, squad management, cups, ratings that change.
