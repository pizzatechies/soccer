"""
The crowd: one upright card per fan, standing on the steps of each section of the bowl.

  blender -b --factory-startup --python crowd.py

UV: the fan's standing picture; the material adds 0.5 to V for the cheering one. Vertex colour: R picks the shirt's
colour, G is how bright the fan is (darker under the upper tier), B is when they move.
"""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stadium_frame as F
from common import Mesh, export, reset
from crowd_frame import ACROSS, CARD_H, CARD_W, DOWN, PEOPLE

GAP = 0.64                       # metres between neighbours

def crowd(i):
    m = Mesh(f'SM_Crowd_{i + 1:02d}')
    r = random.Random(77 + i)
    last = None
    for T in (F.LOWER, F.UPPER):
        for k in range(T['rows']):
            d, z = F.row(T, k)
            d += 0.42
            L = F.length(i, d)
            n = int(L / GAP)
            shade = 1.0
            if T is F.LOWER: shade = 1 - 0.45 * max(0, (k - 12) / 7) ** 1.4
            for q in range(n):
                t = (q + 0.5 + r.uniform(-0.18, 0.18)) / n
                if any(abs(t - a) * L < F.AISLE / 2 + 0.28 for a in F.aisle_places(i)) or r.random() < 0.05: continue
                at = F.place(i, t)
                x, y = F.xy(at, d + r.uniform(-0.05, 0.05))
                turn = math.radians(at[2] + r.uniform(-9, 9))
                s = (-math.sin(turn), math.cos(turn))
                size = r.uniform(0.96, 1.05)
                w, h = CARD_W * size / 2, CARD_H * size
                who = r.randrange(PEOPLE)
                while who == last: who = r.randrange(PEOPLE)
                last = who
                u, v = (who % ACROSS) / ACROSS, 1 - (who // ACROSS + 1) / DOWN
                e = 0.6 / 2048
                u0, u1 = u + e, u + 1 / ACROSS - e
                if r.random() < 0.5: u0, u1 = u1, u0
                v0, v1 = v + e, v + 1 / DOWN - e
                pts = [(x + s[0] * w, y + s[1] * w, z), (x - s[0] * w, y - s[1] * w, z), (x - s[0] * w, y - s[1] * w, z + h), (x + s[0] * w, y + s[1] * w, z + h)]
                pts = [(a, -b, c) for a, b, c in pts]
                m.poly(pts[::-1], [(u1, v1), (u0, v1), (u0, v0), (u1, v0)], 'M_Crowd', (r.random(), min(1, shade * r.uniform(0.72, 1.0)), r.random(), 1))
    return m.build()

if __name__ == '__main__':
    reset()
    for i in range(12): export(crowd(i))
