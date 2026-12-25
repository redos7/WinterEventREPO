"""The angel and the demon (host_suits.py builds them). Surfaces and movement: Authoring/HostSuitShader/Assets/Wings.cginc.

A wing is modelled half open, in the plane behind the back. The shader opens it, beats it and folds it about three joints:
the shoulder S, the wrist W, and the root of each feather (or finger). Every point says how much of each it takes:
weight = how far along its feather, extra = how far its feather fans out, fold = 0 on the arm .. 1 on the hand.
"""
from math import pi, tau, sin, cos, sqrt, atan2, radians, exp
import numpy as np
import brass_suit as b
import estate_suits as e
from brass_suit import unit, frame, lathe, ball, tube, band, circle, blade, loft, smooth, grid, gem, sg
from estate_suits import Cloth, near, shift, CLOAK, spiral, pelt

FEATHER, GOLDWORK, SILK, LAVA, SKIN, TORN, EMBER, HORN, STONE = range(30, 39)
HALO, LIGHT, FLAME = range(40, 43)
WING, TAIL, FLOAT, LICK = range(10, 14)
b.F.update({
    # the last number of a feather is its layer: 0 the long ones, 1 those over them, 2 the small ones, 3 the down on the arm
    'a_f0': ('f3f1f4', 0., .3, FEATHER, 0), 'a_f1': ('faf6f2', 0., .3, FEATHER, 1), 'a_f2': ('fffcf7', 0., .3, FEATHER, 2), 'a_f3': ('ffffff', 0., .3, FEATHER, 3),
    'a_gold': ('f2bd4c', 1., .74, 0, 0), 'a_pale': ('f7d98c', 1., .72, 0, 0), 'a_work': ('f2bd4c', 1., .70, GOLDWORK, 0), 'a_deep': ('c98a2c', 1., .6, 0, 0),
    'a_silk': ('f7f3ea', 0., .45, SILK, 1), 'a_line': ('e6d3a4', 0., .35, SILK, 0), 'a_boot': ('efe9dd', 0., .55, 0, 0), 'a_stone': ('bfe6ff', 0., .95, STONE, 0),
    'a_halo': ('ffd35a', 0., .5, HALO, 1), 'a_ray': ('ffe08a', 0., .5, HALO, 2), 'a_light': ('ffb648', 0., .5, LIGHT, 1),
    'd_plate': ('2b242a', 0., .62, LAVA, 0), 'd_edge': ('4a3a38', 1., .62, 0, 0), 'd_trim': ('c98436', 1., .66, 0, 0), 'd_cloth': ('17131a', 0., .35, 0, 1),
    'd_skin': ('2a1a26', 0., .45, SKIN, 0), 'd_bone': ('2e252c', 0., .55, HORN, 0), 'd_horn': ('30272c', 0., .6, HORN, 1), 'd_cape': ('9c1226', 0., .3, TORN, 1), 'd_line': ('3a0a14', 0., .3, TORN, 0),
    'd_ember': ('ff7a1c', 0., .5, EMBER, 0), 'd_stone': ('ff6a14', 0., .9, EMBER, 1), 'd_tail': ('2c2329', 0., .6, HORN, 2), 'd_belt': ('6b2320', 0., .5, 0, 0), 'd_flame': ('ff8a22', 0., .5, FLAME, 0),
})
e.SEE_THROUGH |= {'a_halo', 'a_ray', 'a_light', 'd_flame'}
S = np.array((.115, 1.105, -.372))                 # both suits; the shader has the same (Wings.cginc)
W = np.array((.510, 1.500, -.430))


def back(x):
    """How far behind the wing lies: it sweeps back from the shoulder and comes forward again at its end."""
    u = min(1.4, max(0., (x - .115) / .64))
    return -.372 - .095 * sin(min(1., u) * pi * .62) + .10 * max(0., u - .75)


def bez(P, n):
    P = np.array(P, float)
    out = []
    for t in np.linspace(0, 1, n):
        Q = P
        while len(Q) > 1:
            Q = Q[:-1] * (1 - t) + Q[1:] * t
        out.append(Q[0])
    return np.array(out)


def along(P, t):
    """A point at a share of the length."""
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    return np.array([np.interp(t * d[-1], d, P[:, i]) for i in range(P.shape[1])])


# ---- feathers
ARM = bez([(.115, 1.105), (.190, 1.300), (.345, 1.540), (.510, 1.500)], 24)
HAND = bez([(.510, 1.500), (.645, 1.490), (.745, 1.370), (.765, 1.230)], 24)


def feather(side, root, angle, long, wide, finish, z, own, outer, bend=.0, tip=.62):
    """root on the wing (x, y); angle outward from straight down; z behind (-) or before (+) the plane."""
    n, m = (7, 3 if finish == 'a_light' else 5) if near() else (4, 3)
    d = np.array((sin(angle), -cos(angle)))
    s = np.array((cos(angle), sin(angle)))
    V, uv, w = [], [], []
    for i in range(n):
        u = i / (n - 1)
        # A narrow foot, broad past the middle, then a blunt point.
        k = wide * (.42 + .58 * smooth(0, .40, u)) * (1 if u < tip else sqrt(max(0., 1 - ((u - tip) / (1 - tip)) ** 2.1)))
        k = max(k, .0015)
        for j in range(m):
            v = 2 * j / (m - 1) - 1
            q = root + d * long * u + s * (k * (v + .10 * sin(u * pi)) + bend * long * u * u)
            zz = back(q[0]) + z * (1 + .5 * u) + np.sign(z or 1) * .010 * (1 - v * v) * (1 - .6 * u)
            V.append((side * q[0], q[1], zz))
            uv.append((v, u))
            w.append(u)
    f = grid(n, m)
    A = np.array(V)
    g = f[len(f) // 2]
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] * (z or 1) < 0:
        f = [x[::-1] for x in f]
    b.emit(V, f, finish, uv=uv, weight=w, extra=own, fold=[outer] * len(V), crease=80, motion=WING, pivot=(side * root[0], root[1], back(root[0])), axis=(side * d[0], d[1], 0))


