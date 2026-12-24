"""The brass suit. One mesh per socket; the cloak hangs and the glass runs in the shader (Authoring/FineryShader).

blender -b --factory-startup --python-exit-code 1 -P brass_suit.py -- rig.json words.json [out.bin]
rig.json is a local dump of the player's rest pose, used for fitting and for occlusion. It is not distributed.
Coordinates: metres, x right, y up, z forward, the player's own frame.
The game draws small and grainy: big shapes and broad bevels only. Nothing thinner than 12 mm.
"""
import json, struct, sys, zlib
from math import pi, tau, sin, cos, sqrt, atan2, radians
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
ARGV = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = Path(ARGV[2]) if len(ARGV) > 2 else HERE.parents[1] / 'Mod/Finery/suit.bin'
SOCKETS = ['Stand', 'Head Top', 'Head Bottom', 'Body Top', 'Body Bottom', 'Leg Left', 'Leg Right', 'Arm Left', 'Arm Right']

# finishes: colour (sRGB), metal, smoothness, surface kind, and for metal its rank: what is seen from far off (1 the crown,
# .5 the frame of the glass) and what goes quiet there (0). For the rest: 1 cloth, 0 leather.
PLAIN, ENGRAVED, GLASS, CLOTH, LINING, JEWEL, MOON, WOOD, GLOBE = range(9)
F = {
    'gold':    ('efbc4a', 1.0, .74, PLAIN, 0), 'hours':   ('efbc4a', 1.0, .70, ENGRAVED, .5), 'brass':   ('b9782a', 1.0, .62, PLAIN, 0),
    'crown':   ('f4c65a', 1.0, .74, PLAIN, 1), 'ray':     ('d3dcf0', 1.0, .72, PLAIN, 1), 'frame':   ('efbc4a', 1.0, .74, PLAIN, .5), 'globe':   ('1b2f86', .0, .80, GLOBE, 1),
    'silver':  ('c3cee6', 1.0, .72, PLAIN, 0), 'leather': ('232f6c', .0, .62, PLAIN, 0), 'navy':    ('20358c', .0, .30, PLAIN, 1),
    'glass':   ('ffffff', .0, .90, GLASS, 1), 'cloth':   ('1d3290', .0, .22, CLOTH, 1), 'lining':  ('5a1f6e', .0, .55, LINING, 1),
    'moon':    ('dfe6f5', .0, .40, MOON, 1), 'sapphire': ('2f63ff', .0, .92, JEWEL, 1),
    'wood':    ('74503a', .0, .55, WOOD, 0), 'dark':  ('5c4032', .0, .48, WOOD, 0),
}
STILL, CLOAK = range(2)


Q = 1.             # 1 close by, .4 for the distance


def sg(n, least=6):
    return max(least, int(round(n * Q / 2)) * 2)


parts = []     # dict(socket, fine, blend, V, N, C.., )
state = dict(socket='Body Top', fine=0)


def unit(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-12)


def frame(at, forward, up=(0, 1, 0)):
    """Columns x, y, z(forward) and the place."""
    f = unit(forward)
    r = unit(np.cross(up, f))
    u = np.cross(f, r)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = r, u, f, at
    return m


ROOT = np.eye(4)


def emit(*a, **k):
    if not (Q < 1 and state['fine']):
        emit_(*a, **k)


def emit_(V, faces, finish, M=ROOT, motion=STILL, pivot=(0, 0, 0), axis=(0, 0, 1), ratio=0., uv=None, extra=0., weight=None, fold=None,
         crease=38, hint=None):
    """Quads and triangles to a part. Corner normals average the faces within the crease angle, so bevels stay crisp."""
    V = np.asarray(V, float)
    tris = []
    for f in faces:
        for k in range(1, len(f) - 1):
            tris.append((f[0], f[k], f[k + 1]))
    T = np.array(tris)
    P = V @ M[:3, :3].T + M[:3, 3]
    key = {}
    weld = np.array([key.setdefault(tuple(np.round(p, 5)), len(key)) for p in P])
    n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    area = np.linalg.norm(n, axis=1)
    keep = area > 1e-10
    T, n, area = T[keep], n[keep], area[keep]
    if hint is not None:          # a point (in the part's frame) the surface faces away from
        c = M[:3, :3] @ np.asarray(hint, float) + M[:3, 3]
        flip = np.einsum('ij,ij->i', n, P[T].mean(1) - c) < 0
        T[flip] = T[flip][:, ::-1]
        n[flip] *= -1
    u = n / area[:, None]
    at = {}
    for i, t in enumerate(T):
        for v in t:
            at.setdefault(weld[v], []).append(i)
    lim = cos(radians(crease))
    pv = M[:3, :3] @ np.asarray(pivot, float) + M[:3, 3]
    ax = unit(M[:3, :3] @ np.asarray(axis, float))
    seen, rows, idx = {}, [], []
    for i, t in enumerate(T):
        for v in t:
            near = [j for j in at[weld[v]] if u[j] @ u[i] >= lim]
            m = unit(n[near].sum(0)) if near else u[i]
            k = (v, tuple(np.round(m, 2)))
            if k not in seen:
                seen[k] = len(rows)
                q = uv[v] if uv is not None else (0., 0.)
                w = weight[v] if weight is not None else ratio
                rows.append((*P[v], *m, *pv, *ax, w, q[0], q[1], extra[v] if hasattr(extra, '__len__') else extra, fold[v] if fold is not None else 0.))
            idx.append(seen[k])
    colour, metal, smooth, kind, glow = F[finish]
    blend = False
    parts.append(dict(socket=state['socket'], fine=state['fine'], blend=blend, rows=np.array(rows), idx=np.array(idx),
                      colour=[int(colour[i:i + 2], 16) for i in (0, 2, 4)], metal=metal, smooth=smooth, kind=kind, glow=glow,
                      motion=motion, finish=finish))


