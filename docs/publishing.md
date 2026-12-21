# Publishing Top Corner

GitHub builds the game for every store: an Android **APK** (to install directly) and **AAB** (for Google Play), an iOS **IPA**, and a **web** version. It can then send the builds to TestFlight and Google Play, and put the web version on GitHub Pages. The workflow is `.github/workflows/release.yml`; the store settings it applies are in `Assets/TopCorner/Editor/ReleaseSettings.cs`.

| | |
|---|---|
| Publisher | Pizza Techies |
| App ID (Android and iOS) | `com.pizzatechies.topcorner`. This can never change once the app is on a store. |
| Version | `1.0.0`. Set by the tag (`v1.0.0`) or by the version you type when running the workflow. |
| Build number | Goes up by itself with every run. |
| Android | 64-bit and 32-bit ARM, Android 8.0 (API 26) and newer, targets the newest Android the build tools have. |
| iOS | iPhone, iOS 16 and newer. It also runs on iPad in iPhone mode, so the store doesn't need iPad screenshots. |
| Web | Gzip files that any static host serves. |
| Startup splash | The Pizza Technologies logo with "Powered by Pizza Technologies" (`Assets/TopCorner/Art/PoweredBySplash.png`), on the game's night-blue background, without the Unity logo. |

Everything you need to do yourself is below, in order. Only you can do these steps: each one needs your accounts, payment or identity.

## 1. Merge the pull request

The workflow has to be on `main` before it appears in the Actions tab.

## 2. Unity licence (required for any build)

GitHub needs a Unity licence to run the Editor. With **Unity Personal**:

1. On your computer, sign in to Unity Hub and activate a Personal licence (Hub › Settings › Licences).
2. Find the licence file:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
3. Add three repository secrets (GitHub › the repository › Settings › Secrets and variables › Actions › New repository secret):
   - `UNITY_LICENSE`: the whole contents of the `.ulf` file.
   - `UNITY_EMAIL`: the email of your Unity account.
   - `UNITY_PASSWORD`: its password.

With **Unity Pro**, use `UNITY_SERIAL` (your serial key) instead of `UNITY_LICENSE`.

## 3. Android signing key (required for Google Play)

Make the key once, on any computer with Java installed:

```bash
keytool -genkeypair -v -keystore topcorner.keystore -alias topcorner -keyalg RSA -keysize 2048 -validity 10000
```

```bash
base64 -w0 topcorner.keystore > topcorner.keystore.txt
```

(On a Mac use `base64 -i topcorner.keystore -o topcorner.keystore.txt`.)

Secrets:
- `ANDROID_KEYSTORE_BASE64`: the contents of `topcorner.keystore.txt`.
- `ANDROID_KEYSTORE_PASS`: the keystore password you chose.
- `ANDROID_KEYALIAS_NAME`: `topcorner`.
- `ANDROID_KEYALIAS_PASS`: the key password, which is the same as the keystore password unless you set another one.

**Keep `topcorner.keystore` and its password backed up somewhere safe, outside this repository.** With Play App Signing (the default), Google keeps the real app key and this is your upload key. If you lose it, Google can reset it, but that takes days.

## 4. Google Play

1. Create a developer account at play.google.com/console ($25 once, with identity verification).
   - A new **personal** account must run a closed test with at least 12 testers for 14 days before it can publish to everyone.
   - An **organisation** account (needs a D-U-N-S number) skips that.
2. Create the app:
   - Name **Top Corner**; game; free.
   - Fill in the store listing, content rating, data safety, target audience (13+) and privacy policy URL from `docs/store/listing.md`.
3. Upload the first AAB by hand. Google's API can't upload to an app that has never had a build.
   - Run the workflow (step 8) without uploading.
   - Download the `android-AAB` file from the run.
   - In the Play Console, go to Testing › Internal testing › Create release, and upload it.
4. For automatic uploads after that:
   1. In Google Cloud console, create a project and turn on the **Google Play Android Developer API**.
   2. Create a service account and download a JSON key for it.
   3. In the Play Console, go to Users and permissions, invite the service account's email, and give it **Release apps to testing tracks** (and production, when you want that) for Top Corner.
   4. Add the secret `PLAY_SERVICE_ACCOUNT_JSON`: the whole JSON file.
5. Uploads go to the **internal** track as a **draft**, so nothing reaches players until you press the button in the Console. To change that, add repository variables (Secrets and variables › Actions › Variables):
   - `PLAY_TRACK`: `internal`, `alpha`, `beta` or `production`.
   - `PLAY_RELEASE_STATUS`: `completed`. Only once the app has been reviewed; a draft app only accepts `draft`.

