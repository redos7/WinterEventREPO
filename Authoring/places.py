"""Places to find off the paths (2.25): the lineman's lodge in the north-west grove, and what goes with it.

    python3 Authoring/places.py

Writes Mod/Places/places.json. Everything in it is in the map's own measure (Server/data/cabaret.json, the venue's local
space on the client: x east, y up, z north) so that the client draws and collides with exactly what the server collides
with. Server/export_map.py reads the same file: its `colliders` become boxes of the map (and of Mod/Venue/extras.json,
which the client stands on), its `meshes` become triangle meshes of the map (the client builds the same from this file).
The props that move (the door on its hinges, the hung lantern, the planks and the keg) are authored in
Server/data/props.json like every other prop; `props` here only says how the client dresses them.

Look: the estate's own palette (Oak, Chestnut, Walnut, Iron, Fresh snow, ...), as the gallery and the lamp posts use it,
so the lodge is cut from the same wood as the house. Faces carry their own normals and a metre-scale UV.
"""
import json, math, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / 'Mod/Places/places.json'
GROUND = json.loads((ROOT / 'Mod/Grounds/layout.json').read_text())['ground']


def r3(v):
    return [round(float(x), 4) for x in v]


def sub(a, b): return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]
def add(a, b): return [a[0] + b[0], a[1] + b[1], a[2] + b[2]]
def mul(a, k): return [a[0] * k, a[1] * k, a[2] * k]
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]
def norm(a):
    l = math.sqrt(dot(a, a)) or 1
    return [a[0] / l, a[1] / l, a[2] / l]


class Frame:
    """A place's own frame: x out of its front, z to its left, y up, origin on the ground at its middle."""
    def __init__(self, at, facing):
        # facing: degrees from map east (+x) toward map north (+z) that the place's own +x points.
        self.at = at; self.a = math.radians(facing)
    def p(self, v):
        c, s = math.cos(self.a), math.sin(self.a)
        return [self.at[0] + v[0] * c - v[2] * s, GROUND + v[1], self.at[1] + v[0] * s + v[2] * c]
    def d(self, v):
        c, s = math.cos(self.a), math.sin(self.a)
        return [v[0] * c - v[2] * s, v[1], v[0] * s + v[2] * c]
    def yaw(self):
        # Box yaw of the map (export_map.py: degrees(atan2(-dz, dx)) of the box's own x).
        return round(-math.degrees(self.a), 3)


class Shape:
    """Triangles by material, in map space."""
    def __init__(self):
        self.parts = {}
    def part(self, m):
        return self.parts.setdefault(m, {'v': [], 'n': [], 'uv': [], 't': []})
    def tri(self, m, a, b, c, uva, uvb, uvc, n=None):
        p = self.part(m); i = len(p['v'])
        n = n or norm(cross(sub(b, a), sub(c, a)))
        for v, uv in ((a, uva), (b, uvb), (c, uvc)):
            p['v'].append(r3(v)); p['n'].append(r3(n)); p['uv'].append([round(uv[0], 3), round(uv[1], 3)])
        p['t'].append([i, i + 1, i + 2])
    def quad(self, m, a, b, c, d, scale=1.0, n=None):
        """a b c d round the face; the face is seen from the side cross(b-a, c-a) points to."""
        u = norm(sub(b, a)); n = n or norm(cross(sub(b, a), sub(c, a))); w = norm(cross(n, u))
        uv = lambda v: (dot(sub(v, a), u) / scale, dot(sub(v, a), w) / scale)
        self.tri(m, a, b, c, uv(a), uv(b), uv(c), n); self.tri(m, a, c, d, uv(a), uv(c), uv(d), n)
    def box(self, m, F, centre, size, turn=None, top=None, skip=()):
        """An axis box of the place's frame (optionally turned about its own y by `turn` degrees, or any frame `turn`=(ux,uy,uz))."""
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        if turn is None: axes = ([1, 0, 0], [0, 1, 0], [0, 0, 1])
        elif isinstance(turn, (int, float)):
            t = math.radians(turn); axes = ([math.cos(t), 0, -math.sin(t)], [0, 1, 0], [math.sin(t), 0, math.cos(t)])
        else: axes = turn
        ux, uy, uz = axes
        def c(sx, sy, sz): return F.p(add(add(add(centre, mul(ux, sx * hx)), mul(uy, sy * hy)), mul(uz, sz * hz)))
        faces = {
            '+y': (c(-1, 1, -1), c(-1, 1, 1), c(1, 1, 1), c(1, 1, -1)),
            '-y': (c(-1, -1, -1), c(1, -1, -1), c(1, -1, 1), c(-1, -1, 1)),
            '+x': (c(1, -1, -1), c(1, 1, -1), c(1, 1, 1), c(1, -1, 1)),
            '-x': (c(-1, -1, -1), c(-1, -1, 1), c(-1, 1, 1), c(-1, 1, -1)),
            '+z': (c(-1, -1, 1), c(1, -1, 1), c(1, 1, 1), c(-1, 1, 1)),
            '-z': (c(-1, -1, -1), c(-1, 1, -1), c(1, 1, -1), c(1, -1, -1)),
        }
        for k, q in faces.items():
            if k in skip: continue
            self.quad(top if (k == '+y' and top) else m, *q)
    def log(self, m, F, a, b, r, sides=7, ends='OakLight', phase=0.0):
        """A round log from a to b (place frame), its ends cut square."""
        A, B = F.p(a), F.p(b); axis = norm(sub(B, A)); length = math.sqrt(dot(sub(B, A), sub(B, A)))
        side = norm(cross(axis, [0, 1, 0])) if abs(axis[1]) < .9 else [1, 0, 0]; up = cross(side, axis)
        ring = lambda k: add(mul(side, r * math.cos(2 * math.pi * k / sides + phase)), mul(up, r * math.sin(2 * math.pi * k / sides + phase)))
        for k in range(sides):
            o0, o1 = ring(k), ring(k + 1)
            p0, p1, p2, p3 = add(A, o0), add(B, o0), add(B, o1), add(A, o1)
            n0, n1 = norm(o0), norm(o1)
            pm = self.part(m); i = len(pm['v']); u0 = k / sides * 2 * math.pi * r; u1 = (k + 1) / sides * 2 * math.pi * r
            for v, n, uv in ((p0, n0, (0, u0)), (p1, n0, (length, u0)), (p2, n1, (length, u1)), (p3, n1, (0, u1))):
                pm['v'].append(r3(v)); pm['n'].append(r3(n)); pm['uv'].append([round(uv[0], 3), round(uv[1], 3)])
            # outward: cross(p1-p0, p2-p0) must point along o
            if dot(cross(sub(p1, p0), sub(p2, p0)), o0) > 0: pm['t'] += [[i, i + 1, i + 2], [i, i + 2, i + 3]]
            else: pm['t'] += [[i, i + 2, i + 1], [i, i + 3, i + 2]]
        for P, s in ((A, -1), (B, 1)):
            n = mul(axis, s); centre = P
            for k in range(sides):
                o0, o1 = add(P, ring(k)), add(P, ring(k + 1))
                uv = lambda v: (dot(sub(v, P), side) * 2 + .5, dot(sub(v, P), up) * 2 + .5)
                if dot(cross(sub(o0, centre), sub(o1, centre)), n) > 0: self.tri(ends, centre, o0, o1, uv(centre), uv(o0), uv(o1), n)
                else: self.tri(ends, centre, o1, o0, uv(centre), uv(o1), uv(o0), n)
    def plank(self, m, F, a, b, width, thick, up=(0, 1, 0)):
        """A board from a to b (place frame), `width` across, `thick` along `up`."""
        A, B = a, b; axis = norm(sub(B, A)); n = norm(list(up)); w = norm(cross(n, axis)); n = cross(axis, w)
        L = math.sqrt(dot(sub(B, A), sub(B, A))); centre = mul(add(A, B), .5)
        self.box(m, F, centre, [L, thick, width], turn=(axis, n, mul(w, -1)))  # right-handed: x along, y up, z across


