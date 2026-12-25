"""Four more suits of the same family (brass_suit.py has the tools). Surfaces: Authoring/FineryKinShader.

blender -b --factory-startup --python-exit-code 1 -P estate_suits.py -- rig.json words.json out-dir [1,2,3]
words.json: {"1": {...}, "2": {...}, "3": {...}}. Neither file is distributed.
"""
import json, sys
from math import pi, tau, sin, cos, sqrt, atan2, radians, exp
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import brass_suit as b
from brass_suit import unit, frame, lathe, ball, tube, band, circle, blade, loft, smooth, grid, gem, sg

ARGV = sys.argv[sys.argv.index('--') + 1:]
PLAIN, SCROLL, VELVET, FUR, WOOD, SNOW, LEAF, PETAL, ICE, LIGHT, NIGHT, FIR, FROST = range(13)
DOME, WATER, RIBBON, WING = 20, 21, 22, 23
FILM, COAL = 13, 14
STILL, CLOAK, SPIN, HOVER, FLAP, STREAM, DRIP = range(7)
b.F.update({
    'brass': ('dfa040', 1., .70, PLAIN, 0), 'gold': ('f0bb48', 1., .74, PLAIN, 0), 'bronze': ('a8682a', 1., .6, PLAIN, 0),
    'silver': ('c3cee6', 1., .74, PLAIN, 0), 'scroll': ('dfa040', 1., .70, SCROLL, 0),
    # the globe
    'velvet': ('a3142a', 0., .25, VELVET, 1), 'wine': ('5c0d1f', 0., .3, PLAIN, 1), 'fur': ('f2efe6', 0., .1, FUR, 1), 'walnut': ('a5673a', 0., .6, WOOD, 0),
    'boot': ('70412a', 0., .6, PLAIN, 0), 'snow': ('e8f1ff', 0., .3, SNOW, 1), 'fir': ('1f5a3c', 0., .2, FIR, 1), 'dome': ('ffffff', 0., .9, DOME, 1),
    # the summer
    'leaf1': ('357a33', 0., .4, LEAF, 1), 'leaf2': ('4b8c30', 0., .4, LEAF, 1), 'leaf3': ('86ad38', 0., .4, LEAF, 1), 'leaf4': ('268270', 0., .4, LEAF, 1),
    'moss': ('5c9c40', 0., .2, VELVET, 1), 'bark': ('77593a', 0., .3, PLAIN, 1), 'poppy': ('e02a1c', 0., .3, PETAL, 1), 'corn': ('2f55e8', 0., .3, PETAL, 1), 'daisy': ('fbf7ea', 0., .3, PETAL, 1),
    'lily': ('f7b6cc', 0., .3, PETAL, 1), 'lavender': ('8d62d8', 0., .3, PETAL, 1), 'tansy': ('ffc61e', 0., .3, PETAL, 1), 'wheat': ('e6b551', 0., .3, PETAL, 1), 'seed': ('1c1420', 0., .4, PLAIN, 1),
    'sun': ('ffb928', 0., .5, LIGHT, 1), 'ice': ('a8e0ff', 0., .9, ICE, 0), 'drop': ('a8e0ff', 0., .9, ICE, 0), 'water': ('2fc7c0', 0., .9, WATER, 1), 'wing': ('8fe8ff', 0., .9, WING, 1), 'fly': ('1fa7a0', 1., .8, PLAIN, 0),
    # the lights
    'night': ('17246e', 0., .3, NIGHT, 1), 'plum': ('2a1a66', 0., .45, VELVET, 1), 'dusk': ('1d2a72', 0., .35, VELVET, 1), 'star': ('fff0c0', 0., .5, LIGHT, 1), 'thread': ('a9b9e2', 1., .7, PLAIN, 0), 'crystal': ('a9d4ff', 0., .95, ICE, 1),
    # the film
    'coal': ('17161c', 0., .35, COAL, 1), 'silk': ('121117', 0., .6, COAL, 1), 'satin': ('a9a9b2', 0., .55, PLAIN, 1), 'white': ('f1efe8', 0., .3, PLAIN, 1), 'grey': ('5f6168', 0., .45, PLAIN, 0),
    'reel': ('c9ccd4', 1., .74, PLAIN, 0), 'frames': ('ffffff', 0., .3, FILM, 1), 'celluloid': ('1b1a20', 0., .7, COAL, 0), 'rose': ('e0142a', 0., .3, PETAL, 1), 'greyleaf': ('8e9096', 0., .4, LEAF, 1),
    'ribbon': ('35ffb0', 0., .9, RIBBON, 1), 'frost': ('9fcdf2', 0., .8, FROST, 1), 'navyboot': ('28357c', 0., .6, PLAIN, 0),
})
SEE_THROUGH = {'dome', 'water', 'wing', 'ribbon'}
near = lambda: b.Q == 1

# ---- anything made between bind() and bind(None) goes along with one point of the cloth
_emit, _bound = b.emit_, [None]


def emit_(V, faces, finish, *a, **k):
    if _bound[0] is not None and k.get('motion', STILL) == STILL:
        k.update(motion=_bound[0][0], ratio=_bound[0][1])
        if len(_bound[0]) > 2:
            k.update(pivot=_bound[0][2], axis=_bound[0][3])
    n = len(b.parts)
    M = k.get('M', a[0] if a else b.ROOT)
    if k.get('motion', STILL) != STILL and _bound[0] is not None and len(_bound[0]) > 2:
        I = np.linalg.inv(M)              # the hinge is given in the figure's own frame
        k.update(pivot=tuple(I[:3, :3] @ np.asarray(_bound[0][2], float) + I[:3, 3]), axis=tuple(I[:3, :3] @ np.asarray(_bound[0][3], float)))
    _emit(V, faces, finish, *a, **k)
    if finish in SEE_THROUGH:
        b.parts[-1]['blend'] = True


b.emit_ = emit_
emit = b.emit


def bind(*v):
    _bound[0] = v if v[0] is not None else None


def noise(*x):
    return sin(x[0] * 12.9 + 1.7 * (x[1] if len(x) > 1 else 0)) * .5 + sin(x[0] * 31.7 + 2.3 + (x[1] if len(x) > 1 else 0) * 4.1) * .3 + sin(x[0] * 67.3 + .7) * .2


# ---- cloth that hangs from the shoulders: p from edge to edge round the back, t from the neck down
class Cloth:
    TOP = 1.225

    def __init__(s, half, radius, low, folds, deep, turn=.0):
        s.half, s.radius, s.low, s.folds, s.deep, s.turn = half, radius, low, folds, deep, turn

    def fold(s, p):
        u = p + .035 * sin(6.1 * p + .7) + .016 * sin(14.3 * p + 2.)
        return 2 * abs(cos(u * pi * s.folds / 2 + .35)) ** .85 - 1

    def __call__(s, p, t, k=1.):
        a = p * s.half(t)
        d = s.deep(p, t) * k
        f = s.fold(p)
        r = s.radius(a, t) + d * (f + .35)
        e = max(0., (abs(p) - .86) / .14)
        r += s.turn * e ** 1.6 * smooth(.06, .5, t)
        y = s.TOP - (s.TOP - s.low(p)) * t
        return np.array((r * sin(a), y, -r * cos(a)))

    def normal(s, p, t):
        e = .004
        n = unit(np.cross(s(min(p + e, 1), t) - s(max(p - e, -1), t), s(p, min(t + e, 1)) - s(p, max(t - e, 0))))
        q = s(p, t)
        return n if n @ (q[0], 0, q[2]) > 0 else -n

    def metres(s, p, t):
        """Metres along the cloth for one of p, and for one of t."""
        q = s(p, t)
        return s.half(t) * np.hypot(q[0], q[2]), s.TOP - s.low(p)

    def sheet(s, cols, rows, finish, off=0., t0=0., t1=1., inside=False, edge=True, wave=None):
        V, uv, w, ed, fo = [], [], [], [], []
        P = np.linspace(-1, 1, cols)
        for i in range(rows):
            for p in P:
                end = t1 if wave is None else t1 + wave(p)
                t = t0 + (end - t0) * (i / (rows - 1)) ** .9
                q = s(p, min(t, 1.))
                if t > 1:
                    q[1] -= (t - 1) * (s.TOP - s.low(p))
                V.append(q + unit((q[0], 0, q[2])) * off)
                mx, my = s.metres(p, min(t, 1))
                uv.append((p * mx, q[1]))
                w.append(min(t, 1.2))
                ed.append(min((end - t) * my, (1 - abs(p)) * mx) if edge else 1.)
                fo.append(s.fold(p) * min(1., s.deep(p, min(t, 1)) / .03))
        f = grid(rows, cols)
        A = np.array(V)
        g = f[len(f) // 2]
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0) != inside:
            f = [x[::-1] for x in f]
        emit(V, f, finish, uv=uv, weight=w, extra=ed, fold=fo, crease=88, motion=CLOAK)

    def thread(s, path, w, finish, off=.004, high=.7):
        """A raised line lying on it."""
        if len(path) < 2:
            return
        P = [s(p, t) for p, t in path]
        N = [s.normal(p, t) for p, t in path]
        V, W, uv = [], [], []
        m = len(P)
        for i in range(m):
            d = unit(P[min(i + 1, m - 1)] - P[max(i - 1, 0)])
            side = unit(np.cross(N[i], d))
            k = w(i / (m - 1)) if callable(w) else w
            V += [P[i] - side * k + N[i] * off, P[i] + N[i] * (off + k * high), P[i] + side * k + N[i] * off]
            W += [path[i][1]] * 3
            uv += [(-1, i / m), (0, i / m), (1, i / m)]
        emit(V, grid(m, 3), finish, uv=uv, weight=W, crease=20, motion=CLOAK, hint=(0, .9, 0))

    def star(s, p, t, r, finish, points=4, off=.008, turn=0.):
        q, n = s(p, t), s.normal(p, t)
        up = unit(np.array((0, 1, 0)) - n * n[1])
        side = np.cross(up, n)
        V = [q + n * (off + r * .22)]
        for i in range(points * 2):
            a = tau * i / (points * 2) + turn
            k = r * (1. if i % 4 == 0 or points != 4 else .72) if i % 2 == 0 else r * .24
            V.append(q + (up * cos(a) + side * sin(a)) * k + n * off)
        emit(V, [(0, 1 + i, 1 + (i + 1) % (2 * points)) for i in range(2 * points)], finish, crease=5, motion=CLOAK, ratio=t, hint=(0, q[1], 0))

    def tubes(s, path, r, finish, seg=8, rough=0., off=0.):
        """Fur or a cord along it."""
        P = np.array([s(p, t) + s.normal(p, t) * off for p, t in path])
        T = [t for _, t in path]
        if not near():
            i = np.unique(np.linspace(0, len(P) - 1, max(4, int(len(P) * .5))).round().astype(int))
            P, T, seg = P[i], [T[j] for j in i], max(5, seg // 2)
        pelt(P, r, finish, seg, rough, T)


def pelt(P, r, finish, seg=8, rough=0., T=None, closed=False, M=b.ROOT):
    P = np.array(P, float)
    n = len(P)
    V, W, uv = [], [], []
    run = 0.
    for i in range(n):
        d = unit(P[(i + 1) % n if closed else min(i + 1, n - 1)] - P[(i - 1) % n if closed else max(i - 1, 0)])
        s = unit(np.cross((0, 0, 1) if abs(d[2]) < .8 else (0, 1, 0), d))
        c = np.cross(d, s)
        run += np.linalg.norm(P[i] - P[i - 1]) if i else 0
        for j in range(seg):
            a = tau * j / seg
            k = r * (1 + rough * noise(i * .37 + j * 1.9, j))
            V.append(P[i] + (s * cos(a) + c * sin(a)) * k)
            W.append(T[i] if T is not None else 0.)
            uv.append((run, a * r))
    f = grid(n, seg, True)
    if closed:
        f += [((n - 1) * seg + j, (n - 1) * seg + (j + 1) % seg, (j + 1) % seg, j) for j in range(seg)]
    else:
        f += [tuple(range(seg)), tuple(range((n - 1) * seg, n * seg))]
    A = np.array(V)
    g = f[0]
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]]) @ (A[list(g)].mean(0) - (P[0] + P[1]) / 2) < 0:
        f = [x[::-1] for x in f]
    kw = dict(weight=W, motion=CLOAK) if T is not None else {}
    emit(V, f, finish, M, uv=uv, crease=80, **kw)


