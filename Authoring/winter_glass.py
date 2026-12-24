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
import winter_glass_art as art
from keepsake import O, X, Y, Z, ball, radial, spun, star, v
from winter_glass_art import beam, box, cushion, flat_box, glassware, icicles, rod, small_globe, tube, turned, window, wreath
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
k.OUT = ROOT / 'Mod/WinterGlass/town.glb'        # packed at the end (Mod/Packed.cs)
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
            flat_box(paint, centre, *size)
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
    for j in range(22):
        y = .1685 + .0175 * j
        p = 'plum' if (j * 7) % 5 == 1 else 'red'
        for z, out, holes in ((z1, 1, front), (z0, -1, back)):
            art.clapboards(p, z, 'x', x0 - .003, x1 + .003, y, y + .0175, out, holes)
        art.clapboards(p, x0, 'z', z0, z1, y, y + .0175, -1)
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
    out = along.cross(Y)
    box('jade', leaf + Y * (DOOR_H / 2), DOOR_W, DOOR_H - .004, .008, along, Y, out)
    for h, t in ((.036, .046), (.146, .078)):        # panels in frames, the upper pair glazed
        for i in (-1, 1):
            q = leaf + Y * h + along * (i * DOOR_W * .22)
            box('leaf', q, DOOR_W * .36, t, .0115, along, Y, out)
            box('linen' if h > .1 else 'jade', q, DOOR_W * .28, t - .012, .0125, along, Y, out)
            if h > .1:          # lace behind small panes
                for d in (-1, 1):
                    box('leaf', q + out * (d * .0064), .0030, t - .010, .0020, along, Y, out)
                    for e in (-1, 1):
                        box('leaf', q + out * (d * .0064) + Y * (e * .0125), DOOR_W * .29, .0030, .0020, along, Y, out)
    for h in (.02, .1, .18):
        for i in (-1, 1):
            box('brass', leaf - along * (DOOR_W * .36) + Y * h + out * (i * .0048), DOOR_W * .24, .006, .002, along, Y, out)
    wreath(leaf + Y * .142 - out * .012, .019, along, -out)
    k.m.bulb(hinge + along * (DOOR_W * .9) + Y * .09 + along.cross(Y) * .009, .005, 'gold')
    # Trodden snow up to the sill: nobody has to climb.
    lo, hi = v(HX, .150, z1 + .1), v(HX, FLOOR, z1 - .012)
    up = (hi - lo).normalized()
    normal = up.cross(X) if up.cross(X).y > 0 else X.cross(up)
    c, length = (lo + hi) * .5 - normal * .01, (hi - lo).length
    box('stone', c, .19, .02, length, X, normal, up, .003)
    for i in range(4):
        t = (i + .5) / 4
        box('stone', lo.lerp(hi, t) + normal * .0006, .184, .004, length / 4 - .004, X, normal, up, .0012)
    for i in (-1, 1):
        for j in range(5):
            cushion(lo.lerp(hi, (j + .5) / 5) + X * (i * .098) + normal * .001, .020, .016 + .004 * (j % 2), length * .15, seed=j + i * 7)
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
        at = HX - HW / 2 + .017
        while at < HX + HW / 2 - .02:        # boards of many lengths
            end = min(at + .10 + .07 * ((j * 37 + int(at * 1000)) % 5) / 4, HX + HW / 2 - .017)
            box('log' if (j * 5 + int(at * 200)) % 3 else 'wood', v((at + end) / 2, FLOOR + .0004, z), end - at - .0007, .0016, .0212, edge=.0003)
            at = end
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
    # (On a sheet of its own first: its roof reached into the parlour, over the ceiling beams.)
    town, k.m = k.m, k.Part('waiting room')
    k.parts.remove(k.m)
    k.m.reach = town.reach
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
    hollow(k.m, v(x0 + .0075, .150, z0 + .0075), v(x1 - .0075, EAVES + .02, z1 - .0075))
    annex, k.m = k.m, town
    first = len(town.vertices)
    town.vertices += annex.vertices
    town.normals += annex.normals
    town.paint += annex.paint
    town.lights += annex.lights
    town.special += annex.special
    town.faces += [tuple(first + i for i in face) for face in annex.faces]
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
    for j in range(10):                 # boards of its own at the foot of the stairs
        wide = (TD - 2 * TWALL) / 10
        for i in range(2):
            cut = T.x + (.03 if j % 2 else -.035)
            a, b = (x0 + TWALL, cut) if i == 0 else (cut, x1 - TWALL)
            box('log' if (j * 3 + i) % 4 else 'wood', v((a + b) / 2, FLOOR + .0004, z0 + TWALL + wide * (j + .5)), b - a - .0007, .0016, wide - .001, edge=.0003)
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
    # Going up, one passes everybody who has wound it before, and small flags from landing to landing.
    for j in range(9):
        side9 = j % 4
        y = FLOOR + .128 + .060 * j
        f = radial(side9 * pi / 2)
        out = (TD if side9 % 2 == 0 else TW) / 2 - TWALL - .0016
        c = T + Y * y + f * out + Y.cross(f) * (.014 if j % 2 else -.012)
        art.portrait(c, .030 if j % 3 else .024, .036 if j % 3 else .030, -f, j)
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


