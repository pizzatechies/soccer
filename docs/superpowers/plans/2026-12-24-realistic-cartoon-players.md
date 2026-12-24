# Realistic cartoon players: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the jointed toy players with one seamless, skinned, film-style cartoon character
per player, modelled in Blender and driven by the game's existing rig.

**Architecture:** A headless Blender script builds `public/models/character.glb`:
- the skinned body with its kit shells, boots and head (with shape keys);
- a lighter LOD body;
- the hair styles and a beard as rigid meshes.

`src/game/character.ts` loads it and binds each figure's existing rig groups as the bones, using only
the file's joint indices and weights. It also builds the materials (generated textures) and the eyes,
and drives blinks and expressions. `stage.ts` keeps the current figures as the fallback.

**Tech Stack:** Blender 4.0 (bpy, bmesh, metaballs, automatic weights, glTF export), three.js r188
(SkinnedMesh, LOD, MeshPhysicalMaterial), Vitest.

**Spec:** `docs/superpowers/specs/2026-12-24-realistic-cartoon-players-design.md`

## Global Constraints

- **Head scale:** 1.3 (`HEAD_SCALE`).
- **Bind pose:** arms out 0.35 rad (`armL.rotation.z = -0.35`, `armR = +0.35`; raised from 0.2 so the shirt has no holes under the arms). Every other joint is at 0.
- **Rig pivots stay as they are:**
  - `HIP_Y` 0.86, hips at x ±0.1.
  - `THIGH` 0.43, `SHIN` 0.4.
  - Shoulders at (±0.205, 1.45).
  - `UPPER_ARM` 0.3, `FORE_ARM` 0.27.
- **Download:** `character.glb` ≤ 1.5 MB.
- **Draw calls:** at most 12 per player in LOD0 and 6 in LOD1.
- **Likenesses:** no real people, badges or sponsors.
- **Fallback:** if the model fails to load, the game keeps today's figures.

## Review Focus

1. **Extreme poses:** a keeper's full dive or the cheer with arms at 2.6 rad must not tear the
   shoulders or turn the body inside out. Pinned in Task 3: a test rotates the arm to 2.6 rad and
   checks that no shoulder vertex moves more than an arm's length.
2. **Late load:** figures made before the model loads switch over when it arrives, and figures made
   after it start with the new look. Pinned in Task 3: a test binds an already-posed rig.
3. **Stripes:** a striped club shows stripes on the shirt and sleeves. Checked visually in Task 4.
4. **Pool reuse:** the same figure reused for keeper, taker and wall keeps a consistent kit and face
   (`dressFigure` keeps working). Checked in Task 4.
5. **Loading screen:** no visible pop from old to new when the game is launched straight into a mode
   (`stageReady` covers it). Checked in Task 5.

---

### Task 1: Blender body, kit and boots

**Files:**
- Create: `tools/blender/build_character.py`
- Output: `public/models/character.glb`

**Steps:**
- [ ] Sculpt the body from metaballs in the bind pose:
  - torso (chest, waist, pelvis, glutes);
  - neck;
  - limbs as capsule chains with calf, thigh and forearm shape;
  - hands with a thumb.
- [ ] Polygonise the body, then remesh and decimate it to about 6k triangles. Make the LOD copy at
  about 1.5k.
- [ ] Add the armature. Its bones are named `body`, `head`, `legL`, `shinL`, `footL`, `legR`,
  `shinR`, `footR`, `armL`, `foreL`, `armR`, `foreR`, with heads at the rig pivots. Apply automatic
  weights.
- [ ] Cut the shells from the weighted body:
  - Shirt: y > 0.93 on the body; on the upper arm, the first 45%.
  - Shorts: pelvis to mid-thigh, hem at y 0.64.
  - Socks: y 0.08 to 0.4 on the shin.
- [ ] Offset the shells outward and flare and thicken the hems. Delete the skin that the cloth
  covers, leaving a 3 cm overlap.
- [ ] Add cylindrical UVs to the shirt, sleeves, shorts and socks.
- [ ] Add the collar ring (Trim material). Add boots and soles with studs, weighted to the foot bones.
- [ ] Export with named materials: Skin, Shirt, Shorts, Socks, Trim, Boot, Sole.
- [ ] Verify: the script prints joint names, triangles per material and the file size (≤ 1.5 MB).

