"""The prisoner's robe as RED approved it (28 Dec): a striped felt nightshirt, a nightcap with a pompon, patches with big stitches, two unequal
buttons, soot at the hem, an iron ring round the left ankle. Face, hands and feet stay bare: they show the player's own colour.

<python with numpy, scipy, Pillow> prisoner.py rig.json OUT_DIR TEX_DIR [--ball Map/PrisonBauble.glb] [--number 24]
writes suit5.bin, digits.png and suit5_*.png; --number paints a number and the bauble into them, for pictures only.
Tools: host_sculpt.py and host_king_tools.py; surface HostAtlas (kind 0), cloth on the chains of HostChains.cs. The number is the game's to write:
words.number.chest and .back are the places on the two patches (at, normal, uv, triangles, in the frame of socket Body Top), words.shackle is the
eye of the iron ring in the frame of Leg Left, where the glass bauble's chain begins. Metres, x right, y up, z forward;
angle 0 is the front, his left hand is at -x."""
import json, sys, time
from math import cos, pi, radians, sin, sqrt as sqrt_, tau
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, str(Path(__file__).resolve().parent))
from host_king_tools import Card, K, Mesh, Part, Piece, SIDE, blur, fit, items, lathe, lin, mix, mnoise, noise, parts, pieces, run, smooth, spline, swatch, tube, unit, valleys
from host_sculpt import atlas, bake, bump, pack
SHEET, LINE, T0 = 30, 31, time.time()
def say(*a): print(f'{time.time() - T0:5.0f} s', *a, flush=True)
def ring(r, a, y): r, a, y = np.broadcast_arrays(np.asarray(r, float), np.asarray(a, float), np.asarray(y, float)); return np.stack((r * np.sin(a), y, r * np.cos(a)), -1)
def outward(q, c=None): c = q.P.mean(1, keepdims=True) if c is None else c; q.flip = False; q.flip = bool(((q.P - c) * q.normals()).sum() < 0); return q
def put(q, low, **k):
    q.low, q.kind, q.heat = low, 0, 0.
    for a, v in k.items(): setattr(q, a, v)
    parts.append(q)
    if getattr(q, 'same', None) is None: items.append(q)
    return q
def along(points, v):
    """Points of a smooth line at even steps of its length."""
    S = spline(np.array(points, float), 600); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(S, axis=0), axis=1))]; return np.stack([np.interp(v * d[-1], d, S[:, i]) for i in range(S.shape[1])], -1), d[-1]


# ---- wool
NIGHT, DAY, CREAM, SOOT, THREAD = lin('#272426'), lin('#c4aa8a'), lin('#dcc7a6'), lin('#17130f'), lin('#d9cba8'); YARN = lin('#7a4a26')
def wool(q, X, Y, base, seed=0, fold=16, soft=1.):
    """Thick felted wool: nap in two directions, pills, thin where it is rubbed, darker down in the folds."""
    big, mid = mnoise(X, Y, .070, 4, seed), mnoise(X, Y, .011, 3, seed + 1); nap = (mnoise(X + .5 * Y, Y, (.0024, .011), 2, seed + 2) + mnoise(X, Y - .4 * X, (.011, .0026), 2, seed + 3)) / 2
    pills = smooth(.70, .84, mnoise(X, Y, .0075, 2, seed + 4)); v = valleys(q, fold) if fold else np.zeros_like(X); base = np.broadcast_to(base, X.shape + (3,))
    c = base * (.76 + .48 * big)[..., None] * (.66 + .68 * nap)[..., None] * (1 + .20 * v)[..., None] * (1 + .10 * pills)[..., None]; rub = smooth(.62, 1.05, .55 * v + .75 * big)[..., None] * .22; c = c * (1 - rub) + (c * .55 + lin('#8d8371') * .45) * rub
    q.albedo = np.clip(c, 0, 1); q.metal = np.zeros_like(X); q.rough = np.clip(.95 - .06 * nap, 0, 1); q.give = .10 + .10 * nap; q.relief = q.relief + soft * (.0011 * (nap - .5) + .0010 * (mid - .5) + .0016 * (big - .5) + .0006 * pills); return v
def stripes(S, edges, X, Y, seed=0, first=NIGHT, second=DAY):
    """Bands across the cloth, sewn from strips: the edge wanders a little, and a seam lies in it."""
    s = S + .0050 * (mnoise(X, Y, .09, 3, seed) - .5) + .0022 * (mnoise(X, Y, .006, 2, seed + 1) - .5); dark = np.zeros_like(S); seam = np.full_like(S, 9.)
    for i, (a, b) in enumerate(zip(edges, edges[1:])):
        if i % 2 == 0: dark = np.maximum(dark, smooth(a - .0009, a + .0009, s) * (1 - smooth(b - .0009, b + .0009, s)))
    for e in edges[1:-1]: seam = np.minimum(seam, np.abs(s - e))
    return mix(np.broadcast_to(second, S.shape + (3,)), np.broadcast_to(first, S.shape + (3,)), dark), dark, seam
def seamed(q, seam, deep=.0012): k = np.exp(-(seam / .0014) ** 2); q.relief -= deep * k; q.albedo *= (1 - .45 * k)[..., None]


