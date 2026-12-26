"""
Pictures of the 64 fans for the crowd's atlas, each standing and cheering: real bodies, dressed, posed and lit once.
Shirts, hats and scarves are light grey, so that the game can give them the clubs' colours.

  blender -b --factory-startup --python crowd_people.py -- <out folder> [first person, number of people]

Writes colour.png and mask.png (R shirt or hat, G scarf, B a phone's light). tex_crowd.py turns them into the textures.
"""
import bpy, math, os, random, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import body as B
from common import reset
from crowd_frame import ACROSS, CARD_H, CARD_W, DOWN, PEOPLE

args = sys.argv[sys.argv.index('--') + 1:]
OUT = args[0]
FIRST, COUNT = (int(a) for a in (args[1:3] or (0, PEOPLE)))
base = B.Base()
lin = lambda h: np.array([((c / 255 + 0.055) / 1.055) ** 2.4 for c in (int(h[i:i + 2], 16) for i in (1, 3, 5))])
SKIN = [lin(h) for h in ('#f0c8a8', '#e2b08c', '#c98f68', '#a56d4a', '#7b4c33', '#573524')]
HAIR = [lin(h) for h in ('#17110d', '#2a1c12', '#4a3020', '#8c6a3e', '#0f0f11', '#8d8a86')]
LEGS = [lin(h) for h in ('#1d2333', '#2b3550', '#17181d', '#3a3f4a', '#4a4336')]
CLOTH, GREY = np.array((0.62, 0.62, 0.62)), np.array((0.5, 0.5, 0.5))
NONE, SHIRT, SCARF, PHONE = (0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1)

def look(i):
    """Person i's build, colours and clothes. Fixed by the number, so the atlas never changes by accident."""
    r = random.Random(900 + i)
    woman = r.random() < 0.36
    race = r.choices(('caucasian', 'african', 'asian'), (0.45, 0.33, 0.22))[0]
    old = not woman and race != 'asian' and r.random() < 0.2
    g = 'female' if woman else 'male'
    weight = r.choice(('minweight', 'averageweight', 'averageweight', 'averageweight', 'maxweight'))
    k = 0.55 if weight == 'maxweight' else 1.0
    mix = {f'{race}-{g}-{"old" if old else "young"}': 1.0, f'universal-{g}-young-averagemuscle-averageweight': 1 - k if k < 1 else 0.0}
    mix[f'universal-{g}-young-averagemuscle-{weight}'] = mix.get(f'universal-{g}-young-averagemuscle-{weight}', 0) + k
    tone = dict(caucasian=(0, 1), african=(3, 5), asian=(1, 2))[race]
    return dict(r=r, woman=woman, mix=mix, height=r.gauss(1.66 if woman else 1.78, 0.05), skin=SKIN[r.randint(*tone)],
                hair=HAIR[5] if old else r.choice(HAIR[:4] if race == 'caucasian' else (HAIR[0], HAIR[1], HAIR[4])),
                style=r.choices(('short', 'long', 'hat', 'bald'), (0.1, 0.72, 0.18, 0) if woman else (0.66, 0.02, 0.22, 0.10))[0],
                sleeve=r.choice((0.72, 0.8, 1.9, 1.9)), legs=r.choice(LEGS), scarf=r.random() < 0.42, beard=not woman and r.random() < 0.35)

def arms(i, cheer, r):
    """Directions for the upper and lower arms (left, right), and the hands that hold a scarf, if any."""
    j = lambda v: tuple(c + r.uniform(-0.09, 0.09) for c in v)
    m = lambda v: (-v[0], v[1], v[2])
    pair = lambda up, low: dict(upperarm_l=j(up), upperarm_r=j(m(up)), lowerarm_l=j(low), lowerarm_r=j(m(low)))
    if cheer:
        k = i % 6
        if k == 0: return pair((0.62, -0.05, 0.75), (0.12, -0.1, 1.0)), False
        if k == 1: return dict(pair((0.30, -0.1, -0.9), (-0.35, -0.7, 0.5)), upperarm_l=j((0.42, -0.1, 0.9)), lowerarm_l=j((0.0, -0.1, 1.0))), False
        if k == 2: return pair((0.72, -0.12, 0.62), (0.02, -0.12, 1.0)), True
        if k == 3: return pair((0.5, -0.3, 0.75), (-0.55, -0.15, 0.85)), False
        if k == 4: return pair((0.85, -0.1, 0.12), (0.02, -0.15, 1.0)), False
        return dict(pair((0.60, -0.1, 0.70), (0.05, -0.1, 1.0)), upperarm_r=j((-0.75, 0.05, -0.3)), lowerarm_r=j((0.1, -0.6, 0.8))), False
    k = r.randrange(6)
    if k == 0: return pair((0.24, 0.02, -1), (0.12, -0.22, -1)), False
    if k == 1: return pair((0.28, -0.05, -1), (-0.72, -0.62, -0.12)), False
    if k == 2: return pair((0.36, -0.25, -0.9), (-0.55, -0.62, 0.55)), False
    if k == 3: return pair((0.70, 0.25, -0.75), (-0.72, -0.4, -0.55)), False
    if k == 4: return dict(pair((0.22, 0.0, -1), (0.1, -0.25, -1)), upperarm_l=j((0.12, -0.75, -0.6)), lowerarm_l=j((-0.25, -0.35, 0.9))), 'phone'
    return pair((0.42, -0.25, -0.85), (-0.1, -0.75, 0.55)), True

