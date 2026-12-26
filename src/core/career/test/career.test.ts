import { afterEach, describe, expect, it } from 'vitest';
import { Rng } from '../../rng';
import { Clubs } from '../../match/club';
import { sanitize } from '../../save';
import { CareerRules, DivisionData, FixtureData, Transfers, PlayerData, playSimMatch } from '../career';
import { TeamPacks } from '../teampack';

const fx = (home: string, away: string, played: boolean, homeGoals = 0, awayGoals = 0): FixtureData =>
  ({ round: 0, home, away, played, homeGoals, awayGoals });
const count = (c: { squad: PlayerData[] }, pos: number) => c.squad.filter((p) => p.position === pos).length;
const pdata = (overall: number, age: number): PlayerData => ({ id: 0, name: '', position: 0, overall, age, club: '' });
const playSeason = (c: ReturnType<typeof CareerRules.create>, gf: number, ga: number) => {
  for (let r = 0; r < CareerRules.rounds; r++) { CareerRules.recordUser(c, gf, ga); CareerRules.finishRound(c); }
};

describe('Career', () => {
  it('has sixteen unique clubs and only you wear blue', () => {
    for (const c of Clubs.league) {
      expect(Clubs.byId(c.id)).toBe(c);
      if (c === Clubs.home) continue;
      const r = parseInt(c.kit.slice(1, 3), 16), g = parseInt(c.kit.slice(3, 5), 16), b = parseInt(c.kit.slice(5, 7), 16);
      expect(b > r + 40 && b > g + 40).toBe(false);
    }
    expect(Clubs.startingDivision(1)).toContain('HBC');
  });

  it('schedules a double round robin', () => {
    const clubs = Clubs.startingDivision(1);
    const f = CareerRules.schedule(clubs, new Rng(5));
    expect(f.length).toBe(56);
    for (let r = 0; r < CareerRules.rounds; r++)
      expect(f.filter((x) => x.round === r).flatMap((x) => [x.home, x.away]).sort()).toEqual([...clubs].sort());
    for (const a of clubs) for (const b of clubs) if (a !== b) expect(f.filter((x) => x.home === a && x.away === b).length).toBe(1);
    for (const a of clubs) expect(f.filter((x) => x.home === a).length).toBe(7);
  });

  it('sorts the table by points, goal difference, goals, then id', () => {
    const div: DivisionData = { clubs: ['AAA', 'BBB', 'CCC', 'DDD'], fixtures: [
      fx('AAA', 'BBB', true, 1, 0), fx('CCC', 'DDD', true, 3, 2), fx('BBB', 'DDD', true, 2, 2), fx('AAA', 'CCC', false)] };
    const t = CareerRules.table(div);
    expect(t.map((s) => s.id)).toEqual(['CCC', 'AAA', 'DDD', 'BBB']);
    expect(t[0].played).toBe(1);
    expect(CareerRules.table({ clubs: ['ZZZ', 'MMM', 'AAA'], fixtures: [] }).map((s) => s.id)).toEqual(['AAA', 'MMM', 'ZZZ']);
  });

  it('writes your result from your side, once', () => {
    const c = CareerRules.create(3);
    const f = CareerRules.userFixture(c)!;
    CareerRules.recordUser(c, 2, 1);
    const home = f.home === 'HBC';
    expect(home ? f.homeGoals : f.awayGoals).toBe(2);
    expect(home ? f.awayGoals : f.homeGoals).toBe(1);
    CareerRules.recordUser(c, 0, 3);
    expect(home ? f.homeGoals : f.awayGoals).toBe(2);
  });

  it('finishes a round', () => {
    const c = CareerRules.create(9);
    const jobs = CareerRules.planRound(c, false);
    expect(jobs.length).toBe(3);
    expect(CareerRules.planRound(c, true).length).toBe(4);
    CareerRules.recordUser(c, 1, 1);
    const r = CareerRules.finishRound(c, CareerRules.positions(c));
    expect(r.results.length).toBe(4);
    expect(c.round).toBe(1);
    for (const d of c.divisions) expect(CareerRules.roundFixtures(d, 0).every((f) => f.played)).toBe(true);
  });

  it('promotes a winning side and relegates a losing one', () => {
    const c = CareerRules.create(11);
    playSeason(c, 3, 0);
    expect(CareerRules.userFixture(c)).toBeNull();
    const oldTop = [...c.divisions[0].clubs];
    const s = CareerRules.endSeason(c)!;
    expect(s.position).toBe(1);
    expect(s.champions && s.promoted).toBe(true);
    expect(s.coins).toBe(400);
    expect([c.userDivision, c.season, c.round, c.promotions]).toEqual([0, 2, 0, 1]);
    expect(c.history[0].points).toBe(42);
    expect(s.down.every((id) => oldTop.includes(id))).toBe(true);
    expect(CareerRules.isValid(c)).toBe(true);
    expect(CareerRules.endSeason(c)).toBeNull();
    playSeason(c, 0, 5);
    const s2 = CareerRules.endSeason(c)!;
    expect(s2.position).toBe(8);
    expect(s2.relegated).toBe(true);
    expect(s2.coins).toBe(75);
    expect(c.userDivision).toBe(1);
  });

  it('makes quick results favour the stronger side', () => {
    const rng = new Rng(21);
    let strongWins = 0, weakWins = 0, goals = 0;
    for (let i = 0; i < 2000; i++) {
      const a = CareerRules.quickResult(Clubs.byId('OBS'), Clubs.byId('FRN'), rng);
      if (a.homeGoals > a.awayGoals) strongWins++;
      if (a.awayGoals > a.homeGoals) weakWins++;
      const e = CareerRules.quickResult(Clubs.byId('THW'), Clubs.byId('THW'), rng);
      goals += e.homeGoals + e.awayGoals;
    }
    expect(strongWins).toBeGreaterThan(weakWins * 3);
    expect(goals / 2000).toBeGreaterThan(1.2);
    expect(goals / 2000).toBeLessThan(2.2);
  });

  it('repairs broken saves to no career', () => {
    expect(CareerRules.repair({})).toBeNull();
    const c = CareerRules.create(4);
    c.divisions[1].clubs[0] = 'XXX';
    expect(CareerRules.repair(c)).toBeNull();
    const ok = CareerRules.create(4) as unknown as Record<string, unknown>;
    ok.history = null;
    expect(CareerRules.repair(ok)).toBe(ok);
    const bad = CareerRules.create(4);
    bad.round = 99;
    expect(CareerRules.isValid(bad)).toBe(false);
    expect(sanitize({ career: {} }).career).toBeNull();
    const round = JSON.parse(JSON.stringify(CareerRules.create(8)));
    expect(CareerRules.isValid(sanitize({ career: round }).career)).toBe(true);
  });

  it('plays a league game on the engine, the same for the same seed', () => {
    const a = playSimMatch(Clubs.byId('ASH')!, Clubs.byId('LNH')!, 77);
    const b = playSimMatch(Clubs.byId('ASH')!, Clubs.byId('LNH')!, 77);
    expect(a).toEqual(b);
    expect(a.homeGoals).toBeLessThanOrEqual(12);
  }, 30000);
});

