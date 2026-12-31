"""How the bar's surfaces look, and stills of it. The same rules stand in Authoring/Bar/Assets/Bar.cginc: what is changed here is changed there. These stills are the ray tracer's,
not the game's: shape, measures and baked light are the real ones, mirrors and polish are followed by rays."""
import math
import numpy as np, numba as nb
from ray import hit, F

@nb.njit(cache=True, fastmath=True, inline="always")
def fr(x): return x - math.floor(x)
@nb.njit(cache=True, fastmath=True, inline="always")
def sat(x): return 0. if x < 0 else 1. if x > 1 else x
@nb.njit(cache=True, fastmath=True, inline="always")
def ss(a, b, x): t = sat((x - a) / (b - a)); return t * t * (3 - 2 * t)
@nb.njit(cache=True, fastmath=True, inline="always")
def mix(a, b, t): return a + (b - a) * t
@nb.njit(cache=True, fastmath=True)
def h2(x, y):
    a = fr(x * .1031); b = fr(y * .1031); c = a; d = a * (b + 33.33) + b * (c + 33.33) + c * (a + 33.33); a += d; b += d; c += d; return fr((a + b) * c)
@nb.njit(cache=True, fastmath=True)
def n2(x, y):
    i, j = math.floor(x), math.floor(y); f, g = x - i, y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); return mix(mix(h2(i, j), h2(i + 1, j), f), mix(h2(i, j + 1), h2(i + 1, j + 1), f), g)
@nb.njit(cache=True, fastmath=True)
def star8(x, y, r):
    """The estate's compass star: four long points, four short; 1 inside, soft edge."""
    a = math.atan2(y, x); d = math.sqrt(x * x + y * y) + 1e-9; q = abs(fr(a / (math.pi / 2) + .5) - .5) * 2; long = r * .17 / (.17 + q * 1.6 + 1e-6); p = abs(fr(a / (math.pi / 2)) - .5) * 2; short = r * .55 * .17 / (.17 + p * 1.6); m = max(long, short); return ss(0, .10 * r, m - d + .05 * r)
@nb.njit(cache=True, fastmath=True)
def grain(u, v, s):
    """Fibres along u: broad rings, fine pores."""
    ring = n2(u * 1.3 + s * 7, v * 21 + s * 3 + 2.2 * n2(u * 1.9, s * 5)); pore = n2(u * 8 + s, v * 170); return ring, pore

@nb.njit(cache=True, fastmath=True)
def height(k, u, v, a, b):
    """Relief in metres; only the slope counts."""
    if k == 3:   # glazed tiles, 0.10 by 0.10 laid like fish scales are too busy: plain upright bricks 0.075 x 0.15, each a little pillow
        r = math.floor(v / .075); x = fr(u / .15 + .5 * (r % 2)) - .5; y = fr(v / .075) - .5; e = min(.5 - abs(x) , (.5 - abs(y)) * .5) * .15; return .0022 * ss(.0012, .009, e) + .0008 * n2(u * 26, v * 26)
    if k == 6:   # pressed tin: a star in a square with a raised frame
        x = fr(u / .30) - .5; y = fr(v / .30) - .5; m = max(abs(x), abs(y)); return .010 * (ss(.46, .42, m) * ss(.36, .39, m)) + .016 * star8(x, y, .36) * (1 - min(1., math.hypot(x, y) * 1.6)) + .006 * ss(.10, .06, math.hypot(abs(x) - .5, abs(y) - .5))
    if k == 0 or k == 8 or k == 28: ring, pore = grain(u, v, a * .37); return .00016 * pore + .00022 * ring
    if k == 16 or k == 2: return .00035 * n2(u * 190, v * 190)
    if k == 26: r = math.floor(v / .068); x = fr(u / .22 + .5 * (r % 2)) - .5; y = fr(v / .068) - .5; e = min((.5 - abs(x)) * .22, (.5 - abs(y)) * .068); return .006 * ss(.003, .009, e) + .003 * n2(u * 40, v * 40)
    if k == 25: return .0006 * n2(u * 30, v * 30)
    if k == 21: return .006 * n2(u * 9, v * 9) + .002 * n2(u * 40, v * 40)
    return 0.

