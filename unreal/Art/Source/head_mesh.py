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
        self.moves = moves
        self.layers = [self.skin(), *self.eyes(), self.piece('M_Teeth', 'teeth/teeth_base/teeth_base'), self.piece('M_Lash', 'eyelashes/eyelashes01/eyelashes01'),
                       self.piece('M_Brow', f'eyebrows/{face["brow"]}/{face["brow"]}')]
        if face['hair']: self.layers.append(self.hair())

    def skin(self):
        b, v = base(), self.v
        f, fuv = b.faces['body'], b.face_uv['body']
        neck = b.w[:, [b.bones.index(n) for n in ('neck_01', 'head')]].sum(1)
        keep = (neck[f] > 0.02).any(1) & (v[f][..., 2] > self.neck[2] - 0.050 + 0.62 * (v[f][..., 1] - self.neck[1])).any(1)      # 7 cm down inside the collar
        uv = b.uv[fuv[keep]]
        inside = uv[..., 1].mean(1) < 0.14                                                   # the mouth's lining: a corner of the lips
        u0, u1, v0, v1 = HEAD_UV
        uv = (uv - (u0, v0)) / (u1 - u0, v1 - v0)
        off = (uv[..., 0].mean(1) < 0) & ~inside                                             # chest, under the shirt
        uv[off] = (0.86, 0.30); uv[inside] = (0.03, 0.02)
        return Layer('M_Head', v, f[keep], uv, b.w, self.moves)

    def piece(self, name, path):
        p = M.Piece(path); v = p.fit(self.v)
        return Layer(name, v, p.f, p.uv[p.fuv], p.weights(base().w), {k: p.fit(self.v + d) - v for k, d in self.moves.items()})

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
