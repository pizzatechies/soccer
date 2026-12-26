"""SM_AxisCheck, SM_Pitch, SM_PitchLines and SM_GrassPatch_LOD0..2."""
import os, sys, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from pitch_frame import X0, X1, Y0, Y1

reset()

# 1 m forward, 2 m right, 3 m up. If its size in Unreal reads 100 x 200 x 300, everything else is right too.
m = Mesh('SM_AxisCheck')
m.box((0, -2, 0), (1, 0, 3), 'M_Goal_Steel')
export(m.build())

# The ground. First UVs: one repeat of the turf (2 m). Second: the whole pitch, for T_Pitch_M.
m = Mesh('SM_Pitch')
nx, ny = 24, 16
for i in range(nx):
    for j in range(ny):
        c = [(X0 + (X1 - X0) * (i + a) / nx, Y0 + (Y1 - Y0) * (j + b) / ny) for a, b in ((0, 0), (0, 1), (1, 1), (1, 0))]
        # Unreal's Y is Blender's -y, which also turns the winding round.
        m.poly([(x, -y, 0) for x, y in c], [(x / 2, y / 2) for x, y in c], 'M_Pitch',
               uv2=[((x - X0) / (X1 - X0), 1 - (y - Y0) / (Y1 - Y0)) for x, y in c])
export(m.build(weld=True))

# The lines. Outer edges lie on the limits the rules use; quads are 16 cm wide because the paint's ragged edge needs room.
HW, LEN, W, PAD, Z = 34.0, 105.0, 0.12, 0.02, 0.012
m = Mesh('SM_PitchLines')
def strip(pts, normals, closed=False):
    """Quads along a path, pts being the middle of the line."""
    s = 0.0
    h = W / 2 + PAD
    for i in range(len(pts) - 1):
        (ax, ay), (bx, by) = pts[i], pts[i + 1]
        (anx, any_), (bnx, bny) = normals[i], normals[i + 1]
        d = math.hypot(bx - ax, by - ay)
        q = [(ax - anx * h, ay - any_ * h), (bx - bnx * h, by - bny * h), (bx + bnx * h, by + bny * h), (ax + anx * h, ay + any_ * h)]
        uv = [(s / 2, 0), ((s + d) / 2, 0), ((s + d) / 2, 1), (s / 2, 1)]
        area = sum(q[k][0] * q[(k + 1) % 4][1] - q[(k + 1) % 4][0] * q[k][1] for k in range(4))
        p = [(x, -y, Z) for x, y in q]
        if area > 0: p, uv = p[::-1], uv[::-1]
        m.poly(p, uv, 'M_PitchLine')
        s += d
def straight(x0, y0, x1, y1):
    n = max(1, round(math.hypot(x1 - x0, y1 - y0) / 8))
    d = math.hypot(x1 - x0, y1 - y0)
    nrm = (-(y1 - y0) / d, (x1 - x0) / d)
    strip([(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n) for i in range(n + 1)], [nrm] * (n + 1))
def arc(cx, cy, r, a0, a1, n):
    a = [a0 + (a1 - a0) * i / n for i in range(n + 1)]
    strip([(cx + r * math.cos(t), cy + r * math.sin(t)) for t in a], [(math.cos(t), math.sin(t)) for t in a])
# Bounds are what the test reads, so the padding must not push past the field: the outer lines sit PAD further in.
e = W / 2 + PAD
for s in (-1, 1): straight(0, s * (HW - e), -LEN, s * (HW - e))
straight(-LEN / 2, -HW + W, -LEN / 2, HW - W)
arc(-LEN / 2, 0, 9.15 - W / 2, 0, 2 * math.pi, 72)
def spot(cx, cy, r):
    n = 14
    m.poly([(cx + r * math.cos(2 * math.pi * k / n), -(cy + r * math.sin(2 * math.pi * k / n)), Z) for k in range(n)][::-1],
           [(0.5 + 0.02 * math.cos(2 * math.pi * k / n), 0.5 + 0.02 * math.sin(2 * math.pi * k / n)) for k in range(n)], 'M_PitchLine')
