"""Textures for the stands, boards, flags, lamps and sky: python tex_stadium.py"""
import math, os
import numpy as np
import cv2
from PIL import Image, ImageDraw
from tex_common import font, fractal, hexrgb, noise, save, smooth

DEEP, BLUE, GOLD, WHITE = (hexrgb(h) for h in ('#0F1D66', '#2F6BFF', '#FFD23F', '#F4F6F0'))
paint = lambda base, mask, colour: base * (1 - mask[..., None]) + np.asarray(colour) * mask[..., None]

def stand():
    """T_Stand_BC, 2 m across: from the top, a row of four seats, the floor, dark wall, floor."""
    rng = np.random.default_rng(3)
    n = 512
    q = n // 4
    out = np.zeros((n, n, 3))
    dirt = fractal(n, n, 6, rng, 5)
    y, x = np.mgrid[0:q, 0:n]
    cell = n / 4
    a = np.abs((x + 0.5) % cell - cell / 2) / (cell / 2); b = (y + 0.5) / q
    seat = smooth(0.90, 0.82, a) * smooth(0.02, 0.09, b) * smooth(1.0, 0.94, b)
    fold = 0.75 + 0.35 * smooth(0.9, 0.1, b) - 0.25 * a ** 4
    out[:q] = paint(np.tile(np.array((0.035, 0.045, 0.10)), (q, n, 1)), seat, (0, 0, 0)) + (DEEP * 0.95)[None, None] * (seat * fold)[..., None]
    floor = np.array((0.23, 0.24, 0.28))
    for k in (1, 3): out[k * q:(k + 1) * q] = floor * (0.75 + 0.5 * dirt[k * q:(k + 1) * q, :, None])
    edge = smooth(0.86, 0.93, b)                       # a pale nose where the floor ends
    out[q:2 * q] = paint(out[q:2 * q], edge * 0.35, (0.55, 0.56, 0.6))
    out[2 * q:3 * q] = np.array((0.05, 0.06, 0.13)) * (0.8 + 0.4 * dirt[2 * q:3 * q, :, None])
    save('T_Stand_BC', out)

def aisle():
    """T_Aisle_BC: one row's two steps of a stairway, 1.3 m wide, with painted noses and rails."""
    n = 256
    y, x = np.mgrid[0:n, 0:n] / n
    s = (y * 2) % 1                                    # 0 at the top of a step's riser
    c = np.where(s[..., None] < 0.42, np.array((0.10, 0.105, 0.15)), np.array((0.27, 0.26, 0.27)))
    c = paint(c, smooth(0.38, 0.42, s) * smooth(0.56, 0.52, s), GOLD * 0.5)
    c = c * (0.85 + 0.3 * fractal(n, n, 5, np.random.default_rng(5))[..., None])
    save('T_Aisle_BC', paint(c, np.maximum(smooth(0.05, 0.03, x), smooth(0.95, 0.97, x)), (0.05, 0.06, 0.12)))

def concourse():
    """T_Concourse_BC (12.8 x 3 m) and T_Concourse_M (R = how brightly it glows): lit openings at the back of the lower tier."""
    w, h = 1024, 256
    rng = np.random.default_rng(8)
    y, x = np.mgrid[0:h, 0:w]
    X, Y = (x + 0.5) / w * 12.8, (1 - (y + 0.5) / h) * 3.0
    c = np.array((0.045, 0.06, 0.16)) * (0.85 + 0.3 * fractal(h, w, 9, rng)[..., None])
    glow = np.zeros((h, w))
    for k in range(3):
        mid, wide = 12.8 / 3 * (k + 0.5), (0.95, 0.6, 0.6)[k]
        a = np.abs(X - mid)
        door = smooth(wide + 0.02, wide - 0.02, a) * smooth(2.62, 2.58, Y)
        warm = np.array((1.0, 0.76, 0.46)) * (0.62 + 0.38 * smooth(0.4, 2.6, Y))[..., None]
        c = paint(c, door, (0, 0, 0)) + warm * door[..., None]
        glow = np.maximum(glow, door * (0.45 + 0.55 * smooth(0.8, 2.5, Y)))
        for _ in range(2):                             # people standing in the light
            px, ph = mid + rng.uniform(-wide, wide) * 0.8, rng.uniform(1.6, 1.85)
            body = np.maximum(smooth(0.24, 0.20, np.abs(X - px)) * smooth(ph - 0.28, ph - 0.36, Y), smooth(0.13, 0.10, np.hypot(X - px, Y - ph + 0.13)))
            c = paint(c, body * door, (0.05, 0.05, 0.09)); glow *= 1 - 0.92 * body * door
        lamp = smooth(wide + 0.12, wide + 0.08, a) * smooth(2.70, 2.72, Y) * smooth(2.86, 2.84, Y)
        c = paint(c, lamp, (1.0, 0.9, 0.7)); glow = np.maximum(glow, lamp)
    save('T_Concourse_BC', c)
    save('T_Concourse_M', np.dstack([glow, np.full((h, w), 0.8), np.zeros((h, w))]))