## 5. Apple App Store

You don't need a Mac: GitHub's Mac machines build, sign and upload the IPA.

1. Join the Apple Developer Program at developer.apple.com ($99 a year). Your **Team ID** is under Membership. Add it as the secret `IOS_TEAM_ID`.
2. **Distribution certificate.** On any computer with OpenSSL:

   ```bash
   openssl req -new -newkey rsa:2048 -nodes -keyout topcorner-dist.key -out topcorner-dist.csr -subj "/CN=Pizza Techies"
   ```

   - At developer.apple.com, go to Certificates, Identifiers & Profiles › Certificates › + › **Apple Distribution**.
   - Upload `topcorner-dist.csr`, then download the certificate (`distribution.cer`).
   - Make the `.p12` file. `-legacy` matters, because the Mac keychain can't read the newer format:

   ```bash
   openssl x509 -inform der -in distribution.cer -out distribution.pem
   ```

   ```bash
   openssl pkcs12 -export -legacy -inkey topcorner-dist.key -in distribution.pem -out topcorner-dist.p12
   ```

   ```bash
   base64 -w0 topcorner-dist.p12 > topcorner-dist.p12.txt
   ```

   Secrets:
   - `IOS_DIST_CERT_P12_BASE64`: the contents of `topcorner-dist.p12.txt`.
   - `IOS_DIST_CERT_PASSWORD`: the export password you typed.

   Keep the `.key` and `.p12` files safe, outside this repository.
3. **App ID.** Go to Identifiers › + › App IDs › App. Choose Explicit, with the bundle ID `com.pizzatechies.topcorner` and the description "Top Corner". No extra capabilities are needed.
4. **Provisioning profile.**
   - Go to Profiles › + › **App Store Connect**. Pick the App ID and the certificate, and name the profile "Top Corner App Store".
   - Download it, then run:

   ```bash
   base64 -w0 Top_Corner_App_Store.mobileprovision > profile.txt
   ```

   - Add the secret `IOS_PROFILE_BASE64`: the contents of `profile.txt`.
5. **The app in App Store Connect.** At appstoreconnect.apple.com, go to Apps › + › New App:
   - Platform: iOS. Name: Top Corner. Language: English (U.K.) or yours.
   - Bundle ID: `com.pizzatechies.topcorner`. SKU: `topcorner`.
   - Fill in the listing, age rating and App Privacy from `docs/store/listing.md`.
6. **Automatic uploads to TestFlight.**
   - Go to Users and Access › Integrations › App Store Connect API › Team Keys › +. Use the role **App Manager**, then download the `.p8` key. Apple only lets you download it once.
   - Secrets:
     - `APPSTORE_API_KEY_ID`: the key ID.
     - `APPSTORE_API_ISSUER_ID`: the issuer ID shown above the list.
     - `APPSTORE_API_KEY_P8`: the whole contents of the `.p8` file.

## 6. Online play (optional, before the first release)

Without this, the game ships offline. Every mode works, but PLAY A FRIEND, PLAY ONLINE, cloud save and the leaderboard stay hidden. To ship with them, follow **Online setup** in the README on your computer:
1. Link a Unity Cloud project.
2. Turn on Relay, Lobby, Leaderboards, Cloud Save and Moderation.
3. Use Top Corner › Online services › Turn on.
4. Commit and push the changed `Packages/manifest.json` and `ProjectSettings` files.

The web version connects over secure WebSockets, so online play works in browsers too.

## 7. GitHub Pages (the web version and the privacy policy)

The first run that uploads (step 8) creates the `gh-pages` branch. Then, in the repository's Settings › Pages, set **Source: Deploy from a branch**, **Branch: gh-pages**, folder **/ (root)**. The site will be:

- the game: `https://pizzatechies.github.io/soccer/`
- the privacy policy the stores link to: `https://pizzatechies.github.io/soccer/privacy.html`
- the small browser demo: `https://pizzatechies.github.io/soccer/demo/`

The same files are in the run's `web` download, which you can also upload to itch.io as an HTML game.

## 8. Build and release

**Try a build first.** Go to Actions › Build and release › Run workflow, type the version and leave **upload** unticked.

- It takes about an hour: the first Unity build of each platform is slow, and later ones reuse a cache.
- The files appear at the bottom of the run: `android-APK`, `android-AAB`, `ios-IPA`, `web`.
- Install the APK on an Android phone and play it. **The game has never run in the real Unity engine or on a phone, so this first play-through matters**: check the menus, the touch controls, the sound and the speed before anyone else sees it.

