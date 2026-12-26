"""The app's icon: one picture, at every size that Android, iPhone, the web and the stores ask for."""
import glob, os, unittest
import numpy as np
from PIL import Image
from glb import ART

TOP = os.path.join(ART, '..', '..'); RES = os.path.join(TOP, 'android', 'app', 'src', 'main', 'res')
IOS = os.path.join(TOP, 'ios', 'App', 'App', 'Assets.xcassets', 'AppIcon.appiconset', 'AppIcon-512@2x.png')
DENSITY = dict(mdpi=1, hdpi=1.5, xhdpi=2, xxhdpi=3, xxxhdpi=4)

def picture(*path):
    with Image.open(os.path.join(TOP, *path)) as i: i.load(); return i
def android(density, icon):
    files = glob.glob(os.path.join(RES, 'mipmap-' + density, icon + '.*'))
    if len(files) != 1: raise AssertionError(f'{density} {icon}: one picture, not {files}')
    return picture(files[0])
def small(image):
    """Coarse enough that resizing and compression don't count as a difference."""
    return np.asarray(image.convert('RGB').resize((16, 16), Image.BILINEAR), float)
def apart(image, master, keep=slice(None)): return float(np.abs(small(image)[keep] - small(master)[keep]).mean())

class Icon(unittest.TestCase):
    @classmethod
    def setUpClass(cls): cls.master = picture('art', 'AppIcon.png')

    def test_stores_web_and_iphone_show_the_same_picture(self):
        self.assertEqual(self.master.size, (1024, 1024))
        for path, size in ((IOS, 1024), ('docs/store/icon-1024.png', 1024), ('docs/store/icon-512.png', 512), ('public/icon-192.png', 192)):
            i = picture(path); self.assertEqual(i.size, (size, size), path); self.assertLess(apart(i, self.master), 2, path)
            self.assertEqual(i.mode, 'RGB', path + ': the App Store refuses an icon with transparency')

    def test_android_has_every_size_once(self):
        for name, scale in DENSITY.items():
            for icon, dp in (('ic_launcher', 48), ('ic_launcher_round', 48), ('ic_launcher_foreground', 108)):
                self.assertEqual(android(name, icon).size, (round(dp * scale),) * 2, (name, icon))

    def test_android_shows_the_same_picture(self):
        inside = np.hypot(*(np.mgrid[:16, :16] - 7.5)) < 6.5
        for name in DENSITY:
            self.assertLess(apart(android(name, 'ic_launcher'), self.master), 4, name)
            wide = android(name, 'ic_launcher_foreground'); n = wide.width                     # launchers show the middle two thirds
            self.assertLess(apart(wide.crop((n // 6, n // 6, n - n // 6, n - n // 6)), self.master), 6, name)
            ring = android(name, 'ic_launcher_round').convert('RGBA'); self.assertLess(apart(ring, self.master, inside), 5, name)
            a = np.asarray(ring)[..., 3]; m = len(a) // 2; self.assertEqual((a[0, 0], a[m, m]), (0, 255), name)

    def test_the_launcher_may_cut_a_circle(self):
        """The wide picture fills its square, so no launcher's shape shows an empty edge."""
        wide = android('xxxhdpi', 'ic_launcher_foreground'); self.assertEqual(np.asarray(wide.convert('RGBA'))[..., 3].min(), 255)

if __name__ == '__main__': unittest.main()
