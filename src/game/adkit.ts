import { Capacitor, registerPlugin, type PluginListenerHandle } from '@capacitor/core';
import { AdEvent, AdKeys, AdKind, AdKit, Ads, usable } from './ads';
import { adKeys } from './adkeys';
import { adMemory, keepAdMemory } from './store';
import { sfx } from './audio';

/** The native side: plugins/levelplay, for Android and iPhone. */
interface LevelPlayPlugin {
  start(o: AdKeys & { personal: boolean }): Promise<void>;
  choose(o: { personal: boolean }): Promise<void>;
  load(o: { kind: AdKind }): Promise<void>;
  show(o: { kind: AdKind }): Promise<void>;
  track(): Promise<{ allowed: boolean }>;
  addListener(event: 'ad', heard: (e: AdEvent) => void): Promise<PluginListenerHandle>;
}

function phoneKit(): AdKit | null {
  const platform = Capacitor.getPlatform();
  const keys = usable(adKeys, platform, __TEST_ADS__);
  if (!keys || !Capacitor.isPluginAvailable('LevelPlay')) return null;
  const native = registerPlugin<LevelPlayPlugin>('LevelPlay');
  return {
    listen: (tell) => { void native.addListener('ad', tell); },
    start: (o) => native.start({ ...keys, ...o }),
    choose: (o) => native.choose(o),
    load: (o) => native.load(o),
    show: (o) => native.show(o),
    ...(platform === 'ios' && { track: async () => (await native.track()).allowed }),
  };
}

// Development only: ?ads=pretend gives the browser a stand-in kit, to see the screens and the flow without a phone.
const pretend = import.meta.env.DEV && new URLSearchParams(location.search).get('ads');
const kit = pretend ? (await import('./adpretend')).pretendKit(pretend) : phoneKit();

export const ads = new Ads(kit, adMemory, { keep: keepAdMemory, hush: (on) => sfx.hush(on, 'ad') });