@nb.njit(cache=True, fastmath=True)
def surface(k, u, v, a, b, tr, tg, tb, x, y, z, up, face, sheet, ferns, out):
    """out: albedo 0-2, polish 3, metal 4, glow 5-7, how clear 8. `up` how far it faces the sky, `face` how squarely one looks at it."""
    out[:] = 0; out[3] = .3; r, g, bl = tr, tg, tb
    if k == 0 or k == 28:       # walnut under old varnish; timber out of doors
        ring, pore = grain(u, v, a * .37); m = mix(.60, 1.28, ring) * mix(.80, 1.06, ss(.2, .6, pore)); flame = n2(u * .8 + a, v * 5 + a * 3); m *= mix(.82, 1.12, flame); r *= m; g *= m * mix(1.04, .96, ring); bl *= m; out[3] = .74 if k == 0 else .25
        if b > .5:              # a panel with the estate's inlay: a line of gold, broken corners; a, b carry its place: u, v count from its middle, b - 1 .. its half size
            pass
    elif k == 1: w = n2(x * 21 + y * 17, z * 21 + y * 9); m = mix(.82, 1.06, w); r *= m; g *= m; bl *= m; out[3] = mix(.80, .90, w); out[4] = 1
    elif k == 2 or k == 16:
        nap = n2(u * 150, v * 150); m = .62 + .5 * nap; r *= m; g *= m; bl *= m; out[3] = .12 if k == 2 else .45
        if k == 2: s = (1 - face) ** 2.5 * .9; r += tr * s; g += tg * s; bl += tb * s
    elif k == 3:                # bottle green glaze, darker where it is thick; joints of grey
        row = math.floor(v / .075); i = math.floor(u / .15 + .5 * (row % 2)); q = fr(u / .15 + .5 * (row % 2)) - .5; w = fr(v / .075) - .5; e = min((.5 - abs(q)) * .15, (.5 - abs(w)) * .075); h = h2(i, row); m = mix(.65, 1.25, h) * mix(.75, 1.1, n2(u * 14, v * 14)); joint = ss(.0028, .0012, e); r, g, bl = r * m, g * m, bl * m; r = mix(r, .10, joint); g = mix(g, .10, joint); bl = mix(bl, .085, joint); out[3] = mix(.93, .2, joint)
    elif k == 4:                # near black stone, green in it, a few veins of gold
        w = n2(u * 3 + 9, v * 3) * .6 + n2(u * 9, v * 9) * .4; vein = abs(n2(u * 1.7 + 3.1 * n2(u * 2.3, v * 2.3), v * 1.7 + 2.7 * n2(v * 2.1 + 5, u * 2.1)) - .5); line = ss(.012, .001, vein) * ss(.35, .7, n2(u * 1.1 + 4, v * 1.1)); m = mix(.6, 1.5, w); r = mix(r * m, .55, line); g = mix(g * m, .38, line); bl = mix(bl * m, .16, line); out[3] = .93
    elif k == 5:                # clear resin lit from its edge: a = across 0 (guests) .. 1, b = strength
        ic = n2(u * 7, v * 18) * .5 + n2(u * 23, v * 40) * .3; q = sheet_at(sheet, u, a); e = (.085 + .50 * math.exp(-a * 7.) + .30 * math.exp(-(1 - a) * 9.)) * b; e *= mix(.62, 1.25, ic); cr, cg, cb = .50 * e, .74 * e, .86 * e; m = q[3]; cr = mix(cr, q[0] * (.55 + 1.3 * e), m); cg = mix(cg, q[1] * (.55 + 1.3 * e), m); cb = mix(cb, q[2] * (.55 + 1.3 * e), m); r, g, bl = .03, .04, .045; out[5], out[6], out[7] = cr, cg, cb; out[3] = .97
    elif k == 6:                # pressed tin, painted the blue of midnight, its high places rubbed with gold
        h = height(6, u, v, 0, 0); w = ss(.004, .012, h); s = .75 + .5 * n2(u * 5, v * 5); r = mix(tr * s, .50, w * .85); g = mix(tg * s, .33, w * .85); bl = mix(tb * s, .13, w * .85); out[3] = mix(.42, .66, w); out[4] = w * .8
    elif k == 7:                # paper on the wall: bottle green, small stars of dull gold in a net of diamonds
        p, q = u / .24, v / .36; i, j = math.floor(p), math.floor(q); f, h = fr(p) - .5, fr(q) - .5; s = star8(f * .24, h * .36, .034); d1 = abs(abs(f) + abs(h) - .5); net = ss(.018, .006, d1); w = .78 + .4 * n2(u * 4, v * 4); m = max(s * .9, net * .42); r = mix(tr * w, .42, m); g = mix(tg * w, .29, m); bl = mix(tb * w, .11, m); out[3] = mix(.22, .5, m)
    elif k == 8:                # oak laid in herringbone; the border of walnut with a line of brass is in a (metres from the wall)
        if a < .30: ring, pore = grain(u, v, .3); m = mix(.7, 1.2, ring); r, g, bl = .085 * m, .040 * m, .020 * m; e = abs(a - .24); line = ss(.010, .007, e); r = mix(r, .62, line); g = mix(g, .42, line); bl = mix(bl, .16, line); out[4] = line; out[3] = mix(.62, .82, line)
        else:
            c = .7071; p, q = (u + v) * c, (v - u) * c; W, L = .085, 5.; p /= W; q /= W; i, j = math.floor(p), math.floor(q); t = (i - j) % (2 * L)
            if t < L: su = fr(p) + t; along, across, idv = p * W, fr(q), h2(math.floor(i - t), j)
            else: along, across, idv = q * W, fr(p), h2(i, math.floor(j - (2 * L - 1 - t)) + 77)
            ring, pore = grain(along + idv * 9, across * W, idv * 11); m = mix(.62, 1.34, idv) * mix(.74, 1.16, ring) * mix(.86, 1.04, pore); joint = ss(.045, .012, min(across, 1 - across)); m *= 1 - .7 * joint; worn = n2(u * .9, v * .9); r, g, bl = r * m, g * m, bl * m; out[3] = mix(.70, .56, worn) * (1 - .5 * joint)
    elif k == 10: m = mix(.85, 1.05, n2(x * 40, z * 40 + y * 31)); r *= m; g *= m; bl *= m; out[3] = .86; out[4] = 1
    elif k == 11: m = mix(.7, 1.08, n2(x * 60 + y * 20, z * 60)); r *= m; g *= m; bl *= m; out[3] = .82; out[4] = 1
    elif k == 12: q = sheet_at2(sheet, u, v); r, g, bl = q[0] * tr, q[1] * tg, q[2] * tb; out[3] = .35 + a * .5; out[4] = b * ss(.25, .5, q[0]) * ss(.0, .1, q[0] - q[2])
    elif k == 13:               # frosted pane: a = height over its sill 0..1, b = 0 moon and snow outside, 1 the hall's glow; frost flowers climb from below and from the edges
        fl = _pick1(ferns, u / 1.0, 1 - a * .96 - .02); rime = ss(.55, .0, a) * .35 + .10; ic = sat(fl * 1.1 + rime * n2(u * 60, v * 60)); m = .80 + .30 * n2(u * 3, v * 3); lo = mix(.42, 1., ss(-.1, .9, a))
        if b < .5: cr, cg, cb = .045 * lo, .095 * lo, .235 * lo
        else: cr, cg, cb = .26, .125, .050
        gl = m * (.80 + .35 * ic); out[5], out[6], out[7] = cr * gl + (.030 if b < .5 else .10) * ic, cg * gl + (.055 if b < .5 else .070) * ic, cb * gl + (.090 if b < .5 else .045) * ic; r, g, bl = .05 + .12 * ic, .055 + .13 * ic, .06 + .15 * ic; out[3] = mix(.75, .35, ic)
    elif k == 14: out[5], out[6], out[7] = r * a, g * a, bl * a; r, g, bl = .5, .48, .44; out[3] = .7
    elif k == 15: out[3] = .88
    elif k == 17: m = mix(.7, 1.1, n2(x * 50, y * 50 + z * 30)); r *= m; g *= m; bl *= m; out[3] = .42; out[4] = .4
    elif k == 18: out[3] = 1; out[4] = 1; m = mix(.90, 1., n2(x * 3, y * 3)); r, g, bl = r * m, g * m, bl * m
    elif k == 21: w = n2(x * 60, z * 60) * .5 + n2(x * 9, z * 9) * .5; m = .9 + .14 * w; r *= m; g *= m; bl *= m; out[3] = .25
    elif k == 22:               # carpet: a = across 0..1, b = its width in metres; wine red, gold border, stars
        e = min(a, 1 - a) * b; nap = .75 + .4 * n2(u * 130, v * 130); f = fr(u / .60) - .5; m = max(star8(f * .60, (a - .5) * b, .13), ss(.012, .006, abs(e - .10)), ss(.007, .003, abs(e - .13))); r, g, bl = mix(r, .46, m) * nap, mix(g, .29, m) * nap, mix(bl, .09, m) * nap; out[3] = .08
    elif k == 23: q = n2(u * 40, v * 40); q2 = n2(u * 14 + 3, v * 14); e = ss(.35, .75, q * .5 + q2 * .5) * a; out[5], out[6], out[7] = 1.5 * e, .42 * e, .06 * e; r, g, bl = .03, .025, .022; out[3] = .1
    elif k == 24: out[5], out[6], out[7] = r * a, g * a, bl * a; r = g = bl = .1; out[3] = .8
    elif k == 25: m = .85 + .25 * n2(u * 6, v * 6); r *= m; g *= m; bl *= m; out[3] = .15
    elif k == 26: row = math.floor(v / .068); i = math.floor(u / .22 + .5 * (row % 2)); q = fr(u / .22 + .5 * (row % 2)) - .5; w = fr(v / .068) - .5; e = min((.5 - abs(q)) * .22, (.5 - abs(w)) * .068); m = mix(.6, 1.3, h2(i, row)); j = ss(.007, .003, e); r = mix(r * m, .05, j); g = mix(g * m, .042, j); bl = mix(bl * m, .036, j); out[3] = .12
    elif k == 29: out[5], out[6], out[7] = r * a, g * a, bl * a; r = g = bl = .1; out[3] = .9
    elif k == 19: out[3] = .55
    elif k == 20: w = .7 + .6 * n2(x * 31 + y * 17, z * 31 + y * 23); out[5], out[6], out[7] = .055 * a * w, .085 * a * w, .10 * a * w; out[3] = .95
    out[0], out[1], out[2] = r, g, bl

