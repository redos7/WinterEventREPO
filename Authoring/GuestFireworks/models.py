"""The guests' fireworks as things: candle, five rockets, whirligig, box of 36, crate of mortars. Everything is modelled here, nothing comes from
outside. Run inside Blender (it only reckons how much open air each corner sees):

    Blender -b --factory-startup -P Authoring/GuestFireworks/models.py -- Mod/Fireworks/fireworks.bin [plain]

Unity's axes and metres: x right, y up, z ahead; +z is the side one looks at; y 0 is the ground (a rocket's stick goes below it).
Finishes and file as Authoring/StallShow/models.py, whose kit this uses. The labels lie on one sheet (LABELS), in the order of the kinds."""
import math, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "StallShow"))
from models import TAU, Part, bevelled, grid, normals, occlude, outward, revolve, slab, sweep, unit, weld_normals, write  # noqa: E402

V = lambda *k: np.array(k, float)


# Where each kind's label lies on the sheet of 2048 by 2048 (x, y from above, width, height): every one in the proportion of what it is pasted on.
SHEET = 2048; LABELS = [(0, 0, 448, 960), (448, 0, 768, 960), (0, 1600, 1100, 424), (1216, 0, 832, 876), (0, 960, 620, 640), (1100, 1600, 900, 434), (1528, 960, 520, 520), (620, 960, 908, 640), (1528, 1484, 520, 112)]


def cell(k):
    """A label as u0, v0, u1, v1, a hair inside its edges."""
    x, y, w, h = LABELS[k]; e = 1.5; return ((x + e) / SHEET, 1 - (y + h - e) / SHEET, (x + w - e) / SHEET, 1 - (y + e) / SHEET)
def turn(piece, by=-math.pi / 2):
    p, n, uv, tri = piece; c, s = math.cos(by), math.sin(by); m = np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]]); return p @ m.T, n @ m.T, uv, tri
def move(piece, at=(0, 0, 0), tilt=None, scale=1.):
    p, n, uv, tri = piece; p = p * scale
    if tilt is not None: p, n = p @ tilt.T, n @ tilt.T
    return p + np.asarray(at, float), n, uv, tri
def rot(axis, deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a); return {"x": np.array([[1, 0, 0], [0, c, -s], [0, s, c]]), "y": np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]), "z": np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])}[axis]
def smooth(points, n=48, soften=12):
    k = np.asarray(points, float); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(k, axis=0), axis=1))]; t = np.linspace(0, s[-1], n); p = np.stack([np.interp(t, s, k[:, c]) for c in range(k.shape[1])], 1)
    for _ in range(soften): p[1:-1] = .25 * p[:-2] + .5 * p[1:-1] + .25 * p[2:]
    return p
def ribbon_section(wide, thick): return lambda f: (math.cos(f) * wide, math.sin(f) * thick)  # flat towards `up`
def label(part, k, r, lo, hi, sides=56, seam=True, at=(0, 0, 0)):
    """A tube with its printed sheet pasted round it, the seam behind; the edges of the sheet stand off a little."""
    y = np.linspace(lo, hi, 9); ridge = (lambda t, i, q: q + (.0007 * math.exp(-((t / TAU) % 1 / .02) ** 2) if seam else 0)); part.add("label", *move(turn(revolve([(r, q) for q in y], sides, radius=ridge, uv=cell(k))), at))
def cord(part, r, y, wide=.0015, finish="gold", at=(0, 0, 0), strands=2, wind=26):
    th = np.linspace(0, TAU, 73)[:-1]
    for s in range(strands): f = th * wind + s * TAU / strands; part.add(finish, *move(sweep(np.stack([(r + .0011 * np.cos(f)) * np.cos(th), y + .0011 * np.sin(f), (r + .0011 * np.cos(f)) * np.sin(th)], 1), wide, 5, True, up=(0, 1, 0)), at))
def twine(part, cx, cz, r, back, y, turns=4, wide=.0013):
    """String wound round tube and stick together, with a knot and two ends."""
    n = 40 * turns; f = np.linspace(0, TAU * turns, n); hull = lambda a: (cx + (r + .0014) * math.cos(a), cz + (r + .0014) * math.sin(a) if math.sin(a) > -.35 else max(cz - r - back, cz + (r + back) * math.sin(a) * 1.05))
    p = np.array([(hull(a)[0], y + .0026 * a / TAU, hull(a)[1]) for a in f]); part.add("string", *sweep(p, wide, 6, uv=(0, 0, 30, 1)))
    for s in (-1, 1): part.add("string", *sweep(smooth([(cx, y + .004, cz + r + .002), (cx + s * .012, y + .010, cz + r + .010), (cx + s * .022, y - .008, cz + r + .008), (cx + s * .019, y - .026, cz + r + .009)], 20), wide * .85, 6, uv=(0, 0, 6, 1)))
    part.add("string", *slab((.007, .006, .006), (cx, y + .004, cz + r + .003), power=2.5, n=6))
