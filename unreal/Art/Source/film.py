"""
Renders the demo video's shots, frame by frame, from the exported meshes: film_post.py cleans the frames up as they arrive.

  blender -b --factory-startup --python film.py -- <shot> <folder> [width height samples] [first last]

The ball flies exactly as the game's rules say (film.json, from tools/film.ts). People move between the hand-made poses below;
in Unreal real animations take their place.
"""
import addon_utils, json, math, os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from preview_player import *

FPS = 24
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'film.json'), encoding='utf8') as f: KICK = json.load(f)
PATH = np.array(KICK['path'])                                                      # x, height, z of the ball; the keeper's x, lift, roll, dive
BALL = lambda t: tuple(np.array([np.interp(t * 240, range(len(PATH)), PATH[:, i]) for i in (2, 0, 1)]))        # in Unreal's frame
NET_AT = next(e['time'] for e in KICK['events'] if e['kind'] == 'netHit')

# ---------------------------------------------------------------- movement
def smooth(times, values):
    """A curve through keys that eases at every turn and never overshoots."""
    x, y = np.asarray(times, float), np.asarray(values, float).reshape(len(times), -1); h = np.diff(x)[:, None]; d = np.diff(y, axis=0) / h; m = np.zeros_like(y)
    if len(x) > 2:
        a, b = d[:-1], d[1:]; same = a * b > 0; w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]
        m[1:-1] = np.where(same, (w1 + w2) / np.where(same, w1 / np.where(same, a, 1) + w2 / np.where(same, b, 1), 1), 0)
    def at(t):
        t = min(max(t, x[0]), x[-1]); i = min(max(int(np.searchsorted(x, t)) - 1, 0), len(x) - 2); s = (t - x[i]) / h[i, 0]; k = h[i, 0]
        return (1 + 2 * s) * (1 - s) ** 2 * y[i] + s * (1 - s) ** 2 * k * m[i] + s * s * (3 - 2 * s) * y[i + 1] + s * s * (s - 1) * k * m[i + 1]
    return at

def mirrored(p):
    other = lambda b: b[:-1] + 'lr'[b[-1] == 'l'] if b[-2:] in ('_l', '_r') else b
    return dict(aims={other(b): (-v[0], v[1], v[2]) for b, v in p['aims'].items()}, turns={other(b): ((a[0], -a[1], -a[2]), k) for b, (a, k) in p['turns'].items()}, hips=(-p['hips'][0], *p['hips'][1:]))
