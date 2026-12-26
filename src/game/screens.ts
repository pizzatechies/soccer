import { Clubs, Club } from '../core/match/club';
import { MatchRewards } from '../core/match/types';
import { MatchSim } from '../core/match/sim';
import {
  CareerRules, CareerData, Transfers, PlayerData, FixtureData, RoundReport, SeasonSummary, TransferResult, RenameResult,
  playSimMatch, points, goalDifference, opponentOf,
} from '../core/career/career';
import { TeamPacks, TeamPack, POSITIONS } from '../core/career/teampack';
import { setMode, Backdrop } from './app';
import { redrawBoards } from './stage';
import { MatchView, MatchResult } from './match';
import { mainMenu, screens } from './menu';
import { save, persist, storePack, loadPack } from './store';
import { h, show, fmt, shirt, toast, confirmBox } from './ui';
import { sfx } from './audio';
import { ads } from './adkit';
import { doubleCoins, leave } from './offers';

function usePack(p: TeamPack | null) {
  storePack(p);
  redrawBoards();
}

const lengths = [{ label: '3 min', half: 90 }, { label: '6 min', half: 180 }, { label: '10 min', half: 300 }];
let halfLength = 180;

function lengthPicker(redraw: () => void) {
  return h('div', { class: 'tabs' }, lengths.map((l) =>
    h('button', { class: l.half === halfLength ? 'on' : '', onclick: () => { halfLength = l.half; redraw(); } }, l.label)));
}

function clubLine(c: Club) {
  return h('span', { class: 'row', style: 'justify-content:flex-start;gap:8px;flex-wrap:nowrap' }, shirt(c.kit, c.trim, c.short, c.stripes), c.name);
}

// ================================================================== quick match
export function quickMatch() {
  setMode(new Backdrop());
  const card = (c: Club) => h('div', { class: 'card tap', onclick: () => { sfx.click(); playQuick(c); } },
    clubLine(c), h('p', null, `${c.level} · rating ${Math.round(c.rating * 100)}`));
  show(h('div', { class: 'screen' },
    h('h2', null, 'Quick Match'),
    h('p', { class: 'sub' }, `You are ${Clubs.home.name}. Pick an opponent.`),
    h('div', { class: 'grid' }, Clubs.opponents.map(card)),
    h('div', { class: 'dim' }, 'Match length'),
    lengthPicker(quickMatch),
    h('button', { class: 'alt', onclick: mainMenu }, 'Back')));
}

function playQuick(opp: Club) {
  setMode(new MatchView({ home: Clubs.home, away: opp, halfLength }, (Date.now() >>> 0) || 1, (r) => {
    const coins = r.abandoned ? 0 : MatchRewards.coins(r.goalsFor, r.goalsAgainst);
    save.coins += coins;
    persist();
    fullTime(r, coins, () => playQuick(opp), mainMenu);
  }));
}

function fullTime(r: MatchResult, coins: number, again: (() => void) | null, back: () => void, backLabel = 'Menu') {
  const s = r.sim;
  ads.gameOver();
  const won = h('div', { class: 'stat coin' }, `+${coins}`);
  setMode(new Backdrop());
  const verdict = r.abandoned ? 'Match abandoned' : r.goalsFor > r.goalsAgainst ? 'You win!' : r.goalsFor === r.goalsAgainst ? 'Draw' : 'You lose';
  if (coins > 0) sfx.coin();
  const scorers = (team: number) => s.stats.goals.filter((g) => g.team === team).map((g) => `#${g.number} ${g.minute}'`).join(', ') || '—';
  show(h('div', { class: 'screen' },
    h('h2', null, verdict),
    h('div', { class: 'big', style: 'font-size:52px;font-weight:800' }, `${s.clubOf(0).short} ${s.score[0]} - ${s.score[1]} ${s.clubOf(1).short}`),
    h('div', { class: 'dim', style: 'font-size:14px' }, `${s.clubOf(0).short}: ${scorers(0)} · ${s.clubOf(1).short}: ${scorers(1)}`),
    statsPanel(s),
    coins > 0 && won,
    h('div', { class: 'row' },
      doubleCoins(coins, won),
      again && h('button', { onclick: leave(again) }, 'Rematch'),
      h('button', { class: again ? 'alt' : '', onclick: leave(back) }, backLabel))));
}

