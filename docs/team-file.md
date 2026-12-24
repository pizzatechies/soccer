# The team file

A team file changes the clubs in Swerve FC: their names, scoreboard codes, kit colours and strength. It can also give the transfer market a list of player names, and give your club a starting squad for a new career. Use it to play with any clubs and players you like. The file stays on your device.

The game ships with its own made-up clubs. Nothing in this repository names real clubs or players, and neither should files you add to it.

## Loading a file

Open **Teams** on the main menu.

- **Import file** loads a team file (`.json`) from your device. It replaces the file you loaded before. Problems in the file are fixed or skipped, and the game tells you how many.
- **Export file** saves the current teams as `swervefc-teams.json`. That's an easy way to start one: export, change it in a text editor, then import it.
- Tap a club to change its name, code and colours by hand. Your changes are saved into the active team file, so **Export file** includes them.
- **Reset all** goes back to the built-in teams.

Everything stays on the device and works offline.

## Format

```json
{
  "title": "My league",
  "clubs": [
    { "id": "HBC", "name": "Bayside United", "code": "BAY", "kit": "#2F6BFF", "trim": "#FFD23F", "shorts": "#1B1F3B", "stripes": "#F4F6F0", "keeper": "#3BD16F", "rating": 0.86 },
    { "id": "RED", "name": "Millbrook Town", "code": "MBT" }
  ],
  "playerNames": ["Sam Okafor", "Lee Marsh", "Dani Rocha"],
  "squad": [
    { "name": "Sam Okafor", "position": "GK", "overall": 78, "age": 27 },
    { "name": "Lee Marsh", "position": "DEF", "overall": 74, "age": 24 }
  ]
}
```

Every field is optional. Anything left out keeps its current value.

| Field | What it does |
|---|---|
| `id` | Which club to change. It is fixed and never shown. HBC is your club. The others are, in Division One at the start: OBS, KGM, IRV, HMR, SAL, WHW, CPT, NTH; in Division Two: HBC, ASH, THW, GRW, PTE, RED, LNH, FRN. Quick Match's opponents are RED (easy), NTH (normal) and OBS (hard). |
| `name` | Up to 24 characters. |
| `code` | The scoreboard code: 2 to 4 letters or digits. |
| `kit`, `trim`, `shorts`, `keeper` | Colours as `#RRGGBB`: the shirt, the shirt's trim and numbers, the shorts, and the keeper's shirt. If two sides' shirts look alike in a match, the away side changes. |
| `stripes` | The colour of vertical stripes on the shirt, as `#RRGGBB`. `""` or `"none"` makes the shirt plain. Left out, the shirt stays as it is. An away side whose shirt clashes changes to a plain kit. Built-in striped sides: Redcliffe (RED), Kingsmere (KGM), Westholme (WHW) and Port Ellery (PTE). |
| `rating` | Strength from 0.5 (weak) to 1.05 (very strong). Built-in clubs range from 0.58 to 1. |
| `playerNames` | Names the transfer market (and a new squad) pick from, up to 2000. Without it, names are made up. |
| `squad` | Your club's players for a **new** career: 14 to 18 players, enough for a 4-4-2 (at least 1 GK, 4 DEF, 4 MID and 2 FWD). `position` is GK, DEF, MID or FWD. `overall` is 45 to 95, and `age` is 17 to 38. A squad that can't field a team is ignored. A career already under way keeps its squad. |

Bad entries are skipped, not trusted. For example, an unknown `id`, a colour that isn't `#RRGGBB`, or a code with spaces is left out. The TEAMS screen says how many entries were skipped. A file over 1 MB is refused.

Renaming clubs never breaks a career. Saves use the fixed ids, so a career keeps going with the new names.
