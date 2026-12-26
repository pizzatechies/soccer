"""Shared by the texture scripts (plain Python with numpy, Pillow and OpenCV)."""
import os
import numpy as np
import cv2
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TEXTURES = os.path.join(HERE, '..', 'Export', 'Textures')
FONTS = os.path.join(HERE, '..', '..', '..', 'node_modules', '@fontsource')

def save(name, a):
    """Saves an array in 0..1 (or uint8) as Export/Textures/<name>.png."""
    a = np.asarray(a)
    if a.dtype != np.uint8: a = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    os.makedirs(TEXTURES, exist_ok=True)
    path = os.path.join(TEXTURES, name + '.png')
    Image.fromarray(a).save(path, optimize=True)
    print(f'ART {name}: {a.shape[1]}x{a.shape[0]}, {os.path.getsize(path) // 1024} KB')

def hexrgb(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], float) / 255

def noise(h, w, cells, rng, wrap=True):
    """Smooth noise in 0..1, about `cells` blobs across the width."""
    cy = max(2, round(cells * h / w))
    g = rng.random((cy, cells)).astype(np.float32)
    if wrap:
        big = cv2.resize(np.tile(g, (3, 3)), (3 * w, 3 * h), interpolation=cv2.INTER_CUBIC)
        return np.clip(big[h:2 * h, w:2 * w], 0, 1)
    return np.clip(cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC), 0, 1)

def fractal(h, w, cells, rng, octaves=4, wrap=True):
    out, amp, total = np.zeros((h, w), np.float32), 1.0, 0.0
    for o in range(octaves):
        out += amp * noise(h, w, cells * 2 ** o, rng, wrap)
        total += amp
        amp *= 0.5
    return out / total

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

def normal_from_height(h, strength, wrap=True):
    """A tangent-space normal map (DirectX green: down is positive) from heights in pixels."""
    p = np.pad(h, 1, mode='wrap' if wrap else 'edge')
    dx = (p[1:-1, 2:] - p[1:-1, :-2]) * 0.5 * strength
    dy = (p[2:, 1:-1] - p[:-2, 1:-1]) * 0.5 * strength
    n = np.dstack([-dx, -dy, np.ones_like(dx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5

def font(weight, size):
    """Barlow Condensed (Open Font Licence), from the web app's packages: run npm ci first."""
    from PIL import ImageFont
    return ImageFont.truetype(os.path.join(FONTS, 'barlow-condensed', 'files', f'barlow-condensed-latin-{weight}-normal.woff'), size)
