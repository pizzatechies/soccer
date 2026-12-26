"""
One player's head: skin, wet eyes, teeth, lashes, brows and hair cards, all fitted to that face, on the shared neck.
Plain numpy, in Blender's frame, metres. Every head ends in the same neck, so it goes on any body from player_mesh.py.
"""
import numpy as np
import body as B, faces as F, hair as H, mh_assets as M

SOLE, HEIGHT = 0.018, 1.80                      # the boots lift the body; its height without them
MEAN = {'caucasian-male-young': 0.40, 'african-male-young': 0.36, 'asian-male-young': 0.24}
HEAD_UV = (0.635, 1.0, 0.14, 0.83)              # the head's place on MakeHuman's sheet, as in tex_head.py
TALK = {'Talk_Open': {'mouth-open': 1.0}, 'Talk_Smile': {'mouth-corner-puller': 1.0}, 'Blink': {'eye-left-closure': 1.0, 'eye-right-closure': 1.0},
        'Brow_Up': {'eyebrows-left-up': 1.0, 'eyebrows-right-up': 1.0}}
MOUTH_SPOT = (0.97, 0.02)                              # where the lining finds its colour, dark red, on T_Head
MOUTH_UV = 0.14                                        # in the base mesh, the mouth's lining lies below this
smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
_base = None

def base():
    global _base
    if _base is None: _base = B.Base()
    return _base

def shared():
    """The body every player has: (points, scale that made them)."""
    b = base()
    raw = b.shape({**MEAN, **F.BUILD}); v = b.shape({**MEAN, **F.BUILD}, HEIGHT - SOLE)
    return v + (0, 0, SOLE), (HEIGHT - SOLE) / (raw[:13380, 2].max() - raw[:13380, 2].min())

def pieces(f, n):
    """For each of n points, the number of the loose part it belongs to."""
    g = np.arange(n)
    while True:
        new = g.copy(); low = g[f].min(1)
        for i in range(f.shape[1]): np.minimum.at(new, f[:, i], low)
        if (new == g).all(): return np.unique(g, return_inverse=True)[1]
        g = new

class Layer:
    """v: points; f: quads; uv: per corner; w: bone weights; morphs: {name: point deltas}."""
    def __init__(self, name, v, f, uv, w, morphs):
        used, g = np.unique(f, return_inverse=True)
        self.name, self.v, self.f, self.uv, self.w = name, v[used], g.reshape(f.shape), uv, w[used]
        self.morphs = {k: d[used] for k, d in morphs.items() if np.abs(d[used]).max() > 2e-5}

