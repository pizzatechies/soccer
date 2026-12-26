import { SaveData, sanitize } from '../core/save';
import type { AdMemory } from './ads';
import { TeamPack, TeamPacks } from '../core/career/teampack';

// Kept from the game's first name, so existing progress still loads.
const SAVE_KEY = 'topcorner.save.v1';
const PACK_KEY = 'topcorner.teams.v1';
const VOICES_KEY = 'swervefc.voices.v1';
const ADS_KEY = 'swervefc.ads.v1';

function read(key: string): unknown {
  try {
    const s = localStorage.getItem(key);
    return s ? JSON.parse(s) : null;
  } catch {
    return null;
  }
}

/** The player's save, kept in localStorage and repaired on every load. */
export const save: SaveData = sanitize(read(SAVE_KEY));

export function persist() {
  save.updatedAt = Date.now();
  try { localStorage.setItem(SAVE_KEY, JSON.stringify(save)); } catch { /* storage full or blocked: play on */ }
}

/** Whether the commentator and the players speak. A setting of this device, not part of the save. */
export let voices = read(VOICES_KEY) !== false;
export function setVoices(on: boolean) {
  voices = on;
  try { localStorage.setItem(VOICES_KEY, JSON.stringify(on)); } catch { /* ignore */ }
}

/** The choice about personal ads, and when the last one was. Of this device, like the voices. */
export const adMemory: AdMemory = (() => {
  const r = (read(ADS_KEY) ?? {}) as Partial<AdMemory>;
  const count = (v: unknown) => (typeof v === 'number' && v >= 0 && Number.isFinite(v) ? v : 0);
  return { personal: typeof r.personal === 'boolean' ? r.personal : null, games: count(r.games), last: count(r.last) };
})();
export function keepAdMemory(m: AdMemory) {
  try { localStorage.setItem(ADS_KEY, JSON.stringify(m)); } catch { /* ignore */ }
}

/** The team edits the player made or imported; applied over the built-in clubs at start. */
export function loadPack(): TeamPack | null {
  const raw = read(PACK_KEY);
  return raw ? TeamPacks.clean(raw) : null;
}

export function storePack(p: TeamPack | null) {
  try {
    if (p) localStorage.setItem(PACK_KEY, JSON.stringify(p));
    else localStorage.removeItem(PACK_KEY);
  } catch { /* ignore */ }
  TeamPacks.apply(p);
}

{
  const p = loadPack();
  if (p) TeamPacks.apply(p);
}