def ruffle(part, r, y, wide, finish="foil", pleats=18, down=True, depth=.018, at=(0, 0, 0)):
    """A collar of crimped paper."""
    s = -1 if down else 1; lip = [(r, y), (r + wide * .30, y + s * depth * .25), (r + wide * .7, y + s * depth * .65), (r + wide, y + s * depth)]; wave = lambda t, i, q: q * (1 + .075 * i / 3 * math.sin(t * pleats)); p, n, uv, tri = revolve(lip, pleats * 6, radius=wave, uv=(0, 0, 5, .4))
    p[:, 1] += .0032 * np.repeat(np.arange(4) / 3, pleats * 6 + 1) * np.cos(np.tile(np.linspace(0, TAU, pleats * 6 + 1), 4) * pleats + .6); n = weld_normals(p, normals(p, tri)); part.add(finish, *move((p, n, uv, tri), at)); part.add(finish, *move((p - n * .0004, -n, uv, tri[:, ::-1]), at))
def fuse(part, points, wide=.0021):
    p, n, uv, tri = sweep(smooth(points, 60, 14), wide, 8, uv=(0, 0, 14, 1)); part.add("fuse", p, n, uv, tri); part.a[-1] = np.c_[np.clip(uv[:, 0] / 14, 0, 1), np.zeros((len(p), 3))]
def stick(part, top, low=-.16, wide=.0088, at=(0, 0, 0)):
    """A pine lath, a little sharpened below."""
    y = [low, low + .05, top]; w = [.12, 1, 1]; square = lambda f: (math.copysign(abs(math.cos(f)) ** .35, math.cos(f)), math.copysign(abs(math.sin(f)) ** .35, math.sin(f))); part.add("wood", *move(sweep(np.array([(0, q, 0) for q in y]), np.array(w) * wide / 2, 16, up=(0, 0, 1), uv=(0, 0, 8, .2), section=square), at))
def star(part, c, r, points=8, inner=.42, thick=.006, finish="gold"):
    ring = [(math.sin(k * math.pi / points) * (r if k % 2 == 0 else r * inner), math.cos(k * math.pi / points) * (r if k % 2 == 0 else r * inner)) for k in range(points * 2 + 1)]; pts, nn, tr = [], [], []
    for side in (1, -1):
        for k in range(points * 2): a, b = ring[k], ring[k + 1]; A, B, C = V(a[0], a[1], 0), V(b[0], b[1], 0), V(0, 0, thick * side); f = np.cross(B - C, A - C); f /= np.linalg.norm(f); f = f if f[2] * side > 0 else -f; q = len(pts); pts += [C, A, B]; nn += [f] * 3; tr.append((q, q + 1, q + 2))
    pts, nn, tr = np.array(pts), np.array(nn), np.array(tr); part.add(finish, pts + c, nn, pts[:, :2] * 20, outward(pts, nn, tr))


# ---------------------------------------------------------------- 40 the Roman candle: held at y 0 to .1
def candle():
    p = Part(); r = .0190; p.add("wood", *revolve(bevelled([(0, -.055, 0), (.0125, -.055, 1), (.0150, -.045, .8), (.0105, -.030, 1), (.0135, -.012, 1), (.0205, .002, .8), (.0205, .012, 1), (.0192, .013, 0)], .004), 32, uv=(0, 0, 1, .6)))
    p.add("striped", *turn(revolve([(r, .012), (r, .086)], 44, uv=(0, 0, 1, .35)))); label(p, 0, r + .0004, .086, .352); p.add("striped", *turn(revolve([(r, .352), (r, .398)], 44, uv=(0, 0, 1, .22))))
    for y in (.0135, .086, .352, .397): cord(p, r + .0012, y, .0014)
    p.add("clay", *revolve(bevelled([(r, .397, 0), (r + .0006, .402, 1), (.0125, .403, 1), (.0110, .392, .5), (.0105, .375, 0)], .0014), 32)); p.add("hole", *revolve([(.0107, .378), (.0001, .378)], 18))
    # A twist of red tissue over the mouth, torn open where the fuse comes out.
    tissue = lambda t, i, q: q * (1 + .10 * math.sin(t * 9 + i) + .06 * math.sin(t * 4)); lip = [(r + .001, .384), (.0212, .397), (.0225, .409), (.0180, .420), (.0155, .432)]; a = revolve(lip, 60, radius=tissue, uv=(0, 0, 3, .5)); p.add("tissue", *a); p.add("tissue", a[0] - a[1] * .0004, -a[1], a[2], a[3][:, ::-1])
    fuse(p, [(0, .378, 0), (.001, .415, .002), (.006, .438, .006), (.022, .452, .010), (.036, .444, .006), (.047, .452, -.002)]); return p


def rocket_body(p, k, r, lo, hi, z):
    label(p, k, r, lo, hi, at=(0, 0, z)); p.add("clay", *move(revolve(bevelled([(.0001, lo + .004, 0), (r * .42, lo + .004, 1), (r * .52, lo - .003, 1), (r * .98, lo - .003, 1), (r, lo + .002, 0)], .0015), 32), (0, 0, z)))
