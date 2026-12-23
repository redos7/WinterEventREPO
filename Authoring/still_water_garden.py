"""The garden on the far side of the ice, with its evening baked into the vertices.

    blender --background --factory-startup --python Authoring/still_water_garden.py

Everything is in its own upright metres (x, height, z; the station lies towards -z), triangles face numerically by
cross(b-a, c-a) as Unity's do. Light is cast here once: the sky by its colour in each direction, the lamps with their
shadows. Mod/StillWater/garden.bin holds the meshes and a small map of the light on the ground for the grass.
"""
import gzip, json, math, random, struct
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
PLAN = json.loads((ROOT / 'Server/data/still_water.json').read_text())
dice = random.Random(20)


def lerp(a, b, t): return a + (b - a) * t
def mix(a, b, t): return tuple(lerp(x, y, t) for x, y in zip(a, b))


class Part:
    """Polygons with a colour, how much they glow and how much the wind moves them."""
    def __init__(self, name, shade=True, both=False, solid=True):
        self.name, self.shade, self.both, self.solid = name, shade, both, solid
        self.v, self.n, self.c, self.g, self.s, self.t = [], [], [], [], [], []

    def tri(self, a, b, c, col, glow=0, sway=(0, 0, 0), phase=0, normals=None):
        k = len(self.v)
        n = (Vector(b) - Vector(a)).cross(Vector(c) - Vector(a))
        n = n.normalized() if n.length > 1e-9 else Vector((0, 1, 0))
        for i, p in enumerate((a, b, c)):
            self.v.append(Vector(p)); self.n.append(Vector(normals[i]).normalized() if normals else n)
            self.c.append(col[i] if isinstance(col[0], (tuple, list)) else col); self.g.append(glow); self.s.append((sway[i], phase))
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
        for key, f in faces.items():
            if key not in skip: self.quad(*[P(*q) for q in f], col, glow, cut)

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
            for f in ((p, q, s), (p, s, t)):
                n = (f[1] - f[0]).cross(f[2] - f[0]); mid = (f[0] + f[1] + f[2]) / 3 - a; mid -= d * mid.dot(d)
                self.tri(*(f if n.dot(mid) > 0 else (f[0], f[2], f[1])), col, glow)

    def ball(self, x, y, z, rx, ry, rz, col, rough=0, sides=8, rows=5, glow=0, seed=0, sway=0, phase=0):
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
                if j < rows - 1: self.tri(a, d, c, co, glow, (sway,) * 3, phase)
                if j > 0: self.tri(a, c, b, co, glow, (sway,) * 3, phase)

    def leaves(self, x, y, z, rx, ry, rz, count, size, cols, sway=1, seed=0, down=.55):
        """Cards on the outside of a crown, lit as the crown is."""
        r = random.Random(seed)
        for k in range(count):
            u = 1 - (1 + down) * r.random(); a = 2 * math.pi * r.random(); q = math.sqrt(max(0, 1 - u * u)); d = Vector((q * math.cos(a), u, q * math.sin(a)))
            deep = .80 + .30 * r.random(); p = Vector((x + d.x * rx * deep, y + d.y * ry * deep, z + d.z * rz * deep))
            n = (d + Vector((r.uniform(-.6, .6), r.uniform(-.3, .8), r.uniform(-.6, .6)))).normalized()
            e = n.cross(Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1)))).normalized(); f = n.cross(e); s = size * (.7 + .6 * r.random())
            col = mix(cols[0], cols[1], r.random()); col = tuple(c * (.65 + .35 * (u + 1) / 2) for c in col); ph = r.random()
            tip, left, right, back = p + e * s, p + f * s * .42, p - f * s * .42, p - e * s * .55
            self.tri(back, left, tip, col, 0, (sway * .7, sway, sway * 1.2), ph, (d, d, d)); self.tri(back, tip, right, col, 0, (sway * .7, sway * 1.2, sway), ph, (d, d, d))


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

GRASS, GRASS2, EARTH = (.10, .21, .055), (.16, .26, .07), (.17, .12, .075)
STONE, STONE2 = (.30, .27, .25), (.22, .20, .20)
WOOD, WOOD2, BARK = (.20, .105, .055), (.30, .17, .085), (.13, .085, .055)
CREAM, SLATE, IRON, BRASS = (.62, .50, .36), (.085, .10, .13), (.035, .035, .045), (.62, .40, .14)
PANE, PAPER = (1.0, .56, .20), (1.0, .66, .32)
LEAF, LEAF2, HEDGE, HEDGE2 = (.13, .25, .055), (.27, .35, .08), (.06, .135, .045), (.10, .19, .06)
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

lawn = part('Lawn')
N = 92; S = 34.8
def lawnpoint(i, j):
    x, z = -S / 2 + S * i / N, -S / 2 + S * j / N
    return x, z
def lawncolour(x, z):
    if terrace(x, z): return None
    n = .5 + .5 * math.sin(x * .9 + 1.3 * math.sin(z * .7)) * math.sin(z * 1.1 + x * .3)
    c = mix(GRASS, GRASS2, n); c = mix(c, EARTH, path(x, z) * .85); d = water(x, z)
    return mix(c, (.07, .065, .045), max(0, min(1, 1 - d / .45)))
for i in range(N):
    for j in range(N):
        cells = [lawnpoint(i, j), lawnpoint(i, j + 1), lawnpoint(i + 1, j + 1), lawnpoint(i + 1, j)]
        if all(water(*c) < -.45 for c in cells) or all((c[0] / HX) ** 2 + (c[1] / HZ) ** 2 > 1.35 for c in cells): continue
        q = [Vector((x, ground(x, z), z)) for x, z in cells]; cols = [lawncolour(x, z) or STONE2 for x, z in cells]
        def nrm(x, z): e = .25; return Vector((ground(x - e, z) - ground(x + e, z), 2 * e, ground(x, z - e) - ground(x, z + e))).normalized()
        ns = [nrm(x, z) for x, z in cells]
        lawn.tri(q[0], q[1], q[2], (cols[0], cols[1], cols[2]), normals=(ns[0], ns[1], ns[2])); lawn.tri(q[0], q[2], q[3], (cols[0], cols[2], cols[3]), normals=(ns[0], ns[2], ns[3]))

