import { V2, V3 } from '../vec';
import { Rng } from '../rng';
import { Pitch } from '../pitch';
import { BallPhysics, BallState, ball } from '../ball';
import { Club } from './club';
import { MatchField as F } from './field';
import { Formation } from './formation';
import { MatchBall } from './ball';
import { Kicks } from './kicks';
import {
  Footballer, MatchConfig, MatchEvent, MatchEventKind, MatchInput, MatchPhase, MatchStats, RestartInfo, RestartKind,
  SetPiece, SetPieceOutcome, matchConfig, matchEvent, noInput,
} from './types';

const R = Pitch.ballRadius;
const flat = F.flat;
const fd = F.flatDistance;
const normal = (v: V3) => { const l = v.length(); return l > 1e-5 ? v.div(l) : new V3(0, 0, 1); };
const rotateY = (v: V3, a: number) => {
  const c = Math.cos(a), s = Math.sin(a);
  return new V3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
};
const lerpV = (a: V3, b: V3, t: number) => a.add(b.sub(a).mul(t));
const turnToward = (from: V3, to: V3, k: number) => {
  const v = from.add(to.sub(from).mul(Math.min(1, k)));
  const l = v.length();
  return l > 1e-4 ? v.div(l) : to;
};

const cornerAttack = [new V2(-4, -7), new V2(4, -6), new V2(0, -11), new V2(-2, -4), new V2(3, -9.5), new V2(-6, -12)];
const cornerAttackSlots = [2, 3, 6, 7, 9, 10];
const cornerDefend = [new V2(-3, -3), new V2(3, -3), new V2(0, -6), new V2(-5, -8), new V2(5, -8), new V2(0, -10), new V2(-7, -5), new V2(7, -5)];

/**
 * A whole 11-a-side match, stepped at a fixed 1/60 s. Deterministic for a seed: the same inputs give
 * the same match. Team 0 is yours and attacks the goal at z=0; team 1 attacks the goal at z=-105.
 */
export class MatchSim {
  static readonly dt = 1 / 60;
  static readonly jogSpeed = 5.6;
  static readonly sprintSpeed = 7.6;
  private static readonly accel = 16;
  private static readonly goalPause = 3;
  private static readonly halfTimePause = 2.5;
  private static readonly pickupReach = 0.75;
  private static readonly setupTime = 1.2;
  private static readonly aiRestartDelay = 2;
  private static readonly userRestartTimeout = 6;

  readonly config: MatchConfig;
  readonly players: Footballer[] = [];
  readonly ball = new MatchBall();
  readonly score = [0, 0];
  readonly stats = new MatchStats();
  /** What happened during the last step. */
  readonly events: MatchEvent[] = [];
  phase: MatchPhase = 'kickOff';
  phaseTime = 0;
  half = 1;
  /** Seconds played in this half. */
  clock = 0;
  time = 0;
  owner = -1;
  lastTouch = -1;
  restart: RestartInfo = { kind: 'kickOff', team: 0, spot: V3.zero, taker: 0 };
  pendingSetPiece: SetPiece = { kind: 'freeKick', ballPos: V3.zero, wallCount: 0, taker: 0 };

  private ctl = [-1, -1];
  private charge = [0, 0];
  private rng: Rng;
  private rating = [0, 0];
  private skill: number[] = new Array(22).fill(0);
  private firstKickoff = 0;
  private lastGoalTeam = 0;
  private possTeam = -1;
  private passTarget = -1;
  private passPoint = V3.zero;
  private shotLive = false;
  private shotTeam = 0;
  private sinceShot = 10;
  private keeperError = [0, 0];
  private holdTime = [0, 0];
  private idle = [0, 0];
  private chaser = [-1, -1];
  private presser = [-1, -1];
  private cover = [-1, -1];
  private nextDecision: number[] = new Array(22).fill(0);
  private runUntil: number[] = new Array(22).fill(0);
  private runTarget: V3[] = new Array(22).fill(V3.zero);
  private dribbleDir: V3[] = new Array(22).fill(V3.zero);

  static playerId(team: number, slot: number) { return team * Formation.slots + slot; }

  constructor(config: Partial<MatchConfig> | MatchConfig | null, seed: number) {
    this.config = matchConfig(config ?? {});
    this.rng = new Rng(seed >>> 0 === 0 ? 1 : seed >>> 0);
    for (let t = 0; t < 2; t++) {
      const skills = t === 0 ? this.config.homeSkills : this.config.awaySkills;
      const team = (t === 0 ? this.config.home : this.config.away).rating;
      let sum = 0;
      for (let s = 0; s < Formation.slots; s++) {
        let v = skills && s < skills.length ? skills[s] : team;
        v = Number.isNaN(v) ? team : Math.max(0.3, Math.min(1.1, v));
        this.skill[MatchSim.playerId(t, s)] = v;
        sum += v;
      }
      this.rating[t] = sum / Formation.slots;
    }
    for (let t = 0; t < 2; t++)
      for (let s = 0; s < Formation.slots; s++) {
        const p = new Footballer();
        const id = MatchSim.playerId(t, s);
        p.id = id; p.team = t; p.slot = s; p.role = Formation.roleOf(s); p.number = Formation.numberOf(s);
        p.pace = (0.86 + 0.16 * this.skill[id]) * (p.role === 'forward' ? 1.03 : 1);
        this.players.push(p);
      }
    this.firstKickoff = this.rng.chance(0.5) ? 0 : 1;
    this.startKickOff(this.firstKickoff);
  }

  // ------------------------------------------------------------------ queries
  /** How charged the home player's shot is, 0..1, while they hold shoot. */
  get shootCharge() { return this.charge[0]; }
  /** The team 0 player you control; -1 when the AI plays team 0. */
  get controlled() { return this.ctl[0]; }
  set controlled(v: number) { this.ctl[0] = v; }
  controlledOf(team: number) { return this.ctl[team]; }
  /** True when a person plays this team. */
  human(team: number) { return team === 0 ? this.config.userControlled : false; }
  hasBall(team: number) { return this.human(team) && this.owner >= 0 && this.owner === this.ctl[team]; }
  defending(team: number) { return this.owner >= 0 && this.players[this.owner].team === 1 - team; }
  takingRestart(team: number) {
    return this.human(team) && (this.phase === 'restart' || this.phase === 'kickOff')
      && this.restart.team === team && this.restart.taker === this.ctl[team];
  }
  keeper(team: number) { return this.players[MatchSim.playerId(team, 0)]; }
  teamRating(team: number) { return this.rating[team]; }
  skillOf(playerId: number) { return this.skill[playerId]; }
  clubOf(team: number): Club { return team === 0 ? this.config.home : this.config.away; }
  get lastTouchTeam() { return this.lastTouch < 0 ? -1 : this.players[this.lastTouch].team; }
  get possessionTeam() { return this.possTeam; }
  get currentPassTarget() { return this.passTarget; }
  get minute() { return Math.min(45, Math.floor((this.clock / this.config.halfLength) * 45)) + (this.half === 2 ? 45 : 0); }
  get userHasBall() { return this.hasBall(0); }
  get userDefending() { return this.defending(0); }
  get userTakingRestart() { return this.takingRestart(0); }

  // ------------------------------------------------------------------ stepping
  step(input: MatchInput = noInput()) {
    const D = MatchSim.dt;
    this.events.length = 0;
    this.time += D;
    this.phaseTime += D;
    switch (this.phase) {
      case 'goal':
        this.idleStep();
        if (!this.config.holdPauses && this.phaseTime >= MatchSim.goalPause) this.continueAfterGoal();
        return;
      case 'halfTime':
        if (!this.config.holdPauses && this.phaseTime >= MatchSim.halfTimePause) this.continueAfterHalfTime();
        return;
      case 'fullTime':
        this.idleStep();
        return;
      case 'swipeSetPiece':
        if (!this.config.holdPauses && this.phaseTime >= 1) this.resolveSetPiece('missed');
        return;
      case 'kickOff':
        this.stepRestart(this.restart.team === 0 ? input : noInput());
        break;
      case 'restart':
        this.clock += D;
        this.stepRestart(this.restart.team === 0 ? input : noInput());
        break;
      case 'live':
        this.clock += D;
        this.stepLive(input);
        break;
    }
    if (this.clock >= this.config.halfLength && (this.phase === 'live' || this.phase === 'restart')) this.endHalf();
  }

