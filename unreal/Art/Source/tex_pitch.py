"""
Turf, paint and pitch masks.

  T_Grass_BC   2 x 2 m of turf, drawn blade by blade, repeats in both directions
  T_Grass_N    its normals (DirectX green)
  T_Grass_M    R occlusion, G roughness, B height
  T_Line_M     2 m of painted line, 0.16 m wide: R paint cover, G light and shade. Repeats along the line
  T_Pitch_M    the whole of SM_Pitch: R mowing stripes, G wear, B slow variation
"""
import math, sys
import numpy as np
import cv2
from tex_common import *

SIZE, TILE = 2048, 2.0            # pixels, metres
SS = 2                            # drawn this much larger, then reduced

def blades(count, w_m, h_m, rng):
    """Blade segments, lowest first: corners in metres, height, position along the blade, normal, blade index."""
    x, y = rng.random(count) * w_m, rng.random(count) * h_m
    az = rng.random(count) * 2 * math.pi
    length = rng.uniform(0.020, 0.036, count)
    width = rng.uniform(0.0022, 0.0040, count)
    lean0, bend = rng.uniform(0.15, 0.7, count), rng.uniform(0.2, 1.0, count)
    segs = 4
    px, py, pz = x.copy(), y.copy(), np.zeros(count)
    out = []
    side = np.stack([-np.sin(az), np.cos(az)], 1)
    for s in range(segs):
        lean = lean0 + bend * (s + 0.5) / segs
        step = length / segs
        nx = px + np.sin(lean) * np.cos(az) * step
        ny = py + np.sin(lean) * np.sin(az) * step
        nz = pz + np.cos(lean) * step
        w0 = width * (1 - (s / segs) ** 2) * 0.5
        w1 = width * (1 - ((s + 1) / segs) ** 2) * 0.5
        a, b = np.stack([px, py], 1), np.stack([nx, ny], 1)
        quad = np.stack([a - side * w0[:, None], a + side * w0[:, None], b + side * w1[:, None], b - side * w1[:, None]], 1)
        # The blade's upper face: leaning along az, it looks back and up.
        normal = np.stack([-np.cos(lean) * np.cos(az), -np.cos(lean) * np.sin(az), np.sin(lean)], 1)
        out.append((quad, (pz + nz) / 2, np.full(count, (s + 0.5) / segs), normal, np.arange(count)))
        px, py, pz = nx, ny, nz
    quad, z, t, n, i = (np.concatenate([o[k] for o in out]) for k in range(5))
    order = np.argsort(z)
    return quad[order], z[order], t[order], n[order], i[order]

def draw(img, quads, colours, w_m, h_m, margin=0.045):
    """Fills the quads in order, repeating those near an edge on the far side so the picture tiles."""
    H, W = img.shape[:2]
    sx, sy = W / w_m, H / h_m
    lo, hi = quads.min(1), quads.max(1)
    cols = colours.tolist()
    fixed = np.round(quads * (sx, sy) * 16).astype(np.int32)
    for i in range(len(quads)):
        c = cols[i]
        ox = [0] + ([W] if lo[i, 0] < margin else []) + ([-W] if hi[i, 0] > w_m - margin else [])
        oy = [0] + ([H] if lo[i, 1] < margin else []) + ([-H] if hi[i, 1] > h_m - margin else [])
        for dx in ox:
            for dy in oy:
                cv2.fillConvexPoly(img, fixed[i] + (dx * 16, dy * 16), c, cv2.LINE_8, 4)

