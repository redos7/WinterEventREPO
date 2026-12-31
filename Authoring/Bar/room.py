"""The bar itself, by script: walls, floor and ceiling, counter, back bar, lamps, seats, windows. Measures come from plan.py and from nowhere else."""
import math
import numpy as np
import plan as B
from shapes import Soup, rot, arc, arch, grow, smooth, area2

WALNUT, DARK, BRASS, WINE, GREEN, STONE, PAPER, TIN = (.190, .074, .034), (.075, .030, .016), (.86, .56, .22), (.205, .009, .018), (.013, .080, .046), (.020, .028, .026), (.030, .096, .070), (.022, .048, .120)
STEEL, SNOW, CREAM, WARM, IRON, COPPER = (.72, .74, .77), (.62, .70, .82), (.74, .66, .50), (1., .66, .34), (.045, .045, .05), (.86, .40, .24)
W, E, S, N, CEIL = B.W, B.E, B.S, B.N, B.CEIL
WAINSCOT = .90

class Wall:
    """One wall from inside: `s` runs to the right hand's end so that along x up looks into the room."""
    def __init__(self, name):
        self.name = name; o, d, n, L = {"south": ((W, 0, S), (1, 0, 0), (0, 0, 1), E - W), "north": ((E, 0, N), (-1, 0, 0), (0, 0, -1), E - W), "east": ((E, 0, S), (0, 0, 1), (-1, 0, 0), N - S), "west": ((W, 0, N), (0, 0, -1), (1, 0, 0), N - S)}[name]
        self.o, self.d, self.n, self.length = np.array(o, float), np.array(d, float), np.array(n, float), L; self.turn = np.stack([self.d, [0, 1, 0], self.n], 1)
    def s(self, c): return (c - self.o[0 if abs(self.d[0]) > .5 else 2]) * self.d[0 if abs(self.d[0]) > .5 else 2]
    def at(self, s, y, out=0.): return self.o + self.d * s + np.array([0, y, 0]) + self.n * out
WALLS = {n: Wall(n) for n in ("south", "north", "east", "west")}
def windows(name): return [(WALLS[name].s(c), half, sill, spring) for w, c, half, sill, spring in B.WINDOWS if w == name]
def doors(name): return [(WALLS["west"].s(sum(B.PASSAGE["z"]) / 2), (B.PASSAGE["z"][1] - B.PASSAGE["z"][0]) / 2, B.PASSAGE["high"])] if name == "west" else [(WALLS["east"].s(sum(B.STREET["z"]) / 2), (B.STREET["z"][1] - B.STREET["z"][0]) / 2, B.STREET["high"])] if name == "east" else []

def panel(m, w, s0, s1, y0, y1, out=.024, inlay=True, tint=WALNUT, seed=0., sunk=.016, frame=.062):
    """A field of panelling: frame, a sloping moulding, the field a little back, in it the estate's inlay of brass."""
    P = lambda s, y, o: w.at(s, y, o); kw = dict(kind="walnut", tint=tint, extra=(seed, 0)); q = lambda a, b, c, d, u, v, up=False, **k: m.tris([[a, b, c], [a, c, d]], [[[0, 0], [u, 0], [u, v]], [[0, 0], [u, v], [0, v]]] if not up else [[[0, 0], [0, u], [v, u]], [[0, 0], [v, u], [v, 0]]], **{**kw, **k})
    a0, a1, b0, b1 = s0 + frame, s1 - frame, y0 + frame, y1 - frame; f = .016
    q(P(s0, y0, out), P(s1, y0, out), P(s1, b0, out), P(s0, b0, out), s1 - s0, frame); q(P(s0, b1, out), P(s1, b1, out), P(s1, y1, out), P(s0, y1, out), s1 - s0, frame); q(P(s0, b0, out), P(a0, b0, out), P(a0, b1, out), P(s0, b1, out), frame, b1 - b0, True); q(P(a1, b0, out), P(s1, b0, out), P(s1, b1, out), P(a1, b1, out), frame, b1 - b0, True)
    o = [(a0, b0), (a1, b0), (a1, b1), (a0, b1)]; i = [(a0 + f, b0 + f), (a1 - f, b0 + f), (a1 - f, b1 - f), (a0 + f, b1 - f)]
    for k in range(4): j = (k + 1) % 4; q(P(*o[k], out), P(*o[j], out), P(*i[j], out - sunk), P(*i[k], out - sunk), .3, f)
    q(P(*i[0], out - sunk), P(*i[1], out - sunk), P(*i[2], out - sunk), P(*i[3], out - sunk), a1 - a0 - 2 * f, b1 - b0 - 2 * f, True, extra=(seed + .7, 0), tint=tuple(np.array(tint) * 1.12))
    if inlay and a1 - a0 > .2 and b1 - b0 > .2:
        e, c, t, l = .035, .045, .0022, out - sunk + .0008; x0, x1, z0, z1 = a0 + f + e, a1 - f - e, b0 + f + e, b1 - f - e; ring = np.array([(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]); a, b = grow(ring, t), grow(ring, -t)
        for k in range(8): j = (k + 1) % 8; m.tris([[P(*a[k], l), P(*a[j], l), P(*b[j], l)], [P(*a[k], l), P(*b[j], l), P(*b[k], l)]], kind="brass", tint=BRASS)

def moulding(m, w, s0, s1, y, line, kind="walnut", tint=WALNUT, seed=0.): p = [w.at(s, y) for s in np.linspace(s1, s0, max(2, int(abs(s1 - s0) / .3) + 1))]; m.draw(line, p, kind=kind, tint=tint, extra=(seed, 0))
CAP = [(0, -.03), (.030, -.03), (.034, -.018), (.030, -.010), (.050, 0), (.056, .012), (.050, .024), (0, .028)]
BASE = [(0, 0), (.040, 0), (.040, .10), (.032, .118), (.028, .124), (.024, .14), (0, .14)]
CORNICE = [(0, 0), (.02, 0), (.028, .02), (.05, .035), (.09, .055), (.125, .10), (.135, .125), (.16, .13), (.16, .16), (0, .16)]

def star(m, at, turn, r, thick=.006, kind="brass", tint=BRASS, short=.55, waist=.17, extra=(0, 0)):
    """The estate's compass star, raised: eight ridges."""
    p = []
    for k in range(16): a = k * math.pi / 8; q = r if k % 4 == 0 else r * short if k % 2 == 0 else r * waist * 1.35; p.append((q * math.cos(a), q * math.sin(a), 0.))
    p = np.array(p); c = np.array([0, 0, thick]); m.tris([[p[k], p[(k + 1) % 16], c] for k in range(16)], kind=kind, tint=tint, at=at, turn=turn, crease=1, extra=extra)

def shell(m):
    # floor: herringbone oak with a border; a = metres from the wall
    st = .15; xs, zs = np.linspace(W, E, int((E - W) / st) + 1), np.linspace(S, N, int((N - S) / st) + 1); x, z = np.meshgrid(xs, zs); P = np.stack([x, x * 0, z], -1); near = np.minimum(np.minimum(x - W, E - x), np.minimum(z - S, N - z)); q = lambda a: np.stack([np.stack([a[:-1, :-1], a[1:, :-1], a[1:, 1:]], 2), np.stack([a[:-1, :-1], a[1:, 1:], a[:-1, 1:]], 2)], 2).reshape(-1, 3, a.shape[2])
    m.tris(q(P), q(np.stack([x, z], -1)), kind="oak", tint=(.230, .105, .044), extra=q(np.stack([near, near * 0], -1)))
    for name, w in WALLS.items():
        # what the panelling and the paper have to leave out
        cut = [(s - h - .02, s + h + .02, 0, high + .02) for s, h, high in doors(name)]; win = windows(name); skip = [(a - .06, b + .06) for a, b, *_ in cut]
        if name == "north": skip += [(w.s(E - .0), w.s(B.EASTX - B.HALF)), (w.s(B.BACK["x"][1]), w.s(B.BACK["x"][0]))]; skip[0] = (w.s(B.EASTX + B.HALF - .115), w.s(B.EASTX - B.HALF + .115))
        if name == "south": skip += [(w.s(B.HEARTH["x"]) - B.HEARTH["half"] + .02, w.s(B.HEARTH["x"]) + B.HEARTH["half"] - .02)]      # (two centimetres behind its pillars: never a slit beside them)
        edges = sorted([0., w.length] + [v for a in skip for v in a]); runs = [(a, b) for a, b in zip(edges, edges[1:]) if b - a > .12 and not any(p <= (a + b) / 2 <= q_ for p, q_ in skip)]
        for r, (a, b) in enumerate(runs):
            k = max(1, round((b - a) / .66))
            for i in range(k): panel(m, w, a + (b - a) * i / k, a + (b - a) * (i + 1) / k, .13, WAINSCOT - .02, seed=r * 7 + i * 1.3 + len(name))
            moulding(m, w, a, b, 0, BASE, tint=DARK, seed=r); moulding(m, w, a, b, WAINSCOT, CAP, seed=r + .4); moulding(m, w, a, b, WAINSCOT + .034, [(0, 0), (.012, 0), (.014, .004), (.012, .008), (0, .008)], "brass", BRASS)
        # the paper above, in small fields so that lamplight can lie on it; fields inside a window or a door are left out
        step = .13; ss = np.unique(np.r_[np.linspace(0, w.length, int(w.length / step) + 1), [v for a, b, *_ in cut for v in (a, b)], [v for s, h, *_ in win for v in (s - h, s + h)]]); ys = np.unique(np.r_[np.linspace(WAINSCOT, CEIL, int((CEIL - WAINSCOT) / step) + 1), [c[3] for c in cut], [v for x_ in win for v in (x_[2], x_[3])]]); tr, uv = [], []
        for i in range(len(ss) - 1):
            for j in range(len(ys) - 1):
                a, b, c, d = ss[i], ss[i + 1], ys[j], ys[j + 1]
                if b - a < 1e-6 or d - c < 1e-6: continue
                mx, my = (a + b) / 2, (c + d) / 2
                if any(p < mx < q_ and my < hi for p, q_, _, hi in cut) or any(abs(mx - s) < h and my > sill and (my < sp or (mx - s) ** 2 + (my - sp) ** 2 < (h - .02) ** 2) for s, h, sill, sp in win): continue
                p = [w.at(a, c), w.at(b, c), w.at(b, d), w.at(a, d)]; u = [(a, c), (b, c), (b, d), (a, d)]; tr += [[p[0], p[1], p[2]], [p[0], p[2], p[3]]]; uv += [[u[0], u[1], u[2]], [u[0], u[2], u[3]]]
        m.tris(tr, uv, kind="paper", tint=PAPER); moulding(m, w, 0, w.length, CEIL - .16, CORNICE, tint=WALNUT); moulding(m, w, 0, w.length, CEIL - .185, [(0, 0), (.016, 0), (.018, .006), (.016, .012), (0, .012)], "brass", BRASS)
        for s, h, high in doors(name): casing(m, w, s, h, 0, high, None)
        for s, h, sill, sp in win: window(m, w, s, h, sill, sp, glow=1 if name == "west" else 0)
    ceiling(m)

def casing(m, w, s, h, foot, spring, rise, wide=.10, deep=.034, tint=WALNUT, lines=.55):
    """A frame round an opening; arched if there is a rise. It lines the opening `lines` of the wall deep: the frames of both sides together exactly the wall."""
    o = w.at(s, 0); kw = dict(at=o, turn=w.turn, kind="walnut", tint=tint, extra=(s, 0))
    if rise is None: inner = np.array([(-h, foot), (h, foot), (h, spring), (-h, spring)]); outer = np.array([(-h - wide, foot), (h + wide, foot), (h + wide, spring + wide), (-h - wide, spring + wide)])
    else: inner = arch(h, foot, spring, rise); outer = np.r_[[[-h - wide, foot], [h + wide, foot]], arch(h + wide, foot, spring, rise + wide)[2:]]
    for d, i, u in ((deep, inner, outer), (deep + .014, grow(inner, .012), grow(inner, .040))):
        i, u = np.array(i), np.array(u)
        if rise is None or d > deep: i[:2, 1] = foot; u[:2, 1] = foot
        way = [1] + list(range(2, len(i))) + [0]; a, b = i[way], u[way]; Z = lambda r, z: np.c_[r, np.full(len(r), z)]; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(b, axis=0), axis=1))]; G = np.stack([Z(b, 0), Z(b, d - .006), Z(b + (a - b) * .05, d), Z(a + (b - a) * .05, d), Z(a, d - .006), Z(a, -B.WALL * lines if d == deep else 0)], 1); U = np.stack([np.repeat(run[:, None], 6, 1), np.repeat(np.array([0, .03, .035, .10, .105, .14])[None], len(run), 0)], -1); m.grid(G[::-1], U[::-1], crease=30, **kw)

