"""The bar from outside: dark timber on a stone foot, windows with snow on their sills, a gabled roof under a pillow of snow with icicles, chimney, porch, the passage to the hall. Its face is the east side."""
import math
import numpy as np
import plan as B
from shapes import Soup, rot, arc, arch, grow, smooth
from room import WALNUT, DARK, BRASS, WINE, GREEN, STONE, SNOW, IRON, WARM, Wall, casing, star, garland, swag, windows, doors, WALLS, _Plane
from goods import UV, bulb
W, E, S, N, T, EAVES, RIDGE = B.W, B.E, B.S, B.N, B.WALL, B.EAVES, B.RIDGE
TIMBER, BEAMS, BRICK = (.190, .085, .046), (.095, .042, .025), (.20, .070, .042)
class Side:
    """A wall from outside, on the same lines as the wall from inside: s of a window is found by its place."""
    def __init__(self, name):
        q = WALLS[name]; self.name = name; self.d = -q.d; self.n = -q.n; self.length = q.length + 2 * T; self.o = q.o + q.d * (q.length + T) - q.n * T; self.turn = np.stack([self.d, [0, 1, 0], self.n], 1)
    at = Wall.at
    def s(self, c): k = 0 if abs(self.d[0]) > .5 else 2; return (c - self.o[k]) * self.d[k]
SIDES = {n: Side(n) for n in WALLS}
def wall(m, name, clear=()):
    """Upright boards with laths over their joints, in fields small enough for the lamps' light; `clear` = [s from, to, up to]: left open."""
    w = SIDES[name]; win = [(w.s(c), h, sill, sp) for q, c, h, sill, sp in B.WINDOWS if q == name]; cut = [(w.s(sum(z) / 2) - (z[1] - z[0]) / 2, w.s(sum(z) / 2) + (z[1] - z[0]) / 2, 0, high) for q, z, high in (("west", B.PASSAGE["z"], B.PASSAGE["high"]), ("east", B.STREET["z"], B.STREET["high"])) if q == name]
    ss = np.unique(np.r_[np.linspace(0, w.length, int(w.length / .19) + 1), [v for a, b, *_ in cut for v in (a, b)], [v for s, h, *_ in win for v in (s - h, s + h)]]); ys = np.unique(np.r_[np.linspace(.16, EAVES, 15), [c[3] for c in cut], [v for x in win for v in x[2:]]]); tr, uv, ex = [], [], []
    for i in range(len(ss) - 1):
        a, b = ss[i], ss[i + 1]
        if b - a < .01: continue
        for j in range(len(ys) - 1):
            c, d = ys[j], ys[j + 1]; mx, my = (a + b) / 2, (c + d) / 2
            if d - c < 1e-6 or any(p < mx < q and my < hi for p, q, _, hi in cut) or any(abs(mx - s) < h and my > sill and (my < sp or (mx - s) ** 2 + (my - sp) ** 2 < (h - .02) ** 2) for s, h, sill, sp in win): continue
            p = [w.at(a, c), w.at(b, c), w.at(b, d), w.at(a, d)]; u = [(c, a), (c, b), (d, b), (d, a)]; tr += [[p[0], p[1], p[2]], [p[0], p[2], p[3]]]; uv += [[u[0], u[1], u[2]], [u[0], u[2], u[3]]]; ex += [[(i, 0)] * 3] * 2
    m.tris(tr, uv, kind="timber", tint=TIMBER, extra=np.array(ex, float)); inside = lambda s, y: any(p - .06 < s < q + .06 and y < hi for p, q, _, hi in cut) or any(abs(s - q) < h + .07 and sill - .05 < y < sp + h + .1 for q, h, sill, sp in win)
    for s in np.linspace(0, w.length, int(w.length / .38) + 1)[1:-1]:
        y = np.linspace(.16, EAVES - .12, 30); free = [not inside(s, v) for v in y]; k = 0
        while k < 29:
            if not free[k]: k += 1; continue
            e = k
            while e < 29 and free[e + 1]: e += 1
            if y[e] - y[k] > .15: m.box(w.at(s, (y[k] + y[e]) / 2, .011), (.045, y[e] - y[k], .022), .004, turn=w.turn, kind="timber", tint=TIMBER, extra=(s, 0), grain=1, skip="yYz", step=.6)
            k = e + 1
    m.box(w.at(w.length / 2, EAVES - .07, .025), (w.length + .05, .14, .05), .006, turn=w.turn, kind="timber", tint=BEAMS, skip="Yz", step=.7)
    # the stone foot, with a ledge that carries snow
    runs = [(0, w.length)] if not cut else [(0, cut[0][0] - .14), (cut[0][1] + .14, w.length)]
    for a, b in runs: L = b - a; m.box(w.at((a + b) / 2, -.17, .035), (L + .07, .66, .07), .010, turn=w.turn, kind="brick", tint=(.115, .115, .125), skip="yz", step=.5); rng = np.random.default_rng(int(a * 10) + len(name)); t = np.linspace(a, b, max(3, int(L / .22))); prof = lambda k: .030 + .022 * rng.random(); G = np.array([[w.at(s, .160, .0) for s in t], [w.at(s, .160 + prof(0), .030) for s in t], [w.at(s, .160 + prof(0) * .8, .062) for s in t], [w.at(s, .157, .075) for s in t]]); m.grid(G[::-1], np.stack([np.repeat(t[None], 4, 0), np.repeat(np.linspace(0, .1, 4)[:, None], len(t), 1)], -1)[::-1], kind="snow", tint=SNOW)
    for s, h, sill, sp in win: outer_window(m, w, s, h, sill, sp)
