"""
The kit's textures, for every club at once: colours come from the material. T_Kit_M (R shade in the folds, G trim, B
stripes, A roughness), T_Kit_N (folds from the cloth simulation, seams, ribbing, laces), T_Knit_N (the shirt's knit),
T_Numbers_M, T_Print_M, T_Badges_BC. Needs the cloth in .cache: run player.py first. Also writes Export/kits.json.
"""
import json, os, re
import numpy as np, cv2
from PIL import Image, ImageDraw
import cloth, player_mesh as P
from tex_common import HERE, font, fractal, hexrgb, normal_from_height, save, smooth

N = 2048

def raster(uv, values, size=N):
    """Fills a picture with values given per corner of quads laid out in uv. Texels nothing covers stay NaN."""
    out = np.full((size, size, values.shape[2]), np.nan, np.float32)
    x = np.stack([uv[..., 0] * size - .5, (1 - uv[..., 1]) * size - .5], 2)
    for q, val in zip(x, values):
        for t in ((0, 1, 2), (0, 2, 3)):
            p, w = q[list(t)], val[list(t)]
            lo, hi = np.maximum(np.floor(p.min(0) - .5), 0).astype(int), np.minimum(np.ceil(p.max(0) + .5), size - 1).astype(int)
            d = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (p[1, 1] - p[0, 1])
            if abs(d) < 1e-9 or (hi < lo).any(): continue
            X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
            b = ((X - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (Y - p[0, 1])) / d
            c = ((p[1, 0] - p[0, 0]) * (Y - p[0, 1]) - (X - p[0, 0]) * (p[1, 1] - p[0, 1])) / d
            on = (b >= -.02) & (c >= -.02) & (b + c <= 1.02)
            out[Y[on], X[on]] = w[0] + b[on][:, None] * (w[1] - w[0]) + c[on][:, None] * (w[2] - w[0])
    return out

def spread(a, times=24):
    """Bleeds a picture past its islands' edges."""
    hole = np.isnan(a[..., 0]); a = np.nan_to_num(a); on = (~hole).astype(np.float32)
    for _ in range(times):
        k = cv2.blur(on, (3, 3)); s = cv2.blur(a * on[..., None], (3, 3)); s = s[..., None] if s.ndim == 2 else s
        new = (on == 0) & (k > 0); a[new] = s[new] / k[new][:, None]; on[new] = 1
    return a

def normals(v, f):
    n = np.zeros_like(v); c = np.cross(v[f[:, 2]] - v[f[:, 0]], v[f[:, 3]] - v[f[:, 1]])
    for k in range(4): np.add.at(n, f[:, k], c)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

def folds(low, high):
    """The fine cloth's bumps as seen from the coarser mesh that carries them, and how deep each texel sits in a fold."""
    a = raster(low['uv'], np.concatenate([low['v'], normals(low['v'], low['f'])], 1)[low['f']])
    b = raster(high['uv'], np.concatenate([high['v'], normals(high['v'], high['f'])], 1)[high['f']])
    p, n, h = a[..., :3], a[..., 3:], b[..., 3:]
    n = n / np.linalg.norm(n, axis=2, keepdims=True); h = h / np.linalg.norm(h, axis=2, keepdims=True)
    q = low['v'][low['f']]; u = low['uv']                                       # each quad's own directions of u
    e1, e2, d1, d2 = q[:, 1] - q[:, 0], q[:, 2] - q[:, 0], u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]
    r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(np.abs(r) < 1e-12, 1e-12, r)
    t = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / r[:, None]; t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
    s = np.sign(r)[:, None, None] * np.ones((len(t), 4, 1))
    T = raster(low['uv'], np.concatenate([np.repeat(t[:, None], 4, 1), s], 2)); hand = T[..., 3:]; T = T[..., :3]
    T = cv2.GaussianBlur(np.nan_to_num(T), (0, 0), 6); T = T - n * (T * n).sum(2, keepdims=True); T /= np.maximum(np.linalg.norm(T, axis=2, keepdims=True), 1e-9)
    Bt = np.cross(n, T) * hand
    m = np.dstack([(h * T).sum(2), -(h * Bt).sum(2), (h * n).sum(2)])            # green points down, as Unreal wants it
    P_ = spread(b[..., :3].copy(), 40); wide = cv2.GaussianBlur(P_, (0, 0), 16)
    deep = ((wide - P_) * h).sum(2)
    return m, deep