class Place:
    def __init__(self, ident, title, at, facing):
        self.id = ident; self.title = title; self.F = Frame(at, facing); self.shape = Shape()
        self.flat = None; self.door = None; self.lantern = None; self.fire = None; self.table = self.chair = None; self.loose = []; self.layout = []
        self.colliders = []; self.meshes = []; self.glows = []; self.smoke = []; self.notes = []; self.sounds = []; self.lights = []; self.dress = []
    def solid(self, name, centre, size):
        """A box to stand on or bump into, in the place's frame (turned with the place)."""
        c = self.F.p(centre)
        self.colliders.append(dict(name='Places ' + self.id + ' ' + name, center=r3([c[0], c[1], c[2]]), size=r3(size), yaw=self.F.yaw()))
    def mesh(self, name, tris, snow=False):
        """Triangles to collide with (the client builds the same from this file): place-frame corners."""
        verts, index = [], []
        for t in tris:
            row = []
            for v in t:
                p = r3(self.F.p(v))
                if p not in verts: verts.append(p)
                row.append(verts.index(p))
            index.append(row)
        self.meshes.append(dict(name='Places ' + self.id + ' ' + name, vertices=verts, triangles=index, snow=snow))
        return verts, index


def lodge():
    """The lineman's lodge. Built for the man who walked the line at night; nobody has kept it for years, the north
    side of its roof has come down, and yet somebody has made a fire on its floor tonight and left it burning."""
    P = Place('lodge', 'Сторожка обходчика', (-40.6, 17.2), 16.0)
    P.ground = ((-45.0, 13.0), (-36.0, 21.5))
    # The lodge stands on the plain: the grounds' drifts are let down to it under the hut and before its door, and eased
    # back up over a metre and a half round it (Places.Flatten on the client, export_map.py for the server: the same sum).
    P.flat = dict(centre=[-40.6, 17.2], facing=16.0, half=[3.5, 2.75], band=1.5, ground=GROUND)
    S, F = P.shape, P.F
    R = .15                      # log radius
    ROWS = 8                     # courses of logs; tops at 0.15 + 0.28 k + 0.15
    y = lambda k: .15 + .28 * k
    XI, ZI = 2.5, 2.0            # inside half-sizes
    XW, ZW = XI + R, ZI + R      # wall lines
    OV = .32                     # logs run past the corners
    EAVE, RIDGE = y(ROWS - 1) + R, 3.45
    DOOR = (-1.45, -.45)         # doorway in the front (east) wall, along z
    WIN_S = (-1.05, -.25)        # window in the south wall, along x, courses 3-4
    WIN_W = (-.35, .45)          # window in the back (west) wall, along z
    FALL_N = .55                 # north wall has fallen from here east (x), above course 3
    FALL_E = .95                 # front wall has fallen from here north (z), above course 3
    # ---- walls: courses of logs, the long walls on the even courses, the short ones half a log up (as notched)
    def course(k, a, b, along):
        """One log of course k from a to b (along 'x' on z = const, or along 'z' on x = const)."""
        pass
    for k in range(ROWS):
        lift = 0 if k % 2 == 0 else .0
        yy = y(k)
        # south wall (z = -ZW), x from -XW-OV to XW+OV, window gap on courses 3-4
        if k in (3, 4):
            S.log('Oak', F, [-XW - OV, yy, -ZW], [WIN_S[0], yy, -ZW], R, phase=k * .7)
            S.log('Oak', F, [WIN_S[1], yy, -ZW], [XW + OV, yy, -ZW], R, phase=k * .7)
        else:
            S.log('Oak', F, [-XW - OV, yy, -ZW], [XW + OV, yy, -ZW], R, phase=k * .7)
        # north wall (z = +ZW): fallen east of FALL_N above course 3; the last log of course 4 broken short
        if k <= 3:
            S.log('Oak', F, [-XW - OV, yy, ZW], [XW + OV, yy, ZW], R, phase=k * .9)
        else:
            end = FALL_N + (.35 if k == 4 else .0) - (k - 4) * .12
            S.log('Oak', F, [-XW - OV, yy, ZW], [end, yy, ZW], R, phase=k * .9, ends='Chestnut')
        # back wall (x = -XW): window on courses 3-4
        if k in (3, 4):
            S.log('Chestnut', F, [-XW, yy + .0, -ZW - OV], [-XW, yy, WIN_W[0]], R, phase=k * .5)
            S.log('Chestnut', F, [-XW, yy, WIN_W[1]], [-XW, yy, ZW + OV], R, phase=k * .5)
        else:
            S.log('Chestnut', F, [-XW, yy, -ZW - OV], [-XW, yy, ZW + OV], R, phase=k * .5)
        # front wall (x = +XW): doorway on courses 0-6; fallen north of FALL_E above course 3
        north_end = ZW + OV if k <= 3 else FALL_E + (.25 if k == 4 else 0) - (k - 4) * .15
        if k <= 6:
            S.log('Chestnut', F, [XW, yy, -ZW - OV], [XW, yy, DOOR[0]], R, phase=k * .5)
            S.log('Chestnut', F, [XW, yy, DOOR[1]], [XW, yy, north_end], R, phase=k * .5, ends='Chestnut' if k > 3 else 'OakLight')
        else:
            S.log('Chestnut', F, [XW, yy, -ZW - OV], [XW, yy, north_end], R, phase=k * .5)
    # door jambs and the lintel's board
    for z in DOOR:
        S.box('Walnut', F, [XW, 1.0, z + (.03 if z == DOOR[0] else -.03)], [.34, 2.0, .06])
    S.box('Walnut', F, [XW + .02, 2.0, sum(DOOR) / 2], [.34, .1, DOOR[1] - DOOR[0] + .12])
    # window frames and boards nailed across them (gaps between the boards let the firelight out)
    for (x0, x1) in (WIN_S,):
        S.box('Walnut', F, [(x0 + x1) / 2, y(3) - R + .02, -ZW], [x1 - x0 + .1, .05, .34])
        for i, (h, tilt) in enumerate(((1.0, 4), (1.17, -6), (1.33, 3))):
            S.box('OakLight', F, [(x0 + x1) / 2, h, -ZW - .17], [x1 - x0 + .22, .1, .025], turn=None)
    for (z0, z1) in (WIN_W,):
        S.box('Walnut', F, [-XW, y(3) - R + .02, (z0 + z1) / 2], [.34, .05, z1 - z0 + .1])
        S.box('OakLight', F, [-XW - .17, 1.05, (z0 + z1) / 2], [.025, .1, z1 - z0 + .22])
        S.box('OakLight', F, [-XW - .17, 1.3, (z0 + z1) / 2], [.025, .1, z1 - z0 + .22])
    # ---- gables (upright boards) and roof
    def gable(x, half, outward):
        n = 9
        for i in range(n):
            z0 = -ZW + 2 * ZW * i / n; z1 = -ZW + 2 * ZW * (i + 1) / n
            if half == 'south' and z1 > .05: break
            zc = (z0 + z1) / 2; top = EAVE + (RIDGE - EAVE) * (1 - abs(zc) / ZW) - .05
            S.box('Walnut' if i % 3 else 'Chestnut', F, [x, (EAVE + top) / 2, zc], [.05, top - EAVE, (z1 - z0) - .015])
    gable(-XW, 'all', -1)
    gable(XW, 'south', 1)
    # ridge, purlins, tie beams
    S.log('Walnut', F, [-XW - .5, RIDGE - .12, 0], [XW + .5, RIDGE - .12, 0], .11, sides=6)
    S.log('Walnut', F, [-XW - .5, EAVE + .02, -ZW], [XW + .5, EAVE + .02, -ZW], .1, sides=6)
    S.log('Walnut', F, [-XW - .5, EAVE + .02, ZW], [FALL_N + .2, EAVE - .25, ZW], .1, sides=6, ends='Chestnut')
    for x in (-1.25, .05):
        S.log('Walnut', F, [x, EAVE - .05, -ZW - .1], [x, EAVE - .05, ZW + .1], .09, sides=6)
    # roof boards: the south slope whole, snow on it; the north slope only over the back third
    slope = math.atan2(RIDGE - EAVE, ZW + .4)
    def roof(side, x0, x1, gaps=()):
        z_eave = (ZW + .4) * side
        for i, (a, b) in enumerate(((x0 + (x1 - x0) * j / 12, x0 + (x1 - x0) * (j + 1) / 12) for j in range(12))):
            if i in gaps: continue
            A = [(a + b) / 2, RIDGE + .02, 0]; B = [(a + b) / 2, EAVE - .4 * math.tan(slope) + .02, z_eave]
            S.plank('Walnut' if i % 4 else 'Chestnut', F, A, B, (b - a) - .02, .05, up=(0, math.cos(slope), -side * math.sin(slope)))
    roof(-1, -XW - .45, XW + .45)
    roof(1, -XW - .45, -.75)
    # snow on the south slope: a slab with a soft edge
    sn = lambda x, t: [x, RIDGE + .08 - t * (RIDGE - EAVE + .4 * math.tan(slope)) + .02, -t * (ZW + .4)]
    xs = [-XW - .5, -1.5, -.3, .8, 1.9, XW + .5]
    for i in range(len(xs) - 1):
        for (t0, t1) in ((.0, .5), (.5, .97)):
            a, b, c, d = sn(xs[i], t0), sn(xs[i + 1], t0), sn(xs[i + 1], t1), sn(xs[i], t1)
            lift = lambda v, k: [v[0], v[1] + k, v[2]]
            S.quad('Fresh snow', F.p(lift(a, .06)), F.p(lift(b, .06)), F.p(lift(c, .09)), F.p(lift(d, .09)))
    # icicles under the south eave (and a few under the gable's boards)
    import random
    rnd = random.Random(225)
    def icicle(x, top, z, length, r=.035):
        tip = F.p([x + rnd.uniform(-.01, .01), top - length, z]); ring = [F.p([x + r * math.cos(k * 2.094), top, z + r * math.sin(k * 2.094)]) for k in range(3)]
        for k in range(3):
            a_, b_ = ring[k], ring[(k + 1) % 3]
            n = cross(sub(b_, a_), sub(tip, a_))
            if n[0] * (a_[0] - tip[0]) + n[2] * (a_[2] - tip[2]) < 0: S.tri('Ice blue', a_, tip, b_, (0, 0), (.5, 1), (1, 0))
            else: S.tri('Ice blue', a_, b_, tip, (0, 0), (1, 0), (.5, 1))
    eave_y = EAVE - .4 * math.tan(slope) - .02
    for i in range(22):
        x = -XW - .35 + i * (2 * XW + .7) / 21 + rnd.uniform(-.06, .06)
        if rnd.random() < .25: continue
        icicle(x, eave_y + .01, -ZW - .36, rnd.uniform(.12, .48))
    # broken rafters over the hole
    S.log('Walnut', F, [.9, RIDGE - .15, .1], [1.05, EAVE - .1, ZW + .2], .06, sides=5)
    S.log('Walnut', F, [1.9, RIDGE - .15, .1], [2.2, 1.15, ZW - .6], .06, sides=5, ends='Chestnut')
    # fallen roof boards and logs lying in the north-east corner, half under snow
    for (a, b, w) in (([.4, .12, 1.2], [2.2, .55, 1.75], .2), ([.9, .1, .7], [2.0, .35, 1.6], .18), ([1.2, .2, 2.0], [2.6, .9, 2.4], .16)):
        S.plank('Chestnut', F, a, b, w, .04)
    S.log('Oak', F, [1.0, .16, 2.55], [3.2, .2, 1.4], R, phase=.3, ends='Chestnut')
    # ---- floor (boards over the back half; the front half is trodden earth and snow, where the fire is)
    for i in range(14):
        z0 = -ZI + 2 * ZI * i / 14; z1 = -ZI + 2 * ZI * (i + 1) / 14
        x1 = -.2 + (.25 if i % 3 == 0 else 0) - (.3 if i in (5, 9) else 0)
        S.box('Walnut' if i % 2 else 'Chestnut', F, [(-XI + x1) / 2, .02, (z0 + z1) / 2], [x1 + XI, .05, z1 - z0 - .012])
    P.solid('floor', [(-XI - .2) / 2, .0, 0], [XI - .2, .09, 2 * ZI])
    # ---- the loft over the back: boards on two beams and two posts; the bench under its edge is the way up
    LOFT = 1.45
    for i in range(8):
        z0 = -ZI + 2 * ZI * i / 8; z1 = -ZI + 2 * ZI * (i + 1) / 8
        S.box('Walnut' if i % 2 else 'Oak', F, [(-XI - 1.2) / 2, LOFT - .03, (z0 + z1) / 2], [XI - 1.2, .06, z1 - z0 - .015])
    S.log('Walnut', F, [-1.2, LOFT - .12, -ZW], [-1.2, LOFT - .12, ZW], .08, sides=6)
    for z in (-1.6, 1.6):
        S.box('Walnut', F, [-1.22, (LOFT - .12) / 2, z], [.14, LOFT - .12, .14])
    P.solid('loft', [(-XI - 1.2) / 2, LOFT - .05, 0], [XI - 1.2, .1, 2 * ZI])
    for z in (-1.6, 1.6):
        P.solid('loft post', [-1.22, (LOFT - .12) / 2, z], [.14, LOFT - .12, .14])
    # the bench: thick boards on two log ends, 0.72 m up, under the loft's edge
    BX, BZ = (-1.0, -.3), (1.0, 1.75)
    S.box('Oak', F, [sum(BX) / 2, .69, sum(BZ) / 2], [BX[1] - BX[0], .07, BZ[1] - BZ[0]])
    for z in (BZ[0] + .15, BZ[1] - .15):
        S.log('Chestnut', F, [sum(BX) / 2, 0, z], [sum(BX) / 2, .655, z], .17, sides=8)
    P.solid('bench', [sum(BX) / 2, .36, sum(BZ) / 2], [BX[1] - BX[0], .72, BZ[1] - BZ[0]])
    # a chopping block before the bench: a step up to it (0.38, 0.72, then a jump to the loft's 1.45)
    S.log('Chestnut', F, [-.05, 0, 1.15], [-.05, .38, 1.15], .24, sides=9, ends='OakLight')
    P.solid('block', [-.05, .19, 1.15], [.46, .38, .46])
    # a ladder against the loft's front edge, south of the bench (one climbs the bench; the ladder is for looks)
    for z in (-1.05, -.65):
        S.box('OakLight', F, [-1.05, .78, z], [.05, 1.6, .05], turn=None)
    for k in range(5):
        S.box('OakLight', F, [-1.05, .2 + .3 * k, -.85], [.04, .04, .42])
    # ---- snow blown in through the fallen corner: a drift to stand on and to pack snowballs from
    def drift(cx, cz, rx, rz, h, n=14, rings=4, lean=(.25, .1)):
        """A soft heap of snow: rings of a rounded profile, a little uneven, leaning down-wind."""
        def at(i, k):
            if k == rings: return [cx, h, cz]
            a = 2 * math.pi * (i % n) / n; f = 1 - k / rings
            wob = 1 + .08 * math.sin(3 * a + cx) + .05 * math.cos(5 * a + cz)
            y = h * (1 - f * f) ** .9 if k else 0.0
            return [cx + rx * f * wob * math.cos(a) + lean[0] * (1 - f) * rx, y, cz + rz * f * wob * math.sin(a) + lean[1] * (1 - f) * rz]
        tris = []
        for k in range(rings):
            for i in range(n):
                a0, a1, b0, b1 = at(i, k), at(i + 1, k), at(i, k + 1), at(i + 1, k + 1)
                if k + 1 == rings: tris.append((a0, b0, a1))
                else: tris += [(a0, b0, a1), (a1, b0, b1)]
        return tris
    snow = drift(1.85, 1.35, 1.25, .95, .5, lean=(.35, .3))
    # faces up (the drift's triangles wound to be seen from above)
    up_tris = []
    for a, b, c in snow:
        n = cross(sub(b, a), sub(c, a))
        up_tris.append((a, b, c) if n[1] > 0 else (a, c, b))
    for a, b, c in up_tris:
        A, B, C = F.p(a), F.p(b), F.p(c)
        S.tri('Ice blue', A, B, C, (A[0], A[2]), (B[0], B[2]), (C[0], C[2]))
    P.mesh('drift', up_tris, snow=True)
    # ---- walls to bump into (the windows are filled: boards are boards)
    T = .32
    P.solid('south wall', [0, EAVE / 2, -ZW], [2 * (XW + R), EAVE, T])
    P.solid('back wall', [-XW, EAVE / 2, 0], [T, EAVE, 2 * (ZW + R)])
    low = y(3) + R
    P.solid('north wall', [(-XW - R + FALL_N) / 2, EAVE / 2, ZW], [FALL_N + XW + R, EAVE, T])
    P.solid('north wall fallen', [(FALL_N + XW + R) / 2, low / 2, ZW], [XW + R - FALL_N, low, T])
    P.solid('front wall south', [XW, EAVE / 2, (-ZW - R + DOOR[0]) / 2], [T, EAVE, DOOR[0] + ZW + R])
    # (No box over the doorway: the game's own capsule, taller than the server's, met the lintel and was stood on top of it.)
    P.solid('front wall', [XW, EAVE / 2, (DOOR[1] + FALL_E) / 2], [T, EAVE, FALL_E - DOOR[1]])
    P.solid('front wall fallen', [XW, low / 2, (FALL_E + ZW + R) / 2], [T, low, ZW + R - FALL_E])
    # the roof and the gables, as triangles (one jumps off the loft into the roof, not through it)
    e = .4 * math.tan(slope)
    sA, sB, sC, sD = [-XW - .45, RIDGE + .04, 0], [XW + .45, RIDGE + .04, 0], [XW + .45, EAVE - e + .04, -ZW - .4], [-XW - .45, EAVE - e + .04, -ZW - .4]
    nA, nB, nC, nD = [-XW - .45, RIDGE + .04, 0], [-.75, RIDGE + .04, 0], [-.75, EAVE - e + .04, ZW + .4], [-XW - .45, EAVE - e + .04, ZW + .4]
    gW = [[-XW, EAVE, -ZW], [-XW, RIDGE, 0], [-XW, EAVE, ZW]]
    gE = [[XW, EAVE, -ZW], [XW, RIDGE, 0], [XW, EAVE, 0]]
    P.mesh('roof', [(sA, sB, sC), (sA, sC, sD), (nA, nC, nB), (nA, nD, nC), tuple(gW), tuple(gE)])
    # ---- the hearth: the estate's own campfire (Mod/Grounds/layout.json "Campfire"), on the earth under the hole
    P.fire = r3(F.p([1.25, 0, .55]))
    # ---- firelight out of the windows and the door, seen through the trees (Places.cs: soft additive cards)
    for (x, z, nx, nz, w, h) in ((sum(WIN_S) / 2, -ZW - .2, 0, -1, .8, .6), (-XW - .2, sum(WIN_W) / 2, -1, 0, .8, .55)):
        P.glows.append(dict(at=r3(F.p([x, 1.15, z])), normal=r3(F.d([nx, 0, nz])), size=[w, h], colour=[1.0, .55, .22], level=1.0))
    P.glows.append(dict(at=r3(F.p([XW + .05, 1.0, sum(DOOR) / 2])), normal=r3(F.d([1, 0, 0])), size=[.95, 1.9], colour=[1.0, .5, .2], level=.55, door=True))
    # smoke out of the hole in the roof, seen over the trees from the north glade
    P.smoke.append(dict(at=r3(F.p([1.3, 3.0, .9])), rate=5, height=9))
    # sounds: wind in the boards (a loop), the fire is Grounds' own
    P.sounds.append(dict(clip='places-wind-boards', at=r3(F.p([0, 2.0, 0])), near=3, far=24, level=.55, loop=True))
    # ---- letters and a photograph on the table and up in the loft (Places.cs letters them; one reads them up close)
    P.table = dict(at=r3(F.p([-.25, 0, -1.15])), face=round((90 - 16.0) % 360, 2))
    P.chair = dict(at=r3(F.p([-1.95, 0, .6])), face=round((90 - 16.0 + 10) % 360, 2))
    def page(x, y, z, turn, text, size=(.21, .28), kind='letter'):
        rot = F.d([math.cos(math.radians(turn)), 0, math.sin(math.radians(turn))])
        P.notes.append(dict(at=r3(F.p([x, y, z])), along=r3(rot), size=list(size), text=text, kind=kind))
    TABLE_TOP = .78
    page(-.5, TABLE_TOP, -1.25, 10,
         'Сторожка, 23 декабря.\n\nПоезд опять прошёл без огней. Я помахал фонарём — не ответили. '
         'Ночной писарь клянётся, что четвёртой депеши не было. А я её видел: под печатью со звездой.')
    page(-.05, TABLE_TOP, -1.0, -14,
         'Кузьме, обходчику.\n\nДержи огонь до полуночи, пока не пройдёт почтовый. '
         'Если не придёт — фонарь на крюк, и уходи в дом.\n\n— Архивариус')
    page(-.3, TABLE_TOP + .002, -1.55, 32, 'Список:\n— керосину две склянки\n— гвоздей\n— письмо отнести\n  на станцию (!)', size=(.15, .2))
    page(-2.0, LOFT + .002, .4, 70,
         'Если кто-то нашёл это — я пошёл навстречу почтовому вагону, на юг, к повороту. '
         'Огонь не гасите. Он всё равно его увидит.\n\n— К.', size=(.22, .3))
    page(-1.85, LOFT + .002, -.4, -20, '', size=(.18, .13), kind='photo')
    # ---- what moves: Server/data/props.json; how each is dressed here
    hinge_at = F.p([XW - .03, 0, DOOR[0] + .07])
    door_mid = F.p([XW - .03, .96, (DOOR[0] + .07 + DOOR[1] - .05) / 2])
    P.door = dict(position=r3(door_mid), anchor=r3([hinge_at[0], door_mid[1], hinge_at[2]]), width=round(DOOR[1] - .05 - DOOR[0] - .07, 3), height=1.86, thick=.06, yaw=F.yaw())
    lamp_pin = F.p([.05, EAVE - .14, -1.0])
    P.lantern = dict(anchor=r3(lamp_pin), position=r3([lamp_pin[0], lamp_pin[1] - .5, lamp_pin[2]]), axis=r3(F.d([1, 0, 0])))
    P.layout = [('Campfire', P.fire, 20, 0.9), ('PlankTable', P.table['at'], P.table['face'], 1), ('BrokenChair', P.chair['at'], P.chair['face'], 1),
                ('Sled', F.p([3.35, 0, -2.4]), (90 - 16.0 + 75) % 360, 1), ('Signpost', [-16.6, 0, 22.9], 255, 1)]
    P.loose = [
        ('plank', [1.6, .035, -1.55], [.25, .06, 1.5], 3.0, 70),
        ('plank', [-.35, .08, .5], [.25, .06, 1.6], 3.0, -25),
        ('keg', [-2.1, .40, -1.6], None, 9.0, 0),
        ('crate', [-1.95, LOFT + .2, 1.3], [.4, .4, .4], 1.4, 12),
        ('trunk', [-2.0, LOFT + .23, -1.2], [.9, .45, .5], 5.0, 90),
    ]
    return P


