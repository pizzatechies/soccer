# Friend match (online, by code)

## Intent

Two people play one Quick Match against each other, each on their own phone, by sharing a short code. It is the first online multiplayer mode. PLAY ONLINE (random opponents) is built on it; see the end.

## Goals, non-goals

- Goals: a code to share, a fair match (equal strength), a match that keeps playing through a few lost packets, and a clear ending when the connection drops.
- Non-goals for now: rankings or skill-based matching, voice or chat, play across different game versions.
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

## Random opponents (PLAY ONLINE)

Added after friend matches, using the same match and connection.

- **Approaches:** (1) Unity Lobby quick join, with each waiting player holding a Relay room (picked). It needs no server rules, works with any number of players, and reuses the Relay connection as it is. (2) Unity Matchmaker: it needs queues and rules set up on the Dashboard and adds a ticket flow. It pays off with skill-based matching, which nobody needs before there are players. (3) The Multiplayer Sessions API: it is built around Netcode for GameObjects, which this game doesn't use.
- **Search:** quick join an open lobby with the same protocol version (indexed S1). If one is found, read its Relay code (visible to members only), join the room and leave the lobby once connected. If none is found, open a Relay room and a public two-player lobby holding the code, and wait. The waiting player sends a heartbeat every 15 s. Every 10 to 18 s (jittered) it closes its lobby and quick-joins again, so two players who opened lobbies at the same moment still find each other. Once someone connects, the lobby is deleted. A lobby whose room is gone is left, and the search goes on, up to 3 times. The search gives up after 3 minutes.
- **Strangers' clubs:** the colours are kept, but the name and code show as "Online Rival" / "RIV", because the other player's TEAMS screen is free text.
- **Not built:** skill rating, region choice, blocking or reporting players.

## Rematch

- At full time in an online match, PLAY AGAIN becomes REMATCH. Tapping it sends a reliable `Rematch` message with the next round number. When a phone has both its own and the other phone's request, it starts the next match: the host runs a new one, the guest shows it. Neither phone waits for a separate start message.
- Snapshots carry the round number (snapshot format 2, protocol 2). The guest drops frames from any other round, so a late full-time frame from the old match can't end the new one.
- The full-time screen shows "WAITING..." after you tap, "… wants a rematch!" when the other player tapped first, and disables REMATCH if they left or the connection dropped. Each match pays its own coins.
