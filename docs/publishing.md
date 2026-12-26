# Publishing Swerve FC

Swerve FC is a web game (TypeScript + three.js) wrapped as an app with Capacitor. The same build becomes the Android APK and AAB, the iPhone IPA and the web version.

- App name: **Swerve FC**
- App ID (Android package and iOS bundle ID): `com.pizzatechies.topcorner`. It keeps the game's first name: players never see it, and changing it would make a different app that can't update the one already installed.
- Studio: Pizza Techies
- Android: minimum Android 8.0 (API 26), targets API 37. iOS: 16 or later.

## Build on your own computer

You need Node.js 24, and for Android, Android Studio (or the Android SDK) with Java 21.

```bash
npm install
```

```bash
npm run build
```

```bash
npx cap sync android
```

Then either open the `android` folder in Android Studio and use **Build → Generate Signed App Bundle or APK**, or build from the command line as below.

### Signing (Android)

Google Play needs every update signed with the same key. Keep the keystore file and its passwords safe and out of git: if they are lost, you can't update the app (unless you use Play App Signing, below).

Create `android/keystore.properties` (git ignores it):

```
storeFile=/full/path/to/topcorner.keystore
storePassword=...
keyAlias=topcorner
keyPassword=...
```

Then:

```bash
cd android && ./gradlew assembleRelease bundleRelease
```

The signed files are:

- APK, to install directly on a phone: `android/app/build/outputs/apk/release/app-release.apk`
- AAB, for Google Play: `android/app/build/outputs/bundle/release/app-release.aab`

To install the APK, copy it to the phone and open it (allow "install unknown apps" when asked), or use `adb install app-release.apk`.

## Build with GitHub Actions

`.github/workflows/ci.yml` runs the tests and a web build on every push.

`.github/workflows/release.yml` runs when you start it by hand (**Actions → Release → Run workflow**) or push a tag such as `v1.0.0`. It:

1. tests and builds the web version,
2. builds the Android APK and AAB,
3. checks the iOS project builds,
4. publishes the web version and the privacy policy to GitHub Pages,
5. for a tag, makes a GitHub release with the APK and AAB attached.

For signed Android files, add these repository secrets (**Settings → Secrets and variables → Actions**):

| Secret | Value |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | The keystore file as base64: `base64 -w0 topcorner.keystore` (macOS: `base64 -i topcorner.keystore`) |
| `ANDROID_KEYSTORE_PASS` | Keystore password |
| `ANDROID_KEYALIAS_NAME` | `topcorner` |
| `ANDROID_KEYALIAS_PASS` | Key password |

Without them the workflow makes a debug APK instead (fine for testing, not for the store). The version and the Android build number come from `package.json` (`version` and `versionCode`), so a local build and the workflow's build of the same version match. For each release, raise both: Google Play only takes a build number higher than the last one it saw. A tag must name the same version (`v1.2.0` for `1.2.0`), and the release notes come from the "What's new in 1.2.0" section of `docs/store/listing.md`. Only signed files are attached to the GitHub release.

GitHub Pages: in **Settings → Pages**, set **Source** to **GitHub Actions** once. The privacy policy is then at `https://pizzatechies.github.io/soccer/privacy.html`, and the game itself at `https://pizzatechies.github.io/soccer/`.

## Google Play

1. In [Play Console](https://play.google.com/console), create the app: name Swerve FC, game, free.
2. Turn on **Play App Signing** (the default). Your keystore becomes the upload key; Google keeps the app signing key, so a lost upload key can be reset.
3. Fill in the store listing, content rating, ads and data safety forms from `docs/store/listing.md`. To earn from ads, put your own LevelPlay keys in first: [ads.md](ads.md).
4. Upload the AAB to **Testing → Internal testing** first, try it on a phone, then promote it to **Production**.

## App Store (iPhone IPA)

An IPA must be built and signed on a Mac with Xcode 26 or newer (the ad kit needs it) and a paid Apple Developer account.

```bash
npm install && npm run build && npx cap sync ios
```

```bash
npx cap open ios
```

In Xcode: select the **App** target, **Signing & Capabilities**, choose your team (the bundle ID is already `com.pizzatechies.topcorner`). Then **Product → Archive**, and in the Organizer **Distribute App → App Store Connect** to upload, or **Ad Hoc** to get an IPA for registered test devices. Create the app in [App Store Connect](https://appstoreconnect.apple.com) with the same bundle ID and use `docs/store/listing.md` for the text and privacy answers.

## Updating the art

The icon is a Blender render: `unreal/tools/art.sh icon` makes it again and writes `art/AppIcon.png` and every size for Android (`mipmap-*`), iPhone, the web and the stores.

The splash comes from `art/PoweredBySplash.png`. The launch screen the phone shows while the app starts uses the same art: on Android, the logo is `drawable-*/splash_logo.png` (the round logo from `art/PizzaLogo.png`, centred on a 288 dp square so Android's 192 dp circle shows all of it) and, on Android 12 and later, `drawable-*/splash_branding.png` (the "Powered by Pizza Technologies" line, 200 × 80 dp) along the foot; on iPhone it's the `Splash` image in `Assets.xcassets`. It stays up until the game's own splash is ready (`src/main.ts`, at most 3 seconds, set in `capacitor.config.ts`). The in-game splash is `public/splash.png`. If you change the splash, make the Android `drawable-*/splash.png` images and the iOS `Splash` images again at the same sizes.
