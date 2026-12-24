"""
The head, face, ears, eyebrows, hair styles and beard for build_character.py.

Everything here is rigid and drawn in the head's own frame: the centre of the head at the origin, before
the game's cartoon head scale. The skin shape is an ellipsoid with the face sculpted on by displacement.
"""
import bpy, bmesh, math
from mathutils import Vector

HX, HY, HZ = 0.1035, 0.124, 0.115  # half sizes of the skull

def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)

def gauss(d2, s):
    return math.exp(-d2 / (2 * s * s))

def skull(n):
    """The bare head (no face) in direction n: a fuller cranium and a jaw tapering to the chin."""
    x, y, z = n.x * HX, n.y * HY, n.z * HZ
    if z < 0: z *= 1.06
    if y > 0: y *= 1.03
    low = smooth(-0.15, -1.0, n.y)
    x *= 1 - 0.12 * low
    z *= 1 - 0.1 * low * smooth(0.0, -1.0, n.z)
    return Vector((x, y, z))

def face_dz(x, y):
    """How far the face stands out of the skull at (x, y): sockets, cheeks, brow, nose, lips, chin."""
    dz = 0.0
    for sx in (-1, 1):
        dz -= 0.014 * gauss((x - sx * 0.04) ** 2 + ((y - 0.012) * 1.1) ** 2, 0.02)  # eye sockets
        dz += 0.007 * gauss((x - sx * 0.053) ** 2 + (y + 0.036) ** 2, 0.02)          # cheeks
        dz += 0.0065 * gauss((x - sx * 0.0125) ** 2 + (y + 0.031) ** 2, 0.0055)      # nostril wings
    dz += 0.005 * gauss((y - 0.047) ** 2, 0.008) * gauss(x * x, 0.05)                 # brow ridge
    if -0.05 < y < 0.042:                                                             # nose
        t = max(0.0, min(1.0, (0.035 - y) / 0.06))
        prof = 0.004 + 0.018 * t ** 1.6
        if y < -0.022: prof *= max(0.0, 1 - (-0.022 - y) / 0.016)
        dz += prof * gauss(x * x, 0.0085 + 0.006 * t)
    if abs(x) < 0.04:                                                                 # lips
        yl = mouth_y(x)
        wx = gauss(x * x, 0.017)
        dz += 0.0058 * wx * gauss((y - (yl + 0.0062)) ** 2, 0.0042)
        dz += 0.0068 * wx * gauss((y - (yl - 0.0078)) ** 2, 0.0048)
        dz -= 0.0042 * wx * gauss((y - yl) ** 2, 0.0015)
    dz += 0.006 * gauss(x * x + (y + 0.1) ** 2, 0.016)                                # chin
    return dz

def mouth_y(x):
    return -0.0605 + 0.0032 * (x / 0.026) ** 2

def head_point(n):
    p = skull(n)
    front = smooth(0.15, 0.65, n.z)
    p.z += face_dz(p.x, p.y) * front
    return p

def tint(p):
    """Multiplier on the skin colour, per point: rosy cheeks, a little shade round the eyes (lips are painted)."""
    c = [1.0, 1.0, 1.0]
    if p.z > 0.03:
        for sx in (-1, 1):
            blush = 0.55 * gauss((p.x - sx * 0.055) ** 2 + (p.y + 0.03) ** 2, 0.017)
            c = [c[0] * (1 - 0.02 * blush), c[1] * (1 - 0.1 * blush), c[2] * (1 - 0.11 * blush)]
            shade = gauss((p.x - sx * 0.04) ** 2 + (p.y - 0.012) ** 2, 0.022)
            c = [v * (1 - 0.07 * shade) for v in c]
    return c

def lip_edges(x):
    """Top of the upper lip (with its bow), and bottom of the lower lip, at x; None past the corners."""
    if abs(x) > 0.027: return None
    yl, a = mouth_y(x), abs(x) / 0.027
    corner = math.sqrt(max(0.0, 1 - a ** 2.4))
    bow = 0.0016 * math.exp(-((abs(x) - 0.006) / 0.0035) ** 2) - 0.0012 * math.exp(-(x / 0.0022) ** 2)
    return yl + (0.0095 + bow) * corner, yl - 0.0125 * corner ** 0.8

