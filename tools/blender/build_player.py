"""
Builds the cartoon footballer's body parts and exports public/models/player.glb.

Run headless:  blender -b --factory-startup --python tools/blender/build_player.py

The game keeps its own jointed rig (src/game/stage.ts, makeFigure) and swaps these shapes onto it by
name, so every part is modelled in the frame of the joint it hangs from, in the game's units (metres,
y up, +z forward):
  Torso, Shorts           body frame (feet at y = 0)
  Head, Hair0..Hair2      head frame (centre of the head, before the cartoon head scale)
  Sleeve                  shoulder frame (pivot at 0, arm hangs down -y)
  ShortsLeg               hip frame
  Hand                    elbow frame (wrist at y = -0.27)
  Boot, Sole              ankle frame
Torso has u running round the body (for the stripes) and v up it.
"""
import bpy, bmesh, math, os
from mathutils import Vector

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'public', 'models', 'player.glb')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def B(p):  # game (x, y, z) -> Blender (x, -z, y)
    return Vector((p[0], -p[2], p[1]))

def G(v):  # Blender -> game
    return (v.x, v.z, -v.y)

def finish(name, me, smooth=True):
    for p in me.polygons: p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    ob.data.materials.clear(); ob.data.materials.append(m)
    return ob

def evaluated(ob, mods=()):
    """Apply modifiers (and metaball polygonising) and return a plain mesh."""
    for kind, opts in mods:
        md = ob.modifiers.new(kind, kind)
        for k, v in opts.items(): setattr(md, k, v)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob)
    return me

def rings(name, sections, seg=24, n=2.6, cap_top=True, cap_bottom=False):
    """A tube through superellipse rings: (y, half width, half depth, z offset)."""
    bm = bmesh.new()
    rows = []
    for (y, hw, hd, zo) in sections:
        row = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            c, s = math.cos(a), math.sin(a)
            x = hw * math.copysign(abs(s) ** (2 / n), s)
            z = zo + hd * math.copysign(abs(c) ** (2 / n), c)
            row.append(bm.verts.new(B((x, y, z))))
        rows.append(row)
    for r0, r1 in zip(rows, rows[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    if cap_top:
        y, hw, hd, zo = sections[-1]
        top = bm.verts.new(B((0, y + 0.01, zo)))
        for i in range(seg): bm.faces.new((rows[-1][i], rows[-1][(i + 1) % seg], top))
    if cap_bottom:
        y, hw, hd, zo = sections[0]
        bot = bm.verts.new(B((0, y - 0.01, zo)))
        for i in range(seg): bm.faces.new((rows[0][(i + 1) % seg], rows[0][i], bot))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name + '_src', me)
    scene.collection.objects.link(ob)
    return ob

# With Blender's falloff (stiffness 2) and threshold 0.6, a lone ball's surface sits at 0.575 of its
# radius; radii below are surface sizes and are scaled up by this.
K = 1 / 0.575

def blobs(name, elems, res=0.008, threshold=0.6):
    """A metaball shape from (kind, centre, surface radius, size xyz) in game coordinates."""
    mb = bpy.data.metaballs.new(name)
    mb.resolution = mb.render_resolution = res
    mb.threshold = threshold
    ob = bpy.data.objects.new(name + 'Blob', mb)
    scene.collection.objects.link(ob)
    for kind, c, r, size in elems:
        e = mb.elements.new()
        e.type = kind
        e.co = B(c)
        e.radius = r * K
        if kind == 'ELLIPSOID':
            sx, sy, sz = size  # game axes -> Blender axes (x, z, y)
            e.size_x, e.size_y, e.size_z = sx, sz, sy
        elif kind == 'CAPSULE':
            e.size_x = size[0]
    return ob

def decimated(me, tris, name):
    """Cut a polygonised shape down to about this many triangles."""
    have = sum(len(p.vertices) - 2 for p in me.polygons)
    if have <= tris: return me
    ob = bpy.data.objects.new(name + '_d', me)
    scene.collection.objects.link(ob)
    return evaluated(ob, [('DECIMATE', {'ratio': tris / have})])

def fit(me, lo, hi):
    """Scale and move a shape so its bounds (game axes) are exactly lo..hi."""
    a, b = bbox(me)
    for v in me.vertices:
        p = G(v.co)
        v.co = B(tuple(lo[i] + (p[i] - a[i]) / max(1e-6, b[i] - a[i]) * (hi[i] - lo[i]) for i in range(3)))

def cut_below(me, y0, slope):
    """Cut a shape clean along the plane y = y0 + slope * z and drop what is under it: for hair, the face and neck."""
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=B((0, y0, 0)),
                           plane_no=B((0, 1, -slope)).normalized(), clear_inner=True)
    bm.to_mesh(me); bm.free()

