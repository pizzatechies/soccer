"""
Writes ../manifest.json: every exported file, what it is made of and where it goes, for the import on the PC.
Places are in Unreal's frame, in centimetres and degrees. Needs no Blender: python manifest.py
"""
import glob, json, os, re, sys
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); ART = os.path.join(HERE, '..')
sys.path[:0] = [HERE, os.path.join(ART, 'tests')]
from glb import Glb, MESHES, TEXTURES
from stadium_frame import LAMP_Z, TOWERS
import math

ORIGIN = [dict(at=[0, 0, 0], yaw=0)]
GOALS = [dict(at=[0, 0, 0], yaw=0), dict(at=[-10500, 0, 0], yaw=180)]
cm = lambda x: round(x * 100, 1)
PLACE = {'SM_GoalFrame': GOALS, 'SM_GoalNet': GOALS, 'SM_FloodlightTower': [dict(at=[cm(x), cm(y), 0], yaw=round(a, 1)) for x, y, a in TOWERS],
         'SM_LightBeam': [dict(at=[cm(x + math.cos(math.radians(a))), cm(y + math.sin(math.radians(a))), cm(LAMP_Z)], yaw=round(a, 1), pitch=-24) for x, y, a in TOWERS]}
NOTE = {'SM_AxisCheck': 'Only to check the import: 100 cm along X, 200 along Y, 300 up. Not part of the game.',
        'SM_Ball': 'Placed by the rules every frame.', 'SM_Flag': 'Five to a section, on random places of the stands.',
        'SM_GrassPatch': 'A square metre of blades. Instances near the camera only, turned by 0, 90, 180 or 270 degrees.',
        'SM_Sky': 'No shadow, not lit.', 'SM_LightBeam': 'High preset only.', 'SK_Player': 'Skeleton for every body and head. Bone names are the mannequin\'s.',
        'SK_Keeper': 'Long sleeves and gloves.', 'SK_Head': 'Follows the body with Leader Pose. Morphs: Talk_Open, Talk_Smile, Blink, Brow_Up (LOD0 and LOD1).'}
SCREEN = {4: [1.0, .30, .12, .045], 3: [1.0, .35, .12], 2: [1.0, .06], 1: [1.0]}          # share of the screen's height at which each level takes over
HEADS = [f'T_Head_0{k}_BC' for k in range(1, 9)]
M = lambda name, textures=(), blend='Opaque', **more: dict(name=name, blend=blend, textures=list(textures), **more)
MATERIALS = [
    M('M_Kit', ['T_Kit_M', 'T_Kit_N', 'T_Knit_N', 'T_Numbers_M', 'T_Print_M', 'T_Badges_BC'], twoSided=True, data='kits.json'),
    M('M_Head', HEADS + ['T_Head_N', 'T_Pores_N'], data='players.json', shading='Subsurface Profile'), M('M_Body', ['T_Body_BC', 'T_Body_N', 'T_Pores_N'], data='players.json', shading='Subsurface Profile'),
    M('M_Eye', ['T_Eye_blue_BC', 'T_Eye_brown_BC', 'T_Eye_brownlight_BC', 'T_Eye_green_BC'], data='players.json'), M('M_Cornea', blend='Translucent'), M('M_Teeth', ['T_Teeth_BC']),
    M('M_Lash', ['T_BrowLash_M'], 'Masked', twoSided=True), M('M_Brow', ['T_BrowLash_M'], 'Masked', twoSided=True, data='players.json'), M('M_Hair', ['T_Hair_M'], 'Masked', twoSided=True, data='players.json'),
    M('M_Pitch', ['T_Grass_BC', 'T_Grass_M', 'T_Grass_N', 'T_Pitch_M']), M('M_PitchLine', ['T_Line_M'], 'Masked'), M('M_GrassBlade', ['T_Pitch_M'], twoSided=True),
    M('M_Goal_White'), M('M_Goal_Steel'), M('M_Net', ['T_Net_M'], 'Masked', twoSided=True), M('M_Ball', ['T_Ball_M', 'T_BallWear_M', 'T_Ball_N'], data='../../src/core/balls.ts'),
    M('M_Stand', ['T_Stand_BC']), M('M_Aisle', ['T_Aisle_BC']), M('M_Concourse', ['T_Concourse_BC', 'T_Concourse_M']), M('M_AdBoard', ['T_Boards_BC']),
    M('M_Crowd', ['T_Crowd_BC', 'T_Crowd_M'], 'Masked', shading='Unlit', data='kits.json'), M('M_Flag', ['T_Flag_M'], twoSided=True, data='kits.json'), M('M_FlagPole'),
    M('M_Wall'), M('M_Trim'), M('M_Steel'), M('M_Lamp', shading='Unlit'), M('M_LampWarm', shading='Unlit'), M('M_Sky', ['T_NightSky_BC'], shading='Unlit'), M('M_LightBeam', blend='Additive', twoSided=True, shading='Unlit'),
    M('M_Check')]
