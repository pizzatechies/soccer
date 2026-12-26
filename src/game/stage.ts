import * as THREE from 'three';
import { Clubs } from '../core/match/club';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { Character, Look, Rig, loadCharacter, dressCharacter, showLevel, faceTick, setFace, clothMaterial, ribMaterial, skinMaterial } from './character';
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
renderer.shadowMap.type = THREE.PCFShadowMap;
renderer.outputColorSpace = THREE.SRGBColorSpace;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 0.92;

export const scene = new THREE.Scene();
scene.background = new THREE.Color('#0b1030');
scene.fog = new THREE.Fog('#0b1030', 120, 260);
export const camera = new THREE.PerspectiveCamera(50, 1, 0.1, 500);
// Soft reflections for the shiny things (ball, posts): a lit room, blurred.
scene.environment = new THREE.PMREMGenerator(renderer).fromScene(new RoomEnvironment(), 0.04).texture;
scene.environmentIntensity = 0.55;

scene.add(new THREE.HemisphereLight('#c8d6ff', '#24401f', 0.32));
/**
 * The four floodlight towers, one light each. Like a real night match, everything on the pitch casts
 * four soft shadows in a cross, one away from each tower: two clear, two faint. The towers stand at
 * the corners.
 */
export const TOWERS: [number, number][] = [[-44.87, 9.87], [44.87, 9.87], [-44.87, -114.87], [44.87, -114.87]];
/** Height of the floodlight banks on the roof corners (tools/blender/build_stadium.py prints them). */
const LAMP_Y = 32;
const floods = TOWERS.map(([x, z], i) => {
  // One diagonal pair is brighter, so two shadows read clearly and two stay faint.
  const l = new THREE.DirectionalLight(i % 2 ? '#fff4e0' : '#f2f5ff', i === 0 || i === 3 ? 2.3 : 0.65);
  l.castShadow = i === 0 || i === 3; // the dim pair only fills in: no shadow maps to draw
  l.shadow.mapSize.set(2048, 2048);
  l.shadow.bias = -0.0006;
  l.shadow.normalBias = 0.02;
  l.shadow.radius = 1;
  l.shadow.intensity = 1;
  Object.assign(l.shadow.camera, { left: -24, right: 24, top: 24, bottom: -24, near: 20, far: 200 });
  l.position.set(x, LAMP_Y, z);
  scene.add(l, l.target);
  return l;
});
/** Keeps the floodlights' shadows sharp around the action: each aims at p from its own tower. */
export function lightAt(p: THREE.Vector3) {
  floods.forEach((l, i) => {
    const [x, z] = TOWERS[i];
    l.target.position.set(p.x, 0, p.z);
    l.position.set(x, LAMP_Y, z);
  });
}

export const mat = (c: string, o: THREE.MeshLambertMaterialParameters = {}) => new THREE.MeshLambertMaterial({ color: c, ...o });

/** Swaps an image from public/ into a texture once it has loaded; the drawn stand-in shows until then. */
const loader = new THREE.ImageLoader();
const loading: Promise<void>[] = [];
function photo(url: string, apply: (img: HTMLImageElement) => void) {
  loading.push(new Promise((done) => loader.load(import.meta.env.BASE_URL + url, (img) => { apply(img); done(); }, undefined, () => done() /* keep the drawn texture */)));
}
/** Resolves once the stadium's photos and model have loaded (or failed and kept their drawn stand-ins). */
export function stageReady() {
  return Promise.all(loading);
}
/** A repeating texture from a loaded photo. A new texture each time: WebGL can't grow an old one's storage. */
function photoTex(img: HTMLImageElement, rx: number, ry: number, color = true) {
  const t = new THREE.Texture(img);
  t.colorSpace = color ? THREE.SRGBColorSpace : THREE.NoColorSpace;
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.repeat.set(rx, ry);
  t.anisotropy = 8;
  t.needsUpdate = true;
  return t;
}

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
    // Speckle, and a little wear in the goalmouths and the centre.
    const img = g.getImageData(0, 0, wd, ht), d = img.data;
    for (let i = 0; i < d.length; i += 4) {
      const n = (Math.random() - 0.5) * 18;
      d[i] += n * 0.6; d[i + 1] += n; d[i + 2] += n * 0.4;
    }
    g.putImageData(img, 0, 0);
    const wear = (x: number, y: number, r: number) => {
      const gr = g.createRadialGradient(x, y, 0, x, y, r);
      gr.addColorStop(0, 'rgba(120,110,60,.22)'); gr.addColorStop(1, 'rgba(120,110,60,0)');
      g.fillStyle = gr; g.fillRect(x - r, y - r, 2 * r, 2 * r);
    };
    wear(wd / 2, M * S + 3 * S, 6 * S); wear(wd / 2, ht - M * S - 3 * S, 6 * S); wear(wd / 2, ht / 2, 5 * S);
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
  const bump = canvasTex(256, 256, (g, wd, ht) => {
    const img = g.createImageData(wd, ht);
    for (let i = 0; i < img.data.length; i += 4) {
      // Blades: noise stretched along one axis.
      const x = (i / 4) % wd, v = 110 + Math.random() * 100 + ((x * 7) % 13) * 3;
      img.data[i] = img.data[i + 1] = img.data[i + 2] = v; img.data[i + 3] = 255;
    }
    g.putImageData(img, 0, 0);
  });
  bump.colorSpace = THREE.NoColorSpace;
  bump.wrapS = bump.wrapT = THREE.RepeatWrapping;
  bump.repeat.set((2 * HW + 2 * M) / 1.2, (LEN + 2 * M) / 1.2);
  // Real turf (public/env/grass.jpg, about 1.6 m a tile) gives the blades their relief once it loads.
  const pitch = new THREE.Mesh(new THREE.PlaneGeometry(2 * HW + 2 * M, LEN + 2 * M), mat('#ffffff', { map: tex, bumpMap: bump, bumpScale: 1.2 }));
  photo('env/grass.jpg', img => {
    const pm = pitch.material as THREE.MeshLambertMaterial;
    const rep = new THREE.Vector2((2 * HW + 2 * M) / 1.6, (LEN + 2 * M) / 1.6);
    pm.bumpMap = photoTex(img, rep.x, rep.y, false);
    pm.bumpScale = 2;
    // The photo's blades also shade the pitch colour: its brightness over its average, so the
    // mowing stripes keep their own greens.
    const detail = photoTex(img, 1, 1);
    const c = document.createElement('canvas');
    c.width = c.height = 16;
    const g = c.getContext('2d')!;
    g.drawImage(img, 0, 0, 16, 16);
    const d = g.getImageData(0, 0, 16, 16).data, avg = [0, 0, 0];
    const lin = (v: number) => { v /= 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; };
    for (let i = 0; i < d.length; i += 4) for (let k = 0; k < 3; k++) avg[k] += lin(d[i + k]) / 256;
    pm.onBeforeCompile = (sh) => {
      sh.uniforms.detailMap = { value: detail };
      sh.uniforms.detailRepeat = { value: rep };
      sh.uniforms.detailAvg = { value: new THREE.Vector3(...avg) };
      sh.fragmentShader = 'uniform sampler2D detailMap;\nuniform vec2 detailRepeat;\nuniform vec3 detailAvg;\n' +
        sh.fragmentShader.replace('#include <map_fragment>', `#include <map_fragment>
          const vec3 LUM = vec3(0.2126, 0.7152, 0.0722);
          float turf = dot(texture2D(detailMap, vMapUv * detailRepeat).rgb, LUM) / dot(detailAvg, LUM);
          diffuseColor.rgb *= mix(1.0, clamp(turf, 0.6, 1.45), 0.45);`);
    };
    pm.needsUpdate = true;
    bump.dispose();
  });
  pitch.rotation.x = -Math.PI / 2;
  // Plane's +y (canvas top) maps to -z after the rotation; canvas top is the z = 0 end, so turn it round.
  pitch.rotation.z = Math.PI;
  pitch.position.set(0, 0, MIDZ);
  pitch.receiveShadow = true;
  scene.add(pitch);
  const apronMat = mat('#1d4a25');
  photo('env/grass.jpg', img => {
    apronMat.map = photoTex(img, 300 / 1.6, 320 / 1.6);
    apronMat.color.set('#6f8a6a');
    apronMat.needsUpdate = true;
  });
  const apron = new THREE.Mesh(new THREE.PlaneGeometry(300, 320), apronMat);
  apron.rotation.x = -Math.PI / 2;
  apron.position.set(0, -0.03, MIDZ);
  scene.add(apron);
}

