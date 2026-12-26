# The look of Swerve FC: art pack

Everything you see in the game, made by the scripts in `Source/`: 46 models (79 files, counting the lighter versions for
distance) and 44 textures. The target is [`../docs/concept-free-kick.png`](../docs/concept-free-kick.png).

| Preview | |
|---|---|
| [`../docs/preview-kick.jpg`](../docs/preview-kick.jpg) | The concept's low camera, for the seconds before a kick and for replays |
| [`../docs/preview-play.jpg`](../docs/preview-play.jpg) | What you see while aiming, framed as in the web game |
| [`../docs/look-preview.mp4`](../docs/look-preview.mp4) | A free kick from the run-up to the celebration, with the real sounds |

All of them are Blender renders of the exported files with the recipes below. The game will come close on a good phone, but not
match them: soft shadows, light under the skin and thousands of standing blades cost more than a phone has.

| Folder or file | What is in it |
|---|---|
| `Export/Meshes`, `Export/Textures` | What Unreal imports (Git LFS) |
| `Export/kits.json` | The 16 clubs' colours, made from `src/core/match/club.ts` |
| `Export/players.json` | The eight faces: mesh, textures, skin tone, hair colour, brows |
| `manifest.json` | Every file, its levels of detail, materials, texture settings and place in the level |
| `Source/` | The scripts. `../tools/art.sh build` makes everything again (Linux; run `npm ci` in the top folder first, for the font); `../tools/art.sh check` runs the tests |

## Importing into Unreal

1. **Check the frame first.** Import `SM_AxisCheck` with the defaults of the glTF importer (Interchange). Its size must read
   100 × 200 × 300. If it doesn't, fix the import settings before anything else.
2. **Textures.** For each, take `sRGB` and `compression` from the manifest. Normal maps are DirectX style: leave Flip Green off.
   Masks are not sRGB. On Android and iPhone use ASTC: 4×4 for normals and heads, 6×6 for the rest.
3. **Static meshes.** Each file `X_LOD1` is a level of `X`, at the manifest's `screenSizes`. Turn off collision everywhere: the
   rules move the ball. Lightmaps aren't needed.
4. **People.** Import `SK_Player` first and make its skeleton the one for `SK_Keeper` and all heads. The bones have the
   mannequin's names, so make an IK Rig and an IK Retargeter from the mannequin to it for the animations.
   A player is a body with a head on it as a second Skeletal Mesh component that follows the body (Leader Pose).
5. **Places.** `place` in the manifest gives position and yaw in Unreal's units. The rules' goal is at X = 0 and the other at
   X = -10500. Bowl and crowd sections sit at the origin, so that what is behind the camera is skipped.

## Materials

Names are the slots in the meshes. Colours in brackets are set per club, player or ball by a material instance or custom data.
"R, G, B, A" are a texture's channels. One master material per row; keep the instructions few.

### Players

| Material | Recipe |
|---|---|
| `M_Kit` | One material for a whole kit. The vertex colour says which part: red = shirt, green = shorts, blue = socks, black = boots, red + green = gloves. **T_Kit_M:** R shade in the folds, G trim, B stripes, A roughness. Shirt = lerp([shirt], [stripes], B) if the club has stripes, then [trim] where G. Shorts the same with [shorts] and [trim], socks with [socks] and [sockTrim]; boots #F4F6F0 with a coloured slash; gloves #F4F6F0 with [shirt]. Multiply by R × 0.74. Normal = T_Kit_N + 0.3 × T_Knit_N tiled 26 times. Specular 0.28. **Second UV:** 0 to 1 across is the number's place on the back, 2 to 3 the chest. Number: cells of T_Numbers_M (8 across, 2 down), R the digit in [number], G a fatter digit under it in [numberOutline] for striped shirts. Two digits take 0.02 to 0.50 and 0.50 to 0.98, one takes 0.26 to 0.74. T_Print_M covers the chest square, used the same way. T_Badges_BC (4 × 4, in the order of `kits.json`) goes at 2.60 to 2.80 across, 0.64 to 0.84 up. Two-sided, so that you can look into a sleeve. |
| `M_Head` | T_Head_xx_BC, roughness in its alpha. Normal = T_Head_N + 0.35 × T_Pores_N tiled 14 × 28. Specular 0.45. Subsurface profile with a 3 mm radius, mostly red, for close-ups on High; plain Default Lit for everyone else. |
| `M_Body` | 2 × [skin] × T_Body_BC. Roughness 0.52. Normal = 0.8 × T_Body_N + 0.25 × T_Pores_N tiled 40 times. |
| `M_Eye`, `M_Cornea` | The eye: T_Eye_xx_BC, roughness 0.12. The clear shell in front: translucent, black, roughness 0.03, opacity from Fresnel. Below High, drop the shell. |
| `M_Teeth` | T_Teeth_BC, roughness 0.25. The upper row stays with the skull, the lower one turns with the jaw. |
| `M_Lash`, `M_Brow` | Masked by T_BrowLash_M. Lashes: alpha, almost black. Brows: the channel in `brow` of `players.json`, in 0.6 × [hair]. Dithered edges (Dither Temporal AA). |
| `M_Hair` | Masked by T_Hair_M's alpha × 1.3, dithered. Colour = [hair] × (1.5 R + 0.25) × (0.75 G + 0.45) × (0.7 × vertex red + 0.75). R is the light on the strands, G runs from root to tip. Roughness 0.58, specular 0.22. The mesh carries the head's own normals: import them, don't recompute. |

