"""Tools of the winter pair, Дед Мороз and Снегурочка (frost_moroz.py, frost_maiden.py): silver needlework, fur that lies in
locks, combed hair, ice. On top of the king's tools (host_king_tools.py). Metres, x right, y up, z forward; angles 0 in front,
+ towards x. Surface: HostSuitShader/Assets/HostFrost.shader; movement: Mod/HostFrost.cs."""
import json, sys, time
from math import pi, tau, sin, cos, radians, sqrt
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from PIL import Image
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import host_king_tools as kt
from host_king_tools import *
from host_sculpt import atlas, pack, bump, hollows, flood
from cards import Ink
HAIR, ICE, FURRY = 5, 11, 12                                    # kinds of light beside the king's (Frost.cginc)
SACK, STAFF, MUFF, ROPE = 32, 33, 34, 35                       # movements beside the king's
SILVER = (lin('#43352b'), lin('#b3a392'), lin('#fff5e4'))
GOLDEN = (lin('#5d3109'), lin('#cf8f25'), lin('#ffd772'))
ROYAL = dict(dark='#050a26', base='#13265f', light='#3f5fae')
PALEBLUE = dict(dark='#37608f', base='#7ba6d3', light='#cfe4f6')
WINE = dict(dark='#240208', base='#7d0a1a', light='#c02c40')
T0 = time.time(); say = lambda *a: print(f'{time.time() - T0:4.0f} s', *a, flush=True)


def ring(r, a, y): r, a, y = np.broadcast_arrays(np.asarray(r, float), np.asarray(a, float), np.asarray(y, float)); return np.stack((r * np.sin(a), y, r * np.cos(a)), -1)


def outward(q, c=None):
    """The front looks away from the axis (or from c)."""
    g = q.P[::7, ::7]; q.flip = False; v = g * (1, 0, 1) if c is None else g - np.asarray(c, float); q.flip = (q.normals()[::7, ::7] * v).sum() < 0; return q


def dense(front, n, lo=-pi, hi=pi, more=3.):
    """Angles, close together in front."""
    a = np.linspace(lo, hi, 4000); d = np.where(np.abs(a) < front, 1., 1 / more); d = nd.gaussian_filter1d(d, 60, mode='nearest'); c = np.r_[0, np.cumsum((d[1:] + d[:-1]) / 2)]; return np.interp(np.linspace(0, c[-1], n), c, a)


def limb(s):
    """The frame of an arm: (outwards, along it upwards, forward) from the shoulder."""
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0)); d = unit(tip - top); y = -d; z = np.array((0, 0, 1.)); x = np.cross(y, z)
    return lambda a, b, c: top + x * np.asarray(a, float)[..., None] + y * np.asarray(b, float)[..., None] + z * np.asarray(c, float)[..., None]


# ==== cloth
def velvet_(q, X, Y, pal=ROYAL, seed=0, worn=.55, fine=.10, vein=1.):
    """Pile: brushed lighter and darker in soft patches, crushed in places. The folds themselves are lit by the mesh (q.shade)."""
    big, mid, fi = mnoise(X, Y, (.13, .20), 3, seed), mnoise(X, Y, (.030, .055), 3, seed + 1), mnoise(X, Y, .0026, 2, seed + 2); crush = np.abs(mnoise(X, Y, (.05, .09), 3, seed + 5) - .5) * 2; crush = 1 - smooth(.0, .16, crush)
    t = np.clip(.46 + .62 * (big - .5) + .46 * (mid - .5) + .10 * crush * vein, 0, 1); q.albedo = mix(mix(lin(pal['dark']), lin(pal['base']), smooth(.05, .50, t)), lin(pal['light']), smooth(.50, 1.05, t) * worn) * (1 - fine / 2 + fine * fi)[..., None]
    q.relief = q.relief + .0010 * (mid - .5) + .0007 * crush * vein; q.rough = np.full(q.size, .84); q.give = np.clip(.62 + .55 * (big - .5) + .35 * (mid - .5) + .15 * crush * vein, .08, 1); return q


def folds(P, s=9, deep=.62):
    """Light on the backs of the folds, dark in their hollows, for the mesh itself: 1 where the cloth is flat."""
    N = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0))); N = N * np.sign((N * P * (1, 0, 1)).sum(-1).mean())
    out = np.zeros(P.shape[:2])
    for k, w in ((s, .6), (s * 3, .4)): L = np.stack([blur(P[..., i], k) for i in range(3)], -1) - P; c = -(L * N).sum(-1); out += w * np.clip(c / (np.percentile(abs(c), 90) + 1e-9), -1.2, 1.2)
    return 1 + np.where(out > 0, .42 * out, deep * out)


def sew(q, Z, on=1., deep=1., thread=SILVER, stone='#8fd2ff', metal=.94):
    """Metal thread on the cloth of a Part: relief, paint, and its shadow on the pile round it."""
    H, T, L, R = Z; H = H * on; c = smooth(.0003, .0009, H); m = min(q.metres()); near_ = np.clip(blur(c, .0042 / m) * 1.5, 0, 1) * (1 - c); q.albedo = q.albedo * (1 - .70 * near_ * deep)[..., None]; q.relief = q.relief + H + .00020 * (T - .5) * c - .0008 * near_
    k = np.clip(H / .0045, 0, 1); n = noise(q.size, 26, 3, 77); tone = np.clip(.12 + .62 * k * L + .20 * (T - .5) + .30 * (n - .5), 0, 1); a, b, d = thread; col = mix(mix(a, b, smooth(0, .46, tone)), d, smooth(.46, .95, tone) * .9)
    q.albedo = mix(q.albedo, col, c); q.metal = np.maximum(q.metal * (1 - c), c * metal); q.rough = q.rough * (1 - c) + c * (.34 + .16 * (1 - T) + .10 * (n - .5)); q.give = q.give * (1 - c); r = smooth(.4, .6, R) * c; q.albedo = mix(q.albedo, lin(stone), r); q.metal *= 1 - r * .5; q.rough = q.rough * (1 - r) + .08 * r; return c