def fold_shade(deep): return np.clip(1 - np.clip(deep, 0, .006) / .006 * .55, 0, 1)

def field(p):
    """Where every texel of the flat kit lies: position, the arm's and leg's length along, and the piece."""
    b = p.base; out = {}
    for name, q in p.flat.items(): out[name] = raster(q['uv'], q['v'][q['f']])
    return out

def draw():
    p = P.Player(); d = cloth.dress(p); F = field(p); rng = np.random.default_rng(5)
    shade, trim, stripe, rough = np.ones((N, N), np.float32), np.zeros((N, N), np.float32), np.zeros((N, N), np.float32), np.full((N, N), .78, np.float32)
    nm = np.dstack([np.zeros((N, N)), np.zeros((N, N)), np.ones((N, N))]).astype(np.float32); height = np.zeros((N, N), np.float32)
    v, u = np.mgrid[1 - .5 / N:0:-1 / N, .5 / N:1:1 / N][:, :N, :N].astype(np.float32)
    def rib(on, x, strength): height[on] += strength * np.sin(x[on] * 2 * np.pi)
    def stitch(line, where):
        """A line of stitches: line is the distance to the seam in metres."""
        g = np.exp(-(line / .0011) ** 2) * where; height[:] -= 3.2 * g; shade[:] *= 1 - .28 * g
    for name in ('shirt', 'shorts'):
        for low, high in ((d[name][1], d[name][2]),):
            m, deep = folds(low, high); on = np.isfinite(m[..., 0]); k = 1.45
            nm[on] = np.dstack([m[..., 0] * k, m[..., 1] * k, m[..., 2]])[on]; shade[on] = fold_shade(np.nan_to_num(deep))[on]
    q = F['shirt']; on = np.isfinite(q[..., 0]); x, y, z = (np.nan_to_num(q[..., k]) for k in range(3))
    arm = np.zeros((N, N), np.float32)
    for s, k in (('l', 1), ('r', -1)):
        h, e = p.J[f'upperarm_{s}']; du = e - h; side = on & (x * k > 0); arm[side] = (((q - h) @ du) / (du @ du))[side]
    sleeves = on & (u > .65); torso = on & ~sleeves
    h2 = d['shirt'][2]; e = np.sort(np.concatenate([np.stack([h2['f'][:, k], h2['f'][:, (k + 1) % 4]], 1) for k in range(4)]), 1)
    e, c = np.unique(e, axis=0, return_counts=True); line = h2['v'][e[c == 1]].mean(1); line = line[(np.abs(line[:, 0]) < .13) & (line[:, 2] > p.neck[2] - .10)]
    neck = np.full((N, N), 9, np.float32); q_ = torso & (z > p.neck[2] - .10); pts = q[q_]                  # how far each texel is from the neckline
    neck[q_] = np.sqrt(np.min([((pts - l) ** 2).sum(1) for l in line], 0))
    cuff = np.where(sleeves, (p.sleeve - arm) * np.linalg.norm(p.J['upperarm_l'][1] - p.J['upperarm_l'][0]), 9); hem = np.where(torso, z - p.hem, 9)
    trim[(neck < .017) | (cuff < .014)] = 1
    piping = torso & (np.abs(y - (p.neck[1] + .010 + (1.30 - z) * .03)) < .0045) & (z < 1.34); trim[piping] = 1
    chevron = sleeves & (((arm * 1.0 + np.abs(u - np.where(v > .74, .80, .80)) * 0) > 9)); trim[chevron] = 1
    # stripes run straight down the cloth: across the shirt they are as wide as they are at the chest
    chest = torso & (np.abs(z - 1.28) < .004); cols = np.where(chest.any(0))[0]
    line = np.interp(np.arange(N), cols, [x[chest[:, c], c].mean() for c in cols]); side = np.interp(np.arange(N), cols, [y[chest[:, c], c].mean() for c in cols])
    way = np.cumsum(np.hypot(np.gradient(line), np.gradient(side))); mid = [int(cols[np.argmin(np.abs(line[cols]) + 9 * (np.sign(side[cols] - side[cols].mean()) != k))]) for k in (-1, 1)]
    along = np.where(np.abs(np.arange(N) - mid[0]) < np.abs(np.arange(N) - mid[1]), way - way[mid[0]], way - way[mid[1]])
    stripe[torso & (np.abs(((along[None].repeat(N, 0) / .118 + .5) % 1) - .5) < .25)] = 1
    a = (u - .66) / (.33 * P.SEAM); stripe[sleeves & (np.abs(((a * 4) % 1) - .5) < .25)] = 1
    rib((neck < .017) & torso, u * 420, 1.5); rib((cuff < .014) & sleeves, u * 300, 1.2)
    stitch(np.abs(neck - .0185), torso); stitch(np.abs(cuff - .0155), sleeves); stitch(np.abs(hem - .016), torso); stitch(np.abs(hem - .019), torso)
    for s in 'lr':
        i = P.ISLAND['sleeve_' + s]; stitch(np.abs(v - (i[2] + .012)) * .9, sleeves)
    # shorts: a stripe down each side, a hem, a waistband
    q = F['shorts']; on = np.isfinite(q[..., 0]); z = np.nan_to_num(q[..., 2]); half = np.where(u < .325, .01, .33)
    a = np.where(on, (u - half) / (.31 * P.SEAM), 9); b = np.where(on, (v - .02) / .41, 9)
    trim[on & (np.abs(a - .5) < .030)] = 1
    stitch(np.abs(np.abs(a - .5) - .033) * .62, on); stitch(np.abs(b - (1 - .055)) * .33, on); rib(on & (b < .10), u * 380, 1.4)
    # socks: ribbed, two hoops under a turned top, looser at the ankle
    q = F['sock']; on = np.isfinite(q[..., 0]); b = np.where(on, (v - .02) / .44, 9)      # 0 at the top
    trim[on & (((b > .055) & (b < .085)) | ((b > .105) & (b < .135)))] = 1
    rib(on, u * 520, .85); rib(on & (b < .16), u * 260, 1.5)
    i = np.where(on, smooth(.72, .86, b), 0); height += (i * (fractal(N, N, 90, rng, 2) - .5) * 26).astype(np.float32); shade[on] *= (1 - .16 * i)[on]; stitch(np.abs(b - .165) * .45, on)
    # boots: leather with a knitted collar, slashes on the outside, laces, a dark sole
    q = F['boot']; on = np.isfinite(q[..., 0]); x, y, z = (np.nan_to_num(q[..., k]) for k in range(3))
    cx = np.where(x > 0, 1, -1) * p.J['foot_l'][0][0]; out = (x - cx) * np.where(x > 0, 1, -1); t = np.where(on, (.22 - v) / .20, 9)      # t: 1 at the heel
    sole = on & (z < P.SOLE + .007); rough[on] = .42; rough[sole] = .55; shade[sole] = .10
    slash = np.zeros((N, N), bool)
    for c in (.40, .52): slash |= on & (np.abs(t - c - (z - .05) * 1.9) < .030) & (out > .012) & (z > P.SOLE + .012) & (z < .078)
    trim[slash] = 1; height[slash] += 2.5
    top = on & (np.abs(out) < .020) & (t > .42) & (t < .74) & (z > .045)
    lace = top & (np.abs(((t * 22) % 1) - .5) < .26) & (np.abs(out) < .017); height[lace] += 5; shade[top & ~lace] *= .55
    toe = on & (t < .34) & ~sole; height[toe] += (1.5 * np.sin(t * 420) * (np.abs(out) < .05))[toe]
    height[on] += ((fractal(N, N, 256, rng, 2) - .5) * 1.6)[on]
    # gloves
    k = P.Player(True); q = raster(k.flat['glove']['uv'], k.flat['glove']['v'][k.flat['glove']['f']]); on = np.isfinite(q[..., 0]); b = np.where(on, (v - .25) / .21, 9)
    trim[on & (b < .20)] = 1; rib(on & (b < .20), v * 260, 2.0); rib(on & (b > .28), v * 150, 1.6); rib(on & (b > .28), u * 150, .8); rough[on] = .62
    fine = normal_from_height(cv2.GaussianBlur(height, (0, 0), .8), .42, wrap=False) * 2 - 1
    out = np.dstack([nm[..., 0] + fine[..., 0], nm[..., 1] + fine[..., 1], nm[..., 2] * fine[..., 2]]); out /= np.linalg.norm(out, axis=2, keepdims=True)
    blurred = [cv2.GaussianBlur(c, (0, 0), .7) for c in (trim, stripe)]
    save('T_Kit_N', out * .5 + .5); save('T_Kit_M', np.dstack([shade, *blurred, rough]))