def window(m, w, s, h, sill, spring, glow=0):
    casing(m, w, s, h, sill, spring, h); o = w.at(s, 0); kw = dict(at=o, turn=w.turn)
    m.add(_sill(h, sill), at=o, turn=w.turn); put = lambda p, size, edge: m.box(o + w.turn @ np.array(p, float), size, edge, turn=w.turn, kind="walnut", tint=WALNUT)
    # the pane: one frosted sheet; what it is made of says how high over the sill
    a = arch(h, sill, spring, h, 24); c = np.array([0, (sill + spring) / 2]); top = spring + h; f = lambda p: np.c_[p, np.full(len(p), -.07)]; ys = np.linspace(sill, top, 14); rows = []
    for y in ys: e = h if y <= spring else math.sqrt(max(0, h * h - (y - spring) ** 2)); rows.append([(x * e, y, -.07) for x in np.linspace(-1, 1, 9)])
    R = np.array(rows); m.grid(R, np.stack([R[..., 0] + s, R[..., 1]], -1), kind="pane", extra=(0, 0), tint=(1, 1, 1), **kw); m.W[-1][:, :, 0] = (m.U[-1][:, :, 1] - sill) / (top - sill); m.W[-1][:, :, 1] = glow
    # bars: one upright, two across, a fan in the arch
    z = -.055
    put((0, (sill + spring) / 2, z), (.026, spring - sill, .03), .006)
    for y in (sill + (spring - sill) * .5, spring): put((0, y, z), (2 * h, .026 if y < spring else .034, .03), .006)
    for a_ in (45, 90, 135): m.add(_bar(h, a_), at=o + w.turn @ np.array([h * .5 * math.cos(math.radians(a_)), spring + h * .5 * math.sin(math.radians(a_)), z]), turn=w.turn @ rot(0, 0, a_))
    c = arc(0, spring, h * .36, 0, 180, 12); m.tube(np.c_[c, np.full(len(c), z)], .010, 6, kind="walnut", tint=WALNUT, **kw)
_made = {}
def _sill(h, sill):
    if ("s", h, sill) not in _made: q = Soup(); q.box((0, sill - .022, .030), (2 * h + .30, .044, .15), .008, kind="walnut", tint=WALNUT); _made["s", h, sill] = q
    return _made["s", h, sill]
def _bar(h, a):
    if ("b", h) not in _made: q = Soup(); q.box((0, 0, 0), (h, .02, .024), .005, kind="walnut", tint=WALNUT); _made["b", h] = q
    return _made["b", h]

BEAMS_X = [W + (E - W) * k / 6 for k in range(1, 6)]; BEAMS_Z = [S + (N - S) * k / 7 for k in range(1, 7)]
def ceiling(m):
    """Coffers of dark beams, between them pressed tin in the blue of midnight; brass roses where the beams cross."""
    xs = [W] + BEAMS_X + [E]; zs = [S] + BEAMS_Z + [N]; half = .075
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            a, b, c, d = xs[i], xs[i + 1], zs[j], zs[j + 1]; m.flat((a, CEIL, c), (b - a, 0, 0), (0, 0, d - c), step=.23, uv=((a + b) / 2 * 0 - (b - a) / 2, -(d - c) / 2, (b - a) / 2, (d - c) / 2), kind="tin", tint=TIN)
    line = [(-half, .22), (-half, .035), (-half + .02, .02), (-half + .02, 0), (half - .02, 0), (half - .02, .02), (half, .035), (half, .22)]; low = CEIL - .22
    for x in BEAMS_X: m.draw(line, [(x, low, z) for z in np.linspace(S, N, 34)], kind="walnut", tint=DARK, extra=(x, 0), caps=False, crease=30)
    for z in BEAMS_Z: m.draw(line, [(x, low + .002, z) for x in np.linspace(W, E, 30)], kind="walnut", tint=DARK, extra=(z, 0), caps=False, crease=30)
    for x in BEAMS_X:
        for z in BEAMS_Z: star(m, (x, low - .001, z), rot(0, 90), .062, .014)

# ---- counter
TIP = B.LINE["west"], B.LINE["z"]; BEND, TURN = B.BEND, B.LINE["turn"]; EASTX_IN = BEND[0] + TURN - (B.HALF - .095)
def front(d, n0=20, n1=16, straight=.24, back=True):
    """The line `d` metres in front of the counter's middle: from the bartender's side round the western end, along the front, round the bend, to the wall."""
    p = []
    if back: a = np.radians(np.linspace(90, 270, n0 + 1)); p += [(TIP[0] + d * math.cos(t), TIP[1] + d * math.sin(t)) for t in a]
    k = max(2, int((BEND[0] - TIP[0]) / straight)); p += [(x, TIP[1] - d) for x in np.linspace(TIP[0], BEND[0], k + 1)[1 if back else 0:]]; a = np.radians(np.linspace(-90, 0, n1 + 1)); p += [(BEND[0] + (TURN + d) * math.cos(t), BEND[1] + (TURN + d) * math.sin(t)) for t in a[1:]]; L = N - BEND[1]; k = max(2, int(L / straight)); p += [(BEND[0] + TURN + d, z) for z in np.linspace(BEND[1], N, k + 1)[1:]]
    return np.array(p)