  private stepLive(input: MatchInput) {
    this.sinceShot += MatchSim.dt;
    this.assignRoles();
    if (this.config.userControlled) this.userControl(0, input);
    if (this.phase !== 'live') return;
    for (const p of this.players) {
      if (this.isUser(p)) continue;
      this.think(p);
      if (this.phase !== 'live') return;
    }
    this.keeperStep(0);
    this.keeperStep(1);
    if (this.phase !== 'live') return;
    this.movePlayers();
    this.stepBall();
    if (this.phase !== 'live') return;
    this.checkOut();
    if (this.owner >= 0) this.stats.possession[this.players[this.owner].team] += MatchSim.dt;
  }

  private isUser(p: Footballer) { return this.human(p.team) && p.id === this.ctl[p.team]; }

  private idleStep() {
    for (const p of this.players) { p.target = p.pos; p.targetSpeed = 0; p.sprinting = false; }
    this.movePlayers();
    this.ball.step(MatchSim.dt, null);
  }

  private setPhase(phase: MatchPhase) {
    this.phase = phase;
    this.phaseTime = 0;
    this.charge[0] = this.charge[1] = 0;
  }

  private emit(kind: MatchEventKind, team: number, player: number, pos: V3, value = 0) {
    this.events.push(matchEvent(kind, team, player, pos, value));
  }

  // ------------------------------------------------------------------ continuing from pauses
  continueAfterGoal() {
    if (this.phase !== 'goal') return;
    for (const p of this.players) p.celebrating = false;
    if (this.clock >= this.config.halfLength) this.endHalf();
    else this.startKickOff(1 - this.lastGoalTeam);
  }

  continueAfterHalfTime() {
    if (this.phase !== 'halfTime') return;
    this.half = 2;
    this.clock = 0;
    this.startKickOff(1 - this.firstKickoff);
  }

  /** How your swipe free kick or penalty went. */
  resolveSetPiece(outcome: SetPieceOutcome) {
    if (this.phase !== 'swipeSetPiece') return;
    const taker = this.players[this.pendingSetPiece.taker];
    this.lastTouch = taker.id;
    this.possTeam = 0;
    this.stats.shots[0]++;
    if (outcome === 'goal') {
      this.shotLive = true;
      this.shotTeam = 0;
      this.ball.state = ball(new V3(0, 0.8, 1.2));
      this.scoreGoal(0);
    } else if (outcome === 'saved') {
      this.stats.onTarget[0]++;
      this.startRestart('keeperBall', 1, F.toEnd(new V3(0, 0, -6), F.defendEnd(1)));
    } else {
      this.startRestart('goalKick', 1, F.toEnd(new V3(this.rng.chance(0.5) ? 5 : -5, 0, -F.goalAreaDepth), F.defendEnd(1)));
    }
  }

  // ------------------------------------------------------------------ rules
  private checkOut() {
    const b = this.ball.position;
    for (let end = 0; end < 2; end++) {
      const l = F.toEnd(b, end);
      if (l.z <= 2 * Pitch.postRadius + R) continue;
      if (Math.abs(l.x) < Pitch.goalHalfWidth && l.y < Pitch.goalHeight) { this.scoreGoal(end); return; }
      const attackers = end, defenders = 1 - end;
      const side = l.x >= 0 ? 1 : -1;
      if (this.lastTouchTeam === defenders) {
        this.stats.corners[attackers]++;
        this.startRestart('corner', attackers, F.toEnd(new V3(side * (F.halfWidth - 0.4), 0, -0.4), end));
      } else {
        this.startRestart('goalKick', defenders, F.toEnd(new V3(side * 5, 0, -F.goalAreaDepth), end));
      }
      return;
    }
    if (Math.abs(b.x) > F.halfWidth + R) {
      const team = this.lastTouchTeam === 0 ? 1 : 0;
      this.startRestart('throwIn', team, new V3(Math.sign(b.x) * F.halfWidth, 0, Math.max(F.farGoalZ + 1, Math.min(-1, b.z))));
    }
  }

  private scoreGoal(team: number) {
    this.score[team]++;
    const scorer = this.lastTouchTeam === team ? this.lastTouch : -1;
    this.stats.goals.push({
      team, minute: Math.max(1, Math.min(90, this.minute + 1)), number: scorer >= 0 ? this.players[scorer].number : 0,
    });
    if (this.shotLive && this.shotTeam === team) this.stats.onTarget[team]++;
    this.shotLive = false;
    this.lastGoalTeam = team;
    this.owner = -1;
    this.passTarget = -1;
    for (const p of this.players) { p.holding = false; p.celebrating = p.team === team; }
    this.setPhase('goal');
    this.emit('goal', team, scorer, this.ball.position);
  }

  private endHalf() {
    this.owner = -1;
    for (const p of this.players) p.holding = false;
    if (this.half === 1) {
      this.setPhase('halfTime');
      this.emit('halfTime', -1, -1, this.ball.position);
    } else {
      this.setPhase('fullTime');
      this.emit('fullTime', -1, -1, this.ball.position);
    }
  }

  private awardFoul(fouled: Footballer, fouler: Footballer) {
    this.stats.fouls[fouler.team]++;
    this.emit('foul', fouler.team, fouler.id, fouled.pos);
    const team = fouled.team;
    const end = F.attackEnd(team);
    const spot = flat(fouled.pos);
    if (F.inBox(spot, end)) this.startRestart('penalty', team, F.toEnd(new V3(0, 0, -F.penaltySpot), end));
    else this.startRestart('freeKick', team, F.clampToPitch(spot, 0.5));
  }

  // ------------------------------------------------------------------ movement
  private movePlayers() {
    for (const p of this.players) this.move(p);
    this.separate();
  }

  private move(p: Footballer) {
    const D = MatchSim.dt;
    p.kickCooldown = Math.max(0, p.kickCooldown - D);
    p.tackleCooldown = Math.max(0, p.tackleCooldown - D);
    p.kickAnim = Math.max(0, p.kickAnim - D);
    p.tackleAnim = Math.max(0, p.tackleAnim - D);
    p.headerAnim = Math.max(0, p.headerAnim - D);
    p.diveAnim = Math.max(0, p.diveAnim - D);
    if (p.stun > 0) {
      p.stun = Math.max(0, p.stun - D);
      p.vel = p.vel.mul(Math.exp(-6 * D));
      p.pos = p.pos.add(p.vel.mul(D));
      MatchSim.clampPlayer(p);
      return;
    }
    const to = flat(p.target.sub(p.pos));
    const d = to.length();
    let top = (p.sprinting ? MatchSim.sprintSpeed : MatchSim.jogSpeed) * p.pace;
    if (this.owner === p.id) top *= 0.9;
    if (this.isUser(p) && this.charge[p.team] > 0) top *= 0.6;
    const speed = p.targetSpeed > 0 ? Math.min(p.targetSpeed, top) : top;
    const want = d > 0.15 ? to.div(d).mul(Math.min(speed, d * 3)) : V3.zero;
    let dv = want.sub(p.vel);
    const max = MatchSim.accel * D * (p.isKeeper ? 1.4 : 1);
    const dvl = dv.length();
    if (dvl > max) dv = dv.mul(max / dvl);
    p.vel = p.vel.add(dv);
    p.pos = p.pos.add(p.vel.mul(D));
    MatchSim.clampPlayer(p);
    const sp = p.vel.length();
    const face = sp > 0.5 ? p.vel.div(sp) : flat(this.ball.position.sub(p.pos));
    const fl = face.length();
    if (fl > 1e-3) p.dir = turnToward(p.dir, face.div(fl), (sp > 0.5 ? 10 : 5) * D);
    p.runPhase += sp * D * 1.45;
  }