def spine(side, P, r, finish, own, outer, z=0., seg=8, uvx=0.):
    """A round bone along points (x, y) of the wing."""
    P = np.array(P, float)
    if not near():
        i = np.unique(np.linspace(0, len(P) - 1, max(4, len(P) // 2)).round().astype(int))
        P, seg = P[i], 5
        own, outer = ([np.asarray(q)[i] if hasattr(q, '__len__') else q for q in (own, outer)])
    n = len(P)
    V, uv, ex, fo, w = [], [], [], [], []
    for i in range(n):
        t = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        s = np.array((t[1], -t[0]))
        k = r(i / (n - 1)) if callable(r) else r
        for j in range(seg):
            a = tau * j / seg
            q = P[i] + s * k * cos(a)
            V.append((side * q[0], q[1], back(P[i][0]) + z + k * sin(a)))
            uv.append((uvx, i / (n - 1)))
            ex.append(own[i] if hasattr(own, '__len__') else own)
            fo.append(outer[i] if hasattr(outer, '__len__') else outer)
            w.append(0.)
    f = grid(n, seg, True) + [tuple(range(seg)), tuple(range((n - 1) * seg, n * seg))]
    A = np.array(V)
    g = f[len(f) // 2]
    c = A[(g[0] // seg) * seg:(g[0] // seg) * seg + seg].mean(0)
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]]) @ (A[list(g)].mean(0) - c) < 0:
        f = [x[::-1] for x in f]
    b.emit(V, f, finish, uv=uv, weight=w, extra=ex, fold=fo, crease=70, motion=WING, pivot=(side * W[0], W[1], back(W[0])), axis=(0, 1, 0))


def feathers(side):
    many = near()
    # The long ones of the hand, then those of the arm: one fan, shorter and steeper towards the body.
    long_ = 10 if many else 7
    for i in range(long_):
        t = i / (long_ - 1)
        root = along(HAND, 1 - t * .96)
        for face in (-1, 1):                                       # light lies on them, under those above
            feather(side, root, radians(8 - 4 * t), .66 - .10 * t, .066, 'a_light', face * .0125, 1 - .52 * t, 1., -.08)
        feather(side, root, radians(8 - 4 * t), .840 - .075 * t - .10 * t * t, .058, 'a_f0', (.004 if i % 2 else -.004), 1 - .52 * t, 1., -.10 + .05 * t)
    short = 8 if many else 5
    for i in range(short):
        t = i / (short - 1)
        root = along(ARM, .97 - .80 * t)
        for face in (-1, 1):
            feather(side, root, radians(5 - 3 * t), .56 - .165 * t, .068, 'a_light', face * .0125, .46 - .42 * t, .55 * (1 - t), -.04)
        feather(side, root, radians(5 - 3 * t), .640 - .185 * t, .062, 'a_f0', (.004 if i % 2 else -.004), .46 - .42 * t, .55 * (1 - t), -.04)
    whole = np.r_[ARM, HAND[1:]]
    joint = 24 / 47
    for face in (-1, 1):
        for layer, count, reach, wide, off in ((1, 14, .400, .052, .017), (2, 16, .225, .044, .030), (3, 17, .110, .036, .041)):
            if not many:
                count = count * 5 // 9
            for i in range(count):
                t = .985 - .91 * i / (count - 1)
                root = along(whole, t)
                out = smooth(joint - .12, joint + .16, t)
                k = .62 + .38 * smooth(0, .75, t)
                own = (.46 + .54 * (t - joint) / (1 - joint)) if t > joint else .46 * t / joint
                # (Over the wrist the foremost ones lie outward, along the edge.)
                feather(side, root, radians(2 + 12 * t + 16 * smooth(.80, 1, t)), reach * k * (1 - .22 * (t > .9)), wide, f'a_f{layer}', face * (off + .003 * (i % 2)), own, out, -.05)
    n = len(whole)
    T = np.linspace(0, 1, n)
    spine(side, whole, lambda t: .046 - .020 * t, 'a_f3', [(.46 + .54 * (t - joint) / (1 - joint)) * .55 if t > joint else .0 for t in T], [smooth(joint - .12, joint + .16, t) for t in T])


# ---- plates that lie on the body
def plate(outline, finish, rim, r0, bulge, rows=7, cols=15, at=0., rim_r=.0105, ridge=0.):
    """A shell on the trunk. outline(p) -> (low, high), p -1..1 across; angle = at + p * span."""
    span, low, high = outline
    if not near():
        rows, cols = 4, 9

    def put(p, u, off=0.):
        a = at + p * span
        y = low(p) + (high(p) - low(p)) * u
        r = r0 + bulge * (1 - p * p) ** .5 * sin(pi * min(1, .15 + .75 * u)) + ridge * max(0., 1 - abs(p) * 5) + off
        return np.array((r * sin(a), y, r * cos(a)))
    V = [put(2 * j / (cols - 1) - 1, i / (rows - 1)) for i in range(rows) for j in range(cols)]
    uv = [(2 * j / (cols - 1) - 1, i / (rows - 1)) for i in range(rows) for j in range(cols)]
    b.emit(V, grid(rows, cols), finish, uv=uv, hint=(0, .9, 0), crease=50, extra=1.)
    ps = np.linspace(-1, 1, cols * 2 - 1)
    us = np.linspace(0, 1, rows)
    P = [put(p, 0, .002) for p in ps] + [put(1, u, .002) for u in us[1:]] + [put(p, 1, .002) for p in ps[::-1][1:]] + [put(-1, u, .002) for u in us[::-1][1:]]
    tube(P, rim_r, rim, seg=6, cap=False, up=(0, .3, 1))
    return put


def shoulder(side, finish, rim, scale=1., y=1.165, tilt=.45, point=.0, rows=5, cols=11, rim_r=.0105):
    """A shell over the shoulder, longest outward."""
    if not near():
        rows, cols = 3, 7
    c = np.array((side * .245, y, 0))

    def put(p, u):
        a = p * radians(104)                                         # round from front to back, 0 = straight out
        long = (.165 + point * max(0, 1 - abs(p) * 1.9) + .012 * cos(p * pi * 3)) * scale
        d = long * u
        out = np.array((side * cos(a), 0, sin(a) * 1.10))
        drop = -.012 + .125 * tilt * u * u * max(.25, cos(a))
        return c + out * (.055 * (1 - u) * 0 + d + .012) + np.array((0, .066 * cos(u * pi * .5) * scale - drop, 0))
    V = [put(2 * j / (cols - 1) - 1, i / (rows - 1)) for i in range(rows) for j in range(cols)]
    uv = [(2 * j / (cols - 1) - 1, i / (rows - 1)) for i in range(rows) for j in range(cols)]
    b.emit(V, grid(rows, cols), finish, uv=uv, hint=tuple(c + (0, -.20, 0)), crease=60, extra=1.)
    tube([put(p, 1.) for p in np.linspace(-1, 1, cols * 2 - 1)], rim_r, rim, seg=6, up=(0, 1, 0))
    return put


def piece(cloth, p0, p1, finish, lining, end=lambda p: 1., cols=45, torn=False):
    """A part of a gown, from p0 to p1 across. A torn one knows how far each point is from its edges, a whole one is hemmed."""
    n, rows = (cols, 13) if near() else (max(5, cols * 2 // 5), 7)
    for off, fin, inside in ((.005, finish, False), (-.005, lining, True)):
        V, uv, w, ed, fo = [], [], [], [], []
        for i in range(rows):
            for j in range(n):
                p = p0 + (p1 - p0) * j / (n - 1)
                t = .02 + (end(p) - .02) * (i / (rows - 1)) ** .9
                q = cloth(p, t)
                V.append(q + unit((q[0], 0, q[2])) * off)
                mx, my = cloth.metres(p, t)
                uv.append((p * mx, q[1]))
                w.append(t)
                ed.append(min((end(p) - t) * my, min(abs(p - p0), abs(p1 - p)) * mx + (.5 if t < .2 else .02)) if torn else .9)
                fo.append(cloth.fold(p) * min(1., cloth.deep(p, t) / .03))
        f = grid(rows, n)
        A = np.array(V)
        g = f[len(f) // 2]
        c = A[list(g)].mean(0)
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]]) @ (c[0], 0, c[2]) < 0) != inside:
            f = [x[::-1] for x in f]
        b.emit(V, f, fin, uv=uv, weight=w, extra=ed, fold=fo, crease=88, motion=CLOAK)


def border(cloth, p0, p1, finish, r, inset, w):
    """A cord round its edge and a line inside it."""
    k = max(9, int(abs(p1 - p0) * 48)) if near() else max(5, int(abs(p1 - p0) * 20))
    T = np.linspace(.03, 1, 13)
    cloth.tubes([(p0, t) for t in T] + [(p, 1.) for p in np.linspace(p0, p1, k)[1:]] + [(p1, t) for t in T[::-1][1:]], r, finish, 6, off=.004)
    s = np.sign(p1 - p0)
    a, c = p0 + s * inset, p1 - s * inset
    T = np.linspace(.05, .925, 13)
    cloth.thread([(a, t) for t in T] + [(p, .925) for p in np.linspace(a, c, k)[1:]] + [(c, t) for t in T[::-1][1:]], w, finish, off=.007)


def curl(cloth, p, t, way, size, finish, w=.0085, turns=1.15, up=1, start=0.):
    mp, mt = cloth.metres(p, t)
    path = [(p + x * way * size / mp, t - up * y * size / mt) for x, y in spiral((0, 0), 1., turns, 1, start)]
    cloth.thread([(min(.97, max(-.97, q)), min(.99, max(.05, r))) for q, r in path[::-1]], lambda k: w * (.55 + .45 * k), finish, off=.007)


def curve(cloth, P, finish, w, n=16):
    cloth.thread([tuple(q) for q in bez(P, n if near() else 7)], w, finish, off=.007)


def torso(finish, belt, rim):
    lathe([(.200, .584), (.306, .590), (.318, .640), (.314, .76), (.318, .90), (.318, 1.05), (.310, 1.16), (.285, 1.215), (.240, 1.238)], finish, seg=44, crease=70, extra=1.)
    lathe([(.316, .700), (.334, .704), (.338, .722), (.334, .742), (.316, .748)], belt, seg=44, crease=30)
    for y in (.700, .748):
        lathe([(.318, y - .010), (.337, y - .006), (.337, y + .006), (.318, y + .010)], rim, seg=44, crease=30)


def skirt(finish, rim, low=.40, top=.700, folds=18, r0=.318, flare=.095, point=0.):
    n = (folds * 6) if near() else folds * 2
    V, uv, w, fo = [], [], [], []
    rows = 5 if near() else 3
    ys = []
    for i in range(rows):
        t = i / (rows - 1)
        for j in range(n):
            a = tau * j / n
            f = 2 * abs(cos(a * folds / 2)) ** .8 - 1
            y1 = low - point * max(0, cos(a)) ** 6
            r = r0 + flare * t + .013 * t * f
            V.append((r * sin(a), top + (y1 - top) * t, r * cos(a)))
            uv.append((a * .33, top + (y1 - top) * t))
            w.append(.10 + .26 * t)
            fo.append(f * min(1, t * 2))
    b.emit(V, grid(rows, n, True), finish, uv=uv, weight=w, extra=1., fold=fo, crease=80, motion=CLOAK, hint=(0, .6, 0))
    P = [V[(rows - 1) * n + j] for j in range(n)]
    tube(P + [P[0]], .0095, rim, seg=5, cap=False, up=(0, 1, 0), motion=CLOAK, ratio=.36)


def limb(s, name, sleeve, trim, long, puff=.0, cuff=True):
    b.state['socket'] = name
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0))
    d = unit(tip - top)
    M = np.eye(4)
    M[:3, 1], M[:3, 2] = -d, (0, 0, 1)
    M[:3, 0] = np.cross(M[:3, 1], M[:3, 2])
    M[:3, 3] = top
    lathe([(.060, -long + .008), (.096 + puff, -long), (.094 + puff * .7, -long * .62), (.090, -.10), (.086, -.02), (.064, .05)], sleeve, M, seg=22, crease=70, extra=1.)
    if cuff:
        lathe([(.060, -long - .016), (.098 + puff, -long - .018), (.107 + puff, -long - .006), (.107 + puff, -long + .022), (.096 + puff, -long + .032)], trim, M, seg=22, crease=30)
    return M