class Head:
    def __init__(self, face):
        self.face, b = face, base()
        common, size = shared()
        J = b.joints(common)
        neck = J['neck_01'][0]
        shape = {k: x for k, x in face['shape'].items() if k[:2] not in ('l-', 'r-')}
        rng = np.random.default_rng(int(face['name']))
        for k, x in face['shape'].items():                        # real faces are never quite even
            if k[:2] in ('l-', 'r-'): shape[k] = x * (1 + F.ASYMMETRY * rng.uniform(-1, 1))
        v = b.shape({**shape, **F.BUILD}) * size
        v += neck - b.joints(v)['neck_01'][0]
        up = common[:, 2] - neck[2]
        k = smooth(-0.005, 0.060, up)[:, None]
        k[np.arange(len(k)) >= 13380] = 1                         # helpers (eyes, teeth) follow the head whole
        self.v = v = common + (v - common) * k
        self.neck = neck
        self.eye = np.concatenate([v[np.unique(b.faces[f'helper-{s}-eye'])] for s in 'lr']).mean(0)
        moves = {n: sum(b.target(t) * x for t, x in mix.items()) * size for n, mix in TALK.items()}
        self.moves = moves; self.lift_lip()
        self.layers = [self.skin(), *self.eyes(), self.teeth(), self.piece('M_Lash', 'eyelashes/eyelashes01/eyelashes01'),
                       self.piece('M_Brow', f'eyebrows/{face["brow"]}/{face["brow"]}')]
        if face['hair']: self.layers.append(self.hair())

    def lift_lip(self, by=.0055):
        """mouth-open leaves the upper lip hanging over the teeth. In a shout it lifts: most in the middle, not at all at the nose or the corners."""
        v, d = self.v[:13380], self.moves['Talk_Open']; p = M.Piece('teeth/teeth_base/teeth_base').fit(self.v); front = p[p[:, 1] < p[:, 1].min() + .004]; bite, y = front[:, 2].mean(), front[:, 1].min()
        stays = smooth(-.006, -.001, d[:13380, 2]); near = (np.abs(v[:, 0]) < .004) & (np.abs(v[:, 2] - bite) < .015) & (v[:, 1] < y + .004) & (stays > .5); lip = v[near, 2].min()
        k = stays * smooth(.024, .004, np.abs(v[:, 0])) * smooth(lip + .017, lip + .004, v[:, 2]) * smooth(y + .024, y + .010, v[:, 1]) * (v[:, 2] > lip - .012)
        d = self.moves['Talk_Open'] = d.copy()
        # The mouth's lining: its upper half hangs from the skull. Left alone, it drops in front of the teeth like a curtain.
        b = base(); bag = np.unique(b.faces['body'][b.uv[b.face_uv['body']][..., 1].mean(1) < MOUTH_UV])
        d[bag] *= (1 - smooth(lip, lip + .005, v[bag, 2]))[:, None]
        lips = np.isin(bag, b.faces['body'][b.uv[b.face_uv['body']][..., 1].mean(1) >= MOUTH_UV]); deep = bag[~lips]
        far = smooth(.012, .030, np.abs(v[deep, 0]))                                                     # and beside the lips it lay so near the cheek that it came through
        self.v[deep, 0] *= 1 - .22 * far; self.v[deep, 1] += .010 * far; d[deep, 0] *= 1 - .22 * far
        d[:13380, 2] += by * k

    def skin(self):
        b, v = base(), self.v
        f, fuv = b.faces['body'], b.face_uv['body']
        neck = b.w[:, [b.bones.index(n) for n in ('neck_01', 'head')]].sum(1)
        keep = (neck[f] > 0.02).any(1) & (v[f][..., 2] > self.neck[2] - 0.050 + 0.62 * (v[f][..., 1] - self.neck[1])).any(1)      # 7 cm down inside the collar
        uv = b.uv[fuv[keep]]
        inside = uv[..., 1].mean(1) < MOUTH_UV                                                   # the mouth's lining: a corner of the lips
        u0, u1, v0, v1 = HEAD_UV
        uv = (uv - (u0, v0)) / (u1 - u0, v1 - v0)
        off = (uv[..., 0].mean(1) < 0) & ~inside                                             # chest, under the shirt
        uv[off] = (0.86, 0.30); uv[inside] = MOUTH_SPOT
        return Layer('M_Head', v, f[keep], uv, b.w, self.moves)

    def piece(self, name, path):
        p = M.Piece(path); v = p.fit(self.v)
        return Layer(name, v, p.f, p.uv[p.fuv], p.weights(base().w), {k: p.fit(self.v + d) - v for k, d in self.moves.items()})

    def teeth(self):
        """Teeth are hard: the upper row stays with the skull and the lower row turns with the jaw in one piece. Only the gums give.
        l.tooth: each point's tooth, 0 for the gums; l.low: the lower ones, which move by l.jaw; l.rows: the same mouth as two plain bands, for players further off."""
        l = self.piece('M_Teeth', 'teeth/teeth_base/teeth_base')
        part = pieces(l.f, len(l.v)); gum = np.bincount(part).argmax(); names = [k for k in range(part.max() + 1) if k != gum]
        soft = l.morphs['Talk_Open']; low = [k for k in names if soft[part == k][:, 2].mean() < -.004]; up = [k for k in names if k not in low]
        a = l.v[np.isin(part, low)]; b = a + soft[np.isin(part, low)]                                       # the jaw's turn: the best rigid fit
        u, _, vt = np.linalg.svd((a - a.mean(0)).T @ (b - b.mean(0))); turn = (vt.T @ np.diag((1, 1, np.sign(np.linalg.det(vt.T @ u.T)))) @ u.T)
        jaw = lambda p: (p - a.mean(0)) @ turn.T + b.mean(0) - p
        k = np.where(part == gum, 1 - smooth(-.006, -.001, soft[:, 2]), np.isin(part, low))[:, None]
        l.morphs = {'Talk_Open': jaw(l.v) * k}; l.tooth = np.where(part == gum, 0, part + 1); l.jaw, l.low = jaw, {n + 1 for n in low}
        v, f, uv, w = [], [], [], []; where = np.zeros((len(l.v), 2)); where[l.f.ravel()] = l.uv.reshape(-1, 2)
        for row, sign in ((up, 1), (low, -1)):                                                              # sign: which way the gum lies
            row = sorted(row, key=lambda n: l.v[part == n][:, 0].mean()); c = l.v[np.isin(part, row)].mean(0); n0 = len(v)
            for n in row:
                q = np.flatnonzero(part == n); p = l.v[q]; out = p.mean(0) - c - (0, .010, 0); out[2] = 0; out /= np.linalg.norm(out)
                face = p.mean(0) + out * ((p - p.mean(0)) @ out).max() * .8; edge, neck = (p[:, 2].min(), p[:, 2].max())[::sign]
                pink = np.flatnonzero(part == gum); pink = pink[np.linalg.norm(l.v[pink] - (face[0], face[1], neck), axis=1).argmin()]
                white = where[q[((p - p.mean(0)) @ out).argmax()]]
                for z, t in ((edge, white), (neck, white), (neck, where[pink]), (neck + sign * .005, where[pink])): v.append((face[0], face[1], z)); uv.append(t); w.append(l.w[q].mean(0))
            for i in range(len(row) - 1):
                for j in (0, 2):
                    a4 = [n0 + 4 * i + j, n0 + 4 * i + 4 + j, n0 + 4 * i + 5 + j, n0 + 4 * i + 1 + j]; f.append(a4 if sign > 0 else a4[::-1])
        v, f, uv = np.array(v), np.array(f), np.array(uv); lower = (np.arange(len(v)) >= 4 * len(up))[:, None]
        l.rows = Layer('M_Teeth', v, f, uv[f], np.array(w), {'Talk_Open': jaw(v) * lower})
        return l

    def hair(self, thin=1):
        p, f, uv, n, root, one = H.grow(self.face['hair'], self.v, base(), self.eye, int(self.face['name']), thin)
        l = Layer('M_Hair', p, f, uv, base().w[root], {k: d[root] for k, d in self.moves.items()})
        l.normals, l.random = n, one
        return l

    def eyes(self):
        """The eyeball, and the clear shell over it that carries the shine."""
        e = self.piece('M_Eye', 'eyes/high-poly/high-poly')
        clear = np.hypot(e.uv[..., 0] - 0.935, e.uv[..., 1] - 0.065).max(1) < 0.09
        out = []
        for name, keep in (('M_Eye', ~clear), ('M_Cornea', clear)):
            if keep.any(): out.append(Layer(name, e.v, e.f[keep], e.uv[keep], e.w, e.morphs))
        return out
