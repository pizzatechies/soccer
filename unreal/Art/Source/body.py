"""
A human body in any shape and pose, from MakeHuman's CC0 base mesh (see mpfb/LICENSE.md). Plain numpy: works in and out
of Blender. Metres, in Blender's frame: the person faces -Y, their left is +X, up is +Z.
"""
import gzip, json, os
import numpy as np

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'mpfb')

class Base:
    def __init__(self):
        v, uv, group, self.faces, self.face_uv = [], [], None, {}, {}
        with open(os.path.join(DATA, 'base.obj')) as f:
            for l in f:
                k = l.split()
                if not k: continue
                if k[0] == 'v': v.append([float(x) for x in k[1:4]])
                elif k[0] == 'vt': uv.append([float(x) for x in k[1:3]])
                elif k[0] == 'g': group = k[1]
                elif k[0] == 'f':
                    c = [t.split('/') for t in k[1:]]
                    if len(c) == 3: c.append(c[2])
                    self.faces.setdefault(group, []).append([int(t[0]) - 1 for t in c])
                    self.face_uv.setdefault(group, []).append([int(t[1]) - 1 if len(t) > 1 and t[1] else 0 for t in c])
        self.faces = {g: np.array(f) for g, f in self.faces.items()}
        self.face_uv = {g: np.array(f) for g, f in self.face_uv.items()}
        self.uv = np.array(uv)
        self.v = self.frame(np.array(v))
        with open(os.path.join(DATA, 'rig.game_engine.json')) as f: rig = json.load(f)
        self.bones = []                                         # parents before children
        while len(self.bones) < len(rig):
            self.bones += [b for b in rig if b not in self.bones and (rig[b]['parent'] in self.bones or not rig[b]['parent'])]
        self.parent = {b: rig[b]['parent'] for b in rig}
        self.roll = {b: rig[b]['roll'] for b in rig}
        spot = lambda s: s['vertex_indices'] if s['strategy'] == 'MEAN' else np.unique(self.faces[s['cube_name']])
        self.ends = {b: (np.array(spot(rig[b]['head'])), np.array(spot(rig[b]['tail']))) for b in rig}
        with open(os.path.join(DATA, 'weights.game_engine.json')) as f: w = json.load(f)['weights']
        self.w = np.zeros((len(self.v), len(self.bones)), np.float32)
        for i, b in enumerate(self.bones):
            for j, x in w.get(b, []): self.w[j, i] = x
        self.w /= np.maximum(self.w.sum(1, keepdims=True), 1e-6)
        self.cache = {}

    @staticmethod
    def frame(p): return np.stack([p[:, 0], -p[:, 2], p[:, 1]], 1) / 10

    def target(self, name):
        if name not in self.cache:
            d = np.zeros((len(self.v), 3))
            with gzip.open(os.path.join(DATA, 'targets', name + '.target.gz'), 'rt') as f:
                for l in f:
                    k = l.split()
                    if len(k) == 4 and k[0].isdigit(): d[int(k[0])] = [float(x) for x in k[1:]]
            self.cache[name] = self.frame(d)
        return self.cache[name]

    def shape(self, mix, height=None):
        """The body with a mix of targets {name: share}, standing on the ground, scaled to a height."""
        v = self.v + sum(self.target(n) * k for n, k in mix.items())
        skin = v[:13380]
        if height: v = v * (height / (skin[:, 2].max() - skin[:, 2].min()))
        return v - (0, 0, v[:13380, 2].min())

    def joints(self, v): return {b: (v[h].mean(0), v[t].mean(0)) for b, (h, t) in self.ends.items()}

    def pose(self, v, aims=None, turns=None):
        """
        Bends the body. aims: {bone: direction its length should point in, in the world}. turns: {bone: 3x3 rotation on
        top of its parent's}. Returns the points and each bone's (rotation, position of its start).
        """
        J, G = self.joints(v), {}
        aims, turns = aims or {}, turns or {}
        for b in self.bones:
            head, tail = J[b]
            p = self.parent[b]
            R0, move = (G[p][0], G[p][0] @ (head - J[p][0]) + G[p][1]) if p else (np.eye(3), head)
            R = R0
            if b in turns: R = turns[b] @ R
            if b in aims: R = swing(R @ (tail - head), np.array(aims[b], float)) @ R
            G[b] = (R, move)
        out = np.zeros_like(v)
        for i, b in enumerate(self.bones):
            w = self.w[:, i:i + 1]
            hit = w[:, 0] > 0
            R, at = G[b]
            out[hit] += w[hit] * ((v[hit] - J[b][0]) @ R.T + at)
        return out, G

def turn(axis, degrees):
    a = np.radians(degrees); c, s = np.cos(a), np.sin(a)
    x, y, z = np.array(axis, float) / np.linalg.norm(axis)
    return np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s],
                     [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s],
                     [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])
def swing(a, b):
    """The shortest rotation from direction a to direction b."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    axis = np.cross(a, b); s = np.linalg.norm(axis)
    if s < 1e-8: return np.eye(3)
    return turn(axis, np.degrees(np.arctan2(s, a @ b)))

def normals(v, faces):
    n = np.zeros_like(v)
    f = np.cross(v[faces[:, 2]] - v[faces[:, 0]], v[faces[:, 3]] - v[faces[:, 1]])
    for k in range(4): np.add.at(n, faces[:, k], f)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

def relax(v, faces, times, keep=None):
    """Evens out a surface: each point moves to the middle of its neighbours. keep: 0..1, how firmly a point stays."""
    v = v.copy(); used = np.unique(faces)
    a = np.concatenate([faces[:, k] for k in range(4)]); b = np.concatenate([faces[:, (k + 1) % 4] for k in range(4)])
    i, j = np.concatenate([a, b]), np.concatenate([b, a])
    count = np.bincount(i, minlength=len(v))[:, None]
    for _ in range(times):
        s = np.zeros_like(v); np.add.at(s, i, v[j])
        m = s[used] / np.maximum(count[used], 1)
        k = 0.5 if keep is None else 0.5 * (1 - keep[used, None])
        v[used] += (m - v[used]) * k
    return v

def limbs(base, v):
    """How far along the arm (0 shoulder, 1 elbow, 2 wrist) and leg (0 hip, 1 knee, 2 ankle) each point is; -1 if on neither."""
    J = base.joints(v)
    main = np.array(base.bones)[base.w.argmax(1)]
    out = {}
    for name, (upper, lower, end) in dict(arm=('upperarm', 'lowerarm', ('hand', 'index', 'middle', 'ring', 'pinky', 'thumb')), leg=('thigh', 'calf', ('foot', 'ball'))).items():
        t = np.full(len(v), -1.0)
        for s in 'lr':
            for bone, start in ((f'{upper}_{s}', 0), (f'{lower}_{s}', 1)):
                h, e = J[bone]; d = e - h
                hit = main == bone
                t[hit] = start + np.clip((v[hit] - h) @ d / (d @ d), 0, 1)
            hit = np.array([m.endswith('_' + s) and m.startswith(end) for m in main])
            t[hit] = 2.05
        out[name] = t
    return out
