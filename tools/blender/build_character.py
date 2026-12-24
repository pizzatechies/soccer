"""
Builds the film-style cartoon footballer and exports public/models/character.glb.

Run headless:  blender -b --factory-startup --python tools/blender/build_character.py [-- --preview]

Coordinates are the game's: metres, y up, +z forward, feet near y = 0. The body is modelled in the
rig's bind pose (every joint at rest except the arms, out 0.35 rad), skinned to an armature whose bones
are named after the game's rig groups. The game binds its own rig groups as the bones and only reads
joint indices and weights from the file (src/game/character.ts).

What the file holds:
  Body       skinned; materials Skin, Shirt, Shorts, Socks, Trim, Boot, Sole
  BodyLOD    the same, lighter, for distant players
  Head       rigid, in the head's frame (centre of the head, before the game's head scale), with
             shape keys Smile and Open and a colour attribute that tints lips and cheeks
  HeadLOD    lighter, no shape keys
  EyeL, EyeR, Mouth   empties: where the game puts the eyes and the open mouth
  Hair_Quiff, Hair_Curls, Hair_Braids, Hair_Buzz, Hair_TiedBack (+ _lod), Brows, Beard
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
OUT = os.path.join(ROOT, 'public', 'models', 'character.glb')
PREVIEW = '--preview' in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
view_layer = bpy.context.view_layer

def B(p):  # game (x, y, z) -> Blender (x, -z, y)
    return Vector((p[0], -p[2], p[1]))

def G(v):  # Blender -> game
    return Vector((v[0], v[2], -v[1]))

# ------------------------------------------------------------------ the rig, in the bind pose
HIP_Y, THIGH, SHIN, UPPER_ARM, FORE_ARM = 0.86, 0.43, 0.4, 0.3, 0.27
A_POSE = 0.35
SHOULDER_Y, SHOULDER_X = 1.45, 0.205

def arm_dir(side):
    return Vector((side * math.sin(A_POSE), -math.cos(A_POSE), 0))

def P(*a):
    return Vector(a)

J = {}
for side, s in ((-1, 'L'), (1, 'R')):
    hip = P(side * 0.1, HIP_Y, 0)
    J['hip' + s] = hip
    J['knee' + s] = hip + P(0, -THIGH, 0)
    J['ankle' + s] = hip + P(0, -THIGH - SHIN, 0)
    sh = P(side * SHOULDER_X, SHOULDER_Y, 0)
    J['shoulder' + s] = sh
    J['elbow' + s] = sh + arm_dir(side) * UPPER_ARM
    J['wrist' + s] = sh + arm_dir(side) * (UPPER_ARM + FORE_ARM)

# ------------------------------------------------------------------ metaball sculpting
K = 1 / 0.575  # surface radius -> metaball radius (stiffness 2, threshold 0.6)

class Sculpt:
    def __init__(self, name, res):
        self.mb = bpy.data.metaballs.new(name)
        self.mb.resolution = self.mb.render_resolution = res
        self.mb.threshold = 0.6
        self.ob = bpy.data.objects.new(name, self.mb)
        scene.collection.objects.link(self.ob)

    def ball(self, c, r, negative=False):
        e = self.mb.elements.new(); e.type = 'BALL'; e.co = B(c); e.radius = r * K
        e.use_negative = negative

    def ellipsoid(self, c, size, r=None):
        """size: half sizes along game x, y, z."""
        r = r or max(size)
        e = self.mb.elements.new(); e.type = 'ELLIPSOID'; e.co = B(c); e.radius = r * K
        e.size_x, e.size_y, e.size_z = size[0] / r, size[2] / r, size[1] / r

    def chain(self, a, b, r0, r1, bulge=0.0):
        """Balls from a to b, radius r0 to r1, with an optional bulge in the middle."""
        L = (b - a).length
        n = max(2, int(L / (min(r0, r1) * 0.45)) + 1)
        for i in range(n):
            t = i / (n - 1)
            self.ball(a.lerp(b, t), (r0 + (r1 - r0) * t) * (1 + bulge * math.sin(math.pi * t)))

    def mesh(self, name):
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(self.ob.evaluated_get(dg))
        me.name = name
        bpy.data.objects.remove(self.ob)
        return me

def link(name, me):
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob

def apply_mods(ob, mods):
    for kind, opts in mods:
        md = ob.modifiers.new(kind, kind)
        for k, v in opts.items(): setattr(md, k, v)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    bpy.data.meshes.remove(old)

def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

def decimate_to(ob, target):
    have = tris(ob)
    if have > target: apply_mods(ob, [('DECIMATE', {'ratio': target / have})])

# ------------------------------------------------------------------ the body
def sculpt_body():
    s = Sculpt('BodySculpt', 0.0085)
    # Torso: pelvis, belly, ribcage, chest and shoulder girdle, with pecs, lats, glutes and traps.
    s.ellipsoid(P(0, 0.94, -0.005), (0.146, 0.1, 0.108))
    s.ellipsoid(P(0, 1.07, 0.004), (0.142, 0.11, 0.1))
    s.ellipsoid(P(0, 1.25, 0.006), (0.18, 0.13, 0.118))
    s.ellipsoid(P(0, 1.39, 0.0), (0.205, 0.075, 0.108))
    for side in (-1, 1):
        s.ellipsoid(P(side * 0.075, 1.33, 0.052), (0.078, 0.058, 0.05))       # pecs
        s.ellipsoid(P(side * 0.115, 1.27, -0.035), (0.075, 0.11, 0.06))     # lats
        s.ellipsoid(P(side * 0.064, 0.885, -0.05), (0.07, 0.07, 0.058))     # glutes
        s.ellipsoid(P(side * 0.085, 1.475, -0.02), (0.085, 0.04, 0.055))     # traps
        s.ball(J['shoulder' + ('L' if side < 0 else 'R')] + P(side * -0.005, -0.01, 0), 0.068)  # deltoid
    s.chain(P(0, 1.45, -0.012), P(0, 1.69, 0.0), 0.056, 0.05)             # neck
    for i in range(9):                                                      # the gap between the thighs
        s.ball(P(0, 0.79 - i * 0.045, 0.0), 0.03 if i else 0.02, negative=True)
    for side, k in ((-1, 'L'), (1, 'R')):
        hip, knee, ankle = J['hip' + k], J['knee' + k], J['ankle' + k]
        s.chain(hip + P(side * 0.008, 0.02, 0), knee, 0.084, 0.054)
        s.ellipsoid(hip + P(side * 0.012, -0.19, 0.022), (0.066, 0.13, 0.068))  # quads
        s.ball(knee + P(0, 0, 0.012), 0.05)
        s.chain(knee, ankle + P(0, 0.02, 0), 0.05, 0.033)
        s.ellipsoid(knee + P(0, -0.13, -0.022), (0.05, 0.1, 0.056))           # calf
        sh, el, wr = J['shoulder' + k], J['elbow' + k], J['wrist' + k]
        d = arm_dir(side)
        s.chain(sh + d * 0.02, el, 0.058, 0.044)
        s.ellipsoid(sh + d * 0.15 + P(0, 0, 0.012), (0.048, 0.075, 0.05))    # biceps
        s.chain(el, wr, 0.044, 0.031)
        s.ellipsoid(el + d * 0.07 + P(0, 0, 0.004), (0.045, 0.075, 0.047))  # forearm
        # Hand: palm, fingers curled a little toward the body, and a thumb pointing forward.
        s.ellipsoid(wr + d * 0.045, (0.022, 0.045, 0.042))
        s.ellipsoid(wr + d * 0.1 + P(-side * 0.006, 0, 0.004), (0.019, 0.042, 0.039))
        s.chain(wr + d * 0.025 + P(0, 0, 0.025), wr + d * 0.075 + P(-side * 0.004, 0, 0.048), 0.016, 0.012)
    me = s.mesh('Body')
    ob = link('Body', me)
    for p in me.polygons: p.use_smooth = True
    return ob

# ------------------------------------------------------------------ armature
BONES = [  # name, head, tail, parent
    ('body', P(0, 0.86, 0), P(0, 1.56, 0), None),
    ('head', P(0, 1.62, 0), P(0, 1.95, 0), 'body'),
]
for side, k in ((-1, 'L'), (1, 'R')):
    d = arm_dir(side)
    BONES += [
        ('leg' + k, J['hip' + k], J['knee' + k], 'body'),
        ('shin' + k, J['knee' + k], J['ankle' + k], 'leg' + k),
        ('foot' + k, J['ankle' + k], J['ankle' + k] + P(0, -0.04, 0.16), 'shin' + k),
        ('arm' + k, J['shoulder' + k], J['elbow' + k], 'body'),
        ('fore' + k, J['elbow' + k], J['wrist' + k] + d * 0.13, 'arm' + k),
    ]

def build_rig():
    data = bpy.data.armatures.new('Rig')
    rig = link('Rig', data)
    view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for name, h, t, parent in BONES:
        eb = data.edit_bones.new(name)
        eb.head, eb.tail = B(h), B(t)
        if parent: eb.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    return rig

def skin_to(rig, ob):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True); rig.select_set(True)
    view_layer.objects.active = rig
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')

def weights(ob):
    """Per vertex: {bone: weight}."""
    names = [g.name for g in ob.vertex_groups]
    return [{names[g.group]: g.weight for g in v.groups if g.weight > 0.001} for v in ob.data.vertices]

def set_weight(ob, vids, bone):
    vg = ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)
    for g in ob.vertex_groups:
        if g.name != bone: g.remove(vids)
    vg.add(vids, 1.0, 'REPLACE')

# ------------------------------------------------------------------ regions of the kit
def dominant(w):
    return max(w, key=w.get) if w else 'body'

def limb_t(p, k, a, b):
    """How far along a limb from joint a toward b, and the distance from its axis."""
    ja, jb = J[a + k], J[b + k]
    d = (jb - ja).normalized()
    t = (p - ja).dot(d)
    return t, (p - ja - d * t).length

def region(p, w):
    """Which part of the kit covers this bind-pose point: shirt, shorts, socks, boot or skin."""
    bone = dominant(w)
    k = bone[-1] if bone[-1] in 'LR' else ''
    if bone in ('armL', 'armR', 'foreL', 'foreR'):
        t, _ = limb_t(p, k, 'shoulder', 'elbow')
        return 'shirt' if t < 0.15 else 'skin'
    if bone == 'body' or bone == 'head':
        if p.y > 1.52 - 0.028 * max(0.0, min(1.0, p.z / 0.07)) and abs(p.x) < 0.11: return 'skin'  # neck
        if p.y > 0.935: return 'shirt'
        return 'shorts'
    if bone in ('legL', 'legR'):
        return 'shorts' if p.y > 0.64 else 'skin'
    if bone in ('shinL', 'shinR'):
        if p.y > 0.395: return 'skin'
        return 'socks' if p.y > 0.06 else 'boot'
    return 'boot'

def inside(p, w, part, margin):
    """Is the point covered by this part of the kit by at least the margin (so skin there can go)?"""
    bone = dominant(w)
    k = bone[-1] if bone[-1] in 'LR' else ''
    if part == 'shirt':
        if bone in ('armL', 'armR', 'foreL', 'foreR'):
            return limb_t(p, k, 'shoulder', 'elbow')[0] < 0.15 - margin
        return bone in ('body', 'head') and 0.935 + margin < p.y < 1.49
    if part == 'shorts':
        if bone == 'body': return p.y < 1.0
        return bone in ('legL', 'legR') and p.y > 0.64 + margin
    if part == 'socks':
        return bone in ('shinL', 'shinR') and 0.02 < p.y < 0.395 - margin
    return False

MATS = ['Skin', 'Shirt', 'Shorts', 'Socks', 'Trim', 'Boot', 'Sole']
for m in MATS:
    mm = bpy.data.materials.new(m)
    mm.use_nodes = True

def mat_index(name):
    return MATS.index(name)

def on_arm(p):
    """Which arm a point is on ('L', 'R' or ''), by how close it is to the arm's axis."""
    k = 'L' if p.x < 0 else 'R'
    t, dist = limb_t(p, k, 'shoulder', 'elbow')
    return k if t > 0.03 and dist < 0.08 else ''

