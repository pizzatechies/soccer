"""Textures for the net and the ball: python tex_goal_ball.py"""
import math
import numpy as np
import cv2
from ball_atlas import FACES, HEIGHT, WIDTH, pixels
from tex_common import fractal, normal_from_height, save, smooth

def net():
    """T_Net_M: R = how much cord covers the pixel, G = its shade. 0.48 m square, cells of 12 cm."""
    n, cell, big = 512, 128, 4
    p = (np.arange(n * big) + 0.5) / big % cell - cell / 2
    x, y = np.meshgrid(p, p)
    cord = 3.4
    along = np.arange(n * big) / big
    twist = lambda across, run: 0.5 + 0.5 * np.sin((run + across * 1.3) * 2 * math.pi / 12.8)
    ax, ay = np.abs(x), np.abs(y)
    cover = np.maximum(smooth(cord + 0.5, cord - 0.5, ax), smooth(cord + 0.5, cord - 0.5, ay))
    knot = np.hypot(x, y)
    cover = np.maximum(cover, smooth(6.4, 5.4, knot))
    shade = lambda d, run: (0.62 + 0.38 * np.sqrt(np.clip(1 - (d / cord) ** 2, 0, 1))) * (0.86 + 0.14 * twist(d, run))
    v = np.where(ax < ay, shade(x, along[:, None]), shade(y, along[None, :]))
    v = np.where(knot < 6.4, 0.72 + 0.28 * np.sqrt(np.clip(1 - (knot / 6.4) ** 2, 0, 1)), v)
    small = lambda a: cv2.resize(a.astype(np.float32), (n, n), interpolation=cv2.INTER_AREA)
    # Shade is spread past the cord, so that smaller mips don't pick up a dark edge.
    c = small(cover)
    save('T_Net_M', np.dstack([c, np.where(c > 0.02, small(v), 0.85), np.zeros((n, n))]))

PHI = (1 + 5 ** 0.5) / 2
def panels():
    """The 12 pentagons and 20 hexagons: unit normals, and each one's distance from the middle."""
    pent = np.array([p for a in (-1, 1) for b in (-PHI, PHI) for p in ((0, a, b), (a, b, 0), (b, 0, a))], float)
    pent /= np.linalg.norm(pent, axis=1, keepdims=True)
    near = pent @ pent.T > 0.4
    hexa = np.array([pent[i] + pent[j] + pent[k] for i in range(12) for j in range(i) for k in range(j) if near[i, j] and near[j, k] and near[i, k]])
    hexa /= np.linalg.norm(hexa, axis=1, keepdims=True)
    # A tilt, so that no pole or cube corner sits in the middle of a panel.
    a, b = 0.35, 0.6
    R = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]]) @ np.array([[math.cos(b), -math.sin(b), 0], [math.sin(b), math.cos(b), 0], [0, 0, 1]])
    return np.concatenate([pent, hexa]) @ R.T, np.array([2.3274] * 12 + [2.2673] * 20)

def ball():
    N, dist = panels()
    M = N / dist[:, None]
    mask, height = np.zeros((HEIGHT, WIDTH, 4)), np.zeros((HEIGHT, WIDTH))
    wear = np.dstack([np.ones((HEIGHT, WIDTH)), np.full((HEIGHT, WIDTH), 0.4), np.zeros((HEIGHT, WIDTH))])
    normal = np.dstack([np.full((HEIGHT, WIDTH), v) for v in (0.5, 0.5, 1.0)])
    rng = np.random.default_rng(11)
    k = np.arange(30) + 0.5
    lat, lon = np.arcsin(1 - 2 * k / 30), math.pi * (1 + 5 ** 0.5) * k
    dots = np.stack([np.cos(lat) * np.cos(lon), np.cos(lat) * np.sin(lon), np.sin(lat)], 1)
    dot_size = rng.uniform(0.12, 0.25, 30)
    for f in range(len(FACES)):
        rows, cols, d = pixels(f)
        s = d @ M.T
        order = np.argsort(-s, axis=2)
        first, second = order[..., 0], order[..., 1]
        gap = M[first] - M[second]
        away = np.arcsin(np.clip((d * gap).sum(2) / np.linalg.norm(gap, axis=2), -1, 1)) * 110     # millimetres to the seam
        pent = first < 12
        print_edge = smooth(1.6, 2.2, away)                                                        # the seam itself stays plain
        X, Y, Z = d[..., 0], d[..., 1], d[..., 2]
        round_ = np.arctan2(Y, X)
        wob = 0.35 * np.sin(Z * 9) + 0.16 * np.sin(Z * 21 + 1)
        width = np.sqrt(np.clip(1 - Z * Z, 1e-6, 1))
        stripes = smooth(-0.10, 0.10, (np.sin(8 * round_ + wob * 2) - 0.12)) * smooth(0.10, 0.22, width)
        spots = np.zeros(X.shape)
        for c, r in zip(dots, dot_size): spots = np.maximum(spots, smooth(r + 0.012, r - 0.012, np.arccos(np.clip(d @ c, -1, 1))))
        flow = np.sin(3 * round_ + 5.5 * Z + 1.4 * np.sin(4 * X + 2 * Y) + 0.9 * np.sin(7 * Y - 3 * Z))
        swirl = smooth(0.35, 0.75, flow) * smooth(0.0, 0.25, width)
        mask[rows, cols] = np.dstack([pent * print_edge, stripes, spots, swirl])
        # Panels swell toward their middle and drop into a stitched groove.
        h = 1.1 * smooth(0, 9, away) + 1.9 * smooth(0, 1.5, away)
        grain = fractal(512, 512, 90, rng, 2, wrap=False)
        height[rows, cols] = h * 2.2 + grain * 0.35
        normal[rows, cols] = normal_from_height(height[rows, cols], 0.5, wrap=False)
        scuff = smooth(0.60, 0.78, fractal(512, 512, 7, rng, 4, wrap=False))
        groove = smooth(1.5, 0.3, away)
        wear[rows, cols] = np.dstack([1 - 0.75 * groove - 0.18 * smooth(5, 0, away), 0.30 + 0.08 * grain + 0.22 * scuff + 0.3 * groove, scuff])
    save('T_Ball_M', mask)
    save('T_Ball_N', normal)
    save('T_BallWear_M', wear)

if __name__ == '__main__':
    net()
    ball()
