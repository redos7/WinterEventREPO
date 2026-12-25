"""The king's and the lady's costume for the host. Tools: brass_suit.py and estate_suits.py. Surfaces: Authoring/HostSuitShader/Assets/HostGown.shader.

Built by host_suits.py (kinds 3 and 4), near and far.
Metres, x right, y up, z forward, the player's own frame. Whoever looks at the front has +x on the left.
"""
import sys
from math import pi, tau, sin, cos, sqrt, atan2, radians, exp
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import brass_suit as b
import estate_suits as e
from brass_suit import unit, frame, lathe, ball, tube, band, circle, blade, loft, smooth, grid
from estate_suits import petal, shift, noise, near

PLAIN, GOLD, VELVET, ERMINE, MANTLE, DOUBLET, GEM, SATIN, GOWN, LACE, NEON, HAIR, FEATHER, PETAL, FUR, SKIN = range(16)
STILL, CLOAK, SKIRT, PLUME, DANGLE = 0, 20, 21, 22, 23
FINISHES = {
    # the king
    'gold': ('f2b63e', 1., .76, GOLD, 0), 'goldlow': ('b9782a', 1., .60, GOLD, 0), 'velvet': ('a81026', 0., .25, VELVET, 1), 'cap': ('8c0d2c', 0., .25, VELVET, 1),
    'mantle': ('a81026', 0., .25, MANTLE, 1), 'doublet': ('9c0f24', 0., .25, DOUBLET, 1), 'lining': ('5a0b1c', 0., .35, SATIN, 1), 'ermine': ('f6f0e4', 0., .1, ERMINE, 1),
    'boot': ('4a2415', 0., .62, PLAIN, 0), 'breeches': ('3a1016', 0., .25, VELVET, 1),
    'ruby': ('ff1230', 0., .96, GEM, 1), 'emerald': ('06c25e', 0., .96, GEM, 1), 'diamond': ('dcecff', 0., .97, GEM, 1), 'pearl': ('f4ead8', 0., .85, PLAIN, 1),
    # the lady
    'gown': ('800a22', 0., .30, GOWN, 1), 'satin': ('800a22', 0., .38, SATIN, 1), 'bow': ('960d2b', 0., .55, SATIN, 1), 'wineline': ('43081a', 0., .4, SATIN, 1),
    'lace': ('0d0a10', 0., .35, LACE, 1), 'black': ('15121a', 0., .60, SATIN, 0), 'neon': ('14101a', 0., .55, NEON, 1), 'shoe': ('120f16', 0., .80, PLAIN, 0),
    'silver': ('ccd6ea', 1., .80, GOLD, 0), 'hair': ('a03a18', 0., .6, HAIR, 1), 'plume': ('0c0910', 0., .4, FEATHER, 1), 'lash': ('0c090e', 0., .5, PLAIN, 0),
    'rose': ('c30f2a', 0., .4, PETAL, 1), 'roseleaf': ('1f5a32', 0., .4, PETAL, 1), 'fur': ('fbeee6', 0., .1, FUR, 1), 'stocking': ('241c28', 0., .5, SKIN, 0),
}


def dressed(make):
    """The finishes have names of the other suits': they are lent to the tools only while one of these two is made."""
    def run():
        kept = dict(b.F)
        b.F.update(FINISHES)
        try:
            make()
        finally:
            b.F.clear(); b.F.update(kept)
    return run


fine = lambda on: b.state.__setitem__('fine', 1 if on else 0)


def emit(V, faces, finish, edge=None, low=None, **k):
    """As the shared one; edge and low (metres to the front edge and to the hem) ride where still things keep their axis."""
    n = len(b.parts)
    b.emit(V, faces, finish, **k)
    if edge is None or len(b.parts) == n:
        return
    at = {tuple(np.round(p, 6)): i for i, p in enumerate(np.asarray(V, float))}
    rows = b.parts[-1]['rows']
    for r in rows:
        i = at[tuple(np.round(r[:3], 6))]
        r[9:12] = edge[i], low[i], 0.


# ---- fur: a fat roll along a path, and tufts that break its outline
def roll(P, wide, high, finish, seg=14, T=None, out=None, closed=False, tufts=0, M=b.ROOT, motion=CLOAK, long=.040, least=5, ends=True):
    """wide and high: half sizes across and along `out` (the direction it bulges), numbers or functions of 0..1."""
    P = np.array(P, float)
    if not near():
        i = np.unique(np.linspace(0, len(P) - 1, max(5, int(len(P) * .5))).round().astype(int))
        P, T, seg = P[i], [T[j] for j in i] if T is not None else None, max(least, seg // 2)
        out = [out[j] for j in i] if isinstance(out, list) else out
    n = len(P)
    f = lambda q, u: q(u) if callable(q) else q
    V, W, uv, X = [], [], [], []
    run = 0.
    rim = []
    for i in range(n):
        d = unit(P[(i + 1) % n if closed else min(i + 1, n - 1)] - P[(i - 1) % n if closed else max(i - 1, 0)])
        o = np.asarray(out[i] if isinstance(out, list) else (P[i] * (1, 0, 1) if out is None else out), float)
        o = unit(o - d * (o @ d)); s = np.cross(d, o)
        u = i / max(1, n - 1)
        run += np.linalg.norm(P[i] - P[i - 1]) if i else 0
        w, h = f(wide, u), f(high, u)
        for j in range(seg):
            a = tau * j / seg
            k = 1 + .07 * noise(i * .9 + j * 2.3, j)
            V.append(P[i] + (o * cos(a) * h + s * sin(a) * w) * k)
            W.append(T[i] if T is not None else 0.)
            uv.append((run, (a if a <= pi else a - tau) * (w + h) / 2))
        rim.append((P[i], d, o, s, w, h, run, T[i] if T is not None else 0.))
    F = grid(n, seg, True)
    if closed:
        F += [((n - 1) * seg + j, (n - 1) * seg + (j + 1) % seg, (j + 1) % seg, j) for j in range(seg)]
    elif ends:
        F += [tuple(range(seg)), tuple(range((n - 1) * seg, n * seg))[::-1]]
    A = np.array(V); g = F[0]
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]]) @ (A[list(g)].mean(0) - (P[0] + P[1]) / 2) < 0:
        F = [x[::-1] for x in F]
    kw = dict(weight=W, motion=motion) if T is not None else {}
    b.emit(V, F, finish, M, uv=uv, crease=85, extra=0., **kw)
    if not (tufts and near()):
        return
    rng = np.random.default_rng(int(run * 1000) + n)
    V, F, uv, W, E = [], [], [], [], []
    for q in range(int(tufts * run)):
        x = rng.random() * (n - 1.001); i = int(x); t = x - i
        a = rng.uniform(-2.3, 2.3)
        A0, A1 = rim[i], rim[i + 1]
        mix = lambda j: A0[j] * (1 - t) + A1[j] * t
        c, d, o, s, w, h = (mix(j) for j in range(6))
        n_ = unit(o * cos(a) / h + s * sin(a) / w)
        at = c + o * cos(a) * h * .97 + s * sin(a) * w * .97
        way = unit(n_ * rng.uniform(.30, .62) + np.array((0, -.62, 0)) + d * rng.uniform(-.55, .55) + s * rng.uniform(-.3, .3))
        side = unit(np.cross(way, n_)) if abs(way @ n_) < .97 else d
        l = long * rng.uniform(.6, 1.15); k = l * .17
        m = len(V)
        V += [at - side * k, at + side * k, at + way * l]
        F.append((m, m + 1, m + 2))
        u = (mix(6), a * (w + h) / 2)
        uv += [u, u, (u[0], u[1] + .3 * l)]
        W += [mix(7)] * 3
        E += [.25, .25, 1.]
    fine(True)
    kw = dict(weight=W, motion=motion) if T is not None else {}
    b.emit(V, F, finish, M, uv=uv, extra=E, crease=89, **kw)
    fine(False)


