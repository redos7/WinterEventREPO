"""The crawlway in the west field (2.25): a snow bank shovelled up by children with a tunnel dug through it, low
enough that one gets through only crawling (as under the hall's tables). Writes Mod/Grounds/crawlway.json in the shape of
terrain.json: parts with vertices and triangles; the bank's shell collides and is snow (the client draws and collides
with it in Grounds.cs, export_map.py gives the world the very same triangles), the dressing is drawn only.

The bank: 5.0 m along west-east, 3.4 m across, 1.3 m high, on the plain (y -0.31) at x -25, z -35, among the trees
on the way from the archive's side of the house south to the belfry and the grotto (the one place a search of the map found
with nothing over it, no ice, no claimed ground and no other test's field: Authoring notes in content225/crawl-b.md). The tunnel: an arch 1.1 m wide and 0.74 m high, 4.5 m inside, the mouths dug in 0.25 m. Who stands
(1.70 m) or crouches as before 2.25 (1.00 m) does not get in; crawling (0.425 m) does. At the west mouth a small
lantern and trodden snow; halfway through, against the south wall, what a snowman is made of (a carrot, coal, a red
mitten), hidden there by whoever dug it.
"""
import json, math, pathlib

CX, CZ, Y0 = -25.0, -35.0, -0.31
HEADING = 90.0                  # the way the tunnel runs (0 north, 90 east)
AX, AZ = math.sin(math.radians(HEADING)), math.cos(math.radians(HEADING))   # along
EX, EZ = AZ, -AX                                                            # across (u +: to the right of along)
WB, HM, LB = 1.7, 1.30, 2.5     # bank half-width at the foot, height, half-length
A, C, IN = 0.55, 0.74, 0.25     # arch half-width, clear height, how far the mouths are dug in
LIFT = 0.012                    # ground-level faces lifted off the plain (no flicker)
NU, NV, NA = 22, 20, 18         # steps across the bank, along it, round the arch


def bump(u, v):
    """A shovelled bank is lumpy: a few centimetres of smooth noise, none at the foot."""
    return 0.035 * math.sin(3.1 * u + 1.7 * v) + 0.025 * math.sin(5.3 * v - 2.2 * u + 0.6) + 0.02 * math.sin(7.7 * u * v + 1.3)


def outer(u, v):
    """Height of the bank over the plain at (u across, v along)."""
    k = min(1.0, abs(u) / WB)
    h = HM * (1 - k ** 2.2) ** 0.75
    return h + (bump(u, v) * (1 - k) if h > 0.05 else 0)


def arch(t):
    """The tunnel's section, t 0 (west foot) .. 1 (east foot): a superellipse |u/A|^2.5 + |y/C|^2.5 = 1."""
    a = math.pi * (1 - t)
    c, s = math.cos(a), math.sin(a)
    return A * math.copysign(abs(c) ** 0.8, c), C * abs(s) ** 0.8


def rim(t):
    """The bank's section at the mouths, t 0..1 from its west foot over the top to its east foot."""
    u = -WB + 2 * WB * t
    return u, outer(u, LB if t >= 0 else -LB)


class Part:
    def __init__(self, name, material, collide=False, snow=False):
        self.d = dict(name=name, material=material, collide=collide, vertices=[], triangles=[])
        if snow:
            self.d['snow'] = True

    def v(self, u, y, w):
        """A point in the bank's frame: u across (to the right going through), y over the plain, w along the tunnel."""
        self.d['vertices'].append([round(CX + u * EX + w * AX, 4), round(Y0 + y, 4), round(CZ + u * EZ + w * AZ, 4)])
        return len(self.d['vertices']) - 1

    def tri(self, a, b, c):
        self.d['triangles'].append([a, b, c])

    def quad(self, a, b, c, d):
        self.tri(a, b, c); self.tri(a, c, d)


