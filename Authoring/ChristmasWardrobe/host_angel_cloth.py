"""The angel's coat, skirt and sleeves: cut, hung (host_sculpt.drape) and painted here."""
from pathlib import Path
import host_sculpt as h
from host_sculpt import *
from host_angel import IVORY, SHADE, DEEP, GOLD, GOLDLIT, GOLDDARK, CLOTH, PARTS

CREAM = lin('#f0e0c8')


# ---- gold: cast, chased, worn
def gild(q, where, seed=0, rough=.30):
    """Paints gold where `where` (0..1) is; hollows dark brown, edges rubbed bright."""
    H, W = q.size
    k = hollows(q, 4)
    k2 = hollows(q, 14)
    n = noise((H, W), 60, 4, seed + 70)
    f = noise((H, W), 7, 2, seed + 71)
    c = mix(GOLD * (.86 + .28 * (n[..., None])), GOLDLIT, np.clip(.85 * np.maximum(k, 0) + .25 * np.maximum(k2, 0), 0, 1))
    c = mix(c, GOLDDARK, np.clip(.95 * np.maximum(-k, 0) + .55 * np.maximum(-k2, 0) + .35 * smooth(.62, .85, n), 0, .92))
    q.albedo = mix(q.albedo, c, where)
    q.metal = q.metal * (1 - where) + where
    r = np.clip(rough + .22 * (n - .5) + .16 * (f - .5) + .30 * np.maximum(-k, 0) - .10 * np.maximum(k, 0), .12, .9)
    q.rough = q.rough * (1 - where) + r * where
    q.give = q.give * (1 - where)


def silk(q, seed=0, tone=CREAM, dirt=1.):
    """Heavy ivory satin: weave, warm shade in the folds, cool light on their backs, a little age at the hem."""
    H, W = q.size
    m = min(q.metres())
    base = q.sculpted()
    big = blur(base, .030 / m)
    out = ((base - big) * q.normals()).sum(-1)                    # how far a fold stands out
    fold = np.clip(out / .009, -1, 1)
    n, f = noise((H, W), .10 / m, 4, seed), noise((H, W), .012 / m, 3, seed + 1)
    y, x = np.mgrid[:H, :W]
    weave = np.sin(x * pi / 2.0) * .5 + np.sin(y * pi / 2.0 + (x % 4 > 1) * pi) * .5
    q.relief = q.relief + .00010 * weave + .0006 * (f - .5)
    c = mix(tone * (.80 + .22 * n[..., None]), IVORY * 1.04, np.clip(fold * .8, 0, 1))
    c = mix(c, SHADE * .46, np.clip(-fold * 1.05, 0, .94))
    c = mix(c, lin('#c4a08c'), .30 * np.clip(-fold, 0, 1) * n)
    # Under what it hangs from it is darker, and a breath of rose and blue goes over so much ivory.
    c = c * (1 - .30 * smooth(.16, 0, y / H))[..., None]
    big_ = noise((H, W), .16 / m, 2, seed + 40)
    c = c * mix(np.array((1.03, .985, .945)), np.array((.965, .975, 1.0)), big_)
    low = smooth(.75, 1., y / H)
    c = mix(c, lin('#a8917f'), dirt * .38 * low * smooth(.40, .75, n * .7 + f * .3))
    q.albedo = c
    q.rough = np.clip(.50 + .10 * (f - .5) - .10 * np.maximum(fold, 0) + .12 * low, .25, .9)
    q.give = np.clip(.62 + .25 * fold, .2, 1)
    q.metal = np.zeros((H, W))


def braid(d, w, height=.0042):
    """A gold hem along an edge, d metres in: a flat band between two cords, chased with a twist. Returns relief, mask."""
    x = d / w
    cord = lambda at, r: np.sqrt(np.clip(1 - ((x - at) / r) ** 2, 0, 1)) * height
    flat = np.where((x > 0) & (x < 1), height * .42, 0)
    return np.maximum(flat, np.maximum(cord(.14, .15), cord(.86, .14))), ((x > -.02) & (x < 1.0)).astype(float)


def stitched(q, high, where, seed=5):
    """Embroidery: raised gold thread laid side by side, with its own shadow on the cloth."""
    H, W = q.size
    y, x = np.mgrid[:H, :W]
    thread = np.sin((x + y) * pi / 2.6) * .5 + .5
    q.relief = q.relief + high + where * thread * .00022
    shade = np.clip(blur(where, 5) * 1.5 - where, 0, 1)
    q.albedo = mix(q.albedo, DEEP * .75, .62 * shade * (1 - where))
    keep = q.relief
    gild(q, where, seed, .40)
    q.albedo = mix(q.albedo, q.albedo * .72, where * (1 - thread) * .45)
    q.relief = keep