def grid(rows, cols, closed=False, off=0):
    out = []
    for i in range(rows - 1):
        for j in range(cols if closed else cols - 1):
            a, b = i * cols + j, i * cols + (j + 1) % cols
            out.append((a + off, b + off, b + cols + off, a + cols + off))
    return out


def lathe(profile, finish, M=ROOT, seg=48, warp=None, a0=0., a1=tau, **k):
    """profile: (radius, height) along +y, listed so that the surface faces outward."""
    seg = sg(seg, 10)
    closed = abs(a1 - a0 - tau) < 1e-6
    n = seg if closed else seg + 1
    V, uv = [], []
    for h, (r, y) in enumerate(profile):
        for j in range(n):
            a = a0 + (a1 - a0) * j / seg
            p = (r * sin(a), y, r * cos(a))
            V.append(warp(*p, a, h) if warp else p)
            uv.append((a, y))
    P = np.array(profile)
    faces = grid(len(profile), n, closed)
    # Orientation: outward for a profile that climbs.
    faces = [f[::1] for f in faces]
    if k.pop('inward', False):
        faces = [f[::-1] for f in faces]
    emit(V, faces, finish, M, uv=uv, **k)


def ball(at, r, finish, M=ROOT, seg=14, squash=(1, 1, 1), half=False, **k):
    if Q < 1 and r < .009:
        return
    seg = sg(seg)
    prof = []
    rings = seg // 2
    lo = 0 if half else -pi / 2
    for i in range(rings + 1):
        a = lo + (pi / 2 - lo) * i / rings
        prof.append((max(cos(a), 1e-6), sin(a)))
    V, uv = [], []
    for c, s in prof:
        for j in range(seg):
            a = tau * j / seg
            V.append((at[0] + r * squash[0] * c * sin(a), at[1] + r * squash[1] * s, at[2] + r * squash[2] * c * cos(a)))
            uv.append((c * sin(a), c * cos(a)))
    emit(V, grid(len(prof), seg, True), finish, M, uv=uv, hint=at if not half else (at[0], at[1] - r * .3, at[2]), crease=60, **k)