class Cut:
    """A place on a part, measured in metres from its middle: x to the right as one looks at it, y up."""
    def __init__(s, q, row, col, mx=None, my=None, turn=0.):
        s.q, s.row, s.col = q, row, col; h, w = q.size; r, c = int(row), int(col) % w; g = lambda a, b: np.linalg.norm(a - b); d = 8
        s.my = my or g(q.P[min(r + d, h - 1), c], q.P[max(r - d, 0), c]) / (min(r + d, h - 1) - max(r - d, 0)); a, b = max(c - d, 0), min(c + d, w - 1); s.mx = mx or g(q.P[r, a], q.P[r, b]) / (b - a); s.c, s.s = cos(turn), sin(turn); s.way = 1
        # The columns run to his left or to his right: a picture must be read the right way round from outside.
        n = q.normals()[r, c]; across = q.P[r, b] - q.P[r, a]; s.way = -1 if np.cross((0, 1, 0), n) @ across > 0 else 1               # (left-handed: who looks at him has -x on the right)
    def px(s, x, y): x, y = x * s.c - y * s.s, x * s.s + y * s.c; return s.row - y / s.my, s.col + s.way * x / s.mx
    def window(s, reach):
        h, w = s.q.size; r0, r1 = max(0, int(s.row - reach / s.my)), min(h, int(s.row + reach / s.my) + 2); c0, c1 = max(0, int(s.col - reach / s.mx)), min(w, int(s.col + reach / s.mx) + 2); R, C = np.mgrid[r0:r1, c0:c1].astype(float); x, y = s.way * (C - s.col) * s.mx, (s.row - R) * s.my; return np.s_[r0:r1, c0:c1], x * s.c + y * s.s, -x * s.s + y * s.c
    def thread(s, a, b, half=.0024, high=.0022, colour=THREAD, seed=0):
        """One stitch of thick yarn from a to b; it presses the cloth down where it goes in."""
        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2); r, c = s.px(*mid); q = Cut.__new__(Cut); q.__dict__.update(s.__dict__); q.row, q.col = r, c; reach = np.hypot(b[0] - a[0], b[1] - a[1]) / 2 + .008; at, X, Y = q.window(reach)
        if X.size == 0: return
        d = np.array(b) - np.array(a); l = np.hypot(*d); d = d / l; u, v = X * d[0] + Y * d[1], -X * d[1] + Y * d[0]; over = np.maximum(np.abs(u) - l / 2 + half, 0); e = np.hypot(over, v) / half; k = np.sqrt(np.clip(1 - e ** 2, 0, 1)); on = smooth(1.06, .90, e); Q = s.q
        press = np.exp(-(np.maximum(np.abs(u) - l / 2, 0) ** 2 + v ** 2) / (half * 1.9) ** 2) * (1 - on); Q.albedo[at] *= (1 - .55 * press)[..., None]; Q.relief[at] -= .0009 * press; twist = .5 + .5 * np.sin((u * .8 + v * 1.4) * tau / .0032); Q.relief[at] = np.where(on > 0, np.maximum(Q.relief[at], Q.relief[at] * .4 + high * k * (.86 + .14 * twist)), Q.relief[at]); tone = np.random.default_rng(seed).uniform(.82, 1.06)
        Q.albedo[at] = mix(Q.albedo[at], np.broadcast_to(colour * tone, X.shape + (3,)) * (.62 + .30 * k + .16 * twist)[..., None], on); Q.rough[at] = Q.rough[at] * (1 - on) + .8 * on; Q.give[at] *= 1 - .6 * on
    def sewn(s, outline, step=.030, inside=.013, outside=.009, half=.0024, colour=THREAD, seed=0, jitter=.12):
        """Big blanket stitches over the edge of a patch, none like the next."""
        L = np.asarray(outline, float); L = np.r_[L, L[:1]]; d = np.r_[0, np.cumsum(np.hypot(*np.diff(L, axis=0).T))]; n = max(4, int(round(d[-1] / step))); r = np.random.default_rng(seed)
        for i in range(n):
            t = ((i + .5 + r.uniform(-jitter, jitter)) / n) * d[-1]; p = np.array([np.interp(t, d, L[:, k]) for k in (0, 1)]); e = np.array([np.interp((t + .004) % d[-1], d, L[:, k]) for k in (0, 1)]) - np.array([np.interp((t - .004) % d[-1], d, L[:, k]) for k in (0, 1)]); e /= max(np.hypot(*e), 1e-9); o = np.array((e[1], -e[0])); o = o if o @ p > 0 else -o; a = r.uniform(-.22, .22); o = np.array((o[0] * cos(a) - o[1] * sin(a), o[0] * sin(a) + o[1] * cos(a))); s.thread(p - o * inside * r.uniform(.85, 1.15), p + o * outside * r.uniform(.8, 1.2), half, colour=colour, seed=seed * 97 + i)
    def patch(s, inside_, reach, colour, seed=0, thick=.0030):
        """A second piece of cloth laid on; `inside_(x, y)`: metres to its edge."""
        at, X, Y = s.window(reach); d = inside_(X, Y) + .0016 * (mnoise(X + 3, Y + 3, .010, 2, seed + 9) - .5); on = smooth(-.0008, .0008, d); q = Part('tmp', 'Body Top', np.dstack((X, Y, 0 * X))); wool(q, X, Y, colour, seed, 0); Q = s.q; gone = np.exp(-(np.maximum(-d, 0) / .0045) ** 2) * (1 - on); Q.albedo[at] *= (1 - .55 * gone)[..., None]
        Q.albedo[at] = mix(Q.albedo[at], q.albedo * (.86 + .14 * smooth(0, .006, d))[..., None], on); Q.relief[at] = Q.relief[at] * (1 - .7 * on) + on * (thick * np.sqrt(np.clip(1 - (1 - np.clip(d / .004, 0, 1)) ** 2, 0, 1)) + q.relief); Q.give[at] = Q.give[at] * (1 - on) + q.give * on
def box_(hw, hh, r): return lambda x, y: r - (np.hypot(np.maximum(np.abs(x) - hw + r, 0), np.maximum(np.abs(y) - hh + r, 0)) + np.minimum(np.maximum(np.abs(x) - hw + r, np.abs(y) - hh + r), 0))
def box_line(hw, hh, r=.012):
    out = []
    for cx, cy, a in ((hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180), (hw - r, -hh + r, 270)): out += [(cx + r * cos(radians(a + t)), cy + r * sin(radians(a + t))) for t in (0, 30, 60, 90)]
    return out
def calm(q, k):
    """Where a part is cut in two, both halves must smooth to the same edge: the broad swell of the relief is taken out there."""
    d = np.abs(np.arange(q.size[0]) - k)[:, None]; q.relief = q.relief - blur(q.relief, 6) * smooth(34, 16, d)
def rounded(q, n=70):
    """What goes round has no beginning: the last columns run into the first ones."""
    t = smooth(0, 1, np.linspace(0, 1, n))[None]; i = np.arange(n)[::-1]
    for a in ('relief', 'albedo', 'rough', 'give', 'metal'): A = getattr(q, a); w = t if A.ndim == 2 else t[..., None]; A[:, -n:] = A[:, -n:] * (1 - w) + A[:, i] * w
    q.closed = True; return q
def split(q, k, low, **m):
    """The part below row k as a part of its own, so that only it hangs on the chains."""
    calm(q, k)
    z = Part(q.name + ' below', q.socket, q.P[k:], q.closed, q.flip)
    for a in ('relief', 'albedo', 'metal', 'rough', 'give', 'glow', 'hole'): setattr(z, a, getattr(q, a)[k:].copy()); setattr(q, a, getattr(q, a)[:k + 1].copy())
    for a in ('weight', 'extra', 'fold'): setattr(z, a, np.zeros(z.size)); setattr(q, a, np.zeros((k + 1, q.P.shape[1])))
    q.P = q.P[:k + 1]; return put(z, low, **m)


