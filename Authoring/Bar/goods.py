"""What stands in the bar: bottles, the sign, machines, the bartender's tools. Each tool is a thing of its own with its foot at nothing (C's hands take them)."""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import plan as B, sheet
from shapes import Soup, rot, arc, arch, grow, smooth
from room import WALNUT, DARK, BRASS, WINE, GREEN, STONE, STEEL, SNOW, CREAM, WARM, IRON, COPPER, star, stem, _Plane
N = B.N; UV = sheet.make_places()
CORK, BLACK, GOLD = (.42, .24, .11), (.02, .02, .022), (.90, .62, .22)

# ---- bottles: outline (radius, height), where the label lies (from, to), cap, sides
FORMS = dict(
    round=([(.030, 0), (.0375, .004), (.038, .012), (.038, .165), (.036, .185), (.028, .205), (.0165, .222), (.0135, .235), (.0130, .272), (.0150, .274), (.0150, .284), (.0125, .286)], (.040, .125), "cork", 22),
    stout=([(.038, 0), (.0465, .004), (.047, .014), (.047, .128), (.045, .146), (.034, .162), (.019, .172), (.0155, .182), (.0150, .206), (.0185, .208), (.0185, .220), (.0145, .222)], (.026, .116), "ball", 22),
    tall=([(.022, 0), (.0285, .004), (.029, .012), (.0265, .12), (.0215, .20), (.0155, .255), (.0125, .30), (.0118, .322), (.0138, .324), (.0138, .334), (.0115, .336)], (.030, .100), "cap", 20),
    fizz=([(.034, 0), (.0435, .005), (.044, .016), (.044, .135), (.0405, .170), (.031, .205), (.0205, .240), (.0155, .268), (.0145, .290), (.0165, .292), (.0165, .304), (.0145, .306)], (.036, .122), "foil", 22),
    ball=([(.024, 0), (.032, .003), (.046, .022), (.0575, .052), (.060, .080), (.0555, .108), (.043, .134), (.026, .152), (.0165, .166), (.0145, .184), (.0145, .206), (.0170, .208), (.0170, .217), (.0140, .219)], None, "cork", 24),
    facet=([(.036, 0), (.041, .005), (.041, .150), (.036, .172), (.020, .196), (.0145, .206), (.0140, .240), (.0165, .242), (.0165, .252), (.0135, .254)], (.045, .130), "glass", 8),
    wine=([(.031, 0), (.0365, .004), (.037, .014), (.037, .182), (.034, .205), (.0235, .228), (.0150, .246), (.0132, .262), (.0130, .300), (.0148, .302), (.0148, .312), (.0125, .314)], (.055, .145), "wax", 22),
    small=([(.018, 0), (.0235, .003), (.024, .010), (.024, .078), (.022, .090), (.012, .102), (.0085, .110), (.0085, .132), (.0100, .133), (.0100, .141), (.0080, .142)], (.012, .086), "cap", 18),
    flask=([(.030, 0), (.037, .004), (.0375, .012), (.0425, .050), (.0445, .095), (.0405, .135), (.030, .165), (.0185, .186), (.0145, .200), (.0142, .232), (.0165, .234), (.0165, .244), (.0140, .246)], (.050, .125), "ball", 24),
    decanter=([(.050, 0), (.062, .004), (.066, .016), (.060, .050), (.042, .100), (.024, .140), (.0165, .165), (.0165, .190), (.0240, .200), (.0235, .206), (.0180, .206)], None, "stopper", 10))
# form, label, colour of what is in it (what is left of white light after 7 cm of it), colour of the glass, how full
KINDS = [("round", 0, (.86, .95, .94), (.80, .93, .92), .86), ("round", 1, (.90, .95, .99), (.86, .94, .99), .92), ("stout", 2, (.86, .36, .05), (.95, .93, .88), .80), ("stout", 3, (.46, .12, .018), (.90, .84, .74), .88), ("tall", 4, (.62, .018, .040), (.95, .90, .90), .78), ("facet", 5, (.30, .88, .20), (.86, .97, .88), .70), ("tall", 6, (.22, .42, .95), (.82, .90, 1.), .84), ("flask", 7, (.82, .28, .035), (.96, .92, .84), .74),
    ("small", 8, (.90, .30, .02), (.95, .85, .7), .80), ("ball", 9, (.42, .13, .80), (.93, .90, 1.), .72), ("facet", 10, (.08, .82, .46), (.86, .98, .94), .82), ("wine", 11, (.52, .025, .020), (.90, .80, .76), .86), ("fizz", 12, (.10, .30, .06), (.12, .34, .08), .90), ("wine", 13, (.20, .008, .018), (.55, .62, .40), .84), ("round", 14, (.70, .92, .98), (.80, .95, 1.), .88), ("small", 15, (.86, .02, .08), (.98, .90, .92), .85), ("decanter", None, (.86, .34, .04), (.93, .95, .96), .55), ("ball", None, (.90, .50, .03), (.97, .95, .88), .66)]
