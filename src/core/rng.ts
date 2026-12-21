/** Small deterministic xorshift32 random source, so kicks, matches and seasons are reproducible. */
export class Rng {
  private state: number;
  constructor(seed: number) {
    this.state = (seed >>> 0) === 0 ? 0x9e3779b9 : seed >>> 0;
  }
  nextUInt(): number {
    let x = this.state;
    x = (x ^ (x << 13)) >>> 0;
    x = (x ^ (x >>> 17)) >>> 0;
    x = (x ^ (x << 5)) >>> 0;
    this.state = x;
    return x;
  }
  /** Uniform number in [0, 1). */
  nextFloat(): number { return (this.nextUInt() >>> 8) / 16777216; }
  range(min: number, max: number): number { return min + (max - min) * this.nextFloat(); }
  /** Whole number in [min, max). */
  int(minInclusive: number, maxExclusive: number): number {
    if (maxExclusive <= minInclusive) return minInclusive;
    return minInclusive + (this.nextUInt() % (maxExclusive - minInclusive));
  }
  chance(p: number): boolean { return this.nextFloat() < p; }
  /** Standard normal sample (Box-Muller). */
  gaussian(): number {
    const u1 = Math.max(this.nextFloat(), 1e-7);
    const u2 = this.nextFloat();
    return Math.sqrt(-2 * Math.log(u1)) * Math.cos(2 * Math.PI * u2);
  }
}