# ---- the nightshirt
OV, COLS, CHAINS, WORDS = .185, 12, [], {}
PROFILE = [(.258, 1.226), (.286, 1.214), (.312, 1.185), (.328, 1.130), (.337, 1.04), (.346, .92), (.360, .80), (.378, .66), (.402, .52), (.430, .40), (.453, .315), (.468, .262)]
CHEST = (.385, .972, .19)                                                                   # the number on the chest: angle to his left, height, and the angle the cloth is laid flat to
EDGES = [-.10, .130, .248, .374, .490, .620, .742, .872, 1.30]
def robe():
    h, w = 800, 2030; v = np.linspace(0, 1, h); (rp, L) = along(PROFILE, v); r0, y0 = rp[:, 0][:, None], rp[:, 1][:, None]; v = v[:, None]; u = np.linspace(0, 1, w)[None]; f_ = OV / (tau + 2 * OV); a = -OV + (tau + 2 * OV) * u
    a = a + .190 * v ** 3.0 * smooth(3.0 * f_, 0, u) - .205 * v ** 3.0 * smooth(1 - 3.0 * f_, 1, u)                                          # the two edges part a little towards the hem
    d = np.abs(np.angle(np.exp(1j * a))); a2 = a + .20 * np.sin(2 * a + .6) + .07 * np.sin(5 * a + 2.); f = 2 * np.abs(np.cos(4.5 * a2 + .35)) ** .82 - 1 + .30 * np.sin(13 * a2 + 1.); amp = (.82 + .30 * np.sin(3 * a + 1.)) * (1 - .55 * np.exp(-(d / .42) ** 2))
    r = r0 + (.0025 + .0275 * v ** 1.35) * f * amp + .012 * np.cos(a) * np.exp(-((y0 - .84) / .17) ** 2) + .0125 * smooth(1 - 3.2 * f_, 1 - 1.7 * f_, u) * smooth(0, .10, v) - .0035 * smooth(3 * f_, 0, u); y = y0 - .010 * f * amp * v ** 3 + .004 * np.sin(2 * a + 1) * v
    ac, yc, an = CHEST; g = -np.angle(np.exp(1j * a)); at = smooth(.150, .075, np.abs(g - ac) * .34) * smooth(.150, .085, np.abs(y0 - yc)); j = int(np.abs(y0[:, 0] - yc).argmin()); flat = (np.interp(ac, np.sort(g[0]), r[j][np.argsort(g[0])]) + .55 * (r0 - r0[j])) * cos(ac - an) / np.maximum(np.cos(g - an), .5); r = r * (1 - at) + flat * at
    q = outward(Part('robe', 'Body Top', ring(r, a, y)), np.array((0, 0, 0)) + np.stack((0 * y0[:, 0], y0[:, 0], 0 * y0[:, 0]), -1)[:, None]); X = a * .37 * np.ones((h, 1)); S = v * L * np.ones((1, w)); Y = -S
    # Creases of thick cloth: from the armpits down across, and where the buttons pull.
    side = np.abs(np.abs(np.angle(np.exp(1j * a))) - pi / 2); q.relief += .0060 * np.sin((S - .55 * side) * 62 + 3 * mnoise(X, Y, .10, 2, 5)) * np.exp(-(side / .55) ** 2) * np.exp(-((S - .27) / .11) ** 2)
    for s_ in (.118, .272): q.relief += .0034 * np.cos((d * .34) * 0 + np.arctan2(S - s_, d * .34) * 9) * np.exp(-((np.hypot(S - s_, d * .34) - .062) / .034) ** 2)
    base, dark, seam = stripes(S, EDGES, X, Y, 11); wool(q, X, Y, base, 21, 22); seamed(q, seam)
    up = L - S; over = np.minimum(1 - u, u) * (tau + 2 * OV) * .40                                                                          # the hem turned up and sewn, the front edge faced
    roll = np.sqrt(np.clip(1 - ((up - .010) / .010) ** 2, 0, 1)) * .0045; q.relief += roll; q.relief -= .0016 * np.exp(-((up - .034) / .0016) ** 2); q.albedo *= (1 - .35 * np.exp(-((up - .034) / .0022) ** 2))[..., None]; q.relief += .0022 * smooth(.024, .020, over); q.albedo *= (1 - .40 * np.exp(-((over - .0235) / .0016) ** 2) * smooth(.02, .05, S))[..., None]
    # Soot: he kneels in the coal. Thick at the hem, in tongues upwards, a hand's print or two.
    n = mnoise(X, Y, (.030, .055), 4, 71); m = mnoise(X, Y, .012, 3, 72); tongue = up + .085 * (mnoise(X, 0 * Y, .060, 3, 74) - .5) + .050 * (n - .5); s_ = .85 * smooth(.165, -.010, tongue) * (.55 + .9 * n * (.6 + .8 * m)) + (.55 * smooth(.46, .80, .40 * n + .60 * m) + .45 * smooth(.58, .72, mnoise(X, Y, .0065, 2, 76))) * smooth(.25, .03, tongue); s_ = np.clip(np.maximum(s_, .42 * smooth(.62, .82, mnoise(X, Y, .050, 4, 73)) * smooth(.15, .55, S)), 0, 1); q.albedo = mix(q.albedo, SOOT * (.8 + .5 * m)[..., None], s_ * .84); q.give *= 1 - .7 * s_
    low = lambda x: int(np.clip(x / L, 0, 1) * (h - 1)); col = lambda ang: (ang + OV) / (tau + 2 * OV) * (w - 1); at_y = lambda yy: int(np.abs(y0[:, 0] - yy).argmin())
    # The two number patches, big stitches round them. (His left is at -x, that is 2 pi - angle.)
    for name, ang, yy, hw, hh, turn in (('chest', tau - CHEST[0], CHEST[1], .082, .072, -.035), ('back', pi, .985, .150, .120, .02)):
        c = Cut(q, at_y(yy), col(ang), turn=turn); c.patch(box_(hw, hh, .012), max(hw, hh) * 1.5 + .02, CREAM, 81 if name == 'chest' else 85); c.sewn(box_line(hw, hh), .042 if name == 'back' else .036, .017, .012, .0036 if name == 'back' else .0031, colour=YARN, seed=3 if name == 'chest' else 4, jitter=.16); WORDS[name] = (c, hw * .78, hh * .78)
    k = low(EDGES[3]); z = split(q, k, (15, 62), motion=SHEET); hz = z.size[0]; z.weight = np.linspace(0, 1, hz)[:, None] * np.ones((1, w)); z.extra = np.clip(u * (COLS - 1), 0, COLS - 1.001) * np.ones((hz, 1)); put(q, (13, 62)); q.whole = z
    for i in range(COLS): CHAINS.append(dict(at=[[round(float(t), 4) for t in z.P[int(j), int(round(i / (COLS - 1) * (w - 1)))]] for j in np.linspace(0, hz - 1, 4)], side=i + 1 if i < COLS - 1 else -1, on='body', stiff=1.45, weight=1.7, damp=1.05, wind=.8, thick=.024))
    # Two buttons that never were a pair, sewn on with a cross.
    for i, (yy, R, col_, col2, rim) in enumerate(((1.118, .0500, '#c08a3c', '#7d4d17', 1.), (.962, .0480, '#92301f', '#4d130c', .8))): j = at_y(yy); p = q.P[j, w - 1 - int((OV - .085) / (tau + 2 * OV) * w)]; button(f'button{i}', p + np.array((0, 0, .004)), unit(np.array((p[0] * .4, .10, p[2]))), R, lin(col_), lin(col2), rim, 40 + i)
    return q
