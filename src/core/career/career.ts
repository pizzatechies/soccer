import { Rng } from '../rng';
import { Club, Clubs } from '../match/club';
import { MatchSim } from '../match/sim';
import { TeamPacks } from './teampack';

// ------------------------------------------------------------------ saved data
export interface FixtureData { round: number; home: string; away: string; played: boolean; homeGoals: number; awayGoals: number }
export interface DivisionData { clubs: string[]; fixtures: FixtureData[] }
export interface SeasonRecord {
  season: number; division: number; position: number; points: number;
  won: number; drawn: number; lost: number; goalsFor: number; goalsAgainst: number;
}
/** position: 0 GK, 1 DEF, 2 MID, 3 FWD. */
export interface PlayerData { id: number; name: string; position: number; overall: number; age: number; club: string }
export interface CareerData {
  season: number;
  round: number;
  userDivision: number;
  seed: number;
  divisions: DivisionData[];
  history: SeasonRecord[];
  titles: number;
  promotions: number;
  squad: PlayerData[];
  starters: number[];
  market: PlayerData[];
  marketStamp: number;
  nextPlayerId: number;
}

export const involves = (f: FixtureData, id: string) => f.home === id || f.away === id;
export const opponentOf = (f: FixtureData, id: string) => (f.home === id ? f.away : f.away === id ? f.home : null);

// ------------------------------------------------------------------ results
export interface Standing { id: string; played: number; won: number; drawn: number; lost: number; goalsFor: number; goalsAgainst: number }
export const goalDifference = (s: Standing) => s.goalsFor - s.goalsAgainst;
export const points = (s: Standing) => s.won * 3 + s.drawn;

export interface SimJob { fixture: FixtureData; home: Club; away: Club; seed: number; homeSkills: number[] | null; awaySkills: number[] | null }
export interface RoundReport { round: number; results: FixtureData[]; positionsBefore: Map<string, number>; seasonOver: boolean }
export interface SeasonSummary {
  season: number; division: number; position: number; champions: boolean; promoted: boolean; relegated: boolean;
  coins: number; finalTable: Standing[]; up: string[]; down: string[];
}

export type RenameResult = 'ok' | 'notFound' | 'noName' | 'nameTaken';
export type TransferResult = 'ok' | 'notFound' | 'noMoney' | 'squadFull' | 'tooFewPlayers' | 'needPosition';

const u32 = (n: number) => n >>> 0;
const clampI = (v: number, lo: number, hi: number) => (v < lo ? lo : v > hi ? hi : v);

function seedFor(c: CareerData, salt: number): number {
  const s = u32(Math.imul(c.seed, 2654435761) + Math.imul(c.season, 40503) + Math.imul(salt, 9176) + Math.imul(c.round, 131));
  return s === 0 ? 1 : s;
}

/** Plays a whole AI match between two clubs (both sides simulated). */
export function playSimMatch(home: Club, away: Club, seed: number, homeSkills?: number[] | null, awaySkills?: number[] | null) {
  const sim = new MatchSim({ home, away, userControlled: false, holdPauses: false, swipeSetPieces: false, homeSkills, awaySkills }, seed || 1);
  for (let i = 0; i < 60 * 60 * 12 && sim.phase !== 'fullTime'; i++) sim.step();
  return { homeGoals: sim.score[0], awayGoals: sim.score[1] };
}

// ================================================================== transfers
const initials = ['A.', 'B.', 'C.', 'D.', 'E.', 'F.', 'G.', 'H.', 'I.', 'J.', 'K.', 'L.', 'M.', 'N.', 'O.', 'P.', 'R.', 'S.', 'T.', 'V.', 'Y.', 'Z.'];
const front = ['Mar', 'Kel', 'Dor', 'Bran', 'Ash', 'Tor', 'Vel', 'Hal', 'Rad', 'Sel', 'Fen', 'Gar', 'Lin', 'Mor', 'Cal', 'Den', 'Ost', 'Pel', 'Ren', 'Sut', 'Ober', 'Quin', 'Wes', 'Ibar', 'Nok', 'Tam', 'Zor', 'Eld'];
const back = ['wick', 'ford', 'ani', 'ez', 'ov', 'sen', 'ley', 'ini', 'oya', 'aro', 'ell', 'inho', 'ski', 'ard', 'ton', 'ic', 'berg', 'ado', 'ek', 'ura', 'and', 'ois'];