# ---- stones: the terrace, round the water, the steps
stones = part('Stones')
for side in (-1, 1):
    x = 4.3
    while x < 13:
        w = dice.uniform(.8, 1.25); z = -14.2
        while z < -8.5:
            d = dice.uniform(.7, 1.15); cx, cz = side * (x + w / 2), z + d / 2
            if not (cx < -10.6): stones.box(cx, ground(cx, cz) + .012, cz, w - .05, .07, min(d, -8.3 - z) - .05, mix(STONE, STONE2, dice.random()), cut=2, skip='d')
            z += d
        x += w
for k in range(58):
    a = 2 * math.pi * k / 58 + dice.uniform(-.03, .03); i = int(a / (2 * math.pi) * AROUND) % AROUND
    b = min(range(AROUND), key=lambda q: abs((math.atan2(shore[q][1], shore[q][0]) - a + math.pi) % (2 * math.pi) - math.pi)); r = math.hypot(*shore[b]) + dice.uniform(.02, .3)
    x, z = r * math.cos(a), r * math.sin(a)
    if abs(x) < 1.1 and z > 0 or abs(x) < .7 and z < 0 or dice.random() < .25: continue
    s = dice.uniform(.12, .34); stones.ball(x, ground(x, z) + s * .1, z, s * 1.3, s * .7, s, mix(STONE2, (.15, .17, .16), dice.random()), .22, 7, 4, seed=k)
for x, z, s in ((-9.6, 6.9, .7), (-9.0, 7.7, .42), (10.2, 4.0, .6), (4.4, 7.7, .45), (12.6, -1.4, .55)):
    stones.ball(x, ground(x, z) + s * .2, z, s * 1.2, s * .75, s, STONE2, .2, 8, 5, seed=int(x * 9))
stones.box(0, ground(0, -7.9) + .02, -7.75, 2.6, .16, 1.0, STONE, cut=(4, 2)); stones.box(0, ground(0, -8.1) + .12, -8.1, 2.1, .16, .5, STONE, cut=(4, 1))

# ---- the station
house = part('Station'); glass = part('Panes', solid=False)
BASE = .30
def wall(x0, x1, z, low, high, bays, face=1, along='x', door=()):
    """Timber frames with lit panes between them. face: which way it looks."""
    step = (x1 - x0) / bays
    def B(a, y, off, w, h, d, col, cut=1):
        if along == 'x': house.box(a, y, z + face * off, w, h, d, col, cut=cut)
        else: house.box(z + face * off, y, a, d, h, w, col, cut=cut)
    def Q(a0, a1, y0, y1, off, col, glow):
        if along == 'x': f = [(a0, y0, z + face * off), (a1, y0, z + face * off), (a1, y1, z + face * off), (a0, y1, z + face * off)]
        else: f = [(z + face * off, y0, a0), (z + face * off, y0, a1), (z + face * off, y1, a1), (z + face * off, y1, a0)]
        flip = (face > 0) != (along == 'x')
        # A lamp hangs in the room behind each bay, curtains are drawn aside, somebody has left a plant on the sill.
        A, B2, C, D = map(Vector, f); nu, nw = 8, 9; lx, ly = .5 + dice.uniform(-.1, .1), .70; plant = dice.random() < .45 and y0 > .6; px, tall = dice.uniform(.25, .75), dice.uniform(.22, .42)
        def at(i, j): return A.lerp(B2, i / nu).lerp(D.lerp(C, i / nu), j / nw)
        def tone(i, j):
            u, w = i / nu, j / nw; d = math.hypot((u - lx) * 1.5, w - ly); k = .42 + .85 * math.exp(-d * d * 5.5); c = mix((.80, .27, .07), (1.0, .70, .34), min(1, k)); c = tuple(q * k for q in c)
            fold = max(0, 1 - min(u, 1 - u) / (.16 + .10 * (1 - w) ** 2)); c = mix(c, (.42 + .1 * math.sin(i * 2.6), .13, .05), min(1, fold * 1.3))
            if w > .93: c = tuple(q * .6 for q in c)
            if plant and abs(u - px) < .19 * (1.2 - w / tall * .5) and w < tall: c = (.10, .085, .03)
            return c
        for i in range(nu):
            for j in range(nw):
                q = [at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1)]; t = [tone(i, j), tone(i + 1, j), tone(i + 1, j + 1), tone(i, j + 1)]
                for a, b, c in ((0, 1, 2), (0, 2, 3)):
                    if flip: b, c = c, b
                    glass.tri(q[a], q[b], q[c], (t[a], t[b], t[c]), glow)
    B((x0 + x1) / 2, (BASE + low) / 2, .02, x1 - x0, low - BASE, .16, WOOD, (bays * 2, 1)); B((x0 + x1) / 2, high + .16, .04, x1 - x0 + .2, .34, .24, WOOD2, (bays * 2, 1))
    B((x0 + x1) / 2, high - .55, .07, x1 - x0, .07, .1, WOOD2)
    for k in range(bays + 1): B(x0 + k * step, (BASE + high) / 2, .05, .17, high - BASE, .2, WOOD2, (1, 4))
    for k in range(bays):
        a, b = x0 + k * step + .08, x0 + (k + 1) * step - .08; m = (a + b) / 2; bottom = BASE if k in door else low
        warm = tuple(c * dice.uniform(.86, 1.08) for c in PANE)
        Q(a, b, bottom, high, -.02, warm, .92)
        for t in (1 / 3, 2 / 3): B(lerp(a, b, t), (bottom + high) / 2, .03, .045, high - bottom, .07, WOOD)
        for t in (.36, .68): B(m, lerp(bottom, high, t), .03, b - a, .04, .06, WOOD)
        if k in door: B(m, (bottom + high) / 2, .06, .09, high - bottom, .1, WOOD2); B(m + .12, 1.25, .12, .03, .24, .05, BRASS)
        elif dice.random() < .75:  # flowers in the window
            B(m, low + .02, .2, b - a - .2, .16, .2, WOOD2)
            for q in range(7): glow = dice.choice([(.72, .16, .20), (.85, .42, .12), (.72, .52, .75)]); xx = lerp(a + .15, b - .15, q / 6); p = (xx, low + .17, z + face * .22) if along == 'x' else (z + face * .22, low + .17, xx); house.ball(*p, .10, .08, .09, mix(glow, HEDGE2, .35 * dice.random()), .3, 5, 3, seed=q)