def button(name, at, o, R, c1, c2, rim, seed):
    h, w = 78, 240; t = np.linspace(0, 1, h)[:, None]; a = np.linspace(0, tau, w)[None]; x = unit(np.cross((0, 1, 0), o)); yv = np.cross(o, x); r = R * np.minimum(t / .86, 1) * (1 - .02 * smooth(.9, 1, t)); z = .0105 * (1 - smooth(.86, 1., t)) + .0018 * np.cos(np.minimum(t / .86, 1) * pi / 2); q = Part(name, 'Body Top', at + x * (r * np.cos(a))[..., None] + yv * (r * np.sin(a))[..., None] + o * (z * np.ones_like(a))[..., None], closed=True)
    q.flip = bool((q.normals()[5].mean(0) @ o) < 0); X, Y = r * np.cos(a), r * np.sin(a); n = mnoise(X + 1, Y + 1, (.030, .009), 4, seed); e = r / R; q.relief = .0032 * np.exp(-((e - .84) / .09) ** 2) - .0026 * smooth(.72, .55, e) + .0006 * (n - .5); q.albedo = mix(np.broadcast_to(c2, X.shape + (3,)), np.broadcast_to(c1, X.shape + (3,)), smooth(.25, .70, n)) * (.72 + .5 * smooth(.6, .9, e) * (1 - smooth(.93, 1., t)))[..., None]; q.rough = .34 + .22 * n
    for i in range(4): g = pi / 4 + i * pi / 2; d = np.hypot(X - .30 * R * cos(g), Y - .30 * R * sin(g)) / (.115 * R); k = smooth(1.15, .85, d); q.relief -= .0045 * k; q.albedo *= (1 - .92 * k)[..., None]
    for g in (pi / 4, 3 * pi / 4): u, v = X * cos(g) + Y * sin(g), -X * sin(g) + Y * cos(g); e = np.hypot(np.maximum(np.abs(u) - .30 * R, 0), v) / (.075 * R); on = smooth(1.05, .9, e); k = np.sqrt(np.clip(1 - e * e, 0, 1)); q.relief = np.where(on > .5, .0030 * k + (.0008 if g > 2 else 0), q.relief); q.albedo = mix(q.albedo, THREAD * (.55 + .45 * k)[..., None], on); q.rough = q.rough * (1 - on) + .85 * on
    q.colsat = np.unique(np.linspace(0, w - 1, 19).round().astype(int)); put(q, (6, 18))


def lapel(v, u):
    """The collar's front: at the neck the two halves nearly meet, at the outer edge each ends in a point beside the top button."""
    end = .035 + .300 * v ** 1.15; a = end + (tau - 2 * end) * u; d = np.minimum(a, tau - a); return a, np.exp(-(np.maximum(d - .335, 0) / .30) ** 1.6) * smooth(.0, .05, d)
