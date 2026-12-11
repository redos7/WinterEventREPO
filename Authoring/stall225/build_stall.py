"""The market stall (2.25), modelled procedurally in Blender (headless) — no generated or third-party parts.

    blender -b --python Authoring/stall225/build_stall.py -- [--old Mod/Grounds/MarketStall.glb] [--out DIR] [--previews DIR]

A timber stall of the estate: a post-and-beam hut with pegged joints and knee braces, board infill, a shingled gable
roof under a snow cap with icicles, crossed bargeboards at the gable, a striped canopy with a scalloped valance over a
panelled counter, shelves of what the stall sells (poppers, sparklers, confetti, marshmallows, cocoa, mugs), a pine
garland with bulbs, a lantern on an iron bracket, a samovar, a hand bell, crates and a chalk easel.

Everything is box/lathe geometry in Blender's -Y-front measure (Unity -Z front; Unity = Blender x, z, y). Each surface
has a procedural Cycles material; all of it is unwrapped into one atlas and baked (colour x ambient occlusion), and a
linear finish map (R=A metal/smooth for Unity, G/B for glTF) is baked from per-material metal/roughness. Mesh 0 is
the still body (one material); the lantern flame and glass are kept from the previous model's lantern (their
conventions are read by Mod/MarketStallLife.cs), the garland bulbs and the bell are meshes of their own.

The footprint, the counter (top 0.75 m, 3.0 x 1.04 m in front of the hut) and every serving point are unchanged;
the collider boxes are listed in Server/export_map.py.
"""
import bpy, bmesh, json, hashlib, math, os, pathlib, random, struct, sys
import numpy as np
from mathutils import Vector, Matrix, Euler

ROOT = pathlib.Path(__file__).resolve().parents[2]
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def opt(name, default): return ARGS[ARGS.index(name) + 1] if name in ARGS else default
OLD = pathlib.Path(opt('--old', str(ROOT / 'Mod/Grounds/MarketStall.glb')))
OUT = pathlib.Path(opt('--out', str(ROOT / 'Mod/Grounds')))
PREVIEWS = opt('--previews', '')
ATLAS = int(opt('--atlas', '2048')); FINISH = 512; SAMPLES = int(opt('--samples', '24'))
rng = random.Random(225)

def unity(v): return [round(float(v[0]), 4), round(float(v[2]), 4), round(float(v[1]), 4)]

# ---------------------------------------------------------------------------------------------------- materials
# name: (kind, colour stops, roughness, metallic, extra)
MATS = {
    'oak':      ('wood',   [(0, (.115, .070, .040)), (.45, (.215, .135, .078)), (.8, (.300, .200, .120)), (1, (.46, .36, .25))], .72, 0, dict(wear=.9)),
    'pine':     ('wood',   [(0, (.20, .13, .075)), (.5, (.33, .22, .13)), (.85, (.42, .30, .18)), (1, (.52, .42, .30))], .74, 0, dict(wear=.6)),
    # 2.25 pass 4 (stall-e): boards and the counter's panels lifted (they stayed dark under the lamps: the back and left
    # walls read black, the counter front dark teal); same grain and wear, a little less rough so they catch the warm light
    'board':    ('wood',   [(0, (.205, .140, .090)), (.5, (.335, .240, .152)), (.85, (.430, .322, .212)), (1, (.52, .42, .29))], .74, 0, dict(wear=.4)),
    'counter':  ('wood',   [(0, (.20, .12, .07)), (.45, (.34, .22, .12)), (.8, (.46, .32, .19)), (1, (.66, .55, .40))], .55, 0, dict(wear=1.6)),
    'shingle':  ('shingle',[(0, (.07, .065, .06)), (.25, (.17, .15, .13)), (1, (.30, .27, .23))], .85, 0, {}),
    'canvas':   ('stripes',[(0, (.33, .040, .035)), (.2, (.50, .075, .055)), (.8, (.70, .63, .50)), (1, (.84, .78, .64))], .88, 0, dict(width=.25)),
    'snow':     ('noise',  [(0, (.70, .76, .84)), (1, (.90, .93, .97))], .62, 0, dict(scale=6)),
    'ice':      ('noise',  [(0, (.55, .68, .78)), (1, (.82, .90, .95))], .12, 0, dict(scale=20)),
    'iron':     ('noise',  [(0, (.030, .030, .032)), (1, (.085, .080, .075))], .55, .85, dict(scale=30)),
    'brass':    ('noise',  [(0, (.42, .28, .10)), (1, (.78, .58, .26))], .32, 1, dict(scale=12)),
    'petrol':   ('noise',  [(0, (.020, .075, .085)), (1, (.040, .120, .130))], .30, 0, dict(scale=8)),
    'paint':    ('panel',  [(0, (.120, .285, .205)), (.5, (.155, .345, .250)), (.51, (.82, .72, .50)), (1, (.88, .78, .54))], .50, 0, {}),
    'chalk':    ('noise',  [(0, (.035, .045, .040)), (1, (.075, .090, .080))], .92, 0, dict(scale=40)),
    'pine_needles': ('noise', [(0, (.020, .065, .030)), (.6, (.045, .135, .060)), (1, (.11, .22, .10))], .85, 0, dict(scale=60)),
    'ribbon':   ('flat',   [(0, (.55, .045, .040))], .45, 0, {}),
    'foil_red': ('noise',  [(0, (.45, .04, .03)), (1, (.72, .10, .07))], .28, .75, dict(scale=50)),
    'foil_gold':('noise',  [(0, (.55, .38, .10)), (1, (.86, .66, .25))], .26, .9, dict(scale=50)),
    'foil_green':('noise', [(0, (.04, .22, .10)), (1, (.08, .38, .18))], .30, .7, dict(scale=50)),
    'foil_blue':('noise',  [(0, (.05, .10, .34)), (1, (.10, .18, .52))], .30, .7, dict(scale=50)),
    'paper':    ('stripes',[(0, (.62, .30, .34)), (.2, (.80, .45, .48)), (.8, (.85, .80, .66)), (1, (.93, .89, .78))], .85, 0, dict(width=.02)),
    'paper2':   ('stripes',[(0, (.20, .36, .55)), (.2, (.32, .50, .70)), (.8, (.85, .80, .66)), (1, (.93, .89, .78))], .85, 0, dict(width=.02)),
    'marsh':    ('noise',  [(0, (.80, .74, .70)), (1, (.95, .91, .88))], .85, 0, dict(scale=80)),
    'marsh_pink':('noise', [(0, (.82, .52, .56)), (1, (.95, .70, .74))], .85, 0, dict(scale=80)),
    'jar':      ('noise',  [(0, (.40, .50, .48)), (1, (.60, .70, .66))], .12, 0, dict(scale=10)),
    'tin_blue': ('stripes',[(0, (.08, .12, .30)), (.2, (.12, .18, .40)), (.8, (.62, .46, .16)), (1, (.78, .60, .24))], .35, .6, dict(width=.035, axis='v')),
    'tin_red':  ('stripes',[(0, (.36, .05, .04)), (.2, (.50, .08, .06)), (.8, (.62, .46, .16)), (1, (.78, .60, .24))], .35, .6, dict(width=.035, axis='v')),
    'enamel':   ('noise',  [(0, (.78, .76, .70)), (1, (.90, .88, .82))], .25, 0, dict(scale=20)),
    'enamel_red':('noise', [(0, (.40, .05, .04)), (1, (.55, .08, .06))], .25, 0, dict(scale=20)),
    'sticks':   ('noise',  [(0, (.18, .18, .19)), (1, (.40, .40, .42))], .55, .5, dict(scale=200)),
    'candle':   ('noise',  [(0, (.80, .74, .58)), (1, (.92, .86, .70))], .6, 0, dict(scale=30)),
    'burlap':   ('noise',  [(0, (.26, .19, .12)), (1, (.45, .36, .24))], .95, 0, dict(scale=120)),
    'stone':    ('noise',  [(0, (.16, .16, .17)), (1, (.30, .30, .31))], .85, 0, dict(scale=8)),
    # frosted window glass, lit from inside (glow_bake paints these faces warm in the emission map)
    'pane':     ('noise',  [(0, (.62, .46, .24)), (1, (.86, .70, .42))], .18, 0, dict(scale=18)),
}

class Part:
    """Geometry for one material: vertices, faces and a 'grain' UV per corner (the procedural pattern's own measure)."""
    def __init__(self): self.v, self.f, self.uv, self.smooth = [], [], [], []

parts = {k: Part() for k in MATS}
seed_counter = [0]

def _basis(n, g):
    n = Vector(n).normalized(); g = Vector(g).normalized()
    if abs(n.dot(g)) < .8: u = g; w = n.cross(g).normalized()
    else:
        t = Vector((0, 0, 1)) if abs(n.z) < .9 else Vector((1, 0, 0)); u = t.cross(n).normalized(); w = n.cross(u).normalized()
    return u, w

def poly(mat, pts, grain=(1, 0, 0), seed=None, unit=False, smooth=False, uvs=None):
    """One face (convex polygon in order, outward by right hand). grain: the direction the pattern runs along."""
    p = parts[mat]; pts = [Vector(q) for q in pts]
    s = seed if seed is not None else seed_counter[0] * 7.31
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if n.length < 1e-9: return
    u, w = _basis(n, grain)
    if uvs is None:
        us = [q.dot(u) for q in pts]; ws = [q.dot(w) for q in pts]
        if unit:
            a0, a1, b0, b1 = min(us), max(us), min(ws), max(ws)
            uvs = [((x - a0) / max(a1 - a0, 1e-6), (y - b0) / max(b1 - b0, 1e-6)) for x, y in zip(us, ws)]
        else: uvs = [(x, y + s) for x, y in zip(us, ws)]
    base = len(p.v); p.v.extend(pts); p.f.append(list(range(base, base + len(pts)))); p.uv.append(uvs); p.smooth.append(smooth)