def outer_window(m, w, s, h, sill, spring):
    casing(m, w, s, h, sill, spring, h, wide=.095, deep=.040, tint=BEAMS, lines=.45); o = w.at(s, 0); top = spring + h; rows = []
    for y in np.linspace(sill, top, 14): e = h if y <= spring else math.sqrt(max(0, h * h - (y - spring) ** 2)); rows.append([(x * e, y, -.07) for x in np.linspace(-1, 1, 9)])
    R = np.array(rows); m.grid(R, np.stack([R[..., 0] + s, R[..., 1]], -1), at=o, turn=w.turn, kind="pane", extra=(0, 0)); m.W[-1][:, :, 0] = (m.U[-1][:, :, 1] - sill) / (top - sill); m.W[-1][:, :, 1] = 2; put = lambda p, size: m.box(o + w.turn @ np.array(p, float), size, .005, turn=w.turn, kind="timber", tint=BEAMS); put((0, (sill + spring) / 2, -.05), (.026, spring - sill, .03))
    for y in (sill + (spring - sill) * .5, spring): put((0, y, -.05), (2 * h, .028, .03))
    for a in (45, 90, 135): m.box(o + w.turn @ np.array([h * .5 * math.cos(math.radians(a)), spring + h * .5 * math.sin(math.radians(a)), -.05]), (h, .02, .024), .005, turn=w.turn @ rot(0, 0, a), kind="timber", tint=BEAMS)
    put((0, sill - .03, .055), (2 * h + .30, .05, .20)); pillow(m, w, s - h - .13, s + h + .13, sill - .0034, .035, .145, .075, seed=int(s * 9)); a = np.radians(np.linspace(14, 166, 15)); r = h + .095; P = np.array([[w.at(s + (r + q) * math.cos(t), spring + (r + q) * math.sin(t) + up * math.sin(t), z) for t in a[::-1]] for q, up, z in ((-.01, 0, .044), (0, .018, .050), (0, .042, .030), (0, .045, 0))]); m.grid(P, np.stack([P[..., 0] + P[..., 2], P[..., 1]], -1), kind="snow", tint=SNOW)
def pillow(m, w, s0, s1, y, z0, wide, high, seed=0):
    """Snow lying on a ledge: a soft loaf from z0 - wide/2 to z0 + wide/2 out of the wall."""
    rng = np.random.default_rng(abs(seed)); n = max(4, int((s1 - s0) / .09)); t = np.linspace(0, 1, n + 1); lump = 1 + .28 * np.interp(t * 6, np.arange(8), rng.random(8) * 2 - 1); end = np.minimum(1, np.minimum(t, 1 - t) * n / 1.6) ** .5; a = np.radians(np.linspace(180, 0, 8)); G = np.array([[w.at(s0 + (s1 - s0) * t[k], y + high * lump[k] * end[k] * max(0, math.sin(q)) ** .75, z0 - wide / 2 * math.cos(q) * -1 * (.75 + .25 * end[k])) for k in range(n + 1)] for q in a]); m.grid(G[::-1], np.stack([np.repeat((s0 + (s1 - s0) * t)[None], 8, 0), np.repeat(np.linspace(0, wide * 1.6, 8)[:, None], n + 1, 1)], -1), kind="snow", tint=SNOW, crease=80)