def spiral(c, r, turns, way=1, start=0., n=None):
    n = n or int(10 * turns) + 4
    return [(c[0] + r * (1 - .86 * k) * cos(start + way * turns * tau * k), c[1] + r * (1 - .86 * k) * sin(start + way * turns * tau * k)) for k in np.linspace(0, 1, n)]


# ---- leaves and flowers
def leafed(cloth, p, t, long, wide, finish, lift=.02, lean=0., curl=.03, off=.012):
    """A leaf lying on the cloth from (p, t) downwards."""
    n, m = (7, 5) if near() else (4, 3)
    V, W, uv = [], [], []
    mp, mt = cloth.metres(p, t)
    for i in range(n):
        u = i / (n - 1)
        w = wide * (sin(pi * min(1., u * .92 + .10)) ** .8) * (1 - .25 * u) if i < n - 1 else .002
        for j in range(m):
            v = 2 * j / (m - 1) - 1
            pp = min(1., max(-1., p + (lean * u * long + v * w) / mp))
            tt = t + u * long / mt
            q, nn = cloth(pp, min(1., tt)), cloth.normal(pp, min(1., tt))
            if tt > 1:
                q[1] -= (tt - 1) * mt
            V.append(q + nn * (off + lift * sin(pi * min(1, u * .8)) + curl * u ** 3 - .35 * w * v * v + .10 * w * (1 - abs(v)) * (j == m // 2)))
            W.append(min(1.1, tt))
            uv.append((v, u))
    emit(V, grid(n, m), finish, uv=uv, weight=W, extra=.5 + .5 * noise(p * 9, t * 7), crease=60, motion=CLOAK, hint=(0, cloth(p, t)[1], 0))


def petal(M, long, wide, cup, finish, blunt=.6, n=5, m=5, tip=None, dark=0.):
    """In its frame: it grows along y, looks along z."""
    if not near():
        n, m = 3, 3
    V, uv = [], []
    for i in range(n):
        u = i / (n - 1)
        w = wide * (sin(pi * (.12 + .88 * u) * .5) if blunt > .5 else sin(pi * min(1, .1 + .9 * u)) ** .75)
        if blunt > .5:
            w *= 1 - .45 * max(0, u - .7) / .3
        w = max(w, .002)
        for j in range(m):
            v = 2 * j / (m - 1) - 1
            y = long * u * (1 - (.10 if blunt > .5 else 0) * v * v * u)
            if tip:
                y += tip * (abs(v) > .5 or v == 0) * (i == n - 1)
            V.append((v * w, y, cup * long * u ** 2 + .28 * w * v * v + .02 * long * sin(v * 9) * u * (blunt > .5)))
            uv.append((v, u))
    emit(V, grid(n, m), finish, M, uv=uv, extra=dark, crease=70)


def ring_of(M, count, long, wide, cup, finish, open_=1., start=0., **k):
    """Petals round z. open_: 0 closed, 1 flat."""
    for i in range(count):
        a = start + tau * i / count
        o = np.array((sin(a), cos(a), 0.))
        up = o * sin(open_ * pi / 2) + np.array((0, 0, 1.)) * cos(open_ * pi / 2)
        F = np.eye(4)
        F[:3, 1] = up
        F[:3, 2] = unit(np.array((0, 0, 1.)) * sin(open_ * pi / 2) - o * cos(open_ * pi / 2))
        F[:3, 0] = np.cross(F[:3, 1], F[:3, 2])
        F[:3, 3] = o * long * .10 + np.array((0, 0, .001 * (i % 2)))
        petal(M @ F, long, wide, cup, finish, **k)


def poppy(M, r):
    ring_of(M, 3, r, r * .72, .32, 'poppy', .86, dark=1.)
    ring_of(M @ shift(0, 0, .010), 3, r * .84, r * .64, .40, 'poppy', .72, pi / 3, dark=1.)
    ball((0, 0, r * .20), r * .20, 'seed', M, 8)
    if near():
        for i in range(8):
            a = tau * i / 8
            ball((r * .30 * sin(a), r * .30 * cos(a), r * .26), r * .06, 'tansy', M, 6)


def cornflower(M, r):
    k = 9 if near() else 6
    ring_of(M, k, r, r * .30, .12, 'corn', .84, tip=r * .16)
    ring_of(M @ shift(0, 0, r * .10), k - 2, r * .66, r * .22, .2, 'corn', .55, .3, tip=r * .10)
    ball((0, 0, r * .22), r * .20, 'lavender', M, 8)


def daisy(M, r):
    ring_of(M, 11 if near() else 6, r, r * (.20 if near() else .34), .06, 'daisy', .92)
    ball((0, 0, r * .04), r * .34, 'tansy', M, 10, (1, 1, .6))


def shift(x, y, z):
    M = np.eye(4)
    M[:3, 3] = (x, y, z)
    return M


def wheat(root, way, long, bend=(0, -.02, 0)):
    root, way = np.array(root, float), unit(way)
    P = [root + way * long * t + np.array(bend) * t * t for t in np.linspace(0, 1, 6)]
    tube(P, .0050, 'wheat', seg=5)
    side = unit(np.cross(way, (0, 1, .3)))
    up = np.cross(side, way)
    for i in range(7 if near() else 4):
        t = .42 + .58 * i / (6 if near() else 3)
        c = root + way * long * t + np.array(bend) * t * t
        for j in range(3 if i < (6 if near() else 3) else 1):
            a = tau * j / 3 + i
            o = side * cos(a) + up * sin(a)
            tipdir = unit(way * 1.2 + o * (.6 if i < 6 else 0))
            blade([c, c + tipdir * .018, c + tipdir * .040], lambda q: (.006, .0125, .003)[int(round(q * 2))], .008, 'wheat', normal=o)


def sprig(root, way, long, finish, size=.013, count=9):
    root, way = np.array(root, float), unit(way)
    tube([root, root + way * long * .9], .004, 'leaf1', seg=4)
    side = unit(np.cross(way, (0, .2, 1)))
    up = np.cross(side, way)
    k = count if near() else count // 2
    for i in range(k):
        t = .35 + .65 * i / (k - 1)
        a = i * 2.4
        o = (side * cos(a) + up * sin(a)) * size * .9 * (1.25 - t * .7)
        ball(tuple(root + way * long * t + o), size * (1.2 - .5 * t), finish, seg=6)


def bough(M, long, wide, finish, cup=.10):
    petal(M, long, wide, cup, finish, blunt=0, n=6, m=5)


# ---- the head is dressed too: a shell from behind the eyes over the crown, its edge the brows
def cap(finish, edge, thick=.0098, fat=0., seam=True, bare=0.):
    n, m = (73, 13) if near() else (31, 7)
    A = np.linspace(0, pi, 241)
    E = np.array([b.brow(a) for a in A])
    if bare:                              # nothing of it on the forehead: a hat comes down there
        E = np.maximum(E, bare * (1 - np.clip((A - .85) / .35, 0, 1)))
    soft = np.maximum(np.convolve(np.pad(E, 2, mode='edge'), np.ones(5) / 5, 'valid'), E - .012)
    low = lambda a: float(np.interp(abs(a), A, soft))
    f = np.linspace(-1, 1, n)
    az = np.sign(f) * (np.abs(f) ** .82) * pi
    R = b.SKULL + .0075
    V, uv = [], []
    for i in range(m):
        for a in az:
            y0, u = low(a), i / (m - 1)
            a0 = np.arcsin(min(1, max(-1, (y0 - 1.475) / R))) if y0 > 1.475 else (y0 - 1.475) / b.SKULL
            g = a0 + (pi / 2 - a0) * u
            y = min(1.475 + R * sin(g) if g > 0 else 1.475 + g * b.SKULL, 1.475 + R - 1e-7)
            r = b.globe_r(y, pi - abs(a)) if u < 1 else 1e-6
            h = fat * sin(pi / 2 * min(1, u * 3.5)) * (1 + .35 * noise(a * .6, g))
            q = np.array((r * sin(a), y, r * cos(a)))
            V.append(q + unit(q - b.SKULL_AT) * h)
            uv.append((a * .25, 1.6 + g * .25))
    emit(V, grid(m, n), finish, uv=uv, hint=(0, 1.45, 0), crease=80, extra=1.)
    P = []
    for a in np.linspace(-pi, pi, 121 if near() else 49):
        y = low(a)
        r = b.globe_r(y, pi - abs(a)) + .002
        P.append((r * sin(a), y, r * cos(a)))
    if edge == 'snow':
        pelt(P[:-1], .017, 'snow', 7, .30, closed=True)
    elif edge:
        tube(P, thick, edge, seg=6, cap=False, up=(0, 1, 0))
    return low


# ---- limbs, all three
def arm(s, name, sleeve, cuff, hand, puff=.0, trim=None, bracelet='gold'):
    b.state['socket'] = name
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0))
    d = unit(tip - top)
    M = np.eye(4)
    M[:3, 1], M[:3, 2] = -d, (0, 0, 1)
    M[:3, 0] = np.cross(M[:3, 1], M[:3, 2])
    M[:3, 3] = top
    lathe([(.050, -.352), (.086 + puff, -.345), (.094 + puff, -.30), (.092 + puff * .6, -.20), (.090, -.10), (.086, -.02), (.064, .05)], sleeve, M, seg=22, crease=70, extra=1.)
    if cuff == 'fur':
        pelt([(.092 * sin(a), -.352, .092 * cos(a)) for a in np.linspace(0, tau, 19)[:-1]], .036, 'fur', 8, .22, closed=True, M=M)
    elif cuff:
        lathe([(.050, -.372), (.090 + puff, -.372), (.100 + puff, -.362), (.100 + puff, -.338), (.088 + puff, -.328)], cuff, M, seg=22, crease=30)
    lathe([(.030, -.532), (.052, -.528), (.066, -.505), (.068, -.46), (.060, -.40), (.060, -.35)], hand, M, seg=18, crease=70, extra=1.)
    lathe([(.050, -.446), (.074, -.446), (.079, -.438), (.079, -.418), (.074, -.410), (.050, -.410)], bracelet, M, seg=20, crease=30)
    return M


def leg(s, name, boot, cloth, sole='brass', top=.30, trim='gold', fur=False):
    b.state['socket'] = name
    X = s * .1292
    loft([(0, .082, .138, .032), (.005, .092, .154, .034), (.024, .092, .154, .034), (.030, .084, .146, .033)], sole, X)
    loft([(.028, .086, .146, .033), (.060, .090, .142, .030), (.092, .086, .122, .020), (.122, .079, .096, .007), (.160, .077, .085, .001), (.250, .086, .090, 0), (top + .01, .098, .100, 0)], boot, X, crease=70, extra=1.)
    loft([(.126, .078, .104, .009), (.132, .088, .109, .008), (.152, .088, .102, .005), (.158, .078, .091, .003)], trim, X, crease=30)
    if fur:
        pelt([(X + .100 * sin(a), top, .100 * cos(a)) for a in np.linspace(0, tau, 19)[:-1]], .036, 'fur', 8, .22, closed=True)
    else:
        loft([(top - .022, .096, .098, 0), (top - .016, .108, .110, 0), (top + .012, .110, .112, 0), (top + .018, .098, .100, 0)], trim, X, crease=30)
    loft([(top, .094, .094, 0), (top + .05, .114, .114, 0), (.50, .124, .124, 0), (.585, .118, .118, 0)], cloth, X, crease=70, extra=1.)
    return X


# ==== 1. The town in the glass, worn.
RED = Cloth(lambda t: radians(154 - 12 * smooth(0, 1, t)),
            lambda a, t: .322 + .030 * smooth(0, .18, t) + .020 * t + .085 * t ** 2.2 + .012 * sin(a) ** 2 * t,
            lambda p: .455 - .030 * smooth(.5, 1, 1 - abs(p)), 9, lambda p, t: .004 + .024 * t ** 1.3)
GLOBE, GLOBE_R = np.array((0., 1.545, 0.)), .440


def globe():
    b.state['socket'] = 'Head Top'
    cap('snow', 'snow', fat=.016)
    b.state['socket'] = 'Body Top'
    # A walnut stand in brass bands, and the engraved ring the glass sits in.
    lathe([(.292, .655), (.300, .70), (.302, .90), (.300, 1.10), (.292, 1.20)], 'walnut', seg=48, crease=70)
    lathe([(.20, .572), (.318, .572), (.338, .582), (.342, .598), (.334, .612), (.326, .618), (.330, .626), (.330, .664), (.322, .674), (.300, .678)], 'brass', seg=48, crease=30)
    for i in range(14):
        a = tau * (i + .5) / 14
        ball((.331 * sin(a), .645, .331 * cos(a)), .012, 'gold', seg=6)
    lathe([(.285, 1.178), (.36, 1.186), (.392, 1.196), (.402, 1.208), (.394, 1.220), (.386, 1.224)], 'brass', seg=56, crease=30)
    lathe([(.386, 1.222), (.396, 1.230), (.396, 1.290), (.386, 1.298)], 'scroll', seg=56, crease=30, extra=1.26)
    lathe([(.386, 1.296), (.402, 1.302), (.408, 1.314), (.402, 1.326), (.386, 1.332), (.366, 1.328), (.360, 1.310)], 'brass', seg=56, crease=30)
    # The rosette on the ring.
    R = frame((0, 1.260, .398), (0, 0, 1))
    for i in range(8):
        a = tau * i / 8
        o = np.array((sin(a), cos(a), 0))
        blade([o * .008, o * .030, o * .052], lambda q: (.006, .013, .002)[int(round(q * 2))], .010, 'gold', R, both=False)
    ball((0, 0, .004), .015, 'gold', R, 8)
    # The small globe on the chest: a cage of brass before a dark hollow.
    C = frame((0, .945, .296), (0, 0, 1))
    band(circle(.118, 30), circle(.094, 30), -.010, .020, .007, 'gold', C)
    ball((0, 0, 0), .094, 'wine', C, 18, (1, 1, .45), half=False)
    for w in (0, .45, .82):
        for s in ((-1, 1) if w else (1,)):
            P = [(s * w * .092 * cos(a), .092 * sin(a), .052 * cos(a) * sqrt(max(0, 1 - w * w)) + .006) for a in np.linspace(-pi / 2, pi / 2, 11)]
            tube(P, .0062, 'gold', C, seg=5)
    for h in (-.045, 0, .045):
        k = sqrt(.092 ** 2 - h * h)
        tube([(k * sin(a), h, .052 * cos(a) * k / .092 + .006) for a in np.linspace(-pi / 2, pi / 2, 11)], .0062, 'gold', C, seg=5)
    # Snow on the collar, and the firs in it. Low in front: the eyes look over them.
    n = 40 if near() else 20
    V, uv = [], []
    Rr = [.250, .285, .325, .362, .372]
    for i, r in enumerate(Rr):
        for j in range(n):
            a = tau * j / n
            h = 1.322 + (.030 + .012 * sin(a * 5 + 1) + .008 * sin(a * 9)) * sin(pi * min(1, i / 3.4)) * (1 - .45 * max(0, cos(a)) ** 2)
            V.append((r * sin(a), h, r * cos(a)))
            uv.append((r * sin(a), r * cos(a)))
    emit(V, grid(len(Rr), n, True), 'snow', uv=uv, hint=(0, 0, 0), crease=80)
    for deg, h, r in ((62, .205, .325), (-60, .185, .325), (84, .130, .345), (-86, .155, .335), (33, .078, .345), (-31, .066, .350), (112, .190, .320), (-114, .215, .315), (141, .120, .335), (-143, .105, .340), (166, .165, .325), (-169, .085, .340)):
        fir(np.array((r * sin(radians(deg)), 1.330, r * cos(radians(deg)))), h)
    # The glass.
    lo = -sqrt(GLOBE_R ** 2 - .372 ** 2) / GLOBE_R
    prof = [(GLOBE_R * cos(e), GLOBE[1] + GLOBE_R * sin(e)) for e in np.linspace(np.arcsin(lo), pi / 2 - .0004, 15 if near() else 9)]
    lathe(prof, 'dome', seg=44 if near() else 26, crease=88)
    # The coat.
    c, r = (97, 12) if near() else (41, 6)
    RED.sheet(c, r, 'velvet', .005)
    RED.sheet(c if near() else 21, 5, 'wine', -.006, inside=True)
    e = np.linspace(.02, 1, 17)
    RED.tubes([(-1, t) for t in e] + [(p, 1.) for p in np.linspace(-1, 1, 75)[1:]] + [(1, t) for t in e[::-1][1:]], .037, 'fur', 9, .20, .006)
    pelt([(.352 * sin(a), 1.166 + .010 * sin(a * 3), .352 * cos(a)) for a in np.linspace(radians(34), radians(326), 49)], .036, 'fur', 9, .20)
    if near():
        b.state['fine'] = 1
        for s in (-1, 1):
            scrolls(RED, s * .845, .80, -s, 1.)
            scrolls(RED, s * .40, .83, -s, .9)
            scrolls(RED, s * .40, .83, s, .9)
            RED.thread([(s * (.925 - .01 * sin(t * 30)), t) for t in np.linspace(.12, .58, 18)], .0065, 'gold')
        RED.thread([(p, .895) for p in np.linspace(-.93, .93, 90)], .0060, 'gold')
        b.state['fine'] = 0
    # The key. It turns.
    K = np.array((0, .925, -.352))
    lathe([(.082, 0), (.082, .012), (.066, .024), (.040, .030), (.032, .050)], 'brass', frame(K, (0, -1, 0), (0, 0, -1)) @ turn_y(), seg=20, crease=30)
    bind(SPIN, .35, tuple(K), (0, 0, -1))
    tube([K, K + (0, 0, -.105)], .026, 'gold', seg=10)
    B = frame(K + (0, 0, -.125), (0, 0, -1))
    for s in (-1, 1):
        out = [(s * .128 + .112 * sin(a), .096 * cos(a)) for a in np.linspace(0, tau, 25 if near() else 13)[:-1]]
        inn = [(s * .128 + .056 * sin(a), .043 * cos(a)) for a in np.linspace(0, tau, 25 if near() else 13)[:-1]]
        band(out, inn, -.027, .027, .013, 'gold', B)
    b.bar([((-.05, 0, 0), .030, .023), ((.05, 0, 0), .030, .023)], 'gold', B)
    b.bar([((0, .070, 0), .022, .024), ((0, 0, 0), .042, .033), ((0, -.085, 0), .028, .028), ((0, -.125, 0), .042, .026)], 'gold', B, up=(0, 0, 1))
    ball((0, .082, 0), .028, 'gold', B, 10)
    bind(None)
    for s, side in ((-1, 'Left'), (1, 'Right')):
        M = arm(s, 'Arm ' + side, 'velvet', 'fur', 'boot', .006)
        leg(s, 'Leg ' + side, 'boot', 'wine', fur=True, trim='gold')


def turn_y():
    """y to z: lathes climb along y."""
    M = np.eye(4)
    M[:3, :3] = ((1, 0, 0), (0, 0, -1), (0, 1, 0))
    return M


def fir(at, h):
    tiers = 4 if h > .1 else 3
    seg = 9 if near() else 6
    ball(tuple(at + (0, .004, 0)), h * .34, 'snow', seg=8, squash=(1, .30, 1))
    for i in range(tiers):
        lo, hi = h * (.10 + .80 * i / tiers), h * (.10 + .80 * i / tiers + .42 * (1 - .12 * i))
        r = h * .36 * (1 - .80 * i / tiers) + .006
        V = [at + (r * (1 + .16 * (j % 2)) * sin(tau * j / seg + i), lo - .012 * (j % 2), r * (1 + .16 * (j % 2)) * cos(tau * j / seg + i)) for j in range(seg)] + [at + (0, min(hi, h), 0)]
        emit(V, [(j, (j + 1) % seg, seg) for j in range(seg)], 'fir', hint=tuple(at + (0, lo, 0)), crease=50, uv=[(j, 0.) for j in range(seg)] + [(0., 1.)])
        S = [at + (r * .62 * sin(tau * j / seg + i + .3), lo + (hi - lo) * .42 + .003, r * .62 * cos(tau * j / seg + i + .3)) for j in range(seg)] + [at + (0, min(hi, h) + .006, 0)]
        emit(S, [(j, (j + 1) % seg, seg) for j in range(seg)], 'snow', hint=tuple(at + (0, lo, 0)), crease=60)


def scrolls(cloth, p, t, way, size):
    """Two curls and a leaf, about 16 cm."""
    mp, mt = cloth.metres(p, t)
    put = lambda q: [(min(.97, max(-.97, p + x * way * size / mp)), min(.985, max(.02, t - y * size / mt))) for x, y in q]
    w = lambda k: .0085 * (1 - .45 * k)
    a = [(0.0 + .02 * k, -.045 + .085 * k) for k in np.linspace(0, 1, 5)]
    cloth.thread(put(a + spiral((.052, .040), .032, 1.35, -1, pi)[1:]), w, 'gold')
    cloth.thread(put([(-.005, -.040), (.03, -.030), (.07, -.028)] + spiral((.080, -.004), .026, 1.2, 1, -pi / 2)[1:]), w, 'gold')
    cloth.thread(put([(.015, .030), (.012, .075)] + spiral((.034, .100), .022, 1.1, -1, pi)[1:]), w, 'gold')
    cloth.star(*put([(.125, .030)])[0], .017, 'gold')


# ==== 2. The summer that lies under the ice.
def _side(a, t):
    s = sin(a) ** 2
    shoulder = 1 - (1 - min(1, t / .13)) ** 2
    side = .322 + .092 * shoulder + .070 * t + .115 * t ** 3.
    back = .322 + .036 * shoulder + .055 * t + .160 * t ** 2.6
    return back + (side - back) * s


GREEN = Cloth(lambda t: radians(113 + 39 * (1 - smooth(0, .40, t))), _side,
              lambda p: .275 + .085 * sin(abs(p) * pi / 2) ** 2, 7, lambda p, t: (1 - .75 * smooth(.62, .25, abs(p)) * smooth(.95, .6, t)) * (.004 + .046 * t ** 1.2), .03)


def crown_frame(tilt=.12, up=.128):
    """A level cut through the top of the head, tipped back."""
    n = unit((0, 1, -tilt))
    r = sqrt(b.SKULL ** 2 - up * up)
    M = np.eye(4)
    M[:3, 1] = n
    M[:3, 2] = unit(np.array((0, 0, 1.)) - n * n[2])
    M[:3, 0] = np.cross(M[:3, 1], M[:3, 2])
    M[:3, 3] = b.SKULL_AT + n * up
    return M, r


def about(M, a, r, h, out=1., up=0.):
    """A frame on the ring at angle a: z looks outwards and up a little."""
    o = M[:3, 2] * cos(a) + M[:3, 0] * sin(a)
    return frame(M[:3, 3] + o * r + M[:3, 1] * h, o * out + M[:3, 1] * up)


def summer():
    b.state['socket'] = 'Head Top'
    low = cap('moss', 'leaf1', .008)
    # Small leaves along its edge: the brows, and down before the ears.
    for i in range(44 if near() else 22):
        a = -pi + tau * (i + .5) / (44 if near() else 22)
        y = low(a)
        q = b.globe_r(y, pi - abs(a)) + .004
        o = np.array((sin(a), 0, cos(a)))
        s = 1 if a > 0 else -1
        way = np.array((cos(a) * s * .75, .62 if abs(a) < 2 else -.75, -sin(a) * s * .75))
        petal(frame((q * sin(a), y, q * cos(a)), o, way), .072, .022, .12, ('leaf1', 'leaf2', 'leaf3')[i % 3], blunt=0, n=5, m=3)
    M, r = crown_frame(.30, .110)
    for k in range(3):
        pts = [(M[:3, 3] + (M[:3, 2] * cos(a) + M[:3, 0] * sin(a)) * (r + .014 + .012 * cos(a * 7 + k * 2.1)) + M[:3, 1] * .014 * sin(a * 7 + k * 2.1)) for a in np.linspace(0, tau, 57)]
        tube(pts, .011, 'bark' if k else 'leaf1', seg=5, cap=False)
    # Leaves all the way round, outwards and down, then the flowers.
    n = 34 if near() else 18
    for i in range(n):
        a = tau * i / n + .1 * noise(i)
        F = about(M, a, r + .012, .004 + .012 * (i % 3), 1., .35)
        s = (-1, 1)[i % 2]
        T = np.eye(4)
        g = s * (1.15 + .35 * noise(i * 1.3)) + (pi if i % 5 == 0 and cos(a) < .3 else 0)
        T[:3, :3] = ((cos(g), -sin(g), 0), (sin(g), cos(g), 0), (0, 0, 1))
        front = max(0, cos(a))
        bough(F @ T, (.105 + .018 * noise(i * .7)) * (1 - .15 * front), .034, ('leaf1', 'leaf2', 'leaf3', 'leaf2')[i % 4], .35)
    P = lambda deg, q, h=0., u=.45: about(M, radians(deg), r + q, h, 1., u)
    poppy(P(-37, .040, .030, .5), .088)
    poppy(P(68, .038, .012, .35), .080)
    cornflower(P(-3, .036, .034, .5), .072)
    daisy(P(26, .040, .026, .45), .056)
    daisy(P(-72, .040, .010), .054)
    cornflower(P(-101, .034, .016), .060)
    daisy(P(97, .034, .024), .050)
    # The back has its own.
    poppy(P(150, .036, .018), .078)
    cornflower(P(180, .038, .022), .070)
    poppy(P(-143, .036, .018), .084)
    daisy(P(-168, .040, .012), .046)
    daisy(P(125, .036, .010), .052)
    C = M[:3, 3]
    at = lambda deg, q, h: C + (M[:3, 2] * cos(radians(deg)) + M[:3, 0] * sin(radians(deg))) * (r + q) + M[:3, 1] * h
    way = lambda deg, u: (M[:3, 2] * cos(radians(deg)) + M[:3, 0] * sin(radians(deg))) + M[:3, 1] * u
    for deg, u, l in ((-62, 1.5, .19), (-54, 2.6, .20), (62, 1.1, .20), (74, .8, .18), (-128, 1.3, .19), (134, 1.5, .19)):
        wheat(at(deg, .01, .02), way(deg, u), l)
    for deg, u, l in ((-84, 1.0, .15), (-92, .5, .14), (-20, 3., .11), (112, 1.1, .15), (165, 2.2, .12)):
        sprig(at(deg, .01, .02), way(deg, u), l, 'lavender')
    for deg, u, l in ((42, 2.2, .12), (50, 1.4, .12), (84, 1.6, .12), (-112, 1.8, .12), (-155, 2.4, .11)):
        sprig(at(deg, .01, .02), way(deg, u), l, 'tansy', .015, 6)

    b.state['socket'] = 'Body Top'
    # The tunic: moss, and long leaves folded over it like scales.
    lathe([(.270, .575), (.300, .60), (.302, .85), (.300, 1.10), (.290, 1.21), (.262, 1.235)], 'moss', seg=36, crease=70, extra=1.)
    TUNIC = Cloth(lambda t: radians(180), lambda a, t: .306 + .012 * t, lambda p: .60, 2, lambda p, t: 0.)
    for row, (t, long, wide, off) in enumerate(((.40, .20, .070, .006), (.20, .20, .072, .012), (.03, .19, .070, .018))):
        for i in range(-3, 4):
            a = (i + .5 * (row % 2)) * .37
            if abs(a) < 1.25:
                p = 1 - abs(a) / pi
                leafed(TUNIC, (1 if a > 0 else -1) * p if a else 1., t, long, wide, ('leaf1', 'leaf2', 'leaf3', 'leaf2')[(i + row) % 4], .014, 0, .02, off)
    b_motion_still()
    lathe([(.30, .744), (.318, .746), (.326, .756), (.326, .782), (.318, .792), (.30, .794)], 'gold', seg=40, crease=30)
    B = frame((0, .769, .318), (0, 0, 1))
    daisy(B @ shift(0, 0, .012), .050)
    for g in (1.2, -1.2, 1.9, -1.9):
        petal(B @ turn_z(g), .105, .036, .10, 'leaf3', blunt=0)
    lathe([(.30, .588), (.312, .590), (.314, .604), (.30, .610)], 'leaf3', seg=36, crease=30, extra=.5)
    # The cloak: dark cloth, five rows of leaves, and water where they end.
    GREEN.sheet(81 if near() else 33, 9 if near() else 5, 'moss', .000, 0, .66, edge=False)
    GREEN.sheet(41 if near() else 21, 5, 'moss', -.007, 0, .66, inside=True, edge=False)
    GREEN.sheet(97 if near() else 41, 9 if near() else 5, 'water', .004, .50, 1., wave=lambda p: .030 * sin(p * 21) + .018 * sin(p * 43 + 1))
    rng = np.random.default_rng(4)
    for row, (t, n, long, wide) in enumerate(((.50, 11, .235, .082), (.385, 11, .235, .085), (.27, 10, .235, .086), (.155, 10, .225, .084), (.045, 10, .20, .080))):
        for i in range(n):
            p = -1 + (2 * i + 1 + (.5 if row % 2 else -.0)) / n
            if p > 1.02:
                continue
            p = min(.965, max(-.965, p + .02 * rng.normal()))
            f = ('leaf4', 'leaf1', 'leaf2', 'leaf2', 'leaf3')[row] if rng.random() < .55 else ('leaf1', 'leaf2', 'leaf3', 'leaf4')[int(rng.integers(4))]
            leafed(GREEN, p, t + .012 * rng.normal(), long * (1 + .08 * rng.normal()), wide, f, .022, .12 * rng.normal(), .035, .008 + .006 * row)
    if near():
        for p, t, r_, kind in ((-.70, .40, .044, daisy), (.74, .28, .046, daisy), (.52, .55, .040, daisy), (-.46, .60, .040, daisy)):
            on(GREEN, p, t, .050, lambda F: kind(F, r_))
        for p, t, f, g in ((-.80, .24, 'poppy', .6), (.84, .50, 'poppy', -.5), (-.55, .47, 'corn', 1.), (.62, .16, 'poppy', .3), (.36, .66, 'lavender', -.8), (-.88, .55, 'corn', .2)):
            on(GREEN, p, t, .046, lambda F: petal(F @ turn_z(g), .062, .034, .35, f))
    # The lily on its pads.
    p0, t0 = 0., .335
    for g, l in ((2.2, .20), (-2.2, .20), (pi, .21), (1.25, .19), (-1.25, .19)):
        on(GREEN, p0, t0, .034, lambda F: petal(F @ turn_z(g), l, .085, .02, 'leaf1' if abs(g) < 2 else 'leaf2', n=6))
    def lily(F):
        ring_of(F, 10, .200, .054, .26, 'lily', .92, .17, blunt=0, dark=-1.)
        ring_of(F @ shift(0, 0, .012), 9, .170, .050, .30, 'lily', .68, 0, blunt=0, dark=-1.)
        ring_of(F @ shift(0, 0, .018), 7, .125, .042, .30, 'lily', .40, .3, blunt=0, dark=-1.)
        ball((0, 0, .030), .036, 'sun', F, 10, (1, 1, .7))
        for i in range(9 if near() else 5):
            a = tau * i / (9 if near() else 5)
            tube([(.02 * sin(a), .02 * cos(a), .03), (.040 * sin(a), .040 * cos(a), .078)], .0062, 'sun', F, seg=5)
    on(GREEN, p0, t0, .055, lily)
    # Ice on the shoulders, melting.
    k = 57 if near() else 27
    def melt(p):
        return .118 + .050 * abs(sin(p * 11.3)) ** 3 + .035 * abs(sin(p * 6.1 + 1)) ** 2
    V, uv, W, ed = [], [], [], []
    ph = np.linspace(-1, 1, k)
    for i in range(5):
        for p in ph:
            t = melt(p) * i / 4
            q = GREEN(p, t, .2)
            o = unit((q[0], 0, q[2]))
            V.append(q + o * (.034 + .030 * sin(pi * min(1, i / 4 + .12)) + .010 * sin(p * 23 + i)) + np.array((0, .012 + .006 * sin(p * 17), 0)))
            uv.append((p * .9, q[1]))
            W.append(t)
            ed.append(1 - i / 4)
    emit(V, grid(5, k), 'ice', uv=uv, weight=W, extra=ed, crease=75, motion=CLOAK, hint=(0, .9, 0))
    for i in range(17 if near() else 9):
        p = -.96 + 1.92 * i / (16 if near() else 8) + .02 * noise(i)
        l = .050 + .055 * abs(noise(i * 2.3)) + .035 * (abs(p) > .3)
        q = GREEN(p, melt(p), .2)
        o = unit((q[0], 0, q[2]))
        q = q + o * .036 + (0, .012, 0)
        bind(CLOAK, melt(p))
        tube([q + (0, .012, 0), q - (0, l * .45, 0), q - (0, l, 0)], lambda u: .0190 * (1 - u) ** .8 + .0026, 'ice', seg=6)
        bind(None)
        if near() and i % 3 == 1:
            bind(DRIP, i * .37, tuple(q - (0, l, 0)), (0, 1, 0))
            ball(tuple(q - (0, l + .008, 0)), .0115, 'drop', seg=6, squash=(1, 1.5, 1))
            bind(None)
    # The sun that closes it.
    S = frame((0, 1.150, .368), (0, .12, 1))
    ball((0, 0, 0), .058, 'sun', S, 18, (1, 1, .55), half=False)
    band(circle(.074, 28), circle(.056, 28), -.012, .018, .007, 'gold', S)
    for i in range(16):
        a = tau * i / 16
        o, c = np.array((sin(a), cos(a), 0)), np.array((cos(a), -sin(a), 0))
        l = .066 if i % 2 == 0 else .040
        w = .010 if i % 2 == 0 else 0
        blade([o * .070, o * (.070 + l * .5) + c * w, o * (.070 + l) - c * w * .4], lambda q: (.013, .010, .002)[int(round(q * 2))], .009, 'gold', S, both=False)
    # Two dragonflies.
    for s in (-1, 1):
        home = np.array((s * .515, 1.330, .100))
        D = frame(home, (-s * .50, .85, .75), (0, 1, 0)) @ np.diag((1.35, 1.35, 1.35, 1.))
        bind(HOVER, s * 1., tuple(home), (0, 1, 0))
        tube([(0, 0, .050), (0, .004, .020), (0, 0, -.03), (0, -.006, -.08), (0, -.004, -.13)], lambda u: .0145 - .0085 * u if u > .2 else .0165, 'fly', D, seg=7)
        ball((0, .004, .058), .019, 'fly', D, 8)
        for e in (-1, 1):
            ball((e * .013, .010, .066), .010, 'sun', D, 6)
        bind(None)
        for e in (-1, 1):
            for z, l, g in ((.022, .155, .22), (-.012, .135, -.32)):
                bind(FLAP, s * (1. if z > 0 else 2.) , tuple((D @ (0, .012, z, 1))[:3]), tuple(D[:3, 2] * e))
                n = 5
                V, uv = [], []
                for i in range(n):
                    u = i / (n - 1)
                    w = .031 * (sin(pi * min(1, .12 + u * .80)) ** .6)
                    for j in (-1, 1):
                        V.append((e * (.008 + l * u), .012, z + g * l * u + j * w))
                        uv.append((j, u))
                emit(V, grid(n, 2), 'wing', D, uv=uv, crease=80)
                bind(None)
    for s, side in ((-1, 'Left'), (1, 'Right')):
        M = arm(s, 'Arm ' + side, 'moss', None, 'bark', .0)
        for i in range(6 if near() else 4):
            a = tau * i / (6 if near() else 4)
            for y, l in ((-.155, .19), (.03, .19)):
                F = M @ frame((.086 * sin(a + y * 9), y, .086 * cos(a + y * 9)), (sin(a + y * 9), 0, cos(a + y * 9)), (0, -1, 0))
                petal(F, l, .062, .02, ('leaf1', 'leaf2', 'leaf3')[i % 3], blunt=0, n=5)
        X = leg(s, 'Leg ' + side, 'bark', 'moss', 'gold')
        for i in range(7 if near() else 5):
            a = tau * i / (7 if near() else 5)
            petal(frame((X + .104 * sin(a), .335, .104 * cos(a)), (sin(a), .25, cos(a)), (0, -1, 0)), .13, .052, .10, ('leaf2', 'leaf1', 'leaf3')[i % 3], blunt=0, n=5)


def b_motion_still():
    """The tunic's leaves are made with the cloak's tools but stay with the body."""
    for q in b.parts:
        if q['socket'] == 'Body Top' and q['motion'] == CLOAK:
            q['motion'] = STILL


def turn_z(a):
    M = np.eye(4)
    M[:3, :3] = ((cos(a), -sin(a), 0), (sin(a), cos(a), 0), (0, 0, 1))
    return M


def on(cloth, p, t, off, make):
    q, n = cloth(p, t), cloth.normal(p, t)
    bind(CLOAK, t)
    make(frame(q + n * off, n))
    bind(None)


# ==== 3. The road of lights.
BLUE = Cloth(lambda t: radians(157 - 14 * smooth(0, 1, t)),
             lambda a, t: .322 + .026 * smooth(0, .15, t) + .030 * t + .110 * t ** 2.2 + .016 * sin(a) ** 2 * t,
             lambda p: .345 + .050 * smooth(.45, 1, abs(p)), 9, lambda p, t: (1 - .80 * smooth(.50, .22, abs(p)) * smooth(1., .72, t)) * (.003 + .034 * t ** 1.3), .02)
DEER = dict(nose=(.66, .50), brow=(.50, .64), throat=(.42, .42), withers=(.14, .34), chest=(.32, .08), back=(-.16, .22), rump=(-.44, .28), tail=(-.58, .38), hip=(-.42, .02), belly=(-.04, .01),
            k1=(.54, .02), h1=(.80, -.10), k2=(.44, -.18), h2=(.62, -.36), k3=(-.66, -.16), h3=(-.90, -.38), k4=(-.50, -.26), h4=(-.66, -.54),
            a1=(.36, .86), a2=(.26, 1.10), a3=(.50, 1.02), b1=(.58, .86), b2=(.62, 1.10), b3=(.76, .98), a4=(.20, .88))
LINES = ('brow a1 a2', 'a1 a3', 'a1 a4', 'brow b1 b2', 'b1 b3')


def crystal(at, way, r, h, finish='crystal', sides=6, turn=0.):
    M = frame(at, way) @ turn_z(turn)
    o = [(sin(tau * i / sides), cos(tau * i / sides)) for i in range(sides)]
    V = [(x * r * .82, y * r * .82, -.01) for x, y in o] + [(x * r, y * r, h * .55) for x, y in o] + [(x * r * .92, y * r * .92, h * .68) for x, y in o] + [(.10 * r, .05 * r, h)]
    f = grid(3, sides, True) + [(2 * sides + i, 2 * sides + (i + 1) % sides, 3 * sides) for i in range(sides)]
    emit(V, f, finish, M, hint=(0, 0, h * .4), crease=8, uv=[(i / sides, z) for z in (0., .55, .68) for i in range(sides)] + [(0, 1.)])


def spark(M, r, finish='star', deep=.3):
    V = [(0, 0, r * deep), (0, 0, -r * deep)]
    for i in range(8):
        a = tau * i / 8
        k = r if i % 2 == 0 else r * .26
        V.append((k * sin(a), k * cos(a), 0))
    emit(V, [(0, 2 + i, 2 + (i + 1) % 8) for i in range(8)] + [(1, 2 + (i + 1) % 8, 2 + i) for i in range(8)], finish, M, hint=(0, 0, 0), crease=5)


def lights():
    b.state['socket'] = 'Head Top'
    cap('night', 'silver', .0105)
    # A drop of ice between the brows.
    crystal((0, 1.585, .236), (0, -.55, .62), .020, .058)
    M, r = crown_frame(.16, .128)
    n = M[:3, 1]
    lathe([(r - .012, -.018), (r + .012, -.022), (r + .024, -.012), (r + .020, .014), (r + .012, .026), (r - .012, .026)], 'silver', M, seg=44, crease=30)
    tall = ((0, .265, .044), (27, .150, .034), (-27, .150, .034), (54, .215, .038), (-54, .215, .038), (82, .125, .032), (-82, .125, .032), (110, .170, .035), (-110, .170, .035), (138, .115, .032), (-138, .115, .032), (180, .195, .038), (160, .10, .026), (-160, .10, .026))
    top = {}
    for deg, h, w in tall:
        F = about(M, radians(deg), r + .010, .016)
        way = unit(n + F[:3, 2] * .24)
        crystal(F[:3, 3], way, w, h, turn=.3)
        top[deg] = F[:3, 3] + way * h
        band(circle(w + .010, 12), circle(w - .006, 12), .000, .020, .005, 'silver', frame(F[:3, 3], way))
    for a, c, sag in ((0, 54, .02), (0, -54, .02), (54, 110, .03), (-54, -110, .03), (110, 180, .02), (-110, 180, .02)):
        A, B = top[a] - n * .03, top[c] - n * .02
        out = lambda q: unit(np.array((q[0], 0, q[2]))) if np.hypot(q[0], q[2]) > .05 else np.zeros(3)
        L = [A + (B - A) * t + out(A + (B - A) * t) * .035 * sin(pi * t) - n * sag * sin(pi * t) for t in np.linspace(0, 1, 9)]
        tube(L, .0048, 'gold', seg=4)
        for t in ((.33, .66) if near() else (.5,)):
            q = A + (B - A) * t + out(A + (B - A) * t) * .040 * sin(pi * t) - n * sag * sin(pi * t)
            spark(frame(q, out(q) + (0, .1, 0)), .027 if t < .5 else .021)
    spark(frame(top[0] + n * .030, (0, .1, 1)), .034)

    b.state['socket'] = 'Body Top'
    # Under the coat: a dark tunic with a silver belt.
    lathe([(.270, .575), (.298, .60), (.302, .85), (.300, 1.10), (.290, 1.21), (.262, 1.235)], 'plum', seg=36, crease=70, extra=1.)
    lathe([(.30, .684), (.314, .686), (.320, .696), (.320, .726), (.314, .736), (.30, .738)], 'silver', seg=40, crease=30)
    for y in (.80, .90, 1.0):
        spark(frame((0, y, .306), (0, 0, 1)), .036, 'thread', .25)
    c, m = (105, 13) if near() else (45, 6)
    BLUE.sheet(c, m, 'night', .005)
    BLUE.sheet(c if near() else 25, 6, 'plum', -.006, inside=True)
    e = np.linspace(.02, 1, 13)
    BLUE.tubes([(-1, t) for t in e] + [(p, 1.) for p in np.linspace(-1, 1, 97)[1:]] + [(1, t) for t in e[::-1][1:]], .0125, 'silver', 6)
    # The deer on the back.
    size, p0, t0 = .315, -.0, .60
    mp, mt = BLUE.metres(0, t0)
    at = lambda q: (p0 - q[0] * size / mp, t0 - (q[1] - .22) * size / mt)
    for line in LINES:
        N = line.split()
        for u, v in zip(N, N[1:]):
            A, B = np.array(DEER[u]), np.array(DEER[v])
            BLUE.thread([at(A + (B - A) * k) for k in np.linspace(.0, 1., 4)], .0088, 'star', .006, .5)
    for k in ('nose', 'brow', 'withers', 'rump', 'chest', 'hip', 'k1', 'h1', 'h2', 'k3', 'h3', 'h4', 'a1', 'a2', 'a3', 'b1', 'b2', 'b3'):
        q = DEER[k]
        big = k in ('brow', 'rump', 'chest', 'h1', 'h3', 'a2', 'b2')
        BLUE.star(*at(q), .036 if big else .022, 'star', off=.012)
    for p, t, r_ in ((-.40, .30, .026), (.42, .26, .030), (.50, .62, .022), (-.52, .70, .026), (.30, .90 - .06, .018), (-.33, .47, .017), (.60, .42, .018), (-.62, .40, .020)):
        BLUE.star(p, t, r_, 'thread')
    # Constellations in front.
    for s in (-1, 1):
        Z = [(.70, .22), (.80, .32), (.90, .29), (.84, .44), (.74, .52), (.88, .60)]
        for i, j in ((0, 1), (1, 2), (1, 3), (3, 4), (3, 5)):
            BLUE.thread([(s * (Z[i][0] + (Z[j][0] - Z[i][0]) * k), Z[i][1] + (Z[j][1] - Z[i][1]) * k) for k in (0, .5, 1)], .0060, 'star', .006, .5)
        for i, q in enumerate(Z):
            BLUE.star(s * q[0], q[1], (.034, .024, .028, .032, .022, .030)[i], 'star', off=.011)
    # Mountains in silver along the hem.
    ridge = lambda p: .925 - .055 * abs(((p * 6.5 + .5) % 1) * 2 - 1) - .025 * abs(((p * 15) % 1) * 2 - 1)
    BLUE.thread([(p, ridge(p)) for p in np.linspace(-.955, .955, 157 if near() else 53)], .0066, 'thread', .005)
    BLUE.thread([(p, .952) for p in np.linspace(-.965, .965, 97 if near() else 41)], .0056, 'thread', .005)
    if near():
        b.state['fine'] = 1
        for s in (-1, 1):
            for t, w in ((.80, -1), (.80, 1)):
                scroll2(BLUE, s * .83, t, w)
        b.state['fine'] = 0
    # The collar, open in front.
    wrap = radians(142)
    tallc = lambda p: .070 + .085 * max(0, cos(p * 2.1)) ** 1.5 + .085 * smooth(.55, 1, abs(p))
    def col(p, t):
        a = p * wrap
        r_ = .334 + .058 * t ** 1.4 + .045 * smooth(.6, 1, abs(p)) * t
        return np.array((r_ * sin(a), 1.205 + tallc(p) * t, -r_ * cos(a)))
    k, l = (41, 5) if near() else (19, 3)
    for off, fin, inside in ((.006, 'night', False), (-.006, 'plum', True)):
        V, uv, ed = [], [], []
        for t in np.linspace(0, 1, l):
            for p in np.linspace(-1, 1, k):
                q = col(p, t)
                V.append(q + unit((q[0], 0, q[2])) * off)
                uv.append((p * wrap * .4, 2 + q[1]))
                ed.append(1.)
        f = grid(l, k)
        A = np.array(V)
        g = f[len(f) // 2]
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0) != inside:
            f = [x[::-1] for x in f]
        emit(V, f, fin, uv=uv, extra=ed, crease=80)
    tube([col(-1, t) for t in (0, .5)] + [col(p, 1) for p in np.linspace(-1, 1, k)] + [col(1, t) for t in (.5, 0)], .0125, 'silver', seg=6, up=(0, .2, 1))
    # The star that closes it.
    S = frame((0, 1.140, .365), (0, .08, 1))
    spark(S, .098, 'star', .22)
    spark(S @ turn_z(pi / 4) @ shift(0, 0, -.004), .066, 'gold', .22)
    ball((0, 0, .012), .024, 'crystal', S, 10)
    # Antlers of silver.
    for s in (-1, 1):
        root = np.array((s * .335, 1.205, .02))
        main = [root, root + (s * .085, .030, .03), root + (s * .165, .090, .035), root + (s * .205, .180, .015), root + (s * .200, .275, -.02)]
        bez = [np.array([np.interp(t, np.linspace(0, 1, 5), [q[i] for q in main]) for i in range(3)]) for t in np.linspace(0, 1, 13)]
        for _ in range(2):
            bez = [bez[0]] + [(bez[i - 1] + 2 * bez[i] + bez[i + 1]) / 4 for i in range(1, 12)] + [bez[12]]
        tube(bez, lambda u: .0265 - .017 * u, 'silver', seg=8)
        for i, d, l in ((4, (s * .55, .70, .55), .115), (7, (s * .95, .45, .10), .115), (9, (-s * .35, .85, .30), .100), (6, (-s * .1, .5, 1.), .075)):
            q = np.array(bez[i], float)
            d = unit(d)
            tube([q, q + d * l * .55 + (0, .006, 0), q + d * l + (0, .022, 0)], lambda u: .0165 * (1 - u) + .0045, 'silver', seg=6)
        ball(tuple(root), .050, 'silver', seg=12, squash=(1, .8, 1))
        gem(frame(root + (s * .010, .018, .046), (s * .3, .3, 1)), .020, .020, .014, rim=.009, finish='crystal')
    # A sash of light across the back, and the two that fly.
    V, uv, W = [], [], []
    for sw in (-1, 1):
        V, uv, W = [], [], []
        N_ = 25 if near() else 13
        for i in range(N_):
            u = i / (N_ - 1)
            for j in range(4):
                v = j / 3
                p = sw * (.62 - 1.24 * u)
                t = .015 + .19 * sin(pi * u) ** .9 * (.62 + .1 * sw) + (.115 + .03 * sin(u * 7)) * v
                q = BLUE(p, t, .4)
                V.append(q + unit((q[0], 0, q[2])) * (.040 + .012 * sw + .012 * sin(u * 11 + v * 3)))
                uv.append((2 * v - 1, u))
                W.append(t)
        emit(V, grid(N_, 4), 'ribbon', uv=uv, weight=W, extra=.35, crease=85, motion=CLOAK, hint=(0, .9, 0))
        n_, m_ = (33, 5) if near() else (17, 3)
        side = (sw + 1) // 2
        root = np.array((sw * .355, 1.190, -.060))
        V, uv, W = [], [], []
        for i in range(n_):
            for j in range(m_):
                u, v = i / (n_ - 1), 2 * j / (m_ - 1) - 1
                V.append(root + np.array((sw * .25 * u, -.7 * u, -.35 * u)) + np.array((0, .1 * v, 0)))
                uv.append((v, u))
                W.append(u)
        emit(V, grid(n_, m_), 'ribbon', uv=uv, weight=W, extra=1., fold=[float(side)] * len(V), crease=85, motion=STREAM, pivot=tuple(root), axis=(sw, 0, 0))
    for s, side in ((-1, 'Left'), (1, 'Right')):
        arm(s, 'Arm ' + side, 'dusk', 'silver', 'navyboot', .0, bracelet='gold')
        X = leg(s, 'Leg ' + side, 'navyboot', 'plum', 'silver', trim='silver')
        spark(frame((X, .245, .100), (0, 0, 1)), .032)


def scroll2(cloth, p, t, way):
    mp, mt = cloth.metres(p, t)
    put = lambda q: [(min(.96, max(-.96, p + x * way / mp)), min(.985, t - y / mt)) for x, y in q]
    cloth.thread(put([(.004, -.03), (.006, .01)] + spiral((.030, .016), .023, 1.2, -1, pi)[1:]), .0062, 'thread')


# ==== 4. The star of the silent film.
TAILS = Cloth(lambda t: radians(150 - 32 * smooth(.25, .75, t)),
              lambda a, t: .318 + .022 * smooth(0, .2, t) + .030 * t + .060 * t ** 2 + .010 * sin(a) ** 2 * t,
              lambda p: .400 + .150 * smooth(.55, 1, abs(p)), 5, lambda p, t: .002 + .010 * t ** 1.5)
CAPE = Cloth(lambda t: radians(74 + 16 * smooth(0, .7, t)),
             lambda a, t: .352 + .030 * smooth(0, .18, t) + .045 * t + .150 * t ** 2.0,
             lambda p: .440, 4, lambda p, t: .002 + .018 * t ** 1.4)


def front(low, high, left, right, R, finish, lift=.0, rows=14, cols=9, **k):
    """A piece of cloth on the chest: between two edges given as metres from the middle, for heights from low to high."""
    V = []
    for i in range(rows):
        y = low + (high - low) * i / (rows - 1)
        a, c = left(y), right(y)
        for j in range(cols):
            x = a + (c - a) * j / (cols - 1)
            r = (R(y) if callable(R) else R) + lift * sin(pi * j / (cols - 1))
            V.append((r * sin(x / r), y, r * cos(x / r)))
    emit(V, grid(rows, cols), finish, crease=70, extra=1., hint=(0, (low + high) / 2, 0), **k)


def film_star():
    b.state['socket'] = 'Head Top'
    cap('grey', None, bare=1.625)
    # The hat: a great deal of it, and a broad band.
    M, r = crown_frame(.05, .118)
    curl = lambda x, y, z, a, h: (x * (1.06 if h in (1, 2, 3, 4) else 1.), y + (.052 * abs(sin(a)) ** 2.4 if h in (1, 2, 3, 4) else 0.), z)
    lathe([(r - .012, -.020), (r + .118, -.016), (r + .134, -.006), (r + .134, .008), (r + .118, .016), (r + .012, .020)], 'silk', M, seg=56, warp=curl, crease=60, extra=1.)
    lathe([(r + .012, .016), (r + .002, .05), (r + .004, .19), (r + .028, .335), (r + .050, .392), (r + .046, .408), (r + .02, .416), (.0001, .420)], 'silk', M, seg=48, crease=42, extra=1.)
    lathe([(r + .004, .024), (r + .020, .026), (r + .022, .036), (r + .022, .112), (r + .020, .122), (r + .004, .124)], 'reel', M, seg=48, crease=30)
    # A silver line round the brim: what is black at night still has an edge.
    tube([M[:3, :3] @ np.array(((r + .139) * 1.06 * sin(a), .001 + .052 * abs(sin(a)) ** 2.4, (r + .139) * cos(a))) + M[:3, 3] for a in np.linspace(0, tau, 73 if near() else 33)], .0068, 'reel', seg=5, cap=False, up=(0, 1, 0))
    tube([M[:3, :3] @ np.array(((r + .050) * sin(a), .400, (r + .050) * cos(a))) + M[:3, 3] for a in np.linspace(0, tau, 61 if near() else 25)], .0062, 'reel', seg=5, cap=False, up=(0, 1, 0))

    b.state['socket'] = 'Body Top'
    lathe([(.268, .575), (.300, .60), (.306, .85), (.304, 1.10), (.292, 1.21), (.262, 1.235)], 'coal', seg=36, crease=70, extra=1.)
    # Shirt, waistcoat, lapels.
    open_ = lambda y: float(np.interp(y, (.82, .86, 1.20), (.0, .018, .150)))
    front(.82, 1.215, lambda y: -open_(y), open_, .3125, 'white', .006)
    for y in (.93, 1.01):
        ball((0, y, .322), .0175, 'celluloid', seg=10, squash=(1, 1, .6))
    for s in (-1, 1):
        edge = lambda y, s=s: s * open_(y)
        out = lambda y, s=s: s * (open_(y) + float(np.interp(y, (.80, .98, 1.06, 1.075, 1.215), (.006, .085, .128, .080, .098))))
        front(.80, 1.215, edge, out, lambda y: .352 + .020 * smooth(.86, 1.12, y), 'satin', .014, rows=22)
        for y in (.70, .79):
            ball((s * .050, y, .310), .0165, 'reel', seg=10, squash=(1, 1, .6))
        ball((s * .165, .735, .300), .026, 'reel', seg=12, squash=(1, 1, .6))
    # A watch chain.
    tube([(-.050 - .150 * u, .792 - .062 * sin(pi * u) + .012 * u, .318 - .030 * u) for u in np.linspace(0, 1, 13)], .0072, 'reel', seg=5)
    # The coat: black, cut away before, two tails behind, with a pale line along its edge.
    c, m = (89, 12) if near() else (37, 6)
    TAILS.sheet(c, m, 'coal', .004)
    TAILS.sheet(c if near() else 21, 6, 'satin', -.006, inside=True)
    e = np.linspace(.02, 1, 13)
    TAILS.tubes([(-1, t) for t in e] + [(p, 1.) for p in np.linspace(-1, 1, 73)[1:]] + [(1, t) for t in e[::-1][1:]], .0088, 'reel', 5)
    # A collar that stands up and away.
    wrap = radians(136)
    def col(p, t):
        a = p * wrap
        r_ = .322 + .085 * t + .030 * smooth(.55, 1, abs(p)) * t
        return np.array((r_ * sin(a), 1.205 + (.070 + .045 * smooth(.45, .9, abs(p))) * t, -r_ * cos(a)))
    k, l = (41, 5) if near() else (19, 3)
    for off, fin in ((.006, 'coal'), (-.006, 'satin')):
        V = [col(p, t) + unit((col(p, t)[0], 0, col(p, t)[2])) * off for t in np.linspace(0, 1, l) for p in np.linspace(-1, 1, k)]
        f = grid(l, k)
        A = np.array(V); g = f[len(f) // 2]
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0) == (off > 0):
            f = [x[::-1] for x in f]
        emit(V, f, fin, extra=1., crease=80)
    tube([col(-1, t) for t in (0, .5)] + [col(p, 1) for p in np.linspace(-1, 1, k)] + [col(1, t) for t in (.5, 0)], .0085, 'reel', seg=5, up=(0, .2, 1))
    # The cape: four strips of film side by side; the shader has the holes at their edges and the pictures, which run.
    n, m = (81, 15) if near() else (33, 8)
    for off, inside in ((.006, False), (-.006, True)):
        V, uv, w, fo = [], [], [], []
        for i in range(m):
            for p in np.linspace(-1, 1, n):
                t = .035 + .965 * i / (m - 1)
                q = CAPE(p, t)
                V.append(q + unit((q[0], 0, q[2])) * off)
                uv.append((p, t)); w.append(t); fo.append(CAPE.fold(p) * min(1., CAPE.deep(p, t) / .02))
        f = grid(m, n); A = np.array(V); g = f[len(f) // 2]
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0) != inside:
            f = [x[::-1] for x in f]
        emit(V, f, 'celluloid' if inside else 'frames', uv=uv, weight=w, extra=1., fold=fo, crease=88, motion=CLOAK)
    CAPE.tubes([(-1, t) for t in e] + [(p, 1.) for p in np.linspace(-1, 1, 61)[1:]] + [(1, t) for t in e[::-1][1:]], .0098, 'reel', 6)
    # The reel between the shoulders. It turns, the quicker the more he runs (ratio over ten: by _Flow).
    hub = np.array((0, 1.02, -.490))
    F = frame(hub, (0, .10, -1))
    turn = dict(motion=SPIN, pivot=(0, 0, 0), axis=(0, 0, 1), ratio=10.9)
    Z = F @ np.array([[1, 0, 0, 0], [0, 0, 1, 0], [0, -1, 0, 0], [0, 0, 0, 1.]])       # y of a lathe along the axle
    big, seg = .268, 48
    lathe([(.030, -.040), (big - .040, -.040), (big - .040, .020), (.030, .020)], 'celluloid', Z, seg=seg, crease=30, extra=1., hint=(0, -.01, 0), **{**turn, 'axis': (0, 1, 0)})
    for z in (.034, -.052):
        o, i_ = circle(big, 48), circle(big - .034, 48)
        band(o, i_, z - .010, z + .010, .005, 'reel', F, **turn)
        h = circle(.074, 48)
        band(h, circle(.020, 48), z - .010, z + .014, .005, 'reel', F, **turn)
        if z > 0 or near():
            for q in range(6):
                a = tau * q / 6
                d, x = np.array((sin(a), cos(a), 0)), np.array((cos(a), -sin(a), 0))
                quad = [d * .066 - x * .020, d * .066 + x * .020, d * (big - .026) + x * .030, d * (big - .026) - x * .030]
                V = [v + (0, 0, z + .008) for v in quad] + [v + (0, 0, z - .008) for v in quad]
                emit(V, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], 'reel', F, crease=20, hint=tuple(d * .12 + (0, 0, z)), **turn)
    ball((0, 0, .046), .026, 'reel', F, seg=12, squash=(1, 1, .6), **turn)
    for q in range(5):
        a = tau * q / 5
        ball((.046 * sin(a), .046 * cos(a), .046), .0085, 'celluloid', F, seg=8, **turn)
    # The end of the film, let out over the shoulder of the reel and down on to the cape.
    tube([hub + (0, 0, .055), (0, 1.12, -.36)], .026, 'reel', seg=8)
    # The bow tie: large, white, puffed.
    for s in (-1, 1):
        g, V = 9 if near() else 5, []
        for i in range(g):
            u = i / (g - 1)
            hgt, dep = float(np.interp(u, (0, .25, .8, 1), (.026, .050, .092, .086))), float(np.interp(u, (0, .3, .75, 1), (.016, .038, .034, .010)))
            for j in range(12):
                a = tau * j / 12
                V.append((s * (.022 + .150 * u), 1.190 + hgt * sg_(sin(a), .55), .352 - .030 * u + dep * sg_(cos(a), .8)))
        V += [(s * .022, 1.190, .352), (s * .172, 1.190, .322)]
        f = grid(g, 12, True) + [(12 * g, j, (j + 1) % 12) for j in range(12)] + [(12 * g + 1, 12 * (g - 1) + j, 12 * (g - 1) + (j + 1) % 12) for j in range(12)]
        emit(V, f, 'white', crease=50, extra=1., hint=(s * .10, 1.190, .338))
    ball((0, 1.190, .362), .036, 'white', seg=12, squash=(.85, 1.05, .8), extra=1.)
    # The one thing that has a colour.
    P = frame((-.196, 1.062, .322), (-.42, .22, 1))
    for i in range(5):
        a = tau * i / 5 + .5
        petal(P @ frame((.040 * sin(a), .040 * cos(a), -.004), (sin(a) * .2, cos(a) * .2, 1), (sin(a), cos(a), 0)), .078, .036, .10, 'greyleaf', blunt=0)
    ring_of(P, 6, .080, .044, .18, 'rose', .86)
    ring_of(P @ shift(0, 0, .010), 5, .062, .040, .16, 'rose', .60, .4)
    ring_of(P @ shift(0, 0, .016), 4, .048, .034, .10, 'rose', .34, .9)
    ball((0, 0, .034), .022, 'rose', P, seg=10, extra=0.)
    for s, side in ((-1, 'Left'), (1, 'Right')):
        A = arm(s, 'Arm ' + side, 'coal', 'white', 'white', .004, bracelet='white')
        for y in (-.285, -.245):
            ball((s * .098, y, .0), .0135, 'reel', A, seg=8)
        leg(s, 'Leg ' + side, 'celluloid', 'coal', 'reel', trim='reel')