  private static clampPlayer(p: Footballer) {
    p.pos = new V3(Math.max(-F.halfWidth - 3, Math.min(F.halfWidth + 3, p.pos.x)), 0, Math.max(F.farGoalZ - 3, Math.min(3, p.pos.z)));
    if (!p.pos.isFinite()) p.pos = new V3(0, 0, F.halfwayZ);
    if (!p.vel.isFinite()) p.vel = V3.zero;
  }

  private separate() {
    const min = 0.7;
    const ps = this.players;
    for (let i = 0; i < ps.length; i++)
      for (let j = i + 1; j < ps.length; j++) {
        const a = ps[i], b = ps[j];
        const d = flat(b.pos.sub(a.pos));
        const l = d.length();
        if (l >= min || l < 1e-4) continue;
        const push = d.div(l).mul((min - l) * 0.5);
        a.pos = a.pos.sub(push);
        b.pos = b.pos.add(push);
      }
  }

  // ------------------------------------------------------------------ helpers
  private nearestToBall(team: number, exclude: number): Footballer | null {
    let best: Footballer | null = null, bd = Infinity;
    const b = this.ball.position;
    for (const p of this.players) {
      if (p.team !== team || p.isKeeper || p.id === exclude) continue;
      const d = fd(p.pos, b);
      if (d < bd) { bd = d; best = p; }
    }
    return best;
  }

  private nearestOpponentDistance(p: Footballer) {
    let best = 99;
    for (const o of this.players) if (o.team !== p.team) best = Math.min(best, fd(o.pos, p.pos));
    return best;
  }

  private ballFrom(p: Footballer): V3 {
    if (this.owner === p.id && !p.holding) return new V3(p.pos.x + p.dir.x * 0.45, R, p.pos.z + p.dir.z * 0.45);
    return this.ball.position;
  }

  // ------------------------------------------------------------------ ball play
  private stepBall() {
    if (this.owner >= 0) {
      const o = this.players[this.owner];
      let p: V3;
      if (o.holding) p = new V3(o.pos.x + o.dir.x * 0.35, 1.05, o.pos.z + o.dir.z * 0.35);
      else {
        const lead = 0.5 + o.vel.length() * 0.025;
        p = lerpV(this.ball.state.p, new V3(o.pos.x + o.dir.x * lead, R, o.pos.z + o.dir.z * lead), 0.5).withY(R);
      }
      this.ball.state = { p, v: o.vel, spin: V3.zero };
      return;
    }
    this.ball.step(MatchSim.dt, this.events);
    this.pickup();
  }

  private pickup() {
    const b = this.ball.position;
    if (b.y > 2.5) return;
    const ballSpeed = this.ball.velocity.length();
    let best: Footballer | null = null, bestD = Infinity;
    for (const p of this.players) {
      if (p.isKeeper || !p.canAct || p.kickCooldown > 0) continue;
      const d = fd(p.pos, b);
      if (b.y < 0.9) {
        const reach = p.id === this.passTarget ? 1.0 : MatchSim.pickupReach;
        if (d < reach && d < bestD) { best = p; bestD = d; }
      } else if (d < 0.7 && ballSpeed > 3) {
        this.header(p);
        return;
      }
    }
    if (!best) return;
    const rel = this.ball.velocity.sub(best.vel).length();
    if (rel > 17 && best.id !== this.passTarget) { this.deflect(best); return; }
    this.takeBall(best);
  }

  private takeBall(p: Footballer) {
    const prev = this.possTeam;
    this.owner = p.id;
    this.lastTouch = p.id;
    this.possTeam = p.team;
    this.passTarget = -1;
    this.shotLive = false;
    this.emit('possession', p.team, p.id, this.ball.position, prev !== p.team ? 1 : 0);
    if (this.human(p.team) && !p.isKeeper) this.ctl[p.team] = p.id;
  }

  private deflect(p: Footballer) {
    const s = this.ball.state;
    const v = s.v;
    this.ball.state = {
      ...s,
      v: new V3(-v.x * 0.25 + this.rng.range(-2.5, 2.5), Math.abs(v.y) * 0.3 + 1.5, -v.z * 0.25 + this.rng.range(-2.5, 2.5)),
    };
    this.lastTouch = p.id;
    p.kickCooldown = 0.25;
    this.shotLive = false;
    this.emit('clearance', p.team, p.id, s.p, v.length());
  }

  private header(p: Footballer) {
    p.headerAnim = 0.45;
    const end = F.attackEnd(p.team);
    const l = F.toEnd(this.ball.position, end);
    const dist = Math.hypot(l.x, l.z);
    if (dist < 16 && l.z < -1) {
      const err = 0.6 + (1 - this.skill[p.id]) * 1.2;
      const aimX = this.rng.range(-3, 3) + this.rng.gaussian() * err * 0.5;
      const aimY = this.rng.range(0.3, 2.2) + this.rng.gaussian() * err * 0.4;
      const s = Kicks.shot(this.ball.position, end, aimX, Math.max(0.15, aimY), 0.25, 0);
      this.kickBall(p, s.v, V3.zero, 'header', -1, true);
      return;
    }
    const mate = this.pickReceiver(p, F.forward(p.team), 25);
    const dir = mate ? normal(flat(mate.pos.sub(this.ball.position))) : F.forward(p.team);
    if (mate) this.passPoint = mate.pos;
    this.kickBall(p, dir.mul(10).add(new V3(0, 3.5, 0)), V3.zero, 'header', mate?.id ?? -1);
  }

  private kickBall(p: Footballer, velocity: V3, spin: V3, kind: MatchEventKind, target: number, shot = false) {
    const pos = this.ballFrom(p);
    this.owner = -1;
    p.holding = false;
    this.ball.state = { p: pos, v: velocity, spin };
    p.kickCooldown = 0.3;
    if (kind !== 'header') p.kickAnim = 0.3;
    this.lastTouch = p.id;
    this.possTeam = p.team;
    this.passTarget = target;
    if (shot) {
      this.shotLive = true;
      this.shotTeam = p.team;
      this.sinceShot = 0;
      this.stats.shots[p.team]++;
      const defending = 1 - p.team;
      this.keeperError[defending] = Math.abs(this.rng.gaussian()) * 0.35 * (1.1 - this.skill[this.keeper(defending).id]);
    } else this.shotLive = false;
    if (this.human(p.team) && target >= 0 && !this.players[target].isKeeper) this.ctl[p.team] = target;
    if (p.id === this.ctl[p.team]) this.charge[p.team] = 0;
    this.emit(kind, p.team, p.id, pos, velocity.length());
  }

  private passTo(p: Footballer, to: Footballer, through: boolean, kind: MatchEventKind = 'pass') {
    const from = this.ballFrom(p);
    const d = fd(from, to.pos);
    const dest = through
      ? to.pos.add(F.forward(to.team).mul(5 + d * 0.12)).add(flat(to.vel).mul(0.4))
      : to.pos.add(flat(to.vel).mul(d / 18));
    this.passToPoint(p, F.clampToPitch(dest, 1.5), to.id, kind, false);
  }

  private passToPoint(p: Footballer, dest: V3, target: number, kind: MatchEventKind, loft: boolean) {
    const from = this.ballFrom(p);
    const d = fd(from, dest);
    const pressure = this.nearestOpponentDistance(p) < 2 ? 0.05 : 0;
    const err = 0.02 + (1 - this.skill[p.id]) * 0.1 + pressure;
    const lofted = loft || d > 32 || this.laneBlocked(from, dest, p.team);
    let v: V3;
    if (lofted) v = Kicks.lofted(from, new V3(dest.x, R, dest.z), 0.8 + d * 0.032);
    else {
      const speed = Kicks.groundSpeed(Math.max(1, d), 6) * (1 + this.rng.gaussian() * 0.05);
      v = normal(flat(dest.sub(from))).mul(speed);
    }
    v = rotateY(v, this.rng.gaussian() * err);
    this.passPoint = dest;
    this.kickBall(p, v, V3.zero, kind, target);
    this.passPoint = dest;
  }

