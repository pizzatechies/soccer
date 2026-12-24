import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';

/**
 * The film-style players modelled in Blender (tools/blender/build_character.py).
 *
 * The model is skinned to bones named after the game's rig groups. The game doesn't use the file's
 * bones: each figure's own rig groups become the bones, and only the joint indices and weights come
 * from the file. So every animation in stage.ts moves the new bodies unchanged.
 */

/** How far out the arms hang in the pose the body was modelled in (radians from straight down). */
export const A_POSE = 0.35;

/** A figure's joints, by the bone names the model uses (body, head, legL, shinL, footL, armL, foreL, …R). */
export type Rig = Record<string, THREE.Object3D>;

/** Puts the rig in the pose the model was made in: everything at rest, arms out A_POSE. */
function bindPose(rig: Rig) {
  for (const o of Object.values(rig)) o.rotation.set(0, 0, 0);
  rig.body.position.y = 0;
  rig.armL.rotation.z = -A_POSE;
  rig.armR.rotation.z = A_POSE;
}

/**
 * The bone inverses for these joints: each joint's place in the bind pose, relative to the figure's
 * root. Works whatever pose the figure is in, and leaves the pose as it found it.
 */
export function restInverses(rig: Rig, names: string[], root: THREE.Object3D): THREE.Matrix4[] {
  const saved = Object.values(rig).map((o) => [o, o.position.clone(), o.rotation.clone()] as const);
  bindPose(rig);
  root.updateMatrixWorld(true);
  const rootInv = root.matrixWorld.clone().invert();
  const out = names.map((n) => {
    const j = rig[n];
    if (!j) throw new Error(`the rig has no joint "${n}"`);
    return rootInv.clone().multiply(j.matrixWorld).invert();
  });
  for (const [o, p, r] of saved) {
    o.position.copy(p);
    o.rotation.copy(r);
  }
  root.updateMatrixWorld(true);
  return out;
}

/** A skinned mesh moved by the rig's own joints. Add it to the figure's root, unmoved. */
export function skinTo(geo: THREE.BufferGeometry, material: THREE.Material | THREE.Material[], rig: Rig, names: string[], inverses: THREE.Matrix4[]) {
  const mesh = new THREE.SkinnedMesh(geo, material);
  const bones = names.map((n) => rig[n] as THREE.Bone);
  mesh.bind(new THREE.Skeleton(bones, inverses.map((m) => m.clone())), new THREE.Matrix4());
  return mesh;
}

// ====================================================================== loading the model

export const HAIR_STYLES = ['Quiff', 'Curls', 'Braids', 'Buzz', 'TiedBack'] as const;
const EYE_R = 0.025;

export interface Character {
  names: string[];
  body: Record<string, THREE.BufferGeometry>;
  bodyLod: Record<string, THREE.BufferGeometry>;
  head: THREE.BufferGeometry;
  headLod: THREE.BufferGeometry;
  eyes: THREE.BufferGeometry;
  mouthAt: THREE.Vector3;
  hair: Record<string, { near: THREE.BufferGeometry; far: THREE.BufferGeometry }>;
  brows: THREE.BufferGeometry;
  beard: THREE.BufferGeometry;
  /** Lips and eyelid creases painted over the face's skin. */
  facePaint: THREE.Texture | null;
  merged: Map<string, THREE.BufferGeometry>;
}

/** Loads public/models/character.glb, or gives null if it can't. */
export function loadCharacter(url: string): Promise<Character | null> {
  return new Promise((done) => new GLTFLoader().load(url, (gltf) => {
    try {
      done(readCharacter(gltf.scene));
    } catch (e) {
      console.warn('character model unreadable; keeping the built-in players', e);
      done(null);
    }
  }, undefined, (e) => { console.warn('character model not loaded; keeping the built-in players', e); done(null); }));
}