export const Transfers = {
  maxSquad: 18,
  minSquad: 14,
  marketSize: 12,
  refreshEvery: 3,
  sellShare: 0.7,
  /** A 4-4-2: GK, DEF, MID, FWD. */
  needed: [1, 4, 4, 2],

  engineSkill: (overall: number) => 0.5 + (overall - 50) / 90,
  value(p: PlayerData) {
    let v = 150 * Math.pow(1.1, p.overall - 60);
    if (p.age < 24) v *= 1.25;
    else if (p.age > 30) v *= 0.7;
    return Math.max(20, Math.round(v / 10) * 10);
  },
  sellPrice: (p: PlayerData) => Math.max(10, Math.round((Transfers.value(p) * Transfers.sellShare) / 10) * 10),

  make(c: CareerData, rng: Rng, pos: number, overall: number, age: number, club: string): PlayerData {
    return { id: c.nextPlayerId++, name: Transfers.newName(c, rng), position: pos, overall: clampI(overall, 45, 95), age: clampI(age, 17, 38), club };
  },

  newName(c: CareerData, rng: Rng): string {
    const pool = TeamPacks.namePool;
    if (pool && pool.length > 0) {
      let pick = pool[0];
      for (let tries = 0; tries < 8; tries++) {
        pick = pool[rng.int(0, pool.length)];
        if (!Transfers.inUse(c, pick)) break;
      }
      return pick;
    }
    return `${initials[rng.int(0, initials.length)]} ${front[rng.int(0, front.length)]}${back[rng.int(0, back.length)]}`;
  },

  inUse: (c: CareerData, name: string) => c.squad.some((p) => p.name === name) || c.market.some((p) => p.name === name),

  /** Gives a player in your squad or on the market a new name, cleaned up as in a team file. Two players can't share one; capitals don't count. */
  rename(c: CareerData, id: number, raw: string): RenameResult {
    const all = [...c.squad, ...c.market];
    const p = all.find((x) => x.id === id);
    if (!p) return 'notFound';
    const name = TeamPacks.name(raw);
    if (!name) return 'noName';
    const same = (s: string) => s.replace(/[A-Z]/g, (l) => l.toLowerCase());
    if (all.some((x) => x !== p && same(x.name) === same(name))) return 'nameTaken';
    p.name = name;
    return 'ok';
  },

  newSquad(c: CareerData, rng: Rng) {
    c.squad = [];
    const fromFile = TeamPacks.usableSquad();
    if (fromFile) {
      for (const s of fromFile) {
        const p = Transfers.make(c, rng, s.pos, s.overall, s.age, CareerRules.userId());
        p.name = s.name;
        c.squad.push(p);
      }
      Transfers.pickBestXI(c);
      return;
    }
    const counts = [2, 5, 5, 4];
    for (let pos = 0; pos < 4; pos++)
      for (let i = 0; i < counts[pos]; i++) {
        const starter = i < Transfers.needed[pos];
        const overall = starter ? rng.int(72, 81) : rng.int(62, 71);
        c.squad.push(Transfers.make(c, rng, pos, overall, rng.int(19, 33), CareerRules.userId()));
      }
    Transfers.pickBestXI(c);
  },

  pickBestXI(c: CareerData) {
    c.starters = [];
    for (let pos = 0; pos < 4; pos++) {
      const group = Transfers.byPosition(c.squad, pos);
      for (let i = 0; i < Transfers.needed[pos] && i < group.length; i++) c.starters.push(group[i].id);
    }
  },

  byPosition: (players: PlayerData[], pos: number) =>
    players.filter((p) => p.position === pos).sort((a, b) => (b.overall !== a.overall ? b.overall - a.overall : a.id - b.id)),

  find: (list: PlayerData[] | null | undefined, id: number) => list?.find((p) => p.id === id) ?? null,
  isStarter: (c: CareerData, id: number) => c.starters.includes(id),

  lineupValid(c: CareerData) {
    if (c.starters.length !== 11) return false;
    const counts = [0, 0, 0, 0];
    const seen = new Set<number>();
    for (const id of c.starters) {
      const p = Transfers.find(c.squad, id);
      if (!p || seen.has(id)) return false;
      seen.add(id);
      counts[p.position]++;
    }
    return counts.every((n, i) => n === Transfers.needed[i]);
  },

  /** The starting eleven in formation-slot order (keeper, defenders, midfielders, forwards; best first). */
  lineup(c: CareerData): (PlayerData | null)[] {
    if (!Transfers.lineupValid(c)) Transfers.pickBestXI(c);
    const slots: (PlayerData | null)[] = [];
    for (let pos = 0; pos < 4; pos++) {
      const group = c.starters.map((id) => Transfers.find(c.squad, id)).filter((p): p is PlayerData => !!p && p.position === pos);
      group.sort((a, b) => b.overall - a.overall);
      for (const p of group) if (slots.length < 11) slots.push(p);
    }
    while (slots.length < 11) slots.push(null);
    return slots;
  },

  skills: (c: CareerData) => Transfers.lineup(c).map((p) => (p ? Transfers.engineSkill(p.overall) : 0.6)),

  teamOverall(c: CareerData) {
    const xi = Transfers.lineup(c).filter((p): p is PlayerData => !!p);
    return xi.length === 0 ? 0 : Math.round(xi.reduce((s, p) => s + p.overall, 0) / xi.length);
  },

  start(c: CareerData, benchId: number): boolean {
    if (!Transfers.lineupValid(c)) Transfers.pickBestXI(c);
    const p = Transfers.find(c.squad, benchId);
    if (!p || Transfers.isStarter(c, benchId)) return false;
    let weakest: PlayerData | null = null;
    for (const id of c.starters) {
      const s = Transfers.find(c.squad, id);
      if (s && s.position === p.position && (!weakest || s.overall < weakest.overall)) weakest = s;
    }
    if (!weakest) return false;
    c.starters[c.starters.indexOf(weakest.id)] = benchId;
    return true;
  },

  /** Buys from the market; returns the result and the coins left. */
  buy(c: CareerData, id: number, coins: number): { result: TransferResult; coins: number } {
    const p = Transfers.find(c.market, id);
    if (!p) return { result: 'notFound', coins };
    if (c.squad.length >= Transfers.maxSquad) return { result: 'squadFull', coins };
    const price = Transfers.value(p);
    if (coins < price) return { result: 'noMoney', coins };
    coins -= price;
    c.market.splice(c.market.indexOf(p), 1);
    p.club = CareerRules.userId();
    c.squad.push(p);
    // A signing better than a starter in his position walks straight into the team.
    if (!Transfers.lineupValid(c)) Transfers.pickBestXI(c);
    else {
      for (const sid of c.starters) {
        const s = Transfers.find(c.squad, sid);
        if (s && s.position === p.position && s.overall < p.overall) { Transfers.start(c, p.id); break; }
      }
    }
    return { result: 'ok', coins };
  },

  canSell(c: CareerData, id: number): TransferResult {
    const p = Transfers.find(c.squad, id);
    if (!p) return 'notFound';
    if (c.squad.length <= Transfers.minSquad) return 'tooFewPlayers';
    if (Transfers.byPosition(c.squad, p.position).length <= Transfers.needed[p.position]) return 'needPosition';
    return 'ok';
  },

  sell(c: CareerData, id: number, coins: number): { result: TransferResult; coins: number } {
    const why = Transfers.canSell(c, id);
    if (why !== 'ok') return { result: why, coins };
    const p = Transfers.find(c.squad, id)!;
    coins += Transfers.sellPrice(p);
    c.squad.splice(c.squad.indexOf(p), 1);
    if (Transfers.isStarter(c, id)) {
      const index = c.starters.indexOf(id);
      const sub = Transfers.byPosition(c.squad, p.position).find((q) => !Transfers.isStarter(c, q.id));
      if (sub) c.starters[index] = sub.id;
      else Transfers.pickBestXI(c);
    }
    return { result: 'ok', coins };
  },

  stamp: (c: CareerData) => c.season * 100 + Math.floor(c.round / Transfers.refreshEvery),

  ensureMarket(c: CareerData): boolean {
    if (c.market.length > 0 && c.marketStamp === Transfers.stamp(c)) return false;
    Transfers.refreshMarket(c, new Rng(u32(Math.imul(Transfers.stamp(c), 2246822519) + c.seed)));
    return true;
  },

  refreshMarket(c: CareerData, rng: Rng) {
    c.market = [];
    c.marketStamp = Transfers.stamp(c);
    const mix = [0, 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3];
    const top = c.userDivision === 0;
    const others = c.divisions.flatMap((d) => d.clubs).filter((id) => id !== CareerRules.userId());
    for (let i = 0; i < Transfers.marketSize; i++) {
      // Mostly squad players, with a few stars that need saving up for.
      const roll = rng.nextFloat();
      const overall = roll < 0.55 ? rng.int(top ? 66 : 60, top ? 78 : 74)
        : roll < 0.88 ? rng.int(top ? 76 : 72, top ? 86 : 82)
          : rng.int(top ? 85 : 80, top ? 93 : 88);
      const age = roll < 0.3 ? rng.int(17, 23) : rng.int(21, 35);
      const club = others[rng.int(0, others.length)];
      c.market.push(Transfers.make(c, rng, mix[i], overall, age, club));
    }
  },

  ageSquad(c: CareerData, rng: Rng) {
    for (const p of c.squad) {
      p.age++;
      const change = p.age < 24 ? rng.int(1, 4) : p.age <= 30 ? rng.int(-1, 2) : -rng.int(1, 4);
      p.overall = clampI(p.overall + change, 45, 95);
    }
    if (!Transfers.lineupValid(c)) Transfers.pickBestXI(c);
  },

  repair(c: CareerData) {
    if (!(c.nextPlayerId >= 1)) c.nextPlayerId = 1;
    c.squad = Array.isArray(c.squad) ? c.squad.filter((p) => p && typeof p === 'object') : [];
    c.market = Array.isArray(c.market) ? c.market.filter((p) => p && typeof p === 'object') : [];
    c.starters = Array.isArray(c.starters) ? c.starters.filter((n) => typeof n === 'number') : [];
    const counts = [0, 0, 0, 0];
    for (const p of c.squad) if (p.position >= 0 && p.position < 4) counts[p.position]++;
    if (c.squad.length < Transfers.minSquad || counts.some((n, i) => n < Transfers.needed[i])) {
      Transfers.newSquad(c, new Rng(u32(Math.imul(c.seed, 7919) + 17)));
      c.market = [];
    }
    const ids = new Set<number>();
    for (const p of c.squad) {
      if (!(p.id > 0) || ids.has(p.id)) p.id = c.nextPlayerId++;
      ids.add(p.id);
      p.overall = clampI(Math.round(Number(p.overall) || 70), 45, 95);
      p.age = clampI(Math.round(Number(p.age) || 25), 17, 38);
      p.position = clampI(Math.round(Number(p.position) || 0), 0, 3);
      if (typeof p.name !== 'string' || !p.name) p.name = 'Player ' + p.id;
      if (p.id >= c.nextPlayerId) c.nextPlayerId = p.id + 1;
    }
    for (const p of c.market) if (p.id >= c.nextPlayerId) c.nextPlayerId = p.id + 1;
    c.market = c.market.filter((p) => !ids.has(p.id));
    if (!Transfers.lineupValid(c)) Transfers.pickBestXI(c);
    Transfers.ensureMarket(c);
  },
};

