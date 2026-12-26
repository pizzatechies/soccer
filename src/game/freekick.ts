import * as THREE from 'three';
import { V2, V3, clamp } from '../core/vec';
import { Pitch } from '../core/pitch';
import { ShotSetup, ShotSimulator, ShotReport, ShotEvent } from '../core/shot';
import { ShotSolver } from '../core/solver';
import { SwipeReader, SwipeSample } from '../core/swipe';
import { KeeperBrain } from '../core/keeper';
import {
  camera, w, wxyz, heading, figures, Figure, dressFigure, animateFigure, keeperPose, cheerFigure, drawBall,
  showBall, showTargets, punchNet, lightAt, crowdExcitement, marker, passMarker,
} from './stage';
import { sfx } from './audio';

export interface Kits {
  taker: { shirt: string; shorts: string; trim: string; number: number; stripes?: string };
  wall: { shirt: string; shorts: string; trim: string; stripes?: string };
  keeper: { shirt: string; shorts: string; trim: string };
}

/** Draws the finger's path while swiping. */
const trail = (() => {
  const c = document.createElement('canvas');
  c.id = 'trail';
  document.body.append(c);
  const g = c.getContext('2d')!;
  let pts: { x: number; y: number }[] = [];
  let fade = 0;
  const size = () => { c.width = innerWidth * devicePixelRatio; c.height = innerHeight * devicePixelRatio; };
  size();
  addEventListener('resize', size);
  return {
    set(p: { x: number; y: number }[]) { pts = p; fade = 1; },
    draw(dt: number) {
      g.setTransform(1, 0, 0, 1, 0, 0);
      g.clearRect(0, 0, c.width, c.height);
      if (!pts.length || fade <= 0) return;
      fade -= dt * 2.2;
      g.scale(devicePixelRatio, devicePixelRatio);
      g.lineCap = g.lineJoin = 'round';
      g.strokeStyle = `rgba(255,210,63,${Math.max(0, fade) * 0.9})`;
      g.lineWidth = 9;
      g.beginPath();
      pts.forEach((p, i) => (i ? g.lineTo(p.x, p.y) : g.moveTo(p.x, p.y)));
      g.stroke();
    },
    clear() { pts = []; },
  };
})();

/**
 * One free kick on screen: the wall, keeper and taker, the swipe that takes it, and the flight.
 * Calls onDone with the shot's report once the ball has settled.
 */
export class FreeKickScene {
  readonly sim: ShotSimulator;
  private taker: Figure;
  private keeper: Figure | null;
  private wall: Figure[];
  private samples: SwipeSample[] = [];
  private screenPts: { x: number; y: number }[] = [];
  private pointerId = -1;
  private runUp = -1;
  private launch: ReturnType<typeof ShotSolver.solve> | null = null;
  private seenEvents = 0;
  private after = 0;
  private finished = false;
  private camPos = new THREE.Vector3();
  private camLook = new THREE.Vector3();
  private time = 0;
  /** Called at once when the kick is decided, before the pause that ends the scene. */
  onResult: ((r: ShotReport) => void) | null = null;
  private told = false;
  /** Swipes are ignored while false (e.g. while a menu is open). */
  enabled = true;

  constructor(readonly setup: ShotSetup, kits: Kits, private onDone: (r: ShotReport) => void, private canvas: HTMLCanvasElement) {
    this.sim = new ShotSimulator(setup);
    const n = 1 + setup.wall.length + (setup.keeper ? 1 : 0);
    const figs = figures(n);
    this.taker = figs[0];
    dressFigure(this.taker, kits.taker.shirt, kits.taker.shorts, kits.taker.trim, kits.taker.number, kits.taker.stripes);
    this.wall = figs.slice(1, 1 + setup.wall.length);
    for (const f of this.wall) dressFigure(f, kits.wall.shirt, kits.wall.shorts, kits.wall.trim, 0, kits.wall.stripes);
    this.keeper = setup.keeper ? figs[n - 1] : null;
    if (this.keeper) {
      dressFigure(this.keeper, kits.keeper.shirt, kits.keeper.shorts, kits.keeper.trim, 1);
      this.keeper.g.rotation.order = 'ZYX';
    }
    showBall(true);
    showTargets(setup.targets);
    marker.visible = passMarker.visible = false;
    const b = setup.ballStart;
    const toGoal = new V2(-b.x, -b.z).normalized();
    // Camera: a few metres behind the ball, looking at the goal.
    wxyz(b.x - toGoal.x * FreeKickScene.camBack, FreeKickScene.camHeight, b.z - toGoal.y * FreeKickScene.camBack, this.camPos);
    this.frame();
    this.camLook.copy(this.aimLook);
    this.placeCamera(1);
    lightAt(w(new V3(b.x * 0.5, 0, b.z * 0.5)));
    this.pose(0);
    // Development only: lets scripted captures find the ball and goal on screen.
    if (import.meta.env.DEV) {
      (window as unknown as Record<string, unknown>).__fkScreen = (x: number, y: number, z: number) => {
        const v = wxyz(x, y, z).project(camera);
        return [((v.x + 1) / 2) * innerWidth, ((1 - v.y) / 2) * innerHeight];
      };
      (window as unknown as Record<string, unknown>).__fkSetup = { ball: [b.x, b.y, b.z], targets: setup.targets, wall: setup.wall.length };
    }
    canvas.addEventListener('pointerdown', this.down);
    addEventListener('pointermove', this.move);
    addEventListener('pointerup', this.up);
    addEventListener('pointercancel', this.cancel);
  }