  private laneBlocked(from: V3, to: V3, team: number) {
    const seg = flat(to.sub(from));
    const len2 = seg.lengthSq();
    if (len2 < 1) return false;
    for (const o of this.players) {
      if (o.team === team) continue;
      const rel = flat(o.pos.sub(from));
      const t = rel.dot(seg) / len2;
      if (t < 0.15 || t > 0.9) continue;
      if (rel.sub(seg.mul(t)).length() < 1.6) return true;
    }
    return false;
  }

  private shoot(p: Footballer, power: number, aimX: number, aimY: number) {
    const end = F.attackEnd(p.team);
    const from = this.ballFrom(p);
    const l = F.toEnd(from, end);
    const dist = Math.hypot(l.x, l.z);
    const pressure = this.nearestOpponentDistance(p) < 2 ? 1 : 0;
    const err = 0.25 + (1 - this.skill[p.id]) * 0.9 + dist * 0.03 + pressure * 0.35;
    aimX += this.rng.gaussian() * err;
    aimY += this.rng.gaussian() * err * 0.6 + Math.max(0, power - 0.8) * 3;
    const curl = this.rng.range(-0.25, 0.25);
    const s = Kicks.shot(from, end, aimX, Math.max(0.15, aimY), power, curl);
    this.kickBall(p, s.v, s.spin, 'shot', -1, true);
  }

  private tackle(p: Footballer) {
    if (p.tackleCooldown > 0 || !p.canAct) return;
    p.tackleCooldown = 0.8;
    p.tackleAnim = 0.45;
    if (this.owner < 0) return;
    const c = this.players[this.owner];
    if (c.team === p.team) return;
    const d = fd(p.pos, c.pos);
    if (d > 1.7 || c.holding) { p.stun = 0.35; return; }
    const from = d > 1e-3 ? flat(p.pos.sub(c.pos)).div(d) : c.dir.neg();
    const front = c.dir.dot(from);
    const chance = 0.38 + 0.35 * this.skill[p.id] - 0.2 * this.skill[c.id] + 0.22 * front;
    this.emit('tackle', p.team, p.id, c.pos);
    if (this.rng.nextFloat() < chance) {
      this.owner = -1;
      this.lastTouch = p.id;
      this.ball.state = ball(this.ball.position,
        flat(p.dir).mul(3).add(new V3(this.rng.range(-1, 1), 0, this.rng.range(-1, 1))));
      c.stun = 0.4;
      c.kickCooldown = 0.5;
      if (this.rng.chance(0.5)) this.takeBall(p);
      return;
    }
    p.stun = 0.7;
    const foul = front < -0.3 ? 0.6 : front < 0.3 ? 0.25 : 0.1;
    if (this.rng.nextFloat() < foul) this.awardFoul(c, p);
  }

  private pickReceiver(from: Footballer, dir: V3, maxDistance = 45): Footballer | null {
    dir = normal(flat(dir));
    const backwards = dir.dot(F.forward(from.team)) < -0.5;
    let best: Footballer | null = null, bestScore = -Infinity;
    for (const m of this.players) {
      if (m.team !== from.team || m.id === from.id) continue;
      if (m.isKeeper && !backwards) continue;
      const to = flat(m.pos.sub(from.pos));
      const d = to.length();
      if (d < 3 || d > maxDistance) continue;
      const cos = to.div(d).dot(dir);
      if (cos < 0.57) continue;
      const score = cos * 3 - d / 25;
      if (score > bestScore) { bestScore = score; best = m; }
    }
    return best;
  }

  // ------------------------------------------------------------------ keepers
  private keeperStep(team: number) {
    const k = this.keeper(team);
    if (!k.canAct) return;
    const D = MatchSim.dt;
    const end = F.defendEnd(team);
    const r = this.skill[k.id];
    if (k.holding) {
      k.target = k.pos;
      k.targetSpeed = 0;
      this.holdTime[team] += D;
      if (this.holdTime[team] > 1.3) this.keeperDistribute(k);
      return;
    }
    this.holdTime[team] = 0;
    const lb = F.toEnd(this.ball.position, end);
    const lv = F.dirToEnd(this.ball.velocity, end);
    let lk = F.toEnd(k.pos, end);
    let threat = false;
    if (this.owner < 0 && lv.z > 4 && lb.z < lk.z + 0.4 && this.lastTouchTeam !== team) {
      const t = (lk.z - lb.z) / lv.z;
      if (t > 0 && t < 2.2) {
        const px = lb.x + lv.x * t;
        const py = Math.max(R, lb.y + lv.y * t - 0.5 * BallPhysics.gravity * t * t);
        if (Math.abs(px) < Pitch.goalHalfWidth + 1.5 && py < 3.2) {
          threat = true;
          const reaction = 0.36 - 0.16 * r;
          if (this.sinceShot > reaction) {
            const dx = px - lk.x;
            if (Math.abs(dx) > 0.8 && k.diveAnim <= 0) {
              k.diveAnim = 1.0;
              k.diveSide = Math.sign(dx);
              k.diveHeight = Math.max(0, Math.min(1, py / 2.3));
            }
            const diveSpeed = 3.0 + 1.9 * r;
            lk = lk.withX(lk.x + Math.max(-diveSpeed * D, Math.min(diveSpeed * D, dx)));
            k.pos = F.toEnd(new V3(lk.x, 0, lk.z), end);
          }
          k.vel = V3.zero;
          k.target = k.pos;
          k.targetSpeed = 0;
        }
      }
    }
    if (!threat) {
      let target: V3;
      const dist = Math.hypot(lb.x, lb.z);
      const loose = this.owner < 0;
      const inBox = F.inBox(this.ball.position, end);
      if (loose && inBox && lb.y < 2.4 && this.keeperIsNearest(k)) {
        target = new V3(lb.x, 0, Math.min(-0.3, lb.z));
        k.sprinting = true;
      } else {
        let d = Math.max(0.6, Math.min(3.5, 0.6 + dist * 0.05));
        if (this.owner >= 0 && this.players[this.owner].team !== team && inBox && dist < 12) d = Math.min(dist * 0.45, 5);
        const dir = dist > 0.1 ? new V3(lb.x, 0, lb.z).div(dist) : new V3(0, 0, -1);
        target = dir.mul(d);
        target = new V3(Math.max(-3, Math.min(3, target.x)), 0, Math.min(-0.3, target.z));
        k.sprinting = fd(F.toEnd(target, end), k.pos) > 3;
      }
      k.target = F.toEnd(target, end);
      k.targetSpeed = 0;
    }
    this.trySave(k, team, end, lb, lv, lk);
  }

  private keeperIsNearest(k: Footballer) {
    const mine = fd(k.pos, this.ball.position);
    for (const p of this.players) {
      if (p === k || p.team === k.team) continue;
      if (fd(p.pos, this.ball.position) < mine + 0.5) return false;
    }
    return true;
  }