def stone(M, w, h, deep, finish, rim=.010, sides=10, mount='gold'):
    """A cut stone, three rows of facets, in a raised setting."""
    if not near() and w < .022:
        return
    n = sides if near() else 8
    o = [(sin(tau * (i + .5) / n), cos(tau * (i + .5) / n)) for i in range(n)]
    grow = lambda q: [(x * (w + q), y * (h + q)) for x, y in o]
    if rim:
        band(grow(rim), grow(-.001), -.010, .010, .004, mount, M)
    m = [(sin(tau * i / n), cos(tau * i / n)) for i in range(n)]
    V = [(x * w, y * h, .004) for x, y in o] + [(x * w * .80, y * h * .80, .004 + deep * .62) for x, y in m] + [(x * w * .52, y * h * .52, .004 + deep) for x, y in o]
    F = []
    for i in range(n):
        j = (i + 1) % n
        F += [(i, n + j, j), (n + i, n + j, i), (n + j, 2 * n + i, 2 * n + j), (n + i, 2 * n + i, n + j)]
        F[-1] = (n + i, n + j, 2 * n + i) if False else F[-1]
    F.append(tuple(range(2 * n, 3 * n)))
    b.emit(V, F, finish, M, hint=(0, 0, -.2), crease=4, uv=[(x / max(w, 1e-6), y / max(h, 1e-6)) for x, y, _ in V], extra=max(w, h))


def plate(outline, thick, finish, M, bevel=.005):
    """A flat piece with broken edges, filled from its middle line (the outline runs round it, mirrored in x)."""
    O = np.array(outline, float)
    n = len(O)
    c = np.array((0., O[:, 1].mean()))
    I = O + (c - O) * np.minimum(.5, bevel / np.maximum(np.linalg.norm(O - c, axis=1), 1e-6))[:, None]
    V = [(*p, -thick / 2) for p in O] + [(*p, thick / 2 - bevel * .7) for p in O] + [(*p, thick / 2) for p in I]
    F = grid(3, n, True)
    half = n // 2                       # rungs from side to side
    for z in (0, 2):
        F += [tuple(z * n + q for q in ((i, i + 1, n - 2 - i, n - 1 - i) if z else (i, n - 1 - i, n - 2 - i, i + 1))) for i in range(half - 1)]
    b.emit(V, F, finish, M, hint=(0, float(c[1]), 0), crease=24)


# ==== THE KING
class Mantle(e.Cloth):
    TOP = 1.225

    def __call__(s, p, t, k=1.):
        q = super().__call__(p, t, k)
        return q


def mantle_fold(p, t):
    calm = (1 - smooth(.30, .52, abs(p))) * smooth(.04, .16, t)       # the lion lies on the calm of the back
    return (.006 + .050 * t ** 1.3) * (1 - .84 * calm)


ROBE = Mantle(lambda t: radians(150 - 14 * smooth(0, .5, t) + 2 * smooth(.6, 1, t)),
              lambda a, t: .330 + .030 * smooth(0, .15, t) + .055 * t + .165 * t ** 2.5 + .022 * (1 - cos(a)) * .5 * t,
              lambda p: .128 + .012 * smooth(.6, 1., abs(p)), 8, mantle_fold, turn=.020)


def robe(cloth, cols, rows, finish, off=0., inside=False, t0=0., t1=1.):
    # (extra is how far it lies from the cloth: a leg pushes every layer, and each keeps its place.)
    P = np.linspace(-1, 1, cols)
    V, uv, w, ed, lo, fo = [], [], [], [], [], []
    for i in range(rows):
        t = t0 + (t1 - t0) * (i / (rows - 1)) ** .92
        X = np.array([cloth(p, t, .25) for p in P])
        L = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(X[:, ::2], axis=0), axis=1))))
        L -= np.interp(0, P, L)
        for j, p in enumerate(P):
            q = cloth(p, t)
            V.append(q + unit((q[0], 0, q[2])) * off)
            uv.append((L[j], q[1])); w.append(t)
            ed.append(min(L[-1] - L[j], L[j] - L[0])); lo.append((1 - t) * (cloth.TOP - cloth.low(p)))
            fo.append(cloth.fold(p) * min(1., cloth.deep(p, t) / .035))
    F = grid(rows, cols)
    A = np.array(V); g = F[(rows // 2) * (cols - 1) + cols // 2]
    c = A[list(g)].mean(0)
    if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]]) @ (c[0], 0, c[2]) < 0) != inside:
        F = [x[::-1] for x in F]
    emit(V, F, finish, edge=ed, low=lo, uv=uv, weight=w, extra=-.012 if inside else 0., fold=fo, crease=88, motion=CLOAK)


CROWN = np.eye(4)
CROWN[:3, 1] = unit((0, 1, -.115)); CROWN[:3, 0] = (1, 0, 0); CROWN[:3, 2] = np.cross(CROWN[:3, 0], CROWN[:3, 1]); CROWN[:3, 3] = (0, 1.585, -.012)


