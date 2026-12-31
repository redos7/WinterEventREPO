"""Tools for the treats of the New Year stall: solids from distance fields, turned and folded shapes, and the file the mod reads.

A distance field gives what these small things need and a sculpt does not: silhouettes without a dent, normals that are exact, and the
thickness at every point, so that light can go through sugar, fruit and paper by as much as it really would.
Everything is in metres. No part of any of these shapes comes from a model or a photograph of anybody else's."""
import struct
import numpy as np

TAU = 2 * np.pi


class Mesh:
    """Corners with normal, uv, colour (four numbers 0..1, what they mean is each thing's own) and other poses of the same corners."""
    def __init__(self, name, at, faces, normal=None, uv=None, colour=None, poses=()):
        self.name, self.at, self.faces = name, np.asarray(at, float), np.asarray(faces, int).reshape(-1, 3)
        self.normal = smooth_normals(self.at, self.faces) if normal is None else np.asarray(normal, float)
        self.uv = np.zeros((len(self.at), 2)) if uv is None else np.asarray(uv, float)
        self.colour = np.ones((len(self.at), 4)) if colour is None else np.asarray(colour, float)
        self.poses = [np.asarray(p, float) for p in poses]

    def joined(self, other, name=None):
        n = len(self.at)
        return Mesh(name or self.name, np.vstack([self.at, other.at]), np.vstack([self.faces, other.faces + n]), np.vstack([self.normal, other.normal]),
                    np.vstack([self.uv, other.uv]), np.vstack([self.colour, other.colour]),
                    [np.vstack([a, b]) for a, b in zip(self.poses, other.poses)] if self.poses and other.poses else ())

    def check(self):
        assert np.isfinite(self.at).all() and np.isfinite(self.normal).all() and np.isfinite(self.colour).all() and np.isfinite(self.uv).all(), self.name
        assert self.faces.min() >= 0 and self.faces.max() < len(self.at) <= 65535, (self.name, len(self.at))
        # The faces look the way the normals do.
        a, b, c = (self.at[self.faces[:, k]] for k in range(3))
        n = np.cross(b - a, c - a)
        size = np.linalg.norm(n, axis=1)
        agree = size[np.einsum('ij,ij->i', n, self.normal[self.faces].mean(1)) > 0].sum() / size.sum()
        assert agree > .99, (self.name, 'faces turned', agree)
        return self


def smooth_normals(at, faces):
    n = np.zeros_like(at)
    a, b, c = (at[faces[:, k]] for k in range(3))
    f = np.cross(b - a, c - a)
    for k in range(3):
        np.add.at(n, faces[:, k], f)
    return unit(n)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def gradient(f, p, e=2e-5):
    g = np.empty_like(p)
    for k in range(3):
        d = np.zeros(3)
        d[k] = e
        g[:, k] = f(p + d) - f(p - d)
    return g / (2 * e)


def settle(f, p, rounds=6, most=.002):
    """Onto the surface of f, by the shortest way."""
    for _ in range(rounds):
        g = gradient(f, p)
        step = f(p)[:, None] * g / np.maximum((g * g).sum(1, keepdims=True), 1e-6)
        far = np.linalg.norm(step, axis=1, keepdims=True)
        p = p - step * np.minimum(1, most / np.maximum(far, 1e-12))
    return p