def cord_line(q, d, at, w, along, thread=SILVER, pitch=.0052):
    """A twisted thread where the field d is `at`."""
    z = np.sqrt(np.clip(1 - ((d - at) / w) ** 2, 0, 1)) * w * .85; sew(q, (z, .5 + .5 * np.sin(tau * (along + d * .6) / pitch), np.ones_like(z), 0 * z), thread=thread)


def pearls_line(q, d, at, r, along, step=None):
    """A row of sewn seed pearls."""
    step = step or r * 2.25; u = (along / step) % 1 - .5; e = np.hypot(u * step, d - at) / r; z = np.sqrt(np.clip(1 - e * e, 0, 1)) * r; c = smooth(.0, .35, z / r); q.relief = np.maximum(q.relief, z) if False else q.relief + z
    q.albedo = mix(q.albedo * (1 - .5 * smooth(1.5, 1., e) * (1 - c))[..., None], lin('#efe9e6') * (.80 + .25 * np.clip(z / r, 0, 1))[..., None], c); q.metal *= 1 - c; q.rough = q.rough * (1 - c) + .20 * c; q.give = q.give * (1 - c) + .5 * c


# ==== needlework
def flake(st, c, r, arms=8, turn=0., stone=True, w=1.):
    """A snowflake of thread: long and short arms with leaves, a stone in its middle."""
    c = np.asarray(c, float)
    for i in range(arms):
        long = i % 2 == 0 or arms == 6; l = r * (1. if long else .74); a = turn + tau * i / arms + pi / 2; d = np.array((cos(a), sin(a))); st.cord([c + d * r * .10, c + d * l * .80], lambda t: .0040 * w * (1.1 - .4 * t) * r / .10, n=24)
        for at, le, an in ((.34, .24, .95), (.56, .27, .85)) if long else ((.40, .26, .95),):
            for s in (-1, 1): st.sprig(c + d * l * at, a + s * an, r * le, r * .060 * w, bend=-s * .20, high=.0040 * r / .10)
        st.sprig(c + d * l * .70, a, l * .33, r * .062 * w, bend=0, high=.0046 * r / .10)
        for s in (-1, 1): st.sprig(c + d * l * .72, a + s * .75, r * .17, r * .044 * w, bend=-s * .2, high=.0036 * r / .10)
        if not long: st.dot(c + d * l * 1.06, r * .036)
    if stone:
        for i in range(12): b = tau * i / 12; st.dot(c + np.array((cos(b), sin(b))) * r * .165, r * .034)
        st.dot(c, r * .118, ruby=True)
    else: st.dot(c, r * .10)


def bird(st, at, s, m=1):
    """The firebird, s metres high, looking to +x (m = -1: the other way): a breast of scales, a lifted wing of single curved fingers, side feathers with
    pearls, and a train of plumes that sweeps down under it, rolls up before it and puts out leaves."""
    P = lambda *q: np.array([(at[0] + m * x * s, at[1] + y * s) for x, y in q]); w = s / .30; one = lambda x, y: P((x, y))[0]
    # The train first, it lies under everything: five plumes side by side, close at the root and at the bend, each with a scroll of its own.
    way = spline(np.array(((-.06, .40), (-.17, .24), (-.20, .04), (-.12, -.13), (.06, -.21), (.25, -.17), (.36, -.03))), 90); n_ = np.gradient(way, axis=0); n_ = unit(np.stack((-n_[:, 1], n_[:, 0]), 1)); u = np.linspace(0, 1, 90)
    for k, (off, end, r) in enumerate(((-.060, 1.0, .070), (-.030, .93, .0), (.0, .86, .062), (.030, .74, .0), (.056, .62, .055))):
        q = (way + n_ * (off * (.35 + .65 * np.sin(pi * np.clip(u * .9 + .08, 0, 1))))[:, None])[:max(int(90 * end), 8)]; path = P(*q); st.cord(path, lambda t, a=(.0054, .0044, .0050, .0040, .0044)[k]: a * (1.05 - .52 * t) * w, n=70)
        if r: d = unit(q[-1] - q[-4]); c = q[-1] + np.array((-d[1], d[0])) * r; e = P(q[-1], c); v = e[0] - e[1]; st.scroll(e[1], r * s, np.arctan2(v[1], v[0]), 1.30 * m, .0032 * w, .0021 * w)
    for k, (t, a, l) in enumerate(((.42, 205, .15), (.52, 235, .17), (.62, 262, .19), (.71, 292, .20), (.80, 322, .20), (.89, 352, .19), (.97, 28, .17))):      # leaves off its outer side, in threes
        o = way[int(t * 89)] + n_[int(t * 89)] * -.058
        for da, dl, h in ((-24, .74, .017), (24, .74, .017), (0, 1., .022)): b = radians(a + da); d = np.array((cos(b), sin(b))); g = np.array((-d[1], d[0])); st.leaf(P(*[o + d * l * dl * x + g * l * .16 * x * x * (1 if da >= 0 else -1) for x in np.linspace(0, 1, 7)]), h * s, high=.0036 * w, base=.0002 * (da == 0))
    # Side feathers off the tail, a pearl on each.
    for k, (x, y, b) in enumerate(((-.50, .44, .05), (-.55, .31, .04), (-.52, .18, .03), (-.44, .065, .02), (-.35, -.03, .01))):
        a_, e = np.array((-.10, .41 - .012 * k)), np.array((x, y)); mid = (a_ + e) / 2 + np.array((0, -.055 + b)); st.leaf(P(*spline(np.array((a_, mid, e)), 14)), (.0185 - .0012 * k) * s, high=.0036 * w, base=.0002 * (k % 2)); st.dot(one(x - .022, y + .006), .0125 * s)
    # The wing: fingers, each apart from the next and curved, the longest in front; coverts over their roots.
    for n, a0, a1, l0, l1, hw, bow, ro, h in ((8, 180, 76, .40, .58, .0215, .36, (-.075, .50), .0040), (6, 174, 84, .24, .30, .0205, .22, (-.045, .53), .0050), (5, 166, 92, .135, .155, .0200, .06, (-.015, .555), .0060)):
        for i in range(n):
            t = i / (n - 1); a = radians(a0 + (a1 - a0) * t); l = l0 + (l1 - l0) * t; o = np.array(ro) + np.array((.060, .040)) * (t - .3); d = np.array((cos(a), sin(a))); g = np.array((d[1], -d[0])); q = [o + d * l * x + g * l * bow * (x * x * 1.5 - .5 * x) * (1.15 - .5 * t) for x in np.linspace(0, 1, 11)]; st.leaf(P(*q), hw * s, high=h * w, base=.0003 * (i % 2))
            if n == 8: st.dot(one(*(q[-1] + (q[-1] - q[-2]) * .30)), .0105 * s)
    # Breast and neck in one line, scales of thread on them.
    st.leaf(P((-.17, .335), (-.09, .375), (.00, .46), (.07, .57), (.105, .68)), .090 * s, high=.0078 * w); st.cord(spline(P((.055, .55), (.120, .65), (.112, .765), (.128, .860), (.180, .905)), 40), lambda t: (.0160 - .0082 * t) * w, n=44)
    for i in range(6):
        for e in range(3): t = i / 5; o = np.array((-.055 + .125 * t, .405 + .185 * t)); g = np.array((-.72, .62)) * (.034 * (e - 1)); st.dot(one(*(o + g + (.010 * (e == 1), .010 * (e == 1)))), .0105 * s * (1.1 - .25 * t), high=.0092 * w)
    st.dot(one(.188, .912), .0330 * s, high=.0092 * w); st.leaf(P((.208, .916), (.250, .914), (.296, .890)), .0145 * s, high=.0060 * w); st.dot(one(.197, .920), .0085 * s, high=.0116 * w, ruby=True)
    for a, l in ((128, .12), (106, .145), (84, .13)): o = np.array((.178, .938)); d = np.array((cos(radians(a)), sin(radians(a)))); st.cord(P(o, o + d * l * .5 + (.004, 0), o + d * l + (-.016, 0)), .0016 * w); st.dot(one(*(o + d * l + (-.018, .004))), .0135 * s)
    for x in (.015, .060): st.cord(P((x, .40), (x + .035, .30), (x + .020, .215)), .0022 * w); [st.cord(P((x + .020, .215), (x + .020 + dx, .178)), .0016 * w) for dx in (-.03, .0, .035)]


