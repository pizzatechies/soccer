import { Rng } from '../core/rng';
import { RunState, bonusLabel } from '../core/run';
import { Difficulty } from '../core/difficulty';
import { ShotReport } from '../core/shot';
import { DailyChallenge } from '../core/daily';
import { Progression, RunRewards } from '../core/progression';
import { BallCatalog } from '../core/balls';
import { Clubs } from '../core/match/club';
import { FreeKickScene, Kits } from './freekick';
import { Mode, canvas, setMode, setPaused, Backdrop } from './app';
import { skinBall } from './stage';
import { save, persist } from './store';
import { h, show, banner, hint, fmt } from './ui';
import { sfx } from './audio';
import { kickMoments } from './speech';
import { ads } from './adkit';
import { doubleCoins, leave, offerLife } from './offers';

const missText: Record<string, string> = {
  saved: 'SAVED', blocked: 'BLOCKED', post: 'OFF THE POST', wide: 'WIDE', over: 'OVER THE BAR', short: 'TOO SOFT', none: 'MISS',
};

/** The free-kick arcade run: score with every kick, three misses and it's over. */
export class FreeKickRun implements Mode {
  private run = new RunState();
  private rng = new Rng((Date.now() ^ 0x9e3779b9) >>> 0);
  private scene: FreeKickScene | null = null;
  private hud = h('div', { id: 'hud' });
  private kits: Kits;
  private wait = 0;
  private gone = false;

  constructor(private onExit: () => void) {
    const home = Clubs.home;
    const opp = Clubs.opponents[this.rng.int(0, Clubs.opponents.length)];
    this.kits = {
      taker: { shirt: home.kit, shorts: home.shorts, trim: home.trim, number: 10, stripes: home.stripes },
      wall: { shirt: opp.kit, shorts: opp.shorts, trim: opp.trim, stripes: opp.stripes },
      keeper: { shirt: opp.keeperKit, shorts: '#1b1f3b', trim: '#ffffff' },
    };
    skinBall(BallCatalog.get(save.equipped));
    sfx.crowd(0.7);
    // Development only: ?goals=N starts a run further in, for screenshots and testing.
    if (import.meta.env.DEV) {
      const g = Number(new URLSearchParams(location.search).get('goals')) || 0;
      if (g > 0) { this.run.goals = g; this.run.streak = Math.min(g, 6); this.run.score = g * 260; }
    }
    this.next();
  }

  private next() {
    this.scene?.dispose();
    const plan = Difficulty.plan(this.run.goals, this.rng);
    const setup = Difficulty.toSetup(plan, this.rng);
    this.scene = new FreeKickScene(setup, this.kits, (r) => this.done(r), canvas);
    this.scene.onResult = (r) => sfx.say(kickMoments(r, this.run.streak), { far: 12 });
    this.drawHud();
    // One life left is worth saying once, right after the miss.
    sfx.say([this.run.lives === 1 && this.run.kicks > 0 && this.run.streak === 0 ? 'freeKick.lastLife' : 'freeKick.ready'], { far: 14 });
    // Every third goal in a row, the crowd claps the next one in.
    if (this.run.streak > 0 && this.run.streak % 3 === 0) sfx.clap();
    if (!save.tutorialDone) hint('Swipe up from the ball to shoot. Bend the swipe to curl it. Swipe faster for power.');
    else if (setup.wind.x !== 0) hint(`Wind ${setup.wind.x > 0 ? '→' : '←'} ${Math.abs(setup.wind.x).toFixed(1)} m/s`);
    else hint('');
  }

  private drawHud() {
    const r = this.run;
    const lives = h('div', { class: 'lives' }, ...Array.from({ length: RunState.maxLives }, (_, i) => h('i', { class: i < r.lives ? '' : 'off' })));
    this.hud.replaceChildren(
      h('div', { class: 'pill' }, h('small', null, 'SCORE'), fmt(r.score), lives),
      h('div', { class: 'pill', style: r.onFire ? 'color:var(--gold)' : '' }, h('small', null, 'MULTI'), `x${r.multiplier}`),
      h('div', { class: 'pill' }, h('small', null, 'BEST'), fmt(Math.max(save.best, r.score))),
      h('button', { class: 'hud-btn', onclick: () => this.pause() }, 'II'),
    );
    show(this.hud);
  }

