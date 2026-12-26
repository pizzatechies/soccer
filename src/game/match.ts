import * as THREE from 'three';
import { V3, clamp } from '../core/vec';
import { Pitch } from '../core/pitch';
import { MatchSim } from '../core/match/sim';
import { MatchConfig, MatchInput, MatchEvent, SetPieceOutcome, noInput } from '../core/match/types';
import { MatchField as F } from '../core/match/field';
import { Club } from '../core/match/club';
import { Difficulty } from '../core/difficulty';
import { KeeperBrain } from '../core/keeper';
import { Rng } from '../core/rng';
import { ShotReport } from '../core/shot';
import { BallCatalog } from '../core/balls';
import {
  camera, wxyz, heading, figures, Figure, dressFigure, animateFigure, cheerFigure, drawBall, showBall, showTargets,
  punchNet, lightAt, crowdExcitement, marker, passMarker, luminance, skinBall,
} from './stage';
import { FreeKickScene } from './freekick';
import { Mode, canvas, setPaused } from './app';
import { h, show, banner, hint } from './ui';
import { sfx } from './audio';
import { save } from './store';
import { Watch, kickMoments, matchMoments } from './speech';

export interface MatchResult { goalsFor: number; goalsAgainst: number; sim: MatchSim; abandoned: boolean }

/** Picks the away side's colours so they don't clash with the home kit. */
function awayKit(home: Club, away: Club) {
  const a = new THREE.Color(home.kit), b = new THREE.Color(away.kit);
  const d = Math.abs(a.r - b.r) + Math.abs(a.g - b.g) + Math.abs(a.b - b.b);
  if (d > 0.6) return { shirt: away.kit, shorts: away.shorts, trim: away.trim, stripes: away.stripes };
  // Change kit: plain, in the trim colour.
  const shirt = luminance(away.trim) > 0.6 && luminance(home.kit) > 0.6 ? '#1b1f3b' : away.trim;
  return { shirt, shorts: away.kit, trim: away.kit, stripes: '' };
}

// ================================================================== controls
class Controls {
  readonly el: HTMLElement;
  private knob: HTMLElement;
  private stickId = -1;
  private stickCenter = { x: 0, y: 0 };
  private stick = { x: 0, y: 0 };
  private keys = new Set<string>();
  private held = { a: false, b: false, c: false, d: false };
  private pressed = { a: false, b: false, c: false, d: false };
  private labels: HTMLElement[] = [];
  private fill: HTMLElement;
  defending = false;

  constructor() {
    this.knob = h('div', { id: 'knob' });
    const stick = h('div', { id: 'stick' }, this.knob);
    stick.style.pointerEvents = 'auto';
    stick.style.touchAction = 'none';
    stick.addEventListener('pointerdown', (e) => {
      this.stickId = e.pointerId;
      const r = stick.getBoundingClientRect();
      this.stickCenter = { x: r.left + r.width / 2, y: r.top + r.height / 2 };
      stick.setPointerCapture(e.pointerId);
      this.moveStick(e);
    });
    stick.addEventListener('pointermove', (e) => { if (e.pointerId === this.stickId) this.moveStick(e); });
    const release = (e: PointerEvent) => {
      if (e.pointerId !== this.stickId) return;
      this.stickId = -1;
      this.stick = { x: 0, y: 0 };
      this.knob.style.transform = '';
    };
    stick.addEventListener('pointerup', release);
    stick.addEventListener('pointercancel', release);
    this.fill = h('div', { class: 'fill' });
    const btn = (k: 'a' | 'b' | 'c' | 'd', cls: string, withFill = false) => {
      const label = h('span');
      this.labels.push(label);
      const b = h('button', { class: `pb ${cls}` }, withFill ? this.fill : null, label);
      b.addEventListener('pointerdown', (e) => { e.preventDefault(); b.setPointerCapture(e.pointerId); this.held[k] = true; this.pressed[k] = true; b.classList.add('held'); sfx.unlock(); });
      const up = () => { this.held[k] = false; b.classList.remove('held'); };
      b.addEventListener('pointerup', up);
      b.addEventListener('pointercancel', up);
      b.addEventListener('contextmenu', (e) => e.preventDefault());
      return b;
    };
    // a: pass / tackle   b: shoot / press   c: through / switch   d: sprint
    this.el = h('div', { id: 'pad' },
      stick,
      h('div', { id: 'btns' }, btn('c', 'small'), btn('d', 'small'), btn('a', 'second'), btn('b', '', true)));
    addEventListener('keydown', this.kd);
    addEventListener('keyup', this.ku);
    this.relabel();
  }

