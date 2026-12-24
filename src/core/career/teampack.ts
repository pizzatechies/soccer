import { Club, Clubs } from '../match/club';

export const POSITIONS = ['GK', 'DEF', 'MID', 'FWD'] as const;

/** Changes to one club, found by its fixed id. Empty fields (and a rating of 0) keep what was there. */
export interface ClubEntry {
  id: string; name?: string | null; code?: string | null; kit?: string | null; trim?: string | null;
  shorts?: string | null; keeper?: string | null; rating?: number;
  /** Stripe colour; '' for a plain shirt. Left out keeps the current shirt; null means it was unusable. */
  stripes?: string | null;
}
/** One player of a starting squad. position is GK, DEF, MID or FWD. */
export interface SquadEntry { name: string; position: string; overall: number; age: number }
/** A team file: changes to the clubs, a pool of player names and an optional starting squad for your club. */
export interface TeamPack {
  version?: number;
  title?: string | null;
  clubs: ClubEntry[];
  playerNames: string[];
  squad: SquadEntry[];
}

const emptyPack = (): TeamPack => ({ version: 1, title: null, clubs: [], playerNames: [], squad: [] });
const defaults = new Map<string, Club>(Clubs.league.map((c) => [c.id, { ...c }]));
const str = (v: unknown): string | null => (typeof v === 'string' ? v : null);