def tall(k): return FORMS[KINDS[k][0]][0][-1][1]
def wide(k): return max(r for r, _ in FORMS[KINDS[k][0]][0])
def bottle(k, g, m):
    """Bottle k: glass and drink into `g` (one surface that knows what is behind it), label and cap into `m`."""
    form, lab, drink, glass, full = KINDS[k]; line, zone, cap, n = FORMS[form]; L = np.array(line); body = next(i for i in range(len(L)) if L[i, 0] < .02 and i > 3); level = L[body, 1] * full; r = np.interp(level, L[:, 1], L[:, 0]); lo = [tuple(p) for p in L if p[1] < level - 1e-4] + [(r, level)]; hi = [(r, level)] + [tuple(p) for p in L if p[1] > level + 1e-4]; mixd = tuple(a * b for a, b in zip(drink, glass)) if form != "fizz" else drink; crease = 18 if n <= 10 else 50
    for part, tint in ((lo, mixd), (hi, glass)):
        q = np.array(part); g.lathe(part, n, kind="glass", tint=tint, crease=crease); P = g.P[-1]; W = g.W[-1]; W[..., 0] = np.maximum(np.hypot(P[..., 0], P[..., 2]), .003); W[..., 1] = P[..., 1] - level + (-1e-4 if part is lo else 1e-4)
    g.lathe([(L[0, 0], 0), (1e-4, .004)][::-1], n, kind="glass", tint=mixd); g.W[-1][..., 0] = L[0, 0]; g.W[-1][..., 1] = -level
    if lab is not None and zone:
        u0, v0, u1, v1 = UV["label%d" % lab]; y0, y1 = zone; r = np.interp((y0 + y1) / 2, L[:, 1], L[:, 0]); half = math.degrees((y1 - y0) * 252 / 320 / r / 2); half = min(half, 62)
        if n <= 10: half = 22.5; w = 2 * r * math.sin(math.radians(22.5)) * .93; h = w * 320 / 252; c = (y0 + y1) / 2; z = -r * math.cos(math.radians(22.5)) - .0006; m.flat((-w / 2, c - h / 2, z), (w, 0, 0), (0, h, 0), uv=(u0, v0, u1, v1), kind="print", tint=(1, 1, 1), extra=(.1, 0)); 
        else: ys = np.linspace(y0, y1, 5); m.lathe([(np.interp(y, L[:, 1], L[:, 0]) + .0006, y) for y in ys], 10, a0=180 - half, a1=180 + half, uv=(u1, v0, u0, v1), kind="print", tint=(1, 1, 1), extra=(.1, .8 if lab in (5, 6, 11, 12) else 0))
    r, h = L[-1]
    if cap == "cork": m.lathe([(r - .001, h - .002), (r - .001, h + .012), (r - .003, h + .014), (0, h + .014)], 12, kind="velvet", tint=CORK)
    elif cap == "ball": m.lathe([(r - .002, h), (r + .004, h + .002), (r + .005, h + .012), (r + .001, h + .020), (0, h + .022)], 14, kind="brass", tint=BRASS)
    elif cap == "cap": m.lathe([(r + .0015, h - .012), (r + .0015, h + .003), (r, h + .005), (0, h + .005)], 14, kind="leather", tint=BLACK)
    elif cap == "wax": m.lathe([(r + .0035, h - .040), (r + .0025, h - .010), (r + .003, h + .002), (0, h + .004)], 14, kind="leather", tint=(.30, .01, .02))
    elif cap == "foil": m.lathe([(np.interp(y, L[:, 1], L[:, 0]) + .0008, y) for y in np.linspace(.205, .304, 8)] + [(.015, .312), (.016, .322), (.010, .330), (0, .332)], 18, kind="brass", tint=GOLD)
    elif cap in ("stopper", "glass"): a = np.radians(np.linspace(-70, 90, 7)); R = .020 if cap == "stopper" else .014; g.lathe([(r * .7, h - .006)] + [(max(1e-4, R * math.cos(t)), h + R * .95 + R * math.sin(t)) for t in a], 8, kind="glass", tint=(.90, .95, .97), crease=15); P = g.P[-1]; g.W[-1][..., 0] = np.maximum(np.hypot(P[..., 0], P[..., 2]), .003); g.W[-1][..., 1] = .2
_b = {}
def stand(k, x, y, z, turn, g, m, scale=1.):
    if k not in _b: a, b = Soup(), Soup(); bottle(k, a, b); _b[k] = (a, b)
    g.add(_b[k][0], (x, y, z), rot(turn), scale); m.add(_b[k][1], (x, y, z), rot(turn), scale)
PLACED = []                                                                       # every bottle on the wall: [kind, x, y, z, turn] (the grille, C's bottles to take)
def shelves(g, m):
    rng = np.random.default_rng(1925); b = B.BACK; rows = [[[1, 1, 0, 0, 14, 14, 6, 6, 1], [3, 2, 2, 7, 7, 2, 3, 3], [12, 12, 12, 11, 11, 13, 13, 11, 12]], [[5, 5, 10, 10, 9, 0, 6, 5, 10], [4, 4, 11, 4, 9, 8, 8, 15, 15, 7], [2, 3, 7, 16, 2, 3, 13, 13]]]
    for (a, c), three in zip(b["bays"], rows):
        for y, row in zip(b["shelves"][:3], three):
            free = (c - a) - .10 - sum(2 * wide(k) for k in row); gap = free / (len(row) - 1); x = a + .05
            for k in row: r = wide(k); PLACED.append([k, x + r, y, N - .175 + .03 * (rng.random() - .5), 16 * (rng.random() - .5)]); x += 2 * r + gap
        for q, k in enumerate((16, 9, 16, 17, 16)): PLACED.append([k, a + .20 + (c - a - .40) * q / 4, b["shelves"][3], N - .17, 30 * (rng.random() - .5)])
    for q, k in enumerate((12, 9, 7, 5, 16, 17, 2, 10, 4, 12)): PLACED.append([k, b["mirror"]["x"] - .84 + 1.68 * q / 9, b["high"] + .061, N - .16 + (.03 if q % 2 else -.02), 20 * (rng.random() - .5)])
    for k, x, y, z, t in PLACED: stand(k, x, y, z, t, g, m)
    for q, k in enumerate((1, 0, 3, 2, 6, 15, 4)): stand(k, 14.02 + .085 * q - .60, B.WORK, B.LINE["z"] + B.HALF + .045, 0, g, m, .98)

# ---- the sign: one line of glass tube that writes a name by hand. In the game it bears the server's name and is bent there (script.py, Mod/BarScript.cs); «Полярная звезда» of here only lights the
# wall and the beam for the bake (pack.py leaves its shapes out), and still.py puts another in its place.
def script(text, name="marck", size=300):
    """The middle line of handwritten letters: pieces of (x, y), one metre high letters more or less."""
    f = sheet.font(name, size); w = int(f.getlength(text)) + 80; im = Image.new("L", (w, int(size * 1.7))); ImageDraw.Draw(im).text((40, 40), text, font=f, fill=255); a = (np.asarray(im) > 110).astype(np.uint8); a = np.pad(a, 1)
    while True:                                                                    # thinned until a line of single points is left (Zhang and Suen)
        gone = 0
        for step in (0, 1):
            p = [np.roll(np.roll(a, -dy, 0), -dx, 1) for dy, dx in ((-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1))]; n = sum(p); t = sum((p[k] == 0) & (p[(k + 1) % 8] == 1) for k in range(8)); c1 = p[0] * p[2] * p[4] if step == 0 else p[0] * p[2] * p[6]; c2 = p[2] * p[4] * p[6] if step == 0 else p[0] * p[4] * p[6]; kill = (a == 1) & (n >= 2) & (n <= 6) & (t == 1) & (c1 == 0) & (c2 == 0); gone += int(kill.sum()); a = a * (1 - kill)
        if not gone: break
    pts = {(int(x), int(y)) for y, x in zip(*np.nonzero(a))}; near = lambda q: [(q[0] + i, q[1] + j) for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)) if (q[0] + i, q[1] + j) in pts]; left = set(pts); out = []
    while left:
        ends = [q for q in left if len([n_ for n_ in near(q) if n_ in left]) <= 1]; q = min(ends or left, key=lambda v: (v[0], v[1])); line = [q]; left.discard(q); way = None
        while True:
            c = [n_ for n_ in near(line[-1]) if n_ in left]
            if not c: break
            if len(line) > 4: d = np.subtract(line[-1], line[-5]); c.sort(key=lambda n_: -float(np.dot(np.subtract(n_, line[-1]) / np.linalg.norm(np.subtract(n_, line[-1])), d)))
            line.append(c[0]); left.discard(c[0])
        # joined to what it grew out of
        for end in (0, -1):
            c = [n_ for n_ in near(line[end]) if n_ not in line]
            if c: line.insert(0, c[0]) if end == 0 else line.append(c[0])
        if len(line) > size * .05: out.append(np.array(line, float))
    k = []
    for l in out:
        for _ in range(3): s = l.copy(); s[1:-1] = (l[:-2] + 2 * l[1:-1] + l[2:]) / 4; l = s
        n = max(3, int(len(l) / (size * .022))); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(l, axis=0), axis=1))]; t = np.linspace(0, d[-1], n); k.append(np.stack([np.interp(t, d, l[:, 0]), -np.interp(t, d, l[:, 1])], -1) / size)
    lo = np.min([l.min(0) for l in k], 0); hi = np.max([l.max(0) for l in k], 0); return [l - (lo + hi) / 2 for l in k], hi - lo