  private moveStick(e: PointerEvent) {
    const dx = e.clientX - this.stickCenter.x, dy = e.clientY - this.stickCenter.y;
    const r = 52, len = Math.hypot(dx, dy);
    const k = len > r ? r / len : 1;
    this.knob.style.transform = `translate(${dx * k}px,${dy * k}px)`;
    const m = Math.min(1, len / r);
    this.stick = len < 8 ? { x: 0, y: 0 } : { x: (dx / len) * m, y: (-dy / len) * m };
  }

  private kd = (e: KeyboardEvent) => {
    if (e.repeat) return;
    const k = e.key.toLowerCase();
    this.keys.add(k);
    const map: Record<string, 'a' | 'b' | 'c' | 'd'> = { j: 'a', ' ': 'a', k: 'b', l: 'c', i: 'c', shift: 'd' };
    const b = map[k];
    if (b) { this.held[b] = true; this.pressed[b] = true; e.preventDefault(); }
  };
  private ku = (e: KeyboardEvent) => {
    const k = e.key.toLowerCase();
    this.keys.delete(k);
    const map: Record<string, 'a' | 'b' | 'c' | 'd'> = { j: 'a', ' ': 'a', k: 'b', l: 'c', i: 'c', shift: 'd' };
    const b = map[k];
    if (b) this.held[b] = false;
  };

  relabel() {
    const t = this.defending ? ['SWITCH', 'SPRINT', 'TACKLE', 'PRESS'] : ['THRU', 'SPRINT', 'PASS', 'SHOOT'];
    t.forEach((s, i) => { this.labels[i].textContent = s; });
  }

  setCharge(c: number) { this.fill.style.height = `${Math.round(clamp(c, 0, 1) * 100)}%`; }

  /** The input for one simulation step; button presses are used up by the first step that sees them. */
  read(defending: boolean): MatchInput {
    if (defending !== this.defending) { this.defending = defending; this.relabel(); }
    let x = this.stick.x, y = this.stick.y;
    const K = this.keys;
    if (K.has('a') || K.has('arrowleft')) x -= 1;
    if (K.has('d') || K.has('arrowright')) x += 1;
    if (K.has('w') || K.has('arrowup')) y += 1;
    if (K.has('s') || K.has('arrowdown')) y -= 1;
    const len = Math.hypot(x, y);
    if (len > 1) { x /= len; y /= len; }
    const p = this.pressed;
    const input: MatchInput = {
      ...noInput(),
      move: new V3(x, 0, y),
      sprint: this.held.d,
      pass: !defending && p.a,
      through: !defending && p.c,
      tackle: defending && p.a,
      switch: defending && p.c,
      shootHeld: !defending && this.held.b,
      pressHeld: defending && this.held.b,
    };
    p.a = p.b = p.c = p.d = false;
    return input;
  }

  dispose() {
    removeEventListener('keydown', this.kd);
    removeEventListener('keyup', this.ku);
  }
}

// ================================================================== the match on screen
export class MatchView implements Mode {
  readonly sim: MatchSim;
  private figs: Figure[] = [];
  private controls = new Controls();
  private hud = h('div', { id: 'hud' });
  private root = h('div', null, this.hud, this.controls.el);
  private acc = 0;
  private camPos = new THREE.Vector3();
  private camLook = new THREE.Vector3();
  private setPiece: FreeKickScene | null = null;
  private setPieceWait = 0;
  private ended = false;
  private lastMinute = -1;
  private time = 0;
  private excite = 0;
  private shotAt = -9;
  private overlay = false;
  private watch = new Watch();

  constructor(config: Partial<MatchConfig>, seed: number, private onEnd: (r: MatchResult) => void) {
    this.sim = new MatchSim({ ...config, userControlled: true, holdPauses: true, swipeSetPieces: true }, seed);
    skinBall(BallCatalog.get(save.equipped));
    this.dress();
    showBall(true);
    showTargets([]);
    sfx.crowd(0.5);
    sfx.whistle('long');
    this.camPos.set(0, 18, -30);
    this.camLook.set(0, 0, -52);
    show(this.root);
    this.drawHud();
    hint('Stick or WASD to move · J pass · K shoot (hold) · L through ball · Shift sprint');
    setTimeout(() => hint(''), 5000);
  }

