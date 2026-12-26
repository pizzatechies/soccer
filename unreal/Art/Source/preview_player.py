"""
Renders players put together from the exported meshes and textures, with the material recipes of ../README.md.

  blender -b --factory-startup --python preview_player.py -- <shot> <out.exr> [width height samples]
"""
import json, os, sys
import mathutils
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from preview import *

with open(os.path.join(TEXTURES, '..', 'kits.json'), encoding='utf8') as f: KITS = json.load(f)['clubs']
with open(os.path.join(TEXTURES, '..', 'players.json'), encoding='utf8') as f: PEOPLE = {p['name']: p for p in json.load(f)['faces']}
V3 = mathutils.Vector

# ---------------------------------------------------------------- materials
def blend(n, parts):
    """Adds normals together and evens out their length."""
    v = parts[0]
    for p in parts[1:]:
        a = n.node('ShaderNodeVectorMath'); a.operation = 'ADD'; n.t.links.new(v, a.inputs[0]); n.t.links.new(p, a.inputs[1]); v = a.outputs[0]
    a = n.node('ShaderNodeVectorMath'); a.operation = 'NORMALIZE'; n.t.links.new(v, a.inputs[0]); return a.outputs[0]
def skin(b, scale=.0032, weight=1):
    b.inputs['Subsurface Weight'].default_value = weight; b.inputs['Subsurface Radius'].default_value = (1, .38, .22); b.inputs['Subsurface Scale'].default_value = scale

def face_materials(f, far=False):
    """far: no light under the skin, as on the phone for players a few metres off."""
    k, hair = f['name'] + ('_far' if far else ''), hexlin(f['hairColour']); out = {}; under = 0 if far else 1
    n = Nodes('M_Head_' + k); t = n.tex(f['head'], n.uv())
    skin(n.surface(t.outputs[0], rough=t.outputs[1], normal=blend(n, [n.normal('T_Head_N', n.uv()), n.normal('T_Pores_N', n.uv(scale=(14, 28)), .35)]), spec=.45), weight=under); out['M_Head'] = n.m
    n = Nodes('M_Body_' + k); t = n.tex('T_Body_BC', n.uv()); tone = tuple(2 * c for c in hexlin(f['skin']))
    skin(n.surface(n.mix(1.0, t.outputs[0], tone, 'MULTIPLY'), rough=.52, normal=blend(n, [n.normal('T_Body_N', n.uv(), .8), n.normal('T_Pores_N', n.uv(scale=(40, 40)), .25)]), spec=.42), .0014, .6 * under); out['M_Body'] = n.m
    n = Nodes('M_Eye_' + k); n.surface(n.scale(n.tex(f['eyes'], n.uv()).outputs[0], 1.1), rough=.12, spec=.5); out['M_Eye'] = n.m
    n = Nodes('M_Cornea'); mx = n.t.nodes.new('ShaderNodeMixShader'); n.t.links.new(n.node('ShaderNodeFresnel', IOR=1.36).outputs[0], mx.inputs[0])
    n.t.links.new(n.t.nodes.new('ShaderNodeBsdfTransparent').outputs[0], mx.inputs[1]); n.t.links.new(n.node('ShaderNodeBsdfGlossy', Roughness=.03).outputs[0], mx.inputs[2]); n.t.links.new(mx.outputs[0], n.out.inputs[0]); out['M_Cornea'] = n.m
    n = Nodes('M_Teeth'); n.surface(n.tex('T_Teeth_BC', n.uv()).outputs[0], rough=.25); out['M_Teeth'] = n.m
    n = Nodes('M_Lash'); n.surface((.01, .008, .007, 1), rough=.7, alpha=n.tex('T_BrowLash_M', n.uv()).outputs[1], spec=.1); out['M_Lash'] = n.m
    n = Nodes('M_Brow_' + k); n.surface((*(c * .6 for c in hair), 1), rough=.7, alpha=n.split(n.tex('T_BrowLash_M', n.uv()).outputs[0])['RGB'.index(f['brow'])], spec=.1); out['M_Brow'] = n.m
    if f['hair']:
        n = Nodes('M_Hair_' + k); t = n.tex('T_Hair_M', n.uv()); m = n.split(t.outputs[0]); v = n.split(n.vcol().outputs[0])
        s = n.math('MULTIPLY', n.math('ADD', n.math('MULTIPLY', m[0], 1.5), .25), n.math('ADD', n.math('MULTIPLY', m[1], .75), .45)); s = n.math('MULTIPLY', s, n.math('ADD', n.math('MULTIPLY', v[0], .7), .75))
        n.surface(n.scale((*hair, 1), s), rough=.58, alpha=n.math('MINIMUM', n.math('MULTIPLY', t.outputs[1], 1.3), 1.0), spec=.22); out['M_Hair'] = n.m
    return out