def lift_fuse(p, r, lo, z): fuse(p, [(0, lo + .006, z), (.002, lo - .016, z + .003), (.012, lo - .034, z + .012), (.030, lo - .040, z + .022), (.046, lo - .030, z + .018), (.055, lo - .040, z + .006)])


# ---------------------------------------------------------------- 41 chrysanthemum: the rocket as everybody knows it
def bloom():
    p = Part(); r, z, lo, hi = .0305, .036, .36, .600; stick(p, .575); rocket_body(p, 1, r, lo, hi, z)
    cone = bevelled([(.0385, hi - .002, 0), (.0390, hi + .001, 1), (.0300, hi + .040, .3), (.0035, hi + .134, .5), (.0001, hi + .137, 0)], .003); p.add("red", *move(revolve(cone, 48, uv=(0, 0, 3, 1)), (0, 0, z))); p.add("red", *move(revolve([(r, hi - .001), (.0385, hi - .002)], 48), (0, 0, z)))
    for f in range(5): t = np.linspace(0, 1, 30); a = t * 2.1 + f * TAU / 5; q = np.interp(t, [0, 1], [.0392, .006]) + .0006; p.add("gold", *move(sweep(np.stack([q * np.cos(a), hi + .002 + t * .128, q * np.sin(a)], 1), np.interp(t, [0, 1], [.0016, .0008]), 5), (0, 0, z)))
    p.add("gold", *move(revolve([(.0085 * math.sin(a), hi + .1425 - .0085 * math.cos(a)) for a in np.linspace(.02, math.pi - .02, 12)], 20), (0, 0, z)))
    for y in (lo + .004, hi - .004): cord(p, r + .0010, y, .0016, at=(0, 0, z))
    ruffle(p, r, lo + .002, .020, "tissue", 20, True, .024, (0, 0, z)); twine(p, 0, z, r, .010, lo + .055); twine(p, 0, z, r, .010, hi - .055); lift_fuse(p, r, lo, z); return p


# ---------------------------------------------------------------- 42 golden willow: a pasted ball with a fringe of gold thread
def willow():
    p = Part(); z, c, R = .040, .575, .0640; stick(p, .53); rr = .0245; p.add("striped", *move(turn(revolve([(rr, .395), (rr, .520)], 44, uv=(0, .4, 1, .95))), (0, 0, z))); p.add("clay", *move(revolve(bevelled([(.0001, .400, 0), (rr * .45, .400, 1), (rr * .55, .392, 1), (rr * .98, .392, 1), (rr, .397, 0)], .0015), 28), (0, 0, z)))
    a = np.linspace(.36, math.pi - .30, 26); gore = lambda t, i, q: q * (1 - .008 * abs(math.sin(t * 6)) ** .5); p.add("label", *move(turn(revolve([(R * math.sin(q), c - R * math.cos(q)) for q in a], 72, radius=gore, uv=cell(2))), (0, 0, z)))
    for y, q in ((c - R * math.cos(.36), .36), (c + R * math.cos(.30), math.pi - .30)): p.add("foil", *move(revolve([(R * math.sin(q) * s + .0004, y + (.0045 if y > c else -.0045) * (1 - s * s)) for s in ((1, .8, .5, .001) if y > c else (.001, .5, .8, 1))], 36, uv=(0, 0, 2, .3)), (0, 0, z))); cord(p, R * math.sin(q) + .001, y, .0017, at=(0, 0, z))
    p.add("gold", *move(revolve([(.0095 * math.sin(q), c + R + .010 - .0095 * math.cos(q)) for q in np.linspace(.02, math.pi - .02, 12)], 20), (0, 0, z)))
    # The fringe: threads that hang as the stars will.
    rng = np.random.default_rng(4)
    for k in range(44): f = k * TAU / 44 + rng.normal(0, .03); d = V(math.cos(f), 0, math.sin(f)); s = rng.uniform(.75, 1.1); q = [V(0, .524, z) + d * .026, V(0, .528, z) + d * .044 * s, V(0, .500, z) + d * .060 * s, V(0, .455 - .02 * s, z) + d * (.066 * s), V(0, .400 - .03 * s, z) + d * (.064 * s)]; p.add("thread", *sweep(smooth(q, 16, 3), np.linspace(.0011, .0007, 16), 4, uv=(0, 0, 3, 1)))
    cord(p, .0275, .523, .0020, at=(0, 0, z)); twine(p, 0, z, rr, .016, .425); lift_fuse(p, rr, .395, z); return p