  private dress() {
    this.figs = figures(22);
    const home = this.sim.clubOf(0), away = this.sim.clubOf(1);
    const ak = awayKit(home, away);
    for (const p of this.sim.players) {
      const f = this.figs[p.id];
      if (p.isKeeper) dressFigure(f, p.team === 0 ? home.keeperKit : away.keeperKit, '#1b1f3b', '#ffffff', p.number);
      else if (p.team === 0) dressFigure(f, home.kit, home.shorts, home.trim, p.number, home.stripes);
      else dressFigure(f, ak.shirt, ak.shorts, ak.trim, p.number, ak.stripes);
    }
  }

  private drawHud() {
    const s = this.sim, home = s.clubOf(0), away = s.clubOf(1);
    this.hud.replaceChildren(
      h('div', { class: 'scorebug' },
        h('span', { style: `border-left:6px solid ${home.kit}` }, home.short),
        h('span', { class: 'sc' }, `${s.score[0]} - ${s.score[1]}`),
        h('span', { style: `border-right:6px solid ${away.kit}` }, away.short),
        h('span', { class: 'clk' }, `${s.minute}'`)),
      h('button', { class: 'hud-btn', onclick: () => this.pause() }, 'II'));
  }

  update(dt: number) {
    this.time += dt;
    if (this.setPiece) {
      this.setPiece.update(dt);
      if (this.setPieceWait > 0) {
        this.setPieceWait -= dt;
        if (this.setPieceWait <= 0) this.endSetPiece();
      }
      return;
    }
    if (this.overlay) { this.render(dt); return; }
    const s = this.sim;
    this.acc += dt;
    while (this.acc >= MatchSim.dt) {
      this.acc -= MatchSim.dt;
      const input = this.controls.read(s.userDefending);
      s.step(input);
      for (const e of s.events) this.onEvent(e);
      for (const w of this.watch.step(s, MatchSim.dt)) this.tell([w.moment], w.ours, s.ball.position);
      if (this.handlePhase()) break;
    }
    this.controls.setCharge(s.shootCharge);
    if (s.minute !== this.lastMinute) { this.lastMinute = s.minute; this.drawHud(); }
    this.render(dt);
  }

  /** Reacts to pauses in play. Returns true when stepping should stop this frame. */
  private handlePhase(): boolean {
    const s = this.sim;
    switch (s.phase) {
      case 'goal':
        if (s.phaseTime >= 3) s.continueAfterGoal();
        return false;
      case 'halfTime':
        this.overlay = true;
        this.halfTime();
        return true;
      case 'fullTime':
        if (!this.ended) {
          this.ended = true;
          this.overlay = true;
          setTimeout(() => this.onEnd({ goalsFor: s.score[0], goalsAgainst: s.score[1], sim: s, abandoned: false }), 1800);
        }
        return true;
      case 'swipeSetPiece':
        this.startSetPiece();
        return true;
    }
    return false;
  }

  /** Tells the commentator and the players what happened, and from where it is heard. */
  private tell(moments: string[], ours: boolean, at: V3, club = '') {
    const p = wxyz(at.x, 0, at.z), far = p.distanceTo(this.camPos);
    const right = new THREE.Vector3().setFromMatrixColumn(camera.matrixWorld, 0);
    sfx.say(moments, { ours, club, far, pan: p.sub(this.camPos).dot(right) / Math.max(1, far) });
  }

  private onEvent(e: MatchEvent) {
    const s = this.sim;
    this.tell(...matchMoments(e, s), e.pos, e.kind === 'goal' ? s.clubOf(e.team).name : '');
    switch (e.kind) {
      case 'pass': case 'clearance': case 'header': sfx.pass(); break;
      case 'shot': sfx.kick(0.8); this.shotAt = this.time; break;
      case 'bounce': sfx.bounce(e.value); break;
      case 'goalKick': if (this.time - this.shotAt < 4) sfx.ooh(); break;
      case 'whistle': case 'foul': case 'kickOff': sfx.whistle(); break;
      case 'save': sfx.parried(); break;
      case 'catch': sfx.caught(); break;
      case 'post': sfx.post(); break;
      case 'net': sfx.net(); break;
      case 'goal': {
        if (e.team === 0) sfx.roar(); else sfx.silence();
        const end = e.pos.z > F.halfwayZ ? 0 : 1;
        punchNet(end, F.toEnd(e.pos, end), 15);
        const club = s.clubOf(e.team);
        banner('GOAL!', `${club.name} · ${s.minute}'`, 2400);
        this.excite = e.team === 0 ? 1 : 0.3;
        this.drawHud();
        break;
      }
      case 'halfTime': sfx.whistle('long'); break;
      case 'fullTime': sfx.whistle('end'); break;
      case 'corner': banner('CORNER', '', 900); break;
      case 'penalty': banner('PENALTY!', '', 1200); break;
      case 'freeKick': if (e.team === 0) banner('FREE KICK', '', 900); break;
    }
  }

