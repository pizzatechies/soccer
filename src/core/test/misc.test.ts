import { describe, expect, it } from 'vitest';
import { V2, V3 } from '../vec';
import { Rng } from '../rng';
import { BallPhysics, BallState, ball } from '../ball';
import { SwipeReader, SwipeSample } from '../swipe';
import { RunState } from '../run';
import { ShotReport } from '../shot';
import { DailyChallenge, Challenge, ChallengeKind } from '../daily';
import { Progression } from '../progression';
import { newSave, sanitize, Shop } from '../save';
import { BallCatalog } from '../balls';
import { CameraFit } from '../camera';

const report = (o: Partial<ShotReport> = {}): ShotReport => ({
  isGoal: true, miss: 'none', crossing: new V2(0, 1), speedAtLine: 20, curlBend: 0.2, targetHit: -1,
  touchedPost: false, touchedKeeper: false, hitWall: false, ...o,
});

describe('Rng', () => {
  it('is deterministic and in range', () => {
    const a = new Rng(42), b = new Rng(42);
    for (let i = 0; i < 100; i++) expect(a.nextUInt()).toBe(b.nextUInt());
    const r = new Rng(7);
    for (let i = 0; i < 1000; i++) {
      const f = r.nextFloat();
      expect(f).toBeGreaterThanOrEqual(0);
      expect(f).toBeLessThan(1);
      const n = r.int(3, 9);
      expect(n).toBeGreaterThanOrEqual(3);
      expect(n).toBeLessThan(9);
    }
    expect(new Rng(0).nextUInt()).not.toBe(0);
  });
});

describe('BallPhysics', () => {
  const fly = (s: BallState, seconds: number, wind: V3) => {
    const dt = 1 / 480;
    for (let i = 0; i < Math.floor(seconds / dt); i++) s = BallPhysics.step(s, dt, wind);
    return s;
  };
  it('falls under gravity with a little drag', () => {
    const s = fly(ball(new V3(0, 10, 0)), 1, V3.zero);
    expect(10 - s.p.y).toBeGreaterThan(4.5);
    expect(10 - s.p.y).toBeLessThan(4.905);
  });
  it('slows with drag', () => {
    const s = fly(ball(new V3(0, 50, 0), new V3(0, 0, 30)), 1, V3.zero);
    expect(s.v.z).toBeLessThan(25);
    expect(s.v.z).toBeGreaterThan(15);
  });
  it('curls toward -x with negative y spin', () => {
    const s = fly(ball(new V3(0, 50, 0), new V3(0, 0, 25), new V3(0, -BallPhysics.maxSpin, 0)), 0.8, V3.zero);
    expect(s.p.x).toBeLessThan(-2);
    expect(s.p.x).toBeGreaterThan(-8);
  });
  it('drifts downwind', () => {
    expect(fly(ball(new V3(0, 50, 0), new V3(0, 0, 25)), 1, new V3(5, 0, 0)).p.x).toBeGreaterThan(0.3);
  });
  it('loses spin over time', () => {
    const s = fly(ball(new V3(0, 50, 0), V3.zero, new V3(0, 40, 0)), 2, V3.zero);
    expect(s.spin.y).toBeLessThan(28);
    expect(s.spin.y).toBeGreaterThan(0);
  });
});

describe('SwipeReader', () => {
  const H = 1000;
  const line = (from: V2, to: V2, seconds: number, n = 12, bulge = 0): SwipeSample[] => {
    const dir = to.sub(from).normalized();
    const right = new V2(dir.y, -dir.x);
    return Array.from({ length: n }, (_, i) => {
      const u = i / (n - 1);
      return { position: from.add(to.sub(from).mul(u)).add(right.mul(bulge * 4 * u * (1 - u))), time: u * seconds };
    });
  };
  it('rejects taps, downward and sideways drags', () => {
    expect(SwipeReader.read(line(new V2(500, 200), new V2(505, 220), 0.1), H)).toBeNull();
    expect(SwipeReader.read(line(new V2(500, 600), new V2(500, 200), 0.2), H)).toBeNull();
    expect(SwipeReader.read(line(new V2(200, 300), new V2(800, 320), 0.2), H)).toBeNull();
    expect(SwipeReader.read([], H)).toBeNull();
    expect(SwipeReader.read([{ position: new V2(1, 1), time: 0 }], H)).toBeNull();
  });
  it('reads a flick as full power and a slow drag as weak', () => {
    const fast = SwipeReader.read(line(new V2(500, 150), new V2(520, 750), 0.15), H)!;
    expect(fast.power01).toBeCloseTo(1, 3);
    expect(fast.end).toEqual(new V2(520, 750));
    expect(SwipeReader.read(line(new V2(500, 150), new V2(520, 450), 0.9), H)!.power01).toBeLessThan(0.15);
  });
  it('reads bulges as curl', () => {
    const right = SwipeReader.read(line(new V2(500, 150), new V2(500, 750), 0.25, 16, 150), H)!;
    const left = SwipeReader.read(line(new V2(500, 150), new V2(500, 750), 0.25, 16, -150), H)!;
    const straight = SwipeReader.read(line(new V2(500, 150), new V2(560, 750), 0.25, 16, 5), H)!;
    expect(right.curl).toBeGreaterThan(0.5);
    expect(right.curl).toBeLessThanOrEqual(1);
    expect(left.curl).toBeLessThan(-0.5);
    expect(straight.curl).toBe(0);
  });
  it('uses the flick speed after a pause', () => {
    const s: SwipeSample[] = Array.from({ length: 10 }, (_, i) => ({ position: new V2(500, 150), time: i * 0.05 }));
    for (const p of line(new V2(500, 150), new V2(510, 700), 0.15)) s.push({ position: p.position, time: p.time + 0.5 });
    expect(SwipeReader.read(s, H)!.power01).toBeGreaterThan(0.8);
  });
});

