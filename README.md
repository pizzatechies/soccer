# Swerve FC

A 3D football game for Android, iPhone and the web, by Pizza Techies. Powered by Pizza Technologies.

- **Free Kicks:** swipe from the ball to bend it past the wall and the keeper. Every goal makes the next kick harder, and a run ends when you've used your three lives.
- **Quick Match:** 11-a-side against one of three made-up clubs, with an on-screen stick and buttons (or a keyboard).
- **Career:** take Harbour City through league seasons, with a table, promotion and relegation, a squad to pick and a transfer market. Tap any player's or club's name to change it.
- **Teams:** rename the clubs and change their kits, or import and export a team file ([format](docs/team-file.md)).

A commentator and the players react to what happens, over real crowd recordings. The voices are computer-made (switch them off with **Voices** in the menu).

It plays offline. Progress is saved on the device. The phone apps can show ads: see [docs/ads.md](docs/ads.md).

Built with TypeScript, [three.js](https://threejs.org) and [Vite](https://vite.dev), and packaged as an app with [Capacitor](https://capacitorjs.com).

## Run it

You need Node.js 24.

```bash
npm install
```

```bash
npm run dev
```

Open the address it prints. The mouse works like a finger. Hold the window wide: the game is made for landscape.

```bash
npm test
```

runs the unit tests for the game rules (ball physics, the keeper, free-kick difficulty, the match engine, career and transfers).

## How it's laid out

| Folder | What's in it |
|---|---|
| `src/core` | The game rules, with no graphics: ball physics, shot simulator, keeper, difficulty, scoring, saves. `src/core/match` is the 11-a-side engine; `src/core/career` the league, transfers and team files. All tested. |
| `src/game` | What you see and hear: the three.js stadium and players (`stage.ts`), free kicks, the match view and controls, menus and screens, sound. The crowd, ball and whistle are real public-domain recordings in `public/sounds` ([sources](unreal/Audio/sources.json)). |
| `android`, `ios` | The Capacitor app projects. |
| `art` | Source art: app icon, Pizza Technologies logo and splash. |
| `plugins/levelplay` | Ads in the phone apps, through Unity LevelPlay. |
| `docs` | Publishing guide, ads guide, store listing text, team file format. |
| `web` | The privacy policy page. |
| `unreal` | The Unreal Engine 5 version, in progress: the game rules in C++ so far. See [unreal/README.md](unreal/README.md). |

## How to play

- **Free kicks:** swipe from the ball toward the goal. Where your finger lifts is where you aim; a faster swipe shoots harder and a curved swipe bends the ball. Each goal scores 100, plus bonuses for the top corner (+100), a target ring (+150), a curler (+50), in off the post (+75) and a rocket (+50). Goals in a row raise the multiplier up to ×5. A miss costs a life; every 5 goals in a row earns one back.
- **Matches:** move with the stick (or WASD / arrows). With the ball: **PASS** (J), **SHOOT** (hold K, release to shoot), **THRU** ball (L), **SPRINT** (Shift). Without it the buttons become **TACKLE**, **PRESS** (hold to chase the ball) and **SWITCH** player. Free kicks near the box and penalties switch to the swipe.
- **Coins** from runs and matches buy balls in the **Ball shop** and players in Career.

## Build the app

See [docs/publishing.md](docs/publishing.md) for the APK, the Play Store AAB, the iPhone IPA and the web version.
