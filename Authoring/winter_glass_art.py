"""What the keeper's station is made of when one stands beside it: turned posts, clapboards, boughs under snow.

The miniature (keepsake.py) is looked at from a metre away, and its shapes are right for that. Here the same things are
eighteen times larger, so each has a second version with the same outline, in the same units. Importing this puts them in
the place of the miniature's own for winter_glass.py; keepsake.py itself and what it bakes stay as they were.
"""
import random
from math import acos, atan2, cos, exp, pi, sin, sqrt, tau

import keepsake as k
from keepsake import O, X, Y, Z, ball, radial, v
from mathutils import Vector

dice = random.Random(1911)
flat_box = k.box
# More pigments: shadow, in daylight, by a lamp. Pane.shader's neighbour TownPaint.shader knows them by their order.
k.PAINT.update({
    'stone': ('262c40', '9aa3b4', 'd8b08a'), 'linen': ('7a4630', 'fff0cf', 'ffe9b0'), 'rose': ('5a1c2c', 'd8707c', 'f59a78'),
    'navy': ('0b1028', '2c4282', '5a5a92'), 'skin': ('8a4a38', 'f6cdaa', 'ffd9a4'), 'paper': ('6b5a48', 'f4e6c6', 'ffeec2'),
    'moss': ('16301c', '6fae4e', 'b4c05a'), 'lake': ('0c2c44', '3fa0c0', '9ac8b0'), 'copper': ('3a1c18', 'c96a3c', 'ff9a50'),
})


def chamfered(p, c, w, h, d, u=X, b=Y, f=Z, edge=None):
    """A box with its edges taken off, so that every one of them catches the light."""
    s = [w / 2, h / 2, d / 2]
    e = min(.0013, min(w, h, d) * .24) if edge is None else edge
    if e < .00022:
        return flat_box(p, c, w, h, d, u, b, f)
    a = [u, b, f]
    def at(sign, inset):
        return c + sum((a[i] * (sign[i] * (s[i] - (0 if i == inset else e))) for i in range(3)), O.copy())
    for i in range(3):
        j, m = (i + 1) % 3, (i + 2) % 3
        for q in (-1, 1):
            corners = []
            for t, r in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                sign = [0, 0, 0]
                sign[i], sign[j], sign[m] = q, t, r
                corners.append(at(sign, i))
            k.m.face(p, corners, a[i] * q)
        for q in (-1, 1):       # the edges along axis m, between faces i and j
            for t in (-1, 1):
                pts = []
                for r, face in ((-1, i), (-1, j), (1, j), (1, i)):
                    sign = [0, 0, 0]
                    sign[i], sign[j], sign[m] = q, t, r
                    pts.append(at(sign, face))
                k.m.face(p, pts, (a[i] * q + a[j] * t).normalized())
    for x in (-1, 1):
        for y in (-1, 1):
            for z in (-1, 1):
                k.m.face(p, [at([x, y, z], i) for i in range(3)], (u * x + b * y + f * z).normalized())


box = k.box = chamfered


def beam(p, a, b, w, depth=None, f=Z):
    u = (b - a).normalized()
    e = f.cross(u).normalized()
    box(p, (a + b) * .5, (b - a).length, w, depth or w, u, e, u.cross(e))


k.beam = beam


def turned(p, c, profile, n=20, axis=Y, u=X, crease=.72, wave=None):
    """Turned on a lathe: smooth round it and along it too, but for the edges cut on purpose."""
    u = u - axis * u.dot(axis)
    u = u.normalized() if u.length > 1e-3 else axis.cross(X if abs(axis.x) < .8 else Z).normalized()
    f = axis.cross(u)
    segs = []
    for (a, r), (b, s) in zip(profile, profile[1:]):
        d = sqrt((b - a) ** 2 + (s - r) ** 2) or 1e-9
        segs.append(((b - a) / d, (r - s) / d))         # outwards, along the axis
    def normal(i, j):
        """At point j of the profile, as segment i has it."""
        o = segs[i]
        other = segs[j - 1] if j == i and j > 0 else segs[j] if j == i + 1 and j < len(segs) else None
        if other and o[0] * other[0] + o[1] * other[1] > crease:
            q = (o[0] + other[0], o[1] + other[1])
            m = sqrt(q[0] ** 2 + q[1] ** 2)
            return q[0] / m, q[1] / m
        return o
    names = p if isinstance(p, (list, tuple)) else [p] * len(segs)
    for i, ((a, r), (b, s)) in enumerate(zip(profile, profile[1:])):
        if abs(a - b) < 1e-7 and abs(r - s) < 1e-7:
            continue
        na, nb = normal(i, i), normal(i, i + 1)
        for g in range(n):
            q, t = [tau * h / n for h in (g, g + 1)]
            dq, dt = [u * cos(h) + f * sin(h) for h in (q, t)]
            w0, w1 = (wave(q), wave(t)) if wave else (1, 1)
            pts, ns = [c + axis * a + dq * r * w0, c + axis * b + dq * s * w0, c + axis * b + dt * s * w1, c + axis * a + dt * r * w1], \
                [dq * na[0] + axis * na[1], dq * nb[0] + axis * nb[1], dt * nb[0] + axis * nb[1], dt * na[0] + axis * na[1]]
            if r < 1e-6:
                pts.pop(3); ns.pop(3)
            elif s < 1e-6:
                pts.pop(2); ns.pop(2)
            if len(pts) == 3 and (pts[1] - pts[0]).cross(pts[2] - pts[0]).length < 1e-12:
                continue
            k.m.face(names[i], pts, sum(ns, O.copy()), ns)


def tube(p, points, r, n=8, taper=1.):
    """A round bar through all these points, without joints."""
    rows = []
    side = None
    for i, q in enumerate(points):
        d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        side = (side - d * side.dot(d)).normalized() if side else d.cross(X if abs(d.x) < .8 else Y).normalized()
        e = d.cross(side)
        t = r * (1 + (taper - 1) * i / (len(points) - 1))
        rows.append([(q + (side * cos(tau * j / n) + e * sin(tau * j / n)) * t, side * cos(tau * j / n) + e * sin(tau * j / n)) for j in range(n)])
    k.strip(p, rows)


