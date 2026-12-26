import json, os, re, sys, unittest
import numpy as np
from PIL import Image
from glb import Glb, ART, TEXTURES

LODS = ('', '_LOD1', '_LOD2', '_LOD3')
BODIES = [n + l for n in ('SK_Player', 'SK_Keeper') for l in LODS]
FACES = [f'{k:02d}' for k in range(1, 9)]
HEADS = [f'SK_Head_{k}{l}' for k in FACES for l in LODS]
MANNEQUIN = ['root', 'pelvis', 'spine_01', 'spine_02', 'spine_03', 'neck_01', 'head'] + [f'{b}_{s}' for s in 'lr' for b in
             ('clavicle', 'upperarm', 'lowerarm', 'hand', 'thigh', 'calf', 'foot', 'ball', 'thumb_01', 'index_01', 'middle_01', 'ring_01', 'pinky_01')]
def tex(n):
    with Image.open(os.path.join(TEXTURES, n + '.png')) as i: return np.asarray(i).astype(float) / 255
def kits():
    with open(os.path.join(ART, 'Export', 'kits.json'), encoding='utf8') as f: return json.load(f)
def light(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return float(np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4) @ (0.2126, 0.7152, 0.0722))
def contrast(a, b):
    a, b = sorted((light(a), light(b)))
    return (b + 0.05) / (a + 0.05)

def players():
    with open(os.path.join(ART, 'Export', 'players.json'), encoding='utf8') as f: return json.load(f)['faces']

