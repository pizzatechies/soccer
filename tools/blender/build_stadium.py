"""
Builds the Swerve FC stadium bowl and exports public/models/stadium.glb.

Run headless:  blender -b --factory-startup --python tools/blender/build_stadium.py

Everything is computed in the game's three.js frame (metres, y up, goal line at z = 0, the pitch
running to z = -105) and converted to Blender's z-up frame on the way in, so the exported glTF lands
exactly where the game expects it. Materials are named, not styled: the game swaps in its own by name
(Concrete, Seats, Crowd, Fascia, Roof, Steel, Lamp, Wall).
"""
import bpy, math, os, random

random.seed(7)
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'public', 'models', 'stadium.glb')

# The bowl's inner edge: a rounded rectangle just behind the advertising boards.
CX, CZ = 0.0, -52.5
HX, HZ = 42.5, 60.0
R0 = 10.0

def to_blender(p):
    x, y, z = p
    return (x, -z, y)

def path(d, step=3.0, corner_deg=7.5):
    """Points round the bowl at offset d outside the inner edge: (x, z, nx, nz, s), s = length so far."""
    hx, hz, r = HX - R0, HZ - R0, R0 + d
    pts = []
    corners = [(hx, hz, 0), (-hx, hz, 90), (-hx, -hz, 180), (hx, -hz, 270)]
    for i, (cx, cz, a0) in enumerate(corners):
        # the arc
        n = max(2, int(90 / corner_deg))
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            nx, nz = math.cos(a), math.sin(a)
            pts.append((CX + cx + r * nx, CZ + cz + r * nz, nx, nz))
        # the straight to the next corner
        ncx, ncz, na0 = corners[(i + 1) % 4]
        a = math.radians(a0 + 90)
        nx, nz = math.cos(a), math.sin(a)
        x0, z0 = CX + cx + r * nx, CZ + cz + r * nz
        x1, z1 = CX + ncx + r * nx, CZ + ncz + r * nz
        L = math.hypot(x1 - x0, z1 - z0)
        m = max(1, int(L / step))
        for k in range(1, m):
            t = k / m
            pts.append((x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, nx, nz))
    pts.append(pts[0])
    out, s = [], 0.0
    for i, p in enumerate(pts):
        if i: s += math.hypot(p[0] - pts[i - 1][0], p[1] - pts[i - 1][1])
        out.append((p[0], p[1], p[2], p[3], s))
    return out

class Mesh:
    def __init__(self, name, mat):
        self.name, self.mat, self.v, self.f, self.uv = name, mat, [], [], []
    def quad(self, a, b, c, d, uva=None):
        i = len(self.v)
        self.v += [a, b, c, d]
        self.f.append((i, i + 1, i + 2, i + 3))
        self.uv.append(uva or [(0, 0), (1, 0), (1, 1), (0, 1)])
    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([to_blender(p) for p in self.v], [], self.f)
        uvl = me.uv_layers.new(name='UVMap')
        for poly, uvs in zip(me.polygons, self.uv):
            for li, uv in zip(poly.loop_indices, uvs):
                uvl.data[li].uv = uv
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.collection.objects.link(ob)
        ob.data.materials.append(material(self.mat))
        for p in me.polygons: p.use_smooth = False
        return ob

mats = {}
def material(name):
    if name not in mats:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        mats[name] = m
    return mats[name]

def ring(m, d0, y0, d1, y1, u_scale=1.0, uv_v=(0, 1), flip=False):
    """A band round the bowl from (offset d0, height y0) to (d1, y1)."""
    a, b = path(d0), path(d1)
    for i in range(len(a) - 1):
        p0 = (a[i][0], y0, a[i][1]); p1 = (a[i + 1][0], y0, a[i + 1][1])
        q0 = (b[i][0], y1, b[i][1]); q1 = (b[i + 1][0], y1, b[i + 1][1])
        u0, u1 = a[i][4] * u_scale, a[i + 1][4] * u_scale
        uv = [(u0, uv_v[0]), (u1, uv_v[0]), (u1, uv_v[1]), (u0, uv_v[1])]
        if flip: m.quad(p0, q0, q1, p1, [uv[0], uv[3], uv[2], uv[1]])
        else: m.quad(p0, p1, q1, q0, uv)

concrete = Mesh('Concrete', 'Concrete')
seats = Mesh('Seats', 'Seats')
crowd = Mesh('Crowd', 'Crowd')
wall = Mesh('Wall', 'Wall')
fascia = Mesh('Fascia', 'Fascia')
roof = Mesh('Roof', 'Roof')
steel = Mesh('Steel', 'Steel')
lamp = Mesh('Lamp', 'Lamp')

AISLE_EVERY, AISLE_W = 16.0, 1.3

def terraces(d_start, y_start, rows, depth, rise, band0):
    """Stepped terraces: a tread and riser per row, and a row of fans on each tread except in the aisles."""
    for k in range(rows):
        d0, d1 = d_start + k * depth, d_start + (k + 1) * depth
        y = y_start + k * rise
        ring(seats, d0, y, d1, y, 1 / 4)                    # tread (seat colour shows in the aisles)
        ring(concrete, d1, y, d1, y + rise, 1 / 4)          # riser up to the next row
        # Fans: a standing card at the back of the tread, cut by the aisles. Its texture band moves
        # down the crowd photo a row at a time, so from the pitch the rows add up to the photo.
        p = path(d1 - 0.12)
        v0 = band0 + k * 0.071
        for i in range(len(p) - 1):
            s0, s1 = p[i][4], p[i + 1][4]
            if (s0 % AISLE_EVERY) < AISLE_W or (s1 % AISLE_EVERY) < AISLE_W: continue
            a = (p[i][0], y, p[i][1]); b = (p[i + 1][0], y, p[i + 1][1])
            h = 1.05
            u0, u1 = s0 / 28.0, s1 / 28.0
            crowd.quad(a, b, (b[0], y + h, b[2]), (a[0], y + h, a[2]), [(u0, v0), (u1, v0), (u1, v0 + 0.085), (u0, v0 + 0.085)])

