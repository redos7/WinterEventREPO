"""Rails, cart, tippler and shelf (run inside room.py by dig.py). Places and pivots: parts.md in the notes of this work."""
TIP = (2.70, 1.12, -2.42)


def track():
    """The middle of the rails from the buffer to the hopper: points of the map with the way they look, close together on the bends."""
    pts = [(-6.85 - .62, 5.30)]; pts.append((3.45, 5.30))
    pts += [(3.45 + 1.15 * math.sin(a), 4.15 + 1.15 * math.cos(a)) for a in [math.radians(9) * i for i in range(1, 11)]]
    pts.append((4.60, 3.60)); R0, turn = 2.375, math.radians(53.13)
    for i in range(1, 9): a = turn * i / 8; pts.append((4.60 - R0 * (1 - math.cos(a)), 3.60 - R0 * math.sin(a)))
    (x0, z0) = pts[-1]
    for i in range(1, 9): a = turn * (1 - i / 8); pts.append((2.70 + R0 * (1 - math.cos(a)), -.20 + R0 * math.sin(a)))
    assert abs(pts[-1][0] - 2.70) < .01 and abs(pts[-1][1] + .20) < .01; pts.append((2.70, -2.44)); return pts
def swept(name, line, side, wide, lo, hi, mat):
    """A bar along the track, `side` metres to its left."""
    bm = bmesh.new(); rows = []
    for i, p in enumerate(line):
        a = Vector(line[max(0, i - 1)]); b = Vector(line[min(len(line) - 1, i + 1)]); m = Vector(p); u = (m - a).normalized() if i else Vector((0, 0)); v = (b - m).normalized() if i < len(line) - 1 else Vector((0, 0))
        d = (u + v).normalized(); n = Vector((-d.y, d.x)); k = 1 / max(.8, n.dot(Vector((-u.y, u.x)) if i else n))
        rows.append([bm.verts.new(P((m.x + n.x * o * k, y, m.y + n.y * o * k))) for o, y in ((side - wide / 2, lo), (side + wide / 2, lo), (side + wide * .32, hi), (side - wide * .32, hi))])
    for a, b in zip(rows, rows[1:]):
        for j in range(4): bm.faces.new((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1]); return finish(bm, name, mat, True, .5)
def rails():
    line = track()
    for s in (-.26, .26): swept('RailBar', line, s, .062, .028, .07, 'rust')
    q = random.Random(31); at, step = .12, .50; d = 0.
    for a, b in zip(line, line[1:]):
        a, b = Vector(a), Vector(b); l = (b - a).length
        while at < d + l:
            m = a.lerp(b, (at - d) / l); w = (b - a) / l; yaw = math.atan2(w.y, w.x) + q.uniform(-.05, .05); half = .43 + q.uniform(-.04, .05)
            if m.y > -2.36: block('Tie', (m.x - .062, -.02, m.y - half), (m.x + .062, .031 + q.uniform(-.004, .003), m.y + half), 'timber' if q.random() < .7 else 'pale', turn=Matrix.Rotation(yaw, 3, 'Z'), rough=.006)
            at += step
        d += l
    x = -6.85 - .60                                                                                      # the buffer: two posts, a beam, two old mittens of sacking
    for s in (-.26, .26):
        block('Buffer', (x - .20, 0, 5.30 + s - .055), (x - .09, .52, 5.30 + s + .055), 'timber', rough=.008); block('Buffer', (x - .34, .02, 5.30 + s - .04), (x - .15, .10, 5.30 + s + .04), 'timber', turn=Matrix.Rotation(math.radians(-38), 3, 'Y'), rough=.004)
        rod('Buffer', (x - .09, .40, 5.30 + s), (x - .02, .40, 5.30 + s), .062, 'sack', 12, .052); rod('Buffer', (x - .085, .40, 5.30 + s), (x - .072, .40, 5.30 + s), .068, 'rust', 12)
    block('Buffer', (x - .19, .32, 5.30 - .42), (x - .08, .48, 5.30 + .42), 'timber', rough=.008)


