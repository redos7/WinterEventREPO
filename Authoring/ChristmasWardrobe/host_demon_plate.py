"""The demon's armour: plates over one another, collar, shoulders, belt, sleeves, boots, the stone on the breast."""
from math import pi, tau, sin, cos, sqrt, radians
import numpy as np
from host_sculpt import *
from host_demon import chipped, stoned, crack, lava, ember, pnoise, claw, claw_card, COAL, ASH, SOOT, LAVA, STONE, EMBERS, kept, USES
from host_angel_cloth import gild, flat, outward
from host_angel_gold import dot_card, faceted, tube

D2R = radians
USES.update(trunk=('gilt', 'rimmed', 'lame', 'leathered', 'laminate'), collar=('gilt', 'rimmed'), shoulders=('gilt', 'rimmed'), belts=('leathered',), sleeve=('gilt', 'rimmed'), leg=('gilt', 'rimmed', 'leathered', 'laminate', 'low_'))
BRONZE = np.array((1.0, .72, .44))


def gilt(q, where, seed, worn=.45, rough=.32):
    """Old gold: the black comes through where hands and stones have rubbed it."""
    H, W = q.size
    m = min(q.metres())
    wrap = q.closed
    n, f = pnoise((H, W), .035 / m, 4, seed + 7, wrap), pnoise((H, W), .007 / m, 3, seed + 8, wrap)
    bare = smooth(.62, .74, n + .30 * (f - .5)) * worn
    a = where * (1 - bare)
    keep = q.albedo.copy()
    gild(q, a, seed, rough)
    q.albedo = mix(keep, q.albedo * BRONZE * (.80 + .5 * n[..., None]), smooth(.02, .4, a))


def rimmed(q, D, w, high, seed, kn, fc, lines=(), XY=None, worn=.45, tone=COAL, hot=1., inner=True, seep=.36, wear=1., rough=.44, metal=.06, extra=0., gold_extra=0.):
    """A black plate with a worn gold edge: D metres from the edge that has one."""
    H, W = q.size
    m = min(q.metres())
    wrap = q.closed
    rim_ = np.sqrt(np.clip(1 - ((D - w * .5) / (w * .5)) ** 2, 0, 1)) * high
    cord = np.sqrt(np.clip(1 - ((D - w * 1.75) / (w * .22)) ** 2, 0, 1)) * high * .30 if inner else 0
    n = pnoise((H, W), .05 / m, 3, seed + 21, wrap)
    q.relief = q.relief + kn * smooth(w * 1.1, w * 2.6, D) + np.maximum(rim_, cord) - .0022 * np.exp(-((D - w * 1.12) / (w * .12)) ** 2) + extra
    stoned(q, seed, tone=tone, facet=fc * smooth(w, w * 2, D), rough=rough, metal=metal, wear=wear)
    g = np.maximum(smooth(w * 1.04, w * .95, D), gold_extra)
    gilt(q, g, seed, worn)
    # In places the heat stands behind the edge.
    k = seep * np.exp(-(np.maximum(D - w * 1.10, 0) / (w * .55))) * (D > w * 1.02) * smooth(.52, .74, n) * (1 - g)
    q.glow = np.maximum(q.glow, ember(k * hot))
    if len(lines):
        lava(q, XY[0], XY[1], lines, hot)
        q.glow = q.glow * (1 - .9 * g)[..., None]
    q.kind = LAVA
    return g


def laminate(s, step, high):
    """Plates like tiles: s grows towards their lower lips, one lip every `step` metres."""
    f = (s / step) % 1
    return high * f ** 1.7 * smooth(1., .955, f) - high * .35 * smooth(.07, 0, f)