def lift(p, y): return np.c_[p[:, 0], np.full(len(p), y), p[:, 1]]
def even(p, step):
    """Points every `step` metres along a line, with the way out to its right."""
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; n = int(d[-1] / step); s = (np.arange(n) + .5) * d[-1] / n; q = np.stack([np.interp(s, d, p[:, 0]), np.interp(s, d, p[:, 1])], -1); e = np.stack([np.interp(s + .004, d, p[:, 0]), np.interp(s + .004, d, p[:, 1])], -1) - np.stack([np.interp(s - .004, d, p[:, 0]), np.interp(s - .004, d, p[:, 1])], -1); e /= np.linalg.norm(e, axis=1)[:, None]; return q, np.stack([e[:, 1], -e[:, 0]], -1), s

def counter(m):
    H, top = B.HALF, B.HIGH; skin = H - .095; F0, F1 = .100, .335
    # the top: near black stone, along the guests' side a band of clear resin with fir and berries frozen into it, lit from its edge
    def band(a, b, ka, kind, y=top, **kw):
        off = np.linspace(a, b, ka + 1); G, U, V = [], [], []; base = front((max(abs(a), abs(b)) if a >= 0 else H)); run0 = np.r_[0, np.cumsum(np.linalg.norm(np.diff(front(.225), axis=0), axis=1))]
        for t in off: p = front(t) if t > 0 else front(1e-4); G.append(lift(p, y)); U.append(np.stack([run0, np.full(len(p), t)], -1)); V.append(np.stack([np.full(len(p), 1 - (t - a) / (b - a)), np.ones(len(p))], -1))
        m.grid(np.array(G), np.array(U), kind=kind, **kw); q = np.array(V); f = lambda r: np.stack([np.stack([r[:-1, :-1], r[:-1, 1:], r[1:, 1:]], 2), np.stack([r[:-1, :-1], r[1:, 1:], r[1:, :-1]], 2)], 2).reshape(-1, 3, 2)
        if kind == "resin": m.W[-1] = f(q)
    band(1e-4, F0, 2, "stone", tint=STONE); band(F0 + .006, F1, 5, "resin", tint=(1, 1, 1))
    # behind the middle: straight, bend and the run to the wall
    p = [(x, z) for x, z in front(1e-4, back=False)]
    inner = np.array([(x, TIP[1] + H) for x in np.linspace(TIP[0], BEND[0], max(2, int((BEND[0] - TIP[0]) / .24)) + 1)] + [(BEND[0] + (TURN - H) * math.cos(t), BEND[1] + (TURN - H) * math.sin(t)) for t in np.radians(np.linspace(-90, 0, 17))[1:]] + [(BEND[0] + TURN - H, z) for z in np.linspace(BEND[1], N, max(2, int((N - BEND[1]) / .24)) + 1)[1:]]); mid = np.array(p); rows = np.array([lift(mid + (inner - mid) * t, top) for t in np.linspace(0, 1, 5)]); m.grid(rows[::-1], rows[::-1][..., [0, 2]], kind="stone", tint=STONE)
    for d in (F0 + .003,): m.draw([(-.003, -.002), (-.003, .0012), (.003, .0012), (.003, -.002)], lift(front(d), top), kind="brass", tint=BRASS, caps=False)
    # its nose: the resin runs over the edge, bright; a brass moulding under it, a warm strip of light behind that
    nose = [(F1 + .036 * math.sin(t), -.026 + .026 * math.cos(t)) for t in np.radians(np.linspace(180, 0, 9))]; nose = [(F1 - .02, -.052)] + nose; p = front(0.0001); L = np.array(nose); rows = [lift(front(x), top + y) for x, y in nose]; run0 = np.r_[0, np.cumsum(np.linalg.norm(np.diff(front(.225), axis=0), axis=1))]; G = np.array(rows); U = np.stack([np.repeat(run0[None], len(nose), 0), np.zeros(G.shape[:2])], -1); m.grid(G[::-1], U[::-1], kind="resin", tint=(1, 1, 1), extra=(0, 1.9))
    m.draw([(-.03, -.072), (.030, -.072), (.034, -.066), (.030, -.056), (.036, -.052), (-.03, -.052)], lift(front(F1), top), kind="brass", tint=BRASS, caps=False)
    m.draw([(-.012, -.0735), (.012, -.0735)], lift(front(F1 - .012), top), kind="lamp", tint=WARM, extra=(1.6, 0), caps=False)
    # inner edge of the stone, towards the bartender
    q = np.r_[[(TIP[0], TIP[1] + H)], inner[1:]]; m.draw([(0, 0), (.008, -.006), (.008, -.044), (0, -.05), (-.06, -.05)], lift(q, top)[::-1], kind="stone", tint=STONE, caps=False)
    # frieze, reeds, plinth
    m.draw([(.0, .866), (.012, .866), (.016, .874), (.012, .882), (.012, .940), (.018, .946), (.018, .970)], lift(front(skin), 0), kind="walnut", tint=WALNUT, extra=(3, 0), caps=False, crease=30); m.draw([(.012, .880), (.0155, .883), (.0155, .887), (.012, .890)], lift(front(skin), 0), kind="brass", tint=BRASS, caps=False)
    line, out, run = even(front(skin, 40, 34, .12), .0435); posts = []; k = 0
    r = .0213; a = np.radians(np.linspace(-90, 90, 7)); ys = np.array([.165, .30, .48, .66, .80, .866]); G, U = [], []
    for c, n, s in zip(line, out, run):
        t = np.array([n[1], -n[0]]); q = c[None] + n[None] * (r * np.cos(a))[:, None] + t[None] * (r * np.sin(a))[:, None]; g = np.array([lift(q, y) for y in ys]); u = np.stack([np.repeat(ys[:, None], 7, 1), np.repeat((a * r + s)[None], len(ys), 0)], -1); m.grid(g, u, kind="walnut", tint=WALNUT, extra=(s * 3.1 % 9, 0), crease=50)
    pil, pout, prun = even(front(skin + .012), .87)
    for c, n in zip(pil, pout):
        R = np.stack([[n[1], 0, -n[0]], [0, 1, 0], [n[0], 0, n[1]]], 1); at = np.array([c[0], 0, c[1]]); m.add(_pilaster(), at=at, turn=R)
    m.draw([(-.06, 0), (-.012, 0), (-.012, .125), (.022, .130), (.026, .145), (.018, .165), (-.02, .165)], lift(front(skin), 0), kind="stone", tint=STONE, caps=False, crease=30); m.draw([(-.0115, .012), (-.009, .012), (-.009, .110), (-.0115, .110)], lift(front(skin), 0), kind="brass", tint=BRASS, caps=False)
    # foot rail on brackets
    p = lift(front(H + .10, 24, 20, .5), .175)[2:]; m.tube(p, .0225, 12, kind="brass", tint=BRASS); q, n, _ = even(front(H + .10)[3:], 1.05)
    for c, n in zip(q, n): m.tube([(c[0] - n[0] * .17, .10, c[1] - n[1] * .17), (c[0] - n[0] * .10, .105, c[1] - n[1] * .10), (c[0], .153, c[1])], .011, 8, kind="brass", tint=BRASS); m.lathe([(0, -.012), (.022, -.010), (.024, 0), (.022, .010), (0, .012)], 12, at=(c[0], .175, c[1]), turn=rot(0, 90), kind="brass", tint=BRASS)
    # the bartender's side: a worktop of zinc, doors under it, a rail for the bottles used most
    x0, x1 = 10.46, 14.62; z0 = TIP[1] + H - .02; m.box(((x0 + x1) / 2, .885, z0 + .15), (x1 - x0, .03, .30), .006, step=.3, kind="steel", tint=STEEL); m.box(((x0 + x1) / 2, .435, z0 + .1285), (x1 - x0, .87, .237), .006, kind="walnut", tint=DARK, skip="yY")
    for k in range(7): c = x0 + (k + .5) * (x1 - x0) / 7; w = _Plane((c, 0, z0 + .25), (1, 0, 0), (0, 0, 1)); panel(m, w, -(x1 - x0) / 14 + .01, (x1 - x0) / 14 - .01, .10, .80, out=.016, inlay=False, tint=DARK, seed=k); m.lathe([(0, 0), (.008, .002), (.006, .012), (.013, .020), (.011, .028), (0, .031)], 12, at=(c + .2, .5, z0 + .266), turn=rot(0, 90), kind="brass", tint=BRASS)
    b = [(x, TIP[1] + skin) for x in np.linspace(TIP[0], BEND[0], 20)] + [(BEND[0] + (TURN - skin) * math.cos(t), BEND[1] + (TURN - skin) * math.sin(t)) for t in np.radians(np.linspace(-90, 0, 13))[1:]] + [(EASTX_IN, z) for z in np.linspace(BEND[1], N, 6)[1:]]; m.draw([(-.03, 0), (.02, 0), (.02, .10), (0, .11), (0, .985)], lift(np.array(b), 0)[::-1], kind="walnut", tint=DARK, caps=False, crease=30)