// ====================================================================== stands, boards and lights
const crowdTex = canvasTex(1024, 256, (g, wd, ht) => {
  g.fillStyle = '#10152e';
  g.fillRect(0, 0, wd, ht);
  const cols = ['#2F6BFF', '#FFD23F', '#F4F6F0', '#2F6BFF', '#E8483B', '#9FD8FF', '#1b1f3b', '#FFD23F', '#2F6BFF', '#2F6BFF'];
  const faces = ['#f1c7a5', '#e0b08a', '#c68e66', '#a8714f', '#7a4d32', '#5a3826'];
  // Rows of seats, then a fan in most of them: shirt, head, now and then a scarf held up.
  for (let y = 4; y < ht; y += 11) {
    g.fillStyle = 'rgba(255,255,255,0.05)';
    g.fillRect(0, y + 9, wd, 1);
    for (let x = ((y / 11) % 2) * 4.5; x < wd; x += 9) {
      if (Math.random() < 0.08) continue;
      const jx = x + (Math.random() - 0.5) * 2, c = cols[(Math.random() * cols.length) | 0];
      g.fillStyle = c;
      g.fillRect(jx, y + 4, 7, 6);
      g.fillStyle = faces[(Math.random() * faces.length) | 0];
      g.beginPath(); g.arc(jx + 3.5, y + 2.4, 2.3, 0, Math.PI * 2); g.fill();
      if (Math.random() < 0.06) { g.fillStyle = c; g.fillRect(jx - 2, y - 2, 11, 2); }
    }
  }
});
crowdTex.wrapS = crowdTex.wrapT = THREE.RepeatWrapping;
const drawBoard = (g: CanvasRenderingContext2D, wd: number, ht: number) => {
  g.fillStyle = '#16205a';
  g.fillRect(0, 0, wd, ht);
  g.font = '800 40px "Barlow Condensed", sans-serif';
  g.textBaseline = 'middle';
  const words = ['SWERVE FC', 'PIZZA TECHNOLOGIES', Clubs.home.name.toUpperCase(), 'SWERVE FC'];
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
/** Draws the boards again, for a new club name. */
export function redrawBoards() {
  const img = boardTex.image as HTMLCanvasElement;
  drawBoard(img.getContext('2d')!, img.width, img.height);
  for (const t of boards) t.needsUpdate = true;
}
// The board's lettering uses the game font; draw it again once the font has loaded.
document.fonts?.load('800 40px "Barlow Condensed"').then(redrawBoards);
boardTex.wrapS = THREE.RepeatWrapping;
const crowdMats: THREE.MeshLambertMaterial[] = [];
const crowdTexs: THREE.Texture[] = [];
const dotTex = canvasTex(64, 64, (g, wd) => {
  const r = g.createRadialGradient(wd / 2, wd / 2, 0, wd / 2, wd / 2, wd / 2);
  r.addColorStop(0, 'rgba(255,255,255,1)'); r.addColorStop(0.25, 'rgba(255,250,230,.8)'); r.addColorStop(1, 'rgba(255,240,200,0)');
  g.fillStyle = r; g.fillRect(0, 0, wd, wd);
});
const flashes: THREE.BufferAttribute[] = [];
/** The drawn stands and poles: shown until the Blender-built bowl (public/models/stadium.glb) loads. */
const fallback = new THREE.Group();
scene.add(fallback);
let crowdImg: HTMLImageElement | null = null;
function stand(len: number, x: number, z: number, rotY: number) {
  const grp = new THREE.Group();
  // Two tiers of fans raked at the same angle, the upper one set back behind a lit fascia.
  const tier = (h: number, y: number, z: number) => {
    const t = crowdTex.clone();
    t.needsUpdate = true;
    t.repeat.set(len / 34, h / 8.7); // about 30 px a metre each way
    t.userData.len = len;
    t.userData.h = h;
    const m = mat('#ffffff', { map: t, emissive: '#202a55', emissiveIntensity: 0.25 });
    crowdMats.push(m);
    crowdTexs.push(t);
    const tiers = new THREE.Mesh(new THREE.PlaneGeometry(len, h), m);
    tiers.position.set(0, y, z);
    tiers.rotation.x = -0.6;
    grp.add(tiers);
    // Phone and camera flashes, lit when the crowd goes up.
    const n = Math.round(len * h * 0.085), pos = new Float32Array(n * 3), col = new Float32Array(n * 3);
    for (let i = 0; i < n; i++) pos.set([(Math.random() - 0.5) * len, (Math.random() - 0.5) * (h - 1), 0.15], i * 3);
    const pg = new THREE.BufferGeometry();
    pg.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    const ca = new THREE.BufferAttribute(col, 3);
    pg.setAttribute('color', ca);
    flashes.push(ca);
    tiers.add(new THREE.Points(pg, new THREE.PointsMaterial({ size: 1.1, map: dotTex, vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })));
  };
  tier(13, 6.5, -2.5);
  tier(12, 18.15, -10.6);
  const ft = boardTex.clone();
  ft.needsUpdate = true;
  boards.push(ft);
  ft.repeat.set(len / 45, 1);
  const fascia = new THREE.Mesh(new THREE.BoxGeometry(len, 1.4, 1.4), mat('#0d1230', { map: ft, emissive: '#ffffff', emissiveMap: ft, emissiveIntensity: 0.45 }));
  fascia.position.set(0, 12.45, -6.7);
  grp.add(fascia);
  const dark = mat('#0d1230');
  const back = new THREE.Mesh(new THREE.BoxGeometry(len, 4.5, 0.4), dark);
  back.position.set(0, 25, -14.6);
  grp.add(back);
  const roof = new THREE.Mesh(new THREE.BoxGeometry(len, 0.8, 18), mat('#1a2148'));
  roof.position.set(0, 27.4, -12);
  roof.rotation.x = 0.06;
  grp.add(roof);
  // A strip of lights under the roof's front edge.
  const strip = new THREE.Mesh(new THREE.BoxGeometry(len, 0.18, 0.5), new THREE.MeshBasicMaterial({ color: '#fff3d6' }));
  strip.position.set(0, 26.6, -3.6);
  grp.add(strip);
  const bt = boardTex.clone();
  bt.needsUpdate = true;
  boards.push(bt);
  bt.repeat.set(len / 60, 1);
  const board = new THREE.Mesh(new THREE.BoxGeometry(len, 1, 0.2), mat('#ffffff', { map: bt, emissive: '#ffffff', emissiveMap: bt, emissiveIntensity: 0.6 }));
  board.position.set(0, 0.5, 3);
  // The boards stay when the Blender bowl replaces the drawn stands.
  const boardGrp = new THREE.Group();
  boardGrp.position.set(x, 0, z);
  boardGrp.rotation.y = rotY;
  boardGrp.add(board);
  scene.add(boardGrp);
  grp.position.set(x, 0, z);
  grp.rotation.y = rotY;
  fallback.add(grp);
}
// The photographed crowd (public/env/crowd.jpg, about 28 x 14 m of seating a tile) replaces the drawn one.
photo('env/crowd.jpg', img => {
  crowdImg = img;
  crowdMats.forEach((m, i) => {
    const old = crowdTexs[i];
    const t = photoTex(img, old.userData.len / 28, old.userData.h / 14);
    t.userData = old.userData;
    t.flipY = !old.userData.gltf;
    crowdTexs[i] = m.map = t;
    old.dispose();
    m.emissive.set('#3a4470');
    m.needsUpdate = true;
  });
});
stand(LEN + 40, -HW - 10, MIDZ, Math.PI / 2);
stand(LEN + 40, HW + 10, MIDZ, -Math.PI / 2);
stand(2 * HW + 40, 0, 9, Math.PI);
stand(2 * HW + 40, 0, -LEN - 9, 0);
for (const [x, z] of TOWERS) {
  const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.5, 0.8, LAMP_Y, 8), mat('#2a3160'));
  pole.position.set(x, LAMP_Y / 2, z);
  fallback.add(pole);
  const lamp = new THREE.Mesh(new THREE.BoxGeometry(9, 4, 1), new THREE.MeshBasicMaterial({ color: '#fffbe0' }));
  lamp.position.set(x, LAMP_Y, z);
  lamp.lookAt(0, 0, MIDZ);
  fallback.add(lamp);
  const halo = new THREE.Sprite(new THREE.SpriteMaterial({ map: dotTex, color: '#fff3cf', transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, opacity: 0.7, fog: false }));
  halo.position.set(x, LAMP_Y, z);
  halo.scale.setScalar(24);
  scene.add(halo);
}