def lame(name, H, W, a0, a1, top, bot, rad, seed, edges, at=0., size=.085, depth=.0052, cracks=(), twin='Body Top', low=(6, 14), double=False, **how):
    """A plate round the trunk: p runs from a0 to a1 (angles, or of v), top(p) and bot(p) are its heights, rad(p, v) its distance."""
    v, p = np.meshgrid(np.linspace(0, 1, H), np.linspace(0, 1, W), indexing='ij')
    f = lambda a: a(v) if callable(a) else a
    a = at + f(a0) + p * (f(a1) - f(a0))
    y0, y1 = top(p) if callable(top) else top + 0 * p, bot(p) if callable(bot) else bot + 0 * p
    y = y0 + (y1 - y0) * v
    r = rad(p, v)
    q = Part(name, 'Body Top', np.stack((r * np.sin(a), y, r * np.cos(a)), -1))
    outward(q)
    m = np.linalg.norm(np.diff(q.P, axis=1), axis=2)
    X = np.concatenate((np.zeros((H, 1)), np.cumsum(m, 1)), 1)
    # Heights are upright; an edge that runs aslant is nearer than that.
    sl = lambda e: np.sqrt(1 + (blur(np.gradient(e, axis=1), 3) / np.maximum(np.gradient(X, axis=1), 1e-5)) ** 2)
    w = max(edges.values())
    D = np.full((H, W), 9.)
    for k, wd in edges.items():
        d = {'bot': (y - y1) / sl(y1), 'top': (y0 - y) / sl(y0), 'in': X, 'out': X[:, -1:] - X}[k]
        D = np.minimum(D, d * w / wd)
    kn, fc = chipped((H, W), q.metres(), size, depth, seed + 40)
    r_ = np.random.default_rng(seed)
    lines = [l for (x, yy, way, long, wide) in cracks for l in crack(r_, (x, yy), way, long, wide, 3)]
    how.setdefault('high', w * .52)
    tiles = how.pop('tiles', None)
    if tiles:
        way, step, tall = tiles
        how['extra'] = laminate(way(X, y), step, tall) * smooth(w * .9, w * 1.6, D)
    rimmed(q, D, w, how.pop('high'), seed, kn, fc, lines, (X, y), **how)
    q.low, q.twin, q.double = low, twin, double
    q.X, q.Y, q.D = X, y, D
    return q


def leathered(q, seed, tone, worn=.5, grain=.0009):
    """Leather: pores, creases, pale where it has bent."""
    H, W = q.size
    m = min(q.metres())
    wrap = q.closed
    f, n = pnoise((H, W), .004 / m, 2, seed, wrap), pnoise((H, W), .06 / m, 4, seed + 1, wrap)
    cr = np.abs(pnoise((H, W), .016 / m, 3, seed + 2, wrap) - .5)
    q.relief = q.relief + grain * (f - .5) - .0011 * smooth(.030, .0, cr)
    k = q.relief / m
    e = np.clip((k - blur(k, 5)) / 2., -1, 1)
    c = tone * (.62 + .76 * n[..., None])
    c = mix(c, tone * 2.1 + .02, np.clip(worn * (np.maximum(e, 0) * .8 + .25 * smooth(.6, .8, n)), 0, .7))
    c = mix(c, SOOT, np.clip(.85 * np.maximum(-e, 0), 0, .9))
    q.albedo = c
    q.metal = np.zeros((H, W))
    q.rough = np.clip(.50 + .22 * (n - .5) + .10 * (f - .5) - .08 * np.maximum(e, 0), .25, .9)
    q.give = np.full((H, W), .22)


def interp(*k):
    x, y = [a for a, _ in k], [b for _, b in k]
    return lambda p: np.interp(p, x, y)


