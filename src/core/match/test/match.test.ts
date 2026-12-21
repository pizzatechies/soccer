import { describe, expect, it } from 'vitest';
import { V2, V3 } from '../../vec';
import { Pitch } from '../../pitch';
import { BallPhysics, ball } from '../../ball';
import { MatchField as F } from '../field';
import { Formation } from '../formation';
import { MatchBall } from '../ball';
import { Kicks } from '../kicks';
import { Clubs, Club } from '../club';
import { MatchSim } from '../sim';
import { MatchEvent, MatchInput, MatchRewards, noInput } from '../types';

const R = Pitch.ballRadius;
const inp = (o: Partial<MatchInput>): MatchInput => ({ ...noInput(), ...o });
const newSim = (o: { user?: boolean; seed?: number; hold?: boolean; half?: number } = {}) =>
  new MatchSim({ userControlled: o.user ?? true, holdPauses: o.hold ?? false, halfLength: o.half ?? 180 }, o.seed ?? 1);
const runUntil = (sim: MatchSim, done: () => boolean, maxSeconds: number) => {
  const n = Math.floor(maxSeconds / MatchSim.dt);
  for (let i = 0; i < n && !done(); i++) sim.step();
};
const sendKeepersAway = (sim: MatchSim) => {
  for (let t = 0; t < 2; t++) { const k = sim.keeper(t); k.pos = new V3(30, 0, F.halfwayZ); k.stun = 10; }
};
const parkTeam = (sim: MatchSim, team: number) => {
  for (let s = 0; s < 11; s++) { const p = sim.players[MatchSim.playerId(team, s)]; p.pos = new V3(-30 + s * 2, 0, -100); p.stun = 30; }
};
const runUntilLive = (sim: MatchSim) => runUntil(sim, () => sim.phase === 'live', 10);

export function playWholeMatch(seed: number, half: number, away: Club = Clubs.opponents[1]) {
  const sim = new MatchSim({ userControlled: false, halfLength: half, away }, seed);
  for (let i = 0; i < 200000 && sim.phase !== 'fullTime'; i++) {
    sim.step();
    if (i % 30 !== 0) continue;
    for (const p of sim.players) {
      expect(Number.isFinite(p.pos.x) && Number.isFinite(p.pos.z)).toBe(true);
      expect(Math.abs(p.pos.x)).toBeLessThan(40);
      expect(p.pos.z).toBeGreaterThanOrEqual(-112);
      expect(p.pos.z).toBeLessThanOrEqual(7);
    }
  }
  expect(sim.phase).toBe('fullTime');
  return sim;
}

describe('Formation and field', () => {
  const balls = [new V3(0, 0, -52.5), new V3(-33, 0, -1), new V3(33, 0, -104), new V3(10, 0, -20), new V3(-20, 0, -90), new V3(60, 0, 30)];
  it('keeps targets on the pitch', () => {
    for (const b of balls) for (let team = 0; team < 2; team++) for (let slot = 0; slot < 11; slot++) for (const att of [true, false]) {
      const t = Formation.target(team, slot, b, att);
      expect(Math.abs(t.x)).toBeLessThanOrEqual(F.halfWidth - 1);
      expect(t.z).toBeGreaterThanOrEqual(F.farGoalZ + 0.4);
      expect(t.z).toBeLessThanOrEqual(-0.4);
    }
  });
  it('mirrors team one', () => {
    for (const b of balls) for (let slot = 0; slot < 11; slot++) {
      const a = F.toEnd(Formation.target(0, slot, b, true), 1);
      const c = Formation.target(1, slot, F.toEnd(b, 1), true);
      expect(a.dist(c)).toBeLessThan(1e-3);
    }
  });
  it('pushes up when attacking', () => {
    const b = new V3(0, 0, -52.5);
    let attack = 0, defend = 0;
    for (let s = 1; s < 11; s++) {
      attack += F.depth(Formation.target(0, s, b, true), 0);
      defend += F.depth(Formation.target(0, s, b, false), 0);
    }
    expect(attack).toBeGreaterThan(defend);
  });
  it('lines up for kickoff in own halves', () => {
    for (let k = 0; k < 2; k++) for (let team = 0; team < 2; team++) for (let s = 0; s < 11; s++) {
      const p = Formation.kickoffSpot(team, s, team === k);
      expect(F.depth(p, team)).toBeLessThanOrEqual(0.5 + 1e-4);
      if (team !== k) expect(F.flatDistance(p, new V3(0, 0, F.halfwayZ))).toBeGreaterThan(F.circleRadius);
    }
  });
  it('orders the opponents by strength', () => {
    expect(Clubs.opponents[0].rating).toBeLessThan(Clubs.opponents[1].rating);
    expect(Clubs.opponents[1].rating).toBeLessThan(Clubs.opponents[2].rating);
    expect(Clubs.league.length).toBe(16);
    expect(new Set(Clubs.league.map((c) => c.id)).size).toBe(16);
  });
  it('maps ends and team frames', () => {
    const p = new V3(3, 1, -20);
    expect(F.toEnd(F.toEnd(p, 1), 1)).toEqual(p);
    expect(F.toEnd(new V3(0, 0, F.farGoalZ), 1).length()).toBe(0);
    const a = F.fromTeamFrame(0, 10, 0.2), b = F.fromTeamFrame(1, 10, 0.2);
    expect(b.x).toBeCloseTo(-a.x, 4);
    expect(b.z).toBeCloseTo(F.farGoalZ - a.z, 4);
    expect(F.depth(a, 0)).toBeCloseTo(0.2, 4);
    expect(F.depth(b, 1)).toBeCloseTo(0.2, 4);
  });
});

