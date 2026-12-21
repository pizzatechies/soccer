import { V2, V3, clamp, clamp01, lerp, sign } from './vec';
import { Rng } from './rng';
import { Pitch } from './pitch';
import { KeeperBrain, KeeperSkill } from './keeper';
import { ShotSetup, Target, WallPlayer } from './shot';

/** One kick's challenge: where the ball sits and what stands between it and the net. */
export interface KickPlan {
  ballPos: V3;
  wallCount: number;
  keeper: KeeperSkill;
  keeperHomeX: number;
  targets: Target[];
  wind: V3;
}

/** The difficulty curve: everything gets harder as the run's goals pile up. */
export const Difficulty = {
  fullDifficultyGoals: 25,
  wallSpacing: 0.55,
  targetRadius: 0.5,
  /** The first few kicks are open, so a new player scores before meeting a wall. */
  firstWallGoals: 4,

  plan(goals: number, rng: Rng): KickPlan {
    const t = clamp01(goals / Difficulty.fullDifficultyGoals);
    const distance = clamp(lerp(16, 30, t) + rng.range(-1.5, 1.5), 14, 32);
    const maxAngle = (lerp(0, 35, t) * Math.PI) / 180;
    const angle = maxAngle > 0 ? rng.range(-maxAngle, maxAngle) : 0;
    const ballPos = new V3(distance * Math.sin(angle), Pitch.ballRadius, -distance * Math.cos(angle));
    const wallCount = Difficulty.wallCountFor(goals);
    const keeper: KeeperSkill = {
      reaction: lerp(0.5, 0.16, t),
      diveSpeed: lerp(2.6, 6, t),
      slideMax: lerp(0.8, 1.5, t),
      jumpReach: 0.55,
      errorStd: lerp(0.8, 0.15, t),
      curlRead: lerp(0, 0.6, t),
    };
    // The keeper edges toward the ball's side, and back toward the far post when a wall guards the near one.
    let home = clamp(ballPos.x * 0.12, -0.9, 0.9);
    if (wallCount > 0 && Math.abs(ballPos.x) > 0.5) home -= sign(ballPos.x) * 0.4;
    const targets: Target[] = [];
    const n = goals >= 10 ? 2 : goals >= 3 ? 1 : 0;
    const corners = [new V2(-3.1, 1.95), new V2(3.1, 1.95), new V2(-3.1, 0.5), new V2(3.1, 0.5)];
    for (let i = 0; i < n; i++) {
      const pick = rng.int(0, corners.length);
      targets.push({ x: corners[pick].x, y: corners[pick].y, radius: Difficulty.targetRadius });
      corners.splice(pick, 1);
    }
    let wind = V3.zero;
    if (goals >= 12) {
      const speed = rng.range(1, lerp(2, 6, t));
      wind = new V3(rng.chance(0.5) ? speed : -speed, 0, 0);
    }
    return { ballPos, wallCount, keeper, keeperHomeX: clamp(home, -1.2, 1.2), targets, wind };
  },

  wallCountFor(goals: number): number {
    if (goals < Difficulty.firstWallGoals) return 0;
    return Math.min(5, 2 + Math.floor((goals - Difficulty.firstWallGoals) / 4));
  },

  /**
   * A wall 9.15 m from the ball, square to the line to the goal's centre, its outer man on the
   * line from the ball to the near post and the rest stepping across toward the far post.
   */
  buildWall(ballPos: V3, count: number): WallPlayer[] {
    const wall: WallPlayer[] = [];
    if (count <= 0) return wall;
    const b = new V2(ballPos.x, ballPos.z);
    const dir = b.mul(-1).normalized();
    const right = new V2(dir.y, -dir.x);
    const center = b.add(dir.mul(Pitch.wallDistance));
    let first: V2, step: V2;
    if (Math.abs(ballPos.x) < 1) {
      first = center.sub(right.mul(Difficulty.wallSpacing * (count - 1) * 0.5));
      step = right.mul(Difficulty.wallSpacing);
    } else {
      const side = sign(ballPos.x);
      const post = new V2(side * Pitch.goalHalfWidth, 0);
      const toPost = post.sub(b).normalized();
      const along = Pitch.wallDistance / toPost.dot(dir);
      const onLine = b.add(toPost.mul(along));
      const outward = post.sub(center).dot(right) >= 0 ? 1 : -1;
      first = onLine.add(right.mul(outward * 0.15));
      step = right.mul(-outward * Difficulty.wallSpacing);
    }
    for (let i = 0; i < count; i++) {
      const p = first.add(step.mul(i));
      wall.push({ x: p.x, z: p.y });
    }
    return wall;
  },

  toSetup(plan: KickPlan, rng: Rng): ShotSetup {
    return {
      ballStart: plan.ballPos,
      wind: plan.wind,
      wall: Difficulty.buildWall(plan.ballPos, plan.wallCount),
      targets: [...plan.targets],
      keeper: new KeeperBrain(plan.keeper, plan.keeperHomeX, new Rng(rng.nextUInt())),
    };
  },
};