@kept
def trunk():
    out = []
    # ---- under everything: a black jerkin
    H, W = 120, 380
    v, a = np.meshgrid(np.linspace(0, 1, H), np.linspace(-pi, pi, W), indexing='ij')
    r = np.interp(v, [0, .08, .3, .62, .70, 1], [.262, .316, .322, .318, .306, .302])
    q = Part('jerkin', 'Body Top', np.stack((r * np.sin(a), 1.245 - .665 * v, r * np.cos(a)), -1), closed=True)
    outward(q)
    q.relief = .004 * np.sin(a * 22 + 2 * np.sin(v * 5)) * .5
    leathered(q, 201, lin('#1f171d'))
    q.low = (7, 30)
    out.append(q)
    # ---- the plate over the heart, a long shield with a ridge
    half = lambda v: np.interp(v, [0, .30, .75, 1], [D2R(33), D2R(25), D2R(8), D2R(1.2)])
    out.append(lame('heart', 330, 210, lambda v: -half(v), half, 1.215, .845, lambda p, v: .334 + .020 * np.exp(-((p - .5) / .10) ** 2) * (.4 + .6 * v) + .012 * np.sin(v * pi), 210, dict([('in', .009), ('out', .009)]),
                    cracks=[(.075, 1.045, -1.9, .10, .0030)], tiles=(lambda x, y: 1.1 * np.abs(x - x[:, -1:] / 2) - y, .074, .0085), twin=None, low=(9, 8), wear=1.2))
    # ---- the breast: from the shoulders down to the belt, an open V between the two
    edge = lambda v: np.interp(v, [0, .35, .8, 1], [D2R(29), D2R(20), D2R(6), D2R(1.5)])
    out.append(lame('breast', 360, 440, edge, D2R(104), interp((0, 1.205), (1, 1.195)), interp((0, .838), (.10, .858), (.40, .985), (.56, .945), (1, .985)),
                    lambda p, v: .347 + .026 * np.sin(np.clip(v, 0, 1) ** .8 * pi) * np.sin(np.clip(p * 1.05 + .06, 0, 1) * pi) ** .8 + .010 * np.exp(-(p / .06) ** 2), 220, dict(bot=.0125, **{'in': .0105}),
                    cracks=[(.035, 1.000, .9, .10, .0048), (.215, 1.045, -1.3, .085, .0040), (.330, 1.13, -2.2, .09, .0034)], tiles=(lambda x, y: .52 * x - y, .086, .0100), low=(10, 18), seep=.45))
    # ---- lames under it
    out.append(lame('flank1', 150, 440, D2R(3), D2R(122), 1.010, interp((0, .858), (.25, .880), (.45, .905), (.60, .870), (1, .905)), lambda p, v: .340 + .006 * v, 230, dict(bot=.011), low=(3, 18),
                    cracks=[(.29, .925, -1.0, .06, .0036)], seep=.45))
    out.append(lame('flank2', 130, 440, D2R(2), D2R(122), .935, interp((0, .800), (.35, .812), (.55, .790), (1, .800)), lambda p, v: .331 + .008 * v, 240, dict(bot=.010), low=(3, 18)))
    # ---- the back: one broad plate with three points, a lozenge on it
    k = lambda p: np.abs(2 * p - 1)
    s = lambda p: np.interp(k(p), [0, .16, .34, .52, .70, 1], [.872, .925, .985, .935, .990, .960])
    q = lame('back', 380, 620, -D2R(82), D2R(82), 1.215, s, lambda p, v: .347 + .020 * np.sin(np.clip(v, 0, 1) ** .8 * pi) + .016 * np.exp(-(k(p) / .06) ** 2) * smooth(0, .4, v), 250, dict(bot=.013), at=pi, twin=None, low=(10, 26), seep=.45)
    x, y = q.X - q.X[:, -1:] / 2, q.Y
    s_ = Sheet(x, y)
    K = np.zeros(q.size)
    for sd in (-1, 1):                                        # two gold horns that hold the stone, thorns on them
        for P, w in (([(sd * .038, 1.078), (sd * .085, 1.062), (sd * .135, 1.078), (sd * .162, 1.128)], .0140), ([(sd * .135, 1.080), (sd * .175, 1.064), (sd * .215, 1.072)], .0088), ([(sd * .020, 1.030), (sd * .058, 1.000), (sd * .110, 1.004)], .0085)):
            K = np.maximum(K, s_.leaf(spline(P, 40), lambda t, w=w: w * sin(pi * min(1, .22 + .80 * t)) ** .8 + .0006))
    g = np.abs(x) / .052 + np.abs(y - 1.090) / .098
    K = np.maximum(K, np.where((g > .90) & (g < 1.22), .0085 * np.sqrt(np.clip(1 - ((g - 1.06) / .16) ** 2, 0, 1)), 0))
    q.relief = q.relief + K
    gilt(q, smooth(.0004, .0018, K), 251, .30)
    r = np.random.default_rng(252)
    L = []
    for sd in (-1, 1):                                        # and a row of deep cracks under it, like a second pair
        L += [(spline([(0, .952), (sd * .045, .985), (sd * .075, .968), (sd * .118, 1.012)], 24), .0075)]
        L += crack(r, (sd * .075, .970), -pi / 2 + sd * .3, .040, .0042, 2) + crack(r, (sd * .045, .985), pi / 2, .030, .0034, 1) + crack(r, (sd * .250, 1.05), pi / 2 - sd * .8, .085, .0040, 3)
    lava(q, x, y, [l for l in L] + [(np.array([(0, .955), (0, .915)]), .0060)], 1.)
    q.glow *= (1 - .9 * smooth(.0004, .0018, K))[..., None]
    out.append(q)
    for i, (t, b, wd, r0) in enumerate(((.990, .865, 47, .343), (.905, .775, 41, .338), (.815, .690, 36, .344))):
        out.append(lame(f'spine{i}', 130, 260, -D2R(wd), D2R(wd), t, lambda p, b=b: b - .050 * k(p) ** 1.2, lambda p, v, r0=r0: r0 + .010 * v + .014 * np.exp(-(k(p) / .12) ** 2), 260 + 10 * i, dict(bot=.0115), at=pi, twin=None, low=(3, 12), seep=.5,
                        cracks=[(.12, b + .045, .4, .05, .0032)] if i < 2 else ()))
    return out