function readCharacter(root: THREE.Object3D): Character {
  const get = (name: string) => {
    const o = root.getObjectByName(name);
    if (!o) throw new Error(`no ${name} in the character model`);
    return o;
  };
  const parts = (name: string) => {
    const out: Record<string, THREE.BufferGeometry> = {};
    let names: string[] = [];
    get(name).traverse((o) => {
      const m = o as THREE.SkinnedMesh;
      if (!m.isSkinnedMesh) return;
      out[(m.material as THREE.Material).name] = m.geometry;
      names = m.skeleton.bones.map((b) => b.name);
    });
    // Socks, collar and cuffs share the trim colour: one draw for both.
    if (out.Socks && out.Trim) {
      out.Socks = mergeGeometries([out.Socks, out.Trim])!;
      delete out.Trim;
    }
    return { out, names };
  };
  const body = parts('Body'), lod = parts('BodyLOD');
  const geo = (name: string) => {
    let g: THREE.BufferGeometry | null = null;
    get(name).traverse((o) => { if (!g && (o as THREE.Mesh).isMesh) g = (o as THREE.Mesh).geometry; });
    if (!g) throw new Error(`no mesh in ${name}`);
    return g as THREE.BufferGeometry;
  };
  const eyeAt = [get('EyeL').position.clone(), get('EyeR').position.clone()];
  let facePaint: THREE.Texture | null = null;
  get('Head').traverse((o) => { facePaint ??= ((o as THREE.Mesh).material as THREE.MeshStandardMaterial | undefined)?.map ?? null; });
  const hair: Character['hair'] = {};
  for (const s of HAIR_STYLES) hair[s] = { near: geo('Hair_' + s), far: geo(`Hair_${s}_lod`) };
  return {
    names: body.names,
    body: body.out,
    bodyLod: lod.out,
    head: withLids(geo('Head'), eyeAt),
    headLod: floatColours(geo('HeadLOD')),
    eyes: eyeballs(eyeAt),
    mouthAt: get('Mouth').position.clone(),
    hair,
    brows: geo('Brows'),
    beard: geo('Beard'),
    facePaint,
    merged: new Map(),
  };
}

/** A copy of a geometry whose colour attribute is plain floats (so it merges with built geometry). */
function floatColours(g: THREE.BufferGeometry) {
  const c = g.getAttribute('color') as THREE.BufferAttribute | undefined;
  if (!c) return g;
  const out = new Float32Array(c.count * 3);
  for (let i = 0; i < c.count; i++) for (let k = 0; k < 3; k++) out[i * 3 + k] = c.getComponent(i, k);
  const h = g.clone();
  h.setAttribute('color', new THREE.BufferAttribute(out, 3));
  return h;
}

/** Both eyeballs, with the iris texture projected from the front. */
function eyeballs(at: THREE.Vector3[]) {
  const geos = at.map((c) => {
    const g = new THREE.SphereGeometry(EYE_R, 28, 18);
    const p = g.attributes.position, uv = g.attributes.uv;
    for (let i = 0; i < p.count; i++) uv.setXY(i, p.getX(i) / (2 * EYE_R) + 0.5, p.getY(i) / (2 * EYE_R) + 0.5);
    g.translate(c.x, c.y, c.z);
    return g;
  });
  return mergeGeometries(geos)!;
}

/**
 * The head with eyelids and lashes added, and a third expression, Blink. The lids are caps round each
 * eye; the lashes are a dark flange on the upper lid's rim. Smile lifts the lower lids a little.
 */
