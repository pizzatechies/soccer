import './style.css';
import { save } from './game/store';
import { sfx } from './game/audio';
import { mainMenu } from './game/menu';
import './game/screens';
import './game/app';

sfx.setMuted(save.muted);

// In a mobile browser, the first tap goes full screen and turns the game sideways where the browser allows it.
const goLandscape = () => {
  const o = screen.orientation as ScreenOrientation & { lock?: (o: string) => Promise<void> };
  if (!matchMedia('(pointer:coarse)').matches || !o?.lock) return;
  const lock = () => o.lock!('landscape').catch(() => {});
  if (document.fullscreenElement || !document.documentElement.requestFullscreen) void lock();
  else document.documentElement.requestFullscreen().then(lock, () => {});
};
addEventListener('pointerdown', goLandscape, { once: true });

// Startup splash: "Powered by Pizza Technologies", then the menu.
const splash = document.getElementById('splash');
mainMenu();
if (splash) {
  setTimeout(() => {
    splash.classList.add('out');
    setTimeout(() => splash.remove(), 600);
  }, 1800);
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
  App.addListener('pause', () => sfx.crowd(0));
})();
