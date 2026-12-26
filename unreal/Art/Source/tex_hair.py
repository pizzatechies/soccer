"""The hair cards' texture. T_Hair_M: R light of each strand, G root to tip, B a number per strand, A cover. Rows: straight, curly, tight coils."""
import math
import numpy as np, cv2
from tex_common import save

SIZE, ROWS, COLUMNS, K = 1024, 3, 8, 3

def lock(kind, rng, cover):
    """One lock, tips up, drawn K times larger: strands back to front."""
    w, h = SIZE // COLUMNS * K, SIZE // ROWS * K
    light, alpha, number = (np.zeros((h, w), np.float32) for _ in range(3))
    count = {0: 46, 1: 34, 2: 70}[kind]
    for i in range(int(count * cover)):
        x0 = w * (.5 + .40 * rng.uniform(-1, 1)); lean = w * rng.normal(0, .07); reach = h * (1 - (.46 if kind < 2 else .75) * rng.random() ** 1.6) * .985
        t = np.linspace(0, 1, 60)
        if kind == 0: x = x0 + lean * t ** 1.7 + w * .02 * np.sin(t * 5 + i); y = t * reach
        elif kind == 1:
            r = w * rng.uniform(.05, .11); f = rng.uniform(2.2, 3.4); p = rng.random() * 6.28
            x = x0 + lean * t + r * np.sin(t * f * 6.28 + p) * smooth01(t * 4); y = t * reach * .94 + r * .7 * np.cos(t * f * 6.28 + p) * smooth01(t * 4)
        else:
            r = w * rng.uniform(.03, .075); f = rng.uniform(6, 11); p = rng.random() * 6.28
            x = x0 + lean * 2 * t + r * np.sin(t * f * 6.28 + p); y = t * reach * .96 + r * np.cos(t * f * 6.28 + p)
        x = np.clip(x, w * .04, w * .96)
        shade = rng.uniform(.45, 1.0) * (.75 + .25 * i / count); a = 1.0
        q = np.stack([x, h - 1 - y], 1)
        for j in range(len(t) - 1):
            thick = max(1, round(K * (2.0 if kind < 2 else 1.6) * (1 - .55 * t[j] ** 2)))
            s = shade * (.86 + .14 * math.sin(t[j] * 9 + i))
            a0, a1 = tuple(np.round(q[j]).astype(int).tolist()), tuple(np.round(q[j + 1]).astype(int).tolist())
            cv2.line(light, a0, a1, float(s), thick); cv2.line(alpha, a0, a1, float(a), thick); cv2.line(number, a0, a1, float(i / count), thick)
    small = lambda c: cv2.resize(c, (SIZE // COLUMNS, SIZE // ROWS), interpolation=cv2.INTER_AREA)
    a = small(alpha); l = small(light * alpha) / np.maximum(a, 1e-3); n = small(number * alpha) / np.maximum(a, 1e-3)
    return l, a, n
smooth01 = lambda x: np.clip(x, 0, 1)

if __name__ == '__main__':
    rng = np.random.default_rng(11); out = np.zeros((SIZE, SIZE, 4), np.float32); h, w = SIZE // ROWS, SIZE // COLUMNS
    for r in range(ROWS):
        for c in range(COLUMNS):
            l, a, n = lock(r, rng, (1.25, 1.1, 1.0, .9, .8, .65, .5, .35)[c])
            y = slice(r * h, r * h + h); x = slice(c * w, c * w + w)
            out[y, x, 0], out[y, x, 3], out[y, x, 2] = l, np.clip(a * 1.5, 0, 1), n
            out[y, x, 1] = np.linspace(1, 0, h)[:, None]
    # colour bleeds past the edges, so that small mips do not turn dark
    hole = out[..., 3] < .02
    for k in (0, 2): out[..., k][hole] = out[..., k][~hole].mean()
    save('T_Hair_M', out)