def paint(x, y):
    """Painted detail on the skin colour at a point of the face: lips, the line between them, eyelid creases."""
    c = [1.0, 1.0, 1.0]
    def mul(k, w):
        for i in range(3): c[i] *= 1 - w * (1 - k[i])
    e = lip_edges(x)
    if e:
        top, bot = e
        edge = 0.0007
        inside = smooth(-edge, edge, top - y) * smooth(-edge, edge, y - bot)
        mul((0.84, 0.58, 0.6), inside)
        line = math.exp(-((y - mouth_y(x)) / 0.00085) ** 2) * (1 - (abs(x) / 0.028) ** 6)
        mul((0.32, 0.2, 0.2), line)
        sheen = math.exp(-((y - (mouth_y(x) - 0.006)) / 0.0022) ** 2) * math.exp(-(x / 0.012) ** 2)
        for i in range(3): c[i] = min(1.0, c[i] * (1 + 0.12 * sheen * inside))
    for sx in (-1, 1):
        dx, dy = x - sx * 0.0275, y - mouth_y(sx * 0.0275)
        mul((0.6, 0.45, 0.45), math.exp(-(dx * dx + dy * dy) / (2 * 0.0011 ** 2)))   # mouth corners
        ex, ey = x - sx * 0.04, y - 0.012
        r = math.hypot(ex * 0.95, ey)
        if ey > 0:
            arc = smooth(0.004, 0.016, ey) * max(0.0, 1 - abs(ex) / 0.034)
            mul((0.74, 0.62, 0.6), math.exp(-((r - 0.031) / 0.0016) ** 2) * arc)  # lid crease
    return c

