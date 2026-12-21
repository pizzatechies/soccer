import { describe, expect, it } from 'vitest';
import { V3 } from '../vec';
import { Pitch } from '../pitch';
import { ShotSimulator } from '../shot';
import { ball } from '../ball';
import { hasEvent, open, shoot, spot20, wall } from './util';

describe('ShotSimulator', () => {
  it('scores a straight shot into the opening', () => {
    const sim = shoot(open(spot20), new V3(1, 1.2, 0), 25);
    expect(sim.resolved).toBe(true);
    expect(sim.report.isGoal).toBe(true);
    expect(sim.report.miss).toBe('none');
    expect(hasEvent(sim, 'kick')).toBe(true);
    expect(hasEvent(sim, 'goal')).toBe(true);
    expect(hasEvent(sim, 'netHit')).toBe(true);
  });

  it('calls a shot wide of the post wide', () => {
    const sim = shoot(open(spot20), new V3(5, 1, 0), 25);
    expect(sim.report.isGoal).toBe(false);
    expect(sim.report.miss).toBe('wide');
  });

  it('calls a shot over the bar over', () => {
    const sim = shoot(open(spot20), new V3(0, 3.5, 0), 25);
    expect(sim.report.miss).toBe('over');
  });

  it('records the post', () => {
    const sim = shoot(open(spot20), new V3(Pitch.goalHalfWidth + Pitch.postRadius, 1.2, 0), 25);
    expect(sim.resolved).toBe(true);
    expect(sim.report.touchedPost).toBe(true);
    expect(hasEvent(sim, 'post')).toBe(true);
    if (!sim.report.isGoal) expect(sim.report.miss).toBe('post');
  });

  it('records the crossbar', () => {
    const sim = shoot(open(spot20), new V3(0, Pitch.goalHeight + Pitch.postRadius, 0), 25);
    expect(sim.report.touchedPost).toBe(true);
    expect(hasEvent(sim, 'crossbar')).toBe(true);
  });

  it('blocks a drive into the wall', () => {
    const setup = open(spot20);
    setup.wall = wall(spot20.z + Pitch.wallDistance, -0.55, 0, 0.55);
    const sim = shoot(setup, new V3(0, 0.5, 0), 30);
    expect(sim.report.hitWall).toBe(true);
    expect(sim.report.isGoal).toBe(false);
    expect(sim.report.miss).toBe('blocked');
    expect(hasEvent(sim, 'wallBlock')).toBe(true);
  });

  it('curls a shot around the wall', () => {
    const setup = open(spot20);
    setup.wall = wall(spot20.z + Pitch.wallDistance, -1.1, -0.55, 0);
    const sim = shoot(setup, new V3(-1.5, 1.3, 0), 24, 1);
    expect(sim.report.hitWall).toBe(false);
    expect(sim.report.isGoal).toBe(true);
  });

  it('reports crossing point, speed and bend', () => {
    const sim = shoot(open(spot20), new V3(-2, 1.6, 0), 25);
    expect(sim.report.crossing!.x).toBeCloseTo(-2, 0);
    expect(Math.abs(sim.report.crossing!.x + 2)).toBeLessThan(0.2);
    expect(Math.abs(sim.report.crossing!.y - 1.6)).toBeLessThan(0.2);
    expect(sim.report.speedAtLine).toBeGreaterThan(15);
    expect(sim.report.speedAtLine).toBeLessThan(25);
    expect(sim.report.curlBend).toBeLessThan(0.3);
    const curled = shoot(open(spot20), new V3(2, 1.4, 0), 25, 1);
    expect(curled.report.curlBend).toBeGreaterThan(1);
  });

  it('always resolves within the time limit', () => {
    const setup = open(new V3(0, Pitch.ballRadius, -25));
    const sim = new ShotSimulator(setup);
    sim.kick(ball(setup.ballStart, new V3(0, 0, 3)));
    for (let i = 0; i < 300; i++) sim.advance(1 / 60);
    expect(sim.resolved).toBe(true);
    expect(sim.report.miss).toBe('short');
    expect(sim.resolvedAt).toBeLessThanOrEqual(ShotSimulator.timeLimit + 0.01);
    const roof = new ShotSimulator(open(new V3(0, 3.5, 0.8)));
    roof.kick(ball(new V3(0, 3.5, 0.8)));
    for (let i = 0; i < 300; i++) roof.advance(1 / 60);
    expect(roof.resolved).toBe(true);
    expect(roof.report.isGoal).toBe(false);
  });

  it('reports a target hit', () => {
    const setup = open(spot20);
    setup.targets = [{ x: 3.1, y: 1.95, radius: 0.5 }];
    const hit = shoot(setup, new V3(3.1, 1.95, 0), 28);
    expect(hit.report.isGoal).toBe(true);
    expect(hit.report.targetHit).toBe(0);
    const setup2 = open(spot20);
    setup2.targets = [{ x: 3.1, y: 1.95, radius: 0.5 }];
    const miss = shoot(setup2, new V3(-2, 1, 0), 28);
    expect(miss.report.isGoal).toBe(true);
    expect(miss.report.targetHit).toBe(-1);
  });

  it('makes the wall jump and land', () => {
    expect(ShotSimulator.wallJump(0)).toBe(0);
    expect(ShotSimulator.wallJump(0.4)).toBeGreaterThan(0.3);
    expect(ShotSimulator.wallJump(1)).toBe(0);
  });

  it('does nothing before the kick', () => {
    const sim = new ShotSimulator(open(spot20));
    sim.advance(1);
    expect(sim.resolved).toBe(false);
    expect(sim.events.length).toBe(0);
    expect(sim.ball.p).toEqual(spot20);
  });
});