def greave(s, name, boot, trim, sole, top=.30):
    b.state['socket'] = name
    X = s * .1292
    loft([(0, .082, .138, .032), (.005, .094, .156, .034), (.030, .094, .156, .034), (.036, .084, .146, .033)], sole, X)
    loft([(.034, .086, .146, .033), (.060, .090, .142, .030), (.092, .086, .122, .020), (.122, .080, .098, .007), (.160, .080, .088, .001), (.250, .092, .094, 0), (top + .01, .102, .104, 0)], boot, X, crease=60, extra=1.)
    # A cuff that comes to a point in front.
    n = sg(24)
    V, uv = [], []
    for lv, (k, r) in enumerate(((.0, .098), (.0, .114), (1., .112), (1.06, .100))):
        for j in range(n):
            a = tau * j / n
            V.append((X + r * sin(a), top + .018 - k * (.040 + .060 * max(0, cos(a)) ** 5), r * cos(a)))
            uv.append((a, lv))
    b.emit(V, [f[::-1] for f in grid(4, n, True)], trim, uv=uv, hint=(X, top - .02, 0), crease=40)
    return X


def on_skull(points, r, finish, off=.004, seg=6, **k):
    """A raised line on the head. points: (azimuth from behind, height)."""
    P = []
    for a, y in points:
        q = b.globe_r(min(y, 1.722), abs(a)) - .0075 + off
        P.append((q * sin(a), y, -q * cos(a)))
    tube(P, r, finish, seg=seg, up=(0, 0, -1), **k)