def xform(points, at=(0, 0, 0), rot=(0, 0, 0)):
    m = Matrix.Translation(Vector(at)) @ Euler([math.radians(a) for a in rot], 'XYZ').to_matrix().to_4x4()
    return [m @ Vector(q) for q in points]

def box(mat, c, s, rot=(0, 0, 0), grain=None, unit=False, skip=()):
    """Box of size s about centre c, turned by rot (degrees XYZ). Grain defaults to its longest side."""
    seed_counter[0] += 1
    hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
    corners = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz), (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
    P = xform(corners, c, rot)
    R = Euler([math.radians(a) for a in rot], 'XYZ').to_matrix()
    if grain is None: grain = R @ Vector([(1, 0, 0), (0, 1, 0), (0, 0, 1)][int(np.argmax(s))])
    faces = {'-z': (0, 3, 2, 1), '+z': (4, 5, 6, 7), '-y': (0, 1, 5, 4), '+y': (2, 3, 7, 6), '-x': (3, 0, 4, 7), '+x': (1, 2, 6, 5)}
    for k, f in faces.items():
        if k in skip: continue
        poly(mat, [P[i] for i in f], grain=grain, unit=unit)

def beam(mat, a, b, w, h=None, up=(0, 0, 1), skip_ends=False):
    """A square beam from a to b."""
    a, b = Vector(a), Vector(b); d = b - a; L = d.length; h = h or w
    x = d.normalized(); z = Vector(up); z = (z - x * z.dot(x)); z = z.normalized() if z.length > 1e-6 else Vector((0, 1, 0))
    y = z.cross(x)
    seed_counter[0] += 1; pts = []
    for (sx, sy, sz) in [(0, -1, -1), (0, 1, -1), (0, 1, 1), (0, -1, 1), (1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)]:
        pts.append(a + x * (sx * L) + y * (sy * w / 2) + z * (sz * h / 2))
    sides = [(0, 4, 7, 3), (1, 2, 6, 5), (0, 1, 5, 4), (3, 7, 6, 2)]
    for f in sides: poly(mat, [pts[i] for i in f], grain=x)
    if not skip_ends: poly(mat, [pts[i] for i in (0, 3, 2, 1)], grain=x); poly(mat, [pts[i] for i in (4, 5, 6, 7)], grain=x)

def lathe(mat, c, profile, segs=10, grain=(0, 0, 1), cap_top=True, cap_bottom=True, rot=(0, 0, 0), smooth=True):
    """Solid of revolution about the local z axis: profile = [(radius, z), ...] from bottom to top."""
    seed_counter[0] += 1
    rings = [[Vector((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), z)) for k in range(segs)] for r, z in profile]
    M = Matrix.Translation(Vector(c)) @ Euler([math.radians(a) for a in rot], 'XYZ').to_matrix().to_4x4()
    rings = [[M @ q for q in ring] for ring in rings]
    for i in range(len(rings) - 1):
        for k in range(segs):
            a, b = rings[i][k], rings[i][(k + 1) % segs]; cc, d = rings[i + 1][(k + 1) % segs], rings[i + 1][k]
            if (a - d).length < 1e-7 and (b - cc).length < 1e-7: continue
            uv = [(k / segs * 2, profile[i][1]), ((k + 1) / segs * 2, profile[i][1]), ((k + 1) / segs * 2, profile[i + 1][1]), (k / segs * 2, profile[i + 1][1])]
            if (a - b).length < 1e-7: poly(mat, [a, cc, d], uvs=[uv[0], uv[2], uv[3]], smooth=smooth)
            elif (cc - d).length < 1e-7: poly(mat, [a, b, cc], uvs=uv[:3], smooth=smooth)
            else: poly(mat, [a, b, cc, d], uvs=uv, smooth=smooth)
    if cap_bottom and profile[0][0] > 1e-6: poly(mat, list(reversed(rings[0])), grain=(1, 0, 0))
    if cap_top and profile[-1][0] > 1e-6: poly(mat, rings[-1], grain=(1, 0, 0))

def cyl(mat, c, r, h, segs=8, rot=(0, 0, 0), r2=None, caps=True, smooth=True):
    lathe(mat, c, [(r, 0), (r if r2 is None else r2, h)], segs, rot=rot, cap_top=caps, cap_bottom=caps, smooth=smooth)

def ico(mat, c, r, scale=(1, 1, 1), rot=(0, 0, 0)):
    """Icosahedron (20 faces) — a clump of needles, a bulb, a lump."""
    t = (1 + 5 ** .5) / 2
    V = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    F = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    k = r / math.sqrt(1 + t * t)
    P = xform([(x * k * scale[0], y * k * scale[1], z * k * scale[2]) for x, y, z in V], c, rot)
    seed_counter[0] += 1
    for f in F: poly(mat, [P[i] for i in f], grain=(0, 0, 1), smooth=True)

def cone(mat, c, r, h, segs=5, down=True):
    tip = Vector(c) + Vector((0, 0, -h if down else h))
    ring = [Vector(c) + Vector((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), 0)) for k in range(segs)]
    for k in range(segs):
        a, b = ring[k], ring[(k + 1) % segs]
        poly(mat, [b, a, tip] if down else [a, b, tip], grain=(0, 0, 1), smooth=True)

# ---------------------------------------------------------------------------------------------------- the stall
POST_X, FRONT_Y, BACK_Y = 1.40, -0.43, 1.31       # hut posts (centres)
EAVE_Z, RIDGE_Z, ROOF_X = 2.42, 3.22, 1.68        # roof: eaves height, ridge height, eave half-width
ROOF_Y0, ROOF_Y1 = -0.70, 1.58                    # roof front/back edges
TOP = .75                                         # counter top (cups and the display rack stand at this height)
CPOST_X, CPOST_Y, CANOPY_FRONT_Z = 1.44, -1.47, 1.98
roof_z = lambda x: RIDGE_Z - (RIDGE_Z - EAVE_Z) * abs(x) / ROOF_X
markers = {}
ICICLES = {}

def hut():
    for x in (-POST_X, POST_X):
        for y in (FRONT_Y, BACK_Y):
            box('oak', (x, y, 1.21), (.15, .15, 2.42))
    # sills on the ground (ends run past the posts: the joints read as joints)
    for x in (-POST_X, POST_X): box('oak', (x, (FRONT_Y + BACK_Y) / 2, .07), (.17, 2.06, .14))
    for y in (FRONT_Y, BACK_Y): box('oak', (0, y, .07), (3.08, .16, .13))
    # top plates, the long ones across the front and back run out past the posts
    for y in (FRONT_Y, BACK_Y): box('oak', (0, y, EAVE_Z - .08), (3.12, .17, .16))
    for x in (-POST_X, POST_X): box('oak', (x, (FRONT_Y + BACK_Y) / 2, EAVE_Z - .25), (.16, 1.90, .14))
    # mid rails on the sides and back
    for x in (-POST_X, POST_X): box('oak', (x, (FRONT_Y + BACK_Y) / 2, 1.18), (.12, 1.62, .11))
    box('oak', (0, BACK_Y, 1.18), (2.66, .12, .11))
    # knee braces (45 degrees) at the front posts toward the middle, on the sides and on the back
    for sx in (-1, 1):
        x = sx * POST_X
        for y in (FRONT_Y, BACK_Y):
            beam('oak', (x - sx * .05, y, EAVE_Z - .62), (x - sx * .50, y, EAVE_Z - .17), .085)
        beam('oak', (x, FRONT_Y + .05, EAVE_Z - .78), (x, FRONT_Y + .48, EAVE_Z - .33), .085)
        beam('oak', (x, BACK_Y - .05, EAVE_Z - .78), (x, BACK_Y - .48, EAVE_Z - .33), .085)
    # oak pegs through the joints
    for sx in (-1, 1):
        for y in (FRONT_Y, BACK_Y):
            for z in (EAVE_Z - .05, EAVE_Z - .12, 1.18):
                cyl('oak', (sx * POST_X, y - .078 if y < 0 else y + .078, z), .018, .012, 6, rot=(90, 0, 0), smooth=False)
    # board infill: sides and back, boards between posts with a little gap
    def boards(axis, fixed, a0, a1, z0, z1, width=.16, thick=.03, mat='board'):
        n = max(1, round((a1 - a0) / width)); w = (a1 - a0) / n
        for i in range(n):
            a = a0 + (i + .5) * w; dz = rng.uniform(-.01, .01)
            if axis == 'y': box(mat, (fixed, a, (z0 + z1) / 2 + dz), (thick, w - .008, z1 - z0), grain=(0, 0, 1))
            else: box(mat, (a, fixed, (z0 + z1) / 2 + dz), (w - .008, thick, z1 - z0), grain=(0, 0, 1))
    for x in (-POST_X, POST_X): boards('y', x, FRONT_Y + .075, BACK_Y - .075, .14, EAVE_Z - .32)
    boards('x', BACK_Y, -POST_X + .075, POST_X - .075, .14, EAVE_Z - .16)
    # a cross brace on the back wall, outside
    beam('pine', (-1.2, BACK_Y + .045, .30), (1.2, BACK_Y + .045, 2.0), .09, .04, up=(0, 1, 0))
    beam('pine', (1.2, BACK_Y + .045, .30), (-1.2, BACK_Y + .045, 2.0), .09, .04, up=(0, 1, 0))
    # gables: horizontal clapboards in the triangles, front and back
    for y in (FRONT_Y, BACK_Y):
        z = EAVE_Z
        while z < RIDGE_Z - .05:
            half = ROOF_X * (RIDGE_Z - (z + .07)) / (RIDGE_Z - EAVE_Z) - .06
            if half > .1: box('board', (0, y, z + .06), (2 * half, .03, .13), rot=(8 if y < 0 else -8, 0, 0), grain=(1, 0, 0))
            z += .115
    windows(); back_wall()
    # interior floor and the dark of a ceiling (seen from the counter)
    box('board', (0, (FRONT_Y + BACK_Y) / 2, .16), (2.66, 1.62, .04), grain=(1, 0, 0))