  private render(dt: number) {
    const s = this.sim;
    for (const p of s.players) {
      const f = this.figs[p.id];
      wxyz(p.pos.x, 0, p.pos.z, f.g.position);
      const sp = Math.hypot(p.vel.x, p.vel.z);
      if (p.isKeeper && p.diveAnim > 0) {
        const worldSide = p.diveSide * (F.defendEnd(p.team) === 0 ? 1 : -1);
        const roll = worldSide * 1.25 * Math.min(1, p.diveAnim * 3);
        f.g.rotation.set(0, heading(p.dir.x, p.dir.z), roll, 'ZYX');
        f.g.position.y = 0.2 + p.diveHeight * 0.8;
        animateFigure(f, 0, dt);
        f.armL.rotation.set(0, 0, -2.8);
        f.armR.rotation.set(0, 0, 2.8);
      } else {
        f.g.rotation.set(0, heading(p.dir.x, p.dir.z), 0, 'XYZ');
        if (p.celebrating) cheerFigure(f, this.time + p.id);
        else {
          animateFigure(f, sp, dt, p.kickAnim > 0 ? Math.min(1, p.kickAnim / 0.3) : 0);
          if (p.holding) { f.armL.rotation.set(-1.3, 0, 0.25); f.armR.rotation.set(-1.3, 0, -0.25); }
          if (p.tackleAnim > 0) { f.body.rotation.x = -0.5; f.legR.rotation.x = -1.2; }
          if (p.headerAnim > 0) f.body.position.y += 0.35 * Math.sin(Math.min(1, p.headerAnim * 3) * Math.PI);
        }
      }
    }
    const b = s.ball;
    drawBall(b.position, b.velocity, dt, b.state.spin.y);
    // The player you control and where your pass is going.
    const me = s.players[s.controlled];
    marker.visible = !!me && (s.phase === 'live' || s.phase === 'restart' || s.phase === 'kickOff');
    if (me) wxyz(me.pos.x, 0.03, me.pos.z, marker.position);
    const pt = s.currentPassTarget;
    passMarker.visible = pt >= 0 && marker.visible;
    if (pt >= 0) wxyz(s.players[pt].pos.x, 0.03, s.players[pt].pos.z, passMarker.position);
    // Broadcast camera: behind your attack, high, following the ball.
    const bp = b.position;
    const fz = clamp(bp.z, -100, -4);
    const fx = clamp(bp.x * 0.55, -20, 20);
    const aspect = camera.aspect;
    const back = aspect < 1 ? 24 : 13.5, high = aspect < 1 ? 20 : 9.5;
    const pos = wxyz(fx, high, fz - back), look = wxyz(fx, 0, fz + 5);
    const k = Math.min(1, dt * 3);
    this.camPos.lerp(pos, k);
    this.camLook.lerp(look, k);
    camera.position.copy(this.camPos);
    camera.fov = aspect < 1 ? 60 : 44;
    camera.updateProjectionMatrix();
    camera.lookAt(this.camLook);
    lightAt(this.camLook);
    this.excite = Math.max(0, this.excite - dt * 0.4);
    crowdExcitement(this.excite, this.time);
    // The crowd gets louder as the ball gets near a goal.
    sfx.crowd(0.5 + 0.5 * clamp((Math.abs(bp.z - F.halfwayZ) - 18) / 24, 0, 1));
  }

