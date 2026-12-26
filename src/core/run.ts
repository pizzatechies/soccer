import { ShotReport } from './shot';

export type Bonus = 'topCorner' | 'target' | 'curl' | 'postIn' | 'rocket';
export interface GoalResult { points: number; multiplier: number; bonuses: Bonus[]; lifeRestored: boolean }

export const bonusLabel: Record<Bonus, string> = {
  topCorner: 'TOP CORNER', target: 'TARGET', curl: 'CURLER', postIn: 'OFF THE POST', rocket: 'ROCKET',
};

/** One free-kick run: score, streak multiplier and three lives. */
export class RunState {
  static readonly maxLives = 3;
  static readonly goalPoints = 100;
  static readonly lifeEvery = 5;
  static readonly topCornerX = 2.6;
  static readonly topCornerY = 1.65;
  static readonly curlBendMin = 1.0;
  static readonly rocketSpeed = 27;

  score = 0;
  goals = 0;
  streak = 0;
  bestStreak = 0;
  lives = RunState.maxLives;
  kicks = 0;
  topCorners = 0;
  targetsHit = 0;
  curlers = 0;
  postIns = 0;
  rockets = 0;
  maxMultiplier = 1;

  get multiplier() { return RunState.multiplierFor(this.streak); }
  get onFire() { return this.multiplier >= 3; }
  get isOver() { return this.lives <= 0; }
  /** A finished run can go on once with one more life (the reward for watching an ad). */
  get canHaveSecondChance() { return this.isOver && !this.hadSecondChance; }
  private hadSecondChance = false;

  static multiplierFor(streak: number) {
    if (streak >= 8) return 5;
    if (streak >= 6) return 4;
    if (streak >= 4) return 3;
    if (streak >= 2) return 2;
    return 1;
  }

  static bonusPoints(b: Bonus) {
    return { topCorner: 100, target: 150, curl: 50, postIn: 75, rocket: 50 }[b];
  }

  static bonusesFor(r: ShotReport | null): Bonus[] {
    const list: Bonus[] = [];
    if (!r) return list;
    const c = r.crossing;
    if (c && Math.abs(c.x) >= RunState.topCornerX && c.y >= RunState.topCornerY) list.push('topCorner');
    if (r.targetHit >= 0) list.push('target');
    if (r.curlBend >= RunState.curlBendMin) list.push('curl');
    if (r.touchedPost) list.push('postIn');
    if (r.speedAtLine >= RunState.rocketSpeed) list.push('rocket');
    return list;
  }

  registerGoal(r: ShotReport): GoalResult {
    this.kicks++;
    this.goals++;
    this.streak++;
    this.bestStreak = Math.max(this.bestStreak, this.streak);
    const bonuses = RunState.bonusesFor(r);
    let base = RunState.goalPoints;
    for (const b of bonuses) {
      base += RunState.bonusPoints(b);
      if (b === 'topCorner') this.topCorners++;
      else if (b === 'target') this.targetsHit++;
      else if (b === 'curl') this.curlers++;
      else if (b === 'postIn') this.postIns++;
      else this.rockets++;
    }
    const multiplier = RunState.multiplierFor(this.streak);
    this.maxMultiplier = Math.max(this.maxMultiplier, multiplier);
    const points = base * multiplier;
    this.score += points;
    let lifeRestored = false;
    if (this.streak % RunState.lifeEvery === 0 && this.lives < RunState.maxLives) {
      this.lives++;
      lifeRestored = true;
    }
    return { points, multiplier, bonuses, lifeRestored };
  }

  registerMiss() {
    if (this.isOver) return;
    this.kicks++;
    this.streak = 0;
    this.lives--;
  }

  secondChance() {
    if (!this.canHaveSecondChance) return false;
    this.hadSecondChance = true;
    this.lives = 1;
    return true;
  }
}