def around(m, hole, x0, y0, x1, y1, at, turn, **kw):
    """A flat field with an opening in it: from every point of the opening straight outwards to the field's edge."""
    h = np.r_[hole, hole[:1]]; d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(h, axis=0), axis=1))]; t = np.unique(np.r_[np.linspace(0, d[-1], 97), d]); p = np.stack([np.interp(t, d, h[:, 0]), np.interp(t, d, h[:, 1])], -1); c = np.array([(x0 + x1) / 2, (hole[:, 1].min() + hole[:, 1].max()) / 2]); v = p - c; lim = np.stack([np.where(v[:, 0] > 0, (x1 - c[0]) / np.where(np.abs(v[:, 0]) < 1e-9, 1e-9, v[:, 0]), (x0 - c[0]) / np.where(np.abs(v[:, 0]) < 1e-9, -1e-9, v[:, 0])), np.where(v[:, 1] > 0, (y1 - c[1]) / np.where(np.abs(v[:, 1]) < 1e-9, 1e-9, v[:, 1]), (y0 - c[1]) / np.where(np.abs(v[:, 1]) < 1e-9, -1e-9, v[:, 1]))]).min(0); o = c + v * lim[:, None]; f = lambda q: np.c_[q, np.zeros(len(q))]; rows = np.array([f(o + (p - o) * k) for k in np.linspace(0, 1, 4)]); m.grid(rows if area2(hole) > 0 else rows[:, ::-1], (rows if area2(hole) > 0 else rows[:, ::-1])[..., :2], at=at, turn=turn, **kw)
class _Plane:
    def __init__(self, o, d, n): self.o, self.d, self.n = (np.array(v, float) for v in (o, d, n)); self.turn = np.stack([self.d, [0, 1, 0], self.n], 1)
    at = Wall.at
def _pilaster():
    if "p" not in _made:
        q = Soup(); q.box((0, .516, .006), (.118, .70, .045), .006, kind="walnut", tint=tuple(np.array(WALNUT) * .85), extra=(5, 0), grain=1); q.box((0, .895, .014), (.134, .055, .05), .006, kind="walnut", tint=WALNUT, extra=(6, 0)); q.box((0, .20, .014), (.134, .07, .05), .006, kind="walnut", tint=WALNUT, extra=(6, 0))
        for x in (-.030, 0, .030): q.box((x, .545, .0285), (.0035, .56, .003), .001, kind="brass", tint=BRASS)
        star(q, (0, .895, .0395), None, .024, .006); _made["p"] = q
    return _made["p"]

# ---- back bar
def backbar(m, bottles):
    b = B.BACK; x0, x1 = b["x"]; high, deep = b["high"], b["deep"]; zf = N - deep; mx = b["mirror"]["x"]; front_ = _Plane((x1, 0, zf), (-1, 0, 0), (0, 0, -1))
    m.box(((x0 + x1) / 2, (.10 + high - .04) / 2, N - deep / 2 + .012), (x1 - x0, high - .14, deep - .024), 0, kind="walnut", tint=DARK, skip="YZy"); m.box(((x0 + x1) / 2, .05, N - deep / 2 + .03), (x1 - x0 - .02, .10, deep - .06), 0, kind="stone", tint=STONE, skip="yYZ")
    n = 9; L = x1 - x0
    for k in range(n):
        a, c = L * k / n + .006, L * (k + 1) / n - .006
        if k in (0, 4, 8):
            for y0, y1 in ((.11, .36), (.37, .62), (.63, .875)): panel(m, front_, a, c, y0, y1, out=.012, tint=WALNUT, seed=k + y0, frame=.035, sunk=.010, inlay=False); s = (a + c) / 2; m.tube([front_.at(s - .06, (y0 + y1) / 2, .012), front_.at(s - .055, (y0 + y1) / 2, .036), front_.at(s + .055, (y0 + y1) / 2, .036), front_.at(s + .06, (y0 + y1) / 2, .012)], .005, 8, kind="brass", tint=BRASS)
        else: panel(m, front_, a, c, .11, .875, out=.012, tint=WALNUT, seed=k * 1.7, frame=.055); s = c - .035 if k % 2 else a + .035; m.lathe([(0, 0), (.009, .002), (.006, .012), (.014, .022), (.011, .030), (0, .033)], 12, at=front_.at(s, .52, .012), turn=rot(180, 90), kind="brass", tint=BRASS)
    m.box(((x0 + x1) / 2, high - .02, N - deep / 2 - .012), (x1 - x0 + .03, .04, deep + .03), .008, step=.2, kind="stone", tint=STONE, skip="Z"); m.box(((x0 + x1) / 2, high - .046, zf - .010), (x1 - x0 + .01, .012, .012), .003, kind="brass", tint=BRASS)
    # four pilasters, a frieze across them, the arch of the mirror between
    top = 2.84; zb = N - .012
    for x in (x0 + .06, b["bays"][0][1] + .06, b["bays"][1][0] - .06, x1 - .06):
        m.box((x, (high + top) / 2, N - .165), (.12, top - high, .33), .006, kind="walnut", tint=WALNUT, extra=(x, 0), skip="yYZ", grain=1, step=.4)
        for q in (-.032, -.011, .011, .032): m.box((x + q, (high + top) / 2 + .02, N - .331), (.009, top - high - .42, .006), .002, kind="walnut", tint=DARK)
        m.box((x, high + .075, N - .175), (.142, .15, .35), .006, kind="walnut", tint=WALNUT, extra=(x + 3, 0), skip="yZ"); m.box((x, top - .06, N - .178), (.15, .12, .356), .006, kind="walnut", tint=WALNUT, extra=(x + 4, 0), skip="YZ"); m.box((x, top - .135, N - .178), (.152, .012, .358), .003, kind="brass", tint=BRASS, skip="Z"); star(m, (x, top - .06, N - .357), rot(180), .044, .010); m.box((x, high + .155, N - .176), (.146, .010, .354), .003, kind="brass", tint=BRASS, skip="Z")
    y1 = 3.42; m.box(((x0 + x1) / 2, (top + y1) / 2, N - .15), (x1 - x0, y1 - top, .30), 0, step=.22, kind="walnut", tint=(.006, .030, .022), skip="yYZ", extra=(8, 0)); fr = _Plane((x1, 0, N - .30), (-1, 0, 0), (0, 0, -1)); p = [fr.at(s, 0) for s in np.linspace(L, 0, 24)]
    m.draw([(0, top - .002), (.07, top - .002), (.075, top + .010), (.055, top + .022), (.045, top + .045), (.02, top + .055), (0, top + .055)], p, kind="walnut", tint=WALNUT, extra=(2, 0)); m.draw([(0, top + .055), (.012, top + .056), (.012, top + .064), (0, top + .066)], p, kind="brass", tint=BRASS); m.draw([(0, y1 - .07), (.012, y1 - .069), (.012, y1 - .061), (0, y1 - .06)], p, kind="brass", tint=BRASS)
    m.draw([(0, y1 - .06), (.03, y1 - .055), (.05, y1 - .03), (.09, y1 - .012), (.10, y1), (.10, y1 + .02), (0, y1 + .02)], p, kind="walnut", tint=WALNUT, extra=(4, 0)); m.flat((x0, top - .001, N - .30), (x1 - x0, 0, 0), (0, 0, .30), step=.2, kind="walnut", tint=DARK)
    # the lit walls of the two bays, their shelves of glass with an edge of brass
    for a, c in b["bays"]:
        y0, h = high, top - high; m.flat((c, y0, zb), (a - c, 0, 0), (0, h, 0), step=.10, kind="lamp", tint=(1., .66, .34), extra=(1, 0)); P = m.P[-1]; f = ((P[..., 1] - .90) / .40) % 1.; m.W[-1][..., 0] = .20 * (.42 + 1.05 * np.exp(-f * 3.4) + .18 * np.exp(-(1 - f) * 9))
        for y in b["shelves"]: m.box(((a + c) / 2, y - .006, N - .012 - b["shelf"] / 2), (c - a, .012, b["shelf"]), .002, step=.2, kind="ice", tint=(.10, .13, .135), extra=(1.1, 0), skip="Z"); m.box(((a + c) / 2, y - .006, N - .012 - b["shelf"] - .004), (c - a, .016, .008), .002, kind="brass", tint=BRASS)
    # the mirror: an arch in a frame of walnut and brass, a star for its keystone
    q = b["mirror"]; o = np.array([mx, 0, N - .05]); R = rot(180); a = arch(q["half"], q["foot"], q["spring"], q["rise"], 30); m.slab(a, .02, at=o, turn=R, kind="mirror", tint=(.80, .82, .80), back=False)
    for d0, d1, z, kind, tint in ((-.012, .012, .030, "brass", BRASS), (.012, .075, .045, "walnut", WALNUT), (.075, .088, .038, "brass", BRASS)):
        i, u = grow(a, d0), grow(a, d1); c = lambda r, h: np.c_[r, np.full(len(r), h)]; i, u = np.r_[i, i[:1]], np.r_[u, u[:1]]; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(u, axis=0), axis=1))]; G = np.stack([c(u, 0), c(u, z - .006), c(u + (i - u) * .12, z), c(i + (u - i) * .12, z), c(i, z - .006), c(i, 0)], 1); m.grid(G[::-1], np.stack([np.repeat(run[:, None], 6, 1), np.repeat(np.linspace(0, .08, 6)[None], len(run), 0)], -1)[::-1], at=o, turn=R, kind=kind, tint=tint, extra=(3, 0), crease=30)
    # what is left between arch and pilasters: paper and shadow
    xa, xb = b["bays"][0][1] + .12, b["bays"][1][0] - .12; around(m, grow(a, .02), xa - mx, high, xb - mx, top, (mx, 0, N - .049), rot(180), kind="paper", tint=PAPER); star(m, (mx, q["spring"] + q["rise"] + .045, N - .10), rot(180), .075, .022)
    # a low step before the mirror, lit through, for the best bottles
    m.box((mx, high + .03, N - .16), (1.9, .06, .20), .004, step=.2, kind="ice", tint=(.10, .13, .135), extra=(4.6, 0), skip="yZ"); m.box((mx, high + .062, N - .262), (1.9, .006, .006), .001, kind="brass", tint=BRASS)