# ---------------------------------------------------------------- 43 snowflake: six-sided, white wax, a crystal on its top
def flake():
    p = Part(); z, lo, hi, r = .037, .36, .585, .0345; stick(p, .56); six = lambda t, i, q: q * math.cos(math.pi / 6) / math.cos((t % (TAU / 6)) - math.pi / 6)
    prof = [(r, q) for q in np.linspace(lo, hi, 7)]; pos, n, uv, tri = revolve(prof, 72, radius=six, uv=cell(3)); f = np.floor((np.arctan2(pos[:, 2], pos[:, 0]) % TAU) / (TAU / 6) + 1e-6) + .5; flat = np.stack([np.cos(f * TAU / 6), np.zeros(len(f)), np.sin(f * TAU / 6)], 1); edge = np.abs((np.arctan2(pos[:, 2], pos[:, 0]) % (TAU / 6)) / (TAU / 6) - .5) > .44; n = np.where(edge[:, None], n, flat); p.add("label", *move(turn((pos, n, uv, tri)), (0, 0, z)))
    p.add("clay", *move(revolve([(.0001, lo + .003), (r * .5, lo + .003), (r * .55, lo - .003), (r * .98, lo - .003)], 6 * 6, radius=six), (0, 0, z)))
    # Wax poured over the head, running down in drops.
    drip = lambda t, i, q: six(t, i, q) * (1.045 if i < 6 else 1); cap = [(r, hi - .020), (r, hi - .010), (r, hi), (r * .98, hi + .008), (r * .82, hi + .016), (r * .45, hi + .024), (.0001, hi + .027)]; pw, nw, uw, tw = revolve(cap, 72, radius=drip, uv=(0, 0, 2, .5)); th = np.arctan2(pw[:, 2], pw[:, 0]); row = np.repeat(np.arange(7), 73); pw[:, 1] -= np.where(row == 0, .016 * np.maximum(0, np.sin(th * 5 + 1)) ** 2 + .010 * np.maximum(0, np.sin(th * 3 + .4)) ** 3, 0); nw = weld_normals(pw, normals(pw, tw)); p.add("snowwax", *move(turn((pw, nw, uw, tw)), (0, 0, z)))
    c = V(0, hi + .080, z)
    def arm(a, b, w): p.add("ice", *sweep(np.linspace(a, b, 4), np.array([w, w, w * .9, w * .7]), 6, uv=(0, 0, 1, 1), section=lambda f: (math.cos(f), math.sin(f) * .75)))
    p.add("ice", *sweep(np.array([(0, hi + .022, z), (0, hi + .050, z)]), .0022, 8))
    for k in range(6):
        d = V(math.sin(k * TAU / 6), math.cos(k * TAU / 6), 0); s = V(d[1], -d[0], 0); arm(c, c + d * .050, .0026)
        for at, len_ in ((.020, .013), (.032, .016), (.042, .009)):
            for sg in (-1, 1): e = (d * .5 + s * sg * .866); arm(c + d * at, c + d * at + e * len_, .0017)
    p.add("ice", *move(revolve([(.0001, -.004), (.008, -.002), (.008, .002), (.0001, .004)], 6), c, rot("x", 90))); cord(p, r * .93, lo + .006, .0016, "silver", at=(0, 0, z)); ruffle(p, r * .9, lo + .002, .016, "silverfoil", 18, True, .020, (0, 0, z)); twine(p, 0, z, r * .9, .012, lo + .050); lift_fuse(p, r, lo, z); return p