def board(name, a, b, wide, thick, mat, up=(0, 1, 0)):
    """A plank from a to b (cart metres), its broad side square to `up` x its length."""
    a, b, up = P(a), P(b), P(up).normalized(); d = (b - a); l = d.length; d /= l; side = d.cross(up).normalized(); up = side.cross(d); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.)
    m = Matrix((d * l, up * wide, side * thick)).transposed().to_4x4(); m.translation = (a + b) / 2
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts); bmesh.ops.bevel(bm, geom=bm.edges, offset=min(.006, thick * .25), segments=1, affect='EDGES'); return finish(bm, name, along(mat, d), True)
def frame():
    for s in (-1, 1):
        block('Frame', (-.50, .195, s * .19 - .04), (.50, .285, s * .19 + .04), 'timber', rough=.004)
        for a in (-.30, .30): block('Frame', (a - .055, .150, s * .19 - .048), (a + .055, .205, s * .19 + .048), 'iron', .006); rod('Frame', (a, .20, s * .34), (a, .20, s * .365), .026, 'brass', 8, .018)
    for a in (-.30, .30): rod('Frame', (a, .20, -.345), (a, .20, .345), .020, 'iron', 8)
    for a in (-.44, 0, .44): block('Frame', (a - .045, .215, -.23), (a + .045, .292, .23), 'timber', rough=.004)
    for s in (-1, 1):
        block('Frame', (s * .50 - .025, .180, -.26), (s * .50 + .025, .292, .26), 'timber', rough=.004)
        for z in (-.16, .16): rod('Frame', (s * .515, .235, z), (s * .525, .235, z), .038, 'rust', 10)