def glassrack(m, glass):
    """Brass rails over the worktop, wine glasses and coupes upside down in them."""
    for x0, x1 in ((10.35, 11.75), (12.75, 14.15)):
        y = 2.16; z = 2.03
        for k in range(5): m.tube([(x0, y, z - .16 + k * .08), (x1, y, z - .16 + k * .08)], .0055, 6, kind="brass", tint=BRASS)
        for x in (x0, (x0 + x1) / 2, x1): m.tube([(x, y + .004, z - .19), (x, y + .004, z + .19)], .007, 6, kind="brass", tint=BRASS)
        for x in (x0 + .05, x1 - .05): m.tube([(x, y, z), (x, B.BEAM, z)], .007, 8, kind="brass", tint=BRASS); m.lathe([(.0, 0), (.03, -.002), (.034, -.014), (.008, -.022)][::-1], 14, at=(x, CEIL, z), kind="brass", tint=BRASS)
        n = int((x1 - x0) / .098)
        for k in range(n):
            for j, dz in enumerate((-.12, -.04, .04, .12)):
                if (k * 7 + j * 3) % 11 == 0: continue
                stem(glass, (x0 + .05 + k * .098, y - .002, z + dz), ("coupe", "wine", "flute")[(k // 5 + j // 2) % 3])
def stem(g, at, form, up=False):
    """A stemmed glass, hanging by its foot (or standing)."""
    key = ("g", form)
    if key not in _made:
        q = Soup(); bowl = {"coupe": [(.004, .070), (.006, .074), (.030, .084), (.044, .102), (.047, .122)], "wine": [(.004, .068), (.007, .073), (.026, .086), (.034, .108), (.032, .134), (.027, .152)], "flute": [(.004, .060), (.007, .066), (.015, .090), (.020, .120), (.021, .150), (.019, .170)]}[form]
        q.lathe([(.034, 0), (.034, .0018), (.012, .004), (.004, .010), (.0034, .035)] + bowl, 14, kind="glass", tint=(.93, .97, .98), extra=(0, -10)); _made[key] = q
    g.add(_made[key], at=at, turn=None if up else rot(0, 180))

# ---- lamps
def pendant(m, x, y, z, r=.155, kind="counter"):
    """A dome of bottle green enamel on a brass rod, white inside, a globe of milk glass in it."""
    line = [(r, 0), (r * .985, .012), (r * .93, .045), (r * .78, .080), (r * .52, .105), (r * .26, .118), (.030, .124)]; m.lathe(line, 30, at=(x, y, z), kind="china", tint=(.008, .055, .034)); m.lathe([(a - .004, b - .002) for a, b in line][::-1], 30, at=(x, y, z), kind="china", tint=(.80, .74, .62)); m.lathe([(r - .003, -.004), (r + .005, -.002), (r + .005, .006), (r - .003, .008)], 30, at=(x, y, z), kind="brass", tint=BRASS)
    m.lathe([(.030, .118), (.036, .124), (.034, .140), (.018, .150), (.016, .178), (.007, .186)], 16, at=(x, y, z), kind="brass", tint=BRASS); m.tube([(x, y + .18, z), (x, B.BEAM + .22, z)], .0055, 8, kind="brass", tint=BRASS); m.lathe([(.008, -.05), (.020, -.040), (.045, -.012), (.048, 0)], 16, at=(x, CEIL, z), kind="brass", tint=BRASS); a = np.radians(np.linspace(-90, 90, 9)); m.lathe([(max(1e-4, .046 * math.cos(t)), .050 + .046 * math.sin(t)) for t in a], 18, at=(x, y, z), kind="lamp", tint=(1., .80, .54), extra=(1.9, 0))
def sconce(m, w, s, y):
    o = w.at(s, y); m.lathe([(0, 0), (.045, .001), (.050, .008), (.030, .016), (.012, .022)], 18, at=o, turn=w.turn @ rot(0, 90), kind="brass", tint=BRASS); p = [w.at(s, y + a, b) for a, b in ((0, .02), (-.02, .06), (-.01, .10), (.02, .11))]; m.tube(smooth(p, 5), .006, 8, kind="brass", tint=BRASS); c = w.at(s, y + .02, .11); m.lathe([(.012, 0), (.030, .004), (.034, .016)], 16, at=c, kind="brass", tint=BRASS); m.lathe([(.030, .012), (.046, .040), (.050, .075), (.040, .115), (.028, .135)], 18, at=c, kind="lamp", tint=(1., .62, .30), extra=(1.15, 0))
def lamps(m):
    for name, x, y, z, *_ in B.lamps:
        if name in ("passage", "candle"): continue
        if name in ("pendant", "shade over a table"): pendant(m, x, y - .03, z, .155 if name == "pendant" else .175)
        elif name == "sconce": w = WALLS["south"] if z < S + .3 else WALLS["east"] if x > E - .3 else WALLS["west"]; sconce(m, w, w.s(x if w.name == "south" else z), y - .08)

# ---- seats and tables
def stool(m, x, z, f, high=.74):
    m.lathe([(0, 0), (.200, 0), (.205, .008), (.196, .018), (.120, .034), (.050, .052), (.034, .075), (.028, .12)], 28, at=(x, 0, z), kind="brass", tint=BRASS); m.lathe([(.026, .11), (.030, .16), (.024, .24), (.020, .40), (.026, .52), (.040, .60), (.10, .655), (.155, .668)], 20, at=(x, 0, z), kind="walnut", tint=WALNUT, extra=(x, 0)); a = np.linspace(0, 2 * np.pi, 25)[:-1]; m.tube(np.c_[x + .135 * np.cos(a), np.full(24, .255), z + .135 * np.sin(a)], .010, 8, closed=True, kind="brass", tint=BRASS)
    for k in range(4): t = k * np.pi / 2 + .4; m.tube([(x + .02 * math.cos(t), .255, z + .02 * math.sin(t)), (x + .13 * math.cos(t), .255, z + .13 * math.sin(t))], .007, 6, kind="brass", tint=BRASS)
    m.lathe([(.150, .664), (.176, .668), (.180, .690), (.176, .700)], 30, at=(x, 0, z), kind="brass", tint=BRASS); m.lathe([(.172, .698), (.186, .712), (.184, .732), (.160, .752), (.090, .764), (.012, .757), (0, .755)], 30, at=(x, 0, z), kind="velvet", tint=WINE); m.lathe([(0, .762), (.010, .762), (.012, .757)][::-1], 10, at=(x, 0, z), kind="brass", tint=BRASS)
def table(m, t):
    x, z, r = t["x"], t["z"], t["r"]; m.lathe([(0, .735), (r - .01, .735), (r, .741), (r + .002, .750), (r, .759), (r - .008, .764)], 40, at=(x, 0, z), kind="brass", tint=BRASS)
    for r0, r1 in ((0, r * .5), (r * .5, r - .008)): a = np.linspace(0, 2 * np.pi, 41); G = np.stack([np.stack([x + q * np.sin(a), np.full(41, .764), z + q * np.cos(a)], -1) for q in (r1, (r0 + r1) / 2, max(r0, 1e-4))]); m.grid(G, G[..., [0, 2]], kind="stone", tint=(.045, .012, .014) if r0 else STONE)
    m.lathe([(0, 0), (.215, 0), (.220, .010), (.205, .022), (.120, .040), (.055, .070), (.040, .12), (.032, .30), (.040, .52), (.055, .62), (.11, .70), (.16, .735)], 28, at=(x, 0, z), kind="iron", tint=IRON); m.lathe([(.036, .40), (.046, .405), (.046, .425), (.036, .43)], 20, at=(x, 0, z), kind="brass", tint=BRASS)
def chair(m, x, z, f):
    """A low tub chair: walnut frame, velvet seat, a curved back with a brass rail."""
    if "chair" not in _made:
        q = Soup(); q.lathe([(0, .33), (.215, .33), (.225, .345), (.225, .385), (.215, .40)], 26, kind="walnut", tint=WALNUT); q.lathe([(.212, .398), (.224, .415), (.222, .445), (.195, .468), (.10, .480), (0, .478)], 26, kind="velvet", tint=WINE)
        for sx in (-1, 1):
            for sz, spread in ((1, .15), (-1, .16)): q.tube([(sx * spread * 1.22, 0, sz * spread * 1.22), (sx * spread, .34, sz * spread)], .016, 8, radii=[.011, .018], kind="walnut", tint=WALNUT)
        a = np.radians(np.linspace(105, 255, 17)); o = np.stack([np.sin(a), np.cos(a)], -1)
        def ring(r, y, dip=0): return np.stack([np.stack([o[:, 0] * r, np.full(17, y) - dip * np.abs(np.linspace(-1, 1, 17)) ** 3, o[:, 1] * r], -1)])[0]
        inner = np.stack([ring(.200, .47), ring(.212, .60, .02), ring(.226, .74, .08), ring(.236, .85, .16), ring(.244, .885, .17), ring(.258, .885, .17), ring(.262, .85, .16), ring(.248, .60, .02), ring(.236, .40), ring(.200, .40), ring(.200, .47)]); q.grid(inner[:, ::-1], np.stack([np.repeat(np.linspace(0, 1, 11)[:, None], 17, 1), np.repeat((a * .23)[None], 11, 0)], -1)[:, ::-1], kind="velvet", tint=WINE); q.tube(ring(.251, .890, .17), .013, 8, kind="walnut", tint=WALNUT); _made["chair"] = q
    m.add(_made["chair"], at=(x, 0, z), turn=rot(f))
def bench(m):
    b = B.BENCH; x0, x1 = b["x"]; z0, z1 = b["z"]; L = x1 - x0; m.box(((x0 + x1) / 2, .15, (z0 + z1) / 2 - .02), (L, .30, z1 - z0 - .08), .006, kind="walnut", tint=DARK, skip="y"); m.box(((x0 + x1) / 2, .315, (z0 + z1) / 2), (L, .035, z1 - z0), .006, kind="walnut", tint=WALNUT); m.box(((x0 + x1) / 2, .30, z1 + .001), (L, .008, .006), .001, kind="brass", tint=BRASS)
    # seat and back: buttoned velvet
    def quilt(o, ax, ay, lx, ly, n, thick, cell):
        nu, nv = int(lx / .035), int(ly / .035); u, v = np.meshgrid(np.linspace(0, lx, nu + 1), np.linspace(0, ly, nv + 1)); p, q = u / cell, v / cell; d = lambda a, b: np.hypot((a - np.round(a)), (b - np.round(b))); near = np.minimum(d(p, q), d(p + .5, q + .5)); edge = np.minimum(np.minimum(u, lx - u), np.minimum(v, ly - v)); h = thick * (1 - np.exp(-edge / .025)) * (.55 + .45 * np.clip(near * 2.4, 0, 1) ** .6); P = np.asarray(o, float) + u[..., None] * ax + v[..., None] * ay + h[..., None] * n; m.grid(P, np.stack([u, v], -1), kind="velvet", tint=WINE, crease=80)
    ex, ey, ez = np.eye(3); quilt((x0 + .01, .33, z1), ex, -ez, L - .02, z1 - z0 - .12, ey, .14, .17); back = np.array([0, .97, -.24]) / math.hypot(.97, .24); quilt((x0 + .01, .46, S + .235), ex, back, L - .02, .66, np.cross(ex, back), .055, .17); m.box(((x0 + x1) / 2, 1.125, S + .045), (L + .04, .05, .09), .01, kind="walnut", tint=WALNUT); m.box(((x0 + x1) / 2, .75, S + .035), (L, .72, .06), 0, kind="walnut", tint=DARK, skip="z")
    for x in (x0 - .02, x1 + .02): m.box((x, .40, (z0 + z1) / 2), (.05, .80, z1 - z0 + .02), .012, kind="walnut", tint=WALNUT, grain=1)

def hearth(m):
    h = B.HEARTH; x, H, D = h["x"], h["half"], h["deep"]; mw, mh = h["mouth"]; z1 = S + D; w = _Plane((x, 0, z1), (1, 0, 0), (0, 0, 1)); m.box((x, .035, S + h["step"][1] / 2), (2 * h["step"][0], .07, h["step"][1]), .010, step=.2, kind="stone", tint=STONE, skip="yz"); m.draw([(0, .020), (.004, .020), (.004, .050), (0, .050)], [(x + h["step"][0], 0, z1 - .4), (x + h["step"][0], 0, S + h["step"][1]), (x - h["step"][0], 0, S + h["step"][1]), (x - h["step"][0], 0, z1 - .4)][::-1], kind="brass", tint=BRASS, caps=False)
    # tiled face with an arched mouth; brass round it; brick within
    a = arch(mw, .07, .07 + mh - mw * .62, mw * .62, 18); around(m, grow(a, .02), -H + .12, .07, H - .12, 1.08, (x, 0, z1 - .06), None, kind="tile", tint=GREEN); i, u = grow(a, -.004), grow(a, .040); c = lambda r, q: np.c_[r, np.full(len(r), q)]; i, u = np.r_[i[1:], i[:1]], np.r_[u[1:], u[:1]]; G = np.stack([c(u, 0), c(u, .022), c(u + (i - u) * .25, .034), c(i + (u - i) * .2, .030), c(i, .018), c(i, -.05)], 1); m.grid(G[::-1], np.zeros(G.shape[:2] + (2,)), at=(x, 0, z1 - .06), kind="brass", tint=BRASS, crease=30)
    r = np.r_[a[1:], a[:1]]; back = np.array(r) * [.72, .86] + [0, .02]; G = np.stack([c(r, z1 - .10 - 0), c(back, S + .10)], 0); G = np.concatenate([G[:1] * (1 - t) + G[1:] * t for t in np.linspace(0, 1, 5)]); G[..., 0] += x; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(r, axis=0), axis=1))]; m.grid(G, np.stack([np.repeat(run[None], 5, 0), np.repeat(np.linspace(0, .36, 5)[:, None], len(run), 1)], -1), kind="brick", tint=(.16, .055, .032)); q = np.c_[back[:, 0] + x, back[:, 1], np.full(len(back), S + .101)]; m.fan(np.r_[q[-1:], q[:-1]], uv=np.r_[back[-1:], back[:-1]], kind="brick", tint=(.12, .040, .026)); m.flat((x - mw, .072, z1 - .02), (2 * mw, 0, 0), (0, 0, -.40), step=.1, kind="brick", tint=(.10, .036, .025))
    for sx in (-1, 1): m.box((x + sx * (H - .06), .575, S + D / 2), (.12, 1.01, D), .008, kind="walnut", tint=WALNUT, grain=1, skip="yz", step=.3); m.box((x + sx * (H - .06), .575, z1 + .004), (.07, .80, .012), .003, kind="walnut", tint=DARK, grain=1); star(m, (x + sx * (H - .06), 1.02, z1 + .002), None, .036, .009)
    m.box((x, 1.13, S + D / 2 + .005), (2 * H + .02, .10, D + .01), .006, kind="walnut", tint=WALNUT, skip="z"); m.draw([(0, 1.17), (.02, 1.175), (.035, 1.195), (.075, 1.205), (.08, 1.215), (.08, 1.245), (.074, 1.25), (0, 1.25)], [(x - H, 0, S), (x - H, 0, z1), (x + H, 0, z1), (x + H, 0, S)][::-1], kind="walnut", tint=WALNUT, extra=(2, 0)); m.flat((x - H, 1.25, z1), (2 * H, 0, 0), (0, 0, -D), step=.2, kind="walnut", tint=WALNUT)
    bw = _Plane((x, 0, S + .30), (1, 0, 0), (0, 0, 1)); m.box((x, (1.25 + CEIL) / 2, S + .15), (2 * H - .2, CEIL - 1.25, .30), .004, step=.2, kind="paper", tint=PAPER, skip="yYz")
    # logs and embers
    for k, (px, py, pz, yaw, roll, L, r) in enumerate(((-.02, .135, .22, 84, 0, .56, .052), (.03, .128, .33, 96, 2, .50, .046), (.02, .215, .27, 72, 5, .46, .044), (-.10, .27, .25, 118, -16, .36, .036))): m.lathe([(0, -L / 2), (r * .96, -L / 2), (r, -L / 2 + .01), (r * .94, 0), (r, L / 2 - .01), (r * .96, L / 2), (0, L / 2)], 12, at=(x + px, py, S + pz - .02), turn=rot(yaw) @ rot(90 + roll), kind="ember", tint=(1, 1, 1), extra=(.75 - .12 * k, 0))
    rng = np.random.default_rng(4)
    for k in range(46): r = .012 + .022 * rng.random(); m.lathe([(0, -r * .7), (r, -r * .2), (r * .9, r * .3), (0, r * .7)], 6, at=(x + (rng.random() - .5) * .62, .082 + .02 * rng.random(), S + .12 + .28 * rng.random()), turn=rot(rng.random() * 360, rng.random() * 60), kind="ember", tint=(1, 1, 1), extra=(1.0 + .5 * rng.random(), 0), crease=20)
    for sx in (-1, 1): m.tube([(x + sx * .26, .075, S + .44), (x + sx * .26, .20, S + .45), (x + sx * .26, .30, S + .45)], .011, 8, kind="iron", tint=IRON); m.lathe([(0, -.026), (.020, -.014), (.026, 0), (.020, .016), (0, .028)], 14, at=(x + sx * .26, .325, S + .45), kind="brass", tint=BRASS); m.tube([(x + sx * .26, .09, S + .44), (x + sx * .26, .09, S + .14)], .010, 6, kind="iron", tint=IRON)