def coarse(p, bone, part):
    """The rough area of a kit part, a little bigger than it, before its hems are cut."""
    k = bone[-1] if bone[-1] in 'LR' else ''
    if part == 'shirt':
        if on_arm(p): return limb_t(p, on_arm(p), 'shoulder', 'elbow')[0] < 0.21
        return 0.89 < p.y < 1.6 and not bone.startswith(('leg', 'shin', 'foot'))
    if part == 'shorts':
        if bone == 'body': return p.y < 1.06
        return bone.startswith('leg') and p.y > 0.58
    if part == 'socks':
        return bone.startswith('shin') and 0.02 < p.y < 0.45
    return False

def cuts(part):
    """Hem planes per kit part: (which faces, a point on the plane, the normal of the side cut away)."""
    up, down = P(0, 1, 0), P(0, -1, 0)
    torso = lambda b: b in ('body', 'head')
    if part == 'shirt':
        out = [(lambda b, p: not on_arm(p), P(0, 0.935, 0), down), (lambda b, p: not on_arm(p), P(0, 1.525, 0), P(0, 1, 0.35))]
        for side, k in ((-1, 'L'), (1, 'R')):
            d = arm_dir(side)
            out.append((lambda b, p, k=k: on_arm(p) == k, J['shoulder' + k] + d * 0.15, d))
        return out
    if part == 'shorts':
        return [(lambda b, p: b == 'body', P(0, 1.0, 0), up), (lambda b, p: b.startswith('leg'), P(0, 0.64, 0), down)]
    return [(lambda b, p: True, P(0, 0.395, 0), up), (lambda b, p: True, P(0, 0.06, 0), down)]