def rod(p, a, b, r, s=None, n=10):
    axis = (b - a).normalized()
    u = axis.cross(X if abs(axis.x) < .8 else Y).normalized()
    s = r if s is None else s
    length = (b - a).length
    e = min(.16 * min(r, max(s, 1e-5)), .0006)
    turned(p, a, [(0, 0), (0, max(0, r - e)), (e, r), (length - e, s), (length, max(0, s - e)), (length, 0)], n, axis, u, .8)


k.rod = rod


def icicles(a, b, count, longest, seed=0, r=.0022):
    q = random.Random(seed)
    for i in range(count):
        p = a.lerp(b, (i + .2 + .6 * q.random()) / count)
        h = longest * (.25 + .75 * q.random() ** 1.6)
        w = r * (.6 + .5 * h / longest)
        turned('ice', p, [(.0012, w * 1.25), (-h * .12, w), (-h * .5, w * .55), (-h, 0)], 7)


def cushion(c, w, h, d, u=X, f=Z, n=14, rows=4, seed=0):
    """Snow lying on something: flat below, soft above, thinner to the edge."""
    q = random.Random(seed)
    a = [q.uniform(0, 6) for _ in range(3)]
    def at(j, i):
        t, s = j / rows, tau * i / n
        r = sin(t * pi / 2) ** .8
        bump = 1 + .10 * sin(3 * s + a[0]) + .07 * sin(5 * s + a[1])
        x, z = cos(s) * r * bump, sin(s) * r * bump
        y = cos(t * pi / 2) ** .7
        return c + u * (x * w) + f * (z * d) + Y * (y * h), (u * (cos(s) * t * t / max(w, 1e-5)) + f * (sin(s) * t * t / max(d, 1e-5)) + Y * ((1.05 - t) / max(h, 1e-5))).normalized()
    line = [[at(j, i) for i in range(n)] for j in range(rows + 1)]
    for i in range(n):
        t = (i + 1) % n
        for j in range(1, rows + 1):
            cs = [line[0][0], line[1][i], line[1][t]] if j == 1 else [line[j - 1][i], line[j][i], line[j][t], line[j - 1][t]]
            pts, ns = zip(*cs)
            k.m.face('snow', list(pts), sum(ns, O.copy()), list(ns))


# ---- the lamps before the door
def lantern(p):
    dn = 20
    turned(['stone', 'stone', 'stone', 'iron', 'iron', 'brass', 'iron', 'iron', 'iron', 'brass', 'iron', 'iron', 'iron', 'iron', 'brass', 'iron', 'iron', 'iron'], p, [
        (-.004, .040), (.010, .039), (.013, .036), (.014, .030), (.020, .029), (.026, .022), (.029, .023), (.034, .017), (.050, .0128), (.060, .0118),
        (.063, .0150), (.066, .0118), (.110, .0096), (.140, .0090), (.144, .0130), (.147, .0092), (.156, .0105), (.162, .030), (.168, .034)], dn)
    for i in range(8):          # flutes
        a = radial(tau * i / 8)
        rod('iron', p + a * .0112 + Y * .068, p + a * .0088 + Y * .138, .0021, .0017, 6)
    for s in (-1, 1):           # the lamplighter's bar, and scrolls under the lamp
        rod('iron', p + Y * .150, p + Y * .150 + X * (s * .030), .0022, n=8)
        ball('brass', p + Y * .150 + X * (s * .031), .0036, .0036, .0036, 10, 6)
    for i in range(4):
        a = radial(tau * i / 4 + pi / 4)
        tube('iron', [p + a * (.010 + .019 * sin(t * 1.5) + .004 * sin(t * 6)) + Y * (.120 + .044 * t) for t in [j / 9 for j in range(10)]], .0017, 6)
    # Eight panes between brass bars, brighter in the middle where the flame is.
    turned('light', p, [(.168, .0300), (.184, .0318), (.212, .0350), (.236, .0368)], 8, crease=2)
    for i in range(8):
        a = radial(tau * i / 8 + pi / 2)
        tube('brass', [p + a * r + Y * h for h, r in ((.166, .0318), (.200, .0350), (.238, .0385))], .0017, 6)
    for h, r in ((.169, .0325), (.202, .0350), (.237, .0385)):
        turned('brass', p, [(h - .0022, r + .0004), (h - .0014, r + .0022), (h + .0014, r + .0022), (h + .0022, r + .0004)], 24)
    turned(['iron', 'copper', 'copper', 'copper', 'copper', 'brass', 'brass', 'brass', 'brass'], p, [
        (.238, .030), (.239, .0500), (.243, .0510), (.252, .0420), (.268, .0240), (.284, .0125), (.288, .0135), (.292, .0085), (.299, .0068), (.306, 0)], 24)
    # Snow has been falling on it all night.
    turned('snow', p, [(.2425, .0525), (.2475, .0545), (.2560, .0500), (.2680, .0365), (.2800, .0225), (.2850, .0150)], 28, wave=lambda a: 1 + .045 * sin(a * 5 + p.x * 60) + .03 * sin(a * 9))
    cushion(p + Y * .3045, .0085, .006, .0085)
    for i in range(11):
        a = radial(tau * i / 11 + p.x * 9)
        icicles(p + a * .0500 + Y * .2412, p + a * .0502 + Y * .2412, 1, .024, i + int(p.x * 999))
    cushion(p + Y * -.002, .066, .015, .062, seed=int(p.x * 500) + 7, n=20)
    # A small wreath with a bow, at the height of one's eyes.
    for i in range(18):
        a = tau * i / 18
        c = p + Y * .088 + Z * .0165 + (X * cos(a) + Y * sin(a)) * .0165
        for t in range(3):
            d = (X * cos(a + t * 2.1 + i) + Y * sin(a + t * 2.1 + i) + Z * .5).normalized()
            turned('pine' if (i + t) % 3 else 'leaf', c, [(0, .0016), (.0065, .0012), (.0100, 0)], 5, d, d.cross(X + Y * .3).normalized())
        if i % 3 == 0:
            ball('berry', c + Z * .005, .0021, .0021, .0021, 8, 5)
    for s in (-1, 1):
        ball('red', p + v(s * .0058, .0715, .0225), .0058, .0040, .0024, 10, 6)
        beam('red', p + v(s * .0012, .0705, .0225), p + v(s * .0060, .0555, .0225), .0036, .0011)
    ball('gold', p + v(0, .0715, .0240), .0024, .0024, .0024, 9, 6)
    k.m.lights.append([*(p + Y * .2), .23])
    k.m.special.append([*(p + Y * .2), .32])


k.lantern = lantern


