import * as THREE from 'three';
import { V3 } from '../core/vec';
import { Pitch } from '../core/pitch';
import { MatchField } from '../core/match/field';
import { BallSkin } from '../core/balls';

/**
 * The 3D world. The game's rules use a right-handed frame where +x is to the right when facing the
 * goal at z = 0; three.js would show that mirrored from behind, so every point goes through w() on
 * its way in, which flips x.
 */
export const w = (v: V3, out = new THREE.Vector3()) => out.set(-v.x, v.y, v.z);
export const wxyz = (x: number, y: number, z: number, out = new THREE.Vector3()) => out.set(-x, y, z);
/** A ground direction in the rules' frame to a three.js y rotation. */
export const heading = (dx: number, dz: number) => Math.atan2(-dx, dz);

const HW = MatchField.halfWidth;
const LEN = MatchField.length;
const MIDZ = MatchField.halfwayZ;

export const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2));
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
renderer.outputColorSpace = THREE.SRGBColorSpace;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.05;

export const scene = new THREE.Scene();
scene.background = new THREE.Color('#0b1030');
scene.fog = new THREE.Fog('#0b1030', 120, 260);
export const camera = new THREE.PerspectiveCamera(50, 1, 0.1, 500);

scene.add(new THREE.HemisphereLight('#c8d6ff', '#24401f', 1.6));
const sun = new THREE.DirectionalLight('#ffffff', 2.2);
sun.castShadow = true;
sun.shadow.mapSize.set(2048, 2048);
sun.shadow.bias = -0.0004;
Object.assign(sun.shadow.camera, { left: -30, right: 30, top: 30, bottom: -30, near: 1, far: 160 });
scene.add(sun, sun.target);
/** Keeps the shadow-casting light over the action. */
export function lightAt(p: THREE.Vector3) {
  sun.target.position.set(p.x, 0, p.z);
  sun.position.set(p.x + 25, 60, p.z - 30);
}

export const mat = (c: string, o: THREE.MeshLambertMaterialParameters = {}) => new THREE.MeshLambertMaterial({ color: c, ...o });