@kept
def collar():
    H, W = 200, 540
    v, p = np.meshgrid(np.linspace(1, 0, H), np.linspace(0, 1, W), indexing='ij')
    a = D2R(17) + (pi - D2R(17)) * p ** 1.05
    yt = np.interp(p, [0, .10, .20, .275, .36, .52, .62, .70, .84, 1], [1.215, 1.280, 1.355, 1.465, 1.368, 1.350, 1.385, 1.346, 1.340, 1.356])
    rt = np.interp(p, [0, .10, .20, .275, .36, .52, .62, .70, .84, 1], [.335, .385, .445, .535, .455, .420, .440, .412, .402, .408])
    yb, rb = 1.175 + 0 * p, .318 + 0 * p
    yt, rt = blur(yt, (0, 1.2)), blur(rt, (0, 1.2))
    y = yb + (yt - yb) * v
    r = rb + (rt - rb) * v ** 1.45 + .010 * np.sin(v * pi)
    q = Part('collar', 'Body Top', np.stack((r * np.sin(a), y, r * np.cos(a)), -1))
    outward(q)
    c = np.linalg.norm(np.diff(q.P, axis=0), axis=2)
    D = np.concatenate((np.zeros((1, W)), np.cumsum(c, 0)), 0)
    X = np.concatenate((np.zeros((H, 1)), np.cumsum(np.linalg.norm(np.diff(q.P, axis=1), axis=2), 1)), 1)
    sl = np.sqrt(1 + (blur(np.gradient(yt, axis=1), (0, 3)) / np.maximum(np.gradient(X, axis=1), 1e-5)) ** 2)
    D = np.minimum(D / sl, X * 1.3)
    kn, fc = chipped((H, W), q.metres(), .095, .0055, 301)
    r_ = np.random.default_rng(302)
    lines = [l for x, yy, w, L, wd in ((.30, 1.25, 2.0, .09, .0036), (.56, 1.27, -2.2, .08, .0030), (.86, 1.24, 1.2, .07, .0032)) for l in crack(r_, (x, yy), w, L, wd, 3)]
    rimmed(q, D, .0145, .0075, 300, kn, fc, lines, (X, y), seep=.36)
    q.low, q.twin, q.double = (6, 34), 'Body Top', True
    q.colsat = np.unique(np.r_[np.linspace(0, W - 1, 31), [round(k * (W - 1)) for k in (.10, .20, .255, .275, .295, .36, .60, .62, .64)]].round().astype(int))
    return q