def knit():
    """The shirt's knit: rows of small open cells, as on match shirts."""
    n = 256; y, x = np.mgrid[0:n, 0:n] / n; c = 16
    row = np.floor(y * c); a = (x * c + .5 * (row % 2)) % 1 - .5; b = (y * c) % 1 - .5
    hole = np.exp(-((a / .20) ** 2 + (b / .26) ** 2) ** 1.5); loops = .25 * np.sin(x * 64 * 2 * np.pi) * (1 - hole)
    save('T_Knit_N', normal_from_height((-hole * 5 + loops).astype(np.float32), .55))

def numbers():
    out = np.zeros((512, 1024, 2), np.float32); f = font(800, 290)
    for k in range(10):
        im = Image.new('L', (128 * 4, 256 * 4)); big = font(800, 290 * 4); g = ImageDraw.Draw(im); box = g.textbbox((0, 0), str(k), font=big)
        w, h = box[2] - box[0], box[3] - box[1]; s = Image.new('L', (w + 8, h + 8)); ImageDraw.Draw(s).text((4 - box[0], 4 - box[1]), str(k), font=big, fill=255)
        tw, th = (100 if k != 1 else 58), 214; s = s.resize((tw * 4, th * 4), Image.LANCZOS); im.paste(s, ((512 - tw * 4) // 2, (1024 - th * 4) // 2))
        a = np.asarray(im).astype(np.float32) / 255; fat = cv2.dilate(a, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (45, 45)))
        y, x = (k // 8) * 256, (k % 8) * 128
        out[y:y + 256, x:x + 128, 0], out[y:y + 256, x:x + 128, 1] = (cv2.resize(c, (128, 256), interpolation=cv2.INTER_AREA) for c in (a, fat))
    save('T_Numbers_M', np.dstack([out, np.zeros(out.shape[:2])]))

def print_():
    """The chest print, over the shirt's 0.40 m square."""
    im = Image.new('L', (4096, 4096)); g = ImageDraw.Draw(im)
    for text, y, size in (('PIZZA', 2020, 620), ('TECHNOLOGIES', 2500, 300)):
        f = font(800, size); w = g.textlength(text, font=f); g.text(((4096 - w) / 2, y), text, font=f, fill=255, anchor='lm')
    a = np.asarray(im.resize((1024, 1024), Image.LANCZOS)).astype(np.float32) / 255
    save('T_Print_M', np.dstack([a, np.maximum(a, cv2.GaussianBlur(cv2.dilate(a, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (25, 25))), (0, 0), .8)), a * 0]))

SHAPES = ('shield', 'round', 'crest', 'diamond')
def badges(clubs):
    """Sixteen made-up badges, four by four, in the order of kits.json."""
    out = Image.new('RGBA', (1024, 1024)); K = 4; S = 256 * K
    for i, c in enumerate(clubs):
        im = Image.new('RGBA', (S, S)); g = ImageDraw.Draw(im); shape = SHAPES[i % 4]
        def outline(k):
            m = S / 2; r = S * .46 * k
            if shape == 'round': return [(m + r * np.cos(a), m + r * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 90)]
            if shape == 'diamond': return [(m, m - r), (m + r * .86, m - r * .25), (m + r * .62, m + r * .62), (m, m + r), (m - r * .62, m + r * .62), (m - r * .86, m - r * .25)]
            top = [(m - r * .80, m - r * .88), (m, m - r * (1.0 if shape == 'crest' else .80)), (m + r * .80, m - r * .88)]
            return top + [(m + r * .80 * np.cos(a) ** (.6 if shape == 'shield' else 1), m + r * (-.05 + 1.02 * np.sin(a))) for a in np.linspace(0, np.pi / 2, 30)] + [(m - r * .80 * np.cos(a) ** (.6 if shape == 'shield' else 1), m + r * (-.05 + 1.02 * np.sin(a))) for a in np.linspace(np.pi / 2, 0, 30)]
        light = '#FFFFFF' if c['trim'] == c['shirt'] else c['trim']
        g.polygon(outline(1), fill=c['number'] if c['number'] != c['shirt'] else light); g.polygon(outline(.93), fill=c['shorts'] if c['shorts'] != c['shirt'] else '#1B1F3B'); g.polygon(outline(.80), fill=c['shirt'])
        mask = Image.new('L', (S, S)); ImageDraw.Draw(mask).polygon(outline(.80), fill=255); art = Image.new('RGBA', (S, S)); q = ImageDraw.Draw(art)
        for k in (-1, 1): q.polygon([(S * (.5 + k * .09 + .05) + S * .12, S * .10), (S * (.5 + k * .09 + .05) + S * .20, S * .10), (S * (.5 + k * .09 - .05) - S * .06, S * .56), (S * (.5 + k * .09 - .05) - S * .14, S * .56)], fill=light)
        im.paste(art, (0, 0), Image.fromarray(np.minimum(np.asarray(mask), np.asarray(art)[..., 3])))
        f = font(800, int(S * .27)); g.text((S / 2, S * .70), c['id'], font=f, fill=c['number'], anchor='mm', stroke_width=K * 3, stroke_fill=c['shirt'])
        out.paste(im.resize((256, 256), Image.LANCZOS), ((i % 4) * 256, (i // 4) * 256))
    a = np.asarray(out).astype(np.float32) / 255; hole = a[..., 3] < .02; a[..., :3][hole] = .3
    save('T_Badges_BC', a)

def light(h):
    c = hexrgb(h); return float(np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ (.2126, .7152, .0722))
def contrast(a, b): a, b = sorted((light(a), light(b))); return (b + .05) / (a + .05)
def clubs():
    """Reads the clubs' colours from the web game, so that there is one list, and picks a number colour that can be read."""
    with open(os.path.join(HERE, '..', '..', '..', 'src', 'core', 'match', 'club.ts'), encoding='utf8') as f: text = f.read()
    out = []
    for name, code, shirt, trim, shorts, keeper, stripes in re.findall(r"c\('([^']+)', '(\w+)', '\w*', '(#\w+)', '(#\w+)', '(#\w+)', '(#\w+)', [\d.]+(?:, '(#\w+)')?\)", text):
        dark, white = '#141A33', '#FFFFFF'; pick = lambda s, back=(): max((dark, white), key=lambda c: min(contrast(c, x) for x in (s, *back)))
        plain = min([contrast(trim, shirt)] + ([contrast(trim, stripes)] if stripes else []))
        number = trim if plain > 3 and light(trim) > .3 else pick(shirt)                          # gold on blue, as in the concept
        out.append(dict(id=code, name=name, shirt=shirt, trim=trim, shorts=shorts, stripes=stripes, socks=trim, sockTrim=shirt, number=number, numberOutline=shirt if stripes else '',
                        keeperShirt=keeper, keeperTrim='#FFFFFF', keeperShorts='#1B1F3B', keeperSocks=keeper, keeperNumber=pick(keeper)))
    return out

if __name__ == '__main__':
    import sys
    want = sys.argv[1:]; c = clubs()
    with open(os.path.join(HERE, '..', 'Export', 'kits.json'), 'w', encoding='utf8') as f: json.dump(dict(clubs=c), f, indent=1); f.write('\n')
    for n, go in (('cloth', draw), ('knit', knit), ('numbers', numbers), ('print', print_), ('badges', lambda: badges(c))):
        if not want or n in want: go()