wall(-4.1, 4.1, -8.3, 1.0, 3.05, 5, 1, 'x', door=(2,))
wall(-14.3, -8.3, 4.1, 1.0, 3.05, 4, 1, 'z'); wall(-14.3, -8.3, -4.1, 1.0, 3.05, 4, -1, 'z')
wall(4.1, 13.1, -14.3, 1.0, 2.9, 6); wall(-13.1, -4.1, -14.3, 1.0, 2.9, 6)
house.box(0, BASE / 2 - .1, -11.3, 8.6, BASE + .4, 6.4, STONE, cut=(8, 1)); house.box(0, BASE / 2 - .1, -18.3, 26.6, BASE + .4, 8.3, STONE, cut=(16, 1))
def tiles(a, b, c, d, rows, cols):
    """A roof slope from the eave a-b up to the ridge d-c, in courses."""
    A, B, C, D = map(Vector, (a, b, c, d)); n = (B - A).cross(D - A).normalized()
    for r in range(rows):
        for k in range(cols):
            def at(u, w): return A.lerp(B, u).lerp(D.lerp(C, u), w)
            lift = n * .05; tone = mix(SLATE, (.14, .12, .15), dice.random())
            p, q, s, t = at(k / cols, r / rows) + lift, at((k + 1) / cols, r / rows) + lift, at((k + 1) / cols, (r + 1) / rows), at(k / cols, (r + 1) / rows)
            house.quad(p, q, s, t, tone); house.quad(at(k / cols, r / rows), at((k + 1) / cols, r / rows), q, p, tuple(c * .6 for c in tone))
E = 3.42
tiles((4.75, E, -7.6), (4.75, E, -14.6), (0, 5.35, -14.6), (0, 5.35, -7.6), 9, 12); tiles((-4.75, E, -14.6), (-4.75, E, -7.6), (0, 5.35, -7.6), (0, 5.35, -14.6), 9, 12)
house.quad((4.7, E - .04, -7.62), (0, 5.28, -7.62), (0, 5.28, -14.5), (4.7, E - .04, -14.5), WOOD, cut=3); house.quad((-4.7, E - .04, -14.5), (0, 5.28, -14.5), (0, 5.28, -7.62), (-4.7, E - .04, -7.62), WOOD, cut=3)
house.tri((-4.2, E - .1, -8.24), (4.2, E - .1, -8.24), (0, 5.2, -8.24), CREAM)
for s in (-1, 1): house.rod((s * 4.85, E, -7.58), (0, 5.42, -7.58), .085, WOOD2); house.rod((s * 2.5, E - .05, -8.15), (s * .9, 4.6, -8.15), .05, WOOD2)
for a, b in ((4.1, 13.5), (-13.5, -4.1)):
    tiles((a, 3.25, -13.7), (b, 3.25, -13.7), (b, 5.0, -18.3), (a, 5.0, -18.3), 9, 14); house.box((a + b) / 2, 3.2, -13.72, b - a, .1, .1, WOOD2)
    house.quad((a, 3.2, -14.3), (b, 3.2, -14.3), (b, 3.2, -13.7), (a, 3.2, -13.7), WOOD, cut=(8, 1))
# the clock tower
TZ = -10.6
house.box(0, 5.55, TZ, 1.75, 2.3, 1.75, WOOD, cut=(2, 3)); house.box(0, 6.75, TZ, 2.05, .14, 2.05, WOOD2); house.box(0, 4.95, TZ, 1.95, .12, 1.95, WOOD2)
for sx in (-1, 1):
    for sz in (-1, 1): house.box(sx * .86, 5.75, TZ + sz * .86, .16, 2.0, .16, WOOD2)
for r in range(6):
    w, w2 = 2.3 * (1 - r / 6) ** 1.25 + .05, 2.3 * (1 - (r + 1) / 6) ** 1.25 + .05; y, y2 = 6.82 + r * .34, 6.82 + (r + 1) * .34
    house.lathe(0, 0, TZ, [(y, w * .7), (y2, w2 * .7)], 4, mix(SLATE, (.14, .12, .15), dice.random()), cap=False, smooth=False)
house.rod((0, 8.8, TZ), (0, 9.5, TZ), .03, BRASS); house.ball(0, 9.55, TZ, .1, .1, .1, BRASS, 0, 6, 4)
def dial(cx, cy, cz, r, turn=0):
    """A lit face; its hands are separate and go backwards."""
    ct, st = math.cos(turn), math.sin(turn)
    def D(a, q, off): return (cx + q * math.sin(a) * ct + off * st, cy + q * math.cos(a), cz - q * math.sin(a) * st + off * ct)
    for k in range(32):
        a, b = 2 * math.pi * k / 32, 2 * math.pi * (k + 1) / 32
        glass.tri(D(0, 0, .06), D(b, r * .93, .06), D(a, r * .93, .06), (1, .80, .50), .95)
        house.quad(D(a, r * .92, .10), D(b, r * .92, .10), D(b, r * 1.08, .10), D(a, r * 1.08, .10), BRASS)
        house.quad(D(a, r * 1.08, .10), D(b, r * 1.08, .10), D(b, r * 1.08, -.05), D(a, r * 1.08, -.05), WOOD)
    for k in range(12):
        a = 2 * math.pi * k / 12; w = .05 if k % 3 else .09
        house.quad(D(a - w, r * .74, .075), D(a - w * .8, r * .89, .075), D(a + w * .8, r * .89, .075), D(a + w, r * .74, .075), IRON)
dial(0, 5.88, TZ + .89, .68); dial(.89, 5.88, TZ, .68, math.pi / 2); dial(-.89, 5.88, TZ, .68, -math.pi / 2); dial(0, 4.12, -8.2, .5)
for name, long, wide in (('HandLong', .56, .035), ('HandShort', .37, .055)):
    h = part(name, shade=False); h.quad((-wide, -.09, 0), (-wide * .35, long, 0), (wide * .35, long, 0), (wide, -.09, 0), IRON); h.quad((wide, -.09, 0), (wide * .35, long, 0), (-wide * .35, long, 0), (-wide, -.09, 0), IRON)
for x in (-2.46, 2.46): lamps.append((x, 2.2, -7.9, (1, .58, .24), 5.5)); house.rod((x, 2.95, -8.2), (x, 2.8, -7.8), .025, IRON); house.lathe(x, 2.32, -7.8, [(0, .05), (.06, .16), (.36, .13), (.46, .04)], 7, PAPER, .95)
for x in (6.5, 11.0, -6.5): lamps.append((x, 1.9, -13.6, (1, .56, .24), 5.5))
lamps.append((0, 1.6, -7.2, (1, .6, .28), 4.5))

