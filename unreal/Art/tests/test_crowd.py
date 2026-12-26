import os, sys, unittest
import numpy as np
from PIL import Image
from glb import Glb, ART, TEXTURES
sys.path.insert(0, os.path.join(ART, 'Source'))
import stadium_frame as F
from crowd_frame import ACROSS, DOWN, PEOPLE

CROWD = [f'SM_Crowd_{i:02d}' for i in range(1, 13)]
def tex(n):
    with Image.open(os.path.join(TEXTURES, n + '.png')) as i: return np.asarray(i).astype(float) / 255
def cells(a):
    h, w = a.shape[0] // DOWN, a.shape[1] // ACROSS
    return [[a[r * h:(r + 1) * h, c * w:(c + 1) * w] for c in range(ACROSS)] for r in range(DOWN)]

class Crowd(unittest.TestCase):
    def test_every_cell_holds_one_whole_person(self):
        for r, line in enumerate(cells(tex('T_Crowd_BC')[..., 3])):
            for c, a in enumerate(line):
                with self.subTest(row=r, column=c):
                    self.assertTrue(0.10 < a.mean() < 0.45, a.mean())
                    self.assertLess(max(a[:, 0].mean(), a[:, -1].mean()), 0.06, 'an arm leaves the cell')
                    self.assertLess(a[0].mean(), 0.12)
                    self.assertGreater(a[-14:].max(), 0.5, 'the feet are on the ground')

    def test_cheering_people_reach_higher_and_wear_the_same(self):
        a, m = cells(tex('T_Crowd_BC')[..., 3]), cells(tex('T_Crowd_M'))
        higher = 0
        for i in range(PEOPLE):
            r, c = divmod(i, ACROSS)
            top = lambda q: np.argmax((q > 0.5).any(1))
            higher += top(a[r + DOWN // 2][c]) < top(a[r][c]) - 8
            for q in (r, r + DOWN // 2): self.assertGreater((m[q][c][..., 0] * a[q][c]).sum(), 400, (q, c))
        self.assertGreater(higher, PEOPLE * 0.9)

    def test_fans_stand_on_steps_and_off_the_stairways(self):
        steps = {round(z, 2): d for T in (F.LOWER, F.UPPER) for d, z in (F.row(T, k) for k in range(T['rows']))}
        for i, n in enumerate(CROWD):
            (_, p, tri, attr), = Glb(n).parts()
            cards = p.reshape(-1, 4, 3) / 100
            foot, mid = cards[:, :, 2].min(1), cards[:, :, :2].mean(1)
            d = np.array([F.distance(x, y) for x, y in mid])
            want = np.array([steps.get(round(z, 2), -99) for z in foot])
            self.assertGreater(want.min(), -99, f'{n}: a fan is not on a step')
            self.assertTrue(((d > want + 0.2) & (d < want + 0.8)).all(), n)
            for t in F.aisle_places(i):
                for T in (F.LOWER, F.UPPER):
                    for k in (0, T['rows'] - 1):
                        stair = F.xy(F.place(i, t), F.row(T, k)[0] + 0.42)
                        near = np.hypot(*(mid - stair).T)[abs(foot - F.row(T, k)[1]) < 0.01]
                        self.assertGreater(near.min(), F.AISLE / 2 + 0.2)

    def test_the_stands_are_full_and_each_fan_faces_the_pitch(self):
        total = 0
        for n in CROWD:
            (_, p, tri, attr), = Glb(n).parts()
            count = len(p) // 4
            total += count
            self.assertTrue(900 < count < 3000, (n, count))
            a, b, c = (p[tri[:, k]] for k in range(3))
            away = -np.cross(b - a, c - a)
            nearest = np.stack([np.clip(a[:, 0], -10000, -500), np.clip(a[:, 1], -2900, 2900)], 1)
            self.assertGreater((away[:, :2] * (nearest - a[:, :2])).sum(1).min(), 0, n)
            col = attr('COLOR_0')
            self.assertGreater(col[:, 0].std(), 0.2); self.assertGreater(col[:, 2].std(), 0.2)
            self.assertGreater(col[:, 1].min(), 0.25)
        self.assertGreater(total, 18000)

if __name__ == '__main__': unittest.main()
