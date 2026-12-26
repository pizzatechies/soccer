"""
Turns crowd_people.py's pictures into T_Crowd_BC (colour, alpha = where the person is) and T_Crowd_M (R shirt or hat,
G scarf, B phone light): python tex_crowd.py <folder>
"""
import os, sys
import numpy as np
import cv2
from tex_common import save

def read(path):
    a = cv2.imread(path, cv2.IMREAD_UNCHANGED).astype(np.float32) / 65535
    return a[..., [2, 1, 0, 3]]

def shrink(a, n):
    """Halves a picture; colours count by how much they cover."""
    k = a[..., 3:]
    small = lambda x: cv2.resize(x, (n, n), interpolation=cv2.INTER_AREA).reshape(n, n, -1)
    cover = small(k)
    return np.dstack([small(a[..., :3] * k) / np.maximum(cover, 1e-4), cover])

def spread(rgb, alpha, times=24):
    """Carries colours past a person's edge, so that smaller mips don't pick up a dark outline."""
    c, w = rgb * alpha, alpha.copy()
    out, have = rgb.copy(), alpha > 0.5
    for _ in range(times):
        c, w = (cv2.blur(x, (3, 3)).reshape(x.shape) for x in (c, w))
        new = (w > 1e-3) & ~have
        out = np.where(new, c / np.maximum(w, 1e-6), out); have |= new
        c, w = out * have, have.astype(np.float32)
    return out

if __name__ == '__main__':
    colour, mask = (shrink(read(os.path.join(sys.argv[1], n + '.png')), 2048) for n in ('colour', 'mask'))
    alpha = colour[..., 3:]
    save('T_Crowd_BC', np.dstack([spread(colour[..., :3], alpha), alpha]))
    m = spread(mask[..., :3], mask[..., 3:], 6)
    save('T_Crowd_M', np.dstack([m[..., 0], m[..., 1], m[..., 2]]))
