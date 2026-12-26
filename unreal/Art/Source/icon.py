"""
The app's icon as a photograph: the ball swerves into the top corner under the floodlights. icon_post.py finishes it.

  blender -b --factory-startup --python icon.py -- icon <out.exr> [size size samples]

The picture is WIDE times as wide as the icon: Android's launchers move and cut a picture with that much round it.
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from preview import *
from ball_atlas import FACES, direction, panels
from mathutils import Matrix, Vector

WIDE = 1.5
YAW, PITCH, FOV = 17.5, 18.5, 34.0            # where the camera looks, in Unreal's frame, and how much of it the icon shows
CORNER, CORNER_AT = (0.0, -3.72, 2.50), (0.13, 0.20, 1.55)      # the middle of post and bar where they meet; its place in the icon, and how far away
BALL_AT, BALL_R = (0.58, 0.55, 0.68), 0.11

ease = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
k = math.tan(math.radians(FOV / 2))
yaw, pitch = math.radians(YAW), math.radians(PITCH)
AHEAD = np.array((math.cos(yaw) * math.cos(pitch), math.sin(yaw) * math.cos(pitch), math.sin(pitch)))
RIGHT = np.array((-math.sin(yaw), math.cos(yaw), 0.0))
UP = np.cross(AHEAD, RIGHT)
ray = lambda u, v: AHEAD + RIGHT * (2 * u - 1) * k + UP * (1 - 2 * v) * k
EYE = np.array(CORNER) - ray(*CORNER_AT[:2]) * CORNER_AT[2]
spot = lambda u, v, far: EYE + ray(u, v) * far                  # the point at (u, v) of the icon, 0..1 from its top left, so far ahead
point = lambda p: Vector(ue(*p))

def attribute(me, name, values):
    me.attributes.new(name, 'FLOAT', 'POINT').data.foreach_set('value', np.asarray(values, np.float32).ravel())
def read(n, name):
    a = n.t.nodes.new('ShaderNodeAttribute'); a.attribute_name = name
    return a.outputs['Fac']

def ball(n=420):
    """Modelled, not painted: every panel swells, and drops into a stitched groove."""
    N, dist = panels(); M = N / dist[:, None]
    t = np.linspace(-1, 1, n + 1); a, b = np.meshgrid(t, t, indexing='ij')
    V, F, PRINT, SEAM = [], [], [], []
    for f in range(len(FACES)):
        d = direction(f, a, b).reshape(-1, 3); s = d @ M.T; order = np.argsort(-s, axis=1); first, second = order[:, 0], order[:, 1]
        gap = M[first] - M[second]
        away = np.arcsin(np.clip((d * gap).sum(1) / np.linalg.norm(gap, axis=1), -1, 1)) * BALL_R * 1000            # millimetres to the seam
        rise = 1.5 * ease(0, 13, away) + 1.5 * np.sqrt(np.clip(away / 2.0, 0, 1)) - 2.6
        i = np.arange((n + 1) ** 2).reshape(n + 1, n + 1) + f * (n + 1) ** 2
        V.append(d * (BALL_R + rise[:, None] / 1000)); PRINT.append((first < 12) * ease(1.2, 1.7, away)); SEAM.append(ease(1.7, 0.2, away))
        F.append(np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 4))
    V, F = np.concatenate(V), np.concatenate(F)
    me = bpy.data.meshes.new('IconBall'); me.vertices.add(len(V)); me.loops.add(F.size); me.polygons.add(len(F))
    me.vertices.foreach_set('co', V.ravel()); me.loops.foreach_set('vertex_index', F.ravel()); me.polygons.foreach_set('loop_start', np.arange(len(F)) * 4)
    me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.update()
    attribute(me, 'print', np.concatenate(PRINT)); attribute(me, 'seam', np.concatenate(SEAM))
    s = Nodes('M_IconBall'); c = s.t.nodes.new('ShaderNodeTexCoord').outputs['Object']
    noise = lambda scale, detail=6.0, rough=.6: s.node('ShaderNodeTexNoise', Vector=c, Scale=scale, Detail=detail, Roughness=rough).outputs['Fac']
    ramp = lambda v, lo, hi: s.node('ShaderNodeMapRange', Value=v, From_Min=lo, From_Max=hi).outputs[0]
    scuff = s.math('MULTIPLY', ramp(noise(26), .56, .74), ramp(noise(160), .40, .62)); seam = read(s, 'seam')
    skin = s.mix(read(s, 'print'), hexlin('#F1F2EE'), hexlin('#14172E'))
    skin = s.mix(s.math('MULTIPLY', scuff, .30), skin, hexlin('#8C8674')); skin = s.mix(s.math('MULTIPLY', seam, .72), skin, hexlin('#17150F'))
    pores = s.node('ShaderNodeTexVoronoi', Vector=c, Scale=640.0); pores.feature = 'SMOOTH_F1'; grain = pores.outputs['Distance']
    bump = s.node('ShaderNodeBump', Strength=.32, Distance=.0008, Height=grain).outputs[0]
    p = s.surface(skin, rough=s.math('ADD', s.math('ADD', .30, s.math('MULTIPLY', scuff, .30)), s.math('MULTIPLY', seam, .3)), normal=bump, spec=.5)
    s.put(p.inputs['Coat Weight'], .35); s.put(p.inputs['Coat Roughness'], .16)
    me.materials.append(s.m)
    ob = bpy.data.objects.new('IconBall', me); scene.collection.objects.link(ob); ob.location = point(spot(*BALL_AT))
    # One black panel faces the camera, a little up and to the left, turned as in the old icon.
    to = (point(EYE) - ob.location).normalized(); up = point(UP); side = point(RIGHT)
    face = (to + up * .20 - side * .16).normalized(); q = Vector(N[4]).rotation_difference(face)
    ob.rotation_mode = 'QUATERNION'; ob.rotation_quaternion = Matrix.Rotation(math.radians(SPIN), 3, face).to_quaternion() @ q
    return ob
SPIN = 10.0

def tubes(name, lines, sides=6, soft=False):
    """Threads of light: each a list of (point in Unreal's frame, radius, brightness)."""
    V, F, B = [], [], []
    for line in lines:
        P = np.array([p for p, _, _ in line]); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
        S = np.cross(T, AHEAD); S /= np.linalg.norm(S, axis=1, keepdims=True); W = np.cross(T, S); at = len(V)
        for (p, r, b), s, w in zip(line, S, W):
            for j in range(sides): g = 2 * math.pi * j / sides; V.append(ue(*(p + r * (math.cos(g) * s + math.sin(g) * w)))); B.append(b)
        F += [(at + i * sides + j, at + i * sides + (j + 1) % sides, at + (i + 1) * sides + (j + 1) % sides, at + (i + 1) * sides + j) for i in range(len(line) - 1) for j in range(sides)]
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F); me.polygons.foreach_set('use_smooth', [True] * len(F)); attribute(me, 'glow', B)
    n = Nodes('M_' + name); g = read(n, 'glow')
    if soft: g = n.math('MULTIPLY', g, n.math('POWER', n.math('SUBTRACT', 1.0, n.node('ShaderNodeLayerWeight', Blend=.5).outputs['Facing']), 2.6))
    e = n.node('ShaderNodeEmission', Color=n.mix(n.math('MINIMUM', n.math('MULTIPLY', g, .22), 1.0), hexlin('#FF8A0A'), hexlin('#FFD254')), Strength=n.math('MULTIPLY', g, 1.5))
    add = n.t.nodes.new('ShaderNodeAddShader'); n.t.links.new(e.outputs[0], add.inputs[0]); n.t.links.new(n.node('ShaderNodeBsdfTransparent', Color=n.mix(n.math('MINIMUM', g, 1.0), (1, 1, 1), (.62, .40, .22))).outputs[0], add.inputs[1]); n.t.links.new(add.outputs[0], n.out.inputs[0])
    me.materials.append(n.m); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); o.visible_shadow = False
    return o