def roof():
    # rafters under the roof planes, tails showing under the eaves
    for y in np.linspace(ROOF_Y0 + .06, ROOF_Y1 - .06, 6):
        for sx in (-1, 1):
            beam('oak', (sx * (ROOF_X + .03), y, roof_z(ROOF_X + .03) - .09), (0, y, RIDGE_Z - .07), .07, .11)
    box('oak', (0, (ROOF_Y0 + ROOF_Y1) / 2, RIDGE_Z - .06), (.12, ROOF_Y1 - ROOF_Y0, .12))   # ridge beam
    # roof deck (seen from below) and the shingle courses over it
    for sx in (-1, 1):
        a = Vector((sx * ROOF_X, ROOF_Y0, EAVE_Z)); b = Vector((0, ROOF_Y0, RIDGE_Z)); L = (b - a).length; slope = (b - a).normalized()
        ang = math.degrees(math.atan2(RIDGE_Z - EAVE_Z, ROOF_X)) * sx
        mid = (a + b) / 2
        box('board', (mid.x, (ROOF_Y0 + ROOF_Y1) / 2, mid.z), (L, ROOF_Y1 - ROOF_Y0, .03), rot=(0, ang, 0), grain=(0, 1, 0))
        n = 7
        for i in range(n):
            t0 = i / n * .97; c = a + slope * (L * (t0 + .5 / n)) + Vector((0, 0, .035)) + Vector((-sx * .0, 0, 0))
            box('shingle', (c.x, (ROOF_Y0 + ROOF_Y1) / 2, c.z), (L / n + .06, ROOF_Y1 - ROOF_Y0 + .02, .028), rot=(0, ang + sx * 3.5, 0), grain=(0, 1, 0))
    # bargeboards on the gable ends, crossed at the ridge and carried past it ("horns")
    for y in (ROOF_Y0 - .02, ROOF_Y1 + .02):
        for sx in (-1, 1):
            beam('pine', (sx * (ROOF_X + .06), y, EAVE_Z - .05), (-sx * .30, y, RIDGE_Z + .16 + .02), .045, .19, up=(0, 0, 1))
    # a finial on the front crossing
    cyl('oak', (0, ROOF_Y0 - .05, RIDGE_Z + .05), .035, .19, 6)
    ico('brass', (0, ROOF_Y0 - .05, RIDGE_Z + .27), .04)

def snow_on_roof():
    """One height field over the roof: thickest along the middle, rounded off at the ends, drooping over the eaves."""
    nx, ny = 30, 20; X = np.linspace(-ROOF_X - .07, ROOF_X + .07, nx); Y = np.linspace(ROOF_Y0 - .03, ROOF_Y1 + .03, ny)
    noise = np.random.RandomState(7)
    bumps = noise.normal(0, 1, (nx, ny)); 
    for _ in range(7): bumps = (bumps + np.roll(bumps, 1, 0) + np.roll(bumps, -1, 0) + np.roll(bumps, 1, 1) + np.roll(bumps, -1, 1)) / 5
    bumps /= max(1e-6, np.abs(bumps).max())
    Z = np.zeros((nx, ny))
    for i, x in enumerate(X):
        for j, y in enumerate(Y):
            ex = max(0, abs(x) - (ROOF_X - .10)) / .17         # 0 on the roof, 1 past the eave
            ey = min(y - (ROOF_Y0 - .03), (ROOF_Y1 + .03) - y) / .14
            deep = .13 + .035 * bumps[i, j] - .02 * abs(x)
            edge = min(1, max(0, ey)) ** .5
            z = roof_z(min(abs(x), ROOF_X)) + .045 + deep * edge * (1 - ex ** 2) - .08 * ex ** 1.5
            if abs(x) > ROOF_X: z -= (abs(x) - ROOF_X) * .9
            Z[i, j] = z if ey > 0 else roof_z(min(abs(x), ROOF_X)) + .02
    for i in range(nx - 1):
        for j in range(ny - 1):
            q = [(X[i], Y[j], Z[i, j]), (X[i + 1], Y[j], Z[i + 1, j]), (X[i + 1], Y[j + 1], Z[i + 1, j + 1]), (X[i], Y[j + 1], Z[i, j + 1])]
            poly('snow', q, grain=(1, 0, 0), smooth=True)
    # the snow's front and back faces (a slab, seen end-on) and the underside lip at the eaves
    for j, yy in ((0, Y[0]), (ny - 1, Y[-1])):
        for i in range(nx - 1):
            lo = lambda x: roof_z(min(abs(x), ROOF_X)) - .01
            q = [(X[i], yy, lo(X[i])), (X[i + 1], yy, lo(X[i + 1])), (X[i + 1], yy, Z[i + 1, j]), (X[i], yy, Z[i, j])]
            poly('snow', q if j == 0 else list(reversed(q)), grain=(1, 0, 0))
    # icicles under both eaves
    for sx in (-1, 1):
        y = ROOF_Y0 + .05
        while y < ROOF_Y1 - .04:
            if rng.random() < .8:
                L = rng.choice([.07, .10, .14, .18, .24, .32, .40]) * rng.uniform(.8, 1.1)
                # (2.25 pass 2: four groups of their own, front/back half of each eave: a snowball knocks a group off)
                ICICLES.setdefault((0 if sx < 0 else 2) + (0 if y < .44 else 1), []).append(((sx * (ROOF_X + .045), y, EAVE_Z - .055), rng.uniform(.012, .022), L))
            y += rng.uniform(.07, .15)

def canopy():
    """Striped cloth from the hut's front plate down to a beam between the counter posts, scalloped valance."""
    x0, x1 = -1.58, 1.58; yb, zb = FRONT_Y - .08, EAVE_Z - .14; yf, zf = -1.76, CANOPY_FRONT_Z + .03
    nx, ny = 26, 7
    def at(u, v):
        x = x0 + (x1 - x0) * u; y = yb + (yf - yb) * v; z = zb + (zf - zb) * v
        sag = .045 * math.sin(math.pi * v) * (.6 + .4 * math.sin(math.pi * u))
        return Vector((x, y, z - sag))
    for i in range(nx):
        for j in range(ny):
            a, b, c, d = at(i / nx, j / ny), at((i + 1) / nx, j / ny), at((i + 1) / nx, (j + 1) / ny), at(i / nx, (j + 1) / ny)
            poly('canvas', [a, d, c, b], uvs=[(a.x, a.y), (d.x, d.y), (c.x, c.y), (b.x, b.y)], smooth=True)
            dn = Vector((0, 0, -.012)); a2, b2, c2, d2 = a + dn, b + dn, c + dn, d + dn
            poly('canvas', [a2, b2, c2, d2], uvs=[(a.x, a.y), (b.x, b.y), (c.x, c.y), (d.x, d.y)], smooth=True)   # underside
    # front valance: scallops, one per stripe
    width = .25; n = int(round((x1 - x0) / width)); w = (x1 - x0) / n
    for i in range(n):
        xa = x0 + i * w; top = zf - .005; depth = .20
        pts = [Vector((xa, yf - .005, top))]
        for k in range(7):
            t = k / 6; x = xa + w * t; z = top - depth + .055 * (1 - math.sin(math.pi * t))
            pts.append(Vector((x, yf - .005, z)))
        pts.append(Vector((xa + w, yf - .005, top)))
        ctr = Vector((xa + w / 2, yf - .005, top - depth * .6))
        for k in range(len(pts)):
            tri = [ctr, pts[k], pts[(k + 1) % len(pts)]]
            poly('canvas', tri, uvs=[(q.x, q.z) for q in tri])
            back = [q + Vector((0, .007, 0)) for q in reversed(tri)]
            poly('canvas', back, uvs=[(q.x, q.z) for q in reversed(tri)])
    # side valances (shorter), stripes running the other way
    for sx in (-1, 1):
        n2 = 5
        for i in range(n2):
            v0, v1 = i / n2, (i + 1) / n2
            p0, p1 = at(0 if sx < 0 else 1, v0), at(0 if sx < 0 else 1, v1)
            q = [p0, p1, p1 - Vector((0, 0, .13)), p0 - Vector((0, 0, .13))]
            poly('canvas', q, uvs=[(q_.y * 1.0, q_.z) for q_ in q])
            q2 = [q_ + Vector((-.007, 0, 0)) for q_ in reversed(q)]   # the reversed face looks -x: it lies on that side; poly('canvas', q2, uvs=[(q_.y, q_.z) for q_ in reversed(q)])
    # frame: front beam between the posts and two rafters back to the hut
    box('oak', (0, CPOST_Y - .02, CANOPY_FRONT_Z - .07), (2 * CPOST_X + .26, .12, .13))
    for sx in (-1, 1):
        beam('oak', (sx * CPOST_X, CPOST_Y, CANOPY_FRONT_Z - .02), (sx * CPOST_X, FRONT_Y - .08, EAVE_Z - .17), .09, .10)
        beam('oak', (sx * CPOST_X, CPOST_Y + .04, CANOPY_FRONT_Z - .34), (sx * CPOST_X, CPOST_Y + .40, CANOPY_FRONT_Z - .02), .07)
    # light snow on the cloth, patchy, kept off the edges
    nx, ny = 24, 7; noise = np.random.RandomState(3); patch = noise.uniform(0, 1, (nx + 1, ny + 1))
    for _ in range(4): patch = (patch + np.roll(patch, 1, 0) + np.roll(patch, -1, 0) + np.roll(patch, 1, 1) + np.roll(patch, -1, 1)) / 5
    for i in range(nx):
        for j in range(ny):
            us = [.04 + .92 * (i + a) / nx for a in (0, 1, 1, 0)]; vs = [.06 + .86 * (j + b) / ny for b in (0, 0, 1, 1)]
            hs = []
            for u, v, a, b in zip(us, vs, (0, 1, 1, 0), (0, 0, 1, 1)):
                edge = max(0, min(1, min(u - .04, .96 - u, v - .06, .62 - v + .25 * (patch[i + a, j + b] - .5)) / .12))
                hs.append((edge ** .6) * (.018 + .05 * (patch[i + a, j + b] - .5) * 2.5) - .006 * (1 - edge))
            if max(hs) < .002: continue
            q = [at(u, v) + Vector((0, 0, h + .003)) for u, v, h in zip(us, vs, hs)]
            poly('snow', list(reversed(q)), grain=(1, 0, 0), smooth=True)

