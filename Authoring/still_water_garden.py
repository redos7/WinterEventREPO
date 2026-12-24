"""The garden on the far side of the ice, with its evening baked into the vertices.

    blender --background --factory-startup --python Authoring/still_water_garden.py

Everything is in its own upright metres (x, height, z; the station lies towards -z), triangles face numerically by
cross(b-a, c-a) as Unity's do. Light is cast here once: the sky by its colour in each direction, the lamps with their
shadows (`-- draft`: a quick one). Mod/StillWater/garden.bin holds the meshes and a small map of the light on the ground for the grass.
"""
import gzip, json, math, random, struct, sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
PLAN = json.loads((ROOT / 'Server/data/still_water.json').read_text())
dice = random.Random(20)


def lerp(a, b, t): return a + (b - a) * t
def mix(a, b, t): return tuple(lerp(x, y, t) for x, y in zip(a, b))


# What a surface is made of: the shader draws its grain (StillLand.shader).
PLAIN, WOODX, WOODY, WOODZ, ROCK, SOIL, LEAFY, BARKY, CLOTH = range(9)


class Part:
    """Polygons with a colour, how much they glow and how much the wind moves them."""
    def __init__(self, name, shade=True, both=False, solid=True):
        self.name, self.shade, self.both, self.solid = name, shade, both, solid
        self.v, self.n, self.c, self.g, self.s, self.t, self.k = [], [], [], [], [], [], []
        self.kind = PLAIN

    def tri(self, a, b, c, col, glow=0, sway=(0, 0, 0), phase=0, normals=None):
        k = len(self.v)
        n = (Vector(b) - Vector(a)).cross(Vector(c) - Vector(a))
        n = n.normalized() if n.length > 1e-9 else Vector((0, 1, 0))
        for i, p in enumerate((a, b, c)):
            self.v.append(Vector(p)); self.n.append(Vector(normals[i]).normalized() if normals else n)
            self.c.append(col[i] if isinstance(col[0], (tuple, list)) else col); self.g.append(glow); self.s.append((sway[i], phase)); self.k.append(self.kind)
        self.t.append((k, k + 1, k + 2))

    def quad(self, a, b, c, d, col, glow=0, cut=1, sway=(0, 0, 0, 0), phase=0):
        """a b c d round the face; cut into cut x cut for the light."""
        A, B, C, D = map(Vector, (a, b, c, d))
        def at(u, w): return A.lerp(B, u).lerp(D.lerp(C, u), w)
        nu = cut if isinstance(cut, int) else cut[0]; nw = cut if isinstance(cut, int) else cut[1]
        for i in range(nu):
            for j in range(nw):
                p, q, r, s = at(i / nu, j / nw), at((i + 1) / nu, j / nw), at((i + 1) / nu, (j + 1) / nw), at(i / nu, (j + 1) / nw)
                if nu == nw == 1:
                    self.tri(p, q, r, col, glow, (sway[0], sway[1], sway[2]), phase); self.tri(p, r, s, col, glow, (sway[0], sway[2], sway[3]), phase)
                else:
                    self.tri(p, q, r, col, glow); self.tri(p, r, s, col, glow)

    def box(self, x, y, z, w, h, d, col, yaw=0, glow=0, cut=1, pitch=0, skip=''):
        """Centre and size."""
        cy, sy = math.cos(yaw), math.sin(yaw); cp, sp = math.cos(pitch), math.sin(pitch)
        def P(a, b, c):
            a, b, c = a * w / 2, b * h / 2, c * d / 2
            b, c = b * cp - c * sp, b * sp + c * cp
            return (x + a * cy + c * sy, y + b, z - a * sy + c * cy)
        faces = {'u': [(-1, 1, -1), (-1, 1, 1), (1, 1, 1), (1, 1, -1)], 'd': [(-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1)],
                 'f': [(-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)], 'b': [(-1, -1, -1), (-1, 1, -1), (1, 1, -1), (1, -1, -1)],
                 'l': [(-1, -1, -1), (-1, -1, 1), (-1, 1, 1), (-1, 1, -1)], 'r': [(1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)]}
        was = self.kind
        if was == PLAIN and max(w, h, d) > .09:
            if col[0] > col[1] * 1.3 and col[1] > col[2] * 1.15 and col[2] < .22 and not glow:   # timber: the grain runs along it
                long = (w, h, d).index(max(w, h, d)); turned = abs(sy) > .7; self.kind = WOODY if long == 1 else WOODX if (long == 0) != turned else WOODZ
            elif max(col) - min(col) < .09 and .2 < col[0] < .6: self.kind = ROCK
        for key, f in faces.items():
            if key not in skip: self.quad(*[P(*q) for q in f], col, glow, cut)
        self.kind = was

    def lathe(self, x, y, z, rings, sides, col, glow=0, squash=1, cap=True, smooth=True, bend=None):
        """rings: (height, radius) from below up."""
        def P(j, i):
            h, r = rings[j]; a = 2 * math.pi * i / sides
            bx, bz = bend(h) if bend else (0, 0)
            return Vector((x + bx + r * math.cos(a), y + h, z + bz + r * math.sin(a) * squash))
        for j in range(len(rings) - 1):
            colour = col[j] if isinstance(col, list) else col
            for i in range(sides):
                a, b, c, d = P(j, i), P(j, i + 1), P(j + 1, i + 1), P(j + 1, i)
                h0, r0 = rings[j]; h1, r1 = rings[j + 1]; slope = (r0 - r1) / max(1e-4, abs(h1 - h0)) * (1 if h1 >= h0 else -1)
                def N(k): t = 2 * math.pi * k / sides; return (math.cos(t), slope, math.sin(t))
                if r1 > 1e-5: self.tri(a, d, c, colour, glow, normals=(N(i), N(i), N(i + 1)) if smooth else None)
                if r0 > 1e-5: self.tri(a, c, b, colour, glow, normals=(N(i), N(i + 1), N(i + 1)) if smooth else None)
        if cap and rings[-1][1] > 1e-5:
            top = Vector((x, y + rings[-1][0], z)) + (Vector((bend(rings[-1][0])[0], 0, bend(rings[-1][0])[1])) if bend else Vector())
            colour = col[-1] if isinstance(col, list) else col
            for i in range(sides): self.tri(top, P(len(rings) - 1, i + 1), P(len(rings) - 1, i), colour, glow)

    def rod(self, a, b, r, col, sides=5, glow=0, r2=None):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.cross(Vector((0, 1, 0)))
        u = u.normalized() if u.length > .01 else Vector((1, 0, 0)); w = d.cross(u); r2 = r if r2 is None else r2
        def P(e, i, q): t = 2 * math.pi * i / sides; return e + (u * math.cos(t) + w * math.sin(t)) * q
        for i in range(sides):
            p, q, s, t = P(a, i, r), P(a, i + 1, r), P(b, i + 1, r2), P(b, i, r2)
            N = lambda k: (u * math.cos(2 * math.pi * k / sides) + w * math.sin(2 * math.pi * k / sides)); ni, nj = N(i), N(i + 1)
            for f, m in (((p, q, s), (ni, nj, nj)), ((p, s, t), (ni, nj, ni))):
                n = (f[1] - f[0]).cross(f[2] - f[0]); mid = (f[0] + f[1] + f[2]) / 3 - a; mid -= d * mid.dot(d)
                if n.dot(mid) > 0: self.tri(*f, col, glow, normals=m)
                else: self.tri(f[0], f[2], f[1], col, glow, normals=(m[0], m[2], m[1]))

    def ball(self, x, y, z, rx, ry, rz, col, rough=0, sides=8, rows=5, glow=0, seed=0, sway=0, phase=0, smooth=None):
        r = random.Random(seed); bump = {}
        def P(j, i):
            i %= sides; key = (j, i if 0 < j < rows else 0)
            if key not in bump: bump[key] = 1 + rough * (r.random() * 2 - 1)
            a, b = 2 * math.pi * i / sides + (j % 2) * math.pi / sides, math.pi * j / rows - math.pi / 2; k = bump[key]
            return Vector((x + rx * k * math.cos(b) * math.cos(a), y + ry * k * math.sin(b), z + rz * k * math.cos(b) * math.sin(a)))
        for j in range(rows):
            for i in range(sides):
                a, b, c, d = P(j, i), P(j, i + 1), P(j + 1, i + 1), P(j + 1, i)
                shade = (.72 + .28 * (j + .5) / rows)
                co = tuple(q * shade for q in col)
                o = Vector((x, y, z)); m = (lambda q: Vector(((q.x - x) / rx ** 2, (q.y - y) / ry ** 2, (q.z - z) / rz ** 2))) if smooth or smooth is None and rough < .15 else None
                if j < rows - 1: self.tri(a, d, c, co, glow, (sway,) * 3, phase, m and (m(a), m(d), m(c)))
                if j > 0: self.tri(a, c, b, co, glow, (sway,) * 3, phase, m and (m(a), m(c), m(b)))

    def leaf(self, at, way, long, wide, col, sway=0, phase=0, normal=None):
        """One leaf from its stalk: folded along the rib, darker at the root."""
        at, way = Vector(at), Vector(way).normalized(); r = dice.random() * 6.28; side = way.cross(Vector((math.cos(r) * .5, 1, math.sin(r) * .5)))
        side = side.normalized() if side.length > .05 else Vector((1, 0, 0)); up = side.cross(way); n = Vector(normal).normalized() if normal is not None else up if up.y > 0 else -up
        tip, left, right = at + way * long, at + way * long * .42 + side * wide + up * wide * .35, at + way * long * .42 - side * wide + up * wide * .35; low = tuple(c * .74 for c in col); s = (sway * .8, sway, sway * 1.15)
        self.tri(at, left, tip, (low, col, tuple(c * 1.12 for c in col)), 0, s, phase, (n, n, n)); self.tri(at, tip, right, (low, tuple(c * 1.02 for c in col), tuple(c * .90 for c in col)), 0, (s[0], s[2], s[1]), phase, (n, n, n))

    def leaves(self, x, y, z, rx, ry, rz, count, size, cols, sway=1, seed=0, down=.55):
        """Leaves on the outside of a crown, lit as the crown is and a little by how each hangs."""
        r = random.Random(seed)
        for k in range(count):
            u = 1 - (1 + down) * r.random(); a = 2 * math.pi * r.random(); q = math.sqrt(max(0, 1 - u * u)); d = Vector((q * math.cos(a), u, q * math.sin(a)))
            deep = .84 + .28 * r.random(); p = Vector((x + d.x * rx * deep, y + d.y * ry * deep, z + d.z * rz * deep))
            way = (d * .5 + Vector((r.uniform(-1, 1), r.uniform(-.9, .45), r.uniform(-1, 1)))).normalized(); s = size * (.75 + .55 * r.random())
            col = mix(cols[0], cols[1], r.random() ** 1.2); col = tuple(c * (.62 + .42 * (u + 1) / 2) * (.72 + .28 * (deep - .84) / .28 + .1) for c in col)
            self.leaf(p, way, s, s * .30, col, sway, r.random(), (d + Vector((r.uniform(-.35, .35), r.uniform(-.1, .5), r.uniform(-.35, .35)))))


# ---------------------------------------------------------------- the ground, as the world has it
P, F = [Vector(p) for p in PLAN['points']], PLAN['faces']
bank = BVHTree.FromPolygons(P, [tuple(f) for f in F])
def ground(x, z):
    hit = bank.ray_cast(Vector((x, 9, z)), Vector((0, -1, 0)))
    return hit[0].y if hit[0] else .3
AROUND = 64
shore = [(P[2 * AROUND + i].x, P[2 * AROUND + i].z) for i in range(AROUND)]
def water(x, z):
    """Metres outside the water's edge (less than nought: in it)."""
    a = math.atan2(z, x); u = (a % (2 * math.pi)) / (2 * math.pi) * AROUND
    angles = [math.atan2(s[1], s[0]) % (2 * math.pi) for s in shore]
    i = min(range(AROUND), key=lambda k: abs((angles[k] - a % (2 * math.pi) + math.pi) % (2 * math.pi) - math.pi))
    return math.hypot(x, z) - math.hypot(*shore[i])

solid = ground
def ground(x, z):
    """To look at, the bank goes on down under the water; what is solid ends just below it (still_water_plan.py)."""
    d = water(x, z)
    return solid(x, z) if d > 0 else max(-.4, .5 * d - .02)

GRASS, GRASS2, EARTH = (.17, .30, .085), (.27, .39, .11), (.30, .225, .14)
STONE, STONE2, MOSS = (.50, .43, .345), (.38, .335, .285), (.13, .17, .07)
WOOD, WOOD2, BARK = (.27, .145, .075), (.42, .245, .125), (.22, .155, .105)
CREAM, SLATE, IRON, BRASS = (.72, .60, .44), (.12, .145, .19), (.05, .05, .06), (.72, .48, .17)
PANE, PAPER = (1.0, .56, .20), (1.0, .66, .32)
LEAF, LEAF2, HEDGE, HEDGE2 = (.17, .32, .085), (.31, .46, .135), (.10, .21, .065), (.18, .31, .095)
parts, lamps = [], []          # lamps: x h z, colour, reach
def part(*a, **k): p = Part(*a, **k); parts.append(p); return p

HX, HZ = PLAN['hedge']
def terrace(x, z): return 4.1 < abs(x) < 13.2 and -14.4 < z < -8.1 and not (x < -10.4 and z < -8)
def path(x, z):
    """How much of a trodden path is here: round the pond, up to the doors, out to the jetty."""
    d = water(x, z); wobble = .25 * math.sin(x * 1.3) + .2 * math.sin(z * 1.7 + 1)
    ring = math.exp(-((d - 1.9 + wobble * .5) / .55) ** 2)
    door = math.exp(-((x + wobble * .3) / .85) ** 2) * (1 if -8.6 < z < -5 else 0)
    jetty = math.exp(-((x + wobble * .3) / .7) ** 2) * (1 if 6.4 < z < 9 else 0)
    return min(1, max(ring * .75, door, jetty))
# Somebody else's corner by the station's door: nothing tall there.
def kept(x, z): return math.hypot(x - 3.1, z + 7.35) < 1.15

lawn = part('Lawn'); lawn.kind = SOIL
N = 124; S = 34.8
def lawnpoint(i, j): return -S / 2 + S * i / N, -S / 2 + S * j / N
def lawncolour(x, z):
    if terrace(x, z): return None
    n = .5 + .5 * math.sin(x * .9 + 1.3 * math.sin(z * .7)) * math.sin(z * 1.1 + x * .3)
    c = mix(GRASS, GRASS2, n); c = mix(c, EARTH, path(x, z) * .8); d = water(x, z)
    c = mix(c, (.12, .11, .07), max(0, min(1, 1 - d / .45)))
    return mix(c, (.004, .008, .014), max(0, min(1, (-d - .08) / .30)))      # the bed goes out of sight before it ends
near = {}
for i in range(N):
    for j in range(N):
        cells = [lawnpoint(i, j), lawnpoint(i, j + 1), lawnpoint(i + 1, j + 1), lawnpoint(i + 1, j)]
        if all((c[0] / HX) ** 2 + (c[1] / HZ) ** 2 > 1.35 for c in cells): continue
        for c in cells:
            if c not in near: near[c] = water(*c)
        if all(near[c] < -.45 for c in cells) or all(abs(c[0]) < 4.0 and -14.3 < c[1] < -8.35 or abs(c[0]) < 13.4 and c[1] < -14.45 for c in cells): continue
        q = [Vector((x, ground(x, z), z)) for x, z in cells]; cols = [lawncolour(x, z) or MOSS for x, z in cells]
        def nrm(x, z): e = .25; return Vector((ground(x - e, z) - ground(x + e, z), 2 * e, ground(x, z - e) - ground(x, z + e))).normalized()
        ns = [nrm(x, z) for x, z in cells]
        lawn.tri(q[0], q[1], q[2], (cols[0], cols[1], cols[2]), normals=(ns[0], ns[1], ns[2])); lawn.tri(q[0], q[2], q[3], (cols[0], cols[2], cols[3]), normals=(ns[0], ns[2], ns[3]))