RUN = {
    'run_1': dict(aims=dict(upperarm_l=(.30, -.60, -.85), lowerarm_l=(-.25, -.95, .15), hand_l=(-.2, -1, .2), upperarm_r=(-.40, .75, -.75), lowerarm_r=(-.05, -.35, -1), hand_r=(0, -.5, -1),
                            thigh_r=(-.05, -.62, -1), calf_r=(-.02, .10, -1), foot_r=(-.02, -1, -.18), thigh_l=(.06, .42, -1), calf_l=(.03, 1.0, -.75), foot_l=(.02, .1, -1)),
                  turns={'spine_01': ((1, 0, 0), 11), 'spine_02': ((0, 0, 1), -9), 'head': ((1, 0, .5), -8)}, hips=(0, 0, 0)),
    'run_2': dict(aims=dict(upperarm_l=(.36, .10, -1), lowerarm_l=(.05, -1, -.25), hand_l=(0, -1, -.1), upperarm_r=(-.36, .15, -1), lowerarm_r=(-.05, -1, -.35), hand_r=(0, -1, -.2),
                            thigh_r=(-.03, .02, -1), calf_r=(-.01, .28, -1), thigh_l=(.05, -.25, -1), calf_l=(.02, 1.0, -.22), foot_l=(.02, .6, -1)),
                  turns={'spine_01': ((1, 0, 0), 12), 'head': ((1, 0, 0), -9)}, hips=(0, 0, 0)),
}
RUN['run_3'], RUN['run_4'] = mirrored(RUN['run_1']), mirrored(RUN['run_2'])
POSES.update(RUN)
POSES.update({
    # The kick itself: 'strike' has the leg drawn back, 'hit' meets the ball, 'through' follows it.
    'hit': dict(aims=dict(clavicle_l=(1, .05, .15), upperarm_l=(1, .10, -.25), lowerarm_l=(.80, -.45, -.35), upperarm_r=(-.55, .55, -.80), lowerarm_r=(-.35, -.20, -1),
                          thigh_l=(.10, -.10, -1), calf_l=(.10, .22, -1), thigh_r=(-.10, -.42, -1), calf_r=(.10, -.10, -1), foot_r=(.05, -.75, -.75)),
                turns={'pelvis': ((.1, .3, 1), 6), 'spine_01': ((1, 0, 0), 14), 'spine_02': ((.4, 0, 1), 8), 'head': ((1, 0, 0), 12)}, hips=(0, 0, 0)),
    'through': dict(aims=dict(upperarm_l=(.85, -.45, -.45), lowerarm_l=(.15, -1, -.15), upperarm_r=(-.55, .85, -.55), lowerarm_r=(-.5, .35, -.9),
                              thigh_l=(.06, .06, -1), calf_l=(.05, .16, -1), foot_l=(.02, -.45, -1), thigh_r=(.12, -1.0, -.42), calf_r=(.22, -1.0, -.28), foot_r=(.1, -.8, .35)),
                    turns={'pelvis': ((0, 0, 1), 16), 'spine_01': ((1, 0, 0), 6), 'spine_02': ((0, 0, 1), 10), 'head': ((0, 0, 1), -14)}, hips=(0, 0, 0)),
    'watch': dict(aims=dict(upperarm_l=(.50, .10, -1), lowerarm_l=(.20, -.55, -1), upperarm_r=(-.45, .20, -1), lowerarm_r=(-.15, -.45, -1), thigh_l=(.12, .20, -1), calf_l=(.08, .42, -1), thigh_r=(-.10, -.30, -1), calf_r=(-.05, .10, -1)),
                  turns={'spine_01': ((1, 0, 0), 5), 'head': ((1, 0, 0), -10)}, hips=(0, 0, 0)),
    'crouch': dict(aims=dict(upperarm_l=(.40, -.10, -1), lowerarm_l=(-.60, -.60, -.72), hand_l=(-.75, -.25, -.75), upperarm_r=(-.40, -.10, -1), lowerarm_r=(.60, -.68, -.66), hand_r=(.75, -.25, -.75),
                             thigh_l=(.08, -.45, -1), calf_l=(.03, .40, -1), thigh_r=(-.08, -.45, -1), calf_r=(-.03, .40, -1)), turns={'spine_01': ((1, 0, 0), 16), 'head': ((1, 0, 0), -14)}, hips=(0, 0, 0)),
    'leap': dict(aims=dict(upperarm_l=(.36, -.20, -1), lowerarm_l=(-.62, -.62, -.72), hand_l=(-.75, -.25, -.75), upperarm_r=(-.36, -.20, -1), lowerarm_r=(.62, -.70, -.66), hand_r=(.75, -.25, -.75),
                           thigh_l=(.06, .04, -1), calf_l=(.03, .30, -1), foot_l=(.02, -.35, -1), thigh_r=(-.06, -.02, -1), calf_r=(-.03, .22, -1), foot_r=(-.02, -.35, -1)), turns={'spine_02': ((1, 0, 0), -4), 'head': ((1, 0, 0), -8)}, hips=(0, 0, 0)),
    'push': dict(aims=dict(upperarm_l=(.85, -.30, -.30), lowerarm_l=(.60, -.55, .60), upperarm_r=(-.55, -.45, -.70), lowerarm_r=(-.10, -.85, .30), thigh_l=(.75, -.30, -1), calf_l=(.10, .30, -1), thigh_r=(-.55, -.25, -1), calf_r=(-.75, .35, -1)),
                 turns={'spine_01': ((1, 0, 0), 8), 'spine_02': ((0, 1, 0), 10), 'head': ((1, 0, 0), -8)}, hips=(0, 0, 0)),
})
def wings(p, lift):
    """Running with both arms out wide, as after a goal."""
    q = dict(aims=dict(p['aims']), turns=dict(p['turns']), hips=p['hips']); q['turns']['spine_01'] = ((1, 0, 0), -3); q['turns']['spine_02'] = ((1, 0, 0), -8); q['turns']['head'] = ((1, 0, 0), -4)
    q['aims'].update(clavicle_l=(1, .05, .45), clavicle_r=(-1, .05, .45), upperarm_l=(1, -.12, lift + .10), upperarm_r=(-1, .05, lift - .10), lowerarm_l=(.42, -.45, 1), lowerarm_r=(-.55, -.30, 1), hand_l=(.35, -.1, 1), hand_r=(-.50, -.05, 1)); return q
