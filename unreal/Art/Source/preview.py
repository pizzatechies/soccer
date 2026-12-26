"""
Renders the exported meshes and textures together, with the material recipes of ../README.md, to check them
before Unreal sees them. Writes a multilayer EXR; preview_post.py removes the noise and grades it.

  blender -b --factory-startup --python preview.py -- <shot> <out.exr> [width height samples]
"""
import bpy, math, os, random, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import MESHES, TEXTURES, reset

args = sys.argv[sys.argv.index('--') + 1:]
SHOT, OUT = args[0], args[1]
W, H, SAMPLES = (int(a) for a in (args[2:5] or (1280, 720, 48)))
reset()
scene = bpy.context.scene
ue = lambda x, y, z: (x, -y, z)               # metres in Unreal's frame to Blender's
hexlin = lambda h: tuple(((c / 255 + 0.055) / 1.055) ** 2.4 if c > 10 else c / 255 / 12.92 for c in (int(h[i:i + 2], 16) for i in (1, 3, 5)))

# ---------------------------------------------------------------- materials
class Nodes:
    """A small helper so that a material reads like its recipe."""
    def __init__(self, name):
        self.m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        self.m.use_nodes = True
        self.t = self.m.node_tree
        self.t.nodes.clear()
        self.out = self.t.nodes.new('ShaderNodeOutputMaterial')
    def node(self, kind, **inputs):
        n = self.t.nodes.new(kind)
        for k, v in inputs.items(): self.put(n.inputs[k.replace('_', ' ')], v)
        return n
    def put(self, socket, v):
        if isinstance(v, bpy.types.NodeSocket): self.t.links.new(v, socket)
        elif hasattr(v, '__len__') and socket.type == 'RGBA' and len(v) == 3: socket.default_value = (*v, 1)
        else: socket.default_value = v
    def tex(self, name, uv=None, linear=None, extension='REPEAT'):
        n = self.t.nodes.new('ShaderNodeTexImage')
        n.image = bpy.data.images.load(os.path.join(TEXTURES, name + '.png'), check_existing=True)
        n.image.colorspace_settings.name = 'Non-Color' if (linear if linear is not None else not name.endswith('_BC')) else 'sRGB'
        n.extension = extension
        if uv: self.t.links.new(uv, n.inputs['Vector'])
        return n
    def uv(self, layer='UVMap', scale=None):
        n = self.t.nodes.new('ShaderNodeUVMap'); n.uv_map = layer
        if scale is None: return n.outputs[0]
        v = self.node('ShaderNodeVectorMath'); v.operation = 'MULTIPLY'
        self.t.links.new(n.outputs[0], v.inputs[0]); v.inputs[1].default_value = (*scale, 1)
        return v.outputs[0]
    def split(self, c): return self.node('ShaderNodeSeparateColor', Color=c).outputs
    def math(self, op, a, b=0.0, c=None):
        n = self.t.nodes.new('ShaderNodeMath'); n.operation = op
        self.put(n.inputs[0], a); self.put(n.inputs[1], b)
        if c is not None: self.put(n.inputs[2], c)
        return n.outputs[0]
    def mix(self, f, a, b, mode='MIX'):
        n = self.t.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = mode
        self.put(n.inputs[0], f); self.put(n.inputs[6], a); self.put(n.inputs[7], b)
        return n.outputs[2]
    def grey(self, v): return self.node('ShaderNodeCombineColor', Red=v, Green=v, Blue=v).outputs[0]
    def scale(self, c, v): return self.mix(1.0, c, self.grey(v), 'MULTIPLY')
    def normal(self, name, uv, strength=1.0, layer='UVMap'):
        """A DirectX normal map; Blender wants green the other way up."""
        r = self.split(self.tex(name, uv).outputs[0])
        c = self.node('ShaderNodeCombineColor', Red=r[0], Green=self.math('SUBTRACT', 1.0, r[1]), Blue=r[2]).outputs[0]
        n = self.node('ShaderNodeNormalMap', Color=c, Strength=strength); n.uv_map = layer
        return n.outputs[0]
    def surface(self, base, rough=0.6, metal=0.0, normal=None, alpha=None, spec=0.5, emit=None, power=0.0, sheen=0.0):
        b = self.node('ShaderNodeBsdfPrincipled', Base_Color=base, Roughness=rough, Metallic=metal)
        self.put(b.inputs['Specular IOR Level'], spec)
        if sheen: self.put(b.inputs['Sheen Weight'], sheen)
        if normal: self.put(b.inputs['Normal'], normal)
        if emit is not None: self.put(b.inputs['Emission Color'], emit); self.put(b.inputs['Emission Strength'], power)
        out = b.outputs[0]
        if alpha is not None: out = self.cut(out, alpha)
        self.t.links.new(out, self.out.inputs[0])
        return b
    def cut(self, shader, alpha):
        n = self.t.nodes.new('ShaderNodeMixShader')
        self.put(n.inputs[0], alpha)
        self.t.links.new(self.t.nodes.new('ShaderNodeBsdfTransparent').outputs[0], n.inputs[1]); self.t.links.new(shader, n.inputs[2])
        return n.outputs[0]
    def glow(self, colour, power, alpha=None):
        e = self.node('ShaderNodeEmission', Color=colour, Strength=power).outputs[0]
        self.t.links.new(self.cut(e, alpha) if alpha is not None else e, self.out.inputs[0])
    def vcol(self):
        n = self.t.nodes.new('ShaderNodeVertexColor'); n.layer_name = 'Color'
        return n

