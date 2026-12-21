import { describe, expect, it } from 'vitest';
import { V2, V3 } from '../vec';
import { Rng } from '../rng';
import { Pitch } from '../pitch';
import { Difficulty } from '../difficulty';
import { ShotSimulator } from '../shot';

const distance = (b: V3) => Math.hypot(b.x, b.z);

describe('Difficulty', () => {
  it('starts close, central and open', () => {
    const rng = new Rng(11);
    for (let i = 0; i < 50; i++) {
      const p = Difficulty.plan(0, rng);
      expect(distance(p.ballPos)).toBeGreaterThanOrEqual(14.4);
      expect(distance(p.ballPos)).toBeLessThanOrEqual(17.6);
      expect(Math.abs(p.ballPos.x)).toBeLessThan(0.01);
      expect(p.ballPos.y).toBe(Pitch.ballRadius);
      expect(p.wallCount).toBe(0);
      expect(p.targets.length).toBe(0);
      expect(p.wind).toEqual(V3.zero);
    }
  });

  it('rises with goals', () => {
    const rng = new Rng(5);
    const easy = Difficulty.plan(0, rng), hard = Difficulty.plan(25, rng);
    expect(hard.keeper.reaction).toBeLessThan(easy.keeper.reaction);
    expect(hard.keeper.diveSpeed).toBeGreaterThan(easy.keeper.diveSpeed);
    expect(hard.keeper.errorStd).toBeLessThan(easy.keeper.errorStd);
    expect(hard.keeper.curlRead).toBeGreaterThan(easy.keeper.curlRead);
    expect(easy.keeper.reaction).toBeCloseTo(0.5, 4);
    expect(hard.keeper.reaction).toBeCloseTo(0.16, 4);
    let sum = 0;
    for (let i = 0; i < 50; i++) sum += distance(Difficulty.plan(25, rng).ballPos);
    expect(sum / 50).toBeGreaterThan(27);
  });

  it.each([[0, 0], [3, 0], [4, 2], [7, 2], [8, 3], [12, 4], [16, 5], [40, 5]])('wall count at %i goals is %i', (g, n) => {
    expect(Difficulty.wallCountFor(g)).toBe(n);
  });

  it('stands the wall at 9.15 m covering the near post', () => {
    const b3 = new V3(8, Pitch.ballRadius, -20);
    const w = Difficulty.buildWall(b3, 4);
    expect(w.length).toBe(4);
    const b = new V2(b3.x, b3.z);
    const dir = b.mul(-1).normalized();
    for (const p of w) expect(new V2(p.x, p.z).sub(b).dot(dir)).toBeCloseTo(Pitch.wallDistance, 2);
    for (let i = 1; i < w.length; i++) expect(new V2(w[i].x, w[i].z).dist(new V2(w[i - 1].x, w[i - 1].z))).toBeCloseTo(0.55, 2);
    const toPost = new V2(Pitch.goalHalfWidth, 0).sub(b).normalized();
    let best = Infinity;
    for (const p of w) {
      const q = new V2(p.x, p.z).sub(b);
      best = Math.min(best, Math.abs(toPost.x * q.y - toPost.y * q.x));
    }
    expect(best).toBeLessThan(ShotSimulator.wallRadius);
  });

  it('unlocks targets and wind on schedule', () => {
    const rng = new Rng(3);
    expect(Difficulty.plan(2, rng).targets.length).toBe(0);
    expect(Difficulty.plan(3, rng).targets.length).toBe(1);
    const two = Difficulty.plan(10, rng);
    expect(two.targets.length).toBe(2);
    expect(two.targets[0]).not.toEqual(two.targets[1]);
    for (const t of two.targets) { expect(Math.abs(t.x)).toBeCloseTo(3.1, 4); expect(t.radius).toBe(0.5); }
    expect(Difficulty.plan(11, rng).wind).toEqual(V3.zero);
    for (let i = 0; i < 20; i++) {
      const w = Difficulty.plan(12, rng).wind;
      expect(Math.abs(w.x)).toBeGreaterThanOrEqual(1);
      expect(w.y).toBe(0);
      expect(w.z).toBe(0);
    }
  });

  it('carries the plan into the setup', () => {
    const rng = new Rng(9);
    const p = Difficulty.plan(16, rng);
    const s = Difficulty.toSetup(p, rng);
    expect(s.ballStart).toEqual(p.ballPos);
    expect(s.wind).toEqual(p.wind);
    expect(s.wall.length).toBe(p.wallCount);
    expect(s.targets.length).toBe(p.targets.length);
    expect(s.keeper!.homeX).toBe(p.keeperHomeX);
    expect(Math.abs(p.keeperHomeX)).toBeLessThanOrEqual(1.2);
  });
});