function withLids(src: THREE.BufferGeometry, at: THREE.Vector3[]) {
  const head = floatColours(src);
  const R = EYE_R * 1.035, UP = 0.86, LOW = 1.0, BLINK = 1.3, S = 28, N = 6;
  const pos: number[] = [], nor: number[] = [], col: number[] = [], idx: number[] = [];
  const dSmile: number[] = [], dOpen: number[] = [], dBlink: number[] = [];
  const nSmile: number[] = [], nOpen: number[] = [], nBlink: number[] = [];
  const rotX = (v: THREE.Vector3, a: number) => new THREE.Vector3(v.x, v.y * Math.cos(a) - v.z * Math.sin(a), v.y * Math.sin(a) + v.z * Math.cos(a));
  const add = (c: THREE.Vector3, local: THREE.Vector3, n: THREE.Vector3, shade: number, blink: number, smile: number) => {
    pos.push(c.x + local.x, c.y + local.y, c.z + local.z);
    nor.push(n.x, n.y, n.z);
    col.push(shade, shade * 0.93, shade * 0.9);
    const b = rotX(local, blink).sub(local), s = rotX(local, smile).sub(local);
    dBlink.push(b.x, b.y, b.z); dSmile.push(s.x, s.y, s.z); dOpen.push(0, 0, 0);
    const nb = rotX(n, blink).sub(n), ns = rotX(n, smile).sub(n);
    nBlink.push(nb.x, nb.y, nb.z); nSmile.push(ns.x, ns.y, ns.z); nOpen.push(0, 0, 0);
    return pos.length / 3 - 1;
  };
  const dir = (theta: number, phi: number, down: boolean) => {
    const d = new THREE.Vector3(Math.sin(theta) * Math.cos(phi), Math.cos(theta), Math.sin(theta) * Math.sin(phi));
    if (down) d.y = -d.y;
    return d;
  };
  for (const c of at) {
    for (const lower of [false, true]) {
      const top = lower ? LOW : UP;
      const rows: number[][] = [];
      for (let k = 0; k <= N + (lower ? 0 : 1); k++) {
        const row: number[] = [];
        for (let j = 0; j <= S; j++) {
          const phi = (2 * Math.PI * j) / S;
          let local: THREE.Vector3, n: THREE.Vector3, shade = 1;
          if (k <= N) {
            n = dir((top * k) / N, phi, lower);
            local = n.clone().multiplyScalar(R);
            if (k === N) shade = lower ? 0.7 : 0.25;
          } else {
            // The lashes: out from the rim and curling up.
            n = dir(top, phi, false);
            local = n.clone().multiplyScalar(R).add(dir(top - 0.55, phi, false).multiplyScalar(0.0055));
            shade = 0.1;
          }
          row.push(add(c, local, n, shade, lower ? 0 : BLINK, lower ? -0.2 : 0.1));
        }
        rows.push(row);
      }
      for (let k = 0; k < rows.length - 1; k++) {
        for (let j = 0; j < S; j++) {
          const a = rows[k][j], b = rows[k][j + 1], c2 = rows[k + 1][j + 1], d = rows[k + 1][j];
          if (lower) idx.push(a, c2, b, a, d, c2);
          else idx.push(a, b, c2, a, c2, d);
        }
      }
    }
  }
  const lids = new THREE.BufferGeometry();
  lids.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
  lids.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3));
  lids.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
  lids.setAttribute('uv', new THREE.Float32BufferAttribute(new Array((pos.length / 3) * 2).fill(0), 2));
  lids.setIndex(idx);
  lids.morphTargetsRelative = true;
  const named = (a: number[], name: string) => { const b = new THREE.Float32BufferAttribute(a, 3); b.name = name; return b; };
  lids.morphAttributes.position = [named(dSmile, 'Smile'), named(dOpen, 'Open'), named(dBlink, 'Blink')];
  // The head: give it a Blink that does nothing, and keep only what both have.
  const zeros = (n: number) => new THREE.Float32BufferAttribute(new Float32Array(n * 3), 3);
  const hp = head.morphAttributes.position || [];
  if (hp.length !== 2) throw new Error('the head should have Smile and Open');
  hp[0].name = 'Smile'; hp[1].name = 'Open';
  const blinkHead = zeros(head.attributes.position.count); blinkHead.name = 'Blink';
  head.morphAttributes.position = [hp[0], hp[1], blinkHead];
  if (head.morphAttributes.normal?.length === 2) {
    head.morphAttributes.normal = [...head.morphAttributes.normal, zeros(head.attributes.position.count)];
    lids.morphAttributes.normal = [named(nSmile, 'Smile'), named(nOpen, 'Open'), named(nBlink, 'Blink')];
  } else delete head.morphAttributes.normal;
  head.morphTargetsRelative = true;
  for (const k of Object.keys(head.attributes)) if (!lids.attributes[k]) head.deleteAttribute(k);
  const merged = mergeGeometries([head, lids]);
  if (!merged) throw new Error('could not add the eyelids');
  return merged;
}