export function canvasTex(wd: number, ht: number, draw: (g: CanvasRenderingContext2D, w: number, h: number) => void) {
  const c = document.createElement('canvas');
  c.width = wd;
  c.height = ht;
  draw(c.getContext('2d')!, wd, ht);
  const t = new THREE.CanvasTexture(c);
  t.anisotropy = 8;
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

// ====================================================================== pitch
{
  const S = 10, M = 10;
  const tex = canvasTex((2 * HW + 2 * M) * S, (LEN + 2 * M) * S, (g, wd, ht) => {
    for (let i = 0; i * 5.25 * S < ht; i++) {
      g.fillStyle = i % 2 ? '#2f8a3e' : '#2a7f38';
      g.fillRect(0, i * 5.25 * S, wd, 5.25 * S + 1);
    }
    // Canvas x = three.js x, canvas y = depth from the z = 0 end.
    const X = (x: number) => (x + HW + M) * S;
    const Y = (d: number) => (d + M) * S;
    g.strokeStyle = 'rgba(255,255,255,.92)';
    g.fillStyle = '#fff';
    g.lineWidth = 0.12 * S;
    g.strokeRect(X(-HW), Y(0), 2 * HW * S, LEN * S);
    g.beginPath(); g.moveTo(X(-HW), Y(LEN / 2)); g.lineTo(X(HW), Y(LEN / 2)); g.stroke();
    g.beginPath(); g.arc(X(0), Y(LEN / 2), MatchField.circleRadius * S, 0, Math.PI * 2); g.stroke();
    g.beginPath(); g.arc(X(0), Y(LEN / 2), 0.25 * S, 0, Math.PI * 2); g.fill();
    for (const [d0, dir] of [[0, 1], [LEN, -1]]) {
      const box = (hw: number, depth: number) => g.strokeRect(X(-hw), Math.min(Y(d0), Y(d0 + dir * depth)), 2 * hw * S, depth * S);
      box(MatchField.boxHalfWidth, MatchField.boxDepth);
      box(MatchField.goalAreaHalfWidth, MatchField.goalAreaDepth);
      const spot = d0 + dir * MatchField.penaltySpot;
      g.beginPath(); g.arc(X(0), Y(spot), 0.25 * S, 0, Math.PI * 2); g.fill();
      // The arc at the edge of the box: the part of the 9.15 m circle round the spot outside the area.
      const a = Math.acos((MatchField.boxDepth - MatchField.penaltySpot) / MatchField.circleRadius);
      g.beginPath();
      if (dir === 1) g.arc(X(0), Y(spot), MatchField.circleRadius * S, Math.PI / 2 - a, Math.PI / 2 + a);
      else g.arc(X(0), Y(spot), MatchField.circleRadius * S, -Math.PI / 2 - a, -Math.PI / 2 + a);
      g.stroke();
    }
    for (const [x, d] of [[-HW, 0], [HW, 0], [-HW, LEN], [HW, LEN]]) {
      g.beginPath(); g.arc(X(x), Y(d), 1 * S, 0, Math.PI * 2); g.stroke();
    }
  });
  const pitch = new THREE.Mesh(new THREE.PlaneGeometry(2 * HW + 2 * M, LEN + 2 * M), mat('#ffffff', { map: tex }));
  pitch.rotation.x = -Math.PI / 2;
  // Plane's +y (canvas top) maps to -z after the rotation; canvas top is the z = 0 end, so turn it round.
  pitch.rotation.z = Math.PI;
  pitch.position.set(0, 0, MIDZ);
  pitch.receiveShadow = true;
  scene.add(pitch);
  const apron = new THREE.Mesh(new THREE.PlaneGeometry(300, 320), mat('#1d4a25'));
  apron.rotation.x = -Math.PI / 2;
  apron.position.set(0, -0.03, MIDZ);
  scene.add(apron);
}

// ====================================================================== stands, boards and lights
const crowdTex = canvasTex(1024, 256, (g, wd, ht) => {
  g.fillStyle = '#10152e';
  g.fillRect(0, 0, wd, ht);
  const cols = ['#2F6BFF', '#FFD23F', '#F4F6F0', '#2F6BFF', '#E8483B', '#9FD8FF', '#1b1f3b', '#FFD23F', '#2F6BFF'];
  for (let y = 6; y < ht; y += 10)
    for (let x = ((y / 10) % 2) * 5; x < wd; x += 9) {
      g.fillStyle = cols[(Math.random() * cols.length) | 0];
      g.globalAlpha = 0.5 + Math.random() * 0.5;
      g.fillRect(x, y, 6, 6);
    }
  g.globalAlpha = 1;
});
crowdTex.wrapS = THREE.RepeatWrapping;
const drawBoard = (g: CanvasRenderingContext2D, wd: number, ht: number) => {
  g.fillStyle = '#16205a';
  g.fillRect(0, 0, wd, ht);
  g.font = '800 40px "Barlow Condensed", sans-serif';
  g.textBaseline = 'middle';
  const words = ['TOP CORNER', 'PIZZA TECHNOLOGIES', 'HARBOUR CITY', 'TOP CORNER'];
  let x = 20;
  for (let i = 0; i < 8; i++) {
    g.fillStyle = i % 2 ? '#FFD23F' : '#F4F6F0';
    const t = words[i % words.length];
    g.fillText(t, x, ht / 2 + 2);
    x += g.measureText(t).width + 50;
  }
};
const boardTex = canvasTex(1024, 64, drawBoard);
const boards: THREE.Texture[] = [boardTex];
// The board's lettering uses the game font; draw it again once the font has loaded.
document.fonts?.load('800 40px "Barlow Condensed"').then(() => {
  const img = boardTex.image as HTMLCanvasElement;
  drawBoard(img.getContext('2d')!, img.width, img.height);
  for (const t of boards) t.needsUpdate = true;
});
boardTex.wrapS = THREE.RepeatWrapping;
const crowdMats: THREE.MeshLambertMaterial[] = [];
function stand(len: number, x: number, z: number, rotY: number) {
  const grp = new THREE.Group();
  const t = crowdTex.clone();
  t.needsUpdate = true;
  t.repeat.set(len / 34, 1);
  const m = mat('#ffffff', { map: t, emissive: '#202a55', emissiveIntensity: 0.25 });
  crowdMats.push(m);
  const tiers = new THREE.Mesh(new THREE.PlaneGeometry(len, 26), m);
  tiers.position.set(0, 11, -6);
  tiers.rotation.x = -0.6;
  grp.add(tiers);
  const roof = new THREE.Mesh(new THREE.BoxGeometry(len, 0.8, 14), mat('#1a2148'));
  roof.position.set(0, 25, -14);
  grp.add(roof);
  const bt = boardTex.clone();
  bt.needsUpdate = true;
  boards.push(bt);
  bt.repeat.set(len / 60, 1);
  const board = new THREE.Mesh(new THREE.BoxGeometry(len, 1, 0.2), mat('#ffffff', { map: bt, emissive: '#ffffff', emissiveMap: bt, emissiveIntensity: 0.6 }));
  board.position.set(0, 0.5, 3);
  grp.add(board);
  grp.position.set(x, 0, z);
  grp.rotation.y = rotY;
  scene.add(grp);
}
stand(LEN + 40, -HW - 10, MIDZ, Math.PI / 2);
stand(LEN + 40, HW + 10, MIDZ, -Math.PI / 2);
stand(2 * HW + 40, 0, 9, Math.PI);
stand(2 * HW + 40, 0, -LEN - 9, 0);
for (const [x, z] of [[-55, 20], [55, 20], [-55, -LEN - 20], [55, -LEN - 20]]) {
  const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.5, 0.8, 40, 8), mat('#2a3160'));
  pole.position.set(x, 20, z);
  scene.add(pole);
  const lamp = new THREE.Mesh(new THREE.BoxGeometry(9, 4, 1), new THREE.MeshBasicMaterial({ color: '#fffbe0' }));
  lamp.position.set(x * 0.97, 40, z);
  lamp.lookAt(0, 0, MIDZ);
  scene.add(lamp);
}
/** Makes the crowd flash when they cheer: 0 calm .. 1 bouncing. */
export function crowdExcitement(k: number, t: number) {
  for (const m of crowdMats) m.emissiveIntensity = 0.25 + k * 0.35 * (0.5 + 0.5 * Math.sin(t * 18));
}