class Pile:
    """Everybody's surfaces, gathered into one mesh with a colour and a mask per point."""
    def __init__(self): self.v, self.f, self.c, self.m, self.n = [], [], [], [], 0
    def add(self, v, faces, colour, mask):
        used, f = np.unique(faces, return_inverse=True)
        f = f.reshape(faces.shape)
        self.v.append(v[used]); self.f.append(f + self.n); self.n += len(used)
        full = lambda a: (np.asarray(a)[used] if np.ndim(a) == 2 else np.tile(a, (len(used), 1))).astype(float)
        self.c.append(full(colour)); self.m.append(full(mask))
    def build(self):
        v, f = np.concatenate(self.v), np.concatenate(self.f)
        me = bpy.data.meshes.new('Fans')
        me.vertices.add(len(v)); me.vertices.foreach_set('co', v.ravel())
        me.loops.add(f.size); me.loops.foreach_set('vertex_index', f.ravel())
        me.polygons.add(len(f)); me.polygons.foreach_set('loop_start', np.arange(0, f.size, 4)); me.polygons.foreach_set('loop_total', np.full(len(f), 4))
        me.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
        for name, a in (('Paint', self.c), ('Mask', self.m)):
            a = np.concatenate(a)
            me.color_attributes.new(name, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.concatenate([a, np.ones((len(a), 1))], 1).ravel())
        me.update(calc_edges=True)
        ob = bpy.data.objects.new('Fans', me); bpy.context.scene.collection.objects.link(ob)
        return ob

def grid(P):
    """Faces for a grid of points P[i, j]."""
    a, b = P.shape[:2]
    i, j = np.meshgrid(np.arange(a - 1), np.arange(b - 1), indexing='ij')
    k = (i * b + j).ravel()
    return P.reshape(-1, 3), np.stack([k, k + b, k + b + 1, k + 1], 1)

def tube(points, rx, ry, sides=8):
    """A flattened hose along a line of points."""
    P = np.array(points, float)
    out = []
    for k in range(len(P)):
        d = P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]; d /= np.linalg.norm(d)
        s = np.cross(d, (0, 0, 1.0) if abs(d[2]) < 0.9 else (0, -1.0, 0)); s /= np.linalg.norm(s); t = np.cross(s, d)
        out.append([P[k] + rx * math.cos(a) * s + ry * math.sin(a) * t for a in np.linspace(0, 2 * math.pi, sides + 1)])
    return grid(np.array(out))