# ---------------------------------------------------------------- 44 firebird: a carved head, paper wings, a tail of ribbons with eyes
def bird():
    p = Part(); z, lo, hi, r = .036, .37, .560, .0290; stick(p, .54); rocket_body(p, 4, r, lo, hi, z); neck = smooth([(0, hi - .010, z), (0, hi + .022, z + .002), (0, hi + .050, z + .018), (0, hi + .075, z + .020), (0, hi + .090, z + .026)], 22, 6); t = np.linspace(0, 1, 22); p.add("gold", *sweep(neck, np.interp(t, [0, .25, .7, 1], [.0288, .0215, .0125, .0150]), 24, uv=(0, 0, 3, 1)))
    # Feathers cut into the neck.
    for row in range(4):
        for k in range(9 - row): a = (k + .5 * (row % 2)) * TAU / (9 - row); i = 3 + row * 4; c = neck[i]; w = np.interp(i / 21, [0, .25, .7, 1], [.0288, .0215, .0125, .0150]); d = V(math.cos(a), .0, math.sin(a)); p.add("red" if row % 2 else "gold", *sweep(np.array([c + d * w, c + d * (w + .0025) + (0, -.010, 0), c + d * (w + .0010) + (0, -.020, 0)]), np.array([.0030, .0062, .0010]), 8, section=ribbon_section(1, .35), up=tuple(d)))
    h = V(0, hi + .098, z + .032); p.add("gold", *move(revolve([(.0165 * math.sin(a), -.0190 * math.cos(a)) for a in np.linspace(.02, math.pi - .02, 14)], 24), h, rot("x", 62))); p.add("beak", *sweep(np.array([h + (0, -.002, .012), h + (0, -.004, .026), h + (0, -.011, .040)]), np.array([.0075, .0052, .0008]), 12, section=lambda f: (math.cos(f) * .8, math.sin(f))))
    for s in (-1, 1): p.add("jet", *slab((.0052, .0060, .0060), h + (s * .0135, .004, .006), power=2.2, n=8)); p.add("turquoise", *move(revolve([(.0044, 0), (.0062, .0008), (.0060, .0020), (.0040, .0022)], 18), h + (s * .0125, .004, .006), rot("z", -90 * s)))
    for k in range(5): f = (k - 2) / 2; q = smooth([h + (0, .012, -.004), h + (f * .012, .030, -.012), h + (f * .024, .046 - .004 * f * f, -.022)], 14, 4); p.add("gold", *sweep(q, np.linspace(.0016, .0009, 14), 6)); p.add("red" if k % 2 else "turquoise", *slab((.0075, .0095, .0050), q[-1] + (0, .003, 0), power=2.3, n=7))
    # Wings of stiff paper, three rows of feathers each.
    for s in (-1, 1):
        for row, (n, long_, high, fin) in enumerate(((7, .118, .500, "red"), (6, .080, .508, "foil"), (4, .050, .514, "turquoise"))):
            for k in range(n): f = k / (n - 1); a = math.radians(-58 + 96 * f); root = V(s * (r - .004 + .004 * row), high - .012 * (1 - f), z + .004 - .003 * row); d = V(s * math.cos(a), math.sin(a), -.22); d /= np.linalg.norm(d); L = long_ * (.72 + .42 * math.sin(f * 2.4)); q = np.array([root + d * L * u + V(0, 0, -.012 * u * u) for u in np.linspace(0, 1, 9)]); p.add(fin, *sweep(q, np.array([.003, .0065, .0088, .0098, .0100, .0096, .0084, .0060, .0012]), 8, section=ribbon_section(1, .10), up=(0, 0, 1), uv=(0, 0, 2, 1)))
    for k in range(7):
        f = (k - 3) / 3; d = V(f * .8, 0, .55 if k % 2 else .25); q = smooth([V(f * r * .8, lo + .008, z + .010), V(f * .040, lo - .030, z + .018) + d * .010, V(f * .062, lo - .100, z + .010) + d * .012, V(f * .078, lo - .165 + .028 * abs(f), z) + d * .014], 26, 4); p.add("red" if k % 2 else "foil", *sweep(q, np.interp(np.linspace(0, 1, 26), [0, .2, .8, 1], [.003, .0052, .0062, .003]), 8, section=ribbon_section(1, .10), up=(0, 0, 1), uv=(0, 0, 3, 1)))
        e = q[-1] + (0, -.008, .001); p.add("foil", *slab((.026, .032, .0022), e, power=2.2, n=8)); p.add("turquoise", *slab((.016, .020, .0036), e, power=2.2, n=8)); p.add("jet", *slab((.0075, .0095, .0050), e, power=2.2, n=7))
    cord(p, r + .001, hi - .006, .0016, at=(0, 0, z)); cord(p, r + .001, lo + .004, .0016, at=(0, 0, z)); twine(p, 0, z, r, .010, lo + .060); lift_fuse(p, r, lo, z); return p


# ---------------------------------------------------------------- 45 northern lights: three slim tubes and three ribbons
def veil():
    p = Part(); stick(p, .60); z = .030; tubes = ((-.0200, z + .004, .600, "green"), (.0200, z + .004, .640, "violet"), (0, z + .030, .690, "turquoise")); r = .0185
    for x, zz, hi, fin in tubes:
        p.add(fin, *move(revolve([(r, .360), (r, hi)], 36, uv=(0, 0, 1, 2)), (x, 0, zz))); p.add("silver", *move(revolve(bevelled([(r + .0006, hi - .010, 0), (r + .0012, hi - .008, 1), (r + .0012, hi, 1), (.0060, hi + .034, .4), (.0001, hi + .037, 0)], .002), 36), (x, 0, zz))); p.add("clay", *move(revolve([(.0001, .362), (r * .5, .362), (r * .55, .356), (r, .358)], 28), (x, 0, zz))); cord(p, r + .0008, .368, .0013, "silver", at=(x, 0, zz))
    # One printed band round all three.
    th = np.linspace(0, TAU, 97); hull = [];
    for a in th: d = V(math.cos(a - math.pi / 2), math.sin(a - math.pi / 2)); hull.append(max((np.dot(V(x, zz - (z + .012)), d) + r + .0012 for x, zz, _, _ in tubes)))
    def sup(a): return hull[int(round(a / TAU * 96)) % 97]
    band = [];
    for q in np.linspace(.415, .560, 7): band += [(sup(a), q, a) for a in th]
    pos = np.array([(h_ * math.cos(a - math.pi / 2), q, h_ * math.sin(a - math.pi / 2)) for h_, q, a in band]); tri = grid(7, 97); u0, v0, u1, v1 = cell(5); uv = np.array([(u0 + (u1 - u0) * a / TAU, v0 + (v1 - v0) * (q - .415) / .145) for _, q, a in band]); p.add("label", *move((pos, weld_normals(pos, normals(pos, tri)), uv, tri), (0, 0, z + .012)))
    star(p, V(0, .752, z + .030), .030, 8, .38, .007, "silver")
    for k, (x, fin) in enumerate(((-.030, "green"), (.030, "violet"), (.004, "turquoise"))): q = smooth([(x * .9, .420, z + .045), (x * 1.5, .380, z + .058), (x * 1.1 + .012, .310, z + .046), (x * 1.9, .230, z + .058), (x * 1.5 - .006, .165 - .02 * k, z + .046)], 44, 10); p.add(fin + "silk", *sweep(q, .0080, 8, section=ribbon_section(1, .06), up=(0, 0, 1), uv=(0, 0, 6, 1)))
    twine(p, 0, z + .012, .034, .006, .395); fuse(p, [(0, .364, z + .030), (.002, .345, z + .032), (.014, .328, z + .040), (.032, .322, z + .044), (.048, .334, z + .036), (.058, .324, z + .024)]); return p


