"""Blender: --background --factory-startup --python Authoring/winter_glass.py

The keeper's station again, for looking at from close by: the same outline as
keepsake.py, with rooms inside. Units are the miniature's; the player draws it
eighteen times larger. What can be walked on is written from the same numbers
(Server/data/winter_glass.json, metres from the centre of the glass).
"""
import json
import sys
from math import atan2, cos, degrees, pi, sin, sqrt, tau
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import keepsake as k
from keepsake import O, X, Y, Z, ball, beam, box, radial, rod, spun, star, v, window, wreath
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
k.OUT = ROOT / 'Mod/WinterGlass/town.glb'
SCALE = 18
CENTRE = .45            # of the glass over the miniature's floor
solids = []             # [x, y, z, w, h, d, yaw, pitch]: pitch about X, then yaw about Y


def metres(p):
    return v(p.x, p.y - CENTRE, p.z) * SCALE


def solid(c, w, h, d, yaw=0., pitch=0.):
    c = metres(c)
    solids.append([round(a, 4) for a in (*c, w * SCALE, h * SCALE, d * SCALE, yaw, pitch)])


def block(p, c, w, h, d):
    box(p, c, w, h, d)
    solid(c, w, h, d)


def part(name, reach):
    k.m = k.Part(name)
    k.m.reach = reach
    return k.m


# ---- the house: x -.378..-.152, the door towards +Z
HX, HZ, HW, HD = -.113, .015, .53, .447
FLOOR, CEILING, EAVES = .165, .44, .57
WALL = .015
DOOR_W, DOOR_H = .13, .2
BACK_X, BACK_W, BACK_H = -.2, .075, .118       # the low door at the back
T = v(.164, 0, -.012)                          # the tower
TW, TD, TWALL = .229, .253, .013
HATCH_Z, HATCH_W, HATCH_H = -.004, .066, .115   # from the house into the tower
CHAMBER, LOFT = .745, .995
DIAL_Y, DIAL_R = .873, .1


def wall(paint, fixed, axis, lo, hi, y0, y1, t, holes=(), hard=True):
    """A wall along X or Z between lo and hi, `fixed` on the other axis, with openings (centre, width, y0, y1)."""
    def piece(a, b, c, d):
        if b - a < 1e-5 or d - c < 1e-5:
            return
        centre = v((a + b) / 2, (c + d) / 2, fixed) if axis == 'x' else v(fixed, (c + d) / 2, (a + b) / 2)
        size = (b - a, d - c, t) if axis == 'x' else (t, d - c, b - a)
        if paint:
            box(paint, centre, *size)
        if hard:
            solid(centre, *size)
    at = lo
    for c, w, a, b in sorted(holes):
        piece(at, c - w / 2, y0, y1)
        piece(c - w / 2, c + w / 2, y0, max(y0, min(a, y1)))
        piece(c - w / 2, c + w / 2, min(y1, max(b, y0)), y1)
        at = c + w / 2
    piece(at, hi, y0, y1)