// ====================================================================== generated textures
function canvas(w: number, h: number, draw: (g: CanvasRenderingContext2D) => void) {
  const c = document.createElement('canvas');
  c.width = w;
  c.height = h;
  draw(c.getContext('2d')!);
  return c;
}

/** A tiling normal map from a height field. */
function normalMap(w: number, h: number, height: (x: number, y: number) => number, strength: number, repeat: [number, number]) {
  const hf = new Float32Array(w * h);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) hf[y * w + x] = height(x, y);
  const at = (x: number, y: number) => hf[((y + h) % h) * w + ((x + w) % w)];
  const c = canvas(w, h, (g) => {
    const img = g.createImageData(w, h);
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
      const dx = (at(x + 1, y) - at(x - 1, y)) * strength, dy = (at(x, y + 1) - at(x, y - 1)) * strength;
      const n = new THREE.Vector3(-dx, dy, 1).normalize();
      const i = (y * w + x) * 4;
      img.data[i] = (n.x * 0.5 + 0.5) * 255;
      img.data[i + 1] = (n.y * 0.5 + 0.5) * 255;
      img.data[i + 2] = (n.z * 0.5 + 0.5) * 255;
      img.data[i + 3] = 255;
    }
    g.putImageData(img, 0, 0);
  });
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.NoColorSpace;
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.repeat.set(...repeat);
  t.anisotropy = 4;
  return t;
}

function rand(seed: number) {
  let s = seed >>> 0 || 1;
  return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296);
}

let texCache: ReturnType<typeof makeTextures> | null = null;
function textures() {
  return (texCache ??= makeTextures());
}
function makeTextures() {
  // Plain weave: threads 8 px apart going over and under each other.
  const weave = normalMap(32, 32, (x, y) => {
    const over = (Math.floor(x / 8) + Math.floor(y / 8)) % 2 === 0;
    const warp = Math.sin((Math.PI * (x % 8)) / 8) * (over ? 1 : 0.45);
    const weft = Math.sin((Math.PI * (y % 8)) / 8) * (over ? 0.45 : 1);
    return Math.max(warp, weft);
  }, 1.2, [110, 120]);
  // Ribbed socks and collars: ridges running along the leg.
  const rib = normalMap(32, 8, (x) => Math.sin((Math.PI * 2 * x) / 8) ** 2, 1.6, [16, 1]);
  // Skin: fine pores and a little unevenness.
  const r = rand(7);
  const pores = Array.from({ length: 220 }, () => [r() * 128, r() * 128, 0.6 + r() * 1.4]);
  const skin = normalMap(128, 128, (x, y) => {
    let v = 0.15 * Math.sin(x * 0.19) * Math.sin(y * 0.23);
    for (const [px, py, s] of pores) {
      const dx = Math.min(Math.abs(x - px), 128 - Math.abs(x - px)), dy = Math.min(Math.abs(y - py), 128 - Math.abs(y - py));
      v -= Math.exp(-(dx * dx + dy * dy) / (2 * s * s)) * 0.5;
    }
    return v;
  }, 0.6, [6, 14]);
  // Hair: strands of slightly different brightness, running along v.
  const rs = rand(11);
  const strand = Array.from({ length: 256 }, () => rs());
  const sm = (x: number) => (strand[(x + 256) % 256] + strand[(x + 257) % 256] * 0.6 + strand[(x + 255) % 256] * 0.6) / 2.2;
  const hairMap = new THREE.CanvasTexture(canvas(256, 4, (g) => {
    for (let x = 0; x < 256; x++) {
      const v = Math.round(150 + 105 * sm(x));
      g.fillStyle = `rgb(${v},${v},${v})`;
      g.fillRect(x, 0, 1, 4);
    }
  }));
  hairMap.colorSpace = THREE.SRGBColorSpace;
  hairMap.wrapS = hairMap.wrapT = THREE.RepeatWrapping;
  hairMap.repeat.set(3, 1);
  const hairNormal = normalMap(256, 4, (x) => sm(x), 2.5, [3, 1]);
  return { weave, rib, skin, hairMap, hairNormal };
}