function statsPanel(s: MatchSim) {
  const st = s.stats;
  const row = (label: string, a: string | number, b: string | number) => h('tr', null, h('td', null, a), h('td', { class: 'l', style: 'text-align:center;color:var(--dim)' }, label), h('td', null, b));
  return h('div', { class: 'panel', style: 'max-width:420px' }, h('table', null, h('tbody', null,
    row('Shots', st.shots[0], st.shots[1]), row('On target', st.onTarget[0], st.onTarget[1]),
    row('Possession', `${st.possessionPercent(0)}%`, `${st.possessionPercent(1)}%`),
    row('Corners', st.corners[0], st.corners[1]), row('Fouls', st.fouls[0], st.fouls[1]))));
}

// ================================================================== career
type Tab = 'home' | 'table' | 'squad' | 'market' | 'history';
let tab: Tab = 'home';
let lastRound: RoundReport | null = null;

export function career() {
  setMode(new Backdrop());
  const c = save.career;
  if (!c) {
    show(h('div', { class: 'screen' },
      h('h2', null, 'Career'),
      h('p', { class: 'sub' }, `Take ${Clubs.home.name} from Division Two to the title. ${CareerRules.rounds} matches a season, two go up and two go down. Win coins, buy players, pick your eleven.`),
      h('div', { class: 'row' },
        h('button', { onclick: () => { save.career = CareerRules.create((Date.now() >>> 0) || 1); persist(); tab = 'home'; career(); } }, 'Start career'),
        h('button', { class: 'alt', onclick: () => editClub(Clubs.home.id, career) }, 'Rename club'),
        h('button', { class: 'alt', onclick: mainMenu }, 'Back'))));
    return;
  }
  if (Transfers.ensureMarket(c)) persist();
  if (CareerRules.seasonOver(c)) { seasonEnd(c); return; }
  const div = CareerRules.userDivision(c);
  const pos = CareerRules.positionOf(div, CareerRules.userId());
  const tabs = h('div', { class: 'tabs' }, (['home', 'table', 'squad', 'market', 'history'] as Tab[]).map((t) =>
    h('button', { class: t === tab ? 'on' : '', onclick: () => { tab = t; career(); } }, { home: 'Next match', table: 'Table', squad: 'Squad', market: 'Transfers', history: 'History' }[t])));
  const body = tab === 'home' ? nextMatch(c) : tab === 'table' ? tablePanel(c) : tab === 'squad' ? squadPanel(c) : tab === 'market' ? marketPanel(c) : historyPanel(c);
  show(h('div', { class: 'screen top' },
    h('h2', null, `Season ${c.season}`),
    h('div', { class: 'stats' },
      h('div', { class: 'stat' }, h('small', null, CareerRules.divisionName(c.userDivision)), `${ordinal(pos)}`),
      h('div', { class: 'stat' }, h('small', null, 'ROUND'), `${c.round + 1} / ${CareerRules.rounds}`),
      h('div', { class: 'stat' }, h('small', null, 'TEAM'), Transfers.teamOverall(c)),
      h('div', { class: 'stat' }, h('small', null, 'COINS'), h('span', { class: 'coin' }, fmt(save.coins)))),
    tabs, body,
    h('div', { class: 'row' },
      h('button', { class: 'alt', onclick: mainMenu }, 'Menu'),
      h('button', { class: 'ghost small', onclick: () => confirmBox('Delete this career?', 'Delete', () => { save.career = null; persist(); career(); }, career) }, 'Delete career'))));
}

const ordinal = (n: number) => `${n}${n % 100 >= 11 && n % 100 <= 13 ? 'th' : ['th', 'st', 'nd', 'rd'][n % 10] ?? 'th'}`;

function nextMatch(c: CareerData) {
  const f = CareerRules.userFixture(c);
  const me = CareerRules.userId();
  const panel = h('div', { class: 'panel' });
  if (lastRound && lastRound.round === c.round - 1) panel.append(h('h3', null, 'Last round'), resultsList(lastRound.results), h('hr', { style: 'border-color:#2b3a7a' }));
  if (!f) { panel.append(h('p', null, 'No match this round.')); return panel; }
  const opp = Clubs.byId(opponentOf(f, me)!)!;
  const home = f.home === me;
  panel.append(
    h('h3', null, 'Next match'),
    h('div', { class: 'row', style: 'justify-content:space-between;margin:10px 0' }, clubLine(Clubs.home), h('b', { class: 'dim' }, home ? 'HOME' : 'AWAY'), clubLine(opp)),
    h('div', { class: 'dim', style: 'margin-bottom:8px' }, 'Match length'),
    lengthPicker(career),
    h('div', { class: 'row', style: 'margin-top:12px' },
      h('button', { onclick: () => playCareer(c, f, opp) }, 'Play'),
      h('button', { class: 'alt', onclick: () => simCareer(c, f, opp) }, 'Simulate')));
  return panel;
}

