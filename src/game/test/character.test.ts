import { describe, it, expect } from 'vitest';
import * as THREE from 'three';
import { A_POSE, Rig, restInverses, skinTo } from '../character';

/** A rig shaped like the game's: body, head and jointed limbs hanging from their pivots. */
function makeRig() {
  const root = new THREE.Group(), body = new THREE.Group();
  root.add(body);
  const at = (parent: THREE.Object3D, x: number, y: number) => {
    const o = new THREE.Group();
    o.position.set(x, y, 0);
    parent.add(o);
    return o;
  };
  const head = at(body, 0, 1.765);
  head.scale.setScalar(1.3);
  const rig: Rig = { body, head };
  for (const [s, k] of [[-1, 'L'], [1, 'R']] as const) {
    rig['leg' + k] = at(body, s * 0.1, 0.86);
    rig['shin' + k] = at(rig['leg' + k], 0, -0.43);
    rig['foot' + k] = at(rig['shin' + k], 0, -0.4);
    rig['arm' + k] = at(body, s * 0.205, 1.45);
    rig['fore' + k] = at(rig['arm' + k], 0, -0.3);
  }
  return { root, rig };
}

const NAMES = ['body', 'head', 'legL', 'shinL', 'footL', 'armL', 'foreL', 'legR', 'shinR', 'footR', 'armR', 'foreR'];
const idx = (n: string) => NAMES.indexOf(n);

/** Points (in the bind pose) each tied wholly to one joint, or shared by two. */
function makeGeometry(points: [number, number, number, [string, number][]][]) {
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(points.flatMap((p) => [p[0], p[1], p[2]]), 3));
  g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(points.flatMap((p) => [0, 1, 2, 3].map((i) => (p[3][i] ? idx(p[3][i][0]) : 0))), 4));
  g.setAttribute('skinWeight', new THREE.Float32BufferAttribute(points.flatMap((p) => [0, 1, 2, 3].map((i) => (p[3][i] ? p[3][i][1] : 0))), 4));
  return g;
}

// The right forearm in the bind pose: the arm hangs out A_POSE from straight down.
const armR = (t: number) => [0.205 + Math.sin(A_POSE) * t, 1.45 - Math.cos(A_POSE) * t, 0] as const;
const POINTS: [number, number, number, [string, number][]][] = [
  [-0.1, 0.2, 0.02, [['shinL', 1]]],
  [...armR(0.45), [['foreR', 1]]],
  [0, 1.3, 0.1, [['body', 1]]],
  [...armR(0.05), [['armR', 0.5], ['body', 0.5]]],
  [0, 1.8, 0.1, [['head', 1]]],
];

function skinned(rig: Rig, root: THREE.Object3D) {
  const mesh = skinTo(makeGeometry(POINTS), new THREE.MeshBasicMaterial(), rig, NAMES, restInverses(rig, NAMES, root));
  root.add(mesh);
  return mesh;
}

function at(mesh: THREE.SkinnedMesh, i: number) {
  mesh.parent!.updateMatrixWorld(true);
  const v = new THREE.Vector3().fromBufferAttribute(mesh.geometry.attributes.position as THREE.BufferAttribute, i);
  return mesh.applyBoneTransform(i, v);
}

describe('binding the Blender character to the game rig', () => {
  it('leaves every point where it was modelled in the bind pose', () => {
    const { root, rig } = makeRig();
    const mesh = skinned(rig, root);
    rig.armL.rotation.z = -A_POSE;
    rig.armR.rotation.z = A_POSE;
    POINTS.forEach((p, i) => {
      const q = at(mesh, i);
      expect(q.x).toBeCloseTo(p[0], 5);
      expect(q.y).toBeCloseTo(p[1], 5);
      expect(q.z).toBeCloseTo(p[2], 5);
    });
  });

  it('moves the lower leg with the knee and nothing on the other arm', () => {
    const { root, rig } = makeRig();
    const mesh = skinned(rig, root);
    rig.armR.rotation.z = A_POSE;
    const shin0 = at(mesh, 0).clone(), arm0 = at(mesh, 1).clone();
    rig.shinL.rotation.x = 1;
    expect(at(mesh, 0).distanceTo(shin0)).toBeGreaterThan(0.1);
    expect(at(mesh, 1).distanceTo(arm0)).toBeLessThan(1e-6);
  });

  it('gets the same binding whatever pose the figure is in, and gives the pose back', () => {
    const a = makeRig(), b = makeRig();
    b.rig.legL.rotation.set(0.7, 0, 0.2);
    b.rig.armR.rotation.set(-1, 0, 2.6);
    b.rig.body.position.y = 0.05;
    b.root.position.set(12, 0, -40);
    b.root.rotation.y = 1.2;
    const ia = restInverses(a.rig, NAMES, a.root), ib = restInverses(b.rig, NAMES, b.root);
    ia.forEach((m, i) => m.elements.forEach((e, j) => expect(ib[i].elements[j]).toBeCloseTo(e, 6)));
    expect(b.rig.armR.rotation.z).toBe(2.6);
    expect(b.rig.legL.rotation.x).toBe(0.7);
    expect(b.rig.body.position.y).toBe(0.05);
  });

  it('follows the figure round the pitch', () => {
    const { root, rig } = makeRig();
    const mesh = skinned(rig, root);
    rig.armL.rotation.z = -A_POSE;
    rig.armR.rotation.z = A_POSE;
    root.position.set(10, 0, -30);
    root.rotation.y = Math.PI / 2;
    const q = at(mesh, 2); // in the mesh's own frame: unchanged by where the figure stands
    expect(q.distanceTo(new THREE.Vector3(0, 1.3, 0.1))).toBeLessThan(1e-5);
  });

  it('keeps the shoulder together with the arm thrown up in a cheer', () => {
    const { root, rig } = makeRig();
    const mesh = skinned(rig, root);
    rig.armR.rotation.set(-0.2, 0, 2.6);
    const shoulder = new THREE.Vector3(0.205, 1.45, 0);
    expect(at(mesh, 3).distanceTo(shoulder)).toBeLessThan(0.9);
    expect(at(mesh, 1).distanceTo(shoulder)).toBeLessThan(0.9);
    expect(at(mesh, 1).y).toBeGreaterThan(1.45); // the hand is above the shoulder
  });
});