for i in range(1, 5): POSES[f'joy_{i}'] = wings(POSES[f'run_{i}'], (.42, .56, .42, .30)[i - 1])
def fists(p):
    q = dict(aims=dict(p['aims']), turns=dict(p['turns']), hips=p['hips'])
    q['aims'].update(clavicle_r=(-.8, 0, .6), upperarm_r=(-1, -.40, .45), lowerarm_r=(.05, -.40, 1), hand_r=(.05, -.1, 1)); q['turns'].update(curl('r', 70)); return q
for i in range(1, 5): POSES[f'fist_{i}'] = fists(POSES[f'run_{i}'])

class Actor:
    """A player who moves between poses. keys: (time, pose, x, y, height above the ground, way they face, lean), in Unreal's frame;
    the way they face is in degrees from +X toward +Y."""
    def __init__(self, face, club, number, keys, **look):
        self.rigs = dressed(face, club, number, **look); self.baked = []; names = [k[1] for k in keys]; poses = {}
        for rig, parts in self.rigs:
            got = {}
            for name in dict.fromkeys(names):
                for b in rig.pose.bones: b.matrix_basis.identity()
                bend(rig, **POSES[name]); bpy.context.view_layer.update()
                got[name] = np.array([[*b.matrix_basis.to_quaternion(), *b.location] for b in rig.pose.bones])
                if name not in poses:                                              # how far the lowest stud is below the skeleton's origin, and the right boot
                    g = bpy.context.evaluated_depsgraph_get(); foot = (rig.pose.bones['foot_r'].matrix.to_translation() + rig.pose.bones['ball_r'].matrix.to_translation()) / 2
                    poses[name] = (min((o.matrix_world @ v.co).z for o in parts for v in o.evaluated_get(g).data.vertices), tuple(foot))
            rows = [got[n].copy() for n in names]
            for a, b in zip(rows, rows[1:]): b[:, :4] *= np.where((a[:, :4] * b[:, :4]).sum(1) < 0, -1, 1)[:, None]
            self.baked.append(smooth([k[0] for k in keys], [r.ravel() for r in rows]))
            for b in rig.pose.bones: b.rotation_mode = 'QUATERNION'
        self.poses = poses; self.low = smooth([k[0] for k in keys], [poses[n][0] for n in names]); self.way = smooth([k[0] for k in keys], [k[2:] for k in keys])
    def pose(self, t, sway=0.0, root=None, face=None):
        x, y, z, yaw, lean = self.way(t) if root is None else root
        for (rig, parts), baked in zip(self.rigs, self.baked):
            rows = baked(t).reshape(-1, 7)
            for b, r in zip(rig.pose.bones, rows):
                q = mathutils.Quaternion(r[:4]).normalized()
                if sway and b.name in ('spine_02', 'head', 'spine_01'): q = q @ mathutils.Euler((sway * .012 * math.sin(t * 1.9 + len(b.name)), sway * .010 * math.sin(t * 1.1 + 2 * len(b.name)), sway * .012 * math.sin(t * .8))).to_quaternion()
                b.rotation_quaternion = q; b.location = r[4:]
            rig.rotation_mode = 'XYZ'; rig.location = ue(x, y, z - float(self.low(t)[0])); rig.rotation_euler = (0, math.radians(lean), math.radians(90 - yaw))
            if face:
                for o in parts: morph(o, face)

def cycle(names, start, step, count):
    return [(start + i * step, names[i % len(names)]) for i in range(count)]

# ---------------------------------------------------------------- the ball, the net and the crowd
class Ball:
    def __init__(self): self.o = place('SM_Ball', BALL(0)); self.line = None
    def pose(self, t, glow=0.0):
        self.o.location = ue(*BALL(max(t, 0))); a = max(t, 0) * 24; self.o.rotation_euler = (.4 + a * .35, .9, .3 - a)
        if self.line: bpy.data.objects.remove(self.line); self.line = None
        if glow and t > .02:
            points = [BALL(s) for s in np.linspace(max(0, t - glow), max(.004, t - .014), 26)]; trail(points, .024); self.line = bpy.data.objects['trail']; self.line.name = 'line'