# ---- ornament: acanthus, in metres
def acanthus(s, x, y, size, way=1, lean=0.):
    """One leaf spray growing up from (x, y): relief in metres."""
    R = np.zeros(s.X.shape)
    turn = lambda P: np.array([(x + way * (px * cos(lean) - py * sin(lean)) * size, y + (px * sin(lean) + py * cos(lean)) * size) for px, py in P])
    leaf = lambda P, w: s.leaf(turn(spline(P, 40)), lambda t: max(.0006, w * size * (sin(pi * min(1, .12 + .92 * t)) ** .8)))
    for P, w in (([(0, 0), (.16, .16), (.38, .20), (.52, .12), (.50, .02)], .070), ([(.02, .14), (.12, .36), (.32, .46), (.46, .40)], .062),
                 ([(0, .30), (.05, .52), (.20, .66), (.33, .62)], .052), ([(.10, .08), (.30, .02), (.52, -.10)], .040)):
        R = np.maximum(R, leaf(P, w))
    R = np.maximum(R, s.cord(turn(curl((.40, .10), .105, pi * .5, -1.05, 40)), lambda t: .024 * size * (1 - .55 * t) + .0004))
    return R


def tree(s, x, y0, y1, w):
    """The large motif of the back: a stem of leaves, three pairs of sprays, a bud on top."""
    H = y1 - y0
    R = s.leaf(np.array([(x, y0 + H * .62), (x, y1)]), lambda t: max(.0006, .062 * H * sin(pi * min(1, .10 + .95 * t)) ** .7))
    R = np.maximum(R, s.leaf(np.array([(x, y0 + H * .02), (x, y0 + H * .70)]), lambda t: .040 * H * (sin(pi * min(1, .06 + .9 * t))) ** .6 + .0008))
    for k in (-1, 1):
        for a, size, lean in ((.50, .30, .22), (.27, .50, .06), (.03, .78, -.10)):
            R = np.maximum(R, acanthus(s, x + k * .008 * H, y0 + H * a, H * size * w, k, lean))
    return R


# ==== the cut
def ring(rad, y):
    return lambda a: np.array((rad(a) * sin(a), y, rad(a) * cos(a)))


def cut(a0, a1, top, low, r0, r1, rows, cols):
    """A piece between two angles (0 = front), before it falls into folds."""
    G = np.zeros((rows, cols, 3))
    for j in range(cols):
        p = j / (cols - 1)
        for i in range(rows):
            t = i / (rows - 1)
            a = a0(t) + p * (a1(t) - a0(t))
            r = r0 + (r1 - r0) * t ** 1.2
            G[i, j] = (r * sin(a), top - (top - low(p)) * t, r * cos(a))
    return G


def hang(rig, scratch):
    """All pieces. Each layer has a smallest distance of its own from the middle, so none goes through another."""
    import hashlib, inspect
    R = radians
    c = lambda v: (lambda t: v)
    line = lambda a, b: (lambda t: a + (b - a) * smooth(0, .75, t))

    def layer(k, flare=0.):
        # The trunk, the hips, then a slow flare; and each layer a hand's back further out.
        y = np.array([0, .30, .60, .80, .95, 1.10, 1.25])
        r = np.array([.400, .378, .345, .328, .326, .325, .322]) + .0165 * k + flare * np.array([1.2, 1, .52, .22, .08, 0, 0])
        return lambda a, h: np.interp(h, y, r)
    pieces = {
        'skirt': (cut(c(-pi), c(pi), .800, lambda p: .350 - .075 * max(0, 1 - abs(p - .5) * 9), .333, .425, 24, 200), lambda t: 1.10 + .42 * t, layer(-.6), .15, 21),
        'under': (cut(line(R(98), R(80)), line(R(262), R(280)), 1.150, lambda p: .222 + .012 * cos(p * 25), .345, .540, 40, 110), lambda t: 1.03 + .30 * t, layer(1, .075), .3, 9),
        'underR': (cut(line(R(47), R(54)), line(R(68), R(94)), 1.150, lambda p: .232, .345, .540, 40, 34), lambda t: 1.03 + .26 * t, layer(1, .075), .3, 3),
        'side2': (cut(line(R(104), R(88)), line(R(142), R(146)), 1.165, lambda p: .245 + .230 * p, .362, .610, 40, 34), lambda t: 1.02 + .20 * t, layer(2.4, .125), .45, 1.6),
        'back': (cut(line(R(139), R(148)), line(R(221), R(212)), 1.165, lambda p: .165 + .260 * abs(2 * p - 1), .372, .590, 42, 48), lambda t: 1.0 + .10 * t, layer(3.6, .100), .7, 2),
        'frontR': (cut(line(R(43), R(41)), line(R(66), R(84)), 1.185, lambda p: .445 - .215 * p, .362, .610, 42, 34), lambda t: 1.02 + .18 * t, layer(2.6, .125), .5, 1.7),
    }
    src = (inspect.getsource(h.drape) + inspect.getsource(hang)).encode()
    done = Path(scratch) / f'drape-{hashlib.md5(src).hexdigest()[:12]}.npz'
    done.parent.mkdir(parents=True, exist_ok=True)
    if not done.exists():
        np.savez(done, **{k: h.drape(g, f, l, stiff=s, seed=i, folds=n) for i, (k, (g, f, l, s, n)) in enumerate(pieces.items())})
    z = np.load(done)
    for k in z.files:
        print('hung', k, 'y', z[k][..., 1].min().round(3), 'widest', np.hypot(z[k][..., 0], z[k][..., 2]).max().round(3))
    return dict(z)