@kept
def shoulders():
    out = []
    for name, H, W, inner, outer, high, pts, seed, cracks in (
            ('pauldA', 200, 420, [(.150, 1.190, .300), (.240, 1.262, .165), (.268, 1.300, .000), (.240, 1.262, -.165), (.150, 1.190, -.300)],
             [(.190, 1.095, .378), (.375, 1.172, .222), (.525, 1.285, .000), (.375, 1.172, -.222), (.190, 1.095, -.378)], .030, (.74, .20), 311, [(.13, .07, 1.2, .08, .0038), (.50, .10, 1.9, .07, .0032)]),
            ('pauldB', 210, 460, [(.165, 1.120, .350), (.300, 1.190, .190), (.345, 1.215, .000), (.315, 1.190, -.190), (.165, 1.120, -.350)],
             [(.150, .992, .418), (.385, 1.070, .255), (.560, 1.165, .000), (.385, 1.070, -.255), (.150, .992, -.418)], .030, (.76, .22), 321, [(.17, .075, 1.8, .10, .0044), (.43, .06, 1.1, .08, .0036), (.60, .08, 2.0, .07, .0030)]),
            ('pauldC', 190, 420, [(.240, 1.050, .335), (.355, 1.110, .185), (.400, 1.130, .000), (.355, 1.110, -.185), (.240, 1.050, -.335)],
             [(.255, .985, .385), (.390, 1.012, .225), (.465, 1.050, .000), (.390, 1.012, -.225), (.255, .985, -.385)], .016, (.70, .26), 331, [(.28, .05, 1.7, .08, .0040)])):
        p = np.linspace(-1, 1, W)[None]
        # Points: a long one in the middle, one before and one behind it, notches between.
        spur = np.exp(-(np.abs(np.abs(p) - pts[0]) / .085) ** 1.1)
        u = np.linspace(0, 1, H)[:, None] * (1 + pts[1] * spur - .07 * np.exp(-((np.abs(p) - pts[0] * .55) / .07) ** 2))
        u = u * (1 - .80 * smooth(.80, 1., np.abs(p)) ** .8)
        a_, b_ = spline(inner, W)[None], spline(outer, W)[None]
        up = np.array((.42, .90, 0.))
        G = a_ + (b_ - a_) * u[..., None] + up * (high * np.sin(np.clip(u, 0, 1.1) * pi * .84) * (.45 + .55 * np.sqrt(np.clip(1 - p * p, 0, 1))))[..., None]
        G += up * ((.020 * np.exp(-(np.abs(p) / .055) ** 1.3) + .010 * np.exp(-(np.abs(np.abs(p) - pts[0]) / .05) ** 1.3)) * np.clip(u, 0, 1))[..., None]
        q = Part(name, 'Body Top', G)
        q.flip = (q.normals() @ up).mean() < 0
        c = np.linalg.norm(np.diff(G, axis=0), axis=2)
        D = np.concatenate((np.cumsum(c[::-1], 0)[::-1], np.zeros((1, W))), 0)
        X = np.concatenate((np.zeros((H, 1)), np.cumsum(np.linalg.norm(np.diff(G, axis=1), axis=2), 1)), 1)
        X = X / X[:, -1:] * X[:, -1].mean()
        sl = np.sqrt(1 + (blur(np.gradient(D[0]), 3) / max(np.gradient(X[-1]).mean(), 1e-5)) ** 2)
        D = np.minimum(D / np.minimum(sl, 2.2), np.minimum(X, X[:, -1:] - X) * 1.2)
        kn, fc = chipped((H, W), q.metres(), .085, .0054, seed + 1)
        r_ = np.random.default_rng(seed)
        rimmed(q, D, .0140, .0080, seed, kn, fc, [l for x, y, w, L, wd in cracks for l in crack(r_, (x, y), w, L, wd, 3)], (X, D), seep=.42, wear=1.05)
        q.low, q.twin, q.double = (7, 26), 'Body Top', True
        out.append(q)
    return out


@kept
def belts():
    out = []
    for name, H, W, y, wide, r, seed, tone in (('belt', 86, 520, lambda a: .822 + 0 * a, .070, .361, 401, '#5a2c1d'), ('sling', 64, 480, lambda a: .752 - .030 * np.cos(2 * a) + .012 * np.cos(a), .044, .368, 411, '#432318')):
        v, a = np.meshgrid(np.linspace(0, 1, H), np.linspace(-pi, pi, W), indexing='ij')
        q = Part(name, 'Body Top', np.stack(((r + .005 * np.sin(v * pi)) * np.sin(a), y(a) + wide * (.5 - v), (r + .005 * np.sin(v * pi)) * np.cos(a)), -1), closed=True)
        outward(q)
        d = np.minimum(v, 1 - v) * wide
        x = a * r
        stitch = (np.abs(d - .0085) < .0013) & ((x / .0095) % 1 < .62)
        q.relief = .0042 * bevel(d, .007, 1.) - .0015 * np.exp(-((d - .0085) / .0022) ** 2) + .0014 * stitch
        # Holes of the strap, left of the buckle.
        for i in range(4):
            q.relief -= .004 * (np.hypot(x + .085 + i * .028, y(a) * 0 + (v - .5) * wide) < .0048)
        leathered(q, seed, lin(tone), .75)
        q.albedo = mix(q.albedo, lin('#b08a5a'), .75 * stitch)
        q.low = (3, 36)
        out.append(q)
    return out