  dispose() {
    this.canvas.removeEventListener('pointerdown', this.down);
    removeEventListener('pointermove', this.move);
    removeEventListener('pointerup', this.up);
    removeEventListener('pointercancel', this.cancel);
    showTargets([]);
    trail.clear();
    trail.draw(0);
  }

  get kicked() { return this.runUp >= 0; }

  static readonly camBack = 6;
  static readonly camHeight = 2.5;
  private aimLook = new THREE.Vector3();
  private fov = 50;

  /**
   * Frames the kick: the ball at the bottom and the whole goal above it, as large as the screen
   * allows, with room left at the top for the score.
   */
  private frame() {
    const b = this.setup.ballStart;
    const cx = -this.camPos.x, cz = this.camPos.z, ch = this.camPos.y;
    const D = Math.hypot(cx, cz);
    const pBall = Math.atan2(Pitch.ballRadius - ch, FreeKickScene.camBack);
    const pTop = Math.atan2(Pitch.goalHeight + 0.5 - ch, D);
    const span = pTop - pBall;
    const vNeed = span * 1.32;
    const halfH = Math.atan((Pitch.goalHalfWidth + 2.5) / D);
    const hNeed = 2 * Math.atan(Math.tan(halfH) / Math.max(0.3, camera.aspect));
    this.fov = THREE.MathUtils.clamp(THREE.MathUtils.radToDeg(Math.max(vNeed, hNeed)), 20, 75);
    const pitch = (pTop + pBall) / 2 + span * 0.02;
    const gx = b.x * 0.3, dx = gx - cx, dz = -cz, len = Math.hypot(dx, dz) || 1;
    wxyz(cx + (dx / len) * 10, ch + Math.tan(pitch) * 10, cz + (dz / len) * 10, this.aimLook);
  }

  private placeCamera(k: number) {
    camera.position.lerp(this.camPos, k);
    if (!this.sim.kicked) { this.frame(); this.camLook.copy(this.aimLook); }
    camera.fov = this.fov;
    camera.updateProjectionMatrix();
    camera.lookAt(this.camLook);
  }

  private down = (e: PointerEvent) => {
    if (!this.enabled || this.kicked || this.pointerId >= 0) return;
    sfx.unlock();
    this.pointerId = e.pointerId;
    this.samples = [];
    this.screenPts = [];
    this.add(e);
  };
  private move = (e: PointerEvent) => { if (e.pointerId === this.pointerId) this.add(e); };
  private cancel = (e: PointerEvent) => { if (e.pointerId === this.pointerId) this.pointerId = -1; };
  private up = (e: PointerEvent) => {
    if (e.pointerId !== this.pointerId) return;
    this.add(e);
    this.pointerId = -1;
    const shot = SwipeReader.read(this.samples, innerHeight);
    if (!shot) return;
    // Where the finger was lifted, on the goal plane, is the aim.
    const ndc = new THREE.Vector2((shot.end.x / innerWidth) * 2 - 1, (shot.end.y / innerHeight) * 2 - 1);
    const ray = new THREE.Raycaster();
    ray.setFromCamera(ndc, camera);
    const hit = new THREE.Vector3();
    const plane = new THREE.Plane(new THREE.Vector3(0, 0, 1), 0);
    if (!ray.ray.intersectPlane(plane, hit)) return;
    const target = ShotSolver.clampTarget(new V3(-hit.x, hit.y, 0));
    const speed = ShotSolver.speedFor(shot.power01);
    this.launch = ShotSolver.solve(this.setup.ballStart, target, speed, shot.curl);
    this.runUp = 0;
    this.kickPower = shot.power01;
  };
  private kickPower = 0;

  private add(e: PointerEvent) {
    this.samples.push({ position: new V2(e.clientX, innerHeight - e.clientY), time: performance.now() / 1000 });
    this.screenPts.push({ x: e.clientX, y: e.clientY });
    trail.set(this.screenPts);
  }