def icicles(m, a, b, seed, dense=9, long=.20):
    a, b = np.asarray(a, float), np.asarray(b, float); L = np.linalg.norm(b - a); rng = np.random.default_rng(seed)
    for k in range(int(L * dense)):
        p = a + (b - a) * rng.random(); h = long * rng.random() ** 2.2 + .03; r = .006 + .035 * h; m.lathe([(.0004, -h), (r * .45, -h * .55), (r, 0), (r * 1.4, .012)], 6, at=p, kind="ice", tint=(.42, .54, .64), extra=(.35, 0))
def roof(m):
    over = B.ROOF["over"]; half = B.ROOF["half"]; cx = (W + E) / 2; rise = RIDGE - EAVES; z0, z1 = S - T - over, N + T + over; rng = np.random.default_rng(11)
    for sx in (-1, 1):
        # timber underside, the board along the eaves, then the snow: thick, its lower edge rolled over
        a = np.array((cx + sx * half, EAVES - .02, 0)); r = np.array((cx, RIDGE - .02, 0)); d = (r - a) / np.linalg.norm(r - a); nrm = np.array((sx * d[1], abs(d[0]), 0)); nz = 34; zs = np.linspace(z0, z1, nz); under = np.array([[a + (r - a) * t + (0, 0, z) for z in zs] for t in np.linspace(0, 1, 4)]); m.grid(under if sx > 0 else under[::-1], np.stack([under[..., 2], under[..., 0]], -1) if sx > 0 else np.stack([under[..., 2], under[..., 0]], -1)[::-1], kind="timber", tint=BEAMS)
        m.box((cx + sx * (half - .005), EAVES - .035, (z0 + z1) / 2), (.05, .13, z1 - z0), .008, kind="timber", tint=BEAMS, step=.7)
        for z in np.arange(z0 + .35, z1, .72): m.box((cx + sx * (half - .20), EAVES + .01 + .20 * rise / half - .10, z), (.38, .09, .08), .008, turn=rot(0, 0, sx * -math.degrees(math.atan2(rise, half))), kind="timber", tint=BEAMS, grain=0)
        noise = np.array([[rng.random() for _ in range(nz)] for _ in range(13)]); prof = [(-.055, -.055), (-.075, .02), (-.055, .10), (.02, .165), (.16, .195)] + [(t, .20) for t in np.linspace(.5, np.linalg.norm(r - a) - .25, 7)] + [(np.linalg.norm(r - a) + .06, .185)]; G = np.array([[a + d * p + nrm * (q * (1 if k < 2 or k > 10 else .86 + .26 * noise[k][j]) * min(1, .55 + 1.2 * min(j, nz - 1 - j) / 3)) + (0, 0, z) for j, z in enumerate(zs)] for k, (p, q) in enumerate(prof)]); U = np.stack([G[..., 2], np.repeat(np.cumsum([0] + [.2] * 12)[:, None], nz, 1)], -1); m.grid(G if sx < 0 else G[::-1], U if sx < 0 else U[::-1], kind="snow", tint=SNOW, crease=80)
        icicles(m, (cx + sx * (half + .035), EAVES - .055, z0 + .05), (cx + sx * (half + .035), EAVES - .055, z1 - .05), 5 + sx, 7)
        for k in range(int((z1 - z0) / .30)): bulb(m, (cx + sx * (half + .025), EAVES - .125, z0 + .16 + .30 * k), .020, [(1., .60, .26), (1., .28, .10), (1., .72, .40), (.45, .75, 1.)][k % 4], 1.5)
    for z, n in ((z0, -1), (z1, 1)):
        # gable: boards, barge boards with snow's end over them, a star
        zz = S - T if n < 0 else N + T; tri = [(cx - half + .30, EAVES - .02), (cx + half - .30, EAVES - .02), (cx, RIDGE - .06)]; p = [np.array((x, y, zz)) for x, y in tri]; m.tris([p if n > 0 else p[::-1]], [[(q[1], q[0]) for q in (tri if n > 0 else tri[::-1])]], kind="timber", tint=TIMBER, extra=(3, 0))
        for sx in (-1, 1):
            a = np.array((cx + sx * half, EAVES - .05, z)); r = np.array((cx, RIDGE - .05, z)); m.tube([a, r], .001, 3, kind="timber", tint=BEAMS); L = np.linalg.norm(r - a); m.box((a + r) / 2 + (0, .02, n * .012), (L + .05, .15, .045), .006, turn=rot(0, 0, math.degrees(math.atan2(rise, half)) * -sx), kind="timber", tint=BEAMS, grain=0); q = np.array([a + (r - a) * t + (0, .10, 0) for t in np.linspace(0, 1, 16)]); u = q + (0, .135, 0); G = np.array([q, (q + u) / 2 + (0, 0, n * .035), u - (0, .01, 0)]); G[..., 1] += .0; m.grid(G if (sx * n) < 0 else G[::-1], G[..., [0, 1]] if (sx * n) < 0 else G[::-1][..., [0, 1]], kind="snow", tint=SNOW, crease=80)
        star(m, (cx, EAVES + .42, zz + n * .02), rot(0 if n > 0 else 180), .22, .03)
    # chimney
    h = B.HEARTH; x, zc = h["x"], S + .18; m.box((x, 4.95, zc), (.68, 1.55, .56), .010, kind="brick", tint=BRICK, skip="y", step=.3); m.box((x, 5.74, zc), (.80, .10, .68), .012, kind="brick", tint=(.13, .13, .14)); w = _Plane((x - .40, 0, zc), (1, 0, 0), (0, 0, 1)); pillow(m, w, 0, .80, 5.785, 0, .66, .13, 3); m.lathe([(.11, 5.79), (.12, 5.82), (.10, 6.02), (.115, 6.05), (.09, 6.05), (.08, 5.85)], 14, at=(x, 0, zc), kind="brick", tint=BRICK)