# ==== 1. The angel
ROBE = Cloth(lambda t: radians(149 - 6 * t),
             lambda a, t: .322 + .024 * smooth(0, .15, t) + .030 * t + .075 * t ** 2 + .020 * sin(a) ** 2 * t,
             lambda p: .315 + .055 * smooth(.62, 1, abs(p)) - .030 * smooth(.30, .0, abs(p)), 9,
             lambda p, t: (.004 + .026 * t ** 1.3) * (1 - .80 * smooth(.40, .22, abs(p))), turn=.015)


def laurel(s):
    """A branch of gold leaves behind each cheek, rising to a point."""
    P = bez([(s * .262, 1.395, -.050), (s * .345, 1.450, -.070), (s * .345, 1.600, -.070), (s * .235, 1.755, -.050)], 16)
    tube(P, .0085, 'a_gold', seg=6)
    k = 6 if near() else 4
    for i in range(k):
        t = .06 + .80 * i / (k - 1)
        q = along(P, t)
        d = unit(along(P, min(1, t + .06)) - along(P, max(0, t - .06)))
        o = unit(np.cross(d, (0, 0, 1))) * s
        for w in (-1, 1):
            way = unit(d * .95 + o * w * .72 * (1 - .4 * t))
            size = .098 * (1 - .22 * t)
            blade([q, q + way * size * .5 + (0, 0, .004), q + way * size], lambda u: (.006, .0235, .002)[int(round(u * 2))], .009, 'a_gold' if w > 0 else 'a_pale', normal=(s * .35, 0, 1))
    d = unit(P[-1] - P[-3])
    blade([P[-1] - d * .01, P[-1] + d * .045, P[-1] + d * .095], lambda u: (.006, .022, .002)[int(round(u * 2))], .009, 'a_gold', normal=(s * .35, 0, 1))


HALO_AT = np.array((0, 1.925, -.045))


def halo():
    M = frame(HALO_AT, (0, 1, .52), (0, 0, 1))
    k = dict(motion=FLOAT, pivot=(0, 0, 0), axis=(0, 0, 1))
    r = .185
    n = 40 if near() else 24
    # The ring: a bright core, and round it a sheath of light one sees through.
    tube([(r * sin(tau * i / n), r * cos(tau * i / n), 0) for i in range(n + 1)], .0125, 'a_core', M, seg=8, cap=False, up=(0, 0, 1), **k)
    tube([(r * sin(tau * i / n), r * cos(tau * i / n), 0) for i in range(n + 1)], .040, 'a_halo', M, seg=8, cap=False, up=(0, 0, 1), **k)
    for i in range(12):
        a = tau * i / 12
        o = np.array((sin(a), cos(a), 0))
        long = .170 if i % 3 == 0 else .105
        P = [o * (r + .020), o * (r + .020 + long * .30), o * (r + .020 + long)]
        blade(P, lambda u: (.006, .0150, .0012)[int(round(u * 2))], .0085, 'a_core', M, **k)
        tube([o * (r + .010), o * (r + .02 + long * .5), o * (r + .02 + long * 1.10)], lambda u: .026 * (1 - .8 * u), 'a_ray', M, seg=6, up=(0, 0, 1), **k)


