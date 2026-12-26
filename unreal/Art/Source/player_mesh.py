"""
A player's kit and limbs, before the cloth is dropped and the pieces are thinned out: cut from the body's own tight
layer. Plain numpy, shared by player.py (the meshes) and tex_kit.py (the textures). Blender's frame, metres.
"""
import math
import numpy as np
import body as B
from head_mesh import SOLE, base, shared

# Where each piece lies in the kit's textures: u from, u to, v from, v to.
ISLAND = dict(torso=(0.01, 0.64, 0.45, 0.99), sleeve_l=(0.66, 0.99, 0.75, 0.99), sleeve_r=(0.66, 0.99, 0.49, 0.73), shorts_l=(0.01, 0.32, 0.02, 0.43),
              shorts_r=(0.33, 0.64, 0.02, 0.43), sock=(0.66, 0.82, 0.02, 0.46), boot=(0.84, 0.99, 0.02, 0.22), glove=(0.84, 0.99, 0.25, 0.46))
NUMBER = dict(z=1.285, w=0.36, h=0.32)          # the number's place on the back: middle height, size for two digits
CHEST = dict(z=1.30, w=0.40, h=0.40)            # the front's square for the badge and the print, at uv2 (2..3, 0..1)
ZONE = dict(shirt=(1, 0, 0), shorts=(0, 1, 0), sock=(0, 0, 1), boot=(0, 0, 0), glove=(1, 1, 0))
SEAM = 0.90                                     # share of an island's width that goes once round the limb

class Part:
    def __init__(self, name, zone, v, faces, uv, uv2, w, along=None):
        self.name, self.zone, self.uv, self.uv2 = name, zone, uv, uv2
        used, f = np.unique(faces, return_inverse=True)
        self.f, self.v, self.w = f.reshape(faces.shape), v[used], w[used]
        self.along = None if along is None else along[used]

smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
unit = lambda a: a / np.linalg.norm(a)

def trim(v, w, faces, field):
    """
    Cuts a surface where field is 0 and keeps the part above: points past the cut move back along their edges onto it.
    Returns points, weights and faces.
    """
    f = faces[(field[faces] > 0).any(1)]
    a = np.concatenate([f[:, k] for k in range(4)]); b = np.concatenate([f[:, (k + 1) % 4] for k in range(4)])
    i, o = np.concatenate([a, b]), np.concatenate([b, a])
    hit = (field[i] > 0) & (field[o] <= 0); i, o = i[hit], o[hit]
    t = (field[i] / np.maximum(field[i] - field[o], 1e-9))[:, None]
    n = np.bincount(o, minlength=len(v))[:, None]
    P, Q = np.zeros_like(v), np.zeros_like(w)
    np.add.at(P, o, v[i] + (v[o] - v[i]) * t); np.add.at(Q, o, w[i] + (w[o] - w[i]) * t.astype(w.dtype))
    v, w = v.copy(), w.copy(); on = n[:, 0] > 0
    v[on], w[on] = P[on] / n[on], Q[on] / n[on]
    lost = np.setdiff1d(np.unique(f), np.nonzero(on | (field > 0))[0])          # a corner with no neighbour inside
    for k in lost:
        q = f[(f == k).any(1)]; near = np.unique(np.concatenate([[r[(list(r).index(k) + 1) % 4], r[(list(r).index(k) - 1) % 4]] for r in q]))
        near = near[on[near]]
        if len(near): v[k], w[k] = v[near].mean(0), w[near].mean(0)
    return v, w, f

