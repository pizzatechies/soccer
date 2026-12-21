import { V3 } from '../vec';
import { BallState } from '../ball';

/**
 * The full pitch in the world frame. End 0 is the goal at z=0, which team 0 (you) attacks;
 * end 1 is the goal at z=-105, which team 1 attacks. Touchlines are at x=±34.
 */
export const MatchField = {
  length: 105,
  halfWidth: 34,
  halfwayZ: -52.5,
  farGoalZ: -105,
  boxHalfWidth: 20.16,
  boxDepth: 16.5,
  goalAreaHalfWidth: 9.16,
  goalAreaDepth: 5.5,
  penaltySpot: 11,
  circleRadius: 9.15,

  attackEnd: (team: number) => team,
  defendEnd: (team: number) => 1 - team,
  /** Maps a point into the frame of an end (its goal at z=0, mouth facing -z), and back: its own inverse. */
  toEnd: (p: V3, end: number) => (end === 0 ? p : new V3(-p.x, p.y, -105 - p.z)),
  /** The same map for directions, velocities and spins. */
  dirToEnd: (d: V3, end: number) => (end === 0 ? d : new V3(-d.x, d.y, -d.z)),
  stateToEnd(s: BallState, end: number): BallState {
    if (end === 0) return s;
    return { p: MatchField.toEnd(s.p, end), v: MatchField.dirToEnd(s.v, end), spin: MatchField.dirToEnd(s.spin, end) };
  },
  goalCenter: (end: number) => (end === 0 ? V3.zero : new V3(0, 0, -105)),
  /** Inside the penalty area at this end (ground position). */
  inBox(p: V3, end: number) {
    const q = MatchField.toEnd(p, end);
    return q.z <= 0.5 && q.z >= -MatchField.boxDepth && Math.abs(q.x) <= MatchField.boxHalfWidth;
  },
  /** Unit direction a team attacks in. */
  forward: (team: number) => (team === 0 ? new V3(0, 0, 1) : new V3(0, 0, -1)),
  /** How far up the pitch a point is for a team: 0 at its own goal line, 1 at the goal it attacks. */
  depth: (p: V3, team: number) => (team === 0 ? (p.z + 105) / 105 : -p.z / 105),
  /** A ground point from a team's view: across is metres to its right when attacking, depth as in depth(). */
  fromTeamFrame: (team: number, across: number, depth: number) =>
    team === 0 ? new V3(across, 0, -105 + depth * 105) : new V3(-across, 0, -depth * 105),
  across: (p: V3, team: number) => (team === 0 ? p.x : -p.x),
  flat: (v: V3) => new V3(v.x, 0, v.z),
  flatDistance: (a: V3, b: V3) => Math.hypot(a.x - b.x, a.z - b.z),
  clampToPitch(p: V3, margin: number) {
    return new V3(
      Math.max(-34 + margin, Math.min(34 - margin, p.x)), p.y, Math.max(-105 + margin, Math.min(-margin, p.z)));
  },
};