def tub():
    (L0, W0, y0), (L1, W1, y1) = (.475, .285, .305), (.560, .355, .795); lean = lambda t, s, w: (L0 + (L1 - L0) * t, W0 + (W1 - W0) * t, y0 + (y1 - y0) * t); q = random.Random(5)
    for i in range(3):                                                                                   # three planks a side, none like the next
        a, b = i / 3 + .012, (i + 1) / 3 - .012; (l, w, y), (l2, w2, y2) = lean(a, 0, 0), lean(b, 0, 0); mat = 'pale' if i == 1 else 'timber'
        for s in (-1, 1):
            up = (0, y2 - y, s * (w2 - w)); m = ((l + l2) / 2, (y + y2) / 2 + q.uniform(-.003, .003), (w + w2) / 2)
            board('Tub', (-m[0] - .012, m[1], s * m[2]), (m[0] + .012, m[1], s * m[2]), y2 - y, .030, mat, up); up = (s * (l2 - l), y2 - y, 0)
            board('Tub', (s * m[0], m[1], -m[2] + .012), (s * m[0], m[1], m[2] - .012), y2 - y, .030, mat, up)
    for i in range(4): z = -.225 + i * .15; board('Tub', (-.47, .314, z), (.47, .314, z), .143, .024, 'timber', (0, 0, 1))
    def strap(t, s, along_, x):
        for (a, b) in ((0., 1.),):
            (l, w, y), (l2, w2, y2) = lean(a, 0, 0), lean(b, 0, 0)
            if along_: board('Tub', (x * l / L1, y, s * (w + .019)), (x, y2, s * (w2 + .019)), .055, .008, 'rust', (1, 0, 0))
            else: board('Tub', (s * (l + .019), y, x * w / W1), (s * (l2 + .019), y2, x), .055, .008, 'rust', (0, 0, 1))
    for s in (-1, 1):
        for x in (-.26, .26): strap(1, s, True, x)
        for e in (-1, 1):                                                                               # corners in iron
            (l, w, y), (l2, w2, y2) = lean(0, 0, 0), lean(1, 0, 0)
            board('Tub', (e * (l - .022), y, s * (w + .020)), (e * (l2 - .022), y2, s * (w2 + .020)), .075, .009, 'rust', (1, 0, 0)); board('Tub', (e * (l + .020), y, s * (w - .022)), (e * (l2 + .020), y2, s * (w2 - .022)), .075, .009, 'rust', (0, 0, 1))
    for s in (-1, 1): board('Tub', (-.575, .797, s * .358), (.575, .797, s * .358), .046, .012, 'iron', (0, 0, 1)); board('Tub', (s * .558, .797, -.370), (s * .558, .797, .370), .034, .012, 'iron', (1, 0, 0))
    for s in (-1, 1):
        for x in (-.36, .36): rod('Tub', (x, .715, s * .335), (x, .715, s * .452), .021, 'steel', 10); rod('Tub', (x, .715, s * .362), (x, .715, s * .374), .042, 'rust', 10)
        for e in (-.1, .1): rod('Tub', (s * .535, .660, e), (s * .576, .655, e), .013, 'iron', 6)
        rod('Tub', (s * .571, .655, -.115), (s * .571, .655, .115), .011, 'steel', 8)
        for x in (-.26, .26):                                                                          # rivets big enough to be seen
            for y in (.39, .55, .70): t = (y - y0) / (y1 - y0); l, w, _ = lean(t, 0, 0); rod('Tub', (x * l / L1, y, s * (w + .020)), (x * l / L1, y, s * (w + .031)), .011, 'iron', 6, .006)
    # Chalked on both long sides by somebody with one crown left: a crown and a seven.
    crown = [(-.105, .02), (-.120, .125), (-.070, .075), (-.045, .145), (-.012, .078), (.030, .135), (.030, .02), (-.105, .02)]; seven = [(.075, .135), (.155, .135), (.105, .005)]
    for s in (-1, 1):
        for line in (crown, seven, [(.085, .065), (.145, .070)]):
            for (a, b), (c, d) in zip(line, line[1:]):
                t0, t1 = (.47 + b - y0) / (y1 - y0), (.47 + d - y0) / (y1 - y0); board('Chalk', (-s * a, .47 + b, s * (lean(t0, 0, 0)[1] + .0165)), (-s * c, .47 + d, s * (lean(t1, 0, 0)[1] + .0165)), .013, .003, 'white', (0, .3, s))
def wheel():
    rod('Wheel', (0, 0, -.014), (0, 0, .014), .112, 'iron', 18); rod('Wheel', (0, 0, -.022), (0, 0, .022), .034, 'rust', 10); rod('Wheel', (0, 0, -.030), (0, 0, .030), .015, 'steel', 8)
    ring('Wheel', (0, 0, 0), .115, .015, 'steel', (0, 0, 1), 36)
    for i in range(5): a = math.tau * i / 5; block('Wheel', (math.cos(a) * .070 - .036, math.sin(a) * .070 - .011, -.021), (math.cos(a) * .070 + .036, math.sin(a) * .070 + .011, .021), 'rust', .003, turn=Matrix.Rotation(-a, 3, 'Y'))


