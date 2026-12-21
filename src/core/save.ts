import { BallCatalog } from './balls';
import { CareerData, CareerRules } from './career/career';

/** Everything the game keeps between sessions. Stored as JSON in localStorage. */
export interface SaveData {
  version: number;
  best: number;
  coins: number;
  level: number;
  xp: number;
  totalGoals: number;
  runs: number;
  challengeDay: number;
  challengeProgress: number;
  challengeDone: boolean;
  tutorialDone: boolean;
  muted: boolean;
  owned: string[];
  equipped: string;
  /** The career in progress, or null. */
  career: CareerData | null;
  updatedAt: number;
}

export const SAVE_VERSION = 1;

export function newSave(): SaveData {
  return {
    version: SAVE_VERSION, best: 0, coins: 0, level: 1, xp: 0, totalGoals: 0, runs: 0,
    challengeDay: 0, challengeProgress: 0, challengeDone: false, tutorialDone: false, muted: false,
    owned: [BallCatalog.defaultId], equipped: BallCatalog.defaultId, career: null, updatedAt: 0,
  };
}

const int = (v: unknown, min: number) => (typeof v === 'number' && Number.isFinite(v) ? Math.max(min, Math.floor(v)) : min);

/** Brings a loaded or hand-edited save back into a valid state; unknown fields are dropped. */
export function sanitize(raw: unknown): SaveData {
  const d = (raw && typeof raw === 'object' ? raw : {}) as Partial<SaveData>;
  const owned = [BallCatalog.defaultId];
  if (Array.isArray(d.owned))
    for (const id of d.owned) if (typeof id === 'string' && BallCatalog.exists(id) && !owned.includes(id)) owned.push(id);
  const equipped = typeof d.equipped === 'string' && owned.includes(d.equipped) ? d.equipped : BallCatalog.defaultId;
  return {
    version: SAVE_VERSION,
    best: int(d.best, 0),
    coins: int(d.coins, 0),
    level: int(d.level, 1),
    xp: int(d.xp, 0),
    totalGoals: int(d.totalGoals, 0),
    runs: int(d.runs, 0),
    challengeDay: int(d.challengeDay, 0),
    challengeProgress: int(d.challengeProgress, 0),
    challengeDone: d.challengeDone === true,
    tutorialDone: d.tutorialDone === true,
    muted: d.muted === true,
    owned,
    equipped,
    career: CareerRules.repair(d.career),
    updatedAt: int(d.updatedAt, 0),
  };
}

export const owns = (d: SaveData, id: string) => d.owned.includes(id);

export const Shop = {
  tryBuy(d: SaveData, id: string): boolean {
    if (!BallCatalog.exists(id) || owns(d, id)) return false;
    const skin = BallCatalog.get(id);
    if (d.coins < skin.price) return false;
    d.coins -= skin.price;
    d.owned.push(id);
    return true;
  },
  equip(d: SaveData, id: string): boolean {
    if (!owns(d, id)) return false;
    d.equipped = id;
    return true;
  },
};
