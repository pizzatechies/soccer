"""
Exports SK_Player, SK_Keeper and SK_Head_01..08, each with four levels of detail, on one skeleton with the Unreal
mannequin's bone names. A player is a body and a head that share the skeleton: any head goes on any body.

  blender -b --factory-startup --python player.py -- [player] [keeper] [01 02 ...]
"""
import bpy, os, sys
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import export, link, material, reset
import cloth, faces, head_mesh as H, player_mesh as P

def skeleton():
    b = H.base(); J = b.joints(H.shared()[0])
    ob = link('Skeleton', bpy.data.armatures.new('Skeleton')); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT'); made = {}
    for n in b.bones:
        e = ob.data.edit_bones.new(n.replace('Root', 'root')); h, t = J[n]
        e.head, e.tail = Vector(h), Vector(t if np.linalg.norm(t - h) > .004 else h + (0, 0, .05)); e.roll = b.roll[n]
        if n == 'Root': e.head, e.tail = (0, 0, 0), (0, 0, .1)
        if b.parent[n]: e.parent = made[b.parent[n]]
        made[n] = e
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob

def assemble(name, layers, bones):
    """One mesh from layers dict(mat, v, f, uv, [uv2], w, [col], [normals], [morphs])."""
    at, V, Fs, uv, uv2, col, mats, slot, W, N = 0, [], [], [], [], [], [], [], [], []
    keys = sorted({k for l in layers for k in l.get('morphs') or {}}); move = {k: [] for k in keys}
    for l in layers:
        n = len(l['v']); V.append(l['v']); W.append(l['w']); f = np.asarray(l['f']); Fs += (f + at).tolist()
        c = len(f) * f.shape[1]
        uv.append(np.asarray(l['uv'], float).reshape(c, 2)); uv2.append(np.asarray(l['uv2'], float).reshape(c, 2) if l.get('uv2') is not None else np.full((c, 2), -1.0))
        k = l.get('col', (1, 1, 1)); k = np.broadcast_to(k, (n, 3)) if np.ndim(k) == 1 else k
        col.append(np.concatenate([k[f.ravel()], np.ones((c, 1))], 1)); N.append(l.get('normals') if l.get('normals') is not None else np.zeros((n, 3)))
        if l['mat'] not in mats: mats.append(l['mat'])
        slot += [mats.index(l['mat'])] * len(f); at += n
        for q in keys: move[q].append((l.get('morphs') or {}).get(q, np.zeros((n, 3))))
    V, W, N = np.concatenate(V), np.concatenate(W), np.concatenate(N)
    me = bpy.data.meshes.new(name); me.from_pydata(V.tolist(), [], Fs)
    for m in mats: me.materials.append(material(m))
    me.polygons.foreach_set('material_index', slot); me.polygons.foreach_set('use_smooth', [True] * len(Fs))
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.concatenate(uv).ravel())
    if any(l.get('uv2') is not None for l in layers): me.uv_layers.new(name='UV2').data.foreach_set('uv', np.concatenate(uv2).ravel())
    if any('col' in l for l in layers): me.color_attributes.new(name='Color', type='BYTE_COLOR', domain='CORNER').data.foreach_set('color', np.concatenate(col).astype(np.float32).ravel())
    me.update(); ob = link(name, me)
    names = [n.replace('Root', 'root') for n in H.base().bones]
    top = np.argsort(-W, 1)[:, :4]; share = np.take_along_axis(W, top, 1); share[share < .01] = 0; share /= share.sum(1, keepdims=True)
    for j, n in enumerate(names):
        g = ob.vertex_groups.new(name=n); rows, cols = np.nonzero((top == j) & (share > 0))
        for i, c in zip(rows, cols): g.add([int(i)], float(share[i, c]), 'REPLACE')
    if keys:
        ob.shape_key_add(name='Basis')
        for k in keys: ob.shape_key_add(name=k).data.foreach_set('co', (V + np.concatenate(move[k])).ravel())
    if np.abs(N).max() > 0:
        me.use_auto_smooth = True; me.normals_split_custom_set_from_vertices(N.tolist())
    ob.parent = bones; ob.modifiers.new('Armature', 'ARMATURE').object = bones
    return ob

def thin(l, tris):
    """A layer with fewer triangles. Weights and face moves come from the nearest points of the full one."""
    now = 2 * len(l['f'])
    if now <= tris: return l
    me = bpy.data.meshes.new('t'); me.from_pydata(l['v'].tolist(), [], l['f'].tolist())
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.asarray(l['uv'], float).ravel())
    if l.get('uv2') is not None: me.uv_layers.new(name='UV2').data.foreach_set('uv', np.asarray(l['uv2'], float).ravel())
    ob = link('t', me); m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = tris / now; m.use_collapse_triangulate = True
    out = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(ob)
    v = np.zeros(len(out.vertices) * 3); out.vertices.foreach_get('co', v); v = v.reshape(-1, 3)
    f = np.zeros(len(out.loops), int); out.loops.foreach_get('vertex_index', f)
    def corner(n): a = np.zeros(len(out.loops) * 2); out.uv_layers[n].data.foreach_get('uv', a); return a.reshape(-1, 3, 2)
    t = KDTree(len(l['v']))
    for i, p in enumerate(l['v']): t.insert(p, i)
    t.balance(); near = [t.find_n(p, 3) for p in v]
    i = np.array([[q[1] for q in r] for r in near]); k = np.array([[1 / (q[2] + 1e-4) for q in r] for r in near]); k = (k / k.sum(1, keepdims=True))[..., None]
    pick = lambda a: (np.asarray(a)[i] * k).sum(1)
    r = dict(l, v=v, f=f.reshape(-1, 3), uv=corner('UVMap'), w=pick(l['w']))
    if l.get('uv2') is not None: r['uv2'] = corner('UV2')
    if l.get('morphs'): r['morphs'] = {n: pick(d) for n, d in l['morphs'].items()}
    if l.get('normals') is not None: r['normals'] = pick(l['normals'])
    return r