# ---- the glasshouse in the corner
def glasshouse():
    x0, x1, z0, z1 = -15.6, -10.75, -14.1, -8.3; y0 = .25
    for (ax, az), (bx, bz) in (((x1, z0), (x1, z1)), ((x1, z1), (x0, z1))):
        L = math.hypot(bx - ax, bz - az); n = 6; ux, uz = (bx - ax) / L, (bz - az) / L; ox, oz = -uz * -1, ux * -1
        house.box((ax + bx) / 2, .45, (az + bz) / 2, L if az == bz else .24, .6, .24 if az == bz else L, STONE, cut=(5, 1) if az == bz else 3)
        for k in range(n + 1): house.rod((ax + ux * L * k / n, .7, az + uz * L * k / n), (ax + ux * L * k / n, 2.35, az + uz * L * k / n), .035, CREAM)
        for y in (.76, 1.55, 2.35): house.rod((ax, y, az), (bx, y, bz), .03, CREAM)
        for k in range(n):
            p, q = (ax + ux * L * k / n, az + uz * L * k / n), (ax + ux * L * (k + 1) / n, az + uz * L * (k + 1) / n)
            glass.quad((p[0], .76, p[1]), (p[0], 2.35, p[1]), (q[0], 2.35, q[1]), (q[0], .76, q[1]), (.42, .50, .20), .55, 2)
    xm = (x0 + x1) / 2
    glass.quad((x1, 2.35, z1), (x1, 2.35, z0), (xm, 3.9, z0), (xm, 3.9, z1), (.30, .36, .17), .5, 3)
    glass.tri((x1, 2.35, z1), (xm, 3.9, z1), (x0, 2.35, z1), (.36, .42, .18), .5)
    for k in range(7): z = lerp(z0, z1, k / 6); house.rod((x1, 2.35, z), (xm, 3.92, z), .03, CREAM)
    house.rod((xm, 3.92, z0), (xm, 3.92, z1), .05, CREAM); house.rod((x0, 2.35, z1), (xm, 3.92, z1), .04, CREAM)
    for k in range(12):
        z = lerp(z0 + .5, z1 - .5, k / 11); house.ball(x1 + .16, .55, z, .2, .22, .24, mix(HEDGE, LEAF2, dice.random()), .3, 6, 4, seed=k)
    lamps.append((x1 + .5, 1.7, -10.2, (.75, .8, .3), 4.5)); lamps.append((-12.6, 1.6, z1 + .6, (.8, .8, .32), 4.5))
glasshouse()

# ---- the jetty and the boat
deck = part('Jetty')
for k in range(27):
    z = 1.98 + k * .195; deck.box(dice.uniform(-.02, .02), .295 + dice.uniform(-.006, .006), z, 1.46, .05, .172, mix(WOOD2, (.34, .22, .12), dice.random()), cut=(3, 1))
for s in (-1, 1):
    deck.rod((s * .62, .22, 1.95), (s * .62, .22, 7.2), .06, WOOD)
    for z in (2.05, 3.6, 5.1, 6.6): deck.rod((s * .70, -.25, z), (s * .70, .62 if z < 6 else .8, z), .06, BARK, 6)
    for a, b in ((2.05, 3.6), (3.6, 5.1), (5.1, 6.6)):
        for q in range(6): f = lambda t: (s * .70, .56 - .5 * t * (1 - t) + (.12 * max(0, lerp(a, b, t) - 5.1) / 1.5), lerp(a, b, t)); deck.rod(f(q / 6), f((q + 1) / 6), .014, CREAM, 4)
for s in (-1, 1): deck.lathe(s * .70, .62, 2.05, [(0, .03), (.03, .11), (.20, .13), (.27, .05)], 7, PAPER, .95); lamps.append((s * .70, .8, 2.05, (1, .55, .22), 3.6))
boat = part('Boat')
def hull(t, side, r): w = math.sin(math.pi * min(1, .12 + t * .88)) ** .55 * .52; return Vector((side * w * r, .30 + .16 * (2 * t - 1) ** 2 if r > .9 else .30 * r * r * .9 - .02, lerp(-1.35, 1.35, t)))
for k in range(12):
    a, b = k / 12, (k + 1) / 12
    for s in (-1, 1):
        for r0, r1 in ((.0, .45), (.45, .75), (.75, 1)):
            q = [hull(a, s, r0), hull(b, s, r0), hull(b, s, r1), hull(a, s, r1)]; tone = (.42, .13, .10) if r1 == 1 else (.30, .095, .075)
            boat.quad(*(q if s < 0 else q[::-1]), tone); boat.quad(*[p + Vector((-s * .03, .015, 0)) for p in (q[::-1] if s < 0 else q)], WOOD2)
        boat.rod(hull(a, s, 1), hull(b, s, 1), .028, CREAM, 5)
for z in (-.55, .35): boat.box(0, .25, z, .92, .035, .24, WOOD2)
boat.rod((-.75, .33, -.5), (.25, .30, 1.1), .02, CREAM, 5); boat.box(-.86, .335, -.7, .12, .02, .42, CREAM, yaw=.55); boat.ball(0, .36, -.55, .16, .1, .13, (.70, .30, .22), .1, 7, 4)

# ---- lamps on their posts, the lights strung between them
post = part('Posts'); paper = part('Paper', solid=False)
def lantern(x, y, z, r, col=PAPER):
    bands = [(0, .35), (.14, .62), (.32, .84), (.55, .97), (.80, 1.03), (1.05, 1.02), (1.30, .93), (1.53, .76), (1.72, .54), (1.88, .35)]
    tone = [tuple(c * k for c in mix(col, (1, .30, .08), 1 - k)) for k in (.42, .60, .80, .96, 1.0, .94, .78, .58, .40)]   # brightest by the flame
    paper.lathe(x, y - r * .95, z, [(h * r, w * r) for h, w in bands], 14, tone, .97)
    for h, w in bands[1:-1]:
        for q in range(14): a, b = 2 * math.pi * q / 14, 2 * math.pi * (q + 1) / 14; paper.rod((x + w * 1.012 * r * math.cos(a), y - r * .95 + h * r, z + w * 1.012 * r * math.sin(a)), (x + w * 1.012 * r * math.cos(b), y - r * .95 + h * r, z + w * 1.012 * r * math.sin(b)), .0035, (.34, .13, .05), 3, glow=.6)
    post.lathe(x, y - r * 1.04, z, [(0, r * .38), (r * .12, r * .38)], 8, IRON); post.lathe(x, y + r * .9, z, [(0, r * .38), (r * .12, r * .30)], 8, IRON)