describe('RunState', () => {
  it('starts with three lives and scores 100 a goal', () => {
    const run = new RunState();
    expect(run.lives).toBe(3);
    expect(run.multiplier).toBe(1);
    const g = run.registerGoal(report());
    expect(g.points).toBe(100);
    expect(g.bonuses).toEqual([]);
    expect(run.kicks).toBe(1);
  });
  it('follows the streak multiplier', () => {
    [1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 5].forEach((m, s) => expect(RunState.multiplierFor(s)).toBe(m));
    const run = new RunState();
    run.registerGoal(report());
    expect(run.registerGoal(report()).points).toBe(200);
    expect(run.score).toBe(300);
  });
  it('adds bonuses before the multiplier', () => {
    const run = new RunState();
    run.registerGoal(report());
    const g = run.registerGoal(report({ crossing: new V2(3, 2), speedAtLine: 29, curlBend: 1.4, touchedPost: true, targetHit: 0 }));
    expect(new Set(g.bonuses)).toEqual(new Set(['topCorner', 'target', 'curl', 'postIn', 'rocket']));
    expect(g.points).toBe((100 + 100 + 150 + 50 + 75 + 50) * 2);
    expect([run.topCorners, run.targetsHit, run.curlers, run.postIns, run.rockets]).toEqual([1, 1, 1, 1, 1]);
  });
  it('needs wide and high for a top corner', () => {
    expect(RunState.bonusesFor(report({ crossing: new V2(3, 1) }))).not.toContain('topCorner');
    expect(RunState.bonusesFor(report({ crossing: new V2(1, 2.2) }))).not.toContain('topCorner');
  });
  it('loses a life and the streak on a miss; three misses end it', () => {
    const run = new RunState();
    run.registerGoal(report());
    run.registerGoal(report());
    run.registerMiss();
    expect([run.streak, run.lives, run.bestStreak, run.kicks]).toEqual([0, 2, 2, 3]);
    run.registerMiss();
    expect(run.isOver).toBe(false);
    run.registerMiss();
    expect(run.isOver).toBe(true);
    run.registerMiss();
    expect(run.lives).toBe(0);
  });
  it('restores a life every fifth in a row, capped at three', () => {
    const run = new RunState();
    run.registerMiss();
    for (let i = 0; i < 4; i++) expect(run.registerGoal(report()).lifeRestored).toBe(false);
    expect(run.registerGoal(report()).lifeRestored).toBe(true);
    for (let i = 0; i < 4; i++) run.registerGoal(report());
    expect(run.registerGoal(report()).lifeRestored).toBe(false);
    expect(run.lives).toBe(3);
  });
  it('is on fire from x3', () => {
    const run = new RunState();
    for (let i = 0; i < 3; i++) run.registerGoal(report());
    expect(run.onFire).toBe(false);
    run.registerGoal(report());
    expect(run.onFire).toBe(true);
  });
});