describe('MatchBall and kicks', () => {
  const rolling = (p: V3, v: V3) => { const b = new MatchBall(); b.state = ball(p, v); return b; };
  it('stops a rolling ball', () => {
    const b = rolling(new V3(0, R, -52.5), new V3(12, 0, 0));
    for (let i = 0; i < 600; i++) b.step(1 / 60, []);
    expect(b.state.v.length()).toBeLessThan(0.1);
    expect(b.state.p.y).toBeCloseTo(R, 2);
  });
  it.each([8, 15, 25, 34])('rolls a %f m pass to arrive at 4 m/s', (distance) => {
    const b = rolling(new V3(0, R, -80), new V3(0, 0, Kicks.groundSpeed(distance, 4)));
    let travelled = 0;
    for (let i = 0; i < 1200 && b.state.v.length() > 4; i++) { b.step(1 / 240, []); travelled = b.state.p.z + 80; }
    expect(Math.abs(travelled - distance)).toBeLessThan(1);
  });
  it('lands a lofted ball near its target', () => {
    const from = new V3(0, R, -60), to = new V3(8, R, -32);
    let s = ball(from, Kicks.lofted(from, to, 1.6));
    let t = 0;
    while (t < 5) {
      s = BallPhysics.step(s, 1 / 240, V3.zero);
      t += 1 / 240;
      if (s.v.y < 0 && s.p.y <= R) break;
    }
    expect(Math.abs(t - 1.6)).toBeLessThan(0.1);
    expect(new V2(s.p.x, s.p.z).dist(new V2(to.x, to.z))).toBeLessThan(1.5);
  });
  it('puts a shot at the far goal between the posts', () => {
    const s = Kicks.shot(new V3(-4, R, -85), 1, 1.5, 1.2, 0.6, 0);
    expect(s.v.z).toBeLessThan(0);
    const b = new MatchBall();
    b.state = s;
    for (let i = 0; i < 240 && b.state.p.z > F.farGoalZ - 0.3; i++) b.step(1 / 240, []);
    const local = F.toEnd(b.state.p, 1);
    expect(local.z).toBeGreaterThan(0.2);
    expect(Math.abs(local.x - 1.5)).toBeLessThan(0.5);
    expect(local.y).toBeLessThan(Pitch.goalHeight);
  });
  it('bounces off the far post', () => {
    const postX = -(Pitch.goalHalfWidth + Pitch.postRadius);
    const b = rolling(F.toEnd(new V3(postX, 1.2, -6), 1), F.dirToEnd(new V3(0, 0, 24), 1));
    const ev: MatchEvent[] = [];
    for (let i = 0; i < 60; i++) b.step(1 / 60, ev);
    expect(F.dirToEnd(b.state.v, 1).z).toBeLessThan(0);
    expect(ev.some((e) => e.kind === 'post')).toBe(true);
  });
  it('keeps the ball in the net', () => {
    const b = rolling(new V3(0, 1, -3), new V3(0, 0, 25));
    const ev: MatchEvent[] = [];
    for (let i = 0; i < 240; i++) b.step(1 / 60, ev);
    expect(b.state.p.z).toBeGreaterThanOrEqual(0);
    expect(b.state.p.z).toBeLessThanOrEqual(Pitch.netDepth);
    expect(ev.some((e) => e.kind === 'net')).toBe(true);
  });
  it('pays coins for results', () => {
    expect([MatchRewards.coins(2, 1), MatchRewards.coins(1, 1), MatchRewards.coins(0, 0), MatchRewards.coins(0, 3), MatchRewards.coins(1, 2)])
      .toEqual([80, 40, 30, 10, 20]);
  });
});