@kept
def sleeve():
    H, W = 400, 340
    top, end = np.array((.262, 1.131, 0)), np.array((.395, .617, 0))
    way = unit(end - top)
    ox, oz = np.array((-way[1], way[0], 0)), np.array((0, 0, 1.))
    v, p = np.meshgrid(np.linspace(0, 1, H), np.linspace(0, tau, W), indexing='ij')
    L = .020 + .392 * v
    # Three lames; the lower edge of each comes to a point on the outer side.
    pt = .024 * np.maximum(np.cos(p), 0) ** 1.6 - .006
    cuts = [.135 + pt, .238 + pt, .338 + 0 * pt]
    base = np.interp(L, [.02, .10, .20, .30, .40], [.088, .100, .099, .100, .096])
    step, D = np.zeros((H, W)), np.full((H, W), 9.)
    for i, c in enumerate(cuts):
        lo = cuts[i - 1] if i else 0 * c
        f = np.clip((L - lo) / np.maximum(c - lo, 1e-4), 0, 1)
        on = (L >= lo) & (L < c)
        step = np.where(on, .0135 * f ** 1.5, step)
        D = np.where(on, c - L, D)
    # The bracelet: a heavy gold band.
    band = (L > .345) & (L < .404)
    db = np.where(band, np.minimum(L - .345, .404 - L), 0)
    r = base + step + np.where(band, .0165, 0)
    q = Part('sleeve', 'Arm Right', top + way * L[..., None] + ox * (r * np.cos(p))[..., None] + oz * (r * np.sin(p))[..., None], closed=True)
    q.flip = (q.normals() * (q.P - top - way * L[..., None])).sum(-1).mean() < 0
    kn, fc = chipped((H, W), q.metres(), .080, .0050, 501, True)
    r_ = np.random.default_rng(502)
    lines = [l for x, y, w, l_, wd in ((.10, .185, 1.4, .07, .0042), (.33, .20, 1.9, .06, .0036), (.55, .10, 1.2, .07, .0036), (.02, .30, 1.7, .05, .0038), (.60, .28, 1.5, .05, .0036)) for l in crack(r_, (x, y), w, l_, wd, 3)]
    chase = .0055 * bevel(db, .010, 1.) - .0024 * np.exp(-((db - .0155) / .0026) ** 2) + .0022 * (np.hypot(((p / tau * 14) % 1 - .5) * .048, L - .3745) < .0062)
    rimmed(q, D, .0110, .0062, 500, kn * ~band, fc * ~band, lines, (p * .100, L), extra=np.where(band, chase, 0), gold_extra=band * 1., seep=.42, worn=.35)
    q.glow *= (1 - band)[..., None]
    q.low, q.twin, q.double = (13, 18), 'Arm Left', True
    return q


def low_(y):
    return smooth(.075, .055, y)