def person(pile, i, cheer, at):
    p = look(i); r = p['r']
    mix = dict(p['mix'])
    if cheer: mix['mouth-open'] = r.uniform(0.5, 1.0); mix['mouth-corner-puller'] = 0.6
    v0 = base.shape(mix, p['height'])
    J = base.joints(v0); L = B.limbs(base, v0)
    skin, tights = base.faces['body'], base.faces['helper-tights']
    eye = np.concatenate([v0[np.unique(base.faces[f'helper-{s}-eye'])] for s in 'lr']).mean(0)
    # Clothes hang a little off the body, in its resting pose.
    n = B.normals(v0, tights)
    loose = v0 + n * 0.012
    loose = B.relax(loose, tights, 5) + n * 0.010
    arm, leg = L['arm'], L['leg']
    waist = J['pelvis'][0][2] + 0.02
    of = lambda ok: tights[ok[tights].all(1)]
    hem = waist - 0.09
    top = tights[(arm[tights] < p['sleeve']).all(1) & (v0[tights][..., 2] > hem).any(1)]
    bottom = of((arm < 0) & (v0[:, 2] < waist + 0.03) & (leg < 1.97))
    wear_top = loose + n * 0.006
    torso = arm < 0
    wear_top[torso, 2] = np.maximum(wear_top[torso, 2], hem)          # a straight hem
    # Hair: the scalp, lifted. Its edge runs from the forehead over the ears to the neck.
    h = v0 - (0, eye[1] + 0.085, 0)
    ahead = -h[:, 1] / np.maximum(np.hypot(h[:, 0], h[:, 1]), 1e-6)              # 1 facing forward, -1 behind
    edge = eye[2] + np.interp(ahead, (-1, -0.2, 0.35, 0.8, 1), (-0.095, -0.03, 0.028, 0.062, 0.066) if p['style'] != 'hat' else (-0.03, -0.005, 0.02, 0.035, 0.04))
    head = base.w[:, base.bones.index('head')] > 0.5
    scalp = np.clip((v0[:, 2] - edge) / 0.02, 0, 1) * head
    sn = B.normals(v0, skin)
    hair = v0 + sn * (scalp * (dict(hat=0.024, short=0.016, long=0.018, bald=0.0)[p['style']]))[:, None]
    cap = skin[(scalp[skin] > 0.02).all(1)]
    if len(cap): hair = B.relax(hair, cap, 6 if p['style'] == 'hat' else 2, keep=(scalp < 0.3).astype(float))
    aims, holds = arms(i, cheer, r)
    aims['thigh_l'], aims['thigh_r'] = (r.uniform(0.05, 0.12), 0, -1), (-r.uniform(0.05, 0.12), 0, -1)
    aims['calf_l'], aims['calf_r'] = (0.03, 0.03, -1), (-0.03, 0.03, -1)
    lean = B.turn((0, 1, 0), r.uniform(-4, 4)); nod = B.turn((1, 0, 0), r.uniform(-10, 4) - (9 if cheer else 0)) @ B.turn((0, 0, 1), r.uniform(-28, 28))
    turns = dict(spine_01=lean, spine_03=B.turn((0, 0, 1), r.uniform(-8, 8)), neck_01=nod)
    def put(v, faces, colour, mask):
        q, G = base.pose(v, aims, turns)
        pile.add(q + at, faces, colour, mask)
        return G
    tone = np.tile(p['skin'], (len(v0), 1))
    near_eye = np.minimum(*(np.linalg.norm((v0 - v0[np.unique(base.faces[f'helper-{s}-eye'])].mean(0)) * (0.8, 0.35, 1.25), axis=1) for s in 'lr'))
    tone = tone * (0.25 + 0.75 * np.clip((near_eye - 0.008) / 0.012, 0, 1))[:, None]
    mouth = v0[np.unique(base.faces['helper-upper-teeth'])].mean(0)
    lips = np.linalg.norm((v0 - mouth) * (0.8, 0.5, 1.8), axis=1)
    tone = tone * np.clip((lips - 0.006) / 0.016, 0.35, 1)[:, None]
    if p['beard']: tone = np.where(((v0[:, 2] < mouth[2] + 0.018) & (v0[:, 2] > mouth[2] - 0.075) & head & (v0[:, 1] < eye[1] + 0.075) & (lips > 0.016))[:, None], p['hair'] * 0.75 + p['skin'] * 0.12, tone)
    shoe = (leg > 1.97) & ~((arm >= 0))
    tone[shoe] = r.choice(((0.75, 0.75, 0.75), (0.03, 0.03, 0.04)))
    G = put(v0, skin, tone, NONE)
    put(wear_top, top, CLOTH, SHIRT)
    put(loose, bottom, p['legs'], NONE)
    if len(cap): put(hair, cap, CLOTH if p['style'] == 'hat' else p['hair'], SHIRT if p['style'] == 'hat' else NONE)
    if p['style'] == 'long':
        long = base.faces['helper-hair']
        reach = eye[2] - r.uniform(0.18, 0.34)
        side = (ahead < 0.45) | (v0[:, 2] > eye[2] + 0.075)              # the face stays free
        put(v0, long[(v0[long][..., 2] > reach).all(1) & side[long].all(1)], p['hair'], NONE)
    # Scarves: round the neck, or stretched between both hands.
    if holds == 'phone':
        R, m = G['hand_l']
        c = m + R @ (J['middle_01_l'][0] - J['hand_l'][0]) + at + (0, -0.06, 0.03)
        x, z = np.array((0.030, 0, 0.008)), np.array((-0.012, 0, 0.055))
        pile.add(np.array([c - x - z, c + x - z, c + x + z, c - x + z]), np.array([[0, 1, 2, 3]]), (0.9, 0.95, 1.0), PHONE)
    elif holds:
        tip = lambda s: G[f'hand_{s}'][1] + G[f'hand_{s}'][0] @ (J[f'middle_01_{s}'][0] - J[f'hand_{s}'][0]) + at
        a, b = tip('l'), tip('r')
        P = np.zeros((25, 5, 3))
        for q in range(25):
            t = (q / 24) * 1.16 - 0.08
            for w in range(5): P[q, w] = a + (b - a) * t + (0, -0.015 + 0.012 * math.sin(t * 19 + w), (w / 4 - 0.5) * 0.19 - 0.05 * math.sin(math.pi * min(1, max(0, t))))
        v, f = grid(P)
        stripe = np.tile(np.where((np.arange(25) // 3) % 2, 0.62, 0.40)[:, None, None], (1, 5, 3)).reshape(-1, 3)
        pile.add(v, f, stripe, SCARF)
    elif p['scarf']:
        c = (J['neck_01'][0] + J['neck_01'][1]) / 2 - (0, 0, 0.035)
        ring = [c + (0.083 * math.sin(a), -0.095 * math.cos(a), -0.02 * math.cos(a)) for a in np.linspace(0, 2 * math.pi, 17)]
        R, m = G['neck_01']
        move = lambda q: (np.asarray(q) - J['neck_01'][0]) @ R.T + m + at
        v, f = tube(ring, 0.040, 0.030); pile.add(move(v), f, CLOTH * 0.9, SCARF)
        front = J['spine_03'][0][1] - 0.155 - (0.03 if p['woman'] else 0)
        for s, long in ((0.045, 0.40), (-0.040, 0.32)):
            P = np.array([[(s + w, front - 0.02 * math.sin(3 * t) - 0.012 * (abs(w) < 0.03), c[2] - 0.03 - t * long) for w in (-0.045, -0.02, 0.02, 0.045)] for t in np.linspace(0, 1, 9)])
            v, f = grid(P); pile.add(move(v), f, np.tile(np.where(np.arange(9) >= 7, 0.35, 0.6)[:, None, None], (1, 4, 3)).reshape(-1, 3), SCARF)

def stage(px):
    """Camera, light and materials: one flat view of every card at once."""
    s = bpy.context.scene
    cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); s.collection.objects.link(cam); s.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(ACROSS * CARD_W, DOWN * CARD_H)
    # The card's bottom edge is the ground its fan stands on. Slightly from below, as from the pitch.
    cam.location = (ACROSS * CARD_W / 2, -40, DOWN * CARD_H / 2); cam.rotation_euler = (math.pi / 2, 0, 0)
    for turn, tilt, power, colour in ((-32, 52, 1.9, (1, 0.98, 0.95)), (40, 60, 1.0, (0.95, 0.97, 1.0))):
        l = bpy.data.lights.new('Sun', 'SUN'); l.energy, l.angle, l.color = power, math.radians(9), colour
        o = bpy.data.objects.new('Sun', l); s.collection.objects.link(o); o.rotation_euler = (math.radians(tilt), 0, math.radians(turn))
    w = bpy.data.worlds.new('World'); s.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.32, 0.38, 0.55, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.55
    import addon_utils
    addon_utils.enable('cycles')
    s.render.engine = 'CYCLES'; s.render.film_transparent = True; s.cycles.pixel_filter_type = 'BOX'
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = px, px, 100
    s.view_settings.view_transform = 'Standard'
    s.cycles.use_denoising = False; s.cycles.max_bounces = 2
    s.render.image_settings.color_mode = 'RGBA'; s.render.image_settings.color_depth = '16'

def shader(kind):
    m = bpy.data.materials.new(kind); m.use_nodes = True; t = m.node_tree; t.nodes.clear()
    c = t.nodes.new('ShaderNodeVertexColor'); c.layer_name = kind
    b = t.nodes.new('ShaderNodeBsdfDiffuse' if kind == 'Paint' else 'ShaderNodeEmission'); o = t.nodes.new('ShaderNodeOutputMaterial')
    t.links.new(c.outputs[0], b.inputs[0]); t.links.new(b.outputs[0], o.inputs[0])
    return m

if __name__ == '__main__':
    reset()
    pile = Pile()
    for i in range(FIRST, FIRST + COUNT):
        for cheer in (False, True):
            col, line = i % ACROSS, i // ACROSS + (DOWN // 2 if cheer else 0)
            person(pile, i, cheer, np.array(((col + 0.5) * CARD_W, 0, (DOWN - 1 - line) * CARD_H + 0.01)))
    ob = pile.build()
    print('ART fans:', len(ob.data.polygons), 'faces')
    px = int(os.environ.get('PX', 2048))
    stage(px)
    s = bpy.context.scene
    if len(args) > 3:                                  # a close look at one card
        k = int(args[3]); c = s.camera; c.data.ortho_scale = CARD_H * 1.05
        c.location.x = (k % ACROSS + 0.5) * CARD_W; c.location.z = (DOWN - 0.5 - k // ACROSS) * CARD_H
    for kind, samples in (('Paint', 12), ('Mask', 6)):             # 12 x 4 rays per texel: the picture is halved afterwards
        ob.data.materials.clear(); ob.data.materials.append(shader(kind))
        s.cycles.samples = samples
        s.view_settings.view_transform = 'Standard' if kind == 'Paint' else 'Raw'
        s.render.filepath = os.path.join(OUT, dict(Paint='colour', Mask='mask')[kind] + '.png')
        bpy.ops.render.render(write_still=True)