def crown():
    b.state['socket'] = 'Head Top'
    M = CROWN
    lathe([(.238, .002), (.262, -.004), (.274, .002), (.278, .010), (.272, .018), (.266, .021)], 'gold', M, seg=56, crease=30)
    lathe([(.266, .019), (.270, .066)], 'gold', M, seg=56, crease=30)
    lathe([(.268, .064), (.277, .068), (.283, .076), (.279, .085), (.262, .088), (.250, .080)], 'gold', M, seg=56, crease=30)
    lathe([(.206, .050), (.240, .004)], 'cap', M, seg=36)
    at = lambda a, h, r, out=0., up=0.: M @ frame((r * sin(a), h, r * cos(a)), (sin(a), up, cos(a)))
    n = 8
    for i in range(n):                                        # stones and pearls of the band
        a = tau * i / n
        big = i == 0
        stone(at(a, .043, .2685), .021 if big else .017, .017, .012, 'ruby' if i % 2 == 0 else 'emerald', rim=.006)
        for q in (-1, 1):
            c = a + q * tau / 24
            ball(tuple((M @ (.2705 * sin(c), .043, .2705 * cos(c), 1))[:3]), .0105, 'pearl', seg=8)
    for i in range(n):
        a = tau * i / n
        k = (1.34, 1.02, 1.08, .92, 1.16)[min(i, n - i)]
        lean = .17
        F = M @ frame((.270 * sin(a), .078, .270 * cos(a)), (sin(a), -lean, cos(a)), (sin(a) * lean, 1, cos(a) * lean))
        f = lambda *p: tuple((F @ (*p, 1))[:3])
        half = [(.054, 0), (.036, .018), (.034, .036), (.050, .062), (.055, .092), (.048, .122), (.036, .142), (.018, .160), (.012, .178), (.021, .188), (.010, .202)]
        O = [(x * k ** .6, y * k) for x, y in half] + [(-x * k ** .6, y * k) for x, y in half[::-1]]
        plate(O, .020, 'gold', F)
        stone(F @ shift(0, .092 * k, .008), .037 * k, .050 * k, .028, 'ruby' if i % 2 == 0 else 'emerald', rim=.0095)
        tip = .196 * k                                         # three leaves and a pearl
        blade([(0, tip - .012, 0), (0, tip + .022 * k, 0), (0, tip + .062 * k, 0)], lambda t: float(np.interp(t, (0, .5, 1), (.008, .017 * k, .002))), .010, 'gold', F)
        for s in (-1, 1):
            blade([(s * .004, tip - .010, 0), (s * .026 * k, tip + .010 * k, 0), (s * .046 * k, tip + .030 * k, 0)], lambda t: float(np.interp(t, (0, .5, 1), (.008, .014 * k, .002))), .009, 'gold', F)
            if near():
                fine(True)
                b.tube([(s * x, y, .004) for x, y in e.spiral((.080 * k ** .6, .044), .022, 1.2, s, pi / 2 if s < 0 else pi / 2)], .0050, 'gold', F, seg=5)
                fine(False)
        stone(F @ shift(0, tip + .001, .006), .0125, .0125, .010, 'diamond', rim=.004)
        # Between two of them: a small point on an arch.
        c = a + tau / 16
        G = M @ frame((.271 * sin(c), .078, .271 * cos(c)), (sin(c), -lean, cos(c)), (sin(c) * lean, 1, cos(c) * lean))
        P = [(.060 * cos(q), .052 * sin(q), 0) for q in np.linspace(.12, pi - .12, 9)]
        tube(P, .0085, 'gold', G, seg=6)
        blade([(0, .046, 0), (0, .066, 0), (0, .100, 0)], lambda t: float(np.interp(t, (0, .5, 1), (.007, .014, .002))), .009, 'gold', G)
        ball((0, .108, 0), .0125, 'pearl', G, 10)
    # The velvet cap: it swells between eight cords that meet under a button.
    m, r = (57, 9) if near() else (25, 5)
    V, uv, fo = [], [], []
    for u in np.linspace(0, 1, r):
        for j in range(m):
            a = tau * j / (m - 1)
            puff = abs(sin(a * 4)) ** .7
            x = (.250 + .022 * sin(pi * min(1, u * 1.7))) * cos(u * pi / 2) ** .75 if u < 1 else .0001
            y = .062 + .172 * sin(u * pi / 2) + .026 * puff * sin(pi * u) - .012 * (u > .98)
            x += .012 * puff * sin(pi * u)
            V.append((x * sin(a), y, x * cos(a))); uv.append((a * .25, u * .3)); fo.append(2 * puff - 1 if .05 < u < .98 else .2)
    b.emit(V, grid(r, m), 'cap', M, uv=uv, fold=fo, crease=88, hint=(0, .08, 0))
    for i in range(8):
        a = tau * i / 8
        P = []
        for u in np.linspace(.06, .96, 7):
            x = (.250 + .022 * sin(pi * min(1, u * 1.7))) * cos(u * pi / 2) ** .75
            P.append((x * sin(a), .066 + .172 * sin(u * pi / 2), x * cos(a)))
        tube(P, .0070, 'gold', M, seg=5)
    ball((0, .238, 0), .026, 'gold', M, 14, (1, .7, 1))
    ball((0, .262, 0), .015, 'ruby', M, 8)


def torso():
    b.state['socket'] = 'Body Top'
    # The doublet: velvet with its scrolls, a double placket, a standing collar.
    a = np.linspace(-pi, pi, 49 if near() else 25)
    prof = [(.292, .600), (.302, .66), (.306, .74), (.306, .86), (.304, .98), (.298, 1.08), (.288, 1.155), (.268, 1.205), (.255, 1.222)]
    V = [(r * sin(q), y, r * cos(q)) for r, y in prof for q in a]
    b.emit(V, grid(len(prof), len(a)), 'doublet', uv=[(q * .30, y) for r, y in prof for q in a], extra=1., crease=88, hint=(0, .9, 0))
    on = lambda x, y, r: (r * sin(x / r), y, r * cos(x / r))
    for s in (-1, 1):
        tube([on(s * .032, y, float(np.interp(y, [p[1] for p in prof], [p[0] for p in prof])) + .003) for y in np.linspace(.72, 1.205, 9)], .0095, 'gold', seg=6)
        tube([on(s * .185, y, float(np.interp(y, [p[1] for p in prof], [p[0] for p in prof])) + .002) for y in np.linspace(.84, 1.13, 8)], .0070, 'gold', seg=5)
    if near():
        for y in np.linspace(.905, 1.115, 4):
            stone(frame((0, y, .3065 if y < 1.05 else .300), (0, .05, 1)), .0115, .0115, .009, 'ruby', rim=.005)
    lathe([(.262, 1.196), (.276, 1.198), (.279, 1.208), (.274, 1.218), (.262, 1.224)], 'gold', seg=44, crease=30)
    # The belt.
    lathe([(.300, .748), (.320, .750), (.324, .757), (.319, .765), (.316, .767)], 'gold', seg=48, crease=30)
    lathe([(.316, .766), (.3165, .826)], 'gold', seg=48, crease=30, extra=1.)
    lathe([(.316, .825), (.319, .827), (.324, .835), (.320, .842), (.300, .846)], 'gold', seg=48, crease=30)
    for q in (-46, -28, 28, 46, 90, -90):
        q = radians(q)
        stone(frame((.3165 * sin(q), .796, .3165 * cos(q)), (sin(q), 0, cos(q))), .024, .021, .015, 'emerald', rim=.008)
    B = frame((0, .796, .322), (0, 0, 1))
    for i in range(16):
        q = tau * i / 16
        o = np.array((sin(q), cos(q), 0))
        blade([o * .050, o * .070, o * (.106 if i % 2 == 0 else .088)], lambda t: float(np.interp(t, (0, .4, 1), (.010, .013, .002))), .010, 'gold', B, both=False)
    band(circle(.064, 28), circle(.040, 28), -.008, .016, .006, 'gold', B)
    stone(B @ shift(0, 0, .006), .044, .044, .028, 'ruby', rim=.004, sides=12)
    # Its skirts: four short panels edged with gold.
    for mid, half in ((0, 1),) and ((-41, 38), (41, 38), (139, 40), (-139, 40)):
        cols, rows = (13, 5) if near() else (7, 3)
        V, uv, W, fo = [], [], [], []
        put = lambda p, t: (lambda q, r: np.array((r * sin(q), .760 - .262 * t, r * cos(q))))(radians(mid + half * p * (1 + .02 * t)), .306 + .052 * t + .006 * cos(p * 9) * t)
        for t in np.linspace(0, 1, rows):
            for p in np.linspace(-1, 1, cols):
                q = put(p, t)
                V.append(q); uv.append((atan2(q[0], q[2]) * .30, q[1])); W.append(.5 * t)
        b.emit(V, grid(rows, cols), 'doublet', uv=uv, weight=W, extra=0., crease=88, motion=SKIRT, hint=(0, .62, 0))
        line = [(-1, t) for t in np.linspace(.05, 1, 4)] + [(p, 1) for p in np.linspace(-1, 1, 11)[1:]] + [(1, t) for t in np.linspace(1, .05, 4)[1:]]
        tube([put(p, t) for p, t in line], .0095, 'gold', seg=6, motion=SKIRT)
        P = np.array([put(p, t) for p, t in line]); R = b.parts[-1]['rows']
        for r in R:
            r[12] = .5 * line[int(np.linalg.norm(P - r[:3], axis=1).argmin())][1]
    # The mantle.
    c, r = (113, 15) if near() else (45, 7)
    robe(ROBE, c, r, 'mantle', .006)
    robe(ROBE, (c + 1) // 2 if near() else 25, 8 if near() else 5, 'lining', -.007, True)
    m = np.linspace(.07, .965, 15)
    line = [(-1, t) for t in m] + [(p, 1.) for p in np.linspace(-1, 1, 61)] + [(1, t) for t in m[::-1]]
    P = [ROBE(p, t) for p, t in line]
    out = [unit(np.array((q[0], 0, q[2]))) for q in P]
    roll(P, .043, .036, 'ermine', 12, [t for _, t in line], out, tufts=620, long=.030)
    # The ermine cape: thick on the shoulders, thinner where it closes in front.
    A = np.linspace(radians(25), radians(335), 53)
    P, out = [], []
    for q in A:
        side = sin(q) ** 2; front = max(0, cos(q)) ** 2
        r = .345 + .050 * side - .012 * front
        P.append((r * sin(q), 1.178 + .022 * (1 - side) * (cos(q) < 0) - .010 * front, r * cos(q)))
        out.append(unit((sin(q), .45, cos(q))))
    u_ = lambda u: min(1, .62 + 2.2 * min(u, 1 - u))
    roll(P, lambda u: .104 * u_(u), lambda u: .062 * u_(u), 'ermine', 16, None, out, tufts=1150, long=.038)
    # Two brooches and the chain between them.
    for s in (-1, 1):
        q = s * radians(24.5)
        C = frame((.395 * sin(q), 1.172, .395 * cos(q)), (sin(q) * .8, .10, cos(q)))
        band(circle(.056, 24), circle(.034, 24), -.020, .014, .007, 'gold', C)
        for i in range(8):
            ball((.0565 * sin(tau * i / 8), .0565 * cos(tau * i / 8), -.002), .0115, 'gold', C, 8)
        stone(C @ shift(0, 0, .004), .036, .036, .024, 'ruby', rim=.003, sides=10)
    for sag, k in ((.040, 13), (.072, 13)) if near() else ((.052, 9),):
        P = [(x * .150, 1.168 - sag * (1 - x * x), .372 - .012 * (1 - x * x) - .02 * x * x) for x in np.linspace(-1, 1, k)]
        tube(P, .0072, 'gold', seg=6)
    stone(frame((0, 1.098, .358), (0, .1, 1)), .024, .032, .020, 'diamond', rim=.007, sides=8)


def sleeve(s, name):
    """The arm's own frame: y up the arm, from the shoulder."""
    b.state['socket'] = name
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0))
    d = unit(tip - top)
    M = np.eye(4)
    M[:3, 1], M[:3, 2] = -d, (0, 0, 1)
    M[:3, 0] = np.cross(M[:3, 1], M[:3, 2]); M[:3, 3] = top
    return M


