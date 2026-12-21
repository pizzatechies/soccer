import { V3 } from '../vec';
import { Rng } from '../rng';
import { Pitch } from '../pitch';
import { KeeperBrain, KeeperSkill } from '../keeper';
import { ShotSetup, ShotSimulator, ShotEventKind, WallPlayer, shotSetup } from '../shot';
import { ShotSolver } from '../solver';

export const spot20 = new V3(0, Pitch.ballRadius, -20);
export const midKeeper = (): KeeperSkill => ({
  reaction: 0.3, diveSpeed: 4.5, slideMax: 1.25, jumpReach: 0.55, errorStd: 0.35, curlRead: 0.3,
});

export function shoot(setup: ShotSetup, target: V3, speed: number, curl = 0, seconds = 5) {
  const sim = new ShotSimulator(setup);
  sim.kick(ShotSolver.solve(setup.ballStart, target, speed, curl));
  for (let t = 0; t < seconds; t += 1 / 60) sim.advance(1 / 60);
  return sim;
}
export const hasEvent = (sim: ShotSimulator, k: ShotEventKind) => sim.events.some((e) => e.kind === k);
export const open = (start: V3) => shotSetup({ ballStart: start });
export const withKeeper = (start: V3, skill: KeeperSkill, seed: number) =>
  shotSetup({ ballStart: start, keeper: new KeeperBrain(skill, 0, new Rng(seed)) });
export const wall = (z: number, ...xs: number[]): WallPlayer[] => xs.map((x) => ({ x, z }));