// ====================================================================== goals
const GW = Pitch.goalHalfWidth, GH = Pitch.goalHeight, PR = Pitch.postRadius;
export interface NetView { lines: THREE.LineSegments; base: Float32Array; end: number; punch: number; at: THREE.Vector3 }
export const nets: NetView[] = [];
function goal(end: number) {
  const grp = new THREE.Group();
  const white = new THREE.MeshLambertMaterial({ color: '#ffffff', emissive: '#555555' });
  const post = new THREE.CylinderGeometry(PR, PR, GH + PR, 12);
  for (const x of [-GW - PR, GW + PR]) {
    const p = new THREE.Mesh(post, white);
    p.position.set(x, (GH + PR) / 2, PR);
    p.castShadow = true;
    grp.add(p);
  }
  const bar = new THREE.Mesh(new THREE.CylinderGeometry(PR, PR, 2 * (GW + PR) + 2 * PR, 12), white);
  bar.rotation.z = Math.PI / 2;
  bar.position.set(0, GH + PR, PR);
  bar.castShadow = true;
  grp.add(bar);
  // Net: back, sides and roof as line grids. Positions in the end's frame (goal mouth at z=0, net toward +z).
  const pts: number[] = [];
  const D = Pitch.netDepth, step = 0.25, x0 = -GW - PR, x1 = GW + PR, top = GH + PR;
  const L = (a: number[], b: number[]) => pts.push(a[0], a[1], a[2], b[0], b[1], b[2]);
  for (let x = x0; x <= x1 + 1e-3; x += step) { L([x, 0, D], [x, top, D]); L([x, top, PR], [x, top, D]); }
  for (let y = 0; y <= top + 1e-3; y += step) { L([x0, y, D], [x1, y, D]); L([x0, y, PR], [x0, y, D]); L([x1, y, PR], [x1, y, D]); }
  for (let z = PR; z <= D + 1e-3; z += step) { L([x0, 0, z], [x0, top, z]); L([x1, 0, z], [x1, top, z]); L([x0, top, z], [x1, top, z]); }
  const geo = new THREE.BufferGeometry();
  const arr = new Float32Array(pts);
  geo.setAttribute('position', new THREE.BufferAttribute(arr.slice(), 3));
  const lines = new THREE.LineSegments(geo, new THREE.LineBasicMaterial({ color: '#e8eeff', transparent: true, opacity: 0.6 }));
  grp.add(lines);
  // End 0: the frame is the world frame, mirrored by w(). End 1: rotated half a turn at z = -105.
  if (end === 0) grp.scale.x = -1;
  else { grp.position.z = -LEN; grp.rotation.y = Math.PI; grp.scale.x = -1; }
  scene.add(grp);
  nets.push({ lines, base: arr, end, punch: 0, at: new THREE.Vector3() });
}
goal(0);
goal(1);

