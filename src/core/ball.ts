import { V3, clamp } from './vec';

/** The ball at one instant. Spin is angular velocity in rad/s. */
export interface BallState { p: V3; v: V3; spin: V3 }
export const ball = (p = V3.zero, v = V3.zero, spin = V3.zero): BallState => ({ p, v, spin });

/** Free flight of the ball: gravity, air drag (relative to the wind) and Magnus curl. */
export const BallPhysics = {
  gravity: 9.81,
  /** Drag acceleration = -dragK * |v - wind| * (v - wind). */
  dragK: 0.013,
  /** Magnus acceleration = magnusK * (spin x v). */
  magnusK: 0.011,
  maxSpin: 60,
  /** Exponential spin decay rate, per second. */
  spinDecay: 0.25,

  acceleration(s: BallState, wind: V3): V3 {
    const rel = s.v.sub(wind);
    return new V3(0, -BallPhysics.gravity, 0)
      .sub(rel.mul(BallPhysics.dragK * rel.length()))
      .add(s.spin.cross(s.v).mul(BallPhysics.magnusK));
  },

  /** One semi-implicit Euler step of free flight (no collisions). */
  step(s: BallState, dt: number, wind: V3): BallState {
    const v = s.v.add(BallPhysics.acceleration(s, wind).mul(dt));
    return { p: s.p.add(v.mul(dt)), v, spin: s.spin.mul(Math.exp(-BallPhysics.spinDecay * dt)) };
  },
};

/** A line segment with a radius: posts, the bar, wall players and the keeper's body and arms. */
export interface Capsule { a: V3; b: V3; r: number }
export const capsule = (a: V3, b: V3, r: number): Capsule => ({ a, b, r });

export interface Contact { normal: V3; depth: number }

export const Collide = {
  closestPointOnSegment(p: V3, a: V3, b: V3): V3 {
    const ab = b.sub(a);
    const len2 = ab.lengthSq();
    if (len2 < 1e-8) return a;
    const t = clamp(p.sub(a).dot(ab) / len2, 0, 1);
    return a.add(ab.mul(t));
  },

  /** Overlap of a sphere and a capsule, or null. The normal points from the capsule toward the sphere. */
  sphereCapsule(c: V3, r: number, cap: Capsule): Contact | null {
    const q = Collide.closestPointOnSegment(c, cap.a, cap.b);
    const d = c.sub(q);
    const dist = d.length();
    const reach = r + cap.r;
    if (dist >= reach) return null;
    return { normal: dist > 1e-5 ? d.div(dist) : V3.unitY, depth: reach - dist };
  },

  /**
   * Pushes the ball out along the normal and reflects the approaching part of its velocity.
   * Restitution scales the bounce; friction scales the sliding part (1 = frictionless).
   */
  bounce(s: BallState, c: Contact, restitution: number, friction: number): BallState {
    const p = s.p.add(c.normal.mul(c.depth));
    const vn = s.v.dot(c.normal);
    if (vn >= 0) return { ...s, p };
    const normalPart = c.normal.mul(vn);
    const tangent = s.v.sub(normalPart);
    return { ...s, p, v: tangent.mul(friction).sub(normalPart.mul(restitution)) };
  },
};