def collar():
    h, w = 176, 1900; v = np.linspace(0, 1, h); (p, L) = along([(.262, 1.196), (.2605, 1.226), (.266, 1.247), (.284, 1.253), (.312, 1.236), (.342, 1.200), (.362, 1.162)], v); v = v[:, None]; u = np.linspace(0, 1, w)[None]; a, tip = lapel(v, u); q = Part('collar', 'Body Top', ring(p[:, :1] + tip * .004 * v ** 2 + .0035 * np.sin(a * 7 + 1) * v ** 2, a, p[:, 1:] - tip * .078 * v ** 1.8 + .012 * np.abs(np.sin(a)) ** 4 * v ** 2 + .0028 * np.sin(a * 5 + .4) * v)); m = int(h * .8); q.flip = bool((q.normals()[m, w // 2] @ (q.P[m, w // 2] * (1, 0, 1))) < 0)
    X = run(q.P, 1); Y = -run(q.P, 0); wool(q, X, Y, CREAM * .96, 131, 14); down = -Y; e = np.minimum(down[-1:] - down, np.minimum(X - X[:, :1], X[:, -1:] - X)); q.relief += .0044 * np.sqrt(np.clip(1 - ((e - .009) / .009) ** 2, 0, 1)); dirt = smooth(.60, .82, mnoise(X, Y, .04, 4, 133)) * .45; q.albedo = mix(q.albedo, SOOT, dirt * .55)
    c = Cut(q, 0, 0); c.my = np.linalg.norm(np.diff(q.P, axis=0), axis=2).sum(0).mean() / (h - 1); c.mx = np.linalg.norm(np.diff(q.P[int(h * .86)], axis=0), axis=1).mean(); c.way, c.c, c.s = 1, 1, 0; R = np.random.default_rng(5); n = int(w * c.mx / .040); y1 = -(h - 1) * c.my + .0210       # a running stitch along the edge
    for i in range(1, n): x = (i + R.uniform(-.1, .1)) / n * (w - 1); c.thread((x * c.mx - .0110, y1 + R.uniform(-.001, .001)), (x * c.mx + .0110, y1 + R.uniform(-.001, .001)), .0025, seed=i)
    put(q, (8, 72)); q.colsat = np.unique(np.r_[np.linspace(0, .16, 15), np.linspace(.16, .84, 40), np.linspace(.84, 1, 15)].dot(w - 1).round().astype(int)); return q
def under_collar(q, z):
    """The shade the collar lays on the cloth right under it."""
    E = z.P[-1]; a = np.arctan2(E[:, 0], E[:, 2]); o = np.argsort(a); a, y = a[o], E[o, 1]; gap = np.abs(np.arctan2(z.P[..., 0], z.P[..., 2])).min(1); gy = z.P[:, 0, 1]; g = np.arctan2(q.P[..., 0], q.P[..., 2]); d = np.interp(g, a, y) - q.P[..., 1]; side = np.abs(g) - np.interp(q.P[..., 1], gy[::-1], gap[::-1]); front = np.abs(g) < np.abs(a).min(); k = np.where(front, np.exp(-np.clip(-side * .33, 0, 1) / .014) * (q.P[..., 1] > gy.min()), np.where(d < 0, 1., np.exp(-(np.maximum(d, 0) / .016) ** 1.3))); q.albedo *= (1 - .62 * k)[..., None]


def limb(s): top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0)); d = unit(tip - top); y = -d; z = np.array((0, 0, 1.)); x = np.cross(y, z); return lambda a, b, c: top + x * np.asarray(a, float)[..., None] + y * np.asarray(b, float)[..., None] + z * np.asarray(c, float)[..., None]
def sleeves():
    first = {}
    for s, n in ((-1, 'Arm Left'), (1, 'Arm Right')):
        F = limb(s); h, w = 372, 620; t = np.linspace(0, 1, h)[:, None]; a = np.linspace(-pi, pi, w)[None]; y = .066 - .392 * t; r = np.interp(t, (0, .05, .13, .30, .60, .86, 1), (.040, .066, .086, .099, .108, .114, .108)); full = smooth(.10, .5, t)
        r = r + full * (.0050 * np.sin(5 * a + 7 * y) + .0040 * np.sin(8 * a - 13 * y + 1)) + .0052 * np.sin(y * 58 + 2.4 * np.sin(a * 2 + 1) + a) * smooth(.30, .55, t) * smooth(1.0, .82, t) * (.55 - .45 * np.cos(a)); P = F(r * s * np.cos(a), y * np.ones_like(a), r * np.sin(a)); q = outward(Part('sleeve ' + n, n, P))
        if not first:
            X, S = a * .106 * np.ones((h, 1)), .392 * t * np.ones((1, w)); base, dark, seam = stripes(S, [-.1, .085, .175, .268, .5], X, -S, 141, DAY, NIGHT); wool(q, X, -S, base, 143, 14); seamed(q, seam); so = smooth(.58, .78, mnoise(X, -S, .045, 4, 145)) * smooth(.12, .34, S) * .6; q.albedo = mix(q.albedo, SOOT, so * .75)
            c = Cut(q, (.066 + .172) / .392 * (h - 1), w / 2, turn=.10); el = lambda x, y_: .050 * (1 - np.sqrt((x / .052) ** 2 + (y_ / .064) ** 2 + 1e-9)); c.patch(el, .085, lin('#a9793f'), 151, .0032); c.sewn([(.052 * cos(b), .064 * sin(b)) for b in np.linspace(0, tau, 40)[:-1]], .034, .015, .010, .0031, colour=lin('#e8d9b4'), seed=8); rounded(q); first['q'] = q; put(q, (11, 20))
        else: q.same = first['q']; q.relief = first['q'].relief; q.closed = True; put(q, (11, 20))
        h, w = 150, 660; v = np.linspace(0, 1, h); (p, L) = along([(.100, -.300), (.106, -.338), (.112, -.352), (.126, -.352), (.133, -.336), (.131, -.300), (.126, -.262), (.116, -.254)], v); a = np.linspace(-pi, pi, w)[None]; r = p[:, :1] + .0030 * np.sin(3 * a + 1) + .0020 * np.sin(7 * a); P = F(r * s * np.cos(a), p[:, 1:] + .003 * np.sin(2 * a), r * np.sin(a)); q = Part('cuff ' + n, n, P); c0 = F(0, -.31, 0); q.flip = False; q.flip = bool(((P[int(h * .7)] - c0) * q.normals()[int(h * .7)]).sum() < 0)
        if 'c' not in first:
            X, Y = a * .128 * np.ones((h, 1)), -v[:, None] * L * np.ones((1, w)); wool(q, X, Y, CREAM * .92, 161, 10); q.albedo = mix(q.albedo, SOOT, .55 * smooth(.52, .78, mnoise(X, Y, .040, 4, 163))); e = (1 - v[:, None]) * L; q.relief += .0026 * np.sqrt(np.clip(1 - ((e - .006) / .006) ** 2, 0, 1)); c = Cut(q, h * .7, w / 2); c.col = c.row = 0; c.way = 1; c.my = L / (h - 1); c.mx = tau * .130 / (w - 1); R = np.random.default_rng(6)
            for i in range(24): x = (i + .5 + R.uniform(-.1, .1)) / 24 * w * c.mx; y1 = -L + .0180; c.thread((x - .0088, y1), (x + .0088, y1), .0021, seed=i + 50)
            rounded(q); first['c'] = q; put(q, (8, 20))
        else: q.same = first['c']; q.relief = first['c'].relief; q.closed = True; put(q, (8, 20))


# ---- the nightcap
CAP = [(0, 1.580, -.006), (0, 1.635, -.008), (-.004, 1.695, -.012), (-.022, 1.755, -.022), (-.070, 1.806, -.036), (-.140, 1.815, -.052), (-.206, 1.782, -.064), (-.254, 1.718, -.072), (-.280, 1.640, -.074)]
CAP_R = [.2485, .2430, .2230, .1880, .1420, .1050, .0760, .0530, .0330]
def cap():
    h, w = 700, 1180; v = np.linspace(0, 1, h); S = spline(np.column_stack((CAP, CAP_R)), 900); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(S[:, :3], axis=0), axis=1))]; L = d[-1]; C = np.stack([np.interp(v * L, d, S[:, i]) for i in range(4)], -1); c, r = C[:, :3], C[:, 3]; T = unit(np.gradient(c, axis=0)); U = np.zeros_like(T); u = np.array((1., 0, 0))
    for i in range(h): u = unit(u - T[i] * (T[i] @ u)); U[i] = u
    V = np.cross(U, T); V = V if V[0, 2] > 0 else -V; a = np.linspace(-pi, pi, w)[None]; s = v[:, None] * L; bend = nd.gaussian_filter1d(np.linalg.norm(np.gradient(T, axis=0), axis=1) * h, 14)[:, None]
    R = r[:, None] + .0085 * np.exp(-((s - .013) / .012) ** 2) - .012 * np.exp(-(s / .006) ** 2) + np.clip(bend / 9, 0, 1) * (.0060 * np.sin(s * 92 + 2.2 * np.sin(2 * a + 1) + a) * smooth(.10, .18, s)) + .0035 * np.sin(5 * a + 9 * s) * smooth(.05, .16, s) + .0030 * np.sin(3 * a - 14 * s) * smooth(.12, .22, s)
    P = c[:, None] + U[:, None] * (R * np.sin(a))[..., None] + V[:, None] * (R * np.cos(a))[..., None]; q = outward(Part('cap', 'Head Top', P, closed=True), c[:, None]); X = a * np.maximum(r[:, None], .05); s = s * np.ones((1, w)); X = X * np.ones_like(s)
    base, dark, seam = stripes(s, [-.1, .062, .122, .186, .250, .312, .372, .432, .490, .70], X, -s, 171); wool(q, X, -s, base, 173, 14); seamed(q, seam); q.relief -= .0014 * np.exp(-((s - .031) / .0016) ** 2); so = smooth(.60, .80, mnoise(X, -s, .05, 4, 175)) * .5; q.albedo = mix(q.albedo, SOOT, so * .7)
    rounded(q); k = int(np.abs(v * L - .186).argmin()); n0 = k; z = split(q, k, (13, 34), motion=SHEET); hz = z.size[0]; z.weight = np.linspace(0, 1, hz)[:, None] * np.ones((1, w)); z.extra = np.full(z.size, float(len(CHAINS))); put(q, (9, 34))
    end, way = c[-1], T[-1]; ball = end + way * .048; I = len(CHAINS); nodes = [c[int(j)] for j in np.linspace(n0, h - 1, 4)] + [ball]; CHAINS.append(dict(at=[[round(float(t), 4) for t in p] for p in nodes], side=-1, on='head', stiff=.95, weight=1.1, damp=.62, wind=.45, thick=.045)); z.weight = np.linspace(0, .75, hz)[:, None] * np.ones((1, w))
    # The pompon: a ball of cut yarn.
    h, w = 120, 250; t = np.linspace(.02, pi - .02, h)[:, None]; a = np.linspace(-pi, pi, w)[None]; D = np.stack((np.sin(t) * np.sin(a), np.cos(t) * np.ones_like(a), np.sin(t) * np.cos(a)), -1); RB = .0600; q = outward(Part('pompon', 'Head Top', ball + D * RB, closed=True), ball); X, Y = a * np.sin(t) * RB * 1.0, (pi - t) * RB * np.ones_like(a); g = mnoise(D[..., 0] * RB + 1, D[..., 1] * RB + D[..., 2] * RB * .8 + 1, .0085, 3, 181); q.relief = .0125 * (g - .5); q.albedo = lin('#d8c9a6') * (.50 + .90 * smooth(.25, .75, g))[..., None]; q.rough[:] = .95; q.give[:] = .22
    put(q, (10, 16), motion=LINE); q.weight, q.extra = np.ones(q.size), np.full(q.size, float(I)); R_ = np.random.default_rng(7); n = 150; y = 1 - 2 * (np.arange(n) + .5) / n; g = np.arange(n) * 2.39996
    for i in range(n): dv = unit(np.array((np.sqrt(1 - y[i] ** 2) * cos(g[i]), y[i], np.sqrt(1 - y[i] ** 2) * sin(g[i]))) + R_.normal(0, .10, 3)); l = R_.uniform(.013, .020); Piece('Head Top', lathe([(.0092, 0), (.0088, l * .70), (.0030, l)], ball + dv * (RB - .008), dv + R_.normal(0, .20, 3), 4), K['yarn'], shade=R_.uniform(.90, 1.08), normal=dv, flip=False, motion=LINE, weight=1., extra=float(I))