def mouth(l, t):
    """The teeth of a close-up head, thinned one by one so that each keeps its shape, and the gums."""
    out = []
    for k in np.unique(t.tooth):
        on = t.tooth[l['f'][:, 0]] == k; used, f = np.unique(l['f'][on], return_inverse=True)
        q = dict(l, v=l['v'][used], f=f.reshape(-1, 4), uv=l['uv'][on], w=l['w'][used], morphs={n: d[used] for n, d in l['morphs'].items()})
        q = thin(q, 620 if k == 0 else 56 if abs(q['v'][:, 0].mean()) < .017 else 26)
        if k: q['morphs'] = {'Talk_Open': t.jaw(q['v']) * (k in t.low)}                       # exactly rigid, also after thinning
        out.append(q)
    return out

def body(keeper, bones):
    p = P.Player(keeper); d = cloth.dress(p); name = 'SK_Keeper' if keeper else 'SK_Player'
    limbs = next(q for q in p.parts if q.name == 'M_Body')
    limbs = dict(mat='M_Body', v=limbs.v, f=limbs.f, uv=limbs.uv, w=limbs.w)
    def piece(zone, level):
        q = p.flat[zone]; m = d[zone][level] if zone in d else q
        v, f, uv, uv2, w = P.rim(m['v'], m['f'], m['uv'], m['uv2'], m['w'], q['thick'], q['deep'])
        return dict(mat='M_Kit', v=v, f=f, uv=uv, uv2=uv2, w=w, col=np.array(P.ZONE[zone], float))
    zones = list(p.flat)
    share = dict(shirt=.40, shorts=.16, sock=.11, boot=.13, glove=.20)
    for lod, total in enumerate((None, 9300, 2900, 850)):
        kit = [piece(z, 1 if lod == 0 else 0) for z in zones]; skin = limbs
        if lod:
            left = total * (.74 if not keeper else .97); all_ = sum(share[z] for z in zones)
            kit = [thin(k, int(left * share[z] / all_)) for z, k in zip(zones, kit)]; skin = thin(limbs, int(total - left))
        elif keeper: kit = [thin(k, 4200) if z == 'glove' else k for z, k in zip(zones, kit)]
        if lod:                                                     # the studs go; the soles stay on the ground
            q = kit[zones.index('boot')]; shoe = q['v']; low = shoe[np.unique(q['f']), 2].min(); shoe[shoe[:, 2] < low + .012, 2] -= low
        ob = assemble(name + (f'_LOD{lod}' if lod else ''), kit + [skin], bones); export([ob, bones], ob.name); bpy.data.objects.remove(ob)

def head(face, bones):
    h = H.Head(face); name = 'SK_Head_' + face['name']
    def layer(l):
        r = dict(mat=l.name, v=l.v, f=l.f, uv=l.uv, w=l.w, morphs=l.morphs)
        if hasattr(l, 'normals'): r['normals'] = l.normals
        r['col'] = np.repeat(l.random[:, None], 3, 1) if hasattr(l, 'random') else np.ones(3)
        return r
    full = {l.name: layer(l) for l in h.layers}
    t = next(l for l in h.layers if l.name == 'M_Teeth'); rows = layer(t.rows)
    want = [dict(M_Eye=1100, M_Cornea=700), dict(M_Head=3000, M_Eye=260, M_Cornea=160, M_Lash=200, M_Brow=100), dict(M_Head=680, M_Eye=60, M_Brow=48), dict(M_Head=300, M_Eye=20)]
    for lod in range(4):
        ls = []
        for n, l in full.items():
            if n == 'M_Hair':
                if lod < 3: ls.append(layer(h.hair((1, 2, 7)[lod])))
            elif n == 'M_Teeth':
                if lod < 2: ls += mouth(l, t) if lod == 0 else [rows]
            elif lod == 0 or n in want[lod]: ls.append(thin(l, want[lod].get(n, 10 ** 9)))
        if lod > 1:
            for l in ls: l['morphs'] = {}
        ob = assemble(name + (f'_LOD{lod}' if lod else ''), ls, bones); export([ob, bones], ob.name); bpy.data.objects.remove(ob)

if __name__ == '__main__':
    reset(); bones = skeleton(); want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for k, name in ((False, 'player'), (True, 'keeper')):
        if not want or name in want: body(k, bones)
    for f in faces.FACES:
        if not want or f['name'] in want: head(f, bones)