for x, z in PLAN['lamps']:
    g = ground(x, z); s = -1 if x > 0 else 1
    post.box(x, g + 1.25, z, .11, 2.6, .11, WOOD, cut=(1, 5)); post.box(x + s * .28, g + 2.42, z, .85, .09, .09, WOOD2); post.rod((x, g + 2.0, z), (x + s * .42, g + 2.4, z), .03, WOOD2)
    post.lathe(x, g - .05, z, [(0, .24), (.14, .2), (.2, .09)], 7, STONE); post.rod((x + s * .55, g + 2.4, z), (x + s * .55, g + 2.26, z), .012, IRON, 4)
    lantern(x + s * .55, g + 2.0, z, .25); lamps.append((x + s * .55, g + 2.0, z, (1, .56, .22), 7.5))
def string(a, b, sag, n, cols):
    a, b = Vector(a), Vector(b); last = a
    for k in range(1, n + 1):
        t = k / n; p = a.lerp(b, t) - Vector((0, 4 * sag * t * (1 - t), 0)); post.rod(last, p, .008, IRON, 3)
        if k < n: paper.ball(p.x, p.y - .07, p.z, .045, .055, .045, cols[k % len(cols)], 0, 6, 4, glow=1)
        last = p
WARM = [(1, .62, .24), (1, .76, .40), (1, .52, .20)]
string((4.3, 3.2, -8.3), (12.6, 3.0, -9.2), .5, 20, WARM); string((4.3, 3.3, -13.9), (13.0, 3.1, -13.6), .4, 20, WARM); string((8.5, 3.0, -9.0), (8.6, 3.1, -14.0), .25, 11, WARM)
string((-4.3, 3.2, -8.3), (-10.7, 2.7, -8.7), .4, 15, WARM); string((-4.3, 3.3, -13.9), (-10.7, 2.8, -13.6), .4, 15, WARM); string((-7.6, 2.75, -8.6), (-7.4, 2.95, -13.9), .25, 11, WARM)
for x, z in ((7, -11), (11, -11), (-7, -11)): lamps.append((x, 2.6, z, (1, .6, .27), 5))

# ---- tables, benches
seat = part('Tables')
for x, z in PLAN['tables']:
    g = ground(x, z) + .04; seat.lathe(x, g, z, [(0, .22), (.05, .2), (.07, .045), (.70, .04), (.72, .1)], 8, IRON); cloth = dice.choice([(.62, .58, .50), (.50, .20, .17), (.34, .42, .50)])
    seat.lathe(x, g + .72, z, [(0, .1), (0, .47), (.025, .46)], 14, cloth)
    for i in range(14): a, b = 2 * math.pi * i / 14, 2 * math.pi * (i + 1) / 14; d = lambda t, r, y: (x + r * math.cos(t), y, z + r * math.sin(t)); seat.quad(d(a, .47, g + .735), d(b, .47, g + .735), d(b, .50 + .03 * math.sin(5 * b), g + .52), d(a, .50 + .03 * math.sin(5 * a), g + .52), cloth)
    seat.lathe(x, g + .745, z, [(0, .05), (.03, .06), (.16, .055)], 8, PAPER, .95); lamps.append((x, g + 1.0, z, (1, .52, .2), 2.6))
    for q in range(3): a = 2 * math.pi * q / 3 + x; px, pz = x + .2 * math.cos(a), z + .2 * math.sin(a); seat.lathe(px, g + .745, pz, [(0, .035), (.09, .042), (.1, .03)], 6, (.45, .30, .16))
    for q in range(3):
        a = 2 * math.pi * q / 3 + .6 + z; px, pz = x + .82 * math.cos(a), z + .82 * math.sin(a); seat.lathe(px, g + .42, pz, [(0, .17), (.05, .18)], 9, WOOD2)
        for t in range(3): b = a + 2 * math.pi * t / 3; seat.rod((px + .17 * math.cos(b), g, pz + .17 * math.sin(b)), (px + .1 * math.cos(b), g + .43, pz + .1 * math.sin(b)), .018, IRON, 4)
for x, z, yaw in PLAN['benches']:
    g = ground(x, z); c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); at = lambda a, b: (x + a * c + b * s, z - a * s + b * c); back = -.2
    for b in (-.13, .02, .17): q = at(0, b); seat.box(q[0], g + .45, q[1], 1.56, .035, .13, WOOD2, math.radians(yaw), cut=(4, 1))
    for h in (.62, .78): q = at(0, back - .03); seat.box(q[0], g + h, q[1], 1.56, .11, .03, WOOD2, math.radians(yaw), cut=(4, 1))
    for a in (-.66, .66): q = at(a, .14); w = at(a, back); seat.rod((q[0], g, q[1]), (q[0], g + .43, q[1]), .025, IRON); seat.rod((w[0], g, w[1]), (w[0], g + .86, w[1]), .025, IRON); seat.rod((q[0], g + .43, q[1]), (w[0], g + .43, w[1]), .025, IRON)

# ---- trees that hold lanterns, the hedge, what stands beyond it
wood = part('Trunks'); crown = part('Crowns', both=True)
for k, (x, z, s) in enumerate(PLAN['trees']):
    g = ground(x, z) - .1; lean = lambda h, a=.05 * math.sin(k * 2), b=.05 * math.cos(k * 3): (a * h * s, b * h * s)
    wood.lathe(x, g, z, [(0, .42 * s), (.25, .29 * s), (1.0, .22 * s), (2.2, .19 * s), (3.1, .16 * s)], 8, BARK, bend=lean, cap=False)
    fork = Vector((x + lean(3.0)[0], g + 3.0, z + lean(3.0)[1])); tips = []
    for q in range(6):
        a = 2 * math.pi * q / 6 + k; tip = fork + Vector((math.cos(a) * 1.55 * s, .55 + .8 * dice.random(), math.sin(a) * 1.55 * s)); wood.rod(fork - Vector((0, .5, 0)), tip, .11 * s, BARK, 6, r2=.04 * s); tips.append(tip)
    tips.append(fork + Vector((0, 1.9 * s, 0))); tips.append(fork + Vector((.5, 1.2 * s, -.4)))
    for q, tip in enumerate(tips):
        r = (1.05 + .35 * dice.random()) * s; crown.ball(tip.x, tip.y + .2, tip.z, r * .86, r * .66, r * .86, mix(LEAF, HEDGE, .35), .2, 9, 6, seed=k * 10 + q, sway=.5, phase=.1 * q)
        crown.leaves(tip.x, tip.y + .2, tip.z, r, r * .78, r, 150, .21, (LEAF, LEAF2), 1.0, k * 10 + q)
    a = math.atan2(-z, -x) + (.5 if k % 2 else -.5); hx, hz = x + 1.45 * s * math.cos(a), z + 1.45 * s * math.sin(a); wood.rod(fork, (hx, g + 3.35, hz), .05, BARK, 5)
    post.rod((hx, g + 3.3, hz), (hx, g + 2.75, hz), .01, IRON, 3); lantern(hx, g + 2.45, hz, .27, (1, .60, .27)); lamps.append((hx, g + 2.45, hz, (1, .55, .22), 6.5))