def king_limbs():
    for s, side in ((-1, 'Left'), (1, 'Right')):
        M = sleeve(s, 'Arm ' + side)
        n = 26 if near() else 12
        prof = [(.060, -.372), (.106, -.366), (.108, -.31), (.102, -.22), (.094, -.12), (.088, -.03), (.064, .05)]
        V, uv, fo = [], [], []
        for r, y in prof:
            for j in range(n + 1):
                a = tau * j / n
                f = cos(a * 5 + 1)
                k = r + .006 * f * smooth(-.03, -.30, y)
                V.append((k * sin(a), y, k * cos(a))); uv.append((a * .1, y)); fo.append(f * .6 + .25)
        b.emit(V, grid(len(prof), n + 1), 'velvet', M, uv=uv, fold=fo, crease=88, hint=(0, -.15, 0))
        # A broad gold cuff over a fall of ermine.
        lathe([(.070, -.402), (.108, -.402), (.116, -.394), (.114, -.384), (.110, -.380)], 'gold', M, seg=26, crease=30)
        lathe([(.110, -.381), (.107, -.330)], 'gold', M, seg=26, crease=30, extra=1.)
        lathe([(.107, -.331), (.112, -.327), (.113, -.317), (.107, -.310), (.090, -.306)], 'gold', M, seg=26, crease=30)
        for q in (0, .9, -.9):
            o = np.array((s * cos(q), 0, sin(q))) if s else 0
            stone(M @ frame(np.array((0, -.356, 0)) + o * .1085, o), .017, .017, .012, 'ruby' if q == 0 else 'emerald', rim=.006)
        lathe([(.050, -.440), (.072, -.440), (.078, -.42), (.080, -.402), (.070, -.395)], 'ermine', M, seg=18, crease=70)
        X = e.leg(s, 'Leg ' + side, 'boot', 'breeches', 'goldlow', trim='gold')
        loft([(.196, .083, .087, .001), (.202, .093, .098, .001), (.232, .094, .099, .001), (.238, .084, .088, .001)], 'gold', X, crease=30)
        stone(frame((X, .217, .100), (0, 0, 1)), .018, .015, .012, 'ruby', rim=.006)


@dressed
def king():
    crown(); torso(); king_limbs()


# ==== THE LADY
class Skirt(e.Cloth):
    """Closed above, open below over the left leg: p runs once round from one edge of the slit to the other."""
    TOP = .775
    SLIT = radians(-31)                   # from the front, on -x, her left

    def __call__(s, p, t, k=1.):
        q = s.SLIT + pi + p * s.half(t)       # round from the front
        r = s.radius(q, t) + s.deep(p, t) * k * (s.fold(p) + .3)
        return np.array((r * sin(q), s.TOP - (s.TOP - s.low(p)) * t, r * cos(q)))

    def around(s, p, t):
        """The direction from the front, -pi..pi, positive to +x."""
        q = s(p, t)
        return atan2(q[0], q[2])


def gown_radius(a, t):
    back = max(0., -cos(a))
    return .298 + .030 * smooth(0, .22, t) + .050 * t + .085 * t ** 3 + back * .150 * t ** 2.4


GOWN_ = Skirt(lambda t: pi - radians(1) - radians(17) * smooth(.22, .95, t), gown_radius, lambda p: .030, 9, lambda p, t: .002 + .036 * t ** 1.35)