# ---- iron
def shackle():
    ax, at = unit(np.array((-.20, 1., .10))), np.array((-.1292, .108, 0)); o = unit(np.cross(np.cross(ax, (-1, 0, .15)), ax)); f = K['iron']; Piece('Leg Left', lathe([(.0440, -.022), (.0575, -.023), (.0600, -.018), (.0600, .018), (.0575, .023), (.0440, .022), (.0440, -.022)], at, ax, 18), f, out=None, flip=None, far=True); G = pieces[-1]; n = np.cross(np.gradient(G.G, axis=1), np.gradient(G.G, axis=0)); G.flip = bool(((G.G[2:4] - at) * n[2:4]).sum() < 0)
    b = np.cross(ax, o); hinge = at - o * .0605; Piece('Leg Left', lathe([(.0002, -.027), (.0085, -.027), (.0085, .027), (.0002, .027)], hinge, ax, 8), f, out=hinge, far=False)
    for z in (-.0115, .0115): p = at + o * .0610 + ax * z * 0 + b * z * 1.6; Piece('Leg Left', lathe([(.0066, -.004), (.0062, .003), (.0002, .0055)], p, o, 7), f, out=p - o * .02, far=False)
    eye = at + o * .0725; tube('Leg Left', np.stack([eye + o * .0155 * np.cos(t) + ax * .0155 * np.sin(t) for t in np.linspace(0, tau, 13)]), .0046, f, 6, True, 1); WORDS['eye'] = eye + o * .012


BALL = .062
def bauble():
    """Thin red glass, a snowflake in white enamel on two sides and little stars between; a gold cap with an eye at +y. About its own middle."""
    h, w = 230, 460; t = np.linspace(.004, pi - .004, h)[:, None]; a = np.linspace(-pi, pi, w)[None]; D = np.stack((np.sin(t) * np.sin(a), np.cos(t) * np.ones_like(a), np.sin(t) * np.cos(a)), -1); q = outward(Part('bauble', 'Leg Left', D * BALL, closed=True), np.zeros(3)); flake = np.zeros((h, w)); r = np.random.default_rng(3)
    def stroke(A, B, half): A, B = np.array(A), np.array(B); d = B - A; k = np.clip(((U - A[0]) * d[0] + (V - A[1]) * d[1]) / (d @ d), 0, 1); e = np.hypot(U - A[0] - k * d[0], V - A[1] - k * d[1]); return smooth(half * 1.35, half * .75, e)
    for side in (1, -1):
        U, V = D[..., 0] * side, D[..., 1]; face = D[..., 2] * side > .15; m = np.zeros((h, w))
        for i in range(6):
            g = i * pi / 3 + pi / 6; e = lambda l, o=0.: (l * cos(g + o), l * sin(g + o)); m = np.maximum(m, stroke((0, 0), e(.66), .040))
            for l, b in ((.28, .17), (.46, .15)):
                for o in (-1, 1): m = np.maximum(m, stroke(e(l), (e(l)[0] + b * cos(g + o * .95), e(l)[1] + b * sin(g + o * .95)), .034))
        flake = np.maximum(flake, m * face)
    for i in range(16): g, y = i / 16 * tau + r.normal(0, .1), r.uniform(-.75, .75); c = np.array((sqrt_(1 - y * y) * sin(g), y, sqrt_(1 - y * y) * cos(g))); flake = np.maximum(flake, smooth(.062, .036, np.linalg.norm(D - c, axis=2)) * (abs(c[2]) < .55))
    n = mnoise(a * BALL + 1 + 0 * t, t * BALL + 1 + 0 * a, .030, 4, 401); q.albedo = mix(mix(np.broadcast_to(lin('#7d070c'), (h, w, 3)), np.broadcast_to(lin('#c31a1c'), (h, w, 3)), smooth(.30, .70, n)), np.broadcast_to(lin('#efe9dc') * .95, (h, w, 3)), flake); q.rough = .13 + .30 * flake + .06 * n; q.metal = .25 * (1 - flake); q.relief = .0007 * flake
    cap = np.array([(BALL * .30, BALL * .945), (BALL * .315, BALL * .975), (BALL * .30, BALL * 1.16), (BALL * .20, BALL * 1.20), (.0002, BALL * 1.21)]); eye = np.stack([np.array((0, BALL * 1.21 + .010, 0)) + np.array((cos(b), sin(b), 0)) * .0095 for b in np.linspace(0, tau, 13)]); return q, cap, eye


def cards():
    c = K['iron'] = Card('iron', 180, 260); n, m, g = noise((180, 260), 44, 4, 301), noise((180, 260), 10, 3, 302), noise((180, 260), 3, 2, 303); rust = smooth(.52, .70, n)[..., None]; c.albedo = mix(lin('#4c4a4b') * (.7 + .6 * m[..., None]), lin('#6e3a1b') * (.6 + .8 * m[..., None]), rust * .75); c.metal = .85 * (1 - rust[..., 0] * .8); c.rough = .48 + .30 * rust[..., 0] + .10 * (g - .5); c.height = 2.2 * m + .8 * g; items.append(c)
    c = K['yarn'] = Card('yarn', 90, 60); t = np.linspace(0, 1, 90)[:, None]; n = noise((90, 60), (22, 5), 3, 311); c.albedo = lin('#e2d2b2') * ((.60 + .44 * t) * (.76 + .48 * n))[..., None]; c.rough[:] = .95; c.give[:] = .25; c.height = n * 2.4; c.ao = np.clip(.55 + .5 * t * np.ones((1, 60)), 0, 1); items.append(c)


