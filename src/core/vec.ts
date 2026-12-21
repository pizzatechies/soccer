/** Small immutable 2D/3D vectors. Every operation returns a new vector, like the value types they replace. */
export class V2 {
  constructor(readonly x = 0, readonly y = 0) {}
  static readonly zero = new V2();
  add(o: V2) { return new V2(this.x + o.x, this.y + o.y); }
  sub(o: V2) { return new V2(this.x - o.x, this.y - o.y); }
  mul(s: number) { return new V2(this.x * s, this.y * s); }
  div(s: number) { return new V2(this.x / s, this.y / s); }
  dot(o: V2) { return this.x * o.x + this.y * o.y; }
  length() { return Math.hypot(this.x, this.y); }
  lengthSq() { return this.x * this.x + this.y * this.y; }
  normalized() { const l = this.length(); return l > 1e-9 ? this.div(l) : V2.zero; }
  dist(o: V2) { return Math.hypot(this.x - o.x, this.y - o.y); }
}

export class V3 {
  constructor(readonly x = 0, readonly y = 0, readonly z = 0) {}
  static readonly zero = new V3();
  static readonly unitY = new V3(0, 1, 0);
  add(o: V3) { return new V3(this.x + o.x, this.y + o.y, this.z + o.z); }
  sub(o: V3) { return new V3(this.x - o.x, this.y - o.y, this.z - o.z); }
  mul(s: number) { return new V3(this.x * s, this.y * s, this.z * s); }
  div(s: number) { return new V3(this.x / s, this.y / s, this.z / s); }
  neg() { return new V3(-this.x, -this.y, -this.z); }
  dot(o: V3) { return this.x * o.x + this.y * o.y + this.z * o.z; }
  cross(o: V3) {
    return new V3(this.y * o.z - this.z * o.y, this.z * o.x - this.x * o.z, this.x * o.y - this.y * o.x);
  }
  length() { return Math.hypot(this.x, this.y, this.z); }
  lengthSq() { return this.x * this.x + this.y * this.y + this.z * this.z; }
  normalized() { const l = this.length(); return l > 1e-9 ? this.div(l) : V3.zero; }
  dist(o: V3) { return Math.hypot(this.x - o.x, this.y - o.y, this.z - o.z); }
  withX(x: number) { return new V3(x, this.y, this.z); }
  withY(y: number) { return new V3(this.x, y, this.z); }
  withZ(z: number) { return new V3(this.x, this.y, z); }
  get(axis: number) { return axis === 0 ? this.x : axis === 1 ? this.y : this.z; }
  set(axis: number, v: number) { return axis === 0 ? this.withX(v) : axis === 1 ? this.withY(v) : this.withZ(v); }
  isFinite() { return Number.isFinite(this.x) && Number.isFinite(this.y) && Number.isFinite(this.z); }
  /** The flat (x, z) part of the vector, as a 2D vector. */
  flat() { return new V2(this.x, this.z); }
}

export const clamp = (v: number, lo: number, hi: number) => Math.max(lo, Math.min(hi, v));
export const clamp01 = (v: number) => (v < 0 ? 0 : v > 1 ? 1 : v);
export const lerp = (a: number, b: number, t: number) => a + (b - a) * t;
export const sign = (v: number) => (v > 0 ? 1 : v < 0 ? -1 : 0);