  private trySave(k: Footballer, team: number, end: number, lb: V3, lv: V3, lk: V3) {
    if (this.owner >= 0 || (this.lastTouch === k.id && k.kickCooldown > 0)) return;
    if (!F.inBox(this.ball.position, end) && lb.z < -F.boxDepth) return;
    const r = this.skill[k.id];
    const diving = k.diveAnim > 0;
    const reach = (diving ? 1.15 : 0.8) * (0.85 + 0.25 * r) - (this.shotLive ? this.keeperError[team] : 0);
    const top = diving ? 1.6 + 1.2 * k.diveHeight : 2.45;
    const dz = Math.abs(lb.z - lk.z), dx = Math.abs(lb.x - lk.x);
    if (dz > 0.5 || dx > reach || lb.y > top) return;
    const speed = lv.length();
    let catchChance = (speed < 14 ? 0.95 : speed < 22 ? 0.7 : 0.35) * (0.7 + 0.3 * r);
    if (lb.y > 2.2 || (diving && dx > 1)) catchChance *= 0.5;
    if (this.shotLive && this.shotTeam !== team) this.stats.onTarget[this.shotTeam]++;
    this.shotLive = false;
    if (this.rng.nextFloat() < catchChance) {
      this.owner = k.id;
      k.holding = true;
      this.lastTouch = k.id;
      this.possTeam = team;
      this.passTarget = -1;
      this.emit('catch', team, k.id, this.ball.position, speed);
      return;
    }
    let side = lb.x - lk.x;
    if (Math.abs(side) < 0.1) side = this.rng.chance(0.5) ? 1 : -1;
    const lvNew = new V3(Math.sign(side) * this.rng.range(3, 7), this.rng.range(1, 4), -Math.abs(lv.z) * this.rng.range(0.15, 0.35));
    this.ball.state = { ...this.ball.state, v: F.dirToEnd(lvNew, end), spin: V3.zero };
    this.lastTouch = k.id;
    k.kickCooldown = 0.4;
    this.emit('save', team, k.id, this.ball.position, speed);
  }

  private keeperDistribute(k: Footballer) {
    this.holdTime[k.team] = 0;
    let shortBest: Footballer | null = null, longBest: Footballer | null = null;
    let shortScore = -Infinity, longScore = -Infinity;
    for (const m of this.players) {
      if (m.team !== k.team || m.isKeeper) continue;
      let space = 99;
      for (const o of this.players) if (o.team !== k.team) space = Math.min(space, fd(o.pos, m.pos));
      const d = fd(m.pos, k.pos);
      if (m.role === 'defender' && d < 35 && space > 8) {
        const s = space + this.rng.range(0, 3);
        if (s > shortScore) { shortScore = s; shortBest = m; }
      }
      if (m.role !== 'defender') {
        const s = Math.min(space, 10) + F.depth(m.pos, m.team) * 8 + this.rng.range(0, 3);
        if (s > longScore) { longScore = s; longBest = m; }
      }
    }
    if (shortBest && this.rng.chance(0.6)) this.passTo(k, shortBest, false);
    else if (longBest) this.passToPoint(k, longBest.pos, longBest.id, 'clearance', true);
    else this.clear(k);
  }

  // ------------------------------------------------------------------ your controls
  private userControl(t: number, input: MatchInput) {
    const D = MatchSim.dt;
    if (this.ctl[t] < 0 || this.players[this.ctl[t]].team !== t || this.players[this.ctl[t]].isKeeper)
      this.ctl[t] = this.nearestToBall(t, -1)!.id;
    let c = this.players[this.ctl[t]];
    let move = flat(input.move);
    let m = move.length();
    if (m > 1) { move = move.div(m); m = 1; }
    this.idle[t] = m < 0.15 ? this.idle[t] + D : 0;
    const haveBall = this.owner === c.id;
    const defending = this.defending(t);
    if (!haveBall) {
      const nearest = this.nearestToBall(t, -1);
      if (input.switch) {
        const next = this.nearestToBall(t, c.id);
        if (next) this.ctl[t] = next.id;
      } else if ((defending || this.owner < 0) && this.idle[t] > 0.5 && nearest && nearest.id !== c.id
        && fd(nearest.pos, this.ball.position) + 3 < fd(c.pos, this.ball.position) && nearest.id !== this.passTarget) {
        this.ctl[t] = nearest.id;
      }
      c = this.players[this.ctl[t]];
    }
    if (!c.canAct) return;
    if (input.pressHeld && defending) {
      const carrier = this.players[this.owner];
      c.target = carrier.pos.add(flat(carrier.vel).mul(0.25));
      c.sprinting = true;
      c.targetSpeed = 0;
      if (fd(c.pos, carrier.pos) < 1.1 && c.tackleCooldown <= 0) this.tackle(c);
    } else if (m > 0.1) {
      c.target = c.pos.add(move.mul(4));
      c.sprinting = input.sprint;
      c.targetSpeed = m * (input.sprint ? MatchSim.sprintSpeed : MatchSim.jogSpeed) * c.pace;
    } else {
      c.target = c.pos;
      c.sprinting = false;
      c.targetSpeed = 0;
    }
    if (input.tackle && defending) this.tackle(c);
    if (this.phase !== 'live') return;
    if (haveBall) {
      const aim = m > 0.2 ? move : c.dir;
      if (input.pass || input.through) {
        const to = this.pickReceiver(c, aim);
        if (to) this.passTo(c, to, input.through);
        else this.passToPoint(c, F.clampToPitch(c.pos.add(aim.mul(14)), 1), -1, 'pass', false);
        return;
      }
      if (input.shootHeld) this.charge[t] = Math.min(1, this.charge[t] + D / 0.9);
      else if (this.charge[t] > 0) {
        const power = this.charge[t];
        this.charge[t] = 0;
        this.userShoot(c, power, move, m);
      }
    } else this.charge[t] = 0;
  }

  private userShoot(c: Footballer, power: number, move: V3, stick: number) {
    const end = F.attackEnd(c.team);
    let aimX: number;
    if (stick > 0.2) aimX = Math.max(-3.2, Math.min(3.2, (F.dirToEnd(move, end).x / Math.max(0.2, stick)) * 3.2));
    else aimX = F.toEnd(this.keeper(1 - c.team).pos, end).x > 0 ? -2.4 : 2.4;
    this.shoot(c, 0.2 + 0.8 * power, aimX, 0.3 + power * 1.7);
  }

  // ------------------------------------------------------------------ AI
  private assignRoles() {
    for (let t = 0; t < 2; t++) {
      this.chaser[t] = this.presser[t] = this.cover[t] = -1;
      const user = this.human(t) ? this.ctl[t] : -1;
      if (this.owner >= 0 && this.players[this.owner].team === t) continue;
      const focus = this.owner >= 0 ? this.players[this.owner].pos : this.ball.position.add(flat(this.ball.velocity).mul(0.4));
      let first: Footballer | null = null, second: Footballer | null = null;
      let d1 = Infinity, d2 = Infinity;
      for (const p of this.players) {
        if (p.team !== t || p.isKeeper || !p.canAct) continue;
        const d = fd(p.pos, focus) / p.pace;
        if (d < d1) { second = first; d2 = d1; first = p; d1 = d; }
        else if (d < d2) { second = p; d2 = d; }
      }
      if (!first) continue;
      if (this.owner < 0) { this.chaser[t] = first.id === user ? -1 : first.id; continue; }
      if (first.id === user) this.cover[t] = second?.id ?? -1;
      else {
        this.presser[t] = first.id;
        this.cover[t] = second && second.id !== user ? second.id : -1;
      }
    }
  }

  private think(p: Footballer) {
    if (p.isKeeper || !p.canAct) return;
    const t = p.team;
    if (this.owner === p.id) { this.carrierThink(p); return; }
    p.sprinting = false;
    p.targetSpeed = 0;
    if (this.owner < 0) {
      if (p.id === this.passTarget) { p.target = this.receivePoint(p); p.sprinting = true; return; }
      if (p.id === this.chaser[t]) { p.target = this.interceptPoint(p); p.sprinting = true; return; }
      p.target = Formation.target(t, p.slot, this.ball.position, this.possTeam === t);
      p.sprinting = fd(p.pos, p.target) > 8;
      return;
    }
    const carrier = this.players[this.owner];
    if (carrier.team === t) this.support(p, carrier);
    else this.defend(p, carrier);
  }

  private receivePoint(p: Footballer): V3 {
    const b = this.ball.position;
    if (b.y > 1.2) return this.passPoint;
    const v = flat(this.ball.velocity);
    const s = v.length();
    if (s < 0.5) return flat(b);
    const dir = v.div(s);
    const along = Math.max(0, flat(p.pos.sub(b)).dot(dir));
    return flat(b).add(dir.mul(along));
  }