/** Bulges the net where the ball hit it (local point in the end's frame) and lets it settle. */
export function punchNet(end: number, local: V3, strength: number) {
  const n = nets[end];
  n.punch = Math.min(1, strength / 20);
  n.at.set(local.x, local.y, local.z);
}
export function updateNets(dt: number) {
  for (const n of nets) {
    if (n.punch <= 0.001) continue;
    n.punch *= Math.exp(-3.5 * dt);
    const pos = n.lines.geometry.getAttribute('position') as THREE.BufferAttribute;
    const a = pos.array as Float32Array;
    const wob = Math.sin(performance.now() / 70) * 0.3 + 0.7;
    for (let i = 0; i < a.length; i += 3) {
      const dx = n.base[i] - n.at.x, dy = n.base[i + 1] - n.at.y;
      const f = Math.exp(-(dx * dx + dy * dy) / 1.4) * n.punch * wob;
      a[i] = n.base[i];
      a[i + 1] = n.base[i + 1];
      a[i + 2] = n.base[i + 2] + f * 0.45 * (n.base[i + 2] > 0.5 ? 1 : 0.4);
    }
    pos.needsUpdate = true;
  }
}

// ====================================================================== people
const skins = ['#f1c7a5', '#e0b08a', '#c68e66', '#a8714f', '#7a4d32', '#5a3826'];
const hairs = ['#1b1410', '#3a2618', '#c9a15a', '#111111', '#6b3a1e', '#2b2b2b'];
export interface Figure {
  g: THREE.Group; body: THREE.Group; torso: THREE.Mesh; legL: THREE.Group; legR: THREE.Group; armL: THREE.Group; armR: THREE.Group;
  shirtMat: THREE.MeshLambertMaterial; shortsMat: THREE.MeshLambertMaterial; trimMat: THREE.MeshLambertMaterial; sleeveMat: THREE.MeshLambertMaterial;
  numberTex: THREE.CanvasTexture | null; phase: number;
}
const limbGeo = new Map<string, THREE.CylinderGeometry>();
const cyl = (r1: number, r2: number, h: number, seg = 10) => {
  const k = `${r1},${r2},${h},${seg}`;
  if (!limbGeo.has(k)) limbGeo.set(k, new THREE.CylinderGeometry(r1, r2, h, seg));
  return limbGeo.get(k)!;
};
const headGeo = new THREE.SphereGeometry(0.15, 14, 10);
const hairGeo = new THREE.SphereGeometry(0.157, 14, 8, 0, Math.PI * 2, 0, Math.PI / 2);
const handGeo = new THREE.SphereGeometry(0.06, 8, 6);
const bootGeo = new THREE.BoxGeometry(0.12, 0.08, 0.26);
const bootMat = mat('#151515');

function numberBack(n: number, ink: string) {
  return canvasTex(128, 128, (g, wd, ht) => {
    g.clearRect(0, 0, wd, ht);
    g.fillStyle = ink;
    g.font = '800 84px "Barlow Condensed", sans-serif';
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    g.fillText(String(n), wd / 2, ht / 2 + 4);
  });
}

