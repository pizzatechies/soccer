import { V3 } from '../vec';
import { Pitch } from '../pitch';
import { BallPhysics, BallState, Collide, ball, capsule } from '../ball';
import { MatchField } from './field';
import { MatchEvent, matchEvent } from './types';

/**
 * The ball over the whole pitch: free flight, bouncing and rolling on the grass, and the posts, bars
 * and nets of both goals. Each goal is handled in its own end frame (see MatchField.toEnd).
 */
export class MatchBall {
  static readonly substep = 1 / 240;
  /** Rolling friction: an exponential part per second plus a constant deceleration in m/s². */
  static readonly rollDecay = 0.35;
  static readonly rollFriction = 0.9;

  state: BallState = ball();
  private frameContact = [false, false, false, false, false, false];

  get position() { return this.state.p; }
  get velocity() { return this.state.v; }
  get onGround() { return this.state.p.y <= Pitch.ballRadius + 0.03 && Math.abs(this.state.v.y) < 0.6; }

  step(dt: number, events: MatchEvent[] | null) {
    const n = Math.max(1, Math.round(dt / MatchBall.substep));
    const h = dt / n;
    for (let i = 0; i < n; i++) {
      const prev = this.state;
      this.state = BallPhysics.step(this.state, h, V3.zero);
      this.ground(h, events);
      for (let end = 0; end < 2; end++) {
        const local = MatchField.toEnd(this.state.p, end);
        if (local.z < -4 || local.z > Pitch.netDepth + 1 || Math.abs(local.x) > Pitch.goalHalfWidth + 2) continue;
        let s = MatchField.stateToEnd(this.state, end);
        const p = MatchField.stateToEnd(prev, end);
        s = this.frame(s, end, events);
        s = MatchBall.net(s, p, end, events);
        this.state = MatchField.stateToEnd(s, end);
      }
    }
    if (!this.state.p.isFinite() || !this.state.v.isFinite()) this.state = ball(new V3(0, Pitch.ballRadius, MatchField.halfwayZ));
  }

  private ground(h: number, events: MatchEvent[] | null) {
    const r = Pitch.ballRadius;
    if (this.state.p.y > r) return;
    const p = this.state.p.withY(r);
    let { x: vx, y: vy, z: vz } = this.state.v;
    let spin = this.state.spin;
    if (vy < 0) {
      const impact = -vy;
      if (impact > 2.5) events?.push(matchEvent('bounce', -1, -1, p, impact));
      if (impact > 0.9) { vy = impact * 0.55; vx *= 0.88; vz *= 0.88; } else vy = 0;
    }
    if (Math.abs(vy) < 0.5) {
      const speed = Math.hypot(vx, vz);
      if (speed > 0) {
        const next = speed * Math.exp(-MatchBall.rollDecay * h) - MatchBall.rollFriction * h;
        const k = next > 0 ? next / speed : 0;
        vx *= k; vz *= k;
      }
      spin = spin.mul(Math.exp(-4 * h));
    }
    this.state = { p, v: new V3(vx, vy, vz), spin };
  }

  private frame(s: BallState, end: number, events: MatchEvent[] | null): BallState {
    const px = Pitch.goalHalfWidth + Pitch.postRadius;
    const barY = Pitch.goalHeight + Pitch.postRadius;
    const pz = Pitch.postRadius;
    const caps = [
      capsule(new V3(-px, 0, pz), new V3(-px, barY, pz), Pitch.postRadius),
      capsule(new V3(px, 0, pz), new V3(px, barY, pz), Pitch.postRadius),
      capsule(new V3(-px, barY, pz), new V3(px, barY, pz), Pitch.postRadius),
    ];
    for (let i = 0; i < 3; i++) {
      const slot = end * 3 + i;
      const c = Collide.sphereCapsule(s.p, Pitch.ballRadius, caps[i]);
      if (c) {
        if (!this.frameContact[slot]) events?.push(matchEvent('post', end, -1, MatchField.toEnd(s.p, end), s.v.length()));
        this.frameContact[slot] = true;
        const b = Collide.bounce(s, c, 0.6, 0.9);
        s = { ...b, spin: b.spin.mul(0.5) };
      } else this.frameContact[slot] = false;
    }
    return s;
  }

  private static net(s: BallState, prev: BallState, end: number, events: MatchEvent[] | null): BallState {
    const px = Pitch.goalHalfWidth + Pitch.postRadius;
    const barY = Pitch.goalHeight + Pitch.postRadius;
    const front = Pitch.postRadius, back = Pitch.netDepth;
    s = MatchBall.netPlane(s, prev, end, events, 2, back, 0, -px, px, 1, 0, barY);
    s = MatchBall.netPlane(s, prev, end, events, 0, -px, 2, front, back, 1, 0, barY);
    s = MatchBall.netPlane(s, prev, end, events, 0, px, 2, front, back, 1, 0, barY);
    return MatchBall.netPlane(s, prev, end, events, 1, barY, 0, -px, px, 2, front, back);
  }

  private static netPlane(s: BallState, prev: BallState, end: number, events: MatchEvent[] | null, axis: number, value: number,
    axisU: number, minU: number, maxU: number, axisV: number, minV: number, maxV: number): BallState {
    const r = Pitch.ballRadius;
    const p = s.p;
    const dist = p.get(axis) - value;
    if (Math.abs(dist) >= r) return s;
    const u = p.get(axisU), w = p.get(axisV);
    if (u < minU - r * 0.5 || u > maxU + r * 0.5 || w < minV - r * 0.5 || w > maxV + r * 0.5) return s;
    const before = prev.p.get(axis) - value;
    const side = before !== 0 ? Math.sign(before) : dist !== 0 ? Math.sign(dist) : -1;
    const normal = V3.zero.set(axis, side);
    let out: BallState = { ...s, p: p.set(axis, value + side * r) };
    const vn = out.v.dot(normal);
    if (vn < 0) {
      const speed = out.v.length();
      const tangent = out.v.sub(normal.mul(vn));
      out = { ...out, v: tangent.mul(0.35).sub(normal.mul(vn * 0.03)), spin: out.spin.mul(0.3) };
      if (speed > 2) events?.push(matchEvent('net', end, -1, MatchField.toEnd(out.p, end), speed));
    }
    return out;
  }
}