def porch(m):
    p = B.PORCH; x0, x1 = p["x"]; z0, z1 = p["z"]; y = p["y"]; zc = (z0 + z1) / 2; n = 11
    for k in range(n): a = x0 + (x1 - x0) * (k + .5) / n; m.box((a, y - .025, zc), ((x1 - x0) / n - .006, .05, z1 - z0), .005, kind="timber", tint=(.16, .078, .044), extra=(k * 1.7, 0), grain=2, step=.35, skip="y")
    m.box((x1 - .02, y - .16, zc), (.04, .24, z1 - z0), .004, kind="timber", tint=BEAMS, skip="y"); [m.box(((x0 + x1) / 2, y - .16, z), (x1 - x0, .24, .04), .004, kind="timber", tint=BEAMS, skip="y") for z in (z0 + .02, z1 - .02)]; h = (B.GROUND + y) / 2; m.box((x1 + p["step"] / 2, h - .02, zc), (p["step"], .04, z1 - z0), .005, kind="timber", tint=(.16, .078, .044), grain=2, step=.35); m.box((x1 + p["step"] - .02, h - .12, zc), (.03, .17, z1 - z0 - .02), .003, kind="timber", tint=BEAMS, skip="y")
    # a mat, posts, rails with snow, the canopy
    m.flat((x0 + .30, y + .004, zc - .55), (0, 0, 1.1), (.72, 0, 0), step=.15, kind="velvet", tint=(.06, .035, .02)); px = x1 - .11
    for z in (z0 + .09, z1 - .09):
        m.box((px, 1.20, z), (.13, 2.48, .13), .012, kind="timber", tint=BEAMS, grain=1, step=.4); m.box((px, .06, z), (.18, .16, .18), .010, kind="timber", tint=BEAMS); m.box((px, 2.28, z), (.18, .10, .18), .010, kind="timber", tint=BEAMS); s = 1 if z < zc else -1; m.tube(smooth([(px, 1.86, z + s * .04), (px, 2.10, z + s * .14), (px, 2.34, z + s * .42)], 5), .035, 8, kind="timber", tint=BEAMS); q = _Plane((x0, 0, z), (1, 0, 0), (0, 0, 1)); L = px - x0
        for y0 in (.30, .78): m.box((x0 + L / 2, y0, z), (L, .06, .07), .008, kind="timber", tint=BEAMS)
        for k in range(6): m.box((x0 + L * (k + .5) / 6, .54, z), (.035, .44, .035), .005, kind="timber", tint=BEAMS, grain=1)
        pillow(m, q, .04, L - .05, .81, 0, .10, .055, int(z * 7)); garland(m, [(px + .07 * math.sin(t), .25 + t * .115, z + .07 * math.cos(t)) for t in np.linspace(0, 17, 60)], r=.05, seed=abs(int(z * 3)), lights=.20, dense=62)
    hw = (z1 - z0) / 2 + .24; top, low = 3.02, 2.50; ang = math.degrees(math.atan2(top - low, hw)); xa, xb = x0 - .02, x1 + .20; L = math.hypot(hw, top - low)
    for s in (-1, 1):
        m.box(((xa + xb) / 2, (top + low) / 2, zc + s * hw / 2), (xb - xa, .05, L), .005, turn=rot(0, s * ang), kind="timber", tint=BEAMS, step=.35); a = np.array((0, low + .03, zc + s * hw)); r = np.array((0, top + .03, zc)); d = (r - a) / np.linalg.norm(r - a); nn = np.array((0, abs(d[2]), s * d[1])); xs = np.linspace(xa, xb + .03, 12); rng = np.random.default_rng(5 + s); prof = [(-.04, -.04), (-.055, .02), (-.03, .09), (.05, .125), (L * .4, .135), (L * .75, .13), (L + .01, .12)]; G = np.array([[a + d * q + nn * (v * (.9 + .2 * rng.random()) * (.55 if j == 11 else 1)) + (x, 0, 0) for j, x in enumerate(xs)] for q, v in prof]); m.grid(G if s > 0 else G[::-1], (G if s > 0 else G[::-1])[..., [0, 2]], kind="snow", tint=SNOW, crease=80); e = G[:, -1]; m.tris([[e[k], e[k + 1], np.array((xb, r[1], r[2])) * 1.] if s < 0 else [e[k + 1], e[k], np.array((xb, r[1], r[2])) * 1.] for k in range(6)], kind="snow", tint=SNOW); icicles(m, (xa + .1, low - .01, zc + s * (hw + .02)), (xb, low - .01, zc + s * (hw + .02)), 21 + s, 8, .16)
        m.box((xb - .01, (top + low) / 2 + .01, zc + s * hw / 2), (.04, .13, L + .03), .006, turn=rot(0, s * ang), kind="timber", tint=BEAMS, grain=2)
    m.tris([[(xb - .10, low, zc - hw), (xb - .10, top, zc), (xb - .10, low, zc + hw)]], [[(0, 0), (1, .5), (0, 1)]], kind="timber", tint=TIMBER); star(m, (xb - .085, 2.76, zc), rot(90), .15, .022); m.box((px, 2.44, zc), (.12, .13, z1 - z0 + .1), .010, kind="timber", tint=BEAMS, grain=2)
    # the board with the name hangs under the canopy on two chains, a lantern on either side of the door
    u0, v0, u1, v1 = UV["board"]; bw = 1.26; bh = bw * (v1 - v0) / (u1 - u0); c = np.array((x1 + .02, 2.12, zc))
    m.box(c, (.035, bh + .05, bw + .05), .006, kind="walnut", tint=DARK, grain=2)
    for n_, t in ((1, 90), (-1, 270)): R = rot(t); m.flat(c + (n_ * .0185, 0, 0) + R @ np.array((-bw / 2, -bh / 2, 0)), R @ np.array((bw, 0, 0)), R @ np.array((0, bh, 0)), nx=6, ny=2, uv=(u0, v0, u1, v1), kind="print", tint=(1, 1, 1), extra=(.55, .7))
    for s in (-1, 1): m.tube([c + (0, bh / 2 + .02, s * bw * .40), (c[0] - .04, 2.40, c[2] + s * bw * .40)], .006, 6, kind="iron", tint=IRON)
    e = SIDES["east"]
    for z in (B.STREET["z"][0] - .20, B.STREET["z"][1] + .20): lantern(m, e.at(e.s(z), 1.95, .13)); m.tube(smooth([e.at(e.s(z), 2.10, .01), e.at(e.s(z), 2.16, .06), e.at(e.s(z), 2.13, .13)], 4), .010, 8, kind="iron", tint=IRON)
    s = e.s(sum(B.STREET["z"]) / 2); casing(m, e, s, (B.STREET["z"][1] - B.STREET["z"][0]) / 2, B.PORCH["y"], B.STREET["high"], None, wide=.11, deep=.040, tint=BEAMS, lines=.45)