const irisCache = new Map<string, THREE.Texture>();
/** The eye: white, with a fibrous iris of this colour, a dark ring, the pupil and a catchlight. */
function irisTex(colour: string) {
  let t = irisCache.get(colour);
  if (t) return t;
  const S = 256, C = S / 2, IR = S * 0.3, PR = S * 0.11;
  const base = new THREE.Color(colour);
  const css = (c: THREE.Color) => `#${c.getHexString()}`;
  t = new THREE.CanvasTexture(canvas(S, S, (g) => {
    const sclera = g.createRadialGradient(C, C, IR, C, C, S * 0.62);
    sclera.addColorStop(0, '#f7f4ef'); sclera.addColorStop(0.7, '#efe6e0'); sclera.addColorStop(1, '#e2c9c2');
    g.fillStyle = sclera; g.fillRect(0, 0, S, S);
    const iris = g.createRadialGradient(C, C, PR, C, C, IR);
    iris.addColorStop(0, css(base.clone().offsetHSL(0, 0.05, 0.12)));
    iris.addColorStop(0.55, css(base));
    iris.addColorStop(1, css(base.clone().offsetHSL(0, 0, -0.12)));
    g.fillStyle = iris; g.beginPath(); g.arc(C, C, IR, 0, Math.PI * 2); g.fill();
    const r = rand(colour.length * 97 + base.r * 1000);
    for (let i = 0; i < 160; i++) {
      const a = r() * Math.PI * 2, l = 0.5 + r() * 0.5;
      g.strokeStyle = r() < 0.5 ? 'rgba(255,255,255,0.13)' : 'rgba(0,0,0,0.16)';
      g.lineWidth = 0.8 + r() * 1.2;
      g.beginPath();
      g.moveTo(C + Math.cos(a) * PR, C + Math.sin(a) * PR);
      g.lineTo(C + Math.cos(a + (r() - 0.5) * 0.2) * (PR + (IR - PR) * l), C + Math.sin(a + (r() - 0.5) * 0.2) * (PR + (IR - PR) * l));
      g.stroke();
    }
    g.strokeStyle = 'rgba(15,10,8,0.75)'; g.lineWidth = 6;
    g.beginPath(); g.arc(C, C, IR - 2, 0, Math.PI * 2); g.stroke();
    g.fillStyle = '#060404'; g.beginPath(); g.arc(C, C, PR, 0, Math.PI * 2); g.fill();
    const glint = g.createRadialGradient(C - IR * 0.38, C - IR * 0.42, 0, C - IR * 0.38, C - IR * 0.42, IR * 0.28);
    glint.addColorStop(0, 'rgba(255,255,255,0.95)'); glint.addColorStop(0.45, 'rgba(255,255,255,0.6)'); glint.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = glint; g.fillRect(0, 0, S, S);
  }));
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 4;
  irisCache.set(colour, t);
  return t;
}

let mouthTex: THREE.Texture | null = null;
/** The inside of an open mouth: dark, upper teeth, a tongue; transparent round the oval. */
function openMouthTex() {
  if (mouthTex) return mouthTex;
  mouthTex = new THREE.CanvasTexture(canvas(128, 64, (g) => {
    g.save();
    g.beginPath(); g.ellipse(64, 32, 60, 28, 0, 0, Math.PI * 2); g.clip();
    g.fillStyle = '#2a0b0c'; g.fillRect(0, 0, 128, 64);
    g.fillStyle = '#f3efe6'; g.beginPath(); g.ellipse(64, 4, 50, 14, 0, 0, Math.PI); g.fill();
    g.fillStyle = '#b8505a'; g.beginPath(); g.ellipse(64, 62, 40, 16, 0, Math.PI, Math.PI * 2); g.fill();
    g.restore();
  }));
  mouthTex.colorSpace = THREE.SRGBColorSpace;
  return mouthTex;
}

// ====================================================================== materials
const shared = new Map<string, THREE.Material>();
function once<T extends THREE.Material>(key: string, make: () => T): T {
  let m = shared.get(key) as T | undefined;
  if (!m) shared.set(key, (m = make()));
  return m;
}

/** Skin: soft, with a warm sheen at the edges where light passes through. The face adds its painted
 * detail and the per-point tint. */