describe('Match rules', () => {
  it('gives a throw-in to the other team', () => {
    const sim = newSim();
    sim.debugPlaceBall(new V3(33.5, R, -50), new V3(9, 0, 0), MatchSim.playerId(1, 5));
    runUntil(sim, () => sim.phase === 'restart', 2);
    expect(sim.restart.kind).toBe('throwIn');
    expect(sim.restart.team).toBe(0);
    expect(sim.restart.spot.x).toBeCloseTo(F.halfWidth, 2);
  });
  it.each([[0, 'goalKick', 1], [1, 'corner', 0]] as const)('over your goal line after team %i touched: %s', (lt, kind, team) => {
    const sim = newSim();
    sendKeepersAway(sim);
    sim.debugPlaceBall(new V3(12, R, -1), new V3(0, 0, 10), MatchSim.playerId(lt, 6));
    runUntil(sim, () => sim.phase === 'restart', 2);
    expect(sim.restart.kind).toBe(kind);
    expect(sim.restart.team).toBe(team);
  });
  it('gives a goal kick at the far end', () => {
    const sim = newSim();
    sendKeepersAway(sim);
    sim.debugPlaceBall(new V3(-12, R, -104), new V3(0, 0, -10), MatchSim.playerId(1, 9));
    runUntil(sim, () => sim.phase === 'restart', 2);
    expect(sim.restart.kind).toBe('goalKick');
    expect(sim.restart.team).toBe(0);
    expect(sim.restart.spot.z).toBeLessThan(-95);
  });
  it('counts a goal, then the other team kicks off', () => {
    const sim = newSim();
    sendKeepersAway(sim);
    sim.debugPlaceBall(new V3(1, 1, -2), new V3(0, 0, 15), MatchSim.playerId(0, 9));
    runUntil(sim, () => sim.phase === 'goal', 1);
    expect(sim.score[0]).toBe(1);
    expect(sim.stats.goals.length).toBe(1);
    runUntil(sim, () => sim.phase === 'kickOff', 6);
    expect(sim.phase).toBe('kickOff');
    expect(sim.restart.team).toBe(1);
  });
  it('counts a goal at the far end for the away team', () => {
    const sim = newSim();
    sendKeepersAway(sim);
    sim.debugPlaceBall(new V3(-1, 1, -103), new V3(0, 0, -15), MatchSim.playerId(1, 9));
    runUntil(sim, () => sim.phase === 'goal', 1);
    expect(sim.score[1]).toBe(1);
  });
  it('runs the clock through both halves', () => {
    const sim = newSim({ user: false, half: 6 });
    let sawHalfTime = false;
    for (let i = 0; i < 3600 && sim.phase !== 'fullTime'; i++) { sim.step(); if (sim.phase === 'halfTime') sawHalfTime = true; }
    expect(sawHalfTime).toBe(true);
    expect(sim.half).toBe(2);
    expect(sim.minute).toBe(90);
  });
  it('ends the half during a restart', () => {
    const sim = newSim({ half: 3 });
    runUntilLive(sim);
    sim.debugPlaceBall(new V3(33.5, R, -50), new V3(9, 0, 0), MatchSim.playerId(1, 5));
    runUntil(sim, () => sim.phase === 'halfTime', 10);
    expect(sim.phase).toBe('halfTime');
  });
  it('gives a loose ball to exactly one player', () => {
    const sim = newSim({ user: false });
    const spot = new V3(0, R, -40);
    sim.debugPlaceBall(spot, V3.zero, -1);
    const a = sim.players[MatchSim.playerId(0, 6)], b = sim.players[MatchSim.playerId(1, 6)];
    a.pos = new V3(-0.5, 0, -40);
    b.pos = new V3(0.5, 0, -40);
    sim.step();
    expect([a.id, b.id]).toContain(sim.owner);
    expect(sim.events.filter((e) => e.kind === 'possession').length).toBe(1);
  });
  it('often fouls on tackles from behind', () => {
    let fouls = 0, wins = 0, tries = 0;
    for (let seed = 1; seed <= 200; seed++) {
      const sim = newSim({ seed });
      runUntilLive(sim);
      const carrier = sim.players[MatchSim.playerId(1, 6)], tackler = sim.players[MatchSim.playerId(0, 6)];
      carrier.pos = new V3(0, 0, -50);
      carrier.dir = new V3(0, 0, -1);
      tackler.pos = new V3(0, 0, -49.2);
      tackler.tackleCooldown = 0;
      sim.debugGiveBall(carrier.id);
      sim.controlled = tackler.id;
      sim.step(inp({ tackle: true }));
      tries++;
      if (sim.events.some((e) => e.kind === 'foul')) fouls++;
      else if (sim.owner !== carrier.id) wins++;
    }
    expect(fouls).toBeGreaterThan(tries / 4);
    expect(wins).toBeGreaterThan(tries / 10);
  });
  it('gives a penalty for a foul in the box', () => {
    const sim = newSim();
    runUntilLive(sim);
    const carrier = sim.players[MatchSim.playerId(1, 9)];
    carrier.pos = new V3(3, 0, -96);
    sim.debugGiveBall(carrier.id);
    sim.debugFoul(carrier.id, MatchSim.playerId(0, 2));
    expect(sim.restart.kind).toBe('penalty');
    expect(sim.restart.team).toBe(1);
    expect(sim.restart.spot.z).toBeCloseTo(F.farGoalZ + F.penaltySpot, 2);
  });
  it('sends your free kick in range to the swipe', () => {
    const sim = newSim({ hold: true });
    runUntilLive(sim);
    const carrier = sim.players[MatchSim.playerId(0, 9)];
    carrier.pos = new V3(5, 0, -24);
    sim.debugGiveBall(carrier.id);
    sim.debugFoul(carrier.id, MatchSim.playerId(1, 2));
    expect(sim.phase).toBe('swipeSetPiece');
    expect(sim.pendingSetPiece.kind).toBe('freeKick');
    expect(Math.abs(sim.pendingSetPiece.ballPos.z + 24)).toBeLessThan(1);
    expect(sim.pendingSetPiece.wallCount).toBeGreaterThan(0);
    sim.resolveSetPiece('goal');
    expect(sim.score[0]).toBe(1);
    expect(sim.phase).toBe('goal');
  });
  it('gives the keeper the ball after a saved set piece', () => {
    const sim = newSim({ hold: true });
    runUntilLive(sim);
    const carrier = sim.players[MatchSim.playerId(0, 9)];
    carrier.pos = new V3(0, 0, -8);
    sim.debugGiveBall(carrier.id);
    sim.debugFoul(carrier.id, MatchSim.playerId(1, 2));
    expect(sim.pendingSetPiece.kind).toBe('penalty');
    sim.resolveSetPiece('saved');
    expect(sim.phase).toBe('restart');
    expect(sim.restart.kind).toBe('keeperBall');
    expect(sim.restart.team).toBe(1);
  });
  it('lets the keeper save a shot straight at him', () => {
    let saved = 0;
    for (let seed = 1; seed <= 20; seed++) {
      const sim = newSim({ seed });
      runUntilLive(sim);
      sim.keeper(1).pos = new V3(0, 0, -0.8);
      sim.debugKick(MatchSim.playerId(0, 9), Kicks.shot(new V3(0, R, -16), 0, 0, 1, 0.3, 0), 'shot');
      runUntil(sim, () => sim.phase !== 'live' || sim.keeper(1).holding, 2.5);
      if (sim.score[0] === 0) saved++;
    }
    expect(saved).toBeGreaterThanOrEqual(18);
  });
});