def shell(src, part, offset, flare, rim, mat, flare_if=lambda p: True):
    """A cloth shell: the body faces this part covers, cut clean at the hems, pushed out, the hems flared and turned in."""
    ob = src.copy(); ob.data = src.data.copy(); ob.name = part
    scene.collection.objects.link(ob)
    W = weights(src)
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    dom = {v.index: dominant(W[v.index]) for v in bm.verts}
    gone = [f for f in bm.faces if not all(coarse(G(v.co), dom[v.index], part) for v in f.verts)]
    bmesh.ops.delete(bm, geom=gone, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    for pick, co, no in cuts(part):
        deform = bm.verts.layers.deform.active
        names = [g.name for g in src.vertex_groups]
        def bone_of(v):
            w = {names[i]: x for i, x in v[deform].items()} if deform else {}
            return dominant(w)
        faces = [f for f in bm.faces if sum(pick(bone_of(v), G(v.co)) for v in f.verts) * 2 > len(f.verts)]
        if not faces: continue
        geom = list({e for f in faces for e in f.edges}) + list({v for f in faces for v in f.verts}) + faces
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=B(co), plane_no=B(no), clear_outer=True)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.normal_update()
    for v in bm.verts: v.co += v.normal * offset
    edge = [e for e in bm.edges if e.is_boundary]
    hem = {v for e in edge for v in e.verts}
    for v in hem:
        if flare_if(G(v.co)): v.co += v.normal * flare
    # Turn the hem in: a strip folding back toward the body, so the cloth has thickness.
    r = bmesh.ops.extrude_edge_only(bm, edges=edge)
    for v in [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]:
        v.co -= v.normal * (offset + flare + rim)
    for f in bm.faces: f.material_index = mat_index(mat)
    bm.to_mesh(ob.data); bm.free()
    return ob

