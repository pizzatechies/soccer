import { Rng } from './rng';
import { RunState } from './run';

export type ChallengeKind = 'topCorners' | 'targets' | 'curlers' | 'goals' | 'multiplier' | 'score';
export interface Challenge { kind: ChallengeKind; goal: number; reward: number; text: string }

const kinds: ChallengeKind[] = ['topCorners', 'targets', 'curlers', 'goals', 'multiplier', 'score'];

export const DailyChallenge = {
  reward: 100,

  dayKey(year: number, month: number, day: number) { return year * 10000 + month * 100 + day; },
  today(d = new Date()) { return DailyChallenge.dayKey(d.getFullYear(), d.getMonth() + 1, d.getDate()); },

  forDay(dayKey: number): Challenge {
    const rng = new Rng((Math.imul(dayKey >>> 0, 2654435761) ^ 0x5bd1e995) >>> 0);
    rng.nextUInt();
    const kind = kinds[rng.int(0, 6)];
    let goal: number, text: string;
    switch (kind) {
      case 'topCorners': goal = rng.int(2, 4); text = `Score ${goal} top-corner goals in one run`; break;
      case 'targets': goal = rng.int(2, 4); text = `Hit ${goal} targets in one run`; break;
      case 'curlers': goal = rng.int(3, 5); text = `Score ${goal} curled goals in one run`; break;
      case 'goals': goal = rng.int(8, 13); text = `Score ${goal} goals in one run`; break;
      case 'multiplier': goal = rng.int(3, 5); text = `Reach a x${goal} multiplier in one run`; break;
      default: goal = 2000 + 500 * rng.int(0, 5); text = `Score ${goal.toLocaleString('en-US')} points in one run`;
    }
    return { kind, goal, reward: DailyChallenge.reward, text };
  },

  measure(c: Challenge, run: RunState | null): number {
    if (!run) return 0;
    switch (c.kind) {
      case 'topCorners': return run.topCorners;
      case 'targets': return run.targetsHit;
      case 'curlers': return run.curlers;
      case 'goals': return run.goals;
      case 'multiplier': return run.maxMultiplier;
      default: return run.score;
    }
  },
};