  private interceptPoint(p: Footballer): V3 {
    const b = flat(this.ball.position);
    const v = flat(this.ball.velocity);
    const speed = MatchSim.sprintSpeed * p.pace;
    for (let i = 0; i <= 20; i++) {
      const tau = i * 0.1;
      const at = b.add(v.mul(tau * Math.max(0.3, 1 - 0.25 * tau)));
      if (fd(p.pos, at) <= speed * tau + 0.5) return F.clampToPitch(at, -1);
    }
    return F.clampToPitch(b.add(v.mul(1.2)), -1);
  }

  private support(p: Footballer, carrier: Footballer) {
    const t = p.team;
    let target = Formation.target(t, p.slot, this.ball.position, true);
    const runner = p.role === 'forward' || p.slot === 5 || p.slot === 8;
    if (runner) {
      if (this.time < this.runUntil[p.id]) {
        target = this.runTarget[p.id];
        p.sprinting = true;
      } else if (F.depth(carrier.pos, t) > 0.3 && F.depth(p.pos, t) > F.depth(carrier.pos, t) - 0.05
        && this.rng.nextFloat() < 0.3 * MatchSim.dt) {
        const line = Math.min(this.lastLineDepth(t) + 0.06, 0.94);
        this.runTarget[p.id] = F.fromTeamFrame(t, F.across(p.pos, t) * 0.8, line);
        this.runUntil[p.id] = this.time + 2.5;
        target = this.runTarget[p.id];
        p.sprinting = true;
      }
    }
    const away = flat(target.sub(carrier.pos));
    const d = away.length();
    if (d < 7 && d > 0.1) target = carrier.pos.add(away.div(d).mul(7));
    p.target = F.clampToPitch(target, 1);
    if (!p.sprinting) p.sprinting = fd(p.pos, p.target) > 10;
  }

  private lastLineDepth(t: number) {
    let best = 0;
    for (const o of this.players) if (o.team !== t && !o.isKeeper) best = Math.max(best, F.depth(o.pos, t));
    return best;
  }

  private defend(p: Footballer, carrier: Footballer) {
    const t = p.team;
    const goal = F.goalCenter(F.defendEnd(t));
    if (p.id === this.presser[t]) {
      const cp = carrier.pos.add(flat(carrier.vel).mul(0.3));
      p.target = cp.add(normal(flat(goal.sub(cp))).mul(0.7));
      const d = fd(p.pos, carrier.pos);
      p.sprinting = d > 3;
      if (d < 1.4 && p.tackleCooldown <= 0 && this.time >= this.nextDecision[p.id]) {
        this.nextDecision[p.id] = this.time + 0.25 + (1 - this.skill[p.id]) * 0.3;
        const will = (0.3 + 0.35 * this.skill[p.id]) * (this.human(t) ? 0.6 : 1);
        if (this.rng.nextFloat() < will) this.tackle(p);
      }
      return;
    }
    if (p.id === this.cover[t]) {
      p.target = carrier.pos.add(normal(flat(goal.sub(carrier.pos))).mul(6));
      p.sprinting = fd(p.pos, p.target) > 4;
      return;
    }
    let target = Formation.target(t, p.slot, this.ball.position, false);
    let mark: Footballer | null = null, md = 9;
    for (const o of this.players) {
      if (o.team === t || o.isKeeper || o.id === this.owner) continue;
      const d = fd(o.pos, target);
      if (d < md) { md = d; mark = o; }
    }
    if (mark) target = mark.pos.add(normal(flat(goal.sub(mark.pos))).mul(1.8));
    p.target = F.clampToPitch(target, 0.5);
    p.sprinting = fd(p.pos, p.target) > 6;
  }

  private carrierThink(p: Footballer) {
    const t = p.team;
    if (this.time < this.nextDecision[p.id]) {
      p.target = F.clampToPitch(p.pos.add(this.dribbleDir[p.id].mul(4)), 1.5);
      return;
    }
    const rating = this.skill[p.id];
    this.nextDecision[p.id] = this.time + 0.25 + (1 - rating) * 0.35 + this.rng.range(0, 0.15);
    const end = F.attackEnd(t);
    const l = F.toEnd(p.pos, end);
    const dist = Math.hypot(l.x, l.z);
    const pressure = this.nearestOpponentDistance(p);
    if (F.depth(p.pos, t) < 0.2 && pressure < 3.5) { this.clear(p); return; }
    if (dist < 27 && Math.abs(l.x) < 17 && l.z < -3) {
      let chance = dist < 11 ? 0.85 : dist < 17 ? 0.55 : dist < 22 ? 0.32 : 0.14;
      if (pressure < 2.5) chance += 0.15;
      if (this.freeAhead(p) > 8) chance += 0.1;
      if (this.rng.nextFloat() < chance) { this.aiShoot(p); return; }
    }
    const { best, through, score } = this.evaluatePasses(p);
    const dribble = Math.min(this.freeAhead(p), 14) * 0.14 + (dist < 30 ? 0.4 : 0);
    if (best && (score > dribble || (pressure < 2 && score > dribble - 1.2))) { this.passTo(p, best, through); return; }
    const dir = this.dribbleDirFor(p);
    this.dribbleDir[p.id] = dir;
    p.target = F.clampToPitch(p.pos.add(dir.mul(4)), 1.5);
    p.sprinting = this.freeAhead(p) > 6;
    p.targetSpeed = 0;
  }

  private aiShoot(p: Footballer) {
    const end = F.attackEnd(p.team);
    const kx = F.toEnd(this.keeper(1 - p.team).pos, end).x;
    let side = kx > 0 ? -1 : 1;
    if (this.rng.chance(0.3)) side = -side;
    this.shoot(p, this.rng.range(0.5, 0.9), side * this.rng.range(1.8, 3.2), this.rng.range(0.3, 2.0));
  }

  private clear(p: Footballer) {
    const t = p.team;
    const dest = F.fromTeamFrame(t, this.rng.range(-22, 22), Math.min(0.85, F.depth(p.pos, t) + this.rng.range(0.3, 0.45)));
    this.passToPoint(p, dest, -1, 'clearance', true);
  }

  private evaluatePasses(p: Footballer): { best: Footballer | null; through: boolean; score: number } {
    let best: Footballer | null = null, bestThrough = false, bestScore = -Infinity;
    const t = p.team;
    const myDepth = F.depth(p.pos, t);
    const pressure = this.nearestOpponentDistance(p);
    for (const m of this.players) {
      if (m.team !== t || m.id === p.id) continue;
      if (m.isKeeper && !(myDepth < 0.35 && pressure < 3)) continue;
      for (let k = 0; k < 2; k++) {
        const through = k === 1;
        if (through && !(this.time < this.runUntil[m.id] || m.vel.dot(F.forward(t)) > 3)) continue;
        let dest = through ? m.pos.add(F.forward(t).mul(6)).add(flat(m.vel).mul(0.4)) : m.pos;
        dest = F.clampToPitch(dest, 1.5);
        const d = fd(p.pos, dest);
        if (d < 5 || d > 40) continue;
        const progress = F.depth(dest, t) - myDepth;
        let lane = 99, space = 99;
        const seg = flat(dest.sub(p.pos));
        const len2 = Math.max(1, seg.lengthSq());
        for (const o of this.players) {
          if (o.team === t) continue;
          space = Math.min(space, fd(o.pos, dest));
          const rel = flat(o.pos.sub(p.pos));
          const u = rel.dot(seg) / len2;
          if (u > 0.05 && u < 1) lane = Math.min(lane, rel.sub(seg.mul(u)).length());
        }
        let score = progress * 6 + Math.min(space, 8) * 0.25 + Math.min(lane, 5) * 0.3 - d * 0.02;
        if (lane < 1.5) score -= 3;
        if (space < 2) score -= 1.5;
        if (F.depth(dest, t) > 0.8) score += 1;
        score += this.rng.range(-0.3, 0.3) * (1.4 - this.skill[p.id]);
        if (score > bestScore) { bestScore = score; best = m; bestThrough = through; }
      }
    }
    return { best, through: bestThrough, score: bestScore };
  }

