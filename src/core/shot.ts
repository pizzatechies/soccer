import { V2, V3 } from './vec';
import { Pitch } from './pitch';
import { BallPhysics, BallState, Capsule, Collide, ball, capsule } from './ball';
import { KeeperBrain } from './keeper';

export interface WallPlayer { x: number; z: number }
export interface Target { x: number; y: number; radius: number }

/** Everything about one free kick before it is taken. */
export interface ShotSetup {
  ballStart: V3;
  wind: V3;
  wall: WallPlayer[];
  targets: Target[];
  keeper: KeeperBrain | null;
}
export const shotSetup = (o: Partial<ShotSetup> = {}): ShotSetup => ({
  ballStart: o.ballStart ?? new V3(0, Pitch.ballRadius, -20),
  wind: o.wind ?? V3.zero,
  wall: o.wall ?? [],
  targets: o.targets ?? [],
  keeper: o.keeper ?? null,
});

export type ShotEventKind =
  | 'kick' | 'post' | 'crossbar' | 'keeperParry' | 'keeperCatch' | 'wallBlock'
  | 'bounce' | 'goal' | 'netHit' | 'wide' | 'over';
export interface ShotEvent { kind: ShotEventKind; position: V3; speed: number; time: number }

export type MissKind = 'none' | 'saved' | 'blocked' | 'post' | 'wide' | 'over' | 'short';

export interface ShotReport {
  isGoal: boolean;
  miss: MissKind;
  /** Where the ball crossed the goal-mouth plane (x, y), if it did. */
  crossing: V2 | null;
  speedAtLine: number;
  /** Greatest sideways bend of the path from the straight line, metres. */
  curlBend: number;
  /** Index of the target the goal went through, or -1. */
  targetHit: number;
  touchedPost: boolean;
  touchedKeeper: boolean;
  hitWall: boolean;
}

export class ShotSimulator {
  static readonly substep = 1 / 480;
  static readonly timeLimit = 4;
  static readonly goalLineDepth = 2 * Pitch.postRadius;
  static readonly wallRadius = 0.24;
  static readonly wallLow = 0.3;
  static readonly wallHigh = 1.55;
  static readonly jumpStart = 0.12;
  static readonly jumpTime = 0.55;
  static readonly jumpHeight = 0.4;
  static readonly stopSpeed = 1.2;

  readonly setup: ShotSetup;
  readonly report: ShotReport = {
    isGoal: false, miss: 'none', crossing: null, speedAtLine: 0, curlBend: 0, targetHit: -1,
    touchedPost: false, touchedKeeper: false, hitWall: false,
  };
  readonly events: ShotEvent[] = [];
  ball: BallState;
  time = 0;
  kicked = false;
  resolved = false;
  resolvedAt = 0;
  ballHeld = false;
  private trail: V2[] = [];
  private frameContact = [false, false, false];
  private start = V3.zero;
  private acc = 0;
  private stepN = 0;
  private crossedFront = false;
  private frontTarget = -1;
  private wallContact = false;
  private keeperContact = false;
  private netHit = false;

  constructor(setup?: ShotSetup) {
    this.setup = setup ?? shotSetup();
    this.ball = ball(this.setup.ballStart);
  }

  get keeper() { return this.setup.keeper; }

  static wallJump(t: number): number {
    const S = ShotSimulator;
    if (t < S.jumpStart || t > S.jumpStart + S.jumpTime) return 0;
    return S.jumpHeight * Math.sin((Math.PI * (t - S.jumpStart)) / S.jumpTime);
  }

  wallCapsule(i: number): Capsule {
    const p = this.setup.wall[i];
    const j = this.kicked ? ShotSimulator.wallJump(this.time) : 0;
    const S = ShotSimulator;
    return capsule(new V3(p.x, S.wallLow + j, p.z), new V3(p.x, S.wallHigh + j, p.z), S.wallRadius);
  }

  kick(launch: BallState) {
    if (this.kicked) return;
    if (!launch.p.isFinite() || !launch.v.isFinite() || !launch.spin.isFinite()) launch = ball(this.setup.ballStart);
    this.kicked = true;
    this.ball = launch;
    this.start = launch.p;
    this.trail.push(this.start.flat());
    this.addEvent('kick', launch.v.length());
  }

  advance(dt: number) {
    if (!this.kicked || dt <= 0) return;
    this.acc += Math.min(dt, 0.1);
    while (this.acc >= ShotSimulator.substep) {
      this.acc -= ShotSimulator.substep;
      this.stepOnce(ShotSimulator.substep);
    }
  }

  /** Runs the whole shot to its end (for tests and the solver's checks). */
  runToEnd() {
    while (!this.resolved && this.time < ShotSimulator.timeLimit + 0.5) this.advance(0.05);
  }

