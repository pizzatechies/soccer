import glob, os, unittest
import numpy as np
from PIL import Image
from glb import Glb, MESHES, TEXTURES

# Triangles allowed per file: a phone draws the bowl, crowd, goal, ball and up to 22 players at once.
BUDGET = {'SM_AxisCheck': 40, 'SM_Pitch': 1200, 'SM_PitchLines': 1600, 'SM_GrassPatch_LOD0': 7000, 'SM_GrassPatch_LOD1': 1200, 'SM_GrassPatch_LOD2': 400,
          'SM_GoalFrame': 1100, 'SM_GoalNet': 1700, 'SM_Ball': 1600, 'SM_Ball_LOD1': 400,
          **{f'SM_Bowl_{i:02d}': 2000 for i in range(1, 13)}, **{f'SM_Crowd_{i:02d}': 6000 for i in range(1, 13)}, **{f'SK_{n}{l}': b for n in ('Player', 'Keeper') for l, b in (('', 27000), ('_LOD1', 9500), ('_LOD2', 3000), ('_LOD3', 900))},
          **{f'SK_Head_{k:02d}{l}': b for k in range(1, 9) for l, b in (('', 22000), ('_LOD1', 8000), ('_LOD2', 2000), ('_LOD3', 350))}, 'SM_AdBoards': 700, 'SM_FloodlightTower': 2200, 'SM_LightBeam': 100, 'SM_Flag': 160, 'SM_Sky': 800}

def names(folder, ext): return sorted(os.path.splitext(os.path.basename(f))[0] for f in glob.glob(os.path.join(folder, '*' + ext)))

class Basics(unittest.TestCase):
    def test_axis_check_has_a_different_size_along_each_axis(self):
        lo, hi = Glb('SM_AxisCheck').bounds()
        np.testing.assert_allclose(lo, (0, 0, 0), atol=0.01)
        np.testing.assert_allclose(hi, (100, 200, 300), atol=0.01)

    def test_every_mesh_has_named_materials_uvs_and_normals(self):
        for n in names(MESHES, '.glb'):
            for mat, p, tri, attr in Glb(n).parts():
                with self.subTest(mesh=n, material=mat):
                    self.assertTrue(mat and mat != 'Default')
                    self.assertIsNotNone(attr('TEXCOORD_0'))
                    self.assertIsNotNone(attr('NORMAL'))
                    self.assertTrue(np.isfinite(p).all())

    def test_triangle_budgets(self):
        for n in names(MESHES, '.glb'):
            with self.subTest(mesh=n):
                self.assertIn(n, BUDGET, 'give this mesh a budget')
                self.assertLessEqual(Glb(n).triangles(), BUDGET[n])

    def test_textures_are_powers_of_two_and_at_most_2048(self):
        for n in names(TEXTURES, '.png'):
            with self.subTest(texture=n):
                self.assertRegex(n, r'^T_\w+_(BC|N|M)$')
                with Image.open(os.path.join(TEXTURES, n + '.png')) as i: size = i.size
                for s in size:
                    self.assertLessEqual(s, 2048)
                    self.assertEqual(s & (s - 1), 0)

if __name__ == '__main__': unittest.main()