def grass():
    rng = np.random.default_rng(11)
    count = 120_000
    quad, z, t, n, i = blades(count, TILE, TILE, rng)
    deep, light, dry = np.array([44, 80, 27.]), np.array([86, 122, 46.]), np.array([142, 136, 84.])
    mix = rng.random(count) ** 1.3
    tone = deep + (light - deep) * mix[:, None]
    tone[rng.random(count) < 0.025] = dry
    tone *= rng.uniform(0.86, 1.12, count)[:, None]
    shade = 0.42 + 0.72 * t ** 0.8
    S = SIZE * SS
    colour = np.zeros((S, S, 4), np.uint8); colour[:] = (24, 34, 12, 0)
    c4 = np.zeros((len(quad), 4)); c4[:, :3] = tone[i] * shade[:, None]; c4[:, 3] = np.clip(z / 0.034, 0, 1) * 255
    draw(colour, quad, np.clip(c4, 0, 255), TILE, TILE)
    # Blades lit from many sides look flatter than their geometry, so the normals lean halfway back to up.
    n = n * (0.55, 0.55, 1.0) + (0, 0, 0.55)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    normal = np.zeros((S, S, 3), np.float32); normal[:] = (0, 0, 1)
    draw(normal, quad, n, TILE, TILE)
    small = cv2.resize(colour, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    nm = cv2.resize(normal, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    nm[..., :2] -= nm[..., :2].mean((0, 1))
    nm /= np.linalg.norm(nm, axis=2, keepdims=True)
    save('T_Grass_BC', small[..., :3])
    save('T_Grass_N', nm * 0.5 + 0.5)      # image rows run down, so +y here is already DirectX's green
    h = small[..., 3].astype(np.float32) / 255
    around = cv2.GaussianBlur(np.tile(h, (3, 3)), (0, 0), 9)[SIZE:2 * SIZE, SIZE:2 * SIZE]
    ao = np.clip(0.62 + 1.1 * (h - around) + 0.35 * h, 0.25, 1)
    save('T_Grass_M', np.dstack([ao, 0.62 + 0.25 * (1 - h), h]))

def line():
    """Paint lies on the blades rooted inside the 12 cm line, so its edge is as ragged as the turf."""
    rng = np.random.default_rng(5)
    L, W = 2.0, 0.16
    quad, z, t, n, i = blades(int(300_00 * L * W * 1.6), L, W, rng)
    root = quad[t < 0.25].mean(1)[np.argsort(i[t < 0.25])]
    inside = np.abs(root[:, 1] - W / 2) < 0.058 + rng.normal(0, 0.003, len(root))
    inside &= rng.random(len(root)) > 0.05
    img = np.zeros((128 * SS, 2048 * SS, 3), np.uint8)
    v = np.zeros((len(quad), 3)); v[:, 0] = inside[i] * 255
    v[:, 1] = np.clip((0.62 + 0.4 * t + rng.uniform(-0.06, 0.06, len(root))[i]) * 235, 0, 255)
    draw(img, quad, v, L, W, 0)
    # Repeat along the line only.
    near = quad[:, :, 0].min(1) < 0.045
    draw(img, quad[near] + (L, 0), v[near], L, W, 0)
    out = cv2.resize(img, (2048, 128), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
    body = smooth(0.066, 0.052, np.abs((np.arange(128) + 0.5) / 128 * W - W / 2))[:, None]
    out[..., 0] = np.clip(np.maximum(out[..., 0], 0.86 * body), 0, 1)
    out[..., 1] = np.maximum(out[..., 1], 0.55)
    out[..., 2] = 0
    save('T_Line_M', out)

def pitch():
    from pitch_frame import X0, X1, Y0, Y1     # metres in Unreal's frame
    rng = np.random.default_rng(3)
    W, H = 2048, 1024
    x = X0 + (np.arange(W) + 0.5) / W * (X1 - X0)
    y = Y0 + (np.arange(H) + 0.5) / H * (Y1 - Y0)
    X, Y = np.meshgrid(x, y)
    band = 105 / 20
    k = (-X) / band
    stripe = smooth(-0.03, 0.03, np.sin(k * math.pi) / math.pi)
    off = (X > 0.35) | (X < -105.35) | (np.abs(Y) > 34.35)
    stripe = np.where(off, 0.5, stripe)
    speckle = fractal(H, W, 64, rng, 5, wrap=False)
    wear = np.zeros((H, W), np.float32)
    def patch(cx, cy, rx, ry, amount):
        d = np.sqrt(((X - cx) / rx) ** 2 + ((Y - cy) / ry) ** 2)
        wear[:] = np.maximum(wear, amount * smooth(1.0, 0.15, d + (speckle - 0.5) * 1.1))
    for s, g in ((-1, 0), (1, -105)):
        patch(g + s * 0.9, 0, 2.6, 4.2, 0.75)       # goalmouth
        patch(g + s * 5.5, 0, 1.6, 3.0, 0.32)
        patch(g + s * 11, 0, 0.8, 0.8, 0.4)         # penalty spot
    patch(-52.5, 0, 1.6, 1.6, 0.3)
    for s in (-1, 1): patch(-52.5, s * 35.2, 34, 0.9, 0.35)     # the assistant's run
    wear = np.maximum(wear, 0.07 * smooth(0.6, 0.85, fractal(H, W, 60, rng, 4, wrap=False)))
    var = fractal(H, W, 10, rng, 6, wrap=False)
    var = (var - var.min()) / (var.max() - var.min())
    save('T_Pitch_M', np.dstack([stripe, wear, var]))

if __name__ == '__main__':
    jobs = {'grass': grass, 'line': line, 'pitch': pitch}
    for j in sys.argv[1:] or jobs: jobs[j]()