def trim_band(ob, select, lift, inward, mat):
    """Extrude the boundary loop picked by select(p) into a band (collar, cuffs, sock tops)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bm.normal_update()
    edge = [e for e in bm.edges if e.is_boundary and all(select(G(v.co)) for v in e.verts)]
    if not edge:
        bm.free(); return
    r = bmesh.ops.extrude_edge_only(bm, edges=edge)
    for g in r['geom']:
        if isinstance(g, bmesh.types.BMVert):
            g.co += B(lift(G(g.co))) - B((0, 0, 0))
            g.co -= g.normal * inward
        if isinstance(g, bmesh.types.BMFace):
            g.material_index = mat_index(mat)
    bm.to_mesh(ob.data); bm.free()

def cylinder_uv(ob, axis_of):
    """u round the limb or body each point belongs to, v along it (metres)."""
    me = ob.data
    uvl = me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap')
    W = weights(ob)
    for poly in me.polygons:
        # One axis for the whole face, so a seam (body to sleeve) falls between faces, not across one.
        vis = [me.loops[li].vertex_index for li in poly.loop_indices]
        centre = sum((G(me.vertices[vi].co) for vi in vis), P(0, 0, 0)) / len(vis)
        wsum = {}
        for vi in vis:
            for k, v in W[vi].items(): wsum[k] = wsum.get(k, 0.0) + v
        o, d, fwd = axis_of(centre, wsum)
        side = d.cross(fwd).normalized()
        us = []
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            p = G(me.vertices[vi].co)
            q = p - o
            us.append((math.atan2(q.dot(side), q.dot(fwd)) / (2 * math.pi) + 0.5, q.dot(d)))
        if max(u for u, _ in us) - min(u for u, _ in us) > 0.5:
            us = [(u + 1 if u < 0.5 else u, v) for u, v in us]
        for li, uv in zip(poly.loop_indices, us): uvl.data[li].uv = uv

def axis_of(p, w):
    """The axis a point's u wraps round: its arm, its leg or the body, by the bone that moves it most."""
    bone = dominant(w)
    k = bone[-1] if bone[-1] in 'LR' else ''
    if bone.startswith(('arm', 'fore')) or on_arm(p):
        k = k or on_arm(p)
        return J['shoulder' + k], -arm_dir(-1 if k == 'L' else 1), P(0, 0, 1)
    if bone.startswith(('leg', 'shin', 'foot')):
        return J['hip' + k], P(0, 1, 0), P(0, 0, 1)
    return P(0, 0, 0), P(0, 1, 0), P(0, 0, 1)