# ---- stones: the terrace, round the water, the steps
stones = part('Stones'); stones.kind = ROCK
def slab(x, y, z, w, d, h, col, yaw=0, bevel=.022):
    """A paving stone with a worn edge; y: its top."""
    c, s = math.cos(yaw), math.sin(yaw)
    def P(a, b, e): return Vector((x + a * c + b * s, y + e, z - a * s + b * c))
    r = [(-1, -1), (-1, 1), (1, 1), (1, -1)]
    top = [P(a * (w / 2 - bevel), b * (d / 2 - bevel), dice.uniform(-.004, .004)) for a, b in r]; rim = [P(a * w / 2, b * d / 2, -bevel) for a, b in r]; low = [P(a * w / 2, b * d / 2, -h) for a, b in r]
    stones.quad(*top, col, cut=2)
    for k in range(4):
        n = (k + 1) % 4; stones.quad(top[n], top[k], rim[k], rim[n], tuple(q * 1.22 for q in col)); stones.quad(rim[n], rim[k], low[k], low[n], tuple(q * .6 for q in col))
def cobble(x, z, r, col, sides=7, seed=0, lift=.03):
    """A flat irregular stone let into the ground."""
    q = random.Random(seed); y = ground(x, z) + lift; k = [r * q.uniform(.78, 1.12) for _ in range(sides)]; t = q.uniform(0, 6)
    def P(i, f, e): a = t + math.tau * i / sides; return Vector((x + k[i % sides] * f * math.cos(a), y + e, z + k[i % sides] * f * math.sin(a)))
    for i in range(sides):
        stones.tri(Vector((x, y + .004, z)), P(i + 1, .86, 0), P(i, .86, 0), col); stones.quad(P(i, .86, 0), P(i + 1, .86, 0), P(i + 1, 1, -.028), P(i, 1, -.028), tuple(c * 1.15 for c in col)); stones.quad(P(i, 1, -.028), P(i + 1, 1, -.028), P(i + 1, 1.02, -.09), P(i, 1.02, -.09), tuple(c * .6 for c in col))
for side in (-1, 1):
    x = 4.16
    far_x = 10.5 if side < 0 else 13.05
    # Courses of one width; the joints are moss, not holes.
    while x < far_x - .2:
        w = min(dice.uniform(.8, 1.2), far_x - x); w = far_x - x if far_x - x - w < .45 else w; z = -14.22
        while z < -8.3:
            d = min(dice.uniform(.7, 1.15), -8.18 - z); d = -8.18 - z if -8.18 - z - d < .4 else d; cx, cz = side * (x + w / 2), z + d / 2
            slab(cx, ground(cx, cz) + .05, cz, w - .035, d - .035, .10, mix(STONE, STONE2, dice.random()))
            z += d
        x += w
for k in range(70):
    a = 2 * math.pi * k / 70 + dice.uniform(-.03, .03)
    b = min(range(AROUND), key=lambda q: abs((math.atan2(shore[q][1], shore[q][0]) - a + math.pi) % (2 * math.pi) - math.pi)); r = math.hypot(*shore[b]) + dice.uniform(.02, .3)
    x, z = r * math.cos(a), r * math.sin(a)
    if abs(x) < 1.1 and z > 0 or abs(x) < .7 and z < 0 or dice.random() < .2: continue
    s = dice.uniform(.12, .34); stones.ball(x, ground(x, z) + s * .1, z, s * 1.3, s * .7, s, mix(STONE2, (.24, .27, .24), dice.random()), .16, 9, 6, seed=k, smooth=True)
    if dice.random() < .5: stones.ball(x + s * .9, ground(x, z) + .03, z + s * .5, s * .5, s * .32, s * .45, mix(STONE, MOSS, dice.random() * .6), .18, 7, 4, seed=k + 200, smooth=True)
for x, z, s in ((-9.6, 6.9, .7), (-9.0, 7.7, .42), (10.2, 4.0, .6), (4.4, 7.7, .45), (12.6, -1.4, .55)):
    stones.ball(x, ground(x, z) + s * .2, z, s * 1.2, s * .75, s, STONE2, .13, 12, 8, seed=int(x * 9), smooth=True)
    stones.ball(x + .1, ground(x, z) + s * .62, z, s * .8, s * .36, s * .7, mix(MOSS, GRASS, .5), .16, 10, 5, seed=int(x * 7), smooth=True)
# The trodden way round the water, stone by stone, and across to the doors and the jetty.
walk = 0
for k in range(58):
    a = math.tau * k / 58; b = min(range(AROUND), key=lambda q: abs((math.atan2(shore[q][1], shore[q][0]) - a + math.pi) % (2 * math.pi) - math.pi))
    x0, z0 = math.cos(a), math.sin(a); wob = .25 * math.sin(x0 * 11) * .5; r = math.hypot(*shore[b]) + 1.9 - wob + dice.uniform(-.16, .16); x, z = r * x0, r * z0
    if kept(x, z) or any(math.hypot(x - q[0], z - q[1]) < .4 for q in PLAN['lamps']) or any(math.hypot(x - q[0], z - q[1]) < 1. for q in PLAN['benches']): continue
    cobble(x, z, dice.uniform(.24, .36), mix(STONE, STONE2, dice.random()), dice.choice((6, 7, 8)), k)
for x, z in ((-.35, -5.6), (.3, -6.15), (-.3, -6.75), (-.35, 7.75), (.32, 7.7), (.0, 8.35), (.45, 8.85), (-.5, 8.95)): cobble(x, z, dice.uniform(.27, .38), mix(STONE, STONE2, dice.random()), 7, int(x * 99 + z * 7))
slab(0, ground(0, -7.9) + .10, -7.75, 2.7, 1.0, .2, STONE); slab(0, ground(0, -8.1) + .22, -8.1, 2.1, .55, .24, STONE)
slab(0, .345, 7.42, 1.62, .46, .3, mix(STONE, STONE2, .3))    # the jetty begins on a stone

# ---- the station
house = part('Station'); glazing = part('Glazing', shade=False, both=True, solid=False); drapes = part('Curtains', both=True)
BASE = .30
def flowerbox(x0, x1, y, z, face, along, seed):
    """A painted box of geraniums under a window."""
    r = random.Random(seed); m, w = (x0 + x1) / 2, x1 - x0
    def at(a, o): return (a, z + face * o) if along == 'x' else (z + face * o, a)
    X, Z = at(m, .2); house.box(X, y, Z, w if along == 'x' else .2, .17, .2 if along == 'x' else w, (.20, .30, .30)); house.box(X, y + .085, Z, w + .03 if along == 'x' else .23, .022, .23 if along == 'x' else w + .03, CREAM)
    for q in range(int(w * 9)):
        a = r.uniform(x0 + .05, x1 - .05); X, Z = at(a, r.uniform(.12, .32)); h = r.uniform(.06, .2)
        for e in range(5): t = r.uniform(0, 6.28); L = r.uniform(.05, .09); bloom.leaf((X, y + .08 + h * .4, Z), (math.cos(t), r.uniform(.1, .9), math.sin(t)), L * 1.05, L * .42, mix(HEDGE, LEAF, r.random()), .25, r.random())
        if r.random() < .8:
            col = r.choice([(.86, .16, .16), (.90, .34, .40), (.92, .80, .74), (.86, .20, .20)]); bloom.ball(X, y + .1 + h, Z, .052, .042, .052, col, .28, 6, 4, seed=q, sway=.25)
def pane(q, tint=(.085, .045, .014), sheen=1):
    """The glass itself only adds: the lamp-warmth in it, and a slanting gleam of the sky."""
    a, b, c, d = map(Vector, q); n = 5
    for i in range(n):
        u, w = i / n, (i + 1) / n
        def P(s, t): return a.lerp(b, s).lerp(d.lerp(c, s), t)
        def T(s, t): k = sheen * max(0, 1 - abs((s - t * .45 - .12) * 5.5)) + .6 * sheen * max(0, 1 - abs((s - t * .45 - .48) * 11)); return tuple(e + k * f for e, f in zip(tint, (.075, .060, .085)))
        for j in range(2):
            y0, y1 = j / 2, (j + 1) / 2; glazing.tri(P(u, y0), P(w, y0), P(w, y1), (T(u, y0), T(w, y0), T(w, y1)), 1); glazing.tri(P(u, y0), P(w, y1), P(u, y1), (T(u, y0), T(w, y1), T(u, y1)), 1)
def wall(x0, x1, z, low, high, bays, face=1, along='x', door=(), cloth=(.62, .16, .13)):
    """Timber frames with a lit room behind them. face: which way it looks."""
    step = (x1 - x0) / bays
    def B(a, y, off, w, h, d, col, cut=1):
        if along == 'x': house.box(a, y, z + face * off, w, h, d, col, cut=cut)
        else: house.box(z + face * off, y, a, d, h, w, col, cut=cut)
    def at(a, y, off): return Vector((a, y, z + face * off)) if along == 'x' else Vector((z + face * off, y, a))
    # Below the glass: boards in panels. Above: a beam with a moulding.
    B((x0 + x1) / 2, (BASE + low) / 2, .0, x1 - x0, low - BASE, .14, WOOD, (bays * 2, 1)); B((x0 + x1) / 2, high + .16, .04, x1 - x0 + .2, .34, .24, WOOD2, (bays * 2, 1)); B((x0 + x1) / 2, high + .02, .10, x1 - x0 + .2, .045, .22, mix(WOOD2, CREAM, .35), (bays * 2, 1))
    B((x0 + x1) / 2, high - .55, .06, x1 - x0, .06, .1, WOOD2); B((x0 + x1) / 2, BASE + .06, .07, x1 - x0, .12, .06, WOOD2, (bays * 2, 1))
    for k in range(bays + 1): B(x0 + k * step, (BASE + high) / 2, .05, .17, high - BASE, .2, WOOD2, (1, 4)); B(x0 + k * step, high - .12, .10, .23, .05, .2, mix(WOOD2, CREAM, .3)); B(x0 + k * step, BASE + .08, .09, .23, .16, .2, mix(WOOD2, CREAM, .15))
    for k in range(bays):
        a, b = x0 + k * step + .08, x0 + (k + 1) * step - .08; m = (a + b) / 2; bottom = BASE + .5 if k in door else low
        f = [at(a, bottom, .01), at(b, bottom, .01), at(b, high, .01), at(a, high, .01)]; pane(f)
        for t in (1 / 3, 2 / 3): B(lerp(a, b, t), (bottom + high) / 2, .03, .038, high - bottom, .06, WOOD2)
        for t in (.36, .68): B(m, lerp(bottom, high, t), .03, b - a, .034, .05, WOOD2)
        if k in door:
            B(m, BASE + .25, .03, b - a, .5, .07, WOOD2); B(m, (BASE + high) / 2, .06, .09, high - BASE, .1, WOOD2)
            for s in (-1, 1): B(m + s * .30, BASE + .26, .075, .38, .32, .02, WOOD); B(m + s * .12, 1.28, .12, .028, .26, .05, BRASS)
        else:
            B(m, low, .07, b - a, .045, .2, mix(WOOD2, CREAM, .35), (3, 1))
            for s in (-1, 1): B(m + s * (b - a) * .25, (BASE + low) / 2 + .03, .075, (b - a) * .42, (low - BASE) * .56, .02, mix(WOOD, WOOD2, .55))
            if dice.random() < .8: flowerbox(a + .06, b - .06, low - .09, z, face, along, int(m * 31 + z * 7))
        # Curtains within, drawn aside and tied; a pelmet above.
        for s in (-1, 1):
            e = a if s < 0 else b; n = 7
            for i in range(n):
                def C(q, y): full = .34 if y > 2.0 else .34 - .20 * math.sin((min(y, 2.0) - low) / (2.0 - low) * math.pi); return at(e - s * full * q / n * (b - a) / 1.45, y, -.13 - .035 * (q % 2))
                hs = [bottom + .02, 1.35, 1.75, 2.2, high]
                for g in range(4): drapes.quad(C(i, hs[g]), C(i + 1, hs[g]), C(i + 1, hs[g + 1]), C(i, hs[g + 1]), tuple(q * (.8 + .4 * (i % 2)) for q in cloth))
        for i in range(9):
            u, w = lerp(a, b, i / 9), lerp(a, b, (i + 1) / 9); drop = lambda q: high - .20 - .07 * abs(math.sin(q * math.pi * 1.5)); drapes.quad(at(u, drop(i), -.10), at(w, drop(i + 1), -.10), at(w, high, -.10), at(u, high, -.10), tuple(q * .9 for q in cloth))
bloom = part('Flowers', both=True)
wall(-4.1, 4.1, -8.3, 1.0, 3.05, 5, 1, 'x', door=(2,))
wall(-14.3, -8.3, 4.1, 1.0, 3.05, 4, 1, 'z'); wall(-14.3, -8.3, -4.1, 1.0, 3.05, 4, -1, 'z')
wall(4.1, 13.1, -14.3, 1.0, 2.9, 6, cloth=(.70, .52, .30)); wall(-13.1, -4.1, -14.3, 1.0, 2.9, 6, cloth=(.70, .52, .30))
house.box(0, 0, -11.3, 8.6, .6, 6.4, STONE, cut=(8, 1)); house.box(0, 0, -18.3, 26.6, .6, 8.3, STONE, cut=(16, 1))
def tiles(a, b, c, d, rows, cols):
    """A roof slope from the eave a-b up to the ridge d-c, in courses."""
    A, B, C, D = map(Vector, (a, b, c, d)); n = (B - A).cross(D - A).normalized()
    for r in range(rows):
        for k in range(cols):
            def at(u, w): return A.lerp(B, u).lerp(D.lerp(C, u), w)
            o = .5 / cols if r % 2 else 0; lift = n * .05; tone = mix(SLATE, (.22, .19, .23), dice.random()); tone = mix(tone, (.20, .24, .15), .35 * (dice.random() < .12))
            u0, u1 = max(0, k / cols - o), min(1, (k + 1) / cols - o)
            p, q, s, t = at(u0, r / rows) + lift, at(u1, r / rows) + lift, at(u1, (r + 1) / rows), at(u0, (r + 1) / rows)
            house.quad(p, q, s, t, tone); house.quad(at(u0, r / rows), at(u1, r / rows), q, p, tuple(c * .55 for c in tone))
            if r % 2 and k == cols - 1: p, q, s, t = at(u1, r / rows) + lift, at(1, r / rows) + lift, at(1, (r + 1) / rows), at(u1, (r + 1) / rows); house.quad(p, q, s, t, tone)
