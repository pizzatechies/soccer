import './style.css';
import { save, voices } from './game/store';
import { sfx } from './game/audio';
import { mainMenu } from './game/menu';
import './game/screens';
import './game/app';
import { ads } from './game/adkit';
import { adChoice } from './game/offers';

sfx.setMuted(save.muted);
sfx.setVoices(voices);

// In a mobile browser, the first tap goes full screen and turns the game sideways where the browser allows it.
const goLandscape = () => {
  const o = screen.orientation as ScreenOrientation & { lock?: (o: string) => Promise<void> };
  if (!matchMedia('(pointer:coarse)').matches || !o?.lock) return;
  const lock = () => o.lock!('landscape').catch(() => {});
  if (document.fullscreenElement || !document.documentElement.requestFullscreen) void lock();
  else document.documentElement.requestFullscreen().then(lock, () => {});
};
addEventListener('pointerdown', goLandscape, { once: true });
// A browser lets a page make sound only after a tap, and an iPhone may stop it for a call: every tap brings it back.
addEventListener('pointerup', () => sfx.unlock());

// Startup splash: "Powered by Pizza Technologies", then the menu. It counts its time from when its
// picture is showing, so a slow start doesn't eat into it.
const splash = document.getElementById('splash');
const splashImg = splash?.querySelector('img');
const splashShown = new Promise<void>((shown) => {
  if (!splashImg || splashImg.complete) return shown();
  splashImg.addEventListener('load', () => shown(), { once: true });
  splashImg.addEventListener('error', () => shown(), { once: true });
});
// Inside the app, the phone's own launch screen shows the same logo while the app starts; it hands
// over to this splash as soon as its picture is ready, so there's no blank moment between them.
void (async () => {
  const { Capacitor } = await import('@capacitor/core');
  if (!Capacitor.isNativePlatform()) return;
  const { SplashScreen } = await import('@capacitor/splash-screen');
  await splashShown;
  await SplashScreen.hide({ fadeOutDuration: 250 });
})().catch(() => {});
// Before the first ad can be fetched, the player chooses what kind.
if (ads.mustAsk) adChoice(mainMenu);
else mainMenu();
void ads.start();
if (splash) {
  void splashShown.then(() => setTimeout(() => {
    splash.classList.add('out');
    setTimeout(() => splash.remove(), 600);
  }, 1800));
}

// Inside the Android app: full screen, kept awake by play, and the back button goes to the menu.
void (async () => {
  const { Capacitor } = await import('@capacitor/core');
  if (!Capacitor.isNativePlatform()) return;
  const [{ StatusBar }, { App }, { setMode, Backdrop, setPaused }, menu] = await Promise.all([
    import('@capacitor/status-bar'), import('@capacitor/app'), import('./game/app'), import('./game/menu'),
  ]);
  StatusBar.hide().catch(() => {});
  const { ScreenOrientation } = await import('@capacitor/screen-orientation');
  ScreenOrientation.lock({ orientation: 'landscape' }).catch(() => {});
  StatusBar.setOverlaysWebView({ overlay: true }).catch(() => {});
  App.addListener('backButton', () => {
    if (menu.onMenu) void App.exitApp();
    else { setPaused(false); setMode(new Backdrop()); menu.mainMenu(); }
  });
  App.addListener('pause', () => sfx.hush(true, 'away'));
  App.addListener('resume', () => sfx.hush(false, 'away'));
})();