// The stadium bowl built in Blender (tools/blender/build_stadium.py): terraces, rows of fans, the
// fascia, roof, trusses and floodlight banks. Its materials are named; the game supplies its own.
loading.push(new Promise((done) => new GLTFLoader().load(import.meta.env.BASE_URL + 'models/stadium.glb', (gltf) => {
  const bowl = gltf.scene;
  const crowdT = crowdImg ? photoTex(crowdImg, 1, 1) : crowdTex.clone();
  crowdT.wrapS = crowdT.wrapT = THREE.RepeatWrapping;
  crowdT.repeat.set(1, 1);
  crowdT.flipY = false; // glTF texture coordinates run top-down
  crowdT.needsUpdate = true;
  crowdT.userData = { len: 28, h: 14, gltf: true };
  const crowdM = mat('#ffffff', { map: crowdT, emissive: crowdImg ? '#3a4470' : '#202a55', emissiveIntensity: 0.25, side: THREE.DoubleSide });
  crowdMats.push(crowdM);
  crowdTexs.push(crowdT);
  const ft = boardTex.clone();
  ft.wrapS = THREE.RepeatWrapping;
  ft.flipY = false; // glTF texture coordinates run top-down
  ft.needsUpdate = true;
  boards.push(ft);
  const named: Record<string, THREE.Material> = {
    Concrete: mat('#5f6678'), Seats: mat('#1a2a5e'), Wall: mat('#262c48'), Roof: mat('#161c3c', { side: THREE.DoubleSide }),
    Steel: new THREE.MeshStandardMaterial({ color: '#3e4659', metalness: 0.4, roughness: 0.6 }),
    Lamp: new THREE.MeshBasicMaterial({ color: '#fffbe6' }),
    Fascia: mat('#0d1230', { map: ft, emissive: '#ffffff', emissiveMap: ft, emissiveIntensity: 0.45 }),
    Crowd: crowdM,
  };
  bowl.traverse((o) => {
    const m = o as THREE.Mesh;
    if (!m.isMesh) return;
    const name = (m.material as THREE.Material).name;
    m.material = named[name] ?? named.Concrete;
    m.geometry.computeVertexNormals();
    if (name === 'Crowd') {
      // Phone and camera flashes, scattered over the rows of fans.
      const src = m.geometry.getAttribute('position') as THREE.BufferAttribute;
      const n = 3500, pos = new Float32Array(n * 3), col = new Float32Array(n * 3);
      for (let i = 0; i < n; i++) {
        const a = Math.floor(Math.random() * src.count), b = Math.min(src.count - 1, a + 1), t = Math.random();
        pos.set([src.getX(a) + (src.getX(b) - src.getX(a)) * t, src.getY(a) + 0.3 + Math.random() * 0.5, src.getZ(a) + (src.getZ(b) - src.getZ(a)) * t], i * 3);
      }
      const pg = new THREE.BufferGeometry();
      pg.setAttribute('position', new THREE.BufferAttribute(pos, 3));
      const ca = new THREE.BufferAttribute(col, 3);
      pg.setAttribute('color', ca);
      flashes.push(ca);
      m.add(new THREE.Points(pg, new THREE.PointsMaterial({ size: 0.9, map: dotTex, vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })));
    }
  });
  scene.add(bowl);
  fallback.visible = false;
  done();
}, undefined, (e) => { console.warn('stadium model not loaded; keeping the drawn stands', e); done(); })));

/** Makes the crowd flash when they cheer: 0 calm .. 1 bouncing. */
export function crowdExcitement(k: number, t: number) {
  for (const m of crowdMats) m.emissiveIntensity = 0.25 + k * 0.35 * (0.5 + 0.5 * Math.sin(t * 18));
  // The stands bounce.
  for (const tx of crowdTexs) tx.offset.y = -Math.abs(Math.sin(t * 9)) * 0.03 * k;
  for (const a of flashes) {
    const c = a.array as Float32Array;
    for (let i = 0; i < c.length; i += 3) {
      const v = k > 0.05 && Math.random() < 0.035 * k ? 1 : c[i] * 0.55;
      c[i] = c[i + 1] = c[i + 2] = v < 0.02 ? 0 : v;
    }
    a.needsUpdate = true;
  }
}