def finer(G, H, W):
    """A hung grid at the size of its picture, without the marks of the coarse one."""
    k = np.stack([nd.gaussian_filter(G[..., i], (.8, .9), mode='nearest') for i in range(3)], -1)
    y, x = np.meshgrid(np.linspace(0, G.shape[0] - 1, H), np.linspace(0, G.shape[1] - 1, W), indexing='ij')
    return np.stack([nd.map_coordinates(k[..., i], [y, x], order=3, mode='nearest') for i in range(3)], -1)


def flat(q):
    """The piece laid flat: metres across from its middle, metres up from its hem, and to its edges."""
    H, W = q.size
    a = np.linalg.norm(np.diff(q.P, axis=1), axis=2)
    X = np.concatenate((np.zeros((H, 1)), np.cumsum(a, 1)), 1)
    w = X[:, -1:]
    b = np.linalg.norm(np.diff(q.P, axis=0), axis=2)
    D = np.concatenate((np.cumsum(b[::-1], 0)[::-1], np.zeros((1, W))), 0)
    X, D, w = blur(X, 3), blur(D, 3), blur(w, 6)
    return X - w / 2, D, w[:, 0]


def outward(q):
    """Its face looks away from the body."""
    n = q.normals()
    o = q.P.copy()
    o[..., 1] = 0
    if (n * o).sum(-1).mean() < 0:
        q.flip = not q.flip


CHAINS = []


def chained(q, count, points, first=None, **how):
    """Hangs the piece on `count` chains side by side."""
    H, W = q.size
    o = len(CHAINS)
    for k in range(count):
        c = int(round(k * (W - 1) / (count - 1)))
        P = q.P[np.linspace(0, H - 1, points).round().astype(int), c]
        CHAINS.append(dict(at=P.round(4).tolist(), side=o + k + 1 if k < count - 1 else -1, on='body', **how))
    assert len(CHAINS) <= 32 and sum(len(k['at']) for k in CHAINS) <= 160, len(CHAINS)
    q.motion = CLOTH
    q.weight = np.repeat(np.linspace(0, 1, H)[:, None], W, 1)
    q.extra = np.repeat(np.linspace(o, o + count - 1, W)[None], H, 0)


