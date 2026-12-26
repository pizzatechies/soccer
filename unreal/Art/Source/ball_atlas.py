"""How the ball's six sheets lie in its textures: 512-pixel cells, three across and two down, each with a margin."""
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