**Release.** Tag the commit and push the tag:

```bash
git tag v1.0.0
```

```bash
git push origin v1.0.0
```

That builds everything and then:
- makes a GitHub Release with the APK, AAB, IPA and web zip;
- uploads the IPA to TestFlight (if the App Store secrets are set);
- uploads the AAB to Google Play as a draft on the internal track (if the Play secret is set);
- puts the web version on GitHub Pages.

For each new version, raise the number (`v1.0.1`, `v1.1.0`, and so on).

## 9. Screenshots

Both stores need real screenshots. Take them on a phone (or in the Unity Editor's Game view) from the first build:

- **Google Play:** 2 to 8 phone screenshots, PNG or JPEG, 9:16 or 16:9. Use a mix of portrait free kicks and landscape matches.
- **App Store:** 3 to 10 screenshots for the 6.9-inch iPhone: 1320 × 2868 (portrait) or 2868 × 1320 (landscape). App Store Connect scales them for smaller iPhones.

## 10. Submit for review

- **Google Play:** move the internal-testing build to closed testing (personal accounts: 12 testers, 14 days), then to production, and send it for review. Reviews take from a few hours to a few days.
- **App Store:** once the build shows in TestFlight (about 15 to 30 minutes after the upload), open the app's version page in App Store Connect and choose the build. Fill in the review contact details, then Submit for Review. Reviews usually take a day or two.

## Building on your own PC

Use this if GitHub can't use your Unity licence. A Unity Personal licence made by a recent Unity Hub has no `Unity_lic.ulf` file, and that file is what GitHub builds need.

1. **Get the project.** Install GitHub Desktop, then File › Clone repository › `pizzatechies/soccer`. Or, on github.com, Code › Download ZIP and unzip it.
2. **Install Unity.**
   - In Unity Hub, go to Projects › Add › Add project from disk, and pick the folder.
   - Hub offers to install Unity **6000.7.1f1**. When it asks for modules, tick:
     - **Android Build Support**, with **OpenJDK** and **Android SDK & NDK Tools** under it;
     - **WebGL Build Support**, if you want the web version.
   - If Unity is already installed: Installs › 6000.7.1f1 › ⚙ › Add modules.
3. **Open the project.** The first time takes several minutes while Unity imports everything and adds the modules the game uses.
4. **Build.** From the menu bar, choose **Top Corner › Release**, then one of these:

   | Menu item | Makes |
   |---|---|
   | **Build Android APK (install on a phone)** | `Builds/Android/TopCorner-1.0.0.apk` |
   | **Build Android AAB (for Google Play)** | `Builds/Android/TopCorner-1.0.0.aab`. Each AAB build also raises the build number, because Google Play needs a new number for every upload. |
   | **Build Web** | `Builds/Web/TopCorner`, the folder to upload to a web host or itch.io |
   | **Build iOS Xcode project** | `Builds/iOS/TopCorner`, which still has to be built into an IPA on a Mac |

   The first Android build takes 10 to 20 minutes; later ones are faster. When it's done, the folder opens. Every build uses the same store settings as the GitHub builds.
5. **Install the APK on an Android phone.**
   - Copy the `.apk` to the phone (USB cable, Google Drive or email) and tap it.
   - Let your file app "install unknown apps" when Android asks.
   - The APK is signed with a debug key: fine for your own phones and testers, but not for Google Play.
6. **Sign for Google Play.**
   - Go to Edit › Project Settings › Player › Android › Publishing Settings › **Custom Keystore**.
   - Choose `topcorner.keystore` from step 3 above and type both passwords. Unity forgets the passwords every time it restarts.
   - Then use **Build Android AAB** and upload the file in the Play Console.

## Secrets at a glance

| Secret | Needed for |
|---|---|
| `UNITY_LICENSE` (or `UNITY_SERIAL`), `UNITY_EMAIL`, `UNITY_PASSWORD` | every build |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS` | a Google Play build |
| `PLAY_SERVICE_ACCOUNT_JSON` | automatic Google Play upload |
| `IOS_TEAM_ID`, `IOS_DIST_CERT_P12_BASE64`, `IOS_DIST_CERT_PASSWORD`, `IOS_PROFILE_BASE64` | a signed iOS build |
| `APPSTORE_API_KEY_ID`, `APPSTORE_API_ISSUER_ID`, `APPSTORE_API_KEY_P8` | automatic TestFlight upload |

Without the signing secrets the workflow still runs. The Android files are then signed with a debug key, which is fine for installing on your own phone. The IPA is unsigned, which only sideloading tools can install. No store accepts either.