export function makeFigure(seed: number): Figure {
  const r = (k: number) => Math.abs(Math.sin(seed * 12.9898 + k * 78.233) * 43758.5453) % 1;
  const g = new THREE.Group(), body = new THREE.Group();
  g.add(body);
  const skin = mat(skins[Math.floor(r(1) * skins.length)]);
  const shirtMat = mat('#ffffff'), shortsMat = mat('#ffffff'), trimMat = mat('#ffffff'), sleeveMat = shirtMat;
  const torso = new THREE.Mesh(cyl(0.27, 0.22, 0.62), shirtMat);
  torso.position.y = 1.18;
  body.add(torso);
  const collar = new THREE.Mesh(cyl(0.2, 0.27, 0.06), trimMat);
  collar.position.y = 1.5;
  body.add(collar);
  const hips = new THREE.Mesh(cyl(0.23, 0.25, 0.26), shortsMat);
  hips.position.y = 0.8;
  body.add(hips);
  const head = new THREE.Mesh(headGeo, skin);
  head.position.y = 1.7;
  body.add(head);
  const hair = new THREE.Mesh(hairGeo, mat(hairs[Math.floor(r(2) * hairs.length)]));
  hair.position.y = 1.72;
  body.add(hair);
  const limb = (rad: number, len: number, m: THREE.Material) => {
    const p = new THREE.Group();
    const c = new THREE.Mesh(cyl(rad, rad * 0.85, len, 8), m);
    c.position.y = -len / 2;
    c.castShadow = true;
    p.add(c);
    return p;
  };
  const legL = limb(0.085, 0.72, skin), legR = limb(0.085, 0.72, skin);
  for (const [l, x] of [[legL, -0.11], [legR, 0.11]] as const) {
    l.position.set(x, 0.72, 0);
    body.add(l);
    const sock = new THREE.Mesh(cyl(0.09, 0.08, 0.32, 8), trimMat);
    sock.position.y = -0.52;
    l.add(sock);
    const boot = new THREE.Mesh(bootGeo, bootMat);
    boot.position.set(0, -0.7, 0.05);
    l.add(boot);
  }
  const armL = limb(0.062, 0.56, sleeveMat), armR = limb(0.062, 0.56, sleeveMat);
  armL.position.set(-0.33, 1.45, 0);
  armR.position.set(0.33, 1.45, 0);
  body.add(armL, armR);
  for (const a of [armL, armR]) {
    const h = new THREE.Mesh(handGeo, skin);
    h.position.y = -0.6;
    a.add(h);
  }
  torso.castShadow = hips.castShadow = head.castShadow = true;
  scene.add(g);
  return { g, body, torso, legL, legR, armL, armR, shirtMat, shortsMat, trimMat, sleeveMat, numberTex: null, phase: r(3) * 6 };
}

let numberPlanes = new WeakMap<Figure, THREE.Mesh>();
export function dressFigure(f: Figure, shirt: string, shorts: string, trim: string, number = 0) {
  f.shirtMat.color.set(shirt);
  f.shortsMat.color.set(shorts);
  f.trimMat.color.set(trim);
  let plane = numberPlanes.get(f);
  if (number > 0) {
    const ink = luminance(shirt) > 0.55 ? '#141a33' : '#ffffff';
    f.numberTex?.dispose();
    f.numberTex = numberBack(number, ink);
    if (!plane) {
      plane = new THREE.Mesh(new THREE.PlaneGeometry(0.36, 0.36), new THREE.MeshBasicMaterial({ transparent: true }));
      plane.position.set(0, 1.2, -0.255);
      plane.rotation.y = Math.PI;
      f.body.add(plane);
      numberPlanes.set(f, plane);
    }
    (plane.material as THREE.MeshBasicMaterial).map = f.numberTex;
    (plane.material as THREE.MeshBasicMaterial).needsUpdate = true;
    plane.visible = true;
  } else if (plane) plane.visible = false;
}

export function luminance(hex: string) {
  const c = new THREE.Color(hex);
  return 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
}

