# Ads (Unity LevelPlay)

The phone apps can show ads through [Unity LevelPlay](https://docs.unity.com/en-us/grow/levelplay), with Unity Ads as the network behind it. The web version has none. **Until you put your own keys in, only test builds show ads, and they are test ads that earn nothing.**

## What the player sees

| Where | What | When |
|---|---|---|
| Free Kicks, after the last miss | "One more life?" for watching an ad | Once in a run, if an ad is ready |
| After a run or a match | "Double coins" for watching an ad | If coins were won and an ad is ready |
| Between two games | A full-screen ad | After the first 3 games, at most every 5 minutes, counting the ads watched for a reward |

Never during play. No banners. Without a network, or when no ad is ready, the game carries on as if there were no ads. The game is silent while an ad shows. The numbers are in `AdRules` in `src/game/ads.ts`.

Before the first ad, the player chooses personal or general ads; on an iPhone, Apple's own tracking question decides. **About → Ad choices** changes it later. "General ads only" tells every network: no consent (GDPR), and do not sell or share (the privacy laws of US states).

## Put your own keys in

App keys and ad unit IDs aren't secrets: every copy of the app carries them.

1. Sign in to [LevelPlay](https://platform.ironsrc.com/) and add the app twice, once for Android and once for iOS (`com.pizzatechies.topcorner`). Copy each **app key**.
2. On the **Ad units** page, make one **Rewarded** and one **Interstitial** ad unit for each app. Copy the four **ad unit IDs**.
3. Set up **Unity Ads** as a network for both apps ([guide](https://docs.unity.com/en-us/grow/levelplay/sdk/android/networks/guides/unity-ads)).
4. Put the keys in `src/game/adkeys.ts` and set `demo` to `false`.
5. Add your own phones as test devices in LevelPlay before you try it. Tapping real ads in your own app can get the account closed.

## Before the version with ads goes to a store

- The privacy policy (`web/privacy.html`) must be online at the address in the store listing. It covers the ads.
- Fill in the ad answers in `docs/store/listing.md` again: ads, advertising ID, data safety, app privacy.
- If LevelPlay gives you lines for `app-ads.txt`, put that file on the website named in the store listing.
- The choice screen is the game's own, not a certified consent tool. Unity Ads accepts that; some networks, such as Google AdMob in Europe, don't. Check the rules of the countries you sell in.

## How it's built

| File | What it does |
|---|---|
| `src/game/ads.ts` | Decides whether and when. Tested in `src/game/test/ads.test.ts`. |
| `src/game/offers.ts` | The buttons and the choice screen |
| `src/game/adkit.ts` | Connects the two to the phone |
| `plugins/levelplay` | The Capacitor plugin around the LevelPlay SDK: Java for Android, Swift for iPhone |

- **Test builds:** set `TEST_ADS=1` when building (`test-builds.yml` does). Without it, a build with the demo keys has no ads at all, so they can't reach a store by accident.
- **In a browser:** `npm run dev`, then open `?ads=pretend`, `?ads=iphone` or `?ads=none` for a stand-in.
- **Another network:** add its adapter to `plugins/levelplay/android/build.gradle` and `plugins/levelplay/Package.swift`, and its SKAdNetwork IDs to `ios/App/App/Info.plist`.
