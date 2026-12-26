import os, sys, unittest
import numpy as np
from PIL import Image
from glb import Glb, ART, TEXTURES
sys.path.insert(0, os.path.join(ART, 'Source'))
import stadium_frame as F

BOWL = [f'SM_Bowl_{i:02d}' for i in range(1, 13)]
def tex(n):
    with Image.open(os.path.join(TEXTURES, n + '.png')) as i: return np.asarray(i).astype(float) / 255
def beyond(p):
    """How far each point is outside the pitch's lines, in cm."""
    return np.hypot(np.maximum(0, np.maximum(p[:, 0], -10500 - p[:, 0])), np.maximum(0, abs(p[:, 1]) - 3400))
def facing(name, eye, materials=None):
    """The share of the area whose front looks toward eye. glb.py's frame is a mirror image, hence the minus."""
    good = total = 0.0
    for mat, p, tri, _ in Glb(name).parts():
        if materials and mat not in materials: continue
        a, b, c = (p[tri[:, k]] for k in range(3))
        n = -np.cross(b - a, c - a)
        size = np.linalg.norm(n, axis=1)
        good += size[(n * (np.array(eye) - a)).sum(1) > 0].sum(); total += size.sum()
    return good / total

class Stadium(unittest.TestCase):
    def test_nothing_stands_near_the_pitch(self):
        for n in BOWL: self.assertGreater(beyond(Glb(n).points()).min(), 800, n)
        boards = Glb('SM_AdBoards').points()
        self.assertGreater(beyond(boards).min(), 300)
        behind_goal = abs(boards[:, 1]) < 500
        self.assertGreater(np.minimum(abs(boards[behind_goal, 0]), abs(boards[behind_goal, 0] + 10500)).min(), 350)

    def test_the_twelve_sections_join(self):
        sets = [{tuple(q) for q in np.round(Glb(n).points(), 0).astype(int)} for n in BOWL]
        for i in range(12):
            with self.subTest(section=BOWL[i]):
                self.assertGreater(len(sets[i] & sets[(i + 1) % 12]), 70)

    def test_the_stands_are_as_high_and_wide_as_planned(self):
        lo = np.min([Glb(n).bounds()[0] for n in BOWL], 0)
        hi = np.max([Glb(n).bounds()[1] for n in BOWL], 0)
        self.assertTrue(2150 < hi[2] < 2500, hi[2])
        self.assertAlmostEqual(lo[2], 0, delta=1)
        self.assertAlmostEqual(-lo[1], hi[1], delta=1)
        self.assertAlmostEqual((lo[0] + hi[0]) / 2, F.CX * 100, delta=1)

    def test_everything_shows_its_front_to_the_pitch(self):
        middle = (F.CX * 100, 0, 150)
        for n in BOWL: self.assertGreater(facing(n, (F.CX * 100, 0, 6000), {'M_Stand', 'M_Aisle', 'M_Wall', 'M_Concourse'}), 0.93, n)
        self.assertGreater(facing('SM_Sky', middle), 0.99)
        self.assertGreater(facing('SM_AdBoards', middle, {'M_AdBoard'}), 0.99)

    def test_towers_stand_outside_the_bowl_and_light_the_pitch(self):
        outer = np.concatenate([Glb(n).points()[:, :2] for n in BOWL]) / 100
        for x, y, yaw in F.TOWERS:
            self.assertGreater(np.linalg.norm(outer - (x, y), axis=1).min(), 1.8)
            c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw))
            self.assertGreater(c * (F.CX - x) + s * (0 - y), 0, 'it faces away')
        for mat, p, _, attr in Glb('SM_FloodlightTower').parts():
            if mat != 'M_Lamp': continue
            n = attr('NORMAL')[:, [0, 2, 1]]
            self.assertGreater(n[:, 0].min(), 0.8)
            self.assertLess(n[:, 2].max(), -0.2)
            self.assertAlmostEqual(p[:, 2].mean() / 100, F.LAMP_Z, delta=0.6)

    def test_flag_is_held_at_the_pole(self):
        for mat, p, _, attr in Glb('SM_Flag').parts():
            if mat != 'M_Flag': continue
            free = attr('COLOR_0')[:, 0]
            self.assertLess(free[p[:, 1] < p[:, 1].min() + 1].max(), 0.02)
            self.assertGreater(free[p[:, 1] > p[:, 1].max() - 1].min(), 0.9)

    def test_sky_and_boards_meet_themselves(self):
        sky = tex('T_NightSky_BC')
        self.assertLess(abs(sky[:, 0] - sky[:, -1]).mean(), 0.012)
        self.assertLess(sky[: sky.shape[0] // 2].mean(), 0.16, 'the sky is night')
        for n in ('T_Boards_BC', 'T_Concourse_BC', 'T_Stand_BC'):
            t = tex(n)
            self.assertLess(abs(t[:, 0] - t[:, -1]).mean(), 0.05, n)

if __name__ == '__main__': unittest.main()