class Players(unittest.TestCase):
    def test_skeleton_has_the_mannequins_bones(self):
        for n in BODIES + HEADS:
            g = Glb(n)
            joints = {g.j['nodes'][k]['name'] for k in g.j['skins'][0]['joints']}
            self.assertFalse(set(MANNEQUIN) - joints, n)

    def test_weights_add_up(self):
        for n in BODIES + HEADS:
            for mat, p, _, attr in Glb(n).parts():
                w = attr('WEIGHTS_0').astype(float)
                np.testing.assert_allclose(w.sum(1), 1, atol=0.01, err_msg=f'{n} {mat}')
                self.assertIsNone(attr('WEIGHTS_1'), 'phones use four bones per point')

    def test_size_and_stance(self):
        for k in FACES: self.assertTrue(172 < Glb(f'SK_Head_{k}').bounds('M_Head')[1][2] < 192, k)
        for n in BODIES:
            lo, hi = Glb(n).bounds()
            self.assertAlmostEqual(lo[2], 0, delta=0.8, msg=n)
            self.assertAlmostEqual(lo[0], -hi[0], delta=3, msg=n)

    def test_the_player_faces_plus_y_as_the_mannequin_does(self):
        self.assertGreater(Glb('SK_Head_01').points('M_Eye')[:, 1].mean(), 5)
        toes = Glb('SK_Player').points('M_Kit'); toes = toes[toes[:, 2] < 8]
        self.assertGreater(toes[:, 1].max(), abs(toes[:, 1].min()) * 1.3)

    def test_every_head_fits_the_collar(self):
        """The neck runs down inside the shirt, all the way round, so that no gap shows."""
        shirt = Glb('SK_Player').points('M_Kit'); shirt = shirt[shirt[:, 2] > 135]
        for k in FACES:
            neck = Glb(f'SK_Head_{k}').points('M_Head'); mid = neck[abs(neck[:, 2] - 155) < 2][:, :2].mean(0)
            way = lambda p: np.floor((np.arctan2(p[:, 1] - mid[1], p[:, 0] - mid[0]) + np.pi) / (2 * np.pi) * 12).astype(int) % 12
            near = shirt[np.hypot(*(shirt[:, :2] - mid).T) < 11]
            for i in range(12):
                collar = near[way(near) == i][:, 2].max(); self.assertLess(neck[way(neck) == i][:, 2].min(), collar - 1.5, (k, i))

    def test_faces_are_different_people(self):
        """The same point of two faces lies 2 mm apart on average, and 6 mm where they differ most: noses, jaws, cheeks."""
        p = {k: Glb(f'SK_Head_{k}').points('M_Head') for k in FACES}
        for i in FACES:
            for j in FACES:
                if i < j:
                    front = (p[i][:, 2] > 158) & (p[i][:, 1] > 4); d = np.linalg.norm(p[i] - p[j], axis=1)[front]
                    self.assertGreater(d.mean(), 0.2, (i, j)); self.assertGreater(d.max(), 0.6, (i, j))

    def test_heads_have_everything_a_face_needs(self):
        for k, f in zip(FACES, players()):
            want = {'M_Head', 'M_Eye', 'M_Cornea', 'M_Teeth', 'M_Lash', 'M_Brow'} | ({'M_Hair'} if f['hair'] else set())
            self.assertEqual(set(Glb(f'SK_Head_{k}').materials()), want, k)

    def test_hems_stay_on_the_inside_of_the_cloth(self):
        """A hem folded back on a tube with deep folds: nothing of it comes through to the outside."""
        sys.path.insert(0, os.path.join(ART, 'Source')); import player_mesh
        r = lambda a, z: .10 + .012 * np.sin(9 * a + 25 * z)
        n, rows = 90, 12; a = np.arange(n) * 2 * np.pi / n; z = np.arange(rows) * .006
        v = np.array([(r(t, h) * np.cos(t), r(t, h) * np.sin(t), h) for h in z for t in a])
        f = np.array([[j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i] for j in range(rows - 1) for i in range(n)])
        none = np.zeros((len(f), 4, 2)); out, faces, *_ = player_mesh.rim(v, f, none, none, np.ones((len(v), 1)))
        hem = faces[len(f):]; self.assertEqual(len(hem), 2 * n)
        for t in (.25, .5, 1):                                       # across every strip of the hem, from its edge to its inner side
            p = (out[hem[:, 0]] * (1 - t) + out[hem[:, 3]] * t + out[hem[:, 1]] * (1 - t) + out[hem[:, 2]] * t) / 2
            self.assertLess((np.hypot(p[:, 0], p[:, 1]) - r(np.arctan2(p[:, 1], p[:, 0]), p[:, 2])).max(), 0, t)

    def test_every_part_of_the_kit_says_what_it_is(self):
        want = {'SK_Player': {(1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, 0)}, 'SK_Keeper': {(1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, 0), (1, 1, 0)}}
        for n in BODIES:
            for mat, p, _, attr in Glb(n).parts():
                if mat == 'M_Kit': self.assertEqual({tuple(int(round(x)) for x in c[:3]) for c in attr('COLOR_0')}, want[n[:9]], n)

    def test_cloth_stays_outside_the_body(self):
        """No point of the shirt lies deeper than the body's own outline at that height."""
        shirt = [(p, attr('COLOR_0')) for m, p, _, attr in Glb('SK_Player').parts() if m == 'M_Kit'][0]
        p = shirt[0][(shirt[1][:, 0] > .5) & (shirt[1][:, 1] < .5)]
        belly = p[(abs(p[:, 2] - 108) < 2) & (abs(p[:, 0]) < 25)]
        self.assertTrue(28 < np.ptp(belly[:, 0]) < 46, np.ptp(belly[:, 0]))
        self.assertTrue(20 < np.ptp(belly[:, 1]) < 36, np.ptp(belly[:, 1]))

    def test_the_number_sits_on_the_back(self):
        for mat, p, _, attr in Glb('SK_Player').parts():
            if mat != 'M_Kit': continue
            uv = attr('TEXCOORD_1')
            on = ((uv > 0) & (uv < 1)).all(1)
            self.assertGreater(on.sum(), 40)
            self.assertLess(p[on, 1].max(), 2)
            self.assertTrue(105 < p[on, 2].min() and p[on, 2].max() < 152, (p[on, 2].min(), p[on, 2].max()))
            # Seen from behind, the number reads left to right: the player's left is the viewer's left.
            left = p[on, 0] > 5
            self.assertLess(uv[on][left, 0].max(), 0.5)

    def test_no_skin_hides_under_the_kit(self):
        for n in BODIES + HEADS:
            for m in ('M_Body', 'M_Head'):
                if m not in Glb(n).materials(): continue
                p = Glb(n).points(m)
                self.assertEqual(((abs(p[:, 0]) < 16) & (p[:, 2] > 85) & (p[:, 2] < 135)).sum(), 0, n)

    def test_the_face_can_talk_and_blink(self):
        for k in FACES:
            for l in LODS[:2]:
                names = {t for m in Glb(f'SK_Head_{k}{l}').j['meshes'] for t in m.get('extras', {}).get('targetNames', [])}
                self.assertEqual(names, {'Talk_Open', 'Talk_Smile', 'Blink', 'Brow_Up'}, k + l)

    def test_skin_pictures_carry_no_label(self):
        """The photo pack prints its web address in a corner of every sheet."""
        for k in FACES:
            a = tex(f'T_Head_{k}_BC')[:, :, :3]
            self.assertEqual(a.shape[:2], (2048, 1024))
            self.assertLess(a[1760:2048, 0:60].std(axis=(0, 1)).max(), 0.02, k)

    def test_every_picture_a_player_needs_is_there(self):
        for f in players():
            for n in (f['head'], f['eyes'], 'T_Head_N', 'T_Pores_N', 'T_Body_BC', 'T_Body_N', 'T_Hair_M', 'T_BrowLash_M', 'T_Teeth_BC', 'T_Kit_M', 'T_Kit_N', 'T_Knit_N', 'T_Print_M', 'T_Badges_BC'):
                self.assertTrue(os.path.exists(os.path.join(TEXTURES, n + '.png')), n)

    def test_folds_are_in_the_shirt(self):
        n = tex('T_Kit_N'); h, w = n.shape[:2]
        shirt = n[int(.05 * h):int(.50 * h), int(.03 * w):int(.55 * w), :2]
        self.assertTrue(0.02 < shirt.std() < 0.16, shirt.std())
        self.assertAlmostEqual(shirt.mean(), 0.5, delta=0.03)

    def test_kits_match_the_clubs(self):
        with open(os.path.join(ART, '..', '..', 'src', 'core', 'match', 'club.ts'), encoding='utf8') as f: text = f.read()
        clubs = re.findall(r"c\('([^']+)', '(\w+)', '\w*', '(#\w+)', '(#\w+)', '(#\w+)', '(#\w+)', [\d.]+(?:, '(#\w+)')?\)", text)
        self.assertEqual(len(clubs), 16)
        k = {c['id']: c for c in kits()['clubs']}
        self.assertEqual(len(k), 16)
        for name, code, shirt, trim, shorts, keeper, stripes in clubs:
            with self.subTest(club=name):
                c = k[code]
                self.assertEqual((c['name'], c['shirt'], c['trim'], c['shorts'], c['stripes'], c['keeperShirt']), (name, shirt, trim, shorts, stripes, keeper))

    def test_every_number_can_be_read(self):
        for c in kits()['clubs']:
            with self.subTest(club=c['name']):
                self.assertGreater(contrast(c['number'], c['shirt']), 2.0)
                self.assertGreater(contrast(c['keeperNumber'], c['keeperShirt']), 2.0)
                if c['stripes']:
                    self.assertTrue(c['numberOutline'])
                    self.assertGreater(contrast(c['number'], c['numberOutline']), 3.0)

    def test_digits(self):
        m = tex('T_Numbers_M')
        for k in range(10):
            a = m[(k // 8) * 256:(k // 8 + 1) * 256, (k % 8) * 128:(k % 8 + 1) * 128]
            self.assertTrue(0.12 < a[..., 0].mean() < 0.55, k)
            self.assertGreater(a[..., 1].mean(), a[..., 0].mean())
            self.assertLess(max(a[:, 0, 1].max(), a[:, -1, 1].max()), 0.1)

if __name__ == '__main__': unittest.main()
