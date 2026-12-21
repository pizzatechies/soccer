import { V2, V3, clamp, clamp01 } from './vec';
import { Pitch } from './pitch';
import { BallPhysics, BallState } from './ball';

const simStep = 1 / 240;
const iterations = 14;

/** Where the ball crosses the plane z = planeZ in free flight with no wind; y may go below the grass. */
function crossingAt(s: BallState, planeZ: number): V2 {
  for (let i = 0; i < 240 * 5; i++) {
    const n = BallPhysics.step(s, simStep, V3.zero);
    if (n.p.z >= planeZ) {
      const u = (planeZ - s.p.z) / Math.max(n.p.z - s.p.z, 1e-6);
      return new V2(s.p.x + (n.p.x - s.p.x) * u, s.p.y + (n.p.y - s.p.y) * u);
    }
    if (n.v.z <= 0.01) break;
    s = n;
  }
  return new V2(s.p.x, -10);
}

function launch(p: V3, speed: number, yaw: number, pitch: number, spin: V3): BallState {
  const cp = Math.cos(pitch);
  return { p, v: new V3(Math.sin(yaw) * cp, Math.sin(pitch), Math.cos(yaw) * cp).mul(speed), spin };
}

/**
 * Finds the launch that carries the ball from its spot to the aimed point on the goal plane (z = 0),
 * accounting for drag and the requested curl but not wind (the player reads the wind).
 */
export const ShotSolver = {
  minSpeed: 15,
  maxSpeed: 32,
  maxPitch: 0.75,

  speedFor(power01: number) { return ShotSolver.minSpeed + (ShotSolver.maxSpeed - ShotSolver.minSpeed) * clamp01(power01); },

  /** Keeps an aim point sane: on the goal plane, within 10 m sideways, between the grass and 6 m up. */
  clampTarget(t: V3): V3 {
    if (!Number.isFinite(t.x) || !Number.isFinite(t.y)) return new V3(0, 1.2, 0);
    return new V3(clamp(t.x, -10, 10), clamp(t.y, Pitch.ballRadius, 6), 0);
  },

  spinFor(curl: number): V3 {
    const c = clamp(Number.isFinite(curl) ? curl : 0, -1, 1);
    return new V3(0, -c * BallPhysics.maxSpin, 0);
  },

  solve(ballPos: V3, target: V3, speed: number, curl: number): BallState {
    const spin = ShotSolver.spinFor(curl);
    const dx = target.x - ballPos.x, dz = target.z - ballPos.z;
    const dist = Math.hypot(dx, dz);
    let yaw = Math.atan2(dx, Math.max(dz, 0.01));
    let pitch = 0.12;
    if (dz > 0.5 && speed > 0.1) {
      for (let i = 0; i < iterations; i++) {
        const hit = crossingAt(launch(ballPos, speed, yaw, pitch, spin), target.z);
        const ex = target.x - hit.x, ey = target.y - hit.y;
        if (Math.abs(ex) < 0.01 && Math.abs(ey) < 0.01) break;
        yaw += ex / dist;
        pitch = clamp(pitch + ey / dist, 0, ShotSolver.maxPitch);
      }
    }
    return launch(ballPos, speed, yaw, pitch, spin);
  },

  crossingAt,
};