def lantern(m, at):
    x, y, z = at; m.lathe([(.055, -.13), (.070, -.12), (.070, -.10), (.062, -.095)], 6, at=at, kind="iron", tint=IRON, crease=20); m.lathe([(.060, -.095), (.072, .08)], 6, at=at, kind="lamp", tint=(1., .62, .28), extra=(1.35, 0), crease=20); m.lathe([(.085, .078), (.088, .092), (.045, .135), (.016, .150), (.016, .175)], 6, at=at, kind="iron", tint=IRON, crease=20)
    for k in range(6): a = (k + .0) * math.pi / 3; m.tube([(x + .062 * math.sin(a), y - .10, z + .062 * math.cos(a)), (x + .074 * math.sin(a), y + .085, z + .074 * math.cos(a))], .0045, 5, kind="iron", tint=IRON)
    m.lathe([(.090, .094), (.080, .118), (.045, .150), (0, .160)], 10, at=at, kind="snow", tint=SNOW, crease=80)
def link(m):
    """The passage from outside: low timber walls, a round of snow over it from the hall's eaves to the bar."""
    p = B.PASSAGE; x0, x1 = 7.56, W - T; z0, z1 = p["z"][0] - .14, p["z"][1] + .14
    for z, n in ((z0, -1), (z1, 1)): w = _Plane((x0 if n > 0 else x1, 0, z), (n, 0, 0), (0, 0, n)); L = x1 - x0; m.flat(w.at(0, -.45), w.d * L, (0, p["high"] + .57, 0), step=.3, kind="timber", tint=TIMBER); [m.box(w.at(s, 1.05, .012), (.05, 2.9, .024), .004, turn=w.turn, kind="timber", tint=BEAMS, grain=1) for s in np.linspace(.03, L - .03, 4)]
    a = np.radians(np.linspace(180, 0, 13)); zc, hz = (z0 + z1) / 2, (z1 - z0) / 2 + .10; xs = np.linspace(x0 - .02, x1 + .02, 7); rng = np.random.default_rng(2); G = np.array([[(x, p["high"] + .02 + (.34 + .03 * rng.random()) * max(0, math.sin(t)) ** .6, zc + hz * math.cos(t)) for x in xs] for t in a]); m.grid(G[::-1], np.stack([G[..., 0], G[..., 2]], -1), kind="snow", tint=SNOW, crease=80); icicles(m, (x0 + .05, p["high"] + .02, zc + hz), (x1, p["high"] + .02, zc + hz), 31, 9, .15); icicles(m, (x0 + .05, p["high"] + .02, zc - hz), (x1, p["high"] + .02, zc - hz), 32, 9, .15)