def house():
    x0, x1, z0, z1 = HX - HW / 2, HX + HW / 2, HZ - HD / 2, HZ + HD / 2
    front = [(HX, DOOR_W, 0, FLOOR + DOOR_H)]
    back = [(BACK_X, BACK_W, 0, FLOOR + BACK_H)]
    # Plaster within, boards without; the tower stands in the eastern wall.
    inner = WALL / 2
    for hard, paint, grow in ((True, 'cream', 0),):
        wall(paint, z1 - inner, 'x', x0, x1, .13, EAVES, WALL, front, hard)
        wall(paint, z0 + inner, 'x', x0, x1, .13, EAVES, WALL, back, hard)
        wall(paint, x0 + inner, 'z', z0 + WALL, z1 - WALL, .13, EAVES, WALL, (), hard)
        wall(paint, x1 - inner, 'z', T.z + TD / 2, z1 - WALL, .13, EAVES, WALL, (), hard)
        wall(paint, x1 - inner, 'z', z0 + WALL, T.z - TD / 2, .13, EAVES, WALL, (), hard)
    for j in range(11):
        y = .185 + .035 * j
        p = 'plum' if j % 2 else 'red'
        for z, holes in ((z1 + .0015, front), (z0 - .0015, back)):
            wall(p, z, 'x', x0 - .003, x1 + .003, y - .0165, y + .0165, .003, holes, False)
        wall(p, x0 - .0015, 'z', z0, z1, y - .0165, y + .0165, .003, (), False)
    for side in (-1, 1):
        f = Z * side
        origin = v(HX, 0, HZ) + f * .228
        for i in (-1, 1):
            box('log', origin + X * (.247 * i) + Y * .361, .034, .416, .041)
            window(origin + X * (.164 * i) + Y * .364, .081, .142, f)
        box('gold', origin + Y * .52, .54, .013, .036)
    # The front door: posts, a round head with a lamp, and the leaf standing open.
    f = v(HX, 0, z1)
    for i in (-1, 1):
        box('wood', f + v(i * (DOOR_W / 2 + .009), FLOOR + DOOR_H / 2, .006), .018, DOOR_H, .034)
        box('gold', f + v(i * (DOOR_W / 2 + .001), FLOOR + DOOR_H / 2, .016), .004, DOOR_H, .02)
    box('wood', f + v(0, FLOOR + DOOR_H + .008, .006), DOOR_W + .05, .016, .038)
    rod('wood', f + v(0, FLOOR + DOOR_H + .012, -.004), f + v(0, FLOOR + DOOR_H + .012, .019), .062, n=24)
    rod('pane', f + v(0, FLOOR + DOOR_H + .012, .012), f + v(0, FLOOR + DOOR_H + .012, .022), .049, n=24)
    for i in range(5):
        a = radial(0) * 0 + v(cos(pi * i / 4), sin(pi * i / 4), 0)
        beam('wood', f + v(0, FLOOR + DOOR_H + .012, .024), f + v(0, FLOOR + DOOR_H + .012, .024) + a * .05, .004, .004)
    wreath(f + v(0, FLOOR + DOOR_H + .085, .012), .03)
    hinge = f + v(-DOOR_W / 2 + .004, FLOOR, -WALL - .002)
    along = v(-.36, 0, -1).normalized()
    leaf = hinge + along * (DOOR_W / 2)
    box('jade', leaf + Y * (DOOR_H / 2), DOOR_W, DOOR_H - .004, .008, along, Y, along.cross(Y))
    for h in (.03, .1, .17):
        box('leaf', leaf + Y * h, DOOR_W * .8, .045, .011, along, Y, along.cross(Y))
    k.m.bulb(hinge + along * (DOOR_W * .9) + Y * .09 + along.cross(Y) * .009, .005, 'gold')
    # Trodden snow up to the sill: nobody has to climb.
    lo, hi = v(HX, .150, z1 + .1), v(HX, FLOOR, z1 - .012)
    up = (hi - lo).normalized()
    normal = up.cross(X) if up.cross(X).y > 0 else X.cross(up)
    c, length = (lo + hi) * .5 - normal * .01, (hi - lo).length
    box('ice', c, .19, .02, length, X, normal, up)
    solid(c, .19, .02, length, 0., degrees(atan2(hi.y - lo.y, lo.z - hi.z)))
    # The low door out: a brass arch.
    b = v(BACK_X, 0, z0)
    for d in (-.004, WALL + .004):
        for i in (-1, 1):
            box('brass', b + v(i * (BACK_W / 2 + .004), FLOOR + BACK_H / 2, d), .008, BACK_H, .008)
        box('brass', b + v(0, FLOOR + BACK_H + .004, d), BACK_W + .022, .008, .008)
        star('gold', b + v(0, FLOOR + BACK_H + .02, d), .014, 8)
    # Floor and ceiling.
    block('wood', v(HX, FLOOR - .012, HZ), HW - .02, .024, HD - .02)
    for j in range(19):
        z = z0 + .024 + j * .0222
        box('log' if j % 3 else 'wood', v(HX, FLOOR + .0004, z), HW - .034, .0016, .0205)
    box('wood', v(HX, CEILING + .006, HZ), HW - .02, .012, HD - .02)
    for j in range(5):
        beam('log', v(x0 + .01, CEILING - .009, z0 + .05 + j * .086), v(x1 - .01, CEILING - .009, z0 + .05 + j * .086), .018, .014)
    # The gables above the ceiling are closed, as in the miniature.
    roof(False, HX, HZ, HW, HD, .565, .259, True)
    c = v(-.259, .743, -.076)
    box('wood', c, .084, .338, .087)
    for i in range(6):
        box('log', c + Y * (.04 + .024 * i), .089, .022, .091)
    box('plum', c + Y * .159, .114, .034, .115)
    # The waiting room: only its outside.
    # It begins behind the tower, whose shaft is hollow now.
    side, rear = T.x + TW / 2 - .001, T.z - TD / 2 + .001
    for paint, y, high, x1a, zf, zb in (('wood', .301, .314, .5025, .112, -.24), ('cream', .324, .23, .5065, .116, -.244)):
        block(paint, v((side + x1a) / 2, y, (zf + zb) / 2), x1a - side, high, zf - zb)
        block(paint, v((.17 + side) / 2, y, (rear + zb) / 2), side - .17, high, rear - zb)
    for q in (Z, -Z):
        for j in range(2):
            window(v(.288 + j * .127, .318, -.064) + q * .182, .079, .114, q)
    window(v(.51, .323, -.064), .127, .135, X, True)
    roof(True, .338, -.064, .337, .36, .459, .153, False)
    for j in (-1, 1):
        window(v(x0 - .005, .343, HZ + j * .106), .1, .158, -X, True)


def holed(paint, centre, u, f, half, y0, y1, r, t, n=40):
    """A square panel with a round opening."""
    def ring(q):
        a = tau * q / n
        d = u * cos(a) + Y * sin(a)
        reach = min(half / max(1e-6, abs(cos(a))), ((y1 - centre.y) if sin(a) > 0 else (centre.y - y0)) / max(1e-6, abs(sin(a))))
        return d * r, d * reach
    for i in range(n):
        (a, b), (c, d) = ring(i), ring(i + 1)
        for s in (-1, 1):
            e = centre + f * (s * t / 2)
            k.m.face(paint, [e + a, e + b, e + d, e + c], f * s)
        mid = -(a + c).normalized()
        k.m.face('gold', [centre + a - f * (t / 2), centre + c - f * (t / 2), centre + c + f * (t / 2), centre + a + f * (t / 2)], mid)