def gown():
    b.state['socket'] = 'Body Top'
    # The bodice, cut like a heart above, in fine pleats that run to the hip.
    n = 57 if near() else 29
    A = np.linspace(-pi, pi, n)
    top = lambda a: 1.078 + .040 * max(0, cos(a)) ** .5 * abs(sin(a * 2.0)) ** .8 - .030 * smooth(1.2, 2.4, abs(a))
    rows = 9 if near() else 5
    V, uv, fo = [], [], []
    for u in np.linspace(0, 1, rows):
        for a in A:
            y = .740 + (top(a) - .740) * u
            r = .2925 + .016 * smooth(.62, .92, u) * max(0, cos(a)) ** .6 * (1 + .25 * abs(sin(a * 1.9))) + .0105 * smooth(.62, .30, u)
            V.append((r * sin(a), y, r * cos(a))); uv.append((a * .3, y)); fo.append(.35 + .55 * sin(a * 9 + y * 26))
    b.emit(V, grid(rows, n), 'satin', uv=uv, fold=fo, crease=88, hint=(0, .9, 0))
    # Black lace along its edge, standing a little over it.
    V, uv = [], []
    for v in (0, 1):
        for a in np.linspace(-pi, pi, n):
            y = top(a) + .026 - .092 * v
            r = .298 + .014 * smooth(.62, .92, 1 - v * .5) * max(0, cos(a)) ** .6 * (1 + .25 * abs(sin(a * 1.9))) + .006
            V.append((r * sin(a), y, r * cos(a))); uv.append((a * .3, v))
    b.emit(V, grid(2, n), 'lace', uv=uv, crease=88, hint=(0, .9, 0))
    # The skirt.
    c, r = (105, 15) if near() else (45, 7)
    robe(GOWN_, c, r, 'gown', .003)
    b.parts[-1]['motion'] = SKIRT
    robe(GOWN_, (c + 1) // 2, 8 if near() else 4, 'wineline', -.006, True)
    b.parts[-1]['motion'] = SKIRT
    # Drapery drawn across the hips to a clasp above the slit.
    knot = Skirt.SLIT
    n = 49 if near() else 25
    rows = 9 if near() else 5
    V, uv, fo, W = [], [], [], []
    for u in np.linspace(0, 1, rows):
        for a in np.linspace(knot, knot + tau, n):
            f = (a - knot) / tau                          # 0 at the clasp, round, and back to it
            spread = sin(pi * f) ** .7
            y = .752 - .006 + .034 * spread - u * (.050 + .150 * spread)
            pl = cos(u * pi * 7 + .5)
            q = .312 + .020 * smooth(0, 1, u) * spread + .009 * pl * (.4 + .6 * spread) + .010 * (1 - spread)
            V.append((q * sin(a), y, q * cos(a))); uv.append((f * 1.9, y)); fo.append(pl); W.append(max(0., (.775 - y) / .745))
    b.emit(V, grid(rows, n), 'satin', uv=uv, extra=.010, fold=fo, weight=W, crease=88, motion=SKIRT, hint=(0, .7, 0))
    C = frame((.336 * sin(knot), .722, .336 * cos(knot)), (sin(knot), .05, cos(knot)))
    for i in range(10):
        o = np.array((sin(tau * i / 10), cos(tau * i / 10), 0))
        blade([o * .022, o * .036, o * .056], lambda t: float(np.interp(t, (0, .5, 1), (.006, .010, .002))), .008, 'silver', C, both=False)
    stone(C, .024, .024, .018, 'diamond', rim=.005, mount='silver')


def flat(a, w, d, k=2.7):
    """A round that is broad in front: half width w, half depth d."""
    return (abs(sin(a) / w) ** k + abs(cos(a) / d) ** k) ** (-1 / k)


def strip(path, high, finish, text, U0=0., tilt=None):
    """A broad band along a path, its rims in gold. uv: metres along (0 in the middle of the word) and across (0 in the middle)."""
    P = np.array(path, float); n = len(P)
    run = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))))
    run -= np.interp(U0, np.arange(n), run)
    V, uv, S = [], [], []
    for i in range(n):
        d = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        o = unit(P[i] * (1, 0, 1)); s = unit(np.cross(o, d))
        s = s if s[1] > 0 else -s
        S.append(s)
        for v in (-1, -.34, .34, 1):
            V.append(P[i] + s * v * high / 2 + o * .003 * (1 - v * v)); uv.append((run[i], v * high / 2))
    b.emit(V, grid(n, 4), finish, uv=uv, extra=text, crease=88, hint=(0, .9, 0))
    for v in (-1, 1):
        tube([P[i] + S[i] * v * high / 2 for i in range(n)], .0085, 'gold', seg=6)
    return S


