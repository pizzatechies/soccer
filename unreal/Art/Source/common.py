"""
Shared by every model script. Runs inside Blender.

Frame: models are built in metres with Blender (x, y, z) = core (z, -x, y), where "core" is the frame the
game rules use (x right, y up, z toward the goal). Unreal's glTF importer turns Blender (x, y, z) into
100 * (x, -y, z), which is 100 * core (z, x, y): the ToUnreal mapping of the game.
"""
import bpy, math, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MESHES = os.path.join(HERE, '..', 'Export', 'Meshes')
TEXTURES = os.path.join(HERE, '..', 'Export', 'Textures')

def core(x, y, z):
    """A point or direction in the rules' frame, in Blender's."""
    return (z, -x, y)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name):
    m = bpy.data.materials.get(name)
    if not m:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
    return m

class Mesh:
    """Collects polygons, then makes one Blender object. Points are in Blender's frame."""
    def __init__(self, name):
        self.name = name
        self.v, self.f, self.uv, self.uv2, self.col, self.mat, self.smooth = [], [], [], [], [], [], []
        self.slots = []

    def slot(self, name):
        if name not in self.slots: self.slots.append(name)
        return self.slots.index(name)

    def poly(self, pts, uv=None, mat='Default', col=None, uv2=None, smooth=False):
        """A polygon, counter-clockwise seen from its front. col is one RGBA or one per corner."""
        i = len(self.v)
        n = len(pts)
        self.v.extend(pts)
        self.f.append(tuple(range(i, i + n)))
        self.uv.append(uv or [(0, 0), (1, 0), (1, 1), (0, 1)][:n])
        self.uv2.append(uv2)
        if col is not None and not hasattr(col[0], '__len__'): col = [col] * n
        self.col.append(col)
        self.mat.append(self.slot(mat))
        self.smooth.append(smooth)

    def tube(self, a, b, r0, r1=None, sides=8, mat='Default', caps=False, vscale=1.0, col=None):
        """A round bar from a to b."""
        r1 = r0 if r1 is None else r1
        a, b = np.array(a, float), np.array(b, float)
        d = b - a
        length = float(np.linalg.norm(d))
        d /= length
        up = np.array((0, 0, 1.0)) if abs(d[2]) < 0.9 else np.array((1.0, 0, 0))
        s = np.cross(up, d); s /= np.linalg.norm(s)
        t = np.cross(d, s)
        ring = lambda c, r: [tuple(c + r * (math.cos(2 * math.pi * k / sides) * s + math.sin(2 * math.pi * k / sides) * t)) for k in range(sides)]
        ra, rb = ring(a, r0), ring(b, r1)
        for k in range(sides):
            j = (k + 1) % sides
            u0, u1 = k / sides, (k + 1) / sides
            self.poly([ra[k], ra[j], rb[j], rb[k]], [(u0, 0), (u1, 0), (u1, length * vscale), (u0, length * vscale)], mat, col, smooth=True)
        if caps:
            self.poly(rb, [(0.5, 0.5)] * sides, mat, col)
            self.poly(ra[::-1], [(0.5, 0.5)] * sides, mat, col)

    def box(self, lo, hi, mat='Default', scale=1.0):
        (x0, y0, z0), (x1, y1, z1) = lo, hi
        c = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        for q in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            p = [c[i] for i in q]
            w = math.dist(p[0], p[1]) * scale; h = math.dist(p[1], p[2]) * scale
            self.poly(p, [(0, 0), (w, 0), (w, h), (0, h)], mat)

    def build(self, weld=False):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(self.v, [], self.f)
        for s in self.slots: me.materials.append(material(s))
        me.polygons.foreach_set('material_index', self.mat)
        me.polygons.foreach_set('use_smooth', self.smooth)
        flat = [c for uv in self.uv for p in uv for c in p]
        me.uv_layers.new(name='UVMap').data.foreach_set('uv', flat)
        if any(u is not None for u in self.uv2):
            flat = [c for uv, u2 in zip(self.uv, self.uv2) for p in (u2 or [(0, 0)] * len(uv)) for c in p]
            me.uv_layers.new(name='UV2').data.foreach_set('uv', flat)
        if any(c is not None for c in self.col):
            flat = [c for uv, cc in zip(self.uv, self.col) for p in (cc or [(1, 1, 1, 1)] * len(uv)) for c in p]
            me.color_attributes.new(name='Color', type='BYTE_COLOR', domain='CORNER').data.foreach_set('color', flat)
        me.update()
        if weld:
            import bmesh
            bm = bmesh.new(); bm.from_mesh(me)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
            bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob

def link(name, me):
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob

def export(obs, name=None):
    """Writes one object (or a list) to Export/Meshes/<name>.glb, without textures."""
    obs = obs if isinstance(obs, (list, tuple)) else [obs]
    name = name or obs[0].name
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    os.makedirs(MESHES, exist_ok=True)
    path = os.path.join(MESHES, name + '.glb')
    skinned = any(o.type == 'ARMATURE' for o in obs)
    bpy.ops.export_scene.gltf(
        filepath=path, export_format='GLB', use_selection=True, export_yup=True, export_apply=False,
        export_image_format='NONE', export_animations=False, export_skins=skinned, export_morph=skinned,
        export_all_influences=False, export_def_bones=False)
    tris = sum(len(p.vertices) - 2 for o in obs if o.type == 'MESH' for p in o.data.polygons)
    print(f'ART {name}: {tris} triangles, {os.path.getsize(path) // 1024} KB')
