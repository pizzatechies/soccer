# Top Corner

A swipe-to-shoot free-kick game for Unity. Swipe from the ball to bend it past the wall and the keeper. Every goal makes the next kick a bit harder, and a run ends when you've used your three lives.

Unity 6.7 LTS (6000.7.1f1) · Universal Render Pipeline · Input System · uGUI

## Play it in the Editor

1. In Unity Hub, choose **Add → Add project from disk** and pick this folder. If Hub offers to install 6000.7.1f1, accept.
2. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

The game builds its stadium, sounds and screens from code when the scene loads. There are no prefabs to wire up. The mouse works like a finger.

It's made for a phone held upright. For that view, set the Game view to a portrait size such as 1080×1920. Wide screens work too, with the camera pulled back.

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

## Building for a phone

Open **File → Build Profiles**, choose Android or iOS, click **Switch Platform**, then **Build**. You'll need that platform's build support module, which you can add in Unity Hub. The game runs at 60 fps and supports both orientations.

## Project layout

| Path | What's there |
|---|---|
| `Assets/TopCorner/Core` | The game rules with no Unity code: ball physics, swipe reading, keeper, difficulty, scoring, progression, shop, daily challenge |
| `Assets/TopCorner/Game` | Everything Unity: the stadium, ball, keeper and wall, camera, effects, sound, HUD and screens |
| `tests/TopCorner.Core.Tests` | NUnit tests for `Core` |
| `docs/superpowers` | The design and the implementation plan |

Ball flight is simulated deterministically in `Core` (`ShotSimulator`). The game uses that to know at the moment of the kick whether a shot will go in, so it can slow down time for top-corner goals and target hits.

## Running the tests

The rules in `Core` are plain C#, so they can be tested without Unity using the .NET 8 SDK:

```bash
dotnet test tests/TopCorner.Core.Tests
```

## Status

This project was written outside the Unity Editor, so it hasn't been opened or played in Unity yet. What has been checked:

- All 104 core tests pass.
- All the code under `Assets` compiles against the Unity 6000.7.1f1 engine, Input System and uGUI assemblies, with no errors and no warnings about obsolete APIs.
- The 3D scene was rendered from the game's own scene-building code in an offline viewer. This checked the camera framing in portrait and landscape, the stadium layout, the wall, the keeper's dive and the target rings.

Not checked yet: anything that needs the Editor or a device. That covers the HUD and menu layout, audio, Unity's real lighting and post-processing, touch feel, and frame rate on phones. The first time you open the project, watch the Console for errors.