describe('Transfers', () => {
  it('lets you rename your players and the ones on the market', () => {
    const c = CareerRules.create(5);
    const mine = c.squad[3], theirs = c.market[2];
    expect(Transfers.rename(c, mine.id, '  Captain\n Fantastic ')).toBe('ok');
    expect(mine.name).toBe('Captain Fantastic');
    expect(Transfers.rename(c, theirs.id, 'New Star')).toBe('ok');
    expect(Transfers.buy(c, theirs.id, 1e6).result).toBe('ok');
    expect(c.squad.find((p) => p.id === theirs.id)!.name).toBe('New Star');
  });

  it('refuses an empty name, a name in use and a player who is gone', () => {
    const c = CareerRules.create(5);
    const [a, b] = c.squad, before = a.name;
    for (const [raw, why] of [['   ', 'noName'], ['', 'noName'], [b.name, 'nameTaken'], [` ${b.name.toUpperCase()} `, 'nameTaken'], [c.market[0].name, 'nameTaken']])
      expect(Transfers.rename(c, a.id, raw)).toBe(why);
    expect(Transfers.rename(c, 99999, 'Nobody')).toBe('notFound');
    expect(a.name).toBe(before);
    expect(Transfers.rename(c, a.id, before.toUpperCase())).toBe('ok');
  });

  it('keeps a new name through saving and the next season, and at most 24 characters of it', () => {
    let c = CareerRules.create(5);
    const young = c.squad.reduce((x, y) => (x.age <= y.age ? x : y));
    expect(Transfers.rename(c, young.id, 'ABCDEFGHIJKLMNOPQRSTUVWXYZ')).toBe('ok');
    expect(young.name).toBe('ABCDEFGHIJKLMNOPQRSTUVWX');
    c = sanitize(JSON.parse(JSON.stringify({ career: c }))).career!;
    playSeason(c, 1, 0);
    CareerRules.endSeason(c);
    expect(c.squad.find((p) => p.id === young.id)!.name).toBe('ABCDEFGHIJKLMNOPQRSTUVWX');
  });

  it('starts with a 16-player squad and a valid eleven', () => {
    const c = CareerRules.create(5);
    expect(c.squad.length).toBe(16);
    expect(count(c, 0)).toBe(2);
    expect(Transfers.lineupValid(c)).toBe(true);
    const xi = Transfers.lineup(c);
    expect(xi.map((p) => p!.position)).toEqual([0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3]);
    expect(Transfers.teamOverall(c)).toBeGreaterThanOrEqual(72);
    expect(Transfers.teamOverall(c)).toBeLessThanOrEqual(80);
    expect(c.market.length).toBe(Transfers.marketSize);
    expect(new Set([...c.squad, ...c.market].map((p) => p.id)).size).toBe(28);
  });

  it('values players steeply by rating and favours youth', () => {
    expect(Transfers.value(pdata(60, 26))).toBe(150);
    expect(Transfers.value(pdata(90, 26))).toBeGreaterThanOrEqual(2500);
    expect(Transfers.value(pdata(90, 26))).toBeLessThanOrEqual(2700);
    expect(Transfers.value(pdata(75, 20))).toBeGreaterThan(Transfers.value(pdata(75, 33)));
    expect(Transfers.sellPrice(pdata(90, 26))).toBeLessThan(Transfers.value(pdata(90, 26)));
  });

  it('charges for a signing and starts a stronger one', () => {
    const c = CareerRules.create(6);
    const star = [...c.market].sort((a, b) => b.overall - a.overall)[0];
    star.overall = 94;
    const price = Transfers.value(star);
    expect(Transfers.buy(c, star.id, price - 1)).toEqual({ result: 'noMoney', coins: price - 1 });
    expect(Transfers.buy(c, star.id, price + 50)).toEqual({ result: 'ok', coins: 50 });
    expect(c.squad).toContain(star);
    expect(c.market).not.toContain(star);
    expect(Transfers.isStarter(c, star.id)).toBe(true);
    expect(Transfers.lineupValid(c)).toBe(true);
  });

  it('caps the squad at 18', () => {
    const c = CareerRules.create(7);
    let coins = 1_000_000, bought = 0;
    for (const p of [...c.market]) { const r = Transfers.buy(c, p.id, coins); coins = r.coins; if (r.result === 'ok') bought++; }
    expect(bought).toBe(2);
    expect(Transfers.buy(c, c.market[0].id, coins).result).toBe('squadFull');
  });

  it('keeps enough players for a 4-4-2 when selling', () => {
    const c = CareerRules.create(8);
    const keeper2 = Transfers.byPosition(c.squad, 0)[1];
    expect(Transfers.sell(c, keeper2.id, 0)).toEqual({ result: 'ok', coins: Transfers.sellPrice(keeper2) });
    expect(Transfers.sell(c, Transfers.byPosition(c.squad, 0)[0].id, 0).result).toBe('needPosition');
    expect(Transfers.sell(c, Transfers.byPosition(c.squad, 3)[2].id, 0).result).toBe('ok');
    expect(c.squad.length).toBe(14);
    expect(Transfers.sell(c, Transfers.byPosition(c.squad, 2)[4].id, 0).result).toBe('tooFewPlayers');
    expect(Transfers.lineupValid(c)).toBe(true);
  });

  it('brings in the best bench player when a starter is sold', () => {
    const c = CareerRules.create(9);
    const striker = Transfers.lineup(c)[9]!;
    const bench = Transfers.byPosition(c.squad, 3).find((p) => !Transfers.isStarter(c, p.id))!;
    expect(Transfers.sell(c, striker.id, 0).result).toBe('ok');
    expect(Transfers.isStarter(c, bench.id)).toBe(true);
  });

  it('swaps out the weakest starter in that position', () => {
    const c = CareerRules.create(10);
    const benchMid = Transfers.byPosition(c.squad, 2).at(-1)!;
    const weakest = Transfers.lineup(c).slice(5, 9).sort((a, b) => a!.overall - b!.overall)[0]!;
    expect(Transfers.start(c, benchMid.id)).toBe(true);
    expect(Transfers.isStarter(c, weakest.id)).toBe(false);
    expect(Transfers.start(c, benchMid.id)).toBe(false);
  });

  it('refreshes the market every three rounds', () => {
    const c = CareerRules.create(12);
    const first = c.market[0].id;
    for (let r = 0; r < 2; r++) { CareerRules.recordUser(c, 1, 0); CareerRules.finishRound(c); }
    expect(Transfers.ensureMarket(c)).toBe(false);
    CareerRules.recordUser(c, 1, 0);
    CareerRules.finishRound(c);
    expect(Transfers.ensureMarket(c)).toBe(true);
    expect(c.market[0].id).not.toBe(first);
  });

  it('ages players between seasons', () => {
    const c = CareerRules.create(14);
    Object.assign(c.squad[0], { age: 19, overall: 70 });
    Object.assign(c.squad[1], { age: 33, overall: 80 });
    playSeason(c, 2, 0);
    CareerRules.endSeason(c);
    expect(c.squad[0].age).toBe(20);
    expect(c.squad[0].overall).toBeGreaterThanOrEqual(71);
    expect(c.squad[0].overall).toBeLessThanOrEqual(73);
    expect(c.squad[1].overall).toBeGreaterThanOrEqual(77);
    expect(c.squad[1].overall).toBeLessThanOrEqual(79);
  });

  it('gives old careers a squad when loaded', () => {
    const c = CareerRules.create(15) as unknown as Record<string, unknown>;
    c.squad = null; c.starters = null; c.market = null;
    const r = CareerRules.repair(c)!;
    expect(r.squad.length).toBe(16);
    expect(Transfers.lineupValid(r)).toBe(true);
    expect(r.market.length).toBe(Transfers.marketSize);
  });

  it('lets better players win more on the engine', () => {
    const stars = new Array(11).fill(Transfers.engineSkill(92)), weak = new Array(11).fill(Transfers.engineSkill(58));
    let s = 0, w = 0;
    for (let seed = 1; seed <= 6; seed++) {
      const r = playSimMatch(Clubs.byId('THW')!, Clubs.byId('GRW')!, seed, stars, weak);
      s += r.homeGoals; w += r.awayGoals;
    }
    expect(s).toBeGreaterThan(w);
  }, 60000);
});