def wagon():
    """The mail wagon that never came. A goods wagon of the midnight post off the end of a short spur by the line's south-east
    bend, slewed across the snow; its door broken open, the sacks out of it, parcels about in the snow; a lantern still
    hangs on the signal post at the buffer stop, and a red lamp burns on the stop. The lodge's last letter sends one here."""
    P = Place('wagon', 'Почтовый вагон', (36.0, -59.0), -28.0)    # the spur's own frame: x along the spur, toward its end
    P.ground = ((30.5, -68.5), (47.5, -55.0))
    # The parcels lie on the snow where they fell: the drifts are let down under the wagon's ground, as under the lodge.
    P.flat = dict(centre=[39.0, -60.6], facing=-28.0, half=[5.5, 3.6], band=1.5, ground=GROUND)
    S, F = P.shape, P.F
    # ---- the spur: two rails and their sleepers from the bend to the buffer stop
    G = .76; L0, L1 = -5.0, .6
    for z in (-G, G):
        S.box('Iron', F, [(L0 + L1) / 2, .07, z], [L1 - L0, .08, .07])
        S.box('Iron', F, [(L0 + L1) / 2, .02, z], [L1 - L0, .03, .16])
    for i in range(int((L1 - L0) / .62)):
        x = L0 + .3 + i * .62
        S.box('Walnut' if i % 3 else 'Chestnut', F, [x, .0, (i % 2) * .03], [.22, .1, 2.3])
    # the buffer stop: two raking posts, a beam with two buffers, a red lamp
    for z in (-G, G):
        S.box('Oak', F, [L1 + .25, .55, z], [.22, 1.1, .22])
        S.plank('Oak', F, [L1 + 1.1, 0, z], [L1 + .3, .9, z], .2, .2)
        S.log('Iron', F, [L1, .75, z], [L1 - .32, .75, z], .12, sides=8, ends='Iron')
    S.box('Cranberry', F, [L1 + .12, .75, 0], [.2, .34, 2.0])
    S.box('Fresh snow', F, [L1 + .12, .96, 0], [.24, .08, 2.04])
    S.box('Iron', F, [L1 + .16, 1.05, 0], [.12, .18, .12])
    P.glows.append(dict(at=r3(F.p([L1 - .05, 1.07, 0])), normal=r3(F.d([-1, 0, 0])), size=[.32, .32], colour=[1.0, .12, .08], level=1.3, lamp=True))
    P.solid('buffer stop', [L1 + .3, .5, 0], [.5, 1.0, 2.0])
    # ---- the signal post with its arm and the hook the lantern hangs from
    PX, PZ = L1 + .8, -1.9
    S.box('Walnut', F, [PX, 1.3, PZ], [.16, 2.6, .16])
    S.box('Walnut', F, [PX - .35, 2.45, PZ], [.8, .1, .1])
    S.box('Iron', F, [PX - .7, 2.33, PZ], [.03, .16, .03])
    P.solid('signal post', [PX, 1.3, PZ], [.18, 2.6, .18])
    pin = F.p([PX - .7, 2.24, PZ])
    P.lantern = dict(anchor=r3(pin), position=r3([pin[0], pin[1] - .42, pin[2]]), axis=r3(F.d([0, 0, 1])))
    # ---- the wagon (Meshy: BoxcarWreck), slewed off the end of the spur, and what came out of it
    WAG = F.p([4.2, 0, -.9])
    P.layout = [('BoxcarWreck', WAG, (230 + 0) % 360, 1), ('MailSacks', F.p([4.0, 0, 1.6]), 300, 1),
                ('Signpost', [26.3, 0, -49.4], 130, 1)]
    # ---- its door, torn off the runners: split boards round a dark doorway with a faint warm light inside (the wagon's own
    # lamp, still burning on its floor), and the door itself down in the snow beside it. The wagon's frame: x along it, +z
    # out of the side that faces the sacks; yaw as its box (layout face 230 = box yaw 50). The wall is at |z| 1.17-1.20 and
    # the model's own door rail stands out to 1.29 (measured by rays in Blender): the doorway lies just proud of it.
    WF = Frame((WAG[0], WAG[2]), -50.0)
    DZ, HW, Y0, Y1 = 1.30, .68, 1.0, 2.62
    for x in (-HW - .05, HW + .05):
        S.box('Oak', WF, [x, (Y0 + Y1) / 2, DZ - .06], [.1, Y1 - Y0 + .1, .18])
    S.box('Oak', WF, [0, Y1 + .05, DZ - .06], [2 * HW + .2, .1, .18])
    S.box('Oak', WF, [0, Y0 - .04, DZ - .06], [2 * HW + .2, .08, .18])
    S.quad('Walnut', WF.p([-HW, Y0, DZ]), WF.p([HW, Y0, DZ]), WF.p([HW, Y1, DZ]), WF.p([-HW, Y1, DZ]))
    def tilted(m, centre, size, deg):  # a board turned in the wall's plane
        t = math.radians(deg)
        S.box(m, WF, centre, size, turn=([math.cos(t), math.sin(t), 0], [-math.sin(t), math.cos(t), 0], [0, 0, 1]))
    tilted('Chestnut', [-.42, Y1 - .32, DZ + .03], [.16, .62, .04], 12)      # stubs of the door's boards left on the runner
    tilted('Walnut', [.28, Y1 - .22, DZ + .03], [.15, .4, .04], -18)
    tilted('Chestnut', [.5, Y0 + .2, DZ + .03], [.15, .34, .04], 25)
    P.glows.append(dict(at=r3(WF.p([0, 1.75, DZ + .015])), normal=r3(WF.d([0, 0, 1])), size=[.75, .95], colour=[1.0, .62, .3], level=.45))
    S.box('Chestnut', WF, [1.3, .035, 1.75], [1.7, .06, 1.15], turn=8, top='Fresh snow')   # the door, fallen flat
    for k in (-.55, 0, .55):
        S.box('Oak', WF, [1.3 + k, .072, 1.75], [.1, .02, 1.12], turn=8)
    # A waybill on the buffer stop's snow (read up close), and the post office's tag on a sack.
    def page(x, y, z, turn, text, size=(.21, .28)):
        rot = F.d([math.cos(math.radians(turn)), 0, math.sin(math.radians(turn))])
        P.notes.append(dict(at=r3(F.p([x, y, z])), along=r3(rot), size=list(size), text=text, kind='letter'))
    page(L1 + .12, 1.002, -.55, 80, 'Путевой лист.\nВагон почтовый № 4, полуночный рейс.\n\nГруз: мешков — 3, посылок — 12, депеша — 1 '
         '(под печатью со звездой).\n\nДо станции не дошёл. Стрелку перевели не туда.')
    P.loose = [('parcel_red', [4.6, None, 2.9], [.35, .35, .35], .8, 20), ('parcel_gold', [5.4, None, 2.2], [.35, .35, .35], .8, -35),
               ('parcel_blue', [3.1, None, 2.7], [.35, .35, .35], .8, 60), ('parcel_green', [6.1, None, 1.2], [.35, .35, .35], .8, 5),
               ('crate', [1.6, None, -2.6], [.6, .6, .6], 2.0, 15), ('crate', [2.2, None, -3.3], [.6, .6, .6], 2.0, -10)]
    P.sounds.append(dict(clip='places-wagon-groan', at=r3(F.p([4.2, 1.5, -.9])), near=2, far=18, level=.4, loop=True))
    return P