def turf_tint(n, mask):
    """Stripes, slow variation and wear, shared by the ground and the standing blades."""
    r = n.split(mask)
    k = n.math('ADD', n.math('MULTIPLY', r[0], 0.42), 0.80)
    return n.math('MULTIPLY', k, n.math('ADD', n.math('MULTIPLY', r[2], 0.30), 0.85)), r[1]

def m_pitch():
    n = Nodes('M_Pitch')
    uv = n.uv(); far = n.uv(scale=(0.31, 0.31))
    k, wear = turf_tint(n, n.tex('T_Pitch_M', n.uv('UV2'), extension='EXTEND').outputs[0])
    base = n.mix(0.35, n.tex('T_Grass_BC', uv).outputs[0], n.tex('T_Grass_BC', far).outputs[0])
    m = n.split(n.tex('T_Grass_M', uv).outputs[0])
    base = n.mix(1.0, n.scale(base, n.math('MULTIPLY', k, 0.86)), (0.80, 1.0, 0.62, 1), 'MULTIPLY')
    soil = n.math('MULTIPLY', wear, n.math('SUBTRACT', 0.85, m[2]))
    base = n.mix(soil, base, hexlin('#6b6236'))
    base = n.scale(base, n.math('ADD', n.math('MULTIPLY', m[0], 0.6), 0.4))
    n.surface(base, rough=m[1], normal=n.normal('T_Grass_N', uv, 0.8), spec=0.015)

def m_line():
    n = Nodes('M_PitchLine')
    m = n.split(n.tex('T_Line_M', n.uv()).outputs[0])
    n.surface(n.scale(hexlin('#f4f6f0'), n.math('MULTIPLY', m[1], 0.95)), rough=0.7, alpha=n.math('MULTIPLY', m[0], 0.96), spec=0.2)

def m_blade():
    n = Nodes('M_GrassBlade')
    v = n.split(n.vcol().outputs[0])
    pos = n.t.nodes.new('ShaderNodeNewGeometry').outputs['Position']
    s = n.node('ShaderNodeSeparateXYZ', Vector=pos).outputs
    from pitch_frame import X0, X1, Y0, Y1
    u = n.math('DIVIDE', n.math('SUBTRACT', s[0], X0), X1 - X0)
    w = n.math('SUBTRACT', 1.0, n.math('DIVIDE', n.math('SUBTRACT', n.math('MULTIPLY', s[1], -1.0), Y0), Y1 - Y0))
    w = n.math('SUBTRACT', 1.0, w)
    mask = n.tex('T_Pitch_M', n.node('ShaderNodeCombineXYZ', X=u, Y=n.math('SUBTRACT', 1.0, w)).outputs[0], extension='EXTEND').outputs[0]
    k, wear = turf_tint(n, mask)
    c = n.mix(v[0], hexlin('#35591a'), hexlin('#5f8632'))
    k = n.math('MULTIPLY', k, n.math('ADD', n.math('MULTIPLY', v[1], 1.25), 0.55))
    c = n.scale(c, k)
    # Lit as the ground is, from both sides: diffuse with its normal straight up, plus light coming through.
    d = n.node('ShaderNodeBsdfDiffuse', Color=c, Normal=(0, 0, 1))
    t = n.node('ShaderNodeBsdfTranslucent', Color=c, Normal=(0, 0, -1))
    mix = n.t.nodes.new('ShaderNodeMixShader'); mix.inputs[0].default_value = 0.4
    n.t.links.new(d.outputs[0], mix.inputs[1]); n.t.links.new(t.outputs[0], mix.inputs[2]); n.t.links.new(mix.outputs[0], n.out.inputs[0])