describe('Team packs', () => {
  afterEach(() => TeamPacks.reset());
  const one = (id: string, name: string, code?: string, kit?: string, rating = 0) => ({ clubs: [{ id, name, code, kit, rating }] });

  it('renames a club but keeps its id', () => {
    const red = Clubs.byId('RED')!;
    TeamPacks.apply(one('red', 'River Town', 'RVT', '00aa44', 0.9));
    expect([red.name, red.short, red.kit, red.rating, red.id]).toEqual(['River Town', 'RVT', '#00AA44', 0.9, 'RED']);
    expect(Clubs.byId('RVT')).toBeNull();
  });

  it('keeps built-in values for empty fields and resets', () => {
    const red = Clubs.byId('RED')!;
    const { kit, short, name } = red;
    TeamPacks.apply(one('RED', 'River Town'));
    expect(red.kit).toBe(kit);
    expect(red.short).toBe(short);
    TeamPacks.apply(one('RED', 'Downloaded', 'DLN'), one('RED', 'Mine'));
    expect([red.name, red.short]).toEqual(['Mine', 'DLN']);
    TeamPacks.reset();
    expect(red.name).toBe(name);
  });

  it('drops bad entries', () => {
    const problems: string[] = [];
    const p = TeamPacks.clean({
      clubs: [{ id: 'NOPE', name: 'x' }, { id: 'RED', kit: 'zzzzzz', code: 'TOO-LONG' }, { id: 'RED', name: 'twice' }],
      playerNames: ['  Ana Rossi ', '', 'Ana Rossi', 'A'.repeat(40), 7],
      squad: [{ name: 'Kim', position: 'striker', overall: 200, age: 5 }, { name: 'X', position: 'coach' }],
    }, problems);
    expect(p.clubs.length).toBe(1);
    expect(p.clubs[0].kit).toBeNull();
    expect(p.clubs[0].code).toBeNull();
    expect(p.playerNames).toEqual(['Ana Rossi', 'A'.repeat(24)]);
    expect(p.squad).toEqual([{ name: 'Kim', position: 'FWD', overall: 95, age: 17 }]);
    expect(problems.length).toBeGreaterThanOrEqual(4);
    expect(TeamPacks.clean(null).clubs).toEqual([]);
    expect(TeamPacks.clean('junk').clubs).toEqual([]);
  });

  it('adds, removes and checks shirt stripes', () => {
    const red = Clubs.byId('RED')!, hbc = Clubs.byId('HBC')!;
    expect(red.stripes).toBe('#FFFFFF');
    expect(hbc.stripes).toBe('');
    TeamPacks.apply({ clubs: [{ id: 'HBC', stripes: 'ffd23f' }, { id: 'RED', stripes: '' }] });
    expect([hbc.stripes, red.stripes]).toEqual(['#FFD23F', '']);
    TeamPacks.apply({ clubs: [{ id: 'RED', stripes: 'none' }, { id: 'HBC' }] });
    expect([red.stripes, hbc.stripes]).toEqual(['', '']);
    const problems: string[] = [];
    const p = TeamPacks.clean({ clubs: [{ id: 'RED', stripes: 'tartan' }, { id: 'HBC', stripes: 7 }] }, problems);
    expect(p.clubs.map((c) => c.stripes)).toEqual([null, null]);
    expect(problems).toEqual(['bad colour for RED', 'bad colour for HBC']);
    TeamPacks.reset();
    expect(red.stripes).toBe('#FFFFFF');
    const out = TeamPacks.exportPack().clubs;
    expect(out.find((c) => c.id === 'RED')!.stripes).toBe('#FFFFFF');
    expect(out.find((c) => c.id === 'HBC')!.stripes).toBe('');
  });

  it('uses a file squad and name pool for a new career', () => {
    const squad = [
      ...['G1', 'G2'].map((name) => ({ name, position: 'GK', overall: 70, age: 25 })),
      ...['D1', 'D2', 'D3', 'D4', 'D5'].map((name) => ({ name, position: 'DEF', overall: 70, age: 25 })),
      ...['M1', 'M2', 'M3', 'M4', 'M5'].map((name) => ({ name, position: 'MID', overall: 70, age: 25 })),
      ...['F1', 'F2', 'F3'].map((name) => ({ name, position: 'FWD', overall: 70, age: 25 })),
    ];
    TeamPacks.apply({ squad, playerNames: ['Pool One', 'Pool Two'] });
    const c = CareerRules.create(1);
    expect(c.squad.map((p) => p.name)).toEqual(squad.map((s) => s.name));
    expect(c.market.every((p) => p.name === 'Pool One' || p.name === 'Pool Two')).toBe(true);
    const exported = TeamPacks.exportPack();
    expect(exported.clubs.length).toBe(16);
    expect(exported.squad.length).toBe(15);
  });
});