function resultsList(list: FixtureData[]) {
  const me = CareerRules.userId();
  return h('table', null, h('tbody', null, list.map((f) => {
    const a = Clubs.byId(f.home), b = Clubs.byId(f.away);
    return h('tr', { class: f.home === me || f.away === me ? 'me' : '' },
      h('td', { class: 'l' }, a?.name ?? f.home), h('td', { style: 'text-align:center' }, `${f.homeGoals} - ${f.awayGoals}`), h('td', { class: 'l' }, b?.name ?? f.away));
  })));
}

function afterUserMatch(c: CareerData, goalsFor: number, goalsAgainst: number) {
  const before = CareerRules.positions(c);
  CareerRules.recordUser(c, goalsFor, goalsAgainst);
  lastRound = CareerRules.finishRound(c, before);
  const coins = MatchRewards.coins(goalsFor, goalsAgainst);
  save.coins += coins;
  persist();
  return coins;
}

function playCareer(c: CareerData, f: FixtureData, opp: Club) {
  sfx.click();
  const skills = Transfers.skills(c);
  setMode(new MatchView({ home: Clubs.home, away: opp, halfLength, homeSkills: skills }, (c.seed ^ (c.season * 977 + c.round * 31)) >>> 0 || 1, (r) => {
    if (r.abandoned) {
      // Walking off counts as a 3-0 defeat.
      const coins = afterUserMatch(c, 0, 3);
      fullTime(r, coins, null, () => { tab = 'home'; career(); }, 'Continue');
      return;
    }
    const coins = afterUserMatch(c, r.goalsFor, r.goalsAgainst);
    fullTime(r, coins, null, () => { tab = 'home'; career(); }, 'Continue');
  }));
}

function simCareer(c: CareerData, f: FixtureData, opp: Club) {
  sfx.click();
  show(h('div', { class: 'screen' }, h('h2', null, 'Simulating…')));
  setTimeout(() => {
    const me = CareerRules.userId();
    const home = f.home === me;
    const skills = Transfers.skills(c);
    const seed = (c.seed ^ (c.season * 1231 + c.round * 71)) >>> 0 || 1;
    const r = home ? playSimMatch(Clubs.home, opp, seed, skills, null) : playSimMatch(opp, Clubs.home, seed, null, skills);
    const gf = home ? r.homeGoals : r.awayGoals, ga = home ? r.awayGoals : r.homeGoals;
    const coins = afterUserMatch(c, gf, ga);
    toast(`${Clubs.home.short} ${gf} - ${ga} ${opp.short}  ·  +${coins} coins`, 2600);
    tab = 'home';
    career();
  }, 30);
}

function tablePanel(c: CareerData) {
  const div = CareerRules.userDivision(c);
  const t = CareerRules.table(div);
  const me = CareerRules.userId();
  const n = t.length, up = c.userDivision === 1 ? CareerRules.promotionPlaces : 0, down = c.userDivision === 0 ? CareerRules.promotionPlaces : 0;
  return h('div', { class: 'panel' },
    h('h3', null, CareerRules.divisionName(c.userDivision)),
    h('table', null,
      h('thead', null, h('tr', null, ...['#', 'CLUB', 'P', 'W', 'D', 'L', 'GD', 'PTS'].map((x, i) => h('th', { class: i === 1 ? 'l' : '' }, x)))),
      h('tbody', null, t.map((s, i) => {
        const club = Clubs.byId(s.id)!;
        const cls = [s.id === me ? 'me' : '', i < up ? 'zone-up' : '', i >= n - down ? 'zone-down' : ''].join(' ');
        return h('tr', { class: cls }, h('td', null, i + 1), h('td', { class: 'l' }, editable(club.name, () => editClub(club.id, career), clubLine(club))), h('td', null, s.played), h('td', null, s.won), h('td', null, s.drawn), h('td', null, s.lost),
          h('td', null, goalDifference(s) > 0 ? `+${goalDifference(s)}` : goalDifference(s)), h('td', null, h('b', null, points(s))));
      }))),
    h('p', { class: 'dim', style: 'font-size:13px;margin:8px 0 0' }, `${c.userDivision === 1 ? 'Top two go up.' : 'Bottom two go down. Top spot wins the title.'} Tap a club to change its name and colours.`));
}