hedge = part('Hedge', both=True)
for k in range(110):
    a = 2 * math.pi * k / 110; x, z = (HX + .35) * math.cos(a), (HZ + .35) * math.sin(a)
    if z < -13.3 or (x < -10.2 and z < -7.6): continue
    g = ground(x * .97, z * .97) - .1; h = 1.15 + .2 * math.sin(a * 5) + .12 * dice.random(); hedge.ball(x, g + h * .42, z, .62, h * .72, .62, mix(HEDGE, HEDGE2, dice.random() * .6), .16, 8, 5, seed=k, sway=.15)
    hedge.leaves(x, g + h * .45, z, .66, h * .75, .66, 26, .12, (HEDGE, HEDGE2), .5, k, .2)
    if k % 3 == 0:
        col = [(.75, .30, .45), (.85, .70, .62), (.62, .40, .78)][(k // 12) % 3]; nx, nz = -math.cos(a), -math.sin(a)
        for q in range(9): hedge.ball(x + nx * .55 + dice.uniform(-.4, .4), g + dice.uniform(.35, h), z + nz * .55 + dice.uniform(-.4, .4), .065, .055, .065, mix(col, (1, 1, 1), .2 * dice.random()), .2, 5, 3, seed=q)
far = part('Beyond', shade=False)
for k in range(64):
    a = 2 * math.pi * (k + dice.random() * .7) / 64; r = dice.uniform(21, 36); x, z = r * math.cos(a), r * math.sin(a)
    if abs(x) < 15 and z < 0 and r < 27: continue
    s = dice.uniform(1.5, 2.9); tone = mix((.045, .075, .055), (.10, .075, .085), (r - 21) / 15); y = .5 + (r - 14) * .05
    if k % 3: far.ball(x, y + 1.9 * s, z, 1.25 * s, 1.25 * s, 1.25 * s, tone, .2, 8, 6, seed=k); far.ball(x + s * .7, y + 1.4 * s, z, .8 * s, .8 * s, .8 * s, tone, .2, 7, 5, seed=k + 99); far.rod((x, y - .5, z), (x, y + 1.4 * s, z), .17 * s, tuple(c * .6 for c in BARK))
    else:
        for q in range(4): far.lathe(x, y + q * .85 * s, z, [(0, (1.1 - .24 * q) * s), (1.35 * s, .02)], 8, tuple(c * .8 for c in tone))
for layer, (r, high, tone) in enumerate(((58, 6.5, (.12, .085, .12)), (80, 12, (.19, .115, .16)))):
    n = 72; top = [high * (.35 + .65 * abs(math.sin(k * .53 + layer) * math.sin(k * .23 + 2 * layer + 1))) + dice.uniform(0, high * .12) for k in range(n)]
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; p = lambda t, y: (r * math.cos(t), y, r * math.sin(t))
        far.quad(p(a, -1), p(a, top[k]), p(b, top[(k + 1) % n]), p(b, -1), tone)
for k in range(48):
    n = 48; a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
    for (r0, y0), (r1, y1), tone in (((14, .1), (24, .7), (.05, .085, .04)), ((24, .7), (40, 1.6), (.06, .075, .05)), ((40, 1.6), (90, 2.2), (.10, .08, .09))):
        far.quad((r0 * math.cos(a), y0, r0 * math.sin(a)), (r0 * math.cos(b), y0, r0 * math.sin(b)), (r1 * math.cos(b), y1, r1 * math.sin(b)), (r1 * math.cos(a), y1, r1 * math.sin(a)), tone)

# ---- flowers and reeds
bloom = part('Flowers', both=True)
def flower(x, z, kind, s=1):
    g = ground(x, z); h = dice.uniform(.22, .42) * s; lx, lz = dice.uniform(-.06, .06), dice.uniform(-.06, .06); ph = dice.random(); top = Vector((x + lx, g + h, z + lz)); st = (.10, .20, .06)
    bloom.tri((x - .008, g, z), (x + .008, g, z), top, st, 0, (0, 0, .8), ph); bloom.tri((x, g, z - .008), (x, g, z + .008), top, st, 0, (0, 0, .8), ph)
    for q in range(2): a = dice.uniform(0, 6.28); bloom.tri((x, g + .02, z), (x + .11 * math.cos(a), g + .14, z + .11 * math.sin(a)), (x + .03 * math.cos(a + 1), g + .07, z + .03 * math.sin(a + 1)), st, 0, (0, .3, .1), ph)
    if kind == 'spire':
        col = mix((.36, .20, .62), (.62, .28, .58), dice.random())
        for q in range(7): a = q * 2.4; r = .035 * (1 - q / 9); y = g + h * (.55 + .5 * q / 7); bloom.ball(x + lx * .8 + r * math.cos(a), y, z + lz * .8 + r * math.sin(a), .026, .03, .026, col, .2, 4, 3, seed=q, sway=.7, phase=ph)
    else:
        col = {'daisy': (.80, .78, .70), 'poppy': (.72, .10, .05), 'gold': (.85, .52, .06), 'blue': (.20, .28, .72)}[kind]; n = 7 if kind == 'daisy' else 5; r = (.055 if kind == 'daisy' else .06) * s
        for q in range(n): a, b = 2 * math.pi * q / n, 2 * math.pi * (q + .8) / n; bloom.tri(top, top + Vector((r * math.cos(b), .018, r * math.sin(b))), top + Vector((r * math.cos(a), .018, r * math.sin(a))), col, 0, (.8,) * 3, ph)
        bloom.ball(top.x, top.y + .008, top.z, .018, .014, .018, (.75, .50, .06), 0, 5, 3, sway=.8, phase=ph)
beds = [(-9.7, 5.2, 1.5, 'spire'), (-3.1, 8.3, 1.3, 'daisy'), (4.8, 9.6, 1.6, 'poppy'), (10.3, 1.3, 1.4, 'blue'), (12.8, 3.0, 1.2, 'spire'), (-11.4, .2, 1.5, 'gold'), (-6.0, -7.0, 1.0, 'daisy'), (3.4, -7.3, .8, 'spire'), (-3.5, -7.4, .7, 'spire'), (8.0, 8.4, 1.2, 'daisy'), (-8.5, 9.6, 1.4, 'poppy'), (1.9, 11.9, 1.5, 'gold'), (12.0, -4.9, 1.0, 'daisy'), (-12.6, 4.4, 1.0, 'blue'), (5.9, -7.6, .7, 'poppy')]
for x, z, r, kind in beds:
    for q in range(int(34 * r)):
        a = dice.uniform(0, 6.28); d = r * math.sqrt(dice.random()); px, pz = x + d * math.cos(a), z + d * math.sin(a)
        if water(px, pz) > .5 and path(px, pz) < .35: flower(px, pz, kind if dice.random() < .8 else dice.choice(['daisy', 'gold', 'blue']), 1.15 if kind == 'spire' else 1)
for q in range(170):
    a = dice.uniform(0, 6.28); d = math.sqrt(dice.random()); px, pz = HX * .93 * d * math.cos(a), HZ * .92 * d * math.sin(a)
    if water(px, pz) > .8 and path(px, pz) < .3 and pz > -8 : flower(px, pz, dice.choice(['daisy', 'daisy', 'gold', 'blue']), .85)
reeds = part('Reeds', both=True)
for bx, bz, n in ((-7.2, 1.2, 46), (-6.6, 2.6, 34), (6.9, 1.5, 30), (5.2, 3.6, 36), (-5.2, -3.0, 30), (7.3, -1.2, 26), (-2.9, 4.3, 24), (3.4, -4.3, 18)):
    for q in range(n):
        x, z = bx + dice.gauss(0, .42), bz + dice.gauss(0, .30)
        if not -.95 < water(x, z) < .3: continue
        h = dice.uniform(.6, 1.45); lx, lz = dice.gauss(0, .13), dice.gauss(0, .13); ph = dice.random(); a = dice.uniform(0, 3.14); dx, dz = .014 * math.cos(a), .014 * math.sin(a); y = min(ground(x, z), 0) - .05; col = mix((.10, .19, .06), (.24, .27, .09), dice.random())
        mid = Vector((x + lx * .35, y + h * .55, z + lz * .35)); tip = Vector((x + lx, y + h, z + lz)); D = Vector((dx, 0, dz)); base = Vector((x, y, z))
        reeds.quad(base - D, base + D, mid + D, mid - D, col, sway=(0, 0, .5, .5), phase=ph); reeds.tri(mid - D, mid + D, tip, col, 0, (.5, .5, 1.3), ph)
        if q % 4 == 0: reeds.lathe(tip.x, tip.y - .02, tip.z, [(0, .008), (.01, .022), (.17, .022), (.19, .006), (.26, .004)], 5, (.19, .095, .045)); [reeds.s.__setitem__(-1 - w, (1.3, ph)) for w in range(5 * 2 * 4 * 3)]

# ---- what floats: lily leaves with their flowers, the leaf and the lantern of the ring (each about its own middle)
def pad(p, x, z, r, turn, col, y=.018):
    n = 13
    for k in range(n):
        a, b = turn + .28 + (2 * math.pi - .56) * k / n, turn + .28 + (2 * math.pi - .56) * (k + 1) / n; rim = lambda t: (x + r * math.cos(t), y + .012 + .01 * math.sin(5 * t), z + r * math.sin(t))
        p.tri((x, y, z), rim(b), rim(a), (tuple(c * .7 for c in col), col, col)); p.tri(rim(a), rim(b), (x, y - .01, z), (.16, .07, .06))
def lily(p, x, z, s, col, y=.05):
    for ring, (n, r, up) in enumerate(((8, .16, .045), (7, .125, .09), (5, .08, .125))):
        for k in range(n):
            a = 2 * math.pi * (k + ring * .5) / n; d = Vector((math.cos(a), 0, math.sin(a))); e = Vector((-d.z, 0, d.x)); c = Vector((x, y, z)); tip = c + d * r * s + Vector((0, up * s, 0)); m = c + d * r * .55 * s + Vector((0, up * .35 * s, 0))
            tone = mix(col, (1, .92, .88), .2 * ring); p.tri(c, m + e * .035 * s, m - e * .035 * s, tone); p.tri(m - e * .035 * s, m + e * .035 * s, tip, tone)
    p.ball(x, y + .06 * s, z, .03 * s, .03 * s, .03 * s, (.85, .55, .10), 0, 6, 4, glow=.3)
pads = part('Lilies', both=True); used = [tuple(l) for l in PLAN['lanterns']]
for bx, bz, n in ((-5.0, 3.0, 9), (5.8, 2.5, 10), (6.3, -2.0, 7), (-6.2, -1.5, 8), (-2.0, 3.7, 6), (3.0, 3.7, 5), (-3.6, -3.4, 6), (3.7, -3.2, 4)):
    for q in range(n):
        x, z = bx + dice.gauss(0, .75), bz + dice.gauss(0, .5); r = dice.uniform(.17, .42)
        if water(x, z) > -.3 or math.hypot(x, z) < 1.7 or abs(x) < 1.1 and z > 0 or any(math.hypot(x - a, z - b) < r + (.62 if (a, b) in PLAN['lanterns'] or [a, b] in PLAN['lanterns'] else .3) for a, b in used): continue
        used.append((x, z)); pad(pads, x, z, r, dice.uniform(0, 6.28), mix((.09, .20, .06), (.17, .27, .08), dice.random()))
        if q % 3 == 0: lily(pads, x + .05, z, dice.uniform(.9, 1.3), dice.choice([(.82, .35, .50), (.80, .72, .70), (.85, .55, .60)]))
leaf = part('RingLeaf', shade=False, both=True); pad(leaf, 0, 0, .46, .4, (.12, .24, .07))
for k in range(5): a = 1.2 * k; lily(leaf, .33 * math.cos(a), .33 * math.sin(a), .5, (.82, .60, .66), .03)
ring = part('RingPaper', shade=False); ring.lathe(0, .05, 0, [(0, .13), (.05, .175), (.12, .193), (.20, .20), (.28, .19), (.34, .155), (.39, .10)], 14, [(.62, .50, .42), (.86, .78, .68), (1, 1, 1), (.95, .90, .84), (.74, .62, .52), (.50, .38, .30)], 1); frame = part('RingFrame', shade=False); frame.lathe(0, .02, 0, [(0, .16), (.05, .15)], 12, WOOD); frame.lathe(0, .42, 0, [(0, .11), (.025, .10)], 12, IRON)
for k in range(6): a = 2 * math.pi * k / 6; frame.rod((.2 * math.cos(a), .06, .2 * math.sin(a)), (.12 * math.cos(a), .44, .12 * math.sin(a)), .007, WOOD, 4)
frog = part('Frog', shade=False)
G, G2 = (.16, .30, .06), (.30, .40, .12)
frog.ball(0, .045, 0, .045, .035, .06, G, 0, 8, 6); frog.ball(0, .068, .045, .034, .024, .032, G, 0, 7, 5); frog.ball(0, .035, .035, .034, .022, .045, G2, 0, 7, 5)
for s in (-1, 1):
    frog.ball(s * .02, .092, .05, .012, .012, .012, (.62, .48, .08), 0, 6, 4, glow=.25); frog.ball(s * .023, .094, .058, .006, .007, .006, (.01, .01, .01), 0, 5, 3)
    frog.ball(s * .045, .03, -.03, .02, .022, .038, G, 0, 6, 4); frog.rod((s * .05, .012, -.05), (s * .062, .008, .01), .009, G, 4); frog.rod((s * .032, .04, .03), (s * .046, .004, .062), .008, G2, 4)

# ---------------------------------------------------------------- the light
print('BUILT', {p.name: len(p.t) for p in parts}, 'lamps', len(lamps), flush=True)
sv, sf = [], []
for p in parts:
    if not p.solid or p.name in ('HandLong', 'HandShort', 'RingLeaf', 'RingPaper', 'RingFrame', 'Frog', 'Boat', 'Beyond', 'Flowers', 'Reeds', 'Lilies'): continue
    k = len(sv); sv += p.v; sf += [(a + k, b + k, c + k) for a, b, c in p.t]
scene = BVHTree.FromPolygons(sv, sf)
WEST = Vector((-.55, 0, -.84)).normalized()
def sky(d):
    h = max(0, d.y); f = Vector((d.x, 0, d.z)); w = min(1, max(0, f.normalized().dot(WEST) * .5 + .5)) if f.length > 1e-4 else .5
    low = mix((.20, .13, .25), (1.02, .42, .17), w ** 2.6); mid = mix((.10, .085, .21), (.44, .20, .30), w * w); top = (.06, .07, .19)
    t = min(1, h / .17); c = mix(low, mid, t * t * (3 - 2 * t)); t = max(0, min(1, (h - .12) / .6)); return mix(c, top, t * t * (3 - 2 * t))
RAYS = []
for k in range(36):
    u = (k + .5) / 36; r = math.sqrt(u); a = k * 2.399963; RAYS.append((r * math.cos(a), math.sqrt(1 - u), r * math.sin(a)))
SKY = 7.6; LAMP = 1.75
def light(p, n, two=False, soft=False):
    up = Vector((0, 1, 0)) if abs(n.y) < .9 else Vector((1, 0, 0)); e = n.cross(up).normalized(); f = n.cross(e); o = p + n * .02; got = [0, 0, 0]
    for x, y, z in (RAYS[::3] if soft else RAYS):
        d = e * x + n * y + f * z
        if d.y < -.05:
            c = (.035, .045, .02)
        elif scene.ray_cast(o, d, 14)[0] is None: c = sky(d)
        else: c = (.028, .022, .024)
        got = [g + q for g, q in zip(got, c)]
    k = SKY / (12 if soft else 36); got = [g * k for g in got]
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
    if not p.shade: p.lit = [(1, 1, 1)] * len(p.v) if p.name != 'Beyond' else [tuple(q * 1.25 for q in light(v, n, soft=True)) if i % 1 == 0 else 0 for i, (v, n) in enumerate(zip(p.v, p.n))]; continue
    cache, p.lit = {}, []
    for v, n in zip(p.v, p.n):
        key = (round(v.x, 2), round(v.y, 2), round(v.z, 2), round(n.x, 1), round(n.y, 1), round(n.z, 1))
        if key not in cache: cache[key] = light(v, n, p.both, p.name in ('Crowns', 'Hedge', 'Flowers', 'Reeds'))
        p.lit.append(cache[key])
    print('LIT', p.name, len(cache), flush=True)
for p in parts:   # what is not lit here is drawn near lamps anyway: an even evening
    if p.name in ('HandLong', 'HandShort', 'RingLeaf', 'RingFrame', 'Frog'): p.lit = [(1.25, .98, 1.0)] * len(p.v)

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
    for v, n, c, g, (sw, ph), l in zip(p.v, p.n, p.c, p.g, p.s, p.lit):
        col = tuple(min(255, int(255 * math.sqrt(max(0, a * (lerp(b, 1, g)) / 2)) + .5)) for a, b in zip(c, l))
        key = (tuple(round(q * 1000) for q in v), tuple(round(q * 100) for q in n), col, int(g * 255), min(255, int(sw * 100)), int(ph * 255))
        tris.append(index.setdefault(key, len(index)))
        if index[key] == len(verts): verts.append(key)
    out = struct.pack('<ii', len(verts), len(tris))
    out += b''.join(struct.pack('<3f', *(q / 1000 for q in k[0])) for k in verts) + b''.join(struct.pack('<4b', *(max(-127, min(127, int(q * 1.27))) for q in k[1]), 0) for k in verts)
    out += b''.join(bytes(k[2]) + bytes([k[3]]) for k in verts) + b''.join(bytes([k[4], k[5]]) for k in verts) + struct.pack('<%di' % len(tris), *tris)
    return out, len(verts)
body = b''; count = 0
for p in parts:
    data, n = pack(p); count += n; name = p.name.encode(); body += struct.pack('<ii', len(name), int(p.both)) + name + data
raw = struct.pack('<ii', len(parts), GRID) + bytes(soil) + body
out = ROOT / 'Mod/StillWater/garden.bin'; out.write_bytes(gzip.compress(raw, 9, mtime=0))
print('WROTE', out.stat().st_size, 'bytes', count, 'vertices', sum(len(p.t) for p in parts), 'triangles', flush=True)