# Perimeter wall in front of the first row, under the boards' backs.
ring(wall, 1.5, 0.0, 1.5, 0.9, 1 / 4)
# Lower tier: 18 rows, a gentle rake.
LOW_ROWS, DEPTH, LOW_RISE = 18, 0.85, 0.42
terraces(1.5, 0.9, LOW_ROWS, DEPTH, LOW_RISE, 0.0)
low_top_d = 1.5 + LOW_ROWS * DEPTH
low_top_y = 0.9 + LOW_ROWS * LOW_RISE
# Concourse floor behind the lower tier, and the fascia (LED band) in front of the upper tier.
ring(concrete, low_top_d, low_top_y, low_top_d + 1.6, low_top_y, 1 / 4)
UP_D, UP_Y = low_top_d + 1.6, low_top_y + 4.2
ring(wall, low_top_d + 1.6, low_top_y, low_top_d + 1.6, UP_Y - 1.6, 1 / 4)
ring(fascia, low_top_d + 1.55, UP_Y - 1.6, low_top_d + 1.55, UP_Y - 0.1, 1 / 45.0)
ring(concrete, low_top_d + 1.55, UP_Y - 0.1, UP_D, UP_Y, 1 / 4)
# Upper tier: 20 rows, steeper.
UP_ROWS, UP_RISE = 20, 0.55
terraces(UP_D, UP_Y, UP_ROWS, DEPTH, UP_RISE, 0.43)
top_d = UP_D + UP_ROWS * DEPTH
top_y = UP_Y + UP_ROWS * UP_RISE
# Back wall closing the bowl, and the roof.
BACK_D = top_d + 0.8
ring(concrete, top_d, top_y, BACK_D, top_y, 1 / 4)
ring(wall, BACK_D, 0.0, BACK_D, 31.0, 1 / 4)
ROOF_FRONT, ROOF_Y = 6.0, 29.5
ring(roof, ROOF_FRONT, ROOF_Y, BACK_D + 2, ROOF_Y + 1.6, 1 / 8, flip=True)   # underside, seen from the pitch
ring(roof, ROOF_FRONT, ROOF_Y + 0.5, BACK_D + 2, ROOF_Y + 2.1, 1 / 8)        # top
ring(roof, ROOF_FRONT, ROOF_Y, ROOF_FRONT, ROOF_Y + 0.5, 1 / 8)               # front edge
ring(lamp, ROOF_FRONT + 0.3, ROOF_Y - 0.05, ROOF_FRONT + 0.8, ROOF_Y - 0.05, 1 / 8, flip=True)  # light strip

def box(m, c, size, yaw=0.0):
    """An axis box in the game frame, turned by yaw about y."""
    sx, sy, sz = size[0] / 2, size[1] / 2, size[2] / 2
    cy, sn = math.cos(yaw), math.sin(yaw)
    def P(x, y, z):
        return (c[0] + x * cy + z * sn, c[1] + y, c[2] - x * sn + z * cy)
    v = [P(x, y, z) for x in (-sx, sx) for y in (-sy, sy) for z in (-sz, sz)]
    for f in [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]:
        m.quad(*[v[i] for i in f])

# Roof trusses: a beam under the roof every 8 m, from the back wall to the front edge.
mid = path((ROOF_FRONT + BACK_D) / 2)
for i in range(0, len(mid) - 1, 3):
    x, z, nx, nz, s = mid[i]
    yaw = math.atan2(nx, nz)
    L = BACK_D - ROOF_FRONT
    box(steel, (x, ROOF_Y - 0.6, z), (0.35, 1.0, L), yaw)

# Floodlight banks on the roof's four corners, aimed at the centre spot.
LAMPS = []
for sx, sz in [(-1, 1), (1, 1), (-1, -1), (1, -1)]:
    d = ROOF_FRONT + 1.5
    r = R0 + d
    x = CX + sx * ((HX - R0) + r * math.cos(math.radians(45)))
    z = CZ + sz * ((HZ - R0) + r * math.sin(math.radians(45)))
    y = ROOF_Y + 2.5
    yaw = math.atan2(CX - x, CZ - z)
    LAMPS.append((round(x, 2), round(y, 2), round(z, 2)))
    box(steel, (x, y, z), (12.0, 4.4, 0.4), yaw)
    cy, sn = math.cos(yaw), math.sin(yaw)
    for gx in range(8):
        for gy in range(3):
            ox, oy = -5.1 + gx * 1.45, -1.35 + gy * 1.35
            c = (x + ox * cy + 0.25 * sn, y + oy, z - ox * sn + 0.25 * cy)
            box(lamp, c, (1.1, 1.0, 0.12), yaw)

bpy.ops.wm.read_factory_settings(use_empty=True)
for m in (concrete, seats, crowd, wall, fascia, roof, steel, lamp):
    m.build()
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_materials='EXPORT',
                          export_yup=True, export_apply=True, export_normals=False,
                          export_texcoords=True)  # normals are rebuilt in the game: a smaller file
print('LAMPS', LAMPS)
print('BUILT', OUT, 'top', round(top_d, 2), round(top_y, 2))
