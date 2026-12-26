"""
The open bowl in twelve sections, the boards, a floodlight tower, a light beam, a flag and the sky.

  blender -b --factory-startup --python stadium.py
"""
import math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stadium_frame as F
from common import Mesh, export, reset

class Facing(Mesh):
    """Takes points in Unreal's frame, in metres, and turns each polygon to face a direction."""
    def face(self, pts, uv, mat, toward, col=None, smooth=False):
        p = [(x, -y, z) for x, y, z in pts]
        a, b, c = (np.array(q) for q in p[:3])
        if np.dot(np.cross(b - a, c - b), (toward[0], -toward[1], toward[2])) < 0:
            p, uv = p[::-1], uv[::-1]
            if col is not None and hasattr(col[0], '__len__'): col = col[::-1]
        self.poly(p, uv, mat, col, smooth=smooth)

# T_Stand_BC holds four bands: 0 a row of seats, 1 the floor in front of it, 2 dark wall, 3 floor again.
SEATS, FLOOR = (0.77, 0.98), (0.52, 0.73)       # v from, to (glTF counts down from the top; Blender up from the bottom)
SEAT_TILE = 2.0                                 # metres across for four seats

def band(m, i, t0, t1, p0, p1, mat, v, tile, toward):
    """A strip from (d, z) p0 to p1 between two shares of a section. toward: 'up', 'in' or 'down'."""
    a, b = F.place(i, t0), F.place(i, t1)
    (d0, z0), (d1, z1) = p0, p1
    L = F.length(i, (d0 + d1) / 2)
    n = F.outward(F.place(i, (t0 + t1) / 2))
    way = {'up': (0, 0, 1), 'in': (-n[0], -n[1], 0.0), 'down': (0, 0, -1)}[toward]
    q = [(*F.xy(a, d0), z0), (*F.xy(b, d0), z0), (*F.xy(b, d1), z1), (*F.xy(a, d1), z1)]
    u0, u1 = t0 * L / tile, t1 * L / tile
    if isinstance(v, tuple): u0, u1 = round(L / tile) * t0, round(L / tile) * t1    # whole tiles, so sections join
    m.face(q, [(u0, v[0]), (u1, v[0]), (u1, v[1]), (u0, v[1])], mat, way)

def card(m, i, t, w, z0, z1, d, mat, toward='in', depth=0.0):
    """A small upright (or, with depth, level) rectangle at a place in a section."""
    at = F.place(i, t)
    n = F.outward(at); s = (-n[1], n[0])
    x, y = F.xy(at, d)
    e = (x + n[0] * depth, y + n[1] * depth)
    q = [(x - s[0] * w / 2, y - s[1] * w / 2, z0), (x + s[0] * w / 2, y + s[1] * w / 2, z0),
         (e[0] + s[0] * w / 2, e[1] + s[1] * w / 2, z1), (e[0] - s[0] * w / 2, e[1] - s[1] * w / 2, z1)]
    m.face(q, [(0, 0), (1, 0), (1, 1), (0, 1)], mat, (0, 0, -1) if toward == 'down' else (-n[0], -n[1], 0))

def tier(m, i, t0, t1, T):
    z = T['z']
    for k in range(T['rows']):
        d, up = F.row(T, k)
        band(m, i, t0, t1, (d, z), (d, up), 'M_Stand', SEATS, SEAT_TILE, 'in')
        band(m, i, t0, t1, (d, up), (d + T['tread'], up), 'M_Stand', FLOOR, SEAT_TILE, 'up')
        z = up

def stairs(m, i, t, T):
    """One slope over the noses of the steps; its texture draws the steps."""
    at = F.place(i, t)
    n = F.outward(at); s = (-n[1], n[0])
    (d0, z0), (d1, z1) = F.row(T, 0), F.back(T)
    z0 = T['z'] + 0.02; d0 -= T['tread']; z1 += 0.02
    q = []
    for d, z in ((d0, z0), (d1 - T['tread'], z1)):
        x, y = F.xy(at, d)
        for w in ((-1, 1) if not q else (1, -1)): q.append((x + s[0] * w * F.AISLE / 2, y + s[1] * w * F.AISLE / 2, z))
    m.face(q, [(0, 0), (1, 0), (1, T['rows']), (0, T['rows'])], 'M_Aisle', (0, 0, 1))