@nb.njit(cache=True, fastmath=True)
def frost(u, v):
    """Ferns of ice: branches that branch."""
    s = 0.
    for o in range(3): f = 6. * 2. ** o; x = u * f + 1.7 * n2(v * f * .6 + o * 9, u * f * .4); y = v * f * .7 + 1.3 * n2(u * f * .7, v * f * .5 + o * 5); q = abs(n2(x, y) - .5) * 2; s += (1 - q) ** 6 / (o + 1.2)
    return sat(s * 1.1)
@nb.njit(cache=True, fastmath=True)
def _pick(s, x, y):
    h, w = s.shape[0], s.shape[1]; x = x * w - .5; y = y * h - .5; i, j = int(math.floor(x)), int(math.floor(y)); f, g = x - i, y - j; o = np.empty(4)
    for c in range(4): o[c] = (s[j % h, i % w, c] * (1 - f) + s[j % h, (i + 1) % w, c] * f) * (1 - g) + (s[(j + 1) % h, i % w, c] * (1 - f) + s[(j + 1) % h, (i + 1) % w, c] * f) * g
    return o
@nb.njit(cache=True, fastmath=True)
def _pick1(s, x, y): h, w = s.shape; x = x * w - .5; y = y * h - .5; i, j = int(math.floor(x)), int(math.floor(y)); f, g = x - i, y - j; return (s[j % h, i % w] * (1 - f) + s[j % h, (i + 1) % w] * f) * (1 - g) + (s[(j + 1) % h, i % w] * (1 - f) + s[(j + 1) % h, (i + 1) % w] * f) * g
# The printed sheet: its lowest strip is what is frozen into the counter (1.2 m long, repeated), everything above is labels, pictures, menu.
STRIP = .125
@nb.njit(cache=True, fastmath=True)
def sheet_at(s, u, a): t = u / 1.2; k = math.floor(t); f = fr(t); o = _pick(s, f, 1 - STRIP * min(.995, max(.005, (a if k % 2 == 0 else 1 - a)))); o[3] = sat(max(o[0], max(o[1], o[2])) * 26 - .10); return o
@nb.njit(cache=True, fastmath=True)
def sheet_at2(s, u, v): return _pick(s, u, 1 - v)