def tower():
    # Walls with a way in from the house.
    x0, x1, z0, z1 = T.x - TW / 2, T.x + TW / 2, T.z - TD / 2, T.z + TD / 2
    half = TWALL / 2
    wall('plum', x0 + half, 'z', z0, z1, .13, CHAMBER, TWALL, [(HATCH_Z, HATCH_W, 0, FLOOR + HATCH_H)])
    wall('plum', x1 - half, 'z', z0, z1, .13, CHAMBER, TWALL)
    for z in (z0 + half, z1 - half):
        wall('plum', z, 'x', x0 + TWALL, x1 - TWALL, .13, CHAMBER, TWALL)
    # Plaster inside, with a dado of boards that follows nothing but the floor.
    for paint, a, b, d in (('cream', FLOOR, CHAMBER - .013, .0008), ('log', FLOOR, FLOOR + .05, .0018)):
        wall(paint, x0 + TWALL + d / 2, 'z', z0 + TWALL, z1 - TWALL, a, b, d, [(HATCH_Z, HATCH_W, 0, FLOOR + HATCH_H)], False)
        wall(paint, x1 - TWALL - d / 2, 'z', z0 + TWALL, z1 - TWALL, a, b, d, (), False)
        for z in (z0 + TWALL + d / 2, z1 - TWALL - d / 2):
            wall(paint, z, 'x', x0 + TWALL, x1 - TWALL, a, b, d, (), False)
    for d in (x0 - .002, x0 + TWALL + .002):
        for i in (-1, 1):
            box('gold', v(d, FLOOR + HATCH_H / 2, HATCH_Z + i * (HATCH_W / 2 + .003)), .004, HATCH_H, .006)
        box('gold', v(d, FLOOR + HATCH_H + .003, HATCH_Z), .004, .006, HATCH_W + .012)
    for i in (-1, 1):
        for j in (-1, 1):
            box('log', T + v(i * .107, .62, j * .115), .035, .787, .037)
    for h, d, p in [(.668, .261, 'gold'), (.697, .295, 'wood'), (.719, .302, 'snow'), (.751, .263, 'brass'),
                    (.995, .269, 'gold'), (1.023, .314, 'wood')]:
        if h in (.995, 1.023):
            box(p, T + Y * h, d, .024, d + .016)
            continue
        # Bands round the shaft, not through it.
        for s in (-1, 1):
            reach = (d - TW) / 2
            box(p, T + v(s * (TW / 2 + reach / 2), h, 0), reach, .024, d + .016)
            box(p, T + v(0, h, s * (TD / 2 + reach / 2)), TW, .024, reach)
    block('wood', v(T.x, FLOOR - .012, T.z), TW - .002, .024, TD - .002)
    # Four dials with nothing in them but the hands: whoever stands inside looks out through the clock.
    for i in range(4):
        f = radial(i * pi / 2)
        u = Y.cross(f)
        wide = (TW if i % 2 == 0 else TD) / 2
        out = (TD if i % 2 == 0 else TW) / 2 - half
        c = T + Y * DIAL_Y + f * out
        holed('plum', c, u, f, wide, CHAMBER, LOFT, DIAL_R, TWALL)
        for s in (-1, 1):
            e = c + f * (s * (half + .002))
            spun('gold', e, [(-.003, DIAL_R + .009), (.003, DIAL_R + .009), (.003, DIAL_R), (-.003, DIAL_R)], 48, f, u, closed=False)
        spun('gold', c, [(-.002, .066), (.002, .066), (.002, .0635), (-.002, .0635)], 40, f, u, closed=False)
        for j in range(12):
            a = tau * j / 12
            r = u * sin(a) + Y * cos(a)
            beam('light' if j % 3 == 0 else 'gold', c + r * .066, c + r * (DIAL_R + .001), .0075 if j % 3 == 0 else .004, .004, f)
        rod('gold', c - f * .006, c + f * .006, .008, n=12)
        solid(c, *((2 * wide, LOFT - CHAMBER, TWALL) if i % 2 == 0 else (TWALL, LOFT - CHAMBER, 2 * wide)))
        if i != 3:
            window(T + Y * .607 + f * (.13 if i % 2 == 0 else .12), .064, .119, f)
    # The way up: ten flights round an open well, a landing at each corner.
    ix, iz, w = TW / 2 - TWALL, TD / 2 - TWALL, .047
    runs = [('x', 1), ('z', -1), ('x', -1), ('z', 1)]
    corner = v(-ix + w / 2, FLOOR, iz - w / 2)
    run = {'x': 2 * ix - 2 * w, 'z': 2 * iz - 2 * w}
    order = [runs[i % 4] for i in range(10)]
    grade = (CHAMBER - FLOOR) / sum(run[a] for a, _ in order)
    for i, (axis, way) in enumerate(order):
        length, rise = run[axis], run[axis] * grade
        d = (X if axis == 'x' else Z) * way
        a = corner + d * (w / 2)
        b = a + d * length + Y * rise
        yaw = degrees(atan2(d.x, d.z))
        slope = sqrt(length * length + rise * rise)
        up = (b - a).normalized()
        side = Y.cross(d)
        normal = up.cross(side)
        if normal.y < 0:
            normal = -normal
        mid = T + (a + b) * .5 - normal * .006
        solids.append([round(q, 4) for q in (*metres(mid), w * SCALE, .012 * SCALE, slope * SCALE, yaw, -degrees(atan2(rise, length)))])
        steps = 10
        for s in range(steps):
            c = T + a.lerp(b, (s + .5) / steps)
            box('log' if s % 2 else 'wood', c + Y * (.0005 - .003), w - .002, .006, length / steps + .004, side, Y, d)
        # Stringer and rail on the side of the well.
        inward = side if side.dot((a + b) * .5 * 1) < 0 else -side
        flat = lambda q: q + inward * (w / 2)
        beam('wood', T + flat(a) - Y * .006, T + flat(b) - Y * .006, .012, .004, inward)
        rod('brass', T + flat(a) + Y * .05, T + flat(b) + Y * .05, .0022, n=6)
        for s in range(5):
            q = T + flat(a.lerp(b, s / 4))
            rod('iron', q, q + Y * .05, .0013, n=5)
        m0 = T + (a + b) * .5 + inward * (w / 2)
        solids.append([round(q, 4) for q in (*metres(m0 + Y * .028), .004 * SCALE, .07 * SCALE, slope * SCALE, yaw, -degrees(atan2(rise, length)))])
        corner = b + d * (w / 2)
        if i < 9:
            block('wood', T + corner - Y * .006, w, .012, w)
        if i % 2 == 1:
            k.lantern_small(T + corner + Y * .085 - v(corner.x, 0, corner.z).normalized() * -.018)
    # The chamber's floor, open over the last flight and a half.
    y = CHAMBER - .006
    gap_x, gap_z = ix - w - .002, iz - w - .002
    lip = -.052     # head height over the ninth flight
    block('wood', T + v((-ix + gap_x) / 2, y, (-iz + gap_z) / 2), gap_x + ix, .012, gap_z + iz)
    block('wood', T + v((-ix + lip) / 2, y, (gap_z + iz) / 2), ix + lip, .012, iz - gap_z)
    block('wood', T + v((gap_x + ix) / 2, y, (-iz - iz + w) / 2), ix - gap_x, .012, w)
    for a, b in ((v(gap_x, CHAMBER, -iz + w + .004), v(gap_x, CHAMBER, gap_z)), (v(gap_x, CHAMBER, gap_z), v(lip, CHAMBER, gap_z)),
                 (v(lip, CHAMBER, gap_z), v(lip, CHAMBER, iz))):
        rod('brass', T + a + Y * .05, T + b + Y * .05, .0024, n=6)
        for s in range(5):
            q = T + a.lerp(b, s / 4)
            rod('iron', q, q + Y * .05, .0014, n=5)
        c = T + (a + b) * .5 + Y * .03
        solid(c, abs(a.x - b.x) + .004, .06, abs(a.z - b.z) + .004)
    box('wood', T + Y * (LOFT - .004), TW - .01, .008, TD - .01)
    # Roof, as outside in the miniature.
    for i in range(4):
        a = T + Y * 1.032
        d1, d2 = radial((i + .5) * pi / 2), radial((i + 1.5) * pi / 2)
        rows = []
        for yy, r in [(0, .256), (.027, .229), (.082, .151), (.163, .072), (.241, .026)]:
            n = (d1 + d2 + Y * (1.48 - yy * 4.4)).normalized()
            rows.append([(a + Y * yy + q * r, n) for q in [d1, d2]])
        k.strip('teal', rows, False)
        for j in range(4):
            rod('gold', rows[j][0][0], rows[j + 1][0][0], .009, n=6)
        rod('snow', rows[0][0][0], rows[0][1][0], .019, n=8)
    spun('snow', T, [(1.191, .067), (1.213, .055), (1.278, .024)], 8)
    rod('brass', T + Y * 1.265, T + Y * 1.342, .009)
    k.m.bulb(T + Y * 1.297, .029, 'gold')
    star('gold', T + Y * 1.365, .069, 8)
    star('light', T + Y * 1.365, .048, 8, Z, X)