// ================================================================== the league
export const CareerRules = {
  rounds: 2 * (Clubs.divisionSize - 1),
  promotionPlaces: 2,
  positionCoins: [400, 250, 180, 140, 110, 90, 70, 50],
  topDivisionBonus: 1.5,
  userId: () => Clubs.home.id,
  divisionName: (division: number) => (division === 0 ? 'DIVISION ONE' : 'DIVISION TWO'),

  create(seed: number): CareerData {
    const c: CareerData = {
      season: 1, round: 0, userDivision: 1, seed: seed >>> 0 || 1, divisions: [], history: [], titles: 0, promotions: 0,
      squad: [], starters: [], market: [], marketStamp: 0, nextPlayerId: 1,
    };
    for (let d = 0; d < 2; d++) {
      const clubs = Clubs.startingDivision(d);
      c.divisions.push({ clubs, fixtures: CareerRules.schedule(clubs, new Rng(seedFor(c, d))) });
    }
    Transfers.newSquad(c, new Rng(seedFor(c, 3)));
    Transfers.ensureMarket(c);
    return c;
  },

  /** A double round robin by the circle method, in a shuffled order. */
  schedule(clubs: string[], rng: Rng): FixtureData[] {
    const n = clubs.length;
    if (n < 2 || n % 2 !== 0) throw new Error('A division needs an even number of clubs.');
    const order = [...clubs];
    for (let i = order.length - 1; i > 0; i--) {
      const j = rng.int(0, i + 1);
      [order[i], order[j]] = [order[j], order[i]];
    }
    const first: FixtureData[] = [];
    const half = n - 1;
    for (let r = 0; r < half; r++) {
      for (let i = 0; i < n / 2; i++) {
        const a = order[i], b = order[n - 1 - i];
        const swap = i === 0 ? r % 2 === 1 : i % 2 === 1;
        first.push({ round: r, home: swap ? b : a, away: swap ? a : b, played: false, homeGoals: 0, awayGoals: 0 });
      }
      order.splice(1, 0, order.pop()!);
    }
    return [...first, ...first.map((f) => ({ round: f.round + half, home: f.away, away: f.home, played: false, homeGoals: 0, awayGoals: 0 }))];
  },

  table(div: DivisionData): Standing[] {
    const rows = new Map<string, Standing>();
    for (const id of div.clubs) rows.set(id, { id, played: 0, won: 0, drawn: 0, lost: 0, goalsFor: 0, goalsAgainst: 0 });
    for (const f of div.fixtures) {
      const h = rows.get(f.home), a = rows.get(f.away);
      if (!f.played || !h || !a) continue;
      h.played++; a.played++;
      h.goalsFor += f.homeGoals; h.goalsAgainst += f.awayGoals;
      a.goalsFor += f.awayGoals; a.goalsAgainst += f.homeGoals;
      if (f.homeGoals > f.awayGoals) { h.won++; a.lost++; }
      else if (f.homeGoals < f.awayGoals) { a.won++; h.lost++; }
      else { h.drawn++; a.drawn++; }
    }
    return [...rows.values()].sort((x, y) =>
      points(y) - points(x) || goalDifference(y) - goalDifference(x) || y.goalsFor - x.goalsFor || (x.id < y.id ? -1 : x.id > y.id ? 1 : 0));
  },

  positionOf(div: DivisionData, id: string) { return CareerRules.table(div).findIndex((s) => s.id === id) + 1; },
  seasonOver: (c: CareerData) => c.round >= CareerRules.rounds,
  userDivision: (c: CareerData) => c.divisions[c.userDivision],

  userFixture(c: CareerData): FixtureData | null {
    if (CareerRules.seasonOver(c)) return null;
    return CareerRules.userDivision(c).fixtures.find((f) => f.round === c.round && involves(f, CareerRules.userId())) ?? null;
  },

  roundFixtures: (div: DivisionData, round: number) => div.fixtures.filter((f) => f.round === round),

  planRound(c: CareerData, includeUser: boolean): SimJob[] {
    const jobs: SimJob[] = [];
    if (CareerRules.seasonOver(c)) return jobs;
    const user = CareerRules.userId();
    let k = 0;
    for (const f of CareerRules.roundFixtures(CareerRules.userDivision(c), c.round)) {
      k++;
      if (f.played || (!includeUser && involves(f, user))) continue;
      jobs.push({
        fixture: f, home: Clubs.byId(f.home)!, away: Clubs.byId(f.away)!, seed: seedFor(c, 100 + k),
        homeSkills: f.home === user ? Transfers.skills(c) : null,
        awaySkills: f.away === user ? Transfers.skills(c) : null,
      });
    }
    return jobs;
  },

  recordUser(c: CareerData, goalsFor: number, goalsAgainst: number) {
    const f = CareerRules.userFixture(c);
    if (!f || f.played) return;
    const home = f.home === CareerRules.userId();
    CareerRules.record(f, home ? goalsFor : goalsAgainst, home ? goalsAgainst : goalsFor);
  },

  record(f: FixtureData, homeGoals: number, awayGoals: number) {
    f.played = true;
    f.homeGoals = Math.max(0, homeGoals);
    f.awayGoals = Math.max(0, awayGoals);
  },

  finishRound(c: CareerData, positionsBefore?: Map<string, number>): RoundReport {
    const report: RoundReport = { round: c.round, results: [], positionsBefore: positionsBefore ?? new Map(), seasonOver: false };
    if (CareerRules.seasonOver(c)) { report.seasonOver = true; return report; }
    const rng = new Rng(seedFor(c, 7));
    c.divisions.forEach((div, d) => {
      for (const f of CareerRules.roundFixtures(div, c.round)) {
        if (!f.played) {
          const r = CareerRules.quickResult(Clubs.byId(f.home), Clubs.byId(f.away), rng);
          CareerRules.record(f, r.homeGoals, r.awayGoals);
        }
        if (d === c.userDivision) report.results.push(f);
      }
    });
    c.round++;
    report.seasonOver = CareerRules.seasonOver(c);
    return report;
  },

  positions(c: CareerData): Map<string, number> {
    return new Map(CareerRules.table(CareerRules.userDivision(c)).map((s, i) => [s.id, i + 1]));
  },

  quickResult(home: Club | null, away: Club | null, rng: Rng) {
    const rh = home?.rating ?? 0.75, ra = away?.rating ?? 0.75;
    const lambda = (att: number, def: number) => Math.max(0.15, Math.min(3.5, 0.72 * Math.exp(2.4 * (att - def))));
    const poisson = (l: number) => {
      const limit = Math.exp(-l);
      let p = 1, k = 0;
      do { k++; p *= rng.nextFloat(); } while (p > limit && k < 12);
      return k - 1;
    };
    return { homeGoals: poisson(lambda(rh, ra) + 0.08), awayGoals: poisson(lambda(ra, rh)) };
  },

  seasonCoins(position: number, division: number) {
    if (position < 1 || position > CareerRules.positionCoins.length) return 0;
    return Math.round(CareerRules.positionCoins[position - 1] * (division === 0 ? CareerRules.topDivisionBonus : 1));
  },

  endSeason(c: CareerData): SeasonSummary | null {
    if (!CareerRules.seasonOver(c)) return null;
    const user = CareerRules.userId();
    const top = CareerRules.table(c.divisions[0]);
    const bottom = CareerRules.table(c.divisions[1]);
    const mine = c.userDivision === 0 ? top : bottom;
    const idx = mine.findIndex((s) => s.id === user);
    const pos = idx + 1;
    const me = idx >= 0 ? mine[idx] : null;
    const s: SeasonSummary = {
      season: c.season, division: c.userDivision, position: pos, finalTable: mine,
      champions: pos === 1,
      promoted: c.userDivision === 1 && pos >= 1 && pos <= CareerRules.promotionPlaces,
      relegated: c.userDivision === 0 && pos > Clubs.divisionSize - CareerRules.promotionPlaces,
      coins: CareerRules.seasonCoins(pos, c.userDivision), up: [], down: [],
    };
    if (me) {
      c.history.push({
        season: c.season, division: c.userDivision, position: pos, points: points(me),
        won: me.won, drawn: me.drawn, lost: me.lost, goalsFor: me.goalsFor, goalsAgainst: me.goalsAgainst,
      });
    }
    if (s.champions && c.userDivision === 0) c.titles++;
    if (s.promoted) c.promotions++;
    for (let i = 0; i < CareerRules.promotionPlaces; i++) {
      s.up.push(bottom[i].id);
      s.down.push(top[top.length - 1 - i].id);
    }
    const newTop = [...top.filter((st) => !s.down.includes(st.id)).map((st) => st.id), ...s.up];
    const newBottom = [...s.down, ...bottom.filter((st) => !s.up.includes(st.id)).map((st) => st.id)];
    c.season++;
    c.round = 0;
    c.divisions = [{ clubs: newTop, fixtures: [] }, { clubs: newBottom, fixtures: [] }];
    for (let d = 0; d < 2; d++) c.divisions[d].fixtures = CareerRules.schedule(c.divisions[d].clubs, new Rng(seedFor(c, d)));
    c.userDivision = newTop.includes(user) ? 0 : 1;
    Transfers.ageSquad(c, new Rng(seedFor(c, 5)));
    Transfers.ensureMarket(c);
    return s;
  },

  isValid(c: CareerData | null | undefined): boolean {
    if (!c || !Array.isArray(c.divisions) || c.divisions.length !== 2) return false;
    if (!(c.season >= 1) || !(c.round >= 0) || c.round > CareerRules.rounds || (c.userDivision !== 0 && c.userDivision !== 1)) return false;
    const seen = new Set<string>();
    for (const div of c.divisions) {
      if (!div || !Array.isArray(div.clubs) || !Array.isArray(div.fixtures)) return false;
      if (div.clubs.length !== Clubs.divisionSize) return false;
      for (const id of div.clubs) {
        if (!Clubs.byId(id) || seen.has(id)) return false;
        seen.add(id);
      }
      if (div.fixtures.length !== (CareerRules.rounds * Clubs.divisionSize) / 2) return false;
      for (const f of div.fixtures) {
        if (!f || !(f.round >= 0) || f.round >= CareerRules.rounds) return false;
        if (!div.clubs.includes(f.home) || !div.clubs.includes(f.away) || f.home === f.away) return false;
        if (!(f.homeGoals >= 0) || !(f.awayGoals >= 0)) return false;
      }
    }
    return c.divisions[c.userDivision].clubs.includes(CareerRules.userId());
  },

  /** A loaded career made safe to use, or null if it can't be. */
  repair(raw: unknown): CareerData | null {
    if (!raw || typeof raw !== 'object') return null;
    const c = raw as CareerData;
    if (!Array.isArray(c.history)) c.history = [];
    c.titles = Math.max(0, Number(c.titles) || 0);
    c.promotions = Math.max(0, Number(c.promotions) || 0);
    c.seed = (Number(c.seed) >>> 0) || 1;
    if (!CareerRules.isValid(c)) return null;
    Transfers.repair(c);
    return c;
  },
};