def m_net():
    n = Nodes('M_Net')
    m = n.split(n.tex('T_Net_M', n.uv()).outputs[0])
    c = n.scale(hexlin('#f7f8fb'), m[1])
    d = n.node('ShaderNodeBsdfDiffuse', Color=c); t = n.node('ShaderNodeBsdfTranslucent', Color=c)
    mix = n.t.nodes.new('ShaderNodeMixShader'); mix.inputs[0].default_value = 0.45
    n.t.links.new(d.outputs[0], mix.inputs[1]); n.t.links.new(t.outputs[0], mix.inputs[2])
    n.t.links.new(n.cut(mix.outputs[0], m[0]), n.out.inputs[0])

PATTERNS = ('panels', 'stripes', 'spots', 'swirl')
def ball_skins():
    import re
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'src', 'core', 'balls.ts'), encoding='utf8') as f: text = f.read()
    return [dict(id=m[1], primary=m[2], secondary=m[3], pattern=m[4], glow=bool(m[5])) for m in
            re.finditer(r"id: '(\w+)'.*?primary: '(#\w+)', secondary: '(#\w+)', pattern: '(\w+)'(, glow: true)?", text)]
def m_ball(skin, name='M_Ball'):
    n = Nodes(name)
    uv = n.uv()
    t = n.tex('T_Ball_M', uv); t.image.alpha_mode = 'CHANNEL_PACKED'
    k = PATTERNS.index(skin['pattern'])
    mask = t.outputs[1] if k == 3 else n.split(t.outputs[0])[k]
    w = n.split(n.tex('T_BallWear_M', uv).outputs[0])
    c = n.scale(n.mix(mask, hexlin(skin['primary']), hexlin(skin['secondary'])), w[0])
    n.surface(c, rough=w[1], normal=n.normal('T_Ball_N', uv, 1.0), spec=0.5,
              emit=hexlin(skin['secondary']) if skin['glow'] else None, power=n.math('MULTIPLY', mask, 1.6) if skin['glow'] else 0.0)
    return n.m

def m_stand(name='M_Stand', texture='T_Stand_BC'):
    n = Nodes(name)
    n.surface(n.scale(n.tex(texture, n.uv()).outputs[0], 0.35 if name == "M_Aisle" else 1.0), rough=0.75, spec=0.25)
def m_concourse():
    n = Nodes('M_Concourse')
    c = n.tex('T_Concourse_BC', n.uv()).outputs[0]
    n.surface(c, rough=0.8, emit=c, power=n.math('MULTIPLY', n.split(n.tex('T_Concourse_M', n.uv()).outputs[0])[0], 1.5))
def m_board():
    n = Nodes('M_AdBoard')
    c = n.tex('T_Boards_BC', n.uv()).outputs[0]
    n.surface(c, rough=0.45, emit=c, power=0.55)
def m_flag(first='#2F6BFF', second='#FFD23F', name='M_Flag'):
    n = Nodes(name)
    m = n.split(n.tex('T_Flag_M', n.uv()).outputs[0])
    n.surface(n.scale(n.mix(m[0], hexlin(first), hexlin(second)), m[1]), rough=0.8, spec=0.1)
    return n.m