const posChip = (p: number) => h('span', { class: `chip ${POSITIONS[p].toLowerCase()}` }, POSITIONS[p]);

const transferText: Record<TransferResult, string> = {
  ok: 'Done', notFound: 'Player not found', noMoney: 'Not enough coins', squadFull: `Squad full (${Transfers.maxSquad} max)`,
  tooFewPlayers: `You need at least ${Transfers.minSquad} players`, needPosition: 'You need him to fill the position',
};

const renameText: Record<RenameResult, string> = {
  ok: 'Name changed', notFound: 'Player not found', noName: 'Type a name first', nameTaken: 'Another player has that name',
};

/** A name you can tap to change. */
const editable = (what: string, open: () => void, ...label: (string | Node)[]) =>
  h('button', { class: 'name', 'aria-label': `Rename ${what}`, onclick: () => { sfx.click(); open(); } }, ...label, h('span', { class: 'pen', 'aria-hidden': 'true' }, '✎'));

function renamePlayer(c: CareerData, p: PlayerData) {
  const input = h('input', { value: p.name, maxlength: TeamPacks.maxNameLength, 'aria-label': 'Player name', autocomplete: 'off', style: 'width:100%' }) as HTMLInputElement;
  const saveIt = () => {
    const r = Transfers.rename(c, p.id, input.value);
    toast(renameText[r]);
    if (r !== 'ok') { sfx.bad(); input.focus(); return; }
    persist();
    career();
  };
  input.addEventListener('keydown', (e) => { if (e.key === 'Enter') saveIt(); });
  show(h('div', { class: 'screen' },
    h('h2', null, 'Rename player'),
    h('div', { class: 'panel', style: 'max-width:420px;display:flex;flex-direction:column;gap:10px' },
      h('div', { class: 'row', style: 'justify-content:flex-start' }, posChip(p.position), h('span', { class: 'dim' }, `Rated ${p.overall}, aged ${p.age}`)), input),
    h('div', { class: 'row' }, h('button', { onclick: saveIt }, 'Save'), h('button', { class: 'alt', onclick: career }, 'Cancel'))));
  input.focus();
  input.select();
}

function squadPanel(c: CareerData) {
  Transfers.lineup(c);
  const sorted = [...c.squad].sort((a, b) => a.position - b.position || b.overall - a.overall);
  return h('div', { class: 'panel' },
    h('h3', null, `Squad (${c.squad.length}/${Transfers.maxSquad})`),
    h('p', { class: 'dim', style: 'font-size:13px;margin:4px 0 8px' }, 'Tap a name to change it. Tap Start to put a bench player in for your weakest starter in that position.'),
    h('table', null,
      h('thead', null, h('tr', null, h('th', null, 'POS'), h('th', { class: 'l' }, 'NAME'), h('th', null, 'OVR'), h('th', null, 'AGE'), h('th', null, ''), h('th', null, ''))),
      h('tbody', null, sorted.map((p) => {
        const starter = Transfers.isStarter(c, p.id);
        return h('tr', { class: starter ? '' : 'dim' }, h('td', null, posChip(p.position)), h('td', { class: 'l' }, editable(p.name, () => renamePlayer(c, p), p.name, starter ? ' ★' : '')),
          h('td', null, p.overall), h('td', null, p.age),
          h('td', null, starter ? '' : h('button', { class: 'small alt', onclick: () => { Transfers.start(c, p.id); persist(); career(); } }, 'Start')),
          h('td', null, h('button', { class: 'small ghost', onclick: () => sell(c, p) }, h('span', { class: 'coin' }, Transfers.sellPrice(p)))));
      }))));
}

function sell(c: CareerData, p: PlayerData) {
  const why = Transfers.canSell(c, p.id);
  if (why !== 'ok') { toast(transferText[why]); sfx.bad(); return; }
  confirmBox(`Sell ${p.name} for ${Transfers.sellPrice(p)} coins?`, 'Sell', () => {
    const r = Transfers.sell(c, p.id, save.coins);
    save.coins = r.coins;
    persist();
    sfx.coin();
    career();
  }, career);
}