// ====================================================================== goals
const GW = Pitch.goalHalfWidth, GH = Pitch.goalHeight, PR = Pitch.postRadius;
export interface NetView { lines: THREE.LineSegments; base: Float32Array; end: number; punch: number; at: THREE.Vector3 }
export const nets: NetView[] = [];
function goal(end: number) {
  const grp = new THREE.Group();
  // Painted aluminium: white and glossy, so the floodlights catch it.
  const white = new THREE.MeshStandardMaterial({ color: '#ffffff', roughness: 0.22, metalness: 0.05, emissive: '#3a3a3a' });
  const steel = new THREE.MeshStandardMaterial({ color: '#c9ced6', roughness: 0.35, metalness: 0.6 });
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
  const D = Pitch.netDepth, x0 = -GW - PR, x1 = GW + PR, top = GH + PR;
  // Steel frame behind the goal: ground bars round the net's foot and two stays from the bar's ends.
  const tube = (a: THREE.Vector3, b: THREE.Vector3, r = 0.025) => {
    const m = new THREE.Mesh(new THREE.CylinderGeometry(r, r, a.distanceTo(b), 8), steel);
    m.position.copy(a).add(b).multiplyScalar(0.5);
    m.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), b.clone().sub(a).normalize());
    m.castShadow = true;
    grp.add(m);
  };
  const V = (x: number, y: number, z: number) => new THREE.Vector3(x, y, z);
  tube(V(x0, 0.025, D), V(x1, 0.025, D));
  tube(V(x0, 0.025, PR), V(x0, 0.025, D));
  tube(V(x1, 0.025, PR), V(x1, 0.025, D));
  tube(V(x0, top, PR), V(x0, 0.6, D), 0.03);
  tube(V(x1, top, PR), V(x1, 0.6, D), 0.03);
  tube(V(x0, 0.6, D), V(x0, 0.025, D), 0.03);
  tube(V(x1, 0.6, D), V(x1, 0.025, D), 0.03);
  // Net: back, sides and roof as fine line grids in the end's frame (goal mouth at z=0, net toward
  // +z). The roof sags between the bar and the back, and the back and sides belly out a little.
  const pts: number[] = [];
  const step = 0.12;
  const bell = (t: number) => Math.sin(Math.PI * Math.min(1, Math.max(0, t)));
  const shape = (x: number, y: number, z: number): number[] => {
    const across = 1 - (x / x1) ** 2;
    if (y >= top - 1e-3) y -= 0.16 * bell((z - PR) / (D - PR)) * (0.4 + 0.6 * across);
    if (z >= D - 1e-3) z += 0.12 * bell(y / top) * across;
    if (Math.abs(x) >= x1 - 1e-3) x += Math.sign(x) * 0.08 * bell(y / top) * bell((z - PR) / (D - PR));
    return [x, y, z];
  };
  const grid = (f: (u: number, v: number) => number[], nu: number, nv: number) => {
    const P = (i: number, j: number) => shape(...(f(i / nu, j / nv) as [number, number, number]));
    for (let i = 0; i <= nu; i++) for (let j = 0; j <= nv; j++) {
      const a = P(i, j);
      if (i < nu) pts.push(...a, ...P(i + 1, j));
      if (j < nv) pts.push(...a, ...P(i, j + 1));
    }
  };
  const nx = Math.round((x1 - x0) / step), ny = Math.round(top / step), nz = Math.round((D - PR) / step);
  grid((u, v) => [x0 + (x1 - x0) * u, top * v, D], nx, ny);                // back
  grid((u, v) => [x0 + (x1 - x0) * u, top, PR + (D - PR) * v], nx, nz);     // roof
  grid((u, v) => [x0, top * v, PR + (D - PR) * u], nz, ny);                 // sides
  grid((u, v) => [x1, top * v, PR + (D - PR) * u], nz, ny);
  const geo = new THREE.BufferGeometry();
  const arr = new Float32Array(pts);
  geo.setAttribute('position', new THREE.BufferAttribute(arr.slice(), 3));
  const lines = new THREE.LineSegments(geo, new THREE.LineBasicMaterial({ color: '#eef2ff', transparent: true, opacity: 0.42 }));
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
/**
 * A player. armL/armR and legL/legR pivot at the shoulders and hips (callers may rotate them);
 * foreL/foreR and shinL/shinR pivot at the elbows and knees. The figure faces +z.
 */
export interface Figure {
  g: THREE.Group; body: THREE.Group; torso: THREE.Mesh;
  legL: THREE.Group; legR: THREE.Group; armL: THREE.Group; armR: THREE.Group;
  shinL: THREE.Group; shinR: THREE.Group; foreL: THREE.Group; foreR: THREE.Group;
  shirtMat: THREE.MeshStandardMaterial; shortsMat: THREE.MeshStandardMaterial; trimMat: THREE.MeshStandardMaterial; sleeveMat: THREE.MeshStandardMaterial;
  numberTex: THREE.CanvasTexture | null; phase: number;
  /** The joints, by the bone names the Blender model uses. */
  rig: Rig; head: THREE.Group;
  /** The built-in pieces, hidden once the Blender model is on. */
  old: THREE.Object3D[];
  look: Look | null;
  skinTone: string; hairColour: string; pick: (k: number) => number;
}
const geoCache = new Map<string, THREE.BufferGeometry>();
const cached = <T extends THREE.BufferGeometry>(k: string, make: () => T) => {
  if (!geoCache.has(k)) geoCache.set(k, make());
  return geoCache.get(k)! as T;
};
/** A tapered limb piece hanging down from its pivot; its rounded top tucks into the joint above. */
const seg = (r1: number, r2: number, len: number) => cached(`seg${r1},${r2},${len}`, () => {
  const rm = (r1 + r2) / 2;
  const g = new THREE.CapsuleGeometry(rm, Math.max(0.01, len + r1 - 2 * rm), 4, 10);
  const pos = g.attributes.position;
  for (let i = 0; i < pos.count; i++) {
    const y = pos.getY(i) - (len + r1) / 2 + r1; // top at +r1, bottom at -len
    const t = THREE.MathUtils.clamp(-y / len, 0, 1);
    const k = (r1 + (r2 - r1) * t) / rm;
    pos.setXYZ(i, pos.getX(i) * k, y, pos.getZ(i) * k);
  }
  g.computeVertexNormals();
  return g;
});
// Chest to waist, turned on a lathe and flattened front to back.
const torsoGeo = cached('torso', () => {
  const pts = [[0.0, 0.86], [0.17, 0.88], [0.185, 0.98], [0.2, 1.12], [0.235, 1.3], [0.24, 1.4], [0.2, 1.5], [0.1, 1.55], [0.0, 1.56]]
    .map(([r, y]) => new THREE.Vector2(r, y));
  const g = new THREE.LatheGeometry(pts, 18);
  g.scale(1, 1, 0.62);
  return g;
});
const shortsGeo = cached('shorts', () => {
  const pts = [[0.0, 0.8], [0.2, 0.8], [0.205, 0.9], [0.19, 1.0], [0.0, 1.0]].map(([r, y]) => new THREE.Vector2(r, y));
  const g = new THREE.LatheGeometry(pts, 18);
  g.scale(1, 1, 0.7);
  return g;
});
const headGeo = cached('head', () => { const g = new THREE.SphereGeometry(0.115, 16, 12); g.scale(0.9, 1.08, 1); return g; });
// Hair follows the skull: a slightly larger head shape, cut at the brow and tipped back.
const hairCap = (k: string, cover: number, tilt: number, grow: number) => cached(k, () => {
  const g = new THREE.SphereGeometry(0.115 * grow, 18, 10, 0, Math.PI * 2, 0, Math.PI * cover);
  g.rotateX(-tilt);
  g.scale(0.9, 1.08, 1);
  return g;
});
const hairGeos = [hairCap('hair0', 0.5, 0.35, 1.06), hairCap('hair1', 0.58, 0.5, 1.09), hairCap('hair2', 0.45, 0.3, 1.035)];
const earGeo = cached('ear', () => { const g = new THREE.SphereGeometry(0.025, 6, 6); g.scale(0.6, 1, 0.8); return g; });
const noseGeo = cached('nose', () => { const g = new THREE.SphereGeometry(0.019, 8, 6); g.scale(0.9, 0.8, 1); return g; });
// The cartoon face: big eyes with a glint, brows and a smile. Flattened so they sit on the head.
const eyeGeo = cached('eye', () => { const g = new THREE.SphereGeometry(0.027, 12, 10); g.scale(0.9, 1.1, 0.55); return g; });
const pupilGeo = cached('pupil', () => { const g = new THREE.SphereGeometry(0.0145, 10, 8); g.scale(1, 1.1, 0.45); return g; });
const glintGeo = cached('glint', () => new THREE.SphereGeometry(0.0045, 6, 4));
const browGeo = cached('brow', () => new THREE.CapsuleGeometry(0.0055, 0.03, 2, 6).rotateZ(Math.PI / 2));
const smileGeo = cached('smile', () => new THREE.TorusGeometry(0.024, 0.0035, 5, 14, Math.PI).rotateZ(Math.PI));
// A tuft of hair: a squashed blob; a few of them make a quiff or curls.
const tuftGeo = cached('tuft', () => { const g = new THREE.SphereGeometry(0.045, 10, 8); g.scale(1, 0.6, 1.2); return g; });
const eyeWhite = new THREE.MeshBasicMaterial({ color: '#f7f7f2' }), pupilMat = new THREE.MeshBasicMaterial({ color: '#2a1a12' });
const mouthMat = new THREE.MeshBasicMaterial({ color: '#5a2420' });
/** Head size against a real one: the players are drawn as cartoons with big heads. */
const HEAD_SCALE = 1.38;
const handGeo = cached('hand', () => { const g = new THREE.SphereGeometry(0.045, 8, 6); g.scale(0.8, 1.2, 0.9); return g; });
const bootGeo = cached('boot', () => { const g = new THREE.CapsuleGeometry(0.048, 0.16, 4, 8); g.rotateX(Math.PI / 2); g.scale(1, 0.9, 1); return g; });
const soleGeo = cached('sole', () => new THREE.BoxGeometry(0.1, 0.02, 0.25));
const bootMat = mat('#16181f'), soleMat = mat('#e8e8e8');