/** Running, standing or kicking: swings the limbs. */
export function animateFigure(f: Figure, speed: number, dt: number, kick = 0) {
  f.phase += dt * (2.5 + speed * 1.5);
  const s = Math.min(1, speed / 6.5) * 0.85;
  const sw = Math.sin(f.phase);
  f.legL.rotation.x = sw * s;
  f.legR.rotation.x = -sw * s;
  f.armL.rotation.x = -sw * s * 0.8;
  f.armR.rotation.x = sw * s * 0.8;
  f.armL.rotation.z = -0.08;
  f.armR.rotation.z = 0.08;
  f.body.position.y = Math.abs(sw) * 0.05 * s;
  f.body.rotation.set(0, 0, 0);
  if (kick > 0) {
    // A swing of the right leg: back, then through.
    const k = 1 - kick;
    f.legR.rotation.x = k < 0.35 ? -1.2 * (k / 0.35) : -1.2 + 2.6 * Math.min(1, (k - 0.35) / 0.3);
    f.armL.rotation.z = -0.7;
  }
}

/** A celebration: arms up, a little bounce. */
export function cheerFigure(f: Figure, t: number) {
  f.armL.rotation.set(0, 0, -2.6 + Math.sin(t * 9) * 0.2);
  f.armR.rotation.set(0, 0, 2.6 - Math.sin(t * 9) * 0.2);
  f.legL.rotation.x = f.legR.rotation.x = 0;
  f.body.position.y = Math.abs(Math.sin(t * 7)) * 0.22;
}

/** A keeper's limbs: reach 0..1 raises the arms (the body's lean is set by the caller). */
export function keeperPose(f: Figure, reach: number, holding = false) {
  f.body.rotation.set(0, 0, 0);
  f.body.position.y = 0;
  if (holding) {
    f.armL.rotation.set(-1.3, 0, 0.25);
    f.armR.rotation.set(-1.3, 0, -0.25);
  } else {
    const up = 0.5 + reach * 2.3;
    f.armL.rotation.set(-0.3 * (1 - reach), 0, -up);
    f.armR.rotation.set(-0.3 * (1 - reach), 0, up);
  }
  f.legL.rotation.set(0, 0, -0.12 - reach * 0.2);
  f.legR.rotation.set(0, 0, 0.12 + reach * 0.2);
}

const pool: Figure[] = [];
/** The first n figures of a shared pool, reset and visible; the rest are hidden. */
export function figures(n: number): Figure[] {
  while (pool.length < n) pool.push(makeFigure(pool.length + 1));
  pool.forEach((f, i) => {
    f.g.visible = i < n;
    f.g.rotation.set(0, 0, 0, 'XYZ');
    f.g.position.set(0, 0, 0);
    resetLimbs(f);
  });
  return pool.slice(0, n);
}

export function resetLimbs(f: Figure) {
  f.legL.rotation.set(0, 0, 0);
  f.legR.rotation.set(0, 0, 0);
  f.armL.rotation.set(0, 0, -0.08);
  f.armR.rotation.set(0, 0, 0.08);
  f.body.rotation.set(0, 0, 0);
  f.body.position.y = 0;
}

// ====================================================================== the ball
const ballMat = mat('#ffffff');
export const ballMesh = new THREE.Mesh(new THREE.SphereGeometry(Pitch.ballRadius, 28, 20), ballMat);
ballMesh.castShadow = true;
scene.add(ballMesh);
const ballShadow = new THREE.Mesh(new THREE.CircleGeometry(Pitch.ballRadius * 1.2, 18), new THREE.MeshBasicMaterial({ color: '#000', transparent: true, opacity: 0.35, depthWrite: false }));
ballShadow.rotation.x = -Math.PI / 2;
scene.add(ballShadow);
const glow = new THREE.PointLight('#ffb070', 0, 4);
ballMesh.add(glow);

