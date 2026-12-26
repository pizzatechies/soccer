"""Cleans up the demo video's frames as Blender writes them, and deletes the big originals:
  python film_post.py <folder> <frames to wait for> [exposure] [bloom]"""
import os, sys, time
import numpy as np
import OpenEXR
from PIL import Image
from preview_post import denoise, grade, layer

folder, want = sys.argv[1], int(sys.argv[2]); exposure, bloom = float((sys.argv + ['1.0'] * 5)[3]), float((sys.argv[4:] or ['.45'])[0]); done = 0; since = time.time()
while done < want and time.time() - since < 900:
    ready = sorted(f for f in os.listdir(folder) if f.endswith('.exr') and '.part' not in f)
    for name in ready:
        path = os.path.join(folder, name); f = OpenEXR.File(path, separate_channels=True)
        c = denoise(layer(f, 'Combined'), layer(f, 'Denoising Albedo'), layer(f, 'Denoising Normal')); f = None
        Image.fromarray((np.clip(grade(c, exposure, bloom), 0, 1) * 255 + .5).astype(np.uint8)).save(path[:-4] + '.png', compress_level=2); os.remove(path); done += 1; since = time.time()
    if not ready: time.sleep(.5)
print('ART', done, 'of', want, 'frames'); sys.exit(done < want)