REVEAL = B.WALL * .55  # as deep as a casing lines its opening: there the passage's own paper and ceiling end
def _papered(m, q, L, high):
    """The passage's paper over its wainscot, and the wainscot's ledge and ends (24 mm between panel and paper) closed."""
    a = REVEAL if q.d[0] < 0 else 0; m.flat(q.at(a, WAINSCOT), q.d * (L - REVEAL), (0, high - WAINSCOT, 0), step=.15, uv=(a, WAINSCOT, a + L - REVEAL, high), kind="paper", tint=PAPER)
    m.flat(q.at(0, WAINSCOT, .024), q.d * L, -q.n * .024, step=.58, kind="walnut", tint=WALNUT)
    m.flat(q.at(0, 0, 0), q.n * .024, (0, WAINSCOT, 0), kind="walnut", tint=WALNUT); m.flat(q.at(L, 0, .024), -q.n * .024, (0, WAINSCOT, 0), kind="walnut", tint=WALNUT)
def passage(m):
    p, w = B.PASSAGE, WALLS["west"]; x0, x1 = p["x"]; z0, z1 = p["z"]; zc = (z0 + z1) / 2; m.flat((x0 - .06, 0, z0), (0, 0, z1 - z0), (x1 - x0 + .06, 0, 0), step=.15, kind="oak", tint=(.23, .105, .044), extra=(1, 0))
    m.flat((x0 - .30, .010, zc - .62), (0, 0, 1.24), (x1 - x0 + 1.5, 0, 0), step=.12, kind="rug", tint=(.17, .010, .020)); U = m.U[-1].copy(); m.W[-1][..., 0] = U[..., 0] / 1.24; m.W[-1][..., 1] = 1.24; m.U[-1] = np.stack([U[..., 1], U[..., 0]], -1)
    for z, n in ((z0, 1), (z1, -1)): q = _Plane((x0 if n > 0 else x1, 0, z), (n, 0, 0), (0, 0, n)); L = x1 - x0; [panel(m, q, L * k / 2, L * (k + 1) / 2, .0, WAINSCOT, seed=k + z, frame=.05) for k in range(2)]; _papered(m, q, L, p["high"])
    m.flat((x0, p["high"], z0), (x1 - REVEAL - x0, 0, 0), (0, 0, z1 - z0), step=.2, kind="walnut", tint=DARK)