E = 3.42
tiles((4.75, E, -7.6), (4.75, E, -14.6), (0, 5.35, -14.6), (0, 5.35, -7.6), 9, 13); tiles((-4.75, E, -14.6), (-4.75, E, -7.6), (0, 5.35, -7.6), (0, 5.35, -14.6), 9, 13)
house.quad((4.7, E - .04, -7.62), (0, 5.28, -7.62), (0, 5.28, -14.5), (4.7, E - .04, -14.5), WOOD, cut=3); house.quad((-4.7, E - .04, -14.5), (0, 5.28, -14.5), (0, 5.28, -7.62), (-4.7, E - .04, -7.62), WOOD, cut=3)
# The gable: boards in two tones about the clock.
for k in range(18):
    a, b = -4.2 + 8.4 * k / 18, -4.2 + 8.4 * (k + 1) / 18; top = lambda x: E - .1 + 1.88 * (1 - abs(x) / 4.2)
    house.quad((a, E - .1, -8.24), (b - .02, E - .1, -8.24), (b - .02, top(b - .02), -8.24), (a, top(a), -8.24), mix(CREAM, (.60, .48, .34), .5 * (k % 2)), cut=(1, 2))
house.tri((-4.2, E - .1, -8.26), (4.2, E - .1, -8.26), (0, 5.2, -8.26), WOOD)
for s in (-1, 1): house.rod((s * 4.85, E, -7.58), (0, 5.42, -7.58), .085, WOOD2, 8); house.rod((s * 2.5, E - .05, -8.15), (s * .9, 4.6, -8.15), .05, WOOD2, 8); house.rod((s * 4.85, E, -7.5), (0, 5.42, -7.5), .03, CREAM, 6)
house.box(0, E - .06, -7.62, 9.5, .12, .10, WOOD2, cut=(8, 1))
for s in range(-6, 7): x = s * .72; house.rod((x, E - .10, -7.6), (x, E - .10, -8.2), .035, WOOD2, 5)
for a, b in ((4.1, 13.5), (-13.5, -4.1)):
    tiles((a, 3.25, -13.7), (b, 3.25, -13.7), (b, 5.0, -18.3), (a, 5.0, -18.3), 9, 16); house.box((a + b) / 2, 3.2, -13.72, b - a, .1, .1, WOOD2, cut=(8, 1))
    house.quad((a, 3.2, -14.3), (b, 3.2, -14.3), (b, 3.2, -13.7), (a, 3.2, -13.7), WOOD, cut=(8, 1))
    for q in range(14): x = lerp(a + .2, b - .2, q / 13); house.rod((x, 3.15, -13.75), (x, 3.15, -14.25), .032, WOOD2, 5)
    for q in range(12): x = lerp(a + .3, b - .3, q / 11); house.rod((x, 3.255, -13.66), (x + .0, 3.255, -13.6), .055, IRON, 6)   # gutter heads

# ---- the rooms behind the glass. Nobody can go in; somebody is having a good evening there all the same.
rooms = part('Rooms')
WALLP, WAIN, FLOORB = (.64, .42, .25), (.33, .185, .10), (.42, .25, .13)
def plain(q, col, cut=1): rooms.quad(*q, col, cut=cut)
def room(x0, x1, z0, z1, top, stripe=True):
    n = int((z1 - z0) / .24)
    for k in range(n): a, b = lerp(z0, z1, k / n), lerp(z0, z1, (k + 1) / n); plain([(x0, BASE + .02, a), (x0, BASE + .02, b), (x1, BASE + .02, b), (x1, BASE + .02, a)], tuple(c * dice.uniform(.82, 1.1) for c in FLOORB), (8, 1))
    plain([(x0, top, z0), (x1, top, z0), (x1, top, z1), (x0, top, z1)], (.60, .47, .33), 6)
    n = int((x1 - x0) / .28)
    for k in range(n):
        a, b = lerp(x0, x1, k / n), lerp(x0, x1, (k + 1) / n); plain([(a, 1.15, z0), (b, 1.15, z0), (b, top, z0), (a, top, z0)], WALLP if k % 2 or not stripe else mix(WALLP, (.72, .54, .33), .6), (1, 4))
    rooms.box((x0 + x1) / 2, BASE + .43, z0 + .02, x1 - x0, .84, .04, WAIN, cut=(10, 2)); rooms.box((x0 + x1) / 2, 1.17, z0 + .04, x1 - x0, .06, .08, WOOD2, cut=(10, 1))
    for k in range(int((x1 - x0) / .62)): x = x0 + .31 + k * .62; rooms.box(x, BASE + .44, z0 + .045, .48, .58, .02, mix(WAIN, WOOD2, .45))
room(-4.0, 4.0, -14.15, -8.42, 3.04)
for a, b in ((4.2, 13.0), (-13.0, -4.2)): room(a, b, -17.0, -14.42, 2.9)
def picture(x, y, z, w, h, seed):
    r = random.Random(seed); rooms.box(x, y, z, w + .09, h + .09, .05, BRASS); rooms.box(x, y, z + .02, w, h, .03, r.choice([(.20, .34, .42), (.26, .36, .22), (.55, .34, .20)]))
    rooms.box(x, y - h * .22, z + .03, w * .98, h * .5, .02, r.choice([(.16, .26, .14), (.40, .30, .16), (.30, .20, .28)])); rooms.ball(x + w * .2, y + h * .22, z + .04, h * .1, h * .1, .01, (.96, .80, .48), 0, 8, 4)
def bookcase(x, z, w, h):
    rooms.box(x, BASE + h / 2, z - .02, w, h, .04, WAIN)
    for s in (-1, 1): rooms.box(x + s * w / 2, BASE + h / 2, z + .12, .05, h, .3, WOOD2)
    n = int(h / .36)
    for j in range(n + 1): rooms.box(x, BASE + .04 + j * (h - .08) / n, z + .12, w, .035, .3, WOOD2)
    for j in range(n):
        a = x - w / 2 + .06; y = BASE + .06 + j * (h - .08) / n
        while a < x + w / 2 - .1:
            t = dice.uniform(.03, .07); q = dice.uniform(.18, .28)
            if dice.random() < .88: rooms.box(a + t / 2, y + q / 2, z + .14, t * .92, q, .18, dice.choice([(.52, .13, .11), (.13, .28, .26), (.62, .44, .18), (.20, .22, .40), (.60, .52, .40), (.34, .16, .10)]))
            elif dice.random() < .5: rooms.lathe(a + .06, y, z + .15, [(0, .04), (.08, .06), (.16, .03), (.19, .04)], 8, (.30, .46, .50)); t = .14
            a += t
def palm(x, z, h, p=None):
    p = p or rooms; g = BASE + .02; p.lathe(x, g, z, [(0, .15), (.26, .21), (.30, .22), (.30, .17)], 10, (.62, .30, .18)); r = random.Random(int(x * 91 + z * 13))
    for k in range(13):
        a = math.tau * k / 13 + r.uniform(-.2, .2); L = h * r.uniform(.6, .95); last = Vector((x, g + .3, z)); up = r.uniform(.5, 1.15)
        for i in range(1, 6): t = i / 5; q = Vector((x + math.cos(a) * L * .62 * t, g + .3 + L * (up * t - .72 * t * t), z + math.sin(a) * L * .62 * t)); w = .055 * math.sin(math.pi * min(.96, t * .85 + .1)); e = Vector((-math.sin(a), 0, math.cos(a))) * w; drapes.quad(last - e, last + e, q + e * .9, q - e * .9, mix(HEDGE, LEAF2, .3 + .4 * t)); last = q
def shade(x, y, z, r=.17, col=(1, .70, .34)): rooms.lathe(x, y, z, [(0, r), (.02, r * .98), (.17, r * .55)], 12, [tuple(c * .9 for c in col), col], .96, cap=True)
def light_at(x, y, z, much, reach): lamps.append((x, y, z, (1.0 * much, .60 * much, .29 * much), reach))
# the large room: a chandelier, a piano, books, tea for whoever comes
rooms.rod((0, 3.04, -11.3), (0, 2.62, -11.3), .018, BRASS, 6)
for k in range(8): a, b = math.tau * k / 8, math.tau * (k + 1) / 8; rooms.rod((.52 * math.cos(a), 2.50, -11.3 + .52 * math.sin(a)), (.52 * math.cos(b), 2.50, -11.3 + .52 * math.sin(b)), .018, BRASS, 5); rooms.rod((.52 * math.cos(a), 2.50, -11.3 + .52 * math.sin(a)), (0, 2.66, -11.3), .010, BRASS, 4); rooms.lathe(.52 * math.cos(a), 2.52, -11.3 + .52 * math.sin(a), [(0, .03), (.03, .06), (.12, .045), (.15, .01)], 7, (1, .80, .46), .98)
light_at(0, 2.45, -11.3, 2.6, 8.5); light_at(0, 1.9, -13.2, 1.1, 4.5)
for r, col in ((1.75, (.50, .13, .11)), (1.55, (.76, .60, .38)), (1.42, (.42, .10, .10)), (.75, (.70, .50, .24)), (.62, (.16, .26, .26))):
    for k in range(28): a, b = math.tau * k / 28, math.tau * (k + 1) / 28; y = BASE + .03 + (1.8 - r) * .004; rooms.tri((0, y, -11.3), (r * math.cos(b), y, -11.3 + r * math.sin(b)), (r * math.cos(a), y, -11.3 + r * math.sin(a)), col)
rooms.box(-2.3, BASE + .62, -13.80, 1.5, 1.24, .42, (.16, .075, .045), cut=(3, 3)); rooms.box(-2.3, BASE + .72, -13.48, 1.44, .06, .32, (.18, .085, .05)); rooms.box(-2.3, BASE + .765, -13.44, 1.34, .02, .20, (.90, .84, .72))
for k in range(25):
    if k % 7 not in (0, 3): rooms.box(-2.92 + k * .052, BASE + .785, -13.48, .026, .02, .11, (.03, .03, .03))
rooms.box(-2.3, BASE + 1.05, -13.56, .5, .28, .02, (.92, .86, .70)); shade(-2.85, BASE + 1.36, -13.8, .12); light_at(-2.75, BASE + 1.45, -13.45, .9, 2.8); rooms.lathe(-1.8, BASE + 1.24, -13.8, [(0, .05), (.12, .08), (.2, .04)], 8, (.62, .66, .60)); rooms.lathe(-2.3, BASE + .02, -12.95, [(0, .17), (.05, .05), (.42, .05), (.46, .2), (.52, .2)], 10, (.38, .10, .09))
bookcase(2.5, -14.08, 2.1, 2.2); picture(-.55, 2.05, -14.1, .9, .62, 3); picture(-3.5, 2.05, -14.1, .52, .62, 5); picture(-2.3, 2.15, -14.1, .8, .5, 6)
rooms.box(.75, BASE + .95, -13.95, .42, 1.9, .3, (.22, .11, .06), cut=(1, 3)); rooms.lathe(.75, BASE + 1.55, -13.79, [(0, .001), (.001, .15)], 3, CREAM)
for k in range(18): a, b = math.tau * k / 18, math.tau * (k + 1) / 18; rooms.tri((.75, BASE + 1.62, -13.785), (.75 + .15 * math.cos(b), BASE + 1.62 + .15 * math.sin(b), -13.785), (.75 + .15 * math.cos(a), BASE + 1.62 + .15 * math.sin(a), -13.785), (1, .90, .66), .7)
for x, z in ((3.35, -9.35), (-3.35, -9.35), (3.3, -12.0)):
    g = BASE + .02; rooms.lathe(x, g, z, [(0, .2), (.04, .18), (.06, .03), (.68, .03), (.70, .36), (.73, .36)], 14, [WOOD, WOOD, IRON, WOOD, (.86, .80, .68)]); shade(x, g + .92, z, .15); rooms.rod((x, g + .73, z), (x, g + .95, z), .014, BRASS, 5); light_at(x, g + 1.12, z, 1.0, 3.6)
    for q in range(2): a = 1.3 + math.pi * q + x; cx, cz = x + .62 * math.cos(a), z + .62 * math.sin(a); rooms.lathe(cx, g, cz, [(0, .16), (.42, .15), (.44, .19), (.48, .19)], 9, WOOD2); b = Vector((math.cos(a), 0, math.sin(a))); [rooms.rod(Vector((cx, g + .46, cz)) + b * .17 + Vector((-b.z, 0, b.x)) * s, Vector((cx, g + .92, cz)) + b * .22 + Vector((-b.z, 0, b.x)) * s, .014, WOOD2, 4) for s in (-.13, -.045, .045, .13)]; rooms.rod(Vector((cx, g + .92, cz)) + b * .22 + Vector((-b.z, 0, b.x)) * .16, Vector((cx, g + .92, cz)) + b * .22 - Vector((-b.z, 0, b.x)) * .16, .022, WOOD2, 5)
    for q in range(2): a = 2.2 + 2.6 * q + z; rooms.lathe(x + .2 * math.cos(a), g + .73, z + .2 * math.sin(a), [(0, .05), (.012, .055), (.014, .025), (.06, .04)], 8, (.94, .90, .82))
palm(-3.55, -13.4, 1.5); palm(3.6, -13.2, 1.35); palm(1.35, -8.95, .9)
# the gramophone by the front window; its record turns (Mod/StillWaterLife.cs)
gx, gz = -1.45, -9.2; rooms.box(gx, BASE + .36, gz, .5, .7, .44, (.26, .13, .07)); rooms.box(gx, BASE + .76, gz, .42, .12, .38, (.34, .17, .08)); rooms.lathe(gx, BASE + .82, gz, [(0, .155), (.012, .155)], 18, (.10, .09, .10))
last = Vector((gx + .12, BASE + .84, gz - .14)); horn = [(0, .02), (.12, .025), (.22, .04), (.31, .07), (.38, .125), (.43, .20), (.45, .245)]
for k in range(6):
    def H(j, i): t, r = horn[j]; c = Vector((gx + .12 - t * .32, BASE + .86 + t * 1.15, gz - .14 + t * .75)); d = Vector((-.25, .55, .8)).normalized(); u = d.cross(Vector((1, 0, 0))).normalized(); w = d.cross(u); a = math.tau * i / 10; return c + (u * math.cos(a) + w * math.sin(a)) * r
    for i in range(10): drapes.quad(H(k, i), H(k, i + 1), H(k + 1, i + 1), H(k + 1, i), BRASS if k < 4 else (.86, .60, .22))
# the wings: a long corridor with doors, lamps, luggage waiting for a train that has gone
for s in (-1, 1):
    for k in range(5):
        x = s * (5.0 + k * 1.75); light_at(x, 2.15, -15.6, 1.15, 4.2)
        if k % 2: rooms.box(x, BASE + .98, -16.93, .84, 1.96, .06, WOOD2, cut=(1, 3)); rooms.box(x, BASE + 1.42, -16.89, .56, .7, .03, (.95, .66, .32), glow=.55); rooms.box(x, BASE + .52, -16.89, .56, .6, .03, WAIN); rooms.ball(x + .34, BASE + .95, -16.86, .03, .03, .03, BRASS, 0, 6, 4)
        else: picture(x, 1.95, -16.94, .74, .5, k * 7 + s)
        rooms.rod((x + .6, 2.9, -15.7), (x + .6, 2.5, -15.7), .01, IRON, 4); shade(x + .6, 2.34, -15.7, .2)
    for k in range(4):
        x = s * (5.8 + k * 2.1); c = [(.42, .22, .12), (.20, .30, .28), (.52, .16, .12), (.46, .36, .20)][k]
        rooms.box(x, BASE + .2, -14.95, .62, .38, .26, c); rooms.box(x + .02, BASE + .5, -14.95, .48, .2, .24, tuple(q * 1.25 for q in c)); [rooms.box(x + e, BASE + .2, -14.95, .035, .39, .27, BRASS) for e in (-.2, .2)]
    palm(s * 12.4, -15.0, 1.1); rooms.box(s * 9.2, BASE + .45, -16.5, 1.5, .06, .42, WOOD2); rooms.box(s * 9.2, BASE + .75, -16.75, 1.5, .5, .05, WOOD2)

