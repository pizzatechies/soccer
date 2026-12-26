"""
The faces' textures: MakeHuman's CC0 photo skins mixed per face, with a beard and a hairline grown hair by hair, and a
shared relief of pores, lines and lips. T_Head_01..08_BC (alpha = roughness), T_Head_N, T_Pores_N, T_Body_BC.
"""
import sys
import numpy as np, cv2
from scipy.interpolate import LinearNDInterpolator
import body as B, faces as F, hair, mh_assets as M
from tex_common import save, smooth, fractal, normal_from_height, hexrgb

W, H = 1024, 2048
U0, U1, V0, V1 = 0.635, 1.0, 0.14, 0.83                     # the head's place on MakeHuman's sheet
SKINS = {'young_caucasian_male': 'young_lightskinned_male_diffuse', 'young_caucasian_male2': 'young_lightskinned_male_diffuse2', 'young_asian_male': 'young_lightskinned_male_diffuse3',
         'middleage_caucasian_male': 'middleage_lightskinned_male_diffuse', 'middleage_asian_male': 'middleage_lightskinned_male_diffuse2',
         'young_african_male': 'young_darkskinned_male_diffuse', 'middleage_african_male': 'middleage_darkskinned_male_diffuse'}
LIFT = {'young_african_male': 1.55, 'middleage_african_male': 1.5, 'young_caucasian_male': .92}
lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - 0.055)

def skin(name): return np.asarray(M.image(f'skins/{name}/{SKINS[name]}.png').convert('RGB')).astype(np.float32) / 255
def crop(a):
    h, w = a.shape[:2]
    c = a[round((1 - V1) * h):round((1 - V0) * h), round(U0 * w):round(U1 * w)]
    return cv2.resize(c, (W, H), interpolation=cv2.INTER_CUBIC)