@nb.njit(cache=True, fastmath=True)
def bottle(n, d, a, b, tr, tg, tb, p, back, out):
    """A bottle before the lit wall of the shelves, without a second picture behind it: how far light went through glass and drink, and which part of the lit wall one sees through the
    round of it. a = its radius there (0: a flat foot), b = metres over the drink's surface (under it: less than nothing). back = (z of the lit wall, y of its foot, height, strength)."""
    c = abs(n[0] * d[0] + n[1] * d[1] + n[2] * d[2]); full = b < 0; ior = 1.36 if full else 1.03; s = math.sqrt(max(0., 1 - c * c)) / ior; cc = math.sqrt(max(0., 1 - s * s)); thick = 2 * a * cc
    # The ray leaves turned towards the middle, twice as far as it came in: a full bottle shows the wall the other way about, an empty one as it is.
    bend = (1 - 1 / ior) * 2.6; side = math.hypot(n[0], n[2]) + 1e-6; q0 = d[0] - n[0] * -bend * (c if c > 0 else 0) * 0; ex = d[0] + (n[0]) * bend * -1. * (1 - c) * 1.4; ey = d[1] - n[1] * bend * .5; ez = d[2] - n[2] * bend * .2
    if ez > .05: t = (back[0] - p[2]) / ez; wx = p[0] + ex * t; wy = p[1] + ey * t; L = shelf_light(wx, wy, back)
    else: L = .04 * back[3]
    edge = 1 - ss(.04, .34, c); L *= 1 - .86 * edge; k = thick / .07; glass = .55
    if full: ar, ag, ab = tr ** (k * 1.15), tg ** (k * 1.15), tb ** (k * 1.15)
    else: ar, ag, ab = mix(1., tr, .22), mix(1., tg, .22), mix(1., tb, .22)
    men = ss(.004, .0, abs(b)) * .35; L *= 1.25; out[0] = L * (ar + men); out[1] = L * .72 * (ag + men); out[2] = L * .46 * (ab * 1.25 + men)