  private done(r: ShotReport) {
    if (r.isGoal) {
      const g = this.run.registerGoal(r);
      const extra = g.bonuses.map((b) => bonusLabel[b]).join(' · ');
      banner('GOAL!', `+${fmt(g.points)}${extra ? '  ' + extra : ''}${g.lifeRestored ? '  +1 LIFE' : ''}`);
      if (g.lifeRestored) sfx.say(['freeKick.lifeBack']);
      if (!save.tutorialDone) { save.tutorialDone = true; persist(); }
    } else {
      this.run.registerMiss();
      banner(missText[r.miss] ?? 'MISS', `${this.run.lives} ${this.run.lives === 1 ? 'life' : 'lives'} left`);
    }
    this.drawHud();
    this.wait = 1.1;
  }

  update(dt: number) {
    this.scene?.update(dt);
    if (this.wait > 0) {
      this.wait -= dt;
      if (this.wait <= 0) {
        if (!this.run.isOver) this.next();
        else if (this.run.canHaveSecondChance && ads.canReward) {
          hint('');
          offerLife(this.run.score, (goOn) => this.goOn(goOn));
        }
        else this.finish();
      }
    }
  }

  private pause() {
    setPaused(true);
    if (this.scene) this.scene.enabled = false;
    show(h('div', { class: 'screen' },
      h('h2', null, 'Paused'),
      h('div', { class: 'row' },
        h('button', { onclick: () => { setPaused(false); if (this.scene) this.scene.enabled = true; this.drawHud(); } }, 'Resume'),
        h('button', { class: 'alt', onclick: () => { setPaused(false); this.finish(); } }, 'End run'))));
  }

  private goOn(yes: boolean) {
    // The back button may have left the run while the offer or the ad was there.
    if (this.gone) return;
    if (yes && this.run.secondChance()) this.next();
    else this.finish();
  }

  private finish() {
    this.scene?.dispose();
    this.scene = null;
    hint('');
    const day = DailyChallenge.today();
    const rewards = Progression.apply(save, this.run, DailyChallenge.forDay(day), day);
    persist();
    ads.gameOver();
    sfx.whistle('end');
    sfx.say([rewards.newBest ? 'freeKick.best' : 'freeKick.end']);
    sfx.crowd(0.25);
    setMode(new Backdrop());
    show(results(this.run, rewards, leave(() => setMode(new FreeKickRun(this.onExit))), leave(this.onExit)));
  }

  dispose() {
    this.gone = true;
    this.scene?.dispose();
    hint('');
  }
}

function results(run: RunState, r: RunRewards, again: () => void, menu: () => void) {
  const coins = r.coins + r.levelCoins + r.challengeCoins;
  const won = h('div', { class: 'stat coin' }, `+${fmt(coins)}`);
  if (coins > 0) sfx.coin();
  return h('div', { class: 'screen' },
    h('h2', null, r.newBest ? 'New best!' : 'Run over'),
    h('div', { class: 'big', style: 'font-size:64px;font-weight:800;color:var(--gold)' }, fmt(run.score)),
    h('div', { class: 'stats' },
      h('div', { class: 'stat' }, h('small', null, 'GOALS'), run.goals),
      h('div', { class: 'stat' }, h('small', null, 'BEST STREAK'), run.bestStreak),
      h('div', { class: 'stat' }, h('small', null, 'TOP CORNERS'), run.topCorners),
      h('div', { class: 'stat' }, h('small', null, 'XP'), `+${r.xp}`)),
    won,
    r.levelsGained > 0 && h('p', { class: 'gold' }, `Level up! You're now level ${save.level}.`),
    r.challengeCompleted && h('p', { class: 'good' }, `Daily challenge done: +${r.challengeCoins} coins`),
    h('div', { class: 'row' },
      doubleCoins(coins, won),
      h('button', { onclick: again }, 'Play again'),
      h('button', { class: 'alt', onclick: menu }, 'Menu')));
}