@kept
def leg():
    H, W = 640, 400
    prof = np.array([  # y, half width, half depth, how far forward
        (.640, .112, .112, 0), (.520, .118, .118, 0), (.420, .116, .117, 0), (.352, .110, .111, 0), (.341, .112, .113, 0), (.335, .127, .130, .002), (.300, .129, .133, .003), (.268, .128, .131, .003), (.262, .110, .112, .002),
        (.225, .108, .110, .003), (.190, .110, .113, .004), (.176, .122, .126, .005), (.160, .120, .126, .006), (.150, .103, .112, .010), (.118, .098, .120, .018), (.088, .098, .138, .028), (.060, .099, .153, .035), (.044, .100, .157, .036), (.038, .108, .166, .037), (.006, .109, .167, .037), (0, .102, .160, .036)])
    k = np.r_[0, np.cumsum(np.hypot(np.diff(prof[:, 0]), np.diff(prof[:, 1]) * .7))]
    v, p = np.meshgrid(np.linspace(0, 1, H), np.linspace(-pi, pi, W), indexing='ij')
    y, rx, rz, f = (np.interp(v * k[-1], k, prof[:, i]) for i in range(4))
    front = np.maximum(np.cos(p), 0)
    # Knee plate and boot top come to a point before and behind.
    V = np.abs(p) / pi
    fold = 0 * p
    q = Part('leg', 'Leg Right', np.stack((.1292 + (rx + fold) * np.sin(p), y, f + (rz + fold) * np.cos(p)), -1), closed=True)
    q.flip = (q.normals() * (q.P - (.1292, 0, 0)) * (1, 0, 1)).sum(-1).mean() < 0
    m = q.metres()
    X = p * .115
    cloth_, knee, shin, boot = y > .341, (y <= .341) & (y > .262), (y <= .262) & (y > .176), y <= .176
    kn, fc = chipped((H, W), m, .075, .0050, 601, True)
    # ---- plates: knee, shin
    vee = .300 - .036 * np.maximum(0, 1 - np.abs(p) / .9) + .010 * np.maximum(0, np.abs(p) - 2.2)
    D = np.full((H, W), 9.)
    D = np.where(knee, np.minimum(np.minimum(.341 - y, y - .262), np.where(y < .33, np.abs(y - vee) + .0045, 9)), D)
    n = pnoise((H, W), .04 / min(m), 3, 602, True)
    zig = .150 + .012 * np.sin(p * 5 + 1) + .010 * (np.abs(((p / tau * 9) % 1) - .5) * 2 - .5)
    r_ = np.random.default_rng(603)
    a = np.linspace(-pi * .98, pi * .98, 90)
    ring = np.stack((a * .115, .161 + .010 * np.sin(a * 5 + 1) + .012 * (np.abs(((a / tau * 11) % 1) - .5) * 2 - .5)), 1)
    lines = [(ring, .0068)]
    for x in np.linspace(-.32, .32, 9):
        lines += crack(r_, (x, .163), pi / 2 + r_.normal(0, .3), .035 + .03 * r_.random(), .0052, 2)
        lines += crack(r_, (x + .03, .160), -pi / 2 + r_.normal(0, .3), .022 + .03 * r_.random(), .0044, 2)
    hard = 1 - low_(y)
    tiles = np.where(y > .345, laminate(.050 * np.maximum(0, 1 - np.abs(p) / 1.1) - y, .082, .0100), 0) + np.where(shin, laminate(.030 * np.maximum(0, 1 - np.abs(p) / 1.) - y, .058, .0070), 0)
    rimmed(q, D, .0100, .0060, 600, kn * hard * (y > .06), fc * hard, (), None, seep=.45, worn=.35, extra=tiles)
    plate_, pm, pr = q.albedo.copy(), q.metal.copy(), q.rough.copy()
    # ---- above: heavy black cloth; below: a boot of black leather with a worn copper sole
    keep = q.relief.copy()
    q.relief = keep
    leathered(q, 605, lin('#2b2127'), .45)
    low = smooth(.150, .138, y)
    w = np.zeros((H, W, 1))
    al = q.albedo.copy()
    lea = mix(al, lin('#3d2a29'), .45)
    q.albedo = plate_ * (1 - w) + al * w
    q.albedo = mix(q.albedo, lea * 1.15, low * .8)
    q.metal = pm * (1 - w[..., 0]) * (1 - low)
    q.rough = pr * (1 - w[..., 0]) + q.rough * w[..., 0]
    q.rough = q.rough * (1 - low) + .40 * low
    q.give = .2 * np.ones((H, W))
    seam = np.exp(-((np.abs(p) - 1.35 - .5 * smooth(.12, .05, y)) / .022) ** 2) * (y < .15) * (y > .045)
    cap = np.exp(-((y - .052 - .055 * front ** .6 * 0 - .040 * front) / .0030) ** 2) * (front > .25)
    q.relief += -.0028 * seam - .0026 * cap
    q.albedo = mix(q.albedo, SOOT, .8 * np.maximum(seam, cap))
    sole = smooth(.0415, .0395, y)
    dsole = np.minimum(.041 - y, y) * sole
    q.relief += sole * (.0035 * bevel(dsole, .006, 1.) - .0018 * (np.abs(((X / .022) % 1) - .5) < .06))
    gilt(q, sole * .85, 606, .6, .42)
    q.albedo = mix(q.albedo, q.albedo * np.array((.36, .26, .22)), sole)
    lava(q, X, y, lines, 1., .0050, .012)
    lick = np.exp(-np.abs(y - .163) / .020) * smooth(.45, .75, n) * (y < .20) * (y > .10)
    q.glow = np.maximum(q.glow, ember(.42 * lick))
    q.low, q.twin, q.kind = (26, 22), 'Leg Left', LAVA
    return q


def plates():
    return trunk() + [collar()] + shoulders() + belts() + [sleeve(), leg()]


# ==== small things: the stone on the breast, the buckle, hooks, thorns on the shoulders
def trinket_cards():
    return (claw_card(), dot_card('gold', lin('#b4631c'), .85, .74), dot_card('fire', lin('#e2560e'), 0, .12, lin('#ff7a16')), dot_card('dark', lin('#241a1e'), .3, .4))


def kite(m, card, far, c, n, up, w, high, low, deep, kind=0, heat=0., table=.36, **k):
    """A cut lozenge: a girdle of four corners, a smaller table, every face with a light of its own."""
    n = unit(n)
    r = unit(np.cross(up, n))
    u = np.cross(n, r)
    c = np.asarray(c, float)
    ring_ = lambda q, z: [c + u * high * q + n * z, c + r * w * q + n * z, c - u * low * q + n * z, c - r * w * q + n * z]
    V = ring_(1, 0) + ring_(table, deep)
    faces = [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4, 5, 6, 7)]
    for f, q in zip(faces, (1.05, .50, .34, .78, 1.45)):
        faceted(m, card, far, V, [f], 'Body Top', kind=kind, heat=heat * q, mid=c - n * deep, **k)