def sign(m, back):
    x, y = B.BACK["sign"]; lines, size = script("Полярная звезда"); s = 2.55 / size[0]; z = N - .335
    for l in lines: p = np.c_[x + l[:, 0] * s, y + l[:, 1] * s - .01, np.full(len(l), z)]; m.tube(p, .0072, 8, kind="neon", tint=(1., .70, .34), extra=(1.9, 0)); m.tube(p + [0, 0, .012], .0035, 5, kind="iron", tint=IRON, caps=False)
    for sx in (-1, 1): star(m, (x + sx * 1.62, y, z + .012), rot(180), .135, .020); a = sheet_star(.150); m.tube(np.c_[x + sx * 1.62 + a[:, 0], y + a[:, 1], np.full(len(a), z - .004)], .0058, 7, closed=True, kind="neon", tint=(.40, .80, 1.), extra=(1.7, 0))
    # small bulbs along the cornice, as over a theatre's door
    x0, x1 = B.BACK["x"]
    for k in range(37): bulb(back, (x0 + .06 + (x1 - x0 - .12) * k / 36, 3.462, N - .408), .0155)
def sheet_star(r): return np.array([((r if k % 4 == 0 else r * .55 if k % 2 == 0 else r * .26) * math.cos(k * math.pi / 8), (r if k % 4 == 0 else r * .55 if k % 2 == 0 else r * .26) * math.sin(k * math.pi / 8)) for k in range(16)])
def bulb(m, at, r, tint=(1., .60, .26), power=1.5): m.lathe([(0, -r * 1.1), (r * .7, -r * .75), (r, 0), (r * .7, r * .8), (r * .45, r * 1.25)], 8, at=at, kind="bulb", tint=tint, extra=(power, 0), crease=80); m.lathe([(r * .5, r * 1.1), (r * .55, r * 2.1), (0, r * 2.2)], 8, at=at, kind="brass", tint=BRASS)

# ---- machines
def espresso(m, x, y, z, turn):
    """A standing boiler of brass as they were built in the twenties, with a star where others had an eagle."""
    q = Soup(); q.box((0, .025, 0), (.30, .05, .24), .010, kind="iron", tint=IRON); q.box((0, .056, .02), (.28, .012, .22), .004, kind="brass", tint=BRASS)
    for k in range(9): q.box((0, .066, .045 + .010 * k), (.22, .004, .004), .001, kind="steel", tint=STEEL)
    q.lathe([(.075, .06), (.085, .07), (.078, .10), (.092, .13), (.098, .15), (.098, .42), (.104, .425), (.104, .445), (.098, .45), (.098, .52), (.106, .525), (.106, .545), (.094, .55), (.080, .585), (.050, .615), (.022, .628), (.014, .64), (.014, .660), (.020, .664), (.012, .672), (0, .673)], 36, at=(0, 0, -.02), kind="brass", tint=BRASS); q.lathe([(.099, .19), (.1005, .195), (.1005, .375), (.099, .38)], 36, at=(0, 0, -.02), kind="copper", tint=COPPER); star(q, (0, .735, -.02), None, .060, .012); star(q, (0, .735, -.02), rot(180), .060, .012)
    star(q, (0, .285, .082), None, .040, .008)
    for sx in (-1, 1):
        a = rot(sx * 52); q.tube([a @ np.array(p) + [0, 0, -.02] for p in ((0, .17, .09), (0, .17, .135), (0, .165, .15))], .013, 10, kind="steel", tint=STEEL); c = a @ np.array((0, 0, .150)) + [0, 0, -.02]; q.lathe([(.020, .118), (.030, .122), (.030, .150), (.022, .156), (.018, .170), (.010, .176)], 20, at=c, kind="steel", tint=STEEL); d = a @ np.array((0, .136, .30)) + [0, 0, -.02]; q.tube([c + [0, .136, 0], d * .5 + (c + [0, .136, 0]) * .5, d], .010, 10, radii=[.007, .009, .013], kind="walnut", tint=DARK); q.tube([c + [0, .118, 0], c + [0, .100, .004]], .005, 8, kind="steel", tint=STEEL)
        q.tube(smooth([a @ np.array(p) + [0, 0, -.02] for p in ((0, .50, .095), (0, .50, .15), (0, .42, .175), (0, .30, .178))], 5), .006, 8, kind="brass", tint=BRASS); w = a @ np.array((0, .50, .165)) + [0, 0, -.02]; q.lathe([(0, 0), (.022, .001), (.026, .006), (.022, .011), (0, .012)], 14, at=w, turn=a @ rot(0, 90), kind="walnut", tint=DARK)
    q.lathe([(0, 0), (.030, 0), (.031, .010), (.027, .013), (.027, .011), (0, .011)], 20, at=(0, .475, .080), turn=rot(0, 90), kind="brass", tint=BRASS); q.lathe([(0, .0125), (.026, .0125)][::-1], 20, at=(0, .475, .080), turn=rot(0, 90), kind="china", tint=CREAM); q.box((.006, .483, .0935), (.003, .020, .001), 0, turn=rot(0, 0, 35), kind="iron", tint=BLACK); m.add(q, (x, y, z), rot(turn))
def cup(m, x, y, z, turn=0, scale=1.):
    q = Soup(); q.lathe([(0, .002), (.030, .002), (.040, .008), (.042, .011), (.028, .009), (.018, .008), (.016, .012), (.024, .020), (.032, .038), (.034, .052), (.0325, .0525), (.030, .038), (.022, .022), (0, .018)], 22, kind="china", tint=(.80, .78, .72)); q.lathe([(.0343, .044), (.0347, .046), (.0343, .048)], 22, kind="brass", tint=BRASS); q.tube(smooth([(.032, .046, 0), (.046, .044, 0), (.048, .030, 0), (.028, .024, 0)], 4), .0028, 6, kind="china", tint=(.80, .78, .72)); m.add(q, (x, y, z), rot(turn), scale)