### Pitch, goal and ball

| Material | Recipe |
|---|---|
| `M_Pitch` | T_Grass_BC tiled by the first UV, 35% mixed with itself at 0.31 times the scale to hide the repeats. T_Pitch_M on the second UV: R mowing stripes, G wear, B slow variation. Brightness = (0.42 R + 0.80) × (0.30 B + 0.85) × 0.86, tinted (0.80, 1.0, 0.62). Bare soil #6B6236 where wear × (0.85 − T_Grass_M blue). Then × (0.6 R + 0.4) of T_Grass_M, whose G is the roughness. Normal = 0.8 × T_Grass_N. Specular 0.015. |
| `M_GrassBlade` | #35591A to #5F8632 by vertex red, darker at the root by vertex green, with the same stripes and wear from T_Pitch_M by world position. Normal straight up. Two-sided foliage. A little wind in the vertex shader. |
| `M_PitchLine` | #F4F6F0 × T_Line_M green, masked by its red. |
| `M_Goal_White`, `M_Goal_Steel` | #F4F6FA, roughness 0.25. #C9CED6, metallic 0.6, roughness 0.35. |
| `M_Net` | #F7F8FB × T_Net_M green, masked by its red. For the ripple: push the points from where the ball hits. |
| `M_Ball` | lerp([primary], [secondary], T_Ball_M's channel for the pattern: R panels, G stripes, B spots, A swirl) × T_BallWear_M red. Roughness is its green. T_Ball_N. The glowing skins add [secondary] × 1.6 as emissive. |

### Stadium and crowd

| Material | Recipe |
|---|---|
| `M_Stand`, `M_Aisle` | T_Stand_BC; T_Aisle_BC × 0.35. Roughness 0.75. |
| `M_Concourse` | T_Concourse_BC, glowing where T_Concourse_M is red, × 1.5. |
| `M_AdBoard` | T_Boards_BC, also as emissive × 0.55. |
| `M_Crowd` | Unlit and masked: T_Crowd_BC with its alpha. One card per person. The lower half of the atlas is the same people cheering: move V by half when a wave over time and vertex blue says so, for everyone on a goal. T_Crowd_M: R shirt or hat, × a colour picked by vertex red (below 0.50 [shirt], 0.68 [trim], 0.76 white, 0.90 navy, then grey); G scarf, × [trim]; B a phone's light. Times vertex green. |
| `M_Flag` | lerp([shirt], [trim], T_Flag_M red) × its green. Wave it in the vertex shader. |
| `M_FlagPole`, `M_Wall`, `M_Trim`, `M_Steel` | Plain: #B9BFCA; #13206B; #FFD23F; #8F99AB with metallic 0.4. |
| `M_Lamp`, `M_LampWarm` | Unlit: #FFF7E6 × 40; #FFC46B × 9. Bloom does the rest. |
| `M_Sky` | Unlit: T_NightSky_BC × 2.4. |
| `M_LightBeam` | Unlit, additive: (0.62, 0.76, 1.0) × 0.12 × vertex red, fading at the edges with Fresnel. High only. |

## Light and camera

- **Light:** eight towers, but one shadow is all a phone can pay for. Use one movable directional light from the tower behind
  the kicker's left (warm white), a weak blue sky light, and unshadowed rim light in the characters' material on High.
- **Aiming camera:** `FreeKickScene.frame()` in `src/game/freekick.ts`, as `shot_play` in `Source/preview_player.py`.
- **Before a kick, and in replays:** 50 cm above the grass, 2.8 m behind the kicker, 64° across.
- **Grade:** a light bloom, a soft vignette, blue in the shadows. Never so dark that the wall or keeper is hard to see.

## Making the video again

The free kick is a real one: `npx tsx tools/film.ts` in the top folder plays it with the game's rules and saves it in
`Source/film.json`. Then, in `Source/`, for each shot in `film.py`'s `LENGTH` (frames are 24 a second):

    blender -b --factory-startup --python film.py -- <shot> <frames>/<shot> 1280 720 8
    python film_post.py <frames>/<shot> <how many frames>      # removes the noise; can run at the same time
    python film_cut.py <frames> ../../docs/look-preview.mp4    # once all shots are there: cuts, sound, end card

Expect 10 to 20 seconds a frame without a graphics card. Frames that are already there are skipped.

## Making the app's icon again

`Source/icon.py` is the icon's scene: this stadium and goal, a ball modelled for the close-up, and its trail of light.
`../tools/art.sh icon` renders it (about ten minutes without a graphics card) and writes every size for Android, iPhone, the web
and the stores. Android's picture is half as wide again, because launchers cut it to their own shape and move it.

## How near is "near"

A close-up body and head have about 45,000 triangles: one or two at a time, for replays and celebrations. In play use level 1
for the kicker and level 2 or 3 for the others. The tests keep every file inside its budget; the phone has the last word.

## Where it comes from

The bodies and faces start from MakeHuman's base mesh, and the photo skins, eyes, teeth, lashes and brows from its system asset
pack. Both are CC0. The faces are mixes and nobody's likeness. Barlow Condensed (numbers and print) is under the SIL Open Font
License. Everything else is made by the scripts. The clubs and badges are made up; "Pizza Technologies" is the owner's brand.