def stand():
    x, y, z = TIP
    for s in (-1, 1):
        a = x + s * .545; block('Stand', (a - .055, 0, z - .055), (a + .055, y + .16, z + .055), 'timber', rough=.006); block('Stand', (a - .065, y - .07, z - .064), (a + .065, y + .07, z + .064), 'rust', .006)
        board('Stand', (a, .78, z + .02), (a, .03, z + .56), .085, .075, 'timber', (1, 0, 0)); block('Stand', (a - .075, 0, z - .075), (a + .075, .05, z + .62), 'timber', rough=.006)
        rod('Stand', (a + s * .060, y, z), (a + s * .085, y, z), .045, 'brass', 12, .030)
        for i in range(3): rod('Stand', (a - .068, .30 + .16 * i, z - .02), (a + .068, .30 + .16 * i, z - .02), .010, 'iron', 6)
    block('Stand', (x - .60, .045, z - .045), (x + .60, .125, z + .045), 'timber', rough=.006)                    # where the wheels stop
    for s in (-1, 1): block('Stand', (x + s * .26 - .045, .07, z - .010), (x + s * .26 + .045, .19, z + .085), 'rust', .006)
    # The iron tongue between the tub's lip and the hopper's edge: inside the circle the lip draws round the axle.
    bm = bmesh.new(); n = 6; rows = []
    for k in range(n + 1): t = k / n; zz, yy = z + .245 - t * .375, y + .085 - t * .125 - .03 * math.sin(t * math.pi); rows.append([bm.verts.new(P((x + e * (.40 - .03 * t), yy + (.05 if abs(e) == 1 else 0), zz))) for e in (-1, -.93, -.4, .4, .93, 1)])
    for a, b in zip(rows, rows[1:]):
        for j in range(5): bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    tongue = finish(bm, 'Stand', 'iron', True, .7); mod = tongue.modifiers.new('Thick', 'SOLIDIFY'); mod.thickness = .012; mod.offset = 0
def arms():
    """About the axle, resting: two beams back along the tub, under its pegs; two iron baubles in front to help the lift."""
    rod('Arms', (-.475, 0, 0), (.475, 0, 0), .024, 'steel', 12)
    for s in (-1, 1):
        a = s * .432; board('Arms', (a, -.03, -.02), (a, -.455, .16), .060, .030, 'rust', (0, .4, 1)); board('Arms', (a, -.450, .115), (a, -.450, .975), .052, .030, 'rust')
        rod('Arms', (a - .022, 0, 0), (a + .022, 0, 0), .052, 'iron', 12); rod('Arms', (a - .018, -.45, .15), (a + .018, -.45, .15), .038, 'iron', 10)
        board('Arms', (a, -.42, .945), (a, -.375, .985), .05, .030, 'rust', (0, 0, 1)); board('Arms', (a, -.10, .06), (a, -.43, .60), .034, .022, 'iron', (0, 1, .6))
        o = s * .645; rod('Arms', (s * .47, 0, 0), (o + s * .02, 0, 0), .022, 'steel', 10); board('Arms', (o, 0, 0), (o, .180, -.312), .040, .024, 'rust', (0, 1, .6))
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=.082, matrix=Matrix.Translation(P((o, .185, -.32)))); finish(bm, 'Arms', 'iron', True); ring('Arms', (o, .185, -.32), .082, .010, 'brass', (0, .5, -.87), 24)



# ---- the hoist: takes the place of stand and arms, lifts the tub to the eyes and tips it there
LIFT = (2.70, .80, -2.48); WHEEL = (2.70, 3.19, -2.598); UP = .66; CHAIN = .54                 # the tub's front top edge; the shaft; uprights and chains to either side
def flat_x(name, x0, x1, outline, mat): return skin(name, [[(x, y, z) for y, z in outline] for x in (x0, x1)], mat, True, True)
def tower():
    x, z = LIFT[0], -2.58
    for s in (-1, 1):
        a = x + s * UP; block('Tower', (a - .055, 0, z - .05), (a + .055, 2.95, z + .05), 'timber', rough=.007); block('Tower', (a - .013, .30, z + .040), (a + .013, 2.93, z + .063), 'steel', .003)
        block('Tower', (a - .048, .34, -2.503), (a + .048, 1.045, -2.4965), 'ink', 0)                                    # the dark slot in the hopper's front that the rollers run in
        for y in (1.16, 2.38, 2.86): block('Tower', (a - .064, y - .035, z - .058), (a + .064, y + .035, z + .045), 'rust', .005); [rod('Tower', (a + e * .042, y, z + .045), (a + e * .042, y, z + .056), .010, 'iron', 6) for e in (-1, 1)]
        board('Tower', (a + s * .02, 2.30, z - .05), (a + s * .02, 1.03, z - .97), .085, .065, 'timber', (1, 0, 0)); block('Tower', (a - .045, 1.045, z - 1.03), (a + .085 if s > 0 else a + .045, 1.085, z - .86), 'rust', .005) if s > 0 else block('Tower', (a - .085, 1.045, z - 1.03), (a + .045, 1.085, z - .86), 'rust', .005)
        board('Tower', (a - s * .02, 2.52, z), (a - s * .40, 2.955, z), .075, .06, 'timber', (0, 0, 1))
        for e in (s * .30, s * .63): block('Tower', (x + e - .014, 3.07, z - .055), (x + e + .014, 3.235, z + .020), 'iron', .004); rod('Tower', (x + e - .022, WHEEL[1], WHEEL[2]), (x + e + .022, WHEEL[1], WHEEL[2]), .038, 'brass', 12)
        block('Tower', (x + s * .26 - .045, .07, -2.430), (x + s * .26 + .045, .19, -2.335), 'rust', .006)
    block('Tower', (x - .84, 2.95, z - .06), (x + .84, 3.08, z + .06), 'timber', rough=.008); block('Tower', (x - .58, .045, -2.465), (x + .58, .125, -2.375), 'timber', rough=.006)
    for s in (-1, 1): block('Tower', (x + s * .80 - .022, 2.94, z - .068), (x + s * .80 + .022, 3.09, z + .068), 'rust', .005)