def angel():
    b.F['a_core'] = ('ffdf86', 0., .5, EMBER, 2)
    many = near()
    b.state['socket'] = 'Head Top'
    laurel(-1), laurel(1)
    halo()
    # Behind the head: a gold star in a wreath of curls on the bare metal.
    for s in (-1, 1):
        on_skull([(s * a, 1.392 + .030 * sin((a - .10) * 2.0)) for a in np.linspace(.02, 1.55, 18)], .0095, 'a_gold')
        for a0, y0, r, way, turns in ((.40, 1.500, .062, 1, 1.2), (.82, 1.485, .050, -1, 1.2), (.30, 1.612, .044, -1, 1.1)):
            on_skull([(s * (a0 + x * way / .24), y0 + y) for x, y in spiral((0, 0), r, turns, 1, -pi / 2)][::-1], lambda u: .0048 + .0042 * u, 'a_gold')
        on_skull([(s * (.02 + .38 * sin(u * pi * .5)), 1.455 + .185 * u - .05 * sin(u * pi)) for u in np.linspace(0, 1, 9)], .0065, 'a_pale')
    J = frame((0, 1.545, -.2555), (0, .28, -1))
    for i in range(8):
        a = tau * i / 8
        o = np.array((sin(a), cos(a), 0))
        blade([o * .012, o * .040, o * (.105 if i % 4 == 0 else .078 if i % 2 == 0 else .056)], lambda u: (.007, .0165, .002)[int(round(u * 2))], .011, 'a_gold', J, both=False)
    gem(J, .026, .032, .020, rim=.009, finish='a_stone')

    b.state['socket'] = 'Body Top'
    torso('a_silk', 'a_work', 'a_gold')
    skirt('a_silk', 'a_gold', point=.045)
    # The breastplate, its point below the belt's edge, a star on it.
    put = plate((radians(58), lambda p: .775 + .175 * abs(p) ** 1.25, lambda p: 1.185 - .050 * max(0, 1 - abs(p) * 2.2) ** 1.2), 'a_work', 'a_gold', .322, .036, ridge=.010)
    M = frame(tuple(put(0, .60) + (0, 0, .012)), (0, .10, 1))
    for i in range(16):
        a = tau * i / 16
        o = np.array((sin(a), cos(a), 0))
        long = .165 if i % 8 == 0 else .135 if i % 4 == 0 else .100 if i % 2 == 0 else .066
        blade([o * .026, o * (.026 + (long - .026) * .35), o * long], lambda u, k=.021 if i % 2 == 0 else .013: (k * .7, k, .002)[int(round(u * 2))], .014, 'a_gold' if i % 2 == 0 else 'a_pale', M, both=False)
    gem(M, .036, .046, .032, rim=.011, finish='a_stone')
    # The apron plate under the belt, with a stone.
    A = frame((0, .650, .372), (0, -.16, 1))
    out = [(0, -.110), (.052, -.030), (.066, .062), (0, .074), (-.066, .062), (-.052, -.030)]
    band(out, [(x * .74, y * .74) for x, y in out], -.010, .014, .005, 'a_gold', A)
    b.emit([(x * .78, y * .78, .002) for x, y in out] + [(0, 0, .010)], [(i, (i + 1) % 6, 6) for i in range(6)], 'a_work', A, hint=(0, 0, -.2), crease=10, uv=[(x * 8, y * 8) for x, y in out] + [(0, 0)])
    gem(A @ shift(0, .004, .010), .020, .028, .018, rim=.008, finish='a_stone')
    # The robe: a cape behind, and a panel before each shoulder; the arms come out between them.
    piece(ROBE, -.660, .660, 'a_silk', 'a_line', cols=79)
    border(ROBE, -.660, .660, 'a_gold', .0125, .045, .0070)
    for s in (-1, 1):
        piece(ROBE, s * .800, s * .985, 'a_silk', 'a_line', cols=13)
        border(ROBE, s * .800, s * .985, 'a_gold', .0115, .026, .0062)
    # Large embroidery: a branching tree on the back, a spray low on each front.
    w = .0115
    curve(ROBE, [(0, .885), (0, .80), (0, .72), (0, .66)], 'a_gold', lambda u: w * (1.1 - .3 * u), 8)
    e.leafed(ROBE, 0, .665, -.215, .034, 'a_gold', lift=.008, curl=.0, off=.008)
    ROBE.star(0, .375, .046, 'a_gold', 4)
    for s in (-1, 1):
        # A palmette: leaves opening upwards from one point, two volutes under it, a sprig on each side.
        for lean, long, wide in ((.42, .185, .028), (.95, .160, .025), (1.75, .125, .021)):
            e.leafed(ROBE, s * .012, .675, -long, wide, 'a_gold' if lean != .95 else 'a_pale', lift=.007, lean=-s * lean, curl=.0, off=.008)
        for t0, x, t1, k in ((.73, .200, .735, .040), (.83, .260, .850, .032)):
            curve(ROBE, [(0, t0), (s * x * .45, t0 + .055), (s * x * 1.05, t0 + .045), (s * x, t1 - .035)], 'a_gold', lambda u: w * (1 - .40 * u), 14)
            curl(ROBE, s * x * .90, t1 - .040, s, k, 'a_gold', w * .85)
        e.leafed(ROBE, s * .150, .790, -.085, .020, 'a_pale', lift=.006, lean=-s * .9, curl=.0, off=.008)
        q = s * .892
        curve(ROBE, [(q, .88), (q - s * .02, .76), (q + s * .025, .66), (q, .54)], 'a_gold', lambda u: w * (1 - .6 * u), 12)
        curl(ROBE, q - s * .020, .80, -1 if s > 0 else 1, .030, 'a_gold', w * .8)
        curl(ROBE, q + s * .018, .72, 1 if s > 0 else -1, .027, 'a_gold', w * .8)
        curl(ROBE, q - s * .016, .63, -1 if s > 0 else 1, .024, 'a_gold', w * .75)
    # The yoke between the wings: a pointed plate, a stone, two loops.
    put = plate((radians(27), lambda p: .905 + .215 * abs(p) ** .9, lambda p: 1.200), 'a_work', 'a_gold', .352, .018, cols=9, rows=6, at=pi, ridge=.012)
    B = frame(tuple(put(0, .52) + (0, 0, -.012)), (0, .05, -1))
    gem(B, .034, .052, .026, rim=.012, finish='a_stone')
    for s in (-1, 1):
        tube([(s * (.012 + x), .070 + y, .004) for x, y in spiral((.050, .028), .034, 1.1, 1, pi)][::-1], lambda u: .0045 + .0045 * u, 'a_gold', B, seg=6)
    # Collar and shoulders.
    lathe([(.262, 1.212), (.300, 1.218), (.330, 1.236), (.346, 1.262), (.338, 1.268), (.318, 1.246), (.280, 1.232)], 'a_gold', seg=44, crease=40)
    for s in (-1, 1):
        shoulder(s, 'a_work', 'a_gold', 1.22, y=1.150, tilt=.80, point=.030)
        shoulder(s, 'a_work', 'a_gold', .86, y=1.180, tilt=.40, point=.035)
        q = np.array((s * .205, 1.196, .262))
        gem(frame(q, (s * .55, .25, 1)), .024, .030, .018, rim=.011, finish='a_stone')
        feathers(s)
    for s, side in ((-1, 'Left'), (1, 'Right')):
        limb(s, 'Arm ' + side, 'a_silk', 'a_gold', .335, .014)
        X = greave(s, 'Leg ' + side, 'a_boot', 'a_gold', 'a_gold', .285)
        loft([(.285, .096, .096, 0), (.40, .120, .120, 0), (.585, .118, .118, 0)], 'a_line', X, crease=70, extra=1.)