class Net:
    """The goal net gives where the ball hits it, and swings back."""
    def __init__(self):
        o = bpy.data.objects['SM_GoalNet']; self.me = o.data = o.data.copy(); n = len(self.me.vertices); v = np.zeros(n * 3); self.me.vertices.foreach_get('co', v); self.v = v.reshape(-1, 3)
        hit = np.array(ue(*BALL(NET_AT))); go = np.array(ue(*(np.array(BALL(NET_AT)) - np.array(BALL(NET_AT - .02))))); go /= np.linalg.norm(go)
        far = np.linalg.norm(self.v - hit, axis=1); held = np.clip((self.v[:, 0] - .08) / .5, 0, 1) * np.clip(self.v[:, 2] / .4, 0, 1)
        self.push = (np.exp(-(far / .55) ** 2) * held)[:, None] * go; self.wave = (np.exp(-(far / 1.3) ** 2) * held)[:, None] * go
    def pose(self, t):
        s = t - NET_AT; k = 0 if s < 0 else min(s / .07, 1) * math.exp(-3.2 * max(0, s - .07)) * (.45 + .55 * math.cos(max(0, s - .07) * 9)); w = 0 if s < 0 else math.exp(-3 * s) * math.sin(s * 22)
        self.me.vertices.foreach_set('co', (self.v + self.push * .46 * k + self.wave * .05 * w).ravel()); self.me.update()

class Fans:
    """The crowd: everyone sways a little, and after a goal nearly all of them jump with their arms up."""
    def __init__(self):
        self.parts = []
        for i in range(12):
            me = bpy.data.objects[f'SM_Crowd_{i + 1:02d}'].data; n = len(me.vertices); v = np.zeros(n * 3); me.vertices.foreach_get('co', v); c = me.color_attributes[0]; col = np.zeros(len(c.data) * 4); c.data.foreach_get('color', col); col = col.reshape(-1, 4)[:, 2]
            if c.domain == 'CORNER':
                at = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', at); b = np.zeros(n); b[at] = col; col = b
            self.parts.append((me, v.reshape(-1, 3), np.modf(col * 91.7)[0] * 2 * math.pi))
        t = bpy.data.materials['M_Crowd'].node_tree.nodes; self.wave, self.cheer = t['wave'], t['cheer']
    def pose(self, t, joy=0.0):
        for me, v, phase in self.parts:
            out = v.copy(); out[:, 2] += (.02 + .26 * joy) * np.maximum(0, np.sin(t * (2.2 + 11 * joy) + phase)); out[:, :2] += (.03 * np.sin(t * 1.7 + phase * 3))[:, None]
            me.vertices.foreach_set('co', out.ravel()); me.update()
        self.wave.inputs[1].default_value = t * (.05 + .35 * joy); self.cheer.inputs[1].default_value = .80 - .62 * joy

# ---------------------------------------------------------------- the people of the kick
START = np.array(BALL(0)); AIM = np.array(BALL(1.2)) - START; SHOT_WAY = math.degrees(math.atan2(AIM[1], AIM[0]))
def taker(lod=''):
    """Four steps in from the left, then the strike at time 0."""
    names = ['stand', 'run_1', 'run_2', 'run_3', 'run_4', 'strike', 'hit', 'through', 'watch']; times = [-1.45, -1.02, -.86, -.68, -.52, -.16, 0, .20, .62]
    me = Actor('07', 'HBC', 10, [(t, n, 0, 0, 0, 0, 0) for t, n in zip(times, names)], lod=lod)
    foot = np.array(me.poses['hit'][1]); yaw = SHOT_WAY + 10; r = math.radians(90 - yaw)                       # stand so that the boot meets the ball
    off = np.array((foot[0] * math.cos(r) - foot[1] * math.sin(r), -(foot[0] * math.sin(r) + foot[1] * math.cos(r)))); spot = START[:2] - off - .10 * np.array((math.cos(math.radians(SHOT_WAY)), math.sin(math.radians(SHOT_WAY))))
    way = math.radians(SHOT_WAY + 34); back = lambda d: spot - d * np.array((math.cos(way), math.sin(way))); on = lambda d: spot + d * np.array((math.cos(math.radians(SHOT_WAY)), math.sin(math.radians(SHOT_WAY))))
    where = [back(3.0), back(2.55), back(2.1), back(1.5), back(1.0), back(.14), spot, on(.22), on(.75)]; face = [yaw + 26, yaw + 26, yaw + 25, yaw + 24, yaw + 22, yaw + 8, yaw, yaw - 6, yaw - 6]; up = [0, 0, .05, 0, .05, 0, 0, .02, 0]
    me.way = smooth(times, [(*w, u, f, 0) for w, u, f in zip(where, up, face)]); return me
