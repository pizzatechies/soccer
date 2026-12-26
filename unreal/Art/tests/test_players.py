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

def teeth(name):
    """Each tooth, or row of teeth in the lighter heads: (points, triangles, how far Talk_Open moves the points). The gums are left out."""
    g = Glb(name)
    for m in g.j['meshes']:
        for q in m['primitives']:
            if g.j['materials'][q['material']]['name'] != 'M_Teeth': continue
            flip = lambda a: a.astype(float)[:, [0, 2, 1]] * 100
            p, tri = flip(g.read(q['attributes']['POSITION'])), g.read(q['indices']).reshape(-1, 3).astype(int)
            move = flip(g.read(q['targets'][m['extras']['targetNames'].index('Talk_Open')]['POSITION']))
            _, first, same = np.unique(p.round(3), axis=0, return_index=True, return_inverse=True); same = same.ravel(); tri = same[tri]; p, move = p[first], move[first]
            group = np.arange(len(p))
            while True:                                                     # points joined by triangles belong together
                new = group.copy(); low = group[tri].min(1)
                for i in range(3): np.minimum.at(new, tri[:, i], low)
                if (new == group).all(): break
                group = new
            for k in np.unique(group):
                on = np.flatnonzero(group == k); t = np.searchsorted(on, tri[group[tri[:, 0]] == k])
                if len(t) and np.ptp(p[on, 0]) < 1.4 or '_LOD1' in name: yield p[on], t, move[on]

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

    def test_teeth_stay_hard_when_the_mouth_opens(self):
        """The upper row belongs to the skull, the lower row turns with the jaw, and no tooth stretches."""
        for k in FACES:
            for l in LODS[:2]:
                up = down = 0
                for p, tri, move in teeth(f'SK_Head_{k}{l}'):
                    a, b, c = p[tri].transpose(1, 0, 2); q = p + move; d, e, g = q[tri].transpose(1, 0, 2)
                    stretch = max(abs(np.linalg.norm(x - y, axis=1) - np.linalg.norm(z - w, axis=1)).max() for x, y, z, w in ((a, b, d, e), (b, c, e, g), (c, a, g, d)))
                    self.assertLess(stretch, .03, k + l)
                    if move[:, 2].mean() < -.4: down += 1
                    else: up += 1; self.assertLess(abs(move).max(), .03, k + l)
                self.assertEqual(up, down, k + l); self.assertGreater(up, 0, k + l)

    def test_a_shout_shows_the_upper_teeth(self):
        """Straight on, 2.5 to 6.5 mm of the upper front teeth show below the lip when the mouth is wide open."""
        for k in FACES:
            g = Glb(f'SK_Head_{k}'); m = g.j['meshes'][0]; q = next(q for q in m['primitives'] if g.j['materials'][q['material']]['name'] == 'M_Head'); flip = lambda a: a.astype(float)[:, [0, 2, 1]] * 100
            p, tri = flip(g.read(q['attributes']['POSITION'])), g.read(q['indices']).reshape(-1, 3).astype(int)
            shut, p = p, p + flip(g.read(q['targets'][m['extras']['targetNames'].index('Talk_Open')]['POSITION']))
            up = min((t for t in teeth(f'SK_Head_{k}') if t[2][:, 2].mean() > -.4), key=lambda t: abs(t[0][:, 0].mean()))[0]; tip = up[up[:, 2].argmin()]
            face = p[tri]; a, b, c = face[:, 0], face[:, 1], face[:, 2]; side = lambda u, v, z: (v[:, 0] - u[:, 0]) * (z - u[:, 2]) - (v[:, 2] - u[:, 2]) * (tip[0] - u[:, 0])
            def hidden(z):
                """Is there skin in front of the tooth at this height?"""
                s = np.stack([side(a, b, z), side(b, c, z), side(c, a, z)]); on = ((s >= 0).all(0) | (s <= 0).all(0))
                return bool((face[on][..., 1].max(1) > tip[1] + .05).any()) if on.any() else False
            shows = next((z for z in np.arange(0, .8, .02) if hidden(tip[2] + z)), .8)
            self.assertTrue(.25 <= shows <= .65, (k, round(shows * 10, 1), 'mm'))

    def test_the_mouth_does_not_show_through_the_cheeks(self):
        """Seen from the front, shut or wide open, the lining beside the lips has skin in front of it."""
        for k in FACES:
            for l in LODS[:2]:
                g = Glb(f'SK_Head_{k}{l}'); m = g.j['meshes'][0]; q = next(q for q in m['primitives'] if g.j['materials'][q['material']]['name'] == 'M_Head'); flip = lambda a: a.astype(float)[:, [0, 2, 1]] * 100
                rest, tri, uv = flip(g.read(q['attributes']['POSITION'])), g.read(q['indices']).reshape(-1, 3).astype(int), g.read(q['attributes']['TEXCOORD_0'])
                move = flip(g.read(q['targets'][m['extras']['targetNames'].index('Talk_Open')]['POSITION'])); inside = (uv[tri][:, :, 0] > .95).all(1) & (uv[tri][:, :, 1] > .95).all(1)
                for p in (rest, rest + move):
                    skin, bag = p[tri[~inside]], p[tri[inside]].mean(1); skin = skin[(skin[..., 1].max(1) > 8)]; a, b, c = skin.transpose(1, 0, 2); worst = -99
                    for x, y, z in bag[(abs(bag[:, 0]) > 2.4) & (bag[:, 1] > bag[:, 1].max() - 4)]:
                        side = lambda u, v: (v[:, 0] - u[:, 0]) * (z - u[:, 2]) - (v[:, 2] - u[:, 2]) * (x - u[:, 0])
                        s = np.stack([side(a, b), side(b, c), side(c, a)]); on = (s >= 0).all(0) | (s <= 0).all(0); worst = max(worst, y - (skin[on][..., 1].mean(1).max() if on.any() else -99))
                    self.assertTrue(-99 < worst < 0, (k + l, worst))

    def test_the_mouth_is_dark_red_inside(self):
        """The lining takes its colour from one spot of the skin's picture. It must not be the skin's own colour, or a phone shows skin in there."""
        for k in FACES:
            for l in LODS[:2]:
                g = Glb(f'SK_Head_{k}{l}'); q = next(a for m, _, _, a in g.parts() if m == 'M_Head'); tri = next(t for m, _, t, _ in g.parts() if m == 'M_Head'); uv = q('TEXCOORD_0')[tri]
                spot = uv[(np.ptp(uv, axis=1).max(1) < 1e-4) & (uv[:, 0, 1] > .9)][:, 0]; self.assertGreater(len(spot), 20, k + l)
                a = tex(f'T_Head_{k}_BC'); c = a[int(spot[0, 1] * a.shape[0]), int(spot[0, 0] * a.shape[1]), :3]
                self.assertTrue(.12 < c[0] < .4 and max(c[1:]) < .5 * c[0], (k, c.round(2)))

    def test_front_teeth_are_not_spikes(self):
        """An incisor is nearly as wide at its biting edge as anywhere else."""
        for k in FACES:
            rows = [], []
            for q in teeth(f'SK_Head_{k}'): rows[int(q[2][:, 2].mean() < -.4)].append(q)
            front = [q for row in rows for q in sorted(row, key=lambda q: abs(q[0][:, 0].mean()))[:4]]
            self.assertEqual(len(front), 8, k)
            for p, tri, move in front:
                low, high = p[:, 2].min(), p[:, 2].max(); at = high - .15 * (high - low) if move[:, 2].mean() < -.4 else low + .15 * (high - low)
                x = []
                for i, j in ((0, 1), (1, 2), (2, 0)):
                    a, b = p[tri[:, i]], p[tri[:, j]]; cut = (a[:, 2] - at) * (b[:, 2] - at) < 0
                    x += list((a[cut] + (b[cut] - a[cut]) * ((at - a[cut, 2]) / (b[cut, 2] - a[cut, 2]))[:, None])[:, 0])
                self.assertGreater(np.ptp(x), .55 * np.ptp(p[:, 0]), k)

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