def flagstone(c, rx, rz, seed):
    """A stone let into the snow, worn in the middle, frozen along the edge."""
    q = random.Random(seed)
    n = 22
    a = [q.uniform(0, 6) for _ in range(3)]
    def edge(i):
        s = tau * i / n
        return 1 + .07 * sin(2 * s + a[0]) + .055 * sin(3 * s + a[1]) + .025 * sin(7 * s + a[2])
    rings = [(0, .0072, 0), (.45, .0072, .02), (.80, .0070, .06), (.90, .0062, .5), (.955, .0036, 1.6), (.965, -.004, 3)]
    rows = []
    for r, h, tilt in rings[1:]:
        rows.append([(c + v(cos(tau * i / n) * rx * r * edge(i), h, sin(tau * i / n) * rz * r * edge(i)), (v(cos(tau * i / n), 0, sin(tau * i / n)) * tilt + Y).normalized()) for i in range(n)])
    k.strip('stone', rows)
    k.m.face('stone', [p for p, _ in rows[0]], Y)
    rows = []       # the snow stands a finger higher round it
    for r, h, tilt in ((.985, -.003, -3), (.990, .0022, -1.2), (1.03, .0046, -.2), (1.10, .0034, .25), (1.20, -.001, .4)):
        rows.append([(c + v(cos(tau * i / n) * rx * r * edge(i), h + .0009 * sin(i * 2.3 + seed), sin(tau * i / n) * rz * r * edge(i)), (v(cos(tau * i / n), 0, sin(tau * i / n)) * tilt + Y).normalized()) for i in range(n)])
    k.strip('snow', rows)
    for i in range(2):          # and lies in its hollows
        s = q.uniform(0, 6)
        cushion(c + v(cos(s) * rx * .74, .0046, sin(s) * rz * .70), rx * q.uniform(.10, .18), .0014, rz * q.uniform(.14, .24), seed=seed * 9 + i, n=12, rows=3)


def fence(a, b, n):
    along = (b - a).normalized()
    side = along.cross(Y)
    for i in range(n + 1):
        c = a.lerp(b, i / n)
        box('wood', c - Y * .004, .026, .150, .026, along, Y, side)
        box('log', c + Y * .074, .034, .007, .034, along, Y, side)
        box('log', c - Y * .054, .032, .020, .032, along, Y, side)
        cushion(c + Y * .0775, .0225, .0125, .0225, along, side, seed=i + int(a.x * 99))
        if i < n:
            step = (b - a).length / n
            for j in range(1, 5):       # pales with pointed heads
                p = c + along * (step * j / 5)
                h = .046 + .007 * sin(pi * j / 5)
                box('red', p + Y * (h / 2 - .034), .0105, h + .040, .0065, along, Y, side)
                tip, low = p + Y * (h + .001), p + Y * (h - .0142)
                for s in (-1, 1):
                    k.m.face('red', [low - along * .00525 + side * (s * .00325), low + along * .00525 + side * (s * .00325), tip + side * (s * .00325)], side * s)
                    k.m.face('red', [low + along * (s * .00525) - side * .00325, low + along * (s * .00525) + side * .00325, tip + side * .00325, tip - side * .00325], along * s + Y * .4)
                cushion(tip - Y * .0035, .0062, .0062, .0052, along, side, seed=j + i * 7, n=10, rows=3)
    for y in (-.030, .018):
        beam('wood', a + Y * y, b + Y * y, .013, .010, side)
        rows = []
        m = 10 * n
        for i in range(m + 1):
            t = i / m
            c = a.lerp(b, t) + Y * (y + .0060)
            h = .0052 + .0022 * sin(t * 31 + y * 90) + .0012 * sin(t * 77)
            rows.append([(c + side * (cos(s) * .0066) + Y * (sin(s) * h), (side * cos(s) + Y * sin(s)).normalized()) for s in [pi * j / 6 for j in range(7)]])
        k.strip('snow', rows, False)


k.fence = fence


def wreath(c, r, u=X, f=Z):
    q = random.Random(int(abs(c.x) * 999 + abs(c.y) * 99))
    for i in range(20):
        a = i * tau / 20
        d = u * cos(a) + Y * sin(a)
        for t in range(4):
            way = (d * q.uniform(-.9, .9) + (u * -sin(a) + Y * cos(a)) * .9 + f * q.uniform(.1, .8)).normalized()
            turned('pine' if (i + t) % 3 else 'leaf', c + d * r * q.uniform(.86, 1.12), [(0, r * .085), (r * .26, r * .055), (r * .40, 0)], 5, way, way.cross(f + u * .1).normalized())
        if i % 4 == 0:
            for t in range(3):
                ball('berry', c + d * r + f * (r * .26) + (u * cos(t * 2.1) + Y * sin(t * 2.1)) * r * .10, r * .085, r * .085, r * .085, 9, 6)
        if i % 5 == 2:
            cushion(c + d * r * 1.04 + f * (r * .12), r * .19, r * .10, r * .15, u, f, 9, 3, i)
    for s in (-1, 1):
        ball('red', c + u * (s * r * .25) + Y * r + f * (.36 * r), .30 * r, .20 * r, .13 * r, 12, 7)
        beam('red', c + Y * (r * .96) + f * (.36 * r), c + u * (s * r * .30) + Y * (r * .28) + f * (.34 * r), r * .15, r * .04, f)
    k.ball('gold', c + Y * r + f * (.50 * r), r * .12, r * .12, r * .12, 10, 6)


k.wreath = wreath


