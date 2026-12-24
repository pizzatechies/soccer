import * as THREE from 'three';
import { renderer, scene, camera, resize, updateNets, figures, showBall, drawBall, showTargets, marker, passMarker, lightAt } from './stage';
import { V3 } from '../core/vec';
import { Pitch } from '../core/pitch';

export interface Mode { update(dt: number): void; dispose(): void }

export const canvas = renderer.domElement;
canvas.id = 'view';
document.body.prepend(canvas);
const vignette = document.createElement('div');
vignette.id = 'vignette';
canvas.after(vignette);
resize();
addEventListener('resize', resize);

let mode: Mode | null = null;
let paused = false;

export function setMode(m: Mode | null) {
  mode?.dispose();
  mode = m;
  paused = false;
}
export function setPaused(p: boolean) { paused = p; }
export const isPaused = () => paused;

// DEV only: ?capture freezes game time so the media scripts can step it frame by frame.
const capture = import.meta.env.DEV && new URLSearchParams(location.search).has('capture');
function step(dt: number) {
  if (!paused) mode?.update(dt);
  updateNets(dt);
}
if (capture) {
  (window as unknown as { __advance: (s: number) => void }).__advance = (s: number) => {
    for (let t = 0; t < s - 1e-6; t += 1 / 60) step(1 / 60);
    renderer.render(scene, camera);
  };
}

let last = performance.now();
function frame(now: number) {
  const dt = Math.min(0.05, (now - last) / 1000);
  last = now;
  if (!capture) step(dt);
  renderer.render(scene, camera);
  requestAnimationFrame(frame);
}
requestAnimationFrame(frame);

/** The slow fly-around behind the menus. */
export class Backdrop implements Mode {
  private t = 0;
  constructor() {
    figures(0);
    showBall(true);
    showTargets([]);
    marker.visible = passMarker.visible = false;
    drawBall(new V3(0, Pitch.ballRadius, -11), V3.zero, 0);
    lightAt(new THREE.Vector3(0, 0, -11));
  }
  update(dt: number) {
    this.t += dt * 0.08;
    const r = 24;
    camera.position.set(Math.sin(this.t) * r, 7 + Math.sin(this.t * 0.7) * 2, -11 - Math.cos(this.t) * r);
    camera.fov = 50;
    camera.updateProjectionMatrix();
    camera.lookAt(0, 1.2, -4);
  }
  dispose() {}
}
