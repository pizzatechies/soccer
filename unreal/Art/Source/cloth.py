"""Drops the shirt and shorts onto the body with Blender's cloth simulation, so that they fold as cloth does. The result is kept in .cache."""
import hashlib, os
import numpy as np

CACHE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '.cache')

def finer(m):
    """One Catmull-Clark step on dict(v, f, uv, uv2, w). The first points of the result are the old ones, in order."""
    v, f = m['v'], m['f']; n, k = len(v), len(f)
    a, b = f.ravel(), np.roll(f, -1, 1).ravel()
    e, at, count = np.unique(np.sort(np.stack([a, b], 1), 1), axis=0, return_inverse=True, return_counts=True); at = at.reshape(k, 4)
    F = v[f].mean(1)
    mid = v[e].mean(1); near = np.zeros_like(mid); np.add.at(near, at.ravel(), np.repeat(F, 4, 0))
    inner = count == 2
    E = np.where(inner[:, None], (mid * 2 + near) / 4, mid)
    val = np.zeros(n); np.add.at(val, e.ravel(), 1)
    Q = np.zeros_like(v); c = np.zeros(n); np.add.at(Q, f.ravel(), np.repeat(F, 4, 0)); np.add.at(c, f.ravel(), 1)
    R = np.zeros_like(v); np.add.at(R, e.ravel(), np.repeat(mid, 2, 0))
    with np.errstate(all='ignore'): V = (Q / c[:, None] + 2 * R / val[:, None] + (val - 3)[:, None] * v) / val[:, None]
    rim = np.zeros(n, bool); rim[e[~inner].ravel()] = True
    S = np.zeros_like(v); o = e[~inner]; np.add.at(S, o[:, 0], v[o[:, 1]]); np.add.at(S, o[:, 1], v[o[:, 0]])
    V[rim] = v[rim] * .75 + S[rim] * .125
    idx = lambda j: np.stack([f[:, j], n + at[:, j], n + len(e) + np.arange(k), n + at[:, j - 1]], 1)
    def corners(u): return np.stack([np.stack([u[:, j], (u[:, j] + u[:, (j + 1) % 4]) / 2, u.mean(1), (u[:, j - 1] + u[:, j]) / 2], 1) for j in range(4)], 1).reshape(-1, 4, u.shape[2])
    return dict(v=np.concatenate([V, E, F]), f=np.stack([idx(j) for j in range(4)], 1).reshape(-1, 4), uv=corners(m['uv']), uv2=corners(m['uv2']),
                w=np.concatenate([m['w'], m['w'][e].mean(1), m['w'][f].mean(1)]))

def levels(player, name):
    """The piece as cut, one step finer and two steps finer (the one that is dropped)."""
    m0 = {k: player.flat[name][k] for k in ('v', 'f', 'uv', 'uv2', 'w')}
    m1 = finer(m0); return [m0, m1, finer(m1)]

def drop(v, f, held, bodies, frames, stiff, bend, gap=0.003):
    """Simulates a surface falling onto bodies [(points, quads)]. held: 0..1 per point, how firmly it stays. Inside Blender only."""
    import bpy
    from common import link
    def mesh(v, f):
        me = bpy.data.meshes.new('m'); me.from_pydata(v.tolist(), [], f.tolist()); return me
    solid = []
    for a, q in bodies:
        o = link('solid', mesh(a, q)); o.modifiers.new('c', 'COLLISION')
        o.collision.thickness_outer = gap; o.collision.thickness_inner = 0.02; o.collision.cloth_friction = 6; solid.append(o)
    ob = link('cloth', mesh(v, f)); g = ob.vertex_groups.new(name='held')
    for i in np.nonzero(held > 0)[0]: g.add([int(i)], float(held[i]), 'REPLACE')
    m = ob.modifiers.new('cloth', 'CLOTH'); s, c = m.settings, m.collision_settings
    s.quality = 5; s.mass = 0.16; s.air_damping = 1.2; s.vertex_group_mass = 'held'; s.pin_stiffness = 2.0
    s.tension_stiffness = s.compression_stiffness = stiff; s.shear_stiffness = stiff * .4; s.bending_stiffness = bend
    s.tension_damping = s.compression_damping = 5
    c.collision_quality = 2; c.distance_min = gap; c.use_self_collision = False
    m.point_cache.frame_start, m.point_cache.frame_end = 1, frames
    sc = bpy.context.scene; sc.frame_start, sc.frame_end = 1, frames
    for t in range(1, frames + 1): sc.frame_set(t)
    me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    out = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', out)
    for o in [ob, *solid]: bpy.data.objects.remove(o)
    return out.reshape(-1, 3)

def dress(player):
    """{'shirt' or 'shorts': [three levels]} with every level's points as they came to rest."""
    b, v = player.base, player.v; F = b.faces['body']
    solids = [(v, F[(b.w[F, b.bones.index('head')] < .5).all(1) & (v[F][..., 2] > .30).any(1)])]; out = {}
    for name, how in (('shorts', dict(frames=40, stiff=15, bend=.6)), ('shirt', dict(frames=46, stiff=9, bend=.16))):
        ms = levels(player, name); q = ms[2]['v'] + np.random.default_rng(1).normal(0, .0006, ms[2]['v'].shape)
        held = np.clip((q[:, 2] - (player.waist - .02)) / .03, 0, 1) if name == 'shorts' else np.clip((q[:, 2] - player.collar(q) + .018) / .012, 0, 1) * (np.abs(q[:, 0]) < .12)
        key = hashlib.sha256(b''.join(np.ascontiguousarray(a).tobytes() for a in (np.round(q, 5), np.round(solids[-1][0], 4))) + repr(how).encode()).hexdigest()[:12]
        path = os.path.join(CACHE, f'{"keeper" if player.keeper else "player"}_{name}_{key}.npy')
        if os.path.exists(path): new = np.load(path)
        else:
            new = drop(q, ms[2]['f'], held, solids, **how); os.makedirs(CACHE, exist_ok=True); np.save(path, new)
            print('ART', name, len(new), 'points moved up to', round(float(np.linalg.norm(new - q, axis=1).max()), 3))
        for m in ms: m['v'] = new[:len(m['v'])]
        out[name] = ms; solids.append((ms[1]['v'], ms[1]['f']))
    return out
