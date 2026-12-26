"""
Hair as strand cards: hundreds of thin strips, each showing a lock of hair (tex_hair.py), grown from the scalp of one
face along the way that cut is combed. The skin under it is painted by tex_head.py, which also does the faded sides.
Plain numpy, in Blender's frame, metres.
"""
import math
import numpy as np
import body as B

def hairline(a):
    """The hairline's height above the eyes at an angle round the head: 0 at the nose, 90 over the ear, 180 behind."""
    return np.interp(a, (0, 18, 32, 43, 52, 60, 68, 80, 92, 105, 140, 180), (.062, .061, .054, .052, .036, .006, -.024, -.030, .004, -.030, -.062, -.085))

# top/side: lengths in metres; lift: how far hair stands off the head, in degrees; comb: which way the top lies (x to the
# player's left, y back); fade: the height above the hairline where cards start; row: which locks of the texture.
CUTS = dict(
    Crop=dict(top=(.020, .032), side=(.007, .012), lift=(38, 16), comb=(.25, -1.0), messy=32, fade=.040, row=0, gap=(.0062, .0060), wide=.0105, curl=0),
    Swept=dict(top=(.034, .054), side=(.012, .020), lift=(40, 12), comb=(.45, 1.0), messy=13, fade=.022, row=0, gap=(.0062, .0062), wide=.0115, curl=0),
    Curls=dict(top=(.022, .036), side=(.012, .018), lift=(62, 42), comb=(.1, -.6), messy=80, fade=.022, row=1, gap=(.0068, .0070), wide=.0150, curl=1),
    Afro=dict(top=(.013, .019), side=(.007, .011), lift=(74, 66), comb=(0, .2), messy=180, fade=.012, row=2, gap=(.0056, .0058), wide=.0175, curl=0),
)
COLUMNS = 8
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def grow(cut, v, base, eye, seed, thin=1):
    """
    Returns points, quads, corner uvs, point normals (the head's, so that light falls on the hair as one shape), the skin
    point each root stands on, and a random number per card. thin: 2 keeps every second card, wider.
    """
    c = CUTS[cut]; rng = np.random.default_rng(seed)
    F = base.faces['body']; F = F[(base.w[F, base.bones.index('head')] > .5).all(1)]
    mid = np.array((0, eye[1] + .085, eye[2] + .030))
    angle = lambda p: np.degrees(np.arctan2(np.abs(p[..., 0]), -(p[..., 1] - mid[1])))
    above = lambda p: p[..., 2] - eye[2] - hairline(angle(p))
    F = F[(above(v[F]) > -.004).any(1)]
    n0 = B.normals(v, base.faces['body'])
    q = v[F]; area = np.linalg.norm(np.cross(q[:, 2] - q[:, 0], q[:, 3] - q[:, 1]), axis=1) / 2
    k = 60000; f = rng.choice(len(F), k, p=area / area.sum()); s, t = rng.random((2, k, 1))
    mix = lambda a: (a[F[f, 0]] * (1 - s) + a[F[f, 1]] * s) * (1 - t) + (a[F[f, 3]] * (1 - s) + a[F[f, 2]] * s) * t
    P, N = mix(v), mix(n0); N /= np.linalg.norm(N, axis=1, keepdims=True)
    root = F[f, np.where(t[:, 0] < .5, np.where(s[:, 0] < .5, 0, 1), np.where(s[:, 0] < .5, 3, 2))]
    up = above(P)
    out = (P - mid) / np.linalg.norm(P - mid, axis=1, keepdims=True)
    crown = smooth(.42, .72, out[:, 2]) * smooth(-.001, .008, up)                 # 1 on top, 0 on the sides
    sides = smooth(c['fade'] - .008, c['fade'] + .006, up)
    ok = (crown > .02) | (sides > rng.random(k))
    ok &= np.abs(N[:, 0] * 0 + 1) > 0
    P, N, root, up, out, crown = (a[ok] for a in (P, N, root, up, out, crown))
    # evenly spread roots
    gap = c['gap'][0] * crown + c['gap'][1] * (1 - crown); cell = {}
    keep = []
    for i, p in enumerate(P):
        g = tuple((p / .008).astype(int)); near = False
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    for j in cell.get((g[0] + dx, g[1] + dy, g[2] + dz), ()):
                        if ((P[j] - p) ** 2).sum() < gap[i] ** 2: near = True; break
                    if near: break
                if near: break
            if near: break
        if not near: cell.setdefault(g, []).append(i); keep.append(i)
    keep = np.array(keep)[::thin]
    P, N, root, up, out, crown = (a[keep] for a in (P, N, root, up, out, crown)); n = len(P)
    # which way each lock lies
    comb = np.array((*c['comb'], 0.0)); comb /= np.linalg.norm(comb)
    front = smooth(.1, -.7, out[:, 1])
    down = np.stack([np.zeros(n), .55 * np.ones(n), -np.ones(n)], 1)
    flow = comb * crown[:, None] + down * (1 - crown)[:, None]
    flow -= N * (flow * N).sum(1, keepdims=True); flow /= np.linalg.norm(flow, axis=1, keepdims=True) + 1e-9
    turn = np.radians(rng.normal(0, 1, n) * c['messy'] * (0.35 + 0.65 * crown))
    side = np.cross(N, flow); flow = flow * np.cos(turn)[:, None] + side * np.sin(turn)[:, None]
    lift = np.radians((c['lift'][0] * crown + c['lift'][1] * (1 - crown)) * rng.uniform(.75, 1.25, n))
    if cut == 'Swept': lift *= .45 + .75 * front
    long = (np.array(c['top']) @ np.stack([1 - (r := rng.random(n)), r])) * crown + (np.array(c['side']) @ np.stack([1 - r, r])) * (1 - crown)
    if cut == 'Swept': long = long * (.62 + .45 * front * crown)
    long *= smooth(-.010, .030, up) * .45 + .55                                   # shorter toward the hairline
    segs = dict(Swept=4, Curls=4, Afro=2).get(cut, 3)
    axes = np.abs(P - mid).max(0) + 1e-6
    size = lambda p: np.linalg.norm((p - mid) / axes, axis=1)
    r0 = size(P)
    d = flow * np.cos(lift)[:, None] + N * np.sin(lift)[:, None]
    pts, dirs, p = [P - N * .0015], [d], P - N * .0015
    phase = rng.random(n) * 6.28
    for k in range(segs):
        bend = (k + 1) / segs
        here = (p - mid) / axes ** 2; here /= np.linalg.norm(here, axis=1, keepdims=True)     # follow the skull's curve
        way = flow - here * (flow * here).sum(1, keepdims=True); way /= np.linalg.norm(way, axis=1, keepdims=True) + 1e-9
        if cut == 'Swept': d = d * (1 - .72 * bend) + way * .95 * bend + np.array((0, .30, 0)) * crown[:, None] * bend
        g = way * (0.55 * bend * (cut != 'Swept')) + np.array((0, 0, -.15)) * bend
        d = d + (g if c['lift'][0] < 80 else 0)
        if c['curl']: d = d + (np.cos(phase + k * 2.0)[:, None] * side + np.sin(phase + k * 2.0)[:, None] * N) * .75
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        p = p + d * (long / segs)[:, None]
        low = r0 + .012 + .035 * bend * crown                                     # never back into the head
        s_ = size(p); push = np.maximum(low / s_, 1)[:, None]; p = mid + (p - mid) * push
        pts.append(p); dirs.append(d)
    pts, dirs = np.stack(pts, 1), np.stack(dirs, 1)                               # card, step, xyz
    roll = np.radians(rng.normal(0, dict(Afro=90, Swept=16).get(cut, 26), n))
    w = np.cross(dirs, N[:, None]); w /= np.linalg.norm(w, axis=2, keepdims=True) + 1e-9
    w = w * np.cos(roll)[:, None, None] + N[:, None] * np.sin(roll)[:, None, None]
    half = c['wide'] / 2 * rng.uniform(.8, 1.25, n) * (.72 + .28 * crown) * thin ** .72
    taper = np.linspace(1, .72, segs + 1)
    L, R = pts - w * (half[:, None] * taper)[..., None], pts + w * (half[:, None] * taper)[..., None]
    V = np.stack([L, R], 2).reshape(n, -1, 3)
    m = (segs + 1) * 2
    quads = np.array([[2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2] for k in range(segs)])
    col = rng.integers(0, COLUMNS, n); flip = rng.random(n) < .5
    u = np.stack([np.where(flip, col + .97, col + .03), np.where(flip, col + .03, col + .97)], 1) / COLUMNS
    part = np.repeat(np.linspace(0, 1, segs + 1), 2)
    UV = np.stack([np.tile(u, (1, segs + 1)), np.broadcast_to(1 - (c['row'] + .985 - .97 * part) / 3, (n, m))], 2)
    soft = (V.reshape(-1, 3) - mid); soft /= np.linalg.norm(soft, axis=1, keepdims=True)
    soft = soft * .8 + np.repeat(N, m, 0) * .35 + np.repeat(dirs.repeat(2, 1).reshape(n, m, 3), 1, 0).reshape(-1, 3) * .15
    soft /= np.linalg.norm(soft, axis=1, keepdims=True)
    Q = (quads[None] + (np.arange(n) * m)[:, None, None]).reshape(-1, 4)
    return V.reshape(-1, 3), Q, UV.reshape(-1, 2)[Q], soft, np.repeat(root, m), np.repeat(rng.random(n), m)
