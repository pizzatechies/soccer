# Friend match (online, by code)

## Intent

Two people play one Quick Match against each other, each on their own phone, by sharing a short code. It is the first online multiplayer mode. Random matchmaking comes later, once there are players to match.

## Goals, non-goals

- Goals: a code to share, a fair match (equal strength), a match that keeps playing through a few lost packets, and a clear ending when the connection drops.
- Non-goals for now: random opponents, rankings, rematch, voice or chat, play across different game versions.
- Anti-goals: a match that freezes or desyncs silently; a match that needs open ports or a server of our own.

## Approaches considered

1. **Host runs the match, guest draws snapshots (picked).** The host steps the normal `MatchSim` with two human sides; the guest sends controls and shows compact snapshots. It is simple, and it can't desync because there is only one match. The guest sees the match about 0.1 s late and feels its own presses one round trip late, which is fine for a casual friend match.
2. Lockstep: both phones run the match from the same inputs. It needs very little bandwidth, but any difference in floating-point results between phones (different chips or compilers) desyncs the match for good, and every frame waits for the slower connection.
3. Netcode for GameObjects with networked objects. This is heavier, and it doesn't fit a simulation that already lives outside Unity in `Core`.

## Design

- **Connection:** Unity Relay plus Unity Transport (DTLS). The host gets a 6-character join code, and neither phone needs an open port. Messages use a reliable ordered pipeline (hello, bye) and an unreliable sequenced pipeline with fragmentation (controls, snapshots). Everything is behind the `TOPCORNER_ONLINE` switch, with an offline stub otherwise.
- **Hello:** the protocol version plus the sender's club name, code and colours. The receiver cleans them like a team file. Both clubs get rating 0.85. On a version mismatch, each phone shows a message and hangs up.
- **Match:** `MatchConfig.AwayHuman` gives the away team to the guest. Online matches use `HoldPauses = false` (goals and half time move on by themselves), `SwipeSetPieces = false`, and have no replay and no pause (the menu sits on top while play continues).
- **Controls:** about 30 packets a second. Held buttons are sent as they are. Pass, through ball, tackle and switch are running counts, so a press arrives exactly once even if its first packet is lost.
- **Snapshots:** about 20 a second. Each carries the clock, phase, score, ball, all 22 players (quantized to 1 cm), stats, goals, and the last 24 numbered events. The guest plays each event once. The guest draws 0.12 s behind the newest snapshot, blends between the two around it, and runs slightly fast or slow to keep that gap.
- **Ending:** a Bye message when someone leaves, and a 10-second silence counts as lost. Either way, the match shows "YOUR FRIEND LEFT" or "CONNECTION LOST" and goes back to the menu. At full time each phone pays its own coins from its own side's result.

## Left to the builder

- Relay must be turned on in the Unity Dashboard. Check the free-tier limits before release.
- Not yet tried on two real phones. Watch for: snapshot size on poor networks, and how the guest's delay feels.
