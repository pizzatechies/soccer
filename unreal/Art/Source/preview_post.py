"""Removes the render's noise and grades it as Unreal's filmic tonemapper would: python preview_post.py in.exr out.png [exposure] [bloom]."""
import sys
import numpy as np
import cv2
import OpenEXR
from PIL import Image

def layer(f, key):
    c = f.channels()
    names = [n for n in c if key in n]
    if len(names) == 1: return np.ascontiguousarray(c[names[0]].pixels[..., :3], np.float32)
    pick = lambda ends: next(n for n in names if n[-1] in ends)
    return np.dstack([c[pick(e)].pixels for e in ('RrXx', 'GgYy', 'BbZz')]).astype(np.float32)

def denoise(colour, albedo, normal):
    from pyoidn.denoise import denoise as run
    return np.asarray(run(colour, albedo=albedo, normal=normal, hdr=True))

def grade(c, exposure, bloom):
    c = np.maximum(c * exposure, 0)
    h = c.shape[0]
    hot = np.minimum(np.maximum(c - 1.0, 0), 12)
    glow = sum(cv2.GaussianBlur(hot, (0, 0), h * s) * k for s, k in ((0.004, 0.5), (0.014, 0.3), (0.05, 0.2)))
    c = c + glow * bloom
    c = c * 0.62
    c = np.clip((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14), 0, 1)
    c = np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)
    y, x = np.mgrid[-1:1:c.shape[0] * 1j, -1:1:c.shape[1] * 1j]
    return c * (1 - 0.20 * np.clip((x * x + y * y) / 2, 0, 1) ** 1.5)[..., None]

if __name__ == '__main__':
    src, dst = sys.argv[1:3]
    exposure = float(sys.argv[3]) if len(sys.argv) > 3 else 1.0
    bloom = float(sys.argv[4]) if len(sys.argv) > 4 else 0.6
    f = OpenEXR.File(src, separate_channels=True)
    if '--list' in sys.argv: print(list(f.channels()))
    c = denoise(layer(f, 'Combined'), layer(f, 'Denoising Albedo'), layer(f, 'Denoising Normal'))
    print('ART mean light', round(float(np.median(c)), 4))
    Image.fromarray((np.clip(grade(c, exposure, bloom), 0, 1) * 255 + 0.5).astype(np.uint8)).save(dst)
