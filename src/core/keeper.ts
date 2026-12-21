import { V2, V3, clamp, lerp, sign } from './vec';
import { Rng } from './rng';
import { Pitch } from './pitch';
import { BallPhysics, BallState, Capsule, capsule } from './ball';

/** How good a goalkeeper is. */
export interface KeeperSkill {
  /** Seconds after the kick before he moves. */
  reaction: number;
  /** Sideways speed, m/s. */
  diveSpeed: number;
  /** How far from his home spot his hips can travel. */
  slideMax: number;
  /** Extra hip lift for high shots. */
  jumpReach: number;
  /** Standard deviation of his first misread, metres. */
  errorStd: number;
  /** 0 = ignores curl and wind, 1 = reads them perfectly. */
  curlRead: number;
}

export interface KeeperPose { x: number; lift: number; roll: number; dive01: number }

const moveTowards = (from: number, to: number, step: number) =>
  Math.abs(to - from) <= step ? to : from + sign(to - from) * step;

/**
 * A goalkeeper who reacts after a delay, reads the ball's path (curl and wind only as well as his
 * skill allows, plus a misread that fades as the ball arrives) and moves his body within limits.
 */
export class KeeperBrain {
  static readonly hipHeight = 1.0;
  static readonly bodyRadius = 0.24;
  static readonly armRadius = 0.1;
  /** Shots slower than this into his body are caught. */
  static readonly catchSpeed = 22;
  /** Shots slower than this into his hands are caught. */
  static readonly armCatchSpeed = 14;
  static readonly maxRoll = 1.45;
  static readonly rollRate = 7;
  static readonly liftRate = 3.5;
  static readonly diveRate = 5;
  private static readonly predictEvery = 1 / 30;
  private static readonly predictStep = 1 / 240;

  pose: KeeperPose;
  aim: V2;
  reacting = false;
  caught = false;
  private errX = 0;
  private errY = 0;
  private sincePredict = 0;
  private rng: Rng;

  constructor(readonly skill: KeeperSkill, readonly homeX: number, rng?: Rng) {
    this.rng = rng ?? new Rng(1);
    this.pose = { x: homeX, lift: 0, roll: 0, dive01: 0 };
    this.aim = new V2(homeX, KeeperBrain.hipHeight);
  }

  get hip() { return new V3(this.pose.x, KeeperBrain.hipHeight + this.pose.lift, Pitch.keeperLineZ); }
  /** Where a caught ball sits: in front of his chest. */
  get handsCenter() { return this.toWorld(0, 0.4).add(new V3(0, 0, -0.3)); }

  notifyCatch() { this.caught = true; }

  update(timeSinceKick: number, dt: number, ball: BallState, wind: V3) {
    if (this.caught || timeSinceKick < this.skill.reaction) return;
    if (!this.reacting) {
      this.reacting = true;
      this.errX = this.rng.gaussian() * this.skill.errorStd;
      this.errY = this.rng.gaussian() * this.skill.errorStd * 0.5;
      this.sincePredict = KeeperBrain.predictEvery;
    }
    this.sincePredict += dt;
    if (this.sincePredict >= KeeperBrain.predictEvery) {
      this.sincePredict = 0;
      this.predict(ball, wind);
    }
    this.move(dt);
  }

  colliders(): { body: Capsule; arms: Capsule } {
    const body = capsule(this.toWorld(0, -0.9), this.toWorld(0, 0.65), KeeperBrain.bodyRadius);
    const d = this.pose.dive01;
    const ax = lerp(-0.75, 0, d), ay = lerp(0.35, 0.5, d);
    const bx = lerp(0.75, 0, d), by = lerp(0.35, 1.25, d);
    return { body, arms: capsule(this.toWorld(ax, ay), this.toWorld(bx, by), KeeperBrain.armRadius) };
  }

  /** Hip-local (x right, y up) to world, rotated by the roll. */
  toWorld(lx: number, ly: number): V3 {
    const c = Math.cos(this.pose.roll), s = Math.sin(this.pose.roll);
    return this.hip.add(new V3(lx * c + ly * s, -lx * s + ly * c, 0));
  }

  private predict(ball: BallState, wind: V3) {
    if (ball.p.z >= Pitch.keeperLineZ || ball.v.z <= 0.5) return;
    let s: BallState = { p: ball.p, v: ball.v, spin: ball.spin.mul(this.skill.curlRead) };
    const w = wind.mul(this.skill.curlRead);
    const r = Pitch.ballRadius;
    let t = 0;
    let hit = new V2(s.p.x, s.p.y);
    for (let i = 0; i < 240 * 3; i++) {
      let n = BallPhysics.step(s, KeeperBrain.predictStep, w);
      if (n.p.y < r && n.v.y < 0) n = { ...n, p: n.p.withY(r), v: n.v.withY(-n.v.y * 0.55) };
      t += KeeperBrain.predictStep;
      if (n.p.z >= Pitch.keeperLineZ) {
        const u = (Pitch.keeperLineZ - s.p.z) / Math.max(n.p.z - s.p.z, 1e-6);
        hit = new V2(s.p.x + (n.p.x - s.p.x) * u, s.p.y + (n.p.y - s.p.y) * u);
        break;
      }
      if (n.v.z <= 0.1) break;
      s = n;
      hit = new V2(s.p.x, s.p.y);
    }
    const fade = clamp(t / 0.6, 0, 1);
    this.aim = new V2(hit.x + this.errX * fade, clamp(hit.y + this.errY * fade, 0.15, 2.9));
  }

  private move(dt: number) {
    const aim = this.aim;
    const p = this.pose;
    const dive = Math.abs(aim.x - p.x) > 0.45 || aim.y > 2.0 || aim.y < 0.35;
    const lo = this.homeX - this.skill.slideMax, hi = this.homeX + this.skill.slideMax;
    const hipTargetX = clamp(aim.x, lo, hi);
    let liftTarget = 0;
    if (aim.y > 1.7) liftTarget = clamp(aim.y - 1.75, 0, this.skill.jumpReach);
    else if (dive && aim.y < 0.6) liftTarget = -0.55;
    else if (dive) liftTarget = -0.2;
    p.x = clamp(moveTowards(p.x, hipTargetX, this.skill.diveSpeed * dt), lo, hi);
    const liftRate = liftTarget < p.lift ? KeeperBrain.liftRate * 1.3 : KeeperBrain.liftRate;
    p.lift = moveTowards(p.lift, liftTarget, liftRate * dt);
    let rollTarget = 0;
    if (dive) {
      const hip = this.hip;
      rollTarget = clamp(Math.atan2(aim.x - hip.x, aim.y - hip.y), -KeeperBrain.maxRoll, KeeperBrain.maxRoll);
    }
    p.roll = clamp(moveTowards(p.roll, rollTarget, KeeperBrain.rollRate * dt), -KeeperBrain.maxRoll, KeeperBrain.maxRoll);
    p.dive01 = moveTowards(p.dive01, dive ? 1 : 0, KeeperBrain.diveRate * dt);
  }
}