SPARE = {'T_Glow_M': 'A sprite for effects: the halo of a lamp (R), the same with faint rays (G). For the floodlights on Medium and Low, and for camera flashes.'}

def meshes():
    groups = {}
    for f in sorted(os.path.splitext(os.path.basename(p))[0] for p in glob.glob(os.path.join(MESHES, '*.glb'))):
        n, lod = re.match(r'(.*?)(?:_LOD(\d))?$', f).groups(); groups.setdefault(n, []).append((int(lod or 0), f))
    out = []
    for n, files in groups.items():
        files = [f for _, f in sorted(files)]; read = [Glb(f) for f in files]
        q = dict(name=n, kind='SkeletalMesh' if n[:3] == 'SK_' else 'StaticMesh', files=files, triangles=[g.triangles() for g in read], screenSizes=SCREEN[len(files)],
                 materials=sorted({m for g in read for m in g.materials()}), place=PLACE.get(n, ORIGIN if re.match(r'SM_(Bowl|Crowd|Pitch|Ad|Sky)', n) else []))
        note = next((t for k, t in NOTE.items() if n == k or n[:-3] == k), None)
        out.append(q | (dict(note=note) if note else {}))
    return out

def textures():
    for p in sorted(glob.glob(os.path.join(TEXTURES, '*.png'))):
        n = os.path.splitext(os.path.basename(p))[0]
        with Image.open(p) as i: size, alpha = list(i.size), 'A' in i.getbands()
        yield dict(name=n, size=size, alpha=alpha, sRGB=n.endswith('_BC'), compression='Normalmap' if n.endswith('_N') else 'Default' if n.endswith('_BC') else 'Masks')

if __name__ == '__main__':
    m = dict(about='Written by Source/manifest.py. Centimetres and degrees in Unreal\'s frame: X toward goal 0, Y right, Z up.', meshes=meshes(), textures=list(textures()), materials=MATERIALS, spare=SPARE, data=['kits.json', 'players.json'])
    used = {n for q in m['meshes'] for n in q['materials']}; m['materials'] = [r for r in MATERIALS if r['name'] in used]
    if used - {r['name'] for r in MATERIALS}: sys.exit(f'no entry for {used - {r["name"] for r in MATERIALS}}')
    text = json.dumps(m, indent=1); text = re.sub(r'\[\s+([^][{}]*?)\s+\]', lambda k: '[' + re.sub(r'\s+', ' ', k[1]) + ']', text)
    with open(os.path.join(ART, 'manifest.json'), 'w', encoding='utf8') as f: f.write(text + '\n')
    print('ART manifest:', len(m['meshes']), 'meshes,', sum(len(q['files']) for q in m['meshes']), 'files,', len(m['textures']), 'textures,', len(m['materials']), 'materials')