def facing_out(p, a, b, c, want):
    """Order a triangle so that its face turns towards `want` (a direction in the bank's frame)."""
    V = p.d['vertices']
    want = [want[0] * EX + want[2] * AX, want[1], want[0] * EZ + want[2] * AZ]
    pa, pb, pc = (V[i] for i in (a, b, c))
    e1 = [pb[i] - pa[i] for i in range(3)]; e2 = [pc[i] - pa[i] for i in range(3)]
    n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]
    # As terrain.json has it: cross(b - a, c - a) is the way the face looks (every drift triangle's points up).
    if sum(n[i] * want[i] for i in range(3)) > 0:
        p.tri(a, b, c)
    else:
        p.tri(a, c, b)


def shell():
    p = Part('Grounds crawlway bank', 'Ice blue', collide=True, snow=True)
    # Outer skin, from the north rim to the south rim.
    grid = [[p.v(-WB + 2 * WB * i / NU, outer(-WB + 2 * WB * i / NU, -LB + 2 * LB * j / NV), -LB + 2 * LB * j / NV) for i in range(NU + 1)] for j in range(NV + 1)]
    for j in range(NV):
        for i in range(NU):
            u = -WB + 2 * WB * (i + .5) / NU; w = -LB + 2 * LB * (j + .5) / NV
            want = [u, 1.0, 0]
            facing_out(p, grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], want)
            facing_out(p, grid[j][i], grid[j + 1][i + 1], grid[j + 1][i], want)
    # The tunnel's skin, turned in towards its middle.
    # Only the decorative patches need LIFT. Bury the edges of the arch slightly
    # so there is no strip of daylight between the walls and the plain.
    section = [arch(k / NA) for k in range(NA + 1)]
    ring = [[p.v(u, -.02 if k in (0, NA) else y, -(LB - IN) + 2 * (LB - IN) * j / NV)
             for k, (u, y) in enumerate(section)] for j in range(NV + 1)]
    for j in range(NV):
        for k in range(NA):
            u, y = arch((k + .5) / NA)
            want = [-u, -y, 0]
            facing_out(p, ring[j][k], ring[j][k + 1], ring[j + 1][k + 1], want)
            facing_out(p, ring[j][k], ring[j + 1][k + 1], ring[j + 1][k], want)
    # The dug mouths: from the bank's rim in to the arch, the whole way round from foot to foot.
    for side in (1, -1):
        j_out = NV if side > 0 else 0
        rim_pts = grid[j_out]          # NU+1 points from west to east at w = side*LB
        arc_pts = ring[NV if side > 0 else 0]
        # The rim runs foot to foot over the top; the arch too. Join them by the share of the way round each has gone.
        n = max(NU, NA)
        def pick(row, count, s):
            return row[min(count, round(s * count))]
        prev_r, prev_a = rim_pts[0], arc_pts[0]
        for s in range(1, n + 1):
            r = pick(rim_pts, NU, s / n); a = pick(arc_pts, NA, s / n)
            want = [0, 0.3, side]
            if r != prev_r:
                facing_out(p, prev_r, r, prev_a, want)
            if a != prev_a:
                facing_out(p, r, a, prev_a, want)
            prev_r, prev_a = r, a
    return p.d


def disc(name, material, u0, w0, radius, seed, lift=LIFT):
    """A patch of trodden snow, ragged at the edge."""
    p = Part(name, material)
    centre = p.v(u0, lift, w0); ring = []
    for k in range(20):
        a = 2 * math.pi * k / 20
        r = radius * (0.8 + 0.2 * math.sin(3 * a + seed) + 0.1 * math.sin(7 * a + 2 * seed))
        ring.append(p.v(u0 + r * math.cos(a), lift, w0 + r * math.sin(a)))
    for k in range(20):
        facing_out(p, centre, ring[k], ring[(k + 1) % 20], [0, 1, 0])
    return p


def lathe(p, foot, profile, sides, phase=0.0):
    """A turned shape about an upright through `foot` (u, y, w): profile [(height, radius)] bottom to top."""
    rows = []
    for (h, r) in profile:
        rows.append([p.v(foot[0] + r * math.cos(phase + 2 * math.pi * i / sides), foot[1] + h, foot[2] + r * math.sin(phase + 2 * math.pi * i / sides)) for i in range(sides)])
    for j in range(len(rows) - 1):
        for i in range(sides):
            a, b, c, d = rows[j][i], rows[j][(i + 1) % sides], rows[j + 1][(i + 1) % sides], rows[j + 1][i]
            ang = phase + 2 * math.pi * (i + .5) / sides
            want = [math.cos(ang), 0.2, math.sin(ang)]
            facing_out(p, a, b, c, want); facing_out(p, a, c, d, want)