# ---- the clock tower
TZ = -10.6
house.box(0, 5.55, TZ, 1.75, 2.3, 1.75, WOOD, cut=(2, 3)); house.box(0, 6.75, TZ, 2.05, .14, 2.05, WOOD2); house.box(0, 4.95, TZ, 1.95, .12, 1.95, WOOD2); house.box(0, 6.62, TZ, 1.92, .08, 1.92, CREAM)
for sx in (-1, 1):
    for sz in (-1, 1): house.box(sx * .86, 5.75, TZ + sz * .86, .16, 2.0, .16, WOOD2)
for r in range(8):
    w, w2 = 2.3 * (1 - r / 8) ** 1.25 + .05, 2.3 * (1 - (r + 1) / 8) ** 1.25 + .05; y, y2 = 6.82 + r * .255, 6.82 + (r + 1) * .255
    house.lathe(0, 0, TZ, [(y, w * .7 + .02), (y2, w2 * .7)], 4, mix(SLATE, (.22, .19, .23), dice.random()), cap=False, smooth=False)
house.rod((0, 8.8, TZ), (0, 9.5, TZ), .03, BRASS); house.ball(0, 9.55, TZ, .1, .1, .1, BRASS, 0, 8, 6)
house.rod((-.32, 9.25, TZ), (.32, 9.25, TZ), .015, BRASS, 5); house.tri((.32, 9.36, TZ), (.32, 9.14, TZ), (.52, 9.25, TZ), BRASS); house.tri((.32, 9.14, TZ), (.32, 9.36, TZ), (.52, 9.25, TZ), BRASS)
clock = part('Panes', solid=False)
def dial(cx, cy, cz, r, turn=0):
    """A lit face; its hands are separate and go backwards."""
    ct, st = math.cos(turn), math.sin(turn)
    def D(a, q, off): return (cx + q * math.sin(a) * ct + off * st, cy + q * math.cos(a), cz - q * math.sin(a) * st + off * ct)
    for k in range(40):
        a, b = 2 * math.pi * k / 40, 2 * math.pi * (k + 1) / 40
        clock.tri(D(0, 0, .06), D(b, r * .6, .06), D(a, r * .6, .06), ((1, .88, .60), (1, .83, .53), (1, .83, .53)), .95); clock.quad(D(a, r * .6, .06), D(b, r * .6, .06), D(b, r * .93, .06), D(a, r * .93, .06), (1, .78, .46), .95)
        house.quad(D(a, r * .92, .10), D(b, r * .92, .10), D(b, r * 1.08, .10), D(a, r * 1.08, .10), BRASS)
        house.quad(D(a, r * 1.08, .10), D(b, r * 1.08, .10), D(b, r * 1.08, -.05), D(a, r * 1.08, -.05), WOOD)
    for k in range(12):
        a = 2 * math.pi * k / 12; w = .05 if k % 3 else .09
        house.quad(D(a - w, r * .74, .075), D(a - w * .8, r * .89, .075), D(a + w * .8, r * .89, .075), D(a + w, r * .74, .075), IRON)
dial(0, 5.88, TZ + .89, .68); dial(.89, 5.88, TZ, .68, math.pi / 2); dial(-.89, 5.88, TZ, .68, -math.pi / 2); dial(0, 4.12, -8.2, .5)
lamps.append((0, 5.9, TZ + 1.5, (1, .7, .4), 3)); lamps.append((0, 4.1, -7.6, (1, .7, .4), 2.4))
for name, long, wide in (('HandLong', .56, .035), ('HandShort', .37, .055)):
    h = part(name, shade=False); h.quad((-wide, -.09, 0), (-wide * .35, long, 0), (wide * .35, long, 0), (wide, -.09, 0), IRON); h.quad((wide, -.09, 0), (wide * .35, long, 0), (-wide * .35, long, 0), (-wide, -.09, 0), IRON)
for x in (-2.46, 2.46): lamps.append((x, 2.2, -7.7, (1.2, .70, .30), 6)); house.rod((x, 2.95, -8.2), (x, 2.8, -7.8), .025, IRON); house.lathe(x, 2.30, -7.8, [(0, .05), (.05, .14), (.08, .17), (.36, .13), (.40, .17), (.50, .03)], 8, [IRON, IRON, PAPER, IRON, IRON], .0, smooth=False); clock.lathe(x, 2.38, -7.8, [(0, .15), (.28, .115)], 8, (1, .72, .38), 1)
# What the rooms give to the grass before them: a soft share of the windows, besides the lamps' own rays.
for x in (-3.3, -1.6, 0, 1.6, 3.3): lamps.append((x, 1.9, -7.75, (.62, .37, .17), 5.5))
for x in (6.0, 8.6, 11.4, -6.0, -8.6): lamps.append((x, 1.9, -13.6, (.72, .43, .20), 5.5))
for z in (-9.2, -12.4): lamps.append((4.7, 1.9, z, (.6, .36, .17), 4.5)); lamps.append((-4.7, 1.9, z, (.6, .36, .17), 4.5))

# ---- the glasshouse in the corner: panes in white frames, and what grows behind them
green = part('Glasshouse', both=True); green.kind = LEAFY
def glasshouse():
    x0, x1, z0, z1 = -15.6, -10.75, -14.1, -8.3; xm = (x0 + x1) / 2; W = (.74, .72, .62)
    for (ax, az), (bx, bz) in (((x1, z0), (x1, z1)), ((x1, z1), (x0, z1))):
        L = math.hypot(bx - ax, bz - az); n = 6; ux, uz = (bx - ax) / L, (bz - az) / L
        house.box((ax + bx) / 2, .45, (az + bz) / 2, L if az == bz else .24, .6, .24 if az == bz else L, mix(STONE, (.46, .28, .20), .5), cut=(5, 1) if az == bz else 3); house.box((ax + bx) / 2, .765, (az + bz) / 2, L + .1 if az == bz else .3, .05, .3 if az == bz else L + .1, STONE, cut=(5, 1) if az == bz else 3)
        for k in range(n + 1): house.rod((ax + ux * L * k / n, .7, az + uz * L * k / n), (ax + ux * L * k / n, 2.35, az + uz * L * k / n), .032, W)
        for y in (.80, 1.55, 2.35): house.rod((ax, y, az), (bx, y, bz), .028 if y < 2 else .045, W)
        for k in range(n):
            p, q = (ax + ux * L * k / n, az + uz * L * k / n), (ax + ux * L * (k + 1) / n, az + uz * L * (k + 1) / n)
            pane([(p[0], .76, p[1]), (q[0], .76, q[1]), (q[0], 2.35, q[1]), (p[0], 2.35, p[1])], (.030, .040, .022), .8)
    pane([(x1, 2.35, z1), (x1, 2.35, z0), (xm, 3.9, z0), (xm, 3.9, z1)], (.045, .055, .060), .8); pane([(x0, 2.35, z1), (x0, 2.35, z0), (xm, 3.9, z0), (xm, 3.9, z1)], (.02, .03, .03), .3)
    glazing.tri((x1, 2.35, z1), (xm, 3.9, z1), (x0, 2.35, z1), (.040, .050, .040), 1)
    for k in range(7): z = lerp(z0, z1, k / 6); house.rod((x1, 2.35, z), (xm, 3.92, z), .028, W); house.rod((x0, 2.35, z), (xm, 3.92, z), .028, W)
    house.rod((lerp(x1, xm, .5), 3.13, z0), (lerp(x1, xm, .5), 3.13, z1), .024, W)
    house.rod((xm, 3.92, z0), (xm, 3.92, z1), .05, W); house.ball(xm, 4.02, z1, .08, .12, .08, W, 0, 8, 6); house.rod((xm, 2.35, z1), (xm, 3.9, z1), .028, W)
    # Within: the ground, staging with pots, vines up to the ridge, a lemon tree, lamps among the leaves.
    rooms.quad((x0, .27, z0), (x0, .27, z1), (x1, .27, z1), (x1, .27, z0), (.30, .24, .18), cut=6); rooms.box(xm, 1.5, z0 - .05, x1 - x0, 2.6, .06, (.20, .27, .17), cut=6)
    def pot(x, y, z, r, seed, tall=.4, kind=0):
        q = random.Random(seed); rooms.lathe(x, y, z, [(0, r * .7), (r * 1.4, r), (r * 1.5, r * 1.1), (r * 1.75, r * 1.1)], 9, mix((.66, .32, .19), (.52, .26, .17), q.random())); y += r * 1.7
        for k in range(16 if kind == 0 else 10):
            a = q.uniform(0, 6.28); up = q.uniform(.25, 1.3); L = tall * q.uniform(.5, 1); green.leaf((x, y + (tall * .3 * q.random()), z), (math.cos(a), up, math.sin(a)), L, L * (.30 if kind == 0 else .16), mix(LEAF, LEAF2, q.random()), .3, q.random())
        if kind == 1: [green.ball(x + q.uniform(-.1, .1), y + tall * q.uniform(.5, 1), z + q.uniform(-.1, .1), .045, .045, .045, q.choice([(.92, .52, .60), (.96, .84, .50), (.86, .26, .22)]), .2, 6, 4, seed=k) for k in range(6)]
    for tier, (dx, y) in enumerate(((.55, 1.0), (1.0, 1.35))):
        rooms.box(x1 - dx, y, (z0 + z1) / 2, .42, .035, 5.4, (.46, .32, .19), cut=(1, 6)); [rooms.box(x1 - dx, (y + .27) / 2, z, .36, y - .27, .04, (.40, .27, .16)) for z in (z0 + .5, (z0 + z1) / 2, z1 - .5)]
        for k in range(12): pot(x1 - dx + dice.uniform(-.07, .07), y + .018, lerp(z0 + .4, z1 - .4, k / 11), dice.uniform(.08, .13), k + 40 * tier, dice.uniform(.28, .5), k % 3 == tier)
    rooms.box((xm + x0) / 2 + .8, .95, z1 - .6, 3.2, .035, .5, (.46, .32, .19), cut=(4, 1)); [pot(lerp(x0 + .5, xm + 1, k / 6), .97, z1 - .6 + dice.uniform(-.08, .08), dice.uniform(.09, .14), 200 + k, dice.uniform(.3, .55), k % 2) for k in range(7)]
    for k in range(26):    # the vine under the ridge
        z = lerp(z0 + .3, z1 - .3, k / 25); s = -1 if k % 2 else 1; t = dice.random(); green.leaves(xm + s * (.2 + 1.9 * t), 3.75 - 1.30 * t, z, .34, .26, .34, 20, .15, (LEAF, LEAF2), .4, 700 + k, .9)
        if k % 3 == 0: [green.ball(xm + s * (.2 + 1.9 * t) + dice.uniform(-.07, .07), 3.45 - 1.3 * t - .05 * q, z + dice.uniform(-.06, .06), .04, .045, .04, (.36, .14, .34), .1, 6, 4, seed=q) for q in range(6)]
    house.lathe(-13.4, .27, -10.6, [(0, .3), (.45, .38), (.5, .40), (.5, .3)], 12, (.60, .30, .18)); house.rod((-13.4, .7, -10.6), (-13.35, 1.9, -10.6), .05, BARK, 7)
    green.ball(-13.35, 2.2, -10.6, .5, .42, .5, HEDGE, .12, 10, 6, seed=4); green.leaves(-13.35, 2.2, -10.6, .66, .55, .66, 260, .15, (LEAF, LEAF2), .5, 12, .8)
    for k in range(13): a = k * 2.4; h = -.5 + k * .075; green.ball(-13.35 + .62 * math.cos(a) * math.cos(h), 2.2 + .5 * math.sin(h), -10.6 + .62 * math.sin(a) * math.cos(h), .062, .072, .062, (.96, .76, .16), .04, 8, 6, seed=k)
    for x, z in ((-12.4, -9.3), (-12.6, -12.0), (-14.4, -9.4)): clock.ball(x, 2.25, z, .085, .10, .085, (1, .84, .52), 0, 8, 6, glow=1); rooms.rod((x, 2.35, z), (x, 3.1, z), .007, IRON, 3); lamps.append((x, 2.1, z, (1.5, 1.1, .55), 4.6))
    for k in range(12): z = lerp(z0 + .5, z1 - .5, k / 11); green.ball(x1 + .30, .42, z, .2, .20, .24, mix(HEDGE, LEAF, dice.random()), .2, 7, 5, seed=k); green.leaves(x1 + .30, .44, z, .26, .26, .28, 34, .12, (LEAF, LEAF2), .5, k + 60, .3); [bloom.ball(x1 + .42 + dice.uniform(-.05, .1), .5 + dice.uniform(-.05, .2), z + dice.uniform(-.2, .2), .035, .03, .035, (.88, .80, .92), .2, 5, 4, seed=q) for q in range(4)]
    lamps.append((x1 + .6, 1.5, -10.2, (.62, .52, .24), 4.5)); lamps.append((-12.6, 1.5, z1 + .7, (.62, .52, .24), 4.5))
    house.lathe(-10.35, ground(-10.35, -7.95), -7.95, [(0, .12), (.22, .11), (.24, .09)], 10, (.30, .42, .44)); house.rod((-10.24, .52, -7.95), (-10.02, .70, -7.95), .018, (.30, .42, .44), 5)   # a watering can
glasshouse()

# ---- the jetty and the boat
deck = part('Jetty')
for k in range(27):
    z = 1.98 + k * .195; w = 1.46 + dice.uniform(-.03, .03); deck.box(dice.uniform(-.02, .02), .295 + dice.uniform(-.005, .005), z, w, .05, .176, mix(WOOD2, (.50, .34, .20), dice.random()), yaw=dice.uniform(-.008, .008), cut=(3, 1))
    for s in (-1, 1): deck.box(s * .60, .322, z, .018, .006, .018, IRON)
for s in (-1, 1):
    deck.rod((s * .62, .22, 1.95), (s * .62, .22, 7.2), .06, WOOD)
    for z in (2.05, 3.6, 5.1, 6.6):
        top = .62 if z < 6 else .8; deck.rod((s * .70, -.25, z), (s * .70, top, z), .06, BARK, 8); deck.lathe(s * .70, top, z, [(0, .062), (.02, .07), (.035, .03)], 8, WOOD2)
        for q in range(3): y = top - .10 - .022 * q; [deck.rod((s * .70 + .066 * math.cos(e * .785), y, z + .066 * math.sin(e * .785)), (s * .70 + .066 * math.cos(e * .785 + .785), y, z + .066 * math.sin(e * .785 + .785)), .011, CREAM, 4) for e in range(8)]
    for a, b in ((2.05, 3.6), (3.6, 5.1), (5.1, 6.6)):
        for q in range(8): f = lambda t: (s * .70, .54 - .5 * t * (1 - t) + (.12 * max(0, lerp(a, b, t) - 5.1) / 1.5), lerp(a, b, t)); deck.rod(f(q / 8), f((q + 1) / 8), .015, CREAM, 5)