# ---------------------------------------------------------------- 46 the galaxy: a whirligig on three wire legs (its hub at 0)
def tripod():
    p = Part()
    for k in range(3): a = k * TAU / 3 + .5; d = V(math.cos(a), 0, math.sin(a)); p.add("steel", *sweep(smooth([V(0, .172, 0) + d * .012, V(0, .150, 0) + d * .030, V(0, .060, 0) + d * .078, V(0, .0, 0) + d * .098, V(0, -.030, 0) + d * .104], 26, 4), .0032, 8)); p.add("red", *slab((.016, .016, .016), V(0, .004, 0) + d * .098, power=2.3, n=7))
    p.add("wood", *revolve(bevelled([(.0001, .150, 0), (.015, .150, 1), (.022, .160, .7), (.022, .172, 1), (.0060, .176, .6), (.0050, .200, 1), (.0001, .202, 0)], .003), 28, uv=(0, 0, 1, .5))); th = np.linspace(0, TAU, 49)[:-1]; p.add("steel", *sweep(np.stack([.060 * np.cos(th), np.full(48, .082), .060 * np.sin(th)], 1), .0020, 6, True, up=(0, 1, 0))); return p
def whirligig():
    p = Part(); r = .080; p.add("wood", *revolve(bevelled([(.0001, -.020, 0), (r - .004, -.020, 1), (r, -.014, 1), (r, -.012, 0)], .003), 56, uv=(0, 0, 2, .5))); p.add("striped", *revolve([(r, -.013), (r, .015)], 56, uv=(0, 0, 3, .3)))
    n = 56; u0, v0, u1, v1 = cell(6); f = np.linspace(0, TAU, n, endpoint=False); pos = np.r_[[(0, .0175, 0)], np.stack([(r - .001) * np.cos(f), np.full(n, .0160), (r - .001) * np.sin(f)], 1)]; uv = np.r_[[((u0 + u1) / 2, (v0 + v1) / 2)], np.stack([(u0 + u1) / 2 - np.cos(f) * .5 * (u1 - u0) * .96, (v0 + v1) / 2 - np.sin(f) * .5 * (v1 - v0) * .96], 1)]; tri = np.array([(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]); nn = np.tile([0., 1, 0], (n + 1, 1)); p.add("label", pos, nn, uv, outward(pos, nn, tri))
    for y in (-.012, .0155): cord(p, r + .0012, y, .0016)
    for k in range(4):  # four little drivers along the rim, and between them four paper sails set at a slant
        a = k * TAU / 4; d = V(math.cos(a), 0, math.sin(a)); t = V(-math.sin(a), 0, math.cos(a)); mid = d * (r + .014); p.add("nightblue", *sweep(np.array([mid - t * .036, mid + t * .036]), .0115, 18, uv=(0, 0, .5, 1), cap=False, up=(0, 1, 0))); p.add("gold", *sweep(np.array([mid + t * .030, mid + t * .0365]), .0126, 18, cap=False, up=(0, 1, 0))); p.add("hole", *sweep(np.array([mid + t * .0350, mid + t * .0354]), .0108, 12, up=(0, 1, 0))); p.add("clay", *sweep(np.array([mid - t * .0360, mid - t * .0352]), .0112, 14, up=(0, 1, 0)))
        for s in (-.3, .3): q = np.linspace(0, TAU * 2, 36); c = mid + t * s * .072; p.add("string", *sweep(c + d * (np.cos(q) * .0128)[:, None] + V(0, 1, 0) * (np.sin(q) * .0132)[:, None] + t * ((q / q[-1] - .5) * .005)[:, None], .0011, 5, uv=(0, 0, 10, 1)))
        a += TAU / 8; g, h = np.meshgrid(np.linspace(0, 1, 9), np.linspace(-1, 1, 5)); ang = a + h * .20 * (1 - .25 * g); rad = r + .002 + g * .072; pos = np.stack([np.cos(ang) * rad, .002 + h * .013 * (1 - .2 * g) + .010 * g * g, np.sin(ang) * rad], -1).reshape(-1, 3); tri = grid(5, 9); nn = normals(pos, tri); nn = nn if nn[:, 1].mean() > 0 else -nn; uv = np.stack([g * 1.2, h * .4], -1).reshape(-1, 2); fin = "violet" if k % 2 else "turquoise"; p.add(fin, pos + nn * .0004, nn, uv, outward(pos, nn, tri)); p.add(fin, pos - nn * .0004, -nn, uv, outward(pos, -nn, tri))
    p.add("gold", *revolve([(.0001, .0235), (.0065, .0215), (.0085, .0175), (.0001, .0170)][::-1], 18)); fuse(p, [(.050, .016, .040), (.062, .030, .050), (.084, .034, .062), (.106, .026, .070), (.122, .036, .066), (.134, .028, .058)]); return p


# ---------------------------------------------------------------- 47 the battery: 36 tubes in a box
def battery():
    p = Part(); w, h = .270, .190; m = w / 2; u0, v0, u1, v1 = cell(7)
    for k in range(4):  # four printed sides
        R_ = rot("y", 90 * k); g = np.array([(x, y) for y in np.linspace(0, 1, 5) for x in np.linspace(0, 1, 9)]); pos = np.stack([(g[:, 0] - .5) * w, .006 + g[:, 1] * h, np.full(len(g), m)], 1); uv = np.stack([u1 - (u1 - u0) * g[:, 0], v0 + (v1 - v0) * g[:, 1]], 1); nn = np.tile([0., 0, 1], (len(g), 1)); tri = grid(5, 9); p.add("label", *move((pos, nn, uv, outward(pos, nn, tri)), (0, 0, 0), R_))
        p.add("card", *move(slab((.006, h + .002, .006), (m - .0005, .006 + h / 2, m - .0005), power=5, n=6), (0, 0, 0), R_)); p.add("card", *move(slab((w + .004, .006, .008), (0, .006, m), power=6, n=6), (0, 0, 0), R_))
        # The lid's flap, folded outwards, its inside of bare board, a little warped.
        s, t = np.meshgrid(np.linspace(-1, 1, 11), np.linspace(0, 1, 6)); a = .55 + .22 * t + .05 * s * s * t; flat = np.stack([s * m * (1 - .10 * t), .006 + h + np.sin(a) * t * .085 - .10 * t * t * .3, m + np.cos(a) * t * .085], -1).reshape(-1, 3); tri = grid(6, 11); nn = normals(flat, tri); nn = nn if nn[:, 1].mean() > 0 else -nn; uv = np.stack([s * 1.5, t * .6], -1).reshape(-1, 2)
        p.add("card", *move((flat + nn * .0012, nn, uv, outward(flat, nn, tri)), (0, 0, 0), R_)); p.add("nightblue", *move((flat - nn * .0012, -nn, uv, outward(flat, -nn, tri)), (0, 0, 0), R_))
    p.add("clay", *slab((w - .008, .004, w - .008), (0, .006 + h - .040, 0), power=10, n=6)); tints = ("red", "gold", "green", "turquoise", "violet", "striped")
    for i in range(6):
        for j in range(6): x, zz = (i - 2.5) * .042, (j - 2.5) * .042; r = .0188; fin = tints[(i + j) % 6]; top = .006 + h - .006 + .0015 * math.sin(i * 3.1 + j * 5.7); a = revolve([(r, .150), (r, top), (r - .0014, top + .0008), (r - .0028, top), (r - .0028, .152)], 22, uv=(0, 0, 1, .3)); p.add(fin, *move(a, (x, 0, zz))); p.add("hole", *move(revolve([(r - .0026, top - .024), (.0001, top - .024)], 14), (x, 0, zz)))
    for s in (0, 1):  # string round the box, a bow in front
        q = [(-m - .002, .004), (-m - .002, .100), (-m - .002, h + .004)]; R_ = rot("y", 90 * s)
        for sg in (-1, 1): p.add("string", *move(sweep(np.array([(0, .003, sg * (m + .0022)), (0, .100, sg * (m + .0030)), (0, h + .004, sg * (m + .0022))]), .0021, 7, uv=(0, 0, 12, 1)), (0, 0, 0), R_))
    c = V(0, .150, m + .006)
    for s in (-1, 1): a = np.linspace(.2, TAU * .95, 26); p.add("string", *sweep(np.stack([c[0] + s * .016 * (1 - np.cos(a)), c[1] + .012 * np.sin(a) + .004, c[2] + .005 * np.sin(a / 2)], 1), .0020, 7, uv=(0, 0, 8, 1))); p.add("string", *sweep(smooth([c, c + (s * .012, -.018, .005), c + (s * .020, -.045, .003)], 16, 3), .0019, 7, uv=(0, 0, 5, 1)))
    p.add("string", *slab((.010, .010, .009), c, power=2.4, n=7)); fuse(p, [(.115, .175, .120), (.120, .205, .135), (.128, .212, .155), (.146, .190, .176), (.152, .150, .188), (.170, .130, .190), (.188, .142, .182)]); return p


# ---------------------------------------------------------------- 48 the salvo: eight mortars in a crate
def crate():
    p = Part(); w, d, h = .360, .205, .200
    for z in (-1, 1):
        for k, y in enumerate((.030, .100, .170)): board = slab((w, .058, .012), (0, y, z * d / 2), power=9, uv=(0, .13 * k, 4, .13 * k + .3)); p.add("wood", *board)
        n = 18; g = np.array([(x, y) for y in (0, 1) for x in np.linspace(0, 1, n)]); pos = np.stack([(g[:, 0] - .5) * (w - .030), .0735 + g[:, 1] * .053, np.full(len(g), z * (d / 2 + .0066))], 1); u0, v0, u1, v1 = cell(8); u = g[:, 0] if z < 0 else 1 - g[:, 0]; uv = np.stack([u0 + (u1 - u0) * u, v0 + (v1 - v0) * g[:, 1]], 1); nn = np.tile([0., 0, z], (len(g), 1)); p.add("label", pos, nn, uv, outward(pos, nn, grid(2, n)))
    for x in (-1, 1):
        for k, y in enumerate((.030, .100, .170)): p.add("wood", *slab((.012, .058, d - .012), (x * (w / 2 - .004), y, 0), power=9, uv=(0, .4 + .1 * k, 2.4, .7 + .1 * k)))
        for z in (-1, 1):
            p.add("wood", *slab((.022, h + .004, .022), (x * (w / 2 - .014), h / 2 + .002, z * (d / 2 - .014)), power=8, uv=(0, 0, .3, 3))); p.add("iron", *slab((.034, .018, .003), (x * (w / 2 - .016), .176, z * (d / 2 + .0075)), power=8, n=6)); p.add("iron", *slab((.034, .018, .003), (x * (w / 2 - .016), .026, z * (d / 2 + .0075)), power=8, n=6))
            for y in (.176, .026): p.add("steel", *slab((.007, .007, .005), (x * (w / 2 - .016), y, z * (d / 2 + .0100)), power=2.3, n=6))
        a = np.linspace(0, 1, 26); p.add("string", *sweep(np.stack([x * (w / 2 + .004 + .036 * np.sin(np.pi * a)), .150 - .030 * np.sin(np.pi * a), (a - .5) * .090], 1), .0046, 9, uv=(0, 0, 8, 1)))
    p.add("wood", *slab((w - .01, .010, d - .01), (0, .008, 0), power=9))
    for i in range(4):
        for j in range(2):
            x, z = (i - 1.5) * .078, (j - .5) * .078; R = .0345; top = .300 + .004 * math.sin(i * 2.1 + j * 3); a = move(revolve([(R, .012), (R, top - .018)], 32, uv=(0, 0, 1, 2)), (x, 0, z)); p.add("card", *a); p.add(("red", "gold", "turquoise", "violet", "green", "tissue", "nightblue", "striped")[i * 2 + j], *move(revolve([(R + .0008, top - .034), (R + .0010, top - .001), (R - .003, top), (R - .0045, top - .004), (R - .0045, .20)], 32, uv=(0, 0, 1, .3)), (x, 0, z))); p.add("hole", *move(revolve([(R - .004, top - .050), (.0001, top - .050)], 18), (x, 0, z)))
    # One fuse that touches all eight, tied where it passes.
    p.add("string", *sweep(smooth([(-.150, .296, 0), (-.08, .304, .004), (0, .298, -.004), (.08, .304, .004), (.150, .298, 0)], 40, 4), .0030, 7, uv=(0, 0, 14, 1))); fuse(p, [(.140, .300, .002), (.172, .312, .006), (.200, .304, .020), (.214, .268, .034), (.224, .232, .040), (.242, .226, .034), (.256, .238, .026)]); return p


def foot():
    """Two crossed slats and a socket: where the ground is no snow a rocket stands in this."""
    p = Part()
    for k in range(2): p.add("wood", *move(slab((.20, .014, .026), (0, .010 + .008 * k, 0), power=8, uv=(0, 0, 3, .4)), (0, 0, 0), rot("y", 45 + 90 * k)))
    p.add("wood", *revolve(bevelled([(.0060, .016, 0), (.0150, .016, .4), (.0150, .058, 1), (.0105, .062, 1), (.0060, .058, .5), (.0060, .020, 0)], .003), 20, uv=(0, 0, 1, .5))); return p


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]; out = {}
    for name, make in (("Candle", candle), ("Bloom", bloom), ("Willow", willow), ("Flake", flake), ("Bird", bird), ("Veil", veil), ("Tripod", tripod), ("Whirligig", whirligig), ("Battery", battery), ("Crate", crate), ("Foot", foot)):
        mesh = make().done(); out[name] = mesh if "plain" in args else occlude(mesh, .05 if name in ("Battery", "Crate") else .025, 40)
    Path(args[0]).parent.mkdir(parents=True, exist_ok=True); write(args[0], out)