def wall(lod='_LOD1'):
    men = []
    for i, ((y, x), (f, k)) in enumerate(zip(KICK['wall'], (('01', 5), ('02', 4), ('04', 6), ('03', 8)))):
        yaw = math.degrees(math.atan2(START[1] - y, START[0] - x)); d = .02 * i
        men.append(Actor(f, 'RED', k, [(-1.5, 'guard', x, y, 0, yaw, 0), (-.05, 'guard', x, y, 0, yaw, 0), (.12 + d, 'crouch', x, y, 0, yaw, 0), (.24 + d, 'leap', x, y, .14, yaw, 0), (.42 + d, 'leap', x, y, .40, yaw, 0), (.62 + d, 'leap', x, y, .12, yaw, 0), (.72 + d, 'crouch', x, y, 0, yaw, 0), (1.0 + d, 'guard', x, y, 0, yaw, 0)], lod=lod, boots=('#F4F6F0', '#E8483B')))
    return men
class Keeper(Actor):
    """Waits, pushes off and flies to where the game's keeper reaches; he takes off later than in the rules, so that he meets the ball."""
    def __init__(self, lod='_LOD1'):
        super().__init__('05', 'RED', 1, [(-1.5, 'ready', 0, 0, 0, 0, 0), (.42, 'ready', 0, 0, 0, 0, 0), (.70, 'push', 0, 0, 0, 0, 0), (1.02, 'dive', 0, 0, 0, 0, 0), (1.9, 'dive', 0, 0, 0, 0, 0)], keeper=True, lod=lod)
        reach = PATH[int(1.0 * 240)]; self.y = smooth((-1.5, .42, .70, 1.05, 1.25, 1.62, 1.9), [PATH[0][3], PATH[0][3], PATH[0][3] + .35, reach[3] - .12, reach[3] + .14, reach[3] + .42, reach[3] + .50])
        self.hip = smooth((.70, 1.04, 1.24, 1.42, 1.60, 1.9), [.88, 1 + reach[4] - .06, 1 + reach[4] - .10, 1.05, .30, .26]); self.roll = smooth((-1.5, .55, .70, 1.04, 1.30, 1.60, 1.9), [0, 0, 12, math.degrees(reach[5]), 72, 88, 90])
    def pose(self, t, **k):
        y, roll = float(self.y(t)[0]), float(self.roll(t)[0]); r = math.radians(roll); fly = min(max((t - .70) / .14, 0), 1); low = float(self.low(t)[0]); hip = float(self.hip(t)[0])
        super().pose(t, root=(-.55, y - .95 * math.sin(r) * fly, (hip - .95 * math.cos(r) + low) * fly, 180, roll), **k)

# ---------------------------------------------------------------- shots: a length in seconds and a function that sets the scene and returns one that sets each frame
NIGHT = ((.95, .55, .16, .10, .50, .70, .10, .06), .034)
def world(grass=(), night=NIGHT):
    ground(); goals(); stadium(); crowd(); lights(*night)
    for g in grass: near_grass(*g)
    for o in scene.objects:                                                        # with so few samples, green light from the grass makes blotches on faces
        if o.type == 'MESH' and any(m and m.name.startswith(('M_Grass', 'M_Pitch')) for m in o.data.materials): o.visible_diffuse = False
def view(at, look, fov, focus=None, fstop=4.0):
    """Keys (time, x, y, z) for the camera and what it looks at, with a little hand movement."""
    a, b = smooth([k[0] for k in at], [k[1:] for k in at]), smooth([k[0] for k in look], [k[1:] for k in look]); cam = camera((0, 0, 1), (1, 0, 1), 50); ob = scene.camera; cam.dof.use_dof = focus is not None; cam.dof.aperture_fstop = fstop
    wide = smooth([k[0] for k in fov], [k[1] for k in fov]) if isinstance(fov, list) else (lambda t: [fov])
    def set(t, shake=1.0, follow=None):
        p = np.array(ue(*a(t))); q = np.array(ue(*(b(t) if follow is None else follow))); s = np.array([math.sin(t * 2.3), math.sin(t * 1.7 + 1), math.sin(t * 2.9 + 2)]) * .006 * shake; p = p + s
        ob.location = p; ob.rotation_euler = V3(q - p + s * 2).to_track_quat('-Z', 'Y').to_euler(); cam.angle = math.radians(float(wide(t)[0]))
        if focus is not None: cam.dof.focus_distance = focus(t) if callable(focus) else focus
    return set