def lantern_small(p):
    rod('iron', p + Y * .014, p + Y * .03, .0012, n=5)
    spun('iron', p, [(.01, .007), (.013, .007), (.018, .001)], 8)
    k.m.bulb(p, .0072, 'light', .05)
    k.m.special.append([*p, .1])


k.lantern_small = lantern_small


def hearth():
    x = HX - HW / 2 + WALL
    c = v(x + .022, 0, HZ - .01)
    # Uneven stones round the fire.
    for j in range(9):
        y = FLOOR + .009 + j * .0165
        shift = .006 if j % 2 else 0
        for i in range(-4, 5):
            z = c.z + i * .0195 + shift
            if j < 5 and abs(z - c.z) < .036:
                continue
            box('slate' if (i * 7 + j * 3) % 5 else 'ice', v(c.x, y, z), .044 + .003 * ((i + j) % 3), .0155, .0185)
    solid(v(c.x, FLOOR + .08, c.z), .05, .16, .19)
    box('iron', v(c.x - .02, FLOOR + .04, c.z), .006, .084, .076)
    box('log', v(c.x + .008, FLOOR + .163, c.z), .066, .012, .205)
    for i in (-1, 0, 1):
        rod('log', v(c.x - .008 + .006 * i, FLOOR + .008 + .006 * (i == 0), c.z - .026), v(c.x + .006 * i, FLOOR + .008 + .006 * (i == 0), c.z + .026), .0055, n=7)
    for i in range(5):
        ball('light', v(c.x - .004, FLOOR + .014 + .003 * (i % 2), c.z - .02 + i * .01), .006, .008 + .003 * (i % 2), .005, 6, 4)
    k.m.special.append([c.x + .02, FLOOR + .03, c.z, .24])
    for i in (-1, 1):
        box('log', v(c.x - .004, FLOOR + .29, c.z + i * .05), .04, .245, .004)
    box('log', v(c.x - .004, FLOOR + .225, c.z), .032, .11, .15)
    # On the mantel: a clock, two candles, a very small tree.
    top = v(c.x + .012, FLOOR + .169, c.z)
    box('jade', top + Y * .014, .012, .028, .024)
    rod('cream', top + v(.0055, .017, 0), top + v(.0075, .017, 0), .008, n=14)
    for i in (-1, 1):
        rod('cream', top + v(0, 0, i * .05), top + v(0, .019, i * .05), .0025, n=8)
        k.m.bulb(top + v(0, .022, i * .05), .0024, 'light', .03)
        k.m.special.append([*(top + v(.01, .022, i * .05)), .07])
    for j in range(4):
        spun('pine', top + v(0, .004 + .007 * j, .078), [(0, .011 - .0024 * j), (.01, .001)], 9)
    # Stockings.
    for i, p in enumerate(('red', 'jade', 'teal')):
        a = v(c.x + .044, FLOOR + .148, c.z - .06 + .06 * i)
        box(p, a, .005, .024, .0095)
        box(p, a + v(.0, -.012, .005), .0055, .008, .018)
        box('snow', a + Y * .013, .0065, .006, .0115)