  /** Places the people: the taker by the ball (or running in), the wall, the keeper. */
  private pose(dt: number) {
    const b = this.setup.ballStart;
    const toGoal = new V2(-b.x, -b.z).normalized();
    const right = new V2(toGoal.y, -toGoal.x);
    const runTime = 0.45;
    let back = 1.7, side = -1.25, speed = 0;
    let kick = 0;
    if (this.runUp >= 0) {
      const u = clamp(this.runUp / runTime, 0, 1);
      back = 1.7 - 1.4 * u;
      side = -1.25 + 0.95 * u;
      // Follow-through: jog off to the side so the taker clears the view of the goal.
      const after = clamp((this.runUp - runTime - 0.15) / 0.7, 0, 1);
      side -= 1.9 * after;
      back -= 0.5 * after;
      speed = u < 1 ? 7 : after > 0 && after < 1 ? 3 : 0;
      kick = this.runUp >= runTime - 0.15 && this.runUp < runTime + 0.25 ? 1 - (this.runUp - (runTime - 0.15)) / 0.4 : 0;
    }
    const tx = b.x - toGoal.x * back + right.x * side, tz = b.z - toGoal.y * back + right.y * side;
    wxyz(tx, 0, tz, this.taker.g.position);
    this.taker.g.rotation.y = heading(toGoal.x, toGoal.y);
    animateFigure(this.taker, speed, dt, kick);

    this.wall.forEach((f, i) => {
      const p = this.setup.wall[i];
      const j = this.sim.kicked ? ShotSimulator.wallJump(this.sim.time) : 0;
      wxyz(p.x, j, p.z, f.g.position);
      f.g.rotation.y = heading(b.x - p.x, b.z - p.z);
      animateFigure(f, 0, dt);
      // Hands guarding, arms tucked.
      f.armL.rotation.set(-0.6, 0, 0.5);
      f.armR.rotation.set(-0.6, 0, -0.5);
    });

    const k = this.setup.keeper;
    if (k && this.keeper) this.poseKeeper(k, this.keeper);
  }

  private poseKeeper(k: KeeperBrain, f: Figure) {
    const hip = w(k.hip);
    const roll = k.pose.roll;
    const hipH = 0.92;
    f.g.rotation.set(0, Math.PI, roll, 'ZYX');
    f.g.position.set(hip.x + Math.sin(roll) * hipH, hip.y - Math.cos(roll) * hipH, hip.z);
    keeperPose(f, Math.max(k.pose.dive01, this.sim.kicked ? 0.35 : 0.15), this.sim.ballHeld);
  }

  update(dt: number) {
    this.time += dt;
    if (this.runUp >= 0 && !this.sim.kicked) {
      this.runUp += dt;
      if (this.runUp >= 0.45 && this.launch) {
        this.sim.kick(this.launch);
        sfx.kick(this.kickPower);
        if (this.wall.length) sfx.say(['freeKick.wall'], { pan: 0, far: 14 });
      }
    } else if (this.runUp >= 0) this.runUp += dt;
    this.sim.advance(dt);
    this.handleEvents();
    this.pose(dt);
    drawBall(this.sim.ball.p, this.sim.ball.v, dt, this.sim.ball.spin.y);
    // After the kick the camera eases toward the ball's line.
    if (this.sim.kicked) {
      const p = this.sim.ball.p;
      // Follow the ball sideways a little; the framing already holds the goal and the ball's arc.
      const look = this.aimLook.clone().add(new THREE.Vector3(-p.x * 0.15, 0, 0));
      this.camLook.lerp(look, Math.min(1, dt * 2.5));
    }
    this.placeCamera(Math.min(1, dt * 3));
    trail.draw(dt);
    if (this.sim.resolved && !this.told) {
      this.told = true;
      this.onResult?.(this.sim.report);
    }
    if (this.sim.resolved && !this.finished) {
      this.after += dt;
      const r = this.sim.report;
      if (r.isGoal && this.after < 2) {
        cheerFigure(this.taker, this.after);
        crowdExcitement(1 - this.after / 2, this.time);
      }
      if (this.after > (r.isGoal ? 1.6 : 1.2)) {
        this.finished = true;
        crowdExcitement(0, 0);
        showTargets(this.setup.targets, r.targetHit);
        this.onDone(r);
      }
    }
  }

  private handleEvents() {
    const ev = this.sim.events;
    while (this.seenEvents < ev.length) this.onEvent(ev[this.seenEvents++]);
  }

  private onEvent(e: ShotEvent) {
    switch (e.kind) {
      case 'post': case 'crossbar': sfx.post(); break;
      case 'keeperParry': sfx.parried(); break;
      case 'keeperCatch': sfx.caught(); break;
      case 'wallBlock': sfx.blocked(); break;
      case 'bounce': sfx.bounce(e.speed); break;
      case 'goal': sfx.roar(); punchNet(0, e.position, e.speed); showTargets(this.setup.targets, this.sim.report.targetHit); break;
      case 'netHit': sfx.net(); punchNet(0, e.position, e.speed); break;
      case 'wide': case 'over': sfx.ooh(); break;
    }
  }
}