def till(m, x, y, z, turn):
    q = Soup(); q.box((0, .035, 0), (.34, .07, .235), .006, kind="walnut", tint=WALNUT); q.box((0, .035, .119), (.30, .042, .006), .002, kind="walnut", tint=DARK); q.lathe([(0, 0), (.010, .002), (.008, .012), (0, .016)], 12, at=(0, .035, .122), turn=rot(0, 90), kind="brass", tint=BRASS); side = np.array([(-.105, .07), (.105, .07), (.105, .105), (.045, .175), (.010, .27), (-.02, .285), (-.105, .285)]); q.slab(np.c_[-side[:, 0], side[:, 1]], .30, at=(.15, 0, 0), turn=rot(90), kind="brass", tint=BRASS, edge=0)
    for r in range(4):
        for k in range(6): t = .18 + .22 * r; c = np.array([-.10 + .04 * k, .105 + .070 * t / 1. + .012, .105 - .060 * t + .010]); q.tube([c - [0, .02, .012], c], .0025, 6, kind="steel", tint=STEEL); q.lathe([(0, 0), (.0105, 0), (.0115, .003), (.0105, .006), (0, .006)], 12, at=c, turn=rot(0, 50), kind="china", tint=CREAM if (k + r) % 5 else (.5, .03, .04))
    q.box((0, .305, -.055), (.24, .052, .07), .008, kind="brass", tint=BRASS); q.box((0, .306, -.018), (.20, .034, .004), .001, kind="glass", tint=(.8, .9, .9), extra=(0, -10)); q.box((-.03, .306, -.022), (.044, .026, .002), 0, kind="china", tint=CREAM); q.box((.03, .306, -.022), (.044, .026, .002), 0, kind="china", tint=CREAM); star(q, (0, .352, -.055), None, .030, .006); q.lathe([(.014, .328), (.006, .334), (.005, .340)], 10, at=(0, 0, -.055), kind="brass", tint=BRASS); q.tube([(.152, .16, 0), (.185, .16, 0), (.187, .10, .03)], .005, 8, kind="steel", tint=STEEL); q.lathe([(0, 0), (.010, .004), (.010, .030), (0, .034)], 10, at=(.187, .095, .032), turn=rot(90, 90), kind="walnut", tint=DARK); m.add(q, (x, y, z), rot(turn))
def siphon(m, g, x, y, z, turn, tint=(.45, .82, .95)):
    q, w = Soup(), Soup(); line = [(.040, 0), (.046, .004), (.047, .012), (.047, .170), (.040, .195), (.020, .212), (.017, .222)]; w.lathe(line, 22, kind="glass", tint=tint); w.W[-1][..., 0] = np.maximum(np.hypot(w.P[-1][..., 0], w.P[-1][..., 2]), .003); w.W[-1][..., 1] = w.P[-1][..., 1] - .15; a = np.linspace(0, 2 * np.pi, 19)[:-1]
    for y0 in (.03, .06, .09, .12, .15): q.tube(np.c_[.0478 * np.sin(a), np.full(18, y0), .0478 * np.cos(a)], .0012, 4, closed=True, kind="steel", tint=STEEL)
    q.lathe([(.020, .214), (.024, .220), (.022, .240), (.014, .250), (.013, .275), (.018, .280), (.016, .292), (0, .296)], 18, kind="steel", tint=STEEL); q.tube(smooth([(0, .262, .01), (0, .268, .045), (0, .255, .062), (0, .232, .066)], 4), .0055, 8, kind="steel", tint=STEEL); q.tube(smooth([(0, .290, 0), (0, .300, -.02), (0, .290, -.05), (0, .262, -.062)], 4), .005, 8, kind="steel", tint=STEEL); m.add(q, (x, y, z), rot(turn)); g.add(w, (x, y, z), rot(turn))
def radio(m, x, y, z, turn):
    q = Soup(); a = arch(.135, 0, .19, .135, 18); q.slab(a, .19, at=(0, .012, .095), kind="walnut", tint=WALNUT, extra=(4, 0)); q.box((0, .008, 0), (.31, .016, .21), .004, kind="walnut", tint=DARK); f = arch(.092, .125, .19, .092, 14); q.slab(f, .002, at=(0, .012, .0965), kind="velvet", tint=(.40, .24, .09)); i, u = grow(f, 0), grow(f, .008); q.slab(u, .004, holes=[i], at=(0, .012, .099), kind="brass", tint=BRASS)
    for t in (60, 90, 120): t = math.radians(t); q.tube([(0, .205, .099), (.09 * math.cos(t), .205 + .09 * math.sin(t), .099)], .004, 6, kind="walnut", tint=DARK)
    q.tube([(-.09, .205, .099), (.09, .205, .099)], .004, 6, kind="walnut", tint=DARK); u0, v0, u1, v1 = UV["tuner"]; q.flat((-.062, .070, .0965), (.124, 0, 0), (0, .046, 0), uv=(u0, v0, u1, v1), kind="print", tint=(1, 1, 1), extra=(.5, 0)); m.add(q, (x, y, z), rot(turn)); w = Soup(); w.flat((-.062, .070, .0968), (.124, 0, 0), (0, .046, 0), kind="lamp", tint=(1., .62, .22), extra=(.0, 0))
    q = Soup()
    for sx in (-.095, 0, .095): q.lathe([(0, 0), (.013, 0), (.012, .010), (.010, .014), (0, .015)], 14, at=(sx, .046, .0965), turn=rot(0, 90), kind="walnut", tint=DARK); q.lathe([(0, .0152), (.004, .0152)][::-1], 8, at=(sx, .046, .0965), turn=rot(0, 90), kind="brass", tint=BRASS)
    m.add(q, (x, y, z), rot(turn))