def coat(rig, scratch):
    G = hang(rig, scratch)
    # Folds: deep ones that run from the seam and open towards the hem, and a few that die out half way.
    for k, many, deep, seed in (('skirt', 24, .017, 1), ('under', 12, .026, 2), ('underR', 4, .025, 3), ('side2', 2.6, .032, 4), ('back', 4, .028, 5), ('frontR', 2.6, .031, 6)):
        g = G[k]
        H, W = g.shape[:2]
        p, t = np.linspace(0, 1, W)[None], np.linspace(0, 1, H)[:, None]
        q = p * many + .22 * np.sin(p * many * 2.1 + seed) + .10 * t * np.sin(seed * 2.3)
        f = 1 - 2 * np.abs(np.sin(q * pi)) ** .72                 # broad backs, narrow valleys
        half = np.cos(q * 2 * pi * 1.62 + seed * 1.7) * smooth(.75, .15, t) * .30
        still = 1 if k in ('skirt', 'under') else smooth(0, .10, np.minimum(p, 1 - p))
        # The middle of the back stays calm enough to carry its embroidery.
        calm = 1 - .55 * np.exp(-((p - .5) / .20) ** 2) if k == 'back' else 1
        o = g * (1, 0, 1)
        o = o / np.linalg.norm(o, axis=2, keepdims=True)
        G[k] = g + o * (deep * (.18 + .82 * t ** .8) * (f * -1 * .5 + half) * still * calm)[..., None]
    # And whatever lies over something is really over it.
    def over(k, j, gap):
        a, b = G[k], G[j]
        ang = lambda v: np.arctan2(v[..., 0], v[..., 2])
        e, i = cKDTree(np.column_stack((np.cos(ang(b)).ravel() * .4, np.sin(ang(b)).ravel() * .4, b[..., 1].ravel()))).query(np.column_stack((np.cos(ang(a)).ravel() * .4, np.sin(ang(a)).ravel() * .4, a[..., 1].ravel())))
        r = np.hypot(b[..., 0], b[..., 2]).ravel()[i].reshape(a.shape[:2]) + gap
        r = np.where(e.reshape(r.shape) < .05, r, 0)
        mine = np.hypot(a[..., 0], a[..., 2])
        push = nd.gaussian_filter(np.maximum(r - mine, 0), 2.6) * 1.25
        G[k] = a * (1, 0, 1) * ((mine + nd.gaussian_filter(np.maximum(push, np.maximum(r - mine, 0)), 1.1)) / mine)[..., None] + a * (0, 1, 0)
    for k, j, gap in (('underR', 'skirt', .008), ('under', 'skirt', .008), ('side2', 'under', .010), ('frontR', 'underR', .010), ('back', 'under', .012), ('back', 'side2', .020)):
        over(k, j, gap)
    m = G['side2'][:, ::-1] * (-1, 1, 1)
    keep, G['side2'] = G['side2'], m
    over('back', 'side2', .020)
    G['side2'] = keep
    for r in ('side2', 'frontR', 'underR'):
        l = {'side2': 'side1'}.get(r, r[:-1] + 'L')
        G[l] = G[r][:, ::-1] * (-1, 1, 1)
    out = []

    def panel(name, H, W, low, seed, hem=.026, side=.018, line=.010, chains=3, mass=1., motif=None, dirt=1., casts=True):
        q = Part(name, 'Body Top', finer(G[name], H, W))
        outward(q)
        X, D, w = flat(q)
        silk(q, seed, dirt=dirt)
        R, M = braid(D, hem)
        if side:
            for d in (w[:, None] / 2 - X, X + w[:, None] / 2):
                r2, m2 = braid(d, side)
                R, M = np.maximum(R, r2), np.maximum(M, m2)
        if line:
            for d in [D - hem - .016] + ([w[:, None] / 2 - np.abs(X) - side - .013] if side else []):
                inside = (D > hem + .012) & ((w[:, None] / 2 - np.abs(X) > side + .009) if side else True)
                k = np.sqrt(np.clip(1 - (d / .0034) ** 2, 0, 1)) * .0026 * inside
                R, M = np.maximum(R, k), np.maximum(M, (k > .0004) * 1.)
        if motif is not None:
            r3 = motif(Sheet(X, D))
            r3 = np.minimum(r3, .0065)
            R, M = np.maximum(R, r3), np.maximum(M, smooth(.0002, .0012, r3))
        stitched(q, R, M, seed)
        q.low, q.double, q.casts = low, True, casts
        if chains:
            chained(q, chains, 5, weight=mass)
        out.append(q)
        return q
    panel('back', 780, 390, (22, 14), 1, .030, .020, chains=4, mass=1.25, motif=lambda s: tree(s, 0, .085, .520, .80))
    for n, k in (('side1', -1), ('side2', 1)):
        panel(n, 480, 200, (18, 10), 2 + k, .026, .016, chains=2, mass=1.2, motif=lambda s, k=k: acanthus(s, -.045 * -k, .060, .17, k, .1))
    for n, k in (('frontL', -1), ('frontR', 1)):
        panel(n, 640, 215, (20, 8), 8 + k, .028, .018, chains=2, mass=1.2, motif=lambda s, k=k: np.maximum(acanthus(s, .012 * k, .070, .27, k, .05), np.maximum(acanthus(s, .005 * k, .205, .18, -k, .1), acanthus(s, .012 * k, .300, .12, k, .2))))
    panel('under', 340, 500, (12, 34), 12, .030, 0, 0, chains=5, mass=.8)
    for n, k in (('underL', -1), ('underR', 1)):
        panel(n, 340, 150, (12, 11), 14 + k, .030, 0, 0, chains=2, mass=.8)
    panel('skirt', 270, 700, (9, 60), 17, .024, 0, 0, chains=7, mass=.7, dirt=.5)
    return out


PARTS.append(coat)
