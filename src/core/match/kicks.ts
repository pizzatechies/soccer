import { V3 } from '../vec';
import { Pitch } from '../pitch';
import { BallPhysics, BallState, ball } from '../ball';
import { ShotSolver } from '../solver';
import { MatchBall } from './ball';
import { MatchField } from './field';

const tableTop = 40;
let speeds: number[] | null = null;
let dists: number[] = [];

// Rolling from tableTop m/s: speeds[i] is the speed after rolling dists[i] metres.
function buildTable() {
  if (speeds) return;
  const b = new MatchBall();
  b.state = ball(new V3(0, Pitch.ballRadius, MatchField.halfwayZ), new V3(tableTop, 0, 0));
  const sp: number[] = [], ds: number[] = [];
  const x0 = b.state.p.x;
  for (let i = 0; i < 240 * 60; i++) {
    const v = b.state.v.length();
    sp.push(v);
    ds.push(b.state.p.x - x0);
    if (v < 0.02) break;
    b.step(MatchBall.substep, null);
  }
  speeds = sp;
  dists = ds;
}

function distAt(speed: number): number {
  const s = speeds!;
  if (speed >= s[0]) return 0;
  let lo = 0, hi = s.length - 1;
  if (speed <= s[hi]) return dists[hi];
  while (hi - lo > 1) {
    const mid = (lo + hi) >> 1;
    if (s[mid] > speed) lo = mid; else hi = mid;
  }
  const t = (s[lo] - speed) / Math.max(1e-6, s[lo] - s[hi]);
  return dists[lo] + (dists[hi] - dists[lo]) * t;
}

/** Launch velocities for passes, lofted balls and shots. */
export const Kicks = {
  maxPassSpeed: 30,

  /** Distance a ball rolls while slowing from speed `from` to speed `to`. */
  rollDistance(from: number, to: number) {
    buildTable();
    return distAt(to) - distAt(from);
  },

  /** The speed to roll a ball so it is still moving at arriveSpeed after `distance` metres. */
  groundSpeed(distance: number, arriveSpeed: number): number {
    buildTable();
    if (!(distance > 0)) return Math.max(0, arriveSpeed);
    const need = distAt(Math.max(0, arriveSpeed)) - distance;
    if (need <= 0) return Kicks.maxPassSpeed;
    let lo = 0, hi = dists.length - 1;
    while (hi - lo > 1) {
      const mid = (lo + hi) >> 1;
      if (dists[mid] < need) lo = mid; else hi = mid;
    }
    const t = (need - dists[lo]) / Math.max(1e-6, dists[hi] - dists[lo]);
    return Math.min(Kicks.maxPassSpeed, speeds![lo] + (speeds![hi] - speeds![lo]) * t);
  },

  /** Velocity that carries the ball from `from` to `to` in about flightTime seconds, allowing for drag. */
  lofted(from: V3, to: V3, flightTime: number): V3 {
    const T = Math.max(0.3, flightTime);
    let v = to.sub(from).div(T).add(new V3(0, 0.5 * BallPhysics.gravity * T, 0));
    const steps = Math.round(T / MatchBall.substep);
    for (let iter = 0; iter < 5; iter++) {
      let s: BallState = ball(from, v);
      for (let i = 0; i < steps; i++) s = BallPhysics.step(s, MatchBall.substep, V3.zero);
      v = v.add(to.sub(s.p).div(T));
    }
    const speed = v.length();
    return speed > 34 ? v.mul(34 / speed) : v;
  },

  /** A shot at the goal at `end`, aimed at (aimX, aimY) on its goal line, with the solver's power and curl. */
  shot(from: V3, end: number, aimX: number, aimY: number, power01: number, curl: number): BallState {
    const local = MatchField.toEnd(from, end);
    const s = ShotSolver.solve(local, new V3(aimX, aimY, 0), ShotSolver.speedFor(power01), curl);
    return MatchField.stateToEnd(s, end);
  },
};
