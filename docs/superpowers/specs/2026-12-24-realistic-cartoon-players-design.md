# Realistic cartoon players: design

## Intent

Players keep the charm of the cartoon footballers the owner shared (big head, big expressive eyes) but
look like an animated film instead of plastic toys, so the game looks finished enough for the store.

## Goals

- **Proportions:** the head is about 1.3× real size (down from 1.5×), on an athletic body.
- **Body:** one continuous body that bends smoothly at the knees, elbows, shoulders and hips, with no
  visible joins.
- **Face:** eyelids that blink, coloured irises with a highlight, eyebrows, a real nose and lips, and a
  few face shapes. On a goal the face changes: a grin, then a shout.
- **Skin:** soft and warm under the floodlights, in a range of skin tones.
- **Kit:**
  - Shirt: fabric weave, creases, a proper collar and a printed number. Stripes still work.
  - Socks: ribbed.
  - Boots: shiny leather with studs.
- **Hair:** strands with shine. Styles: quiff, curls, braids (cornrows), buzz cut and tied back.
  Some players have beards.
- **Phone speed:** close players get full detail and distant players a lighter version. The draw
  calls per player stay below what each player costs now.
- **Animation:** every existing animation keeps working (run, kick, dive, celebrate, keeper stance).

## Non-goals

- New animations beyond blinking and the goal expressions.
- Real people's likenesses, badges or sponsors.

## Anti-goals

- **Uncanny or creepy faces:** stylised beats photoreal.
- **A slower game on phones.**
- **A big download:** the model budget is about 1.5 MB.

## Approaches considered

1. **Keep the jointed pieces and upgrade materials and faces.** This is quick, but the joins at the
   knees and elbows stay visible, so the result still reads as a toy.
2. **One skinned body from Blender, bound in the game to the existing rig groups as bones.** The
   animation code is unchanged, the body is seamless, and textures are generated in the game.
   (Chosen.)
3. **As 2, plus painted textures baked in Blender** for skin and cloth. This has the most detail, but
   the download is bigger and the build is slower.

The owner approved the design as proposed: the animated-film look, built in Blender by script.

## Decisions

- `tools/blender/build_character.py` builds `public/models/character.glb`:
  - The body is a metaball sculpt in a slight A-pose.
  - It has an armature and automatic weights.
  - Shirt, shorts and socks are shells taken from the body, with hems.
  - Boots have studded soles.
  - The head has a nose, lips, cheeks, chin, brow and ears, plus Smile and Open shape keys.
  - Hair styles and a beard are separate meshes.
  - A lighter LOD version of the body is included.
- **Binding in the game:** the existing rig groups (`body`, `legL`, `shinL`, ankle, `armL`, `foreL`,
  head) become the skeleton's bones. Only joint indices and weights come from the file. Bone inverses
  are computed once from the rig's bind pose, which has the arms out 0.35 rad.
- **Generated textures** (in canvas, at start-up): iris colours, a skin micro-normal map, fabric weave
  and sock rib normal maps, and a hair strand texture.
- **Materials:**
  - Skin and cloth use physical materials with sheen.
  - Hair uses anisotropic highlights.
  - Eyes use a clear coat.
- **Fallback:** the current figures stay as the fallback until the model loads.
