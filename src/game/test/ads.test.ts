import { describe, expect, it } from 'vitest';
import { AdEvent, AdKind, AdKit, AdMemory, AdRules, Ads, usable } from '../ads';

const MIN = 60_000;

/** A phone's ad kit that does what the test tells it to, and a clock that the test turns. */
function phone(memory: Partial<AdMemory> = {}) {
  let time = 1_000_000_000, tell: (e: AdEvent) => void = () => {};
  const timers: { at: number; run: () => void }[] = [];
  const calls: string[] = [], sound: boolean[] = [], kept: AdMemory[] = [];
  let failStart = 0;
  const kit: AdKit = {
    listen: (f) => { tell = f; },
    start: async (o) => { calls.push(`start personal=${o.personal}`); if (failStart > 0) { failStart--; throw new Error('offline'); } },
    choose: async (o) => { calls.push(`choose personal=${o.personal}`); },
    load: async (o) => { calls.push(`load ${o.kind}`); },
    show: async (o) => { calls.push(`show ${o.kind}`); },
  };
  const ads = new Ads(kit, { personal: true, games: 0, last: 0, ...memory }, {
    now: () => time, later: (run, ms) => { timers.push({ at: time + ms, run }); }, keep: (m) => kept.push({ ...m }), hush: (on) => sound.push(on),
  });
  const settle = async () => { for (let i = 0; i < 10; i++) await Promise.resolve(); };
  return {
    ads, kit, calls, sound, kept, settle,
    failStarts: (n: number) => { failStart = n; },
    tell: (kind: AdKind, what: AdEvent['what']) => tell({ kind, what }),
    pass: async (ms: number) => {
      const end = time + ms;
      for (;;) {
        timers.sort((a, b) => a.at - b.at);
        if (!timers.length || timers[0].at > end) break;
        const t = timers.shift()!; time = t.at; t.run(); await settle();
      }
      time = end; await settle();
    },
  };
}
async function ready(memory: Partial<AdMemory> = {}) {
  const p = phone(memory); await p.ads.start(); p.tell('rewarded', 'loaded'); p.tell('interstitial', 'loaded'); return p;
}
const seen = async (p: Awaited<ReturnType<typeof ready>>, promise: Promise<boolean>) => { let r: boolean | 'waiting' = 'waiting'; void promise.then((v) => { r = v; }); await p.settle(); return () => r; };

describe('starting', () => {
  it('waits for the player\'s choice about personal ads before the ad kit starts', async () => {
    const p = phone({ personal: null });
    await p.ads.start();
    expect(p.calls).toEqual([]);
    expect(p.ads.mustAsk).toBe(true);
    await p.ads.choose(false);
    expect(p.calls).toEqual(['start personal=false', 'load rewarded', 'load interstitial']);
    expect(p.ads.mustAsk).toBe(false);
    expect(p.kept.at(-1)!.personal).toBe(false);
  });
  it('passes on a changed mind without starting twice', async () => {
    const p = await ready();
    await p.ads.choose(false);
    expect(p.calls.filter((c) => c.startsWith('start'))).toHaveLength(1);
    expect(p.calls.at(-1)).toBe('choose personal=false');
  });
  it('tries again later when the phone is offline', async () => {
    const p = phone(); p.failStarts(2);
    await p.ads.start();
    expect(p.calls).toEqual(['start personal=true']);
    await p.pass(5 * MIN);
    expect(p.calls.slice(-3)).toEqual(['start personal=true', 'load rewarded', 'load interstitial']);
  });
  it('uses the newest choice when a start is tried again', async () => {
    const p = phone(); p.failStarts(1);
    await p.ads.start(); await p.ads.choose(false); await p.pass(MIN);
    expect(p.calls.filter((c) => c.startsWith('start')).at(-1)).toBe('start personal=false');
  });
  it('on an iPhone, Apple\'s own question gives the answer', async () => {
    const p = phone({ personal: null }); let allowed = true; const kit = p.kit; kit.track = async () => allowed;
    expect(p.ads.phoneAsks).toBe(true);
    expect(await p.ads.ask()).toBe(true);
    expect(p.calls[0]).toBe('start personal=true');
    allowed = false;
    expect(await p.ads.ask()).toBe(false);
    expect([p.ads.personal, p.calls.at(-1)]).toEqual([false, 'choose personal=false']);
  });
  it('takes a failed question as a no', async () => {
    const p = phone({ personal: null }); p.kit.track = async () => { throw new Error('no answer'); };
    expect(await p.ads.ask()).toBe(false);
    expect(p.calls[0]).toBe('start personal=false');
  });
  it('does nothing at all where there are no ads', async () => {
    const ads = new Ads(null, { personal: null, games: 99, last: 0 });
    await ads.start(); await ads.choose(true); ads.gameOver();
    expect([ads.on, ads.mustAsk, ads.canReward]).toEqual([false, false, false]);
    expect([await ads.reward(), await ads.pause()]).toEqual([false, false]);
  });
});