def boards():
    """T_Boards_BC, 8 m x 4 rows of 1 m: gold slash pairs, then three made-up names. No real sponsors."""
    w, h, s = 2048, 256, 2
    rows = []
    for text in (None, 'SWERVE FC', 'HARBOUR CITY', 'PIZZA TECHNOLOGIES'):
        img = Image.new('RGB', (w * s, h * s), tuple(int(v * 255) for v in DEEP * 0.92))
        d = ImageDraw.Draw(img)
        gold, white = tuple(int(v * 255) for v in GOLD), tuple(int(v * 255) for v in WHITE)
        def slashes(x):                                # a pair, leaning right, as on the concept's boards
            for k in range(2):
                a = (x + k * 118) * s
                d.polygon([(a, 218 * s), (a + 62 * s, 218 * s), (a + 162 * s, 38 * s), (a + 100 * s, 38 * s)], fill=gold)
        if text:
            size = 176
            while font(800, size).getlength(text) > w - 2 * 520: size -= 4      # room for the slashes at both ends
            f = font(800, size * s)
            box = d.textbbox((0, 0), text, font=f, anchor='ls')
            wide = box[2] - box[0]
            d.text(((w * s - wide) / 2 - box[0], (h * s - box[1] - box[3]) / 2), text, font=f, fill=white, anchor='ls')
            slashes(110); slashes(w - 110 - 280)
        else:
            slashes(w // 4 - 140); slashes(w * 3 // 4 - 140)
        a = np.asarray(img.resize((w, h), Image.LANCZOS)).astype(float) / 255
        y = np.linspace(0, 1, h)[:, None, None]
        a = a * (1.06 - 0.16 * y)
        a[:5] = DEEP * 0.4; a[-5:] = DEEP * 0.4
        rows.append(a)
    save('T_Boards_BC', np.concatenate(rows))

def flag():
    """T_Flag_M: R = the second colour, G = folds. The material gives the two colours of the home club."""
    n = 256
    y, x = np.mgrid[0:n, 0:n] / n
    band = smooth(0.17, 0.155, np.abs(y - 0.5))
    fold = 0.82 + 0.18 * np.sin(x * 21 + y * 4) * smooth(0, 0.3, x)
    weave = 0.96 + 0.04 * np.random.default_rng(2).random((n, n))
    save('T_Flag_M', np.dstack([band, fold * weave, np.zeros((n, n))]))

def glow():
    """T_Glow_M: a lamp's halo. R = soft glow, G = the same with a star of faint rays."""
    n = 256
    y, x = np.mgrid[-1:1:n * 1j, -1:1:n * 1j]
    r = np.hypot(x, y)
    soft = np.clip(1 - r, 0, 1) ** 2.6
    a = np.arctan2(y, x)
    rays = soft * (0.55 + 0.45 * np.abs(np.cos(a * 3 + 0.4)) ** 14) + 0.6 * np.clip(1 - r * 3.2, 0, 1) ** 2
    save('T_Glow_M', np.dstack([soft, np.clip(rays, 0, 1), np.zeros((n, n))]))

def sky():
    """T_NightSky_BC: round the horizon across, 0 to 90 degrees up. Navy night, thin cloud lit from below, dark hills."""
    w, h = 2048, 1024
    rng = np.random.default_rng(21)
    up = (1 - (np.arange(h) + 0.5) / h)[:, None] * 90 * np.ones((1, w))
    low, high = np.array((0.10, 0.165, 0.36)), np.array((0.030, 0.052, 0.135))
    c = high + (low - high) * np.exp(-up / 26)[..., None]
    cloud = smooth(0.46, 0.80, fractal(h, w, 7, rng, 6)) * smooth(86, 55, up) * smooth(4, 18, up)
    c = c + np.array((0.030, 0.042, 0.082)) * (cloud * (0.5 + np.exp(-up / 30)))[..., None]
    stars = np.zeros((h, w), np.float32)
    for _ in range(420):
        i, j = int(rng.integers(0, h * 0.72)), int(rng.integers(0, w))
        stars[i, j] = rng.uniform(0.15, 0.6)
    c = c + (stars * (1 - np.clip(cloud * 2, 0, 1)))[..., None] * np.array((0.8, 0.88, 1.0))
    def ridge(cells, seed, base, tall):
        r = np.random.default_rng(seed)
        line = np.zeros(w)
        for o in range(7):
            k = cells * 2 ** o
            g = r.random(k)
            t = (np.arange(w) + 0.5) / w * k
            i = t.astype(int); f = smooth(0, 1, t - i) if o < 2 else t - i
            line += (g[i % k] * (1 - f) + g[(i + 1) % k] * f) * 0.52 ** o
        return base + tall * (line / 2.0) ** 1.3
    for (cells, seed, base, tall), colour in (((5, 4, 13, 15), (0.060, 0.092, 0.195)), ((8, 9, 8, 12), (0.034, 0.052, 0.115))):
        top = ridge(cells, seed, base, tall)
        inside = smooth(-0.05, 0.05, top[None] - up)
        shade = np.array(colour) * (1 + 0.35 * np.exp(-(top[None] - up) / 3))[..., None]
        c = c * (1 - inside[..., None]) + shade * inside[..., None]
    c += (rng.random((h, w, 1)) - 0.5) / 255 * 1.4       # hides the steps between such dark colours
    save('T_NightSky_BC', c)

if __name__ == '__main__':
    import sys
    for make in [f for f in (stand, aisle, concourse, boards, flag, glow, sky) if len(sys.argv) < 2 or f.__name__ in sys.argv[1:]]: make()
