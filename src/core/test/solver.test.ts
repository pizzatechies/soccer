import { describe, expect, it } from 'vitest';
import { V2, V3 } from '../vec';
import { Pitch } from '../pitch';
import { BallPhysics, BallState } from '../ball';
import { ShotSolver } from '../solver';

function cross(s: BallState, zProbe: number): { c: V2; xAtProbe: number } {
  let xAtProbe = NaN;
  const dt = 1 / 480;
  for (let i = 0; i < 480 * 4; i++) {
    const n = BallPhysics.step(s, dt, V3.zero);
    if (Number.isNaN(xAtProbe) && n.p.z >= zProbe) xAtProbe = n.p.x;
    if (n.p.z >= 0) {
      const u = -s.p.z / (n.p.z - s.p.z);
      return { c: new V2(s.p.x + (n.p.x - s.p.x) * u, s.p.y + (n.p.y - s.p.y) * u), xAtProbe };
    }
    s = n;
  }
  return { c: new V2(NaN, NaN), xAtProbe };
}
const spot = new V3(0, Pitch.ballRadius, -20);

describe('ShotSolver', () => {
  it('maps power to 15..32 m/s', () => {
    expect(ShotSolver.speedFor(0)).toBe(15);
    expect(ShotSolver.speedFor(1)).toBe(32);
    expect(ShotSolver.speedFor(2)).toBe(32);
    expect(ShotSolver.speedFor(-1)).toBe(15);
  });

  it.each([[0, 1.2, 25], [3.2, 2.1, 30], [-3.3, 0.3, 18]])('lands a straight shot on (%f, %f) at %f m/s', (x, y, speed) => {
    const launch = ShotSolver.solve(spot, new V3(x, y, 0), speed, 0);
    expect(Math.abs(launch.v.length() - speed)).toBeLessThan(0.01);
    const { c } = cross(launch, -10);
    expect(Math.abs(c.x - x)).toBeLessThan(0.15);
    expect(Math.abs(c.y - y)).toBeLessThan(0.15);
  });

  it('lands a curled shot on target, bulging right', () => {
    const target = new V3(2, 1.5, 0);
    const launch = ShotSolver.solve(spot, target, 25, 1);
    const { c, xAtProbe } = cross(launch, -10);
    expect(Math.abs(c.x - target.x)).toBeLessThan(0.15);
    expect(Math.abs(c.y - target.y)).toBeLessThan(0.15);
    expect(xAtProbe - (spot.x + target.x) * 0.5).toBeGreaterThan(0.5);
    expect(launch.spin.y).toBeLessThan(0);
  });

  it('returns a finite launch for an unreachable target', () => {
    const launch = ShotSolver.solve(new V3(0, Pitch.ballRadius, -35), new V3(10, 6, 0), 15, -1);
    expect(launch.v.isFinite() && launch.spin.isFinite() && launch.p.isFinite()).toBe(true);
    expect(Math.abs(launch.v.length() - 15)).toBeLessThan(0.01);
  });

  it('clamps the aim', () => {
    expect(ShotSolver.clampTarget(new V3(100, -5, 3))).toEqual(new V3(10, Pitch.ballRadius, 0));
    expect(ShotSolver.clampTarget(new V3(-100, 50, 0))).toEqual(new V3(-10, 6, 0));
    expect(ShotSolver.clampTarget(new V3(NaN, 1, 0))).toEqual(new V3(0, 1.2, 0));
    expect(ShotSolver.clampTarget(new V3(Infinity, 1, 0))).toEqual(new V3(0, 1.2, 0));
  });
});
