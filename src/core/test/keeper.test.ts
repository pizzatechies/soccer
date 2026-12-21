import { describe, expect, it } from 'vitest';
import { V3 } from '../vec';
import { Rng } from '../rng';
import { Pitch } from '../pitch';
import { ball } from '../ball';
import { KeeperBrain } from '../keeper';
import { ShotSimulator } from '../shot';
import { ShotSolver } from '../solver';
import { hasEvent, midKeeper, shoot, spot20, withKeeper } from './util';

const seeds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

describe('KeeperBrain', () => {
  it('holds position before reacting', () => {
    const brain = new KeeperBrain(midKeeper(), 0.4, new Rng(1));
    brain.update(0.2, 1 / 480, ball(spot20, new V3(3, 2, 25)), V3.zero);
    expect(brain.pose.x).toBe(0.4);
    expect(brain.pose.dive01).toBe(0);
    expect(brain.reacting).toBe(false);
  });

  it.each(seeds)('saves a soft central shot (seed %i)', (seed) => {
    const sim = shoot(withKeeper(new V3(0, Pitch.ballRadius, -18), midKeeper(), seed), new V3(0.5, 1, 0), 15);
    expect(sim.report.isGoal).toBe(false);
    expect(sim.report.miss).toBe('saved');
    expect(sim.report.touchedKeeper).toBe(true);
  });

  it.each(seeds)('is beaten by a full-power top corner (seed %i)', (seed) => {
    const sim = shoot(withKeeper(spot20, midKeeper(), seed), new V3(3.25, 2.15, 0), 32);
    expect(sim.report.isGoal).toBe(true);
  });

  it('never slides or rolls past his limits', () => {
    const setup = withKeeper(spot20, midKeeper(), 3);
    const sim = new ShotSimulator(setup);
    sim.kick(ShotSolver.solve(spot20, new V3(-3.4, 0.4, 0), 26, 0));
    for (let i = 0; i < 240; i++) {
      sim.advance(1 / 120);
      const k = setup.keeper!;
      expect(Math.abs(k.pose.x - k.homeX)).toBeLessThanOrEqual(midKeeper().slideMax + 1e-4);
      expect(Math.abs(k.pose.roll)).toBeLessThanOrEqual(KeeperBrain.maxRoll + 1e-4);
    }
  });

  it('tracks a curler better with a high curl read', () => {
    const errorFor = (curlRead: number) => {
      const skill = { ...midKeeper(), errorStd: 0, curlRead };
      const setup = withKeeper(spot20, skill, 5);
      const sim = new ShotSimulator(setup);
      sim.kick(ShotSolver.solve(spot20, new V3(2.5, 1.4, 0), 22, 1));
      for (let i = 0; i < 24; i++) sim.advance(1 / 60);
      expect(setup.keeper!.reacting).toBe(true);
      return Math.abs(setup.keeper!.aim.x - 2.5);
    };
    expect(errorFor(1)).toBeLessThan(errorFor(0) - 0.5);
  });

  it('catches a soft shot at his body', () => {
    const sim = shoot(withKeeper(new V3(0, Pitch.ballRadius, -16), midKeeper(), 2), new V3(0, 1.1, 0), 15);
    expect(hasEvent(sim, 'keeperCatch')).toBe(true);
    expect(sim.keeper!.caught).toBe(true);
  });
});
