import { readdirSync, readFileSync, statSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { Sounds, picker, files } from '../sounds';

const dir = 'public/sounds/';
const list = JSON.parse(readFileSync('unreal/Audio/sounds.json', 'utf8')).sounds as { name: string; files?: number; volume: number; loop?: boolean }[];

describe('Sounds', () => {
  it('ships every recording it plays, and no others', () => {
    const want = Object.keys(Sounds).flatMap((n) => files(n as keyof typeof Sounds)).sort();
    expect(readdirSync(dir).sort()).toEqual(want);
  });

  it('is small enough for a phone game', () => {
    const total = readdirSync(dir).reduce((sum, f) => sum + statSync(dir + f).size, 0);
    expect(total).toBeLessThan(2_000_000);
  });

  it('uses the volumes from the sound list', () => {
    for (const [name, s] of Object.entries(Sounds)) {
      const row = list.find((x) => x.name === name)!;
      expect([name, s.db], name).toEqual([name, row.volume]);
      expect(s.files, name).toBeLessThanOrEqual(row.files ?? 1);
      expect('loop' in s, name).toBe(!!row.loop);
    }
  });

  it('never plays the same version twice in a row', () => {
    const pick = picker(() => 0.999), one = picker();
    let last = -1;
    for (let i = 0; i < 40; i++) { const n = pick('Kick', 5); expect(n).not.toBe(last); expect(n).toBeGreaterThanOrEqual(0); expect(n).toBeLessThan(5); last = n; }
    expect(one('Whistle_End', 1)).toBe(0);
    expect(one('Whistle_End', 1)).toBe(0);
  });
});
