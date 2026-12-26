import os, re, unittest
import numpy as np
from PIL import Image
from glb import Glb, ART, TEXTURES

def field(key):
    """A number from the rules (src/core/match/field.ts)."""
    with open(os.path.join(ART, '..', '..', 'src', 'core', 'match', 'field.ts'), encoding='utf8') as f: t = f.read()
    return float(re.search(rf'\b{key}: (-?[\d.]+)', t).group(1)) * 100

def tex(n):
    with Image.open(os.path.join(TEXTURES, n + '.png')) as i: return np.asarray(i).astype(float)

class PitchTests(unittest.TestCase):
    def test_lines_mark_the_field_the_rules_use(self):
        lo, hi = Glb('SM_PitchLines').bounds()
        np.testing.assert_allclose([lo[0], hi[0]], [field('farGoalZ'), 0], atol=0.1)
        np.testing.assert_allclose([lo[1], hi[1]], [-field('halfWidth'), field('halfWidth')], atol=0.1)
        self.assertTrue(0.5 <= lo[2] <= hi[2] <= 3)

    def test_boxes_circle_and_spots_are_where_the_rules_put_them(self):
        p = Glb('SM_PitchLines').points()
        # The meshes are 2 cm wider than the paint on each side, for its ragged edge.
        has = lambda x, y: self.assertLess(np.hypot(p[:, 0] - x, p[:, 1] - y).min(), 3, (x, y))
        for end in (lambda x, y: (x, y), lambda x, y: (field('farGoalZ') - x, -y)):
            for s in (1, -1):
                has(*end(-field('boxDepth'), s * field('boxHalfWidth')))
                has(*end(-field('goalAreaDepth'), s * field('goalAreaHalfWidth')))
            spot = end(-field('penaltySpot'), 0)
            self.assertLess(np.hypot(p[:, 0] - spot[0], p[:, 1] - spot[1]).min(), 15)
        r = np.hypot(p[:, 0] - field('halfwayZ'), p[:, 1])
        self.assertGreater((abs(r - field('circleRadius')) < 3).sum(), 60)

    def test_pitch_covers_the_field_and_is_flat(self):
        lo, hi = Glb('SM_Pitch').bounds()
        self.assertTrue(lo[0] < field('farGoalZ') - 900 and hi[0] > 900 and hi[1] > 4000 and lo[1] < -4000)
        np.testing.assert_allclose([lo[2], hi[2]], 0, atol=0.01)

    def test_grass_and_line_textures_tile_without_a_seam(self):
        for n in ('T_Grass_BC', 'T_Grass_N', 'T_Grass_M', 'T_Line_M'):
            t = tex(n)
            for axis in (0, 1):
                if n == 'T_Line_M' and axis == 0: continue   # only repeats along the line
                with self.subTest(texture=n, axis=axis):
                    d = np.abs(np.diff(t, axis=axis)).mean()
                    seam = np.abs(np.take(t, 0, axis) - np.take(t, -1, axis)).mean()
                    self.assertLess(seam, d * 1.35)

    def test_grass_normals_point_up(self):
        n = tex('T_Grass_N')[..., :3] / 127.5 - 1
        self.assertGreater(n[..., 2].min(), 0)
        np.testing.assert_allclose(n[..., :2].mean((0, 1)), 0, atol=0.06)

    def test_grass_patch_gets_lighter_with_distance(self):
        t = [Glb(f'SM_GrassPatch_LOD{i}').triangles() for i in range(3)]
        self.assertTrue(t[0] > 3 * t[1] and t[1] > 2 * t[2], t)
        lo, hi = Glb('SM_GrassPatch_LOD0').bounds()
        self.assertTrue(2 < hi[2] < 4 and lo[2] > -1)

if __name__ == '__main__': unittest.main()