  private stepOnce(h: number) {
    this.time += h;
    this.stepN++;
    const keeper = this.setup.keeper;
    keeper?.update(this.time, h, this.ball, this.setup.wind);
    if (this.ballHeld && keeper) {
      this.ball = ball(keeper.handsCenter);
      this.settle();
      return;
    }
    const prev = this.ball;
    this.ball = BallPhysics.step(this.ball, h, this.setup.wind);
    this.ground(h);
    this.frame();
    this.net(prev);
    this.wallHits();
    this.keeperHits(keeper);
    if (!this.crossedFront && this.stepN % 4 === 0) this.trail.push(this.ball.p.flat());
    this.lines(prev);
    this.settle();
  }

  private ground(h: number) {
    const r = Pitch.ballRadius;
    if (this.ball.p.y > r) return;
    const p = this.ball.p.withY(r);
    let { x: vx, y: vy, z: vz } = this.ball.v;
    let spin = this.ball.spin;
    if (vy < 0) {
      const impact = -vy;
      if (impact > 2.5) this.addEvent('bounce', impact);
      if (impact > 0.9) { vy = impact * 0.55; vx *= 0.9; vz *= 0.9; } else vy = 0;
    }
    if (Math.abs(vy) < 0.5) {
      const roll = Math.exp(-0.8 * h);
      vx *= roll; vz *= roll;
      spin = spin.mul(Math.exp(-4 * h));
    }
    this.ball = { p, v: new V3(vx, vy, vz), spin };
  }

  private frame() {
    const px = Pitch.goalHalfWidth + Pitch.postRadius;
    const barY = Pitch.goalHeight + Pitch.postRadius;
    const pz = Pitch.postRadius;
    const caps = [
      capsule(new V3(-px, 0, pz), new V3(-px, barY, pz), Pitch.postRadius),
      capsule(new V3(px, 0, pz), new V3(px, barY, pz), Pitch.postRadius),
      capsule(new V3(-px, barY, pz), new V3(px, barY, pz), Pitch.postRadius),
    ];
    caps.forEach((cap, i) => {
      const c = Collide.sphereCapsule(this.ball.p, Pitch.ballRadius, cap);
      if (c) {
        if (!this.frameContact[i]) this.addEvent(i === 2 ? 'crossbar' : 'post', this.ball.v.length());
        this.frameContact[i] = true;
        this.report.touchedPost = true;
        const b = Collide.bounce(this.ball, c, 0.6, 0.9);
        this.ball = { ...b, spin: b.spin.mul(0.5) };
      } else this.frameContact[i] = false;
    });
  }

  private net(prev: BallState) {
    const px = Pitch.goalHalfWidth + Pitch.postRadius;
    const barY = Pitch.goalHeight + Pitch.postRadius;
    const front = Pitch.postRadius, back = Pitch.netDepth;
    this.netPlane(prev, 2, back, 0, -px, px, 1, 0, barY);
    this.netPlane(prev, 0, -px, 2, front, back, 1, 0, barY);
    this.netPlane(prev, 0, px, 2, front, back, 1, 0, barY);
    this.netPlane(prev, 1, barY, 0, -px, px, 2, front, back);
  }

  private netPlane(prev: BallState, axis: number, value: number, axisU: number, minU: number, maxU: number,
    axisV: number, minV: number, maxV: number) {
    const r = Pitch.ballRadius;
    const p = this.ball.p;
    const dist = p.get(axis) - value;
    if (Math.abs(dist) >= r) return;
    const u = p.get(axisU), w = p.get(axisV);
    if (u < minU - r * 0.5 || u > maxU + r * 0.5 || w < minV - r * 0.5 || w > maxV + r * 0.5) return;
    const before = prev.p.get(axis) - value;
    const side = before !== 0 ? Math.sign(before) : dist !== 0 ? Math.sign(dist) : -1;
    const normal = V3.zero.set(axis, side);
    let next = { ...this.ball, p: p.set(axis, value + side * r) };
    const v = next.v;
    const vn = v.dot(normal);
    if (vn < 0) {
      const speed = v.length();
      const tangent = v.sub(normal.mul(vn));
      next = { ...next, v: tangent.mul(0.35).sub(normal.mul(vn * 0.08)), spin: next.spin.mul(0.3) };
      if (!this.netHit && speed > 2) {
        this.netHit = true;
        this.ball = next;
        this.addEvent('netHit', speed);
      }
    }
    this.ball = next;
  }

  private wallHits() {
    let touching = false;
    for (let i = 0; i < this.setup.wall.length; i++) {
      const c = Collide.sphereCapsule(this.ball.p, Pitch.ballRadius, this.wallCapsule(i));
      if (!c) continue;
      touching = true;
      if (!this.wallContact) this.addEvent('wallBlock', this.ball.v.length());
      this.report.hitWall = true;
      const b = Collide.bounce(this.ball, c, 0.3, 0.6);
      this.ball = { ...b, spin: b.spin.mul(0.3) };
    }
    this.wallContact = touching;
  }