@nb.njit(cache=True, fastmath=True)
def shelf_light(x, y, back):
    """The opal wall behind the shelves: brightest just over each shelf, falling upwards."""
    if y < back[1] or y > back[1] + back[2]: return .10 * back[3]
    if back[4] < x < back[5]: return back[3] * (.16 + 2.0 * math.exp(-(y - 1.0) * 6.5))   # before the mirror: lit from the step under them
    f = fr((y - back[1]) / .40); return back[3] * (.42 + 1.05 * math.exp(-f * 3.4) + .18 * math.exp(-(1 - f) * 9))

@nb.njit(cache=True, fastmath=True)
def shade(pack, data, sheet, ferns, back, o, d, seed, depth, sky, out, seen=0):
    """One ray from the eye."""
    P0, N, U, W, C, M, E, T = data; col = np.zeros(3); w3 = np.ones(3); s = np.empty(12); nn = np.empty(3); o = o.copy(); d = d.copy(); bot = np.empty(3)
    for bounce in range(depth):
        k, t, b, c = hit(pack, o, d, 200., False)
        if k < 0:
            up = sat(d[1] * 1.2); col[0] += w3[0] * mix(sky[0], sky[0] * .4, up); col[1] += w3[1] * mix(sky[1], sky[1] * .4, up); col[2] += w3[2] * mix(sky[2], sky[2] * .5, up); break
        a = 1 - b - c; x = o[0] + d[0] * t; y = o[1] + d[1] * t; z = o[2] + d[2] * t; L = 0.
        for q in range(3): nn[q] = N[k, 0, q] * a + N[k, 1, q] * b + N[k, 2, q] * c; L += nn[q] * nn[q]
        L = math.sqrt(L); nn /= L; u = U[k, 0, 0] * a + U[k, 1, 0] * b + U[k, 2, 0] * c; v = U[k, 0, 1] * a + U[k, 1, 1] * b + U[k, 2, 1] * c; e0 = W[k, 0, 0] * a + W[k, 1, 0] * b + W[k, 2, 0] * c; e1 = W[k, 0, 1] * a + W[k, 1, 1] * b + W[k, 2, 1] * c; cr = C[k, 0, 0] * a + C[k, 1, 0] * b + C[k, 2, 0] * c; cg = C[k, 0, 1] * a + C[k, 1, 1] * b + C[k, 2, 1] * c; cb = C[k, 0, 2] * a + C[k, 1, 2] * b + C[k, 2, 2] * c; kind = M[k]
        g0 = pack[4][k, 1] * pack[5][k, 2] - pack[4][k, 2] * pack[5][k, 1]; g1 = pack[4][k, 2] * pack[5][k, 0] - pack[4][k, 0] * pack[5][k, 2]; g2 = pack[4][k, 0] * pack[5][k, 1] - pack[4][k, 1] * pack[5][k, 0]
        if g0 * d[0] + g1 * d[1] + g2 * d[2] > 0:   # the back of a face is not drawn (as in the game)
            o[0], o[1], o[2] = x + d[0] * 1e-4, y + d[1] * 1e-4, z + d[2] * 1e-4; continue
        if kind == 9 or kind == 27:
            nd = nn[0] * d[0] + nn[1] * d[1] + nn[2] * d[2]; fres = .04 + .96 * (1 - min(1., abs(nd))) ** 5; p = np.array([x, y, z])
            if e0 > .5e-3 and e1 > -9:
                bottle(nn, d, e0, e1, cr, cg, cb, p, back, bot)
                for q in range(3): col[q] += w3[q] * bot[q] * (1 - fres) * .9; w3[q] *= min(1., fres * 1.5)
                rd = d - 2 * nd * nn; o[0], o[1], o[2] = x + nn[0] * 1e-4, y + nn[1] * 1e-4, z + nn[2] * 1e-4; d = rd; continue
            # Clear glass one sees through: a little of its colour, its edges darker, what it mirrors laid over it.
            rd = d - 2 * nd * nn; p += nn * 1e-4; kk, tt, bb, cc = hit(pack, p, rd, 60., False)
            if kk >= 0:
                q3 = M[kk]
                for q in range(3): em = C[kk, 0, q] * (W[kk, 0, 0] * 9 if (q3 == 14 or q3 == 29 or q3 == 24) else 0) + (.25 if q3 == 13 else C[kk, 0, q]) * E[kk, 0, q]; col[q] += w3[q] * fres * min(2.4, em)
            edge = 1 - (1 - min(1., abs(nd))) ** 3 * .55; w3[0] *= mix(1., cr, .30) * edge * (1 - fres); w3[1] *= mix(1., cg, .30) * edge * (1 - fres); w3[2] *= mix(1., cb, .30) * edge * (1 - fres); o[0], o[1], o[2] = x + d[0] * 2e-4, y + d[1] * 2e-4, z + d[2] * 2e-4; continue
        # relief: the slope of the height along the surface's own two ways
        h0 = height(kind, u, v, e0, e1)
        if kind in (0, 2, 3, 6, 8, 16, 21, 25, 26, 28):
            q = .0012; hu = (height(kind, u + q, v, e0, e1) - h0) / q; hv = (height(kind, u, v + q, e0, e1) - h0) / q
            for j in range(3): nn[j] -= hu * T[k, 0, j] + hv * T[k, 1, j]
            nn /= math.sqrt((nn * nn).sum())
        nd = -(nn[0] * d[0] + nn[1] * d[1] + nn[2] * d[2]); face = sat(nd); surface(kind, u, v, e0, e1, cr, cg, cb, x, y, z, nn[1], face, sheet, ferns, s); lit = np.empty(3)
        for q in range(3): lit[q] = E[k, 0, q] * a + E[k, 1, q] * b + E[k, 2, q] * c
        if bounce + seen > 0 and kind in (14, 24, 29): s[5] *= 9; s[6] *= 9; s[7] *= 9        # a lamp is far brighter than the screen can say: seen in brass and glass it still is
        polish = s[3]; metal = s[4]; f0 = .045; fres = f0 + (1 - f0) * (1 - face) ** 5 * polish * polish
        for q in range(3): col[q] += w3[q] * (s[5 + q] + s[q] * (1 - metal) * lit[q])
        if bounce >= depth - 1 or (polish < .5 and metal < .5):
            for q in range(3): col[q] += w3[q] * s[q] * metal * lit[q] * .8
            break
        for q in range(3): w3[q] *= mix(fres, s[q] + (1 - s[q]) * (1 - face) ** 5, metal)
        if w3[0] + w3[1] + w3[2] < .012: break
        rough = (1 - polish) ** 2; seed = (seed * 16807.) % 2147483647.; r1 = seed / 2147483647.; seed = (seed * 16807.) % 2147483647.; r2 = seed / 2147483647.; ca = math.sqrt((1 - r1) / (1 + (rough * rough * 4 - 1) * r1 + 1e-9)) if rough > .001 else 1.; ca = min(1., ca); sa = math.sqrt(max(0., 1 - ca * ca)); ph = 6.28318 * r2; ax = np.zeros(3); ax[0 if abs(nn[0]) < .8 else 1] = 1; tx = np.cross(ax, nn); tx /= math.sqrt((tx * tx).sum()); ty = np.cross(nn, tx); hv3 = tx * sa * math.cos(ph) + ty * sa * math.sin(ph) + nn * ca; dn = d[0] * hv3[0] + d[1] * hv3[1] + d[2] * hv3[2]; d = d - 2 * dn * hv3
        if d[0] * nn[0] + d[1] * nn[1] + d[2] * nn[2] < .01: d = d + nn * (.02 - (d[0] * nn[0] + d[1] * nn[1] + d[2] * nn[2]))
        d /= math.sqrt((d * d).sum()); o[0], o[1], o[2] = x + nn[0] * 3e-4, y + nn[1] * 3e-4, z + nn[2] * 3e-4
    out[:] = col