function numberBack(n: number, ink: string, outline = '') {
  return canvasTex(128, 128, (g, wd, ht) => {
    g.clearRect(0, 0, wd, ht);
    g.font = '800 84px "Barlow Condensed", sans-serif';
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    if (outline) {
      // On a striped shirt the number gets an outline so it reads across the stripes.
      g.lineWidth = 10;
      g.lineJoin = 'round';
      g.strokeStyle = outline;
      g.strokeText(String(n), wd / 2, ht / 2 + 4);
    }
    g.fillStyle = ink;
    g.fillText(String(n), wd / 2, ht / 2 + 4);
  });
}

/** Vertical stripes for a shirt: the shirt colour with bands of the stripe colour, about nine round the body. */
const stripeTexs = new Map<string, THREE.Texture>();
function stripeTex(shirt: string, stripe: string) {
  const key = shirt + stripe;
  let t = stripeTexs.get(key);
  if (!t) {
    t = canvasTex(64, 4, (g, wd, ht) => {
      g.fillStyle = shirt;
      g.fillRect(0, 0, wd, ht);
      g.fillStyle = stripe;
      g.fillRect(wd / 2, 0, wd / 2, ht);
    });
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.repeat.set(9, 1);
    t.magFilter = THREE.LinearFilter;
    stripeTexs.set(key, t);
  }
  return t;
}

const feetGeo = new THREE.PlaneGeometry(0.9, 0.9);
let feetMat: THREE.MeshBasicMaterial;
{
  const t = canvasTex(64, 64, (g, wd) => {
    const r = g.createRadialGradient(wd / 2, wd / 2, 0, wd / 2, wd / 2, wd / 2);
    r.addColorStop(0, 'rgba(0,0,0,0.55)'); r.addColorStop(0.5, 'rgba(0,0,0,0.25)'); r.addColorStop(1, 'rgba(0,0,0,0)');
    g.fillStyle = r; g.fillRect(0, 0, wd, wd);
  });
  feetMat = new THREE.MeshBasicMaterial({ map: t, transparent: true, depthWrite: false });
}
const HIP_Y = 0.86, THIGH = 0.43, SHIN = 0.4, UPPER_ARM = 0.3, FORE_ARM = 0.27;
export function makeFigure(seed: number): Figure {
  const r = (k: number) => Math.abs(Math.sin(seed * 12.9898 + k * 78.233) * 43758.5453) % 1;
  const g = new THREE.Group(), body = new THREE.Group();
  g.add(body);
  const skinTone = skins[Math.floor(r(1) * skins.length)];
  const skin = skinMaterial(skinTone);
  const shirtMat = clothMaterial(), shortsMat = clothMaterial(), trimMat = ribMaterial(), sleeveMat = shirtMat;
  const old: THREE.Object3D[] = [];
  const mesh = (geo: THREE.BufferGeometry, m: THREE.Material, parent: THREE.Object3D, x = 0, y = 0, z = 0, shadow = true) => {
    const o = new THREE.Mesh(geo, m);
    o.position.set(x, y, z);
    o.castShadow = shadow;
    parent.add(o);
    old.push(o);
    return o;
  };
  // Where the four floodlight shadows overlap under the feet: a soft dark patch on the grass.
  const feet = new THREE.Mesh(feetGeo, feetMat);
  feet.rotation.x = -Math.PI / 2;
  feet.position.y = 0.011;
  feet.renderOrder = -1;
  g.add(feet);
  const torso = mesh(torsoGeo, shirtMat, body);
  const collar = mesh(cached('collar', () => new THREE.TorusGeometry(0.075, 0.018, 6, 16).rotateX(Math.PI / 2)), trimMat, body, 0, 1.55, 0, false);
  collar.scale.set(1, 1, 0.9);
  mesh(shortsGeo, shortsMat, body);
  mesh(seg(0.055, 0.05, 0.12), skin, body, 0, 1.64);
  const head = new THREE.Group();
  head.position.y = 1.6 + 0.124 * HEAD_SCALE * 0.9;
  // A few face shapes: a little wider or narrower, longer or rounder.
  head.scale.set(HEAD_SCALE * (0.95 + 0.1 * r(5)), HEAD_SCALE * (0.96 + 0.08 * r(6)), HEAD_SCALE * (0.97 + 0.06 * r(7)));
  body.add(head);
  mesh(headGeo, skin, head);
  const hairColour = hairs[Math.floor(r(2) * hairs.length)];
  const hairMat = mat(hairColour);
  const style = Math.floor(r(4) * 4); // 0 quiff, 1 curls, 2 short, 3 shaved
  if (style < 3) mesh(hairGeos[style], hairMat, head, 0, 0.004, -0.004);
  if (style === 0) {
    // A swept-up quiff over the forehead, like the reference art.
    for (const [x, y, z, s] of [[0, 0.135, 0.06, 1.25], [-0.045, 0.125, 0.045, 1], [0.045, 0.125, 0.045, 1], [0, 0.145, 0.005, 1.2], [-0.04, 0.13, -0.035, 1], [0.04, 0.128, -0.04, 0.95], [0, 0.125, -0.07, 1]]) {
      const t = mesh(tuftGeo, hairMat, head, x, y, z, false);
      t.scale.setScalar(s);
      t.rotation.x = -0.5;
    }
  } else if (style === 1) {
    for (let i = 0; i < 12; i++) {
      const a = (i / 12) * Math.PI * 2, rr = 0.045 + (i % 2) * 0.035;
      const t = mesh(tuftGeo, hairMat, head, Math.cos(a) * rr, 0.13 - (i % 2) * 0.02, Math.sin(a) * rr - 0.01, false);
      t.scale.setScalar(0.75);
    }
  }
  mesh(earGeo, skin, head, -0.102, 0, 0, false);
  mesh(earGeo, skin, head, 0.102, 0, 0, false);
  mesh(noseGeo, skin, head, 0, -0.018, 0.112, false);
  for (const side of [-1, 1]) {
    const eye = mesh(eyeGeo, eyeWhite, head, side * 0.04, 0.014, 0.097, false);
    eye.rotation.y = side * 0.35;
    mesh(pupilGeo, pupilMat, head, side * 0.042, 0.011, 0.109, false);
    mesh(glintGeo, eyeWhite, head, side * 0.042 + 0.006, 0.018, 0.1145, false);
    const brow = mesh(browGeo, hairMat, head, side * 0.041, 0.05, 0.1, false);
    brow.rotation.set(-0.3, side * 0.35, side * -0.12);
  }
  mesh(smileGeo, mouthMat, head, 0, -0.052, 0.1, false).rotation.x = -0.35;

  const limb = (parent: THREE.Object3D, x: number, y: number) => {
    const p = new THREE.Group();
    p.position.set(x, y, 0);
    parent.add(p);
    return p;
  };
  const feetJ: THREE.Group[] = [];
  const legs = [-1, 1].map((side) => {
    const hip = limb(body, side * 0.1, HIP_Y);
    mesh(seg(0.1, 0.09, 0.2), shortsMat, hip); // shorts leg
    mesh(seg(0.088, 0.065, THIGH), skin, hip);                      // thigh
    const knee = limb(hip, 0, -THIGH);
    mesh(seg(0.066, 0.05, SHIN), skin, knee);                       // shin
    mesh(seg(0.071, 0.056, SHIN * 0.75), trimMat, knee, 0, -SHIN * 0.2); // sock
    const foot = limb(knee, 0, -SHIN);
    feetJ.push(foot);
    mesh(bootGeo, bootMat, foot, 0, -0.028, 0.045);
    mesh(soleGeo, soleMat, foot, 0, -0.072, 0.045, false);
    return [hip, knee];
  });
  const arms = [-1, 1].map((side) => {
    const sh = limb(body, side * 0.205, 1.45);
    mesh(seg(0.064, 0.056, 0.15), sleeveMat, sh); // sleeve
    mesh(seg(0.052, 0.042, UPPER_ARM), skin, sh);
    const el = limb(sh, 0, -UPPER_ARM);
    mesh(seg(0.042, 0.033, FORE_ARM), skin, el);
    mesh(handGeo, skin, el, 0, -FORE_ARM - 0.03, 0);
    return [sh, el];
  });
  scene.add(g);
  const f: Figure = {
    g, body, torso, legL: legs[0][0], legR: legs[1][0], shinL: legs[0][1], shinR: legs[1][1],
    armL: arms[0][0], armR: arms[1][0], foreL: arms[0][1], foreR: arms[1][1],
    shirtMat, shortsMat, trimMat, sleeveMat, numberTex: null, phase: r(3) * 6,
    rig: {
      body, head, legL: legs[0][0], shinL: legs[0][1], footL: feetJ[0], armL: arms[0][0], foreL: arms[0][1],
      legR: legs[1][0], shinR: legs[1][1], footR: feetJ[1], armR: arms[1][0], foreR: arms[1][1],
    },
    head, old, look: null, skinTone, hairColour, pick: (k: number) => r(k),
  };
  if (character) putOn(f, character);
  else made.push(f);
  return f;
}