export function skinMaterial(tone: string, face: THREE.Texture | null = null) {
  return once(`skin${tone}${face ? face.uuid : ''}`, () => new THREE.MeshPhysicalMaterial({
    color: tone, roughness: 0.58, vertexColors: !!face, map: face,
    sheen: 0.55, sheenColor: new THREE.Color(tone).lerp(new THREE.Color('#ff7f66'), 0.55), sheenRoughness: 0.45,
    normalMap: textures().skin, normalScale: new THREE.Vector2(0.18, 0.18),
  }));
}

/** Shirt and shorts cloth: a weave, a soft fabric sheen; the colour and stripes are set by dressFigure. */
export function clothMaterial() {
  return new THREE.MeshPhysicalMaterial({
    color: '#ffffff', roughness: 0.78, sheen: 0.7, sheenColor: '#ffffff', sheenRoughness: 0.55,
    normalMap: textures().weave, normalScale: new THREE.Vector2(0.45, 0.45),
  });
}

/** Socks, collar and cuffs: ribbed knit. */
export function ribMaterial() {
  return new THREE.MeshPhysicalMaterial({
    color: '#ffffff', roughness: 0.85, sheen: 0.6, sheenColor: '#ffffff', sheenRoughness: 0.6,
    normalMap: textures().rib, normalScale: new THREE.Vector2(0.7, 0.7),
  });
}

function hairMaterial(colour: string) {
  return once(`hair${colour}`, () => new THREE.MeshPhysicalMaterial({
    color: colour, map: textures().hairMap, normalMap: textures().hairNormal, normalScale: new THREE.Vector2(0.15, 0.15),
    roughness: 0.68, anisotropy: 0.35, anisotropyRotation: 0, specularIntensity: 0.3,
    // Hair lies on the skin: let it win where the two meet.
    polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -4,
  }));
}

const WHITE = new THREE.DataTexture(new Uint8Array([255, 255, 255, 255]), 1, 1);
WHITE.needsUpdate = true;
const IRIS = ['#5a3a22', '#3b2414', '#7d6a36', '#4f7a4a', '#4c7cb2', '#6b7884'];
const BOOTS = ['#15171d', '#15171d', '#f1f1ef', '#ff6a2b', '#2f6bff', '#cfee2e'];

// ====================================================================== putting it on a figure
export interface Face {
  head: THREE.Mesh;
  mouth: THREE.Mesh;
  mouthY: number;
  smile: number;
  open: number;
  blink: number;
  wait: number;
}
export interface Look {
  near: THREE.Object3D[];
  far: THREE.Object3D[];
  face: Face;
}
export interface LookOptions {
  rig: Rig;
  root: THREE.Object3D;
  head: THREE.Object3D;
  /** A repeatable random number for this figure, by key. */
  pick: (k: number) => number;
  skin: string;
  hair: string;
  shirt: THREE.Material;
  shorts: THREE.Material;
  trim: THREE.Material;
}

function hairGeo(ch: Character, style: string, beard: boolean, near: boolean) {
  const key = `${style}|${beard}|${near}`;
  let g = ch.merged.get(key);
  if (!g) {
    const parts = [ch.hair[style][near ? 'near' : 'far']];
    if (near) parts.push(ch.brows);
    if (beard) parts.push(ch.beard);
    g = mergeGeometries(parts) ?? parts[0];
    ch.merged.set(key, g);
  }
  return g;
}

