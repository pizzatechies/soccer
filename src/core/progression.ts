import { RunState } from './run';
import { Challenge, DailyChallenge } from './daily';
import { SaveData } from './save';

export interface RunRewards {
  coins: number; xp: number; startLevel: number; startXp: number; levelsGained: number; levelCoins: number;
  newBest: boolean; previousBest: number; challengeCompleted: boolean; challengeCoins: number;
}

export const Progression = {
  coinsForScore: (score: number) => Math.floor(Math.max(0, score) / 50),
  xpForRun: (run: RunState | null) => (run ? Math.floor(Math.max(0, run.score) / 10) + run.goals * 5 : 0),
  xpToNext: (level: number) => 150 + 75 * (Math.max(1, level) - 1),
  levelReward: (level: number) => 50 * level,

  rollDay(d: SaveData, dayKey: number) {
    if (d.challengeDay === dayKey) return;
    d.challengeDay = dayKey;
    d.challengeProgress = 0;
    d.challengeDone = false;
  },

  apply(d: SaveData, run: RunState, today: Challenge, dayKey: number): RunRewards {
    const r: RunRewards = {
      coins: 0, xp: 0, startLevel: d.level, startXp: d.xp, levelsGained: 0, levelCoins: 0,
      newBest: false, previousBest: d.best, challengeCompleted: false, challengeCoins: 0,
    };
    if (run.score > d.best) { r.newBest = true; d.best = run.score; }
    r.coins = Progression.coinsForScore(run.score);
    d.coins += r.coins;
    r.xp = Progression.xpForRun(run);
    d.xp += r.xp;
    while (d.xp >= Progression.xpToNext(d.level)) {
      d.xp -= Progression.xpToNext(d.level);
      d.level++;
      r.levelsGained++;
      r.levelCoins += Progression.levelReward(d.level);
    }
    d.coins += r.levelCoins;
    d.totalGoals += run.goals;
    d.runs++;
    Progression.rollDay(d, dayKey);
    if (!d.challengeDone) {
      const progress = DailyChallenge.measure(today, run);
      d.challengeProgress = Math.max(d.challengeProgress, progress);
      if (progress >= today.goal) {
        d.challengeDone = true;
        r.challengeCompleted = true;
        r.challengeCoins = today.reward;
        d.coins += today.reward;
      }
    }
    return r;
  },
};