// ====================================================================== the Blender players
// The film-style players (tools/blender/build_character.py): once the model loads, every figure,
// old and new, wears it; the built-in pieces stay as the fallback.
let character: Character | null = null;
/** Figures made before the model arrived, to dress when it does. */
const made: Figure[] = [];
const dressed: Figure[] = [];
function putOn(f: Figure, ch: Character) {
  if (f.look) return;
  f.look = dressCharacter(ch, {
    rig: f.rig, root: f.g, head: f.head, pick: f.pick, skin: f.skinTone, hair: f.hairColour,
    shirt: f.shirtMat, shorts: f.shortsMat, trim: f.trimMat,
  });
  for (const o of f.old) o.visible = false;
  dressed.push(f);
}
loading.push(loadCharacter(import.meta.env.BASE_URL + 'models/character.glb').then((ch) => {
  character = ch;
  if (ch) for (const f of made) putOn(f, ch);
  made.length = 0;
}));
/** Close players get the detailed model, distant ones the lighter one. */
const NEAR = 14;
const _p = new THREE.Vector3();
scene.onBeforeRender = (_r, _s, cam) => {
  for (const f of dressed) {
    if (!f.g.visible) continue;
    f.g.getWorldPosition(_p);
    showLevel(f.look!, _p.distanceTo(cam.position) < NEAR);
  }
};