def corners(m):
    for x in (W - T, E + T):
        for z in (S - T, N + T): m.box((x, (EAVES - .05) / 2, z), (.16, EAVES - .05, .16), .012, kind="timber", tint=BEAMS, grain=1, step=.6, skip="yY")
def build():
    m = Soup(); [wall(m, n) for n in SIDES]; corners(m); roof(m); porch(m); link(m); return m
def stage(hall=True):
    """For stills only: snow round about, the hall as a dark block with its lit panes, the observatory's place. Nothing of it goes into the game."""
    m = Soup(); x, z = np.meshgrid(np.linspace(-2, 34, 90), np.linspace(-22, 18, 100)); y = B.GROUND + .10 * np.sin(x * .7 + 1.3 * np.sin(z * .5)) * np.cos(z * .6) + .05 * np.sin(x * 2.3) * np.sin(z * 1.9); hole = (x > W - 1.3) & (x < E + 2.4) & (z > S - .4) & (z < N + .4); y = np.where(hole, B.GROUND - .06, y); P = np.stack([x, y, z], -1); m.grid(P[::-1], np.stack([x, z], -1)[::-1], kind="snow", tint=SNOW, crease=80)
    if not hall: return m
    m.box((0, 2.0, 0), (15.0, 4.2, 15.0), .02, kind="timber", tint=(.07, .035, .022), step=1.); m.box((0, 4.2, 0), (15.5, .25, 15.5), .1, kind="snow", tint=SNOW, step=1.)
    for k in range(11): m.flat((7.53, .9, -6.6 + 1.23 * k + 1.0), (0, 0, -.98), (0, 3.0, 0), step=.4, kind="lamp", tint=(1., .52, .20), extra=(.42, 0))
    return m
