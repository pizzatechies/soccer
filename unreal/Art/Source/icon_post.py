"""
Finishes the icon that icon.py rendered: python icon_post.py in.exr out.png [exposure] [bloom]
Then puts it wherever Android, iPhone, the web and the stores want it: python icon_post.py out.png --install
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw

TOP = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..')
WIDE = 1.5                                                       # as in icon.py: the picture is this much wider than the icon

def finish(src, dst, exposure=1.05, bloom=.45):
    import OpenEXR
    from preview_post import denoise, grade, layer
    f = OpenEXR.File(src, separate_channels=True)
    c = denoise(layer(f, 'Combined'), layer(f, 'Denoising Albedo'), layer(f, 'Denoising Normal'))
    # Darker away from the ball, so that it stands out at the size of a phone's icon.
    y, x = np.mgrid[-WIDE / 2:WIDE / 2:c.shape[0] * 1j, -WIDE / 2:WIDE / 2:c.shape[1] * 1j]
    far = np.clip((np.hypot(x - .06, y - .03) - .30) / .50, 0, 1); low = np.clip(y / .5, 0, 1)
    c = grade(c * (1 - far * far * (3 - 2 * far) * (.35 + .30 * low))[..., None], exposure, bloom)
    Image.fromarray((np.clip(c, 0, 1) * 255 + .5).astype(np.uint8)).save(dst)

def install(src):
    with Image.open(src) as i: wide = i.convert('RGB')
    n = wide.width; edge = round(n * (1 - 1 / WIDE) / 2); icon = wide.crop((edge, edge, n - edge, n - edge))
    size = lambda picture, s: picture.resize((s, s), Image.LANCZOS)
    for path, s in (('art/AppIcon.png', 1024), ('docs/store/icon-1024.png', 1024), ('docs/store/icon-512.png', 512), ('public/icon-192.png', 192),
                    ('ios/App/App/Assets.xcassets/AppIcon.appiconset/AppIcon-512@2x.png', 1024)):
        size(icon, s).save(os.path.join(TOP, path), optimize=True)
    for density, scale in (('mdpi', 1), ('hdpi', 1.5), ('xhdpi', 2), ('xxhdpi', 3), ('xxxhdpi', 4)):
        folder = os.path.join(TOP, 'android', 'app', 'src', 'main', 'res', 'mipmap-' + density); s = round(48 * scale)
        mask = Image.new('L', (s * 8, s * 8)); ImageDraw.Draw(mask).ellipse((0, 0, s * 8 - 1, s * 8 - 1), fill=255)
        ring = size(icon, s); ring.putalpha(mask.resize((s, s), Image.LANCZOS))
        for name, picture in (('ic_launcher', size(icon, s)), ('ic_launcher_round', ring), ('ic_launcher_foreground', size(wide, round(108 * scale)))):
            picture.save(os.path.join(folder, name + '.webp'), quality=92, method=6)
            if os.path.exists(old := os.path.join(folder, name + '.png')): os.remove(old)              # two of the same name stop the build

if __name__ == '__main__':
    if '--install' in sys.argv: install(sys.argv[1])
    else: finish(sys.argv[1], sys.argv[2], *map(float, sys.argv[3:5]))