def bbox(me):
    xs = [G(v.co) for v in me.vertices]
    lo = [min(p[i] for p in xs) for i in range(3)]
    hi = [max(p[i] for p in xs) for i in range(3)]
    return [round(a, 3) for a in lo], [round(a, 3) for a in hi]

def cylinder_uv(me, y0, y1):
    """u round the body from the back (0 = 1), v from y0 to y1; faces that straddle the back seam are unwrapped."""
    uvl = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        us = []
        for li in poly.loop_indices:
            x, y, z = G(me.vertices[me.loops[li].vertex_index].co)
            us.append((math.atan2(x, z) / (2 * math.pi) + 0.5, (y - y0) / (y1 - y0)))
        if max(u for u, _ in us) - min(u for u, _ in us) > 0.5:
            us = [(u + 1 if u < 0.5 else u, v) for u, v in us]
        for li, uv in zip(poly.loop_indices, us): uvl.data[li].uv = uv

report = {}

# ---- Torso: a shirt with a chest, shoulders and a slightly flared hem.
torso_src = rings('Torso', [
    (0.86, 0.178, 0.122, 0.0), (0.92, 0.182, 0.122, 0.0), (1.0, 0.178, 0.118, 0.0), (1.12, 0.186, 0.122, 0.004),
    (1.24, 0.212, 0.136, 0.012), (1.33, 0.232, 0.142, 0.014), (1.41, 0.238, 0.134, 0.006), (1.47, 0.222, 0.118, 0.0),
    (1.52, 0.165, 0.098, -0.004), (1.555, 0.085, 0.07, -0.004)], seg=20, n=2.4)
torso = evaluated(torso_src, [('SUBSURF', {'levels': 1, 'render_levels': 1})])
cylinder_uv(torso, 0.86, 1.56)
finish('Torso', torso)
report['Torso'] = bbox(torso)

# ---- Shorts: waistband, seat and a touch of flare; and the leg openings (hip frame).
shorts_src = rings('Shorts', [(0.79, 0.2, 0.13, -0.005), (0.84, 0.208, 0.14, -0.008), (0.92, 0.205, 0.138, -0.006),
                              (0.98, 0.192, 0.128, 0.0), (1.0, 0.19, 0.126, 0.0)], seg=24, n=2.2, cap_top=False, cap_bottom=True)
shorts = evaluated(shorts_src, [('SUBSURF', {'levels': 1, 'render_levels': 1})])
finish('Shorts', shorts); report['Shorts'] = bbox(shorts)
leg_src = rings('ShortsLeg', [(-0.21, 0.107, 0.107, 0.004), (-0.19, 0.103, 0.103, 0.004), (-0.1, 0.098, 0.098, 0.0),
                              (0.0, 0.098, 0.096, 0.0), (0.06, 0.09, 0.085, 0.0)], seg=18, n=2.0, cap_top=True, cap_bottom=False)
leg = evaluated(leg_src, [('SUBSURF', {'levels': 1, 'render_levels': 1})])
finish('ShortsLeg', leg); report['ShortsLeg'] = bbox(leg)

# ---- Sleeve: a short sleeve with a rolled cuff, round the top of the arm.
sl_src = rings('Sleeve', [(-0.16, 0.066, 0.066, 0.0), (-0.15, 0.07, 0.07, 0.0), (-0.135, 0.068, 0.068, 0.0),
                          (-0.05, 0.068, 0.07, 0.0), (0.03, 0.064, 0.068, 0.0), (0.07, 0.03, 0.035, 0.0)], seg=16, n=2.0)
sleeve = evaluated(sl_src, [('SUBSURF', {'levels': 1, 'render_levels': 1})])
cylinder_uv(sleeve, -0.16, 0.08)
finish('Sleeve', sleeve); report['Sleeve'] = bbox(sleeve)

# ---- Head: rounder cheeks, a soft chin and a fuller back of the skull.
bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.115)
hs = bpy.context.active_object
for v in hs.data.vertices:
    x, y, z = G(v.co)
    x *= 0.9; y *= 1.08
    low = max(0.0, -y / 0.124)                 # 0 at the eyes, 1 at the chin
    x *= 1 + 0.08 * low * (1 - low) * 4 * 0.5  # cheeks
    if y < 0 and z > 0: z += 0.012 * low * low  # chin forward a touch
    if z < 0: z *= 1 + 0.06 * max(0.0, y / 0.124 + 0.3)  # back of the skull
    v.co = B((x, y, z))