def counter():
    y0, y1 = -1.54, -0.50
    # front posts to the ground at the counter's front corners, carrying the canopy
    for sx in (-1, 1):
        box('oak', (sx * CPOST_X, CPOST_Y, CANOPY_FRONT_Z / 2 - .02), (.12, .12, CANOPY_FRONT_Z - .04))
        cyl('oak', (sx * CPOST_X, CPOST_Y - .062, CANOPY_FRONT_Z - .13), .016, .01, 6, rot=(90, 0, 0), smooth=False)
    # the top: four thick planks with a little gap, nosing proud of the front
    n = 4; w = (y1 - y0 + .02) / n
    for i in range(n):
        y = y0 - .02 + (i + .5) * w
        box('counter', (0, y, TOP - .03), (3.00 - (.0 if i else .0), w - .005, .06), grain=(1, 0, 0))
    # body: plinth, rails, stiles and painted panels on the front, boards on the sides
    fy = y0 + .03
    box('oak', (0, fy + .005, .05), (2.80, .05, .10))
    box('oak', (0, fy, TOP - .10), (2.76, .05, .08))
    box('oak', (0, fy, .145), (2.76, .05, .09))
    stiles = [-1.30, -0.44, 0.44, 1.30]
    for x in stiles: box('oak', (x, fy, (TOP - .06 + .10) / 2), (.08, .05, TOP - .16), grain=(0, 0, 1))
    for a, b in zip(stiles[:-1], stiles[1:]):
        box('paint', ((a + b) / 2, fy + .018, (TOP - .14 + .19) / 2), (b - a - .08, .03, TOP - .14 - .19), unit=True)
    for sx in (-1, 1):
        for k in range(6):
            y = y0 + .08 + (k + .5) * (y1 - y0 - .10) / 6
            box('board', (sx * 1.47, y, (TOP - .06) / 2 + .01), (.03, (y1 - y0 - .10) / 6 - .008, TOP - .08), grain=(0, 0, 1))
    box('board', (0, -0.52, (TOP - .06) / 2), (2.88, .03, TOP - .08), grain=(0, 0, 1))
    box('board', (0, (y0 + y1) / 2, .02), (2.9, 1.0, .04))

def shelves():
    zs = [1.00, 1.40, 1.80]; d = .26; yy = BACK_Y - .09 - d / 2
    for z in zs:
        box('pine', (0, yy, z), (2.64, d, .03), grain=(1, 0, 0))
        for x in (-1.0, 0, 1.0): beam('iron', (x, BACK_Y - .085, z - .02), (x, yy - .10, z - .02), .02, .025)
    # an under-counter style low bench inside (the buns stand on it), one sack beside them
    box('pine', (0, yy - .05, .55), (2.64, .36, .04), grain=(1, 0, 0))
    ico('burlap', (.7, yy - .05, .72), .17, scale=(1, .8, 1.05), rot=(0, 0, rng.uniform(0, 60)))
    # (2.25 pass 2: the goods on the shelves, the samovar, the wreaths and the hanging things are generated models,
    # Authoring/stall225/build_props.py -> MarketStallProps.glb)

def windows():
    """2.25 pass 3: a small lit window in each side wall (frame, cross muntins, a sill with snow on it, a drip cap with
    snow, green shutters folded open), so the sides read warm at night instead of as black boards."""
    yc, zc, w, h = (FRONT_Y + BACK_Y) / 2, 1.60, .46, .42   # clear of the knee braces
    for sx in (-1, 1):
        x0 = sx * (POST_X + .015)            # outer face of the side boards
        out = lambda d: x0 + sx * d
        box('pane', (out(.004), yc, zc), (.008, w, h))
        for dz in (-1, 1): box('oak', (out(.03), yc, zc + dz * (h / 2 + .025)), (.05, w + .10, .05))
        for dy in (-1, 1): box('oak', (out(.03), yc + dy * (w / 2 + .025), zc), (.05, .05, h))
        box('oak', (out(.018), yc, zc), (.022, .024, h))
        box('oak', (out(.018), yc, zc), (.022, w, .024))
        box('oak', (out(.06), yc, zc - h / 2 - .055), (.11, w + .16, .035))                  # sill
        box('snow', (out(.07), yc, zc - h / 2 - .028), (.09, w + .10, .028))
        box('oak', (out(.05), yc, zc + h / 2 + .065), (.09, w + .14, .03), rot=(0, sx * 12, 0))  # drip cap
        box('snow', (out(.055), yc, zc + h / 2 + .092), (.08, w + .10, .03))
        for dy in (-1, 1):
            box('paint', (out(.022), yc + dy * (w / 2 + .05 + .10), zc), (.022, .19, h + .04), grain=(0, 0, 1))
            for dz in (-.12, .12): box('iron', (out(.036), yc + dy * (w / 2 + .05), zc + dz), (.01, .07, .02))

def back_wall():
    """2.25 pass 3 (stall-d): the back must not be a black box. A small lit window between the arms of the cross brace
    (sitting proud of it: frame, muntins, sill and drip cap with snow, no shutters), a wreath on the back gable, and what a
    trader keeps behind the hut: a crate with snow on it, a sled leaning on the wall, a broom. All of it within .5 m of the
    wall and below .55 m except what leans on the wall (export_map.py: one low box ' back')."""
    yc, zc, w, h = 0., 1.66, .46, .40
    y0 = BACK_Y + .015 + .055                 # outer face of the back boards, out past the brace (y .045 +- .02)
    out = lambda d: y0 + d
    box('pane', (0, out(.004), zc), (w, .008, h))
    for dz in (-1, 1): box('oak', (0, out(.03), zc + dz * (h / 2 + .025)), (w + .10, .05, .05))
    for dx in (-1, 1): box('oak', (dx * (w / 2 + .025), out(.03), zc), (.05, .05, h))
    box('oak', (0, out(.018), zc), (.024, .022, h)); box('oak', (0, out(.018), zc), (w, .022, .024))
    box('oak', (0, out(.06), zc - h / 2 - .055), (w + .16, .11, .035))                    # sill
    box('snow', (0, out(.07), zc - h / 2 - .028), (w + .10, .09, .028))
    box('oak', (0, out(.05), zc + h / 2 + .065), (w + .14, .09, .03), rot=(-12, 0, 0))   # drip cap
    box('snow', (0, out(.055), zc + h / 2 + .092), (w + .10, .08, .03))
    # the wreath on the back gable
    gz, gy = EAVE_Z + .30, BACK_Y + .06
    for k in range(14):
        a = 2 * math.pi * k / 14
        ico('pine_needles', (.19 * math.cos(a), gy, gz + .19 * math.sin(a)), .06, scale=(1.3, .6, 1.0), rot=(rng.uniform(0, 90), rng.uniform(0, 90), rng.uniform(0, 90)))
    ico('ribbon', (0, gy + .04, gz - .19), .05, scale=(1.7, .5, .9))
    for k in range(5):
        a = 2 * math.pi * (k + .3) / 5; ico('foil_red' if k % 2 else 'foil_gold', (.19 * math.cos(a), gy + .05, gz + .19 * math.sin(a)), .028)
    # a crate with a cap of snow, right of the middle
    cx, cy = .62, BACK_Y + .30
    for k in range(3):
        z = .03 + (k + .5) * .13
        for sy in (-1, 1): box('pine', (cx, cy + sy * .19, z), (.52, .02, .11))
        for sx in (-1, 1): box('pine', (cx + sx * .25, cy, z), (.02, .38, .11))
    for sx in (-1, 1):
        for sy in (-1, 1): box('oak', (cx + sx * .24, cy + sy * .18, .21), (.04, .04, .42))
    box('pine', (cx, cy, .43), (.52, .40, .02))
    ico('snow', (cx, cy, .46), .22, scale=(1.15, .85, .28))
    # a wooden sled leaning on the wall, left of the middle: two runners curled at the top, four slats
    sx0, foot, top = -.70, BACK_Y + .44, BACK_Y + .10
    for dx in (-.17, .17):
        beam('oak', (sx0 + dx, foot, .02), (sx0 + dx, top, 1.02), .035, .05, up=(1, 0, 0))
        beam('oak', (sx0 + dx, top, 1.02), (sx0 + dx, top + .07, 1.12), .035, .05, up=(1, 0, 0))
        for t in (.25, .7): beam('iron', (sx0 + dx, foot + (top - foot) * t + .025, .02 + 1.0 * t - .05), (sx0 + dx, foot + (top - foot) * t + .025, .02 + 1.0 * t + .05), .012)
    for t in (.18, .38, .58, .78):
        y = foot + (top - foot) * t - .04; z = .02 + 1.0 * t
        box('pine', (sx0, y, z), (.44, .02, .09), rot=(-17, 0, 0))
    beam('ribbon', (sx0 - .17, top - .02, 1.06), (sx0 + .17, top - .02, 1.06), .012)
    # a birch broom leaning in the corner by the crate
    bx = 1.08
    beam('pine', (bx, BACK_Y + .36, .28), (bx - .06, BACK_Y + .08, 1.35), .022)
    cone('burlap', (bx + .01, BACK_Y + .40, .30), .09, .30, 6, down=True)
    return dict(center=(0, BACK_Y + .31), size=(2.2, .42), top=.55)