def gramophone(m, x, y, z, turn):
    q = Soup(); q.box((0, -.02, 0), (.62, .04, .62), .010, kind="walnut", tint=WALNUT); q.box((0, -.40, 0), (.56, .72, .56), .006, kind="walnut", tint=WALNUT, extra=(3, 0), grain=1)
    for sx in (-1, 1): w = _Plane((0, -.76, .28), (1, 0, 0), (0, 0, 1)); from room import panel; panel(q, w, sx * .14 - .13, sx * .14 + .13, .04, .68, out=.012, seed=sx, frame=.04); q.lathe([(0, 0), (.007, .002), (.010, .016), (0, .020)], 10, at=(sx * .03, -.40, .292), turn=rot(0, 90), kind="brass", tint=BRASS)
    q.box((0, .055, 0), (.36, .11, .36), .012, kind="walnut", tint=WALNUT, extra=(7, 0)); q.box((0, .004, 0), (.40, .012, .40), .004, kind="brass", tint=BRASS); q.lathe([(0, .112), (.004, .112), (.150, .114), (.152, .117), (.150, .120), (.052, .121), (.050, .1205), (0, .1205)], 40, kind="leather", tint=(.012, .012, .014)); q.lathe([(0, .1212), (.050, .1212)][::-1], 28, kind="velvet", tint=(.36, .02, .04)); q.lathe([(.004, .12), (.004, .130), (0, .132)], 8, kind="steel", tint=STEEL)
    # the horn: eight petals of brass
    a = np.linspace(0, 2 * np.pi, 65); t = np.linspace(0, 1, 18); c = smooth([(-.15, .12, -.15), (-.16, .26, -.17), (-.10, .40, -.12), (.02, .50, .02), (.15, .57, .17)], 5); c = np.stack([np.interp(t, np.linspace(0, 1, len(c)), c[:, k]) for k in range(3)], -1); d = np.gradient(c, axis=0); d /= np.linalg.norm(d, axis=1)[:, None]; X = np.cross(d, [0, 1, 0]); X /= np.linalg.norm(X, axis=1)[:, None] + 1e-9; Y = np.cross(X, d); R = .012 + .030 * t + .235 * t ** 4.2; lobes = 1 + .10 * t[:, None] ** 3 * np.abs(np.sin(a * 4))[None]; G = c[:, None] + (R[:, None] * lobes)[..., None] * (np.cos(a)[None, :, None] * X[:, None] + np.sin(a)[None, :, None] * Y[:, None]); uv = np.zeros(G.shape[:2] + (2,)); q.grid(G, uv, kind="brass", tint=BRASS, crease=60); q.grid(G[:, ::-1] - d[:, None] * .0015, uv, kind="brass", tint=(.80, .40, .16), crease=60); q.tube([(-.15, .125, -.15), (-.06, .150, -.06), (-.03, .135, -.02)], .007, 8, kind="brass", tint=BRASS); q.lathe([(0, 0), (.020, 0), (.022, .006), (.020, .012), (0, .012)], 14, at=(-.03, .135, -.022), turn=rot(30, 90), kind="brass", tint=BRASS); m.add(q, (x, y, z), rot(turn))
def clock(m, x, y, z, turn):
    q = Soup(); q.lathe([(0, 0), (.205, 0), (.212, .012), (.205, .040), (.190, .048), (.180, .042), (.178, .030), (0, .030)], 44, turn=rot(0, 90), kind="walnut", tint=WALNUT); q.lathe([(.180, .043), (.186, .048), (.180, .052), (.176, .046)][::-1], 44, turn=rot(0, 90), kind="brass", tint=BRASS); disc(q, "dial", .176, (0, 0, .031)); m.add(q, (x, y, z), rot(turn))
def disc(m, name, r, at, turn=None, n=36, gloss=.4):
    u0, v0, u1, v1 = UV[name]; a = np.linspace(0, 2 * np.pi, n + 1); p = np.c_[r * np.cos(a), r * np.sin(a), 0 * a]; c = np.zeros(3); uv = np.c_[(u0 + u1) / 2 - (u1 - u0) / 2 * np.cos(a), (v0 + v1) / 2 + (v1 - v0) / 2 * np.sin(a)]; m.tris([[c, p[k], p[k + 1]] for k in range(n)], [[((u0 + u1) / 2, (v0 + v1) / 2), uv[k], uv[k + 1]] for k in range(n)], at=at, turn=turn, kind="print", tint=(1, 1, 1), extra=(gloss, 0))
def dartboard(m, x, y, z, turn): q = Soup(); q.lathe([(0, 0), (.225, 0), (.228, .030), (.222, .036), (0, .036)], 40, turn=rot(0, 90), kind="leather", tint=BLACK); disc(q, "darts", .222, (0, 0, .0365), gloss=0.); q.box((0, 0, .004), (.62, .62, .012), .005, kind="walnut", tint=DARK); m.add(q, (x - .012, y, z), rot(turn))
def framed(m, w, s, y, name, wide=.40, print_=(1, 1, 1)):
    u0, v0, u1, v1 = UV[name]; h = wide * (v1 - v0) / (u1 - u0); o = w.at(s, y); m.flat(o + w.turn @ np.array((-wide / 2, -h / 2, .012)), w.d * wide, (0, h, 0), uv=(u0, v0, u1, v1), kind="print", tint=print_, extra=(.75, 0)); a = np.array([(-wide / 2, -h / 2), (wide / 2, -h / 2), (wide / 2, h / 2), (-wide / 2, h / 2)]); i, u = np.r_[a, a[:1]], np.r_[grow(a, .030), grow(a, .030)[:1]]; c = lambda r, z: np.c_[r, np.full(len(r), z)]; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(u, axis=0), axis=1))]; G = np.stack([c(u, 0), c(u, .018), c(u + (i - u) * .3, .026), c(i + (u - i) * .2, .020), c(i, .012)], 1); m.grid(G[::-1], np.stack([np.repeat(run[:, None], 5, 1), np.repeat(np.linspace(0, .04, 5)[None], len(run), 0)], -1)[::-1], at=o, turn=w.turn, kind="walnut", tint=DARK, crease=30)
    j = np.r_[grow(a, .004), grow(a, .004)[:1]]; G = np.stack([c(j, .0205), c(j, .0225), c(i, .0225), c(i, .012)], 1); m.grid(G[::-1], np.zeros(G.shape[:2] + (2,)), at=o, turn=w.turn, kind="brass", tint=BRASS, crease=30)
def taps(m):
    x, y, z, _ = B.TAPS[1]; m.lathe([(.045, 0), (.047, .006), (.036, .014), (.022, .03), (.020, .20), (.026, .215)], 24, at=(x, y, z), kind="brass", tint=BRASS); m.tube([(x - .17, y + .235, z), (x + .17, y + .235, z)], .026, 18, kind="brass", tint=BRASS)
    for tx, ty, tz, _ in B.TAPS: m.tube(smooth([(tx, y + .235, z + .02), (tx, y + .232, z + .070), (tx, y + .205, z + .088), (tx, y + .175, z + .088)], 4), .0075, 10, kind="brass", tint=BRASS); m.lathe([(.008, .245), (.006, .27), (.010, .285), (.015, .33), (.016, .36), (.010, .372), (0, .374)], 14, at=(tx, y, z + .03), kind="china", tint=((.010, .06, .036) if tx < 13.2 else (.30, .012, .03) if tx < 13.3 else (.05, .07, .16)))