/** Puts the model on a figure's rig: skinned body and kit, head, eyes, hair; near and far versions. */
export function dressCharacter(ch: Character, o: LookOptions): Look {
  const inverses = restInverses(o.rig, ch.names, o.root);
  const bootColour = BOOTS[Math.floor(o.pick(21) * BOOTS.length)];
  const mats: Record<string, THREE.Material> = {
    Skin: skinMaterial(o.skin),
    Shirt: o.shirt,
    Shorts: o.shorts,
    Socks: o.trim,
    Boot: once(`boot${bootColour}`, () => new THREE.MeshPhysicalMaterial({ color: bootColour, roughness: 0.32, clearcoat: 0.8, clearcoatRoughness: 0.12 })),
    Sole: once('sole', () => new THREE.MeshStandardMaterial({ color: '#d9d9d4', roughness: 0.6 })),
  };
  const body = (parts: Record<string, THREE.BufferGeometry>) => Object.entries(parts).map(([name, geo]) => {
    const m = skinTo(geo, mats[name] ?? mats.Skin, o.rig, ch.names, inverses);
    m.castShadow = true;
    m.boundingSphere = new THREE.Sphere(new THREE.Vector3(0, 0.95, 0), 1.6);
    o.root.add(m);
    return m;
  });
  const near: THREE.Object3D[] = body(ch.body), far: THREE.Object3D[] = body(ch.bodyLod);
  const headMat = skinMaterial(o.skin, ch.facePaint ?? WHITE);
  const head = new THREE.Mesh(ch.head, headMat);
  head.castShadow = true;
  head.morphTargetInfluences = [0, 0, 0];
  const headLod = new THREE.Mesh(ch.headLod, headMat);
  headLod.castShadow = true;
  const style = HAIR_STYLES[Math.floor(o.pick(22) * HAIR_STYLES.length)];
  const beard = o.pick(23) < 0.3;
  const hairMat = hairMaterial(o.hair);
  const hair = new THREE.Mesh(hairGeo(ch, style, beard, true), hairMat);
  const hairLod = new THREE.Mesh(hairGeo(ch, style, beard, false), hairMat);
  hair.castShadow = hairLod.castShadow = true;
  const iris = IRIS[Math.floor(o.pick(24) * IRIS.length)];
  const eyes = new THREE.Mesh(ch.eyes, once(`eye${iris}`, () => new THREE.MeshPhysicalMaterial({
    map: irisTex(iris), roughness: 0.25, clearcoat: 1, clearcoatRoughness: 0.04,
  })));
  const mouthGeo = new THREE.PlaneGeometry(0.046, 0.022, 8, 2);
  const mp = mouthGeo.attributes.position;
  for (let i = 0; i < mp.count; i++) mp.setZ(i, -((mp.getX(i) / 0.023) ** 2) * 0.008);
  const mouth = new THREE.Mesh(mouthGeo, once('mouth', () => new THREE.MeshBasicMaterial({
    map: openMouthTex(), transparent: true, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2,
  })));
  mouth.position.copy(ch.mouthAt).add(new THREE.Vector3(0, 0, 0.002));
  mouth.visible = false;
  o.head.add(head, headLod, hair, hairLod, eyes, mouth);
  near.push(head, hair);
  far.push(headLod, hairLod);
  return {
    near, far,
    face: { head, mouth, mouthY: ch.mouthAt.y, smile: 0, open: 0, blink: 0, wait: 1 + o.pick(25) * 3 },
  };
}

/** Shows the near or far version. */
export function showLevel(look: Look, near: boolean) {
  for (const o of look.near) o.visible = near;
  for (const o of look.far) o.visible = !near;
}

/** Sets the face: smile and open 0..1; blink 0..1. */
export function setFace(face: Face, smile: number, open: number, blink = 0) {
  const inf = face.head.morphTargetInfluences!;
  inf[0] = smile;
  inf[1] = open;
  inf[2] = blink;
  face.mouth.visible = open > 0.05;
  face.mouth.scale.set(1 + 0.15 * smile, Math.max(0.05, open), 1);
  face.mouth.position.y = face.mouthY - 0.007 * open;
}

/** Eases the face toward an expression and blinks now and then. */
export function faceTick(face: Face, dt: number, smile = 0, open = 0) {
  face.smile += (smile - face.smile) * Math.min(1, dt * 8);
  face.open += (open - face.open) * Math.min(1, dt * 12);
  face.wait -= dt;
  let b = 0;
  if (face.wait < 0) {
    face.blink += dt;
    b = Math.sin((Math.PI * Math.min(face.blink, 0.14)) / 0.14);
    if (face.blink >= 0.14) {
      face.blink = 0;
      face.wait = 2.2 + Math.random() * 3;
    }
  }
  setFace(face, face.smile, face.open, b);
}