def shelf_train():
    """A train small enough for the people in the small globes; it goes round its hill on the bench by itself."""
    r = .0190
    for i, (a, paint) in enumerate(((0, 'jade'), (-.42, 'red'), (-.80, 'red'), (-1.18, 'gold'))):
        c, along = radial(a) * r, v(cos(a), 0, -sin(a))
        out = radial(a)
        box('iron', c + Y * .0009, .0062, .0008, .0030, along, Y, out)
        if i == 0:
            turned(paint, c + Y * .0030 - along * .0028, [(0, 0), (0, .0014), (.0050, .0014), (.0055, .0009), (.0055, 0)], 10, along, Y)
            box('red', c + Y * .0034 - along * .0022, .0022, .0036, .0030, along, Y, out)
            turned('iron', c + Y * .0040 + along * .0016, [(0, .0004), (.0020, .0006), (.0022, .0009)], 8)
            k.m.bulb(c + Y * .0030 + along * .0030, .0005, 'light')
        else:
            box(paint, c + Y * .0029, .0058, .0032, .0030, along, Y, out)
            box('pane', c + Y * .0033, .0044, .0011, .0032, along, Y, out)
            box('snow', c + Y * .0047, .0060, .0005, .0033, along, Y, out)
        for s in (-1, 1):
            for t in (-1, 1):
                turned('brass', c + along * (s * .0018) + out * (t * .0014) + Y * .0007, [(-.0002, 0), (-.0002, .0007), (.0002, .0007), (.0002, 0)], 8, out, Y)