def face_image(ob, G, W=1024, H=512):
    """The painted face as an image in the head's own UVs (u round the head, v up it), found by casting
    rays out from the head's axis onto the finished mesh."""
    from mathutils.bvhtree import BVHTree
    me = ob.data
    bvh = BVHTree.FromPolygons([G(v.co) for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
    px = [1.0] * (W * H * 4)
    for row in range(H):
        y = ((row + 0.5) / H - 0.5) * 0.25
        if not -0.1 < y < 0.07: continue
        for col in range(W):
            th = ((col + 0.5) / W - 0.5) * 2 * math.pi
            if abs(th) > 1.1: continue
            hit = bvh.ray_cast(Vector((0, y, 0)), Vector((math.sin(th), 0, math.cos(th))))
            if hit[0] is None: continue
            c = paint(hit[0].x, y)
            i = (row * W + col) * 4
            px[i:i + 3] = c
    img = bpy.data.images.new('FacePaint', W, H, alpha=False)
    img.pixels.foreach_set(px)
    img.pack()
    return img

def build(ctx):
    """ctx: B, G, link, apply_mods, decimate_to, tris, scene. Returns the rigid head-frame objects."""
    B, G, link = ctx['B'], ctx['G'], ctx['link']
    decimate_to, apply_mods = ctx['decimate_to'], ctx['apply_mods']
    out = []
    def mat(name):
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        return m

    # ---- skin: a dense sphere pushed into the head and face, then thinned out
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=6, radius=1.0)
    for v in bm.verts:
        n = G(v.co).normalized()
        v.co = B(head_point(n))
    me = bpy.data.meshes.new('Head'); bm.to_mesh(me); bm.free()
    head = link('Head', me)
    # Ears: a rim round a hollow, tipped back a little.
    ears = []
    for sx in (-1, 1):
        mb = bpy.data.metaballs.new('Ear'); mb.resolution = mb.render_resolution = 0.0025; mb.threshold = 0.6
        eo = bpy.data.objects.new('Ear' + str(sx), mb); ctx['scene'].collection.objects.link(eo)
        K = 1 / 0.575
        def el(c, size, r, neg=False):
            e = mb.elements.new(); e.type = 'ELLIPSOID'; e.co = B(c); e.radius = r * K
            e.size_x, e.size_y, e.size_z = size[0] / r, size[2] / r, size[1] / r
            e.use_negative = neg
        el((sx * 0.099, 0.004, -0.006), (0.014, 0.032, 0.022), 0.032)
        el((sx * 0.109, 0.006, -0.004), (0.008, 0.022, 0.014), 0.022, True)
        el((sx * 0.1, -0.024, -0.004), (0.01, 0.011, 0.011), 0.011)  # lobe
        dg = bpy.context.evaluated_depsgraph_get()
        em = bpy.data.meshes.new_from_object(eo.evaluated_get(dg)); bpy.data.objects.remove(eo)
        ear = link('Ear', em)
        decimate_to(ear, 260)
        ears.append(ear)
    for o in [head] + ears:
        for p in o.data.polygons: p.use_smooth = True
    bpy.ops.object.select_all(action='DESELECT')
    for o in [head] + ears: o.select_set(True)
    bpy.context.view_layer.objects.active = head
    bpy.ops.object.join()
    decimate_to(head, 3600)
    lod = head.copy(); lod.data = head.data.copy(); lod.name = 'HeadLOD'
    ctx['scene'].collection.objects.link(lod)
    decimate_to(lod, 700)
    for o in (head, lod):
        o.data.materials.clear(); o.data.materials.append(mat('Skin'))
        uvl = o.data.uv_layers.new(name='UVMap')
        col = o.data.color_attributes.new(name='Col', type='FLOAT_COLOR', domain='POINT')
        for v in o.data.vertices:
            col.data[v.index].color = (*tint(G(v.co)), 1.0)
        for poly in o.data.polygons:
            for li in poly.loop_indices:
                p = G(o.data.vertices[o.data.loops[li].vertex_index].co)
                uvl.data[li].uv = (math.atan2(p.x, p.z) / (2 * math.pi) + 0.5, p.y / 0.25 + 0.5)
    # The lips and creases are painted, finer than the mesh could hold, into a map on a Face material.
    face = mat('Face')
    tex = face.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image = face_image(head, G)
    face.node_tree.links.new(tex.outputs['Color'], face.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
    for o in (head, lod):
        o.data.materials.clear(); o.data.materials.append(face)
    # Expressions: Smile (corners up and back, cheeks up, a squint) and Open (the jaw drops).
    head.shape_key_add(name='Basis')
    smile = head.shape_key_add(name='Smile', from_mix=False)
    openk = head.shape_key_add(name='Open', from_mix=False)
    for v in head.data.vertices:
        p = G(v.co)
        if p.z <= 0.0:
            continue
        d = Vector((0, 0, 0))
        for sx in (-1, 1):
            w = gauss((p.x - sx * 0.027) ** 2 + (p.y - mouth_y(0.027)) ** 2, 0.013)
            d += Vector((sx * 0.004, 0.0085, -0.004)) * w
            d += Vector((0, 0.005, 0.002)) * gauss((p.x - sx * 0.05) ** 2 + (p.y + 0.035) ** 2, 0.018)
            d += Vector((0, 0.002, 0)) * gauss((p.x - sx * 0.04) ** 2 + (p.y + 0.008) ** 2, 0.008)
        smile.data[v.index].co = B(p + d)
        # Jaw: below the mouth line, turning about a hinge under the ears.
        w = smooth(mouth_y(p.x) + 0.001, mouth_y(p.x) - 0.014, p.y) * smooth(-0.01, 0.04, p.z) * (1 - smooth(0.06, 0.1, abs(p.x)))
        hinge = Vector((p.x, -0.02, -0.035))
        q = p - hinge
        a = 0.22 * w
        q = Vector((q.x, q.y * math.cos(a) - q.z * math.sin(a), q.y * math.sin(a) + q.z * math.cos(a)))
        up = smooth(mouth_y(p.x) + 0.012, mouth_y(p.x) + 0.002, p.y) * smooth(-0.01, 0.04, p.z) * gauss(p.x * p.x, 0.03)
        openk.data[v.index].co = B(hinge + q + Vector((0, 0.003, 0)) * up)
    out += [head, lod]

    # ---- anchors for the eyes and the mouth, read by the game
    def anchor(name, p):
        e = bpy.data.objects.new(name, None); e.location = B(p)
        ctx['scene'].collection.objects.link(e); out.append(e)
    for sx, k in ((-1, 'L'), (1, 'R')):
        n = Vector((sx * 0.04 / HX, 0.012 / HY, 0.0)); n.z = math.sqrt(max(0.0, 1 - n.x ** 2 - n.y ** 2))
        surf = head_point(n.normalized())
        anchor('Eye' + k, Vector((sx * 0.04, 0.012, surf.z - 0.012)))
    n = Vector((0, mouth_y(0) / HY, 0)); n.z = math.sqrt(1 - n.y ** 2)
    anchor('Mouth', Vector((0, mouth_y(0), head_point(n).z + 0.0035)))

    # ---- hair: a cap shell plus clumps swept over the scalp
    def scalp(n, h):
        p = skull(n)
        return p + p.normalized() * h

    def hairline(phi):
        a = abs(phi)
        pts = [(0.0, 0.92), (0.6, 1.0), (1.2, 1.22), (1.55, 1.38), (2.2, 1.72), (math.pi, 1.95)]
        for (a0, t0), (a1, t1) in zip(pts, pts[1:]):
            if a <= a1: return t0 + (t1 - t0) * (a - a0) / (a1 - a0)
        return pts[-1][1]

    def dirn(theta, phi):
        return Vector((math.sin(theta) * math.sin(phi), math.cos(theta), math.sin(theta) * math.cos(phi)))

    caps = []
    def cap(bm, h, line=hairline, cols=48, rows=12):
        """A shell over the scalp down to the hairline (added after the strands are thinned out, so its
        edge stays smooth)."""
        caps.append((h, line, cols, rows))

    def draw_cap(bm, h, line, cols, rows):
        """The cap itself: it thins almost to nothing at the edge, so it meets the skin."""
        pole = bm.verts.new(B(scalp(Vector((0, 1, 0)), h)))
        grid = []
        for j in range(cols):
            phi = 2 * math.pi * j / cols - math.pi
            col = []
            for i in range(1, rows + 1):
                th = line(phi) * i / rows
                col.append(bm.verts.new(B(scalp(dirn(th, phi), h * (1 - smooth(0.7, 1.0, i / rows)) + 0.0012))))
            grid.append(col)
        for j in range(cols):
            a, b = grid[j], grid[(j + 1) % cols]
            bm.faces.new((pole, a[0], b[0]))
            for i in range(rows - 1):
                bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))

    def tube(bm, pts, radii, width=1.6, sides=6):
        """A clump of hair along pts (with the scalp normal at each), flattened onto the head; u across, v along."""
        rings = []
        L = 0.0
        for i, (p, n) in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)][0] - pts[max(i - 1, 0)][0]).normalized()
            b = t.cross(n).normalized()
            nn = b.cross(t).normalized()
            if i: L += (p - pts[i - 1][0]).length
            ring = []
            for k in range(sides):
                a = 2 * math.pi * k / sides
                ring.append((bm.verts.new(B(p + b * math.cos(a) * radii[i] * width + nn * math.sin(a) * radii[i])), k / sides, L))
            rings.append(ring)
        tip = bm.verts.new(B(pts[-1][0] + (pts[-1][0] - pts[-2][0]).normalized() * radii[-1]))
        faces = []
        for r0, r1 in zip(rings, rings[1:]):
            for k in range(sides):
                faces.append(bm.faces.new((r0[k][0], r0[(k + 1) % sides][0], r1[(k + 1) % sides][0], r1[k][0])))
        for k in range(sides):
            faces.append(bm.faces.new((rings[-1][k][0], rings[-1][(k + 1) % sides][0], tip)))
        return faces

    def meridian(alpha, phi0, h):
        """A point on the scalp: alpha < 0 toward the face along azimuth phi0, alpha > 0 over the back."""
        n = Vector((math.sin(-alpha) * math.sin(phi0), math.cos(alpha), math.sin(-alpha) * math.cos(phi0)))
        if alpha > 0: n = Vector((math.sin(alpha) * math.sin(phi0 + math.pi), math.cos(alpha), math.sin(alpha) * math.cos(phi0 + math.pi)))
        return scalp(n, h), skull(n).normalized()

    import random
    def style(name, make):
        rnd = random.Random(name)
        bm = bmesh.new()
        caps.clear()
        make(bm, rnd)
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        ob = link(name, me)
        decimate_to(ob, 3200 - sum(c * (2 * r - 1) for _, _, c, r in caps))
        bm = bmesh.new(); bm.from_mesh(ob.data)
        for c in caps: draw_cap(bm, *c)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(ob.data); bm.free()
        for p in ob.data.polygons: p.use_smooth = True
        ob.data.materials.clear(); ob.data.materials.append(mat('Hair'))
        strand_uv(ob)
        lod = ob.copy(); lod.data = ob.data.copy(); lod.name = name + '_lod'
        ctx['scene'].collection.objects.link(lod)
        decimate_to(lod, max(300, ctx['tris'](ob) // 4))
        out.extend([ob, lod])

    def strand_uv(ob):
        """u round the head, v up it: the strand texture runs roughly along the hair's flow."""
        me = ob.data
        uvl = me.uv_layers.new(name='UVMap')
        for poly in me.polygons:
            us = []
            for li in poly.loop_indices:
                p = G(me.vertices[me.loops[li].vertex_index].co)
                us.append((math.atan2(p.x, p.z) / (2 * math.pi) + 0.5, p.y * 6))
            if max(u for u, _ in us) - min(u for u, _ in us) > 0.5:
                us = [(u + 1 if u < 0.5 else u, v) for u, v in us]
            for li, uv in zip(poly.loop_indices, us): uvl.data[li].uv = uv

    def quiff(bm, rnd):
        cap(bm, 0.005, line=lambda phi: hairline(phi) - 0.02)
        for i in range(34):
            phi0 = rnd.uniform(-0.85, 0.85)
            front = 1 - abs(phi0) / 0.95
            start = -hairline(phi0) + 0.05 + rnd.uniform(0, 0.45)
            end = start + rnd.uniform(0.7, 1.2)
            lift = (0.045 * front + 0.01) * rnd.uniform(0.7, 1.15) * (1 - 0.5 * max(0, start + 0.4))
            swirl = rnd.uniform(-0.25, 0.25)
            pts, radii = [], []
            for k in range(10):
                s = k / 9
                a = start + (end - start) * s
                h = lift * math.sin(math.pi * min(1, s * 1.6)) ** 0.6 * (1 - 0.5 * s) + 0.004
                pts.append(meridian(a, phi0 + swirl * s + 0.12 * s * phi0, h))
                radii.append(0.0125 * (1 - 0.75 * s) + 0.0025)
            tube(bm, pts, radii, width=2.0, sides=5)

    def curls(bm, rnd):
        mb = bpy.data.metaballs.new('Curls'); mb.resolution = mb.render_resolution = 0.006; mb.threshold = 0.6
        eo = bpy.data.objects.new('CurlsBlob', mb); ctx['scene'].collection.objects.link(eo)
        for i in range(170):
            phi = rnd.uniform(-math.pi, math.pi)
            th = math.acos(rnd.uniform(math.cos(hairline(phi) - 0.06), 1))
            p = scalp(dirn(th, phi), 0.012 + 0.012 * math.cos(th))
            e = mb.elements.new(); e.type = 'BALL'; e.co = B(p); e.radius = rnd.uniform(0.016, 0.022) / 0.575
        dg = bpy.context.evaluated_depsgraph_get()
        em = bpy.data.meshes.new_from_object(eo.evaluated_get(dg)); bpy.data.objects.remove(eo)
        bm.from_mesh(em); bpy.data.meshes.remove(em)
        cap(bm, 0.008, line=lambda phi: hairline(phi) - 0.02)

    def braids(bm, rnd):
        cap(bm, 0.003)
        for i in range(9):
            phi0 = -1.05 + 2.1 * i / 8
            start, end = -hairline(phi0) + 0.03, 1.8
            pts, radii = [], []
            n = 30
            for k in range(n + 1):
                s = k / n
                a = start + (end - start) * s
                pts.append(meridian(a, phi0 * (1 - 0.35 * max(0, a) / 1.8), 0.004))
                radii.append(0.0095 * (1 + 0.35 * abs(math.sin(k * math.pi / 2))) * (1 - 0.3 * s))
            tube(bm, pts, radii, width=1.15, sides=5)

    def buzz(bm, rnd):
        cap(bm, 0.0035)

    def tied(bm, rnd):
        cap(bm, 0.006)
        bun = scalp(dirn(1.45, math.pi), 0.016)
        for i in range(26):
            phi0 = -2.1 + 4.2 * i / 25
            n0 = dirn(hairline(phi0) - 0.03, phi0)
            nb = (bun - Vector((0, 0, 0))).normalized()
            pts, radii = [], []
            for k in range(13):
                s = k / 12
                nn = n0.lerp(nb, s).normalized()
                p = scalp(nn, 0.002 + 0.006 * math.sin(math.pi * s) + 0.002 * s)
                pts.append((p, skull(nn).normalized()))
                radii.append(0.004 + 0.009 * smooth(0.0, 0.35, s) * (1 - 0.35 * s))
            tube(bm, pts, radii, width=1.7)
        # The bun: a few coils round its centre.
        for c in range(4):
            pts, radii = [], []
            for k in range(17):
                a = 2 * math.pi * k / 16 + c * 0.8
                p = bun + Vector((math.cos(a) * 0.02, math.sin(a) * 0.02, -0.004 - c * 0.005))
                pts.append((p, Vector((0, 0, -1))))
                radii.append(0.011)
            tube(bm, pts, radii, width=1.3)

    style('Hair_Quiff', quiff)
    style('Hair_Curls', curls)
    style('Hair_Braids', braids)
    style('Hair_Buzz', buzz)
    style('Hair_TiedBack', tied)

    # ---- eyebrows: tapered strips along the brow ridge
    bm = bmesh.new()
    for sx in (-1, 1):
        pts, radii = [], []
        for k in range(9):
            s = k / 8
            x = sx * (0.016 + 0.046 * s)
            y = 0.044 + 0.012 * math.sin(math.pi * (0.25 + 0.75 * s)) - 0.004 * s
            n = Vector((x / HX, y / HY, 0)); n.z = math.sqrt(max(0.0, 1 - n.x ** 2 - n.y ** 2))
            p = head_point(n.normalized())
            p.z += 0.003
            pts.append((p, Vector((x * 2, 0.2, 1)).normalized()))
            radii.append(0.0045 * (1.15 - 0.6 * s))
        tube(bm, pts, radii, width=1.9, sides=5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new('Brows'); bm.to_mesh(me); bm.free()
    brows = link('Brows', me)
    for p in brows.data.polygons: p.use_smooth = True
    brows.data.materials.append(mat('Hair')); strand_uv(brows)
    out.append(brows)

    # ---- beard: a shell over the jaw from sideburn to sideburn, its top edge below the lips, plus a moustache
    bm = bmesh.new()
    cols, rows = 40, 8
    grid = []
    for jj in range(cols + 1):
        phi = -1.75 + 3.5 * jj / cols
        a = abs(phi)
        top = 2.2 if a < 0.3 else 2.2 - 0.65 * smooth(0.3, 1.6, a)
        bot = 2.75 - 0.35 * smooth(0.8, 1.75, a)
        col = []
        for ii in range(rows + 1):
            th = top + (bot - top) * ii / rows
            n = dirn(th, phi)
            p = head_point(n)
            edge = min(ii / rows, 1 - ii / rows, jj / cols, 1 - jj / cols)
            col.append(bm.verts.new(B(p + p.normalized() * (0.0006 + 0.0035 * smooth(0.0, 0.12, edge)))))
        grid.append(col)
    for jj in range(cols):
        for ii in range(rows):
            bm.faces.new((grid[jj][ii], grid[jj + 1][ii], grid[jj + 1][ii + 1], grid[jj][ii + 1]))
    pts, radii = [], []
    for k in range(11):
        x = -0.03 + 0.06 * k / 10
        y = mouth_y(x) + 0.0135 - 0.004 * (abs(x) / 0.03) ** 2
        n = Vector((x / HX, y / HY, 0)); n.z = math.sqrt(max(0.0, 1 - n.x ** 2 - n.y ** 2))
        p = head_point(n.normalized()); p.z += 0.0015
        pts.append((p, Vector((x * 3, 0.0, 1)).normalized()))
        radii.append(0.0042 * (1 - 0.55 * (abs(x) / 0.03) ** 2))
    tube(bm, pts, radii, width=1.6, sides=5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new('Beard'); bm.to_mesh(me); bm.free()
    beard = link('Beard', me)
    for p in beard.data.polygons: p.use_smooth = True
    beard.data.materials.append(mat('Hair')); strand_uv(beard)
    out.append(beard)
    return out
