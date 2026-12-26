import { BallCatalog } from '../core/balls';
import { Clubs } from '../core/match/club';
import { DailyChallenge } from '../core/daily';
import { Progression } from '../core/progression';
import { Shop, owns } from '../core/save';
import { setMode, Backdrop } from './app';
import { FreeKickRun } from './fkrun';
import { save, persist, voices, setVoices } from './store';
import { h, show, fmt, toast } from './ui';
import { sfx } from './audio';
import { skinBall } from './stage';
import { ads } from './adkit';
import { adChoice } from './offers';

/** Other screens register here so the menu does not import them all directly. */
export const screens: { quickMatch?: () => void; career?: () => void; teams?: () => void } = {};

/** True while the main menu itself is showing (the Android back button then leaves the app). */
export let onMenu = false;

export function mainMenu() {
  onMenu = true;
  setMode(new Backdrop());
  skinBall(BallCatalog.get(save.equipped));
  sfx.crowd(0.25);
  const day = DailyChallenge.today();
  Progression.rollDay(save, day);
  const ch = DailyChallenge.forDay(day);
  const need = Progression.xpToNext(save.level);
  const go = (f?: () => void) => () => { onMenu = false; sfx.unlock(); sfx.click(); f ? f() : toast('Coming soon'); };
  const card = (title: string, text: string, onclick: () => void) =>
    h('div', { class: 'card tap', role: 'button', tabindex: 0, onclick, onkeydown: (e: KeyboardEvent) => e.key === 'Enter' && onclick() }, h('b', null, title), h('p', null, text));
  show(h('div', { class: 'screen' },
    h('h1', { style: 'color:#fff' }, 'SWERVE', h('span', { style: 'color:var(--gold)' }, ' FC')),
    h('div', { class: 'stats' },
      h('div', { class: 'stat' }, h('small', null, 'LEVEL'), save.level,
        h('div', { class: 'bar', style: 'width:90px;margin-top:4px' }, h('i', { style: `width:${Math.min(100, (save.xp / need) * 100)}%` }))),
      h('div', { class: 'stat' }, h('small', null, 'COINS'), h('span', { class: 'coin' }, fmt(save.coins))),
      h('div', { class: 'stat' }, h('small', null, 'BEST'), fmt(save.best))),
    h('div', { class: 'grid' },
      card('Free Kicks', 'Swipe to curl it past the wall. Three misses and the run ends.', go(() => setMode(new FreeKickRun(mainMenu)))),
      card('Quick Match', `11-a-side against ${Clubs.opponents.slice(0, -1).map((c) => c.name).join(', ')} or ${Clubs.opponents.at(-1)!.name}.`, go(screens.quickMatch)),
      card('Career', `Run ${Clubs.home.name} through a league season, transfers and all.`, go(screens.career)),
      card('Teams', 'Rename clubs, change kits, import or export a team file.', go(screens.teams))),
    h('div', { class: 'panel' },
      h('div', { class: 'dim', style: 'font-size:12px;font-weight:700;letter-spacing:.05em' }, 'DAILY CHALLENGE'),
      h('div', null, ch.text),
      save.challengeDone ? h('div', { class: 'good' }, 'Done today ✓') :
        h('div', { class: 'dim' }, `Best so far: ${Math.min(save.challengeProgress, ch.goal)} / ${ch.goal} · reward ${ch.reward} coins`)),
    h('div', { class: 'row' },
      h('button', { class: 'alt', onclick: go(ballShop) }, 'Ball shop'),
      h('button', { class: 'ghost', onclick: () => { save.muted = !save.muted; sfx.setMuted(save.muted); persist(); mainMenu(); } }, save.muted ? 'Sound: off' : 'Sound: on'),
      h('button', { class: 'ghost', onclick: () => { setVoices(!voices); sfx.setVoices(voices); mainMenu(); } }, voices ? 'Voices: on' : 'Voices: off'),
      h('button', { class: 'ghost', onclick: go(about) }, 'About'))));
}

function ballShop() {
  const list = BallCatalog.all.map((b) => {
    const mine = owns(save, b.id);
    const on = save.equipped === b.id;
    const swatch = h('div', { style: `width:56px;height:56px;border-radius:50%;background:radial-gradient(circle at 35% 30%,${b.secondary} 0 18%,${b.primary} 19%);box-shadow:${b.glow ? `0 0 18px ${b.secondary}` : 'none'}` });
    const btn = on ? h('button', { class: 'small ghost', disabled: true }, 'In use')
      : mine ? h('button', { class: 'small alt', onclick: () => { Shop.equip(save, b.id); persist(); skinBall(b); ballShop(); } }, 'Use')
      : h('button', { class: 'small', disabled: save.coins < b.price, onclick: () => {
          if (Shop.tryBuy(save, b.id)) { Shop.equip(save, b.id); persist(); sfx.coin(); skinBall(b); ballShop(); }
        } }, h('span', { class: 'coin' }, fmt(b.price)));
    return h('div', { class: 'card', style: 'align-items:center;text-align:center' }, swatch, h('b', { style: 'font-size:24px' }, b.name), btn);
  });
  show(h('div', { class: 'screen top' },
    h('h2', null, 'Ball shop'),
    h('div', { class: 'stat' }, h('span', { class: 'coin' }, fmt(save.coins))),
    h('div', { class: 'grid', style: 'grid-template-columns:repeat(auto-fit,minmax(140px,1fr))' }, list),
    h('button', { class: 'alt', onclick: mainMenu }, 'Back')));
}

function about() {
  show(h('div', { class: 'screen' },
    h('h2', null, 'Swerve FC'),
    h('p', { class: 'sub' }, 'A football game by Pizza Techies. Every club and player in it is made up; use the Teams screen to change them.'),
    h('p', { class: 'sub' }, 'Powered by Pizza Technologies. Plays offline; your progress stays on this device.'),
    h('p', { class: 'dim' }, `Version ${__APP_VERSION__}`),
    h('div', { class: 'row' },
      ads.on && h('button', { class: 'ghost', onclick: () => { sfx.click(); adChoice(about); } }, 'Ad choices'),
      h('button', { class: 'alt', onclick: mainMenu }, 'Back'))));
}
