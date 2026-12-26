import json, os, re, unittest
import numpy as np
from PIL import Image
from glb import Glb, ART, MESHES, TEXTURES
from test_basics import names

def manifest():
    with open(os.path.join(ART, 'manifest.json'), encoding='utf8') as f: return json.load(f)
def readme():
    with open(os.path.join(ART, 'README.md'), encoding='utf8') as f: return f.read()

class Manifest(unittest.TestCase):
    def test_lists_every_file_and_no_other(self):
        m = manifest(); files = [f for q in m['meshes'] for f in q['files']]
        self.assertEqual(sorted(files), names(MESHES, '.glb')); self.assertEqual(len(files), len(set(files)))
        self.assertEqual(sorted(t['name'] for t in m['textures']), names(TEXTURES, '.png'))
        for n in m['data']: self.assertTrue(os.path.exists(os.path.join(ART, 'Export', n)), n)

    def test_levels_of_detail_get_lighter(self):
        for q in manifest()['meshes']:
            tris = [Glb(f).triangles() for f in q['files']]
            self.assertEqual(tris, sorted(tris, reverse=True), q['name']); self.assertEqual(tris, q['triangles'], q['name'])
            self.assertEqual(len(q['screenSizes']), len(tris), q['name']); self.assertEqual(q['screenSizes'], sorted(q['screenSizes'], reverse=True), q['name'])

    def test_names_each_material_and_the_readme_says_how_to_make_it(self):
        text = readme(); m = manifest(); textures = {t['name'] for t in m['textures']}; recipes = {r['name']: r for r in m['materials']}; used = set()
        for q in m['meshes']:
            real = {mat for f in q['files'] for mat in Glb(f).materials()}
            self.assertEqual(set(q['materials']), real, q['name']); used |= real
        self.assertEqual(set(recipes), used)
        for n, r in recipes.items():
            self.assertRegex(text, rf'`{n}`', n); self.assertIn(r['blend'], ('Opaque', 'Masked', 'Translucent', 'Additive'), n)
            for t in r['textures']: self.assertIn(t, textures, n)
        self.assertEqual({t for r in m['materials'] for t in r['textures']} | {t for t in textures if t in m['spare']}, textures, 'a texture nothing uses')

    def test_says_how_to_import_each_texture(self):
        for t in manifest()['textures']:
            with Image.open(os.path.join(TEXTURES, t['name'] + '.png')) as i: self.assertEqual((t['size'], t['alpha']), (list(i.size), 'A' in i.getbands()), t['name'])
            self.assertEqual(t['sRGB'], t['name'].endswith('_BC'), t['name'])
            self.assertEqual(t['compression'], 'Normalmap' if t['name'].endswith('_N') else 'Default' if t['sRGB'] else 'Masks', t['name'])

    def test_puts_things_where_the_rules_expect_them(self):
        at = {q['name']: q['place'] for q in manifest()['meshes']}
        self.assertEqual([p['at'] for p in at['SM_GoalFrame']], [[0, 0, 0], [-10500, 0, 0]]); self.assertEqual([p['yaw'] for p in at['SM_GoalFrame']], [0, 180])
        self.assertEqual(at['SM_GoalFrame'], at['SM_GoalNet']); self.assertEqual(len(at['SM_FloodlightTower']), 8)
        for i in range(1, 13): self.assertEqual(at[f'SM_Bowl_{i:02d}'], [dict(at=[0, 0, 0], yaw=0)]); self.assertEqual(at[f'SM_Bowl_{i:02d}'], at[f'SM_Crowd_{i:02d}'])
        inside = Glb('SM_Pitch').bounds(); field = [p['at'] for p in at['SM_GoalFrame']]
        for p in field: self.assertTrue((np.array(p[:2]) >= inside[0][:2]).all() and (np.array(p[:2]) <= inside[1][:2]).all())
        for p in at['SM_FloodlightTower']: self.assertFalse((np.array(p['at'][:2]) >= inside[0][:2]).all() and (np.array(p['at'][:2]) <= inside[1][:2]).all(), 'a tower on the pitch')

    def test_every_face_and_club_points_at_real_files(self):
        m = manifest(); meshes = {q['name'] for q in m['meshes']}; textures = {t['name'] for t in m['textures']}
        with open(os.path.join(ART, 'Export', 'players.json'), encoding='utf8') as f: faces = json.load(f)['faces']
        for f in faces: self.assertIn(f['mesh'], meshes); self.assertIn(f['head'], textures); self.assertIn(f['eyes'], textures); self.assertRegex(f['skin'] + f['hairColour'], r'^(#[0-9A-F]{6}){2}$')

if __name__ == '__main__': unittest.main()