  private freeAhead(p: Footballer) {
    const fwd = normal(flat(F.goalCenter(F.attackEnd(p.team)).sub(p.pos)));
    let best = 30;
    for (const o of this.players) {
      if (o.team === p.team) continue;
      const rel = flat(o.pos.sub(p.pos));
      const d = rel.length();
      if (d < 0.1 || d > best) continue;
      if (rel.div(d).dot(fwd) > 0.64) best = d;
    }
    return best;
  }

  private dribbleDirFor(p: Footballer): V3 {
    const dir = normal(flat(F.goalCenter(F.attackEnd(p.team)).sub(p.pos)));
    let avoid = V3.zero;
    for (const o of this.players) {
      if (o.team === p.team) continue;
      const rel = flat(o.pos.sub(p.pos));
      const d = rel.length();
      if (d > 6 || d < 0.05 || rel.dot(dir) < 0) continue;
      const side = new V3(dir.z, 0, -dir.x);
      const s = rel.dot(side) > 0 ? -1 : 1;
      avoid = avoid.add(side.mul((s * (6 - d)) / 6));
    }
    if (Math.abs(p.pos.x) > F.halfWidth - 4) avoid = avoid.add(new V3(-Math.sign(p.pos.x), 0, 0));
    return normal(dir.add(avoid.mul(1.2)));
  }

  // ------------------------------------------------------------------ restarts
  private startKickOff(team: number) {
    for (const p of this.players) {
      p.pos = Formation.kickoffSpot(p.team, p.slot, p.team === team);
      p.vel = V3.zero;
      p.dir = F.forward(p.team);
      p.target = p.pos;
      p.stun = 0; p.kickCooldown = 0; p.tackleCooldown = 0;
      p.holding = false; p.celebrating = false;
    }
    const centre = new V3(0, 0, F.halfwayZ);
    this.ball.state = ball(new V3(0, R, F.halfwayZ));
    this.owner = -1;
    this.lastTouch = -1;
    this.passTarget = -1;
    this.shotLive = false;
    this.restart = { kind: 'kickOff', team, spot: centre, taker: MatchSim.playerId(team, Formation.kickoffTaker) };
    for (let t = 0; t < 2; t++)
      if (this.human(t)) this.ctl[t] = team === t ? this.restart.taker : MatchSim.playerId(t, Formation.kickoffTaker);
    this.setPhase('kickOff');
    this.emit('kickOff', team, this.restart.taker, centre);
  }

  private startRestart(kind: RestartKind, team: number, spot: V3) {
    spot = spot.withY(0);
    this.owner = -1;
    for (const p of this.players) p.holding = false;
    this.passTarget = -1;
    this.shotLive = false;
    const taker = this.chooseTaker(kind, team, spot);
    this.restart = { kind, team, spot, taker };
    this.ball.state = ball(new V3(spot.x, R, spot.z));
    if (kind === 'keeperBall') {
      const k = this.players[taker];
      k.pos = spot;
      k.holding = true;
      this.owner = k.id;
      this.lastTouch = k.id;
      this.possTeam = team;
    }
    if (this.human(team) && !this.players[taker].isKeeper) this.ctl[team] = taker;
    if (kind !== 'keeperBall') this.emit(kind as MatchEventKind, team, taker, spot);
    if (this.config.userControlled && this.config.swipeSetPieces && team === 0
      && (kind === 'penalty' || (kind === 'freeKick' && MatchSim.inShootingRange(spot)))) {
      this.pendingSetPiece = {
        kind, ballPos: this.ball.position, taker, wallCount: kind === 'penalty' ? 0 : MatchSim.wallFor(spot),
      };
      this.placeForSetPiece();
      this.setPhase('swipeSetPiece');
      this.emit('setPieceSwipe', 0, taker, this.ball.position);
      return;
    }
    this.setPhase('restart');
  }

  static inShootingRange(spot: V3) {
    const d = Math.hypot(spot.x, spot.z);
    return d < 32 && spot.z < -F.boxDepth + 0.5 && Math.abs(spot.x) < d * 0.7;
  }

  private static wallFor(spot: V3) {
    const d = Math.hypot(spot.x, spot.z);
    return d < 20 ? 4 : d < 26 ? 3 : 2;
  }

  private chooseTaker(kind: RestartKind, team: number, spot: V3): number {
    if (kind === 'kickOff') return MatchSim.playerId(team, Formation.kickoffTaker);
    if (kind === 'goalKick' || kind === 'keeperBall') return MatchSim.playerId(team, 0);
    if (kind === 'penalty') return MatchSim.playerId(team, 10);
    let best = MatchSim.playerId(team, 9), bd = Infinity;
    for (const p of this.players) {
      if (p.team !== team || p.isKeeper) continue;
      const d = fd(p.pos, spot);
      if (d < bd) { bd = d; best = p.id; }
    }
    return best;
  }

  private placeForSetPiece() {
    for (const p of this.players) {
      p.pos = F.clampToPitch(this.restartTarget(p), 0.5);
      p.vel = V3.zero;
      p.target = p.pos;
    }
    const taker = this.players[this.restart.taker];
    taker.pos = this.takePosition();
    taker.dir = normal(flat(this.restart.spot.neg()));
  }

  private aimOf(): V3 {
    const spot = this.restart.spot;
    if (this.restart.kind === 'throwIn') return new V3(-Math.sign(spot.x), 0, 0);
    if (this.restart.kind === 'kickOff')
      return normal(new V3(this.restart.team === 0 ? 1 : -1, 0, 0).sub(F.forward(this.restart.team).mul(0.3)));
    return normal(flat(F.goalCenter(F.attackEnd(this.restart.team)).sub(spot)));
  }

  private takePosition(): V3 {
    const spot = this.restart.spot;
    if (this.restart.kind === 'throwIn') return new V3(spot.x + Math.sign(spot.x) * 0.3, 0, spot.z);
    return spot.sub(this.aimOf().mul(0.55));
  }

  private restartTarget(p: Footballer): V3 {
    const spot = this.restart.spot;
    const attacking = p.team === this.restart.team;
    let t = Formation.target(p.team, p.slot, spot, attacking);
    const kind = this.restart.kind;
    if (kind === 'kickOff') return Formation.kickoffSpot(p.team, p.slot, attacking);
    if (kind === 'corner') {
      const end = F.attackEnd(this.restart.team);
      if (attacking) {
        const i = cornerAttackSlots.indexOf(p.slot);
        if (i >= 0) t = F.toEnd(new V3(cornerAttack[i].x, 0, cornerAttack[i].y), end);
      } else if (!p.isKeeper && p.slot <= 8) {
        const c = cornerDefend[(p.slot - 1) % cornerDefend.length];
        t = F.toEnd(new V3(c.x, 0, c.y), end);
      }
    } else if (kind === 'penalty') {
      const end = F.attackEnd(this.restart.team);
      if (p.isKeeper && !attacking) return F.toEnd(new V3(0, 0, -0.3), end);
      if (F.inBox(t, end)) {
        const l = F.toEnd(t, end);
        t = F.toEnd(new V3(l.x, 0, -F.boxDepth - 2 - (p.slot % 3)), end);
      }
    } else if (kind === 'freeKick') {
      const goal = F.goalCenter(F.attackEnd(this.restart.team));
      if (!attacking && !p.isKeeper && fd(spot, goal) < 30 && p.slot >= 5 && p.slot <= 7) {
        const dir = normal(flat(goal.sub(spot)));
        const side = new V3(dir.z, 0, -dir.x);
        return spot.add(dir.mul(9.15)).add(side.mul((p.slot - 6) * 0.6));
      }
    }
    if (!attacking && kind !== 'throwIn') {
      const away = flat(t.sub(spot));
      const d = away.length();
      if (d < 9.3) t = spot.add((d > 0.1 ? away.div(d) : F.forward(this.restart.team).neg()).mul(9.3));
    }
    return F.clampToPitch(t, 0.5);
  }