def boot(side, k):
    """A boot with a high collar round the ankle, a toe box, a tongue and a studded sole."""
    a = J['ankle' + k]
    s = Sculpt('Boot' + k, 0.0065)
    s.ellipsoid(a + P(0, -0.035, -0.03), (0.05, 0.06, 0.062))
    s.ellipsoid(a + P(0, -0.048, 0.055), (0.048, 0.042, 0.085))
    s.ellipsoid(a + P(0, -0.052, 0.118), (0.043, 0.035, 0.05))
    s.ellipsoid(a + P(0, 0.005, -0.008), (0.045, 0.06, 0.045))
    s.ellipsoid(a + P(0, -0.012, 0.045), (0.03, 0.03, 0.045))  # tongue and laces
    ob = link('Boot' + k, s.mesh('Boot' + k))
    decimate_to(ob, 700)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = B(a + P(v.co.x * 0.094, -0.093 + v.co.z * 0.012, 0.045 + v.co.y * 0.255))
    for (x, z) in [(-0.028, -0.055), (0.028, -0.055), (-0.03, 0.075), (0.03, 0.075), (0, 0.135), (-0.03, 0.02), (0.03, 0.02)]:
        r = bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.0085, radius2=0.0055, depth=0.015)
        for v in r['verts']:
            q = v.co.copy()
            v.co = B(a + P(x + q.x, -0.105 + q.z, z + q.y))
    me = bpy.data.meshes.new('Sole' + k); bm.to_mesh(me); bm.free()
    sole = link('Sole' + k, me)
    for o, m, smooth in ((ob, 'Boot', True), (sole, 'Sole', False)):
        o.data.materials.clear()
        for n in MATS: o.data.materials.append(bpy.data.materials[n])
        for p in o.data.polygons: p.material_index = mat_index(m); p.use_smooth = smooth
    return [ob, sole]

