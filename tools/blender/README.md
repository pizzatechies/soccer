# Blender models

The stadium bowl and the players' body parts are built by script in Blender. Nothing is
hand-edited, so the models can be changed and rebuilt from these files alone.

| Script | Builds | What it is |
|---|---|---|
| `build_stadium.py` | `public/models/stadium.glb` | The bowl: stepped terraces with rows of fans, aisles, the LED band, roof, trusses and the four floodlight banks |
| `build_player.py` | `public/models/player.glb` | Body parts for the cartoon players: shirt, shorts, sleeves, head, three hairstyles, hands, boots and studded soles |

Rebuild (Blender 4.0 or later, no window needed):

```bash
blender -b --factory-startup --python tools/blender/build_stadium.py
```

```bash
blender -b --factory-startup --python tools/blender/build_player.py
```

How the game uses them (`src/game/stage.ts`):

- Materials in the files are only names. The game puts its own materials on by name, so kit
  colours, stripes, the crowd photo and the LED band stay under the game's control.
- Each body part is modelled in the frame of the joint it hangs from, so the game's own rig and
  animations move it. When `player.glb` loads, its shapes replace the built-in ones on every player.
- Until a model loads, or if it fails to, the game shows its own drawn stands and players.
- The floodlight positions in `stage.ts` (`TOWERS`, `LAMP_Y`) match the banks that
  `build_stadium.py` prints.