  private keeperHits(keeper: KeeperBrain | null) {
    if (!keeper) return;
    const { body, arms } = keeper.colliders();
    const hitBody = Collide.sphereCapsule(this.ball.p, Pitch.ballRadius, body);
    const hitArms = hitBody ? null : Collide.sphereCapsule(this.ball.p, Pitch.ballRadius, arms);
    const c = hitBody ?? hitArms;
    if (!c) { this.keeperContact = false; return; }
    this.report.touchedKeeper = true;
    const speed = this.ball.v.length();
    const catchLimit = hitBody ? KeeperBrain.catchSpeed : KeeperBrain.armCatchSpeed;
    if (!this.resolved && !this.keeperContact && speed < catchLimit) {
      this.ballHeld = true;
      keeper.notifyCatch();
      this.addEvent('keeperCatch', speed);
      this.ball = ball(keeper.handsCenter);
      this.resolveMiss('saved');
      return;
    }
    if (!this.keeperContact) this.addEvent('keeperParry', speed);
    this.keeperContact = true;
    if (hitArms && speed > 28) {
      // Fingertips: takes the edge off a rocket but may not stop it.
      this.ball = { ...this.ball, p: this.ball.p.add(c.normal.mul(c.depth)), v: this.ball.v.mul(0.75).add(c.normal.mul(2.5)) };
    } else {
      const b = Collide.bounce(this.ball, c, 0.3, 0.5);
      this.ball = { ...b, v: b.v.add(c.normal.mul(3)) };
    }
    this.ball = { ...this.ball, spin: this.ball.spin.mul(0.3) };
  }

  private lines(prev: BallState) {
    const a = prev.p, b = this.ball.p;
    if (!this.crossedFront && a.z < 0 && b.z >= 0) {
      this.crossedFront = true;
      const u = -a.z / Math.max(b.z - a.z, 1e-6);
      const cross = new V2(a.x + (b.x - a.x) * u, a.y + (b.y - a.y) * u);
      this.report.crossing = cross;
      this.report.speedAtLine = this.ball.v.length();
      this.report.curlBend = this.bend(cross.x);
      const i = this.setup.targets.findIndex(
        (t) => cross.dist(new V2(t.x, t.y)) <= t.radius + Pitch.ballRadius * 0.5);
      this.frontTarget = i;
    }
    const gz = ShotSimulator.goalLineDepth + Pitch.ballRadius;
    if (this.resolved || !(a.z < gz && b.z >= gz)) return;
    if (Math.abs(b.x) <= Pitch.goalHalfWidth && b.y <= Pitch.goalHeight) {
      this.report.isGoal = true;
      this.report.miss = 'none';
      this.report.targetHit = this.frontTarget;
      this.addEvent('goal', this.ball.v.length());
      this.resolve();
    } else {
      const wide = Math.abs(b.x) > Pitch.goalHalfWidth;
      this.addEvent(wide ? 'wide' : 'over', this.ball.v.length());
      this.resolveMiss(wide ? 'wide' : 'over');
    }
  }

  private settle() {
    if (this.resolved) return;
    const p = this.ball.p;
    const onGround = p.y <= Pitch.ballRadius + 0.02;
    if (onGround && this.ball.v.length() < ShotSimulator.stopSpeed) this.resolveMiss('short');
    else if (p.z < this.start.z - 6) this.resolveMiss('short');
    else if (Math.abs(p.x) > 30 || p.z > 8) this.resolveMiss('wide');
    else if (this.time >= ShotSimulator.timeLimit) this.resolveMiss('short');
  }

  private resolveMiss(fallback: MissKind) {
    let kind = fallback;
    if (this.report.touchedKeeper) kind = 'saved';
    else if (this.report.hitWall) kind = 'blocked';
    else if (this.report.touchedPost) kind = 'post';
    this.report.isGoal = false;
    this.report.miss = kind;
    this.report.targetHit = -1;
    this.resolve();
  }

  private resolve() { this.resolved = true; this.resolvedAt = this.time; }

  private bend(crossX: number): number {
    const s = this.start.flat();
    const d = new V2(crossX, 0).sub(s);
    const len = d.length();
    if (len < 1e-3) return 0;
    let best = 0;
    for (const p of this.trail) {
      const q = p.sub(s);
      best = Math.max(best, Math.abs(d.x * q.y - d.y * q.x) / len);
    }
    return best;
  }

  private addEvent(kind: ShotEventKind, speed: number) {
    this.events.push({ kind, position: this.ball.p, speed, time: this.time });
  }
}