function marketPanel(c: CareerData) {
  const list = [...c.market].sort((a, b) => a.position - b.position || b.overall - a.overall);
  return h('div', { class: 'panel' },
    h('h3', null, 'Transfer market'),
    h('p', { class: 'dim', style: 'font-size:13px;margin:4px 0 8px' }, `New players arrive every ${Transfers.refreshEvery} rounds. A signing better than a starter goes straight into the team.`),
    h('table', null,
      h('thead', null, h('tr', null, h('th', null, 'POS'), h('th', { class: 'l' }, 'NAME'), h('th', { class: 'l' }, 'CLUB'), h('th', null, 'OVR'), h('th', null, 'AGE'), h('th', null, ''))),
      h('tbody', null, list.map((p) => {
        const price = Transfers.value(p);
        return h('tr', null, h('td', null, posChip(p.position)), h('td', { class: 'l' }, editable(p.name, () => renamePlayer(c, p), p.name)), h('td', { class: 'l dim' }, Clubs.byId(p.club)?.short ?? p.club),
          h('td', null, p.overall), h('td', null, p.age),
          h('td', null, h('button', { class: 'small', disabled: save.coins < price, onclick: () => {
            const r = Transfers.buy(c, p.id, save.coins);
            if (r.result !== 'ok') { toast(transferText[r.result]); sfx.bad(); return; }
            save.coins = r.coins;
            persist();
            sfx.coin();
            toast(`Signed ${p.name}`);
            career();
          } }, h('span', { class: 'coin' }, fmt(price)))));
      }))));
}

function historyPanel(c: CareerData) {
  return h('div', { class: 'panel' },
    h('h3', null, `Titles ${c.titles} · Promotions ${c.promotions}`),
    c.history.length === 0 ? h('p', { class: 'dim' }, 'Finished seasons will show here.') :
      h('table', null,
        h('thead', null, h('tr', null, ...['SEASON', 'DIVISION', 'POS', 'W-D-L', 'GOALS', 'PTS'].map((x) => h('th', null, x)))),
        h('tbody', null, [...c.history].reverse().map((s) => h('tr', null, h('td', null, s.season), h('td', null, CareerRules.divisionName(s.division)),
          h('td', null, ordinal(s.position)), h('td', null, `${s.won}-${s.drawn}-${s.lost}`), h('td', null, `${s.goalsFor}:${s.goalsAgainst}`), h('td', null, s.points))))));
}

function seasonEnd(c: CareerData) {
  const s: SeasonSummary | null = CareerRules.endSeason(c);
  if (!s) { career(); return; }
  save.coins += s.coins;
  persist();
  sfx.coin();
  const headline = s.champions && s.division === 0 ? 'Champions!' : s.promoted ? 'Promoted!' : s.relegated ? 'Relegated' : `Finished ${ordinal(s.position)}`;
  if (s.champions || s.promoted) sfx.roar();
  if (s.champions && s.division === 0) sfx.say(['career.champions']);
  else if (s.promoted || s.relegated) sfx.say([s.promoted ? 'career.promoted' : 'career.relegated']);
  const names = (ids: string[]) => ids.map((id) => Clubs.byId(id)?.name ?? id).join(', ');
  show(h('div', { class: 'screen' },
    h('h2', { class: s.relegated ? 'bad' : 'gold' }, headline),
    h('p', { class: 'sub' }, `Season ${s.season}: ${ordinal(s.position)} in ${CareerRules.divisionName(s.division)}.`),
    h('div', { class: 'stat coin' }, `+${s.coins}`),
    h('p', { class: 'sub' }, `Going up: ${names(s.up)}. Going down: ${names(s.down)}.`),
    h('button', { onclick: () => { tab = 'home'; lastRound = null; career(); } }, `Start season ${c.season}`)));
}

// ================================================================== teams editor
let editing: string | null = null;

export function teams() {
  setMode(new Backdrop());
  if (editing) { editClub(editing); return; }
  const title = TeamPacks.title;
  show(h('div', { class: 'screen top' },
    h('h2', null, 'Teams'),
    h('p', { class: 'sub' }, title ? `Team file: ${title}` : 'All clubs are made up. Rename them, change colours, or load a team file (JSON).'),
    h('div', { class: 'grid', style: 'grid-template-columns:repeat(auto-fit,minmax(200px,1fr))' }, Clubs.league.map((c) =>
      h('div', { class: 'card tap', onclick: () => { editing = c.id; teams(); } }, clubLine(c), h('p', null, `Rating ${Math.round(c.rating * 100)}`)))),
    h('div', { class: 'row' },
      h('button', { class: 'alt', onclick: importPack }, 'Import file'),
      h('button', { class: 'alt', onclick: exportPack }, 'Export file'),
      h('button', { class: 'ghost', onclick: () => confirmBox('Put every club back to the original?', 'Reset', () => { usePack(null); teams(); }, teams) }, 'Reset all')),
    h('button', { onclick: mainMenu }, 'Done')));
}