def film_bowl():
    """Down from the roof of the stand, over the crowd, toward the goal."""
    men = [taker('_LOD2'), *wall('_LOD2'), Keeper('_LOD2')]; world(); fans = Fans(); ball = Ball()
    see = view([(0, -66, -40, 25), (3.2, -44, -24, 12.5)], [(0, -22, 2, 1), (3.2, -11, 0, 2)], [(0, 70), (3.2, 58)])
    def frame(t):
        for m in men: m.pose(-1.45)
        ball.pose(0); fans.pose(t, .10); see(t)
    return frame
EYES = ((.20, .95, .10, .10, .9, .25, .10, .06), .03)
def film_eyes():
    """The kicker's face, breathing, eyes on the goal."""
    me = taker(); world(((-28, -22, -9, -2, 1),), EYES); fans = Fans(); x, y = me.way(-1.45)[:2]; w = math.radians(me.way(-1.45)[3]); c, s = math.cos(w), math.sin(w); at = lambda f, r, z: (x + f * c - r * s, y + f * s + r * c, z)
    see = view([(0, *at(1.12, .48, 1.66)), (2, *at(.98, .36, 1.67))], [(0, *at(0, -.02, 1.675)), (2, *at(0, -.01, 1.68))], 30, lambda t: 1.04 - .07 * t, 4.5)
    def frame(t):
        blink = max(0, 1 - abs(t - .62) / .09); me.pose(-1.45, sway=1.6, face=dict(Blink=blink, Brow_Up=0, Talk_Open=.04 + .03 * math.sin(t * 2.4)))
        for rig, _ in me.rigs: rig.location.z += .006 * math.sin(t * 2.4)
        fans.pose(t, .15); see(t, 1.4)
    return frame
def film_kick():
    """The concept's view: low behind the ball. The run-up, the strike, and the ball over the wall into the corner."""
    me, k = taker(), Keeper(); men = wall(); world(((-28, -20, -11, 1, 0), (-20, -11, -12, 6, 1))); fans = Fans(); ball = Ball(); net = Net()
    see = view([(0, -27.2, -3.75, .50), (2.75, -26.6, -3.45, .66)], [(0, -6, -3.4, 2.7), (1.0, -4, -2.6, 3.3), (2.75, 0, .5, 3.0)], [(0, 62), (1.0, 60), (2.75, 46)], lambda t: 4.2 + 10 * max(0, min(1, t - 1.0)), 5.6)
    def frame(t):
        s = t - .82; me.pose(s); k.pose(s)
        for m in men: m.pose(s)
        ball.pose(s, .34); net.pose(s); fans.pose(t, .18 + .82 * max(0, min(1, (s - 1.35) / .25))); see(t + .2)
    return frame
def film_wall():
    """Slow motion: the wall jumps and the ball whips over it."""
    k = Keeper(); men = wall(''); world(((-21, -9, -10, 0, 1),)); fans = Fans(); ball = Ball()
    see = view([(0, -18.6, -6.3, 1.02), (2.4, -17.9, -6.0, 1.05)], [(0, -13.4, -3.5, 1.72), (2.4, -13.0, -2.9, 1.95)], 47, 5.4, 4.0)
    def frame(t):
        s = .20 + t * .22
        for i, m in enumerate(men): m.pose(s, face=dict(Blink=max(0, 1 - abs(s - .40 - .015 * i) / .07), Brow_Up=.4, Talk_Open=.18))
        k.pose(s); ball.pose(s, .10); fans.pose(t, .15); see(t)
    return frame
def film_dive():
    """Slow motion: the keeper at full stretch, the ball past the glove and into the net."""
    k = Keeper(''); world(((-6, 2, -4, 6, 1),)); fans = Fans(); ball = Ball(); net = Net()
    see = view([(0, -6.9, -1.5, 1.05), (2.4, -6.2, -.8, 1.0)], [(0, -.3, .7, 1.40), (1.3, 0, 1.95, 1.68), (2.4, .2, 2.35, 1.20)], [(0, 50), (2.4, 48)], 6.4, 4.0)
    def frame(t):
        s = .62 + t * .40; k.pose(s, face=dict(Talk_Open=.35, Brow_Up=.5)); ball.pose(s); net.pose(s); fans.pose(t, .2 + .8 * max(0, min(1, (t - 1.65) / .4))); see(t)
    return frame