# What the crowd wears: share of the fans, colour. Two thirds in the home club's colours, some in white and dark.
CROWD = [(0.50, '#2247d8'), (0.68, '#ffc933'), (0.76, '#f0f1ee'), (0.90, '#1c2140'), (1.0, '#5a6070')]
def m_crowd():
    n = Nodes('M_Crowd')
    v = n.split(n.vcol().outputs[0])
    cheer = n.math('GREATER_THAN', n.math('FRACT', n.math('ADD', n.math('MULTIPLY', v[2], 7.31), 0.0)), 0.62)          # in the game: a wave over time
    cheer.node.name, cheer.node.inputs[0].links[0].from_node.inputs[0].links[0].from_node.name = 'cheer', 'wave'          # film.py moves these
    uv = n.node('ShaderNodeVectorMath'); n.t.links.new(n.uv(), uv.inputs[0])
    n.t.links.new(n.node('ShaderNodeCombineXYZ', Y=n.math('MULTIPLY', cheer, -0.5)).outputs[0], uv.inputs[1])
    t = n.tex('T_Crowd_BC', uv.outputs[0]); t.image.alpha_mode = 'CHANNEL_PACKED'
    m = n.split(n.tex('T_Crowd_M', uv.outputs[0]).outputs[0])
    ramp = n.t.nodes.new('ShaderNodeValToRGB'); ramp.color_ramp.interpolation = 'CONSTANT'
    e = ramp.color_ramp.elements
    while len(e) < len(CROWD): e.new(0.5)
    start = 0.0
    for q, (stop, colour) in zip(e, CROWD): q.position, q.color = start, (*hexlin(colour), 1); start = stop
    n.put(ramp.inputs[0], v[0])
    white = (1, 1, 1, 1)
    c = n.mix(1.0, t.outputs[0], n.mix(m[0], white, n.mix(0.0, ramp.outputs[0], white)), 'MULTIPLY')
    c = n.mix(1.0, c, n.mix(m[1], white, hexlin('#ffcf3a')), 'MULTIPLY')
    c = n.scale(c, v[1])
    lit = n.math('MULTIPLY', m[2], n.math('MULTIPLY', n.math('GREATER_THAN', n.math('FRACT', n.math('MULTIPLY', v[2], 13.7)), 0.45), 9.0))
    n.glow(n.mix(1.0, c, n.scale((0.8, 0.9, 1.0, 1), lit), 'ADD'), 0.8, n.math('GREATER_THAN', t.outputs[1], 0.4))
def m_sky():
    n = Nodes('M_Sky'); n.glow(n.tex('T_NightSky_BC', n.uv(), extension='EXTEND').outputs[0], 2.4)
def m_beam():
    n = Nodes('M_LightBeam')
    fade = n.split(n.vcol().outputs[0])[0]
    edge = n.math('POWER', n.math('SUBTRACT', 1.0, n.node('ShaderNodeLayerWeight', Blend=0.5).outputs['Facing']), 2.2)
    add = n.t.nodes.new('ShaderNodeAddShader')
    n.t.links.new(n.node('ShaderNodeEmission', Color=(0.62, 0.76, 1.0), Strength=n.math('MULTIPLY', n.math('MULTIPLY', fade, edge), 0.12)).outputs[0], add.inputs[0])
    n.t.links.new(n.t.nodes.new('ShaderNodeBsdfTransparent').outputs[0], add.inputs[1]); n.t.links.new(add.outputs[0], n.out.inputs[0])
def lamp(name, colour, power):
    Nodes(name).glow(hexlin(colour), power)

def plain(name, colour, rough=0.5, metal=0.0, spec=0.5):
    Nodes(name).surface(hexlin(colour), rough, metal, spec=spec)

# ---------------------------------------------------------------- placing things
MATERIALS = {'M_Pitch': m_pitch, 'M_PitchLine': m_line, 'M_GrassBlade': m_blade,
             'M_Net': m_net, 'M_Ball': lambda: m_ball(ball_skins()[0]),
             'M_Goal_White': lambda: plain('M_Goal_White', '#f4f6fa', 0.25),
             'M_Stand': m_stand, 'M_Aisle': lambda: m_stand('M_Aisle', 'T_Aisle_BC'), 'M_Concourse': m_concourse,
             'M_AdBoard': m_board, 'M_Crowd': m_crowd, 'M_Flag': m_flag, 'M_Sky': m_sky, 'M_LightBeam': m_beam,
             'M_Wall': lambda: plain('M_Wall', '#13206b', 0.6), 'M_Trim': lambda: plain('M_Trim', '#FFD23F', 0.5),
             'M_Steel': lambda: plain('M_Steel', '#8f99ab', 0.5, 0.4), 'M_FlagPole': lambda: plain('M_FlagPole', '#b9bfca', 0.4),
             'M_Lamp': lambda: lamp('M_Lamp', '#fff7e6', 40.0), 'M_LampWarm': lambda: lamp('M_LampWarm', '#ffc46b', 9.0),
             'M_Goal_Steel': lambda: plain('M_Goal_Steel', '#c9ced6', 0.35, 0.6)}
