import { V3, clamp } from '../vec';
import { MatchField } from './field';
import { Role } from './types';

const acrossOf = [0, -22, -8, 8, 22, -22, -8, 8, 22, -7, 7];
const depthOf = [0.02, 0.2, 0.17, 0.17, 0.2, 0.42, 0.38, 0.38, 0.42, 0.6, 0.62];
const numbers = [1, 3, 5, 4, 2, 11, 8, 6, 7, 9, 10];

/** A 4-4-2 that slides with the ball: where each slot wants to stand. */
export const Formation = {
  slots: 11,
  /** The forward who takes the kickoff. */
  kickoffTaker: 9,
  roleOf: (slot: number): Role => (slot === 0 ? 'keeper' : slot <= 4 ? 'defender' : slot <= 8 ? 'midfielder' : 'forward'),
  numberOf: (slot: number) => numbers[slot],

  /** The slot's spot for a ball position; attacking means the team has the ball. */
  target(team: number, slot: number, ball: V3, attacking: boolean): V3 {
    const hw = MatchField.halfWidth;
    const ballDepth = clamp(MatchField.depth(ball, team), 0, 1);
    const ballAcross = clamp(MatchField.across(ball, team), -hw, hw);
    if (slot === 0) {
      return MatchField.fromTeamFrame(team, clamp(ballAcross * 0.1, -2.5, 2.5), 0.012 + 0.04 * ballDepth);
    }
    const role = Formation.roleOf(slot);
    let depth = depthOf[slot] + (ballDepth - 0.45) * 0.62 + (attacking ? 0.07 : -0.05);
    if (role === 'defender') depth = clamp(depth, 0.07, 0.6);
    else if (role === 'midfielder') depth = clamp(depth, 0.14, 0.8);
    else depth = clamp(depth, 0.3, 0.9);
    const across = clamp(acrossOf[slot] * (attacking ? 1.1 : 0.82) + ballAcross * 0.3, -hw + 2, hw - 2);
    return MatchField.fromTeamFrame(team, across, depth);
  },

  /** Kickoff positions: everyone in their own half; only the kicking team inside the centre circle. */
  kickoffSpot(team: number, slot: number, kicking: boolean): V3 {
    if (kicking && slot === Formation.kickoffTaker) return MatchField.fromTeamFrame(team, 0, 0.4995);
    if (kicking && slot === 10) return MatchField.fromTeamFrame(team, 5, 0.49);
    if (slot === 0) return MatchField.fromTeamFrame(team, 0, 0.02);
    let depth = Math.min(depthOf[slot] * 0.8, 0.42);
    let across = acrossOf[slot];
    if (!kicking && Formation.roleOf(slot) === 'forward') {
      depth = 0.47;
      across = slot === 9 ? -11 : 11;
    }
    return MatchField.fromTeamFrame(team, across, depth);
  },
};