def acanthus(st, path, leaves, w0=.0070, w1=.0034, roll=None, fan=.62, first=.05, size=(.085, .017)):
    """A swinging stem, thick at its foot; at both its sides leaves of three fingers that turn over; a scroll with an eye at its end (radius, turns)."""
    P = spline(np.asarray(path, float), 200); d = unit(np.gradient(P, axis=0))
    for i in range(leaves):
        u = first + (1 - first) * (i + .35) / leaves; k = min(int(u * 199), 197); g = 1.12 - .42 * u; e = 1 if i % 2 else -1; a = np.arctan2(d[k, 1], d[k, 0]); l, h = size[0] * g, size[1] * g
        for da, dl, dh, hi, bow in ((fan + .62, .56, .56, .0036, .34), (fan * .45, .74, .56, .0040, .18), (fan, 1., .74, .0050, .28)): st.sprig(P[k], a + e * da, l * dl, h * dh, bend=-e * bow, high=hi * g, base=.0003 * (i % 3))
        st.dot(P[k] + np.array((cos(a + e * (fan + 1.25)), sin(a + e * (fan + 1.25)))) * l * .30, h * .24)
    st.cord(P, lambda t: w0 * (1.15 - .15 * t) + (w1 - w0) * t, n=100, base=.0004)
    if roll:
        a = np.arctan2(d[-1, 1], d[-1, 0]); n_ = np.array((-sin(a), cos(a))) * np.sign(roll[1]); c = P[-1] + n_ * roll[0]; v = P[-1] - c; st.scroll(c, roll[0], np.arctan2(v[1], v[0]), roll[1], w1 * 1.10, .0024, base=.0004); q = np.arctan2(v[1], v[0]) + np.sign(roll[1]) * 1.9; st.sprig(c + roll[0] * np.array((cos(q), sin(q))), q + np.sign(roll[1]) * .75, size[0] * .46, size[1] * .50, bend=-np.sign(roll[1]) * .25, high=.0038)
    return P


def volute(st, foot, m, h, wide, w0=.0088, lean=0., second=True, size=None):
    """One great scroll of the border: from `foot` out and up, h high, rolled in at its end, with leaves on its back and a smaller scroll that parts from it. m: 1 to +x, -1 to -x."""
    x, y = foot; q = lambda a, b: (x + m * a * wide, y + b * h); size = size or (h * .44, h * .088); acanthus(st, [q(0, 0), q(.36, -.05), q(.74, .10), q(.98, .44), q(.94, .78)], 6, w0=w0, w1=w0 * .46, roll=(h * .165, 1.35 * m), size=size)
    if second: acanthus(st, [q(.16, .0), q(.30, .20), q(.34, .44), q(.22, .62)], 3, w0=w0 * .72, w1=w0 * .38, roll=(h * .115, 1.3 * m), size=(size[0] * .74, size[1] * .82))


def palm(st, at, h, half, n=7, spread=1.15):
    """A palm of leaves standing on a pearl."""
    for i in sorted(range(n), key=lambda i: -abs(i - (n - 1) / 2)): t = (i - (n - 1) / 2) / ((n - 1) / 2); st.sprig(at, pi / 2 - t * spread, h * (1 - .36 * abs(t)), half * (1 - .25 * abs(t)), bend=t * .22, high=.0054 - .0012 * abs(t), base=.0004 * (1 - abs(t)))
    st.dot(at, half * .80, high=half * .7)


# ==== fur that lies in locks
def fur_paint(t): return mix(mix(lin('#a59f9d'), lin('#ddd8d4'), smooth(.06, .40, t)), lin('#fbf8f4'), smooth(.40, .85, t))


kt.fur_paint = fur_paint