  private stepRestart(input: MatchInput) {
    const D = MatchSim.dt;
    const taker = this.players[this.restart.taker];
    for (const p of this.players) {
      if (p === taker) continue;
      p.target = this.restartTarget(p);
      p.targetSpeed = 0;
      p.sprinting = fd(p.pos, p.target) > 4;
    }
    const take = this.takePosition();
    taker.target = take;
    taker.sprinting = true;
    this.movePlayers();
    const hold = taker.holding
      ? new V3(taker.pos.x + taker.dir.x * 0.35, 1.05, taker.pos.z + taker.dir.z * 0.35)
      : new V3(this.restart.spot.x, R, this.restart.spot.z);
    this.ball.state = ball(hold);
    let inPlace = fd(taker.pos, take) < 0.6;
    if (!inPlace && this.phaseTime > 3.5) { taker.pos = take; inPlace = true; }
    if (!inPlace || this.phaseTime < MatchSim.setupTime) return;
    taker.vel = V3.zero;
    taker.target = taker.pos;
    taker.dir = this.aimOf();
    const rt = this.restart.team;
    if (this.takingRestart(rt) && !taker.isKeeper) {
      const move = flat(input.move);
      const aim = move.length() > 0.2 ? normal(move) : taker.dir;
      if (input.pass || input.through) {
        this.goLive();
        this.userRestartKick(taker, aim, input.through, false, 0);
        return;
      }
      if (input.shootHeld) this.charge[rt] = Math.min(1, this.charge[rt] + D / 0.9);
      else if (this.charge[rt] > 0) {
        const power = this.charge[rt];
        this.goLive();
        this.userRestartKick(taker, aim, false, true, power);
        return;
      }
      if (this.phaseTime > MatchSim.userRestartTimeout + MatchSim.setupTime) { this.goLive(); this.aiRestart(taker); }
      return;
    }
    if (this.phaseTime > MatchSim.aiRestartDelay) { this.goLive(); this.aiRestart(taker); }
  }

  private goLive() {
    const k = this.restart.kind;
    if (k === 'kickOff' || k === 'freeKick' || k === 'penalty') this.emit('whistle', this.restart.team, this.restart.taker, this.restart.spot);
    this.setPhase('live');
  }

  private userRestartKick(taker: Footballer, aim: V3, through: boolean, shoot: boolean, power: number) {
    switch (this.restart.kind) {
      case 'throwIn': this.throwBall(taker, this.pickReceiver(taker, aim, 25) ?? this.nearestMate(taker)); return;
      case 'corner': this.cross(taker, this.pickReceiver(taker, aim, 50)); return;
      case 'penalty': this.userShoot(taker, shoot ? power : 0.7, aim, 1); return;
    }
    if (shoot) { this.userShoot(taker, power, aim, 1); return; }
    const to = this.pickReceiver(taker, aim);
    if (to) this.passTo(taker, to, through);
    else this.passToPoint(taker, F.clampToPitch(taker.pos.add(aim.mul(14)), 1), -1, 'pass', false);
  }

  private aiRestart(taker: Footballer) {
    switch (this.restart.kind) {
      case 'kickOff': this.passTo(taker, this.players[MatchSim.playerId(taker.team, 10)], false); return;
      case 'throwIn': this.throwBall(taker, this.bestThrowTarget(taker)); return;
      case 'corner': this.cross(taker, null); return;
      case 'goalKick': case 'keeperBall': this.keeperDistribute(taker); return;
      case 'penalty':
        this.shoot(taker, this.rng.range(0.6, 0.85), (this.rng.chance(0.5) ? 1 : -1) * this.rng.range(1.6, 3.1), this.rng.range(0.3, 1.9));
        return;
      case 'freeKick': {
        const l = F.toEnd(taker.pos, F.attackEnd(taker.team));
        const d = Math.hypot(l.x, l.z);
        if (d < 28 && Math.abs(l.x) < d * 0.6 && this.rng.chance(0.55)) { this.aiShoot(taker); return; }
        const { best, through } = this.evaluatePasses(taker);
        if (best) this.passTo(taker, best, through);
        else this.clear(taker);
      }
    }
  }

  private nearestMate(p: Footballer): Footballer {
    let best: Footballer | null = null, bd = Infinity;
    for (const m of this.players) {
      if (m.team !== p.team || m.id === p.id || m.isKeeper) continue;
      const d = fd(m.pos, p.pos);
      if (d < bd) { bd = d; best = m; }
    }
    return best!;
  }

  private bestThrowTarget(taker: Footballer): Footballer {
    let best: Footballer | null = null, bestScore = -Infinity;
    for (const m of this.players) {
      if (m.team !== taker.team || m.id === taker.id || m.isKeeper) continue;
      const d = fd(m.pos, taker.pos);
      if (d > 22 || d < 4) continue;
      let space = 99;
      for (const o of this.players) if (o.team !== taker.team) space = Math.min(space, fd(o.pos, m.pos));
      const score = Math.min(space, 8) + (F.depth(m.pos, m.team) - F.depth(taker.pos, taker.team)) * 10 + this.rng.range(0, 1.5);
      if (score > bestScore) { bestScore = score; best = m; }
    }
    return best ?? this.nearestMate(taker);
  }

  private throwBall(taker: Footballer, to: Footballer) {
    const from = new V3(this.restart.spot.x, 2.1, this.restart.spot.z);
    const dest = to.pos.add(flat(to.vel).mul(0.5)).add(new V3(0, 0.6, 0));
    const d = fd(from, dest);
    let v = Kicks.lofted(from, dest, 0.45 + d * 0.03);
    const s = v.length();
    if (s > 17) v = v.mul(17 / s);
    this.ball.state = ball(from);
    this.passPoint = dest;
    this.kickBall(taker, v, V3.zero, 'pass', to.id);
    this.passPoint = dest;
  }

  private cross(taker: Footballer, to: Footballer | null) {
    const end = F.attackEnd(taker.team);
    if (!to) {
      let bestD = Infinity;
      const aim = F.toEnd(new V3(this.rng.range(-3, 3), 0, -this.rng.range(6, 10)), end);
      for (const m of this.players) {
        if (m.team !== taker.team || m.id === taker.id || m.isKeeper || !F.inBox(m.pos, end)) continue;
        const d = fd(m.pos, aim) + this.rng.range(0, 3);
        if (d < bestD) { bestD = d; to = m; }
      }
    }
    const dest = (to ? to.pos : F.toEnd(new V3(this.rng.range(-5, 5), 0, -this.rng.range(5, 11)), end)).withY(1.6);
    let v = Kicks.lofted(this.ball.position, dest, 1.25);
    v = rotateY(v, this.rng.gaussian() * (0.02 + (1 - this.skill[taker.id]) * 0.05));
    this.passPoint = dest;
    this.kickBall(taker, v, V3.zero, 'pass', to?.id ?? -1);
    this.passPoint = dest;
  }

  // ------------------------------------------------------------------ test and debugging hooks
  debugPlaceBall(pos: V3, vel: V3, lastTouchPlayer: number) {
    this.setPhase('live');
    this.owner = -1;
    for (const p of this.players) p.holding = false;
    this.ball.state = ball(pos, vel);
    this.lastTouch = lastTouchPlayer;
    this.passTarget = -1;
    this.shotLive = false;
  }

  debugGiveBall(playerId: number) {
    if (this.phase !== 'live') this.setPhase('live');
    const p = this.players[playerId];
    this.ball.state = ball(new V3(p.pos.x + p.dir.x * 0.45, R, p.pos.z + p.dir.z * 0.45));
    this.takeBall(p);
  }

  debugFoul(fouledId: number, foulerId: number) { this.awardFoul(this.players[fouledId], this.players[foulerId]); }

  debugKick(playerId: number, launch: BallState, kind: MatchEventKind) {
    if (this.phase !== 'live') this.setPhase('live');
    const p = this.players[playerId];
    p.pos = flat(launch.p);
    this.owner = -1;
    this.ball.state = launch;
    this.kickBall(p, launch.v, launch.spin, kind, -1, kind === 'shot');
  }
}
