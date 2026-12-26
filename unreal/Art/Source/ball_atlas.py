"""The ball's panels, and how its six sheets lie in its textures: 512-pixel cells, three across and two down, each with a margin."""
import math
import numpy as np

SIZE, WIDTH, HEIGHT, MARGIN = 512, 2048, 1024, 10
# Each face: its middle, then the directions of growing u and growing v, so that u x v points outward.
FACES = [np.array(f, float) for f in (
    ((1, 0, 0), (0, 1, 0), (0, 0, 1)), ((-1, 0, 0), (0, -1, 0), (0, 0, 1)),
    ((0, 1, 0), (-1, 0, 0), (0, 0, 1)), ((0, -1, 0), (1, 0, 0), (0, 0, 1)),
    ((0, 0, 1), (0, 1, 0), (-1, 0, 0)), ((0, 0, -1), (0, 1, 0), (1, 0, 0)))]

def direction(face, a, b):
    """The point of the unit sphere at (a, b), each -1..1 across the face; a little outside is the neighbour."""
    c, u, v = FACES[face]
    a, b = np.tan(np.asarray(a) * math.pi / 4)[..., None], np.tan(np.asarray(b) * math.pi / 4)[..., None]
    d = c + a * u + b * v
    return d / np.linalg.norm(d, axis=-1, keepdims=True)

def cell_uv(face, a, b):
    """glTF and Unreal count v from the top; Blender, which writes the file, from the bottom."""
    col, row = face % 3, face // 3
    half = SIZE / 2 - MARGIN
    return ((col * SIZE + SIZE / 2 + a * half) / WIDTH, 1 - (row * SIZE + SIZE / 2 - b * half) / HEIGHT)

def pixels(face):
    """(slice of rows, slice of columns, direction of every pixel) of a face's whole cell, margin included."""
    col, row = face % 3, face // 3
    p = (np.arange(SIZE) + 0.5 - SIZE / 2) / (SIZE / 2 - MARGIN)
    a, b = np.meshgrid(p, -p)
    return slice(row * SIZE, (row + 1) * SIZE), slice(col * SIZE, (col + 1) * SIZE), direction(face, a, b)

PHI = (1 + 5 ** 0.5) / 2
def panels():
    """The 12 pentagons and 20 hexagons: unit normals, and each one's distance from the middle."""
    pent = np.array([p for a in (-1, 1) for b in (-PHI, PHI) for p in ((0, a, b), (a, b, 0), (b, 0, a))], float)
    pent /= np.linalg.norm(pent, axis=1, keepdims=True)
    near = pent @ pent.T > 0.4
    hexa = np.array([pent[i] + pent[j] + pent[k] for i in range(12) for j in range(i) for k in range(j) if near[i, j] and near[j, k] and near[i, k]])
    hexa /= np.linalg.norm(hexa, axis=1, keepdims=True)
    # A tilt, so that no pole or cube corner sits in the middle of a panel.
    a, b = 0.35, 0.6
    R = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]]) @ np.array([[math.cos(b), -math.sin(b), 0], [math.sin(b), math.cos(b), 0], [0, 0, 1]])
    return np.concatenate([pent, hexa]) @ R.T, np.array([2.3274] * 12 + [2.2673] * 20)