def bowl(i):
    m = Facing(f'SM_Bowl_{i + 1:02d}')
    n = F.SECTIONS[i][2]
    last = F.back(F.LOWER)
    for k in range(n):
        t0, t1 = k / n, (k + 1) / n
        put = lambda p0, p1, mat, way, v=(0, 1), tile=4.0: band(m, i, t0, t1, p0, p1, mat, v, tile, way)
        put((0, 0), (0, F.WALL + 0.15), 'M_Wall', 'in')
        put((0, F.WALL + 0.15), (0.2, F.WALL + 0.15), 'M_Trim', 'up')
        put((0.2, F.WALL), (F.LOWER['d'], F.WALL), 'M_Stand', 'up', FLOOR, SEAT_TILE)
        tier(m, i, t0, t1, F.LOWER)
        put(last, (F.CONCOURSE_D, last[1]), 'M_Stand', 'up', FLOOR, SEAT_TILE)
        put((F.CONCOURSE_D, last[1]), (F.CONCOURSE_D, F.FASCIA_LO + 0.4), 'M_Concourse', 'in', (0, 1), 12.8)
        put((F.FASCIA_D, F.FASCIA_LO), (F.CONCOURSE_D, F.FASCIA_LO + 0.4), 'M_Wall', 'down')
        put((F.FASCIA_D, F.FASCIA_LO), (F.FASCIA_D, F.FASCIA_HI), 'M_Wall', 'in')
        put((F.FASCIA_D - 0.02, F.FASCIA_HI - 0.42), (F.FASCIA_D - 0.02, F.FASCIA_HI - 0.28), 'M_Trim', 'in')
        put((F.FASCIA_D, F.FASCIA_HI), (F.FASCIA_D + 0.2, F.FASCIA_HI), 'M_Wall', 'up')
        put((F.FASCIA_D + 0.2, F.UPPER['z']), (F.UPPER['d'], F.UPPER['z']), 'M_Stand', 'up', FLOOR, SEAT_TILE)
        tier(m, i, t0, t1, F.UPPER)
        put((F.RIM_D, F.back(F.UPPER)[1]), (F.RIM_D, F.RIM_Z), 'M_Wall', 'in')
        put((F.RIM_D, F.RIM_Z), (F.RIM_D + 0.4, F.RIM_Z), 'M_Wall', 'up')
        put((F.RIM_D + 0.2, F.RIM_Z + 0.55), (F.RIM_D + 0.2, F.RIM_Z + 0.63), 'M_Steel', 'in')
        put((F.RIM_D + 0.2, F.RIM_Z + 1.05), (F.RIM_D + 0.2, F.RIM_Z + 1.13), 'M_Steel', 'in')
    for t in F.aisle_places(i): stairs(m, i, t, F.LOWER); stairs(m, i, t, F.UPPER)
    def along(d, gap): c = max(1, round(F.length(i, d) / gap)); return [(k + 0.5) / c for k in range(c)]
    for t in along(F.FASCIA_D, 4.5): card(m, i, t, 0.7, F.FASCIA_LO + 0.06, F.FASCIA_LO + 0.2, F.FASCIA_D - 0.03, 'M_LampWarm')
    for t in along(F.CONCOURSE_D, 4.5): card(m, i, t, 1.4, F.FASCIA_LO + 0.30, F.FASCIA_LO + 0.30, F.FASCIA_D + 2.4, 'M_LampWarm', 'down', 0.35)
    for t in along(F.RIM_D, 3.2): card(m, i, t, 0.08, F.RIM_Z, F.RIM_Z + 1.13, F.RIM_D + 0.2, 'M_Steel')
    for t in along(F.RIM_D, 9.6): card(m, i, t, 0.3, F.RIM_Z + 1.13, F.RIM_Z + 1.38, F.RIM_D + 0.2, 'M_LampWarm')
    return m.build()