  // ---------------------------------------------------------------- set pieces with the swipe
  private startSetPiece() {
    const s = this.sim, sp = s.pendingSetPiece, opp = s.clubOf(1), home = s.clubOf(0);
    const t = clamp((opp.rating - 0.55) / 0.45, 0, 1);
    const keeper = new KeeperBrain({
      reaction: 0.42 - 0.22 * t, diveSpeed: 3.4 + 2.4 * t, slideMax: 1 + 0.5 * t, jumpReach: 0.55,
      errorStd: 0.6 - 0.4 * t, curlRead: 0.5 * t,
    }, clamp(sp.ballPos.x * 0.1, -0.8, 0.8), new Rng((s.time * 1000) >>> 0 || 7));
    const setup = {
      ballStart: new V3(sp.ballPos.x, Pitch.ballRadius, sp.ballPos.z), wind: V3.zero,
      wall: Difficulty.buildWall(sp.ballPos, sp.wallCount), targets: [], keeper,
    };
    const ak = awayKit(home, opp);
    const taker = s.players[sp.taker];
    this.root.classList.add('hide');
    marker.visible = passMarker.visible = false;
    hint(sp.kind === 'penalty' ? 'Penalty! Swipe to shoot.' : 'Free kick! Swipe to curl it over the wall.');
    banner(sp.kind === 'penalty' ? 'PENALTY' : 'FREE KICK', '', 1000);
    this.setPiece = new FreeKickScene(setup, {
      taker: { shirt: home.kit, shorts: home.shorts, trim: home.trim, number: taker?.number ?? 10, stripes: home.stripes },
      wall: ak,
      keeper: { shirt: opp.keeperKit, shorts: '#1b1f3b', trim: '#ffffff' },
    }, (r) => this.setPieceDone(r), canvas);
    this.setPiece.onResult = (r) => sfx.say(sp.kind === 'penalty' && r.isGoal ? ['match.goal'] : kickMoments(r, 0), { far: 12 });
  }

  private outcome: SetPieceOutcome = 'missed';
  private setPieceDone(r: ShotReport) {
    this.outcome = r.isGoal ? 'goal' : r.miss === 'saved' ? 'saved' : 'missed';
    if (!r.isGoal) banner(r.miss === 'saved' ? 'SAVED' : 'MISSED', '', 1000);
    this.setPieceWait = 0.4;
  }

  private endSetPiece() {
    this.setPiece?.dispose();
    this.setPiece = null;
    hint('');
    this.dress();
    this.root.classList.remove('hide');
    this.sim.resolveSetPiece(this.outcome);
    for (const e of this.sim.events) this.onEvent(e);
    this.drawHud();
  }

  // ---------------------------------------------------------------- pauses
  private statsTable() {
    const s = this.sim, st = s.stats;
    const row = (label: string, a: string | number, b: string | number) => h('tr', null, h('td', null, a), h('td', { class: 'l', style: 'text-align:center;color:var(--dim)' }, label), h('td', null, b));
    return h('div', { class: 'panel', style: 'max-width:420px' }, h('table', null, h('tbody', null,
      row('Shots', st.shots[0], st.shots[1]),
      row('On target', st.onTarget[0], st.onTarget[1]),
      row('Possession', `${st.possessionPercent(0)}%`, `${st.possessionPercent(1)}%`),
      row('Corners', st.corners[0], st.corners[1]),
      row('Fouls', st.fouls[0], st.fouls[1]))));
  }

  private halfTime() {
    const s = this.sim;
    show(h('div', { class: 'screen' },
      h('h2', null, 'Half time'),
      h('div', { class: 'big', style: 'font-size:48px;font-weight:800' }, `${s.clubOf(0).short} ${s.score[0]} - ${s.score[1]} ${s.clubOf(1).short}`),
      this.statsTable(),
      h('button', { onclick: () => { this.overlay = false; s.continueAfterHalfTime(); show(this.root); this.drawHud(); } }, 'Second half')));
  }

  private pause() {
    setPaused(true);
    show(h('div', { class: 'screen' },
      h('h2', null, 'Paused'),
      this.statsTable(),
      h('div', { class: 'row' },
        h('button', { onclick: () => { setPaused(false); show(this.root); this.drawHud(); } }, 'Resume'),
        h('button', { class: 'alt', onclick: () => {
          setPaused(false);
          this.ended = true;
          this.onEnd({ goalsFor: this.sim.score[0], goalsAgainst: this.sim.score[1], sim: this.sim, abandoned: true });
        } }, 'Quit match'))));
  }

  /** The full-time screen's stats, for the caller's results screen. */
  stats() { return this.statsTable(); }

  dispose() {
    this.setPiece?.dispose();
    this.controls.dispose();
    marker.visible = passMarker.visible = false;
    crowdExcitement(0, 0);
    hint('');
  }
}
