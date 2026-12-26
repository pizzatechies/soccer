import os, re, unittest
import numpy as np
from PIL import Image
from glb import Glb, ART, TEXTURES

def core(name):
    with open(os.path.join(ART, '..', '..', 'src', 'core', name), encoding='utf8') as f: return f.read()
def pitch(key): return float(re.search(rf'\b{key}: (-?[\d.]+)', core('pitch.ts')).group(1)) * 100
def tex(n):
    with Image.open(os.path.join(TEXTURES, n + '.png')) as i: return np.asarray(i).astype(float) / 255

class GoalAndBall(unittest.TestCase):
    def test_posts_and_bar_are_where_the_ball_hits_them(self):
        hw, h, r = pitch('goalHalfWidth'), pitch('goalHeight'), pitch('postRadius')
        lo, hi = Glb('SM_GoalFrame').bounds('M_Goal_White')
        np.testing.assert_allclose(lo, (0, -hw - 2 * r, 0), atol=0.3)
        np.testing.assert_allclose(hi, (2 * r, hw + 2 * r, h + 2 * r), atol=0.3)

    def test_nothing_of_the_frame_stands_in_the_goal_mouth(self):
        hw, h = pitch('goalHalfWidth'), pitch('goalHeight')
        p = Glb('SM_GoalFrame').points()
        inside = (abs(p[:, 1]) < hw - 1) & (p[:, 2] < h - 1) & (p[:, 2] > 8) & (p[:, 0] < pitch('netDepth') - 10)
        self.assertEqual(inside.sum(), 0)

    def test_net_hangs_from_the_frame_to_the_depth_the_rules_use(self):
        lo, hi = Glb('SM_GoalNet').bounds()
        d, hw = pitch('netDepth'), pitch('goalHalfWidth')
        self.assertTrue(d <= hi[0] <= d + 20 and lo[0] >= 0)
        self.assertTrue(hw <= hi[1] <= hw + 25)
        self.assertTrue(-1 <= lo[2] <= 3)

    def test_net_is_free_in_the_middle_and_held_at_the_edges(self):
        for _, p, _, attr in Glb('SM_GoalNet').parts():
            free = attr('COLOR_0')[:, 0]
            back = p[:, 0] > pitch('netDepth') - 1
            middle = back & (abs(p[:, 1]) < 100) & (abs(p[:, 2] - 120) < 40)
            self.assertGreater(free[middle].min(), 0.6)
            self.assertLess(free[p[:, 0] < 10].max(), 0.05)

    def test_net_tiles(self):
        t = tex('T_Net_M')[..., 0]
        for axis in (0, 1):
            np.testing.assert_allclose(np.take(t, 0, axis), np.take(t, -1, axis), atol=0.35)
        self.assertTrue(0.08 < t.mean() < 0.3, t.mean())

    def test_ball_is_a_round_ball_of_the_right_size(self):
        for n in ('SM_Ball', 'SM_Ball_LOD1'):
            r = np.linalg.norm(Glb(n).points(), axis=1)
            self.assertAlmostEqual(r.max(), pitch('ballRadius'), delta=0.05)
            self.assertGreater(r.min(), pitch('ballRadius') * 0.985)

    def test_the_ball_and_posts_show_their_outside(self):
        """One-sided materials hide faces seen from behind. glb.py's frame is a mirror image, hence the minus."""
        def outward(name, mat, middle):
            for m, p, tri, attr in Glb(name).parts():
                if m != mat: continue
                a, b, c = (p[tri[:, k]] for k in range(3))
                face, out = -np.cross(b - a, c - a), (a + b + c) / 3
                out = out - middle(out)
                self.assertGreater((face * out).sum(1).min(), 0, name)
                self.assertGreater((attr('NORMAL')[:, [0, 2, 1]] * (p - middle(p))).sum(1).min(), 0, name)
        for n in ('SM_Ball', 'SM_Ball_LOD1'): outward(n, 'M_Ball', lambda q: 0 * q)
        r, side = pitch('postRadius'), pitch('goalHalfWidth') + pitch('postRadius')
        top = pitch('goalHeight') + r
        def pipe(q):
            """The nearest point on the line through the posts and the bar."""
            post = np.stack([np.full(len(q), r), np.sign(q[:, 1]) * side, np.clip(q[:, 2], 0, top)], 1)
            bar = np.stack([np.full(len(q), r), np.clip(q[:, 1], -side, side), np.full(len(q), top)], 1)
            near = np.linalg.norm(q - post, axis=1) < np.linalg.norm(q - bar, axis=1)
            return np.where(near[:, None], post, bar)
        outward('SM_GoalFrame', 'M_Goal_White', pipe)

    def test_every_ball_skin_has_its_pattern(self):
        skins = set(re.findall(r"pattern: '(\w+)'", core('balls.ts')))
        self.assertEqual(skins, {'panels', 'stripes', 'spots', 'swirl'}, 'a new pattern needs a channel in T_Ball_M')
        m = tex('T_Ball_M')
        self.assertEqual(m.shape[2], 4)
        cells = m[:, :1536]
        for k, name in enumerate(('panels', 'stripes', 'spots', 'swirl')):
            with self.subTest(pattern=name): self.assertTrue(0.08 < cells[..., k].mean() < 0.65, cells[..., k].mean())

if __name__ == '__main__': unittest.main()