PATH = ((.34, 1.55, .42), (.00, 1.10, .52), (.13, .69, .68), (.58, .55, .83))        # the swerve: up from the foot of the picture, round, and into the ball
def swerve():
    a, b, c, d = (spot(*p) for p in PATH); r = random.Random(7); at = lambda t: (1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * d
    lines = []
    for i in range(120):
        turn, off = r.uniform(0, 2 * math.pi), r.random() ** .6; start = r.uniform(0, .55) * off; bright = r.choice((.6, 1, 2.4, 7)) * (1.5 - off)
        line = []
        for t in np.linspace(start, 1, 70):
            p = at(t); q = at(min(t + .01, 1.0)) if t < 1 else p + (p - at(.99)); T = (q - p) / np.linalg.norm(q - p); S = np.cross(T, AHEAD); S /= np.linalg.norm(S); W = np.cross(T, S)
            w = .098 * (.22 + .78 * t ** 1.3) * off; g = turn + 2.6 * t; s = (t - start) / (1 - start)
            line.append((p + w * (math.cos(g) * S + math.sin(g) * W), .0013 * (.3 + .7 * s), bright * s ** 1.7))
        lines.append(line)
    tubes('Swerve', lines)
    haze = [(at(t), .030 + .062 * t, .80 * ease(.0, .75, t)) for t in np.linspace(0, .97, 60)]
    tubes('Haze', [haze], 48, soft=True)

def beam(name, at, look, size, power, colour):
    l = bpy.data.lights.new(name, 'AREA'); l.size, l.energy, l.color = size, power, colour
    o = bpy.data.objects.new(name, l); scene.collection.objects.link(o); o.location = point(at); o.rotation_euler = (point(look) - point(at)).to_track_quat('-Z', 'Y').to_euler(); o.visible_camera = False

def shot_icon():
    goals(); stadium(beams=False); crowd(); lights((.30, .22, .12, .10, .2, .2, .06, .06), .05)
    bpy.data.materials['M_Lamp'].node_tree.nodes['Emission'].inputs['Strength'].default_value = 10             # so that each lamp can be told apart
    ball(); swerve(); b = spot(*BALL_AT)
    beam('Key', b + RIGHT * .7 + UP * .9 - AHEAD * .55, b, .30, 7.0, (1, .97, .92))
    beam('Rim', b - RIGHT * .6 + UP * .55 + AHEAD * .75, b, .4, 9, (.40, .58, 1))
    beam('Back', b + RIGHT * .8 - UP * .1 + AHEAD * .6, b, .4, 4, (.55, .70, 1))
    beam('Goal', np.array(CORNER) - AHEAD * 1.2 + UP * .3 + RIGHT * 1.0, CORNER, .5, 3.5, (1, .98, .95))
    c = camera((0, 0, 0), (1, 0, 0), 2 * math.degrees(math.atan(k * WIDE))); o = scene.camera; o.location = point(EYE)
    o.rotation_euler = point(AHEAD).to_track_quat('-Z', 'Y').to_euler()
    c.dof.use_dof = True; c.dof.focus_distance = BALL_AT[2] - .085; c.dof.aperture_fstop = c.lens / 1000 / .0105

if __name__ == '__main__':
    shot_icon(); render()