def kit_material(c, number, keeper=False, boots=('#F4F6F0', '#FFC933')):
    """One material for a whole kit: zones from the vertex colour, cloth from T_Kit_*, then badge, print and number."""
    g = lambda a, b: hexlin(c[b if keeper else a])
    shirt, trim, shorts, socks = g('shirt', 'keeperShirt'), g('trim', 'keeperTrim'), g('shorts', 'keeperShorts'), g('socks', 'keeperSocks')
    ink = g('number', 'keeperNumber'); hoop = hexlin(c['sockTrim']) if not keeper else hexlin('#1B1F3B')
    n = Nodes(f'M_Kit_{c["id"]}_{number}{"K" if keeper else ""}'); z = n.split(n.vcol().outputs[0]); m = n.tex('T_Kit_M', n.uv()); s = n.split(m.outputs[0])
    isshirt = n.math('MULTIPLY', z[0], n.math('SUBTRACT', 1.0, z[1])); isshorts = n.math('MULTIPLY', z[1], n.math('SUBTRACT', 1.0, z[0])); glove = n.math('MULTIPLY', z[0], z[1]); sock = z[2]
    body = n.mix(s[2], shirt, hexlin(c['stripes'])) if c['stripes'] and not keeper else (*shirt, 1)
    x = n.node('ShaderNodeSeparateXYZ', Vector=n.uv('UV2')).outputs
    def square(u0, u1, v0, v1): return n.math('MULTIPLY', n.math('MULTIPLY', n.math('GREATER_THAN', x[0], u0), n.math('LESS_THAN', x[0], u1)), n.math('MULTIPLY', n.math('GREATER_THAN', x[1], v0), n.math('LESS_THAN', x[1], v1)))
    def at(u0, u1, v0, v1, cell):
        """The part of a picture (cell: u0, u1, v0, v1 in it) that lies on this rectangle of the second UV."""
        a = n.math('ADD', n.math('MULTIPLY', n.math('SUBTRACT', x[0], u0), (cell[1] - cell[0]) / (u1 - u0)), cell[0]); b = n.math('ADD', n.math('MULTIPLY', n.math('SUBTRACT', x[1], v0), (cell[3] - cell[2]) / (v1 - v0)), cell[2])
        return n.node('ShaderNodeCombineXYZ', X=a, Y=b).outputs[0]
    digits = [int(d) for d in str(number)]; spots = [(.02, .50), (.50, .98)] if len(digits) == 2 else [(.26, .74)]
    cloth = n.mix(s[1], body, trim)
    for d, (u0, u1) in zip(digits, spots):
        t = n.split(n.tex('T_Numbers_M', at(u0, u1, 0, 1, ((d % 8) / 8, (d % 8 + 1) / 8, 1 - (d // 8 + 1) / 2, 1 - (d // 8) / 2))).outputs[0]); cloth = n.mix(n.math('MULTIPLY', square(u0, u1, 0, 1), t[1]), cloth, shirt) if c['stripes'] and not keeper else cloth; cloth = n.mix(n.math('MULTIPLY', square(u0, u1, 0, 1), t[0]), cloth, ink)
    t = n.split(n.tex('T_Print_M', at(2, 3, 0, 1, (0, 1, 0, 1))).outputs[0])
    if c['stripes'] and not keeper: cloth = n.mix(n.math('MULTIPLY', square(2.01, 2.99, .01, .99), t[1]), cloth, shirt)
    cloth = n.mix(n.math('MULTIPLY', square(2.01, 2.99, .01, .99), t[0]), cloth, ink)
    i = next(k for k, q in enumerate(KITS) if q['id'] == c['id']); r = (2.60, 2.80, .64, .84)
    t = n.tex('T_Badges_BC', at(*r, ((i % 4) / 4, (i % 4 + 1) / 4, 1 - (i // 4 + 1) / 4, 1 - (i // 4) / 4))); cloth = n.mix(n.math('MULTIPLY', square(*r), t.outputs[1]), cloth, t.outputs[0])
    boot = n.mix(s[1], hexlin(boots[0]), hexlin(boots[1]))
    base = n.mix(isshirt, boot, cloth); base = n.mix(isshorts, base, n.mix(s[1], shorts, trim)); base = n.mix(sock, base, n.mix(s[1], socks, hoop)); base = n.mix(glove, base, n.mix(s[1], hexlin('#F4F6F0'), shirt))
    fabric = n.math('ADD', n.math('ADD', isshirt, isshorts), sock)
    nm = blend(n, [n.normal('T_Kit_N', n.uv()), n.normal('T_Knit_N', n.uv(scale=(26, 26)), .30)])
    n.surface(n.scale(base, n.math('MULTIPLY', s[0], .74)), rough=m.outputs[1], normal=nm, spec=.28, sheen=.12); return n.m

# ---------------------------------------------------------------- people
def fetch(name):
    before = set(o.name for o in bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(MESHES, name + '.glb')); new = [o for o in bpy.data.objects if o.name not in before]
    junk = [o for o in new if o.name.startswith('Icosphere')]; new = [o for o in new if o not in junk]      # Blender's own marker for bones
    for o in junk: bpy.data.objects.remove(o)
    for o in new:
        if o.type != 'MESH': continue
        for a, name in zip(o.data.color_attributes, ('Color',)): a.name = name
        for a, name in zip(list(o.data.uv_layers), ('UVMap', 'UV2')): a.name = name
    return next(o for o in new if o.type == 'ARMATURE'), [o for o in new if o.type == 'MESH']

def bend(rig, aims, turns, hips):
    """Poses a skeleton: aims {bone: direction its length points in}, turns {bone: (axis, degrees) in the world}, hips: how far they move."""
    order = [b for b in rig.pose.bones]; rest = {b.name: b.matrix.copy() for b in order}
    for b in order:
        bpy.context.view_layer.update(); m = b.matrix.copy(); loc = m.to_translation()
        if b.name == 'pelvis': loc = loc + V3(hips)
        if b.name[:5] == 'foot_' and b.name not in aims:                              # feet stay flat, turned out a little with the leg
            way = V3(aims.get('thigh' + b.name[4:], (0, 0, -1))); b.matrix = mathutils.Matrix.Translation(loc) @ mathutils.Matrix.Rotation(way.x * .8, 4, 'Z') @ rest[b.name].to_3x3().to_4x4(); continue
        q = mathutils.Quaternion()
        if b.name in turns: q = mathutils.Quaternion(V3(turns[b.name][0]).normalized(), math.radians(turns[b.name][1]))
        if b.name in aims:
            kid = AIM.get(b.name); now = (rig.pose.bones[kid].matrix.to_translation() - loc) if kid else m.to_3x3() @ V3((0, 1, 0))
            q = now.normalized().rotation_difference(V3(aims[b.name]).normalized()) @ q
        elif b.name not in turns and b.name != 'pelvis': continue
        b.matrix = mathutils.Matrix.Translation(loc) @ q.to_matrix().to_4x4() @ m.to_3x3().to_4x4()
AIM = {f'{a}_{s}': f'{b}_{s}' for s in 'lr' for a, b in (('upperarm', 'lowerarm'), ('lowerarm', 'hand'), ('thigh', 'calf'), ('calf', 'foot'), ('hand', 'middle_01'), ('foot', 'ball'))}

curl = lambda s, k: {f'{f}_0{i}_{s}': ((0, -1 if s == 'l' else 1, 0), k) for f in ('index', 'middle', 'ring', 'pinky') for i in (1, 2)}
POSES = {
    'stand': dict(aims=dict(upperarm_l=(.26, .03, -1), lowerarm_l=(.10, -.22, -1), upperarm_r=(-.26, .05, -1), lowerarm_r=(-.10, -.26, -1), hand_l=(.02, -.18, -1), hand_r=(-.02, -.20, -1),
                            thigh_l=(.16, -.02, -1), calf_l=(.08, .06, -1), thigh_r=(-.10, .00, -1), calf_r=(-.04, .05, -1)), turns={'spine_02': ((0, 0, 1), 4), 'head': ((0, 0, 1), -6)}, hips=(0, 0, -.004)),
    'wait': dict(aims=dict(upperarm_l=(.62, .30, -1), lowerarm_l=(-.80, -.42, -.42), upperarm_r=(-.62, .30, -1), lowerarm_r=(.80, -.42, -.42), hand_l=(-.7, -.55, -.35), hand_r=(.7, -.55, -.35),
                           thigh_l=(.24, -.04, -1), calf_l=(.12, .08, -1), thigh_r=(-.20, .02, -1), calf_r=(-.08, .06, -1)), turns={'spine_02': ((1, 0, 0), 3)}, hips=(0, 0, -.018)),
    'strike': dict(aims=dict(clavicle_l=(1, .05, .25), upperarm_l=(1, .22, .02), lowerarm_l=(.92, -.12, -.40), hand_l=(.8, -.2, -.7), upperarm_r=(-.42, .30, -.90), lowerarm_r=(-.10, -.75, -.62), hand_r=(.1, -.8, -.5),
                             thigh_l=(.10, -.30, -1), calf_l=(.16, .34, -1), thigh_r=(-.30, .30, -1), calf_r=(-.20, 1.0, -.50), foot_r=(-.22, .42, -.95)),
                   turns={'pelvis': ((.25, .55, 1), 12), 'spine_01': ((1, .2, 0), 9), 'spine_02': ((.6, 0, -1), 14), 'spine_03': ((.4, 0, -1), 12), 'neck_01': ((0, 0, 1), 14), 'head': ((1, 0, .5), 10)}, hips=(0, 0, 0)),
    'guard': dict(aims=dict(upperarm_l=(.42, -.16, -1), lowerarm_l=(-.62, -.62, -.72), hand_l=(-.75, -.25, -.75), upperarm_r=(-.42, -.16, -1), lowerarm_r=(.62, -.70, -.66), hand_r=(.75, -.25, -.75),
                            thigh_l=(.05, -.05, -1), calf_l=(.03, .09, -1), thigh_r=(-.05, -.05, -1), calf_r=(-.03, .09, -1)), turns={'spine_02': ((1, 0, 0), 5), 'head': ((1, 0, 0), -4)}, hips=(0, 0, 0)),
    'dive': dict(aims=dict(clavicle_l=(.8, 0, .6), upperarm_l=(.35, -.12, 1), lowerarm_l=(.05, -.10, 1), hand_l=(-.05, -.12, 1), upperarm_r=(-.80, -.35, .55), lowerarm_r=(-.25, -.45, .9), hand_r=(0, -.4, .9),
                           thigh_l=(.30, -.25, -1), calf_l=(.20, .30, -1), foot_l=(.1, -.5, -1), thigh_r=(-.35, -.55, -.8), calf_r=(-.30, .55, -.9), foot_r=(-.1, -.3, -1)), turns={'spine_02': ((0, 1, 0), 10), 'head': ((0, 1, 0), 6)}, hips=(0, 0, 0)),
    'ready': dict(aims=dict(upperarm_l=(.75, -.35, -.8), lowerarm_l=(.35, -.9, -.25), upperarm_r=(-.75, -.35, -.8), lowerarm_r=(-.35, -.9, -.25), thigh_l=(.42, -.42, -1), calf_l=(.12, .40, -1), thigh_r=(-.42, -.42, -1), calf_r=(-.12, .40, -1)),
                  turns={'spine_01': ((1, 0, 0), 16), 'head': ((1, 0, 0), -12)}, hips=(0, 0, 0)),
    'run': dict(aims=dict(upperarm_l=(.30, .65, -.8), lowerarm_l=(.10, -.85, -.35), upperarm_r=(-.30, -.55, -.8), lowerarm_r=(.05, -.90, .30), thigh_l=(.06, -.62, -.8), calf_l=(.02, .30, -1), thigh_r=(-.06, .38, -1), calf_r=(-.03, .95, -.45), foot_r=(0, .3, -1)),
                turns={'spine_01': ((1, 0, 0), 8)}, hips=(0, 0, 0)),
}
LOOKS = {}
def dressed(face, club, number, keeper=False, boots=('#F4F6F0', '#FFC933'), lod=''):
    """A player's two skeletons, body and head, each with its meshes in their materials."""
    f = PEOPLE[face]; mats = dict(LOOKS.setdefault((face, bool(lod)), face_materials(f, bool(lod))))
    mats['M_Kit'] = kit_material(next(c for c in KITS if c['id'] == club), number, keeper, boots)
    out = [fetch(name + lod) for name in ('SK_Keeper' if keeper else 'SK_Player', f['mesh'])]
    for _, parts in out:
        for o in parts:
            for i, m in enumerate(list(o.data.materials)): o.data.materials[i] = mats[next(k for k in sorted(mats, key=len, reverse=True) if m.name.startswith(k))]
    return out
def morph(o, shape):
    for k, v in shape.items():
        if o.data.shape_keys and k in o.data.shape_keys.key_blocks: o.data.shape_keys.key_blocks[k].value = v
def person(face, club, number, at=(0, 0, 0), yaw=0.0, pose='stand', keeper=False, boots=('#F4F6F0', '#FFC933'), lod='', ground=True, tilt=0.0, face_shape=None):
    """yaw in degrees: 0 faces the camera's side (-y in Blender). face_shape: how far each morph goes, such as {'Talk_Open': .8}."""
    low = None
    for rig, parts in dressed(face, club, number, keeper, boots, lod):
        bend(rig, **POSES[pose])
        for o in parts: morph(o, face_shape or {})
        if low is None and ground:                                                    # stand on the lowest stud
            bpy.context.view_layer.update(); g = bpy.context.evaluated_depsgraph_get(); low = min((o.matrix_world @ v.co).z for o in parts for v in o.evaluated_get(g).data.vertices)
        rig.location = (at[0], at[1], at[2] - (low or 0)); rig.rotation_mode = 'XYZ'; rig.rotation_euler = (0, math.radians(tilt), math.radians(yaw))

def area(at, look, size, power, colour):
    l = bpy.data.lights.new('a', 'AREA'); l.size = size; l.energy = power; l.color = colour; o = bpy.data.objects.new('a', l); o.location = at
    o.rotation_euler = (V3(look) - V3(at)).to_track_quat('-Z', 'Y').to_euler(); scene.collection.objects.link(o)
def studio(look, k=1.0, world=(.012, .018, .045)):
    x, y, z = look
    area((x - 2.2, y - 2.6, z + 1.5), look, .7, 95 * k, (1, .96, .90)); area((x + 2.8, y - 1.6, z + .5), look, 1.2, 24 * k, (.72, .82, 1))
    area((x + 1.6, y + 2.6, z + 1.3), look, .6, 150 * k, (.95, .97, 1)); area((x - 1.8, y + 2.4, z + 1.1), look, .6, 110 * k, (.95, .97, 1))
    w = bpy.data.worlds.new('w'); scene.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (*world, 1)
def eye(at, look, fov):
    c = bpy.data.cameras.new('c'); o = bpy.data.objects.new('c', c); scene.collection.objects.link(o); scene.camera = o; o.location = at
    o.rotation_euler = (V3(look) - V3(at)).to_track_quat('-Z', 'Y').to_euler(); c.sensor_fit = 'HORIZONTAL'; c.angle = math.radians(fov); return c

def shot_body():
    person('07', 'HBC', 10, (-.48, 0, 0), 25, boots=('#15171F', '#FFC933')); person('02', 'HBC', 7, (.48, 0, 0), 180 + 20); studio((0, 0, 1.0), 1.5); eye((0, -4.6, 1.05), (0, 0, .90), 26)
def trail(points, width=.030):
    """The ball's glowing path: a line through points in Unreal's frame, brighter and wider toward the ball."""
    c = bpy.data.curves.new('trail', 'CURVE'); c.dimensions = '3D'; c.bevel_depth = width; sp = c.splines.new('POLY'); sp.points.add(len(points) - 1)
    for i, (p, q) in enumerate(zip(points, sp.points)): q.co = (*ue(*p), 1); q.radius = .15 + .85 * i / (len(points) - 1)
    o = bpy.data.objects.new('trail', c); scene.collection.objects.link(o); n = Nodes('trail'); n.glow(hexlin('#FFC933'), 5.0); c.materials.append(n.m); o.visible_shadow = o.visible_diffuse = False

def players_out(lod='_LOD1'):
    """Everyone but the kicker: the wall, a team-mate, a marker and the keeper at full stretch."""
    for i, (f, k) in enumerate((('01', 5), ('02', 4), ('04', 6))): person(f, 'RED', k, ue(-14.6, -3.55 + i * .62, 0), -90 - 10, 'guard', boots=('#F4F6F0', '#E8483B'), lod=lod)
    person('08', 'HBC', 8, ue(-12.5, -12.6, 0), 60, 'run', lod='_LOD1'); person('06', 'RED', 3, ue(-11.8, -11.1, 0), -80, 'stand', lod='_LOD1')
def shot_kick():
    """The concept's scene: low behind the kicker, wall, dive, ball on its way to the top corner."""
    person('07', 'HBC', 10, ue(-24.1, -5.95, 0), 90 - 4, 'strike'); players_out()
    person('05', 'RED', 1, ue(-.8, 1.35, 1.05), -90, 'dive', keeper=True, lod='_LOD1', ground=False, tilt=62)
    t = np.linspace(0, 1, 40); a, b, c = np.array((-23.2, -5.0, .12)), np.array((-10, -2.6, 4.3)), np.array((-.5, 3.05, 2.25))
    path = [(1 - k) ** 2 * a + 2 * k * (1 - k) * b + k * k * c for k in t]; trail(path[1:]); place('SM_Ball', tuple(c)).rotation_euler = (.5, .8, .2)
    ground(); goals(); stadium(); crowd(); lights((.95, .55, .16, .10, .50, .70, .10, .06), .022)
    near_grass(-27, -20, -10, 1, 0); near_grass(-20, -11, -14, 6, 1)
    c = camera((-26.9, -5.0, .50), (0, -4.3, 5.6), 64); c.dof.use_dof = True; c.dof.focus_distance = 3.0; c.dof.aperture_fstop = 5.6
def shot_play():
    """What the player sees while aiming: the framing of FreeKickScene.frame() in the web game, 6 m behind the ball and 2.5 m up."""
    ball = np.array((-22.0, -4.0, .115)); away = ball[:2] / np.linalg.norm(ball[:2]); wall = ball[:2] - away * 9.15; side = np.array((-away[1], away[0]))
    place('SM_Ball', tuple(ball)).rotation_euler = (.4, .9, .3)
    person('07', 'HBC', 10, ue(*(ball[:2] + away * 1.7 - side * -1.25), 0), 90 + 12, 'stand')
    yaw = -90 + math.degrees(math.atan2(-away[1], -away[0])) * -1
    for i, (f, k) in enumerate((('01', 5), ('02', 4), ('04', 6), ('03', 8))): person(f, 'RED', k, ue(*(wall + side * (i - 1.5) * .55), 0), yaw, 'guard', boots=('#F4F6F0', '#E8483B'), lod='_LOD1')
    person('05', 'RED', 1, ue(-.35, .3, 0), -90, 'ready', keeper=True, lod='_LOD1')
    ground(); goals(); stadium(); crowd(); lights((.95, .55, .16, .10, .50, .70, .10, .06), .022)
    near_grass(-27, -17, -10, 1, 0); near_grass(-17, -8, -10, 7, 1)
    at = ball[:2] + away * 6; D = np.linalg.norm(at); low, top = math.atan2(ball[2] - 2.5, 6), math.atan2(2.44 + .5 - 2.5, D); span = top - low
    fov = min(max(span * 1.32, 2 * math.atan((3.66 + 2.5) / D * H / W), math.radians(20)), math.radians(75)); tilt = (top + low) / 2 + span * .02
    d = np.array((0, ball[1] * .3)) - at; d /= np.linalg.norm(d)
    camera((*at, 2.5), (*(at + d * 10), 2.5 + math.tan(tilt) * 10), math.degrees(2 * math.atan(math.tan(fov / 2) * W / H)))
def shot_clubs():
    """All sixteen clubs' kits, eight to a row, every face in turn."""
    for i, c in enumerate(KITS):
        r_, k = i // 8, i % 8; person(f'{(i * 3) % 8 + 1:02d}', c['id'], i % 10 + 2, ((k - 3.5) * .74 + (.17 if r_ else -.17), -1.5 * r_, -.62 * r_), 10 - 20 * k / 7, 'stand', boots=('#F4F6F0', '#FFC933') if i % 3 else ('#15171F', '#FFFFFF'), lod='_LOD1')
    studio((0, 0, 1.2), 2.4, (.016, .024, .06)); area((-2, -7, 3.6), (0, 0, .8), 5, 210, (1, .97, .93)); eye((.07, -13.0, 1.30), (.07, 0, .62), 30.5)
def shot_back():
    person('01', 'HBC', 10, (-.36, 0, 0), 180 - 25, 'strike'); person('07', 'KGM', 8, (.42, .1, 0), 180 + 30); studio((0, 0, 1.4), .8); eye((0, -2.9, 1.55), (.02, 0, 1.36), 28)
def shot_faces():
    """All eight faces, two rows as in a team photo."""
    for i, k in enumerate(sorted(PEOPLE)):
        c, r_ = i % 4, i // 4; person(k, 'HBC' if r_ else 'KGM', i + 2, ((c - 1.5) * .54 + (.13 if r_ else -.13), -.75 * r_, -.30 * r_), (14, 6, -6, -14)[c], ground=False)
    studio((0, 0, 1.55), 1.0); eye((0, -5.4, 1.50), (0, 0, 1.44), 29)
def shot_talk():
    """The faces speaking, as the players' voices will move them."""
    for i, (k, club, number, keeper, shape) in enumerate((('08', 'HBC', 8, False, dict(Talk_Open=.75, Brow_Up=.5)), ('05', 'HBC', 1, True, dict(Talk_Open=1, Brow_Up=.2)), ('07', 'HBC', 10, False, dict(Talk_Open=.45, Talk_Smile=1, Brow_Up=.6)))):
        person(k, club, number, ((i - 1) * .62, 0, 0), (16, 4, -12)[i], keeper=keeper, ground=False, face_shape=shape)
    studio((0, 0, 1.6), 1.3, (.05, .07, .13)); eye((0, -3.6, 1.60), (0, 0, 1.56), 29)
SHOTS.update({k[5:]: v for k, v in list(globals().items()) if k.startswith('shot_')})
if __name__ == '__main__':
    scene.cycles.transparent_max_bounces = 48
    SHOTS[SHOT](); scene.cycles.transparent_max_bounces = 48; render()