# ==== 2. The demon
b.F.update({'d_flame2': ('ff8a22', 0., .5, FLAME, 1), 'd_core': ('ff9a3c', 0., .5, EMBER, 0)})
FINGERS = [bez(P, 24) for P in (
    [(.510, 1.500), (.745, 1.470), (.860, 1.190), (.830, .580)],
    [(.510, 1.500), (.630, 1.340), (.670, 1.030), (.620, .670)],
    [(.510, 1.500), (.505, 1.290), (.470, 1.030), (.425, .730)],
    [(.510, 1.500), (.410, 1.340), (.310, 1.090), (.250, .800)],
)]
LEG_ = bez([(.510, 1.500), (.330, 1.500), (.170, 1.280), (.115, 1.000)], 24)
FAN = [1., .62, .30, .08, 0.]
HANDED = [1., 1., .92, .60, 0.]


def finger(g, u):
    i = min(3, int(g))
    f = g - i
    P = FINGERS + [LEG_]
    return along(P[i], u) * (1 - f) + along(P[i + 1], u) * f


def skin(side):
    n, m = (33, 11) if near() else (17, 6)
    fan = lambda g: float(np.interp(g, range(5), FAN))
    hand = lambda g, u: float(np.interp(g, range(5), HANDED))
    V, uv, w, ex, fo = [], [], [], [], []
    for j in range(m):
        for i in range(n):
            g = 4 * i / (n - 1)
            u = j / (m - 1)
            f = g - int(g) if g < 4 else 0.
            sag = 1 - .185 * sin(pi * f) * u                       # the edge hangs in bows between the fingers
            q = finger(g, u * sag)
            V.append((side * q[0], q[1], back(q[0]) - .030 * sin(pi * f) * sin(pi * min(1, u))))
            uv.append((min(g, 3.9999), u))
            w.append(u * u * (1 if g < 3 else 4 - g))
            ex.append(fan(g))
            fo.append(hand(g, u))
    b.emit(V, grid(m, n), 'd_skin', uv=uv, weight=w, extra=ex, fold=fo, crease=80, motion=WING, pivot=(side * W[0], W[1], back(W[0])), axis=(0, 1, 0))
    for i, P in enumerate(FINGERS):
        spine(side, P, lambda t: .0215 * (1 - .68 * t), 'd_bone', FAN[i], HANDED[i], seg=7)
    spine(side, LEG_[::-1][5:], lambda t: .034 - .006 * t + .010 * exp(-((t - .5) / .2) ** 2), 'd_bone', 0., 0., seg=8)
    # Claws at the wrist, and where each finger ends.
    spine(side, bez([(.500, 1.485), (.508, 1.560), (.550, 1.620)], 7), lambda t: .024 * (1 - t) + .001, 'd_trim', .5, .6, seg=6)
    spine(side, bez([(.530, 1.485), (.595, 1.530), (.655, 1.530)], 7), lambda t: .020 * (1 - t) + .001, 'd_trim', .8, .8, seg=6)
    for i, P in enumerate(FINGERS):
        d = unit(P[-1] - P[-4])
        spine(side, [P[-1] - d * .010, P[-1] + d * .030, P[-1] + d * .070], lambda t: .0135 * (1 - t) + .001, 'd_core', FAN[i], HANDED[i], seg=5)


def ringed(P, radius, rings, finish, seg=12, tail=False, flat=1., out=(0, 0, 1)):
    """A horn or a tail: rings that stand up one over the other. extra = how far along."""
    P = np.array(P, float)
    if not near():
        rings, seg = max(4, rings // 2), max(6, seg // 2)
    V, uv, ex, w = [], [], [], []
    rows = [(k + q, z) for k in range(rings) for q, z in ((.02, .86), (.30, .98), (.72, 1.10), (.98, 1.04))]
    if not near():
        rows = [(k + q, z) for k in range(rings) for q, z in ((.05, .90), (.85, 1.10))]
    for x, z in rows:
        t = x / rings
        c = along(P, t)
        d = unit(along(P, min(1, t + .02)) - along(P, max(0, t - .02)))
        s = unit(np.cross(d, out))
        c2 = np.cross(s, d)
        r = radius(t) * z
        for j in range(seg):
            a = tau * j / seg
            V.append(c + s * r * cos(a) + c2 * r * flat * sin(a))
            uv.append((a, x))
            ex.append(t)
            w.append(t)
    n = len(rows)
    f = grid(n, seg, True) + [tuple(range(seg)), tuple(range((n - 1) * seg, n * seg))]
    A = np.array(V)
    g = f[0]
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]]) @ (A[list(g)].mean(0) - A[:seg].mean(0)) < 0:
        f = [x[::-1] for x in f]
    kw = dict(motion=TAIL, pivot=TAIL_AT, axis=(0, 1, 0), weight=w) if tail else {}
    b.emit(V, f, finish, uv=uv, extra=ex, crease=34, **kw)


TAIL_AT, TAIL_L = (0., .700, -.300), 1.22          # modelled straight behind; Wings.cginc knows the length