def pile_locks(name, side, seed, cell=(21, 10.7)):
    """Standing hair from above, gathered into locks and combed downwards; alpha = how high each hair reaches. Goes on over its edges."""
    r = np.random.default_rng(seed); ny, nx = round(side / cell[0]), round(side / cell[1]); C = np.array([((j + .5 + .5 * (i % 2) * 0 + r.uniform(-.36, .36)) / ny * side, (i + .5 + r.uniform(-.34, .34)) / nx * side) for j in range(ny) for i in range(nx)]); tall = r.uniform(.72, 1., len(C)); tone = r.uniform(.90, 1.06, len(C))
    wrap = lambda d: (d + side / 2) % side - side / 2; H, V = np.zeros((side, side)), np.zeros((side, side)); gy, gx = np.mgrid[-10:11, -10:11].astype(float); n = side * side // 6; Y, X = r.random(n) * side, r.random(n) * side
    order = np.empty(n); near = np.empty((n, 3))
    for a in range(0, n, 4000):
        dy, dx = wrap(Y[a:a + 4000, None] - C[None, :, 0]), wrap(X[a:a + 4000, None] - C[None, :, 1]); d = np.hypot(dy / cell[0], dx / cell[1]) * 1.55; k = d.argmin(1); i = np.arange(len(k)); near[a:a + 4000] = np.stack((d[i, k], dy[i, k], dx[i, k]), 1); order[a:a + 4000] = k
    for q in range(n):
        d, dy, dx = near[q]; k = int(order[q]); full = 1 - smooth(.35, 1.10, d); h = np.clip((.26 + .68 * full) * tall[k] + r.normal(0, .055), .06, 1.); way = np.array((.55 * cell[0] - dy, -dx * .9)); way = way / (np.hypot(*way) + 1e-6); l, w = r.uniform(5, 9.5), r.uniform(.60, 1.0)
        s, t = gy * way[0] + gx * way[1], gx * way[0] - gy * way[1]; m = np.clip(1 - np.hypot(t / w, s / l), 0, 1) ** .7 * h; i, j = np.ix_((int(Y[q]) + np.arange(-10, 11)) % side, (int(X[q]) + np.arange(-10, 11)) % side); g = H[i, j]; e = m > g; g[e] = m[e]; H[i, j] = g; g = V[i, j]; g[e] = np.clip((.50 + .44 * full) * tone[k] * r.uniform(.90, 1.08), 0, 1); V[i, j] = g
    c = Card(name, side, side); c.hole = np.clip(H, 0, 1); c.albedo = fur_paint(np.clip(V, 0, 1)); c.height = nd.gaussian_filter(H, .7, mode='wrap') * 6.5; c.rough[:] = .95; c.give[:] = .5; c.ao = np.clip(.68 + .42 * smooth(.1, .70, H), 0, 1); return c


def pelt_locks(name, h, w, seed):
    """The coat itself: lock over lock drawn hair by hair, from above down; goes on over its edges."""
    r = np.random.default_rng(seed); I = Ink(h, w); n = int(h * w / 150); spots = sorted((r.uniform(0, h), r.uniform(0, w)) for _ in range(n))
    for again in (-h, 0):
        for y0, x0 in spots:
            y0 = y0 + again; lean, l, half, tone = r.normal(0, .22), r.uniform(24, 40), r.uniform(5, 8.5), r.uniform(.90, 1.06); u = np.linspace(0, 1, 7)
            for i in range(20):
                q = r.uniform(-1, 1); k = l * (1 - .50 * q * q) * r.uniform(.62, 1.); x = x0 + q * half * (1 - .88 * u ** 1.5) + lean * k * u + r.normal(0, .8) * u; y = y0 + r.uniform(0, 8) + k * u; b = tone * r.uniform(.82, 1.08) * (1 - .22 * abs(q))
                for dx in (-w, 0, w):
                    if x.max() + dx > -2 and x.min() + dx < w + 2: I.stroke(np.stack((x + dx, y), 1), 1.10, .50, (b * .44, b * .98))
    a, v = I.out(); c = Card(name, h, w); v = np.where(a > .3, v, .3); t = np.clip(v * .82 + .18 * blur(v, 6), 0, 1); c.albedo = fur_paint(t); c.height = blur(v, .8) * 4.2; c.rough[:] = .95; c.give[:] = .5; c.ao = np.clip(.50 + .60 * t, 0, 1); return c


def tuft_card(name, h, w, seed, points=4):
    """A lock that leaves the coat: single hairs that lean together into a few fine points, air between them. (Broad ones look like feathers.)"""
    r = np.random.default_rng(seed); I = Ink(h, w); heads = [(x + r.normal(0, .025), r.uniform(.62, .99) * (1 - .55 * abs(x - .5) ** 1.3)) for x in np.linspace(.10, .90, points)]
    for q in range(2):
        for k, (hx, hy) in enumerate(heads):
            for i in range((9, 8)[q]):
                x0 = .5 + (hx - .5) * .72 + r.normal(0, .060); l = hy * r.uniform(.80, 1.); u = np.linspace(0, 1, 10); x = x0 + (hx - x0) * u ** 1.1 + r.normal(0, .012) * np.sin(u * 4 + r.uniform(0, 3)); y = np.minimum(u * l, .992); b = (.72, .92)[q] * r.uniform(.90, 1.08); I.stroke(np.stack((x * (w - 6) + 3, y * (h - 6) + 2), 1), 1.45, .55, (b * .84, b * 1.05))
    a, v = I.out(); c = Card(name, h, w); v = flood(v[..., None], a > .45)[..., 0]; y = np.linspace(0, 1, h)[:, None]; c.hole = np.clip(a * 1.25, 0, 1) * smooth(-.02, .06, y); c.albedo = fur_paint(np.clip(v * .72 + blur(v, 4) * .28, 0, 1)); c.height = blur(v, .9) * 1.6; c.rough[:] = .95; c.give[:] = .5; c.ao = np.clip(.72 + .32 * smooth(0, .5, y) * np.ones((1, w)), 0, 1); return c