def solid(name, f, low, high, cell):
    """The surface f = 0 as even quads (surface nets), each corner set exactly onto it."""
    low, high = np.asarray(low, float), np.asarray(high, float)
    n = np.ceil((high - low) / cell).astype(int) + 1
    axes = [low[k] + np.arange(n[k]) * cell for k in range(3)]
    grid = np.stack(np.meshgrid(*axes, indexing='ij'), -1)
    v = f(grid.reshape(-1, 3)).reshape(n)
    inside = v < 0
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    m = n - 1
    cut = lambda a, c: a[c[0]:c[0] + m[0], c[1]:c[1] + m[1], c[2]:c[2] + m[2]]
    count = sum(cut(inside, c).astype(int) for c in corners)
    cells = np.argwhere((count > 0) & (count < 8))
    index = -np.ones(m, int)
    index[tuple(cells.T)] = np.arange(len(cells))
    total, hits = np.zeros((len(cells), 3)), np.zeros(len(cells))
    for a in corners:
        for axis in range(3):
            if a[axis]:
                continue
            b = list(a)
            b[axis] = 1
            va, vb = v[tuple((cells + a).T)], v[tuple((cells + b).T)]
            cross = (va < 0) != (vb < 0)
            t = np.where(cross, va / np.where(cross, va - vb, 1), 0)
            spot = cells + np.asarray(a, float)
            spot[:, axis] += t
            total[cross] += spot[cross]
            hits += cross
    at = low + total / hits[:, None] * cell
    quads = []
    for axis in range(3):
        u, w = (axis + 1) % 3, (axis + 2) % 3
        a = np.argwhere(np.diff(inside.astype(int), axis=axis) != 0)
        a = a[(a[:, u] > 0) & (a[:, w] > 0) & (a[:, u] < m[u]) & (a[:, w] < m[w])]
        du, dw = np.eye(3, dtype=int)[u], np.eye(3, dtype=int)[w]
        q = np.stack([index[tuple((a - x).T)] for x in (du + dw, dw, 0 * du, du)], 1)
        turned = inside[tuple(a.T)]
        q[~turned] = q[~turned][:, ::-1]
        quads.append(q)
    q = np.vstack(quads)
    assert (q >= 0).all(), name
    at = settle(f, at)
    normal = unit(gradient(f, at))
    # Each quad is parted along its shorter diagonal.
    short = np.linalg.norm(at[q[:, 0]] - at[q[:, 2]], axis=1) <= np.linalg.norm(at[q[:, 1]] - at[q[:, 3]], axis=1)
    faces = np.vstack([q[short][:, [0, 1, 2]], q[short][:, [0, 2, 3]], q[~short][:, [0, 1, 3]], q[~short][:, [1, 2, 3]]])
    return Mesh(name, at, faces, normal)


def thickness(f, m, most):
    """How far it is through the solid from each corner, straight in, 0..1 of `most`."""
    steps = 48
    run = np.full(len(m.at), most)
    open_ = np.ones(len(m.at), bool)
    for k in range(1, steps + 1):
        d = most * k / steps
        out = open_ & (f(m.at - m.normal * d) > 0)
        run[out] = d
        open_ &= ~out
    return run / most


def openness(f, m, reach):
    """How much of the light around reaches a corner: 1 on an open bulge, less in a fold."""
    total = 0
    for k, share in ((.25, .4), (.55, .35), (1., .25)):
        total = total + share * np.clip(f(m.at + m.normal * reach * k) / (reach * k), 0, 1)
    return total


# ---- fields
def ball(p, centre, r): return np.linalg.norm(p - np.asarray(centre), axis=1) - r
def melt(a, b, k):
    """Two solids flow into one another within k."""
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)
def carve(a, b, k): return -melt(-a, b, k)
def both(a, b, k): return -melt(-a, -b, k)


# ---- noise that is the same every time
def lattice(p, seed):
    q = np.floor(p).astype(np.int64)
    f = p - q
    f = f * f * f * (f * (f * 6 - 15) + 10)
    out = 0
    for c in np.ndindex(*(2,) * p.shape[1]):
        c = np.asarray(c)
        h = np.full(len(p), seed * 374761393 + 1, np.uint64)
        for k in range(p.shape[1]):
            h = (h ^ ((q[:, k] + c[k]).astype(np.uint64) * np.uint64(668265263 + 2 * k * 2246822519))) * np.uint64(0x9E3779B97F4A7C15)
            h ^= h >> np.uint64(29)
        out = out + (h >> np.uint64(40)).astype(float) / 2 ** 24 * np.prod(np.where(c, f, 1 - f), axis=1)
    return out * 2 - 1