def rags(cloth, p0, p1, finish, lining, teeth=3.5, deep=.20, cols=45):
    """A torn piece of the cape. extra: metres to its nearest torn edge."""
    def end(p):
        x = (p - p0) / (p1 - p0)
        tooth = abs(((x * teeth + .2) % 1) * 2 - 1)
        return 1 - deep * tooth ** 1.3 - .05 * sin(x * 21)
    piece(cloth, p0, p1, finish, lining, end, cols, torn=True)


CAPE = Cloth(lambda t: radians(150 - 10 * t),
             lambda a, t: .328 + .030 * smooth(0, .15, t) + .028 * t + .085 * t ** 2,
             lambda p: .240, 11, lambda p, t: .004 + .028 * t ** 1.2)


def spike(at, way, long, r, finish='d_trim', seg=7):
    at, way = np.array(at, float), unit(way)
    tube([at - way * .012, at + way * long * .5, at + way * long], lambda u: r * (1 - u) + .001, finish, seg=seg, up=(.3, .2, .9))


def demon():
    many = near()
    b.state['socket'] = 'Head Top'
    for s in (-1, 1):
        P = bez([(s * .175, 1.640, -.030), (s * .450, 1.640, -.045), (s * .560, 1.910, -.060), (s * .200, 1.910, -.010), (s * .320, 2.150, -.010)], 40)
        ringed(P, lambda t: .088 * (1 - t) ** .72 + .004, 13, 'd_horn', 14)
        M = frame(tuple(P[0] + (s * .018, .004, 0)), (s * 1, .12, -.03))
        lathe([(.074, -.030), (.100, -.022), (.108, -.004), (.103, .014), (.082, .020)], 'd_trim', M @ e.turn_y(), seg=16, crease=30)
    # Fire between the horns.
    for r, h, fin in ((.098, .290, 'd_flame'), (.054, .225, 'd_flame2')):
        n = 9 if many else 5
        prof = [(r * (.30 + 1.00 * sin(pi * (.06 + .66 * i / (n - 1))) ** .8) * (1 - .30 * (i / (n - 1)) ** 2), 1.775 + h * i / (n - 1)) for i in range(n)]
        seg = sg(26, 12)
        V, uv = [], []
        for i, (q, y) in enumerate(prof):
            for j in range(seg + 1):
                a = tau * j / seg
                V.append((q * sin(a), y, -.012 + q * cos(a)))
                uv.append((a, i / (n - 1)))
        b.emit(V, grid(n, seg + 1), fin, uv=uv, crease=85, motion=LICK, pivot=(0, 1.775, -.012), axis=(0, 1, 0), hint=(0, 1.88, -.012))
    # Lava plates over the back of the head, their edge in teeth.
    cols, rows = (41, 9) if many else (17, 5)
    span = radians(96)
    V, uv = [], []
    lo = lambda p: 1.352 + .018 * abs(((p * 4.5 + .5) % 1) * 2 - 1)
    hi = lambda p: 1.690 - .105 * abs(((p * 2.5 + .5) % 1) * 2 - 1) - .10 * p * p
    edge = []
    for i in range(rows):
        for j in range(cols):
            p = 2 * j / (cols - 1) - 1
            y = lo(p) + (hi(p) - lo(p)) * i / (rows - 1)
            r = b.globe_r(y, abs(p) * span) + .006 * (1 - p ** 4)
            V.append((r * sin(p * span), y, -r * cos(p * span)))
            uv.append((p, i / (rows - 1)))
    b.emit(V, grid(rows, cols), 'd_plate', uv=uv, hint=(0, 1.47, 0), crease=70, extra=1.)
    tube([V[(rows - 1) * cols + j] for j in range(cols)], .0085, 'd_trim', seg=6, up=(0, 1, 0))
    for k in range(4):                                             # a ridge down the middle
        y = 1.400 + .072 * k
        r = b.globe_r(y, 0) + .004
        blade([(0, y - .034, -r + .004), (0, y + .004, -r - .020), (0, y + .040, -b.globe_r(min(1.70, y + .040), 0) - .002)], lambda u: (.018, .027, .002)[int(round(u * 2))], .012, 'd_trim', normal=(0, .2, -1))

    b.state['socket'] = 'Body Top'
    torso('d_plate', 'd_belt', 'd_trim')
    # The chest: two plates that meet over a burning stone.
    put = plate((radians(60), lambda p: .800 + .135 * abs(p) ** 1.1, lambda p: 1.190 - .115 * max(0, 1 - abs(p) * 1.9)), 'd_plate', 'd_trim', .322, .040, ridge=.016)
    M = frame(tuple(put(0, .62) + (0, 0, .012)), (0, .08, 1))
    out = [(0, .098), (.052, .012), (0, -.120), (-.052, .012)]
    band(out, [(x * .60, y * .60) for x, y in out], -.012, .018, .006, 'd_trim', M)
    b.emit([(x * .64, y * .64, .006) for x, y in out] + [(0, 0, .032)], [(i, (i + 1) % 4, 4) for i in range(4)], 'd_stone', M, hint=(0, 0, -.2), crease=5)
    for s in (-1, 1):
        for y, l in ((.070, .100), (.020, .085)):
            blade([np.array((s * .045, y - .02, .0)), np.array((s * (.045 + l * .4), y + .010, -.006)), np.array((s * (.045 + l), y + .050, -.034))], lambda u: (.010, .014, .002)[int(round(u * 2))], .010, 'd_trim', M, both=False)
    B = frame((0, .724, .342), (0, 0, 1))
    band([(-.052, -.040), (-.052, .040), (.052, .040), (.052, -.040)], [(-.032, -.021), (-.032, .021), (.032, .021), (.032, -.021)], -.006, .014, .005, 'd_trim', B)
    b.bar([((-.045, 0, .012), .007, .006), ((.030, 0, .014), .007, .006)], 'd_trim', B)
    # Plates that hang from the belt, burning at their points.
    for a, long, wide in ((0, .175, .165), (.62, .205, .150), (-.62, .205, .150), (1.35, .185, .165), (-1.35, .185, .165), (2.15, .175, .165), (-2.15, .175, .165)):
        n = 6 if many else 4
        V, uv, w = [], [], []
        for i in range(n):
            u = i / (n - 1)
            k = wide * (1 - .10 * u) if u < .62 else wide * .94 * (1 - (u - .62) / .38) + .003
            for j in range(3):
                v = j - 1
                an = a + v * k * .5 / .34
                r = .330 + .055 * u + .012 * (1 - abs(v))
                V.append((r * sin(an), .705 - long * u, r * cos(an)))
                uv.append((v, u))
                w.append(.08 + .20 * u)
        b.emit(V, grid(n, 3), 'd_plate', uv=uv, weight=w, extra=1., crease=40, motion=CLOAK, hint=(0, .62, 0))
        E = [V[i * 3] for i in range(n)] + [V[i * 3 + 2] for i in range(n)][::-1]
        tube(E, .0072, 'd_core' if a == 0 or abs(a) < 1 else 'd_trim', seg=5, up=(0, 0, 1), motion=CLOAK, ratio=.18)
    # The cape in two halves; the back between them is armour.
    for s in (-1, 1):
        rags(CAPE, s * .150, s * .660, 'd_cape', 'd_line', 3.5)
        rags(CAPE, s * .800, s * .985, 'd_cape', 'd_line', 1.5, .24, 17)
    put = plate((radians(30), lambda p: .775 + .10 * abs(p), lambda p: 1.200), 'd_plate', 'd_trim', .345, .016, cols=9, at=pi, ridge=.014)
    for i in range(5):
        y = 1.120 - .088 * i
        w0 = .088 - .008 * i
        blade([(-w0, y + .046, -.352), (0, y - .020, -.392), (w0, y + .046, -.352)], lambda u: (.006, .026, .006)[int(round(u * 2))], .012, 'd_trim' if i % 2 == 0 else 'd_edge', normal=(0, 0, -1))
    R = frame((0, 1.080, -.396), (0, .05, -1))
    out = [(0, .078), (.040, .010), (0, -.088), (-.040, .010)]
    band(out, [(x * .58, y * .58) for x, y in out], -.012, .014, .005, 'd_trim', R)
    b.emit([(x * .62, y * .62, .004) for x, y in out] + [(0, 0, .024)], [(i, (i + 1) % 4, 4) for i in range(4)], 'd_stone', R, hint=(0, 0, -.2), crease=5)
    # A collar in points, open in front.
    n = 41 if many else 21
    half = radians(136)
    high = lambda p: .040 + .085 * abs(((p * 3.5 + .5) % 1) * 2 - 1) ** 1.4 * (1 - .35 * abs(p)) + .020 * abs(p)
    for off, fin, inside in ((.006, 'd_plate', False), (-.004, 'd_cloth', True)):
        V, uv = [], []
        for t in (0, .5, 1):
            for p in np.linspace(-1, 1, n):
                r = .322 + .070 * t ** 1.4 + off
                V.append((r * sin(p * half), 1.214 + high(p) * t, -r * cos(p * half)))
                uv.append((p, t))
        f = grid(3, n)
        A = np.array(V)
        g = f[len(f) // 2]
        if (np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0) != inside:
            f = [x[::-1] for x in f]
        b.emit(V, f, fin, uv=uv, crease=60, extra=1.)
    tube([(.394 * sin(p * half), 1.214 + high(p), -.394 * cos(p * half)) for p in np.linspace(-1, 1, 57 if many else 29)], .0085, 'd_trim', seg=6, up=(0, .3, 1))
    for s in (-1, 1):
        put = shoulder(s, 'd_plate', 'd_trim', 1.24, y=1.145, tilt=.85, point=.050)
        shoulder(s, 'd_plate', 'd_trim', .92, y=1.180, tilt=.40, point=.045)
        for p, l in ((-.42, .085), (0., .120), (.42, .085)):
            q = put(p, .80)
            spike(q + (0, .012, 0), (s * cos(p * 1.8), .55, sin(p * 1.8)), l, .022)
        skin(s)
    # The tail, straight for now, and its point.
    x, y, z = TAIL_AT
    ringed([(x, y, z - TAIL_L * t) for t in np.linspace(0, 1, 30)], lambda t: .078 * (1 - t) ** .75 + .019, 17, 'd_tail', 10, tail=True, out=(0, 1, 0))
    out = [(0, .175), (.036, .080), (.082, .012), (.030, .030), (.018, -.020), (-.018, -.020), (-.030, .030), (-.082, .012), (-.036, .080)]
    V = [(x + p, y, z - TAIL_L - q) for p, q in out] + [(x, y + .022, z - TAIL_L - .055), (x, y - .022, z - TAIL_L - .055)]
    f = [(i, (i + 1) % 9, 9) for i in range(9)] + [((i + 1) % 9, i, 10) for i in range(9)]
    b.emit(V, f, 'd_stone', uv=[(p, q) for p, q in out] + [(0, 0)] * 2, weight=[1.] * 11, extra=1., crease=10, motion=TAIL, pivot=TAIL_AT, axis=(0, 1, 0), hint=(x, y, z - TAIL_L - .055))
    for s, side in ((-1, 'Left'), (1, 'Right')):
        M = limb(s, 'Arm ' + side, 'd_plate', 'd_trim', .350, .010)
        lathe([(.090, -.225), (.106, -.222), (.112, -.200), (.104, -.180), (.088, -.176)], 'd_edge', M, seg=20, crease=30)
        X = greave(s, 'Leg ' + side, 'd_plate', 'd_trim', 'd_edge', .285)
        loft([(.150, .082, .092, .001), (.156, .092, .100, .001), (.166, .092, .100, .001), (.172, .082, .092, .001)], 'd_core', X, crease=40)
        loft([(.285, .096, .096, 0), (.40, .120, .120, 0), (.585, .118, .118, 0)], 'd_cloth', X, crease=70, extra=1.)