describe('an ad for a reward', () => {
  it('is offered only once one has loaded, and pays only for watching', async () => {
    const p = phone(); await p.ads.start();
    expect(p.ads.canReward).toBe(false);
    expect(await p.ads.reward()).toBe(false);
    p.tell('rewarded', 'loaded');
    expect(p.ads.canReward).toBe(true);
    const r = await seen(p, p.ads.reward());
    expect(p.ads.canReward).toBe(false);
    p.tell('rewarded', 'shown'); p.tell('rewarded', 'rewarded'); await p.settle();
    expect(r()).toBe('waiting');                                    // the ad is still on the screen
    p.tell('rewarded', 'closed'); await p.settle();
    expect(r()).toBe(true);
    expect(p.calls.at(-1)).toBe('load rewarded');                    // the next one is on its way
  });
  it('pays nothing when it is closed early', async () => {
    const p = await ready(); const r = await seen(p, p.ads.reward());
    p.tell('rewarded', 'shown'); p.tell('rewarded', 'closed'); await p.pass(3000);
    expect(r()).toBe(false);
  });
  it('still pays when the news of the reward comes after the ad has closed', async () => {
    const p = await ready(); const r = await seen(p, p.ads.reward());
    p.tell('rewarded', 'shown'); p.tell('rewarded', 'closed'); await p.pass(500);
    expect(r()).toBe('waiting');
    p.tell('rewarded', 'rewarded'); await p.settle();
    expect(r()).toBe(true);
  });
  it('gives the game back when the ad never appears', async () => {
    const p = await ready(); const r = await seen(p, p.ads.reward());
    await p.pass(20_000);
    expect(r()).toBe(false);
    expect(p.sound).toEqual([true, false]);
  });
  it('gives the game back at once when showing fails', async () => {
    const p = await ready(); const r = await seen(p, p.ads.reward());
    p.tell('rewarded', 'showFailed'); await p.settle();
    expect(r()).toBe(false);
  });
  it('a long ad is not cut short', async () => {
    const p = await ready(); const r = await seen(p, p.ads.reward());
    p.tell('rewarded', 'shown'); await p.pass(3 * MIN);
    expect(r()).toBe('waiting');
    p.tell('rewarded', 'rewarded'); p.tell('rewarded', 'closed'); await p.settle();
    expect(r()).toBe(true);
  });
  it('keeps the game silent for exactly as long as the ad', async () => {
    const p = await ready(); void p.ads.reward();
    expect(p.sound).toEqual([true]);
    p.tell('rewarded', 'shown'); p.tell('rewarded', 'rewarded'); p.tell('rewarded', 'closed'); await p.settle();
    expect(p.sound).toEqual([true, false]);
  });
  it('two taps show one ad', async () => {
    const p = await ready(); void p.ads.reward();
    expect(await p.ads.reward()).toBe(false);
    expect(p.calls.filter((c) => c === 'show rewarded')).toHaveLength(1);
  });
});

describe('an ad between games', () => {
  const play = (p: { ads: Ads }, n: number) => { for (let i = 0; i < n; i++) p.ads.gameOver(); };
  it('leaves the first games alone', async () => {
    const p = await ready(); play(p, AdRules.freeGames);
    expect(await p.ads.pause()).toBe(false);
    play(p, 1); const r = await seen(p, p.ads.pause());
    expect(p.calls.at(-1)).toBe('show interstitial');
    p.tell('interstitial', 'shown'); p.tell('interstitial', 'closed'); await p.settle();
    expect(r()).toBe(true);
  });
  it('comes at most once in five minutes, counting the ads watched for a reward', async () => {
    const p = await ready({ games: 50 }); void p.ads.reward();
    p.tell('rewarded', 'shown'); p.tell('rewarded', 'rewarded'); p.tell('rewarded', 'closed'); await p.settle();
    await p.pass(AdRules.gap - 1000);
    expect(await p.ads.pause()).toBe(false);
    await p.pass(1000);
    void p.ads.pause();
    expect(p.calls.at(-1)).toBe('show interstitial');
  });
  it('remembers the last one after the app was closed', async () => {
    const p = await ready({ games: 50, last: 1_000_000_000 - MIN });
    expect(await p.ads.pause()).toBe(false);
  });
  it('a clock set back does not stop ads for good', async () => {
    const p = await ready({ games: 50, last: 9_000_000_000 });
    await p.pass(AdRules.gap);
    void p.ads.pause();
    expect(p.calls.at(-1)).toBe('show interstitial');
  });
  it('never makes the player wait for one to load', async () => {
    const p = phone({ games: 50 }); await p.ads.start();
    expect(await p.ads.pause()).toBe(false);
  });
});

describe('loading', () => {
  it('waits longer after every failure, and starts over after a success', async () => {
    const p = phone(); await p.ads.start(); const count = () => p.calls.filter((c) => c === 'load rewarded').length;
    p.tell('rewarded', 'loadFailed'); await p.pass(AdRules.retry[0]); expect(count()).toBe(2);
    p.tell('rewarded', 'loadFailed'); await p.pass(AdRules.retry[0]); expect(count()).toBe(2);
    await p.pass(AdRules.retry[1] - AdRules.retry[0]); expect(count()).toBe(3);
    for (let i = 0; i < 9; i++) { p.tell('rewarded', 'loadFailed'); await p.pass(AdRules.retry.at(-1)!); }
    expect(count()).toBe(12);
    p.tell('rewarded', 'loaded'); p.tell('rewarded', 'loadFailed'); await p.pass(AdRules.retry[0]); expect(count()).toBe(13);
  });
});

describe('keys', () => {
  const own = { appKey: 'a', rewarded: 'b', interstitial: 'c' };
  it('the demo keys never work in a store build', () => {
    expect(usable({ demo: true, android: own, ios: own }, 'android', false)).toBe(null);
    expect(usable({ demo: true, android: own, ios: own }, 'android', true)).toEqual(own);
    expect(usable({ demo: false, android: own, ios: own }, 'ios', false)).toEqual(own);
  });
  it('no ads on the web, or on a phone whose keys are missing', () => {
    expect(usable({ demo: false, android: own, ios: own }, 'web', true)).toBe(null);
    expect(usable({ demo: false, android: own, ios: { ...own, appKey: '' } }, 'ios', false)).toBe(null);
  });
});