def sg_(v, power):
    return float(np.sign(v) * abs(v) ** power)


# ==== what each waits on
def form(kind):
    b.state['socket'] = 'Stand'
    U = shift(0, .10, 0)
    base, body, rim = (('walnut', 'walnut', 'brass'), ('bark', 'bark', 'gold'), ('frost', 'frost', 'silver'), ('celluloid', 'satin', 'reel'))[kind - 1]
    if kind == 1:
        lathe([(.43, 0), (.445, .012), (.445, .055), (.425, .070), (.405, .076), (.395, .096), (.0001, .100)], base, seg=48, extra=1.)
        lathe([(.446, .024), (.454, .032), (.446, .040)], rim, seg=48)
        ball((0, .098, 0), .30, 'snow', seg=22, squash=(1.25, .05, 1.25))
    elif kind == 2:
        lathe([(.47, 0), (.43, .03), (.40, .075), (.385, .098), (.0001, .100)], base, seg=36, extra=1., warp=lambda x, y, z, a, h: (x * (1 + .05 * sin(a * 5) + .03 * sin(a * 11)), y, z * (1 + .05 * sin(a * 5) + .03 * sin(a * 11))))
        for i in range(16):
            a = tau * i / 16
            petal(frame((.40 * sin(a), .075, .40 * cos(a)), (sin(a), .9, cos(a)), (sin(a), -.5, cos(a))), .15, .052, -.2, ('leaf1', 'leaf2', 'leaf3')[i % 3], blunt=0)
        for i in range(5):
            a = 2.4 * i + .5
            daisy(frame((.41 * sin(a), .115, .41 * cos(a)), (sin(a) * .6, 1, cos(a) * .6)), .045)
    elif kind == 4:
        # A film can.
        lathe([(.44, 0), (.452, .010), (.452, .060), (.440, .070), (.446, .074), (.446, .092), (.434, .100), (.0001, .100)], base, seg=56, crease=30, extra=1.)
        for y in (.010, .062, .092):
            lathe([(.450, y - .006), (.458, y), (.450, y + .006)], rim, seg=56)
    else:
        for i in range(15):
            a = tau * i / 15
            crystal((.37 * sin(a), .02, .37 * cos(a)), (sin(a) * .8, .9 + .3 * noise(i), cos(a) * .8), .05, .13 + .05 * abs(noise(i * 1.7)), 'frost', turn=i)
        lathe([(.42, 0), (.40, .07), (.385, .098), (.0001, .100)], base, seg=14, crease=10, extra=1.)
    lathe([(.18, .56), (.262, .60), (.276, .74), (.272, .90), (.268, 1.06), (.262, 1.19), (.20, 1.225), (.09, 1.235), (.075, 1.27), (.10, 1.30), (.215, 1.335), (.240, 1.38), (.236, 1.48), (.215, 1.575), (.185, 1.63), (.15, 1.668), (.09, 1.700), (.0001, 1.712)],
          body, U, seg=36 if kind != 3 else 12, crease=60 if kind != 3 else 8, extra=1.)
    lathe([(.030, .02), (.030, .57)], rim, U, seg=12)
    for s in (-1, 1):
        lathe([(.030, .03), (.042, .12), (.060, .30), (.085, .45), (.095, .55), (.08, .60)], body, shift(s * .1292, .10, 0), seg=16 if kind != 3 else 8, crease=60 if kind != 3 else 8, extra=1.)
    lathe([(.0165, .09), (.0125, .11), (.0125, .52), (.018, .535)], rim, frame((0, 0, .560), (0, 0, 1)), seg=12)
    P = frame((0, .56, .565), (0, .62, 1))
    n = [(.150 * b.sg_(cos(a)), .062 * b.sg_(sin(a))) for a in np.linspace(0, tau, 41)[:-1]]
    band(n, [(x * .90, y * .80) for x, y in n], -.006, .008, .002, rim, P)
    emit([(x * .91, y * .82, .003) for x, y in n] + [(0, 0, .003)], [(i, (i + 1) % 40, 40) for i in range(40)], 'bronze', P, hint=(0, 0, -1))


if __name__ == '__main__':
    rig = json.loads(Path(ARGV[0]).read_text())
    words = json.loads(Path(ARGV[1]).read_text())
    for kind in [int(k) for k in (ARGV[3] if len(ARGV) > 3 else '1,2,3').split(',')]:
        make = (globe, summer, lights, film_star)[kind - 1]
        b.parts.clear()
        b.Q = 1.
        make()
        still = {k: v for k, v in enumerate(b.parts)}
        b.occlusion(rig)
        close = list(b.parts)
        b.parts[:] = []
        form(kind)
        b.occlusion(dict(meshes=[]))
        close += b.parts
        b.parts[:] = []
        b.Q = .45
        make()
        for q in b.parts:
            q['fine'] = 2
        b.occlusion(rig)
        b.parts[:0] = close
        w = Path('/tmp') / f'suit-words-{kind}.json'
        w.write_text(json.dumps(words[str(kind)], ensure_ascii=False))
        b.ARGV = [ARGV[0], str(w)]
        b.OUT = Path(ARGV[2]) / f'kin{kind}.bin'
        b.write(rig)
        w.unlink()