# ---- doors, stuffs, green
def leaf(wide, high, front, back, seed=0.):
    """One wing of a door, its hinge at nothing, running along x: walnut, a tall frosted pane with rays of brass, a plate and a bar to push. The same from both sides."""
    q = Soup(); t = .022; st, low = .105, .62
    for x in (st / 2, wide - st / 2): q.box((x, high / 2, 0), (st, high, 2 * t), .005, kind="walnut", tint=WALNUT, extra=(seed + x, 0), grain=1, step=.4)
    for y, h in ((.10, .20), (low + .05, .10), (high - .07, .14)): q.box((wide / 2, y, 0), (wide - 2 * st, h, 2 * t - .002), .005, kind="walnut", tint=WALNUT, extra=(seed + y, 0), grain=0)
    for n in (1, -1): w = _Plane((0 if n > 0 else wide, 0, 0), (n, 0, 0), (0, 0, n)); panel(q, w, st - .02, wide - st + .02, .18, low + .02, out=.014, seed=seed + n, frame=.03, sunk=.008); y0, y1 = low + .10, high - .14; q.flat(w.at(st, y0, .004), w.d * (wide - 2 * st), (0, y1 - y0, 0), step=.15, kind="pane"); W, U = q.W[-1], q.U[-1]; W[..., 0] = U[..., 1] / (y1 - y0); W[..., 1] = front if n > 0 else back; c = w.at(wide / 2, y0, .010); H = y1 - y0; hw = wide / 2 - st; [q.tube([c, c + w.d * math.sin(a) * min(hw / max(abs(math.sin(a)), 1e-6), H / max(math.cos(a), 1e-6)) + np.array([0, 1, 0]) * math.cos(a) * min(hw / max(abs(math.sin(a)), 1e-6), H / max(math.cos(a), 1e-6))], .005, 6, kind="brass", tint=BRASS) for a in np.radians((-52, -26, -11, 0, 11, 26, 52))]; a = arc(0, 0, .17, 0, 180, 14); q.tube([c + w.d * x + np.array([0, y, 0]) for x, y in a], .005, 6, kind="brass", tint=BRASS); star(q, w.at(wide / 2, y0 + .01, .012), w.turn, .075, .010); s = wide - .052; q.box(w.at(s if n > 0 else wide - s, 1.10, t + .002), (.055, .34, .004), .002, turn=w.turn, kind="brass", tint=BRASS); x = s if n > 0 else wide - s; q.tube([w.at(x, .98, t), w.at(x, .985, t + .045), w.at(x, 1.215, t + .045), w.at(x, 1.22, t)], .009, 8, kind="brass", tint=BRASS); q.box(w.at(wide / 2, .10, t + .001), (wide - .05, .15, .003), .001, turn=w.turn, kind="brass", tint=BRASS)
    return q
# where the wings hang: name, hinge (x, z), turn when shut (x of the wing points that way), which way it opens
def wings():
    p, d = B.PASSAGE, B.STREET; x = W - .09; X = E + .09; a = (p["z"][1] - p["z"][0]) / 2; b = (d["z"][1] - d["z"][0]) / 2; return [["passage north", x, p["z"][1], 90, -1, a, p["high"], 1, 1], ["passage south", x, p["z"][0], -90, 1, a, p["high"], 1, 1], ["street north", X, d["z"][1], 90, 1, b, d["high"], 2, 0], ["street south", X, d["z"][0], -90, -1, b, d["high"], 0, 2]]
def doors_shut(m, ajar=0.):
    """`ajar`: how far the hall's door stands open (for stills)."""
    for n, x, z, t, o, wide, high, g0, g1 in wings(): m.add(leaf(wide - .004, high - .012, g0, g1, seed=len(n)), at=(x, .006, z), turn=rot(t + o * 96 * (ajar if n.startswith("passage") else 0)))
def cloth(m, w, s0, s1, y0, y1, out=.075, folds=5, tie=None):
    """A curtain in folds; drawn in at the height `tie` towards its left or right edge."""
    n, k = folds * 7, 8; u, v = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, k + 1)); y = y0 + (y1 - y0) * v; pinch = np.zeros_like(v) if tie is None else np.exp(-((y - tie[0]) / .28) ** 2) * .55; side = 0 if tie is None or tie[1] < 0 else 1; s = s0 + (s1 - s0) * (u + (side - u) * pinch); deep = .026 * (1 - .4 * pinch) * np.sin(u * folds * 2 * np.pi + .6 * np.sin(v * 3)); P = w.o + w.d * s[..., None] + np.array([0, 1, 0]) * y[..., None] + w.n * (out + deep)[..., None]; m.grid(P, np.stack([s, y], -1), kind="velvet", tint=WINE, crease=80); m.grid(P[:, ::-1] - w.n * .002, np.stack([s, y], -1)[:, ::-1], kind="velvet", tint=WINE, crease=80)
    if tie is not None: a, b = (s0, s0 + (s1 - s0) * .47) if side == 0 else (s1 - (s1 - s0) * .47, s1); m.tube(smooth([w.at(a - .012, tie[0] + .02, out), w.at(a + .01, tie[0], out + .055), w.at(b, tie[0] - .01, out + .05), w.at(b + .012, tie[0], out)], 5), .010, 8, kind="brass", tint=BRASS)
def drapes(m):
    for name in ("east", "south"):
        w = WALLS[name]
        for s, h, sill, sp in windows(name):
            if name == "east" and s > 8.2: continue
            top = sp + h + .17; y0 = sill - .02; m.tube([w.at(s - h - .24, top, .085), w.at(s + h + .24, top, .085)], .011, 10, kind="brass", tint=BRASS)
            for e in (-1, 1): m.lathe([(0, -.022), (.020, -.010), (.022, 0), (.016, .016), (0, .026)], 12, at=w.at(s + e * (h + .25), top, .085), kind="brass", tint=BRASS); a, b = sorted((s + e * (h + .215), s + e * (h - .055))); cloth(m, w, a, b, y0, top - .008, tie=(sill + .42, e), folds=4)