function editClub(id: string, back: () => void = teams) {
  const c = Clubs.byId(id)!;
  const def = TeamPacks.defaultOf(id)!;
  const name = h('input', { value: c.name, maxlength: TeamPacks.maxNameLength });
  const code = h('input', { value: c.short, maxlength: 3, style: 'width:80px;text-transform:uppercase' });
  const colour = (v: string) => h('input', { type: 'color', value: v });
  const kit = colour(c.kit), trim = colour(c.trim), shorts = colour(c.shorts), keeper = colour(c.keeperKit);
  // Stripes: a tick to turn them on, and their colour.
  const striped = h('input', { type: 'checkbox', checked: !!c.stripes, style: 'width:24px;height:24px' }) as HTMLInputElement;
  const stripes = colour(c.stripes || c.trim);
  stripes.style.visibility = c.stripes ? 'visible' : 'hidden';
  striped.addEventListener('change', () => { stripes.style.visibility = striped.checked ? 'visible' : 'hidden'; });
  const field = (label: string, input: HTMLElement) => h('label', { class: 'row', style: 'justify-content:space-between' }, h('span', { class: 'dim' }, label), input);
  const saveIt = () => {
    const entry = { id, name: name.value, code: code.value.toUpperCase(), kit: kit.value, trim: trim.value, shorts: shorts.value, keeper: keeper.value, stripes: striped.checked ? stripes.value : '' };
    const pack: TeamPack = loadPack() ?? { version: 1, title: null, clubs: [], playerNames: [], squad: [] };
    pack.clubs = pack.clubs.filter((e) => e.id !== id);
    pack.clubs.push(entry);
    const problems: string[] = [];
    const clean = TeamPacks.clean(pack, problems);
    usePack(clean);
    if (problems.length) toast(problems[0], 2600);
    editing = null;
    back();
  };
  show(h('div', { class: 'screen' },
    h('h2', null, 'Edit club'),
    h('div', { class: 'panel', style: 'max-width:420px;display:flex;flex-direction:column;gap:10px' },
      field('Name', name), field('Code', code), field('Shirt', kit), field('Stripes', h('span', { class: 'row', style: 'gap:8px;flex-wrap:nowrap' }, stripes, striped)), field('Trim', trim), field('Shorts', shorts), field('Keeper', keeper),
      h('p', { class: 'dim', style: 'font-size:13px;margin:0' }, `Original: ${def.name} (${def.short})`)),
    h('div', { class: 'row' },
      h('button', { onclick: saveIt }, 'Save'),
      h('button', { class: 'alt', onclick: () => { editing = null; back(); } }, 'Cancel'))));
}

function importPack() {
  const input = h('input', { type: 'file', accept: '.json,application/json' });
  input.addEventListener('change', async () => {
    const file = input.files?.[0];
    if (!file) return;
    try {
      const raw = JSON.parse(await file.text());
      const problems: string[] = [];
      const pack = TeamPacks.clean(raw, problems);
      if (TeamPacks.isEmpty(pack)) { toast('Nothing usable in that file'); return; }
      usePack(pack);
      toast(problems.length ? `Loaded, with ${problems.length} fix${problems.length === 1 ? '' : 'es'}` : 'Team file loaded');
      teams();
    } catch {
      toast('That file is not valid JSON');
    }
  });
  input.click();
}

function exportPack() {
  const pack = TeamPacks.exportPack();
  const blob = new Blob([JSON.stringify(pack, null, 2)], { type: 'application/json' });
  const a = h('a', { href: URL.createObjectURL(blob), download: 'swervefc-teams.json' });
  document.body.append(a);
  a.click();
  setTimeout(() => { URL.revokeObjectURL(a.href); a.remove(); }, 1000);
  toast('Saved swervefc-teams.json');
}

screens.quickMatch = quickMatch;
screens.career = career;
screens.teams = teams;