head = evaluated(hs, [('SUBSURF', {'levels': 1, 'render_levels': 1})])
finish('Head', head); report['Head'] = bbox(head)

# ---- Hair: sculpted blobs, merged into one smooth shape per style.
def hair(name, elems, res=0.008):
    me = evaluated(blobs(name, elems, res))
    # Hairline: just above the brows at the front, down to the nape at the back.
    cut_below(me, 0.006, 0.064 / 0.115)
    me = decimated(me, 700, name)
    finish(name, me); report[name] = bbox(me)

cap = [('ELLIPSOID', (0, 0.03, -0.012), 0.12, (0.93, 0.95, 0.98))]
# 0: quiff swept up and back over the forehead
hair('Hair0', cap + [
    ('ELLIPSOID', (0, 0.115, 0.055), 0.07, (1.05, 0.62, 0.95)),
    ('ELLIPSOID', (0, 0.135, 0.02), 0.07, (1.0, 0.65, 1.0)),
    ('ELLIPSOID', (-0.035, 0.112, 0.07), 0.045, (1, 0.7, 1)),
    ('ELLIPSOID', (0.035, 0.112, 0.07), 0.045, (1, 0.7, 1)),
    ('ELLIPSOID', (0, 0.125, 0.09), 0.045, (1.1, 0.7, 0.8)),
])
# 1: curls: a ring of round tufts
curls = list(cap)
for i in range(14):
    a = 2 * math.pi * i / 14
    rr = 0.06 + (i % 2) * 0.03
    curls.append(('BALL', (math.cos(a) * rr, 0.105 - (i % 2) * 0.02, math.sin(a) * rr - 0.01), 0.04, None))
curls.append(('BALL', (0, 0.13, -0.005), 0.05, None))
hair('Hair1', curls)
# 2: short crop, close to the head
hair('Hair2', [('ELLIPSOID', (0, 0.035, -0.012), 0.12, (0.9, 0.92, 0.95))])

# ---- Hand: a mitten with a thumb, wrist at the elbow frame's y = -0.27.
hand = evaluated(blobs('Hand', [
    ('ELLIPSOID', (0, -0.3, 0.0), 0.05, (0.75, 1.1, 0.95)),
    ('ELLIPSOID', (0, -0.335, 0.004), 0.042, (0.7, 1.0, 1.05)),
    ('CAPSULE', (0.0, -0.295, 0.03), 0.022, (0.012, 0, 0)),
], res=0.006))
fit(hand, (-0.036, -0.375, -0.04), (0.036, -0.262, 0.055))
hand = decimated(hand, 260, 'Hand')
finish('Hand', hand); report['Hand'] = bbox(hand)

# ---- Boot: heel, instep and a rounded toe; the sole with studs is separate (white).
boot = evaluated(blobs('Boot', [
    ('ELLIPSOID', (0, -0.035, -0.03), 0.07, (0.72, 0.85, 0.9)),
    ('ELLIPSOID', (0, -0.05, 0.06), 0.07, (0.72, 0.62, 1.35)),
    ('ELLIPSOID', (0, -0.055, 0.12), 0.055, (0.8, 0.6, 1.0)),
    ('ELLIPSOID', (0, 0.005, -0.01), 0.05, (0.85, 1.0, 0.85)),
], res=0.008))
fit(boot, (-0.05, -0.08, -0.085), (0.05, 0.02, 0.175))
boot = decimated(boot, 420, 'Boot')
finish('Boot', boot); report['Boot'] = bbox(boot)
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
for v in bm.verts: v.co = B((v.co.x * 0.098, -0.082 + v.co.z * 0.014, 0.045 + v.co.y * 0.262))
for (x, z) in [(-0.03, -0.05), (0.03, -0.05), (-0.03, 0.07), (0.03, 0.07), (0, 0.13), (-0.03, 0.015), (0.03, 0.015)]:
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.009, radius2=0.006, depth=0.016)
    for v in r['verts']:
        p = v.co.copy()
        v.co = B((x + p.x, -0.095 + p.z, z + p.y))
me = bpy.data.meshes.new('Sole'); bm.to_mesh(me); bm.free()
finish('Sole', me, smooth=False); report['Sole'] = bbox(me)

for k, v in report.items(): print('PART', k, v, len(bpy.data.objects[k].data.polygons))
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_yup=True, export_apply=True)
print('BUILT', OUT)
