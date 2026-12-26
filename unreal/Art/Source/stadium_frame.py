"""
The stadium's layout, shared by the bowl, the crowd, the preview and the tests. Metres in Unreal's frame:
X toward goal 0, Y right, Z up. d is the distance outward from the bowl's inner edge.
"""
import math

CX = -52.5                               # middle of the pitch
HALF_X, HALF_Y, R0 = 63.5, 43.0, 14.0    # inner edge: 11 m behind the goal lines, 9 m beside the touchlines
BOARD_D, BOARD_H = -5.0, 0.95            # the advertising boards stand inside the edge

WALL = 1.0                               # height of the front wall, and of the walkway behind it
LOWER = dict(rows=20, d=0.9, z=1.0, tread=0.85, rise=0.38)
UPPER = dict(rows=17, d=17.6, z=12.3, tread=0.80, rise=0.52)
CONCOURSE_D, FASCIA_D, FASCIA_LO, FASCIA_HI = 20.5, 17.0, 11.2, 12.9
AISLE = 1.3                              # width of a stairway

def row(tier, k):
    """(d where the row's floor starts, its height)"""
    return tier['d'] + tier['tread'] * k, tier['z'] + tier['rise'] * (k + 1)
def back(tier): return tier['d'] + tier['tread'] * tier['rows'], tier['z'] + tier['rise'] * tier['rows']
RIM_D, RIM_Z = back(UPPER)[0], back(UPPER)[1] + 1.1

def _sections():
    """12 pieces round the bowl: (start, end, segments); a place is (x, y, angle) of a corner's centre and a direction."""
    x0, x1, y = CX + HALF_X - R0, CX - HALF_X + R0, HALF_Y - R0
    out = [((x0, -y, 0), (x0, y, 0), 4), ((x0, y, 0), (x0, y, 90), 8)]
    out += [((x0 + (x1 - x0) * k / 3, y, 90), (x0 + (x1 - x0) * (k + 1) / 3, y, 90), 2) for k in range(3)]
    out += [((x1, y, 90), (x1, y, 180), 8), ((x1, y, 180), (x1, -y, 180), 4), ((x1, -y, 180), (x1, -y, 270), 8)]
    out += [((x1 + (x0 - x1) * k / 3, -y, 270), (x1 + (x0 - x1) * (k + 1) / 3, -y, 270), 2) for k in range(3)]
    out += [((x0, -y, 270), (x0, -y, 360), 8)]
    return out
SECTIONS = _sections()
AISLES = [5 if n == 4 else 4 if n == 8 else 3 for _, _, n in SECTIONS]      # stairways per section

def place(section, t):
    """The place a share t (0..1) of the way through a section."""
    a, b, _ = SECTIONS[section]
    return tuple(p + (q - p) * t for p, q in zip(a, b))
def xy(at, d):
    a = math.radians(at[2])
    return at[0] + (R0 + d) * math.cos(a), at[1] + (R0 + d) * math.sin(a)
def outward(at):
    a = math.radians(at[2])
    return math.cos(a), math.sin(a)
def distance(x, y):
    """d of a point: how far outside the bowl's inner edge it lies."""
    qx, qy = abs(x - CX) - (HALF_X - R0), abs(y) - (HALF_Y - R0)
    return math.hypot(max(qx, 0), max(qy, 0)) + min(max(qx, qy), 0) - R0
def length(section, d):
    a, b, _ = SECTIONS[section]
    return math.dist(a[:2], b[:2]) + math.radians(abs(b[2] - a[2])) * (R0 + d)
def aisle_places(section): return [(k + 0.5) / AISLES[section] for k in range(AISLES[section])]

# Floodlight towers: (x, y, yaw). One outside each corner and two behind each goal, all facing the pitch.
LAMP_Z = 34.0
def _towers():
    out = []
    for sx in (1, -1):
        for x, y, aim in ((84.5, 64.0, 30.0), (99.5, 25.0, 34.0)):
            for sy in (1, -1):
                out.append((CX + sx * x, sy * y, math.degrees(math.atan2(-sy * y, sx * aim - sx * x))))
    return out
TOWERS = _towers()