def tube(path, radius, finish, M=ROOT, seg=8, flat=1., cap=True, up=(0, 0, 1), **k):
    P = np.array(path, float)
    if Q < 1:
        P = P[np.unique(np.linspace(0, len(P) - 1, max(4, int(len(P) * .45))).round().astype(int))]
        seg = max(4, seg // 2)
    n = len(P)
    V, uv = [], []
    ref = unit(up)
    run = 0
    for i in range(n):
        t = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        s = unit(np.cross(ref, t)) if abs(ref @ t) < .98 else unit(np.cross((1, 0, 0), t))
        b = np.cross(t, s)
        r = radius(i / (n - 1)) if callable(radius) else radius
        run += np.linalg.norm(P[i] - P[max(i - 1, 0)])
        for j in range(seg):
            a = tau * (j + .5) / seg
            V.append(P[i] + s * r * cos(a) + b * r * flat * sin(a))
            uv.append((run, j / seg))
    faces = [f[::-1] for f in grid(n, seg, True)]
    if cap:
        faces += [tuple(range(seg)), tuple(range((n - 1) * seg, n * seg))[::-1]]
    # outward by construction is checked against the axis below
    c = P.mean(0)
    A = np.array(V)
    f0 = faces[0]
    nrm = np.cross(A[f0[1]] - A[f0[0]], A[f0[2]] - A[f0[0]])
    if nrm @ (A[list(f0)].mean(0) - (P[0] + P[1]) / 2) < 0:
        faces = [f[::-1] for f in faces]
    emit(V, faces, finish, M, uv=uv, crease=50 if seg > 5 else 30, **k)


def band(outer, inner, z0, z1, bevel, finish, M=ROOT, closed=True, back=True, **k):
    """A flat ring between two outlines with as many points each, with bevelled edges. z is the thickness."""
    O, I = np.array(outer, float), np.array(inner, float)
    n = len(O)
    d = I - O
    w = np.linalg.norm(d, axis=1)[:, None]
    e = d / np.maximum(w, 1e-9)
    b = np.minimum(bevel, w * .3)
    loops = [(O, z0 + bevel), (O, z1 - bevel), (O + e * b, z1), (I - e * b, z1), (I, z1 - bevel), (I, z0 + bevel), (I - e * b, z0), (O + e * b, z0)]
    if not back:          # lies on something
        loops = [(O, z0), (O, z1 - bevel), (O + e * b, z1), (I - e * b, z1), (I, z0)]
    if Q < 1:
        loops = [(O, z0), (O, z1), (I, z1), (I, z0)]
    V, uv = [], []
    for L, z in loops:
        for p in L:
            V.append((p[0], p[1], z))
            uv.append((p[0], p[1]))
    m = len(loops)
    faces = []
    for i in range(m if back else m - 1):
        for j in range(n if closed else n - 1):
            a, b_, c, d_ = i * n + j, i * n + (j + 1) % n, ((i + 1) % m) * n + (j + 1) % n, ((i + 1) % m) * n + j
            faces.append((a, b_, c, d_))
    A = np.array(V)
    f0 = faces[(1 if Q < 1 else 2) * (n if closed else n - 1)]      # the front face looks along +z
    if np.cross(A[f0[1]] - A[f0[0]], A[f0[2]] - A[f0[0]])[2] < 0:
        faces = [f[::-1] for f in faces]
    emit(V, faces, finish, M, uv=uv, crease=30, **k)


def circle(r, n, c=(0, 0), a0=0., exact=False):
    n = n if exact else sg(n, 8)
    return [(c[0] + r * sin(a0 + tau * i / n), c[1] + r * cos(a0 + tau * i / n)) for i in range(n)]


def blade(path, width, height, finish, M=ROOT, normal=(0, 0, 1), both=True, **k):
    """A faceted leaf along a path: a ridge down the middle and two sharp edges, as on a watch hand."""
    P = np.array(path, float)
    n = len(P)
    V, uv = [], []
    N = unit(normal)
    for i in range(n):
        t = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        nn = unit(N - t * (N @ t))
        s = np.cross(nn, t)
        w = width(i / (n - 1)) if callable(width) else width
        h = height * min(1., .35 + w / .02)
        for o, l in ((-w, 0), (0, h), (w, 0), (0, -h if both else -h * .2)):
            V.append(P[i] + s * o + nn * l)
            uv.append((o, i / (n - 1)))
    faces = grid(n, 4, True) + [(0, 1, 2, 3), tuple(range(4 * n - 4, 4 * n))[::-1]]
    A = np.array(V)
    f = grid(n, 4, True)[((n - 1) // 2) * 4]
    if np.cross(A[f[1]] - A[f[0]], A[f[2]] - A[f[0]]) @ N < 0:
        faces = [x[::-1] for x in faces]
    emit(V, faces, finish, M, uv=uv, crease=20, **k)


def bar(stations, finish, M=ROOT, up=(0, 0, 1), chamfer=.28, **k):
    """A chunky bar with broken edges. stations: (point, half width, half depth)."""
    P = np.array([s[0] for s in stations], float)
    V, n = [], len(P)
    for i, (_, w, d) in enumerate(stations):
        t = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        b = unit(np.asarray(up, float) - t * (np.asarray(up, float) @ t))
        s = np.cross(b, t)
        c = min(w, d) * chamfer
        for x, y in ((w, d - c), (w - c, d), (c - w, d), (-w, d - c), (-w, c - d), (c - w, -d), (w - c, -d), (w, c - d)):
            V.append(P[i] + s * x + b * y)
    faces = grid(n, 8, True) + [tuple(range(8)), tuple(range(8 * n - 8, 8 * n))]
    emit(V, faces, finish, M, hint=tuple(P.mean(0)), crease=20, **k)


def ring(r, y0, y1, thick, finish, M=ROOT, seg=40, bevel=.012, inner=True, **k):
    """A heavy band round the y axis, bevelled on both edges, closed towards the body."""
    prof = [(r, y0), (r + thick - bevel, y0), (r + thick, y0 + bevel), (r + thick, y1 - bevel), (r + thick - bevel, y1), (r, y1)]
    lathe(prof, finish, M, seg=seg, crease=30, **k)


def smooth(a, b, x):
    x = min(1., max(0., (x - a) / (b - a)))
    return x * x * (3 - 2 * x)


# ---- head: a circlet, a dial of thirteen rays standing on it, and the blade that would throw the shadow.
SKULL, SKULL_AT = .253, np.array((0, 1.475, 0))      # the top of the head is half a ball


EYE, LID = np.array((.1215, 1.473, .166)), .117      # the lids turn within this ball


def brow(a):
    """How low the shell comes at an angle from the front: clear of both lids, a point between them, down at the temples."""
    a = abs(a)
    x, z = sin(a), cos(a)
    need = 1.335
    for y in np.linspace(1.36, 1.68, 81):
        r = globe_r(y, pi - a)
        if np.hypot(np.hypot(r * x - EYE[0], r * z - EYE[2]), y - EYE[1]) < LID + .013:
            need = max(need, y)
    peak = 1.560 - .10 * smooth(.16, .0, a)
    return max(need, peak) if a < EYE_AT else need


EYE_AT = atan2(.1215, .166)


def globe_r(y, back):
    """The shell lies 7 mm off the head; at the hinge behind it stands off a little more."""
    r = SKULL + .0075
    lower = r + .004 + .013 * np.exp(-(back / .55) ** 2) * smooth(1.44, 1.37, y)
    return sqrt(max(r * r - (y - 1.475) ** 2, 1e-9)) if y > 1.475 else lower


def globe():
    """The head as a globe of the heavens: enamel, open round the eyes. Measured from a pole at the back, where its star is."""
    n, m = (73, 15) if Q == 1 else (31, 7)
    edge = np.array([brow(a) for a in np.linspace(0, pi, 241)])
    k = np.ones(5) / 5
    soft = np.maximum(np.convolve(np.pad(edge, 2, mode='edge'), k, 'valid'), edge - .012)
    low = lambda a: float(np.interp(abs(a), np.linspace(0, pi, 241), soft))
    # Closer together where the edge climbs.
    f = np.linspace(-1, 1, n)
    az = np.sign(f) * (np.abs(f) ** .82) * pi
    pole = unit((0, .50, -.86))
    ex, ey = np.array((1., 0, 0)), np.cross(pole, (1., 0, 0))
    V, uv = [], []
    top = 1.475 + SKULL + .0075
    for i in range(m):
        for a in az:
            y0 = low(a)
            u = (i / (m - 1))
            # even steps along the curve
            a0 = np.arcsin(min(1, max(-1, (y0 - 1.475) / (SKULL + .0075)))) if y0 > 1.475 else (y0 - 1.475) / SKULL
            g = a0 + (pi / 2 - a0) * u
            y = 1.475 + (SKULL + .0075) * sin(g) if g > 0 else 1.475 + g * SKULL
            y = min(y, top - 1e-7)
            r = globe_r(y, pi - abs(a)) if u < 1 else 1e-6
            q = np.array((r * sin(a), y, r * cos(a)))
            V.append(q)
            d = unit(q - SKULL_AT)
            c = float(np.clip(d @ pole, -1, 1))
            t = np.array((d @ ex, d @ ey))
            uv.append(tuple(np.arccos(c) * t / max(np.linalg.norm(t), 1e-6)))
    emit(V, grid(m, n), 'globe', uv=uv, hint=(0, 1.45, 0), crease=80)
    # A gold edge, which is also the brows.
    P = []
    for a in np.linspace(-pi, pi, 121 if Q == 1 else 49):
        y = low(a)
        r = globe_r(y, pi - abs(a)) + .002
        P.append((r * sin(a), y, r * cos(a)))
    tube(P, .0098, 'crown', seg=6, cap=False, up=(0, 1, 0))


def jaw():
    """Cheek pieces that carry the globe on below the mouth, and one star under an eye. They go with the jaw."""
    state['socket'] = 'Head Bottom'
    for s in (-1, 1):
        for y0, y1, r, fin in ((1.246, 1.318, .2600, 'globe'), (1.310, 1.327, .2635, 'crown'), (1.240, 1.254, .2635, 'crown')):
            a = np.linspace(radians(66), radians(134), 11 if Q == 1 else 6)
            V = [(s * (r + o) * sin(t), y, (r + o) * cos(t)) for y, o in ((y0, -.004), (y0 + .003, .0), (y1 - .003, .0), (y1, -.004)) for t in a]
            uv = [(s * (.95 + .30 * (t - 1.2)), 1.75 + (y - 1.28) * 3) for y in (y0, y0 + .003, y1 - .003, y1) for t in a]
            emit(V, grid(4, len(a)), fin, uv=uv, hint=(0, 1.28, 0), crease=50)
    a = -.52
    o = np.array((sin(a), 0, cos(a)))
    M = frame(np.array((0, 1.290, 0)) + o * .2545, o)
    V = []
    for i in range(8):
        r = .036 if i % 2 == 0 else .0125
        V.append((r * sin(tau * i / 8) * (.8 if i % 4 == 2 else 1), r * cos(tau * i / 8), 0))
    emit(V + [(0, 0, .010)], [(i, (i + 1) % 8, 8) for i in range(8)], 'crown', M, hint=(0, 0, -.1), crease=10)


def head():
    state['socket'] = 'Head Top'
    globe()
    # The circlet is a level cut through that ball, tipped back: over the eyes in front, low behind.
    n = unit((0, .457, -.158))
    d = .012 + float(n @ (np.array((0, 1.475, -SKULL)) - SKULL_AT))
    r = sqrt(SKULL ** 2 - d * d)
    C = SKULL_AT + n * d
    M = np.eye(4)
    M[:3, 1], M[:3, 2] = n, unit(np.array((0, 0, 1)) - n * n[2])
    M[:3, 0] = np.cross(M[:3, 1], M[:3, 2])
    M[:3, 3] = C
    lean = lambda y: -y * d / r
    lathe([(r - .010, -.026), (r + .012, -.028), (r + .020, -.020), (r + .013, -.012), (r + .011 + lean(.012), .012), (r + .018 + lean(.02), .020), (r + .010 + lean(.028), .028), (r - .014, .026)],
          'crown', M, seg=44, crease=30)
    # The dial: an arch from ear to ear, tipped back a little.
    D = frame((0, 1.480, -.030), (0, .13, 1))
    span = radians(84)
    k = 34 if Q == 1 else 14
    arc = lambda q: [(q * sin(a), q * cos(a)) for a in np.linspace(-span, span, k)]
    band(arc(.292), arc(.254), -.022, .022, .009, 'crown', D, closed=False)
    band(arc(.306), arc(.288), -.013, .013, .005, 'ray', D, closed=False)
    for i in range(13):
        a = radians(12.6 * (i - 6))
        long = i % 2 == 0
        L = ((.235, .185, .158, .132)[abs(i - 6) // 2]) if long else .092
        w = .0310 if long else .0215
        o = np.array((sin(a), cos(a), 0))
        P = [o * (.290 + L * t) for t in ((0, .10, .30, 1.) if long else (0, .25, 1.))]
        W = (.60 * w, w * .84, w, .0035) if long else (w * .8, w, .003)
        blade(P, lambda t, W=W: float(np.interp(t, np.linspace(0, 1, len(W)), W)), .020 if long else .014, 'crown' if long else 'ray', D)
    # The dial's blade, over the crown of the head from the brow to the arch.
    V, uv = [], []
    m = 9 if Q == 1 else 5
    a0 = atan2(.155, .200)
    for i in range(m):
        t = i / (m - 1)
        a = a0 + (pi / 2 + .02 - a0) * t
        lo = SKULL_AT + np.array((0, sin(a), cos(a))) * (SKULL - .004)
        hi = SKULL_AT + np.array((0, sin(a), cos(a))) * (SKULL + .012 + .050 * t ** 1.6)
        for x, q in ((-.012, lo), (-.007, hi), (.007, hi), (.012, lo)):
            V.append((x, q[1], q[2]))
    emit(V, grid(m, 4, True) + [(0, 1, 2, 3), tuple(range(4 * m - 4, 4 * m))], 'crown', hint=(0, 1.5, .02), crease=25)
    # A stone at the brow, two where the arch meets the circlet.
    J = frame(C + M[:3, 2] * (r + .014) + n * .010, M[:3, 2] + n * .25)
    gem(J, .036, .050, .026)
    for s in (-1, 1):
        J = frame((s * .281, 1.500, -.034), (s, .05, .25))
        gem(J, .030, .030, .020)
    # A clockmaker's glass on one eye. The lid closes inside it.
    E = frame((.1215, 1.473, .190), (.05, 0, 1))
    k = sg(30)
    band(circle(.139, 30), circle(.119, 30), -.016, .018, .007, 'crown', E)
    gem(frame((.243, 1.408, .196), (.6, -.2, 1)), .017, .017, .012, rim=.008)


def gem(M, w, h, deep, rim=.011, finish='sapphire'):
    """A cut stone in a gold setting. Not for the distance, but for the one at the brow."""
    if Q < 1 and w < .034:
        return
    n = 8
    out = [(w * sin(tau * (i + .5) / n), h * cos(tau * (i + .5) / n)) for i in range(n)]
    grow = lambda q: [(x * (1 + q / w), y * (1 + q / h)) for x, y in out]
    band(grow(rim), out, -.012, .010, .004, 'gold', M)
    V = [(x, y, .004) for x, y in out] + [(x * .55, y * .55, deep) for x, y in out]
    emit(V, grid(2, n, True) + [tuple(range(n, 2 * n))], finish, M, hint=(0, 0, -.1), crease=8, uv=[(x / w, y / h) for x, y in out] + [(x * .55 / w, y * .55 / h) for x, y in out])


# ---- the glass, the frame it hangs in, and what holds the cloak
GLASS_AT, GLASS_R = .915, .305


def torso():
    state['socket'] = 'Body Top'
    lathe([(GLASS_R, .690), (GLASS_R, .80), (GLASS_R, .915), (GLASS_R, 1.03), (GLASS_R, 1.142)], 'glass', seg=44, crease=80)
    # Lower plate: a moulding, a belt with the hours cut into it, a moulding.
    lathe([(.190, .586), (.318, .586), (.336, .594), (.340, .606), (.332, .616), (.326, .619)], 'frame', seg=44, crease=30)
    lathe([(.326, .617), (.337, .621), (.337, .661), (.326, .665)], 'hours', seg=44, crease=30, extra=.641)
    lathe([(.326, .663), (.346, .669), (.354, .679), (.346, .690), (.324, .695), (.300, .697)], 'frame', seg=44, crease=30)
    # Upper plate.
    lathe([(.298, 1.134), (.322, 1.136), (.342, 1.143), (.348, 1.152), (.340, 1.162), (.330, 1.165)], 'frame', seg=44, crease=30)
    lathe([(.330, 1.163), (.337, 1.167), (.337, 1.203), (.330, 1.207)], 'hours', seg=44, crease=30, extra=1.185)
    lathe([(.330, 1.205), (.348, 1.211), (.352, 1.221), (.340, 1.232), (.262, 1.244)], 'frame', seg=44, crease=30)
    # Four turned posts.
    for a in (-52, 52, 122, -122):
        a = radians(a)
        M = np.eye(4)
        M[:3, 3] = (.324 * sin(a), 0, .324 * cos(a))
        lathe([(.013, .688), (.021, .700), (.021, .712), (.012, .722), (.0125, .850), (.015, .885), (.024, .905), (.024, .925), (.015, .945), (.0125, .980), (.012, 1.108), (.021, 1.118), (.021, 1.130), (.013, 1.142)],
              'frame', M, seg=10, crease=50)
    # The clasp: a small full moon in a ring of rays, and two swags to the shoulders.
    M = frame((0, 1.190, .350), (0, .10, 1))
    M[:3, :3] = M[:3, :3] * .90
    band(circle(.086, 26), circle(.058, 26), -.012, .024, .010, 'gold', M)
    for i in range(12):
        a = tau * i / 12
        o = np.array((sin(a), cos(a), 0))
        blade([o * .080 + (0, 0, .004), o * (.128 if i % 3 == 0 else .108) + (0, 0, .002)], lambda t: .015 * (1 - t) + .002, .010, 'gold', M, both=False)
    ball((0, 0, 0), .062, 'moon', M @ frame((0, 0, .006), (0, 1, 0), (0, 0, 1)), 18, (1, .50, 1), half=True)
    for s in (-1, 1):
        a = s * .78
        o = np.array((sin(a), 0, cos(a)))
        gem(frame(np.array((0, 1.196, 0)) + o * .404, o + (0, .22, 0)), .040, .040, .026, rim=.018)
        for sag, r in ((.050, .0085), (.092, .0070)) if Q == 1 else ():
            P = []
            for t in np.linspace(0, 1, 11):
                b = s * (.24 + (.70 - .24) * t)
                y = 1.176 + .020 * t - sag * 4 * t * (1 - t) * .9
                q = .362 + .034 * t + .010 * sin(pi * t)
                P.append((q * sin(b), y, q * cos(b)))
            tube(P, r, 'silver' if sag > .06 else 'gold', seg=6)


# ---- the cloak: heavy cloth in pipe folds. It hangs from the shoulders, falls almost straight and spreads at the floor.
TOP = 1.236


def half(t):
    """How far round it reaches from the middle of the back: over the shoulders above, open below."""
    return radians(94 + 56 * (1 - smooth(0, .36, t)))


def hem_at(p):
    s = sin(abs(p) * pi / 2) ** 2
    return .255 + .095 * smooth(.15, .75, abs(p)) - .055 * smooth(.80, 1, abs(p)) + .012 * sin(p * 9 + 1)


def pipes(p):
    """Round ridges and narrow valleys, none as wide as the next: 1 on a ridge, -1 in a valley."""
    u = p + .040 * sin(6.1 * p + .7) + .018 * sin(14.3 * p + 2.)
    return 2 * abs(cos(u * pi * 4.5 + .35)) ** .85 - 1


def depth(p, t):
    calm = 1 - .88 * (1 - smooth(.33, .50, abs(p))) * (1 - smooth(.74, .97, t))     # the moon lies on the calm of the back
    return calm * (.007 + .052 * t ** 1.15)


def round_(p, t):
    a = p * half(t)
    s = sin(a) ** 2
    shoulder = 1 - (1 - min(1, t / .13)) ** 2
    side = .322 + .100 * shoulder + .075 * t + .125 * t ** 3.2
    back = .322 + .040 * shoulder + .060 * t + .170 * t ** 2.6
    return back + (side - back) * s


def shell(p, t, fold=1.):
    a = p * half(t)
    f, d = pipes(p), depth(p, t) * fold
    r = round_(p, t) + d * (f + .35)
    a += .35 * d / r * sin(p * pi * 9)
    k = max(0., (abs(p) - .84) / .16)          # the front edges turn outwards and show the lining
    r += .075 * k ** 1.6 * smooth(.08, .5, t)
    a -= np.sign(p) * .11 * k * k * smooth(.08, .5, t)
    y = TOP - (TOP - hem_at(p)) * t - .020 * f * fold * t ** 3
    return np.array((r * sin(a), y, -r * cos(a)))


def sheet(cols, rows, off, finish, turn, t0=0., at=shell, reach=None, folds=pipes, wide=1.):
    ph = np.linspace(-1, 1, cols)
    V, uv, w, edge, fo = [], [], [], [], []
    for i in range(rows):
        for p in ph:
            t1p = 1. if reach is None else reach(p)
            t = t0 + (t1p - t0) * (i / (rows - 1)) ** .9
            q = at(p, t)
            o = unit((q[0], 0, q[2]))
            V.append(q + o * off)
            uv.append((p * half(t) * round_(p, t), q[1]))
            w.append(t)
            edge.append(min((t1p - t) * .95, (1 - abs(p)) * half(t) * .46))
            fo.append(folds(p) * min(1., depth(p, t) / .035))
    f = grid(rows, cols)
    A = np.array(V)
    g = f[len(f) // 2]
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0:
        f = [x[::-1] for x in f]
    if turn:
        f = [x[::-1] for x in f]
    emit(V, f, finish, uv=uv, weight=w, extra=edge, fold=fo, crease=88, motion=CLOAK)


def hem(points, r, finish='silver', at=shell, seg=5):
    P = np.array([at(p, t) for p, t in points])
    tube(P, r, finish, seg=seg, up=(0, .2, 1), motion=CLOAK)
    rows = parts[-1]['rows']
    for i in range(len(rows)):
        rows[i, 12] = points[int(np.linalg.norm(P - rows[i, :3], axis=1).argmin())][1]


def cloak():
    state['socket'] = 'Body Top'
    near = Q == 1
    cols, rows = (113, 13) if near else (45, 6)
    sheet(cols, rows, .005, 'cloth', False)
    sheet(cols, rows, -.006, 'lining', True)
    e = np.linspace(0, 1, 9 if near else 5)
    hem([(-1, t) for t in e] + [(p, 1) for p in np.linspace(-1, 1, 113 if near else 60)[1:]] + [(1, t) for t in e[::-1][1:]], .0105)
    # The mantle over the shoulders: gathered at the neck, its edge cut in deep scallops, the middle one longest.
    def gathers(p):
        return cos(p * pi * 11)
    def flap(p, t):
        q = shell(p, t, .20)
        return q + unit((q[0], 0, q[2])) * (.020 + .026 * sin(min(1, t / .22) * pi * .62) + .011 * gathers(p) * min(1, t / .12))
    def reach(p):
        x = p * 3.5
        c = abs(cos(x * pi)) if abs(p) < .99 else 1.
        return .135 + .055 * c ** .7 + .050 * (1 - smooth(0, .30, abs(p)))
    sheet(57 if near else 25, 6 if near else 3, 0, 'cloth', False, at=flap, reach=reach, folds=gathers)
    hem([(p, reach(p)) for p in np.linspace(-1, 1, 71 if near else 36)], .0095, 'gold', at=flap)
    # The collar stands behind the head and rises to points.
    wrap = radians(138)
    def tall(p):
        return .030 + .150 * max(0, cos(p * wrap * .62)) ** 1.2 + .045 * max(0, cos(p * wrap * 3.6)) ** 2 * smooth(1, .5, abs(p))
    def stand_(p, t):
        a = p * wrap
        r = .336 + .120 * t ** 1.5 + .010 * sin(pi * t) + .008 * cos(p * pi * 9) * t
        return np.array((r * sin(a), 1.222 + tall(p) * t, -r * cos(a)))
    n, m = (49, 5) if near else (21, 3)
    for off, fin, turn in ((.006, 'cloth', False), (-.006, 'lining', True)):
        V, uv, ed, fo = [], [], [], []
        for t in np.linspace(0, 1, m):
            for p in np.linspace(-1, 1, n):
                q = stand_(p, t)
                V.append(q + unit((q[0], 0, q[2])) * off)
                uv.append((p * wrap * .4, q[1]))
                ed.append((1 - t) * tall(p))
                fo.append(cos(p * pi * 9) * t * .7)
        f = grid(m, n)
        A = np.array(V)
        g = f[len(f) // 2]
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0) != turn:
            f = [x[::-1] for x in f]
        emit(V, f, fin, uv=uv, extra=ed, fold=fo, crease=80)
    tube([stand_(-1, t) for t in (0, .5)] + [stand_(p, 1) for p in np.linspace(-1, 1, 49 if near else 25)] + [stand_(1, t) for t in (.5, 0)], .0100, 'gold', seg=6, up=(0, .2, 1))


# ---- limbs
def loft(rows, finish, X=0., M=ROOT, seg=22, **k):
    """rows: (height, half width, half depth, forward)."""
    seg = sg(seg)
    V, uv = [], []
    for y, rx, rz, f in rows:
        for j in range(seg):
            a = tau * j / seg
            V.append((X + rx * sin(a), y, f + rz * cos(a)))
            uv.append((a, y))
    emit(V, grid(len(rows), seg, True), finish, M, uv=uv, **k)


def leg(s, name):
    state['socket'] = name
    X = s * .1292
    loft([(0, .082, .138, .032), (.005, .092, .154, .034), (.024, .092, .154, .034), (.030, .084, .146, .033)], 'gold', X)
    loft([(.028, .086, .146, .033), (.060, .088, .142, .030), (.092, .084, .122, .020), (.122, .077, .096, .007), (.160, .075, .083, .001), (.250, .083, .086, 0), (.315, .094, .096, 0)], 'leather', X, crease=70)
    # A toe cap, a strap, and a turned-down top cut to a point in front.
    loft([(.030, .0885, .1500, .0335), (.052, .0900, .1475, .0325), (.060, .086, .140, .031)], 'silver', X, crease=40)
    loft([(.118, .078, .104, .009), (.126, .087, .108, .008), (.144, .087, .101, .005), (.152, .077, .090, .003)], 'gold', X, crease=30)
    n = sg(26)
    V, uv = [], []
    drop = lambda a: .050 + .046 * max(0, cos(a)) ** 5 + .020 * max(0, -cos(a)) ** 3
    for lv in range(4):
        for j in range(n):
            a = tau * j / n
            y = (.334, .330, .330 - drop(a) * .5, .330 - drop(a))[lv]
            r = (.090, .106, .108, .106)[lv]
            V.append((X + r * sin(a), y, r * cos(a)))
            uv.append((a, y))
    emit(V, [f[::-1] for f in grid(4, n, True)], 'cloth', uv=uv, extra=[1.] * len(V), hint=(X, .28, 0), crease=70)
    P = [(X + .108 * sin(a), .330 - drop(a), .108 * cos(a)) for a in np.linspace(0, tau, 27)]
    tube(P, .0085, 'gold', seg=6, cap=False)
    gem(frame((X, .292, .108), (0, .05, 1)), .017, .022, .014, rim=.009)
    # Breeches.
    loft([(.418, .092, .092, 0), (.425, .112, .112, 0), (.500, .126, .126, 0), (.585, .118, .118, 0)], 'navy', X, crease=70)
    loft([(.410, .092, .092, 0), (.414, .110, .110, 0), (.434, .112, .112, 0), (.440, .100, .100, 0)], 'gold', X, crease=30)


def arm(s, name):
    state['socket'] = name
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0))
    d = unit(tip - top)
    M = np.eye(4)
    M[:3, 1] = -d
    M[:3, 2] = (0, 0, 1)
    M[:3, 0] = np.cross(M[:3, 1], M[:3, 2])
    M[:3, 3] = top
    # A sleeve gathered above the elbow, and a flared cuff.
    lathe([(.050, -.285), (.066, -.280), (.080, -.245), (.088, -.180), (.088, -.100), (.082, -.020), (.060, .045)], 'navy', M, seg=20, crease=70)
    lathe([(.050, -.300), (.066, -.300), (.070, -.292), (.070, -.274), (.062, -.268)], 'gold', M, seg=20, crease=30)
    lathe([(.030, -.448), (.064, -.448), (.069, -.440), (.066, -.428), (.055, -.385), (.051, -.350), (.058, -.342), (.058, -.330), (.040, -.324)], 'gold', M, seg=22, crease=30)
    o = np.array((s, 0, 0)) * .8 + np.array((0, 0, .6))
    gem(M @ frame(np.array((0, -.405, 0)) + o * .058, o), .018, .018, .013, rim=.008)


def stand():
    """A turned form to keep it on, and a plate on a post before it. Its own mesh, never worn."""
    state['socket'] = 'Stand'
    U = np.eye(4)
    U[1, 3] = .10            # the feet are on the plinth
    lathe([(.43, 0), (.445, .012), (.445, .055), (.425, .070), (.405, .076), (.395, .096), (.0001, .100)], 'wood', seg=56)
    lathe([(.446, .024), (.452, .032), (.446, .040)], 'gold', seg=56)
    lathe([(.18, .56), (.262, .60), (.276, .74), (.272, .90), (.268, 1.06), (.262, 1.19), (.20, 1.225), (.09, 1.235), (.075, 1.27), (.10, 1.30), (.215, 1.335),
           (.240, 1.38), (.236, 1.48), (.215, 1.575), (.185, 1.63), (.15, 1.668), (.09, 1.700), (.0001, 1.712)], 'dark', U, seg=40)
    lathe([(.030, .02), (.030, .57)], 'brass', U, seg=14)
    for s in (-1, 1):
        T = U.copy()
        T[0, 3] = s * .1292
        lathe([(.030, .03), (.042, .12), (.060, .30), (.085, .45), (.095, .55), (.08, .60)], 'dark', T, seg=18)
    lathe([(.0165, .09), (.0125, .11), (.0125, .52), (.018, .535)], 'brass', frame((0, 0, .485), (0, 0, 1)), seg=14)
    P = frame((0, .56, .490), (0, .62, 1))
    n = [(.150 * sg_(cos(a)) , .062 * sg_(sin(a))) for a in np.linspace(0, tau, 41)[:-1]]
    band(n, [(x * .90, y * .80) for x, y in n], -.006, .008, .002, 'gold', P)
    emit([(x * .91, y * .82, .003) for x, y in n] + [(0, 0, .003)], [(i, (i + 1) % 40, 40) for i in range(40)], 'brass', P, hint=(0, 0, -1))


def sg_(v):
    """A squarer round."""
    return (1 if v > 0 else -1) * abs(v) ** .45


def occlusion(rig):
    """Sky visibility at each vertex, with the player's own body in the way. Moving parts block nothing."""
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    V, T = [], []
    for m in rig['meshes']:
        if not m['mesh'].startswith('player_') or 'grabber' in m['mesh']:
            continue
        X = np.array(m['M'])
        p = np.array(m['v']) @ X[:3, :3].T + X[:3, 3]
        T += [tuple(int(i) + len(V) for i in t) for t in np.array(m['tri']).reshape(-1, 3)]
        V += p.tolist()
    for q in parts:
        if q['blend'] or q['motion'] == CLOAK:
            continue
        T += [tuple(int(i) + len(V) for i in t) for t in q['idx'].reshape(-1, 3)]
        V += q['rows'][:, :3].tolist()
    tree = BVHTree.FromPolygons(V, T)
    rng = np.random.default_rng(13)
    k = np.arange(40) + .5
    y = np.sqrt(1 - k / 40)
    rays = np.stack((np.sqrt(k / 40) * np.cos(k * 2.39996), np.sqrt(k / 40) * np.sin(k * 2.39996), y), 1)
    for q in parts:
        ao = np.ones(len(q['rows']))
        if not q['blend']:
            for i, r in enumerate(q['rows']):
                n = r[3:6]
                t = unit(np.cross(n, (0.31, .9, .22)))
                b = np.cross(n, t)
                D = rays[:, :1] * t + rays[:, 1:2] * b + rays[:, 2:] * n
                o = Vector(r[:3] + n * .0016)
                hit = 0.
                for d in D:
                    h = tree.ray_cast(o, Vector(d), .22)
                    if h[0] is not None:
                        hit += 1 - h[3] / .22 * .8
                ao[i] = 1 - hit / len(D)
        q['ao'] = ao


def write(rig):
    where = {}
    for s in rig['sockets']:
        where.setdefault(s['name'].replace('Cosmetic Parent - ', ''), np.array(s['M']))
    from mathutils import Matrix
    where['Stand'] = np.eye(4)
    blob = bytearray(b'SUIT' + struct.pack('<i', 2))
    words = json.dumps(json.loads(Path(ARGV[1]).read_text()), ensure_ascii=False).encode()
    blob += struct.pack('<i', len(words)) + words
    rest = SOCKETS[1:]
    blob += struct.pack('<i', len(rest))
    for s in rest:
        q = Matrix(where[s][:3, :3].tolist()).to_quaternion()
        blob += struct.pack('<i', len(s)) + s.encode() + struct.pack('<7f', *where[s][:3, 3], q.x, q.y, q.z, q.w)
    groups = [(s, f, b) for s in SOCKETS for b in (0, 1) for f in (0, 1, 2)]
    groups = [g for g in groups if any((p['socket'], p['fine'], int(p['blend'])) == g for p in parts)]
    blob += struct.pack('<i', len(groups))
    total = 0
    for s, f, b in groups:
        mine = [p for p in parts if (p['socket'], p['fine'], int(p['blend'])) == (s, f, b)]
        inv = np.linalg.inv(where[s])
        R = inv[:3, :3]
        P, N, C, U0, U1, U2, U3, I = [], [], [], [], [], [], [], []
        n = 0
        for p in mine:
            r = p['rows']
            P.append(r[:, :3] @ R.T + inv[:3, 3])
            N.append(r[:, 3:6] @ R.T)
            C.append(np.column_stack((np.tile(p['colour'], (len(r), 1)), np.clip(p['ao'], 0, 1) * 255)))
            U0.append(np.tile((p['metal'], p['smooth'], p['kind'], p['glow']), (len(r), 1)))
            U1.append(np.column_stack((r[:, 6:9] @ R.T + inv[:3, 3], np.full(len(r), p['motion']))))
            U2.append(np.column_stack((r[:, 9:12] @ R.T, r[:, 12])))
            U3.append(r[:, 13:17])
            I.append(p['idx'] + n)
            n += len(r)
        P, N, C, U0, U1, U2, U3, I = map(np.concatenate, (P, N, C, U0, U1, U2, U3, I))
        assert n < 65536, (s, n)
        assert np.isfinite(P).all() and np.isfinite(N).all()
        name = s.encode()
        blob += struct.pack('<i', len(name)) + name + struct.pack('<iiii', f, b, n, len(I))
        blob += P.astype('<f4').tobytes() + N.astype('<f4').tobytes() + C.round().astype('u1').tobytes()
        for u in (U0, U1, U2, U3):
            blob += u.astype('<f4').tobytes()
        blob += I.astype('<u2').tobytes()
        total += len(I) // 3
        print(f'{s:12} fine {f} blend {b}: {n} vertices, {len(I) // 3} triangles')
    OUT.parent.mkdir(parents=True, exist_ok=True)
    c = zlib.compressobj(9, zlib.DEFLATED, -15)
    OUT.write_bytes(c.compress(bytes(blob)) + c.flush())
    print('moon rests at', [round(float(v), 4) for v in shell(0, (TOP - .715) / (TOP - hem_at(0)))], 't', round((TOP - .715) / (TOP - hem_at(0)), 4), 'crown top', round(max(float(p['rows'][:, 1].max()) for p in parts if p['socket'] == 'Head Top'), 3))
    print('total', total, 'triangles', OUT.stat().st_size, 'bytes')

def everything():
    head(); jaw(); torso(); cloak()
    leg(-1, 'Leg Left'); leg(1, 'Leg Right')
    arm(-1, 'Arm Left'); arm(1, 'Arm Right')


if __name__ == '__main__':
    rig = json.loads(Path(ARGV[0]).read_text())
    everything()
    occlusion(rig)
    close = parts
    parts = []
    stand()
    occlusion(dict(meshes=[]))
    close += parts
    parts, Q = [], .45
    everything()
    for q in parts:
        q['fine'] = 2         # the whole suit for the distance
    occlusion(rig)
    parts = close + parts
    write(rig)
    from collections import Counter
    c = Counter()
    for q in close:
        c[q['socket'], q['finish'], q['motion']] += len(q['idx']) // 3
    print(c.most_common(9))
