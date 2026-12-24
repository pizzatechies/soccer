# Blender models

The stadium bowl and the players are built by script in Blender. Nothing is hand-edited, so the
models can be changed and rebuilt from these files alone.

| Script | Builds | What it is |
|---|---|---|
| `build_stadium.py` | `public/models/stadium.glb` | The bowl: stepped terraces with rows of fans, aisles, the LED band, roof, trusses and the four floodlight banks |
| `build_character.py` | `public/models/character.glb` | The players: one skinned body in kit (shirt with collar and cuffs, shorts, socks, boots with studs), plus a near and a far version |
| `build_head.py` | (used by `build_character.py`) | The head with a sculpted face, ears, painted lips and eyelid creases, Smile and Open expressions, eyebrows, five hair styles (quiff, curls, braids, buzz, tied back) and a beard |
| `preview.py` | (used with `--preview`) | Renders the body from the front, side and back and each hair style, to check a change without the game |

Rebuild (Blender 4.0 or later, no window needed; the glTF exporter needs `python3-numpy`):

```bash
blender -b --factory-startup --python tools/blender/build_stadium.py
```

```bash
blender -b --factory-startup --python tools/blender/build_character.py
```

Add `-- --preview` to the second to also render previews.

How the game uses them:

- Materials in the files are only names. The game puts its own materials on by name, so kit
  colours, stripes, the crowd photo and the LED band stay under the game's control.
- The body is skinned to bones named after the game's own rig groups (`body`, `head`, `legL`,
  `shinL`, `footL`, `armL`, `foreL` and the same for R). The game doesn't use the file's bones:
  `src/game/character.ts` makes each player's rig groups the bones, so every animation in
  `stage.ts` moves the new bodies unchanged. The body is modelled with the arms 0.35 rad out from
  straight down (`A_POSE`); the game binds in that pose.
- The head, hair, eyebrows and beard are rigid and hang from the head group. The game adds the
  eyes, the eyelids (which blink) and the open mouth.
- Players nearer the camera than 14 m use the full model, the rest the far version.
- Until a model loads, or if it fails to, the game shows its own drawn stands and players.
- The floodlight positions in `stage.ts` (`TOWERS`, `LAMP_Y`) match the banks that
  `build_stadium.py` prints.
