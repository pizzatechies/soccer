# Cloud save and leaderboards

## Why

The player asked for the game to connect to the internet and still play offline. This part backs up progress, lets it follow the player to another phone, and adds a worldwide leaderboard for the free-kick mode. It was written before the project was linked to Unity Cloud, so it sits behind a switch until the owner links it.

## Goals

- **Sign-in:** signs in anonymously when online, with no prompt. An optional "keep my progress" button links a Unity account (Unity Player Accounts), so the save follows the player to another device.
- **Cloud save:** one key, `save`, holding the whole save as JSON. It uploads a few seconds after each save, and when the app goes to the background.
- **Merging:** the newer save wins. A fresh install takes the cloud save, and an empty cloud save never replaces progress. Sound and team-file settings stay per device. The rules are in Core (`SaveSync`) and tested.
- **Leaderboard:** `best-run`, the best free-kick run score. The screen shows the top 10 and your own rank.
- **Offline:** every call can fail without harm. It retries once a minute, and the game never waits on the network except on the leaderboard screen.

## Non-goals (for now)

- Online multiplayer. That is the next phase.
- Server-checked scores. Scores are sent from the device, so a modified game could post a fake score. Moving the submission into a Cloud Code module would stop that. Do it if the leaderboard matters.

## Approaches

1. **Unity Gaming Services, behind a compile switch (chosen).** It uses Unity's own Authentication, Cloud Save and Leaderboards packages. With the `TOPCORNER_ONLINE` switch off, the game compiles with no online code at all, so it works before the project is linked.
2. **Our own server.** Full control, but there would be a server to run, secure and pay for.
3. **Platform services (Google Play Games, Game Center).** Two separate integrations, and no shared leaderboard between Android and iPhone.

## Design

- **`IOnlineBackend`** has two versions:
  - `OfflineBackend`, used when the switch is off;
  - `UgsBackend`, used when it's on.
- **`OnlineSync`** (a MonoBehaviour) does the sign-in, merging, uploads, retries and score submission.
- **`RanksScreen`** opens from LEADERBOARD on the title screen.
- **`SaveStore.Saved`** tells the sync when there's something new to upload. `SaveData.updatedAt` records when the save was written.
- **The Editor menu** **Top Corner → Online services → Turn on** adds the packages through the Package Manager, then sets the switch for Standalone, Android and iOS.