loaded = {}
def load(name):
    """Imports an exported mesh once and returns its mesh data, with the preview's materials."""
    if name in loaded: return loaded[name]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MESHES, name + '.glb'))
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == 'MESH')
    me = ob.data
    for i, m in enumerate(me.materials):
        key = m.name.split('.')[0]
        if key in MATERIALS:
            if key != m.name: me.materials[i] = bpy.data.materials[key]
            elif not m.get('done'): MATERIALS[key](); bpy.data.materials[key]['done'] = 1
        else: print('ART no preview material for', key)
    for i, l in enumerate(me.uv_layers): l.name = ('UVMap', 'UV2', 'UV3')[i]
    if me.color_attributes: me.color_attributes[0].name = 'Color'
    for o in new: bpy.data.objects.remove(o)
    loaded[name] = me
    return me

def place(name, at=(0, 0, 0), yaw=0.0, scale=1.0):
    """At a place in Unreal's frame, in metres; yaw in degrees, as Unreal turns (clockwise from above)."""
    ob = bpy.data.objects.new(name, load(name))
    scene.collection.objects.link(ob)
    ob.location = ue(*at)
    ob.rotation_euler = (0, 0, -math.radians(yaw))
    ob.scale = (scale,) * 3
    return ob

def camera(at, look, fov):
    """fov is across the picture, in degrees, as in Unreal."""
    cam = bpy.data.cameras.new('Camera')
    ob = bpy.data.objects.new('Camera', cam)
    scene.collection.objects.link(ob)
    ob.location = ue(*at)
    d = np.array(ue(*look)) - np.array(ue(*at))
    from mathutils import Vector
    ob.rotation_euler = Vector(d).to_track_quat('-Z', 'Y').to_euler()
    cam.sensor_fit, cam.angle = 'HORIZONTAL', math.radians(fov)
    scene.camera = ob
    return cam

def lights(power=(1.0, 0.8, 0.45, 0.45, 0.5, 0.5, 0.3, 0.3), fill=0.05):
    """One soft light per tower. The two behind each goal are weaker, so that faces turned to the goal aren't flat."""
    from mathutils import Vector
    from stadium_frame import LAMP_Z, TOWERS
    for (x, y, _), k in zip(TOWERS, power):
        l = bpy.data.lights.new('Flood', 'AREA')
        l.shape, l.size, l.size_y = 'RECTANGLE', 9.0, 6.0
        l.energy = 62_000 * k
        l.color, l.spread = (1.0, 0.975, 0.93), math.radians(105)
        o = bpy.data.objects.new('Flood', l)
        scene.collection.objects.link(o)
        o.location = ue(x + (-2 if x > -52 else 2), y, LAMP_Z)
        d = Vector(ue(-26 if x > -52 else -79, 0, 0)) - o.location
        o.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        o.visible_camera = False
    w = bpy.data.worlds.new('Night'); scene.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.16, 0.24, 0.55, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = fill

def near_grass(x0, x1, y0, y1, lod=0, keep=lambda x, y: True, scale=1.0):
    rng = random.Random(4)
    for i in range(math.ceil((x1 - x0))):
        for j in range(math.ceil((y1 - y0))):
            x, y = x0 + i + 0.5, y0 + j + 0.5
            if keep(x, y): place(f'SM_GrassPatch_LOD{lod}', (x, y, 0), rng.choice((0, 90, 180, 270)), 1.0)

def ground():
    place('SM_Pitch'); place('SM_PitchLines')

# ---------------------------------------------------------------- shots
def shot_pitch():
    ground(); lights()
    near_grass(-21, -13, -4, 5)
    camera((-20.4, -0.6, 0.62), (-9.0, 2.6, 0.0), 62)
def shot_pitch_wide():
    ground(); lights()
    camera((-66, -14, 17), (-22, 4, 0), 62)

def goals():
    for x, yaw in ((0, 0), (-105, 180)): place('SM_GoalFrame', (x, 0, 0), yaw); place('SM_GoalNet', (x, 0, 0), yaw)
