"""
MakeHuman's CC0 asset pack: photo skins, eyes, teeth, lashes, brows and hair, fetched once into .cache (not committed)
and fitted to any body from body.py. The pack's own index gives CC0 for every piece used here.
"""
import hashlib, io, os, shutil, urllib.request, zipfile
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PACK = os.path.join(HERE, '.cache', 'makehuman_system_assets_cc0.zip')
URL = 'https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip'
SHA = 'b542127a8e25547c7c29c19f2d1d2adb9a664c80396ecd694095dbc8028a0107'
_zip = None

def pack():
    global _zip
    if _zip: return _zip
    if not os.path.exists(PACK):
        os.makedirs(os.path.dirname(PACK), exist_ok=True)
        with urllib.request.urlopen(URL) as r, open(PACK + '.part', 'wb') as f: shutil.copyfileobj(r, f)
        os.replace(PACK + '.part', PACK)
    h = hashlib.sha256()
    with open(PACK, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''): h.update(b)
    if h.hexdigest() != SHA: raise SystemExit(f'{PACK} is not the file this was built with. Delete it and run again.')
    _zip = zipfile.ZipFile(PACK)
    return _zip

def text(path): return pack().read(path).decode('utf8', 'replace').splitlines()
def image(path):
    from PIL import Image
    return Image.open(io.BytesIO(pack().read(path)))

class Piece:
    """Something worn on the body: its points hang on three points of the base mesh each."""
    def __init__(self, path):
        self.uv, self.f, self.fuv = [], [], []
        for l in text(path + '.obj'):
            k = l.split()
            if not k: continue
            if k[0] == 'vt': self.uv.append([float(x) for x in k[1:3]])
            elif k[0] == 'f':
                c = [t.split('/') for t in k[1:]]
                if len(c) == 3: c.append(c[2])
                self.f.append([int(t[0]) - 1 for t in c]); self.fuv.append([int(t[1]) - 1 for t in c])
        self.f, self.fuv, self.uv = np.array(self.f), np.array(self.fuv), np.array(self.uv)
        self.scale, rows, on = {}, [], False
        for l in text(path + '.mhclo'):
            k = l.split()
            if not k or k[0].startswith('#'): continue
            if k[0] in ('x_scale', 'y_scale', 'z_scale'): self.scale[k[0][0]] = (int(k[1]), int(k[2]), float(k[3]))
            elif k[0] == 'verts': on = True
            elif on and k[0].lstrip('-').isdigit():
                rows.append([float(x) for x in k] if len(k) >= 9 else [int(k[0])] * 3 + [1, 0, 0, 0, 0, 0])
            elif on: on = False
        r = np.array([x[:9] for x in rows])
        self.on, self.share, self.off = r[:, :3].astype(int), r[:, 3:6], r[:, 6:9]

    def fit(self, v):
        """The piece's points on a body, in Blender's frame. MakeHuman's (x, y, z) is Blender's (x, -z, y)."""
        s = [abs(v[a][ax] - v[b][ax]) / d for (a, b, d), ax in ((self.scale[k], i) for k, i in (('x', 0), ('y', 2), ('z', 1)))]
        o = self.off * s
        return (v[self.on] * self.share[..., None]).sum(1) + np.stack([o[:, 0], -o[:, 2], o[:, 1]], 1)

    def weights(self, w): return (w[self.on] * self.share[..., None]).sum(1)