### Task 2: Blender head, face and hair

**Files:**
- Modify: `tools/blender/build_character.py`

**Steps:**
- [ ] Build the head from a dense icosphere with displaced features: brow ridge, eye sockets,
  cheekbones, nose with nostril wings, upper and lower lips with a mouth line, chin and jaw.
  Decimate to about 2.5k triangles.
- [ ] Add ears, and join the head and ears into the skinned body, weighted 1.0 to `head`.
- [ ] Add shape keys:
  - Smile: corners up and back, cheeks up.
  - Open: the jaw region down.
- [ ] Add a mouth-interior patch (Mouth material: dark, with a teeth band) that shows only when
  Open is on.
- [ ] Build each hair style as tubes along paths on the scalp, with u across and v along the strand,
  plus a scalp cap. Styles: Quiff, Curls, Braids, Buzz, TiedBack.
- [ ] Add a beard shell from the head's jaw region. Each hair mesh is rigid and named `Hair_<Style>`
  or `Beard`.
- [ ] Verify: every hair style is ≤ 3.5k triangles and the beard is ≤ 1k.

### Task 3: Binding to the rig

**Files:**
- Create: `src/game/character.ts`
- Test: `src/game/test/character.test.ts`

**Interfaces:**
- Produces: `bindSkin(geo: BufferGeometry, jointNames: string[], rig: Record<string, Object3D>, root: Object3D, bindPose: () => void, restore: () => void): SkinnedMesh`
  - `restore` puts the rig back to its live pose.
  - The bone inverses come from the bind pose, relative to `root`.

**Steps:**
- [ ] Test: in the bind pose, the skinned position (computed with `SkinnedMesh.applyBoneTransform`)
  equals the vertex position within 1e-5.
- [ ] Test: rotating `shinL` by 1 rad moves a vertex weighted 1.0 to `shinL`, and doesn't move a
  vertex weighted 1.0 to `armR`.
- [ ] Test: binding while the rig is posed gives the same inverses as binding at rest.
- [ ] Test: `armL` at 2.6 rad keeps every arm vertex within 0.9 m of the shoulder.
- [ ] Implement it. Run `npx vitest run src/game/test/character.test.ts`; all tests should pass.

### Task 4: Materials, face life and LOD in the game

**Files:**
- Modify: `src/game/character.ts`
- Modify: `src/game/stage.ts` (`makeFigure`, `dressFigure`, `animateFigure`, `cheerFigure`,
  `HEAD_SCALE`, Figure fields)

**Steps:**
- [ ] Generate textures in a canvas:
  - iris (six colours: brown, dark brown, hazel, green, blue, grey);
  - skin micro-normal;
  - fabric weave normal;
  - sock rib normal;
  - hair strand map and normal.
- [ ] Set up the materials:
  - Skin: MeshPhysical with sheen, in shared tones.
  - Kit: MeshPhysical with sheen and a weave normal map. The shirt map stays the stripe texture.
  - Hair: anisotropy.
  - Eyes: clearcoat.
- [ ] Build the eyes in the game: planar-UV eyeballs, upper and lower lids with lashes, and tube
  brows.
- [ ] Animate the face:
  - Blink every 2.5–5 s for 0.12 s.
  - `cheerFigure` puts Smile on, then Open in pulses.
- [ ] Set up LOD with `THREE.LOD`: level 0 under 14 m, level 1 beyond (lighter body, cap hair, no lids).
- [ ] Switch over: a figure made before the model loads switches when it arrives, and old pieces are
  hidden. Adjust the number plane to the shirt's back.
- [ ] Verify by screenshots: line-up close and wide, a striped kit, the free-kick taker, the keeper's
  dive, a celebration close-up and the match camera.

### Task 5: Performance, docs and commit

**Steps:**
- [ ] Measure `renderer.info.render.calls` and the triangle count in the match view before and
  after; record both in the commit message.
- [ ] Update `tools/blender/README.md`. Delete `player.glb` and its loader if it's superseded.
- [ ] Run tsc and vitest, check that no secret files are staged, then commit and push.
