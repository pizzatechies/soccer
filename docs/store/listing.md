# Swerve FC store listing

The text and answers for Google Play and the App Store, ready to paste. They describe the version **with ads**; a release built before your own ad keys are in (`docs/ads.md`) shows none, but it already contains the ad kit, so the privacy answers are the same. The pictures are in this folder:

| File | For |
|---|---|
| `icon-512.png` | Google Play app icon (512 × 512) |
| `icon-1024.png` | App Store icon (1024 × 1024; the build already contains it, App Store Connect reads it from there) |
| `feature-graphic-1024x500.png` | Google Play feature graphic |
| `media/play/` | Google Play phone screenshots, 1920 × 1080 (upload all six, in order) |
| `media/iphone-6.9/` | App Store iPhone 6.9" screenshots, 2868 × 1320 landscape |
| `media/ipad-13/` | App Store iPad 13" screenshots, 2752 × 2064 landscape |
| `media/raw/` | Plain in-game screenshots at 1920 × 1080, without captions (press kit, website, Play tablet slots) |
| `media/video/swervefc-trailer-1080p.mp4` | Trailer, 1920 × 1080. Google Play takes a YouTube link, so upload this to YouTube first |
| `media/video/swervefc-appstore-preview-1920x886.mp4` | App Store app preview for the 6.9" iPhone (landscape, under 30 seconds) |

Every picture and every frame of video is taken from the real game running in a browser; the captions are added on top. The videos' music and sound effects were synthesized for them (no samples or licensed music), so they are free to use anywhere. The screenshots are listed in the order to upload them:

1. Swipe to curl it (free kick)
2. Top bin. Every time. (a goal)
3. Full 11-a-side (match)
4. Win the league (career table)
5. Build your squad (transfer market)
6. Unlock new balls (ball shop)

## Names and text

**App name** (both stores, 30 characters at most): `Swerve FC`

**App Store subtitle** (30 at most): `Free kicks and full matches`

**Google Play short description** (80 at most):
`Bend free kicks into the top corner, then win the league with your club.`

**Full description** (both stores):

```
Curl it over the wall. Bend it round the keeper. Find the top corner.

FREE KICKS
Swipe to shoot. Where your finger lifts is where the ball goes; a faster swipe hits harder and a curved swipe bends it. Each goal makes the next kick harder: a longer distance, a bigger wall, a sharper keeper. Hit the top corner for bonus points and keep your streak alive.

QUICK MATCH
Full 11-a-side football against clubs from easy to hard. Pass, shoot, play a through ball, tackle and sprint with simple touch controls. Free kicks and penalties switch to the swipe.

CAREER
Take your club through a full league season. Play your matches or sim them, climb the table, win promotion, and avoid the drop.

TRANSFERS
Buy and sell players, pick your starting eleven and build a squad that can win the title.

YOUR TEAMS
Rename the clubs, change their kits, or import a team file.

Free to play, with nothing to buy and no account. No internet needed. Ads show only between games, never during play, and some earn you an extra life or double coins.
```

**App Store keywords** (100 characters at most, comma-separated):
`football,soccer,free kick,penalty,goal,league,career,transfer,match,sports,striker,keeper,curl`

**App Store promotional text** (170 at most, can be changed any time):
`Swipe, curl and score. Free kicks, full matches and a league career, with nothing to buy and no internet needed.`

**Category:** Sports (Google Play: Games › Sports). Secondary category on the App Store: Action.

**Price:** free. **In-app purchases:** none. **Ads:** yes (Google Play: "Yes, my app contains ads").

**Website / privacy policy URL:** `https://pizzatechies.github.io/soccer/privacy.html` (live once the first web release runs; see `docs/publishing.md`).

**Support URL:** `https://github.com/pizzatechies/soccer/issues`

**Contact email:** both stores require one. Use the studio's support address; it isn't stored in this repository because the repository is public.

## What's new in 1.2.0