def quat_y(deg):
    h = math.radians(deg) / 2
    return [0.0, round(math.sin(h), 6), 0.0, round(math.cos(h), 6)]


def write_props(places):
    """Server/data/props.json: the places' movable things, after the estate's own (an index is a prop's identity, so the
    estate's keep theirs). What stands inside a place's ground is the place's and is written afresh."""
    path = ROOT / 'Server/data/props.json'; props = json.loads(path.read_text())
    def inside(p, P):
        lo, hi = P.ground
        return lo[0] <= p['position'][0] <= hi[0] and lo[1] <= p['position'][2] <= hi[1]
    props = [p for p in props if not any(inside(p, P) for P in places)]
    for P in places:
        F = P.F; base = -math.degrees(F.a)
        d = P.door
        # The door's own x runs along the wall (the place's z): a turn of -(90 + facing) about up.
        if d: props.append(dict(kind='lodge_door', shape=dict(type='box', size=[d['width'], d['height'], d['thick']]), mass=16.0,
                          position=d['position'], rotation=quat_y(base - 90), friction=0.5, restitution=0.05,
                          hinge=dict(anchor=d['anchor'], axis=[0, 1, 0], min=-100.0, max=0.0, drag=1.4, bounce=0.2)))
        l = P.lantern
        if l: props.append(dict(kind='lantern', shape=dict(type='box', size=[.22, .36, .22]), mass=1.2, position=l['position'], rotation=quat_y(base),
                          hinge=dict(anchor=l['anchor'], axis=l['axis'], min=-75.0, max=75.0, drag=0.25, bounce=0.3)))
        for kind, at, size, mass, turn in P.loose:
            shape = dict(type='cylinder', half_height=.35, radius=.25) if kind == 'keg' else dict(type='box', size=size)
            if at[1] is None: at = [at[0], size[1] / 2 + .01, at[2]]
            props.append(dict(kind=kind, shape=shape, mass=mass, position=r3(F.p(at)), rotation=quat_y(base - turn)))
    path.write_text(json.dumps(props, indent=1, ensure_ascii=False) + '\n')
    print('props.json:', len(props), 'props')