for s in (-1, 1): deck.lathe(s * .70, .655, 2.05, [(0, .03), (.03, .10), (.05, .11)], 8, IRON); clock.lathe(s * .70, .70, 2.05, [(0, .10), (.08, .125), (.17, .115), (.22, .06)], 10, [(1, .70, .32), (1, .80, .46), (1, .62, .26)], 1); deck.lathe(s * .70, .915, 2.05, [(0, .07), (.03, .04), (.05, .012)], 8, IRON); lamps.append((s * .70, .9, 2.05, (1.1, .62, .26), 4.2))
# Somebody has left shoes here, and a book.
for x in (-.48, -.36): deck.ball(x, .345, 5.9, .042, .03, .10, (.42, .20, .12), 0, 8, 5); deck.ball(x, .375, 5.86, .034, .02, .05, (.10, .06, .04), 0, 7, 4)
deck.box(.42, .335, 4.4, .20, .03, .27, (.20, .34, .38), yaw=.5); deck.box(.42, .336, 4.4, .185, .024, .28, (.92, .86, .72), yaw=.5)
boat = part('Boat')
def hull(t, side, r):
    w = math.sin(math.pi * min(1, .12 + t * .88)) ** .55 * .54; rise = .17 * (2 * t - 1) ** 2 + .06 * max(0, t - .8) * 5
    return Vector((side * w * (r ** .62), (.32 + rise) * r ** 1.6 - .04 * (1 - r), lerp(-1.4, 1.4, t)))
R9 = (.0, .22, .42, .62, .82, 1)
for k in range(16):
    a, b = k / 16, (k + 1) / 16
    for s in (-1, 1):
        for g in range(5):
            r0, r1 = R9[g], R9[g + 1]; q = [hull(a, s, r0), hull(b, s, r0), hull(b, s, r1), hull(a, s, r1)]; tone = [(.30, .10, .08), (.52, .15, .11), (.58, .17, .12), (.62, .19, .13), (.90, .80, .62)][g]
            boat.quad(*(q if s < 0 else q[::-1]), tone); boat.quad(*[p + Vector((-s * .028, .014, 0)) for p in (q[::-1] if s < 0 else q)], mix(WOOD2, (.54, .35, .19), (g % 2) * .8))
        boat.rod(hull(a, s, 1), hull(b, s, 1), .030, (.50, .29, .14), 6)
for z in (-.95, -.4, .15, .7): boat.rod(hull(.5 + z / 2.8, -1, .95), Vector((0, .03, z)), .016, WOOD, 5); boat.rod(hull(.5 + z / 2.8, 1, .95), Vector((0, .03, z)), .016, WOOD, 5)
for z in (-.62, .35): boat.box(0, .255, z, .94, .035, .26, (.54, .33, .17), cut=(3, 1))
for q in range(5): boat.box(-.2 + q * .1, .055, 0, .085, .02, 1.9, (.46, .28, .15))
for s in (-1, 1):   # oars laid along the thwarts
    boat.rod((s * .30, .30, -1.0), (s * .16, .33, .85), .020, (.66, .46, .26), 7); boat.box(s * .335, .295, -1.22, .13, .018, .42, (.86, .72, .50), yaw=s * .07); boat.rod((s * .53, .36, .02), (s * .53, .44, .02), .014, BRASS, 5)
boat.lathe(0, .10, -.95, [(0, .20), (.03, .24), (.10, .22)], 12, (.70, .20, .16)); boat.ball(.0, .33, -.62, .22, .07, .13, (.86, .42, .26), .06, 10, 5, smooth=True); boat.ball(.05, .37, -.60, .17, .06, .11, (.24, .42, .44), .06, 10, 5, smooth=True)
boat.lathe(0, .275, .38, [(0, .14), (.10, .17), (.11, .15)], 10, (.62, .44, .22)); boat.ball(.03, .40, .36, .05, .05, .05, (.84, .16, .12), 0, 8, 5); boat.ball(-.05, .40, .41, .05, .05, .05, (.90, .66, .18), 0, 8, 5)
boat.rod((0, .50, 1.36), (0, .86, 1.44), .014, IRON, 5); boat.rod((0, .86, 1.44), (0, .86, 1.60), .012, IRON, 5); boat.lathe(0, .62, 1.60, [(0, .05), (.02, .075), (.17, .085), (.21, .05), (.24, .01)], 9, [IRON, (1, .74, .38), IRON, IRON], .0); boat.lathe(0, .645, 1.60, [(0, .077), (.14, .086)], 9, (1, .78, .42), 1)

# ---- lamps on their posts, the lights strung between them
post = part('Posts'); paper = part('Paper', solid=False)
def lantern(x, y, z, r, col=PAPER):
    bands = [(0, .35), (.14, .62), (.32, .84), (.55, .97), (.80, 1.03), (1.05, 1.02), (1.30, .93), (1.53, .76), (1.72, .54), (1.88, .35)]
    tone = [tuple(c * k for c in mix(col, (1, .30, .08), 1 - k)) for k in (.50, .66, .84, .97, 1.0, .95, .82, .64, .46)]   # brightest by the flame
    paper.lathe(x, y - r * .95, z, [(h * r, w * r) for h, w in bands], 16, tone, .97)
    for h, w in bands[1:-1]:   # the bamboo hoops
        for q in range(16): a, b = 2 * math.pi * q / 16, 2 * math.pi * (q + 1) / 16; P = lambda t, d: (x + w * 1.014 * r * math.cos(t), y - r * .95 + h * r + d, z + w * 1.014 * r * math.sin(t)); paper.quad(P(a, -.004), P(a, .004), P(b, .004), P(b, -.004), (.44, .18, .07), .6)
    post.lathe(x, y - r * 1.04, z, [(0, r * .38), (r * .12, r * .38)], 9, IRON); post.lathe(x, y + r * .9, z, [(0, r * .38), (r * .12, r * .30)], 9, IRON)
    paper.rod((x, y - r * 1.05, z), (x, y - r * 1.75, z), .010, (.80, .22, .10), 5, glow=.5)
for x, z in PLAN['lamps']:
    g = ground(x, z); s = -1 if x > 0 else 1
    post.box(x, g + 1.25, z, .115, 2.6, .115, WOOD2, cut=(1, 5)); post.box(x + s * .28, g + 2.42, z, .85, .08, .08, WOOD2)
    last = None
    for q in range(6): t = q / 5; p = Vector((x + s * (.42 * t), g + 1.95 + .44 * math.sin(t * 1.57), z)); last is not None and post.rod(last, p, .026, WOOD2, 6); last = p
    post.box(x, g + 2.60, z, .19, .05, .19, WOOD2); post.lathe(x, g + 2.62, z, [(0, .085), (.05, .05), (.10, .012)], 8, BRASS); post.lathe(x, g - .05, z, [(0, .24), (.14, .2), (.17, .19), (.24, .09)], 10, STONE); post.rod((x + s * .55, g + 2.4, z), (x + s * .55, g + 2.26, z), .012, IRON, 4)
    lantern(x + s * .55, g + 2.0, z, .27); lamps.append((x + s * .55, g + 1.95, z, (1.55, .92, .42), 8.5))
    for q in range(60):   # ivy up the post
        a = q * 2.1; h = .08 + 1.9 * (q / 60) ** 1.3; bloom.leaf((x + .07 * math.cos(a), g + h, z + .07 * math.sin(a)), (math.cos(a), .1, math.sin(a)), .075, .042, mix(HEDGE, LEAF, dice.random()), .15, dice.random())
def string(a, b, sag, n, cols):
    a, b = Vector(a), Vector(b); last = a
    for k in range(1, n + 1):
        t = k / n; p = a.lerp(b, t) - Vector((0, 4 * sag * t * (1 - t), 0)); post.rod(last, p, .008, IRON, 3)
        if k < n: post.lathe(p.x, p.y - .035, p.z, [(0, .018), (.035, .016)], 5, IRON); paper.ball(p.x, p.y - .085, p.z, .048, .062, .048, cols[k % len(cols)], 0, 6, 4, glow=1)
        last = p
WARM = [(1, .66, .28), (1, .80, .46), (1, .56, .24)]
string((4.3, 3.2, -8.3), (12.6, 3.0, -9.2), .5, 22, WARM); string((4.3, 3.3, -13.9), (13.0, 3.1, -13.6), .4, 20, WARM); string((8.5, 3.0, -9.0), (8.6, 3.1, -14.0), .25, 13, WARM); string((5.2, 3.05, -8.6), (12.4, 3.05, -13.8), .5, 20, WARM)
string((-4.3, 3.2, -8.3), (-10.7, 2.7, -8.7), .4, 17, WARM); string((-4.3, 3.3, -13.9), (-10.7, 2.8, -13.6), .4, 15, WARM); string((-7.6, 2.75, -8.6), (-7.4, 2.95, -13.9), .25, 13, WARM)
post.box(12.62, 1.6, -9.2, .1, 2.9, .1, WOOD2, cut=(1, 4)); post.lathe(12.62, .28, -9.2, [(0, .2), (.12, .17), (.16, .07)], 9, STONE)
for x, z in ((6.3, -11), (9, -10.4), (11.3, -11), (-6.3, -10.6), (-8.8, -11)): lamps.append((x, 2.6, z, (1.0, .62, .30), 5.2))
# small lights in jars along the way
for x, z in ((1.5, 7.9), (-1.5, 7.9), (3.9, 6.75), (-4.3, 6.6), (7.6, 5.05), (-7.3, 5.0), (9.6, 1.0), (-9.7, .8), (8.0, -4.35), (-7.7, -4.6), (4.2, -6.5), (-2.2, -6.55), (1.25, -7.0), (-1.25, -7.0)):
    g = ground(x, z); post.lathe(x, g + .0, z, [(0, .062), (.012, .066)], 9, (.40, .36, .30)); paper.lathe(x, g + .012, z, [(0, .058), (.05, .066), (.10, .062), (.125, .05)], 9, [(1, .60, .24), (1, .76, .40), (1, .58, .24)], 1); post.lathe(x, g + .135, z, [(0, .052), (.012, .052)], 9, BRASS); lamps.append((x, g + .28, z, (.80, .46, .20), 2.4))

# ---- tables, benches
seat = part('Tables')
def ring_top(x, y, z, radii, n, cols):
    for k in range(len(radii) - 1):
        for i in range(n):
            a, b = math.tau * i / n, math.tau * (i + 1) / n; r0, r1 = radii[k], radii[k + 1]; c = cols[(i + k) % 2]; P = lambda r, t: (x + r * math.cos(t), y, z + r * math.sin(t))
            if r0 < 1e-4: seat.tri(P(0, 0), P(r1, b), P(r1, a), c)
            else: seat.quad(P(r0, a), P(r0, b), P(r1, b), P(r1, a), c)
def cup(x, y, z, turn, col=(.95, .92, .86)):
    seat.lathe(x, y, z, [(0, .03), (.008, .060), (.013, .066)], 12, col); seat.lathe(x, y + .012, z, [(0, .020), (.02, .034), (.05, .040), (.055, .041), (.055, .034), (.046, .032), (.046, 0)], 12, [col, col, col, col, col, (.44, .20, .09)], cap=False)
    for k in range(5): f = lambda t: (x + (.040 + .020 * math.sin(t)) * math.cos(turn), y + .040 - .018 * math.cos(t), z + (.040 + .020 * math.sin(t)) * math.sin(turn)); seat.rod(f(k * .628), f((k + 1) * .628), .005, col, 5)