def sash():
    b.state['socket'] = 'Body Top'
    # From her left shoulder to the right hip. Whoever reads it has her left on the right hand: the word climbs.
    A = np.linspace(radians(140), radians(-100), 53 if near() else 27)
    P = []
    for a in A:
        r = flat(a, .345, .338)
        x = r * sin(a)
        y = .908 - .380 * x + .05 * smooth(1.25, 1.9, -a)
        dive = smooth(1.15, 2.15, a)              # behind the arm it goes under the drapery of the hip
        y -= .17 * dive; r -= .055 * smooth(1.45, 2.2, a); x = r * sin(a)
        P.append((x, y, r * cos(a)))
    P = np.array(P)
    mid = float(np.interp(0, -P[len(P) // 5:len(P) * 9 // 10, 0], np.arange(len(P) // 5, len(P) * 9 // 10)))
    strip(P, .236, 'neon', 0., mid)
    # The panel behind, over the bow. There her left is on the left hand.
    A = np.linspace(radians(-107), radians(107), 41 if near() else 21)
    P = []
    for a in A:
        r = flat(a, .340, .330)
        P.append((r * sin(a), 0.984 - .0024 * a * a, -r * cos(a)))
    strip(P, .178, 'neon', 1., (len(P) - 1) / 2)
    # The bow under it.
    K = np.array((0, .796, -.352))
    for s in (-1, 1):
        n, m = (17, 9) if near() else (9, 5)
        for lay, (long, hi, z) in enumerate(((.265, .092, .0),)):
            V, uv, fo = [], [], []
            for i in range(2 * n - 1):                    # a loop out and back
                u = i / (2 * n - 2)
                out = sin(pi * u) ** .62
                for j in range(m):
                    v = 2 * j / (m - 1) - 1
                    w = hi * (.26 + .74 * sin(pi * min(1, out * .60)) ** .9)
                    x = s * (.018 + long * out)
                    y = v * w - .030 * out ** 2 + .012 * cos(v * 5) * (1 - out)
                    zz = -(.012 + .052 * sin(pi * out * .9)) * (1 if u < .5 else -.05) - .014 * cos(v * pi * 2.4) * (1 - .6 * out) - .015 + .10 * (x * x) * 1.3
                    V.append(K + (x, y, zz)); uv.append((v * .1, out * .3)); fo.append(cos(v * pi * 2.4) * (1 - .5 * out))
            b.emit(V, grid(2 * n - 1, m), 'bow', uv=uv, fold=fo, crease=80, hint=tuple(K + (s * .13, 0, -.02)))
        # And its tail, on the skirt.
        n, m = (13, 7) if near() else (7, 5)
        V, uv, fo, W = [], [], [], []
        for i in range(n):
            t = i / (n - 1)
            for j in range(m):
                v = 2 * j / (m - 1) - 1
                y = .786 - (.42 + .045 * abs(v)) * t
                wide = .030 + .082 * t ** .8
                x = s * (.022 + .150 * t) + v * wide
                r = .352 + .115 * t ** 1.6 + .016 * cos(v * pi * 1.7 + s) * smooth(0, .3, t) + .008 * sin(t * 9 + s) + (.010 if s > 0 else .0)
                z = -sqrt(max(.01, r * r - x * x * .8))
                V.append((x, y, z)); uv.append((v * wide, y)); fo.append(cos(v * pi * 1.7 + s) * .9); W.append(max(0., (.775 - y) / .745) + .03 * t)
        b.emit(V, grid(n, m), 'bow', uv=uv, extra=.018 if s > 0 else .026, fold=fo, weight=W, crease=88, motion=SKIRT, hint=(0, .6, 0))
    roll_ = [K + (0, .052, -.020), K + (0, .030, -.046), K + (0, 0, -.054), K + (0, -.030, -.046), K + (0, -.052, -.020)]
    tube(roll_, lambda t: .040 + .010 * sin(pi * t), 'bow', seg=12, up=(1, 0, 0), flat=.55)


def drop(at, long, socket_motion=DANGLE, M=b.ROOT, k=1.):
    """An earring: a stone, a chain of pearls, a pear."""
    at = np.array(at, float)
    kw = dict(motion=DANGLE, pivot=tuple(at), axis=(0, 0, 1), ratio=1.)
    ball(tuple(at), .013 * k, 'diamond', M, 8, **kw)
    n = 3
    for i in range(n):
        ball(tuple(at - (0, long * (.22 + .17 * i), 0)), .0082 * k, 'diamond' if i % 2 else 'pearl', M, 8, **kw)
    lathe([(.0005, -long * 1.20), (.013 * k, -long * 1.02), (.0165 * k, -long * .90), (.009 * k, -long * .74), (.0005, -long * .64)], 'diamond', M @ shift(*at), seg=8, crease=4, motion=DANGLE, pivot=(0, 0, 0), ratio=1., extra=.02)


def stole():
    b.state['socket'] = 'Body Top'
    # White fur off the shoulders: full on the arms, thin behind, open in front.
    A = np.linspace(radians(40), radians(320), 57)
    P, out = [], []
    side = lambda q: sin(q) ** 2
    for q in A:
        k = side(q); back = max(0, -cos(q)) ** 2
        r = .345 + .058 * k - .018 * back
        P.append((r * sin(q), 1.150 + .046 * back - .020 * max(0, cos(q)), r * cos(q)))
        out.append(unit((sin(q), .20 + .25 * back, cos(q))))
    th = lambda u: max(.0, sin(pi * min(1, .10 + u * .8 + .0) if u < .5 else pi * min(1, .10 + (1 - u) * .8)))
    k_ = lambda u: side(A[0] + (A[-1] - A[0]) * u)
    end = lambda u: min(1, .45 + 5 * min(u, 1 - u))
    roll(P, lambda u: (.056 + .062 * k_(u)) * end(u), lambda u: (.040 + .048 * k_(u)) * end(u), 'fur', 16, None, out, tufts=1500, long=.050)
    # The necklace: three rows of stones and one large drop.
    ring = lambda a, y, r: np.array((r * sin(a), y, r * cos(a)))
    for row, (dy, rr, k) in enumerate(((0, .0, 17), (.030, .006, 15))):
        for i in range(k if near() else k // 2):
            a = radians(-62 + 124 * i / ((k if near() else k // 2) - 1))
            y = 1.186 - dy - .030 * cos(a * 1.25) ** 2 * (1 if row == 0 else 1.25)
            q = ring(a, y, .262 + (1.235 - y) * .19 + rr)
            stone(frame(q, (sin(a), .35, cos(a))), .0125 if row == 0 else .0095, .0125 if row == 0 else .0095, .012, 'diamond', rim=.0035, sides=8, mount='silver')
    for a, l in ((-.36, .8), (.36, .8), (0, 1.7)):
        q = ring(a, 1.104 + .020 * (a != 0), .294)
        stone(frame(q, (sin(a), .12, cos(a))), .017 * l, .027 * l, .017, 'diamond', rim=.005, sides=8, mount='silver')


def lady_limbs():
    for s, side in ((-1, 'Left'), (1, 'Right')):
        M = sleeve(s, 'Arm ' + side)
        n = 22 if near() else 10
        prof = [(.0005, -.560), (.034, -.552), (.055, -.530), (.067, -.495), (.069, -.455), (.062, -.415), (.062, -.36), (.069, -.28), (.075, -.20), (.079, -.13), (.080, -.115), (.074, -.110)]
        V, uv, fo = [], [], []
        for r, y in prof:
            for j in range(n + 1):
                a = tau * j / n
                wr = .5 + .5 * sin(y * 120 + 1.2 * cos(a + y * 9))
                V.append((r * sin(a), y, r * cos(a))); uv.append((a * .07, y)); fo.append(wr if -.44 < y < -.14 else .8)
        b.emit(V, grid(len(prof), n + 1), 'black', M, uv=uv, fold=fo, crease=88, hint=(0, -.3, 0))
        # The thumb, a lace edge above the elbow, two rows of stones on the wrist.
        ball((-.004 * s, -.470, .066), .026, 'black', M, 10, (.9, 1.5, 1))
        V, uv = [], []
        for v in (0, 1):
            for j in range(n + 1):
                a = tau * j / n
                V.append(((.083 + .004 * v) * sin(a), -.090 - .062 * v, (.083 + .004 * v) * cos(a))); uv.append((j / n * .40, v))
        b.emit(V, grid(2, n + 1), 'lace', M, uv=uv, crease=88, hint=(0, -.12, 0))
        k = 14 if near() else 8
        lathe([(.058, -.442), (.0695, -.440), (.0695, -.398), (.058, -.396)], 'silver', M, seg=20, crease=30)
        for r_ in (-.429, -.409):
            for i in range(k):
                a = tau * (i + (r_ < -.42) * .5) / k
                ball((.0715 * sin(a), r_, .0715 * cos(a)), .0098, 'diamond', M, 6)
        b.state['socket'] = 'Leg ' + side
        X = s * .1292
        # A sheer stocking with a lace top, and a shoe with a strap.
        loft([(.085, .078, .100, .010), (.122, .0765, .092, .005), (.160, .077, .083, .001), (.250, .083, .086, 0), (.340, .089, .091, 0), (.440, .099, .101, 0), (.500, .107, .109, 0)], 'stocking', X, crease=70)
        V, uv = [], []
        for v in (0, 1):
            for j in range(n + 1):
                a = tau * j / n
                r = .114 - .006 * v
                V.append((X + r * sin(a), .515 - .078 * v, r * cos(a))); uv.append((j / n * .60, v))
        b.emit(V, grid(2, n + 1), 'lace', uv=uv, crease=88, hint=(X, .48, 0))
        loft([(0, .070, .128, .034), (.006, .081, .146, .036), (.030, .084, .148, .036), (.062, .085, .136, .031), (.088, .082, .116, .020), (.098, .076, .104, .013)], 'shoe', X, crease=60)
        loft([(.128, .078, .094, .005), (.132, .086, .101, .005), (.148, .086, .098, .004), (.152, .078, .090, .003)], 'shoe', X, crease=30)
        stone(frame((X, .140, .104), (0, .1, 1)), .015, .012, .010, 'diamond', rim=.005, mount='silver', sides=8)


# ---- her hair
C0 = np.array((0., 1.475, 0.))
HR = .2585


def skull(az, y, lift=0.):
    """A point over the head: az from the front, positive to +x."""
    if y > 1.475:
        h = min(y - 1.475, HR)
        g = np.arcsin(h / HR)
        d = np.array((cos(g) * sin(az), sin(g), cos(g) * cos(az)))
        return C0 + d * (HR + lift)
    r = HR + .004 + .014 * exp(-((pi - abs(az)) / .55) ** 2) * smooth(1.44, 1.37, y) + lift
    return np.array((r * sin(az), y, r * cos(az)))


def spline(K, n):
    """Catmull-Rom through rows of numbers."""
    K = np.array(K, float); m = len(K)
    out = []
    for x in np.linspace(0, m - 1, n):
        i = min(int(x), m - 2); t = x - i
        p0, p1, p2, p3 = K[max(i - 1, 0)], K[i], K[i + 1], K[min(i + 2, m - 1)]
        out.append(.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return np.array(out)


def lock(K, wide, thick, seed, waves=0., amp=.0, phase=0., n=26, m=7, tip=.25, start=.75, normal=None, point=None):
    """K: rows (direction from the centre as x, y, z, distance from the centre) or, with point, plain points. A lock is broad, round on top and grooved."""
    if not near():
        n, m = max(7, n * 5 // 12), 3
    S = spline(K, n)
    if point is None:
        P = np.array([C0 + unit(s[:3]) * s[3] if s[1] > 0 else C0 + np.array((0, s[1], 0)) + unit((s[0], 0, s[2])) * s[3] for s in S])
        N = np.array([unit(s[:3] * ((1, 1, 1) if s[1] > 0 else (1, 0, 1))) for s in S])
    else:
        P = S[:, :3]; N = np.array([unit(p - point) for p in P])
    run = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))))
    V, uv, fo = [], [], []
    for i in range(n):
        u = i / (n - 1)
        d = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        nn = unit(N[i] - d * (N[i] @ d)); s = np.cross(nn, d)
        k = (start + (1 - start) * smooth(0, .22, u)) * (1 - (1 - tip) * smooth(.72, 1, u) ** 1.4)
        w = wide * k
        ph = tau * run[i] * waves + phase
        lift = amp * sin(ph) * smooth(.0, .18, u)
        side = amp * .9 * cos(ph) * smooth(.0, .18, u)
        for j in range(m):
            v = 2 * j / (m - 1) - 1
            dome = sqrt(max(0., 1 - v * v * .98))
            groove = .10 * cos(v * 9.4 + seed) if m > 3 else 0
            V.append(P[i] + s * (v * w + side) + nn * (thick * k * (dome * (1 + groove) - .35) + lift))
            uv.append((v * wide + seed, run[i])); fo.append(.30 + .70 * dome + .5 * sin(ph) * (amp > 0))
    b.emit(V, grid(n, m), 'hair', uv=uv, extra=(seed * 7.31) % 1., fold=fo, crease=88, hint=None)
    A = b.parts[-1]
    # Outward: away from the head.
    t = A['idx'].reshape(-1, 3); r = A['rows']
    g = np.cross(r[t[:, 1], :3] - r[t[:, 0], :3], r[t[:, 2], :3] - r[t[:, 0], :3])
    if (np.einsum('ij,ij->i', g, r[t].mean(1)[:, :3] - (C0 if point is None else point)) < 0).mean() > .5:
        A['idx'] = t[:, ::-1].reshape(-1); r[:, 3:6] *= -1


def dirn(az, el, R):
    """az from the front to +x, el above the middle in degrees (or, below it, metres down), distance."""
    az = radians(az)
    if el >= 0:
        g = radians(el)
        return (cos(g) * sin(az), sin(g), cos(g) * cos(az), R)
    return (sin(az), el, cos(az), R)


def hair():
    """Deep parting on her left; waves across the brow and down the right cheek; the left side is swept back under the rose;
    a rolled knot behind, above the lamp on the neck. All of it is on the upper head, so it goes with every word."""
    b.state['socket'] = 'Head Top'
    plain, b.brow = b.brow, lambda a: max(plain(a), 1.592 - .02 * smooth(.45, .75, abs(a))) if abs(a) < .75 else plain(a)
    e.cap('hair', None, fat=.012)
    b.brow = plain
    R = HR + .020
    # From the parting over to +x: back to front, so that each lies on the one behind it.
    ends = [(176, -.115, .300), (156, -.118, .302), (136, -.122, .306), (116, -.150, .312), (99, -.195, .322), (84, -.225, .330), (69, -.235, .326)]
    for i, (az, lo, r) in enumerate(ends):
        u = i / (len(ends) - 1)
        px, pz = -.42 - .10 * u, -.42 + .98 * u                   # where it leaves the parting (a direction, y up)
        up = unit((px, 1.05, pz))
        side = az
        K = [(*up, R + .004), ]
        topaz = np.degrees(atan2(.35, pz * .9))
        K += [dirn(topaz * .55 + side * .45, 58, R + .022 + .012 * u), dirn(topaz * .16 + side * .84, 31, R + .030 + .012 * u), dirn(side, 6, r - .012), dirn(side + 1, lo * .55, r), dirn(side + 3, lo, r + .006)]
        if az < 110:
            K.append(dirn(side + 13, lo - .012, r + .040))      # the ends turn out and up
            K.append(dirn(side + 20, lo + .024, r + .052))
        lock(K, .072 - .004 * (i > 4), .040, 1.3 + i * 2.17, waves=5.4, amp=.0125, phase=.6 + .25 * i, n=34)
    # From the end of the parting down the back.
    for i, (x, az, lo) in enumerate(((-.62, -158, -.112), (-.44, -172, -.108), (-.26, 172, -.108), (-.06, 160, -.110))):
        lock([(*unit((-.42 - .05 * (i < 2) + .05 * (i > 1), 1.0, -.12)), R + .012), (*unit((x * .85, .86, -.55)), R + .026), (*unit((x * .75, .46, -.90)), R + .026), dirn(az, 2, .292), dirn(az, lo, .296)],
             .066, .038, 61.3 + i * 2.71, waves=5.4, amp=.010, phase=.9 + .3 * i, n=26)
    # The wave over the brow, highest at the parting.
    lock([(*unit((-.46, .92, .66)), R + .010), (*unit((-.16, .86, .80)), R + .044), dirn(18, 34, R + .048), dirn(44, 25, R + .040), dirn(64, 10, R + .042), dirn(72, -.06, .312), dirn(75, -.150, .330), dirn(82, -.205, .356), dirn(93, -.196, .374)],
         .068, .046, 21.7, waves=5.4, amp=.013, phase=1.9, n=38, tip=.3)
    # Its short answer over the other temple, tucked under the rose.
    lock([(*unit((-.40, .95, .64)), R + .010), (*unit((-.40, .74, .84)), R + .036), dirn(-46, 30, R + .036), dirn(-66, 14, R + .036), dirn(-77, -.02, .300), dirn(-83, -.10, .304), dirn(-92, -.14, .318)],
         .056, .040, 25.9, waves=5.4, amp=.010, phase=.4, n=30, tip=.3)
    # The other side, back from the temple.
    for i, (az, lo, r) in enumerate(((-168, -.112, .298), (-146, -.114, .300), (-124, -.116, .304), (-103, -.125, .306), (-84, -.135, .302))):
        u = i / 4
        up = unit((-.50 - .10 * u, 1.0, -.36 + .82 * u))
        lock([(*up, R + .004), dirn(-60 - 14 * (1 - u) - 40 * (1 - u), 50, R + .016), dirn(az * .55 - 32, 28, R + .020), dirn(az, 3, r - .010), dirn(az - 3, lo, r), dirn(az - 12, lo - .008, r + .022)],
             .066, .036, 31.1 + i * 1.93, waves=5.4, amp=.010, phase=.2 + .3 * i, n=28)
    # The knot: a rolled shell, wound.
    K0 = np.array((.012, 1.462, -.318))
    for j, (r0, turns, z, w) in enumerate(((.078, .98, 0., .046), (.040, .96, -.030, .038))):
        P = [K0 + (r0 * cos(t) * 1.12, r0 * sin(t) * .92, z + .012 * sin(t * 2)) for t in np.linspace(pi * .5 + j, pi * .5 + j + tau * turns, 9)]
        lock([(*p, 0) for p in P], w, .040, 47.7 + j * 3.1, waves=0, n=24, tip=.7, point=K0 + (0, 0, .06))
    ball(tuple(K0 + (0, .0, -.034)), .030, 'hair', seg=10, squash=(1, 1, .8), extra=.4)
    if near():
        for x, y in ((-.075, .045), (.082, -.030), (-.02, -.082)):
            ball(tuple(K0 + (x, y, -.044)), .0105, 'pearl', seg=8)


def lashes():
    b.state['socket'] = 'Head Top'
    for s in (-1, 1):
        E = np.array((s * .1215, 1.473, .166))
        rim = lambda q, r, z: E + np.array((s * sin(q) * r, cos(q) * r, z))
        tube([rim(q, .1215, .034) for q in np.linspace(-.85, 1.62, 15)], lambda t: .0045 + .0055 * t, 'lash', seg=5)
        for i in range(9 if near() else 5):
            t = i / (8 if near() else 4)
            q = -.50 + 2.05 * t
            l = .034 + .046 * t ** 1.2 - .012 * (t > .95)
            o = rim(q, 1, 0) - E
            P = [rim(q, .120, .034), rim(q + .05, .120 + l * .50, .062), rim(q + .20, .120 + l, .066 - .012 * t)]
            blade(spline(P, 5), lambda u: .0072 * (1 - u) + .0012, .005, 'lash', normal=(0, 0, 1))


def plume(root, K, wide, seed, count=52, finish='plume'):
    """An ostrich feather: a bending quill and separate barbs that droop."""
    root = np.array(root, float)
    S = spline([root + np.array(k) for k in K], 25)
    run = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(S, axis=0), axis=1)))); run /= run[-1]
    at = lambda u: np.array([np.interp(u, run, S[:, k]) for k in range(3)])
    kw = dict(motion=PLUME, pivot=tuple(root), axis=(0, 1, 0))
    rib = [at(u) for u in np.linspace(0, .97, 11)]
    tube(rib, lambda t: .0056 * (1 - t) + .0018, finish, seg=4, **kw)
    R = b.parts[-1]['rows']
    for r in R:
        r[12] = float(np.linspace(0, .97, 11)[np.linalg.norm(np.array(rib) - r[:3], axis=1).argmin()]); r[15] = .9; r[14] = .5; r[16] = seed
    V, F, uv, W, E, N = [], [], [], [], [], []
    count = count if near() else count // 2
    rng = np.random.default_rng(int(seed * 100))
    for q in (-1, 1):
        for i in range(count):
            u = .10 + .90 * (i + rng.uniform(-.3, .3)) / count
            p, d = at(u), unit(at(min(1, u + .02)) - at(u - .02))
            flatway = unit(np.cross(d, (.75 * sin(seed * 2.1), .15, 1.)))       # the feather's plane faces the front and back
            nn = np.cross(d, flatway)
            l = wide * sin(pi * min(1., .16 + u * .72)) ** .8 * rng.uniform(.82, 1.1) * (1 if u < .9 else .75)
            way = unit(flatway * q * (1.05 - .55 * u) + d * (.55 + .5 * u))
            w = .0075 if near() else .0165
            m = len(V)
            for j, t in enumerate((0, .55, 1.)):
                c = p + way * l * t + np.array((0, -.42 * l * t * t, 0)) + nn * (.10 * l * sin(i * 1.7) * t)
                k = w * (1, .85, .10)[j]
                V += [c - d * k, c + d * k]
                uv += [(t, u), (t, u)]; W += [u + .25 * t * (.3 + .7 * u)] * 2; E += [.45 + .55 * t] * 2
            F += [(m, m + 1, m + 3, m + 2), (m + 2, m + 3, m + 5, m + 4)]
    b.emit(V, F, finish, uv=uv, weight=W, extra=E, fold=[seed] * len(V), crease=89, **kw)


def rose(M, r):
    """Petals in five turns, tight in the middle."""
    k = 1. if near() else .6
    for turn, (n, long, wide, cup, open_, z) in enumerate(((6, 1.0, .62, .30, .98, -.10), (6, .92, .58, .42, .80, .02), (5, .78, .52, .55, .58, .10), (4, .60, .44, .62, .34, .16), (3, .44, .34, .60, .12, .20))):
        for i in range(n if near() or turn < 3 else 2):
            a = turn * .9 + tau * i / n
            o = np.array((sin(a), cos(a), 0.))
            up = o * sin(open_ * pi / 2) + np.array((0, 0, 1.)) * cos(open_ * pi / 2)
            F = np.eye(4)
            F[:3, 1] = up; F[:3, 2] = unit(np.array((0, 0, 1.)) * sin(open_ * pi / 2) - o * cos(open_ * pi / 2))
            F[:3, 0] = np.cross(F[:3, 1], F[:3, 2]); F[:3, 3] = o * r * (.16 - .02 * turn) + np.array((0, 0, r * z + .0015 * (i % 2)))
            petal(M @ F, long * r, wide * r, cup, 'rose', dark=turn / 4)


def fascinator():
    b.state['socket'] = 'Head Top'
    # On her left, above the temple: the feathers fan up and back, the rose lies on their root.
    root = np.array((-.196, 1.640, .050))
    o = unit((-.72, .50, .48))
    for K, w, s in ((((0, 0, 0), (-.03, .12, -.03), (-.01, .26, -.07), (.09, .37, -.10), (.21, .385, -.12)), .072, 1.),
                    (((0, 0, 0), (-.06, .12, -.04), (-.08, .27, -.08), (-.03, .40, -.12), (.07, .455, -.15)), .075, 2.),
                    (((0, 0, 0), (-.09, .10, -.05), (-.15, .23, -.09), (-.16, .36, -.13), (-.10, .44, -.17)), .072, 3.),
                    (((0, 0, 0), (-.11, .06, -.06), (-.20, .15, -.10), (-.26, .25, -.13), (-.26, .34, -.16)), .066, 4.),
                    (((0, 0, 0), (-.10, .01, -.07), (-.20, .05, -.12), (-.29, .09, -.16), (-.35, .08, -.19)), .060, 5.),
                    (((0, 0, 0), (-.08, -.04, -.07), (-.17, -.06, -.13), (-.25, -.12, -.17), (-.29, -.20, -.19)), .054, 6.)):
        plume(root, K, w, s)
    M = frame(root + o * .030, o)
    for a, l in ((2.2, .105), (3.7, .095), (4.9, .090)):
        L = frame((sin(a) * .055, cos(a) * .055, -.004), (sin(a) * .3, cos(a) * .3, 1), (sin(a), cos(a), 0))
        petal(M @ L, l, .034, -.12, 'roseleaf', blunt=0, dark=.4)
    rose(M, .096)
    # Two strings of stones hang from under it.
    for dx, l in ((-.030, .155), (.006, .110)):
        p = root + o * .020 + np.array((dx - .030, -.070, .012))
        drop(p, l)


def earrings():
    b.state['socket'] = 'Head Top'
    drop((-.292, 1.372, .070), .105, k=1.15)
    drop((.352, 1.372, .110), .105, k=1.15) if False else None


@dressed
def lady():
    gown(); sash(); stole(); lady_limbs(); hair(); lashes(); fascinator(); earrings()