# ---- the bartender's tools, each by itself
def fruit(q, x, y, z, r, tint, squash=.9, tip=False): small = r < .012; sides = 7 if small else 16; a = np.radians(np.linspace(-90, 90, 5 if small else 11)); q.lathe([(max(1e-4, r * math.cos(t)) * (1 if not tip else 1 - .25 * abs(math.sin(t)) ** 3), (r * math.sin(t)) * (squash if not tip else 1.22) + r * squash) for t in a], sides, at=(x, y, z), turn=rot(x * 900, 90 if tip else 0) if tip else None, kind="fruit", tint=tint); q.lathe([(0, 0), (.0022, 0), (.0012, .004), (0, .005)], 6, at=(x, y + 2 * r * squash - .002, z), kind="walnut", tint=(.10, .14, .03)) if not tip and not small else None
def slice_(q, at, turn, r, tint):
    q.lathe([(0, 0), (r, 0), (r, .004), (r * .92, .005), (0, .005)], 20, at=at, turn=turn, kind="fruit", tint=tint)
    for k in range(9): a = k * 2 * math.pi / 9; p = lambda f, w: (r * f * math.sin(a + w), .0056, r * f * math.cos(a + w)); q.tris([[p(.12, 0), p(.80, -.27), p(.86, 0)], [p(.12, 0), p(.86, 0), p(.80, .27)]], at=at, turn=turn, kind="fruit", tint=tuple(min(1., v * 1.5 + .02) for v in tint))