def garland():
    """Pine rope along the valance top in three swags and up the front bargeboards; bulbs (their own mesh) on it."""
    bulbs = []
    pts = []
    for i in range(81):
        t = i / 80; x = -1.62 + 3.24 * t; swag = abs(math.sin(3 * math.pi * t)); z = CANOPY_FRONT_Z + .03 - .07 * swag
        pts.append(Vector((x, -1.785, z)))
    for k, p in enumerate(pts[:-1]):
        ico('pine_needles', p + Vector((0, 0, rng.uniform(-.01, .01))), .036, scale=(1.5, .75, .7), rot=(rng.uniform(0, 90), rng.uniform(0, 90), rng.uniform(0, 90)))
        if k % 4 == 2: bulbs.append(p + Vector((0, -.035, -.03)))
    for sx in (-1, 1):
        for k in (0, 30, 60):
            pass
    for sx in (-1, 1):   # red bows at the posts
        ico('ribbon', (sx * 1.60, -1.80, CANOPY_FRONT_Z + .02), .05, scale=(1.6, .5, .9))
    # bulbs on the front bargeboards
    for sx in (-1, 1):
        for k in range(1, 8):
            t = k / 8; x = sx * (ROOF_X + .06) * (1 - t) + (-sx * .30) * t * 0 + 0 * t
            x = sx * (ROOF_X + .06) - sx * t * (ROOF_X + .06); z = (EAVE_Z - .05) + t * (RIDGE_Z + .05 - EAVE_Z)
            bulbs.append(Vector((x, ROOF_Y0 - .08, z - .11)))
    # 2.25 pass 3: the back gable and both side eaves too, so the stall glows from every side (rope + bulbs)
    for sx in (-1, 1):
        for k in range(1, 8):
            t = k / 8; x = sx * (ROOF_X + .06) * (1 - t); z = (EAVE_Z - .05) + t * (RIDGE_Z + .05 - EAVE_Z)
            bulbs.append(Vector((x, ROOF_Y1 + .08, z - .11)))
        n = 40
        for i in range(n + 1):
            t = i / n; y = ROOF_Y0 + .25 + (ROOF_Y1 - ROOF_Y0 - .5) * t; sag = abs(math.sin(2 * math.pi * t))
            p = Vector((sx * (ROOF_X - .10), y, EAVE_Z - .13 - .06 * sag))
            ico('pine_needles', p + Vector((0, 0, rng.uniform(-.01, .01))), .032, scale=(.75, 1.5, .7), rot=(rng.uniform(0, 90), rng.uniform(0, 90), rng.uniform(0, 90)))
            if i % 4 == 2: bulbs.append(p + Vector((sx * .03, 0, -.03)))
    return bulbs

def lantern_bracket(glass_c, glass_top, glass_bottom):
    """An iron arm off the left front post and the lantern's own frame, around the old lantern's glass and flame."""
    x, y = glass_c.x, glass_c.y
    # arm from the post
    beam('iron', (-CPOST_X, CPOST_Y, glass_top + .22), (x, y, glass_top + .22), .025)
    beam('iron', (-CPOST_X, CPOST_Y, glass_top - .10), (-CPOST_X + .24, CPOST_Y, glass_top + .21), .02)
    cyl('iron', (x, y, glass_top + .05), .006, .17, 5)
    # cap and base
    lathe('iron', (x, y, glass_top - .01), [(.085, 0), (.09, .012), (.05, .06), (.018, .08), (0, .09)], 8)
    lathe('iron', (x, y, glass_bottom - .035), [(.04, 0), (.075, .02), (.082, .035), (0, .036)], 8)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        beam('iron', (x + .075 * math.cos(a), y + .075 * math.sin(a), glass_bottom - .005), (x + .075 * math.cos(a), y + .075 * math.sin(a), glass_top), .01)

def crates():
    cx, cy = -1.95, -.30
    def crate(c, s, turn):
        slats = 4
        for side in range(4):
            for k in range(slats):
                z = c[2] - s[2] / 2 + (k + .5) * s[2] / slats
                if side < 2:
                    yy = (-1 if side == 0 else 1) * s[1] / 2
                    p = xform([(0, yy, z - c[2])], c, (0, 0, turn))[0]
                    box('pine', p, (s[0], .02, s[2] / slats - .02), rot=(0, 0, turn), grain=None)
                else:
                    xx = (-1 if side == 2 else 1) * s[0] / 2
                    p = xform([(xx, 0, z - c[2])], c, (0, 0, turn))[0]
                    box('pine', p, (.02, s[1], s[2] / slats - .02), rot=(0, 0, turn), grain=None)
        for sx in (-1, 1):
            for sy in (-1, 1):
                p = xform([(sx * (s[0] / 2 - .02), sy * (s[1] / 2 - .02), 0)], c, (0, 0, turn))[0]
                box('oak', p, (.04, .04, s[2]), rot=(0, 0, turn))
        p = xform([(0, 0, -s[2] / 2 + .01)], c, (0, 0, turn))[0]; box('pine', p, (s[0], s[1], .02), rot=(0, 0, turn))
    crate((cx, cy, .21), (.60, .44, .42), 8)
    crate((cx + .02, cy + .02, .63), (.52, .40, .40), -6)
    crate((cx + .05, cy - .58, .19), (.50, .40, .38), 15)
    # snow lumps on the crates, pine boughs and a few poppers in the low one
    ico('snow', (cx, cy, .85), .22, scale=(1.2, .9, .35))
    for k in range(3): ico('pine_needles', (cx + .05 + rng.uniform(-.2, .2), cy - .58 - .16, .30), .07, scale=(1.4, .7, .5))
    return dict(center=(cx + .02, cy - .27), size=(.66, 1.05), top=.86)

def easel():
    """The chalk menu: an easel at the front right, its board where the old one was (menu_face)."""
    # (2.25 pass 2: the board faces the menu's normal; it was turned the other way, so the lettering cut through its left half)
    c = Vector((2.03, -1.59, .87)); turn = math.degrees(math.atan2(-.4695, .8829))   # face normal (Blender x,y) = (-.4695,-.8829) = R @ (0,-1,0)
    normal = Vector((-.4695, -.8829, 0)).normalized()
    R = Euler((0, 0, math.radians(turn)), 'XYZ').to_matrix()
    # board: frame and slate (the slate face sits 6 mm behind 'menu_face')
    W, H = .56, .70
    def L(p): return c + R @ Vector(p)
    box('chalk', L((0, .012, 0)), (W, .02, H), rot=(0, 0, turn), grain=(0, 0, 1))
    for dz in (-H / 2, H / 2): box('oak', L((0, .006, dz)), (W + .08, .04, .045), rot=(0, 0, turn))
    for dx in (-W / 2, W / 2): box('oak', L((dx, .006, 0)), (.045, .04, H + .08), rot=(0, 0, turn))
    box('oak', L((0, -.006, -H / 2 - .055)), (W + .10, .07, .025), rot=(0, 0, turn))   # chalk ledge
    # legs: two at the front, one behind
    for dx in (-.24, .24): beam('oak', L((dx, -.06, -c.z)), L((dx * .8, .03, H / 2 + .14)), .04)
    beam('oak', L((0, .42, -c.z)), L((0, .05, H / 2 + .10)), .04)
    ico('snow', L((0, .01, H / 2 + .05)), .09, scale=(3.4, .6, .4))
    markers['menu_face'] = (c - normal * .0, normal, [.45, .55])
    return dict(center=(c.x + .07, c.y + .10), size=(.72, .55), yaw=turn)

def signboard():
    """The stall's name board on the front gable in the estate's style: dark enamel plate, brass rim, snow on top."""
    y = FRONT_Y - .10; zc = 2.70; W, H = 1.56, .44
    box('petrol', (0, y, zc), (W, .03, H), grain=(1, 0, 0))
    for dz in (-H / 2, H / 2): box('brass', (0, y - .012, zc + dz), (W + .04, .03, .028))
    for dx in (-W / 2, W / 2): box('brass', (dx, y - .012, zc), (.028, .03, H + .04))
    for dx in (-.55, .55): beam('iron', (dx, y + .01, zc + H / 2), (dx, FRONT_Y, zc + H / 2 + .05), .018)
    # snow cap along the top (as the estate's boards have)
    for k in range(9):
        x = -W / 2 + (k + .5) * W / 9
        ico('snow', (x, y - .005, zc + H / 2 + .035), .07, scale=(1.6, .55, .45), rot=(0, rng.uniform(-6, 6), 0))
    markers['sign_face'] = (Vector((0, y - .016, zc)), Vector((0, -1, 0)), [1.36, .34])
    # a brass star on the gable over it
    star = []
    for k in range(10):
        a = math.pi / 2 + k * math.pi / 5; r = .13 if k % 2 == 0 else .055
        star.append(Vector((r * math.cos(a), 0, r * math.sin(a))))
    c = Vector((0, FRONT_Y - .03, 3.02))
    for k in range(10):
        a, b = star[k], star[(k + 1) % 10]
        poly('brass', [c + Vector((0, -.012, 0)), c + b, c + a], grain=(1, 0, 0))