class Player:
    def __init__(self, keeper=False):
        self.keeper = keeper
        self.base = b = base()
        self.v = shared()[0]
        self.J = b.joints(self.v)
        self.L = B.limbs(b, self.v)
        self.sleeve = 1.93 if keeper else 0.72
        self.short, self.sock = 0.76, 1.10
        self.waist = self.J['pelvis'][0][2] - 0.005
        self.hem = self.waist - 0.085
        self.neck = self.J['neck_01'][0]
        self.collar = lambda p: self.neck[2] + 0.020 + 0.62 * (p[..., 1] - self.neck[1])
        self.side = self.v[:, 0] > 0
        self.shin = self.along('calf', 1)
        self.flat, self.parts = {}, [self.skin()]
        self.shirt(); self.shorts(); self.socks(); self.boots()
        if keeper: self.gloves()

    def along(self, bone, start):
        """How far down a bone every point of the leg is, past both its ends too."""
        out = np.full(len(self.v), -1.0)
        for x in 'lr':
            h, e = self.J[f'{bone}_{x}']; d = e - h; hit = (self.L['leg'] >= 0) & (self.side == (x == 'l'))
            out[hit] = start + (self.v[hit] - h) @ d / (d @ d)
        return out

    def skin(self):
        b, v = self.base, self.v
        f = b.faces['body']
        arm, leg = self.L['arm'], self.L['leg']
        show = arm > (9 if self.keeper else self.sleeve - 0.20)
        show |= (leg > self.short - 0.16) & (leg < 1.5) & (self.shin < self.sock + 0.08)
        keep = show[f].any(1)
        under = smooth(self.sleeve - .01, self.sleeve - .05, arm) * (arm > 0)                    # tucked in where cloth lies on it
        under = np.maximum(under, smooth(self.short - .01, self.short - .05, leg) * (leg >= 0)); under = np.maximum(under, smooth(self.sock + .01, self.sock + .04, self.shin) * (leg >= 0))
        v = v - B.normals(v, f) * (.009 * under)[:, None]
        return Part('M_Body', None, v, f[keep], b.uv[b.face_uv['body'][keep]], None, b.w)

    # ------------------------------------------------------------ helpers
    def wrap(self, p, faces, axis0, axis1, island, front, t0=0.0, t1=1.0, mirror=False):
        """Unrolls a piece round the line axis0-axis1; its seam is opposite `front`. v runs from t0 to t1 along the line."""
        d = axis1 - axis0; long = np.linalg.norm(d); d = d / long
        f = np.array(front, float); f -= d * (f @ d); f /= np.linalg.norm(f)
        s = np.cross(d, f); q = p - axis0
        A = (np.arctan2(q @ s, q @ f) * (-1 if mirror else 1))[faces]
        A = np.where(A - A[:, :1] > math.pi, A - 2 * math.pi, np.where(A - A[:, :1] < -math.pi, A + 2 * math.pi, A))
        A = np.where(A.min(1, keepdims=True) < -math.pi - 1e-6, A + 2 * math.pi, A)
        u0, u1, v0, v1 = island
        return np.stack([u0 + (A + math.pi) / (2 * math.pi) * (u1 - u0) * SEAM, v0 + np.clip(((q @ d) / long - t0) / (t1 - t0), 0, 1)[faces] * (v1 - v0)], 2)

    def decal(self, name, v, f):
        """The second UV: 0..1 across the number's place on the back, 2..3 across the chest, -1 elsewhere."""
        uv2 = np.full((len(f), 4, 2), -1.0)
        if name == 'shirt':
            q = v[f]; mid = q.mean(1); y = self.J['spine_03'][0][1] + 0.01
            back, front = (mid[:, 1] > y) & (np.abs(mid[:, 0]) < .19), (mid[:, 1] <= y) & (np.abs(mid[:, 0]) < .19)
            uv2[back] = np.stack([0.5 - q[back][..., 0] / NUMBER['w'], 0.5 + (q[back][..., 2] - NUMBER['z']) / NUMBER['h']], 2)
            uv2[front] = np.stack([2.5 + q[front][..., 0] / CHEST['w'], 0.5 + (q[front][..., 2] - CHEST['z']) / CHEST['h']], 2)
        return uv2

    def add(self, name, v, w, faces, uvs, thick=0.004, deep=0.008):
        """A piece as it is cut. The open edges are turned inward in rim(), after the cloth has fallen."""
        faces, uv = np.concatenate(faces), np.concatenate(uvs)
        used, f = np.unique(faces, return_inverse=True); f = f.reshape(faces.shape)
        self.flat[name] = dict(v=v[used], f=f, uv=uv, uv2=self.decal(name, v, faces), w=w[used], thick=thick, deep=deep)
        self.parts.append(Part('M_Kit', name, *rim(v[used], f, uv, self.decal(name, v, faces), w[used], thick, deep)))

    def halves(self, v, f):
        left = v[f][..., 0].mean(1) > 0
        return ('l', f[left]), ('r', f[~left])

    # ------------------------------------------------------------ pieces
    def tube(self, s, k):
        """Bridges the hollows of the torso as cloth does: every ring of points moves out to its convex outline."""
        out = s.copy(); c = np.array((0, self.neck[1] + .005))
        for z in np.arange(self.hem - .06, self.neck[2] - .10, .01):
            band = np.abs(s[:, 2] - z) < .014; here = np.abs(s[:, 2] - z) <= .0051
            here &= k > 0; band &= k > 0
            if band.sum() < 8 or not here.any(): continue
            a = np.linspace(-math.pi, math.pi, 181); D = np.stack([np.cos(a), np.sin(a)], 1)
            reach = ((s[band, :2] - c) @ D.T).max(0)                          # how far the outline goes in each direction
            q = s[here, :2] - c; r = np.linalg.norm(q, axis=1); u = q / r[:, None]
            cos = u @ D.T; R = np.min(np.where(cos > .2, reach / np.maximum(cos, .2), 9), axis=1)
            out[here, :2] = c + u * (r + (R - r) * k[here])[:, None]
        return out

    def shirt(self):
        b, v0, J = self.base, self.v, self.J
        T = b.faces['helper-tights']; arm, leg = self.L['arm'], self.L['leg']
        n = B.normals(v0, T); chest = J['spine_03'][1][2]; torso = arm < 0
        loose = (0.013 - 0.009 * smooth(.125, .075, np.abs(v0[:, 0])) * smooth(self.neck[2] - .05, self.neck[2], v0[:, 2])) + 0.022 * smooth(chest, self.waist, v0[:, 2]) * torso + (0 if self.keeper else 0.017) * np.clip(arm / .72, 0, 1) * ~torso + (0.004 * self.keeper)
        s = B.relax(v0 + n * loose[:, None], T, 6) + n * 0.007
        body = np.where(torso, .35 + .65 * smooth(chest - .06, self.waist + .06, v0[:, 2]), 0.0) * (v0[:, 2] < self.neck[2] - .10)
        low = np.unique(T)
        t = np.zeros_like(s) + 99; t[low] = s[low]
        s[low] = self.tube(t, body)[low]
        s = B.relax(s, T, 3, keep=np.where(torso, 0, .8))
        # three cuts: hem, sleeves, collar
        w = b.w
        s, w, F = trim(s, w, T[(leg[T] < .5).all(1)], np.where(torso, s[:, 2] - self.hem, 1.0))
        end = arm.copy()
        s, w, F = trim(s, w, F, np.where(torso, 1.0, self.sleeve - end))
        s, w, F = trim(s, w, F, np.where(torso, self.collar(s) - s[:, 2], 1.0))
        limb = arm[F].mean(1) > 0.10
        mid = np.array((0, self.neck[1] + 0.005, 0)); f = F[~limb]
        faces, uvs = [f], [self.wrap(s, f, mid + (0, 0, self.hem), mid + (0, 0, self.neck[2] + .05), ISLAND['torso'], (-1, 0, 0))]
        for x, f in self.halves(s, F[limb]):
            a, e = J[f'upperarm_{x}'][0], J[f'lowerarm_{x}'][1] if self.keeper else J[f'upperarm_{x}'][1]
            faces.append(f); uvs.append(self.wrap(s, f, a, e, ISLAND['sleeve_' + x], (0, 0, 1), 0.0, 1.0 if self.keeper else 0.8, x == 'r'))
        self.add('shirt', s, w, faces, uvs, .004)

    def shorts(self):
        b, v0, J = self.base, self.v, self.J
        T = b.faces['helper-tights']; arm, leg = self.L['arm'], self.L['leg']; n = B.normals(v0, T)
        thigh = self.along('thigh', 0)
        wide = 0.007 + (0.017 + 0.036 * np.clip(leg / self.short, 0, 1) * (leg >= 0)) * smooth(self.hem + 0.01, self.hem - 0.10, v0[:, 2])
        s = B.relax(v0 + n * wide[:, None], T, 7, keep=(v0[:, 2] > self.waist).astype(float)) + n * 0.004
        top = self.waist + 0.05; w = b.w
        s, w, F = trim(s, w, T[(arm[T] < 0).all(1)], np.where(leg < 0, top - s[:, 2], self.short - thigh))
        faces, uvs = [], []
        for x, f in self.halves(v0, F):
            h, e = J[f'thigh_{x}']; k = 1 if x == 'l' else -1
            faces.append(f); uvs.append(self.wrap(s, f, np.array((h[0] * 0.85, h[1], top)), np.array((h[0] * 0.85 + 0.02 * k, h[1], h[2] + (e - h)[2] * self.short)), ISLAND['shorts_' + x], (k, 0, 0), mirror=x == 'r'))
        self.add('shorts', s, w, faces, uvs, .005, .010)

    def socks(self):
        b, v0, J = self.base, self.v, self.J
        T = b.faces['helper-tights']; leg, shin = self.L['leg'], self.shin; n = B.normals(v0, T)
        pad = smooth(1.22, 1.34, shin) * smooth(1.80, 1.66, shin) * smooth(-.35, -.8, n[:, 1]) * .0045
        s = v0 + n * (0.0045 + pad + 0.0035 * smooth(self.sock + 0.12, self.sock + 0.08, shin) - 0.0045 * (leg > 2))[:, None]
        s, w, F = trim(s, b.w, T[(leg[T] >= 0).all(1) & (v0[T][..., 2] > SOLE + 0.030).any(1)], np.where(leg > 2, 1.0, shin - self.sock))
        faces, uvs = [], []
        for x, f in self.halves(v0, F):
            faces.append(f); uvs.append(self.wrap(s, f, *J[f'calf_{x}'], ISLAND['sock'], (0, -1, 0), 0.08, 1.05, x == 'r'))
        self.add('sock', s, w, faces, uvs, .004)

    def boots(self):
        """The foot of the tight layer, a little larger, with a flat sole and studs."""
        b, v0, J = self.base, self.v, self.J
        T = b.faces['helper-tights']; leg = self.L['leg']; n = B.normals(v0, T)
        ankle = J['foot_l'][0]
        s = B.relax(v0 + n * 0.0080, T, 4, keep=np.full(len(v0), 0.7)) + n * 0.0035
        foot = leg > 1.90
        flat = foot & (s[:, 2] < SOLE + 0.006); s[flat, 2] = SOLE - 0.004
        top = ankle[2] + 0.016 + 0.16 * (s[:, 1] - ankle[1])
        s, w, F = trim(s, b.w, T[(leg[T] > 1.7).all(1)], top - s[:, 2])
        faces, uvs, v, ws, at = [], [], [s], [w], len(s)
        for x, f in self.halves(v0, F):
            p = s[np.unique(f)]; mid = p.mean(0); y0, y1 = p[:, 1].max(), p[:, 1].min(); long = y1 - y0
            faces.append(f); uvs.append(self.wrap(s, f, np.array((mid[0], y0, SOLE + 0.030)), np.array((mid[0], y1, SOLE + 0.030)), ISLAND['boot'], (0, 0, 1), mirror=x == 'r'))
            for t, sides in ((0.10, 1), (0.22, 1), (0.60, 1), (0.74, 1), (0.88, 0.75)):       # studs under the heel and the ball of the foot
                y = y0 + long * t
                near = p[np.abs(p[:, 1] - y) < 0.022]; near = near[near[:, 2] < SOLE + 0.02]
                c, half = (near[:, 0].min() + near[:, 0].max()) / 2, (near[:, 0].max() - near[:, 0].min()) / 2 * 0.62 * sides
                for k in (-1, 1):
                    ring = lambda r, z: [(c + k * half + r * math.cos(a), y + r * math.sin(a), z) for a in np.arange(6) * math.pi / 3]
                    v.append(np.array(ring(0.0075, SOLE - 0.002) + ring(0.0052, 0.0)))
                    row = np.zeros((12, w.shape[1]), w.dtype); row[:, b.bones.index(f'{"foot" if t < 0.6 else "ball"}_{x}')] = 1; ws.append(row)
                    g = np.array([[at + i, at + 6 + i, at + 6 + (i + 1) % 6, at + (i + 1) % 6] for i in range(6)] + [[at + 6, at + 9, at + 8, at + 7], [at + 6, at + 11, at + 10, at + 9]])[:, ::-1]
                    u0, u1, a0, _ = ISLAND['boot']; faces.append(g); uvs.append(np.full((8, 4, 2), (u0 + 0.004, a0 + 0.02))); at += 12
        self.add('boot', np.concatenate(v), np.concatenate(ws), faces, uvs, .003)

    def gloves(self):
        """The hands' own skin, padded: broad palms and a cuff over the sleeve."""
        b, v0, J = self.base, self.v, self.J
        F = b.faces['body']; arm = self.L['arm']; n = B.normals(v0, F); cut = 1.82
        s = B.relax(v0 + n * 0.0075, F, 4) + n * (0.004 + 0.007 * (arm < 1.98))[:, None]
        s, w, F = trim(s, b.w, F[(arm[F] > 1.5).all(1)], arm - cut)
        faces, uvs = [], []
        for x, f in self.halves(v0, F):
            h = J[f'hand_{x}'][0]; d = J[f'middle_03_{x}'][1] - h
            faces.append(f); uvs.append(self.wrap(s, f, h - d * 0.25, h + d * 1.05, ISLAND['glove'], (0, 0, 1.0), mirror=x == 'r'))
        self.add('glove', s, w, faces, uvs, .004)