let numberPlanes = new WeakMap<Figure, THREE.Mesh>();
export function dressFigure(f: Figure, shirt: string, shorts: string, trim: string, number = 0, stripes = '') {
  f.shirtMat.color.set(stripes ? '#ffffff' : shirt);
  f.shirtMat.map = stripes ? stripeTex(shirt, stripes) : null;
  f.shirtMat.needsUpdate = true;
  f.shortsMat.color.set(shorts);
  f.trimMat.color.set(trim);
  let plane = numberPlanes.get(f);
  if (number > 0) {
    const ink = luminance(shirt) > 0.55 ? '#141a33' : '#ffffff';
    f.numberTex?.dispose();
    f.numberTex = numberBack(number, stripes ? (luminance(shirt) > 0.55 ? '#141a33' : '#ffffff') : ink, stripes ? shirt : '');
    if (!plane) {
      plane = new THREE.Mesh(new THREE.PlaneGeometry(0.3, 0.3), new THREE.MeshBasicMaterial({ transparent: true }));
      plane.position.set(0, 1.24, -0.137);
      plane.rotation.set(-0.08, Math.PI, 0);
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

const ease = (t: number) => t * t * (3 - 2 * t);
const lerp = THREE.MathUtils.lerp;
/** Running, standing or kicking (kick runs 1 → 0 over the strike). */
export function animateFigure(f: Figure, speed: number, dt: number, kick = 0) {
  if (f.look) faceTick(f.look.face, dt, 0, kick > 0 ? 0.25 : 0);
  f.phase += dt * (2.5 + speed * 1.5);
  const s = Math.min(1, speed / 6.5);
  const sw = Math.sin(f.phase), cw = Math.cos(f.phase);
  // Legs: + swings a leg back. The knee folds most while the leg comes through.
  f.legL.rotation.set(sw * 0.8 * s - 0.05 * s, 0, 0);
  f.legR.rotation.set(-sw * 0.8 * s - 0.05 * s, 0, 0);
  f.shinL.rotation.set(0.06 + s * (0.25 + 1.25 * Math.max(0, -cw)), 0, 0);
  f.shinR.rotation.set(0.06 + s * (0.25 + 1.25 * Math.max(0, cw)), 0, 0);
  // Arms swing against the legs, elbows bent more as the pace picks up.
  f.armL.rotation.set(-sw * 0.75 * s, 0, -0.1 - 0.05 * s);
  f.armR.rotation.set(sw * 0.75 * s, 0, 0.1 + 0.05 * s);
  f.foreL.rotation.set(-0.25 - 1.05 * s + Math.min(0, sw) * 0.25 * s, 0, 0);
  f.foreR.rotation.set(-0.25 - 1.05 * s - Math.max(0, sw) * 0.25 * s, 0, 0);
  // Lean into the run, bob and twist a little; breathe when standing.
  f.body.position.y = Math.abs(sw) * 0.06 * s - 0.03 * s + (1 - s) * Math.sin(f.phase * 0.6) * 0.006;
  f.body.rotation.set(0.12 * s, sw * 0.08 * s, 0);
  if (kick > 0) {
    // Plant, draw the kicking leg back with the knee folded, then snap through and follow through.
    const k = 1 - kick;
    let hip: number, knee: number;
    if (k < 0.25) { const u = ease(k / 0.25); hip = lerp(0, 0.95, u); knee = lerp(0.2, 1.7, u); }
    else if (k < 0.5) { const u = ease((k - 0.25) / 0.25); hip = lerp(0.95, -1.35, u); knee = lerp(1.7, 0.05, u); }
    else { const u = ease((k - 0.5) / 0.5); hip = lerp(-1.35, -0.5, u); knee = lerp(0.05, 0.35, u); }
    f.legR.rotation.set(hip, 0, 0);
    f.shinR.rotation.set(knee, 0, 0);
    f.legL.rotation.set(-0.15, 0, 0);
    f.shinL.rotation.set(0.35, 0, 0);
    f.armL.rotation.set(-0.3, 0, -1.0);
    f.foreL.rotation.set(-0.5, 0, 0);
    f.armR.rotation.set(0.5, 0, 0.45);
    f.body.rotation.set(-0.12 + 0.2 * Math.min(1, k / 0.5), 0.25 * (1 - k), 0);
    f.body.position.y = -0.04;
  }
}

/** A celebration: jump with both fists up. */
export function cheerFigure(f: Figure, t: number) {
  const hop = Math.abs(Math.sin(t * 7));
  // A grin, then shouting in time with the jumps.
  if (f.look) setFace(f.look.face, 1, t < 0.35 ? 0 : 0.55 + 0.45 * hop);
  f.armL.rotation.set(-0.2, 0, -2.6 + Math.sin(t * 9) * 0.2);
  f.armR.rotation.set(-0.2, 0, 2.6 - Math.sin(t * 9) * 0.2);
  f.foreL.rotation.set(-0.35, 0, 0);
  f.foreR.rotation.set(-0.35, 0, 0);
  f.legL.rotation.set(-0.35 * (1 - hop), 0, -0.05);
  f.legR.rotation.set(-0.35 * (1 - hop), 0, 0.05);
  f.shinL.rotation.set(0.7 * (1 - hop), 0, 0);
  f.shinR.rotation.set(0.7 * (1 - hop), 0, 0);
  f.body.rotation.set(-0.08, 0, 0);
  f.body.position.y = hop * 0.22 - 0.08 * (1 - hop);
}

/** A keeper's limbs: reach 0..1 raises the arms (the body's lean is set by the caller). */
export function keeperPose(f: Figure, reach: number, holding = false) {
  f.body.rotation.set(0, 0, 0);
  f.body.position.y = 0;
  if (holding) {
    f.armL.rotation.set(-1.2, 0, 0.3);
    f.armR.rotation.set(-1.2, 0, -0.3);
    f.foreL.rotation.set(-1.1, 0, 0);
    f.foreR.rotation.set(-1.1, 0, 0);
  } else {
    const up = 0.55 + reach * 2.3;
    f.armL.rotation.set(-0.35 * (1 - reach), 0, -up);
    f.armR.rotation.set(-0.35 * (1 - reach), 0, up);
    // Elbows bent in the ready stance, straight at full stretch.
    f.foreL.rotation.set(-0.9 * (1 - reach), 0, 0);
    f.foreR.rotation.set(-0.9 * (1 - reach), 0, 0);
  }
  // Knees flexed in the set position; legs spread as the dive opens.
  f.legL.rotation.set(-0.25 * (1 - reach), 0, -0.14 - reach * 0.25);
  f.legR.rotation.set(-0.25 * (1 - reach), 0, 0.14 + reach * 0.25);
  f.shinL.rotation.set(0.45 * (1 - reach) + 0.1, 0, 0);
  f.shinR.rotation.set(0.45 * (1 - reach) + 0.1, 0, 0);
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
  f.shinL.rotation.set(0.06, 0, 0);
  f.shinR.rotation.set(0.06, 0, 0);
  f.foreL.rotation.set(-0.25, 0, 0);
  f.foreR.rotation.set(-0.25, 0, 0);
  f.armL.rotation.set(0, 0, -0.08);
  f.armR.rotation.set(0, 0, 0.08);
  f.body.rotation.set(0, 0, 0);
  f.body.position.y = 0;
}

// ====================================================================== the ball
// A glossy ball: the printed skin under a clear coat.
const ballMat = new THREE.MeshPhysicalMaterial({ color: '#ffffff', roughness: 0.5, clearcoat: 0.9, clearcoatRoughness: 0.18 });
/**
 * Panel layout of a classic 32-panel ball on the sphere's texture: which panel each pixel lies in,
 * and how close it is to a seam. Pentagon centres are an icosahedron's 12 corners, hexagon centres
 * its 20 face centres; a direction belongs to the face of the truncated icosahedron it passes
 * through (largest dot over that face's distance from the centre).
 */
const BALL_W = 1024, BALL_H = 512;
const ballPanels = (() => {
  const phi = (1 + Math.sqrt(5)) / 2;
  const ico: THREE.Vector3[] = [];
  for (const a of [-1, 1]) for (const b of [-1, 1]) ico.push(new THREE.Vector3(0, a, b * phi), new THREE.Vector3(a, b * phi, 0), new THREE.Vector3(b * phi, 0, a));
  const faces: THREE.Vector3[] = [];
  const edge = ico[0].distanceTo(ico.reduce((m, v) => (v !== ico[0] && v.distanceTo(ico[0]) < m.distanceTo(ico[0]) ? v : m), ico[1]));
  for (let i = 0; i < 12; i++) for (let j = i + 1; j < 12; j++) for (let k = j + 1; k < 12; k++) {
    const near = (a: THREE.Vector3, b: THREE.Vector3) => Math.abs(a.distanceTo(b) - edge) < 1e-6;
    if (near(ico[i], ico[j]) && near(ico[j], ico[k]) && near(ico[i], ico[k])) faces.push(ico[i].clone().add(ico[j]).add(ico[k]));
  }
  const centres = [...ico.map((v) => v.clone().normalize()), ...faces.map((v) => v.clone().normalize())];
  const dist = centres.map((_, i) => (i < 12 ? 2.3274 : 2.2673)); // pentagon and hexagon in-radii, edge 1
  const pent = new Uint8Array(BALL_W * BALL_H), seam = new Float32Array(BALL_W * BALL_H);
  for (let py = 0; py < BALL_H; py++) {
    const th = ((py + 0.5) / BALL_H) * Math.PI, st = Math.sin(th), ct = Math.cos(th);
    for (let px = 0; px < BALL_W; px++) {
      const ph = ((px + 0.5) / BALL_W) * Math.PI * 2;
      const dx = -Math.cos(ph) * st, dy = ct, dz = Math.sin(ph) * st;
      let b1 = -1, b2 = -1, bi = 0;
      for (let i = 0; i < 32; i++) {
        const c = centres[i], s = (c.x * dx + c.y * dy + c.z * dz) / dist[i];
        if (s > b1) { b2 = b1; b1 = s; bi = i; } else if (s > b2) b2 = s;
      }
      const k = py * BALL_W + px;
      pent[k] = bi < 12 ? 1 : 0;
      seam[k] = Math.min(1, (b1 - b2) / 0.006); // 0 on a seam, 1 well inside a panel
    }
  }
  return { pent, seam };
})();
// Recessed seams: the bump map is dark along them.
const ballBump = canvasTex(BALL_W, BALL_H, (g, wd, ht) => {
  const img = g.createImageData(wd, ht);
  for (let i = 0; i < wd * ht; i++) {
    const v = 255 * (0.35 + 0.65 * Math.sqrt(ballPanels.seam[i]));
    img.data[i * 4] = img.data[i * 4 + 1] = img.data[i * 4 + 2] = v;
    img.data[i * 4 + 3] = 255;
  }
  g.putImageData(img, 0, 0);
});
ballBump.colorSpace = THREE.NoColorSpace;
ballMat.bumpMap = ballBump;
ballMat.bumpScale = 1.5;
export const ballMesh = new THREE.Mesh(new THREE.SphereGeometry(Pitch.ballRadius, 28, 20), ballMat);
ballMesh.castShadow = true;
scene.add(ballMesh);
// A soft dark patch right under the ball, where the floodlights can't reach.
const contactTex = canvasTex(64, 64, (g, wd) => {
  const r = g.createRadialGradient(wd / 2, wd / 2, 0, wd / 2, wd / 2, wd / 2);
  r.addColorStop(0, 'rgba(0,0,0,0.85)'); r.addColorStop(0.45, 'rgba(0,0,0,0.45)'); r.addColorStop(1, 'rgba(0,0,0,0)');
  g.fillStyle = r; g.fillRect(0, 0, wd, wd);
});
const ballShadow = new THREE.Mesh(new THREE.PlaneGeometry(Pitch.ballRadius * 3, Pitch.ballRadius * 3), new THREE.MeshBasicMaterial({ map: contactTex, transparent: true, depthWrite: false }));
ballShadow.rotation.x = -Math.PI / 2;
scene.add(ballShadow);
const glow = new THREE.PointLight('#ffb070', 0, 4);
ballMesh.add(glow);

export function skinBall(skin: BallSkin) {
  ballMat.map?.dispose();
  ballMat.map = canvasTex(BALL_W, BALL_H, (g, wd, ht) => {
    g.fillStyle = skin.primary;
    g.fillRect(0, 0, wd, ht);
    g.fillStyle = skin.secondary;
    g.strokeStyle = skin.secondary;
    if (skin.pattern === 'stripes') {
      for (let i = 0; i < 8; i++) g.fillRect(i * 128, 0, 52, ht);
    } else if (skin.pattern === 'spots') {
      for (let i = 0; i < 40; i++) { g.beginPath(); g.arc((i * 194) % wd, (i * 106) % ht, 24 + (i % 3) * 12, 0, Math.PI * 2); g.fill(); }
    } else if (skin.pattern !== 'panels') {
      g.lineWidth = 28;
      for (let i = 0; i < 6; i++) { g.beginPath(); for (let x = 0; x <= wd; x += 8) g.lineTo(x, i * 92 + Math.sin(x / 80 + i) * 44); g.stroke(); }
    }
    // The panels: the classic pattern colours the pentagons; every skin gets the stitched seams.
    const img = g.getImageData(0, 0, wd, ht), d = img.data, hx = new THREE.Color(skin.secondary).getHex();
    const sec = { r: (hx >> 16) / 255, g: ((hx >> 8) & 255) / 255, b: (hx & 255) / 255 };
    for (let i = 0; i < wd * ht; i++) {
      if (skin.pattern === 'panels' && ballPanels.pent[i]) { d[i * 4] = sec.r * 255; d[i * 4 + 1] = sec.g * 255; d[i * 4 + 2] = sec.b * 255; }
      const k = 0.55 + 0.45 * Math.min(1, ballPanels.seam[i] * 1.4);
      d[i * 4] *= k; d[i * 4 + 1] *= k; d[i * 4 + 2] *= k;
    }
    g.putImageData(img, 0, 0);
  });
  ballMat.emissive.set(skin.glow ? skin.secondary : '#000000');
  ballMat.emissiveIntensity = skin.glow ? 0.35 : 0;
  glow.color.set(skin.secondary);
  glow.intensity = skin.glow ? 3 : 0;
  trailColor.set(skin.glow ? skin.secondary : '#ffd76a');
  ballMat.needsUpdate = true;
}

// A fading ribbon behind a hard-hit ball.
const TRAIL = 26;
const trailPts: { p: THREE.Vector3; age: number }[] = [];
const trailGeo = new THREE.BufferGeometry();
trailGeo.setAttribute('position', new THREE.BufferAttribute(new Float32Array(TRAIL * 2 * 3), 3));
trailGeo.setAttribute('color', new THREE.BufferAttribute(new Float32Array(TRAIL * 2 * 4), 4));
{
  const idx: number[] = [];
  for (let i = 0; i < TRAIL - 1; i++) idx.push(i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2);
  trailGeo.setIndex(idx);
}
const trailMesh = new THREE.Mesh(trailGeo, new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, depthWrite: false, side: THREE.DoubleSide }));
trailMesh.frustumCulled = false;
scene.add(trailMesh);
const trailColor = new THREE.Color('#ffd76a');
const tv = new THREE.Vector3(), tside = new THREE.Vector3(), tview = new THREE.Vector3();
function updateTrail(dt: number, speed: number) {
  const head = ballMesh.position;
  if (trailPts.length && trailPts[0].p.distanceTo(head) > 4) trailPts.length = 0; // the ball was placed, not hit
  for (const t of trailPts) t.age += dt;
  if (speed > 13 && ballMesh.visible) trailPts.unshift({ p: head.clone(), age: 0 });
  while (trailPts.length > TRAIL || (trailPts.length && trailPts[trailPts.length - 1].age > 0.32)) trailPts.pop();
  const pos = trailGeo.attributes.position.array as Float32Array, col = trailGeo.attributes.color.array as Float32Array;
  col.fill(0);
  const n = trailPts.length;
  for (let i = 0; i < n; i++) {
    const p = trailPts[i].p, q = trailPts[Math.min(n - 1, i + 1)].p, o = trailPts[Math.max(0, i - 1)].p;
    tv.subVectors(o, q);
    tview.subVectors(camera.position, p);
    tside.crossVectors(tv, tview).normalize();
    const f = 1 - i / Math.max(1, n - 1), life = Math.max(0, 1 - trailPts[i].age / 0.32);
    const wd = Pitch.ballRadius * 0.9 * f;
    pos.set([p.x + tside.x * wd, p.y + tside.y * wd, p.z + tside.z * wd, p.x - tside.x * wd, p.y - tside.y * wd, p.z - tside.z * wd], i * 6);
    const a = 0.75 * f * life;
    col.set([trailColor.r, trailColor.g, trailColor.b, a, trailColor.r, trailColor.g, trailColor.b, a], i * 8);
  }
  for (let i = n; i < TRAIL; i++) pos.set(pos.subarray(Math.max(0, n - 1) * 6, Math.max(0, n - 1) * 6 + 6), i * 6);
  trailGeo.attributes.position.needsUpdate = true;
  trailGeo.attributes.color.needsUpdate = true;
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
  (ballShadow.material as THREE.MeshBasicMaterial).opacity = Math.min(1, 0.85 / s);
  updateTrail(dt, Math.hypot(v.x, v.y, v.z));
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
