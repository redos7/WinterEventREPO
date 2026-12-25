"""Sculpting with dense grids, for the suits of the host's that wear painted atlases (HostSuitShader/Assets/HostAtlas.cginc).

A Part is a grid as fine as its picture in the atlas: a place in space for every texel, relief on top of it, and paint.
Out of it come the low mesh (some of its rows and columns), the tangent-space normals (what the low mesh lost), hollows and
worn edges (from the relief), and the shade parts throw on one another (Cycles, host_bake.py). A Card is one picture that many
small low pieces share: feathers, leaves.
Plain Python with numpy, scipy and Pillow; Blender only for cloth and shade. Metres, x right, y up, z forward.
"""
import json, os, struct, subprocess, zlib
from math import pi, tau, sin, cos, sqrt, atan2, radians
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from PIL import Image

SOCKETS = ['Head Top', 'Head Bottom', 'Body Top', 'Body Bottom', 'Leg Left', 'Leg Right', 'Arm Left', 'Arm Right']
rng = np.random.default_rng(7)


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def smooth(a, b, x):
    x = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return x * x * (3 - 2 * x)


def lin(h):
    """'#rrggbb' to linear light."""
    c = np.array([int(h.lstrip('#')[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def mix(a, b, t):
    t = np.asarray(t, float)
    if np.ndim(a) and np.shape(a)[-1] == 3 and t.ndim and (not t.shape or t.shape[-1] != 1 or t.ndim < 3):
        t = t[..., None]
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def noise(shape, cell, octaves=4, seed=0, gain=.5):
    """Soft noise, 0..1, about .5. cell in texels (one number, or one for each way)."""
    r = np.random.default_rng(seed)
    cell = np.broadcast_to(np.asarray(cell, float), (2,))
    out, amp, total = np.zeros(shape), 1., 0.
    for o in range(octaves):
        c = np.maximum(cell / 2 ** o, 1)
        n = [int(np.ceil(s / k)) + 4 for s, k in zip(shape, c)]
        g = r.random(n)
        y, x = np.meshgrid(np.arange(shape[0]) / c[0] + 1, np.arange(shape[1]) / c[1] + 1, indexing='ij')
        out += amp * nd.map_coordinates(g, [y, x], order=3, mode='nearest')
        total += amp
        amp *= gain
    return np.clip(out / total, 0, 1)


def blur(a, s):
    if np.ndim(a) == 3:
        return np.stack([nd.gaussian_filter(a[..., i], s, mode='nearest') for i in range(a.shape[2])], -1)
    return nd.gaussian_filter(np.asarray(a, float), s, mode='nearest')


def bez(P, n):
    P = np.array(P, float)
    out = []
    for t in np.linspace(0, 1, n):
        Q = P
        while len(Q) > 1:
            Q = Q[:-1] * (1 - t) + Q[1:] * t
        out.append(Q[0])
    return np.array(out)


def spline(P, n):
    """Through the points."""
    from scipy.interpolate import CubicSpline
    P = np.array(P, float)
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    return CubicSpline(d / d[-1], P)(np.linspace(0, 1, n))


def curl(c, r, a0, turns, n=60, tight=.12):
    """A scroll that winds in to c, from the angle a0."""
    k = np.linspace(0, 1, n)
    a = a0 + turns * tau * k
    q = r * (1 - k) ** 1.15 * (1 - tight) + r * tight * (1 - k)
    return np.stack((c[0] + q * np.cos(a), c[1] + q * np.sin(a)), 1)


# ---- drawing on a flat piece: X, Y metres for every texel
class Sheet:
    def __init__(s, X, Y):
        s.X, s.Y = X, Y
        s.points = np.stack((X.ravel(), Y.ravel()), 1)

    def line(s, path, width, n=400):
        """Distance to the line in units of its half width there, and how far along it is."""
        path = np.asarray(path, float)
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        t = np.linspace(0, 1, n)
        P = np.stack([np.interp(t * d[-1], d, path[:, i]) for i in (0, 1)], 1)
        w = np.array([width(k) for k in t]) if callable(width) else np.full(n, width)
        e, i = cKDTree(P).query(s.points)
        return (e / np.maximum(w[i], 1e-5)).reshape(s.X.shape), t[i].reshape(s.X.shape), w[i].reshape(s.X.shape)

    def cord(s, path, width, n=400):
        """A round raised line: its height above the ground."""
        d, t, w = s.line(path, width, n)
        return np.where(d < 1, np.sqrt(np.clip(1 - d * d, 0, 1)) * w, 0)

    def leaf(s, path, width, rib=.35, n=300):
        """A leaf along the path: two slopes from a sharp rib down to thin edges."""
        d, t, w = s.line(path, width, n)
        return np.where(d < 1, (1 - d) * w * .62 + np.minimum(1 - d, .22) * w * .9 - np.where(d < .10, (.10 - d) * w * rib * 4, 0), 0)

    def inside(s, poly):
        """Metres to the outline, + inside."""
        P = np.asarray(poly, float)
        Q = np.roll(P, -1, 0)
        best, ins = np.full(s.X.shape, 9.), np.zeros(s.X.shape, bool)
        for a, b in zip(P, Q):
            e = b - a
            t = np.clip(((s.X - a[0]) * e[0] + (s.Y - a[1]) * e[1]) / max(e @ e, 1e-12), 0, 1)
            best = np.minimum(best, np.hypot(s.X - a[0] - t * e[0], s.Y - a[1] - t * e[1]))
            c = (a[1] > s.Y) != (b[1] > s.Y)
            with np.errstate(divide='ignore', invalid='ignore'):
                ins ^= c & (s.X < (b[0] - a[0]) * (s.Y - a[1]) / (b[1] - a[1]) + a[0])
        return np.where(ins, best, -best)


def bevel(d, w, h, round_=True):
    """From the edge (d 0) up to h over a width w."""
    x = np.clip(d / w, 0, 1)
    return h * (np.sqrt(1 - (1 - x) ** 2) if round_ else x)


# ---- parts
class Part:
    """P (rows, cols, 3): where each texel of its picture is. Rows from the top of the picture down."""
    def __init__(s, name, socket, P, closed=False, flip=False):
        s.name, s.socket, s.P, s.closed, s.flip = name, socket, np.asarray(P, float), closed, flip
        h, w = s.P.shape[:2]
        s.relief = np.zeros((h, w))
        s.albedo = np.full((h, w, 3), .5)
        s.metal, s.rough, s.give, s.glow = np.zeros((h, w)), np.full((h, w), .6), np.zeros((h, w)), np.zeros((h, w, 3))
        s.hole = np.ones((h, w))
        s.low = (12, 12)                  # cells of the near mesh, down and across; the far one has a third
        s.motion, s.pivot, s.axis = 0, (0, 0, 0), (0, 1, 0)
        s.weight, s.extra, s.fold = (np.zeros((h, w)) for _ in range(3))
        s.kind, s.heat, s.shade = 0, 1., 1.
        s.far, s.fine = True, False
        s.casts = True                    # throws shade on the others
        s.shaded = None                   # filled by host_bake
        s.double = False                  # seen from both sides: the shade of the brighter one counts
        s.at = None                       # its corner in the atlas
        s.twin = None                     # the socket of its mirror image, which shares the picture
        s.colsat = None                   # its own choice of columns

    @property
    def size(s):
        return s.P.shape[0], s.P.shape[1]

    def metres(s):
        """(down, across) metres of a texel, about."""
        a = np.linalg.norm(np.diff(s.P, axis=0), axis=2).mean()
        c = np.linalg.norm(np.diff(s.P, axis=1), axis=2).mean()
        return max(a, 1e-6), max(c, 1e-6)

    def normals(s, P=None):
        P = s.P if P is None else P
        if s.closed:
            E = np.concatenate((P[:, -4:-1], P, P[:, 1:4]), 1)
            n = unit(np.cross(np.gradient(E, axis=1), np.gradient(E, axis=0)))[:, 3:-3]
        else:
            n = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0)))
        return -n if s.flip else n

    def sculpted(s):
        return s.P + s.normals() * s.relief[..., None]

    def grid(s, far=False):
        h, w = s.size
        ny, nx = (max(2, int(np.ceil(k * (.36 if far else 1)))) for k in s.low)
        r = np.unique(np.linspace(0, h - 1, ny + 1).round().astype(int))
        c = np.unique(np.linspace(0, w - 1, nx + 1).round().astype(int))
        if s.colsat is not None:
            c = np.asarray(s.colsat)[::(3 if far else 1)]
            c = np.unique(np.r_[c, w - 1])
        return r, c


def frames(part, r, c):
    """Low vertices with smooth normals and tangents along the picture's u."""
    base = part.P + part.normals() * blur(part.relief, 6)[..., None]
    V = base[np.ix_(r, c)]
    N = part.normals(np.stack([blur(base[..., i], 2) for i in range(3)], -1))[np.ix_(r, c)]
    T = np.gradient(base, axis=1)[np.ix_(r, c)]
    T = unit(T - N * (T * N).sum(-1, keepdims=True))
    return V, N, T


def bump(part):
    """What the low mesh does not have, in its own tangent space. Green is up in the picture."""
    r, c = part.grid()
    V, N, T = frames(part, r, c)
    h, w = part.size
    y, x = np.interp(np.arange(h), r, np.arange(len(r))), np.interp(np.arange(w), c, np.arange(len(c)))
    Y, X = np.meshgrid(y, x, indexing='ij')
    up = lambda A: np.stack([nd.map_coordinates(A[..., i], [Y, X], order=1, mode='nearest') for i in range(3)], -1)
    n, t = unit(up(N)), up(T)
    t = unit(t - n * (t * n).sum(-1, keepdims=True))
    H = part.normals(part.sculpted())
    # The picture's v goes up, its rows go down.
    down = np.gradient(part.P, axis=0)
    b = np.cross(n, t)
    s = np.sign((b * -down).sum(-1).mean()) or 1.
    b = b * s
    part.sign = float(s)
    out = np.stack(((H * t).sum(-1), (H * b).sum(-1), np.maximum((H * n).sum(-1), .15)), -1)
    return unit(out)


def hollows(part, s=5):
    """-1 deep in a groove .. 1 on an edge that wears."""
    k = part.relief / min(part.metres())
    return np.clip((k - blur(k, s)) / (s * .35), -1, 1)


class Card:
    """One picture shared by many pieces. Its low mesh is made by whoever places it."""
    def __init__(s, name, h, w):
        s.name, s.h, s.w = name, h, w
        s.height = np.zeros((h, w))              # texels
        s.albedo, s.glow = np.full((h, w, 3), .5), np.zeros((h, w, 3))
        s.metal, s.rough, s.give, s.hole, s.ao = np.zeros((h, w)), np.full((h, w), .6), np.zeros((h, w)), np.ones((h, w)), np.ones((h, w))
        s.at = None

    @property
    def size(s):
        return s.h, s.w

    def bump(s):
        gy, gx = np.gradient(s.height)
        return unit(np.stack((-gx, gy, np.ones_like(gx)), -1))


# ---- the atlas
def pack(items, side):
    """Largest free rectangles, six texels between the pictures. Returns the share that is used."""
    gap, free = 6, [(0, 0, side, side)]           # y, x, h, w
    for q in sorted(items, key=lambda q: -max(q.size) * 4 - min(q.size)):
        h, w = (min(k + gap, side) for k in q.size)
        fit = [(min(fh - h, fw - w), max(fh - h, fw - w), y, x) for y, x, fh, fw in free if fh >= h and fw >= w]
        if not fit:
            raise SystemExit(f'atlas full at {q.name} {h}x{w}; all of it {sum(np.prod(k.size) for k in items) / side ** 2:.2f}')
        _, _, y, x = min(fit)
        q.at = (y, x)
        out = []
        for fy, fx, fh, fw in free:
            if y >= fy + fh or y + h <= fy or x >= fx + fw or x + w <= fx:
                out.append((fy, fx, fh, fw))
                continue
            out += [(fy, fx, y - fy, fw)] if y > fy else []
            out += [(y + h, fx, fy + fh - y - h, fw)] if y + h < fy + fh else []
            out += [(fy, fx, fh, x - fx)] if x > fx else []
            out += [(fy, x + w, fh, fx + fw - x - w)] if x + w < fx + fw else []
        free = [a for k, a in enumerate(out) if not any(k != m and b[0] <= a[0] and b[1] <= a[1] and b[0] + b[2] >= a[0] + a[2] and b[1] + b[3] >= a[1] + a[3] and (a != b or m < k) for m, b in enumerate(out))]
    return round(sum(np.prod(k.size) for k in items) / side ** 2, 2)


def flood(img, have):
    """Colour carried out over the empty parts, so no dark seam comes in with distance."""
    i = nd.distance_transform_edt(~have, return_distances=False, return_indices=True)
    return img[tuple(i)]


def atlas(items, side, out, stem):
    A, G = np.zeros((side, side, 3)), np.zeros((side, side, 3))
    H, M = np.ones((side, side)), np.zeros((side, side, 4))
    B = np.zeros((side, side, 3))
    B[..., 2] = 1
    M[..., 1], M[..., 2] = .6, 1
    have = np.zeros((side, side), bool)
    for q in items:
        (y, x), (h, w) = q.at, q.size
        s = np.s_[y:y + h, x:x + w]
        A[s], G[s], H[s] = q.albedo, q.glow, q.hole
        ao = q.ao if isinstance(q, Card) else (q.shaded if q.shaded is not None else np.ones((h, w)))
        M[s] = np.stack((q.metal, q.rough, ao, q.give), -1)
        B[s] = q.bump() if isinstance(q, Card) else bump(q)
        have[s] = True
    A, M, B, H = flood(A, have), flood(M, have), flood(B, have), flood(H, have)
    img = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype('u1'))
    out = Path(out)
    img(np.dstack((srgb(A), H))).save(out / f'{stem}_albedo.png')
    img(B * .5 + .5).save(out / f'{stem}_normal.png')
    # (Channel by channel: a picture with alpha is multiplied by it when it is made smaller, and gold has none.)
    img(M.reshape(side // 2, 2, side // 2, 2, 4).mean((1, 3))).save(out / f'{stem}_mask.png')
    img(srgb(G)).resize((side // 2, side // 2), Image.LANCZOS).save(out / f'{stem}_glow.png')


# ---- the low mesh, in FineryModel's format
class Mesh:
    def __init__(s, rig, side):
        s.side, s.bits, s.words = side, [], {}
        s.where = {}
        for q in rig['sockets']:
            s.where.setdefault(q['name'].replace('Cosmetic Parent - ', ''), np.array(q['M']))

    def add(s, socket, fine, blend, P, N, T, sign, uv, tri, colour, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., extra=0., fold=0.):
        """fine: 0 near only, 2 far. colour: (n, 4) 0..1. For see-through pieces T is (metal, smooth, kind, rank) as before."""
        n = len(P)
        f = lambda v: np.broadcast_to(np.asarray(v, float), (n,))
        t = np.column_stack((T, np.full(n, sign))) if not blend else np.broadcast_to(np.asarray(T, float), (n, 4))
        s.bits.append(dict(k=(socket, fine, int(blend)), P=np.asarray(P, float), N=np.asarray(N, float), T=t, c=np.broadcast_to(np.asarray(colour, float), (n, 4)),
                           pivot=np.broadcast_to(np.asarray(pivot, float), (n, 3)), motion=f(motion), axis=unit(np.broadcast_to(np.asarray(axis, float), (n, 3))), weight=f(weight),
                           u=np.column_stack((uv, f(extra), f(fold))), tri=np.asarray(tri, int)))

    def part(s, q, items):
        """Both levels of a Part."""
        h, w = q.size
        (y, x) = q.at
        for far in (False, True):
            if far and not q.far or not far and False:
                continue
            r, c = q.grid(far)
            V, N, T = frames(q, r, c)
            m, k = len(r), len(c)
            R, C = np.meshgrid(r, c, indexing='ij')
            uv = np.stack(((x + C + .5) / s.side, 1 - (y + R + .5) / s.side), -1).reshape(-1, 2)
            i = np.arange(m * k).reshape(m, k)
            a, b_, c_, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
            tri = np.concatenate((np.stack((a, b_, c_), 1), np.stack((a, c_, d), 1)))
            P, Nn = V.reshape(-1, 3), N.reshape(-1, 3)
            tri = tri[np.linalg.norm(np.cross(P[tri[:, 1]] - P[tri[:, 0]], P[tri[:, 2]] - P[tri[:, 0]]), axis=1) > 1e-9]
            s.wind(P, Nn, tri)
            g = lambda A: (A[np.ix_(r, c)].reshape(-1) if np.ndim(A) == 2 else A)
            col = np.column_stack([np.broadcast_to(np.asarray(v, float), (m * k,)) for v in (g(q.shade) * .502, g(q.heat), q.kind / 255, 1.)])
            s.add(q.socket, 2 if far else 0, False, P, Nn, T.reshape(-1, 3), q.sign, uv, tri, col, q.motion, q.pivot, q.axis, g(q.weight), g(q.extra), g(q.fold))
            if q.twin:
                mir = np.array((-1, 1, 1))
                t2 = tri[:, ::-1].copy()
                s.add(q.twin, 2 if far else 0, False, P * mir, Nn * mir, T.reshape(-1, 3) * mir, -q.sign, uv, t2, col, q.motion, np.asarray(q.pivot) * mir, np.asarray(q.axis) * mir, g(q.weight), g(q.extra), g(q.fold))

    @staticmethod
    def wind(P, N, tri):
        """Front faces to the normal's side (the engine's order: clockwise)."""
        n = np.cross(P[tri[:, 1]] - P[tri[:, 0]], P[tri[:, 2]] - P[tri[:, 0]])
        flip = (n * N[tri].sum(1)).sum(1) < 0
        tri[flip] = tri[flip][:, ::-1]

    def write(s, path):
        from scipy.spatial.transform import Rotation
        blob = bytearray(b'SUIT' + struct.pack('<i', 2))
        words = json.dumps(s.words, separators=(',', ':')).encode()
        blob += struct.pack('<i', len(words)) + words
        blob += struct.pack('<i', len(SOCKETS))
        for k in SOCKETS:
            q = Rotation.from_matrix(s.where[k][:3, :3]).as_quat()
            blob += struct.pack('<i', len(k)) + k.encode() + struct.pack('<7f', *s.where[k][:3, 3], *q)
        keys = [(k, f, b) for k in SOCKETS for b in (0, 1) for f in (0, 1, 2) if any(p['k'] == (k, f, b) for p in s.bits)]
        blob += struct.pack('<i', len(keys))
        total = [0, 0]
        for key in keys:
            mine = [p for p in s.bits if p['k'] == key]
            inv = np.linalg.inv(s.where[key[0]])
            R = inv[:3, :3]
            cat = lambda k: np.concatenate([p[k] for p in mine])
            P, N, T = cat('P') @ R.T + inv[:3, 3], cat('N') @ R.T, cat('T').copy()
            if not key[2]:
                T[:, :3] = T[:, :3] @ R.T
            off = np.r_[0, np.cumsum([len(p['P']) for p in mine])]
            I = np.concatenate([p['tri'] + o for p, o in zip(mine, off)])
            n = len(P)
            assert n < 65536, (key, n)
            assert np.isfinite(P).all() and np.isfinite(N).all() and np.isfinite(T).all(), key
            name = key[0].encode()
            blob += struct.pack('<i', len(name)) + name + struct.pack('<iiii', key[1], key[2], n, I.size)
            blob += P.astype('<f4').tobytes() + unit(N).astype('<f4').tobytes() + (np.clip(cat('c'), 0, 1) * 255).round().astype('u1').tobytes()
            for u in (T, np.column_stack((cat('pivot') @ R.T + inv[:3, 3], cat('motion'))), np.column_stack((cat('axis') @ R.T, cat('weight'))), cat('u')):
                blob += u.astype('<f4').tobytes()
            blob += I.astype('<u2').tobytes()
            total[key[1] == 2] += len(I)
        z = zlib.compressobj(9, zlib.DEFLATED, -15)
        Path(path).write_bytes(z.compress(bytes(blob)) + z.flush())
        print('triangles near', total[0], 'far', total[1], 'file', Path(path).stat().st_size)


# ---- cloth: threads that keep their length, gravity, and a body it may not enter
def drape(G, full, least, steps=420, stiff=.25, seed=0, folds=0):
    """G (rows, cols, 3): a piece as sewn on, top row held. full(t): how much more cloth there is across than the way it goes.
    least(a, y): the smallest distance from the middle at an angle (0 front) and height, which keeps layers apart."""
    r = np.random.default_rng(seed)
    P = np.asarray(G, float).copy()
    H, W = P.shape[:2]
    t = np.linspace(0, 1, H)
    across = np.linalg.norm(np.diff(G, axis=1), axis=2)
    across = across.mean(1, keepdims=True) * np.array([full(k) for k in t])[:, None] * np.ones((1, W - 1))
    down = np.linalg.norm(np.diff(G, axis=0), axis=2)
    slant = np.sqrt(down[:, :-1] ** 2 + ((across[1:] + across[:-1]) / 2) ** 2)
    hold = P[:2].copy()
    reach = np.concatenate((np.zeros((1, W)), np.cumsum(down, 0)), 0) - down[:1] + 1e-6
    reach[0] = down[0]
    a0 = np.arctan2(P[..., 0], P[..., 2])
    # Where the folds will fall: broad ones, not quite even, that begin at the seam.
    p = np.linspace(0, 1, W)
    n = np.zeros((H, W))
    for q, k in ((1., 1.), (.45, 1.9)):
        n += q * np.cos(tau * folds * k * (p + .06 * np.sin(p * 7 + seed)) + r.random() * tau + np.linspace(0, .5, H)[:, None])
    n = n / np.abs(n).max() + nd.gaussian_filter(r.normal(0, 1, (H, W)), (9, 3)) * 2
    out = P * (1, 0, 1)
    out /= np.maximum(np.linalg.norm(out, axis=2, keepdims=True), 1e-9)
    P += out * (n * .030 * (.15 + .85 * t[:, None]))[..., None]
    V = np.zeros_like(P)
    h = 1 / 60

    def pull(A, B, L, k):
        d = B - A
        l = np.linalg.norm(d, axis=-1, keepdims=True)
        c = d * ((l - L[..., None]) / np.maximum(l, 1e-9)) * .5 * k
        return c
    for s in range(steps):
        V *= .965 if s < steps * .7 else .93
        V[..., 1] -= 9.81 * h
        old = P.copy()
        P = P + V * h
        for _ in range(14):
            for q in (0, 1):
                c = pull(P[q:-1:2], P[q + 1::2], down[q::2], 1.)
                P[q:-1:2] += c
                P[q + 1::2] -= c
                c = pull(P[:, q:-1:2], P[:, q + 1::2], across[:, q::2], 1.)
                P[:, q:-1:2] += c
                P[:, q + 1::2] -= c
            for q in (0, 1):
                c = pull(P[q:-1:2, :-1], P[q + 1::2, 1:], slant[q::2], .35)
                P[q:-1:2, :-1] += c
                P[q + 1::2, 1:] -= c
                c = pull(P[q:-1:2, 1:], P[q + 1::2, :-1], slant[q::2], .35)
                P[q:-1:2, 1:] += c
                P[q + 1::2, :-1] -= c
            # It bends, it does not crease: a point between its neighbours goes a little their way.
            m = (P[:, :-6] + P[:, 6:]) / 2 - P[:, 3:-3]
            P[:, 3:-3] += m * stiff * .25
            m = (P[:, :-2] + P[:, 2:]) / 2 - P[:, 1:-1]
            P[:, 1:-1] += m * .30
            m = (P[:-2] + P[2:]) / 2 - P[1:-1]
            P[1:-1] += m * stiff * .35
            x, z = P[..., 0], P[..., 2]
            a, rad = np.arctan2(x, z), np.hypot(x, z)
            lo = least(a, P[..., 1])
            k = np.where(rad < lo, lo / np.maximum(rad, 1e-6), 1)
            P[..., 0] *= k
            P[..., 2] *= k
            # No thread is longer than it was cut: nobody hangs lower than their own length below the seam.
            f = P - hold[1]
            l = np.linalg.norm(f, axis=2)
            P = hold[1] + f * np.minimum(1, reach / np.maximum(l, 1e-6))[..., None]
            P[:2] = hold
        V = (P - old) / h
        v = np.linalg.norm(V, axis=2, keepdims=True)
        V *= np.minimum(1, 2.5 / np.maximum(v, 1e-9))
    return P


# ---- shade between parts: a height map from each of many directions (helper B's way)
def body_points(rig):
    r = np.random.default_rng(1)
    V = []
    for m in rig['meshes']:
        if not m['active'] or 'grabber' in m['mesh'] or 'shadow' in m['mesh'] or not m['mesh'].startswith('player_'):
            continue
        X = np.array(m['M'])
        p = np.array(m['v']).reshape(-1, 3) @ X[:3, :3].T + X[:3, 3]
        T = p[np.array(m['tri']).reshape(-1, 3)]
        k = (np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) * 90000).astype(int) + 1
        i = np.repeat(np.arange(len(T)), k)
        u = r.random((len(i), 2))
        f = u.sum(1) > 1
        u[f] = 1 - u[f]
        V.append(T[i, 0] + (T[i, 1] - T[i, 0]) * u[:, :1] + (T[i, 2] - T[i, 0]) * u[:, 1:])
    return np.concatenate(V)


def bake(parts, scratch=None, rig=None, rays=84, cell=.0062, reach=.30, more=()):
    """Fills q.shaded: how much of the sky each place sees past the other parts, their mirror images, the body and `more` points."""
    P, N, shape, cast = [], [], [], []
    for q in parts:
        h, w = q.size
        m = q.metres()
        r = np.unique(np.linspace(0, h - 1, int(np.clip(h * m[0] / .0066, 24, min(h, 180)))).round().astype(int))
        c = np.unique(np.linspace(0, w - 1, int(np.clip(w * m[1] / .0066, 24, min(w, 320)))).round().astype(int))
        P.append(q.sculpted()[np.ix_(r, c)].reshape(-1, 3))
        N.append(q.normals()[np.ix_(r, c)].reshape(-1, 3))
        shape.append((len(r), len(c)))
        cast.append(np.full(len(P[-1]), q.casts))
    n0 = sum(map(len, P))
    extra = [k * (-1, 1, 1) for k, q in zip(P, parts) if q.twin] + ([body_points(rig)] if rig else []) + [np.asarray(k, float) for k in more]
    A, B = np.concatenate(P), np.concatenate(N)
    X = np.concatenate([A] + extra)
    C = np.concatenate(cast + [np.ones(len(X) - n0, bool)])
    k = np.arange(rays) + .5
    y = 1 - 2 * k / rays
    D = np.stack((np.sqrt(1 - y * y) * np.cos(k * 2.39996), y, np.sqrt(1 - y * y) * np.sin(k * 2.39996)), 1)
    mid = (X.max(0) + X.min(0)) / 2
    n = int(np.linalg.norm(X.max(0) - X.min(0)) / cell) + 6
    two = np.concatenate([np.full(a * b, q.double) for (a, b), q in zip(shape, parts)])
    sky, all_ = np.zeros((n0, 2)), np.zeros((n0, 2))
    for d in D:
        s = unit(np.cross(d, (.3, .9, .2)))
        t = np.cross(d, s)
        Y = X - mid
        u, v, high = ((Y @ s) / cell + n / 2).astype(int), ((Y @ t) / cell + n / 2).astype(int), Y @ d
        H = np.full(n * n, -9.)
        np.maximum.at(H, (u * n + v)[C], high[C])
        H = nd.grey_closing(H.reshape(n, n), 3)
        over = H[u[:n0], v[:n0]] - high[:n0]
        hid = np.where(over > .008, 1 - .85 * np.clip(over / reach, 0, 1), 0)
        w = 1. if d[1] > 0 else .55                                # light comes from above, less from the floor
        e = B @ d
        for i, f in enumerate((e, -e)):
            f = np.clip(f, 0, 1) * w
            sky[:, i] += f * (1 - hid)
            all_[:, i] += f
    a = sky / np.maximum(all_, 1e-6)
    a = np.where(two, a.max(1), a[:, 0])
    o = 0
    for q, m in zip(parts, shape):
        g = nd.gaussian_filter(a[o:o + m[0] * m[1]].reshape(m), .8)
        o += m[0] * m[1]
        q.shaded = np.clip(nd.zoom(g, (q.size[0] / m[0], q.size[1] / m[1]), order=1, mode='nearest', grid_mode=True), 0, 1)