def window(c, w, h, f=Z, shutters=False):
    """A deep frame, a lamp behind curtains, somebody's plant; frost in the corners, ice under the sill."""
    u = Y.cross(f)
    q = random.Random(int(abs(c.x * 7919 + c.y * 104729 + c.z * 1299709)))
    def slab(p, offset, x, y, a, b, depth):
        box(p, c + f * offset + u * x + Y * y, a, b, depth, u, Y, f)
    for s in (-1, 1):       # casing: two boards deep
        slab('wood', .010, s * (w / 2 + .008), 0, .017, h + .018, .026)
        slab('cream', .017, s * (w / 2 + .0015), 0, .0060, h + .004, .017)
        slab('cream', .017, 0, s * (h / 2 + .0015), w + .009, .0060, .017)
    slab('wood', .013, 0, h / 2 + .012, w + .044, .015, .034)
    slab('gold', .021, 0, h / 2 + .0205, w + .052, .0040, .040)
    k.m.face('pane', [c + f * .0065 + u * x + Y * y for x, y in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))], f)
    # Curtains hang in folds on both sides and are tied back.
    for s in (-1, 1):
        rows = []
        for j in range(9):
            t = j / 8
            full = w * (.24 - .13 * sin(pi * min(1, t * 1.18)) ** 2)
            row = []
            for i in range(9):
                x = w / 2 - full * i / 8
                row.append((c + u * (s * x) + Y * (-h / 2 + h * t) + f * (.0092 + .0011 * cos(i * pi)), (f + u * (.55 * sin(i * pi + .8))).normalized()))
            rows.append(row)
        k.strip('rose' if h > .12 else 'linen', rows, False)
    for i in range(6):      # a pelmet
        a = [c + u * (w * (t / 6 - .5)) + Y * (h / 2) + f * .0112 for t in (i, i + 1)]
        k.m.face('rose' if h > .12 else 'linen', [a[0], a[1], a[1] - Y * h * .10, (a[0] + a[1]) * .5 - Y * h * .165, a[0] - Y * h * .10], f)
    # What stands on the ledge inside.
    kind = q.randrange(3)
    at = c + u * (w * q.uniform(-.12, .12)) - Y * (h / 2) + f * .0110
    if kind == 0:
        turned('copper', at, [(0, .0042), (.0085, .0058), (.0100, .0062)], 12)
        for i in range(9):
            d = (u * q.uniform(-1, 1) + Y * q.uniform(.5, 1.2) + f * .15).normalized()
            turned('leaf', at + Y * .010, [(0, .0012), (.010, .0024), (.020, 0)], 5, d, f)
        for i in range(4):
            ball('berry', at + u * q.uniform(-.010, .010) + Y * q.uniform(.018, .030) + f * .002, .0030, .0030, .0020, 8, 5)
    elif kind == 1:
        for x, y in ((-.010, .016), (0, .023), (.010, .013)):
            turned('cream', at + u * x, [(0, .0026), (y, .0024), (y + .0008, .001)], 10)
            turned('light', at + u * x + Y * y, [(0, .0008), (.0032, .0018), (.0085, 0)], 8)
    else:
        for j in range(4):
            turned('pine', at + Y * (.003 + .0072 * j), [(0, .0105 - .0022 * j), (.0110, .0014)], 11)
        k.star('gold', at + Y * .036, .0040, 5, u, f)
    # Bars, rounded, before it all.
    slab('cream', .0165, 0, h * .06, w, .0050, .0080)
    slab('cream', .0165, 0, 0, .0050, h, .0080)
    for x in (-w / 4, w / 4) if w > .09 else ():
        slab('cream', .0155, x, 0, .0032, h, .0060)
    # Frost feathers grow out of the corners.
    for sx in (-1, 1):
        for sy in (-1, 1):
            o = c + f * .0128 + u * (sx * w / 2) + Y * (sy * h / 2)
            reach = min(w, h) * (.30 if sy < 0 else .17)
            pts = [o]
            for i in range(9):
                a = pi / 2 * i / 8
                r = reach * (1 if i % 2 == 0 else .58) * q.uniform(.75, 1.1)
                pts.append(o - u * (sx * cos(a) * r) - Y * (sy * sin(a) * r))
            for i in range(1, 9):
                k.m.face('ice' if i % 2 else 'snow', [pts[0], pts[i], pts[i + 1]], f)
    # The sill with its snow.
    box('wood', c + f * .026 - Y * (h * .5 + .0145), w + .050, .014, .050, u, Y, f)
    box('gold', c + f * .026 - Y * (h * .5 + .0235), w + .036, .0045, .040, u, Y, f)
    rows = []
    for i in range(19):
        x = (w + .046) * (i / 18 - .5)
        s = min(1., (1 - abs(i / 9 - 1)) * 5) ** .5
        t = s * (.0075 + .0022 * sin(i * 1.7 + c.x * 50))
        rows.append([(c + f * (.0255 + .0245 * cos(a) + .002 * sin(i * 1.1)) + u * x - Y * (h * .5 + .0076 - t * sin(a)), (f * cos(a) + Y * sin(a) * 1.4).normalized()) for a in [pi * j / 7 for j in range(8)]])
    k.strip('snow', rows, False)
    icicles(c + f * .049 - Y * (h * .5 + .021) - u * (w * .55), c + f * .049 - Y * (h * .5 + .021) + u * (w * .55), 5 + int(w * 40), .030, int(c.x * 999) + 5)
    if shutters:
        for side in (-1, 1):
            m = c + u * ((w * .5 + .0385) * side)
            slab2 = lambda p, x, y, a, b, d, o: box(p, m + f * o + u * x + Y * y, a, b, d, u, Y, f)
            for x in (-1, 1):
                slab2('jade', x * .0148, 0, .0062, h + .018, .0095, .0125)
            for y in (-1, 0, 1):
                slab2('jade', 0, y * (h / 2 + .005), .024, .0085, .0095, .0125)
            for i in range(int(h / .0092)):     # louvres
                y = -h / 2 + .012 + i * .0092
                if abs(y) > .006 and y < h / 2 - .004:
                    box('leaf', m + f * .0120 + Y * y, .0245, .0072, .0018, u, (Y + f * .7).normalized(), (f - Y * .7).normalized())
            k.m.bulb(m + f * .0190, .0030, 'gold')
    k.m.special.append([*(c + f * .047), w * 1.8])
    k.m.lights.append([*(c + f * .044), w * 1.26])


k.window = window


