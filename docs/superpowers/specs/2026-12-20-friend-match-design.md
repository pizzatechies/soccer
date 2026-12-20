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
- **Not built:** nothing from the original list.

## Rematch

- At full time in an online match, PLAY AGAIN becomes REMATCH. Tapping it sends a reliable `Rematch` message with the next round number. When a phone has both its own and the other phone's request, it starts the next match: the host runs a new one, the guest shows it. Neither phone waits for a separate start message.
- Snapshots carry the round number (snapshot format 2, protocol 2). The guest drops frames from any other round, so a late full-time frame from the old match can't end the new one.
- The full-time screen shows "WAITING..." after you tap, "… wants a rematch!" when the other player tapped first, and disables REMATCH if they left or the connection dropped. Each match pays its own coins.

## Matching by skill

- **Rating:** Elo, starting at 1000 and kept between 100 and 3000. K is 40 for the first 10 rated games, then 24. It lives in the save (`onlineRating`, `onlineGames`) and is sent in Hello (protocol 3). PLAY ONLINE matches are rated and friend matches are not. Rules and tests are in `Core/Online/SkillRating.cs`.
- **Search:** the waiting player's lobby carries its rating in N1 (indexed). Quick join filters N1 to within 100 of your rating, widening to 200 after 15 s, 400 after 30 s and anyone after 60 s. The search window belongs to the joining player: a waiting player doesn't filter who joins them, but they re-search on the same widening schedule.
- **Unfinished matches:** a rated match is recorded as pending at kick-off (`pendingRatingOpponent`), and a match that never settles counts as a loss. That covers leaving, a dropped connection, and the app being closed (settled on the next start). An opponent's Bye before full time settles as a win. Each rematch is a new rated match.
- **Approaches considered:** (1) Elo on the phone, with Lobby filters (picked): no server and no Dashboard setup beyond Lobby. (2) Unity Matchmaker with a rating rule and the rating stored in Cloud Save, read by the matchmaker: it is harder to cheat but needs queue and rule setup, and the rating would still be reported by the phone unless the result came from Cloud Code. (3) Glicko-2: better for few games, but more to explain and nothing a casual mode needs yet.
- **Known limits:** ratings are self-reported, so a modified game could claim any rating (clamped to 100-3000). Moving results to Cloud Code would fix it, along with the leaderboard.

## Region choice

- **Setting:** `onlineRegion` in the save; empty means AUTO. It is cleaned to a lower-case Relay region id. Cloud sync keeps each phone's own region, as it does for mute. Rules and tests are in `Core/Online/Regions.cs`.
- **Regions on offer:** `RelayService.ListRegionsAsync` when the online screen opens. The closest region is measured with the QoS package (`GetSortedRelayQosResultsAsync`), which ships with Multiplayer. A search on AUTO waits up to 4 s for that measurement, then carries on without it.
- **Rooms:** opened in the chosen region, else the closest, else wherever Relay decides. If Relay refuses a region, the room is opened without one.
- **Search:** the waiting lobby carries the room's region in S2 (indexed). Quick join filters S2 to the search region: the chosen one always, or the closest for the first 60 s on AUTO and then anywhere. Changing region mid-search restarts the search.
- **Approaches considered:** (1) A cycling REGION button with AUTO via QoS (picked): one control, and it works with whatever regions Relay lists. (2) A full list screen: clearer with many regions, but more UI than a rarely changed setting needs. (3) Broad continents mapped onto Relay regions: friendlier names, but the mapping would need upkeep as Unity adds regions.

## Blocking and reporting

- **Ids:** a player's id comes from the lobby service where it can, since the rival can't fake that. The guest reads the lobby's host id. The host reads the lobby's members when someone connects, then deletes the lobby; the guest stays in the lobby until then. The id in Hello (protocol 4) is the fallback. Ids are cleaned to letters, digits, `-` and `_`, up to 64 characters.
- **Block:** `blockedPlayers` in the save, at most 200 with the oldest dropped first. Cloud sync merges both phones' lists. Rules and tests are in `Core/Online/PlayerBlocks.cs`. Blocking never ends the match in progress, so it can't dodge a loss.
- **Keeping blocked players apart:** when searching, a lobby whose host is blocked (or was turned away this session) is left, and the player opens their own instead. After the hellos, a phone that finds the rival avoided sends `Busy` with its id. Both phones add the other to a session avoid list and carry on searching, without restarting the search clock. A match only starts after both phones send `Ready`, so a phone that is turned away never starts a rated match. A rival who drops before kick-off is also avoided for the session.
- **Report:** Unity Moderation `ReportPlayer` with one of four of its fixed reasons: hacking (CHEATING), left the match (LEFT ON PURPOSE), inactive (NOT PLAYING), exploiting (USING A BUG). One report per rival per match series. The report screen sits on top and swallows taps on its background.
- **Approaches considered:** (1) Unity Moderation (picked): built for this, with reports reviewed on the Dashboard. (2) Writing reports to Cloud Save: needs a reader and a review process of our own. (3) Blocking only, with no reports: it wouldn't tell the developer about cheats.
- **Known limits:** in a friend match there's nothing to block or report. A rival's own Hello id is only trusted when the lobby service hasn't given one.