def digits(path):
    """0..9 in a row, 96 x 128 each: painted through a stencil on felt, thin where the brush was dry. White, alpha is the paint."""
    font = ImageFont.truetype(str(Path(__file__).resolve().parents[2] / 'Mod/FestiveFonts/PT_Sans-Narrow-Web-Bold.ttf'), 480); W, H = 96, 128; out = np.zeros((H * 4, W * 4 * 10))
    for i in range(10):
        im = Image.new('L', (W * 4, H * 4)); d = ImageDraw.Draw(im); b = d.textbbox((0, 0), str(i), font=font); g = Image.new('L', (b[2] - b[0], b[3] - b[1])); ImageDraw.Draw(g).text((-b[0], -b[1]), str(i), font=font, fill=255); g = g.resize((int(W * 4 * .84), int(H * 4 * .90)) if i != 1 else (int(W * 4 * .50), int(H * 4 * .90)), Image.LANCZOS); im.paste(g, ((W * 4 - g.width) // 2, (H * 4 - g.height) // 2)); out[:, i * W * 4:(i + 1) * W * 4] = np.asarray(im, float) / 255
    n, m = noise(out.shape, 60, 4, 1), noise(out.shape, 9, 3, 2); e = nd.gaussian_filter(out, 11); a = smooth(.44 + .16 * (m - .5), .56 + .16 * (m - .5), e) * (1 - .55 * smooth(.62, .80, .6 * n + .4 * m)); a = a.reshape(H, 4, W * 10, 4).mean((1, 3)); Image.fromarray(np.dstack((np.full(a.shape + (3,), 255), a * 255 + .5)).astype('u1')).save(path)


def places(M, q):
    """The patches as pieces of their own for the number, a millimetre and a half over the cloth."""
    inv = np.linalg.inv(M.where['Body Top']); R = inv[:3, :3]; out = {}; whole = q.sculpted(); N = q.normals()
    for name in ('chest', 'back'):
        c, hw, hh = WORDS[name]; n = 7; at, no, uv = [], [], []
        for j in range(n):
            for i in range(n): u, v = i / (n - 1), j / (n - 1); r, k = c.px((u - .5) * 2 * hw, (v - .5) * 2 * hh); g = lambda A: np.array([nd.map_coordinates(blur(A[max(0, int(r) - 12):int(r) + 13, max(0, int(k) - 12):int(k) + 13, d], 3), [[min(r, 12) if r < 12 else 12 + r % 1], [12 + k % 1]], order=1)[0] for d in range(3)]); p, m = g(whole), unit(g(N)); at.append(R @ (p + m * .0024) + inv[:3, 3]); no.append(R @ m); uv.append((u, v))
        tri = np.array([t for j in range(n - 1) for i in range(n - 1) for t in ((j * n + i, (j + 1) * n + i, j * n + i + 1), (j * n + i + 1, (j + 1) * n + i, (j + 1) * n + i + 1))]); at, no = np.array(at), np.array(no); Mesh.wind(at, no, tri); out[name] = dict(at=at.round(5).tolist(), normal=no.round(4).tolist(), uv=np.round(uv, 4).tolist(), triangles=tri.reshape(-1).tolist())
    return out
def review(q, number):
    """For pictures only: the number as the game writes it, and the bauble where it lies when he stands."""
    d = DIGITS
    for name in ('chest', 'back'):
        c, hw, hh = WORDS[name]; at, X, Y = c.window(max(hw, hh) * 1.3); u, v = (X / hw + 1) / 2, (Y / hh + 1) / 2; k = np.clip((u * len(number)).astype(int), 0, len(number) - 1); x = (u * len(number) - k) * 96 + np.array([int(t) * 96 for t in number])[k]; inn = (u > .002) & (u < .998) & (v > 0) & (v < 1); m = nd.map_coordinates(d, [(1 - v) * 127, np.clip(x, 0, 959)], order=1) * inn; q.albedo[at] = mix(q.albedo[at], np.broadcast_to(lin('#1d1b1c'), X.shape + (3,)), m)
    b, cap, eye = bauble(); b.socket = 'Head Bottom'; put(b, (14, 22)); gold = K['gold'] = swatch('gold', 40, '#c98f2e', 1., .28); items.append(gold); Piece('Head Bottom', lathe([tuple(p) for p in cap], (0, 0, 0), n=12), gold, out=np.zeros(3)); tube('Head Bottom', eye, .0026, gold, 5, True, 1)          # both sockets are empty on the robe: the picture's maker finds ball and link there, about their own middles
    tube('Body Bottom', np.stack([(.0100 * sin(g), 0, .0170 * cos(g)) for g in np.linspace(0, tau, 11)]), .0038, K['iron'], 5, True, 1)
def ball_file(path):
    """Map/PrisonBauble.glb: Bauble and Link, each about its own middle, one small picture, for an ordinary lit surface."""
    import io, struct
    q, cap, eye = bauble(); W, H = 512, 256; im = Image.new('RGB', (W, H)); g = lambda A: Image.fromarray((np.clip(np.where(A <= .0031308, A * 12.92, 1.055 * np.maximum(A, 1e-9) ** (1 / 2.4) - .055), 0, 1) * 255 + .5).astype('u1')); im.paste(g(q.albedo).resize((480, H), Image.LANCZOS), (0, 0)); im.paste(g(swatch('g', 64, '#c98f2e', 1., .3).albedo).resize((32, 128)), (480, 0)); im.paste(g(K['iron'].albedo).resize((32, 128)), (480, 128)); f = io.BytesIO(); im.save(f, 'JPEG', quality=90)
    def grid(G, box, out=None):
        r, c = G.shape[:2]; a, b = np.meshgrid(np.linspace(0, 1, r), np.linspace(0, 1, c), indexing='ij'); uv = np.stack(((box[0] + 1 + b * (box[2] - 2)) / W, (box[1] + 1 + a * (box[3] - 2)) / H), -1).reshape(-1, 2); N = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))); N = N if ((G - out) * N).sum() > 0 else -N; i = np.arange(r * c).reshape(r, c); q_ = [i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()]; t = np.concatenate((np.stack(q_[:3], 1), np.stack((q_[0], q_[2], q_[3]), 1))); P, N = G.reshape(-1, 3), N.reshape(-1, 3); t = t[np.linalg.norm(np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]), axis=1) > 1e-10]; n = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]); fl = (n * N[t].sum(1)).sum(1) < 0; t[fl] = t[fl][:, ::-1]; return P, N, uv, t
    def torus(C, r, up, k=6): T = unit(np.gradient(C, axis=0)); T[0] = T[-1] = unit(C[1] - C[-2]); s_ = unit(np.cross(T, up)); b = np.cross(T, s_); return np.stack([C + (s_ * cos(a) + b * sin(a)) * r for a in np.linspace(0, tau, k + 1)]), C.mean(0)
    def ringed(C, r, up, box): G, m = torus(C, r, up); P, N, uv, t = grid(G, box, m); N = unit((G - C[None]).reshape(-1, 3)); n = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]); fl = (n * N[t].sum(1)).sum(1) < 0; t[fl] = t[fl][:, ::-1]; return P, N, uv, t
    link = np.stack([(.0095 * sin(g_), 0, .0132 * cos(g_)) for g_ in np.linspace(0, tau, 13)]); r_, c_ = np.linspace(0, 229, 13).astype(int), np.linspace(0, 459, 21).astype(int); bodies = {'Bauble': [grid(q.P[np.ix_(r_, c_)], (0, 0, 480, H), np.zeros(3)), grid(lathe([tuple(p) for p in cap], (0, 0, 0), n=12), (480, 0, 32, 128), np.array((0, BALL, 0))), ringed(eye, .0026, (0, 0, 1), (480, 0, 32, 128))], 'Link': [ringed(link, .0038, (0, 1, 0), (480, 128, 32, 128))]}
    blob, views, acc, nodes, meshes = bytearray(), [], [], [], []
    def view(b): blob.extend(b'\0' * (-len(blob) % 4)); views.append(dict(buffer=0, byteOffset=len(blob), byteLength=len(b))); blob.extend(b); return len(views) - 1
    for name, bits in bodies.items():
        o = np.r_[0, np.cumsum([len(b[0]) for b in bits])]; P, N, U = (np.concatenate([b[i] for b in bits]) for i in range(3)); T = np.concatenate([b[3] + k for b, k in zip(bits, o)]); P, N = P * (1, 1, -1), N * (1, 1, -1); A = len(acc)                       # (glTF counts z the other way: the order of the corners turns with it)
        acc += [dict(bufferView=view(P.astype('<f4').tobytes()), componentType=5126, count=len(P), type='VEC3', min=P.min(0).tolist(), max=P.max(0).tolist()), dict(bufferView=view(N.astype('<f4').tobytes()), componentType=5126, count=len(P), type='VEC3'), dict(bufferView=view(U.astype('<f4').tobytes()), componentType=5126, count=len(P), type='VEC2'), dict(bufferView=view(T.astype('<u2').tobytes()), componentType=5123, count=T.size, type='SCALAR')]
        meshes.append(dict(name=name, primitives=[dict(attributes=dict(POSITION=A, NORMAL=A + 1, TEXCOORD_0=A + 2), indices=A + 3, material=0)])); nodes.append(dict(name=name, mesh=len(meshes) - 1)); print(name, len(T), 'triangles')
    im_ = view(f.getvalue()); blob.extend(b'\0' * (-len(blob) % 4)); j = json.dumps(dict(asset=dict(version='2.0', generator='prisoner.py'), scene=0, scenes=[dict(nodes=list(range(len(nodes))))], nodes=nodes, meshes=meshes, accessors=acc, bufferViews=views, buffers=[dict(byteLength=len(blob))], images=[dict(name='PrisonBauble', mimeType='image/jpeg', bufferView=im_)], samplers=[dict(magFilter=9729, minFilter=9987)], textures=[dict(source=0, sampler=0)], materials=[dict(name='PrisonBauble', pbrMetallicRoughness=dict(baseColorTexture=dict(index=0), metallicFactor=.2, roughnessFactor=.16))]), separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    Path(path).write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(blob)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob)); print(path, Path(path).stat().st_size, 'bytes')