# Rows of T_Boards_BC, from the top: 0 slashes, 1 to 3 names.
BOARD_ROWS = (0, 1, 0, 2, 0, 3)
def boards():
    m = Facing('SM_AdBoards')
    path = []                                                  # evenly spaced places round the whole bowl
    total = sum(F.length(i, F.BOARD_D) for i in range(12))
    count = 6 * round(total / 8 / 6)
    marks, k, s = [], 0, 0.0
    for i in range(12):
        L = F.length(i, F.BOARD_D)
        corner = F.SECTIONS[i][2] == 8
        cuts = [j / 8 for j in range(9)] if corner else [0.0, 1.0]
        while k * total / count < s + L - 1e-6:
            t = (k * total / count - s) / L
            if t >= 0: marks.append((i, t)); cuts.append(t)
            k += 1
        for t in sorted(set(round(c, 6) for c in cuts)): path.append((i, t, s + t * L))
        s += L
    size = total / count
    for (i, t, a), (j, u, b) in zip(path, path[1:]):
        if b - a < 1e-4 or i != j: continue
        p, q = F.place(i, t), F.place(i, u)
        panel = int((a + 1e-3) / size)
        r = BOARD_ROWS[panel % 6]
        u0, u1 = a / size - panel, b / size - panel
        n = F.outward(F.place(i, (t + u) / 2))
        x = lambda at, d, z: (*F.xy(at, d), z)
        lean, d, h = 0.12, F.BOARD_D, F.BOARD_H
        v0, v1 = 1 - (r + 1) / 4 + 0.004, 1 - r / 4 - 0.004
        uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]          # seen from the pitch, left to right
        m.face([x(p, d, 0.03), x(q, d, 0.03), x(q, d + lean, h), x(p, d + lean, h)], uv, 'M_AdBoard', (-n[0], -n[1], 0))
        flat = [(0, 0)] * 4
        m.face([x(p, d + lean, h), x(q, d + lean, h), x(q, d + lean + 0.08, h), x(p, d + lean + 0.08, h)], flat, 'M_Steel', (0, 0, 1))
        m.face([x(p, d + lean + 0.08, h), x(q, d + lean + 0.08, h), x(q, d + lean + 0.5, 0), x(p, d + lean + 0.5, 0)], flat, 'M_Wall', (n[0], n[1], 0))
    return m.build()

def tower():
    """Faces +X. The lower 15 m are hidden by the stands and left out."""
    m = Facing('SM_FloodlightTower')
    bar = lambda a, b, r, sides=4: m.tube((a[0], -a[1], a[2]), (b[0], -b[1], b[2]), r, sides=sides, mat='M_Steel')
    z0, z1, w0, w1 = 15.0, F.LAMP_Z - 1.6, 1.5, 0.85
    half = lambda z: w0 + (w1 - w0) * (z - z0) / (z1 - z0)
    corner = lambda k, z: ((-1, 1, 1, -1)[k] * half(z), (-1, -1, 1, 1)[k] * half(z), z)
    bays = 7
    zs = [z0 + (z1 - z0) * k / bays for k in range(bays + 1)]
    for k in range(4):
        bar(corner(k, z0), corner(k, z1), 0.11, 6)
        for b in range(bays):
            bar(corner(k, zs[b]), corner((k + 1) % 4, zs[b + 1]), 0.05)
            bar(corner((k + 1) % 4, zs[b]), corner(k, zs[b + 1]), 0.05)
            bar(corner(k, zs[b + 1]), corner((k + 1) % 4, zs[b + 1]), 0.05)
    # The head: five rows of eight lamps on a frame, tipped down at the pitch.
    tip = math.radians(24)
    out, up = np.array((math.cos(tip), 0, -math.sin(tip))), np.array((math.sin(tip), 0, math.cos(tip)))
    side, mid = np.array((0, 1.0, 0)), np.array((0.75, 0, F.LAMP_Z))
    at = lambda y, h, d=0.0: tuple(mid + side * y + up * h + out * d)
    W, H, nx, ny = 8.4, 5.0, 8, 5
    for h in np.linspace(-H / 2, H / 2, ny + 1): bar(at(-W / 2, h, -0.35), at(W / 2, h, -0.35), 0.06)
    for y in np.linspace(-W / 2, W / 2, 5): bar(at(y, -H / 2, -0.35), at(y, H / 2, -0.35), 0.08)
    for y in (-0.8, 0.8): bar((-0.5, y, z1), at(y, H / 2 - 0.5, -0.4), 0.09)
    for i in range(nx):
        for j in range(ny):
            y, h, r = (i + 0.5) / nx * W - W / 2, (j + 0.5) / ny * H - H / 2, 0.40
            ring = lambda q, d: [at(y + q * math.cos(a), h + q * math.sin(a), d) for a in (2 * math.pi * k / 8 + math.pi / 8 for k in range(8))]
            front, rear = ring(r, 0.0), ring(r * 0.62, -0.34)
            m.face(front, [(0.5 + 0.5 * math.cos(a), 0.5 + 0.5 * math.sin(a)) for a in (2 * math.pi * k / 8 + math.pi / 8 for k in range(8))], 'M_Lamp', tuple(out))
            for k in range(0, 8):
                a, b = k, (k + 1) % 8
                c = np.mean([front[a], front[b]], 0) - np.array(at(y, h))
                m.face([front[a], front[b], rear[b], rear[a]], [(0, 0)] * 4, 'M_Steel', tuple(c))
    # A platform at the height of the rim, with four warm lamps.
    zp = F.RIM_Z - 0.3; w = half(zp) + 0.7
    for z, way in ((zp, (0, 0, -1)), (zp + 0.12, (0, 0, 1))):
        m.face([(-w, -w, z), (w, -w, z), (w, w, z), (-w, w, z)], [(0, 0)] * 4, 'M_Steel', way)
    for k in range(4):
        y = (k - 1.5) * w * 0.6
        m.face([(w + 0.05, y - 0.22, zp + 0.2), (w + 0.05, y + 0.22, zp + 0.2), (w + 0.05, y + 0.22, zp + 0.6), (w + 0.05, y - 0.22, zp + 0.6)],
               [(0, 0), (1, 0), (1, 1), (0, 1)], 'M_LampWarm', (1, 0, 0))
    return m.build()

