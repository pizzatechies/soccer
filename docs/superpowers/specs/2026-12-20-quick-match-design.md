# Quick Match — design

## Intent

Top Corner grows from a free-kick challenge into a football game you can play a whole match in, in the spirit of console match games like eFootball. It's played on a phone with touch controls. It's an original game: fictional clubs, our own look, and no Konami names, real teams, real players or copied screens.

The free-kick challenge stays as its own mode, and its swipe shot becomes the way you take free kicks and penalties in a match.

## Goals

- **The match:** a full 11-against-11 match from the title screen ("QUICK MATCH"), with two 3-minute halves and a clock that reads 0'–90'.
- **Controls:** you control one player at a time and the computer plays everyone else. Control switches to the player on the ball. On defence it switches to whoever is nearest the ball when you let go of the stick, and you can also switch with a button.
- **Touch layout:** a floating stick on the left half of the screen. On the right, the buttons change with the situation:
  - Attack: Shoot (hold for power), Pass, Through, Sprint.
  - Defence: Tackle, Press (hold to chase the ball carrier), Switch, Sprint.
  - Keyboard and gamepad work as well, for the Editor.
- **Computer players:** both teams keep a 4-4-2 shape that shifts with the ball. Forwards make runs, carriers choose between passing, dribbling and shooting, defenders press and cover, and keepers position themselves, dive, catch or parry, and distribute.
- **Rules:** goals, throw-ins, corners, goal kicks and fouls (mostly tackles from behind) leading to free kicks, with penalties for fouls in the box.
- **Swipe set pieces:** your direct free kicks within shooting range, and your penalties, switch to the Top Corner swipe shot, with a wall and keeper. Opponents take theirs automatically.
- **Camera:** a TV-style side camera that follows play, and a replay of every goal from behind the goal.
- **Opponents:** choose one of three fictional clubs, which sets the difficulty (Easy, Normal, Hard).
- **Rewards:** results pay coins into the existing save (win 60, draw 30, loss 10, plus 10 per goal you score). The ball you equipped in the Locker is used in matches.

## Non-goals (first version)

Offside, cards, substitutions, extra time and shootouts, injuries, career or league modes, online play, player names, editing tactics, switching ends at half-time, and commentary.

## Anti-goals

- Anything that reads as a copy of eFootball or PES: names, menus, logos, real clubs or players.
- A match that can't be read on a phone: the ball, your player and the buttons must always be clear.
- Controls that need two-handed precision for basic play. Passing to the teammate you point at, and automatic switching, carry most of the work.

## Constraints

- Unity 6.7 LTS (6000.7.1f1), URP, Input System and uGUI, the same as Top Corner. No new packages and no imported art. Everything is built in code.
- Matches are played in landscape: the game rotates the phone's screen for the match and back to auto-rotation afterwards.
- The rules and AI live in engine-free `Core`, are deterministic for a given seed, and are tested with `dotnet test`.
- The world frame is Top Corner's: the goal you attack is at z=0 (mouth facing -z), the goal you defend is at z=-105, the touchlines are at x=±34, and the halfway line is at z=-52.5. You attack towards +z in both halves. That way Top Corner's shot simulator works unchanged for your free kicks and penalties.

## Approaches considered

1. **Engine-free match simulation in `Core`, with a thin Unity layer (chosen).** This is the same split as Top Corner. It can be tested and balanced headless by playing thousands of AI-vs-AI matches, and it's deterministic, which makes goal replays and bug reproduction simple. The cost is that player movement is kinematic (arcade) rather than physics-driven.
2. **Unity physics (Rigidbodies) for the ball and players.** This feels physical with little code, but it can't be tested here without the Editor. It also isn't deterministic across devices and tends to jitter in dribbling.
3. **Separate project or scene for matches.** This duplicates the stadium, save data and menus, and loses the free-kick tie-in.

## How it works (decided)

- **Ball:** reuses `BallPhysics` (gravity, drag, spin) with stronger rolling friction, plus posts, bars and nets at both ends. While a player has the ball it stays at their feet. It's released with a velocity when they pass or shoot.
- **Passes:** aimed at a point. Ground passes use a precomputed roll table so they arrive at a chosen speed. Lofted balls (crosses, clearances, goal kicks) are solved by iterating the flight. Shots reuse `ShotSolver` in the frame of whichever goal is being attacked.
- **Players:** kinematic movement with acceleration limits, a jog and a sprint speed, separation between players, and short stuns after a failed tackle.
- **Tackles:** chance-based. A tackle from behind that fails is usually a foul.
- **Keeper:** sits between the ball and the goal centre, reacts to a predicted shot after a short delay (better for stronger clubs), dives, and catches slow shots or parries fast ones.
- **Phases:** a match runs through Kickoff, Live, Restart, Goal, HalfTime, FullTime and SwipeSetPiece. During Goal, HalfTime and SwipeSetPiece the Unity layer drives the pause (replays and swipe shots) and then calls back into the simulation.

## Left to the builder

Exact tuning (speeds, ratings, AI thresholds), the visuals of players and the HUD, camera framing, and sound reuse.