# ---------------------------------------------------------------------------------------------------- Blender plumbing
def build_object(name, which=None):
    objs = []
    for mat, p in parts.items():
        if not p.f or (which and mat not in which): continue
        me = bpy.data.meshes.new(name + '_' + mat); me.from_pydata([tuple(v) for v in p.v], [], p.f)
        uv = me.uv_layers.new(name='grain')
        k = 0
        for poly_, uvs in zip(me.polygons, p.uv):
            for li, (u, v) in zip(poly_.loop_indices, uvs): uv.data[li].uv = (u, v)
        for poly_, sm in zip(me.polygons, p.smooth): poly_.use_smooth = sm
        me.materials.append(material(mat)); ob = bpy.data.objects.new(name + '_' + mat, me); bpy.context.scene.collection.objects.link(ob); objs.append(ob)
    return join(objs, name)

def join(objects, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; ob.name = ob.data.name = name; return ob

MATCACHE = {}
def material(key):
    if key in MATCACHE: return MATCACHE[key]
    kind, stops, rough, metal, extra = MATS[key]
    m = bpy.data.materials.new('stall ' + key); m.use_nodes = True; nt = m.node_tree; N, Lk = nt.nodes, nt.links
    bsdf = N['Principled BSDF']; bsdf.inputs['Roughness'].default_value = rough; bsdf.inputs['Metallic'].default_value = 0
    uvn = N.new('ShaderNodeUVMap'); uvn.uv_map = 'grain'
    sep = N.new('ShaderNodeSeparateXYZ'); Lk.new(uvn.outputs['UV'], sep.inputs[0])
    pos = N.new('ShaderNodeNewGeometry')
    def math_(op, a, b=None, clamp=False):
        n = N.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
        for i, x in enumerate((a, b)):
            if x is None: continue
            if isinstance(x, (int, float)): n.inputs[i].default_value = x
            else: Lk.new(x, n.inputs[i])
        return n.outputs[0]
    def noise(vec, scale, detail=4, rough_=.55, distort=0.):
        n = N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = rough_; n.inputs['Distortion'].default_value = distort
        if vec is not None: Lk.new(vec, n.inputs['Vector'])
        return n.outputs['Fac']
    def combine(a, b, c):
        n = N.new('ShaderNodeCombineXYZ')
        for i, x in enumerate((a, b, c)):
            if isinstance(x, (int, float)): n.inputs[i].default_value = x
            else: Lk.new(x, n.inputs[i])
        return n.outputs[0]
    if kind == 'wood':
        g = noise(combine(math_('MULTIPLY', sep.outputs[0], .7), math_('MULTIPLY', sep.outputs[1], 26.), 0), 1.0, 8, .6, 2.2)
        plank = noise(combine(math_('MULTIPLY', sep.outputs[0], .05), math_('MULTIPLY', sep.outputs[1], 3.), 5.), 2.0, 2)
        fac = math_('ADD', math_('MULTIPLY', math_('SUBTRACT', g, .35), 1.5), math_('MULTIPLY', math_('SUBTRACT', plank, .5), .5))
        fac = math_('MULTIPLY', math_('ADD', fac, .1), .8)
        wear = extra.get('wear', 0)
        if wear:
            bev = N.new('ShaderNodeBevel'); bev.inputs['Radius'].default_value = .02; bev.samples = 6
            dot = N.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'; Lk.new(bev.outputs[0], dot.inputs[0]); Lk.new(pos.outputs['Normal'], dot.inputs[1])
            edge = math_('MULTIPLY', math_('SUBTRACT', 1., dot.outputs['Value']), 12. * wear, clamp=True)
            speck = noise(None, 40, 3)
            fac = math_('ADD', fac, math_('MULTIPLY', edge, math_('ADD', speck, .2)))
        fac = math_('ADD', fac, 0., clamp=True)
    elif kind == 'stripes':
        axis = sep.outputs[1] if extra.get('axis') == 'v' else sep.outputs[0]
        w = extra.get('width', .25)
        s = math_('SINE', math_('MULTIPLY', axis, math.pi / w))
        st = math_('GREATER_THAN', s, 0.)
        dirt = noise(None, 9, 5)
        fac = math_('ADD', math_('MULTIPLY', st, .8), math_('MULTIPLY', dirt, .2), clamp=True)
    elif kind == 'shingle':
        br = N.new('ShaderNodeTexBrick'); Lk.new(combine(sep.outputs[0], sep.outputs[1], 0), br.inputs['Vector'])
        br.inputs['Scale'].default_value = 1.; br.inputs['Brick Width'].default_value = .16; br.inputs['Row Height'].default_value = .20
        br.inputs['Mortar Size'].default_value = .008; br.offset = .5
        br.inputs['Color1'].default_value = (1, 1, 1, 1); br.inputs['Color2'].default_value = (.7, .7, .7, 1); br.inputs['Mortar'].default_value = (0, 0, 0, 1)
        bw = N.new('ShaderNodeRGBToBW'); Lk.new(br.outputs['Color'], bw.inputs[0])
        fac = math_('MULTIPLY', bw.outputs[0], math_('ADD', math_('MULTIPLY', noise(None, 25, 5), .6), .5), clamp=True)
    elif kind == 'panel':
        # a painted panel with a cream line inset from its edge
        du = math_('MINIMUM', sep.outputs[0], math_('SUBTRACT', 1., sep.outputs[0]))
        dv = math_('MINIMUM', sep.outputs[1], math_('SUBTRACT', 1., sep.outputs[1]))
        d = math_('MINIMUM', math_('MULTIPLY', du, 2.6), dv)
        line = math_('MULTIPLY', math_('GREATER_THAN', d, .10), math_('LESS_THAN', d, .14))
        # a diamond in the middle
        dia = math_('ADD', math_('ABSOLUTE', math_('SUBTRACT', sep.outputs[0], .5)), math_('MULTIPLY', math_('ABSOLUTE', math_('SUBTRACT', sep.outputs[1], .5)), .45))
        dline = math_('MULTIPLY', math_('GREATER_THAN', dia, .16), math_('LESS_THAN', dia, .19))
        paint = math_('MAXIMUM', line, dline)
        fac = math_('ADD', math_('MULTIPLY', paint, .9), math_('MULTIPLY', noise(None, 30, 4), .1))
    elif kind == 'noise':
        fac = noise(None, extra.get('scale', 10), 5)
        fac = math_('MULTIPLY', math_('SUBTRACT', fac, .2), 1.6, clamp=True)
    else:
        fac = None
    ramp = N.new('ShaderNodeValToRGB'); els = ramp.color_ramp.elements
    els[0].position = stops[0][0]; els[0].color = (*stops[0][1], 1)
    if len(stops) == 1: els[1].position = 1; els[1].color = (*stops[0][1], 1)
    else:
        els[1].position = stops[-1][0]; els[1].color = (*stops[-1][1], 1)
        for pos_, col in stops[1:-1]: e = els.new(pos_); e.color = (*col, 1)
    if fac is not None: Lk.new(fac, ramp.inputs['Fac'])
    Lk.new(ramp.outputs['Color'], bsdf.inputs['Base Color'])
    m['metal'] = metal; m['rough'] = rough
    MATCACHE[key] = m; return m

def bake(body):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = SAMPLES
    try: sc.cycles.use_denoising = False
    except Exception: pass
    if not sc.world: sc.world = bpy.data.worlds.new('w')
    sc.world.light_settings.distance = .45
    me = body.data
    atlas = me.uv_layers.new(name='atlas'); me.uv_layers.active = atlas
    bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=.004, area_weight=0., correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(margin=.004, rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    imgs = {}
    def target(name, colorspace='sRGB'):
        img = bpy.data.images.new(name, ATLAS, ATLAS, alpha=False, float_buffer=False); img.colorspace_settings.name = colorspace
        for slot in body.material_slots:
            nt = slot.material.node_tree; n = nt.nodes.get('bake_target') or nt.nodes.new('ShaderNodeTexImage'); n.name = 'bake_target'
            n.image = img; nt.nodes.active = n
        return img
    sc.render.bake.margin = 6; sc.render.bake.use_clear = True
    col = target('stall albedo'); sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False; sc.render.bake.use_pass_color = True
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, uv_layer='atlas')
    imgs['albedo'] = np.array(col.pixels[:]).reshape(ATLAS, ATLAS, 4)
    ao = target('stall ao', 'Non-Color'); bpy.ops.object.bake(type='AO', uv_layer='atlas')
    imgs['ao'] = np.array(ao.pixels[:]).reshape(ATLAS, ATLAS, 4)[..., 0]
    # finish: emission (metal, rough, 0) per material
    for slot in body.material_slots:
        m = slot.material; b = m.node_tree.nodes['Principled BSDF']
        b.inputs['Emission Color'].default_value = (m['metal'], m['rough'], 0, 1); b.inputs['Emission Strength'].default_value = 1
    fin = target('stall finish', 'Non-Color'); bpy.ops.object.bake(type='EMIT', uv_layer='atlas')
    imgs['finish'] = np.array(fin.pixels[:]).reshape(ATLAS, ATLAS, 4)
    for slot in body.material_slots: slot.material.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = 0
    return imgs

def to_srgb(x): return np.where(x <= .0031308, 12.92 * x, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - .055)

def compose(imgs, body):
    alb = imgs['albedo'][..., :3]; ao = np.clip(imgs['ao'], 0, 1)
    shade = .62 + .38 * ao ** .8
    out = np.clip(alb * 1.22 * shade[..., None], 0, 1)
    img = bpy.data.images.new('Market stall', ATLAS, ATLAS, alpha=False); img.colorspace_settings.name = 'sRGB'
    px = np.concatenate([out, np.ones((ATLAS, ATLAS, 1))], axis=2); img.pixels.foreach_set(px.astype(np.float32).ravel())
    img.file_format = 'JPEG'; path = '/tmp/stall225/atlas.jpg'; img.filepath_raw = path; bpy.context.scene.render.image_settings.quality = 88; img.save()
    fin = imgs['finish']; metal = np.clip(fin[..., 0], 0, 1); rough = np.clip(fin[..., 1], .05, 1)
    # occluded corners read rougher; worn wood (light) a little smoother
    rough = np.clip(rough + .12 * (1 - ao), 0, 1)
    k = ATLAS // FINISH
    small = lambda a: a.reshape(FINISH, k, FINISH, k).mean(axis=(1, 3))
    m, s = small(metal), 1 - small(rough)
    packed = np.stack([m, 1 - s, m, s], axis=2)
    fimg = bpy.data.images.new('Shop finishes (linear)', FINISH, FINISH, alpha=True); fimg.colorspace_settings.name = 'Non-Color'
    fimg.pixels.foreach_set(packed.astype(np.float32).ravel()); fimg.file_format = 'PNG'; fimg.filepath_raw = '/tmp/stall225/finish.png'; fimg.save()
    # the body gets one plain material with the atlas
    mat = bpy.data.materials.new('Market stall'); mat.use_nodes = True; nt = mat.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path); nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 1; b.inputs['Metallic'].default_value = 0
    me = body.data; me.materials.clear(); me.materials.append(mat)
    for p in me.polygons: p.material_index = 0
    me.uv_layers.remove(me.uv_layers['grain']); me.uv_layers.active = me.uv_layers['atlas']; me.uv_layers['atlas'].active_render = True
    return out