/** Checks team files and lays them over the built-in clubs. */
export const TeamPacks = {
  maxNameLength: 24,
  maxClubs: 64,
  maxNames: 2000,
  maxSquadEntries: 30,
  minRating: 0.5,
  maxRating: 1.05,
  /** Names from the active team file, or null to use made-up names. */
  namePool: null as string[] | null,
  /** A starting squad from the active team file, or null. */
  squad: null as SquadEntry[] | null,
  /** The title of the newest layer that has one. */
  title: null as string | null,

  isEmpty(p: TeamPack) { return !p.clubs?.length && !p.playerNames?.length && !p.squad?.length; },

  /** A copy of the pack with everything unusable dropped. Never throws; problems lists what was dropped. */
  clean(raw: unknown, problems?: string[]): TeamPack {
    const clean = emptyPack();
    if (!raw || typeof raw !== 'object') return clean;
    const pack = raw as Record<string, unknown>;
    clean.title = TeamPacks.name(str(pack.title));
    if (Array.isArray(pack.clubs)) {
      const seen = new Set<string>();
      for (const item of pack.clubs) {
        if (clean.clubs.length >= TeamPacks.maxClubs) { problems?.push('too many clubs'); break; }
        const e = (item && typeof item === 'object' ? item : {}) as Record<string, unknown>;
        const rawId = str(e.id);
        const id = rawId?.trim().toUpperCase() ?? null;
        if (!id || !Clubs.byId(id)) { problems?.push('unknown club ' + (rawId ?? '(no id)')); continue; }
        if (seen.has(id)) { problems?.push(`club ${id} twice`); continue; }
        seen.add(id);
        const rating = typeof e.rating === 'number' && e.rating > 0
          ? Math.max(TeamPacks.minRating, Math.min(TeamPacks.maxRating, e.rating)) : 0;
        const c: ClubEntry = {
          id, name: TeamPacks.name(str(e.name)), code: TeamPacks.code(str(e.code)),
          kit: TeamPacks.colour(str(e.kit)), trim: TeamPacks.colour(str(e.trim)),
          shorts: TeamPacks.colour(str(e.shorts)), keeper: TeamPacks.colour(str(e.keeper)), rating,
        };
        if (e.stripes !== undefined) {
          const raw = str(e.stripes)?.trim() ?? null;
          c.stripes = raw === '' || raw?.toLowerCase() === 'none' ? '' : TeamPacks.colour(raw);
        }
        if (str(e.code)?.trim() && !c.code) problems?.push('bad code for ' + id);
        const bad = (r: unknown, v: string | null | undefined) => !!str(r)?.trim() && !v;
        if (bad(e.kit, c.kit) || bad(e.trim, c.trim) || bad(e.shorts, c.shorts) || bad(e.keeper, c.keeper)
          || (e.stripes !== undefined && c.stripes === null)) problems?.push('bad colour for ' + id);
        clean.clubs.push(c);
      }
    }
    if (Array.isArray(pack.playerNames)) {
      const seen = new Set<string>();
      for (const n of pack.playerNames) {
        if (clean.playerNames.length >= TeamPacks.maxNames) break;
        const name = TeamPacks.name(str(n));
        if (name && !seen.has(name)) { seen.add(name); clean.playerNames.push(name); }
      }
    }
    if (Array.isArray(pack.squad)) {
      for (const item of pack.squad) {
        if (clean.squad.length >= TeamPacks.maxSquadEntries) break;
        const s = (item && typeof item === 'object' ? item : {}) as Record<string, unknown>;
        const name = TeamPacks.name(str(s.name));
        const pos = TeamPacks.positionIndex(str(s.position));
        if (!name || pos < 0) { problems?.push('bad squad player ' + (str(s.name) ?? '')); continue; }
        const overall = typeof s.overall === 'number' && s.overall > 0 ? Math.max(45, Math.min(95, Math.round(s.overall))) : 70;
        const age = typeof s.age === 'number' && s.age > 0 ? Math.max(17, Math.min(38, Math.round(s.age))) : 25;
        clean.squad.push({ name, position: POSITIONS[pos], overall, age });
      }
    }
    return clean;
  },

  /** A trimmed, single-line name of at most 24 characters, or null. */
  name(raw: string | null | undefined): string | null {
    if (raw == null) return null;
    // eslint-disable-next-line no-control-regex
    let s = raw.replace(/[\u0000-\u001f\u007f-\u009f]/g, '').trim();
    if (s.length > TeamPacks.maxNameLength) s = s.slice(0, TeamPacks.maxNameLength).trimEnd();
    return s.length === 0 ? null : s;
  },

  /** 2 to 4 letters or digits, in capitals, or null. */
  code(raw: string | null | undefined): string | null {
    if (raw == null) return null;
    const s = raw.trim().toUpperCase();
    return /^[A-Z0-9]{2,4}$/.test(s) ? s : null;
  },

  /** A colour as #RRGGBB in capitals, or null. Accepts it without the #. */
  colour(raw: string | null | undefined): string | null {
    if (raw == null) return null;
    let s = raw.trim().toUpperCase();
    if (s.startsWith('#')) s = s.slice(1);
    return /^[0-9A-F]{6}$/.test(s) ? '#' + s : null;
  },

  /** 0-3 for GK, DEF, MID, FWD (a few spellings), or -1. */
  positionIndex(raw: string | null | undefined): number {
    switch (raw?.trim().toUpperCase()) {
      case 'GK': case 'G': case 'KEEPER': case 'GOALKEEPER': return 0;
      case 'DEF': case 'D': case 'DF': case 'DEFENDER': return 1;
      case 'MID': case 'M': case 'MF': case 'MIDFIELDER': return 2;
      case 'FWD': case 'F': case 'FW': case 'ST': case 'FORWARD': case 'STRIKER': return 3;
      default: return -1;
    }
  },

  /** Puts every club back to its built-in values, then lays each pack over them in order (later packs win). */
  apply(...layers: (unknown | null | undefined)[]) {
    for (const c of Clubs.league) Object.assign(c, defaults.get(c.id));
    TeamPacks.namePool = null;
    TeamPacks.squad = null;
    TeamPacks.title = null;
    for (const raw of layers) {
      if (!raw) continue;
      const pack = TeamPacks.clean(raw);
      for (const e of pack.clubs) {
        const c = Clubs.byId(e.id)!;
        if (e.name) c.name = e.name;
        if (e.code) c.short = e.code;
        if (e.kit) c.kit = e.kit;
        if (e.trim) c.trim = e.trim;
        if (e.shorts) c.shorts = e.shorts;
        if (e.keeper) c.keeperKit = e.keeper;
        if (typeof e.stripes === 'string') c.stripes = e.stripes;
        if (e.rating && e.rating > 0) c.rating = e.rating;
      }
      if (pack.playerNames.length) TeamPacks.namePool = pack.playerNames;
      if (pack.squad.length) TeamPacks.squad = pack.squad;
      if (pack.title) TeamPacks.title = pack.title;
    }
  },

  reset() { TeamPacks.apply(); },

  /** The built-in values of a club, or null for an unknown id. */
  defaultOf(id: string): Club | null { return defaults.get(id) ?? null; },

  /** The clubs as they are now, plus the active name pool and squad, as one team file. */
  exportPack(): TeamPack {
    const pack = emptyPack();
    pack.title = TeamPacks.title;
    for (const c of Clubs.league)
      pack.clubs.push({ id: c.id, name: c.name, code: c.short, kit: c.kit, trim: c.trim, shorts: c.shorts, stripes: c.stripes, keeper: c.keeperKit, rating: Math.round(c.rating * 100) / 100 });
    if (TeamPacks.namePool) pack.playerNames.push(...TeamPacks.namePool);
    if (TeamPacks.squad) pack.squad.push(...TeamPacks.squad);
    return pack;
  },

  /** The active file's squad, if it can fill a 4-4-2 and has 14 to 18 players; otherwise null. */
  usableSquad(): { pos: number; name: string; overall: number; age: number }[] | null {
    const squad = TeamPacks.squad;
    if (!squad || squad.length < 14 || squad.length > 18) return null;
    const counts = [0, 0, 0, 0];
    const list: { pos: number; name: string; overall: number; age: number }[] = [];
    for (const s of squad) {
      const pos = TeamPacks.positionIndex(s.position);
      if (pos < 0) return null;
      counts[pos]++;
      list.push({ pos, name: s.name, overall: s.overall, age: s.age });
    }
    const needed = [1, 4, 4, 2];
    return counts.every((n, i) => n >= needed[i]) ? list : null;
  },
};