for n9, (x, z) in enumerate(PLAN['tables']):
    g = ground(x, z) + .05; seat.lathe(x, g, z, [(0, .24), (.03, .22), (.06, .05), (.70, .04)], 10, IRON); cloth, other = [((.92, .88, .80), (.72, .20, .17)), ((.93, .90, .82), (.26, .42, .50)), ((.93, .89, .80), (.72, .20, .17)), ((.93, .90, .82), (.36, .50, .28))][n9]
    ring_top(x, g + .752, z, [0, .12, .22, .32, .41, .49], 24, (cloth, other))
    n = 48
    for i in range(n):   # the cloth falls in folds
        a, b = math.tau * i / n, math.tau * (i + 1) / n
        def P(t, h): f = h ** .8; r = .49 + .02 * f + .045 * f * math.sin(t * 9 + n9) + .012 * f * math.sin(t * 17); return Vector((x + r * math.cos(t), g + .752 - .30 * h - .02 * h * math.sin(t * 9 + n9), z + r * math.sin(t)))
        for j, (h0, h1) in enumerate(((0, .10), (.10, .45), (.45, .82), (.82, 1))): c = tuple(q * (.84 + .16 * math.sin(a * 9 + n9)) for q in (other if j == 3 or (i // 2 + j) % 2 else cloth)); seat.quad(P(a, h0), P(b, h0), P(b, h1), P(a, h1), c)
    y = g + .754
    seat.lathe(x, y, z, [(0, .055), (.012, .058), (.014, .04)], 12, BRASS); clock.lathe(x, y + .02, z, [(0, .045), (.06, .056), (.13, .050), (.15, .040)], 12, [(1, .64, .28), (1, .80, .46), (1, .66, .32)], 1); lamps.append((x, g + 1.05, z, (.85, .50, .22), 3.0))
    # A pot, a cake with a piece gone, cups where people sat, strawberries.
    a = n9 * 1.3 + .4; px, pz = x + .27 * math.cos(a), z + .27 * math.sin(a); C2 = [(.93, .88, .78), (.34, .54, .58), (.90, .62, .58), (.60, .68, .50)][n9]
    seat.lathe(px, y, pz, [(0, .05), (.02, .08), (.07, .095), (.12, .075), (.14, .045), (.145, .05), (.165, .03), (.17, .012), (.19, .014)], 14, C2); seat.rod((px + .08 * math.cos(a + 1), y + .05, pz + .08 * math.sin(a + 1)), (px + .165 * math.cos(a + 1), y + .135, pz + .165 * math.sin(a + 1)), .018, C2, 7, r2=.010)
    for k in range(6): f = lambda t: (px - (.075 + .055 * math.sin(t)) * math.cos(a + 1), y + .085 - .045 * math.cos(t), pz - (.075 + .055 * math.sin(t)) * math.sin(a + 1)); seat.rod(f(k * .5236), f((k + 1) * .5236), .008, C2, 5)
    b = a + 2.3; qx, qz = x + .28 * math.cos(b), z + .28 * math.sin(b); seat.lathe(qx, y, qz, [(0, .05), (.008, .015), (.05, .015), (.055, .115), (.065, .12)], 16, (.94, .92, .88))
    for k in range(14):
        if k in (2, 3, 4): continue
        t, u = math.tau * k / 16, math.tau * (k + 1) / 16; P = lambda r, h, v: Vector((qx + r * math.cos(v), y + .066 + h, qz + r * math.sin(v)))
        for h0, h1, c in ((0, .03, (.86, .62, .34)), (.03, .042, (.92, .36, .40)), (.042, .072, (.86, .62, .34)), (.072, .086, (.98, .94, .90))): seat.quad(P(.095, h0, u), P(.095, h0, t), P(.095, h1, t), P(.095, h1, u), c)
        seat.tri(P(0, .086, 0), P(.095, .086, u), P(.095, .086, t), (.98, .94, .90)); k % 2 == 0 and seat.ball(*P(.07, .098, (t + u) / 2), .016, .018, .016, (.88, .12, .12), 0, 7, 5)
    seat.quad(P(0, 0, 0), P(0, .086, 0), P(.095, .086, math.tau * 5 / 16), P(.095, 0, math.tau * 5 / 16), (.88, .66, .40)); seat.quad(P(.095, 0, math.tau * 2 / 16), P(.095, .086, math.tau * 2 / 16), P(0, .086, 0), P(0, 0, 0), (.88, .66, .40))
    for q in range(3): t = math.tau * q / 3 + .6 + z; cup(x + .36 * math.cos(t), y, z + .36 * math.sin(t), t + 1.1)
    b = a - 1.5; sx, sz = x + .22 * math.cos(b), z + .22 * math.sin(b); seat.lathe(sx, y, sz, [(0, .035), (.03, .065), (.045, .075), (.045, .065), (.025, .05)], 12, (.44, .58, .64), cap=False); [seat.ball(sx + .034 * math.cos(q * 1.9) * (q > 0), y + .045 + .012 * (q % 2), sz + .034 * math.sin(q * 1.9) * (q > 0), .018, .021, .018, (.86, .11, .11), 0, 7, 5) for q in range(7)]
    for q in range(3):   # bistro chairs with bent backs
        a = 2 * math.pi * q / 3 + .6 + z; o = Vector((math.cos(a), 0, math.sin(a))); e = Vector((-o.z, 0, o.x)); c = Vector((x, g, z)) + o * .84; up = Vector((0, 1, 0)); hue = [(.72, .20, .16), (.26, .44, .46), (.72, .20, .16), (.40, .50, .30)][n9]
        seat.lathe(c.x, g + .42, c.z, [(0, .17), (.012, .19), (.035, .19), (.05, .165)], 14, hue)
        for t in range(4): b = a + math.pi / 4 + math.pi / 2 * t; d = Vector((math.cos(b), 0, math.sin(b))); seat.rod(c + d * .20, c + d * .14 + up * .43, .012, IRON, 5)
        for i in range(8): f = lambda t: c + o * (.17 + .05 * math.sin(t)) + e * (.17 * math.cos(t)) + up * (.45 + .45 * math.sin(t)); seat.rod(f(math.pi * i / 8), f(math.pi * (i + 1) / 8), .013, IRON, 6)
        for k in (.60, .74): w = .17 * math.sqrt(max(0, 1 - ((k - .45) / .45) ** 2)) ; m = c + o * (.17 + .05 * (k - .45) / .45) + up * k; seat.box(m.x, m.y, m.z, .018, .07, 2 * w, hue, yaw=-a)
for x, z, yaw in PLAN['benches']:
    g = ground(x, z); c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); at = lambda a, b: (x + a * c + b * s, z - a * s + b * c); back = -.2; Y9 = math.radians(yaw)
    for b in (-.15, -.05, .05, .15): q = at(0, b); seat.box(q[0], g + .45, q[1], 1.56, .032, .085, WOOD2, Y9, cut=(4, 1))
    for h, d in ((.58, -.02), (.69, -.035), (.80, -.05)): q = at(0, back + d); seat.box(q[0], g + h, q[1], 1.56, .085, .028, WOOD2, Y9, cut=(4, 1))
    for a in (-.66, .66):
        P = lambda b, h: (at(a, b)[0], g + h, at(a, b)[1]); pts = [(.22, 0), (.17, .12), (.18, .30), (.16, .43), (-.16, .43), (-.19, .60), (-.26, .88)]; [seat.rod(P(*pts[i]), P(*pts[i + 1]), .020, IRON, 6) for i in range(6)]; seat.rod(P(-.16, .43), P(-.28, 0), .020, IRON, 6); [seat.rod(P(.20 - .40 * t, .63 + .03 * math.sin(t * 3)), P(.20 - .40 * (t + .25), .63 + .03 * math.sin((t + .25) * 3)), .020, IRON, 6) for t in (0, .25, .5, .75)]; seat.rod(P(.20, .63), P(.17, .43), .016, IRON, 6)
# a straw hat and a blanket forgotten on them
x, z, yaw = PLAN['benches'][1]; g = ground(x, z) + .467; seat.lathe(x + .4, g, z, [(0, .19), (.012, .185), (.016, .10), (.09, .085), (.105, .05)], 16, [(.84, .66, .34), (.84, .66, .34), (.72, .20, .16), (.86, .70, .38)])
x, z, yaw = PLAN['benches'][0]; g = ground(x, z) + .468; seat.box(x - .42, g + .02, z, .46, .035, .34, (.30, .44, .46)); seat.box(x - .42, g + .05, z + .01, .40, .03, .30, (.80, .60, .30))

# ---- trees that hold lanterns, the hedge, what stands beyond it
wood = part('Trunks'); wood.kind = BARKY; crown = part('Crowns', both=True); crown.kind = LEAFY
KINDS = ['round', 'willow', 'blossom', 'round', 'willow', 'round']
for k, (x, z, s) in enumerate(PLAN['trees']):
    g = ground(x, z) - .1; kind = KINDS[k]; lean = lambda h, a=.05 * math.sin(k * 2), b=.05 * math.cos(k * 3): (a * h * s, b * h * s)
    wood.lathe(x, g, z, [(0, .50 * s), (.10, .38 * s), (.28, .28 * s), (.7, .235 * s), (1.4, .21 * s), (2.2, .19 * s), (3.1, .16 * s)], 11, [tuple(c * q for c in BARK) for q in (.8, .9, 1, 1.05, 1.1, 1.1)], bend=lean, cap=False)
    for q in range(6): a = math.tau * q / 6 + k; wood.rod((x + .22 * s * math.cos(a), g + .30, z + .22 * s * math.sin(a)), (x + .72 * s * math.cos(a), g + .06, z + .72 * s * math.sin(a)), .10 * s, BARK, 6, r2=.03 * s)
    fork = Vector((x + lean(3.0)[0], g + 3.0, z + lean(3.0)[1])); clumps = []
    if kind == 'willow':
        for q in range(9):
            a = math.tau * q / 9 + k; mid = fork + Vector((math.cos(a) * .75 * s, 1.15 * s, math.sin(a) * .75 * s)); tip = fork + Vector((math.cos(a) * 1.75 * s, 1.15 * s + .25 * dice.random(), math.sin(a) * 1.75 * s))
            wood.rod(fork - Vector((0, .4, 0)), mid, .10 * s, BARK, 6, r2=.05 * s); wood.rod(mid, tip, .05 * s, BARK, 5, r2=.02 * s)
        crown.ball(fork.x, fork.y + 1.15 * s, fork.z, 1.5 * s, .75 * s, 1.5 * s, mix(LEAF, HEDGE, .5), .12, 14, 7, seed=k, sway=.3, smooth=True); crown.leaves(fork.x, fork.y + 1.2 * s, fork.z, 1.75 * s, .9 * s, 1.75 * s, 640, .20, (LEAF, LEAF2), .7, k * 10, .35)
        for q in range(118):   # its long hair
            a = math.tau * q / 118 + dice.uniform(-.05, .05); r = s * dice.uniform(1.25, 2.15); top = Vector((fork.x + r * math.cos(a), fork.y + (1.75 - .42 * (r / s) ** 1.5) * s, fork.z + r * math.sin(a))); L = min(dice.uniform(1.5, 3.1) * s, top.y - ground(top.x, top.z) - 1.15); ph = dice.random(); n = int(L / .13); tone = mix(LEAF, LEAF2, dice.random() * .8)
            out = Vector((math.cos(a), 0, math.sin(a)))
            for i in range(n):
                t = i / n; p = top + out * (.30 * math.sin(t * 1.6)) - Vector((0, L * t, 0)); b = i * 2.4 + q; d = Vector((math.cos(b) * .55, -1, math.sin(b) * .55)); crown.leaf(p, d, .19, .027, mix(tone, (.34, .48, .19), t * .5), .25 + 1.3 * t, ph, normal=out + Vector((0, .5, 0)))
    else:
        rings = [(8, 1.78, .55, .82), (6, 1.10, 1.25, .90), (3, .42, 1.85, .85)]
        for n, r, h, size in rings:
            for q in range(n):
                a = math.tau * (q + .5 * (h > 1)) / n + k + dice.uniform(-.15, .15); clumps.append((Vector((x + lean(3)[0] + math.cos(a) * r * s * dice.uniform(.88, 1.08), g + 3.0 + (h + dice.uniform(-.12, .16)) * s, z + lean(3)[1] + math.sin(a) * r * s * dice.uniform(.88, 1.08))), size * s * dice.uniform(.88, 1.12)))
        for c, r in clumps[:8]: mid = fork.lerp(c, .5) - Vector((0, .15 * s, 0)); wood.rod(fork - Vector((0, .5, 0)), mid, .10 * s, BARK, 7, r2=.055 * s); wood.rod(mid, c, .055 * s, BARK, 6, r2=.02 * s)
        for q, (c, r) in enumerate(clumps):
            base = dice.uniform(-.18, .22); two = [tuple(e * (1 + base) for e in LEAF), tuple(e * (1 + base) for e in LEAF2)]
            if kind == 'blossom': two = [(.86, .58, .62), (.98, .86, .82)]
            crown.ball(c.x, c.y, c.z, r * .74, r * .56, r * .74, tuple(e * .8 for e in mix(two[0], HEDGE, .6)), .12, 9, 6, seed=k * 20 + q, sway=.4, phase=.1 * q, smooth=True); crown.leaves(c.x, c.y, c.z, r, r * .80, r, 250 if kind == 'round' else 250, .185 if kind == 'round' else .125, two, .9, k * 20 + q, .92)
            if kind == 'blossom': crown.leaves(c.x, c.y, c.z, r * .97, r * .76, r * .97, 46, .15, (LEAF, LEAF2), .9, k * 20 + q + 500, .62)
        if kind == 'blossom':   # and what it has let fall
            for q in range(240): a = dice.uniform(0, 6.28); r = 2.6 * math.sqrt(dice.random()); px, pz = x + r * math.cos(a), z + r * math.sin(a); t = dice.uniform(0, 6.28); (px / HX) ** 2 + (pz / HZ) ** 2 < .93 and bloom.leaf((px, ground(px, pz) + .045 + .05 * dice.random(), pz), (math.cos(t), .15, math.sin(t)), .055, .045, mix((.90, .62, .66), (1, .90, .86), dice.random()), 0, 0, normal=(0, 1, 0))
    a = math.atan2(-z, -x) + (.5 if k % 2 else -.5)
    for n, (da, drop, far9) in enumerate(((0, 2.45, 1.45), (.95, 2.95, 1.3), (-1.0, 3.1, 1.15))):   # lanterns among the boughs
        hx, hz = x + far9 * s * math.cos(a + da), z + far9 * s * math.sin(a + da); wood.rod(fork, (hx, g + 3.45, hz), .045, BARK, 5, r2=.02); post.rod((hx, g + 3.45, hz), (hx, g + drop + .27, hz), .008, IRON, 3); lantern(hx, g + drop, hz, (.27, .19, .17)[n], [(1, .66, .32), (1, .52, .28), (1, .76, .44)][n]); lamps.append((hx, g + drop, hz, ((1.5, .88, .40), (.75, .42, .20), (.75, .50, .26))[n], (7.5, 4.2, 4.2)[n]))
hedge = part('Hedge', both=True); hedge.kind = LEAFY
def hedgeline(t):
    a = math.tau * t; return (HX + .40) * math.cos(a), (HZ + .40) * math.sin(a), Vector((-math.cos(a) / HX, 0, -math.sin(a) / HZ)).normalized()
def hedgepoint(t, u):
    """u: over the top, from the foot on this side to the far one."""
    x, z, n = hedgeline(t); g = ground(x * .97, z * .97) - .1; a = math.tau * t; h = 1.34 + .16 * math.sin(a * 5) + .07 * math.sin(a * 17); b = lerp(-.12, 1.12, u) * math.pi; k = 1 + .10 * math.sin(a * 41 + u * 7) + .07 * math.sin(a * 67 - u * 11)
    return Vector((x, g, z)) + n * (math.copysign(abs(math.cos(b)) ** .55, math.cos(b)) * .55 * k) + Vector((0, max(0, h * (max(0, math.sin(b)) ** .6)) * k, 0))
HN, HM = 260, 9
for i in range(HN):
    x, z, n = hedgeline((i + .5) / HN)
    if z < -13.3 or (x < -10.2 and z < -7.6): continue
    for j in range(HM):
        q = [hedgepoint(i / HN, j / HM), hedgepoint((i + 1) / HN, j / HM), hedgepoint((i + 1) / HN, (j + 1) / HM), hedgepoint(i / HN, (j + 1) / HM)]; c = mix(HEDGE, HEDGE2, dice.random() * .4); f = (q[1] - q[0]).cross(q[3] - q[0]); out = (q[0] + q[2]) / 2 - Vector((x, .5, z)); m = out.normalized()
        q = q if f.dot(out) > 0 else [q[0], q[3], q[2], q[1]]; hedge.tri(q[0], q[1], q[2], c, 0, (.1,) * 3, 0, (m, m, m)); hedge.tri(q[0], q[2], q[3], c, 0, (.1,) * 3, 0, (m, m, m))
    close = x > 10 and z < -4 or x < -9.5 and z < -3; high = .98 if close else .82
    for q in range(120 if close else 50):
        t, u = (i + dice.random()) / HN, dice.random() ** 1.15 * high; p = hedgepoint(t, u); o = (p - Vector((x, .55, z))).normalized(); d = (o + Vector((dice.uniform(-.8, .8), dice.uniform(-.4, .9), dice.uniform(-.8, .8)))).normalized(); hedge.leaf(p - o * .02, d, dice.uniform(.055, .095), dice.uniform(.024, .038), mix(HEDGE2, LEAF2, dice.random() ** 1.4 * .85), .5, dice.random(), normal=o)
def rose(p, c, n, r, col, sway=.4):
    """A few rings of petals about a dark heart, turned to face n."""
    n = Vector(n).normalized(); e = n.cross(Vector((0, 1, .1))).normalized(); f = n.cross(e); c = Vector(c); ph = dice.random()
    for ring, (m, q, up) in enumerate(((6, 1, .15), (5, .68, .42), (3, .36, .62))):
        for k in range(m):
            a = math.tau * (k + .5 * ring) / m; d = e * math.cos(a) + f * math.sin(a); s = e * -math.sin(a) + f * math.cos(a); t = mix(col, tuple(x * .62 for x in col), ring * .42); root = c + n * r * .1; w = c + d * r * q * .72 + n * r * up; tip = c + d * r * q + n * r * up * .82
            p.tri(root, w - s * r * q * .5, tip, t, 0, (sway,) * 3, ph); p.tri(root, tip, w + s * r * q * .5, tuple(x * 1.06 for x in t), 0, (sway,) * 3, ph)
for b in range(34):   # roses, a colour to a bush
    t0 = b / 34 + dice.uniform(-.006, .006); x, z, n = hedgeline(t0)
    if z < -13 or (x < -9.9 and z < -7.2) or b % 5 == 4 and x < 10: continue
    col = [(.94, .46, .56), (.97, .86, .78), (.88, .24, .28), (.98, .74, .42)][b // 2 % 4]
    for q in range(15): u = dice.uniform(.12, .55); p = hedgepoint(t0 + dice.uniform(-.011, .011), u); o = (p - Vector((x, .6, z))).normalized(); rose(bloom, p + o * .035, o + Vector((0, .25, 0)), dice.uniform(.055, .095), mix(col, (1, 1, 1), .22 * dice.random()))

far = part('Beyond', shade=False); far.kind = LEAFY; HAZE = (.50, .36, .43); GLOWW = (1.0, .58, .34)
def haze(c, x, z, k): f = math.hypot(x, z); w = max(0, (x * -.55 + z * -.84) / max(f, .1)); return mix(c, mix(HAZE, GLOWW, w * w), k)
for k in range(84):
    a = 2 * math.pi * (k + dice.random() * .7) / 84; r = dice.uniform(20.5, 40); x, z = r * math.cos(a), r * math.sin(a)
    if abs(x) < 15 and z < 0 and r < 27: continue
    s = dice.uniform(1.5, 2.9); y = .4 + (r - 14) * .05; f = min(.72, (r - 17) / 34); warm = max(0, (-x * .55 - z * .84) / r); lo, hi = haze((.17, .29, .14), x, z, f), haze(mix((.36, .48, .19), (.74, .54, .24), warm * .4), x, z, f)
    if k % 4:
        far.rod((x, y - .8, z), (x, y + 1.6 * s, z), .17 * s, haze(tuple(c * .8 for c in BARK), x, z, f), 7)
        for q in range(6):
            b = q * 1.1 + k; c = Vector((x + .75 * s * math.cos(b) * (q > 0), y + (1.95 + .35 * math.sin(q * 2.2) + .55 * (q == 0)) * s, z + .75 * s * math.sin(b) * (q > 0))); rr = s * (.95 if q == 0 else .72); far.ball(c.x, c.y, c.z, rr, rr * .86, rr, mix(lo, hi, .15 + .2 * dice.random()), .10, 8, 5, seed=k * 9 + q, smooth=True)
            if r < 30: far.leaves(c.x, c.y, c.z, rr * 1.06, rr * .92, rr * 1.06, 40, .36, (lo, hi), .3, k * 9 + q, .5)
    else:
        far.rod((x, y - .8, z), (x, y + .7 * s, z), .12 * s, haze(BARK, x, z, f), 6)
        for q in range(6):
            w = (1.15 - .17 * q) * s; far.lathe(x, y + (.35 + q * .52) * s, z, [(-.10 * s, w * .82), (0, w), (.30 * s, w * .55), (.78 * s, .02)], 11, [tuple(c * .7 for c in lo), lo, mix(lo, hi, .45)])
for layer, (r, high, tone) in enumerate(((52, 6.4, (.21, .25, .22)), (70, 13, (.33, .27, .37)), (96, 22, (.52, .36, .46)))):
    n = 150; top = [high * (.40 + .42 * math.sin(k * .167 + layer * 2) * math.sin(k * .0838 + layer) + .10 * math.sin(k * .71 + layer) + (.05 * abs(math.sin(k * 2.3 + layer)) if layer == 0 else .02 * math.sin(k * 1.9))) + high * .25 for k in range(n)]
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; p = lambda t, y: (r * math.cos(t), y, r * math.sin(t)); warm = max(0, -math.cos(a) * .55 - math.sin(a) * .84) ** 2; c = mix(tone, (.74, .40, .30), warm * (.25 + .2 * layer)); foot = mix(c, mix(HAZE, GLOWW, warm), .65)
        m0, m1 = top[k] * .5, top[(k + 1) % n] * .5; far.tri(p(a, -1), p(a, m0), p(b, m1), (foot, mix(foot, c, .7), mix(foot, c, .7))); far.tri(p(a, -1), p(b, m1), p(b, -1), (foot, mix(foot, c, .7), foot)); far.tri(p(a, m0), p(a, top[k]), p(b, top[(k + 1) % n]), (mix(foot, c, .7), c, c)); far.tri(p(a, m0), p(b, top[(k + 1) % n]), p(b, m1), (mix(foot, c, .7), c, mix(foot, c, .7)))
        # a village over there has lit its windows too
        if layer < 2 and dice.random() < (.5 if layer == 0 else .35):
            for q in range(dice.choice((1, 2, 4))):
                t = lerp(a, b, dice.random()); y = top[k] * dice.uniform(.25, .7); w = .13 if layer == 0 else .17; u = Vector((-math.sin(t), 0, math.cos(t))) * w; c0 = Vector(p(t, y)) * (1 - .3 / r); c0.y = y; far.quad(c0 - u - Vector((0, w, 0)), c0 + u - Vector((0, w, 0)), c0 + u + Vector((0, w, 0)), c0 - u + Vector((0, w, 0)), dice.choice([(1, .74, .36), (1, .62, .28), (1, .84, .56)]), 1); far.quad(c0 - u + Vector((0, w, 0)), c0 + u + Vector((0, w, 0)), c0 + u - Vector((0, w, 0)), c0 - u - Vector((0, w, 0)), (1, .72, .36), 1)
for k in range(64):
    n = 64; a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; warm = max(0, -math.cos(a) * .55 - math.sin(a) * .84) ** 2; H9 = mix(HAZE, GLOWW, warm)
    for (r0, y0), (r1, y1), c0, c1 in (((14, .1), (24, .7), (.15, .25, .09), (.20, .27, .12)), ((24, .7), (40, 1.6), (.20, .27, .12), (.30, .28, .20)), ((40, 1.6), (92, 2.2), (.30, .28, .20), (.42, .31, .33))):
        c0, c1 = mix(c0, H9, (r0 - 14) / 60), mix(c1, H9, (r1 - 14) / 90); q = [(r0 * math.cos(a), y0, r0 * math.sin(a)), (r0 * math.cos(b), y0, r0 * math.sin(b)), (r1 * math.cos(b), y1, r1 * math.sin(b)), (r1 * math.cos(a), y1, r1 * math.sin(a))]; far.tri(q[0], q[1], q[2], (c0, c0, c1)); far.tri(q[0], q[2], q[3], (c0, c1, c1))

# ---- flowers and reeds
def flower(x, z, kind, s=1):
    g = ground(x, z); h = dice.uniform(.24, .46) * s; lx, lz = dice.uniform(-.06, .06), dice.uniform(-.06, .06); ph = dice.random(); top = Vector((x + lx, g + h, z + lz)); st = (.17, .30, .09)
    bloom.tri((x - .010, g, z), (x + .010, g, z), top, st, 0, (0, 0, .8), ph); bloom.tri((x, g, z - .010), (x, g, z + .010), top, st, 0, (0, 0, .8), ph)
    for q in range(3): a = dice.uniform(0, 6.28); bloom.leaf((x, g + .02 + .05 * q, z), (math.cos(a), .9, math.sin(a)), .16, .035, mix(st, LEAF2, dice.random() * .6), .3, ph)
    if kind == 'spire':
        col = mix((.50, .32, .80), (.82, .44, .74), dice.random())
        for q in range(17): a = q * 2.4; y = g + h * (.42 + .62 * q / 17); bloom.leaf((x + lx * .8, y, z + lz * .8), (math.cos(a), .45, math.sin(a)), .078 * (1 - q / 16), .030, mix(col, (1, .9, 1), .05 * q), .7, ph)
    else:
        col = {'daisy': (.96, .94, .88), 'poppy': (.90, .17, .09), 'gold': (.98, .66, .12), 'blue': (.34, .44, .92)}[kind]; n = 9 if kind == 'daisy' else 5; r = (.058 if kind == 'daisy' else .066) * s; up = .012 if kind == 'daisy' else .035; tilt = Vector((dice.uniform(-.3, .3), 1, dice.uniform(-.3, .3)))
        e = tilt.cross(Vector((0, 0, 1))).normalized(); f = e.cross(tilt).normalized(); tilt.normalize(); wide = .9 if kind == 'daisy' else 1.15
        for q in range(n): a = 2 * math.pi * q / n; w = math.pi / n * wide; P = lambda t, k, u: top + (e * math.cos(t) + f * math.sin(t)) * r * k + tilt * u; bloom.tri(top, P(a - w, .72, up * .7), P(a, 1, up), col, 0, (.8,) * 3, ph); bloom.tri(top, P(a, 1, up), P(a + w, .72, up * .7), tuple(c * .92 for c in col), 0, (.8,) * 3, ph)
        bloom.ball(top.x, top.y + .010, top.z, .017, .014, .017, (.92, .66, .12) if kind == 'daisy' else (.12, .08, .06), 0, 6, 4, sway=.8, phase=ph)
beds = [(-9.7, 5.2, 1.5, 'spire'), (-3.1, 8.3, 1.3, 'daisy'), (4.8, 9.6, 1.6, 'poppy'), (10.3, 1.3, 1.4, 'blue'), (12.8, 3.0, 1.2, 'spire'), (-11.4, .2, 1.5, 'gold'), (-6.0, -7.0, 1.0, 'daisy'), (-3.5, -7.4, .7, 'spire'), (8.0, 8.4, 1.2, 'daisy'), (-8.5, 9.6, 1.4, 'poppy'), (1.9, 11.9, 1.5, 'gold'), (12.0, -4.9, 1.0, 'daisy'), (-12.6, 4.4, 1.0, 'blue'), (6.3, -7.5, .7, 'poppy'), (-1.8, 11.4, 1.2, 'spire'), (9.6, -6.9, .9, 'spire'), (-9.6, -5.9, .9, 'blue')]
for x, z, r, kind in beds:
    for q in range(int(40 * r)):
        a = dice.uniform(0, 6.28); d = r * math.sqrt(dice.random()); px, pz = x + d * math.cos(a), z + d * math.sin(a)
        if water(px, pz) > .5 and path(px, pz) < .35 and not kept(px, pz): flower(px, pz, kind if dice.random() < .8 else dice.choice(['daisy', 'gold', 'blue']), 1.35 if kind == 'spire' else 1)
for q in range(260):
    a = dice.uniform(0, 6.28); d = math.sqrt(dice.random()); px, pz = HX * .93 * d * math.cos(a), HZ * .92 * d * math.sin(a)
    if water(px, pz) > .8 and path(px, pz) < .3 and pz > -8 and not kept(px, pz): flower(px, pz, dice.choice(['daisy', 'daisy', 'gold', 'blue']), .85)
def fern(x, z, r, seed):
    q = random.Random(seed); g = ground(x, z)
    for k in range(9):
        a = math.tau * k / 9 + q.uniform(-.2, .2); L = r * q.uniform(.75, 1.1); d = Vector((math.cos(a), 0, math.sin(a))); e = Vector((-d.z, 0, d.x)); ph = q.random()
        for i in range(7):
            t = (i + .5) / 7; p = Vector((x, g, z)) + d * L * t + Vector((0, L * (1.15 * t - .95 * t * t), 0))
            for s in (-1, 1): bloom.leaf(p, e * s + d * .35 + Vector((0, .1, 0)), L * .30 * math.sin(math.pi * (t * .85 + .12)), .045, mix(HEDGE2, LEAF2, t * .8), .3 + .5 * t, ph, normal=(0, 1, 0))
for k, (x, z, r) in enumerate(((-10.6, 7.0, .7), (-12.3, 6.4, .6), (11.0, 7.0, .65), (12.5, 5.4, .55), (-12.1, -3.9, .6), (12.4, -5.6, .55), (-9.0, 6.6, .5), (10.7, 4.6, .55), (6.0, 11.7, .6), (7.7, 11.0, .5), (-5.7, 12.3, .6), (-4.1, 11.6, .5), (3.9, 7.4, .4), (13.2, -1.0, .5))): fern(x, z, r, k)
reeds = part('Reeds', both=True)
for bx, bz, n in ((-7.2, 1.2, 60), (-6.6, 2.6, 46), (6.9, 1.5, 42), (5.2, 3.6, 46), (-5.2, -3.0, 40), (7.3, -1.2, 36), (-2.9, 4.3, 30), (3.4, -4.3, 24), (-7.4, -.6, 26)):
    for q in range(n):
        x, z = bx + dice.gauss(0, .42), bz + dice.gauss(0, .30)
        if not -.95 < water(x, z) < .3: continue
        h = dice.uniform(.6, 1.5); lx, lz = dice.gauss(0, .16), dice.gauss(0, .16); ph = dice.random(); a = dice.uniform(0, 3.14); dx, dz = .018 * math.cos(a), .018 * math.sin(a); y = min(ground(x, z), 0) - .05; col = mix((.19, .32, .10), (.42, .45, .16), dice.random())
        mid = Vector((x + lx * .35, y + h * .55, z + lz * .35)); tip = Vector((x + lx, y + h, z + lz)); D = Vector((dx, 0, dz)); base = Vector((x, y, z))
        reeds.quad(base - D, base + D, mid + D, mid - D, col, sway=(0, 0, .5, .5), phase=ph); reeds.tri(mid - D, mid + D, tip, tuple(c * 1.15 for c in col), 0, (.5, .5, 1.3), ph)
        if q % 4 == 0: reeds.lathe(tip.x, tip.y - .02, tip.z, [(0, .008), (.01, .024), (.17, .024), (.19, .006), (.26, .004)], 7, (.34, .18, .09)); [reeds.s.__setitem__(-1 - w, (1.3, ph)) for w in range(7 * 2 * 4 * 3)]

# ---- what floats: lily leaves with their flowers, the leaf and the lantern of the ring (each about its own middle)
def pad(p, x, z, r, turn, col, y=.018):
    n = 17
    for k in range(n):
        a, b = turn + .22 + (2 * math.pi - .44) * k / n, turn + .22 + (2 * math.pi - .44) * (k + 1) / n; rim = lambda t, q=1: (x + r * q * math.cos(t), y + (.016 + .012 * math.sin(5 * t)) * q * q, z + r * q * math.sin(t))
        vein = tuple(c * (1.18 if k % 2 else .92) for c in col); p.tri((x, y, z), rim(b, .8), rim(a, .8), (tuple(c * .7 for c in col), vein, vein)); p.quad(rim(a, .8), rim(b, .8), rim(b), rim(a), mix(col, (.44, .32, .14), .25)); p.tri(rim(a), rim(b), (x, y - .01, z), (.24, .10, .09))
def lily(p, x, z, s, col, y=.05):
    for ring, (n, r, up) in enumerate(((9, .185, .030), (8, .160, .085), (7, .120, .135), (5, .075, .165))):
        for k in range(n):   # cupped petals, three facets to each
            a = 2 * math.pi * (k + ring * .5) / n; d = Vector((math.cos(a), 0, math.sin(a))); e = Vector((-d.z, 0, d.x)); c = Vector((x, y, z)); m = c + d * r * .55 * s + Vector((0, up * .30 * s, 0)); w = .042 * s; tip = c + d * r * s + Vector((0, up * s, 0)); hi = Vector((0, .014 * s, 0)); tone = mix(mix(col, (1, .95, .92), .22 * ring), (1, 1, 1), 0); root = tuple(q * .72 for q in tone)
            p.tri(c, m + e * w + hi, m, (root, tone, tone)); p.tri(c, m, m - e * w + hi, (root, tone, tone)); p.tri(m, m + e * w + hi, tip, (tone, tone, mix(tone, (1, 1, 1), .25))); p.tri(m, tip, m - e * w + hi, (tone, mix(tone, (1, 1, 1), .25), tone))
    p.ball(x, y + .055 * s, z, .034 * s, .03 * s, .034 * s, (.98, .74, .20), .1, 8, 5, glow=.45)
pads = part('Lilies', both=True); used = [tuple(l) for l in PLAN['lanterns']]
for bx, bz, n in ((-5.0, 3.0, 11), (5.8, 2.5, 12), (6.3, -2.0, 9), (-6.2, -1.5, 10), (-2.0, 3.7, 7), (3.0, 3.7, 6), (-3.6, -3.4, 8), (3.7, -3.2, 6), (1.8, -3.9, 5)):
    for q in range(n):
        x, z = bx + dice.gauss(0, .75), bz + dice.gauss(0, .5); r = dice.uniform(.17, .44)
        if water(x, z) > -.3 or math.hypot(x, z) < 1.7 or abs(x) < 1.1 and z > 0 or any(math.hypot(x - a, z - b) < r + (.62 if (a, b) in PLAN['lanterns'] or [a, b] in PLAN['lanterns'] else .3) for a, b in used): continue
        used.append((x, z)); pad(pads, x, z, r, dice.uniform(0, 6.28), mix((.15, .31, .09), (.27, .41, .12), dice.random()))
        if q % 3 == 0: lily(pads, x + .05, z, dice.uniform(1.0, 1.45), dice.choice([(.94, .48, .64), (.95, .88, .84), (.96, .70, .74)]))
leaf = part('RingLeaf', shade=False, both=True); pad(leaf, 0, 0, .46, .4, (.18, .34, .10))
for k in range(5): a = 1.2 * k; lily(leaf, .33 * math.cos(a), .33 * math.sin(a), .55, (.96, .74, .80), .03)
ring = part('RingPaper', shade=False); ring.lathe(0, .05, 0, [(0, .13), (.05, .175), (.12, .193), (.20, .20), (.28, .19), (.34, .155), (.39, .10)], 16, [(.62, .50, .42), (.86, .78, .68), (1, 1, 1), (.95, .90, .84), (.74, .62, .52), (.50, .38, .30)], 1); frame = part('RingFrame', shade=False); frame.lathe(0, .02, 0, [(0, .16), (.05, .15)], 12, WOOD2); frame.lathe(0, .42, 0, [(0, .11), (.025, .10)], 12, BRASS)
for k in range(6): a = 2 * math.pi * k / 6; frame.rod((.2 * math.cos(a), .06, .2 * math.sin(a)), (.12 * math.cos(a), .44, .12 * math.sin(a)), .007, WOOD2, 4)
frog = part('Frog', shade=False)
G, G2 = (.26, .46, .10), (.50, .62, .22)
frog.ball(0, .045, 0, .045, .035, .06, G, 0, 10, 7); frog.ball(0, .068, .045, .034, .024, .032, G, 0, 9, 6); frog.ball(0, .035, .035, .034, .022, .045, G2, 0, 9, 6)
for s in (-1, 1):
    frog.ball(s * .02, .092, .05, .012, .012, .012, (.90, .70, .14), 0, 7, 5, glow=.25); frog.ball(s * .023, .094, .058, .006, .007, .006, (.01, .01, .01), 0, 6, 4)
    frog.ball(s * .045, .03, -.03, .02, .022, .038, G, 0, 7, 5); frog.rod((s * .05, .012, -.05), (s * .062, .008, .01), .009, G, 5); frog.rod((s * .032, .04, .03), (s * .046, .004, .062), .008, G2, 5)

# ---- who else is here (each about its own middle; Mod/StillWaterLife.cs moves them)
fish = part('Fish', shade=False, both=True)
for k in range(7):
    def F(j, i): t = j / 7; w = .034 * math.sin(math.pi * min(1, t * .92 + .06)) ** .8; a = math.tau * i / 8; return Vector((w * .6 * math.cos(a), w * math.sin(a), .11 - .19 * t))
    for i in range(8): fish.quad(F(k, i), F(k, i + 1), F(k + 1, i + 1), F(k + 1, i), mix((.98, .50, .14), (1, .84, .60), .5 - .5 * math.sin(math.tau * (i + .5) / 8)))
fish.tri((0, 0, -.07), (0, .045, -.14), (0, .0, -.115), (.98, .62, .22)); fish.tri((0, 0, -.07), (0, 0, -.115), (0, -.045, -.14), (.98, .62, .22)); fish.tri((0, .03, .03), (0, .055, -.02), (0, .025, -.03), (.98, .60, .20))
fly = part('Dragonfly', shade=False); fly.rod((0, 0, -.075), (0, 0, .015), .0045, (.18, .58, .66), 5); fly.ball(0, 0, .022, .009, .009, .014, (.20, .62, .60), 0, 7, 5); fly.ball(0, .001, .040, .010, .008, .007, (.10, .22, .20), 0, 7, 5)
wing = part('Wing', shade=False, both=True); wing.leaf((0, 0, .008), (1, .0, .16), .085, .018, (.66, .80, .84), 0, 0, normal=(0, 1, 0)); wing.leaf((0, 0, -.006), (1, .0, -.18), .078, .020, (.58, .74, .80), 0, 0, normal=(0, 1, 0))
FUR, FUR2 = (.16, .14, .17), (.92, .88, .82)
cat = part('Cat', shade=False); cat.ball(0, .13, -.02, .085, .13, .10, FUR, .02, 12, 8, smooth=True); cat.ball(0, .14, .05, .052, .085, .05, FUR2, .02, 10, 7, smooth=True)
for s in (-1, 1): cat.rod((s * .032, .12, .055), (s * .034, .012, .085), .018, FUR, 7); cat.ball(s * .034, .012, .092, .021, .013, .028, FUR2, 0, 8, 5); cat.ball(s * .072, .045, -.01, .035, .045, .07, FUR, 0, 9, 6)
head = part('CatHead', shade=False); head.ball(0, .035, .015, .062, .052, .054, FUR, .01, 12, 8, smooth=True); head.ball(0, .020, .058, .026, .018, .020, FUR2, 0, 9, 6); head.ball(0, .028, .076, .007, .005, .005, (.90, .50, .50), 0, 6, 4)
for s in (-1, 1): head.lathe(s * .038, .070, .008, [(0, .022), (.045, .001)], 6, FUR, squash=.6); head.ball(s * .026, .043, .060, .0115, .0125, .007, (.96, .80, .24), 0, 9, 6, glow=.6); head.ball(s * .026, .043, .0665, .004, .010, .003, (.01, .01, .01), 0, 6, 4)
tail = part('CatTail', shade=False); last = Vector((0, 0, 0))
for k in range(1, 9): t = k / 8; q = Vector((.10 * math.sin(t * 2.4), -.16 * t - .03 * math.sin(t * 6), -.03 * t)); tail.rod(last, q, .017 * (1.05 - .35 * t), FUR if k < 8 else FUR2, 7, r2=.017 * (1.0 - .35 * t)); last = q
record = part('Record', shade=False); record.lathe(0, 0, 0, [(0, .135), (.004, .135)], 24, (.10, .09, .11)); record.lathe(0, .004, 0, [(0, .045), (.001, .045)], 14, (.86, .30, .18)); record.box(.03, .006, 0, .03, .001, .006, CREAM); record.box(.09, .005, 0, .07, .0005, .004, (.40, .36, .36))
# two old machines who know one dance and are in no hurry
dance = part('Dancers', shade=False)
def machine(z, face, body, trim, tall, hat):
    n = 14; dance.lathe(0, .02, z, [(0, .15), (.10, .17), (.12, .13)], n, IRON)
    skirt = [(.12, .16), (.20, .27), (.55, .20), (.80, .17)] if hat == 'bow' else [(.12, .15), (.50, .17), (.80, .19)]
    dance.lathe(0, 0, z, skirt, n, [trim, body, body][:len(skirt) - 1]); dance.lathe(0, .80, z, [(0, .18), (.04, .20), (.30, .20), (.36, .14), (.38, .07)], n, [trim, body, body, trim]); dance.lathe(0, 1.18, z, [(0, .07), (.05, .07)], 10, IRON)
    dance.lathe(0, 1.23, z, [(0, .13), (.05, .165), (.20, .165), (.28, .12), (.32, .05), (.33, .0)], n, [body, (.86, .74, .54), body, body, body]); e = z + face * .155
    for s in (-1, 1): dance.ball(s * .062, 1.36, e, .034, .036, .018, (1, .92, .70), 0, 9, 6, glow=1); dance.ball(s * .062, 1.36, e + face * .014, .013, .014, .008, (.04, .03, .03), 0, 7, 5)
    if hat == 'bow':
        for s in (-1, 1): dance.ball(s * .075, 1.57, z, .07, .05, .035, (.88, .26, .30), 0, 9, 6)
        dance.ball(0, 1.57, z, .026, .03, .03, (.98, .80, .40), 0, 7, 5)
    else: dance.lathe(0, 1.53, z, [(0, .19), (.015, .19), (.017, .115), (.17, .125)], n, (.12, .10, .13)); dance.lathe(0, 1.55, z, [(0, .119), (.035, .121)], n, (.80, .22, .18))
machine(-.30, 1, (.70, .44, .22), BRASS, 1, 'hat'); machine(.30, -1, (.58, .70, .66), (.92, .62, .52), 1, 'bow')
dance.rod((.18, 1.04, -.28), (.30, 1.10, 0), .032, (.70, .44, .22), 7); dance.rod((.18, 1.04, .28), (.30, 1.10, 0), .032, (.58, .70, .66), 7); dance.ball(.31, 1.10, 0, .045, .045, .05, BRASS, 0, 9, 6)
dance.rod((-.18, 1.04, -.28), (-.20, .98, .10), .032, (.70, .44, .22), 7); dance.rod((-.18, 1.04, .28), (-.17, 1.10, -.14), .032, (.58, .70, .66), 7)

# ---------------------------------------------------------------- the light
MOVES = ('Fish', 'Dragonfly', 'Wing', 'Cat', 'CatHead', 'CatTail', 'Record', 'Dancers')
DRAFT = 'draft' in sys.argv
print('BUILT', {p.name: len(p.t) for p in parts}, 'lamps', len(lamps), flush=True)
sv, sf = [], []
for p in parts:
    if not p.solid or p.name in ('HandLong', 'HandShort', 'RingLeaf', 'RingPaper', 'RingFrame', 'Frog', 'Boat', 'Beyond', 'Flowers', 'Reeds', 'Lilies', *MOVES): continue
    k = len(sv); sv += p.v; sf += [(a + k, b + k, c + k) for a, b, c in p.t]
scene = BVHTree.FromPolygons(sv, sf)
WEST = Vector((-.55, 0, -.84)).normalized()
def step(a, b, x): t = max(0, min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t)
def sky(d):
    """As StillSky.shader has it, without the clouds."""
    h = max(0, d.y); f = math.hypot(d.x, d.z); w = min(1, max(0, (d.x * WEST.x + d.z * WEST.z) / f * .5 + .5)) if f > 1e-4 else .5
    low = mix((.44, .27, .40), (1.35, .66, .26), w ** 2.2); mid = mix((.24, .19, .38), (.80, .37, .40), w * w); top = (.075, .10, .27)
    return mix(mix(low, mid, step(0, .20, h)), top, step(.10, .80, h))
RAYS = []
for k in range(36):
    u = (k + .5) / 36; r = math.sqrt(u); a = k * 2.399963; RAYS.append((r * math.cos(a), math.sqrt(1 - u), r * math.sin(a)))
SKY = 4.6; LAMP = 1.55; FILL = (.10, .085, .11)
def light(p, n, two=False, soft=False):
    up = Vector((0, 1, 0)) if abs(n.y) < .9 else Vector((1, 0, 0)); e = n.cross(up).normalized(); f = n.cross(e); o = p + n * .02; got = [0, 0, 0]
    for x, y, z in (RAYS[::3] if soft else RAYS):
        d = e * x + n * y + f * z
        if d.y < -.05:
            c = (.075, .085, .05)
        elif scene.ray_cast(o, d, 14)[0] is None: c = sky(d)
        else: c = (.060, .048, .052)
        got = [g + q for g, q in zip(got, c)]
    k = SKY / (12 if soft else 36); got = [g * k for g in got]; got = [g + q for g, q in zip(got, FILL)]
    for x, y, z, col, reach in lamps:
        d = Vector((x, y, z)) - p; far = d.length
        if far > reach: continue
        d /= max(far, 1e-4); face = d.dot(n); face = (abs(face) * .5 + .4 if two else max(0, face) * .85 + .15 * max(0, face + .4))
        if face <= 0: continue
        fall = (1 - (far / reach) ** 2) ** 2 / (1 + .55 * far * far) * 2.4
        if fall < .004: continue
        hit = scene.ray_cast(o, d, max(0, far - .42))
        if hit[0] is not None: fall *= .12
        got = [g + q * fall * face * LAMP for g, q in zip(got, col)]
    return got
for p in parts:
    if not p.shade: p.lit = [(1, 1, 1)] * len(p.v) if p.name != 'Beyond' else [tuple(.62 + .30 * n.y + .55 * max(0, n.x * WEST.x + n.z * WEST.z) * q for q in (1.2, .8, .6)) for n in p.n]; continue
    cache, p.lit = {}, []
    for v, n in zip(p.v, p.n):
        key = (round(v.x, 2), round(v.y, 2), round(v.z, 2), round(n.x, 1), round(n.y, 1), round(n.z, 1))
        if key not in cache: cache[key] = light(v, n, p.both, DRAFT or p.name in ('Crowns', 'Hedge', 'Flowers', 'Reeds', 'Glasshouse'))
        p.lit.append(cache[key])
    print('LIT', p.name, len(cache), flush=True)
for p in parts:   # what is not lit here is drawn near lamps anyway: an even evening
    if p.name in ('HandLong', 'HandShort', 'RingLeaf', 'RingFrame', 'Frog', 'Fish', 'Dragonfly', 'Wing'): p.lit = [(1.25, .98, 1.0)] * len(p.v)

    if p.name in ('Cat', 'CatHead', 'CatTail', 'Record', 'Dancers'): p.lit = [tuple(c * (.62 + .50 * max(0, n.y) + .24 * abs(n.x)) for c in (1.30, .96, .66)) for n in p.n]

GRID = 72; soil = bytearray()
for j in range(GRID):
    for i in range(GRID):
        x, z = -18 + 36 * (i + .5) / GRID, -18 + 36 * (j + .5) / GRID; g = ground(x, z)
        inside = (x / HX) ** 2 + (z / HZ) ** 2 < 1.02 and water(x, z) > .35 and not terrace(x, z) and z > -8.6 and not (x < -10.4 and z < -7.9) and scene.ray_cast(Vector((x, g + .06, z)), Vector((0, 1, 0)), .6)[0] is None
        much = 1 - min(1, path(x, z) * 1.5) if inside else 0; c = light(Vector((x, g + .12, z)), Vector((0, 1, 0)), soft=True)
        soil += bytes(min(255, int(255 * (q / 2) ** .5)) for q in c) + bytes([int(255 * max(0, much))])

# ---------------------------------------------------------------- the file: colours are kept as square roots of a half
def pack(p):
    index, verts, tris = {}, [], []
    for v, n, c, g, (sw, ph), l, kind in zip(p.v, p.n, p.c, p.g, p.s, p.lit, p.k):
        col = tuple(min(255, int(255 * math.sqrt(max(0, a * (lerp(b, 1, g)) / 2)) + .5)) for a, b in zip(c, l))
        key = (tuple(round(q * 1000) for q in v), tuple(round(q * 100) for q in n), col, int(g * 255), min(255, int(sw * 100)), int(ph % 1 * 255), kind)
        tris.append(index.setdefault(key, len(index)))
        if index[key] == len(verts): verts.append(key)
    out = struct.pack('<ii', len(verts), len(tris))
    out += b''.join(struct.pack('<3f', *(q / 1000 for q in k[0])) for k in verts) + b''.join(struct.pack('<4b', *(max(-127, min(127, int(q * 1.27))) for q in k[1]), k[6]) for k in verts)
    out += b''.join(bytes(k[2]) + bytes([k[3]]) for k in verts) + b''.join(bytes([k[4], k[5]]) for k in verts) + struct.pack('<%di' % len(tris), *tris)
    return out, len(verts)
body = b''; count = 0
for p in parts:
    data, n = pack(p); count += n; name = p.name.encode(); body += struct.pack('<ii', len(name), int(p.both)) + name + data
raw = struct.pack('<ii', len(parts), GRID) + bytes(soil) + body
out = ROOT / 'Mod/StillWater/garden.bin'; out.write_bytes(gzip.compress(raw, 9, mtime=0))
print('WROTE', out.stat().st_size, 'bytes', count, 'vertices', sum(len(p.t) for p in parts), 'triangles', flush=True)