def write_layout(places):
    """Mod/Grounds/layout.json: the models the grounds already know how to stand (and the server to collide with), each
    marked with its place; the rest of the file is left as it is."""
    path = ROOT / 'Mod/Grounds/layout.json'; s = path.read_text()
    lines = [l for l in s.split('\n') if '"place": "' not in l]
    s = '\n'.join(lines)
    i = s.index('"lamps"'); j = s.rindex(']', 0, i); k = s.rindex('}', 0, j)
    rest = s[k + 1:]
    if rest.lstrip().startswith(','):
        rest = rest[rest.index(',') + 1:]
    rows = []
    for P in places:
        for model, at, face, scale in P.layout:
            rows.append('  {"model": "%s", "at": [%.3f, %.3f], "face": %s, "scale": %s, "place": "%s"}' % (model, at[0], at[2], round(face, 1), scale, P.id))
    s = s[:k + 1] + ''.join(',\n' + r for r in rows) + rest
    json.loads(s); path.write_text(s)


def main():
    places = [lodge(), wagon()]
    out = dict(note='Authoring/places.py writes this; Server/export_map.py and Mod/Places.cs read it.', places=[], colliders=[], meshes=[], flat=[])
    for P in places:
        parts = []
        for m, p in sorted(P.shape.parts.items()):
            parts.append(dict(material=m, vertices=p['v'], normals=p['n'], uv=p['uv'], triangles=p['t']))
        tris = sum(len(p['triangles']) for p in parts)
        allv = [v for p in parts for v in p['vertices']]
        lo = [min(v[i] for v in allv) for i in range(3)]; hi = [max(v[i] for v in allv) for i in range(3)]
        out['places'].append(dict(id=P.id, title=P.title, centre=r3([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2]),
                                  radius=round(max(hi[0] - lo[0], hi[2] - lo[2]) / 2 + .5, 2), parts=parts, glows=P.glows, smoke=P.smoke,
                                  sounds=P.sounds, notes=P.notes, fire=P.fire, door=P.door, lantern=P.lantern,
                                  meshes=[m['name'] for m in P.meshes]))
        out['colliders'] += P.colliders; out['meshes'] += P.meshes
        if P.flat: out['flat'].append(P.flat)
        print(P.id, len(parts), 'materials', tris, 'triangles', len(P.colliders), 'boxes', len(P.meshes), 'meshes', 'bounds', r3(lo), r3(hi))
        print('  fire', P.fire, 'door', P.door, 'lantern', P.lantern)
        F = P.F
        for kind, at, size, mass, turn in P.loose:
            print('  loose', kind, r3(F.p([at[0], at[1] or 0, at[2]])), size, mass, turn)
    write_props(places)
    write_layout(places)
    OUT.parent.mkdir(exist_ok=True)
    OUT.write_text(json.dumps(out, separators=(',', ':'), ensure_ascii=False) + '\n')
    print('wrote', OUT, OUT.stat().st_size, 'bytes')


if __name__ == '__main__':
    main()