def garland(m, path, r=.062, seed=1, lights=.23, dense=78):
    """Fir as the hall's own garlands have it: many small leaves in three greens, among them bulbs and berries."""
    p = np.asarray(path, float); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; L = d[-1]; rng = np.random.default_rng(seed); n = int(L * dense); at = lambda t: np.stack([np.interp(t, d, p[:, k]) for k in range(3)], -1); t = np.sort(rng.random(n)) * L; c = at(t); f = at(np.minimum(t + .02, L)) - at(np.maximum(t - .02, 0)); f /= np.linalg.norm(f, axis=1)[:, None]; g = ((.020, .125, .050), (.040, .190, .080), (.10, .27, .15))
    for k in range(n): v = rng.normal(size=3); v -= f[k] * (v @ f[k]); v /= np.linalg.norm(v); a = f[k] * rng.uniform(.2, .8) * rng.choice((-1, 1)) + v; a /= np.linalg.norm(a); b = np.cross(a, f[k]); b /= np.linalg.norm(b) + 1e-9; e = np.cross(a, b); l, h = r * rng.uniform(1.0, 1.5), r * rng.uniform(.15, .23); o = c[k] + v * r * .18; q = [o, o + a * l * .45 + b * h, o + a * l * .45 + e * h, o + a * l * .45 - b * h, o + a * l * .45 - e * h, o + a * l]; T = [[q[0], q[1 + i], q[1 + (i + 1) % 4]] for i in range(4)] + [[q[5], q[1 + (i + 1) % 4], q[1 + i]] for i in range(4)]; T = np.array(T); c0 = T.mean((0, 1)); flip = np.einsum("ij,ij->i", np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), T.mean(1) - c0) < 0; T[flip] = T[flip][:, ::-1]; m.tris(T, kind="fruit", tint=g[k % 3], smooth=False)
    from goods import bulb, fruit
    for k in range(int(L / lights)): a = rng.random() * 6.28; o = at((k + .5) * lights) + np.array([math.cos(a), -.4, math.sin(a)]) * r * .75; bulb(m, o, .0125, [(1., .60, .26), (1., .30, .12), (1., .72, .40), (.95, .62, .30)][k % 4], 1.7)
    for k in range(int(L / .5)): a = rng.random() * 6.28; o = at(rng.random() * L) + np.array([math.cos(a), .1, math.sin(a)]) * r * .7; m.lathe([(0, -.013), (.011, -.007), (.013, 0), (.011, .007), (0, .013)], 8, at=o, kind="china", tint=(.42, .012, .022))
def swag(a, b, dip, n=14): t = np.linspace(0, 1, n)[:, None]; p = np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t; p[:, 1] -= dip * 4 * (t * (1 - t))[:, 0]; return p
def green(m):
    h = B.HEARTH; x, z = h["x"], S + h["deep"]; garland(m, swag((x - .82, 1.27, z + .02), (x, 1.27, z + .055), .10), seed=1); garland(m, swag((x, 1.27, z + .055), (x + .82, 1.27, z + .02), .10), seed=2); a = np.linspace(0, 2 * np.pi, 30); o = np.array((x, 2.06, S + .345)); garland(m, np.stack([o[0] + .27 * np.cos(a), o[1] + .27 * np.sin(a), np.full(30, o[2])], -1), r=.085, seed=3, dense=130, lights=.17); star(m, o + (0, 0, .03), None, .15, .022)
    w = WALLS["west"]; s, hw, high = doors("west")[0]; garland(m, np.concatenate([swag(w.at(s - hw - .14, high - .30, .07), w.at(s - hw - .05, high + .16, .07), 0, 5), swag(w.at(s - hw - .05, high + .16, .07), w.at(s, high + .14, .08), .10), swag(w.at(s, high + .14, .08), w.at(s + hw + .05, high + .16, .07), .10), swag(w.at(s + hw + .05, high + .16, .07), w.at(s + hw + .14, high - .30, .07), 0, 5)]), seed=4)
    w = WALLS["east"]; s, hw, high = doors("east")[0]; garland(m, np.concatenate([swag(w.at(s - hw - .05, high + .16, .07), w.at(s, high + .15, .08), .10), swag(w.at(s, high + .15, .08), w.at(s + hw + .05, high + .16, .07), .10)]), seed=5)
def flames(m):
    """Stand-ins for the fire, for stills only: in the game the estate's own fire burns here."""
    x, z = B.HEARTH["x"], S + .27
    for k, (dx, dz, h, r) in enumerate(((-.16, 0, .26, .055), (-.05, .05, .40, .075), (.07, .02, .34, .070), (.17, .04, .22, .050), (.01, -.06, .30, .060))): t = np.linspace(0, 1, 9); m.lathe([(max(1e-4, r * math.sin(math.pi * min(1, v ** .62)) * (1 - v * .3)), .16 + h * v) for v in t], 10, at=(x + dx, 0, z + dz), turn=rot(0, 0, 5 * math.sin(k * 2.1)), kind="bulb", tint=(1., .36, .06), extra=(1.25, 0), crease=80); m.lathe([(max(1e-4, r * .5 * math.sin(math.pi * min(1, v ** .62))), .17 + h * .62 * v) for v in t], 8, at=(x + dx, 0, z + dz + .05), kind="bulb", tint=(1., .72, .28), extra=(1.5, 0), crease=80)

def portal(m):
    """The doorway as one sees it from the hall: jambs and a lintel of walnut between the glass wall's posts, a line of brass, over it a small sign."""
    o, p = B.OPENING, B.PASSAGE; z0, z1 = o["z"]; a0, a1 = p["z"]; high = o["y"][1]; x0, x1 = 7.29, 7.60; xc = (x0 + x1) / 2; zc = (z0 + z1) / 2
    # the jambs stand 12 mm proud of the passage's paper and cover its edge: never two faces in one plane; the lintel ends at them
    a0, a1 = a0 + .012, a1 - .012
    for a, b, s in ((z0, a0, 1), (a1, z1, -1)): m.box((xc, high / 2, (a + b) / 2), (x1 - x0, high, b - a), .008, kind="walnut", tint=WALNUT, grain=1, step=.4, skip="y"); m.box((x0 - .006, high / 2 + .06, (a + b) / 2), (.014, high - .34, .062), .003, kind="walnut", tint=DARK, grain=1); m.box((x0 - .004, high / 2, b if s > 0 else a), (.012, high - .02, .010), .002, kind="brass", tint=BRASS); m.box((x0 - .012, .10, (a + b) / 2), (.03, .20, b - a + .02), .005, kind="walnut", tint=DARK, skip="y"); star(m, (x0 - .014, 2.20, (a + b) / 2), rot(-90), .050, .012)
    m.box((xc, high - .035, zc), (x1 - x0, .07, a1 - a0), .006, kind="walnut", tint=WALNUT, grain=2, step=.4); m.box((x0 - .004, high - .072, zc), (.012, .010, a1 - a0), .002, kind="brass", tint=BRASS)
    # the sign hangs in the doorway, over everybody's head
    y = 2.235; m.box((x0 + .05, y, zc), (.035, .25, .92), .010, kind="walnut", tint=(.006, .030, .022)); [m.tube([(x0 + .05, y + .12, zc + s * .34), (x0 + .05, high - .06, zc + s * .34)], .005, 6, kind="brass", tint=BRASS) for s in (-1, 1)]
    e = np.array([(-.46, -.125), (.46, -.125), (.46, .125), (-.46, .125)]); r = np.r_[e, e[:1]]
    for n, t in ((-1, -90), (1, 90)): m.tube(np.stack([np.full(5, x0 + .05 + n * .021), y + r[:, 1] * .93, zc + r[:, 0] * .98], -1), .004, 6, kind="brass", tint=BRASS)
    from goods import script, sheet_star
    lines, size = script("Бар"); s = .165 / size[1]
    # (whoever stands in the hall looks east: south is at his right hand)
    for l in lines: q = np.c_[np.full(len(l), x0 + .022), y + l[:, 1] * s, zc - l[:, 0] * s + .10]; m.tube(q, .0062, 7, kind="neon", tint=(1., .66, .30), extra=(1.7, 0))
    q = sheet_star(.082); m.tube(np.c_[np.full(16, x0 + .022), y + q[:, 1], zc - .27 + q[:, 0]], .0050, 6, closed=True, kind="neon", tint=(.40, .80, 1.), extra=(1.6, 0)); star(m, (x0 + .071, y, zc), rot(90), .095, .014)
    x, yy, z = [v for v in B.lamps if v[0] == "passage"][0][1:4]; m.lathe([(0, .235), (.075, .235), (.080, .222), (.070, .205)][::-1], 18, at=(x, yy, z), kind="brass", tint=BRASS); a = np.radians(np.linspace(-90, 0, 7)); m.lathe([(max(1e-4, .072 * math.cos(t)), .205 + .085 * math.sin(t)) for t in a], 16, at=(x, yy, z), kind="lamp", tint=(1., .74, .46), extra=(1.5, 0))

def build(still=True):
    parts = {n: Soup() for n in ("shell", "passage", "counter", "back", "lamps", "seats", "hearth", "glass", "bottles")}; shell(parts["shell"]); passage(parts["passage"]); portal(parts["passage"]); counter(parts["counter"]); backbar(parts["back"], parts["bottles"]); glassrack(parts["back"], parts["glass"]); lamps(parts["lamps"])
    for x, z, f in B.STOOLS: stool(parts["seats"], x, z, f)
    for t in B.TABLES: table(parts["seats"], t)
    for kind, x, z, f, h in B.seats:
        if kind == "BarChair": chair(parts["seats"], x, z, f)
    bench(parts["seats"]); hearth(parts["hearth"]); drapes(parts["seats"]); green(parts["hearth"])
    if still: parts["doors"] = Soup(); doors_shut(parts["doors"], float(__import__("os").environ.get("AJAR", 0))); flames(parts["doors"])
    return parts
