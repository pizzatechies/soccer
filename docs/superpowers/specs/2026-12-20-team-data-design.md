# Team data: an editable team file, online updates and offline play

## Why

The player wants real clubs and players in the game. The repository is public, so the game ships with its own made-up clubs, and real names only ever live on the player's own device. They get there in one of two ways: edited in the game, or loaded from a team file the player hosts or pastes in. The game must keep working with no connection at all.

## Goals

- One file format, the **team file**, describes club names, short codes, kit colours and strength, a pool of player names for the transfer market, and an optional starting squad for your club.
- An in-game **TEAMS** screen, opened from the title screen, where you can:
  - rename any club and change its short code and its shirt and shorts colours;
  - set a web address for a team file and download it, or paste a team file from the clipboard;
  - copy the current teams to the clipboard as a team file;
  - reset one club, or everything, to the built-in teams.
- A downloaded file is cached on the device and used offline. With an address set, the game checks it again at most once a day, in the background, and only when the device is online. A failed download changes nothing.
- Your own edits always sit on top of a downloaded file, so an update never wipes them.

## Non-goals

- No real club or player names anywhere in the repository, including examples.
- No hosted file run by us, and no default address.
- No in-game editing of player names or of club strength (the file does those).

## Anti-goals

- A broken, huge or hostile file must never break a game or a save. Bad entries are dropped, not trusted.
- Saves must keep working when clubs are renamed, so the save keys never change.

## Approaches

1. **Override layers over fixed club ids (chosen).** Every club keeps a fixed internal id (today's short code, such as `HBC`). The team file and your edits are layers that change the display name, display code, colours and rating of the club with that id. Saves, fixtures and tables keep using ids, so nothing in a save changes. The league stays at 16 clubs.
2. **Fully data-driven league.** The file could add or remove clubs and change the division size. That is far more flexible, but every save and schedule would depend on the file, and a bad file could break a career.
3. **Editor-only data.** Ship a ScriptableObject edited in Unity. That doesn't help a player on a phone, and doesn't do online updates.

## Design

- `Club` gains `Id`, which is fixed. `Short` becomes the display code. Everything that stores or looks up a club uses `Id`.
- **Core (`Core/Data/TeamPack.cs`)**, with no Unity code:
  - `TeamPack`, `ClubEntry` and `SquadEntry` are serializable classes.
  - `TeamPacks.Apply(params TeamPack[] layers)` first resets every club to the built-in values, then applies each layer in turn.
  - `TeamPacks.Clean(pack)` drops anything invalid:
    - colours must be `#RRGGBB`;
    - names are trimmed to 24 characters;
    - codes must be 2 to 4 letters or digits;
    - ratings are clamped to 0.5–1.05;
    - at most 64 club entries, 2000 names and 30 squad players.
  - `TeamPacks.Export()` writes the current teams as a pack.
  - Transfers take their names from the pack's name pool when there is one. A new career uses the pack's squad when it can fill a 4-4-2 with 14 to 18 players.
- **Unity (`Game/Data`)**:
  - `TeamData` loads `teams_download.json` and `teams_edits.json` from the device's data folder at start. It downloads with `UnityWebRequest`: 15 second timeout, 1 MB limit, http(s) only.
  - It saves the address and the time of the last check in `SaveData`.
  - `TeamsScreen` is the editor. Text entry is a small text field that opens the phone keyboard on touch devices and reads the keyboard on desktop, with no EventSystem needed.
- **Packages:** downloads need Unity's built-in web request module, and the game already uses the audio and particle modules. None of these are in the package list. An Editor-only script adds the missing built-in modules through the Package Manager the first time the project opens.

## Left to the builder

The layout of the TEAMS screen, the swatch palette, and the wording of the status messages.
