"""Reads the exported glTF files without Blender, in Unreal's frame (centimetres; X to the goal, Y right, Z up)."""
import json, os, struct
import numpy as np

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
MESHES = os.path.join(ART, 'Export', 'Meshes')
TEXTURES = os.path.join(ART, 'Export', 'Textures')
TYPES = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
WIDTH = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}

class Glb:
    def __init__(self, name):
        with open(os.path.join(MESHES, name + '.glb'), 'rb') as f: d = f.read()
        if d[:4] != b'glTF': raise ValueError(f'{name}.glb is not a glTF file. If it starts with "version https://git-lfs", run: git lfs pull')
        n = struct.unpack('<I', d[12:16])[0]
        self.j = json.loads(d[20:20 + n])
        self.b = d[28 + n:]
        self.name = name

    def read(self, i):
        a = self.j['accessors'][i]
        w = WIDTH[a['type']]
        t = np.dtype(TYPES[a['componentType']])
        out = np.zeros((a['count'], w), t)
        if 'bufferView' in a:
            v = self.j['bufferViews'][a['bufferView']]
            at = v.get('byteOffset', 0) + a.get('byteOffset', 0)
            step = v.get('byteStride', t.itemsize * w)
            raw = np.frombuffer(self.b, 'u1', step * (a['count'] - 1) + t.itemsize * w, at)
            idx = np.arange(a['count'])[:, None] * step + np.arange(t.itemsize * w)[None]
            out = raw[idx].copy().view(t).reshape(a['count'], w)
        if 'sparse' in a:                                                   # only the values that differ, as for a face's small moves
            q = a['sparse']; views = self.j['bufferViews']; at = lambda k: views[q[k]['bufferView']].get('byteOffset', 0) + q[k].get('byteOffset', 0)
            i = np.frombuffer(self.b, TYPES[q['indices']['componentType']], q['count'], at('indices')); out[i] = np.frombuffer(self.b, t, q['count'] * w, at('values')).reshape(-1, w)
        if a.get('normalized'): out = out.astype(float) / np.iinfo(t).max
        return out

    def parts(self):
        """(material name, positions in Unreal's frame, triangles, attribute reader) for each primitive."""
        for node in self.j['nodes']:
            if 'mesh' not in node: continue
            for key in ('translation', 'rotation', 'scale', 'matrix'):
                if key in node and 'skin' not in node: raise ValueError(f'{self.name}: the node has a {key}')
            for p in self.j['meshes'][node['mesh']]['primitives']:
                g = self.read(p['attributes']['POSITION']).astype(float)
                tri = self.read(p['indices']).reshape(-1, 3).astype(int)
                mat = self.j['materials'][p['material']]['name'] if 'material' in p else None
                yield mat, g[:, [0, 2, 1]] * 100, tri, (lambda k, p=p: self.read(p['attributes'][k]) if k in p['attributes'] else None)

    def points(self, mat=None): return np.concatenate([p for m, p, _, _ in self.parts() if mat in (None, m)])
    def bounds(self, mat=None):
        p = self.points(mat)
        return p.min(0), p.max(0)
    def triangles(self): return sum(len(t) for _, _, t, _ in self.parts())
    def materials(self): return sorted({m for m, _, _, _ in self.parts()})
