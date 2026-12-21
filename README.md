# Top Corner

A football game for Unity with two modes:

- **Top Corner:** swipe-to-shoot free kicks. Swipe from the ball to bend it past the wall and the keeper. Every goal makes the next kick a bit harder, and a run ends when you've used your three lives.
- **Quick Match:** a full 11-a-side match against one of three fictional clubs, played in landscape with an on-screen stick and buttons.
- **Career:** take Harbour City through league seasons, with a league table, promotion and relegation.

Unity 6.7 LTS (6000.7.1f1) · Universal Render Pipeline · Input System · uGUI

## Play it in the Editor

1. In Unity Hub, choose **Add → Add project from disk** and pick this folder. If Hub offers to install 6000.7.1f1, accept.
2. Wait for the first import. A small Editor script (`Assets/TopCorner/Editor/ModuleSetup.cs`) adds Unity's built-in Audio, Particle System and UnityWebRequest modules through the Package Manager if they're missing. The Console shows "built-in modules added". If you see compile errors about `AudioSource`, `ParticleSystem` or `UnityWebRequest`, open **Window → Package Manager → Built-in** and enable those three modules yourself.
3. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

The game builds its stadium, sounds and screens from code when the scene loads. There are no prefabs to wire up. The mouse works like a finger.

Top Corner is made for a phone held upright. For that view, set the Game view to a portrait size such as 1080×1920. Wide screens work too, with the camera pulled back. Quick Match is made for landscape, so use a size such as 2340×1080 for it.

## How to play

- **Swipe from the ball toward the goal.** Where the swipe ends is where you aim. A longer, faster swipe shoots harder, and a curved swipe bends the ball.
- **Scoring:** each goal is worth 100 points, plus bonuses:

  | Bonus | Points |
  |---|---|
  | Top corner | +100 |
  | Hit a target ring | +150 |
  | Curler | +50 |
  | In off the post | +75 |
  | Rocket (27 m/s or faster) | +50 |