def beam():
    """An open cone of light along +X from a tower's lamps. Colour R fades from the lamps outward."""
    m = Facing('SM_LightBeam')
    n, L, stops = 12, 42.0, (0, 0.25, 0.55, 1.0)
    ring = lambda t: [(L * t, (4.0 + 9.0 * t) * math.cos(2 * math.pi * k / n), (2.4 + 9.0 * t) * math.sin(2 * math.pi * k / n)) for k in range(n)]
    for a, b in zip(stops, stops[1:]):
        r0, r1 = ring(a), ring(b)
        for k in range(n):
            j = (k + 1) % n
            c = np.mean([r0[k], r0[j]], 0); c[0] = 0
            f = lambda t: ((1 - t) ** 1.6, 0, 0, 1)
            m.face([r0[k], r0[j], r1[j], r1[k]], [(k / n, a), ((k + 1) / n, a), ((k + 1) / n, b), (k / n, b)], 'M_LightBeam', tuple(c), [f(a), f(a), f(b), f(b)], smooth=True)
    return m.build(weld=True)

def flag():
    """A 2.4 x 1.6 m flag on a pole held at the origin. Colour R says how freely the cloth moves."""
    m = Facing('SM_Flag')
    m.tube((0, 0, -0.9), (0, 0, 2.7), 0.018, sides=5, mat='M_FlagPole')
    nx, nz, w, h = 8, 4, 2.4, 1.6
    P = lambda u, v: (0.16 * u * math.sin(u * 7.5 + v * 1.2), u * w * 0.95, 1.05 + v * h - 0.22 * u * u)
    for i in range(nx):
        for j in range(nz):
            c = [(i / nx, j / nz), ((i + 1) / nx, j / nz), ((i + 1) / nx, (j + 1) / nz), (i / nx, (j + 1) / nz)]
            m.face([P(*q) for q in c], c, 'M_Flag', (-1, 0, 0), [(q[0], 0, 0, 1) for q in c], smooth=True)
    return m.build(weld=True)

def sky():
    """A dome round the stadium, seen from inside; its texture runs from the horizon up."""
    m = Facing('SM_Sky')
    R, nu = 400.0, 36
    rise = [-4, 0, 6, 12, 18, 25, 35, 50, 70, 90]
    P = lambda a, e: (F.CX + R * math.cos(math.radians(e)) * math.cos(a), R * math.cos(math.radians(e)) * math.sin(a), R * math.sin(math.radians(e)))
    for k in range(nu):
        a0, a1 = 2 * math.pi * k / nu, 2 * math.pi * (k + 1) / nu
        for e0, e1 in zip(rise, rise[1:]):
            q = [P(a0, e0), P(a1, e0), P(a1, e1), P(a0, e1)]
            uv = [(k / nu, max(0.002, e0 / 90)), ((k + 1) / nu, max(0.002, e0 / 90)), ((k + 1) / nu, min(0.998, e1 / 90)), (k / nu, min(0.998, e1 / 90))]
            if e1 == 90: q, uv = q[:3], uv[:3]
            mid = np.mean(q, 0)
            m.face(q, uv, 'M_Sky', tuple(np.array((F.CX, 0, 10)) - mid), smooth=True)
    return m.build(weld=True)

if __name__ == '__main__':
    reset()
    for i in range(12): export(bowl(i))
    for make in (boards, tower, beam, flag, sky): export(make())