def tools():
    T = {}; clear = dict(kind="glass", tint=(.92, .97, .98), extra=(0, -10)); q = T["shaker"] = Soup(); q.lathe([(0, .001), (.030, 0), (.034, .003), (.0375, .05), (.0445, .130), (.0450, .150)], 28, kind="steel", tint=STEEL); q.lathe([(.0462, .143), (.0462, .152), (.043, .172), (.030, .192), (.024, .198)], 28, kind="steel", tint=STEEL); q.lathe([(.0245, .194), (.0250, .200), (.0235, .226), (.018, .236), (0, .240)], 24, kind="steel", tint=STEEL); q.lathe([(.0466, .144), (.0472, .147), (.0466, .150)], 28, kind="brass", tint=BRASS)
    q = T["mixing glass"] = Soup(); q.lathe([(0, .006), (.034, .006), (.040, 0), (.043, .003), (.044, .012), (.0455, .160), (.0475, .168), (.0465, .170), (.0435, .160), (.0420, .014), (0, .012)], 12, crease=12, **clear); q = T["jigger"] = Soup(); q.lathe([(.0215, 0), (.0205, .0005), (.0075, .040), (.0065, .043), (.0080, .046), (.0245, .098), (.0255, .098), (.0085, .046), (.0060, .043), (.0080, .040), (.0215, 0)][::-1], 24, kind="copper", tint=COPPER)
    q = T["strainer"] = Soup(); q.lathe([(0, .006), (.040, .006), (.042, .007), (.040, .009), (0, .009)], 26, kind="steel", tint=STEEL); a = np.linspace(0, 2 * np.pi * 26, 157)[:-1]; b = a / 26; q.tube(np.c_[(.041 + .005 * np.cos(a)) * np.sin(b), .007 + .005 * np.sin(a), (.041 + .005 * np.cos(a)) * np.cos(b)], .0009, 3, kind="steel", tint=STEEL, caps=False); q.box((0, .012, .085), (.016, .003, .095), .001, kind="steel", tint=STEEL)
    for k in range(12): a = k * math.pi / 6; q.lathe([(0, .0095), (.0028, .0095)][::-1], 6, at=(.025 * math.sin(a), 0, .025 * math.cos(a)), kind="iron", tint=BLACK)
    q = T["bar spoon"] = Soup(); t = np.linspace(-.13, .12, 60); q.tube(np.c_[.0011 * np.sin(t * 420), .006 + .0011 * np.cos(t * 420), t], .0021, 6, kind="steel", tint=STEEL); q.lathe([(0, 0), (.007, .002), (.011, .006), (.012, .007), (.007, .004), (0, .002)], 14, at=(0, .001, .135), kind="steel", tint=STEEL); q.lathe([(0, 0), (.0045, .002), (.0045, .008), (0, .010)], 10, at=(0, .006, -.140), turn=rot(0, 90), kind="brass", tint=BRASS)
    q = T["muddler"] = Soup(); q.lathe([(0, 0), (.0165, .001), (.0175, .008), (.016, .035), (.0095, .055), (.0105, .13), (.0125, .19), (.0110, .205), (0, .210)], 18, at=(0, .0175, -.10), turn=rot(0, 90), kind="walnut", tint=(.30, .13, .055))
    q = T["ice bucket"] = Soup(); q.lathe([(0, .004), (.055, .004), (.060, 0), (.063, .004), (.075, .12), (.082, .165), (.085, .167), (.083, .171), (.078, .166), (.070, .12), (.058, .010), (0, .010)], 32, kind="steel", tint=STEEL); q.lathe([(.0725, .10), (.0755, .102), (.0762, .110), (.0735, .112)], 32, kind="brass", tint=BRASS); rng = np.random.default_rng(3)
    for k in range(17): a = rng.random() * 6.28; r = .050 * math.sqrt(rng.random()); q.box((r * math.sin(a), .125 + .030 * rng.random() + (.012 if r < .03 else 0), r * math.cos(a)), (.031, .031, .031), .004, turn=rot(rng.random() * 90, 60 * rng.random(), 40 * rng.random()), kind="ice", tint=(.55, .66, .72), extra=(.55, 0))
    for s in (-1, 1): q.tube(smooth([(s * .002, .285, -.06), (s * .010, .25, -.03), (s * .013, .20, .0), (s * .004, .150, .03)], 5), .0028, 6, kind="steel", tint=STEEL)
    q = T["ice block"] = Soup(); q.box((0, .062, 0), (.21, .104, .15), .010, step=.05, kind="ice", tint=(.40, .52, .58), extra=(1., 0)); q.box((0, .005, 0), (.27, .010, .20), .003, kind="steel", tint=STEEL); q = T["ice pick"] = Soup(); q.tube([(0, .010, .02), (0, .010, .14), (0, .010, .155)], .003, 8, radii=[.0032, .0030, .0003], kind="steel", tint=STEEL); q.lathe([(0, 0), (.009, .003), (.0115, .03), (.0095, .07), (.007, .085), (0, .088)], 14, at=(0, .0105, -.066), turn=rot(0, 90), kind="walnut", tint=DARK); q.lathe([(.0072, .080), (.0080, .084), (.0072, .090)], 12, at=(0, .0105, -.066), turn=rot(0, 90), kind="brass", tint=BRASS)
    q = T["citrus board"] = Soup(); q.box((0, .010, 0), (.34, .020, .22), .006, kind="walnut", tint=(.42, .20, .085)); LEM, ORA, MAN = (.90, .62, .035), (.88, .28, .015), (.90, .34, .02)
    for x, z, r, t, tip in ((-.125, -.055, .029, LEM, True), (-.075, -.070, .030, LEM, True), (-.115, .010, .036, ORA, False), (.120, -.055, .025, MAN, False), (.070, -.070, .026, MAN, False), (.105, -.005, .0255, MAN, False), (-.04, -.055, .036, ORA, False)): fruit(q, x, .020, z, r, t, .92 if t is not MAN else .78, tip)
    for k, (x, z, t, r) in enumerate(((-.05, .045, ORA, .033), (-.02, .055, ORA, .033), (.012, .062, ORA, .033), (.055, .050, LEM, .026), (.080, .062, LEM, .026))): slice_(q, (x, .020 + .003 * (k % 3), z), rot(k * 40, 8 if k % 3 else 0), r, t)
    q.box((.02, .0225, .098), (.020, .0012, .12), .0004, turn=rot(82), kind="steel", tint=STEEL); q.box((-.085, .0265, .108), (.018, .012, .085), .004, turn=rot(82), kind="walnut", tint=DARK)
    q = T["citrus press"] = Soup(); q.box((0, .008, 0), (.13, .016, .19), .005, kind="iron", tint=IRON); q.box((0, .16, -.070), (.030, .30, .022), .006, kind="iron", tint=IRON); q.lathe([(.020, .10), (.045, .112), (.050, .140), (.047, .140), (.042, .116), (0, .108)], 22, at=(0, 0, .02), kind="steel", tint=STEEL); q.lathe([(0, .205), (.036, .203), (.040, .185), (.024, .165), (0, .150)][::-1], 20, at=(0, 0, .02), kind="steel", tint=STEEL); q.tube([(0, .20, .02), (0, .27, .02)], .009, 10, kind="steel", tint=STEEL); q.tube([(0, .295, -.075), (0, .285, .02), (0, .33, .17)], .008, 8, kind="iron", tint=IRON); q.lathe([(0, 0), (.012, .004), (.012, .05), (0, .055)], 12, at=(0, .323, .145), turn=rot(0, 66), kind="walnut", tint=WALNUT); q.lathe([(0, 0), (.030, .0), (.036, .050), (.0375, .050), (.032, 0)][::-1], 18, at=(0, .017, .02), **clear)
    q = T["jars"] = Soup(); rng = np.random.default_rng(8)
    for k, x in enumerate((-.085, 0, .085)):
        q.lathe([(0, .004), (.034, .004), (.036, .010), (.036, .080), (.030, .092), (.030, .100), (.0315, .102), (.0315, .106)], 20, at=(x, 0, 0), **clear); q.lathe([(0, .102), (.034, .102), (.035, .108), (.034, .114), (0, .116)], 20, at=(x, 0, 0), kind="brass", tint=BRASS)
        for j in range(34 if k == 0 else 26 if k == 1 else 9):
            a, r, h = rng.random() * 6.28, .024 * math.sqrt(rng.random()), .012 + .058 * rng.random()
            if k == 0: fruit(q, x + r * math.sin(a), h, r * math.cos(a), .0085, (.42, .010, .022))
            elif k == 1: star(q, (x + r * math.sin(a), h, r * math.cos(a)), rot(a * 57, -60 + 40 * rng.random()), .010, .003, "walnut", (.20, .08, .03), .9, .35)
            else: t = rng.random() * .5 - .25; q.tube([(x + r * math.sin(a), .008, r * math.cos(a)), (x + r * math.sin(a) * 1.05 + t * .02, .084, r * math.cos(a) * 1.05)], .0048, 8, kind="walnut", tint=(.34, .14, .05))
    q = T["coasters"] = Soup(); [q.lathe([(0, .003 * k), (.046, .003 * k), (.0465, .003 * k + .0014), (.046, .003 * k + .0028), (0, .003 * k + .0028)], 24, at=(.001 * (k % 3), 0, .001 * (k % 2)), kind="velvet", tint=(.18, .010, .022)) for k in range(7)]; disc(q, "coaster", .0455, (0, .0212, 0), rot(0, -90)); q = T["napkins"] = Soup()
    for k in range(14): q.box((0, .002 + .0022 * k, 0), (.10, .0014, .10), 0, turn=rot(3 * ((k * 7) % 5 - 2)), kind="china", tint=(.66, .60, .50) if k % 3 else (.40, .02, .04), skip="y")
    q = T["straws"] = Soup(); q.lathe([(0, .004), (.026, .004), (.028, 0), (.030, .004), (.032, .095), (.0335, .097)], 18, **clear); rng = np.random.default_rng(5)
    for k in range(16): a, b = rng.random() * 6.28, rng.random() * 6.28; q.tube([(.018 * math.sin(a), .006, .018 * math.cos(a)), (.030 * math.sin(b), .19, .030 * math.cos(b))], .0026, 6, kind="china", tint=[(.70, .66, .56), (.45, .02, .04), (.01, .10, .06), (.75, .50, .16)][k % 4])
    q = T["picks"] = Soup(); q.lathe([(0, .004), (.015, .004), (.017, 0), (.018, .050), (.019, .051)], 16, **clear)
    for k in range(11): a = k * 2.4; p = np.array((.012 * math.sin(a), .085 + .004 * (k % 3), .012 * math.cos(a))); q.tube([(.006 * math.sin(a + 2), .005, .006 * math.cos(a + 2)), p], .0009, 5, kind="brass", tint=BRASS); star(q, p, rot(a * 57), .0075, .002)
    q = T["menu card"] = Soup(); u0, v0, u1, v1 = UV["menu"]; t = rot(0, -12); q.box((0, .010, 0), (.16, .020, .07), .006, kind="walnut", tint=DARK); q.tube([(-.05, .030, .0), (.05, .030, 0)], .004, 8, kind="brass", tint=BRASS); h = .24; w = h * (u1 - u0) / (v1 - v0); q.box((0, .02 + h / 2, -.022), (w + .008, h + .008, .003), .001, turn=t, kind="brass", tint=BRASS)
    for s in (0, 180): R = t @ rot(s); q.flat(np.array((0, .02 + h / 2, -.022)) + R @ np.array((-w / 2, -h / 2, .0024)), R @ np.array((w, 0, 0)), R @ np.array((0, h, 0)), nx=2, ny=4, uv=(u0, v0, u1, v1), kind="print", tint=(1, 1, 1), extra=(.45, .7))
    q = T["tip jar"] = Soup(); q.lathe([(0, .005), (.044, .005), (.048, 0), (.052, .006), (.056, .040), (.055, .100), (.042, .125), (.040, .135), (.044, .142), (.043, .145)], 24, **clear)
    u0, v0, u1, v1 = UV["tips"]; q.lathe([(.0572, .040), (.0568, .078)], 10, a0=-38, a1=38, uv=(u1, v0, u0, v1), kind="print", tint=(1, 1, 1), extra=(.1, 0)); return T
