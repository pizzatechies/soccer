import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { sfx as Sfx } from '../audio';

/** Just enough of a sound engine to see what the game asks of it. */
class FakeContext {
  static last: FakeContext;
  state = 'running';
  currentTime = 1;
  destination = {};
  decoded = 0;
  constructor() { FakeContext.last = this; }
  async resume() { this.state = 'running'; }
  async suspend() { this.state = 'suspended'; }
  async decodeAudioData() { this.decoded++; return {}; }
  private node() {
    const value = () => ({ value: 0, setTargetAtTime() {}, setValueAtTime() {}, exponentialRampToValueAtTime() {}, cancelScheduledValues() {} });
    const n: Record<string, unknown> = { start() {}, stop() {}, connect: (to: unknown) => to };
    for (const p of ['gain', 'threshold', 'knee', 'ratio', 'attack', 'release', 'playbackRate', 'pan', 'frequency']) n[p] = value();
    return n;
  }
  createGain() { return this.node(); }
  createBufferSource() { return this.node(); }
  createDynamicsCompressor() { return this.node(); }
  createStereoPanner() { return this.node(); }
  createOscillator() { return this.node(); }
}

let sfx: typeof Sfx;
const session = { type: 'auto' };
const settle = () => new Promise((r) => setTimeout(r, 20));
const answer = (ok: boolean, status: number) => vi.stubGlobal('fetch', async () => ({ ok, status, arrayBuffer: async () => new ArrayBuffer(600) }));

beforeEach(async () => {
  vi.resetModules();
  session.type = 'auto';
  vi.stubGlobal('window', { AudioContext: FakeContext });
  vi.stubGlobal('navigator', { audioSession: session });
  ({ sfx } = await import('../audio'));
});
afterEach(() => vi.unstubAllGlobals());

describe('sound on an iPhone', () => {
  it('plays recordings that come without a status, as Capacitor gives them to the game there', async () => {
    answer(false, 0);
    sfx.unlock();
    await settle();
    expect(FakeContext.last.decoded).toBeGreaterThan(40);
  });
  it('still leaves out a recording that is really missing', async () => {
    answer(false, 404);
    sfx.unlock();
    await settle();
    expect(FakeContext.last.decoded).toBe(0);
  });
  it('is heard with the silent switch on, unless the player turned the sound off', () => {
    answer(true, 200);
    sfx.setMuted(false);
    sfx.unlock();
    expect(session.type).toBe('playback');
    sfx.setMuted(true);
    expect(session.type).toBe('ambient');
  });
  it('comes back after a phone call', async () => {
    answer(true, 200);
    sfx.unlock();
    FakeContext.last.state = 'interrupted';
    sfx.click();
    expect(FakeContext.last.state).toBe('running');
  });
  it('is silent while the app is away or an ad is showing, and comes back only when both are over', () => {
    answer(true, 200);
    sfx.unlock();
    sfx.hush(true, 'ad');
    sfx.hush(true, 'away');
    sfx.hush(false, 'away');
    sfx.click();
    expect(FakeContext.last.state).toBe('suspended');
    sfx.hush(false, 'ad');
    expect(FakeContext.last.state).toBe('running');
  });
});