def workshop():
    z0 = HZ - HD / 2 + WALL
    # The bench under the eastern window of the back wall: a thick worn top, drawers, turned legs.
    b = v(-.055, FLOOR, z0 + .034)
    for i in range(4):
        box('log' if i % 2 else 'wood', b + v(0, .0442, -.0232 + .0155 * i), .19, .0076, .0152)
    box('wood', b + v(0, .0375, .0265), .184, .0052, .004)
    for i in (-1, 1):
        for j in (-1, 1):
            turned('wood', b + v(i * .087, 0, j * .024), [(0, .0042), (.003, .0050), (.007, .0034), (.018, .0046), (.028, .0032), (.032, .0050), (.040, .0050)], 14)
    for i in range(3):
        c = b + v(-.056 + .056 * i, .0325, .0240)
        box('log', c, .050, .0135, .006)
        box('wood', c + Z * .0032, .044, .0090, .0010)
        turned('brass', c + Z * .0036, [(0, .0012), (.0010, .0009), (.0022, .0016), (.0030, .0013), (.0032, 0)], 10, Z, X)
    box('wood', b + Y * .012, .17, .004, .05)
    solid(b + Y * .024, .19, .048, .062)
    top = b + Y * .048
    # Finished: the finest one he has made, on a cloth, turned to the room.
    turned('rose', top + v(-.066, .0002, .002), [(0, .0245), (.0008, .0240), (.0008, 0)], 26, wave=lambda a: 1 + .03 * sin(a * 9))
    small_globe(top + v(-.066, .001, .002), .0195, 4)
    k.m.special.append([*(top + v(-.066, .022, .012)), .06])
    # In work: the foot is turned, the snow is laid, the house waits in tweezers' reach and its glass beside it.
    p = top + v(-.022, 0, .010)
    turned(['iron', 'brass', 'iron'], p, [(0, .0105), (.0016, .0100), (.0030, .0070), (.0036, .0070)], 18)
    turned(['wood', 'log', 'gold', 'gold'], p + Y * .0036, [(0, .0135), (.0022, .0140), (.0050, .0112), (.0066, .0112), (.0070, .0100)], 22)
    cushion(p + Y * .0104, .0098, .0030, .0098)
    for j, (x, z, h) in enumerate(((-.0040, -.0020, .0060), (.0046, -.0026, .0044), (.0050, .0030, .0034))):
        turned(['pine', 'snow'], p + v(x, .0125, z), [(0, h * .42), (h * .5, h * .20), (h, 0)], 9)
    c = p + v(.0215, .0002, .0070)
    box('red', c + Y * .0024, .0060, .0048, .0050, radial(.6), Y, radial(.6 + pi / 2))
    box('snow', c + Y * .0056, .0074, .0016, .0064, radial(.6), Y, radial(.6 + pi / 2))
    glassware.append((p + v(-.0020, .0118, -.0245), .0112))
    turned('cream', p + v(-.0020, .0004, -.0245), [(0, .0060), (.0010, .0062), (.0010, .0046), (.0002, .0040)], 16)
    for s in (-1, 1):
        rod('ice', p + v(.0130, .0008, .0165), p + v(.0265, .0012, .0150 + s * .0012), .0004, .0003, 6)
    # A lamp on a bent arm, right over it.
    lamp = top + v(-.004, 0, -.022)
    turned('brass', lamp, [(0, .0070), (.0012, .0072), (.0024, .0030), (.0034, .0016)], 18)
    tube('brass', [lamp + v(0, .003 + .036 * t, 0) for t in (0, .5, 1)] + [lamp + v(-.0035 * t, .039 + .0045 * sin(t * 2.6), .015 * t) for t in (.33, .66, 1)], .0011, 8)
    head = lamp + v(-.0045, .0365, .0190)
    turned(['jade', 'jade', 'brass', 'brass'], head, [(-.0030, .0118), (.0024, .0082), (.0060, .0036), (.0078, .0030), (.0082, 0)], 22)
    turned('cream', head, [(-.0031, .0112), (.0022, .0076)], 22)
    k.m.bulb(head - Y * .0012, .0036, 'light', .05)
    k.m.special.append([*(head + v(0, -.012, .002)), .085])
    # A glass one looks through, on its stand.
    q = top + v(.0195, 0, -.014)
    turned('brass', q, [(0, .0050), (.0012, .0050), (.0020, .0016)], 14)
    rod('brass', q, q + Y * .0190, .0008, n=7)
    turned('gold', q + v(0, .0245, 0), [(-.0010, .0062), (-.0010, .0072), (.0010, .0072), (.0010, .0062)], 24, v(0, .42, 1).normalized(), X)
    glassware.append((q + v(0, .0245, 0), .0060))
    # The small railway: its hill, its tunnel, a wood and a house. The train is drawn apart, since it goes.
    r = top + v(.062, 0, -.004)
    turned(['wood', 'log', 'snow'], r, [(0, .0260), (.0012, .0262), (.0022, .0252), (.0024, 0)], 34)
    turned('brass', r, [(.0024, .0197), (.0028, .0197), (.0028, .0183), (.0024, .0183)], 40)
    ball('snow', r + v(-.002, .0022, -.001), .0135, .0110, .0120, 20, 9)
    ball('snow', r + v(.0050, .0022, .0036), .0085, .0060, .0080, 16, 8)
    for i in range(9):
        a = 1.1 * i
        s = .0060 + .0050 * ((i * 7) % 5) / 5
        c = r + v(sin(a) * s, .0118 - s * .62, cos(a) * s)
        turned(['pine', 'leaf'], c, [(0, .0018), (.0026, .0010), (.0052, 0)], 7)
    box('red', r + v(-.0040, .0128, .0020), .0038, .0032, .0032)
    box('snow', r + v(-.0040, .0150, .0020), .0048, .0012, .0042)
    k.m.bulb(r + v(-.0040, .0128, .0037), .0006, 'light')
    # Paint in pots with the colour run over the rims; brushes in a mug; a jar of snow and its scoop.
    for i, paint in enumerate(('red', 'gold', 'teal', 'navy', 'moss', 'rose')):
        c = top + v(-.0905 + .0088 * (i % 3), 0, .0205 - .0085 * (i // 3))
        turned(['iron', 'iron', paint, paint], c, [(0, .0032), (.0052, .0034), (.0058, .0036), (.0058, .0030), (.0050, 0)], 14)
        rod(paint, c + v(.0028, .0053, .0018), c + v(.0033, .0022, .0021), .0007, .0004, 6)
    c = top + v(.0385, 0, -.0215)
    turned('teal', c, [(0, .0040), (.0095, .0044), (.0100, .0046), (.0100, .0038), (.003, .0034)], 14)
    for i in range(6):
        d = (Y + radial(i * 1.05) * .28).normalized()
        rod('log', c + Y * .005, c + Y * .005 + d * .0150, .0005, n=6)
        turned(['brass', 'rose' if i % 2 else 'cream'], c + Y * .005 + d * .0150, [(0, .0007), (.0014, .0008), (.0042, 0)], 7, d, d.cross(X).normalized())
    c = top + v(.0325, 0, .0165)
    turned(['ice', 'ice', 'gold', 'gold'], c, [(0, .0062), (.0095, .0062), (.0105, .0056), (.0125, .0058), (.0125, 0)], 18)
    cushion(c + v(.0110, .0003, .0020), .0046, .0024, .0040, seed=4)
    rod('brass', c + v(.0105, .0022, .0020), c + v(.0195, .0062, .0040), .0005, n=6)
    # His drawing under all of it, one corner rolling up, a pencil across.
    s = top + v(.0050, .0003, .0215)
    box('navy', s, .040, .0004, .0170, radial(1.62), Y, radial(1.62 - pi / 2), 0)
    rod('navy', s + v(.0205, .0012, -.0090), s + v(.0200, .0012, .0085), .0015, n=12)
    for a, q, w in ((-.0090, .0055, .0003), (-.0090, .0040, .0002), (.0060, .0048, .0002)):
        turned('ice', s + v(a, .0003, 0), [(0, q), (.0001, q), (.0001, q - w), (0, q - w)], 26)
    rod('gold', s + v(-.0020, .0010, .0060), s + v(.0120, .0010, .0030), .0006, .0004, 6)
    # Tools on their nails, each before its painted shadow.
    w = v(-.055, FLOOR + .0745, z0)
    box('wood', w + Z * .0012, .150, .034, .0024)
    for i in range(9):
        x = -.066 + .0165 * i
        c = w + v(x, .0125, .0030)
        rod('iron', c - Z * .001, c + Z * .0022, .0004, n=6)
        g = c + v(0, -.001, .0012)
        kind = i % 5
        if kind == 0:       # a hammer
            rod('log', g - Y * .0190, g - Y * .001, .0010, .0009, 8)
            box('iron', g - Y * .0010, .0080, .0032, .0030)
        elif kind == 1:     # pliers
            for t in (-1, 1):
                tube('red', [g + v(t * .0006, -.0070, 0), g + v(t * .0024, -.0125, 0), g + v(t * .0020, -.0200, 0)], .0008, 7)
                rod('iron', g + v(t * .0006, -.0070, 0), g + v(t * .0003, -.0005, 0), .0010, .0004, 7)
        elif kind == 2:     # a fine saw
            tube('iron', [g + v(-.0026, -.0190, 0), g + v(-.0034, -.0100, 0), g + v(-.0026, -.0015, 0), g + v(.0026, -.0015, 0), g + v(.0026, -.0190, 0)], .0005, 6)
            rod('log', g + v(.0026, -.0190, 0), g + v(.0026, -.0235, 0), .0012, .0010, 8)
        elif kind == 3:     # a chisel
            turned(['ice', 'brass', 'jade', 'jade'], g - Y * .0220, [(0, .0004), (.0105, .0009), (.0118, .0012), (.0170, .0016), (.0200, .0010)], 9)
        else:               # callipers
            for t in (-1, 1):
                tube('brass', [g + v(0, -.0015, 0), g + v(t * .0042, -.0085, 0), g + v(t * .0036, -.0155, 0), g + v(t * .0006, -.0195, 0)], .0005, 6)
    # Shelves above it: everything he has kept.
    for level in range(3):
        y = FLOOR + .1 + .038 * level
        s = v(-.055, y, z0 + .012)
        box('log', s, .19, .004, .024)
        box('wood', s + v(0, -.0032, .0112), .19, .0022, .0014)
        for i in (-1, 0, 1):
            tube('iron', [s + v(i * .080, -.0020, .0095), s + v(i * .080, -.0040, .0060), s + v(i * .080, -.0120, .0010)], .0009, 6)
        for i in range(9):
            q = s + v(-.084 + .021 * i, .002, .0)
            kind = (i * 5 + level * 3) % 4
            if kind == 0 or (i, level) in ((3, 1), (6, 0)):
                small_globe(q, .0088, (i + level * 2) % 4)
            elif kind == 1:
                paint = ('teal', 'copper', 'red')[i % 3]
                turned([paint, paint, paint, paint, 'gold', 'gold'], q, [(0, .0050), (.0040, .0064), (.0100, .0062), (.0130, .0042), (.0142, .0046), (.0160, .0044), (.0166, 0)], 16)
                box('paper', q + v(0, .0072, .0062), .0060, .0040, .0006)
            else:
                for b2 in range(4):
                    h = .0155 + .0032 * ((i + b2 * 3) % 4) / 2
                    lean = .16 if b2 == 3 and i % 2 else 0
                    up = v(-sin(lean), cos(lean), 0)
                    c = q + v((b2 - 1.5) * .0044 + lean * .004, h / 2, -.002)
                    paint = ('plum', 'jade', 'teal', 'red', 'navy', 'copper')[(i + b2 + level) % 6]
                    box(paint, c, .0038, h, .0135, up.cross(Z), up, Z, .0007)
                    for t in (-.28, .30):
                        box('gold', c + up * (h * t), .0040, .0007, .0137, up.cross(Z), up, Z, 0)
        k.m.special.append([*(s + v(.04 * (level - 1), .02, .03)), .06])
    # The plan of the house, framed; a barometer; and the first ticket this station sold.
    c = v(.072, FLOOR + .135, z0 + .001)
    box('gold', c, .044, .056, .0030)
    box('navy', c + Z * .0008, .039, .051, .0030)
    f = c + Z * .0025
    turned('ice', f + Y * .006, [(0, .0135), (.0001, .0135), (.0001, .0130), (0, .0130)], 34, Z, X)
    box('ice', f - Y * .0095, .020, .0030, .0003, edge=0)
    for a, d in ((v(-.007, .001, 0), v(-.007, .009, 0)), (v(-.007, .009, 0), v(-.001, .014, 0)), (v(-.001, .014, 0), v(.005, .009, 0)), (v(.005, .009, 0), v(.005, .001, 0)), (v(-.007, .001, 0), v(.009, .001, 0)), (v(.007, .001, 0), v(.007, .0165, 0)), (v(-.012, -.017, 0), v(.012, -.017, 0)), (v(-.012, -.020, 0), v(.006, -.020, 0))):
        beam('ice', f + a, f + d, .0005, .0003)
    c = v(.112, FLOOR + .150, z0 + .001)
    turned(['wood', 'gold', 'gold', 'cream'], c, [(0, .0130), (.0030, .0125), (.0042, .0112), (.0036, .0100), (.0036, 0)], 28, Z, X)
    beam('iron', c + v(-.0030, -.0030, .0042), c + v(.0056, .0056, .0042), .0008, .0003)
    box('gold', v(.112, FLOOR + .118, z0 + .001), .020, .013, .0020)
    box('paper', v(.112, FLOOR + .118, z0 + .0018), .0165, .0095, .0020)
    for x, y, w, h, n in ((-.305, .150, .040, .032, 10), (-.340, .205, .030, .036, 11), (-.262, .202, .034, .028, 12)):
        art.portrait(v(x, FLOOR + y, z0 + .0014), w, h, Z, n)
    for z, y, w, h, n in ((HZ - .150, .165, .040, .048, 13), (HZ + .135, .175, .036, .044, 14)):
        art.portrait(v(HX - HW / 2 + WALL + .0014, FLOOR + y, z), w, h, X, n)
    # A stool, a rug, an armchair by the fire, a table with tea.
    q = v(-.07, FLOOR, z0 + .092)
    turned(['wood', 'wood', 'wood', 'brass', 'brass'], q, [(0, .0125), (.0016, .0130), (.0040, .0050), (.0060, .0030), (.0190, .0026), (.0215, .0090)], 20)
    turned(['gold', 'red', 'red', 'red'], q, [(.0215, .0138), (.0230, .0146), (.0262, .0150), (.0286, .0128), (.0292, 0)], 24)
    for i in range(5):
        ball('gold', q + radial(tau * i / 5) * .0078 + Y * .0288, .0011, .0006, .0011, 8, 5)
    solid(q + Y * .014, .024, .028, .024)
    rug = v(-.235, FLOOR + .0015, HZ - .01)
    for r, p in ((.074, 'red'), (.066, 'cream'), (.061, 'plum'), (.036, 'gold'), (.032, 'jade')):
        spun(p, rug, [(0, r), (.0004 + .0003 * (.08 - r) / .01, r - .001)], 56)
    for j in range(16):         # woven stars between the rings, a fringe outside
        a = radial(tau * j / 16) * .0485 + Y * .0012
        for t in range(4):
            d = radial(tau * j / 16 + pi / 4 * t)
            box('gold' if j % 2 else 'cream', rug + a, .0085, .0003, .0016, d, Y, d.cross(Y), 0)
    for j in range(90):
        a = radial(tau * j / 90)
        box('cream', rug + a * .0762 - Y * .0008, .0011, .0006, .0050, a.cross(Y), Y, a, 0)
    c = v(-.262, FLOOR, HZ + .088)
    f = (v(-.34, 0, HZ - .01) - v(c.x, 0, c.z)).normalized()
    u = Y.cross(f)
    # Deep, buttoned, with wings; somebody's blanket over one arm.
    def pad(paint, at, w, h, d, n=3.2):
        rows = []
        for j in range(11):
            t = pi * j / 10 - pi / 2
            e = lambda q: (1 if q >= 0 else -1) * abs(q) ** (2 / n)
            rows.append([(at + u * (w * e(cos(t)) * e(sin(tau * i / 24))) + f * (d * e(cos(t)) * e(cos(tau * i / 24))) + Y * (h * e(sin(t))),
                          (u * (cos(t) * sin(tau * i / 24) / w) + f * (cos(t) * cos(tau * i / 24) / d) + Y * (sin(t) / h)).normalized()) for i in range(24)])
        rows = [[(p + Y * 1e-7 * i, n2) for i, (p, n2) in enumerate(row)] for row in rows[1:-1]]
        k.strip(paint, rows)
        k.m.face(paint, [p for p, _ in rows[-1]], Y)
    pad('plum', c + Y * .0150, .0235, .0085, .0225)
    pad('red', c + Y * .0245 + f * .0020, .0170, .0048, .0185)
    pad('plum', c + Y * .0430 - f * .0190, .0225, .0260, .0062)
    for i in (-1, 1):
        pad('plum', c + Y * .0290 + u * (i * .0215), .0050, .0105, .0215)
        pad('plum', c + Y * .0540 + u * (i * .0205) - f * .0110, .0038, .0130, .0100)
        for j in (-1, 1):
            turned('wood', c + u * (i * .018) + f * (j * .017), [(0, .0018), (.0070, .0030)], 9)
    for i in range(3):
        for j in range(2):
            ball('gold', c + u * ((i - 1) * .0105 + (j % 2) * .004) + Y * (.043 + .012 * j) - f * .0126, .0010, .0010, .0010, 7, 5)
    rows = []
    for j in range(9):
        t = j / 8
        a = -1.9 + 3.8 * t
        rows.append([(c + u * (.0215 + .0064 * sin(a)) + Y * (.0296 + .0116 * cos(a) - (.012 * max(0, abs(a) - 1.2))) + f * (-.004 + .0030 * i + .0006 * sin(a * 5)), (u * sin(a) + Y * cos(a)).normalized()) for i in range(6)])
    for j in range(8):
        k.strip('teal' if j % 2 else 'cream', rows[j:j + 2], False)
    solid(c + Y * .024, .052, .048, .048, degrees(atan2(f.x, f.z)))
    t = v(-.2, FLOOR, HZ + .098)
    turned(['log', 'log', 'log', 'log', 'log', 'log'], t, [(0, .0125), (.0018, .0120), (.0040, .0040), (.0140, .0032), (.0250, .0040), (.0280, .0195), (.0308, .0200)], 26)
    turned('cream', t, [(.0308, .0200), (.0311, .0185), (.0311, 0)], 26, wave=lambda a: 1 + .012 * sin(a * 13))
    turned(['cream', 'cream', 'cream', 'cream', 'gold', 'cream', 'cream'], t, [(.0312, .0046), (.0340, .0070), (.0372, .0072), (.0396, .0050), (.0402, .0052), (.0416, .0018), (.0428, .0014), (.0434, 0)], 20)
    tube('cream', [t + v(.0062 + .0052 * q, .0345 + .0052 * q * q, .0012 * q) for q in (0, .35, .7, 1)], .0012, 8, .7)
    tube('cream', [t + v(-.0066 - .0044 * sin(q), .0360 - .0032 * cos(q), 0) for q in (0, .6, 1.2, 1.9, 2.5, 3.1)], .0007, 7)
    for i in (-1, 1):
        q = t + v(i * .0112, .0312, .0070)
        turned('cream', q, [(0, .0036), (.0006, .0044), (.0008, .0020), (.0014, .0018), (.0046, .0034), (.0046, .0029), (.0036, 0)], 16)
        turned('copper', q, [(.0037, .0029), (.0038, 0)], 14)
    for i in range(3):
        ball('log', t + v(.0010 + .0036 * i, .0320, -.0110 + .0016 * (i % 2)), .0019, .0008, .0019, 9, 5)
    solid(t + Y * .016, .034, .032, .034)
    # Hooks by the door: a coat, a scarf, a cap. A tall clock in the corner.
    h = v(HX + .1, FLOOR + .075, HZ + HD / 2 - WALL - .004)
    box('log', h, .05, .006, .006)
    for i in range(3):
        rod('brass', h + v(-.017 + .017 * i, 0, -.003), h + v(-.017 + .017 * i, .0018, -.008), .0008, n=7)
    turned('jade', h + v(-.0165, -.044, -.0085), [(0, .0112), (.018, .0088), (.034, .0080), (.041, .0036)], 20, wave=lambda a: 1 + .10 * sin(a * 7))
    for i in (-1, 1):
        tube('jade', [h + v(-.0165 + i * .0075, -.008, -.0085), h + v(-.0165 + i * .0108, -.020, -.0085), h + v(-.0165 + i * .0104, -.033, -.0095)], .0032, 9)
    for i in range(4):
        ball('gold', h + v(-.0165, -.012 - .008 * i, -.0168), .0010, .0010, .0007, 7, 5)
    for i in range(2):
        tube('red' if i else 'cream', [h + v(.0004 + .0052 * i, .001, -.0075), h + v(.0002 + .0050 * i, -.018, -.0080), h + v(-.0002 + .0056 * i, -.037 - .004 * i, -.0076)], .0027, 8)
    ball('red', h + v(.0180, -.0022, -.0090), .0070, .0058, .0060, 14, 8)
    ball('snow', h + v(.0180, -.0098, -.0095), .0021, .0021, .0021, 9, 6)
    g = v(HX - .16, FLOOR, HZ + HD / 2 - WALL - .016)
    box('wood', g + Y * .009, .036, .018, .024)
    box('wood', g + Y * .055, .028, .076, .019)
    box('wood', g + Y * .106, .036, .030, .024)
    box('log', g + Y * .122, .040, .004, .028)
    for i in (-1, 1):
        turned('gold', g + v(i * .0165, .124, -.010), [(0, .0014), (.0030, .0022), (.0050, .0006)], 9)
        turned('log', g + v(i * .0150, .090, -.0105), [(-.071, .0018), (.0, .0018)], 9)
    turned('gold', g + v(0, .107, -.0122), [(0, .0132), (.0012, .0132), (.0012, .0116)], 30, -Z, X)
    turned('cream', g + v(0, .107, -.0126), [(0, .0118), (.0002, .0118), (.0002, 0)], 30, -Z, X)
    for i in range(12):
        a = tau * i / 12
        d = v(sin(a), cos(a), 0)
        beam('iron', g + v(0, .107, -.0130) + d * .0092, g + v(0, .107, -.0130) + d * .0110, .0008, .0002)
    beam('iron', g + v(0, .107, -.0134), g + v(0, .1155, -.0134), .0009, .0004)
    beam('iron', g + v(0, .107, -.0134), g + v(.0056, .1035, -.0134), .0011, .0004)
    box('slate', g + v(0, .052, -.0097), .018, .062, .001, edge=0)
    rod('gold', g + v(0, .080, -.0106), g + v(0, .040, -.0106), .0005, n=6)
    turned('gold', g + v(0, .037, -.0100), [(0, .0060), (.0012, .0060), (.0020, 0)], 20, -Z, X)
    solid(g + Y * .06, .036, .12, .024)
    # Lamps from the beams.
    for x, z in ((-.24, HZ + .02), (-.03, HZ - .09), (-.1, HZ + .13)):
        rod('iron', v(x, CEILING - .01, z), v(x, FLOOR + .15, z), .001, n=7)
        turned(['copper', 'copper', 'brass', 'brass'], v(x, FLOOR + .128, z), [(.0140, .0205), (.0200, .0135), (.0245, .0050), (.0275, .0036), (.0285, 0)], 26)
        turned('cream', v(x, FLOOR + .128, z), [(.0138, .0196), (.0195, .0128)], 26)
        turned('gold', v(x, FLOOR + .128, z), [(.0132, .0200), (.0138, .0211), (.0146, .0204)], 26)
        k.m.bulb(v(x, FLOOR + .138, z), .0068, 'light', .08)
        k.m.special.append([x, FLOOR + .12, z, .2])
    # Garlands along two beams.
    for j in (1, 3):
        z = HZ - HD / 2 + .05 + j * .086
        last = None
        for i in range(57):
            t = i / 56
            p = v(HX - HW / 2 + .02 + t * .37, CEILING - .022 - .03 * abs(sin(t * pi * 3)), z)
            if last is not None:
                rod('pine', last, p, .0012, n=5)
                for g2 in range(4):
                    d = ((p - last).normalized() * .8 + v(0, sin(g2 * 1.6 + i), cos(g2 * 1.6 + i))).normalized()
                    turned('pine' if (i + g2) % 3 else 'leaf', last, [(0, .0009), (.0048, .0008), (.0074, 0)], 5, d, d.cross(X + Y * .2).normalized())
            if i % 6 == 2:
                k.m.bulb(p - Y * .005, .0030, ('light', 'berry', 'gold')[i // 6 % 3])
            last = p
    # Crates packed with straw, the globes in them ready for their people.
    for i, (x, z) in enumerate(((.105, HZ + .185), (.075, HZ + .19), (.1, HZ + .155))):
        solid(v(x, FLOOR + .014, z), .027, .028, .027)
        c = v(x, FLOOR, z)
        for j in range(3):
            for f2, u2 in ((X, Z), (-X, Z), (Z, X), (-Z, X)):
                box(('log', 'wood', 'log')[(i + j) % 3], c + Y * (.0052 + .0090 * j) + f2 * .0125, .0265, .0078, .0016, u2, Y, f2)
        for s2 in (-1, 1):
            for t2 in (-1, 1):
                box('wood', c + v(s2 * .0130, .0140, t2 * .0130), .0034, .0290, .0034)
        flat_box('log', c + Y * .010, .023, .018, .023)
        for j in range(26):
            a = j * 2.4
            d = v(sin(a * 1.7), .35 * sin(j), cos(a * 1.3)).normalized()
            q = c + v(.0095 * sin(a) * ((j % 5) / 5 + .2), .0235, .0095 * cos(a) * ((j % 5) / 5 + .2))
            beam('gold' if j % 3 else 'cream', q - d * .0042, q + d * .0042, .0006, .0005, Y if abs(d.y) < .9 else X)
        small_globe(c + Y * .0240, .0092, (i * 2 + 1) % 4)
    # Under the bench somebody has made a bed of a matchbox, and is asleep in it.
    c = b + v(.040, .0140, .0120)
    for s2, w2, d2, x2, z2 in ((0, .0150, .0008, 0, .0044), (0, .0150, .0008, 0, -.0044), (0, .0008, .0088, .0075, 0), (0, .0008, .0088, -.0075, 0)):
        box('navy', c + v(x2, .0018, z2), w2, .0036, d2, edge=.0001)
    box('paper', c + Y * .0008, .0146, .0014, .0084, edge=.0001)
    ball('cream', c + v(-.0052, .0026, 0), .0021, .0012, .0032, 10, 6)
    ball('rose', c + v(.0022, .0026, 0), .0050, .0022, .0038, 14, 8)
    ball('stone', c + v(-.0040, .0040, .0004), .0018, .0016, .0016, 12, 8)
    ball('stone', c + v(-.0056, .0037, .0008), .0011, .0008, .0008, 9, 6)
    ball('rose', c + v(-.0066, .0037, .0009), .0003, .0003, .0003, 6, 4)
    for i in (-1, 1):
        ball('stone', c + v(-.0032, .0054, .0004 + i * .0013), .0004, .0010, .0010, 9, 6)
    tube('rose', [c + v(.0060, .0020, .0036), c + v(.0084, .0030, .0060), c + v(.0072, -.0006, .0080), c + v(.0096, -.0012, .0092)], .0003, 6, .5)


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


def hollow(part, lo, hi):
    """Cuts a box out of what the part has so far: of each triangle only what lies outside it stays."""
    kept = []
    def between(i, j, t):
        part.vertices.append(part.vertices[i].lerp(part.vertices[j], t))
        n = part.normals[i].lerp(part.normals[j], t)
        part.normals.append(n.normalized() if n.length > 1e-6 else part.normals[i])
        part.paint.append(part.paint[i])
        return len(part.vertices) - 1
    def split(poly, axis, at, sign):
        """(beyond the plane, before it)"""
        out, rest = [], []
        for i, a in enumerate(poly):
            b = poly[(i + 1) % len(poly)]
            da, db = sign * (part.vertices[a][axis] - at), sign * (part.vertices[b][axis] - at)
            if da >= 0:
                out.append(a)
            if da <= 0:
                rest.append(a)
            if da * db < 0:
                c = between(a, b, da / (da - db))
                out.append(c)
                rest.append(c)
        return out, rest
    def size(poly):
        o = part.vertices[poly[0]] if poly else None
        return sum((part.vertices[a] - o).cross(part.vertices[b] - o).length for a, b in zip(poly[1:], poly[2:]))
    for face in part.faces:
        q = [part.vertices[i] for i in face]
        if any(max(p[j] for p in q) <= lo[j] or min(p[j] for p in q) >= hi[j] for j in range(3)):
            kept.append(face)
            continue
        poly, pieces = list(face), []
        for j in range(3):
            for at, sign in ((lo[j], -1), (hi[j], 1)):
                if len(poly) > 2:
                    out, poly = split(poly, j, at, sign)
                    if size(out) > 1e-9:
                        pieces.append(out)
        if size(poly) <= 1e-9:          # it only touches the box
            kept.append(face)
            continue
        for out in pieces:
            kept += [(out[0], out[i], out[i + 1]) for i in range(1, len(out) - 1)]
    part.faces = kept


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


footprints = []     # drawn with the cottage's things: they are no roof for the snow under them


def smooth_snow():
    """The snow one sees lies on the snow one stands on (ground_mesh), only finer."""
    base = k.Part('coarse snow')
    k.parts.remove(base)
    town, k.m = k.m, base
    state = k.rng.getstate()
    k.rng.seed(1935)
    k.snowfield()
    under_house(base)
    k.rng.setstate(state)
    tree = BVHTree.FromPolygons(base.vertices, base.faces, all_triangles=True)
    k.m = town
    def height(x, z):
        hit = tree.ray_cast(v(x, 1, z), -Y)[0]
        return hit.y if hit else .126
    art.snowfield(base, height)


def grounds():
    smooth_snow()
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
                rim = [snow.ray_cast(c + off + (X * cos(tau * j / 9) + Z * sin(tau * j / 9)) * r + Y, -Y)[0] for j in range(9)]
                if None not in rim:
                    footprints.append([q + Y * .0007 for q in rim])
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
        ball('snow', v(x, .151, z), .121, .044, .106, 40, 16)
        solid(v(x, .26, z), .075, .24, .075)
    for i in range(5):
        art.flagstone(v(-.107 + .029 * cos(i), .1565, .461 + i * .068), .058, .027, i + 3)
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
        cushion(c + v(-.008, h * .5 + .001, -.012), .022, .007, .020, seed=j)
        box('gold', c, .012, h + .006, .069)
        box('gold', c, .061, h + .005, .012)
        paint = 'red' if j != 1 else 'jade'
        for i in range(6):      # a bow of ribbon
            d = v(cos(tau * i / 6), 0, sin(tau * i / 6))
            tube(paint, [c + Y * (h * .5 + .004) + d * (.017 * sin(pi * t)) + Y * (.014 * t * (1 - .35 * t)) for t in [q / 6 for q in range(7)]], .0034, 7, .8)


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
    for i in (-1, 1):       # the tower's corner posts, seen from without only
        for j in (-1, 1):
            box('log', T + v(i * .107, .57, j * .115), .035, .887, .037)     # down into the snow, and to the parlour's floor
    # The house's ceiling, beams, floor and both roofs ran on through the open shaft: whoever climbed the stairs
    # went through them. The cut lies inside the thickness of the tower's walls.
    hollow(k.m, v(T.x - TW / 2 + .0065, .150, T.z - TD / 2 + .0065), v(T.x + TW / 2 - .0065, LOFT - .001, T.z + TD / 2 - .0065))
    tower()
    part('Cottage', .05)
    for rim in footprints:
        k.m.face('slate', rim, Y)
    hearth()
    workshop()
    works()
    # Every glass over something small, drawn as glass.
    part('Glassware', .001)
    for c, radius in glassware:
        ball('ice', c, radius, radius, radius, 20, 13)
    part('ShelfTrain', .004)
    shelf_train()
    for name in ('KeeperCoat', 'KeeperHead', 'KeeperEyes', 'KeeperArm'):
        part(name, .16)
        art.keeper()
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
    import gzip
    whole = k.OUT.read_bytes()
    k.OUT.with_suffix('.glb.gz').write_bytes(gzip.compress(whole, 9, mtime=0))
    k.OUT.unlink()