def lumps(p, centres, size):
    """Small lumps (eight-faced) at the given points."""
    for (u, y, w, s) in centres:
        r = size * s
        top = p.v(u, y + r, w); bottom = p.v(u, y - r * .6, w)
        mid = [p.v(u + r * math.cos(a), y, w + r * math.sin(a)) for a in (0.3, 1.9, 3.4, 4.9)]
        for k in range(4):
            a, b = mid[k], mid[(k + 1) % 4]
            facing_out(p, top, a, b, [math.cos(0.3 + 1.55 * (k + .5)), 0.7, math.sin(0.3 + 1.55 * (k + .5))])
            facing_out(p, bottom, a, b, [math.cos(0.3 + 1.55 * (k + .5)), -0.7, math.sin(0.3 + 1.55 * (k + .5))])


def dressing():
    parts = [shell()]
    trod = Part('Grounds crawlway trodden', 'Frost ridge')
    for (u0, w0, rad, seed) in ((0.0, -(LB + 0.55), 1.05, 0.4), (0.15, LB + 0.5, 0.95, 1.7)):
        d = disc('x', 'x', u0, w0, rad, seed)
        base = len(trod.d['vertices'])
        trod.d['vertices'] += d.d['vertices']; trod.d['triangles'] += [[a + base, b + base, c + base] for a, b, c in d.d['triangles']]
    parts.append(trod.d)
    # The lantern by the west mouth (where one comes from the house), on an iron stake pushed into the snow (as the line's lanterns, smaller).
    foot = (-1.05, 0.0, -(LB + 0.35))
    iron = Part('Grounds crawlway lantern iron', 'Iron'); glass = Part('Grounds crawlway lantern glass', 'Lit pane')
    lathe(iron, foot, [(0, .035), (.78, .028), (.80, .085), (.81, .0)], 6)
    lathe(glass, (foot[0], foot[1] + .81, foot[2]), [(0, .07), (.17, .095), (.18, .0)], 6)
    lathe(iron, (foot[0], foot[1] + .99, foot[2]), [(0, .11), (.04, .1), (.10, .03), (.14, .0)], 6)
    parts += [iron.d, glass.d]
    # Hidden inside, halfway, against the right-hand (south) wall: a carrot, coal and a red mitten.
    carrot = Part('Grounds crawlway carrot', 'Ember skin')
    lathe(carrot, (0.36, 0.03, 0.10), [(0, .022), (.05, .02), (.15, .0)], 6)
    coal = Part('Grounds crawlway coal', 'Charred firewood')
    lumps(coal, [(0.30, .03, -0.12, 1.0), (0.38, .03, -0.05, .8), (0.33, .028, 0.02, .9), (0.25, .03, -0.20, .7), (0.41, .03, -0.16, .85)], .03)
    mitten = Part('Grounds crawlway mitten', 'Cranberry')
    lumps(mitten, [(0.27, .035, 0.27, 1.0), (0.31, .03, 0.33, .55)], .07)
    parts += [carrot.d, coal.d, mitten.d]
    return parts


def main():
    root = pathlib.Path(__file__).resolve().parents[1]
    parts = dressing()
    u, w = -1.05, -(LB + 0.35)
    lights = [dict(at=[round(CX + u * EX + w * AX, 3), round(Y0 + 0.90, 3), round(CZ + u * EZ + w * AZ, 3)], range=4.5, intensity=0.9)]
    doc = dict(about='Authoring/crawlway.py', centre=[CX, Y0, CZ], arch=dict(width=2 * A, height=C, inside=2 * (LB - IN)), parts=parts, lights=lights)
    out = root / 'Mod/Grounds/crawlway.json'
    out.write_text(json.dumps(doc, separators=(',', ':')) + '\n')
    tris = sum(len(p['triangles']) for p in parts)
    print(out.name, len(parts), 'parts,', tris, 'triangles,', sum(len(p['triangles']) for p in parts if p['collide']), 'colliding')


if __name__ == '__main__':
    main()