@nb.njit(cache=True, fastmath=True)
def picture(pack, data, sheet, ferns, back, eye, fwd, right, up, tan, w, h, spp, sky, row0, row1):
    img = np.zeros((row1 - row0, w, 3), F); c = np.empty(3)
    for j in range(row0, row1):
        for i in range(w):
            s3 = np.zeros(3)
            for s in range(spp):
                fx = (s + .5) / spp; fy = fr(s * .618034 + .31); x = ((i + fx) / w * 2 - 1) * tan * w / h; y = (1 - (j + fy) / h * 2) * tan; d = fwd + right * x + up * y; d /= math.sqrt((d * d).sum()); shade(pack, data, sheet, ferns, back, eye, d, float((j * 7919 + i * 104729 + s * 1299709) % 2147483646 + 1), 5, sky, c)
                for q in range(3): s3[q] += min(c[q], 2.6)
            for q in range(3): img[j - row0, i, q] = s3[q] / spp
    return img

@nb.njit(cache=True, fastmath=True)
def panorama(pack, data, sheet, ferns, back, eye, w, h, spp, sky, most):
    """All round from one place: east at the left edge, then north; the top row looks up. What brass and glass mirror in the game."""
    img = np.zeros((h, w, 3), F); c = np.empty(3); d = np.empty(3)
    for j in range(h):
        for i in range(w):
            s3 = np.zeros(3)
            for s in range(spp):
                a = (i + (s + .5) / spp) / w * 2 * math.pi; e = (.5 - (j + fr(s * .618034 + .31)) / h) * math.pi; d[0] = math.cos(e) * math.cos(a); d[1] = math.sin(e); d[2] = math.cos(e) * math.sin(a); shade(pack, data, sheet, ferns, back, eye, d.copy(), float((j * 7919 + i * 104729 + s * 1299709) % 2147483646 + 1), 4, sky, c, 1)
                for q in range(3): s3[q] += min(c[q], most)
            for q in range(3): img[j, i, q] = s3[q] / spp
    return img

def finish(img, amount=.10):
    """The game's own bloom, about: what is bright bleeds a little; then straight to the screen, no other curve (the game draws without HDR)."""
    from scipy.ndimage import gaussian_filter as g
    from scipy.ndimage import rank_filter as rank
    m = np.stack([rank(img[..., q], -3, 3) for q in range(3)], -1); lone = img.max(-1) > m.max(-1) * 1.7 + .05; img = np.where(lone[..., None], m, img)   # (specks of a ray that met a lamp by chance)
    x = np.minimum(img, 2.2); h = img.shape[0]; b = sum(g(np.maximum(x - .55, 0), (h * s, h * s, 0)) * k for s, k in ((.006, .5), (.02, .3), (.06, .2))); x = np.clip(x + b * amount * 5, 0, 1); return (np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055) * 255 + .5).astype(np.uint8)