def stadium(beams=True):
    from stadium_frame import LAMP_Z, TOWERS
    for i in range(12): place(f'SM_Bowl_{i + 1:02d}')
    place('SM_AdBoards')
    o = place('SM_Sky'); o.visible_diffuse = o.visible_shadow = o.visible_glossy = False
    for x, y, yaw in TOWERS:
        o = place('SM_FloodlightTower', (x, y, 0), yaw); o.visible_shadow = o.visible_diffuse = False
        if beams:
            b = place('SM_LightBeam', (x + math.cos(math.radians(yaw)), y + math.sin(math.radians(yaw)), LAMP_Z), yaw)
            b.rotation_euler = (0, math.radians(24), -math.radians(yaw)); b.visible_shadow = b.visible_diffuse = b.visible_glossy = False
def crowd():
    for i in range(12): o = place(f'SM_Crowd_{i + 1:02d}'); o.visible_diffuse = o.visible_glossy = o.visible_shadow = False
    r = random.Random(12)
    from stadium_frame import AISLES, LOWER, UPPER, place as at, row, xy
    for i in range(12):                                                  # flags among the fans
        for _ in range(5):
            T = r.choice((LOWER, LOWER, UPPER)); d, z = row(T, r.randrange(2, T['rows'] - 5)); p = at(i, r.random())
            me = load('SM_Flag')
            o = place('SM_Flag', (*xy(p, d + 0.3), z + 1.9), p[2] + 180 + r.uniform(-35, 35)); o.visible_shadow = False
def shot_crowd():
    """The concept's view of the goal and the stand behind it."""
    ground(); goals(); stadium(); crowd(); lights()
    near_grass(-27, -20, -9, 1, 0); near_grass(-20, -12, -12, 6, 1)
    camera((-27.5, -5.0, 0.95), (0.0, -3.4, 5.6), 66)
def shot_crowd_near():
    ground(); goals(); stadium(False); crowd(); lights()
    camera((-3, 3, 1.7), (14, 8, 4.2), 60)
def shot_stadium():
    """The concept's view: low, behind the kicker, the goal to the right."""
    ground(); goals(); stadium(); lights()
    near_grass(-27, -20, -9, 1, 0); near_grass(-20, -12, -12, 6, 1)
    camera((-27.5, -5.0, 0.95), (0.0, -3.4, 5.6), 66)
def shot_bowl():
    """The whole stadium from high in one corner."""
    ground(); goals(); stadium(False); lights()
    camera((-139, -52, 34), (-40, 6, 2), 74)
def shot_goal():
    ground(); goals(); lights()
    ob = place('SM_Ball', (-8.2, 1.0, 0.115)); ob.rotation_euler = (0.4, 0.9, 0.3)
    near_grass(-11, -5, -4, 5)
    camera((-10.6, 2.6, 0.75), (0.4, -0.6, 1.05), 62)
def shot_balls():
    ground(); goals(); lights()
    near_grass(-17, -13, -3, 3)
    near_grass(-13, -5, -5, 5, 1)
    for i, skin in enumerate(ball_skins()):
        me = load('SM_Ball').copy(); me.materials[0] = m_ball(skin, 'M_Ball_' + skin['id'])
        ob = bpy.data.objects.new(skin['id'], me); scene.collection.objects.link(ob)
        ob.location = ue(-14.8 + 0.34 * (i % 2), (i - 3.5) * 0.225, 0.112); ob.rotation_euler = (0.5 + i, 0.4 * i, 0.3)
    camera((-16.55, 0.0, 0.62), (-14.6, 0.0, 0.17), 62)

SHOTS = {k[5:]: v for k, v in list(globals().items()) if k.startswith('shot_')}

def render():
    import addon_utils
    addon_utils.enable('cycles')
    scene.render.engine = 'CYCLES'
    c = scene.cycles
    c.samples, c.use_adaptive_sampling, c.adaptive_threshold = SAMPLES, True, 0.03
    c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.transparent_max_bounces = 4, 2, 2, 24
    c.sample_clamp_indirect = 6
    c.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = W, H, 100
    scene.view_layers[0].cycles.denoising_store_passes = True
    scene.render.image_settings.file_format = 'OPEN_EXR_MULTILAYER'
    scene.render.image_settings.color_depth = '32'
    scene.render.filepath = OUT
    bpy.ops.render.render(write_still=True)

if __name__ == '__main__':
    SHOTS[SHOT]()
    render()