def candle(m, g, x, z, y=.764):
    """On every table: a candle in a glass, on a saucer of brass, a sprig beside it."""
    m.lathe([(0, .001), (.050, .001), (.056, .008), (.052, .010), (.030, .006), (0, .006)], 20, at=(x, y, z), kind="brass", tint=BRASS); g.lathe([(.026, .008), (.031, .012), (.034, .062), (.0345, .066)], 16, at=(x, y, z), kind="glass", tint=(.95, .80, .62), extra=(0, -10)); m.lathe([(0, .008), (.023, .008), (.023, .034), (.010, .037), (0, .036)], 14, at=(x, y, z), kind="lamp", tint=(1., .62, .30), extra=(.50, 0)); m.lathe([(0, .040), (.0042, .045), (.0050, .052), (.0025, .062), (0, .070)], 8, at=(x, y, z), kind="bulb", tint=(1., .66, .26), extra=(1.9, 0), crease=80)
    from room import garland
    garland(m, [(x + .055 + .02 * k, y + .012, z + .02 * math.sin(k * 1.3)) for k in range(4)], r=.030, seed=int(x * 7), lights=9, dense=170)
def hooks(m, w, s0, s1, y=1.70):
    """A rail of brass hooks by the street door: a fur hat, a long scarf, a coat somebody forgot."""
    from room import cloth
    m.box(w.at((s0 + s1) / 2, y, .014), (s1 - s0, .11, .028), .006, turn=w.turn, kind="walnut", tint=DARK); n = 5; hook = [w.at(s0 + (s1 - s0) * (k + .5) / n, y, .028) for k in range(n)]
    for h in hook: m.lathe([(0, 0), (.020, 0), (.022, .004), (.012, .008), (0, .009)], 14, at=h, turn=w.turn @ rot(0, 90), kind="brass", tint=BRASS); q = lambda a, b: h + w.n * b + np.array([0, a, 0]); m.tube(smooth([q(.01, .005), q(.02, .05), q(.055, .085)], 5), .0055, 8, kind="brass", tint=BRASS); m.lathe([(0, -.009), (.008, -.004), (.009, .001), (.005, .008), (0, .010)], 10, at=q(.060, .088), kind="brass", tint=BRASS); m.tube(smooth([q(-.012, .005), q(-.04, .03), q(-.045, .055), q(-.022, .062)], 5), .005, 8, kind="brass", tint=BRASS)
    c = hook[0] + w.n * .075 + np.array([0, -.03, 0]); m.lathe([(.088, 0), (.098, .02), (.100, .06), (.092, .078), (.086, .082), (.082, .13), (.060, .165), (0, .176)], 22, at=c, kind="velvet", tint=(.075, .042, .026)); m.lathe([(.090, .004), (.106, .018), (.110, .045), (.104, .068), (.090, .078)], 22, at=c, kind="snow", tint=(.20, .15, .11)); s = s0 + (s1 - s0) * 2.5 / n
    for k, (a, b, low) in enumerate(((-.075, .01, .72), (-.01, .075, .92))):
        cloth(m, w, s + a, s + b, y - low, y + .035, out=.052 + .018 * k, folds=2)
        for r in range(5): t = y - low + .06 + .09 * r; m.box(w.at(s + (a + b) / 2, t, .078 + .018 * k), (.088, .022, .012), .004, turn=w.turn, kind="velvet", tint=(.62, .52, .34))
def grille(m, wide):
    """One wing of the brass lattice before the bottles, its fixed edge at nothing, running along x: pushed together it is the same shape made narrow (scale x)."""
    y0, y1 = B.BACK["high"] + .02, 2.80; n = max(2, round(wide / .13)); k = max(2, round((y1 - y0) / .20)); dx, dy = wide / n, (y1 - y0) / k
    for i in range(n + 1): m.box((i * dx, (y0 + y1) / 2, 0), (.010, y1 - y0, .012), .002, kind="brass", tint=BRASS)
    for i in range(n):
        for j in range(k):
            for a, b, z in (((i * dx, y0 + j * dy), ((i + 1) * dx, y0 + (j + 1) * dy), .008), ((i * dx, y0 + (j + 1) * dy), ((i + 1) * dx, y0 + j * dy), -.008)): p = np.array([(*a, z), (*b, z)]); m.tube(p, .0032, 4, kind="brass", tint=BRASS, caps=False)
    for j in range(1, k):
        for i in range(n + 1): star(m, (i * dx, y0 + j * dy, -.008), rot(180), .020, .006)
    for y in (y0 - .008, y1 + .006): m.box((wide / 2, y, 0), (wide, .014, .022), .003, kind="brass", tint=BRASS)
def build(parts):
    m, g = Soup(), parts["glass"]; b = parts["bottles"]; shelves(b, m); parts["sign"] = Soup(); sign(parts["sign"], parts["back"]); at = {n: (x, y, z, t) for n, x, y, z, t in B.machines}; espresso(m, *at["espresso machine"]); till(m, *at["till"]); siphon(m, b, *at["soda siphon"]); x, y, z, t = at["soda siphon"]; siphon(m, b, x + .13, y, z + .02, t + 20, (.86, .25, .30)); radio(m, *at["radio"]); gramophone(m, *at["gramophone"]); clock(m, *at["clock"]); dartboard(m, *at["dart board"]); taps(m)
    for k in range(7): cup(m, 9.90 + .085 * (k % 4), B.BACK["high"] + (.0 if k < 4 else .050), 3.50 + .012 * (k % 2) + (.03 if k > 3 else 0), k * 50)
    from room import WALLS; w = WALLS["south"]
    for k, (x, y, wide_) in enumerate(((9.32, 1.72, .30), (10.575, 1.86, .30), (12.15, 1.95, .46), (12.72, 1.62, .34), (12.72, 2.10, .34), (15.62, 1.70, .44), (15.62, 2.24, .34))): framed(m, w, w.s(x), y, "photo%d" % k, wide_)
    e = WALLS["east"]; framed(m, e, e.s(1.72), 2.36, "photo7", .34); framed(m, w, w.s(15.10), 1.52, "notice", .26)
    for t in B.TABLES: candle(m, g, t["x"], t["z"])
    hooks(m, w, w.s(16.08), w.s(16.92))
    T = tools(); parts["tools"] = Soup(); parts["tools glass"] = Soup()
    for n, x, y, z, t in B.tools: parts["tools"].add(T[n], (x, y, z), rot(t))
    parts["things"] = m; return T