def paint_faces(px, body, polys, colour):
    """Fill the atlas triangles of these faces with a colour (px is a smaller copy of the atlas, row 0 = v 0)."""
    size = px.shape[0]; uv = body.data.uv_layers['atlas'].data; me = body.data
    for pi in polys:
        loops = list(me.polygons[pi].loop_indices); pts = [np.array(uv[l].uv) * size for l in loops]
        for k in range(1, len(pts) - 1):
            a, b, c = pts[0], pts[k], pts[k + 1]
            lo = np.floor(np.minimum(np.minimum(a, b), c) - 1).astype(int).clip(0, size - 1); hi = np.ceil(np.maximum(np.maximum(a, b), c) + 1).astype(int).clip(0, size - 1)
            ys, xs = np.mgrid[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1]; P = np.stack([xs + .5, ys + .5], -1)
            d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
            if abs(d) < 1e-9: continue
            l1 = ((b[1] - c[1]) * (P[..., 0] - c[0]) + (c[0] - b[0]) * (P[..., 1] - c[1])) / d
            l2 = ((c[1] - a[1]) * (P[..., 0] - c[0]) + (a[0] - c[0]) * (P[..., 1] - c[1])) / d
            m = (l1 > -.08) & (l2 > -.08) & (1 - l1 - l2 > -.08)
            px[ys[m], xs[m]] = colour

def glow_bake(body, lit, panes=(), bulbs=()):
    """2.25 pass 2: the light inside, baked. The hanging kerosene lantern (MarketStallProps' prop_lantern), the iron
    lantern on the left post and a little fill under the canopy, with the world black: what the stall's own lamps
    put on its boards, shelves and counter (colour x light, shadowed by the walls). The game draws it as the body's
    emission, so the shelves read from across the yard at night without any more real-time lights."""
    sc = bpy.context.scene; w = sc.world; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 0
    lights = []
    # 2.25 pass 3 (stall-d): the lamps stronger (pass 2 read as dim brown on black from 6 m), the strip hidden under the
    # canopy front lip (.0, -1.62, 1.86) lights the goods and the counter top, the shelves get the lantern's light.
    for at, energy in (((.25, .45, 1.80), 70), ((-1.21, -1.49, 1.52), 24), ((.35, -1.10, 1.70), 18), ((-.9, .80, 1.30), 16), ((.9, .80, 1.30), 16),
                       ((-.75, -1.45, 1.86), 9), ((.75, -1.45, 1.86), 9), ((0, .95, 1.75), 14),
                       # the lit windows wash their frames and sills outside
                       ((-1.62, .44, 1.62), 6), ((1.62, .44, 1.62), 6), ((0, BACK_Y + .45, 1.62), 14),
                       # (and a low wash on the back's crate, sled and broom, as if from the window above)
                       ((0, BACK_Y + .9, .9), 10),
                       # 2.25 pass 4: the lit snow before the counter throws a little warm light back on its front panels
                       ((-.8, -2.45, .35), 7), ((.8, -2.45, .35), 7)):
        l = bpy.data.lights.new('glow', 'POINT'); l.energy = energy; l.color = (1, .70, .42); l.shadow_soft_size = .15
        o = bpy.data.objects.new('glow', l); o.location = at; sc.collection.objects.link(o); lights.append(o)
    # 2.25 pass 3: the outside garland bulbs (back gable, side eaves) wash the walls under them warm
    # (pass 3: and the front ones too: the canopy edge and the bargeboards catch the bulbs' light, a warm rim)
    for b in bulbs:
        if True:
            l = bpy.data.lights.new('glow', 'POINT'); l.energy = 3.6 if (b.y > ROOF_Y0 - .02 or abs(b.x) > ROOF_X - .3) else 1.2; l.color = (1, .72, .45); l.shadow_soft_size = .05
            o = bpy.data.objects.new('glow', l); o.location = b; sc.collection.objects.link(o); lights.append(o)
    size = ATLAS // 2
    img = bpy.data.images.new('stall glow', size, size, alpha=False, float_buffer=True)
    nt = body.data.materials[0].node_tree; n = nt.nodes.new('ShaderNodeTexImage'); n.image = img; nt.nodes.active = n
    bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
    sc.cycles.samples = max(SAMPLES, 48); sc.render.bake.use_selected_to_active = False
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'DIRECT', 'INDIRECT', 'COLOR'}, uv_layer='atlas')
    px = np.array(img.pixels[:]).reshape(size, size, 4)[..., :3]
    # and a cool fill everywhere (moonlit snow round it), so the walls do not go black away from the lamps
    k = ATLAS // size; small = lit[..., :3].reshape(size, k, size, k, 3).mean(axis=(1, 3))
    px = px + .72 * small * np.array([.78, .86, 1.0])
    paint_faces(px, body, panes, np.array([.95, .40, .10]))   # lamp-lit frosted glass
    out = to_srgb(1 - np.exp(-px * 2.2))
    g = bpy.data.images.new('Stall glow', size, size, alpha=False); g.colorspace_settings.name = 'sRGB'
    g.pixels.foreach_set(np.concatenate([out, np.ones((size, size, 1))], axis=2).astype(np.float32).ravel())
    g.file_format = 'JPEG'; g.filepath_raw = '/tmp/stall225/glow.jpg'; sc.render.image_settings.quality = 85; g.save()
    nt.nodes.remove(n)
    for o in lights: bpy.data.objects.remove(o, do_unlink=True)
    print('GLOW mean', float(out.mean()), flush=True)

def pivot(ob, at):
    ob.data.transform(Matrix.Translation(-Vector(at))); ob.location = Vector(at); ob['pivot'] = unity(at)

def marker(name, at, **extras):
    e = bpy.data.objects.new(name, None); e.location = Vector(at); bpy.context.scene.collection.objects.link(e)
    e['at'] = unity(at)
    for k, v in extras.items(): e[k] = v
    return e

def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)

def finish_glb(path, finish_png):
    """Embed the linear finish map as the body material's metallicRoughnessTexture (as shop220/stall_finishes.py does)."""
    data = path.read_bytes(); jl = struct.unpack_from('<I', data, 12)[0]; doc = json.loads(data[20:20 + jl])
    bin_off = 20 + jl; bl = struct.unpack_from('<I', data, bin_off)[0]; blob = bytearray(data[bin_off + 8: bin_off + 8 + bl])
    png = pathlib.Path(finish_png).read_bytes()
    while len(blob) % 4: blob.append(0)
    doc['bufferViews'].append(dict(buffer=0, byteOffset=len(blob), byteLength=len(png))); blob += png
    while len(blob) % 4: blob.append(0)
    doc['buffers'][0]['byteLength'] = len(blob)
    doc['images'].append(dict(bufferView=len(doc['bufferViews']) - 1, mimeType='image/png', name='Shop finishes (linear)'))
    doc.setdefault('samplers', []).append(dict(magFilter=9729, minFilter=9987, wrapS=33071, wrapT=33071))
    doc['textures'].append(dict(source=len(doc['images']) - 1, sampler=len(doc['samplers']) - 1))
    finish_texture = len(doc['textures']) - 1
    glow = pathlib.Path('/tmp/stall225/glow.jpg').read_bytes()
    doc['bufferViews'].append(dict(buffer=0, byteOffset=len(blob), byteLength=len(glow))); blob += glow
    while len(blob) % 4: blob.append(0)
    doc['buffers'][0]['byteLength'] = len(blob)
    doc['images'].append(dict(bufferView=len(doc['bufferViews']) - 1, mimeType='image/jpeg', name='Stall glow'))
    doc['samplers'].append(dict(magFilter=9729, minFilter=9987, wrapS=33071, wrapT=33071))
    doc['textures'].append(dict(source=len(doc['images']) - 1, sampler=len(doc['samplers']) - 1))
    glow_texture = len(doc['textures']) - 1
    body = next(m for m in doc['meshes'] if m['name'] == 'MarketStall'); mat = doc['materials'][body['primitives'][0]['material']]
    mat['emissiveTexture'] = dict(index=glow_texture); mat['emissiveFactor'] = [1, 1, 1]
    pbr = mat.setdefault('pbrMetallicRoughness', {}); pbr['metallicRoughnessTexture'] = dict(index=finish_texture); pbr['metallicFactor'] = 1; pbr['roughnessFactor'] = 1
    mat['doubleSided'] = True
    js = json.dumps(doc, separators=(',', ':')).encode()
    while len(js) % 4: js += b' '
    out = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(blob)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(blob), 0x004E4942) + bytes(blob)
    path.write_bytes(out); return out