def clapboards(p, fixed, axis, lo, hi, y0, y1, out, holes=(), lip=.0032):
    """One course of boards with a weathered lower edge standing off the wall; `out`: +1 or -1 along the other axis."""
    q = random.Random(int(abs(fixed) * 9973 + y0 * 77777))
    n = (Z if axis == 'x' else X) * out
    u = X if axis == 'x' else Z
    base = v(0, 0, fixed) if axis == 'x' else v(fixed, 0, 0)
    spans, at = [], lo
    for c, w, a, b in sorted(holes):
        if a < y1 and b > y0:
            spans.append((at, c - w / 2)); at = c + w / 2
    spans.append((at, hi))
    for a, b in spans:
        cuts = [a]
        while b - cuts[-1] > .15:
            cuts.append(cuts[-1] + q.uniform(.07, .14))
        cuts.append(b)
        for s, e in zip(cuts, cuts[1:]):
            s, e = s + .0004, e - .0004
            if e - s < .002:
                continue
            low, tilt = lip * q.uniform(.85, 1.15), q.uniform(-.0003, .0003)
            P = lambda x, y, d: base + u * x + Y * (y + tilt * (x - s) / (e - s)) + n * d
            up = (n + Y * (low / (y1 - y0))).normalized()
            k.m.face(p, [P(s, y0 + .0010, low), P(e, y0 + .0010, low), P(e, y1, .0004), P(s, y1, .0004)], n, [up] * 4)
            k.m.face(p, [P(s, y0, low - .0010), P(e, y0, low - .0010), P(e, y0 + .0010, low), P(s, y0 + .0010, low)], n - Y)
            k.m.face(p, [P(s, y0, -.001), P(e, y0, -.001), P(e, y0, low - .0010), P(s, y0, low - .0010)], -Y)
            for x, d in ((s, -1), (e, 1)):
                k.m.face(p, [P(x, y0, 0), P(x, y0, low - .001), P(x, y1, .0004), P(x, y1, 0)], u * d)
            for x in (s + .0040, e - .0040):      # nail heads
                m = P(x, y0 + .0065, low * .75 + .0003)
                k.m.face('iron', [m + u * (cos(tau * i / 5) * .0009) + Y * (sin(tau * i / 5) * .0009) for i in range(5)], n)


# ---- firs: boughs that hang under their snow
def bough(c, way, length, wide, lift, droop, dress, seed):
    q = random.Random(seed)
    side = Y.cross(way).normalized()
    def spine(t):
        return c + way * (length * t) + Y * (length * (lift * t - droop * t * t))
    def shape(t):
        return wide * (.42 + .58 * sin(pi * min(1, .22 + t * .72))) * (1 - .80 * t ** 3)
    rows, white = [], []
    for j in range(6):
        t = j / 5
        p, w = spine(t), shape(t)
        d = (spine(t + .02) - spine(t - .02)).normalized()
        up = side.cross(d) * -1 if side.cross(d).y < 0 else side.cross(d)
        rows.append([(p + side * (cos(a) * w) + up * (sin(a) * w * .46 - w * .10), (side * cos(a) * .7 + up * sin(a) + Y * .05).normalized()) for a in [pi * i / 4 for i in range(5)]])
        if j:
            r = w * (.90 + .10 * sin(j * 2.1 + seed))
            white.append([(p + side * (cos(a) * r) + up * (sin(a) * w * .78 + w * .02), (side * cos(a) * .6 + up * (sin(a) + .15)).normalized()) for a in [pi * i / 5 for i in range(6)]])
    k.strip('pine' if seed % 3 else 'leaf', rows, False)
    k.strip('snow', white, False)
    tip, e = spine(1.0), (spine(1.0) - spine(.9)).normalized()
    cushion(tip - Y * wide * .05, wide * .24, wide * .26, wide * .24, side, way, 8, 3, seed)
    for i in range(7):          # needles stand out along the edges
        t = .12 + .88 * i / 6
        p, w = spine(t), shape(t)
        for s in (-1, 1):
            d = (side * s * .9 + way * .75 - Y * q.uniform(.15, .7)).normalized()
            a = p + side * (s * w * .90) - Y * w * .10
            b = way * (length * .052)
            n = (Y + side * s * .4).normalized()
            k.m.face('leaf' if (i + seed) % 2 else 'pine', [a - b, a + b, a + d * wide * q.uniform(.36, .62)], n, [n] * 3)
            k.m.face('pine', [a + b, a - b, a + d * wide * .34 - Y * wide * .20], -Y, [side * s] * 3)
    return tip