describe('DailyChallenge and Progression', () => {
  const ch = (kind: ChallengeKind, goal = 1): Challenge => ({ kind, goal, reward: 100, text: 'x' });
  it('keys days as yyyymmdd and is stable per day', () => {
    expect(DailyChallenge.dayKey(2026, 12, 20)).toBe(20261220);
    expect(DailyChallenge.forDay(20261220)).toEqual(DailyChallenge.forDay(20261220));
    const kinds = new Set<string>();
    for (let day = 1; day <= 28; day++) {
      const c = DailyChallenge.forDay(DailyChallenge.dayKey(2027, 2, day));
      kinds.add(c.kind);
      expect(c.goal).toBeGreaterThan(0);
      expect(c.text).toContain('one run');
    }
    expect(kinds.size).toBeGreaterThanOrEqual(4);
  });
  it('measures the run', () => {
    const run = new RunState();
    run.registerGoal(report({ crossing: new V2(3, 2), curlBend: 1.5, targetHit: 0 }));
    run.registerGoal(report());
    expect(DailyChallenge.measure(ch('topCorners'), run)).toBe(1);
    expect(DailyChallenge.measure(ch('goals'), run)).toBe(2);
    expect(DailyChallenge.measure(ch('multiplier'), run)).toBe(2);
    expect(DailyChallenge.measure(ch('score'), run)).toBe(run.score);
  });
  it('completes once and pays', () => {
    const d = newSave();
    const run = new RunState();
    run.registerGoal(report());
    run.registerGoal(report());
    const first = Progression.apply(d, run, ch('goals', 2), 20261220);
    expect(first.challengeCompleted).toBe(true);
    expect(first.challengeCoins).toBe(100);
    const coins = d.coins;
    const again = Progression.apply(d, run, ch('goals', 2), 20261220);
    expect(again.challengeCompleted).toBe(false);
    expect(d.coins).toBe(coins + again.coins + again.levelCoins);
  });
  it('levels up and keeps the best', () => {
    const d = newSave();
    const run = new RunState();
    for (let i = 0; i < 10; i++) run.registerGoal(report());
    const r = Progression.apply(d, run, ch('score', 1e9), 1);
    expect(r.newBest).toBe(true);
    expect(d.best).toBe(run.score);
    expect(r.levelsGained).toBeGreaterThan(0);
    expect(d.level).toBe(1 + r.levelsGained);
  });
  it('rolls the day over', () => {
    const d = { ...newSave(), challengeDay: 20261219, challengeDone: true, challengeProgress: 4 };
    Progression.rollDay(d, 20261220);
    expect([d.challengeDay, d.challengeDone, d.challengeProgress]).toEqual([20261220, false, 0]);
  });
});

describe('Save and shop', () => {
  it('sanitizes junk', () => {
    const d = sanitize({ coins: -5, level: 0, owned: ['gold', 'nope', 'gold'], equipped: 'ice', best: 'x' });
    expect(d.coins).toBe(0);
    expect(d.level).toBe(1);
    expect(d.owned).toEqual(['classic', 'gold']);
    expect(d.equipped).toBe('classic');
    expect(d.best).toBe(0);
    expect(sanitize(null).owned).toEqual(['classic']);
  });
  it('buys and equips', () => {
    const d = newSave();
    expect(Shop.tryBuy(d, 'midnight')).toBe(false);
    d.coins = 200;
    expect(Shop.tryBuy(d, 'midnight')).toBe(true);
    expect(d.coins).toBe(50);
    expect(Shop.tryBuy(d, 'midnight')).toBe(false);
    expect(Shop.equip(d, 'midnight')).toBe(true);
    expect(Shop.equip(d, 'gold')).toBe(false);
    expect(BallCatalog.get('nope').id).toBe('classic');
  });
});

describe('CameraFit', () => {
  it.each([0.45, 0.75, 1.78, 2.4])('fits the goal at aspect %f', (aspect) => {
    for (const distance of [16, 22, 32]) {
      const fov = CameraFit.verticalFov(aspect, 5, distance);
      expect(fov).toBeGreaterThanOrEqual(CameraFit.minFov);
      expect(fov).toBeLessThanOrEqual(CameraFit.maxFov);
      if (fov < CameraFit.maxFov) expect(Math.tan((fov * Math.PI) / 360) * aspect * distance).toBeGreaterThanOrEqual(4.99);
    }
  });
  it('handles bad input', () => {
    expect(CameraFit.verticalFov(0, 5, 18)).toBe(50);
    expect(CameraFit.verticalFov(NaN, 5, 18)).toBe(50);
    const f = CameraFit.aimFov(1.78, 6.26, 20, NaN);
    expect(f).toBeGreaterThanOrEqual(CameraFit.aimMinFov);
  });
  it('aims tighter in landscape and leaves portrait alone', () => {
    expect(CameraFit.aimFov(1.78, 6.26, 28.3, 15.4)).toBeLessThan(CameraFit.minFov);
    expect(CameraFit.aimFov(0.5625, 6.26, 18.7, 23.1)).toBeCloseTo(CameraFit.verticalFov(0.5625, 6.26, 18.7), 2);
  });
});

describe('a second chance', () => {
  it('gives one life back, once, and only when the run is over', () => {
    const r = new RunState();
    expect(r.secondChance()).toBe(false);
    for (let i = 0; i < 3; i++) r.registerMiss();
    expect(r.secondChance()).toBe(true);
    expect([r.lives, r.isOver, r.streak]).toEqual([1, false, 0]);
    r.registerMiss();
    expect(r.canHaveSecondChance).toBe(false);
    expect(r.secondChance()).toBe(false);
    expect(r.isOver).toBe(true);
  });
});