def build(rig_path, out, tex, *more):
    rig = json.loads(Path(rig_path).read_text()); cards(); q = robe(); say('robe'); under_collar(q, collar()); sleeves(); say('collar, sleeves'); cap(); shackle(); digits(Path(out) / 'digits.png'); global DIGITS; DIGITS = np.asarray(Image.open(Path(out) / 'digits.png'), float)[..., 3] / 255
    if '--number' in more: review(q, more[more.index('--number') + 1])
    if '--ball' in more: ball_file(more[more.index('--ball') + 1])
    say('cap, iron,', len(pieces), 'pieces'); say('atlas filled to', pack(items, SIDE))
    for p in parts:
        if getattr(p, 'same', None): p.at = p.same.at
    own = [p for p in parts if not getattr(p, 'same', None)]; bake(own, rig=rig, more=[p.P[::12, ::12].reshape(-1, 3) for p in parts if getattr(p, 'same', None)] + [p.G.reshape(-1, 3) for p in pieces]); say('shade')
    for p in own: p.albedo *= mix(np.array((.50, .46, .44)), np.ones(3), smooth(.05, .75, p.shaded)); p.shaded = .15 + .85 * p.shaded
    Path(tex).mkdir(parents=True, exist_ok=True); atlas(items, SIDE, tex, 'suit5'); f = Path(tex) / 'suit5_normal.png'; v = np.asarray(Image.open(f).convert('RGB'), float) / 127.5 - 1; v = unit(v.reshape(SIDE // 2, 2, SIDE // 2, 2, 3).mean((1, 3))); Image.fromarray(((v * .5 + .5) * 255 + .5).clip(0, 255).astype('u1')).save(f); Image.new('RGB', (32, 32)).save(Path(tex) / 'suit5_glow.png'); say('pictures')
    M = Mesh(rig, SIDE); lines = [np.array(c['at']) for c in CHAINS]; assert len(lines) <= 32 and sum(map(len, lines)) <= 160; plain = M.add
    def add(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., extra=0., fold=0.):
        if np.ndim(motion) == 0 and motion == LINE: L = lines[int(round(float(np.ravel(extra)[0])))]; x = np.broadcast_to(np.asarray(weight, float), (len(P),)).clip(0, 1) * (len(L) - 1); i = np.arange(len(L)); D = unit(np.gradient(L, axis=0)); pivot = np.stack([np.interp(x, i, L[:, j]) for j in range(3)], 1); axis = unit(np.stack([np.interp(x, i, D[:, j]) for j in range(3)], 1))
        plain(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion, pivot, axis, weight, extra, fold)
    M.add = add
    for p in parts:
        if getattr(p, 'same', None): bump(p)
        M.part(p, items)
    for p in pieces:
        if p.near: p.add(M, False)
        if p.far: p.add(M, True)
    inv = np.linalg.inv(M.where['Leg Left']); M.words = dict(chains=CHAINS, number=places(M, q), shackle=(inv[:3, :3] @ WORDS['eye'] + inv[:3, 3]).round(4).tolist()); M.write(Path(out) / 'suit5.bin'); say('chains', len(lines), 'points', sum(map(len, lines)))
if __name__ == '__main__': build(*sys.argv[1:])