def rim(v, faces, uv, uv2, w, thick=0.004, deep=0.008):
    """
    Turns the open edges in, so that cloth looks thick instead of like paper: a hem folded back along the cloth itself,
    on its inside. Returns points, faces, uvs, weights.
    """
    edges = {}
    for i, f in enumerate(faces):
        for k in range(4):
            if f[k] != f[(k + 1) % 4]: edges.setdefault(frozenset((f[k], f[(k + 1) % 4])), []).append((i, k))
    open_ = [e[0] for e in edges.values() if len(e) == 1]
    n, back, near = B.normals(v, faces), {}, {}
    for f in faces:
        for k in range(4):
            if f[k] != f[(k + 1) % 4]: near.setdefault(f[k], set()).add(f[(k + 1) % 4]); near.setdefault(f[(k + 1) % 4], set()).add(f[k])
    for i, k in open_:
        f = faces[i]
        for p, q in ((f[k], f[(k + 3) % 4]), (f[(k + 1) % 4], f[(k + 2) % 4])):
            if q != p: back[p] = back.get(p, 0) + unit(v[q] - v[p])
    for i, k in open_:
        for p in (faces[i][k], faces[i][(k + 1) % 4]): back.setdefault(p, n[p] * 0)
    extra = []
    for p, way in back.items():                                     # walk back along the cloth's own rows, so that the fold keeps to its curves
        q = p; way = way / (np.linalg.norm(way) + 1e-9)
        while np.linalg.norm(v[q] - v[p]) < deep:
            far, best = max(((v[r] - v[q]) @ way / (np.linalg.norm(v[r] - v[q]) + 1e-9), r) for r in near[q])
            if far < .5: break
            q = best
        extra.append(v[q] - n[q] * thick)
    at = {p: len(v) + j for j, p in enumerate(back)}
    nf, nu = [], []
    for i, k in open_:
        a, b = faces[i][k], faces[i][(k + 1) % 4]; ua, ub = uv[i][k], uv[i][(k + 1) % 4]
        nf.append([b, a, at[a], at[b]]); nu.append([ub, ua, ua + .2 * (uv[i][(k + 3) % 4] - ua), ub + .2 * (uv[i][(k + 2) % 4] - ub)])
    return np.concatenate([v, extra]), np.concatenate([faces, nf]), np.concatenate([uv, nu]), np.concatenate([uv2, np.full((len(nf), 4, 2), -1.0)]), np.concatenate([w, w[list(back)]])