def tree(x, z, h, r, decorated=False):
    c = v(x, .145, z)
    turned('log', c, [(-.004, r * .22), (h * .05, r * .15), (h * .5, r * .09), (h * .92, r * .02)], 12)
    tiers = 8 if decorated else 6
    tips = []
    for j in range(tiers):
        t = j / tiers
        reach = r * 1.06 * (1 - t) ** .86
        y = h * (.10 + .84 * t)
        n = max(5, round((15 if decorated else 9) * (1 - .60 * t)))
        for i in range(n):
            a = tau * (i + .5 * (j % 2)) / n + .13 * sin(i * 5.1 + j)
            way = radial(a)
            tip = bough(c + Y * (y + .010 * sin(i * 2.7)) + way * (r * .06), way, reach * (.92 + .12 * sin(i * 3.3 + j)), max(.010, tau * reach / n * .50), .10 + .42 * t, .50 - .12 * t, decorated, i + j * 31 + int(abs(x) * 777))
            tips.append((j, i, n, tip))
    top = c + Y * (h * 1.03)
    for i in range(5):
        way = (radial(tau * i / 5) * .30 + Y).normalized()
        turned('pine', c + Y * (h * .90), [(0, r * .045), (h * .09, r * .03), (h * .15, 0)], 6, way, way.cross(X).normalized())
    cushion(c + Y * (h * .985), r * .075, r * .10, r * .075)
    cushion(c - Y * .004, r * .60, .014, r * .60, n=22, seed=int(x * 99))
    if not decorated:
        return
    for j in range(tiers - 1):
        row = [q for q in tips if q[0] == j]
        for m, (_, i, n, tip) in enumerate(row):
            nxt = row[(m + 1) % len(row)][3]
            # A string of glass beads from bough to bough, a ball under every second tip, small lights between.
            for s in range(6 if j < 5 else 0):
                t = s / 6
                p = tip.lerp(nxt, t) - Y * (.052 * (tip - nxt).length * 4 * t * (1 - t) * 2.4) - Y * .003
                ball('gold' if s % 3 else 'berry', p, .0034, .0034, .0034, 5, 4)
            if (i + j) % 2 == 0:
                b = .0165 - .0011 * j
                p = tip - Y * (b + .008)
                paint = ('red', 'gold', 'teal', 'rose', 'navy')[(i // 2 + j) % 5]
                ball(paint, p, b, b, b, 12, 7)
                turned('gold', p, [(b * .94, b * .26), (b * 1.20, b * .24), (b * 1.24, 0)], 10)
                turned('gold', p, [(-b * .16, b * 1.004), (-b * .04, b * 1.014), (b * .08, b * 1.004)], 16)
            else:
                p = tip + Y * .006
                turned('cream', p, [(-.004, .0026), (.0085, .0023)], 8)
                turned('light', p + Y * .0085, [(0, .0012), (.0042, .0028), (.0115, 0)], 8)
                if (i + j) % 4 == 1:
                    k.m.lights.append([*(p + Y * .012), .054])
                k.m.special.append([*(p + Y * .012), .045])
    a = top + Y * .045
    turned('gold', c + Y * (h * 1.0), [(0, .010), (.012, .007), (.020, .004)], 12)
    k.star('gold', a, .084)
    k.star('light', a, .058, 5, Z, X)
    k.star('gold', a, .046, 8, (X + Z).normalized(), (Z - X).normalized())
    k.m.lights.append([*a, .18])


k.tree = tree


# ---- snow underfoot: the same surface the feet stand on, four times as fine, its corners blown smooth
def snowfield(coarse, height):
    """coarse: the miniature's own field, already built into a part; height(x, z) reads it."""
    n, rings = 168, 46
    def raw(x, z):
        r = sqrt(x * x + z * z)
        return height(x, z) if r < .945 else .126
    grid = {}
    def h(r, i):
        key = (r, i % n)
        if key not in grid:
            d = radial(tau * key[1] / n) * (r * .944 / rings)
            s = .0085
            heights = [raw(d.x + a * s, d.z + b * s) for a, b in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (.7, .7), (-.7, .7), (.7, -.7), (-.7, -.7))]
            blown = .00055 * sin(d.x * 150 + 2.2 * sin(d.z * 46)) + .0004 * sin(d.z * 210 + d.x * 90)
            grid[key] = sum(heights) / 9 + blown * min(1, r / 6)
        return grid[key]
    def point(r, i):
        d = radial(tau * (i % n) / n) * (r * .944 / rings)
        return v(d.x, h(r, i), d.z)
    rows = []
    for r in range(1, rings + 1):
        row = []
        for i in range(n):
            a, b = point(min(r + 1, rings), i) - point(r - 1 if r > 1 else r, i), point(r, i + 1) - point(r, i - 1)
            m = a.cross(b)
            m = -m if m.y < 0 else m
            row.append((point(r, i), m.normalized() if m.length > 1e-12 else Y))
        rows.append(row)
    k.strip('snow', rows)
    k.m.face('snow', [p for p, _ in rows[0]], Y)
    # It leans against the glass all the way round, and the wooden foot begins below.
    rows = []
    for r, y, tilt in ((.936, .1250, .1), (.950, .1330, -.5), (.962, .1470, -1.1), (.972, .1600, -1.6), (.978, .1660, 0), (.982, .1560, 2), (.984, .10, 3)):
        rows.append([(radial(tau * i / n) * (r + .0022 * sin(i * .53) + .0012 * sin(i * 1.7)) + Y * (y + (y - .125) * (.35 * sin(i * .21) + .22 * sin(i * .47 + 1))), (radial(tau * i / n) * tilt + Y).normalized()) for i in range(n)])
    k.strip('snow', rows)
    k.spun('ice', O, [(.005, .932), (.046, .968), (.095, .946), (.127, .952)], 128)


def portrait(c, w, h, f, seed):
    """A picture in a gilt frame: a keeper, a hill with its moon, or the globe itself."""
    q = random.Random(seed * 31 + 5)
    u = Y.cross(f)
    at = lambda x, y, d: c + u * (x * w) + Y * (y * h) + f * d
    box('gold', c + f * .0010, w, h, .0034, u, Y, f)
    box('wood', c + f * .0022, w * .90, h * .90, .0030, u, Y, f)
    def disc(p, x, y, d, a, b=None, n=18):
        b = b or a
        k.m.face(p, [at(x, y, d) + u * (cos(tau * i / n) * a) + Y * (sin(tau * i / n) * b) for i in range(n)], f)
    def patch(p, x0, x1, y0, y1, d):
        k.m.face(p, [at(x, y, d) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))], f)
    kind = seed % 3
    patch(('navy', 'jade', 'plum')[seed % 3] if kind != 1 else 'navy', -.40, .40, -.40, .40, .0040)
    if kind == 0:           # a keeper, his cap the colour of his day
        coat = ('red', 'teal', 'copper', 'moss')[seed // 3 % 4]
        k.m.face(coat, [at(x, y, .0043) for x, y in ((-.30, -.40), (.30, -.40), (.24, -.16), (.10, -.06), (-.10, -.06), (-.24, -.16))], f)
        disc('skin', 0, .06, .0045, w * .135, h * .135)
        disc('snow', 0, -.045, .0047, w * .11, h * .085)
        disc(coat, 0, .185, .0048, w * .15, h * .075)
        patch('snow', -.16, .16, .125, .165, .0050)
        for s in (-1, 1):
            disc('iron', s * .05, .085, .0049, w * .016)
    elif kind == 1:         # hills, a moon, one lit window
        disc('cream', .18, .20, .0043, w * .08)
        k.m.face('ice', [at(x, y, .0044) for x, y in ((-.40, -.40), (.40, -.40), (.40, -.02), (.16, .06), (-.10, -.06), (-.40, .10))], f)
        k.m.face('snow', [at(x, y, .0046) for x, y in ((-.40, -.40), (.40, -.40), (.40, -.18), (.10, -.24), (-.20, -.12), (-.40, -.16))], f)
        patch('red', -.12, .04, -.22, -.08, .0048)
        k.m.face('slate', [at(x, y, .0049) for x, y in ((-.15, -.09), (.07, -.09), (-.04, .02))], f)
        patch('light', -.065, -.015, -.18, -.12, .0050)
    else:                   # the globe, with somebody very small in it
        disc('ice', 0, .06, .0043, w * .26, h * .26, 26)
        disc('navy', 0, .06, .0045, w * .235, h * .235, 26)
        k.m.face('snow', [at(cos(a) * .235, .06 + sin(a) * .235, .0047) for a in [pi * (1.12 + .76 * i / 10) for i in range(11)]], f)
        k.m.face('gold', [at(x, y, .0048) for x, y in ((-.24, -.30), (.24, -.30), (.17, -.17), (-.17, -.17))], f)
        patch('red', -.05, .03, -.09, .02, .0049)
        disc('light', .08, -.06, .0050, w * .018)
        disc('snow', -.10, .17, .0050, w * .012); disc('snow', .10, .14, .0050, w * .010); disc('snow', .02, .22, .0050, w * .012)


# ---- small globes: turned feet, something under each glass; the glass itself is a part of its own (Glassware)
glassware = []


def small_globe(p, r, kind=0):
    turned(['wood', 'wood', 'log', 'wood', 'gold', 'gold', 'gold'], p, [(0, r * 1.02), (r * .10, r * 1.06), (r * .16, r * .98), (r * .26, r * .78), (r * .34, r * .80), (r * .40, r * .84), (r * .45, r * .76), (r * .47, 0)], 18)
    c = p + Y * (r * 1.12)
    cushion(p + Y * (r * .44), r * .70, r * .16, r * .70, n=14)
    y = p + Y * (r * .56)
    if kind == 0:           # a red house
        box('red', y + Y * (r * .20), r * .50, r * .36, r * .40)
        for s in (-1, 1):
            box('snow', y + Y * (r * .47) + X * (s * r * .16), r * .44, r * .07, r * .52, (X * s - Y * .8).normalized(), (Y + X * s * .8).normalized(), Z)
        k.m.bulb(y + v(0, r * .20, r * .20), r * .075, 'light')
    elif kind == 1:         # a fir
        for j in range(4):
            turned(['pine', 'snow'], y + Y * (r * (.04 + .19 * j)), [(0, r * (.36 - .075 * j)), (r * .16, r * (.20 - .045 * j)), (r * .28, r * .01)], 10)
    elif kind == 2:         # a snowman
        for h, s in ((.14, .22), (.42, .16), (.64, .115)):
            ball('snow', y + Y * (r * h), r * s, r * s, r * s, 10, 7)
        turned('red', y + Y * (r * .50), [(0, r * .13), (r * .06, r * .14)], 10)
        turned('iron', y + Y * (r * .73), [(0, r * .15), (r * .02, r * .15), (r * .03, r * .09), (r * .16, r * .09), (r * .16, 0)], 10)
    elif kind == 3:         # a lighthouse that is lit
        turned(['cream', 'red', 'cream', 'red'], y, [(0, r * .20), (r * .18, r * .17), (r * .36, r * .145), (r * .54, r * .12), (r * .66, r * .11)], 12)
        k.m.bulb(y + Y * (r * .73), r * .085, 'light', r * 2)
        turned('iron', y + Y * (r * .80), [(0, r * .13), (r * .10, 0)], 10)
    else:                   # it is summer in this one: a pond, a jetty, trees that are green
        turned('moss', y - Y * (r * .06), [(0, r * .74), (r * .10, r * .66), (r * .13, r * .40)], 18)
        turned('lake', y + Y * (r * .072), [(0, r * .42), (r * .006, r * .40), (r * .006, 0)], 18)
        box('log', y + v(0, r * .10, r * .26), r * .11, r * .025, r * .42)
        box('log', y + v(0, r * .22, -r * .44), r * .50, r * .24, r * .20)
        k.m.bulb(y + v(-r * .12, r * .22, -r * .33), r * .05, 'light')
        k.m.bulb(y + v(r * .12, r * .22, -r * .33), r * .05, 'light')
        for x, z in ((-.46, .08), (.48, -.04), (.40, .36), (-.36, -.34)):
            rod('wood', y + v(x * r, r * .02, z * r), y + v(x * r, r * .26, z * r), r * .03, n=6)
            ball('moss', y + v(x * r, r * .36, z * r), r * .15, r * .14, r * .15, 9, 6)
        k.m.special.append([*(y + Y * (r * .5)), r * 2.2])
    glassware.append((c, r * .86))


def keeper():
    """The one who winds everything, in the units of EstateFigures.cs: he is a metre and three quarters of them."""
    first = k.m.name
    def buttons(points, r):
        for p in points:
            ball('gold', p, r, r, r * .7, 12, 7)
    if first == 'KeeperCoat':
        turned(['wood', 'gold', 'wood', 'wood'], O, [(0, .36), (.045, .36), (.06, .345), (.075, .30), (.078, 0)], 36)
        for s in (-1, 1):
            leg = X * (s * .116)
            ball('iron', leg + v(0, .135, .075), .100, .075, .165, 18, 12)
            turned('iron', leg + Y * .12, [(0, .098), (.10, .088), (.26, .092), (.30, .104)], 20)
            turned('gold', leg + Y * .12, [(.295, .100), (.30, .109), (.325, .109), (.33, .100)], 20)
            turned('navy', leg + Y * .42, [(0, .088), (.26, .092)], 18)
            box('gold', leg + v(s * .088, .56, 0), .012, .24, .030)
        # A long coat, open at the hem, with a fur border and braid.
        skirt = lambda a: 1 + .022 * sin(a * 8)
        turned('red', O, [(.485, .315), (.52, .310), (.62, .262), (.72, .222), (.80, .218), (.90, .236), (1.00, .252), (1.06, .236), (1.11, .165)], 40, wave=skirt)
        turned('snow', O, [(.462, .300), (.460, .322), (.478, .336), (.505, .334), (.520, .318)], 40, wave=lambda a: 1 + .016 * sin(a * 17) + .012 * sin(a * 29))
        for j in range(9):
            y = .53 + .058 * j
            ball('snow', v(.012 * sin(j * 2), y, .328 - .30 * min(.36, (y - .5)) + .012), .028, .032, .020, 12, 8)
        turned('iron', O, [(.690, .236), (.694, .247), (.744, .247), (.748, .236)], 36)
        box('gold', v(0, .719, .248), .120, .078, .022)
        box('iron', v(0, .719, .258), .074, .038, .012)
        for s in (-1, 1):
            buttons([v(s * .088, .80 + .078 * i, .214 + .010 * i) for i in range(4)], .021)
            for i in range(3):
                tube('gold', [v(s * (.088 - .076 * t), .80 + .078 * i - .020 * sin(pi * t), .222 + .010 * i + .008 * sin(pi * t)) for t in [q / 6 for q in range(7)]], .0068, 7)
            box('gold', v(s * .150, .600, .238), .090, .012, .010, (X - Z * (s * .55)).normalized(), Y, (Z + X * (s * .55)).normalized())
            turned('gold', v(s * .222, 1.045, 0), [(0, .088), (.018, .094), (.034, .080), (.044, .045), (.046, 0)], 20)
            for i in range(14):
                a = tau * i / 14
                rod('gold', v(s * .222, 1.047, 0) + radial(a) * .088, v(s * .222, .995, 0) + radial(a) * .096, .008, .006, 6)
        # His scarf, once round and down the front.
        turned('jade', O, [(1.075, .176), (1.085, .206), (1.115, .216), (1.150, .204), (1.165, .165)], 30, wave=lambda a: 1 + .03 * sin(a * 6))
        for s, y in ((-.03, .78), (.058, .84)):
            tube('jade', [v(s + .02 * sin(t * 3), 1.10 - (1.10 - y) * t, .205 + .050 * sin(min(1, t * 1.4) * 1.57)) for t in [q / 8 for q in range(9)]], .040, 10)
            for i in range(5):
                rod('gold', v(s + .02 * sin(3) - .026 + .013 * i, y + .01, .255), v(s + .02 * sin(3) - .030 + .015 * i, y - .042, .258), .0055, .004, 6)
        # The arm that carries the light, and the light.
        tube('red', [v(-.225, 1.030, 0), v(-.290, .965, .020), v(-.332, .870, .050), v(-.345, .790, .085)], .098, 18, .86)
        turned('snow', v(-.347, .772, .092), [(-.028, .080), (-.022, .104), (.012, .106), (.022, .086)], 22, wave=lambda a: 1 + .03 * sin(a * 9))
        ball('cream', v(-.352, .712, .118), .075, .070, .078, 16, 10)
        for i in range(4):
            ball('cream', v(-.390 + .026 * i, .700, .182), .0175, .034, .026, 10, 7)
        tube('iron', [v(-.352, .690, .120), v(-.352, .690, .225), v(-.352, .670, .255), v(-.352, .640, .256)], .013, 9)
        c = v(-.352, .315, .256)
        turned(['brass', 'brass', 'brass'], c, [(0, 0), (0, .088), (.022, .094), (.040, .076)], 24)
        turned('light', c, [(.040, .060), (.100, .072), (.170, .070), (.215, .056)], 16)
        turned(['brass', 'copper', 'copper', 'brass', 'brass'], c, [(.212, .066), (.220, .096), (.252, .070), (.284, .026), (.300, .022), (.305, 0)], 24)
        for i in range(6):
            a = radial(tau * i / 6)
            tube('brass', [c + a * .080 + Y * .034, c + a * .090 + Y * .12, c + a * .082 + Y * .216], .0060, 7)
        tube('brass', [c + v(.040 * cos(t), .300 + .034 * sin(t), 0) for t in [pi * q / 8 for q in range(9)]], .0065, 7)
        k.m.special.append([*(c + v(.05, .12, .02)), .50])
    elif first == 'KeeperHead':
        ball('skin', v(0, .185, .010), .232, .232, .212, 30, 20)
        for s in (-1, 1):
            ball('skin', v(s * .226, .170, .006), .036, .056, .038, 14, 9)
            ball('rose', v(s * .140, .112, .160), .046, .032, .026, 14, 9)
            ball('snow', v(s * .098, .278, .196), .052, .016, .022, 14, 8)     # brows
            # Whiskers: a moustache in two curls and a beard in locks.
            tube('snow', [v(s * (.012 + .155 * t), .098 - .030 * sin(t * 2.6) + .062 * t * t, .232 - .050 * t) for t in [q / 8 for q in range(9)]], .032, 12, .25)
            for i in range(5):
                tube('snow', [v(s * (.020 + .042 * i) * (1 - .30 * t), .070 - .012 * i - (.160 - .022 * i) * t, .206 - .024 * i + .040 * sin(t * 2.4)) for t in [q / 5 for q in range(6)]], .034, 10, .30)
            tube('snow', [v(s * .222, .250 - .24 * t, .070 + .050 * t) for t in [q / 5 for q in range(6)]], .042, 10, .7)
        ball('rose', v(0, .146, .232), .038, .036, .042, 16, 10)
        # The cap: knitted, with a fur brim, sunk a little to one side.
        turned('snow', Y * .02, [(.268, .232), (.262, .262), (.282, .284), (.322, .286), (.350, .266), (.356, .236)], 40, wave=lambda a: 1 + .015 * sin(a * 13) + .012 * sin(a * 31))
        rows = []
        for j in range(13):
            t = j / 12
            c = v(.02 * t + .150 * t * t, .360 + .30 * t - .13 * t ** 3, -.015 - .10 * t * t)
            r = .254 * (1 - t) ** .62 + .022
            rows.append([(c + radial(tau * i / 32) * (r * (1 + .018 * sin(i * pi / 2))), (radial(tau * i / 32) + Y * (.30 + .5 * t)).normalized()) for i in range(32)])
        k.strip('red', rows)
        turned('gold', v(.004, .392, -.016), [(0, .256), (.004, .262), (.020, .258), (.024, .248)], 36)
        end = v(.172, .528, -.118)
        ball('snow', end, .066, .062, .066, 18, 12)
        for i in range(26):
            d = v(sin(i * 2.4) * sqrt(1 - ((i / 13) - 1) ** 2), i / 13 - 1, cos(i * 2.4) * sqrt(1 - ((i / 13) - 1) ** 2))
            ball('snow', end + d * .055, .020, .020, .020, 7, 5)
        k.star('gold', v(0, .325, .292), .040, 5)
    elif first == 'KeeperEyes':
        for s in (-1, 1):
            ball('cream', v(s * .088, .006, -.022), .044, .048, .030, 18, 12)
            ball('teal', v(s * .086, .004, .001), .024, .028, .012, 14, 9)
            ball('iron', v(s * .086, .004, .009), .013, .017, .007, 12, 8)
            ball('light', v(s * .086 - .008, .014, .015), .0062, .0066, .003, 8, 5)
    else:                       # KeeperArm, about his shoulder
        ball('red', O, .108, .096, .104, 18, 12)
        tube('red', [O, v(.030, -.09, .010), v(.055, -.18, .024), v(.068, -.250, .040)], .098, 18, .84)
        turned('gold', v(.052, -.170, .022), [(-.012, .088), (-.008, .097), (.008, .097), (.012, .088)], 22)
        turned('snow', v(.072, -.265, .044), [(-.028, .082), (-.022, .104), (.012, .106), (.022, .086)], 22, wave=lambda a: 1 + .03 * sin(a * 9))
        ball('cream', v(.082, -.335, .072), .076, .086, .070, 16, 11)
        ball('cream', v(.030, -.330, .125), .030, .042, .034, 12, 8)
        for i in range(4):
            ball('cream', v(.050 + .024 * i, -.402, .092 - .006 * i), .020, .046, .024, 10, 7)