def cradle():
    """About the axis of the tub's front edge: arms under the pegs, rollers on the guide rails, an eye for each chain, everything on the axis round."""
    for s in (-1, 1):
        a = s * .432; board('Cradle', (a, .02, -.012), (a, -.128, .125), .070, .030, 'rust', (0, .6, 1)); board('Cradle', (a, -.130, .085), (a, -.130, 1.035), .052, .030, 'rust'); rod('Cradle', (a - .017, -.130, .12), (a + .017, -.130, .12), .036, 'iron', 10)
        board('Cradle', (a, -.100, 1.005), (a, -.055, 1.045), .05, .030, 'rust', (0, 0, 1)); board('Cradle', (a, -.04, .03), (a, -.118, .52), .030, .020, 'iron', (0, 1, .2))
        rod('Cradle', (s * .405, 0, 0), (s * .715, 0, 0), .017, 'steel', 10); rod('Cradle', (s * .640, 0, 0), (s * .680, 0, 0), .036, 'steel', 14)
        for e in (.632, .688): rod('Cradle', (s * e - .006, 0, 0), (s * e + .006, 0, 0), .056, 'iron', 16)
        rod('Cradle', (s * .700, 0, 0), (s * .722, 0, 0), .026, 'brass', 10, .016)
        ring('Cradle', (s * CHAIN, 0, 0), .024, .0085, 'steel', (1, 0, 0), 20); [rod('Cradle', (s * (CHAIN + e) - .004, 0, 0), (s * (CHAIN + e) + .004, 0, 0), .030, 'rust', 12) for e in (-.016, .016)]
    rod('Cradle', (-.432, .014, -.008), (.432, .014, -.008), .010, 'steel', 8)
def shaft():
    rod('Shaft', (-.660, 0, 0), (.660, 0, 0), .018, 'steel', 10)
    for s in (-1, 1):
        c = s * CHAIN
        for e in (-.024, .024): ring('Shaft', (c + e, 0, 0), .113, .009, 'iron', (1, 0, 0), 32)
        ring('Shaft', (c, 0, 0), .096, .013, 'steel', (1, 0, 0), 32); rod('Shaft', (c - .030, 0, 0), (c + .030, 0, 0), .034, 'rust', 10)
        for i in range(5): t = math.tau * i / 5; board('Shaft', (c, math.cos(t) * .025, math.sin(t) * .025), (c, math.cos(t) * .098, math.sin(t) * .098), .020, .016, 'rust', (0, -math.sin(t), math.cos(t)))
    teeth = [(math.cos(math.tau * (i + t) / 10) * .100 * k, math.sin(math.tau * (i + t) / 10) * .100 * k) for i in range(10) for t, k in ((-.30, .80), (-.17, 1.), (.17, 1.), (.30, .80))]; flat_x('Shaft', -.016, .016, teeth, 'brass')      # a cog in the middle, with a star on it
    star = [(math.cos(math.tau * i / 10) * (.058 if i % 2 == 0 else .025), math.sin(math.tau * i / 10) * (.058 if i % 2 == 0 else .025)) for i in range(10)]; flat_x('Shaft', -.024, .024, star, 'gold')