def tiny_globe(p, r):
    spun('wood', p, [(0, r * .95), (r * .3, r * .72)], 14)
    spun('gold', p, [(r * .3, r * .78), (r * .42, r * .72)], 14)
    ball('snow', p + Y * (r * .5), r * .66, r * .26, r * .66, 10, 4)
    box('red', p + Y * (r * .9), r * .42, r * .36, r * .36)
    spun('snow', p + Y * (r * 1.07), [(0, r * .36), (r * .3, r * .04)], 4)
    k.m.bulb(p + v(0, r * .9, r * .2), r * .07, 'light')


def workshop():
    z0 = HZ - HD / 2 + WALL
    # The bench under the eastern window of the back wall.
    b = v(-.055, FLOOR, z0 + .034)
    box('log', b + Y * .044, .19, .008, .062)
    box('wood', b + v(0, .0385, .028), .19, .009, .004)
    for i in (-1, 1):
        for j in (-1, 1):
            box('wood', b + v(i * .088, .02, j * .025), .008, .04, .008)
    box('wood', b + Y * .012, .17, .004, .05)
    solid(b + Y * .024, .19, .048, .062)
    tiny_globe(b + v(-.062, .048, .004), .017)
    tiny_globe(b + v(.012, .048, -.012), .012)
    # A half-finished one: the wood and the snow, its glass still beside it.
    p = b + v(-.02, .048, .01)
    spun('wood', p, [(0, .013), (.004, .01)], 14)
    ball('snow', p + Y * .006, .009, .003, .009, 10, 4)
    # Tools, a vice, a lamp with a green shade, gears.
    for i in range(6):
        t = b + v(.03 + .009 * i, .0495, .014 - .002 * (i % 3))
        rod('log', t - Z * .009, t, .0017, n=6)
        rod('ice', t, t + Z * .011, .0009, n=5)
    box('iron', b + v(.083, .055, .02), .012, .014, .02)
    rod('iron', b + v(.083, .053, .03), b + v(.083, .053, .044), .0016, n=6)
    lamp = b + v(.056, .048, -.018)
    rod('brass', lamp, lamp + Y * .03, .0014, n=6)
    spun('jade', lamp, [(.028, .013), (.038, .004)], 14)
    k.m.bulb(lamp + Y * .029, .0045, 'light', .05)
    k.m.special.append([*(lamp + v(0, .02, .01)), .12])
    for i, (dx, r) in enumerate(((-.036, .009), (-.042, .006), (.0, .007))):
        c = b + v(dx, .0495, .022)
        spun('brass', c, [(0, r), (.0022, r)], 12)
        for j in range(12):
            a = radial(tau * j / 12)
            box('brass', c + a * r + Y * .0011, .0022, .0022, .003, Y.cross(a), Y, a)
    # Shelves above it: globes, jars, books.
    for level in range(3):
        y = FLOOR + .1 + .038 * level
        s = v(-.055, y, z0 + .012)
        box('log', s, .19, .004, .024)
        for i in range(9):
            q = s + v(-.084 + .021 * i, .002, .0)
            kind = (i * 5 + level * 3) % 4
            if kind == 0:
                tiny_globe(q, .0085)
            elif kind == 1:
                spun(('teal', 'ice', 'red')[i % 3], q, [(0, .006), (.012, .006), (.016, .004)], 10)
                rod('gold', q + Y * .016, q + Y * .0185, .0045, n=10)
            else:
                for b2 in range(3):
                    h = .017 + .003 * ((i + b2) % 3)
                    box(('plum', 'jade', 'teal', 'red', 'gold')[(i + b2 + level) % 5], q + v((b2 - 1) * .0052, h / 2, -.002), .0046, h, .014)
    # A stool, a rug, an armchair by the fire, a table with tea.
    q = v(-.07, FLOOR, z0 + .092)
    rod('wood', q, q + Y * .022, .0025, n=6)
    spun('red', q, [(.022, .014), (.027, .015), (.029, .012)], 14)
    spun('wood', q, [(0, .012), (.003, .011)], 10)
    solid(q + Y * .014, .024, .028, .024)
    rug = v(-.235, FLOOR + .0015, HZ - .01)
    for r, p in ((.074, 'red'), (.066, 'cream'), (.061, 'plum'), (.036, 'gold'), (.032, 'jade')):
        spun(p, rug, [(0, r), (.0004 + .0003 * (.08 - r) / .01, r - .001)], 32)
    for j in range(8):
        star('cream', rug + radial(tau * j / 8) * .048 + Y * .0032, .009, 4, X, Y) if False else None
    c = v(-.262, FLOOR, HZ + .088)
    f = (v(-.34, 0, HZ - .01) - v(c.x, 0, c.z)).normalized()
    u = Y.cross(f)
    box('plum', c + Y * .017, .044, .016, .042, u, Y, f)
    box('plum', c + Y * .043 - f * .02, .044, .05, .01, u, Y, f)
    for i in (-1, 1):
        box('red', c + Y * .027 + u * (i * .022), .008, .026, .044, u, Y, f)
    box('cream', c + Y * .032 - f * .011, .024, .02, .006, u, (Y + f * -.3).normalized(), f)
    solid(c + Y * .024, .052, .048, .048, degrees(atan2(f.x, f.z)))
    t = v(-.2, FLOOR, HZ + .098)
    spun('log', t, [(0, .012), (.003, .003), (.026, .003), (.028, .02), (.031, .02)], 16)
    spun('cream', t, [(.031, .0055), (.038, .007), (.041, .003)], 12)
    for i in (-1, 1):
        spun('cream', t + v(i * .011, .031, .006), [(0, .0025), (.005, .004)], 10)
    solid(t + Y * .016, .034, .032, .034)
    # Hooks by the door: a coat, a scarf, a lantern. A tall clock in the corner.
    h = v(HX + .1, FLOOR + .075, HZ + HD / 2 - WALL - .004)
    box('log', h, .05, .006, .006)
    box('jade', h + v(-.012, -.023, -.004), .02, .042, .009)
    box('red', h + v(.012, -.02, -.004), .006, .036, .006)
    g = v(HX - .16, FLOOR, HZ + HD / 2 - WALL - .016)
    box('wood', g + Y * .06, .036, .12, .024)
    box('gold', g + v(0, .108, -.0135), .03, .03, .002)
    rod('cream', g + v(0, .108, -.013), g + v(0, .108, -.016), .0125, n=20)
    beam('iron', g + v(0, .108, -.017), g + v(.0, .117, -.017), .0016, .001)
    beam('iron', g + v(0, .108, -.017), g + v(.006, .104, -.017), .0016, .001)
    box('slate', g + v(0, .052, -.0125), .018, .064, .002)
    solid(g + Y * .06, .036, .12, .024)
    # Lamps from the beams.
    for x, z in ((-.24, HZ + .02), (-.03, HZ - .09), (-.1, HZ + .13)):
        rod('iron', v(x, CEILING - .01, z), v(x, FLOOR + .15, z), .001, n=5)
        spun('brass', v(x, FLOOR + .128, z), [(.014, .019), (.02, .012), (.024, .003)], 16)
        k.m.bulb(v(x, FLOOR + .138, z), .0075, 'light', .08)
        k.m.special.append([x, FLOOR + .12, z, .2])
    # Garlands along two beams.
    for j in (1, 3):
        z = HZ - HD / 2 + .05 + j * .086
        last = None
        for i in range(29):
            t = i / 28
            p = v(HX - HW / 2 + .02 + t * .37, CEILING - .022 - .03 * abs(sin(t * pi * 3)), z)
            if last is not None:
                rod('pine', last, p, .0026, n=5)
            if i % 3 == 1:
                k.m.bulb(p - Y * .005, .0036, ('light', 'berry', 'gold')[i // 3 % 3])
            last = p
    # Paper stars in the windows' light, crates of glass, a sledge against the wall.
    for i, (x, z) in enumerate(((.105, HZ + .185), (.075, HZ + .19), (.1, HZ + .155))):
        block(('log', 'wood', 'log')[i], v(x, FLOOR + .014, z), .027, .028, .027)
        tiny_globe(v(x, FLOOR + .028, z), .009)


def works():
    """The clockwork in the well and in the chamber; what turns is drawn apart."""
    y = CHAMBER
    c = T + v(-.03, y, .004)
    # A frame of two brass plates round the great axle.
    for d in (-.02, .02):
        for i in (-1, 1):
            beam('brass', c + v(i * .03, 0, d), c + v(i * .012, .085, d), .006, .004)
        rod('brass', c + v(0, .06, d - .002), c + v(0, .06, d + .002), .02, n=24)
        box('wood', c + v(0, .004, d), .076, .008, .01)
    solid(c + Y * .045, .05, .09, .046)
    k.m.bulb(T + Y * (LOFT - .03), .012, 'light', .16)
    rod('iron', T + Y * (LOFT - .02), T + Y * LOFT, .002, n=5)
    k.m.special.append([*(T + Y * (LOFT - .06)), .3])
    k.m.special.append([*(T + Y * (CHAMBER + .05)), .16])


def torus(p, c, wide, high, r, n=40, m=12):
    rows = []
    for i in range(n):
        a = tau * i / n
        d = v(cos(a), sin(a), 0)
        out = v(cos(a) / wide, sin(a) / high, 0).normalized()
        rows.append([(c + v(d.x * wide, d.y * high, 0) + (out * cos(tau * j / m) + Z * sin(tau * j / m)) * r,
                      out * cos(tau * j / m) + Z * sin(tau * j / m)) for j in range(m)])
    k.strip(p, rows + rows[:1])


def key():
    """The winding key, about its axle: along Z, the bow towards +Z."""
    rod('brass', -Z * .034, Z * .044, .0055, n=14)
    rod('gold', Z * .024, Z * .03, .0085, n=16)
    for s in (-1, 1):
        c = v(s * .021, 0, .046)
        torus('gold', c, .017, .015, .0042)
        k.m.bulb(c + X * (s * .021), .005, 'berry')


def gear(teeth, r, width):
    spun('brass', -Z * (width / 2), [(0, r * .92), (width, r * .92)], 40, Z, X, closed=False)
    spun('brass', -Z * (width / 2), [(0, r * .76), (width, r * .76)], 40, Z, X, closed=False)
    for s in (-1, 1):
        for i in range(40):
            a, b = tau * i / 40, tau * (i + 1) / 40
            p, q = v(cos(a), sin(a), 0), v(cos(b), sin(b), 0)
            e = Z * (s * width / 2)
            k.m.face('gold', [e + p * (r * .76), e + p * (r * .92), e + q * (r * .92), e + q * (r * .76)], Z * s)
    for i in range(teeth):
        a = tau * i / teeth
        d = v(cos(a), sin(a), 0)
        box('gold', d * (r * .955), r * .11, tau * r / teeth * .5, width, d, Z.cross(d), Z)
    for i in range(5):
        a = tau * i / 5
        d = v(cos(a), sin(a), 0)
        beam('brass', d * (r * .1), d * (r * .8), r * .075, width * .7, Z)
    rod('gold', -Z * width, Z * width, r * .16, n=16)


def under_house(part):
    # The snow is level under the floors, and drifts stop at the walls.
    for p in part.vertices:
        if p.y < .3 and (abs(p.x - HX) < HW / 2 - .004 and abs(p.z - HZ) < HD / 2 - .004
                         or abs(p.x - T.x) < TW / 2 - .004 and abs(p.z - T.z) < TD / 2 - .004):
            p.y = min(p.y, .138)


def roof(east, *a):
    # The roofs lean on the tower, and end inside its walls.
    first = len(k.m.vertices)
    k.gable(*a)
    edge = T.x + (TW / 2 - .006) * (1 if east else -1)
    for p in k.m.vertices[first:]:
        if abs(p.z - T.z) < TD / 2 - .002 and p.y < LOFT and (p.x < edge if east else p.x > edge):
            p.x = edge


def coach():
    """An open coach one can sit in; the miniature's is a closed box of the same length."""
    box('iron', Y * .047, .228, .022, .089)
    box('gold', Y * .058, .23, .006, .105)
    for s in (-1, 1):
        box('red', X * (.115 * s) + Y * .044, .009, .029, .108)
        rod('iron', Y * .038 + X * (.115 * s), Y * .038 + X * (.13 * s), .007)
    box('log', Y * .063, .222, .004, .1)
    for s in (-1, 1):
        # Low sides with a brass rail, a bench along each, posts for the roof.
        box('red', v(0, .078, s * .05), .222, .03, .004)
        box('plum', v(0, .083, s * .0525), .2, .012, .002)
        rod('brass', v(-.111, .096, s * .05), v(.111, .096, s * .05), .0026, n=6)
        box('wood', v(0, .0735, s * .035), .206, .004, .022)
        box('jade', v(0, .077, s * .035), .204, .004, .02)
        for i in range(5):
            box('wood', v(-.1 + .05 * i, .069, s * .035), .004, .008, .018)
        for i in (-1, 0, 1):
            rod('brass', v(.107 * i, .062, s * .05), v(.107 * i, .172, s * .05), .0021, n=7)
        star('gold', v(0, .081, s * .0545), .011)
        for i in range(9):
            k.m.bulb(v(-.1 + .025 * i, .1705 - .0045 * sin(pi * (i % 4) / 3), s * .053), .0026, ('light', 'berry', 'gold')[i % 3])
    for i in (-1, 1):
        box('red', v(.111 * i, .074, 0), .004, .022, .1)
    # The roof, a snow cap and a lamp.
    rows = []
    for j in range(9):
        a = -1. + 2 * j / 8
        n = v(0, 1, a * .55).normalized()
        rows.append([(v(x, .186 - .014 * a * a, a * .059), n) for x in (-.119, .119)])
    k.strip('jade', rows, False)
    k.strip('wood', [[(p - Y * .0035, -n) for p, n in row] for row in rows], False)
    ball('snow', Y * .186, .117, .012, .05, 14, 5)
    rod('iron', Y * .17, Y * .184, .001, n=5)
    k.m.bulb(Y * .166, .0062, 'light', .05)
    k.m.special.append([0, .16, 0, .13])


def grounds():
    k.snowfield()
    under_house(k.m)
    # Somebody small came by before you: over the snow, round the lamp, up to the door.
    snow = BVHTree.FromPolygons(k.m.vertices, k.m.faces, all_triangles=True)
    way = [v(.33, 0, .5), v(.2, 0, .47), v(.12, 0, .42), v(.03, 0, .37), v(-.05, 0, .345), v(-.095, 0, .31)]
    step = 0
    for a, b in zip(way, way[1:]):
        d = (b - a).normalized()
        side = Y.cross(d)
        for i in range(int((b - a).length / .0125)):
            step += 1
            c = a + d * (.0125 * i) + side * (.0042 if step % 2 else -.0042)
            for off, r in ((O, .0026), *((d * .0038 + side * (q * .0021), .00115) for q in (-1, 0, 1))):
                hit = snow.ray_cast(c + off + Y, -Y)[0]
                if hit:
                    m0 = hit + Y * .0005
                    k.m.face('slate', [m0 + (X * cos(tau * j / 7) + Z * sin(tau * j / 7)) * r for j in range(7)], Y)
    k.tree(-.585, .29, .69, .175, True)
    pines = [(-.53, -.27, .47, .13), (-.29, -.499, .32, .119), (.49, -.382, .41, .108), (.57, .187, .31, .107), (.122, -.513, .55, .155)]
    for q in pines:
        k.tree(*q)
    for x, z, r in [(-.585, .29, .045), *((a, b, .03) for a, b, _, _ in pines)]:
        solid(v(x, .25, z), r, .3, r)
    for x in (-.24, .054):
        k.lantern(v(x, .152, .481))
        solid(v(x, .24, .481), .03, .2, .03)
    # Where the keeper and the fox stand.
    for x, z in [(-.353, .478), (.269, .437)]:
        ball('snow', v(x, .151, z), .121, .044, .106, 13, 6)
        solid(v(x, .26, z), .075, .24, .075)
    for i in range(5):
        p = v(-.107 + .029 * cos(i), .155, .461 + i * .068)
        ball('ice', p, .072, .008, .031, 10, 4)
    k.fence(v(-.235, .207, -.681), v(.243, .207, -.681), 6)
    solid(v(.004, .19, -.681), .48, .1, .02)
    for s in (-1, 1):
        a, b = v(.418 * s, .207, .557), v(.197 * s, .207, .692)
        k.fence(a, b, 4)
        d = b - a
        solid((a + b) * .5 - Y * .017, .02, .1, d.length, degrees(atan2(d.x, d.z)))
    wreath(v(.505, .432, -.06), .045, Z, X)
    for j in range(3):
        c = v(.348 + .064 * j, .176, .294 + .046 * (j % 2))
        h = .071 if j != 1 else .096
        block(['jade', 'red', 'teal'][j], c, .058, h, .066)
        box('gold', c, .012, h + .006, .069)
        box('gold', c, .061, h + .005, .012)
        k.m.bulb(c + Y * (h * .5 + .009), .013, 'red' if j != 1 else 'jade')


def ground_mesh():
    """The snow underfoot, on a grid: what the feet stand on."""
    base = k.Part('ground only')
    k.parts.remove(base)
    k.m = base
    state = k.rng.getstate()
    k.rng.seed(1935)
    k.snowfield()
    k.rng.setstate(state)
    under_house(base)
    tree = BVHTree.FromPolygons(base.vertices, base.faces, all_triangles=True)
    n, step = 53, 1.9 / 52
    points, index, faces = [], {}, []
    for i in range(n):
        for j in range(n):
            x, z = -.95 + i * step, -.95 + j * step
            r = sqrt(x * x + z * z)
            if r > .99:
                continue
            hit = tree.ray_cast(v(x, 1, z), -Y)[0]
            y = hit.y if hit else .126
            index[i, j] = len(points)
            points.append([round(q, 3) for q in metres(v(x, y, z))])
    for i in range(n - 1):
        for j in range(n - 1):
            c = [index.get(q) for q in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))]
            if None not in c:
                faces += [[c[0], c[1], c[2]], [c[0], c[2], c[3]]]
    return points, faces


