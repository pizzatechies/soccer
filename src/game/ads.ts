/**
 * When ads may appear, and what the game does around them. The ad kit itself (LevelPlay, in plugins/levelplay) only loads and
 * shows; everything that decides is here, so that it can be tested without a phone.
 *
 * Two kinds: an ad the player chooses to watch for a reward, and now and then one between two games. Never during play.
 * No ads, no network or no keys: the game is the same without them.
 */
export type AdKind = 'rewarded' | 'interstitial';
export interface AdEvent { kind: AdKind; what: 'loaded' | 'loadFailed' | 'shown' | 'showFailed' | 'rewarded' | 'closed' }

/** What a phone's ad kit can do. */
export interface AdKit {
  listen(tell: (e: AdEvent) => void): void;
  /** Rejects when the kit could not start, for example without a network. */
  start(o: { personal: boolean }): Promise<void>;
  choose(o: { personal: boolean }): Promise<void>;
  load(o: { kind: AdKind }): Promise<void>;
  show(o: { kind: AdKind }): Promise<void>;
  /** Only where the phone itself asks whether apps may track (iPhone). True if the player allowed it. */
  track?(): Promise<boolean>;
}

export const AdRules = {
  /** The first games of a new player have no ads between them. */
  freeGames: 3,
  /** At least this long between two full-screen ads, counting the ones watched for a reward. */
  gap: 5 * 60_000,
  /** Waits after a failure, longer each time. */
  retry: [30_000, 60_000, 120_000, 300_000, 600_000],
  /** Seconds an ad gets to appear before the game goes on without it. */
  appear: 15,
  /** Seconds the news of a reward may come after the ad has closed. */
  late: 2,
};

/** Kept on the phone. personal: null until the player has chosen. */
export interface AdMemory { personal: boolean | null; games: number; last: number }

export interface AdKeys { appKey: string; rewarded: string; interstitial: string }
export interface AdConfig { demo: boolean; android: AdKeys; ios: AdKeys }

/** The keys to use here, or null for no ads: on the web, without keys, and with LevelPlay's demo keys outside a test build. */
export function usable(c: AdConfig, platform: string, testBuild: boolean): AdKeys | null {
  if (platform !== 'android' && platform !== 'ios') return null;
  if (c.demo && !testBuild) return null;
  const k = c[platform];
  return k.appKey && k.rewarded && k.interstitial ? k : null;
}

interface Around { now: () => number; later: (run: () => void, ms: number) => void; keep: (m: AdMemory) => void; hush: (on: boolean) => void }
interface Showing { kind: AdKind; seen: boolean; closed: boolean; paid: boolean; done: (result: boolean) => void }

export class Ads {
  private state: 'off' | 'starting' | 'on' = 'off';
  private ready: Record<AdKind, boolean> = { rewarded: false, interstitial: false };
  private failed: Record<AdKind, number> = { rewarded: 0, interstitial: 0 };
  private failedStarts = 0;
  private showing: Showing | null = null;
  private around: Around;

  constructor(private kit: AdKit | null, private memory: AdMemory, around: Partial<Around> = {}) {
    this.around = { now: () => Date.now(), later: (run, ms) => { setTimeout(run, ms); }, keep: () => {}, hush: () => {}, ...around };
    // A clock that was set back must not stop ads for good.
    memory.last = Math.min(memory.last, this.around.now());
    kit?.listen((e) => this.heard(e));
  }

  /** Whether this copy of the game has ads at all. */
  get on() { return !!this.kit; }
  get personal() { return this.memory.personal === true; }
  /** The player still has to choose between personal and general ads. Nothing starts before that. */
  get mustAsk() { return this.on && this.memory.personal === null; }
  /** The phone has its own question about tracking, which then is the choice. */
  get phoneAsks() { return !!this.kit?.track; }
  get canReward() { return this.ready.rewarded && !this.showing; }

  async start() {
    if (!this.kit || this.memory.personal === null || this.state !== 'off') return;
    this.state = 'starting';
    try {
      await this.kit.start({ personal: this.personal });
      this.state = 'on';
      this.failedStarts = 0;
      this.load('rewarded');
      this.load('interstitial');
    } catch {
      this.state = 'off';
      this.around.later(() => void this.start(), wait(this.failedStarts++));
    }
  }

  async choose(personal: boolean) {
    if (!this.kit) return;
    const first = this.memory.personal === null;
    this.memory.personal = personal;
    this.around.keep(this.memory);
    if (first) await this.start();
    else if (this.state !== 'off') await this.kit.choose({ personal }).catch(() => {});
  }

  /** Lets the phone ask, and goes by its answer. */
  async ask() {
    const personal = await (this.kit?.track?.() ?? Promise.resolve(false)).catch(() => false);
    await this.choose(personal);
    return personal;
  }

  /** Call when a run or a match has ended. */
  gameOver() {
    if (!this.kit) return;
    this.memory.games++;
    this.around.keep(this.memory);
  }

  /** Shows an ad the player asked for. True once it has been watched and has gone. */
  reward() { return this.canReward ? this.show('rewarded') : Promise.resolve(false); }

  /** The moment between two games: shows an ad if one is due and ready. Always comes back, so the game can go on. */
  pause() {
    const due = this.memory.games > AdRules.freeGames && this.around.now() - this.memory.last >= AdRules.gap;
    return due && this.ready.interstitial && !this.showing ? this.show('interstitial') : Promise.resolve(false);
  }

  private show(kind: AdKind) {
    return new Promise<boolean>((done) => {
      const s: Showing = { kind, seen: false, closed: false, paid: false, done };
      this.showing = s;
      this.ready[kind] = false;
      this.around.hush(true);
      this.kit!.show({ kind }).catch(() => this.heard({ kind, what: 'showFailed' }));
      this.after(AdRules.appear, () => this.showing === s && !s.seen, () => { this.end(s, false); this.load(kind); });
    });
  }

  private end(s: Showing, result: boolean) {
    if (this.showing !== s) return;
    this.showing = null;
    if (s.seen) { this.memory.last = this.around.now(); this.around.keep(this.memory); }
    this.around.hush(false);
    s.done(result);
  }

  /** Counts whole seconds of the game's own time: the game can stand still while an ad is in front of it, and that must not count. */
  private after(seconds: number, still: () => boolean, run: () => void) {
    if (!still()) return;
    if (seconds <= 0) return run();
    this.around.later(() => this.after(seconds - 1, still, run), 1000);
  }

  private load(kind: AdKind) {
    void this.kit!.load({ kind }).catch(() => this.heard({ kind, what: 'loadFailed' }));
  }

  private heard({ kind, what }: AdEvent) {
    const s = this.showing?.kind === kind ? this.showing : null;
    if (what === 'loaded') { this.ready[kind] = true; this.failed[kind] = 0; }
    else if (what === 'loadFailed') { this.ready[kind] = false; this.around.later(() => this.load(kind), wait(this.failed[kind]++)); }
    else if (what === 'shown') { if (s) s.seen = true; }
    else if (what === 'showFailed') { if (s) this.end(s, false); this.load(kind); }
    else if (what === 'rewarded') { if (s) { s.paid = true; if (s.closed) this.end(s, true); } }
    else {
      this.load(kind);
      if (!s) return;
      s.seen = s.closed = true;
      if (kind === 'interstitial' || s.paid) this.end(s, true);
      else this.after(AdRules.late, () => this.showing === s, () => this.end(s, false));
    }
  }
}

const wait = (failures: number) => AdRules.retry[Math.min(failures, AdRules.retry.length - 1)];
