"""
The goal, its net and the ball. The goal is in place at end 0 (goal line X = 0, net toward +X in Unreal); the other
end uses the same meshes at X = -105 m, turned half round.

  blender -b --factory-startup --python goal_ball.py

SM_GoalNet's vertex colour R says how freely the net moves there: 0 where it is tied, 1 in the middle of the back.
"""
import math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import Mesh, core, export, reset
from ball_atlas import FACES, cell_uv, direction

HW, H, PR, D, BALL = 3.66, 2.44, 0.06, 2.0, 0.11      # src/core/pitch.ts; the tests compare them
SIDE, TOP = HW + PR, H + PR                           # middle of the posts, middle of the bar
TILE = 0.48                                           # metres of net in one T_Net_M

def frame():
    m = Mesh('SM_GoalFrame')
    # One pipe up, across and down. At the corners its section lies in the plane between post and bar, as a mitre.
    n, hold = 16, 0.015
    ring = [(math.cos(2 * math.pi * k / n) * PR, math.sin(2 * math.pi * k / n) * PR) for k in range(n)]
    post = lambda s, z, mitre=0: [core(s * (SIDE + a), z + mitre * a, PR + b) for a, b in ring]
    bar = lambda x: [core(x, TOP + a, PR + b) for a, b in ring]
    # The bar's section starts from "up", the posts' from "outward", so the two agree at the corner.
    path = [post(-1, 0), post(-1, TOP - PR - hold), post(-1, TOP, 1), bar(-SIDE + PR + hold)]
    path += [bar(SIDE - PR - hold), post(1, TOP, 1), post(1, TOP - PR - hold), post(1, 0)]
    at = 0.0
    for r0, r1 in zip(path, path[1:]):
        step = math.dist(np.mean(r0, 0), np.mean(r1, 0))
        for k in range(n):
            j = (k + 1) % n
            u0, u1 = k / n, (k + 1) / n
            m.poly([r0[j], r0[k], r1[k], r1[j]], [(u1, at), (u0, at), (u0, at + step), (u1, at + step)], 'M_Goal_White', smooth=True)
        at += step
    # Behind it, thinner steel: a bar round the net's foot, two uprights, and a rail to each from the bar's end.
    steel = lambda a, b, r, caps=False: m.tube(core(*a), core(*b), r, sides=10, mat='M_Goal_Steel', caps=caps)
    back, foot = D, 0.03
    for s in (-1, 1):
        x = s * SIDE
        steel((x, foot, PR), (x, foot, back), 0.03)
        steel((x, 0, back), (x, TOP - 0.02, back), 0.028, True)
        steel((x, TOP - 0.03, PR), (x, TOP - 0.03, back), 0.02)
        steel((x, foot, back - 0.05), (x, foot, back + 0.05), 0.045, True)
    steel((-SIDE, foot, back), (SIDE, foot, back), 0.03)
    for x in np.linspace(-SIDE, SIDE, 5)[1:-1]:                          # weights that keep the frame down
        steel((x - 0.16, foot + 0.005, back), (x + 0.16, foot + 0.005, back), 0.05, True)
    return m.build(weld=True)

bell = lambda t: math.sin(math.pi * min(1, max(0, t)))
def hang(x, y, z):
    """Where a point of a tightly drawn box hangs, and how free the net is there. x across, y up, z back."""
    across = 1 - (x / SIDE) ** 2
    t, h = (z - PR) / (D - PR), y / TOP
    roof, rear, side = y >= TOP - 1e-6, z >= D - 1e-6, abs(x) >= SIDE - 1e-6
    droop = 0.11 * across * (h ** 4) * t ** 2            # the top edge at the back is only a cord between the uprights
    free = 0.0
    if rear: free = min(1, across * 1.3) * (math.sin(math.pi * h) if h < 0.5 else 1 - 0.45 * (2 * h - 1) ** 2)
    elif roof: free = min(1, across * 1.3) * (0.55 * t + 0.35 * bell(t))
    elif side: free = 0.6 * bell(t) * bell(h)
    if roof: y -= 0.15 * bell(t) * (0.35 + 0.65 * across)
    if rear: z += 0.17 * across * bell(h ** 0.8)
    if side: x += math.copysign(0.07 * bell(t) * bell(h), x)
    return core(x, max(y - droop, 0.01), z), min(1, max(0, free))

def net():
    m = Mesh('SM_GoalNet')
    def sheet(f, nu, nv, lu, lv, flip=False):
        P = [[hang(*f(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
        for i in range(nu):
            for j in range(nv):
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                if flip: q.reverse()
                m.poly([P[a][b][0] for a, b in q], [(a / nu * lu / TILE, b / nv * lv / TILE) for a, b in q], 'M_Net',
                       [(P[a][b][1], 0, 0, 1) for a, b in q], smooth=True)
    # Whole cells of 12 cm on every sheet, so the cords meet at the edges.
    lx, ly, lz = 62 * 0.12, 21 * 0.12, 16 * 0.12
    nx, ny, nz = 30, 10, 8
    sheet(lambda u, v: (SIDE * (2 * u - 1), TOP * v, D), nx, ny, lx, ly)
    sheet(lambda u, v: (SIDE * (2 * u - 1), TOP, PR + (D - PR) * v), nx, nz, lx, lz, True)
    sheet(lambda u, v: (-SIDE, TOP * v, PR + (D - PR) * u), nz, ny, lz, ly)
    sheet(lambda u, v: (SIDE, TOP * v, PR + (D - PR) * u), nz, ny, lz, ly, True)
    return m.build(weld=True)

def ball(name, n):
    """A sphere made of a cube's six faces, each with its own cell of T_Ball_M."""
    m = Mesh(name)
    t = np.linspace(-1, 1, n + 1)
    for f in range(len(FACES)):
        for i in range(n):
            for j in range(n):
                q = [(t[i], t[j]), (t[i + 1], t[j]), (t[i + 1], t[j + 1]), (t[i], t[j + 1])]
                pts = [tuple(direction(f, a, b) * BALL) for a, b in q]
                m.poly(pts, [cell_uv(f, a, b) for a, b in q], 'M_Ball', smooth=True)
    return m.build(weld=True)

if __name__ == '__main__':
    reset()
    for ob in (frame(), net(), ball('SM_Ball', 11), ball('SM_Ball_LOD1', 5)): export(ob)