# ---------------------------------------------------------------------------------------------------- main
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # keep the previous lantern's glass and flame (their UV/ramp conventions are what MarketStallLife expects)
    bpy.ops.import_scene.gltf(filepath=str(OLD))
    old = {o.name: o for o in bpy.context.scene.objects}
    glass, flame = old.get('stall_glass'), old.get('stall_flame')
    keep = [o for o in (glass, flame) if o]
    for o in list(bpy.context.scene.objects):
        if o not in keep: bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.users == 0: bpy.data.meshes.remove(me)
    for o in keep:
        o.parent = None; o.rotation_mode = 'QUATERNION'
    gpts = [glass.matrix_world @ v.co for v in glass.data.vertices]
    gc = sum(gpts, Vector()) / len(gpts); gtop = max(p.z for p in gpts); gbot = min(p.z for p in gpts)
    new_c = Vector((-1.21, CPOST_Y - .02, 1.50))
    shift = new_c - Vector((gc.x, gc.y, (gtop + gbot) / 2))
    for o in keep:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4); o.data.transform(Matrix.Translation(shift))
    gtop += shift.z; gbot += shift.z
    fpts = [v.co for v in flame.data.vertices]; flame_base = Vector((new_c.x, new_c.y, min(p.z for p in fpts)))
    hut(); roof(); snow_on_roof(); canopy(); counter(); shelves(); signboard()
    bell_at = (-1.30, -0.62, TOP + .002); markers['samovar_steam'] = Vector((-.98, -.80, TOP + .56)); lantern_bracket(new_c, gtop, gbot)
    candle_top = flame_base.z - .004
    cyl('candle', (new_c.x, new_c.y, gbot - .01), .022, candle_top - gbot + .01, 8)
    crate_box = crates(); easel_box = easel()
    bulbs = garland()
    body = build_object('MarketStall', [k for k in MATS])
    print('BODY tris', tris(body), flush=True)
    imgs = bake(body)
    panes = [p.index for p in body.data.polygons if body.material_slots[p.material_index].material.name.endswith(' pane')]
    lit = compose(imgs, body); glow_bake(body, lit, panes, bulbs)
    # bulbs: their own mesh, emissive in game (MarketStallLife)
    for p in parts.values(): p.v.clear(); p.f.clear(); p.uv.clear(); p.smooth.clear()
    for b in bulbs: ico('candle', b, .022, scale=(1, 1, 1.35))
    bulb_ob = build_object('stall_bulbs', ['candle'])
    bm = bpy.data.materials.new('Filament honey'); bm.use_nodes = True; bulb_ob.data.materials.clear(); bulb_ob.data.materials.append(bm)
    bulb_ob.data.uv_layers['grain'].name = 'UVMap'
    bc = sum(bulbs, Vector()) / len(bulbs); pivot(bulb_ob, bc); bulb_ob['bulbs'] = [unity(b) for b in bulbs]
    for p in parts.values(): p.v.clear(); p.f.clear(); p.uv.clear(); p.smooth.clear()
    # the hand bell, swinging about its handle top
    lathe('brass', (0, 0, 0), [(.0, -.002), (.048, 0), (.045, .012), (.032, .045), (.018, .06), (.008, .065), (.008, .10), (.014, .11), (0, .118)], 10)
    bell_ob = build_object('stall_bell', ['brass'])
    bell_ob.data.transform(Matrix.Translation(Vector(bell_at)))
    bm2 = bpy.data.materials.new('Bell brass'); bm2.use_nodes = True; bn = bm2.node_tree.nodes['Principled BSDF']
    bn.inputs['Base Color'].default_value = (.75, .55, .24, 1); bn.inputs['Metallic'].default_value = 1; bn.inputs['Roughness'].default_value = .3
    bell_ob.data.materials.clear(); bell_ob.data.materials.append(bm2); bell_ob.data.uv_layers['grain'].name = 'UVMap'
    pivot(bell_ob, Vector(bell_at) + Vector((0, 0, .118)))
    icicle_obs = []
    for g in sorted(ICICLES):
        for p in parts.values(): p.v.clear(); p.f.clear(); p.uv.clear(); p.smooth.clear()
        for c, r, L in ICICLES[g]: cone('ice', c, r, L, 5)
        ob = build_object('stall_icicles_%d' % g, ['ice']); ob.data.uv_layers['grain'].name = 'UVMap'
        top = Vector((sum(c[0] for c, _, _ in ICICLES[g]) / len(ICICLES[g]), sum(c[1] for c, _, _ in ICICLES[g]) / len(ICICLES[g]), EAVE_Z - .055))
        pivot(ob, top); icicle_obs.append(ob)
    pivot(flame, flame_base); gb = Vector((new_c.x, new_c.y, (gtop + gbot) / 2)); pivot(glass, gb)
    flame.name = flame.data.name = 'stall_flame'; glass.name = glass.data.name = 'stall_glass'
    ms = []
    ms.append(marker('lantern_light', flame_base + Vector((0, 0, .045))))
    ms.append(marker('samovar_steam', markers['samovar_steam']))
    at, n, size = markers['sign_face']; ms.append(marker('sign_face', at, normal=unity(n), size=size))
    at, n, size = markers['menu_face']; ms.append(marker('menu_face', at, normal=unity(n), size=size))
    ms.append(marker('bell_ring', Vector(bell_at) + Vector((0, 0, .06))))
    objs = [body, flame, glass, bulb_ob, bell_ob] + icicle_obs + ms
    co = np.array([v.co[:] for v in body.data.vertices]); lo, hi = co.min(0), co.max(0)
    size_ = [round(float(hi[0] - lo[0]), 3), round(float(hi[2] - lo[2]), 3), round(float(hi[1] - lo[1]), 3)]
    print('BOUNDS', lo.round(3).tolist(), hi.round(3).tolist(), flush=True)
    path = OUT / 'MarketStall.glb'
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB', use_selection=True, export_yup=True, export_apply=True,
                              export_image_format='JPEG', export_jpeg_quality=88, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=True,
                              export_animations=False, export_tangents=False)
    data = finish_glb(path, '/tmp/stall225/finish.png')
    jl = struct.unpack_from('<I', data, 12)[0]; doc = json.loads(data[20:20 + jl])
    names = [m['name'] for m in doc['meshes']]
    assert names[0] == 'MarketStall', names
    for m in doc['meshes']: assert len(m['primitives']) == 1, m['name']
    record = dict(source='Procedural, Authoring/stall225/build_stall.py (Blender; lantern glass and flame kept from the 2.21 model)',
                  body='MarketStall', runtime_triangles=tris(body) + tris(flame) + tris(glass) + tris(bulb_ob) + tris(bell_ob) + sum(tris(o) for o in icicle_obs),
                  body_triangles=tris(body), size=size_, height=size_[1], texture_size=[ATLAS, ATLAS], finish_map_size=[FINISH, FINISH],
                  meshes=names, colliders=dict(crates=crate_box, easel=easel_box),
                  runtime_sha256=hashlib.sha256(data).hexdigest(), bytes=len(data))
    path.with_suffix('.json').write_text(json.dumps(record, indent=2) + '\n')
    print('EXPORTED', json.dumps(record), flush=True)
    if PREVIEWS: previews(body, objs)

def previews(body, objs):
    import os
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'CYCLES'
    sc.render.resolution_x, sc.render.resolution_y = 960, 640
    if sc.render.engine == 'CYCLES': sc.cycles.samples = 24
    g = bpy.data.meshes.new('ground'); g.from_pydata([(-8, -8, 0), (8, -8, 0), (8, 8, 0), (-8, 8, 0)], [], [(0, 1, 2, 3)]); go = bpy.data.objects.new('ground', g); sc.collection.objects.link(go)
    gm = bpy.data.materials.new('g'); gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.6, .64, .7, 1); g.materials.append(gm)
    w = sc.world; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.05, .06, .09, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1.0
    sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 1.5; so = bpy.data.objects.new('sun', sun); so.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(so)
    pl = bpy.data.lights.new('lamp', 'POINT'); pl.energy = 60; pl.color = (1, .7, .4); po = bpy.data.objects.new('lamp', pl); po.location = (-1.2, -1.5, 1.5); sc.collection.objects.link(po)
    cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    for name, at in (('front', (0, -6.5, 1.7)), ('left', (-5, -4.5, 2.0)), ('right', (5, -4.5, 1.9)), ('back', (3, 6, 2.6)), ('counter', (.2, -2.3, 1.5)), ('above', (-4, -4.5, 5.5)), ('gable', (.8, -3.2, 2.3))):
        co.location = Vector(at) * (1.25 if name != 'counter' else 1); d = Vector((0, -.3, 1.7 if name != 'counter' else 1.1)) - co.location; co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(PREVIEWS, 'preview-' + name + '.png'); bpy.ops.render.render(write_still=True)

main()
