# The look of Swerve FC in Unreal: design

**Status:** approved by the owner on 2026-12-26 ("Start on the new look").

## Intent

The owner saw a concept image of a night free kick (`unreal/docs/concept-free-kick.png`) and asked for
the whole game to look like it. That image is now the target for every part of the game, in place of the
milder "stylised realism, not photoreal" line in the first design.

## What the concept shows, and what we take from it

- A floodlit night under an open, dark navy sky with low hills. No roof. Four lattice floodlight towers.
- Two full tiers of separate people in blue and gold, warm lights along the concourse, flags.
- Deep blue advertising boards with pairs of gold slashes.
- Short, dense turf with mowing stripes, painted lines and turf flying off the boot.
- Players with real proportions in simple kits: blue shirt, gold number, navy shorts, gold socks.
- A white goal with a fine net, a keeper at full stretch, and a gold trail behind the ball.

## Goals

- Free kicks, matches, career and menus all sit in this one stadium and light.
- Every piece imports into Unreal at the right size, the right way round, and lands where the rules
  (`SwerveCore`) expect it.
- It runs on phones: a mid-range Android holds 60 fps at the High preset, with cheaper versions below that.
- Kits, crowd colours and ball skins are colours the game sets, not baked pictures, so the Teams editor,
  the change-kit rule and the ball shop keep working.

## Non-goals

- Matching the image pixel for pixel on a phone. Phones get simpler grass, crowd and light.
- Player movements. They come from sources licensed for Unreal games, on the PC.
- Changing the web version.

## Anti-goals

- Real clubs, players, badges or sponsors. Anything we can't share in a public repository.
- A pretty still that drops frames. Every mesh has a triangle budget, and a test that enforces it.

## Approaches considered

1. **Build the pieces by script in Blender here, assemble in Unreal on the PC (chosen).** Rebuildable,
   ours, exact in size, and checked by tests before the PC sees them. Costs: the light, the moving
   grass and the animation wait for the PC.
2. **Buy or download packs on the PC.** Quick to look good, but most licences forbid sharing the files, so
   they could not live in this repository, and they would not match the pitch and goal the rules use.
3. **AI-made pictures for grass, crowd and kits.** Costs credits, and the free plan's terms on commercial
   use are unclear. Kept as inspiration only: the concept image is a reference and never ships.

## Decisions

| Question | Decision |
|---|---|
| Where it lives | `unreal/Art/`: scripts in `Source/`, results in `Export/` (glTF meshes, PNG textures, through Git LFS), and `manifest.json` listing every piece, its material and where it goes |
| Frame | Blender (x, y, z) = core (z, -x, y) in metres. Unreal's importer turns that into 100 × core (z, x, y), the mapping the rules already use. `SM_AxisCheck` proves it on the PC in one look. |
| Stadium | Open bowl, two tiers, in 12 sections so the phone skips what is behind the camera |
| Crowd | One card per person from an atlas of 64 people, each idle and cheering. Shirt colour, timing and brightness come from vertex colours, so one material dresses and moves the crowd |
| Kits | Drawn by the material from the club's colours. `kits.json` is made from `src/core/match/club.ts`, so the two can't drift |
| Players | One body with real proportions from MakeHuman's CC0 base mesh, in shirt, shorts, socks and boots, on a skeleton with Unreal's mannequin bone names, so Epic's animations can be retargeted onto it |
| Sock colour | The trim colour, as the game does today. That gives Harbour City the concept's gold socks |
| Camera | Aiming needs the goal large, so play keeps today's framing. The concept's low camera is used for the seconds before a kick, and for goal replays |

## Left to the builder

Names, triangle budgets, texture sizes and how each piece is modelled.