def lozenge(m, card, far, c, n, up, w, high, low, band, deep, **k):
    """Its setting: a bevelled frame."""
    n = unit(n)
    r = unit(np.cross(up, n))
    u = np.cross(n, r)
    c = np.asarray(c, float)
    ring_ = lambda q, z: [c + u * (high + q * 1.5) + n * z, c + r * (w + q) + n * z, c - u * (low + q * 2.2) + n * z, c - r * (w + q) + n * z]
    V = ring_(band, -.014) + ring_(band, .004) + ring_(band * .45, .016) + ring_(0, .004)
    faceted(m, card, far, V, [(a * 4 + i, a * 4 + (i + 1) % 4, a * 4 + 4 + (i + 1) % 4, a * 4 + 4 + i) for a in range(3) for i in range(4)], 'Body Top', kind=0, mid=c - n * .05, **k)


def trinkets(m, cards, far):
    cl, gold, gem, dark = cards
    # The stone: fire behind glass, a long gold point under it.
    c, n = np.array((0, 1.118, .372)), (0, .06, 1)
    lozenge(m, gold, far, c, n, (0, 1, 0), .058, .088, .092, .017, .02)
    kite(m, gem, far, c + (0, 0, .004), n, (0, 1, 0), .056, .084, .088, .034, EMBERS, .62)
    claw(m, gold, far, (0, 1.010, .368), (0, -1, -.02), .165, .017, (0, 0, -.004), n=6, flat=.8, heat=0., kind=0)
    for s in (-1, 1):
        claw(m, gold, far, (s * .050, 1.085, .366), (s * .55, -1, -.10), .110, .010, (-s * .014, 0, 0), n=6, heat=0., kind=0)
        claw(m, gold, far, (s * .058, 1.135, .362), (s * 1, .72, -.18), .085, .010, (0, .016, -.008), n=6, heat=0., kind=0)
    # The one between the wings: a gold pyramid on a black lozenge.
    c, n = np.array((0, 1.090, -.392)), (0, .02, -1)
    kite(m, gold, far, c, n, (0, 1, 0), .046, .090, .090, .034, table=.05)
    claw(m, cl, far, (0, 1.170, -.385), (0, 1, -.10), .085, .026, (0, 0, .0), flat=.8, heat=.6, kind=LAVA)
    # The buckle, its tongue and the loop beside it.
    y, z = .822, .374
    P = [(x * .046, y + q * .043, z - .004 * abs(x)) for x, q in ((-1, -.72), (-.80, -1), (0, -1), (.80, -1), (1, -.72), (1, 0), (1, .72), (.80, 1), (0, 1), (-.80, 1), (-1, .72), (-1, 0))]
    tube(m, gold, far, P, .0092, 'Body Top', 8, closed=True)
    tube(m, gold, far, [(-.044, y, z + .004), (-.01, y, z + .012), (.052, y, z + .008)], lambda t: .0062, 'Body Top', 6)
    tube(m, gold, far, [(.082, y - .038, z - .006), (.082, y + .038, z - .006)], .0072, 'Body Top', 6)
    # Hooks on the lower belt.
    for s in (-1, 1):
        o = np.array((s * .135, .738, .352))
        n = np.array((s * .37, 0, .93))
        for way, L, b in (((s * .25, -1, .05), .070, (s * .018, 0, 0)), ((s * 1, .25, -.3), .044, (0, .012, 0)), ((-s * 1, .35, .3), .044, (0, .012, 0)), ((0, 1, 0), .036, (0, 0, 0))):
            claw(m, gold, far, o + n * .012, way, L, .0115, b, n=5, seg=7, heat=0., kind=0)
    # Thorns: on the shoulders before and behind, between the wings.
    for s in (-1, 1):
        for at, way, L, r, b in (((.375, 1.262, .060), (.62, .80, .22), .165, .034, (.030, -.005, 0)), ((.360, 1.255, -.075), (.60, .72, -.35), .150, .031, (.030, 0, 0)),
                                 ((.520, 1.155, .000), (1, .22, .0), .135, .032, (0, .030, 0)), ((.425, 1.125, .165), (.72, .10, .66), .105, .025, (0, .020, 0)), ((.425, 1.125, -.165), (.72, .10, -.66), .105, .025, (0, .020, 0)),
                                 ((.150, 1.195, -.340), (.35, .55, -.85), .085, .021, (0, .020, 0)), ((.235, 1.185, -.290), (.50, .75, -.60), .100, .023, (0, .015, 0))):
            claw(m, cl, far, at, way, L, r, b, side=s, seg=9, flat=.72, heat=.8, kind=LAVA)
