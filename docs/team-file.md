# The team file

A team file changes the clubs in Top Corner: their names, scoreboard codes, kit colours and strength. It can also give the transfer market a list of player names, and give your club a starting squad for a new career. Use it to play with any clubs and players you like. The file stays on your device.

The game ships with its own made-up clubs. Nothing in this repository names real clubs or players, and neither should files you add to it.

## Loading a file

Open **TEAMS** on the title screen. Then either:

- **Download:** type the file's web address (it must start with `https://`) and tap **DOWNLOAD**. Any host that serves the plain file works, such as a "raw" link to a gist. The game keeps a copy, so it works offline. While the device is online, it checks the address again once a day. If a check fails, the saved copy stays.
- **Paste:** copy the whole file to the clipboard and tap **PASTE FILE**. No web address is needed.

**COPY FILE** puts the current teams on the clipboard as a team file. That's an easy way to start one: copy, paste into a text editor, change it, then paste or host it.

Changes you make on the TEAMS screen sit on top of the file, so a new download never undoes them. **RESET** on a club drops your changes to it. **RESET ALL** goes back to the built-in teams and forgets the address.

## Format

```json
{
  "title": "My league",
  "clubs": [
    { "id": "HBC", "name": "Bayside United", "code": "BAY", "kit": "#2F6BFF", "trim": "#FFD23F", "shorts": "#1B1F3B", "keeper": "#3BD16F", "rating": 0.86 },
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
| `rating` | Strength from 0.5 (weak) to 1.05 (very strong). Built-in clubs range from 0.58 to 1. |
| `playerNames` | Names the transfer market (and a new squad) pick from, up to 2000. Without it, names are made up. |
| `squad` | Your club's players for a **new** career: 14 to 18 players, enough for a 4-4-2 (at least 1 GK, 4 DEF, 4 MID and 2 FWD). `position` is GK, DEF, MID or FWD. `overall` is 45 to 95, and `age` is 17 to 38. A squad that can't field a team is ignored. A career already under way keeps its squad. |

Bad entries are skipped, not trusted. For example, an unknown `id`, a colour that isn't `#RRGGBB`, or a code with spaces is left out. The TEAMS screen says how many entries were skipped. A file over 1 MB is refused.

Renaming clubs never breaks a career. Saves use the fixed ids, so a career keeps going with the new names.