def fur_cards():
    K.update(pile=pile_locks('pile', 256, 21), pelt=pelt_locks('pelt', 160, 288, 8), tuft1=tuft_card('tuft1', 150, 64, 22, 4), tuft2=tuft_card('tuft2', 150, 64, 23, 3), tuft3=tuft_card('tuft3', 150, 64, 24, 5)); items.extend(K[n] for n in ('pile', 'pelt', 'tuft1', 'tuft2', 'tuft3'))


def fur_roll(socket, at, n, card_every, spots, long, broad, phi, flow, words=None, flat=False, cells=(44, 8), span=(2.75, -1.95), hair=.040, tile=.17, layers=6, rows=7, seed=0, skip=None, far=True, dark=1.):
    """A roll of long fur. at(u, phi) -> points: u 0..1 along it, phi round it (0 outwards, + up). spots: how many loose locks lie on it. words(P): where it hangs."""
    up = np.array((0, 1., 0)); R = np.random.default_rng(100 + seed); u, f = np.linspace(0, 1, n), np.linspace(pi, -pi, rows); G = np.stack([at(u, np.full(n, a)) for a in f]); third = (rows - 1) // 3; sheet = words is not None; tr = (lambda v: np.swapaxes(v, 0, 1)) if flat else (lambda v: v)
    for i in range(0, n - 1, card_every):
        for j in range(0, rows - 1, third):
            sl = np.s_[j:j + third + 1, i:i + card_every + 1]; g = G[sl]; c = G[:, i:i + card_every + 1].mean((0, 1)); ff = np.broadcast_to(f[j:j + third + 1][:, None], g.shape[:2]); sh = np.where(ff > span[0], .30, np.where(ff < span[1], .30, .74)) * dark; m = words(tr(g)) if sheet else {}
            Piece(socket, tr(g), K['pelt'], out=c, shade=tr(sh), kind=FURRY, motion=SHEET if sheet else 0, **m); pieces[-1].coat = True
            if not far: continue
            uu, f2 = np.meshgrid(u[i:i + card_every + 1:2], f[j:j + third + 1], indexing='xy'); g2 = np.stack([at(uu[k], f2[k]) for k in range(len(f2))]); c2 = np.stack([at(uu[k], f2[k] + pi) for k in range(len(f2))]); on = smooth(-.25, .25, np.minimum(span[0] - f2, f2 - span[1])); g2 = g2 + unit(g2 - (g2 + c2) / 2) * (hair * .55 * on)[..., None]
            Piece(socket, tr(g2), K['pelt'], out=c, near=False, far=True, shade=tr(.40 + .74 * on) * dark, kind=FURRY, motion=SHEET if sheet else 0, **(words(tr(g2)) if sheet else {})); pieces[-1].coat = True
    # The pile: layer over layer of standing hair, each a little higher and further along the comb.
    m0, n0 = cells[1] + 1, cells[0] + 1; u, f = np.linspace(0, 1, n0), np.linspace(*span, m0); B = np.stack([at(u, np.full(n0, a)) for a in f]); C0 = np.stack([(at(u, np.full(n0, a)) + at(u, np.full(n0, a + pi))) / 2 for a in f]); dU, dF = np.gradient(B, axis=1), np.gradient(B, axis=0); nn = unit(np.cross(dU, dF)); nn = nn * np.sign((nn * (B - C0)).sum(-1, keepdims=True).mean()); down = unit(dU if flat else dF); down = unit(down - nn * (down * nn).sum(-1, keepdims=True)); w0 = words(B) if sheet else {}
    Ul, Fl = run(B, 1).mean(0) / tile, run(B, 0).mean(1) / tile; ru, rf = max(1, round(Ul[-1])), max(1, round(Fl[-1])); cu, cf = np.unique(np.linspace(0, cells[0], ru + 1).round().astype(int)), np.unique(np.linspace(0, cells[1], rf + 1).round().astype(int)); thin = np.clip(np.minimum(np.linspace(0, 1, m0), np.linspace(1, 0, m0)) * 5, .25, 1)[:, None]
    for q in range(1, layers + 1):
        z = q / layers; L = hair * thin * np.ones((1, n0)); H = B + (nn * (.92 * z - .16 * z * z)) * L[..., None] + down * (.10 * z + .36 * z * z) * L[..., None] - up * (.10 * z * z) * L[..., None]
        for a0, a1 in zip(cu[:-1], cu[1:]):
            for b0, b1 in zip(cf[:-1], cf[1:]):
                j = np.s_[b0:b1 + 1, a0:a1 + 1]; g = tr(H[j]); e = {k: tr(v[j]) for k, v in w0.items()}; e['fold'] = tr((L * z * 1.2)[j]); Piece(socket, g, K['pile'], out=C0[j].mean((0, 1)), normal=tr(unit(nn + down * .25 * z)[j]), kind=PILE, heat=.08 + .80 * z, shade=(.62 + .48 * z ** .9) * dark, motion=SHEETFUR if sheet else FUR, **e); pieces[-1].coat = True
    # Loose locks: they break the outline and the evenness.
    U = np.linspace(0, 1, 400); wide = np.linalg.norm(np.diff(np.stack([at(U, np.full(400, a)) for a in (0., pi / 2, pi)]), axis=1), axis=2).mean(0); cum = np.r_[0, np.cumsum(wide)]; cum /= cum[-1]
    for count, l0, b0, nearby, away in ((int(spots * 1.5), long * .92, broad * .62, True, False), (spots // 6 if far else 0, long * 1.5, broad * 2.2, False, True)):
        for i in range(count):
            u0 = float(np.interp((i + R.random()) / count, cum, U)); a = R.uniform(*phi); p, nv, du, da = spot(at, u0, a)
            if skip is not None and skip(p): continue
            fl = flow(p, nv, du, da, u0, a, R); fl = unit(fl - nv * (fl @ nv)); acr = np.cross(nv, fl); l, b = l0 * R.uniform(.60, 1.0), b0 * R.uniform(.8, 1.25); lift = R.uniform(.35, .85); w = np.linspace(0, 1, 3); p = p + nv * hair * .42; fl = unit(fl + acr * R.normal(0, .34)); acr = np.cross(nv, fl)
            G = np.stack([[p + (fl * (.80 * k) + nv * (lift * k - lift * .42 * k * k) - up * .16 * k * k) * l + acr * b * v * (1 - .22 * k) for v in (-.5, .5)] for k in w]); m = {k: float(v) for k, v in words(p).items()} if sheet else {}; m['fold'] = (w[:, None] ** 1.5 * np.ones((1, 2))) * l
            Piece(socket, G, K['tuft%d' % (1 + R.integers(3))], normal=nv, shade=np.linspace(.84, 1.00, 3)[:, None] * np.ones((1, 2)) * R.uniform(.96, 1.04) * dark, near=nearby, far=away, kind=FURRY, flip=(np.cross(G[0, 1] - G[0, 0], G[1, 0] - G[0, 0]) @ nv) < 0, motion=SHEETFUR if sheet else FUR, **m)


def spot(at, u0, a):
    u0, a = np.array([u0]), np.array([a]); e = 1e-3; q = at(u0, a)[0]; du, da = at(np.minimum(u0 + e, 1), a)[0] - at(np.maximum(u0 - e, 0), a)[0], at(u0, a + e)[0] - at(u0, a - e)[0]; nv = unit(np.cross(du, da)); c = (at(u0, a)[0] + at(u0, a + pi)[0]) / 2; return q, (nv if nv @ (q - c) > 0 else -nv), unit(du), unit(da)


# ==== hair in locks
WHITE = (lin('#9b98a5'), lin('#dedbe0'), lin('#ffffff'))
BLONDE = (lin('#9a6c36'), lin('#e2b872'), lin('#fff0c4'))


def lock_card(name, h, w, seed, paint=WHITE, tips=3, curl_=.10):
    """A lock of hair, its root above: strands that part and meet again, run out into a few points. give keeps each strand's own shift for the highlights."""
    r = np.random.default_rng(seed); I, S = Ink(h, w), Ink(h, w); heads = [(x, r.uniform(.86, .995) - .16 * abs(x - .5)) for x in np.linspace(.36, .64, tips)]; ph = r.uniform(0, tau, 6)
    bend = lambda u: curl_ * (np.sin(u * 7.5 + ph[0]) * .5 + np.sin(u * 13 + ph[1]) * .25) * smooth(.1, .5, u)
    for q in range(4):
        for i in range((90, 90, 80, 60)[q]):
            x0 = r.uniform(.03, .97) if q < 3 else r.normal(.5, .2); k = heads[int(np.argmin([abs(.36 + .28 * x0 - e[0]) + r.uniform(0, .08) for e in heads]))]; u = np.linspace(0, 1, 26); end = k[1] * r.uniform(.86, 1.) if r.random() < .8 else r.uniform(.6, .9); full = np.clip(1 - smooth(.42, 1.0, u) * .92, .06, 1); x = k[0] * smooth(.35, 1, u) + (1 - smooth(.35, 1, u)) * .5 + (x0 - .5) * full * .98 + bend(u) * full + .020 * np.sin(u * (6 + 5 * r.random()) + r.uniform(0, 6)) * full
            b = (.40, .58, .74, .92)[q] * r.uniform(.80, 1.14); g = r.random(); P = np.stack((np.clip(x, .01, .99) * (w - 6) + 3, u * end * (h - 4) + 1), 1); th = (2.0, 1.7, 1.4, 1.1)[q]; I.stroke(P, th, .55, (b * .86, b)); S.stroke(P, th, .55, g)
    a, v = I.out(); _, g = S.out(); c = Card(name, h, w); ok = a > .45; v, g = flood(v[..., None], ok)[..., 0], flood(g[..., None], ok)[..., 0]; c.hole = np.clip(a * 1.2, 0, 1); lo, md, hi = paint; t = np.clip(v, 0, 1); c.albedo = mix(mix(lo, md, smooth(.16, .56, t)), hi, smooth(.52, .98, t)); c.height = blur(v, .7) * 2.6; c.rough[:] = .5; c.give = np.clip(.15 + .7 * g, 0, 1); c.ao = np.clip(.45 + .65 * smooth(.1, .75, t), 0, 1); return c


def lock(socket, path, wide, thick, out, card, rows=15, cols=5, seed=0, shade=1., far=False, near=True, twist=0., deep=1., **m):
    """A lock along a path: broad across, round on its outer side. wide, thick: half widths, numbers or functions of 0..1; out: which way is outwards (one, or one for each point of the path)."""
    n = rows; even = np.linspace(0, 1, n); u = .45 * even + .55 * (1 - np.cos(pi * even)) / 2; S = spline(np.asarray(path, float), 160); S = np.stack([np.interp(u, np.linspace(0, 1, 160), S[:, i]) for i in range(3)], 1); m = {k: (np.interp(u, even, v) if np.ndim(v) == 1 and len(v) == n else v) for k, v in m.items()}; d = unit(np.gradient(S, axis=0)); O = np.asarray(out, float); O = np.broadcast_to(O, (n, 3)) if O.ndim == 1 else np.stack([np.interp(u, np.linspace(0, 1, len(O)), O[:, i]) for i in range(3)], 1); O = unit(O - d * (O * d).sum(1, keepdims=True)); B = np.cross(d, O); t = twist * u if np.isscalar(twist) else np.array([twist(k) for k in u]); O, B = O * np.cos(t)[:, None] + B * np.sin(t)[:, None], B * np.cos(t)[:, None] - O * np.sin(t)[:, None]
    f = lambda v: np.array([v(k) for k in u]) if callable(v) else np.full(n, v); W, H = f(wide)[:, None], f(thick)[:, None]; a = np.linspace(-1, 1, cols); G = np.stack([S + B * W * x + O * H * (1 - abs(x) ** 2.2) - O * H * .55 * abs(x) ** 3 for x in a], 1); g = {k: (v[:, None] * np.ones((1, cols)) if np.ndim(v) == 1 and len(v) == n else v) for k, v in m.items()}
    sh = np.asarray(shade, float); sh = np.interp(u, np.linspace(0, 1, len(sh)), sh)[:, None] * np.ones((1, cols)) if sh.ndim == 1 else sh * np.ones((n, cols)); sh = sh * (1 - .20 * deep * np.abs(a) ** 2)[None]; fl = (np.cross(G[n // 2, -1] - G[n // 2, 0], G[n // 2 + 1, cols // 2] - G[n // 2 - 1, cols // 2]) @ O[n // 2]) < 0; Piece(socket, G, card, shade=sh, kind=HAIR, near=near, far=False, flip=fl, **g)
    if far: k = np.unique(np.linspace(0, n - 1, max(5, n // 3 + 1)).round().astype(int)); c = [0, cols // 2, cols - 1]; Piece(socket, G[np.ix_(k, c)], card, shade=sh[np.ix_(k, c)], kind=HAIR, near=False, far=True, flip=fl, **{a_: (v[np.ix_(k, c)] if np.ndim(v) == 2 else v) for a_, v in g.items()})
    return S


# ==== ice, metal, stones
def stone_cards():
    n, m = noise((150, 150), 34, 4, 201), noise((150, 150), 9, 3, 202); scr = noise((150, 150), (1.6, 60), 2, 203)
    for name, a, b, d in (('silver', '#7f7873', '#c4beb9', '#fffaf2'), ('gold', '#a8691f', '#e8ad45', '#ffe9a4')): K[name] = c = Card(name, 150, 150); c.albedo = mix(mix(lin(a), lin(b), smooth(.25, .6, n)), lin(d), smooth(.55, .9, m) * .55); c.metal[:] = 1; c.rough = np.clip(.22 + .25 * (n - .5) + .14 * (scr - .5), .08, 1); c.height = 1.1 * m + .5 * scr
    for name, lo, hi in (('cord', '#a87428', '#ffdf92'), ('silk', '#77706c', '#f7f2ec')):
        K[name] = c = Card(name, 40, 340); a = np.linspace(0, 1, 40)[:, None]; x = np.arange(340)[None]; tw = .5 + .5 * np.sin(tau * (x / 20 + a * 2)); f = .5 + .5 * np.sin(tau * (x / 3.2 - a * 9)); q = noise((40, 340), 30, 4, 9); c.albedo = mix(lin(lo), lin(hi), smooth(.02, .80, tw * .82 + .18 * f)) * (.82 + .36 * q[..., None]); c.metal[:] = .55; c.rough = .36 + .2 * q; c.give[:] = .4; c.height = tw ** .6 * 2.4 + .35 * f; c.ao = np.clip(.50 + .60 * tw, 0, 1)
    # Ice: flaws and veils inside, a cold light of its own.
    K['ice'] = c = Card('ice', 170, 128); v = noise((170, 128), (40, 16), 4, 301); cr = np.abs(noise((170, 128), (26, 20), 3, 302) - .5) * 2; crack = 1 - smooth(0, .10, cr); c.albedo = mix(mix(lin('#5f9fe6'), lin('#c3e0ff'), v), lin('#ffffff'), crack * .6); c.rough[:] = .06; c.height = 1.2 * v + 1.5 * crack; c.glow = (lin('#5fa9ff') * (.10 + .55 * v[..., None] ** 2) + crack[..., None] * .35); c.give = np.clip(.3 + .7 * v, 0, 1)
    K['pearl'], K['aqua'], K['diamond'], K['felt'] = swatch('pearl', 32, '#efe9e4', 0, .16, .5, wear=.05), swatch('aqua', 32, '#86c9f7', .1, .05, wear=.12), swatch('diamond', 32, '#dcebfa', .1, .05, wear=.05), None
    K.pop('felt'); items.extend(K[n_] for n_ in ('silver', 'gold', 'cord', 'silk', 'ice', 'pearl', 'aqua', 'diamond'))


def crystal(socket, at, way, long, half, card=None, side=(0, 0, 1), sides=4, waist=.28, flatten=.6, foot=.0, heat=1., **m):
    """A long cut crystal from `at` along `way`: broad at its waist, sharp at the end."""
    d = unit(np.asarray(way, float)); s = unit(np.cross(d, side)); o = np.cross(s, d); a = np.linspace(0, tau, sides + 1) + (0 if sides == 4 else pi / sides); at = np.asarray(at, float); row = lambda k, r: at + d * long * k + s * (np.cos(a) * half * r)[:, None] + o * (np.sin(a) * half * r * flatten)[:, None]
    Piece(socket, np.stack((row(foot, .34), row(waist, 1.), row(1., .003))), card or K['ice'], kind=ICE, flat=True, heat=heat, out=at + d * long * waist, **{'far': True, **m})


def tassel(socket, top, down, long, half, card='cord', n=9, side=(1, 0, 0), knob=True, words=None, **m):
    """A silk tassel: a turned head and a skirt of cords."""
    d = unit(np.asarray(down, float)); top = np.asarray(top, float); f = lambda G: words(G) if words else {}
    G = lathe([(half * .30, 0), (half * .74, -long * .05), (half * .80, -long * .12), (half * .52, -long * .19), (half * .66, -long * .215)], top, -d * -1 * -1, n); Piece(socket, G, K['gold' if card == 'cord' else 'silver'], out=top + d * long * .1, far=True, shade=1.25, sky=.95, **f(G), **m)
    G = lathe([(half * .50, -long * .20), (half * .84, -long * .30), (half * .95, -long * .62), (half * 1.02, -long * .985), (half * .55, -long)], top, -d * -1 * -1, n); Piece(socket, G, K['skirt_' + card], out=top + d * long * .6, far=True, shade=1.35, sky=.92, **f(G), **m)


def skirt_cards():
    """The hanging cords of a tassel: gold silk and silver."""
    for name, lo, hi in (('cord', '#a06a20', '#ffe6a6'), ('silk', '#6d6865', '#f8f4f0')):
        h, w = 130, 170; r = np.random.default_rng(5); c = Card('skirt_' + name, h, w); x = np.arange(w)[None] + 1.4 * np.sin(np.linspace(0, 5, h))[:, None]; s = np.interp(x.ravel() % w, np.arange(w), nd.gaussian_filter1d(r.random(w), .9, mode='wrap')).reshape(h, w); s = np.clip((s - .30) / .42, 0, 1); f = .5 + .5 * np.sin(tau * (x / 5.0)); t = np.clip(.55 * s + .45 * f, 0, 1); y = np.linspace(0, 1, h)[:, None]
        band = np.exp(-((y - .055) / .030) ** 2); c.albedo = mix(lin(lo), lin(hi), t) * (.55 + .5 * smooth(0, .5, y))[..., None]; c.albedo = mix(c.albedo, lin(hi) * .8, band); c.metal[:] = .30; c.rough[:] = .42; c.give[:] = .8; c.height = f * 1.6 + s * 1.2 + band * 3; c.ao = np.clip(.42 + .7 * t, 0, 1); K[c.name] = c; items.append(c)


# ==== the whole of it
def finish(rig_path, out, tex, number, chains, extra_words=None, rays=110, small_mask=False):
    rig = json.loads(Path(rig_path).read_text()); say(len(pieces), 'pieces; atlas filled to', pack(items, SIDE))
    for q in parts:
        if getattr(q, 'same', None): q.at = q.same.at
    for _ in range(0 if any(p.normal is not None for p in pieces) else 30): Piece('Body Top', np.array([[(0, .5, 0), (.01, .5, 0)], [(0, .49, 0), (.01, .49, 0)]]), next(iter(K.values())), normal=(0, 0, 1.), near=False)      # (the shade of fur is asked of its locks)
    kt.shade_all(rig_path, rays); say('shade')
    for p in pieces:
        if getattr(p, 'round', None) is not None: p.normal = p.round          # (a tube cut into lengths keeps one smooth skin)
        if p.kind == HAIR and p.fixed is None: p.shade = np.asarray(p.shade) * (1.04 / (.52 + .52 * p.sky)) ** .6; p.sky = p.sky ** .5
    for q in items:
        if isinstance(q, Part) and q.shaded is not None: q.albedo *= mix(np.array(getattr(q, 'under', (.40, .42, .52))), np.ones(3), smooth(.06, .72, q.shaded)); q.shaded = .12 + .88 * q.shaded
    Path(tex).mkdir(parents=True, exist_ok=True); stem = f'suit{number}'; atlas(items, SIDE, tex, stem); f = Path(tex) / f'{stem}_normal.png'; v = np.asarray(Image.open(f).convert('RGB'), float) / 127.5 - 1; v = unit(v.reshape(SIDE // 2, 2, SIDE // 2, 2, 3).mean((1, 3))); Image.fromarray(((v * .5 + .5) * 255 + .5).clip(0, 255).astype('u1')).save(f); say('pictures')
    M = Mesh(rig, SIDE); M.words = dict(chains=chains, **(extra_words or {})); lines = [np.array(c['at']) for c in chains]; plain = M.add
    def add(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., extra=0., fold=0.):
        if np.ndim(motion) == 0 and motion in (LINE, SACK):
            L = lines[int(round(float(np.ravel(extra)[0])))]; x = np.broadcast_to(np.asarray(weight, float), (len(P),)).clip(0, 1) * (len(L) - 1); i = np.arange(len(L)); D = unit(np.gradient(L, axis=0)); pivot = np.stack([np.interp(x, i, L[:, j]) for j in range(3)], 1); axis = unit(np.stack([np.interp(x, i, D[:, j]) for j in range(3)], 1))
        plain(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion, pivot, axis, weight, extra, fold)
    M.add = add
    for q in parts:
        if getattr(q, 'same', None): bump(q)
        M.part(q, items)
    for p in pieces:
        if p.near: p.add(M, False)
        if p.far: p.add(M, True)
    Path(out).mkdir(parents=True, exist_ok=True); M.write(Path(out) / f'{stem}.bin'); lighter(Path(out) / f'{stem}.bin'); say('mesh'); count = {}
    for p in pieces: g = p.G.shape; q = {PILE: 'pile', FURRY: 'fur', HAIR: 'hair', ICE: 'ice'}.get(p.kind, p.socket) + (' near' if p.near else ' far'); count[q] = count.get(q, 0) + 2 * (g[0] - 1) * (g[1] - 1)
    say('triangles', count)


def lighter(path):
    """The finished suit with its numbers rounded to what anybody can see (an eighth of a millimetre, a degree at most): the same file, half the size."""
    import struct, zlib
    b = zlib.decompress(Path(path).read_bytes(), -15); out = bytearray(b); p = 8; I = lambda: struct.unpack_from('<i', b, p)[0]
    p += 4 + I()
    n = I(); p += 4
    for _ in range(n): p += 4 + I() + 28
    k = I(); p += 4
    def even(at, count, width, steps):
        q = np.frombuffer(b, '<f4', count * width, at).reshape(count, width).copy()
        for i, s in enumerate(steps): q[:, i] = np.round(q[:, i] * s) / s
        q[q == 0] = 0; out[at:at + q.nbytes] = q.astype('<f4').tobytes(); return at + q.nbytes
    for _ in range(k):
        p += 4 + I(); _, _, n, m = struct.unpack_from('<4i', b, p); p += 16; p = even(p, n, 3, (8192,) * 3); p = even(p, n, 3, (128,) * 3); p += 4 * n
        p = even(p, n, 4, (64, 64, 64, 1)); p = even(p, n, 4, (4096, 4096, 4096, 1)); p = even(p, n, 4, (256, 256, 256, 1024)); p = even(p, n, 4, (16384, 16384, 512, 4096)); p += 2 * m
    assert p == len(b), (p, len(b)); z = zlib.compressobj(9, zlib.DEFLATED, -15); Path(path).write_bytes(z.compress(bytes(out)) + z.flush()); say('file', Path(path).stat().st_size)


def line_words(P): return [[round(float(v), 4) for v in p] for p in P]