describe('Match AI and controls', () => {
  it('moves your player with the stick', () => {
    const sim = newSim();
    runUntilLive(sim);
    const c = sim.players[sim.controlled];
    const x0 = c.pos.x;
    for (let i = 0; i < 60; i++) sim.step(inp({ move: new V3(1, 0, 0) }));
    expect(c.pos.x - x0).toBeGreaterThan(3);
  });
  it('completes a pass to a free teammate', () => {
    const sim = newSim();
    runUntilLive(sim);
    parkTeam(sim, 1);
    const c = sim.players[MatchSim.playerId(0, 6)], m = sim.players[MatchSim.playerId(0, 9)];
    c.pos = new V3(0, 0, -50);
    m.pos = new V3(0, 0, -36);
    sim.debugGiveBall(c.id);
    sim.controlled = c.id;
    sim.step(inp({ move: new V3(0, 0, 1), pass: true }));
    for (let i = 0; i < 240 && sim.owner !== m.id; i++) sim.step();
    expect(sim.owner).toBe(m.id);
    expect(sim.controlled).toBe(m.id);
  });
  it('switches to the player nearest the ball', () => {
    const sim = newSim();
    runUntilLive(sim);
    const carrier = sim.players[MatchSim.playerId(1, 9)];
    carrier.pos = new V3(10, 0, -70);
    sim.debugGiveBall(carrier.id);
    const near = sim.players[MatchSim.playerId(0, 3)];
    near.pos = new V3(11, 0, -72);
    sim.controlled = MatchSim.playerId(0, 10);
    sim.step(inp({ switch: true }));
    expect(sim.controlled).toBe(near.id);
  });
  it('shoots when you let go of shoot', () => {
    const sim = newSim();
    runUntilLive(sim);
    parkTeam(sim, 1);
    const c = sim.players[MatchSim.playerId(0, 9)];
    c.pos = new V3(0, 0, -18);
    c.dir = new V3(0, 0, 1);
    sim.debugGiveBall(c.id);
    sim.controlled = c.id;
    for (let i = 0; i < 30; i++) sim.step(inp({ shootHeld: true }));
    expect(sim.shootCharge).toBeGreaterThan(0.3);
    sim.step();
    expect(sim.owner).toBe(-1);
    expect(sim.stats.shots[0]).toBe(1);
    expect(sim.ball.velocity.z).toBeGreaterThan(10);
  });
  it('plays the same match for the same seed', () => {
    const a = playWholeMatch(42, 60), b = playWholeMatch(42, 60);
    expect(a.score).toEqual(b.score);
    expect(a.ball.position).toEqual(b.ball.position);
  });
  it('plays plausible AI matches', () => {
    let goals = 0, shots0 = 0, shots1 = 0, maxGoals = 0, poss0 = 0, poss1 = 0;
    const n = 20;
    for (let seed = 1; seed <= n; seed++) {
      const sim = playWholeMatch(seed, 180);
      const g = sim.score[0] + sim.score[1];
      goals += g;
      maxGoals = Math.max(maxGoals, g);
      shots0 += sim.stats.shots[0];
      shots1 += sim.stats.shots[1];
      poss0 += sim.stats.possession[0];
      poss1 += sim.stats.possession[1];
    }
    console.log(`goals/match ${(goals / n).toFixed(1)} max ${maxGoals} shots ${(shots0 / n).toFixed(1)} v ${(shots1 / n).toFixed(1)} possession ${(poss0 / (poss0 + poss1)).toFixed(2)}`);
    expect(goals / n).toBeGreaterThanOrEqual(1);
    expect(goals / n).toBeLessThanOrEqual(8);
    expect(maxGoals).toBeLessThanOrEqual(15);
    expect(shots0 / n).toBeGreaterThanOrEqual(2);
    expect(shots1 / n).toBeGreaterThanOrEqual(2);
    expect(poss0 / (poss0 + poss1)).toBeGreaterThan(0.3);
    expect(poss0 / (poss0 + poss1)).toBeLessThan(0.7);
  }, 120000);
});
