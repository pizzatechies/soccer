# Top Corner store listing

The text and answers for Google Play and the App Store, ready to paste. The pictures are in this folder:

| File | For |
|---|---|
| `icon-512.png` | Google Play app icon (512 × 512) |
| `icon-1024.png` | App Store icon (1024 × 1024; the build already contains it, App Store Connect reads it from there) |
| `feature-graphic-1024x500.png` | Google Play feature graphic |

Screenshots have to come from the real game, so take them from the first build (see `docs/publishing.md`).

## Names and text

**App name** (both stores, 30 characters at most): `Top Corner`

**App Store subtitle** (30 at most): `Free kicks and full matches`

**Google Play short description** (80 at most):
`Bend free kicks into the top corner, then win the league with your club.`

**Full description** (both stores):

```
Curl it over the wall. Bend it round the keeper. Find the top corner.

FREE KICKS
Swipe to shoot. Where your finger lifts is where the ball goes; a faster swipe hits harder and a curved swipe bends it. Each goal makes the next kick harder: a longer distance, a bigger wall, a sharper keeper. Hit the top corner for bonus points and keep your streak alive.

QUICK MATCH
Full 11-a-side football against clubs from easy to hard. Pass, shoot, cross, tackle and sprint with simple touch controls, or plug in a controller. Watch the replay of every goal.

CAREER
Take your club through a full league season. Play your matches or sim them, climb the table, win promotion, and avoid the drop.

TRANSFERS
Buy and sell players, pick your starting eleven and build a squad that can win the title.

PLAY ONLINE
Take on a friend with a match code, or find an opponent at your level. Your rating goes up when you win. Save to the cloud and chase the top of the free-kick leaderboard.

YOUR TEAMS
Rename the clubs, change their kits, or load a team file from the web.

No ads. Nothing to buy. Plays offline too.
```

**App Store keywords** (100 characters at most, comma-separated):
`football,soccer,free kick,penalty,goal,league,career,transfer,match,sports,striker,keeper,curl`

**App Store promotional text** (170 at most, can be changed any time):
`Swipe, curl and score. Free kicks, full matches, a league career and online play, with no ads and nothing to buy.`

**Category:** Sports (Google Play: Games › Sports). Secondary category on the App Store: Action.

**Price:** free. **In-app purchases:** none. **Ads:** none.

**Website / privacy policy URL:** `https://pizzatechies.github.io/soccer/privacy.html` (live once the first web release runs; see `docs/publishing.md`).

**Support URL:** `https://github.com/pizzatechies/soccer/issues`

**Contact email:** both stores require one. Use the studio's support address; it isn't stored in this repository because the repository is public.

## Content rating (Google Play IARC questionnaire, and the App Store age rating)

- Category: Game.
- Violence, blood, fear, sex, nudity, bad language, drugs, alcohol, tobacco, gambling, simulated gambling: **No** to all. Tackles are sporting challenges with no injury shown.
- Users can interact or exchange information: **Yes, online matches with other players.** There is no chat, voice or text, and players can't share photos or their location.
- Players can block and report other players: **Yes.**
- Digital purchases: **No.** Shares location: **No.** Unrestricted internet access: **No.**
- Expected result: PEGI 3 / ESRB Everyone / App Store 4+ (App Store: answer "None" to every content item).
- Target audience (Google Play): **13 and over.** The game isn't made for children, so it stays out of the Families programme.

## Google Play data safety form

- Does the app collect or share any of the required user data types? **Yes** (when the online features are switched on).
- Is all collected data encrypted in transit? **Yes.**
- Can users request that their data be deleted? **Yes**, through the link in the privacy policy.
- Data types, all **collected, not shared**, all for **App functionality** (cloud save and leaderboard also count as **Account management**), none optional:
  - Personal info › **User IDs**: the anonymous Unity player ID.
  - App activity › **Other user-generated content**: the cloud save of game progress.
  - App activity › **Other actions**: best score, skill rating, and reports made about other players.
  - Device or other IDs: **No.** Location (the IP address picks a region but isn't stored): **No.**
- If the online features are switched off in the build, the answer to the first question is **No**.

## App Store privacy ("App Privacy" in App Store Connect)

- Do you or your third-party partners collect data from this app? **Yes** (online builds).
- **Identifiers › User ID**: App Functionality. Linked to the user: Yes. Used for tracking: No.
- **User Content › Gameplay Content** (saves, scores, rating, matchmaking): App Functionality. Linked: Yes. Tracking: No.
- **User Content › Other User Content** (player reports): App Functionality. Linked: Yes. Tracking: No.
- Everything else: not collected.

## Export compliance

The game only uses standard encryption (HTTPS and the encrypted match connection), which is exempt. The build already says so (`ITSAppUsesNonExemptEncryption` = NO), so App Store Connect won't ask on every upload.