spot(-LEN / 2, 0, 0.14)
for flip in (False, True):
    E = (lambda x, y: (-LEN - x, -y)) if flip else (lambda x, y: (x, y))
    def seg(x0, y0, x1, y1): straight(*E(x0, y0), *E(x1, y1))
    seg(-e, -HW + W, -e, HW - W)
    for depth, half in ((16.5, 20.16), (5.5, 9.16)):
        for s in (-1, 1): seg(-W, s * (half - W / 2), -depth, s * (half - W / 2))
        seg(-depth + W / 2, -half + W, -depth + W / 2, half - W)
    spot(*E(-11, 0), 0.11)
    a = math.acos((16.5 - 11) / (9.15 - W / 2))
    cx, cy = E(-11, 0)
    base = 0 if flip else math.pi
    arc(cx, cy, 9.15 - W / 2, base - a, base + a, 22)
    for s in (-1, 1):
        cx, cy = E(-e, s * (HW - e))
        a0 = math.atan2(-cy, -LEN / 2 - cx)
        q = [t * math.pi / 2 for t in range(-2, 3)]
        toward = (math.copysign(1, -LEN / 2 - cx), math.copysign(1, -cy))
        b0 = {(1, 1): 0, (-1, 1): 1, (-1, -1): 2, (1, -1): 3}[toward] * math.pi / 2
        arc(cx, cy, 1 - W / 2, b0, b0 + math.pi / 2, 8)
export(m.build(weld=True))

# A square metre of standing blades for the few metres nearest the camera.
def patch(name, count, tris, width):
    rng = random.Random(9)
    m = Mesh(name)
    normals = []
    for _ in range(count):
        x, y, az = rng.random() - 0.5, rng.random() - 0.5, rng.random() * 2 * math.pi
        h, w = rng.uniform(0.018, 0.034), width * rng.uniform(0.8, 1.25)
        lean, tone, phase = rng.uniform(0.2, 1.0), rng.random(), rng.random()
        dx, dy = math.cos(az), math.sin(az)
        sx, sy = -dy * w / 2, dx * w / 2
        at = lambda t: (x + dx * h * lean * t * t, y + dy * h * lean * t * t, h * t * (1 - 0.15 * lean * t))
        c = lambda t: (tone, t, phase, 1)
        r, k, tip = at(0), at(0.55), at(1)
        if tris == 3:
            m.poly([(r[0] - sx, r[1] - sy, r[2] - 0.004), (r[0] + sx, r[1] + sy, r[2] - 0.004), (k[0] + sx * 0.8, k[1] + sy * 0.8, k[2]), (k[0] - sx * 0.8, k[1] - sy * 0.8, k[2])],
                   [(0, 0), (1, 0), (0.9, 0.55), (0.1, 0.55)], 'M_GrassBlade', [c(0), c(0), c(0.55), c(0.55)])
            m.poly([(k[0] - sx * 0.8, k[1] - sy * 0.8, k[2]), (k[0] + sx * 0.8, k[1] + sy * 0.8, k[2]), tip], [(0.1, 0.55), (0.9, 0.55), (0.5, 1)], 'M_GrassBlade', [c(0.55), c(0.55), c(1)])
        else:
            m.poly([(r[0] - sx, r[1] - sy, r[2] - 0.004), (r[0] + sx, r[1] + sy, r[2] - 0.004), tip], [(0, 0), (1, 0), (0.5, 1)], 'M_GrassBlade', [c(0), c(0), c(1)])
        normals.append((dx, dy))
    ob = m.build()
    # Blades take the ground's light, leaning a little their own way, so patch and turf blend.
    me = ob.data
    per_blade = len(me.loops) // count
    nrm = []
    for dx, dy in normals:
        v = np.array((dx * 0.35, dy * 0.35, 1.0)); v /= np.linalg.norm(v)
        nrm += [tuple(v)] * per_blade
    me.use_auto_smooth = True
    me.normals_split_custom_set(nrm)
    export(ob)
patch('SM_GrassPatch_LOD0', 2300, 3, 0.0042)
patch('SM_GrassPatch_LOD1', 1100, 1, 0.0065)
patch('SM_GrassPatch_LOD2', 360, 1, 0.012)