export function skinBall(skin: BallSkin) {
  ballMat.map?.dispose();
  ballMat.map = canvasTex(512, 256, (g, wd, ht) => {
    g.fillStyle = skin.primary;
    g.fillRect(0, 0, wd, ht);
    g.fillStyle = skin.secondary;
    g.strokeStyle = skin.secondary;
    if (skin.pattern === 'panels') {
      for (let i = 0; i < 12; i++) {
        const x = (i % 6) * 88 + (i < 6 ? 20 : 64), y = i < 6 ? 70 : 186;
        g.beginPath();
        for (let k = 0; k < 5; k++) { const a = (k / 5) * Math.PI * 2 - Math.PI / 2; g.lineTo(x + Math.cos(a) * 26, y + Math.sin(a) * 26); }
        g.fill();
      }
    } else if (skin.pattern === 'stripes') {
      for (let i = 0; i < 8; i++) g.fillRect(i * 64, 0, 26, ht);
    } else if (skin.pattern === 'spots') {
      for (let i = 0; i < 40; i++) { g.beginPath(); g.arc((i * 97) % wd, (i * 53) % ht, 12 + (i % 3) * 6, 0, Math.PI * 2); g.fill(); }
    } else {
      g.lineWidth = 14;
      for (let i = 0; i < 6; i++) { g.beginPath(); for (let x = 0; x <= wd; x += 8) g.lineTo(x, i * 46 + Math.sin(x / 40 + i) * 22); g.stroke(); }
    }
  });
  ballMat.emissive.set(skin.glow ? skin.secondary : '#000000');
  ballMat.emissiveIntensity = skin.glow ? 0.35 : 0;
  glow.color.set(skin.secondary);
  glow.intensity = skin.glow ? 3 : 0;
  ballMat.needsUpdate = true;
}

const tmp = new THREE.Vector3();
export function drawBall(p: V3, v: V3, dt: number, spinY = 0) {
  w(p, ballMesh.position);
  const sp = Math.hypot(v.x, v.z);
  if (sp > 0.01) {
    ballMesh.rotation.x += (v.z * dt) / Pitch.ballRadius;
    ballMesh.rotation.z += (v.x * dt) / Pitch.ballRadius;
  }
  ballMesh.rotation.y += spinY * dt;
  ballShadow.position.set(ballMesh.position.x, 0.012, ballMesh.position.z);
  const s = 1 + p.y * 0.3;
  ballShadow.scale.setScalar(s);
  (ballShadow.material as THREE.MeshBasicMaterial).opacity = 0.38 / s;
  return tmp.copy(ballMesh.position);
}
export function showBall(on: boolean) { ballMesh.visible = ballShadow.visible = on; }

// ====================================================================== markers and the aim
export const marker = new THREE.Mesh(new THREE.RingGeometry(0.5, 0.68, 32), new THREE.MeshBasicMaterial({ color: '#FFD23F', transparent: true, opacity: 0.95, depthWrite: false }));
marker.rotation.x = -Math.PI / 2;
marker.visible = false;
scene.add(marker);
export const passMarker = new THREE.Mesh(new THREE.RingGeometry(0.35, 0.5, 24), new THREE.MeshBasicMaterial({ color: '#ffffff', transparent: true, opacity: 0.7, depthWrite: false }));
passMarker.rotation.x = -Math.PI / 2;
passMarker.visible = false;
scene.add(passMarker);

/** Rings on the goal plane for free-kick targets. */
const targetGroup = new THREE.Group();
scene.add(targetGroup);
export function showTargets(list: { x: number; y: number; radius: number }[], hit = -1) {
  targetGroup.clear();
  list.forEach((t, i) => {
    const ring = new THREE.Mesh(new THREE.RingGeometry(t.radius - 0.07, t.radius, 40),
      new THREE.MeshBasicMaterial({ color: i === hit ? '#3BD16F' : '#FFD23F', transparent: true, opacity: 0.95, side: THREE.DoubleSide, depthWrite: false }));
    wxyz(t.x, t.y, -0.02, ring.position);
    const fill = new THREE.Mesh(new THREE.CircleGeometry(t.radius - 0.07, 40),
      new THREE.MeshBasicMaterial({ color: '#FFD23F', transparent: true, opacity: 0.16, side: THREE.DoubleSide, depthWrite: false }));
    fill.position.copy(ring.position);
    targetGroup.add(ring, fill);
  });
}

export function resize() {
  const wd = window.innerWidth, ht = window.innerHeight;
  renderer.setSize(wd, ht, false);
  camera.aspect = wd / ht;
  camera.updateProjectionMatrix();
}