def noise(p, scale, seed=1, octaves=3):
    total, share = 0, 1
    for k in range(octaves):
        total = total + share * lattice(np.asarray(p) * scale * 2 ** k, seed + k * 17)
        share *= .5
    return total / (2 - 2 * share)


# ---- grids and turned shapes
def sheet(name, at, uv=None, colour=None, closed_u=False, turned=False):
    """A grid of corners (rows, columns, 3) as a surface."""
    r, c = at.shape[:2]
    i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing='ij')
    a = (i * c + j).ravel()
    faces = np.vstack([np.stack([a, a + c, a + 1], 1), np.stack([a + 1, a + c, a + c + 1], 1)])
    if turned:
        faces = faces[:, ::-1]
    m = Mesh(name, at.reshape(-1, 3), faces, None, None if uv is None else uv.reshape(-1, 2), None if colour is None else colour.reshape(-1, 4))
    if closed_u:
        n = m.normal.reshape(r, c, 3)
        n[:, 0] = n[:, -1] = unit(n[:, 0] + n[:, -1])
    return m


def tube(name, path, radius, sides=8, colour=None):
    path = np.asarray(path, float)
    radius = np.broadcast_to(radius, len(path))
    way = unit(np.gradient(path, axis=0))
    side = unit(np.cross(way, [0, 0, 1.] if abs(way[0][2]) < .9 else [1., 0, 0]))
    over = np.cross(way, side)
    a = np.linspace(0, TAU, sides + 1)
    ring = side[:, None] * np.cos(a)[None, :, None] + over[:, None] * np.sin(a)[None, :, None]
    at = path[:, None] + ring * radius[:, None, None]
    uv = np.stack(np.broadcast_arrays(a[None] / TAU, np.linspace(0, 1, len(path))[:, None]), -1)
    m = sheet(name, at, uv, closed_u=True)
    m.normal = ring.reshape(-1, 3).copy()
    if colour is not None:
        m.colour[:] = colour
    a, b, c = (m.at[m.faces[:, k]] for k in range(3))
    if (np.einsum('ij,ij->i', np.cross(b - a, c - a), m.normal[m.faces[:, 0]]) > 0).mean() < .5:
        m.faces = m.faces[:, ::-1]
    return m


def write(path, meshes):
    """GOODS2, how many, the list (name, counts, where, box, uv box), then each mesh: corners as 16 bits within its box, normals and
    colours as bytes. (No JSON: Unity's reader of it gives nothing for classes of a mod that is loaded at run time.)"""
    listed, data = [], b''
    for m in meshes:
        m.check()
        every = np.vstack([m.at] + m.poses)
        low, size = every.min(0), np.maximum(np.ptp(every, axis=0), 1e-9)
        packed = lambda a: np.round((a - low) / size * 65535).astype('<u2').tobytes()
        ulow, usize = m.uv.min(0), np.maximum(np.ptp(m.uv, axis=0), 1e-9)
        block = packed(m.at) + b''.join(packed(p) for p in m.poses)
        block += np.round(m.normal * 127).clip(-127, 127).astype('i1').tobytes() + np.round(m.colour.clip(0, 1) * 255).astype('u1').tobytes()
        block += b'\0' * (-len(block) % 2) + np.round((m.uv - ulow) / usize * 65535).astype('<u2').tobytes() + m.faces.astype('<u2').tobytes()
        block += b'\0' * (-len(block) % 4)
        listed.append(struct.pack('<24s4I10f', m.name.encode(), len(m.at), len(m.faces), len(m.poses), len(data), *low, *size, *ulow, *usize))
        data += block
    path.write_bytes(b'GOODS2\0\0' + struct.pack('<I', len(listed)) + b''.join(listed) + data)