SHELF = dict(at=(-7.95, 0, 4.75), long=1.90, deep=.26, boards=(.75, 1.20, 1.65), counts=(6, 5, 5), top=2.10, crowns=6)
def places():
    """Where each find stands: map metres of the board's top under its middle, and of its plate's middle."""
    x, _, z = SHELF['at']; out = []
    for row, (y, n) in enumerate(list(zip(SHELF['boards'], SHELF['counts'])) + [(SHELF['top'], SHELF['crowns'])]):
        for i in range(n): c = z - SHELF['long'] / 2 + .05 + (SHELF['long'] - .10) * (i + .5) / n; out.append(dict(row=row, at=[round(x + .125, 3), y, round(c, 3)], plate=[round(x + .268, 3), round(y - .023, 3), round(c, 3)]))
    return out
def shelf():
    x, _, z = SHELF['at']; a, b = z - SHELF['long'] / 2, z + SHELF['long'] / 2; q = random.Random(12); d = SHELF['deep']
    for zz in (a + .035, b - .035):
        block('Shelf', (x, 0, zz - .035), (x + .06, 2.36, zz + .035), 'timber', rough=.007); block('Shelf', (x + d - .055, 0, zz - .03), (x + d - .005, 2.10, zz + .03), 'timber', rough=.006)
        for y in (.10, 1.40): block('Shelf', (x + .03, y - .03, zz - .02), (x + d - .03, y + .03, zz + .02), 'timber', rough=.004)
    for y in SHELF['boards'] + (SHELF['top'],):
        block('Shelf', (x, y - .046, a), (x + d, y, b), 'pale' if y in (1.20, SHELF['top']) else 'timber', rough=.005); block('Shelf', (x + d - .012, y - .062, a - .01), (x + d + .010, y + .008, b + .01), 'timber', rough=.003)
    y = .42                                                                                              # old boards behind, one of them missing
    while y < 2.30:
        if not 1.36 < y < 1.44: block('Shelf', (x - .012, y, a + .02), (x + .012, y + .125 + q.uniform(-.01, .01), b - .02), 'timber' if q.random() < .75 else 'pale', turn=Matrix.Rotation(q.uniform(-.008, .008), 3, 'Y'), rough=.004)
        y += .152
    # The head of it: a carved crown with seven points, the middle one alone in gold.
    for i in range(7):
        t = (i - 3) / 3; c = z + t * .62; h = .20 - .07 * abs(t); block('Shelf', (x + .055, 2.24, c - .10), (x + .085, 2.33, c + .10), 'timber', rough=.004); bm = bmesh.new()
        for u in (0, 1): [bm.verts.new(P((x + .058 + u * .026, 2.32 + v, c + w))) for v, w in ((0, -.075), (h, 0), (0, .075))]
        v = list(bm.verts); [bm.faces.new([v[j] for j in f]) for f in ((0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0))]; finish(bm, 'Shelf', 'timber' if i != 3 else 'gold')
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.024, matrix=Matrix.Translation(P((x + .071, 2.33 + h, c)))); finish(bm, 'Shelf', 'gold' if i == 3 else 'brass', True)
    for p in places(): px, py, pz = p['plate']; block('Plate', (px - .004, py - .021, pz - .115), (px + .004, py + .021, pz + .115), 'brass', .003); [rod('Plate', (px + .003, py, pz + s * .104), (px + .008, py, pz + s * .104), .005, 'iron', 5) for s in (-1, 1)]
