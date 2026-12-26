# The concept look: art pack, implementation plan

> Executed natively in one session with superpowers:executing-plans.

**Goal:** the stadium, pitch, goals, ball, crowd, players and kits of the concept image, ready to import into Unreal.

**Architecture:** Python scripts run in Blender 4 without a window and write glTF meshes and PNG textures. A test
script reads the results back (no Blender needed) and checks size, position, budgets and names. A manifest ties
each mesh to a material recipe and a place in the world.

**Spec:** `docs/superpowers/specs/2026-12-26-unreal-art-design.md`

## Global constraints

- Metres in Blender; frame: Blender (x, y, z) = core (z, -x, y). Goal line of end 0 at x = 0, pitch running to x = -105.
- Names: `SM_` static mesh, `SK_` skeletal mesh, `T_` texture; suffix `_BC` base colour, `_N` normal (DirectX green), `_M` masks. Masks and normals are linear.
- Textures are powers of two, at most 2048 (phones).
- Nothing third-party except CC0, with its licence beside it. No real clubs, names or badges. No model identifiers or secrets.
- Colours: deep blue #0F1D66, Harbour blue #2F6BFF, gold #FFD23F, off-white #F4F6F0, ink #1B1F3B.

## Review focus

1. **Wrong size or mirrored on import.** `SM_AxisCheck`, and a test on every mesh's bounds.
2. **Goal or lines out of step with the rules.** A test compares the goal frame and the pitch lines with `src/core`.
3. **Too heavy for a phone.** A triangle and texture budget per piece, tested.
4. **Tiles that show seams.** A test compares opposite edges of every tiling texture.
5. **Kits that drift from the clubs, or a number that vanishes into the shirt.** `kits.json` is compared with `club.ts`, and number contrast is tested.

## Tasks

| # | Deliverable | Tests (in `unreal/Art/tests`) |
|---|---|---|
| 1 | `Source/common.py` (frame, mesh builder, export), `SM_AxisCheck`, `tools/art.sh` (build, check), the glTF reader for tests | axis check bounds are 1 × 2 × 3 m the right way round; every exported mesh has UVs, normals and named materials |
| 2 | Pitch: `SM_Pitch`, `SM_PitchLines`, `SM_GrassPatch` (3 LODs), `T_Grass_*`, `T_Pitch_M` (stripes, wear, variation), `T_Line_*` | lines match `src/core/match/field.ts`; grass tiles without a seam; budgets |
| 3 | `SM_GoalFrame`, `SM_GoalNet`, `T_Net_BC`, `SM_Ball`, `T_Ball_*` with all four patterns | posts and bar match `src/core/pitch.ts`; ball radius 0.11; every skin in `balls.ts` has its mask |
| 4 | Stadium: `SM_Bowl_01..12`, `SM_AdBoards`, `T_Boards_BC`, `SM_FloodlightTower`, `SM_LightBeam`, `T_Glow_M`, `SM_Flag`, `SM_Sky`, `T_NightSky_BC` | nothing within 3 m of the touchlines except boards; sections join; budgets |
| 5 | Crowd: `T_Crowd_BC`, `T_Crowd_M`, `SM_Crowd_01..12` | 64 people, idle and cheering cells line up; every card stands on a step; fans per section and budget |
| 6 | Players: `SK_Player` (LODs), `T_Kit_*`, `T_Numbers_M`, `kits.json`, kit sheet picture | skeleton has the mannequin's bone names; weights add up to 1; height 1.75 to 1.90 m; kits match `club.ts`; number contrast |
| 7 | Preview pictures: the concept framing and the play framing, made only from the exported files | looked at by eye against the concept |
| 8 | `manifest.json`, `unreal/Art/README.md` with the material recipes, updates to `docs/unreal-rebuild.md` and `unreal/docs/start-on-your-pc.md` | every exported file is in the manifest and the other way round |

Each task: write its tests, watch them fail, build, watch them pass, look at a render, commit and push.