if __name__ == '__main__':
    part('Town', .15)
    grounds()
    house()
    tower()
    part('Cottage', .05)
    hearth()
    workshop()
    works()
    part('Key', .02)
    key()
    for name, teeth, r in (('GearWide', 36, .062), ('GearSmall', 18, .03)):
        part(name, .01)
        gear(teeth, r, .007)
    part('Rails', .036)
    k.track()
    part('Engine', .036)
    k.express(True)
    part('Coach', .036)
    coach()
    part('Wheelset', .036)
    k.wheels()
    part('Hand', .036)
    k.hand()
    part('Pendulum', .02)
    rod('brass', O, -Y * .3, .0024, n=8)
    spun('gold', -Y * .3, [(-.004, .024), (.004, .024)], 28, Z, X)
    star('light', -Y * .3 + Z * .005, .013, 8)
    part('Weight', .02)
    spun('gold', O, [(-.03, .004), (-.028, .009), (.028, .009), (.032, .003)], 16)
    points, faces = ground_mesh()
    # The edge of the snow: a ring of walls just inside the glass.
    sides = 40
    for i in range(sides):
        a = tau * i / sides
        solid(radial(a) * .952 + Y * .5, 2 * .97 * sin(pi / sides) + .01, 1., .04, degrees(a))
    data = dict(note='Authoring/winter_glass.py writes this; metres from the centre of the glass.', scale=SCALE,
                solids=solids, points=points, faces=faces,
                door=[round(q, 3) for q in (*metres(v(BACK_X, FLOOR, HZ - HD / 2)), BACK_W * SCALE, BACK_H * SCALE)],
                key=[round(q, 3) for q in metres(T + v(-.03, CHAMBER, .004))],
                chamber=round((CHAMBER - CENTRE) * SCALE, 3), floor=round((FLOOR - CENTRE) * SCALE, 3),
                tower=[round(q, 3) for q in metres(T)], hearth=[round(q, 3) for q in metres(v(HX - HW / 2 + .06, FLOOR, HZ - .01))])
    (ROOT / 'Server/data/winter_glass.json').write_text(json.dumps(data, separators=(',', ':')) + '\n')
    print('SOLIDS', len(solids), 'ground', len(points), len(faces), {q: data[q] for q in ('door', 'key', 'chamber', 'floor', 'tower', 'hearth')})
    def layout(doc):
        for i, p in enumerate(k.parts):
            doc['scenes'][0]['nodes'].append(i)
            doc['nodes'].append(dict(name=p.name, mesh=i))
    k.write(layout, title='Winter glass')