class Map:
    """Where on the head each texel lies: height above the eyes, angle round the head, and the lips."""
    def __init__(self):
        b = B.Base(); v = b.shape({**F.FACES[0]['shape'], **F.BUILD}, 1.80)
        f, uv = b.faces['body'], b.uv[b.face_uv['body']]
        keep = (uv[..., 0] > 0.638).all(1) & (uv[..., 1] > 0.142).all(1)
        p, i = np.unique(b.face_uv['body'][keep], return_index=True)
        P, Q = v[f[keep].ravel()[i]], b.uv[p]
        eye = np.concatenate([v[np.unique(b.faces[f'helper-{s}-eye'])] for s in 'lr']).mean(0)
        x, y = np.meshgrid(np.linspace(U0, U1, W // 2), np.linspace(V1, V0, H // 2))
        g = LinearNDInterpolator(Q, P)(x, y).astype(np.float32)
        self.on = np.isfinite(g[..., 0]); g = np.nan_to_num(g)
        up = lambda a: cv2.resize(a.astype(np.float32), (W, H), interpolation=cv2.INTER_LINEAR)
        self.used = cv2.dilate(self.cover(b.uv[b.face_uv['body'][keep]]), np.ones((25, 25))) > 0
        self.x, self.y, self.z = (up(g[..., k]) for k in range(3))
        self.z -= eye[2]
        self.a = np.degrees(np.arctan2(np.abs(self.x), -(self.y - (eye[1] + 0.085))))
        from PIL import Image
        import os
        lips = np.asarray(Image.open(os.path.join(B.DATA, 'lips.jpg')).convert('L')).astype(np.float32) / 255
        self.lips = cv2.GaussianBlur(crop(lips), (0, 0), 3)
        q = self.lips > 0.5
        self.mouth, self.base = float(np.median(self.z[q])), 0.0
        yy, xx = np.nonzero(q); self.mouth_at = (xx.mean(), yy.mean())
        print('ART mouth is', round(self.mouth, 4), 'below the eyes, half as wide as', round(float(np.abs(self.x[q]).max()), 4))
        # which way is down, in texels: the beard and the hairs follow it
        gx, gy = cv2.Sobel(self.z, cv2.CV_32F, 1, 0, ksize=7), cv2.Sobel(self.z, cv2.CV_32F, 0, 1, ksize=7)
        n = np.hypot(gx, gy) + 1e-9; self.down = np.dstack([-gx / n, -gy / n])

    def cover(self, q):
        a = np.zeros((H, W), np.uint8)
        for p in (q - (U0, V0)) / (U1 - U0, V1 - V0): cv2.fillConvexPoly(a, np.round(np.stack([p[:, 0] * W, (1 - p[:, 1]) * H], 1)).astype(np.int32), 1)
        return a

    def beard(self, rng):
        m = self.mouth
        top = np.interp(self.a, (0, 10, 18, 27, 40, 55, 66, 76, 84), (m + .021, m + .018, m + .013, m + .006, m + .004, m + .014, m + .034, m + .062, m + .064))
        low = np.interp(self.a, (0, 40, 70, 90, 100), (m - .088, m - .085, m - .060, m - .020, m + .02))
        wob = (fractal(H, W, 40, rng, 3, wrap=False) - 0.5) * 0.016
        k = smooth(-.012, .010, top + wob - self.z) * smooth(-.012, .012, self.z - low + wob) * smooth(88, 78, self.a)
        k *= 1 - smooth(0.02, 0.35, self.lips)
        side = smooth(.006, .010, np.abs(self.x)) * smooth(.020, .014, np.abs(self.x)) * smooth(m - .030, m - .020, self.z) * smooth(m - .006, m - .012, self.z)
        return np.clip(k * (1 - 0.75 * side), 0, 1)

    def scalp(self, rng):
        edge = hair.hairline(self.a)
        wob = (fractal(H, W, 40, rng, 3, wrap=False) - 0.5) * 0.010
        return smooth(-.006, .007, self.z - edge + wob)

def strands(where, per, long, wide, m, rng, bend=0.5):
    """Draws hairs: `per` for each texel of full cover, following the way down."""
    big = np.zeros((H * 2, W * 2), np.uint8)
    n = int(where.sum() * per)
    if n < 1: return np.zeros((H, W), np.float32)
    c = np.cumsum(where.ravel()); at = np.searchsorted(c, rng.random(n) * c[-1])
    y, x = np.divmod(np.minimum(at, H * W - 1), W)
    d = m.down[y, x]
    turn = rng.normal(0, bend, n); d = np.stack([d[:, 0] * np.cos(turn) - d[:, 1] * np.sin(turn), d[:, 0] * np.sin(turn) + d[:, 1] * np.cos(turn)], 1)
    l = long * rng.uniform(0.6, 1.4, n)
    x0, y0 = x + rng.random(n), y + rng.random(n)
    a = np.stack([x0, y0], 1) * 2; e = a + d * l[:, None] * 2
    ink = rng.integers(130, 255, n)
    for k in range(n):
        cv2.line(big, tuple(int(q * 8) for q in a[k]), tuple(int(q * 8) for q in e[k]), int(ink[k]), wide, cv2.LINE_AA, 3)
    return cv2.resize(big, (W, H), interpolation=cv2.INTER_AREA).astype(np.float32) / 255

def head(f, m):
    rng = np.random.default_rng(int(f['name']) * 7)
    base = sum(lin(np.clip(crop(skin(n)), 0, 1)) * LIFT.get(n, 1) * k for n, k in f['skin'].items()).astype(np.float32)
    ink = lin(hexrgb(f['hair_colour'])).astype(np.float32)
    dark = float(base[(m.lips < .1) & (m.a < 40)].mean())           # how light this skin is
    # living skin: blood near the surface on cheeks, nose and ears, and small blotches
    red = cv2.GaussianBlur((smooth(50, 15, m.a) * smooth(-.060, -.030, m.z) * smooth(.004, -.024, m.z)).astype(np.float32), (0, 0), 25) * 0.22 + (fractal(H, W, 30, rng, 4, wrap=False) - 0.5) * 0.35
    c = base * (1 + red[..., None] * np.array((.16, -.05, -.05), np.float32))
    c *= 1 + (fractal(H, W, 160, rng, 3, wrap=False) - 0.5)[..., None] * 0.10
    # beard: a shadow under the skin, then the hairs
    s = f['stubble']; w = m.beard(rng)
    if s:
        k = (w * s)[..., None]
        c = c * (1 - k * np.array((.42, .36, .28), np.float32))
        h = strands(w * s, 0.085, 2.0 + 3.0 * s, 1, m, rng)[..., None] * (0.45 + 0.5 * s)
        c = c * (1 - h) + ink * 0.5 * h
    # the scalp: hair colour under the cut, thinning to skin on the faded sides, with every short hair drawn
    w = m.scalp(rng)
    cut = hair.CUTS.get(f['hair'] or '', dict(fade=.012))
    up = m.z - hair.hairline(m.a)
    full = np.maximum(smooth(-.004, cut['fade'] + .012, up) ** .8, smooth(58, 42, m.a)) if f['hair'] else np.full((H, W), .62)
    k = (w * full * (.96 if f['hair'] else .75))[..., None]
    c = c * (1 - k) + (ink * .30 + c * .05) * k
    h = strands(w * (.35 + .65 * full), .13, 5 if f['hair'] else 3, 1, m, rng, .3)[..., None] * .85
    c = c * (1 - h) + ink * .7 * h
    line = np.clip(w * (1 - w) * 4, 0, 1) * smooth(80, 60, m.a)
    h = strands(line, .12, 8, 1, m, rng, .4)[..., None] * .7
    c = c * (1 - h) + ink * h
    # roughness: shiny brow, nose and lower lip, dull cheeks and beard
    shine = smooth(26, 8, m.a) * smooth(m.mouth + .012, m.mouth + .030, m.z)
    rough = 0.56 - 0.13 * shine - 0.16 * m.lips + 0.10 * m.beard(rng) * s + 0.14 * w + (fractal(H, W, 60, rng, 3, wrap=False) - .5) * 0.10
    c[~m.used] = c[m.used & (m.a > 90) & (m.z < -.1)].mean(0)            # the sheet's margins, and the pack's label
    out = np.dstack([srgb(np.clip(c, 0, 1)), np.clip(rough, 0.2, 0.9)]); out[1960:, 964:] = (.24, .07, .065, .45)     # head_mesh.MOUTH_SPOT: the inside of the mouth
    save(f'T_Head_{f["name"]}_BC', out)

def relief(m):
    """Pores, creases and lip lines: from the photos' own fine shading, with pores drawn where photos are too soft."""
    rng = np.random.default_rng(3)
    g = np.mean([crop(skin(n)).mean(2) for n in ('middleage_caucasian_male', 'young_caucasian_male2', 'middleage_african_male')], 0)
    g = np.log(np.maximum(g, 0.02))
    fine = np.clip(g - cv2.GaussianBlur(g, (0, 0), 7), -.12, .10)
    broad = np.clip(cv2.GaussianBlur(g, (0, 0), 3) - cv2.GaussianBlur(g, (0, 0), 24), -.15, .1) * smooth(75, 60, m.a)
    dots = np.zeros((H, W), np.float32)
    n = int(H * W * 0.012); x, y = rng.integers(0, W, n), rng.integers(0, H, n); np.add.at(dots, (y, x), rng.uniform(.4, 1, n).astype(np.float32))
    pores = cv2.GaussianBlur(dots, (0, 0), 1.1) * smooth(60, 25, m.a) * smooth(.075, .045, m.z) * (1 - m.lips)
    lines = 0.0
    for i, z in enumerate((.036, .044, .052)):                      # the forehead's faint creases
        lines = lines + np.exp(-((m.z - z - .0018 * np.sin(m.x * 60 + i)) / .0011) ** 2) * smooth(26, 14, m.a) * 0.5
    lip = np.sin(m.x * 5200 + (fractal(H, W, 50, rng, 3, wrap=False) - .5) * 14) * m.lips
    h = fine * 9 + broad * 14 - pores * 2.0 - lines * 1.0 + lip * 0.30
    save('T_Head_N', normal_from_height(cv2.GaussianBlur(h.astype(np.float32), (0, 0), 0.7), 0.55, wrap=False))
    n = 512; d = np.zeros((n, n), np.float32); k = 3800
    x, y = rng.integers(0, n, k), rng.integers(0, n, k); np.add.at(d, (y, x), rng.uniform(.3, 1, k).astype(np.float32))
    t = np.tile(d, (3, 3)); t = cv2.GaussianBlur(t, (0, 0), 2.0)[n:2 * n, n:2 * n]
    save('T_Pores_N', normal_from_height(-t * 9 + fractal(n, n, 64, rng, 3) * 1.6, 0.9))

def parts():
    """Limbs, eyes, teeth, lashes and brows."""
    a = lin(np.clip(skin('young_caucasian_male2'), 0, 1)); mean = a[int(.80 * 2048):int(.90 * 2048), int(.42 * 2048):int(.52 * 2048)].mean((0, 1))
    flat = cv2.GaussianBlur(a, (0, 0), 44); a = a / np.maximum(flat / mean, .2) ** .85                        # knees and elbows were darker in the photo's light
    g = cv2.resize(a / mean * .5, (1024, 1024), interpolation=cv2.INTER_AREA)                   # grey: the material multiplies by twice the face's own tone
    save('T_Body_BC', srgb(np.clip(g, 0, 1)))
    l = np.log(np.maximum(cv2.resize(a, (1024, 1024), interpolation=cv2.INTER_AREA).mean(2), .02)); fine = np.clip(l - cv2.GaussianBlur(l, (0, 0), 5), -.2, .2)
    save('T_Body_N', normal_from_height(fine.astype(np.float32) * 9, .6, wrap=False))
    for n in sorted({f['eyes'] for f in F.FACES}):
        im = np.asarray(M.image(f'eyes/materials/{n}_eye.png').convert('RGB').resize((512, 512), 1)).astype(np.float32) / 255
        save(f'T_Eye_{n}_BC', im)
    teeth = next(n for n in M.pack().namelist() if n.startswith('teeth/teeth_base/') and n.endswith('.png'))
    save('T_Teeth_BC', np.asarray(M.image(teeth).convert('RGB').resize((512, 512), 1)))
    alpha = lambda p: np.asarray(M.image(p).convert('RGBA'))[..., 3]
    save('T_BrowLash_M', np.dstack([alpha(f'eyebrows/{b}/{b}.png') for b in BROWS] + [alpha('eyelashes/eyelashes01/eyelashes01.png')]))

BROWS = ('eyebrow009', 'eyebrow012', 'eyebrow001')                # the red, green and blue of T_BrowLash_M; alpha is the lashes
def listing(m):
    """Export/players.json: what each face's material needs."""
    import json, os
    from tex_common import HERE
    out = []
    for f in F.FACES:
        from PIL import Image
        with Image.open(os.path.join(HERE, '..', 'Export', 'Textures', f'T_Head_{f["name"]}_BC.png')) as i: a = lin(np.asarray(i.convert('RGB')).astype(np.float32) / 255)
        q = m.used & (m.a > 30) & (m.a < 55) & (m.z > -.045) & (m.z < -.022); tone = a[q].mean(0)
        out.append(dict(name=f['name'], mesh=f'SK_Head_{f["name"]}', head=f'T_Head_{f["name"]}_BC', eyes=f'T_Eye_{f["eyes"]}_BC', hair=f['hair'] or '', hairColour=f['hair_colour'].upper(),
                        brow='RGB'[BROWS.index(f['brow'])], skin='#' + ''.join(f'{int(round(x * 255)):02X}' for x in srgb(tone))))
    with open(os.path.join(HERE, '..', 'Export', 'players.json'), 'w', encoding='utf8') as g: json.dump(dict(faces=out), g, indent=1); g.write('\n')
    print('ART players.json', [o['skin'] for o in out])

if __name__ == '__main__':
    m = Map(); want = sys.argv[1:]
    if not want or 'relief' in want: relief(m)
    if not want or 'parts' in want: parts()
    for f in F.FACES:
        if not want or f['name'] in want: head(f, m)
    if not want or 'list' in want: listing(m)