def join(obs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    view_layer.objects.active = obs[0]
    bpy.ops.object.join()
    obs[0].name = name
    return obs[0]

report = {}

def build_body(rig):
    body = sculpt_body()
    apply_mods(body, [('SMOOTH', {'factor': 0.7, 'iterations': 8})])
    decimate_to(body, 9000)
    body.data.materials.clear()
    for m in MATS: body.data.materials.append(bpy.data.materials[m])
    skin_to(rig, body)
    shirt = shell(body, 'shirt', 0.017, 0.008, 0.004, 'Shirt')
    shorts = shell(body, 'shorts', 0.011, 0.013, 0.004, 'Shorts', flare_if=lambda p: p.y < 0.8)
    socks = shell(body, 'socks', 0.0045, 0.0, 0.002, 'Socks')
    # Collar, cuffs and the tops of the socks.
    trim_band(shirt, lambda p: p.y > 1.4 and abs(p.x) < 0.14, lambda p: (0, 0.016, 0), 0.006, 'Trim')
    trim_band(shirt, lambda p: abs(p.x) > 0.2 and p.y < 1.4, lambda p: tuple(arm_dir(1 if p.x > 0 else -1) * 0.014), -0.002, 'Trim')
    trim_band(socks, lambda p: p.y > 0.3, lambda p: (0, 0.022, 0), -0.004, 'Socks')
    # The skin the kit covers goes, keeping a little under each hem.
    W = weights(body)
    bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
    hidden = {v.index for v in bm.verts
              if any(inside(G(v.co), W[v.index], part, 0.03) for part in ('shirt', 'shorts', 'socks'))
              or G(v.co).y < 0.055}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.index in hidden for v in f.verts)], context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(body.data); bm.free()
    for p in body.data.polygons: p.material_index = mat_index('Skin')
    parts = [body, shirt, shorts, socks]
    for side, k in ((-1, 'L'), (1, 'R')):
        for o in boot(side, k):
            o.parent = rig
            md = o.modifiers.new('Armature', 'ARMATURE'); md.object = rig
            set_weight(o, list(range(len(o.data.vertices))), 'foot' + k)
            parts.append(o)
    whole = join(parts, 'Body')
    cylinder_uv(whole, axis_of)
    for p in whole.data.polygons:
        if p.material_index == mat_index('Sole'): p.use_smooth = False
    return whole

def lod_copy(ob, target, name):
    lod = ob.copy(); lod.data = ob.data.copy(); lod.name = name
    scene.collection.objects.link(lod)
    arm = [m for m in lod.modifiers if m.type == 'ARMATURE']
    keep = [(m.name, m.object) for m in arm]
    lod.modifiers.clear()
    decimate_to(lod, target)
    for n, o in keep:
        md = lod.modifiers.new(n, 'ARMATURE'); md.object = o
    return lod

rig = build_rig()
body = build_body(rig)
lod = lod_copy(body, 2200, 'BodyLOD')
import importlib.util
_spec = importlib.util.spec_from_file_location('build_head', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_head.py'))
head_mod = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(head_mod)
head_parts = head_mod.build({'B': B, 'G': G, 'link': link, 'apply_mods': apply_mods, 'decimate_to': decimate_to,
                             'tris': tris, 'scene': scene})
for o in head_parts:
    if o.type == 'MESH': print('HEADPART', o.name, tris(o), len(o.data.shape_keys.key_blocks) if o.data.shape_keys else 0)
    else: print('ANCHOR', o.name, [round(c, 4) for c in G(o.location)])

def per_material(ob):
    out = {}
    for p in ob.data.polygons:
        n = MATS[p.material_index]
        out[n] = out.get(n, 0) + len(p.vertices) - 2
    return out

print('JOINTS', [b.name for b in rig.data.bones])
print('BODY', tris(body), per_material(body))
print('LOD', tris(lod), per_material(lod))
lo = [min(G(v.co)[i] for v in body.data.vertices) for i in range(3)]
hi = [max(G(v.co)[i] for v in body.data.vertices) for i in range(3)]
print('BOUNDS', [round(a, 3) for a in lo], [round(a, 3) for a in hi])
# The shirt's back at the number's height, for the number plane.
back = [G(v.co) for v in body.data.vertices if abs(G(v.co).x) < 0.02 and abs(G(v.co).y - 1.24) < 0.02]
if back: print('SHIRT_BACK_Z', round(min(p.z for p in back), 4))

if PREVIEW:
    import importlib.util
    spec = importlib.util.spec_from_file_location('preview', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'preview.py'))
    pv = importlib.util.module_from_spec(spec); spec.loader.exec_module(pv)
    pv.render([body], os.environ.get('PREVIEW_OUT', '/tmp/preview'))
    pv.render_head([o for o in head_parts if o.type == 'MESH' and not o.name.endswith(('_lod', 'LOD'))],
                   os.environ.get('PREVIEW_OUT', '/tmp/preview'))

os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_yup=True, export_apply=False,
                          export_skins=True, export_morph=True, export_animations=False, export_colors=True)
print('BUILT', OUT, os.path.getsize(OUT))