For Google Play's release notes (500 characters at most) and the App Store's "What's New":

```
A whole new look.
- New players: faces that blink, grin and shout after a goal, five hairstyles and beards, real kits with collars, ribbed socks and studded boots.
- A new stadium: tiered stands with a real crowd, real turf, floodlights that cast shadows, steel goal frames and a glossy match ball.
- Striped kits for clubs that wear them.
- Faster on phones: matches draw far less at once.
```

Version 1.2.0: Android version code 7, iOS build 7.

## Content rating (Google Play IARC questionnaire, and the App Store age rating)

- Category: Game.
- Violence, blood, fear, sex, nudity, bad language, drugs, alcohol, tobacco, gambling, simulated gambling: **No** to all. Tackles are sporting challenges with no injury shown.
- Users can interact or exchange information: **No.** There is no chat, sharing or online play.
- Digital purchases: **No.** Shares location: **No.** Unrestricted internet access: **No.**
- Contains ads: **Yes.** In LevelPlay and Unity Ads, block ad categories that don't fit a game for 13 and over (gambling, dating, alcohol).
- Expected result: PEGI 3 / ESRB Everyone / App Store 4+ (App Store: answer "None" to every content item).
- Target audience (Google Play): **13 and over.** The game isn't made for children, so it stays out of the Families programme.

## Google Play data safety form

The game itself collects nothing; these are the ad kit's answers, from Unity's own pages for [LevelPlay](https://docs.unity.com/en-us/grow/levelplay/platform/legal-resources/google-data-safety-questionnaire) and [Unity Ads](https://docs.unity.com/en-us/grow/ads/privacy/google-data-safety). Check those pages again when you fill in the form, and when you add another network.

- Collects or shares data: **Yes.** Encrypted in transit: **Yes.** Users can ask for deletion: **Yes** (through Unity's privacy policy).

| Data type | Collected | Shared | Purposes |
|---|---|---|---|
| Location: approximate | Yes | Yes | Advertising, analytics, app functionality, fraud prevention |
| Personal info: user IDs | Yes | Yes | App functionality |
| Financial info: purchase history | Yes | Yes | Advertising, analytics (Unity Ads lists it; the game sells nothing) |
| App activity: app interactions, other actions | Yes | Yes | Advertising, analytics, fraud prevention |
| App info and performance: diagnostics | Yes | Yes | Advertising, app functionality, analytics, fraud prevention |
| Device or other IDs | Yes | Yes | Advertising, analytics, app functionality, fraud prevention |

Not processed ephemerally; required, not optional.

**Advertising ID** (App content): the app uses it. Purposes: advertising or marketing, analytics, fraud prevention.

## App Store privacy ("App Privacy" in App Store Connect)

Data is collected, by the ad kit only (Unity's pages for [LevelPlay](https://docs.unity.com/en-us/grow/levelplay/platform/legal-resources/apple-privacy-questionnaire) and [Unity Ads](https://docs.unity.com/en-us/grow/ads/privacy/apple-privacy-survey)):

| Data type | Linked to the user | Used for tracking | Purposes |
|---|---|---|---|
| Identifiers: device ID | Yes | Yes | Third-party advertising, analytics |
| Identifiers: user ID | Yes | No | App functionality |
| Usage data: advertising data, other usage data | Yes | No | Third-party advertising, analytics |
| Usage data: product interaction | No | No | Third-party advertising, analytics |
| Purchases: purchase history | Yes | No | Third-party advertising, analytics (Unity Ads lists it; the game sells nothing) |
| Location: coarse | No | No | Third-party advertising, analytics |
| Diagnostics: performance data | Yes | No | Third-party advertising, app functionality, analytics |

The app shows Apple's tracking question before the first ad, and only after the player taps **Continue** on the game's own explanation.

## Export compliance

The game uses no encryption of its own. The build already says so (`ITSAppUsesNonExemptEncryption` = NO), so App Store Connect won't ask on every upload.