- **Streaks:** goals in a row raise your multiplier to ×2 at 2, ×3 at 4 (you're **on fire**), ×4 at 6 and ×5 at 8.
- **Lives:** a miss costs one of your three lives. Every 5 goals in a row earns one back.
- **Getting harder:** with every goal the ball moves further out and wider, and the keeper gets sharper. Target rings appear after 3 goals, a defensive wall after 4 and wind after 12. It's at its hardest from 25 goals on.
- **Between runs:** coins and experience add up. Spend coins on eight balls in the **Locker** (some of them glow). A daily challenge pays 100 bonus coins.

Your progress is saved on the device with `PlayerPrefs`.

## Quick Match

Tap **QUICK MATCH** on the title screen and pick an opponent. You are Harbour City (blue).

| Opponent | Level |
|---|---|
| Redcliffe Rovers | Easy |
| Northgate Athletic | Normal |
| Obsidian FC | Hard |

- **The match:** two 3-minute halves, with the clock running from 0' to 90'. Both teams play a 4-4-2, and you attack to the right of the screen in both halves. The camera follows the ball from the side of the pitch, like a TV broadcast, and every goal gets a slow-motion replay from behind the net (tap to skip).
- **Rules:** throw-ins, corners, goal kicks, and fouls that give free kicks and penalties. There is no offside, there are no cards and there are no substitutions.
- **Free kicks and penalties:** when your team wins a free kick within shooting range, or a penalty, the game switches to the Top Corner swipe: swipe to shoot past the wall and the keeper.
- **Coins at full time:** 60 for a win, 30 for a draw, 10 for a loss, plus 10 for each goal you score. They go into the same coins as Top Corner, for the Locker.

The phone turns to landscape for the match and back again afterwards.

### Play a friend

Tap **PLAY A FRIEND** on the opponent picker. One of you taps **MAKE A CODE** and reads out the six-letter code; the other types it in and taps **JOIN**. Both phones need to be online, and online services must be turned on (see below).

- The phone that made the code plays at home, attacking right. The friend plays away, attacking left.
- Each of you brings your own club, with its name and colours from your TEAMS screen. Both teams play at the same strength, so the better player wins.
- The match runs on the host's phone. The friend's phone sends its controls and shows the host's match, about 20 updates a second, smoothed in between.
- Free kicks and penalties are played out on the pitch rather than with the swipe, and goals have no replay. The pause button opens the menu but the match keeps going.
- If either phone loses the connection for 10 seconds, the match ends and you both go back to the menu. Each phone gets the usual coins at full time.
- At full time, tap **REMATCH**. The next match starts when you've both tapped it, and the full-time screen shows when the other player is waiting for you.

### Play online

Tap **PLAY ONLINE** on the opponent picker to play someone you don't know. The game joins a player who is already waiting, or waits for one to turn up. It gives up after three minutes; tap **SEARCH AGAIN** to keep trying. The match itself plays just like a friend match. The other player's club keeps its colours but shows as **Online Rival (RIV)**, because a name typed into someone else's TEAMS screen could be anything. Only players on the same game version are matched.

PLAY ONLINE matches are rated. Everyone starts at **1000**. A win raises your rating and a loss lowers it, by more when the result is a surprise: beating someone rated well above you earns about 20 points, and beating someone well below earns 2 or 3. Your first 10 games move your rating faster, so you find your level quickly. The search looks for opponents within 100 of your rating, then 200 after 15 seconds, 400 after 30, and anyone after a minute. The PLAY ONLINE screen shows the range being searched. Full time shows your new rating and the change.

- Leaving a rated match early, closing the app mid-match, or losing the connection counts as a loss. If your opponent walks off, it counts as your win.
- Friend matches are never rated.

**Blocking and reporting:** in a PLAY ONLINE match, the pause menu and the full-time screen have **BLOCK** and **REPORT** buttons.
- **BLOCK** means you're never matched with that player again. The current match carries on, so blocking doesn't get you out of a loss. If a blocked player is found anyway, both phones quietly carry on searching and skip each other for the rest of the session. **UNBLOCK ALL** on the PLAY ONLINE screen clears your list. Blocks are saved with your progress, so they follow your account when cloud save is on.
- **REPORT** sends the player to Unity Moderation for one of four reasons: cheating, leaving on purpose, not playing, or using a bug. You can report each rival once per match. Reports show up in the Unity Dashboard under **Moderation** for you to review.
- Friend matches have no BLOCK or REPORT buttons: you chose who to play.

**Region:** the **REGION** button on the PLAY ONLINE and PLAY A FRIEND screens picks where matches are played. Tap it to cycle through **AUTO** and each region the service offers; your choice is saved on this phone.
- **AUTO** (the default) measures which region is closest and opens rooms there. PLAY ONLINE looks for players in that region first, then anywhere after a minute.
- **A region you pick** is kept for the whole search. You only meet players in that region, which is useful for playing friends abroad or finding a busier region.
- In a friend match, the host's region is used. Changing region during a PLAY ONLINE search restarts the search there.
- Your rating is saved with your progress, and backed up to the cloud when online services are on. It's kept on the phone, so it isn't protected against a modified copy of the game.

## Career

Tap **CAREER** on the title screen. Your career is saved after every round, so you can stop at any time and carry on later.

- **Two divisions of eight clubs.** You start in Division Two. Everyone plays everyone home and away, which makes 14 rounds. A win is worth 3 points and a draw 1. Ties are split by goal difference, then goals scored.
- **The hub** shows your division's table, your next opponent (home or away, how strong they are and where they stand), and last round's results. Promotion places are tinted green and relegation places red. Choose **PLAY MATCH** to play the game yourself, or **SIMULATE** to let the match engine play it for you.
- **Other games:** the rest of your division's games are played by the real match engine, AI against AI, while you play yours. The other division's games get a quick result based on the two clubs' strengths.
- **After each round** you see every result in your division and the table, with arrows showing who went up and down.
- **End of the season:** the top two of Division Two go up and the bottom two of Division One go down. You also get coins for where you finish: 400, 250, 180, 140, 110, 90, 70 or 50, times 1.5 in Division One. Your titles and promotions are kept.
- Quitting one of your career games counts as a 0-3 loss. Match coins are paid as in Quick Match.

The 16 built-in clubs are made up. Harbour City is the only club in blue. You can rename and recolour them on the TEAMS screen (below).

### Transfer market

Tap **TRANSFERS** in the career hub. Every player in your squad has a position, an overall rating and an age. Your eleven best players start, in a 4-4-2, and the match engine plays each of them at their own level, so better players really do make the team faster, sharper and harder to beat. Your team rating is shown in the hub.

- **Market:** 12 players for sale, with the club they come from and their price. The market changes every three rounds, and has stronger players while you are in Division One. Prices rise with rating, are higher for players under 24 and lower for players over 30.
- **Buying** costs coins from the same purse as Quick Match and the free kicks. A signing who is better than your weakest starter in that position goes straight into the team.
- **My squad:** sell a player for 70% of their value, or tap **START** to put a bench player into the team. You keep between 14 and 18 players, and you always keep enough players to fill every position in the team.
- **Each new season** every player gets a year older. Young players improve, and players over 30 slowly decline.

### Controls

| | Touch | Keyboard | Gamepad |
|---|---|---|---|
| Move | Put your left thumb down anywhere on the left half, then slide | WASD or arrow keys | Left stick |
| Sprint | **SPRINT** (hold) | Shift | Right trigger |
| Shoot | **SHOOT**: hold for power, release to shoot. The stick picks the side. | K (hold) | B / East (hold) |
| Pass / through ball | **PASS** / **THROUGH** | J / L | A / South, Y / North |
| Tackle | **TACKLE** | K | B / East |
| Press the ball carrier | **PRESS** (hold) | E (hold) | A / South (hold) |
| Switch player | **SWITCH** | Space | X / West |
| Pause | **II** (top right) | Esc or P | |

The yellow ring marks the player you control. The right-hand buttons change when you lose the ball, from SHOOT, PASS, THROUGH and SPRINT to TACKLE, PRESS, SWITCH and SPRINT. Without the ball, control moves to the player nearest the ball when you stop steering, and you can switch yourself at any time. A light-blue ring shows where a pass is going.

When the player you control takes a throw-in, corner, kick-off or free kick, a hint at the bottom of the screen says which button to press. If you wait too long, they take it themselves.

## Teams: real clubs, your way, online or offline

Tap **TEAMS** on the title screen. You can:

- **Rename and recolour any club:** tap it, then change its name, its scoreboard code, and its shirt and shorts colours.
- **Load a team file:** a small JSON file with club names, codes, colours and strength, plus player names for the transfer market and a starting squad for your club. Download it from a web address (https) or paste it from the clipboard. **COPY FILE** gives you the current teams as a file to start from.

Everything stays on your device. A downloaded file is saved, so the game plays the same offline. While online, the game checks the address again once a day, and a failed check changes nothing. Your own changes sit on top of the file. Renaming clubs never breaks a career in progress.

This repository only ships made-up clubs. To play with real clubs and players, put their names in your own team file or type them in on the TEAMS screen. The format is in [docs/team-file.md](docs/team-file.md).

## Online: cloud save, leaderboard and friend matches

The game plays fully offline. Online services are off until you turn them on, because they need your own Unity Cloud project. Once on, the game signs in quietly when there's a connection. It backs up your save and posts your best free-kick run to a worldwide **LEADERBOARD** (on the title screen). If you go offline, it catches up next time. It also lets you **PLAY A FRIEND** or **PLAY ONLINE** from Quick Match. **KEEP MY PROGRESS** on the leaderboard screen links a Unity account, so your progress follows you to another phone.

To turn them on (once):

1. **Link the project:** in the Editor, open **Edit → Project Settings → Services**, sign in, and create or pick a Unity Cloud project.
2. **Turn on online services:** choose **Top Corner → Online services → Turn on**. This adds the Authentication, Cloud Save, Leaderboards Multiplayer (Relay, Lobby and Unity Transport) and Moderation packages through the Package Manager, then switches the online code on (the `TOPCORNER_ONLINE` define) for desktop, Android and iOS.
3. **Create the leaderboard:** in the [Unity Dashboard](https://cloud.unity.com), open your project and go to **Products → Leaderboards → Create**. Give it the ID `best-run`, sort it high to low, and set it to keep each player's best score.
4. **For KEEP MY PROGRESS:** in the Dashboard, open **Player Authentication → Identity providers** and add **Unity Player Accounts**.
5. **For friend and online matches:** in the Dashboard, turn on **Multiplayer → Relay** (both kinds of match), **Multiplayer → Lobby** (PLAY ONLINE) and **Moderation** (reports). Both have a free tier; check the current limits on the Dashboard before you release the game.

**Top Corner → Online services → Turn off** switches the online code back out. Scores are sent from the device, so a modified copy of the game could post a fake score. If the leaderboard matters, move score submission into a Cloud Code module.

## Publishing

GitHub builds the Android APK and AAB, the iOS IPA and the web version, and can send them to Google Play, TestFlight and GitHub Pages (`.github/workflows/release.yml`). Store settings (publisher Pizza Techies, app ID `com.pizzatechies.topcorner`, icon, 64-bit Android, iOS signing) are applied before every build by `Assets/TopCorner/Editor/ReleaseSettings.cs`. To build on your own computer instead, use **Top Corner › Release** in the Unity menu bar (APK, AAB, web or iOS Xcode project, saved in `Builds/`). The accounts, keys and secrets to set up, in order, are in [docs/publishing.md](docs/publishing.md). The store text, rating answers, data-safety answers and artwork are in [docs/store](docs/store/listing.md), and the privacy policy is `web/privacy.html`.

## Browser demo

`web-demo/index.html` is a small, separate web version you can play on a phone or a computer without Unity: free kicks by swiping, and a 5-a-side quick match with a thumb stick and buttons (keys: WASD, J, K, Shift). It is one HTML file that uses three.js; open it in a browser. It is a taster, written apart from the Unity game, and doesn't share its code, saves or online features.

## Building for a phone

Open **File → Build Profiles**, choose Android or iOS, click **Switch Platform**, then **Build**. You'll need that platform's build support module, which you can add in Unity Hub. The game runs at 60 fps and supports both orientations.

## Project layout

| Path | What's there |
|---|---|
| `Assets/TopCorner/Core` | The game rules with no Unity code: ball physics, swipe reading, keeper, difficulty, scoring, progression, shop, daily challenge |
| `Assets/TopCorner/Core/Career` | The league with no Unity code: clubs' fixtures, the table, results, promotion and relegation, season coins, squads and transfers |
| `Assets/TopCorner/Core/Data` | Team files with no Unity code: checking them and laying them over the built-in clubs |
| `Assets/TopCorner/Core/Match` | The 11-a-side match with no Unity code: pitch and ball, kicks, the 4-4-2, team AI, keepers, your controls, rules and restarts |
| `Assets/TopCorner/Game` | Everything Unity: the stadium, ball, keeper and wall, camera, effects, sound, HUD and screens |
| `Assets/TopCorner/Game/Career` | Career in Unity: the hub, league table, round results and season-end screens, and the director that runs the games in the background |
| `Assets/TopCorner/Game/Data` | The TEAMS screen, and loading, downloading and caching team files |
| `Assets/TopCorner/Game/Online` | Cloud save, sign-in, the leaderboard screen and the online-match connection (Unity Gaming Services, Relay and Lobby behind the `TOPCORNER_ONLINE` switch) |
| `Assets/TopCorner/Core/Online` | Which save wins when the device and the cloud disagree, and the friend-match messages: controls, hello, and events that survive lost packets |
| `Assets/TopCorner/Editor` | Editor-only scripts: adding the built-in Unity modules the game needs, and the **Top Corner → Online services** menu |
| `Assets/TopCorner/Game/Match` | Quick Match in Unity: the players, TV camera, touch controls, HUD, screens, goal replay, the friend-match screen and driver, and the director that runs it |
| `tests/TopCorner.Core.Tests` | NUnit tests for `Core` |
| `docs/superpowers` | The design and the implementation plan |

Ball flight is simulated deterministically in `Core` (`ShotSimulator`). The game uses that to know at the moment of the kick whether a shot will go in, so it can slow down time for top-corner goals and target hits. The match (`MatchSim`) is deterministic too: it steps 60 times a second from a seed, so whole AI matches run in the tests.

## Running the tests

The rules in `Core` are plain C#, so they can be tested without Unity using the .NET 8 SDK:

```bash
dotnet test tests/TopCorner.Core.Tests
```

## Status

This project was written outside the Unity Editor, so it hasn't been opened or played in Unity yet. What has been checked:

- All 215 core tests pass. They include 20 full AI-against-AI matches, which must finish with sensible scores, shots and possession.
- All the code under `Assets` compiles against the Unity 6000.7.1f1 engine, Editor, Input System and uGUI assemblies, with no errors and no warnings about obsolete APIs. The online code also compiles with the switch on, against Authentication 3.9.1, Cloud Save 3.4.2, Leaderboards 2.4.1, Multiplayer 2.6.0 and Unity Transport 2.7.5 built from their packages.
- PLAY ONLINE's search (Lobby quick join, or open a room and wait) compiles against Multiplayer 2.6.0 but has not run against the real service.
- Friend matches are tested without a network: a host and a guest match connected by a fake link that drops 30% of packets. They have not yet been played between two real phones.
- The 3D scene was rendered from the game's own scene-building code in an offline viewer. This checked the camera framing in portrait and landscape, the full-length stadium, the wall, the keeper's dive and the target rings. For Quick Match it checked the players and the TV camera mid-match, and the replay camera.
- In simulated matches (30 per opponent, AI against AI) there are about 1.2 to 1.7 goals a match and about 60% of passes reach a team-mate.

Not checked yet: anything that needs the Editor or a device. That covers the HUD, menu and button layout (the career screens are laid out for wide phone screens and may crowd on a 4:3 tablet), typing on the TEAMS screen with a phone keyboard, downloading a team file on a device, anything that talks to Unity Gaming Services (the project isn't linked yet), audio, Unity's real lighting and post-processing, touch feel, how the match plays with a person in control, and frame rate on phones. The first time you open the project, watch the Console for errors.