def film_joy():
    """The scorer runs at the camera with his arms out, two team-mates behind, the whole stand jumping."""
    def runner(face, number, names, x, y, pace, late, lod, yaw):
        keys = [(-.4 + late + i * .165, n) for i, n in enumerate((names * 8)[:26])]; c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        return Actor(face, 'HBC', number, [(t, n, x + c * pace * t, y + s * pace * t, .06 * (i % 2), yaw, 0) for i, (t, n) in enumerate(keys)], lod=lod)
    a = runner('07', 10, [f'joy_{i}' for i in (1, 2, 3, 4)], -9.0, .8, 3.3, 0, '', 172); b = runner('08', 8, [f'fist_{i}' for i in (1, 2, 3, 4)], -6.6, 2.7, 3.5, -.07, '_LOD1', 178); d = runner('02', 7, [f'joy_{i}' for i in (3, 4, 1, 2)], -6.0, -1.2, 3.45, .05, '_LOD1', 170)
    world(((-24, -8, -4, 6, 1),)); fans = Fans()
    see = view([(0, -13.3, 1.75, 1.42), (3.0, -20.2, 2.75, 1.36)], [(0, -8, .95, 1.50), (3.0, -16.2, 1.75, 1.56)], [(0, 36), (3.0, 40)], 3.6, 3.2)
    def frame(t):
        s = t * .72; shout = .55 + .35 * math.sin(t * 5.2)
        a.pose(s, face=dict(Talk_Open=shout, Talk_Smile=.75, Brow_Up=.5)); b.pose(s, face=dict(Talk_Open=.6, Talk_Smile=.6, Brow_Up=.4)); d.pose(s, face=dict(Talk_Open=.45 + .3 * math.sin(t * 6), Talk_Smile=.8, Brow_Up=.5)); fans.pose(t, 1); see(t, 2.2)
    return frame

def plain_skin():
    """No light under the skin: with so few samples it makes red blotches that crawl over the faces from frame to frame."""
    for m in bpy.data.materials:
        for n in m.node_tree.nodes if m.node_tree else ():
            if n.type == 'BSDF_PRINCIPLED':
                i = n.inputs['Subsurface Weight']; i.default_value = 0
                for l in list(i.links): m.node_tree.links.remove(l)
LENGTH = dict(bowl=2.8, eyes=1.8, kick=2.5, wall=2.0, dive=2.4, joy=3.0)
def draw(path):
    """Cheaper than preview.render(): one bounce of light less, and the light that bounces is kept calm so that few samples are enough."""
    c = scene.cycles; scene.render.engine = 'CYCLES'; c.samples, c.use_adaptive_sampling, c.use_light_tree, c.use_denoising = SAMPLES, False, False, False
    c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.transparent_max_bounces, c.sample_clamp_indirect = 2, 1, 1, 24, 1.0
    r = scene.render; r.resolution_x, r.resolution_y, r.resolution_percentage, r.use_persistent_data = W, H, 100, True
    scene.view_layers[0].cycles.denoising_store_passes = True; r.image_settings.file_format, r.image_settings.color_depth, r.filepath = 'OPEN_EXR_MULTILAYER', '16', path
    bpy.ops.render.render(write_still=True)
if __name__ == '__main__':
    first, last = (int(a) for a in (args[5:7] or (0, round(LENGTH[SHOT] * FPS) - 1))); step = int(args[7]) if len(args) > 7 else 1; os.makedirs(OUT, exist_ok=True)
    frame = globals()['film_' + SHOT](); addon_utils.enable('cycles')
    plain_skin()
    for i in range(first, last + 1, step):
        name = os.path.join(OUT, f'{SHOT}_{i:04d}')
        if os.path.exists(name + '.png'): continue                                 # done before: film_post.py leaves only the picture
        t0 = time.time(); frame(i / FPS); draw(name + '.part.exr'); os.replace(name + '.part.exr', name + '.exr'); print('ART frame', i, round(time.time() - t0, 1), 's', flush=True)
