"""The angel's metalwork, sleeves, boots, laurel, stones and halo."""
import host_sculpt as h
from host_sculpt import *
from host_angel import IVORY, SHADE, DEEP, GOLD, GOLDLIT, GOLDDARK, PARTS, FLOAT, LOOSE
from host_angel_cloth import silk, gild, braid, stitched, flat, outward, acanthus, chained, CREAM

ONE = lambda q: np.ones(q.size)


def shell(name, socket, H, W, rows, half, r, bulge=0., at=0., flip=False):
    """A plate on the trunk. rows(v) height, half(v) half width as an angle, r(p, v) distance from the middle."""
    v, p = np.meshgrid(np.linspace(0, 1, H), np.linspace(-1, 1, W), indexing='ij')
    hw = np.interp(v[:, 0], *half)[:, None] if isinstance(half, tuple) else half(v)
    a = at + p * hw
    rr = r(p, v)
    y = rows(v, p)
    q = Part(name, socket, np.stack((rr * np.sin(a), y, rr * np.cos(a)), -1))
    outward(q)
    return q, p, v, a


def rim(q, d, w, high):
    """A raised rounded border, d metres in from the edge."""
    return np.sqrt(np.clip(1 - ((d - w * .5) / (w * .5)) ** 2, 0, 1)) * high


def edge(q):
    """Metres to the nearest edge."""
    H, W = q.size
    X, D, w = flat(q)
    top = np.cumsum(np.concatenate((np.zeros((1, W)), np.linalg.norm(np.diff(q.P, axis=0), axis=2)), 0), 0)
    return np.minimum(np.minimum(D, blur(top, 3)), w[:, None] / 2 - np.abs(X)), X, D


def rays(X, Y, c, count, r0, r1, wide, high, turn=0., longest=None):
    """A sun: two-sloped rays about c."""
    x, y = X - c[0], Y - c[1]
    r, a = np.hypot(x, y), np.arctan2(x, y) + turn
    k = a / tau * count
    i = np.round(k)
    off = np.abs(k - i) * tau / count * r                         # metres from the ray's own line
    m = (i.astype(int) % count)
    L = np.array([longest(j) if longest else 1. for j in range(count)])[m]
    t = (r - r0) / (r1 * L - r0)
    w = wide * np.clip(1 - t, 0, 1) * smooth(-.05, .08, t)
    return np.where((t > 0) & (t < 1) & (off < w), (1 - off / np.maximum(w, 1e-5)) * high * (.35 + .65 * (1 - t)), 0)


def armour(rig, scratch):
    out = []
    # ---- the band under everything
    q, p, v, a = shell('cuirass', 'Body Top', 150, 560, lambda v, p: 1.245 - .400 * v, lambda v: np.full(v.shape, pi), lambda p, v: .318 + .010 * np.sin(v * pi) - .055 * smooth(.10, 0, v))
    q.closed = True
    X, Y = a * .32, 1.245 - .4 * v
    R = .0040 * np.maximum(0, 1 - np.abs(((a / tau * 18) % 1) - .5) / .07) + np.maximum(rim(q, (v) * .4, .020, .006), rim(q, (1 - v) * .4, .018, .006))
    zig = np.abs(((a / tau * 18) % 1) - .5) * 2
    R += np.where(np.abs(v - .30 - .34 * zig) < .022, .0034, 0) + np.where(np.abs(v - .48 - .34 * zig) < .014, .0024, 0)
    q.relief = blur(R, 1.)
    gild(q, ONE(q), 21, .36)
    q.albedo *= .80
    q.low = (5, 40)
    out.append(q)
    # ---- the breastplate: a shield with a sun on it
    half = ([0, .03, .13, .32, .52, .78, 1], [.60, .63, .66, .60, .46, .20, .012])
    q, p, v, a = shell('breast', 'Body Top', 560, 470, lambda v, p: 1.236 - .540 * v - .012 * np.abs(p) * (1 - v), half, lambda p, v: .338 + .034 * np.sqrt(np.clip(1 - p * p, 0, 1)) * np.sin(np.clip(.2 + v * .9, 0, 1) * pi) + .012 * np.exp(-(p / .10) ** 2))
    d, X, D = edge(q)
    Y = q.P[..., 1]
    c = (0., 1.050)
    ro = np.hypot(X, Y - c[1])
    R = np.maximum(rim(q, d, .017, .0085), rim(q, d - .021, .007, .0038))
    ground = d > .030
    # Folded planes behind the sun, as cut with a chisel.
    fold = np.maximum(np.abs(((np.arctan2(X, Y - c[1]) / tau * 24) % 1) - .5) * 2, 0)
    R = np.where(ground, np.maximum(R, .0045 * fold * smooth(.05, .16, ro)), R)
    chev = np.abs(Y - (1.150 - 1.05 * np.abs(X)))
    for o in (0, .085, .215):
        k = np.sqrt(np.clip(1 - ((Y - (1.175 - o - .92 * np.abs(X))) / .0052) ** 2, 0, 1)) * .0050
        R = np.where(ground & (ro > .105), np.maximum(R, k), R)
    big = lambda j: {0: 1.02, 8: 1.92, 4: 1.0, 12: 1.0}.get(j, .84 if j % 4 == 2 else .56 if j % 2 else .70)
    R = np.where(ground, np.maximum(R, rays(X, Y, c, 16, .044, .168, .0215, .0190, longest=big)), R)
    R = np.maximum(R, np.sqrt(np.clip(1 - ((ro - .053) / .0095) ** 2, 0, 1)) * .0150)
    R = np.where(ro < .046, .004, R)
    q.relief = blur(R, .8)
    gild(q, ONE(q), 22, .24)
    # The sun shines on its own plate a little.
    q.glow = lin('#ffb347') * (.10 * np.exp(-(ro / .070) ** 2) * (R > .004))[..., None]
    q.low = (22, 18)
    out.append(q)
    breast = q
    # ---- the belt
    q, p, v, a = shell('belt', 'Body Top', 100, 760, lambda v, p: .872 - .108 * v, lambda v: np.full(v.shape, pi), lambda p, v: .336 + .008 * np.sin(v * pi))
    q.closed = True
    dv = np.minimum(v, 1 - v) * .108
    R = np.maximum(rim(q, dv, .015, .0075), rim(q, dv - .021, .006, .0030))
    ang = (a / tau * 20 + .5) % 1 - .5
    R = np.maximum(R, np.where((np.abs(ang) * 20 / 20 * .105 + np.abs(v - .5) * .108) < .021, .0062, 0))
    for s in (-1, 1):
        x, y = (a - s * .40) * .345, (v - .5) * .108
        box = np.maximum(np.abs(x) / .026, np.abs(y) / .052)
        R = np.where(box < 1, .006 + .0085 * np.clip((1 - box) / .35, 0, 1), R)
        R = np.where(np.maximum(np.abs(x) / .010, np.abs(y) / .024) < 1, .0040, R)
    q.relief = blur(R, .9)
    gild(q, ONE(q), 23, .30)
    q.low = (4, 40)
    out.append(q)
    # ---- the yoke behind: a tall collar that comes to a point between the wings
    half = ([0, .10, .24, .36, .50, .66, .84, 1], [1.12, 1.16, 1.00, .66, .36, .27, .17, .010])
    q, p, v, a = shell('yoke', 'Body Top', 480, 640, lambda v, p: 1.300 - .400 * v + .060 * np.abs(p) ** 2.4 * (1 - v) ** 2, half,
                       lambda p, v: .392 - .040 * smooth(0, .20, v) + .058 * smooth(.20, .50, v) + .010 * np.exp(-(p / .14) ** 2) * smooth(.2, .5, v), at=pi)
    d, X, D = edge(q)
    Y = q.P[..., 1]
    R = np.maximum(rim(q, d, .016, .0080), rim(q, d - .020, .006, .0034))
    s_ = Sheet(X, Y)
    K = np.zeros(q.size)
    for s in (-1, 1):
        for P, w in ((curl((s * .060, 1.182), .046, pi * (.5 + .5 * s) + s * .4, s * 1.35), .0088), (curl((s * .142, 1.232), .036, pi * (.5 - .5 * s), -s * 1.25), .0074), (curl((s * .052, 1.092), .030, pi * (.5 + .5 * s), -s * 1.1), .0070)):
            K = np.maximum(K, s_.cord(P, lambda t, w=w: w * (1 - .45 * t)))
        K = np.maximum(K, s_.leaf(spline([(s * .100, 1.180), (s * .160, 1.196), (s * .235, 1.250), (s * .330, 1.278)], 30), lambda t: .0150 * sin(pi * min(1, .1 + .9 * t)) + .0006))
        K = np.maximum(K, s_.leaf(spline([(s * .010, 1.225), (s * .040, 1.262), (s * .100, 1.280)], 30), lambda t: .0120 * sin(pi * min(1, .1 + .9 * t)) + .0006))
    K = np.maximum(K, s_.leaf(np.array([(0, 1.125), (0, 1.300)]), lambda t: .024 * sin(pi * min(1, .12 + .9 * t)) + .0006))
    g = np.abs(X) / .046 + np.abs(Y - 1.025) / .080
    R = np.maximum(R, np.where((d > .028) & (g > 1.36), K, 0))
    R = np.maximum(R, np.where((g > .96) & (g < 1.34), .0105 * np.sqrt(np.clip(1 - ((g - 1.15) / .19) ** 2, 0, 1)), 0))
    q.relief = blur(R, .8)
    gild(q, ONE(q), 24, .26)
    q.low, q.double = (18, 30), True
    out.append(q)
    # ---- a pennant under it: ivory in a gold frame, a palmette over two scrolls, a small stone in their knot
    half = ([0, .66, 1], [.262, .262, .012])
    q, p, v, a = shell('pennant', 'Body Top', 300, 230, lambda v, p: .955 - .262 * v, half, lambda p, v: .426 + .020 * v, at=pi)
    silk(q, 25, dirt=0)
    q.albedo = mix(q.albedo, lin('#caa27c'), .28)
    d, X, D = edge(q)
    Y = q.P[..., 1]
    R = np.maximum(rim(q, d, .017, .0075), rim(q, d - .021, .005, .0030))
    s_ = Sheet(X, Y)
    K = s_.leaf(np.array([(0, .838), (0, .934)]), lambda t: .0150 * sin(pi * min(1, .1 + .9 * t)) + .0006)
    K = np.maximum(K, s_.leaf(np.array([(0, .812), (0, .722)]), lambda t: .0120 * sin(pi * min(1, .1 + .9 * t)) + .0006))
    for s in (-1, 1):
        for P, w in (([(s * .006, .836), (s * .030, .880), (s * .046, .916)], .0115), ([(s * .008, .832), (s * .046, .850), (s * .074, .884)], .0100), ([(s * .008, .816), (s * .030, .784), (s * .030, .752)], .0090)):
            K = np.maximum(K, s_.leaf(spline(P, 30), lambda t, w=w: w * sin(pi * min(1, .1 + .9 * t)) + .0006))
        K = np.maximum(K, s_.cord(curl((s * .052, .812), .026, pi * (.5 + .5 * s) + s * .6, -s * 1.2), lambda t: .0056 * (1 - .4 * t)))
    g = np.hypot(X, Y - .824)
    K = np.maximum(K, np.sqrt(np.clip(1 - ((g - .0165) / .0050) ** 2, 0, 1)) * .0070)
    R = np.maximum(R, np.where(d > .024, np.minimum(K, .0075), 0))
    stitched(q, R, smooth(.0003, .0012, R), 26)
    q.low = (8, 7)
    out.append(q)
    # ---- shoulders: two pointed gold plates over an ivory one, each from the brooch round to the wing; open at the throat.
    # The right side; the left is its mirror. Edges as (x, y, z) from front to back.
    for name, H, W, inner, outer, high, cloth_, seed in (
        ('plateA', 190, 400, [(.205, 1.170, .322), (.232, 1.262, .200), (.246, 1.338, .020), (.238, 1.285, -.180), (.216, 1.190, -.318)],
         [(.262, 1.118, .336), (.352, 1.140, .212), (.452, 1.262, .000), (.352, 1.150, -.205), (.258, 1.130, -.330)], .034, 0, 31),
        ('plateB', 170, 400, [(.214, 1.140, .322), (.262, 1.190, .205), (.292, 1.232, .010), (.262, 1.195, -.195), (.220, 1.150, -.318)],
         [(.272, 1.062, .344), (.374, 1.060, .220), (.474, 1.142, .000), (.374, 1.066, -.214), (.268, 1.075, -.336)], .026, 0, 32),
        ('mantlet', 230, 400, [(.220, 1.100, .318), (.278, 1.130, .205), (.318, 1.160, .005), (.278, 1.132, -.195), (.226, 1.104, -.314)],
         [(.288, .960, .352), (.402, .935, .232), (.482, .975, .000), (.402, .940, -.226), (.284, .965, -.344)], .016, 1, 33)):
        u = np.linspace(0, 1, H)[:, None, None]
        a_, b_ = spline(inner, W)[None], spline(outer, W)[None]
        p = np.linspace(-1, 1, W)[None]
        up = np.array((.42, .90, 0.))
        G = a_ + (b_ - a_) * u + up * (high * np.sin(u[..., 0] * pi * .86) * (.45 + .55 * np.sqrt(np.clip(1 - p * p, 0, 1))))[..., None]
        # A keel runs out to the point.
        G += up * (.016 * np.exp(-(p / .075) ** 2) * u[..., 0] * (0 if cloth_ else 1))[..., None]
        if cloth_:
            G += np.array((.8, 0, .0)) * (.0085 * u[..., 0] ** 1.5 * np.sin(p * 13 + .4))[..., None]
        q = Part(name, 'Body Top', G)
        if (q.normals() @ up).mean() < 0:
            q.flip = True
        d, X, D = edge(q)
        s_ = Sheet(X, D)
        K = np.zeros(q.size)
        if cloth_:
            silk(q, seed, dirt=.4)
            R, M = braid(D, .028, .0052)
            for s in (-1, 1):
                K = np.maximum(K, np.minimum(acanthus(s_, s * .055, .042, .100, s, .1), .005))
                K = np.maximum(K, np.minimum(acanthus(s_, s * .190, .042, .085, -s, .1), .005))
            stitched(q, np.maximum(R, K), np.maximum(M, smooth(.0002, .0012, K)), seed)
        else:
            R = np.maximum(rim(q, d, .015, .0085), rim(q, d - .019, .0055, .0032))
            for s in (-1, 1):
                K = np.maximum(K, acanthus(s_, s * .030, .030, .105, s, -.35))
                K = np.maximum(K, s_.leaf(spline([(s * .105, .050), (s * .170, .062), (s * .245, .040)], 30), lambda t: .0125 * sin(pi * min(1, .1 + .9 * t)) + .0006))
            K = np.maximum(K, s_.leaf(np.array([(0, .022), (0, .130)]), lambda t: .0150 * sin(pi * min(1, .1 + .9 * t)) + .0006))
            q.relief = blur(np.maximum(R, np.where(d > .024, K, 0)), .8)
            gild(q, ONE(q), seed, .25)
        q.low, q.double, q.twin = (7, 20), True, 'Body Top'
        out.append(q)
    # ---- a sleeve: wide, with a gold hem
    top, end = np.array((.262, 1.131, 0)), np.array((.395, .617, 0))
    way = unit(end - top)
    ox, oz = np.array((-way[1], way[0], 0)), np.array((0, 0, 1.))
    v, p = np.meshgrid(np.linspace(0, 1, 260), np.linspace(0, tau, 380), indexing='ij')
    L = .030 + .385 * v + .018 * v * np.cos(p)
    fold = .0075 * v ** 1.4 * np.sin(p * 6 + 1.3 + 1.6 * np.sin(v * 3)) + .004 * np.sin(p * 11 + v * 5) * v
    r = .088 + .034 * v ** 1.6 + fold + .006 * np.sin(v * 9 + 2 * np.sin(p)) * (1 - v)
    q = Part('sleeve', 'Arm Right', top + way * L[..., None] + ox * (r * np.cos(p))[..., None] + oz * (r * np.sin(p))[..., None], closed=True)
    n = q.normals()
    if (n * (q.P - top - way * L[..., None])).sum(-1).mean() < 0:
        q.flip = True
    silk(q, 33, dirt=.6)
    D = (1 - v) * .385
    X = p * .11 - .11 * pi
    R, M = braid(D, .032, .0052)
    s_ = Sheet(p * .115, D)
    K = np.zeros(q.size)
    for k in range(4):
        x = (k + .5) * tau / 4 * .115
        for s in (-1, 1):
            K = np.maximum(K, np.minimum(acanthus(s_, x + s * .004, .046, .095, s, .1), .0048))
    R, M = np.maximum(R, K), np.maximum(M, smooth(.0002, .0012, K))
    stitched(q, R, M, 34)
    q.low, q.double, q.twin = (9, 18), True, 'Arm Left'
    out.append(q)
    # ---- a boot
    prof = np.array([(.222, .104, .106, 0), (.205, .102, .104, 0), (.160, .088, .092, .002), (.122, .086, .104, .008), (.092, .090, .126, .020), (.062, .094, .146, .030), (.046, .096, .152, .033), (.040, .103, .160, .034), (.006, .104, .161, .034), (0, .098, .154, .033)])
    k = np.r_[0, np.cumsum(np.hypot(np.diff(prof[:, 0]), np.diff(prof[:, 1])))]
    v, p = np.meshgrid(np.linspace(0, 1, 290), np.linspace(-pi, pi, 370), indexing='ij')
    y, rx, rz, f = (np.interp(v * k[-1], k, prof[:, i]) for i in range(4))
    q = Part('boot', 'Leg Right', np.stack((.1292 + rx * np.sin(p), y, f + rz * np.cos(p)), -1), closed=True)
    if (q.normals() * (q.P - (.1292, 0, 0)) * (1, 0, 1)).sum(-1).mean() < 0:
        q.flip = True
    silk(q, 35, tone=lin('#d9cbb8'), dirt=1.4)
    crease = np.zeros(q.size)
    for y0, w in ((.150, .011), (.128, .009), (.108, .010)):
        crease -= .0030 * np.exp(-((y - y0 - .010 * np.cos(p * 2)) / w) ** 2) * (.5 + .5 * np.cos(p))
    q.relief += crease + .0022 * np.exp(-((np.abs(p) - 1.75) / .035) ** 2) * (y < .20)
    sole = smooth(.0475, .0445, y)
    cuff = smooth(.0, .004, y - (.194 - .088 * np.maximum(0, 1 - np.abs(p) / .62)))
    band = np.maximum(sole, cuff)
    de = np.minimum(np.where(cuff > .5, y - (.196 - .088 * np.maximum(0, 1 - np.abs(p) / .62)), 1), np.where(cuff > .5, .222 - y, 1))
    R = cuff * (.0030 + rim(q, de, .011, .0045)) + sole * (.0012 + .0022 * (np.abs(((y - .006) / .012) % 1 - .5) < .2))
    q.relief = q.relief + R
    kept = q.albedo * (1 - .45 * np.clip(-crease / .003, 0, 1)[..., None])
    q.albedo = kept
    gild(q, band, 36, .32)
    q.low, q.twin = (12, 20), 'Leg Left'
    out.append(q)
    # ---- two short panels before the skirt
    for s in (1,):
        v, p = np.meshgrid(np.linspace(0, 1, 330), np.linspace(0, 1, 210), indexing='ij')
        a = .030 + p * (.52 + .08 * v)
        low = .530 - .150 * p
        y = .790 - (.790 - low) * v
        r = .352 + .052 * v ** 1.3 + .007 * v * np.sin(p * 11 + .5)
        q = Part('tab', 'Body Top', np.stack((r * np.sin(a), y, r * np.cos(a)), -1))
        outward(q)
        X, D, w = flat(q)
        silk(q, 37, dirt=.3)
        R, M = braid(D, .026)
        for d in (w[:, None] / 2 - X, X + w[:, None] / 2):
            r2, m2 = braid(d, .017)
            R, M = np.maximum(R, r2), np.maximum(M, m2)
        s_ = Sheet(X, D)
        K = np.minimum(np.maximum(acanthus(s_, 0, .060, .11, 1, 0), acanthus(s_, 0, .060, .11, -1, 0)), .005)
        R, M = np.maximum(R, K), np.maximum(M, smooth(.0002, .0012, K))
        stitched(q, R, M, 38)
        q.low, q.double, q.twin = (9, 7), True, 'Body Top'
        q.motion = 1                                              # the common sway: it hardly hangs free
        q.weight = np.repeat(.10 + .22 * v[:, :1], q.size[1], 1)
        out.append(q)
    # ---- the pendant between them
    half = ([0, .16, .42, 1], [.012, .058, .112, .010])
    q, p, v, a = shell('pendant', 'Body Top', 300, 130, lambda v, p: .700 - .315 * v, half, lambda p, v: .384 + .020 * v + .010 * np.sqrt(np.clip(1 - p * p, 0, 1)))
    d, X, D = edge(q)
    g = np.abs(X) / .021 + np.abs(q.P[..., 1] - .572) / .044
    R = np.maximum(rim(q, d, .011, .0065), np.where((g > .96) & (g < 1.5), .0070, 0)) + .004 * np.clip(d / .03, 0, 1)
    q.relief = blur(R, .8)
    gild(q, ONE(q), 39, .24)
    q.low, q.motion, q.weight = (8, 4), 1, np.full(q.size, .16)
    out.append(q)
    return out


# ==== small pieces that share a picture
def leaf_card():
    H, W = 330, 130
    c = h.Card('laurel', H, W)
    y, x = np.meshgrid((np.arange(H) + .5) / H, ((np.arange(W) + .5) / W) * 2 - 1, indexing='ij')
    u = 1 - y
    w = np.sin(np.clip(.10 + .93 * u, 0, 1) * pi) ** .75 * .92 + .06 * (u < .15)
    a = np.abs(x) / np.maximum(w, 1e-3)
    c.hole = (a < 1).astype(float)
    vein = np.abs((((u * 7.5 - a * 1.15) % 1) - .5) * 2)
    rib = np.clip(1 - np.abs(x) / .075, 0, 1)
    c.height = np.cos(np.clip(a, 0, 1) * pi * .5) * 13 + rib * 9 - (1 - vein) ** 4 * 3.2 * (a < .93) - (a > .88) * 2.5
    n = noise((H, W), 50, 4, 81)
    k = np.clip((c.height - blur(c.height, 5)) / 1.6, -1, 1)
    col = mix(GOLD * (.82 + .3 * n[..., None]), GOLDLIT, np.clip(k, 0, 1) * .9)
    col = mix(col, GOLDDARK, np.clip(-k * .8 + .35 * smooth(.35, 0, u) + .25 * smooth(.6, .85, n), 0, .85))
    c.albedo, c.metal = col, np.ones((H, W))
    c.rough = np.clip(.26 + .25 * (n - .5) + .25 * np.clip(-k, 0, 1), .12, .8)
    c.ao = np.clip(1 - .55 * smooth(.30, 0, u) - .15 * (1 - vein) ** 3, .3, 1)
    return c


def dot_card(name, colour, metal=0., rough=.2, glow=None, size=24):
    c = h.Card(name, size, size)
    c.albedo[:] = colour
    c.metal[:], c.rough[:] = metal, rough
    if glow is not None:
        c.glow[:] = glow
    return c


def uv_of(m, card, u, v):
    y, x = card.at
    return np.column_stack(((x + 1.5 + np.asarray(u) * (card.w - 3)) / m.side, 1 - (y + 1.5 + (1 - np.asarray(v)) * (card.h - 3)) / m.side))


def leaf(m, card, far, root, way, face, long, wide, socket='Head Top', bow=.22, shade=1.):
    n, k = (3, 3) if far else (6, 5)
    way = unit(way)
    face = unit(np.asarray(face, float) - way * (np.asarray(face, float) @ way))
    side = np.cross(way, face)
    u, v = np.meshgrid(np.linspace(0, 1, n), np.linspace(-1, 1, k), indexing='ij')
    P = np.asarray(root) + way * (u * long)[..., None] + side * (v * wide)[..., None] + face * (bow * long * np.sin(u * pi * .9) * .5 - .30 * wide * v * v + .02 * long * u)[..., None]
    N = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0)))
    if (N @ face).mean() < 0:
        N = -N
    T = unit(np.gradient(P, axis=1))
    sign = np.sign((np.cross(N, T) * way).sum(-1).mean())
    i = np.arange(n * k).reshape(n, k)
    a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    tri = np.concatenate((np.stack((a, b, c), 1), np.stack((a, c, d), 1)))
    P, N, T = P.reshape(-1, 3), N.reshape(-1, 3), T.reshape(-1, 3)
    h.Mesh.wind(P, N, tri)
    m.add(socket, 2 if far else 0, False, P, N, T, sign, uv_of(m, card, v.ravel() * .5 + .5, u.ravel()), tri, (.502 * shade, 0, 0, 1))


def tube(m, card, far, P, r, socket, seg=8, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), heat=0., kind=0, closed=False):
    P = np.asarray(P, float)
    if far:
        P, seg = P[::2] if not closed else P[::2], 5
    n = len(P)
    V, N, uv = [], [], []
    for i in range(n):
        t = unit(P[(i + 1) % n if closed else min(i + 1, n - 1)] - P[(i - 1) % n if closed else max(i - 1, 0)])
        s = unit(np.cross((0, 0, 1) if abs(t[2]) < .8 else (0, 1, 0), t))
        c = np.cross(t, s)
        k = r(i / (n - 1)) if callable(r) else r
        for j in range(seg):
            a = tau * j / seg
            o = s * cos(a) + c * sin(a)
            V.append(P[i] + o * k)
            N.append(o)
            uv.append((.5, .5))
    i = np.arange(n * seg).reshape(n, seg)
    nx = np.roll(i, -1, 1)
    A, B = (i, nx) if closed else (i[:-1], nx[:-1])
    C, D = (np.roll(nx, -1, 0), np.roll(i, -1, 0)) if closed else (nx[1:], i[1:])
    tri = np.concatenate((np.stack((A.ravel(), B.ravel(), C.ravel()), 1), np.stack((A.ravel(), C.ravel(), D.ravel()), 1)))
    V, N, uv = map(np.array, (V, N, uv))
    h.Mesh.wind(V, N, tri)
    m.add(socket, 2 if far else 0, False, V, N, unit(np.cross(N, (.3, .5, .8))), 1, uv_of(m, card, uv[:, 0], uv[:, 1]), tri, (.502, heat, kind / 255, 1), motion, pivot, axis)


def faceted(m, card, far, V, F, socket, kind=4, heat=0., motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., mid=None):
    """Flat faces, every one with corners of its own."""
    V = np.asarray(V, float)
    mid = V.mean(0) if mid is None else np.asarray(mid, float)
    P, N, tri = [], [], []
    for f in F:
        q = V[list(f)]
        n = unit(np.cross(q[1] - q[0], q[2] - q[0]))
        if n @ (q.mean(0) - mid) < 0:
            q, n = q[::-1], -n
        o = len(P)
        P += list(q)
        N += [n] * len(q)
        tri += [(o, o + k, o + k + 1) for k in range(1, len(q) - 1)]
    P, N, tri = np.array(P), np.array(N), np.array(tri)
    h.Mesh.wind(P, N, tri)
    m.add(socket, 2 if far else 0, False, P, N, unit(np.cross(N, (.31, .77, .41))), 1, uv_of(m, card, np.full(len(P), .5), np.full(len(P), .5)), tri, (.502, heat, kind / 255, 1), motion, pivot, axis, weight)


def stone(m, card, far, at_, n, up, w, tall, deep, sides=8, socket='Body Top', **k):
    """A brilliant: a table, a crown of kites, a girdle."""
    n = unit(n)
    r = unit(np.cross(up, n))
    u = np.cross(n, r)
    ring = lambda q, z, t: [np.asarray(at_) + r * w * q * sin(tau * (i + t) / sides) + u * tall * q * cos(tau * (i + t) / sides) + n * z for i in range(sides)]
    V = ring(1, 0, 0) + ring(.80, deep * .55, .5) + ring(.46, deep, 0)
    g, c, t = range(sides), range(sides, 2 * sides), range(2 * sides, 3 * sides)
    F = [tuple(t)]
    for i in range(sides):
        j = (i + 1) % sides
        F += [(g[i], g[j], c[i]), (g[j], c[j], c[i]), (c[i], c[j], t[j]), (c[i], t[j], t[i])]
    faceted(m, card, far, V, F, socket, mid=np.asarray(at_) - n * deep, **k)


HALO = np.array((0, 1.945, -.030))


def loose(m, cards, far):
    lf, gold, gem, light, halo = cards
    for s in (-1, 1):
        # The wreath lies on the dome: from behind the cheek up beside the crown, its leaves like tiles, their points a little free.
        def dome(y, turn, off):
            r = np.sqrt(max(.2605 ** 2 - max(0., y - 1.475) ** 2, 1e-4)) + off
            return np.array((s * r * cos(turn), y, r * sin(turn)))
        Ys = np.linspace(1.385, 1.668, 25)
        B = np.array([dome(y, -.20 + .16 * (y - 1.385) / .283, .010) for y in Ys])
        tube(m, gold, far, B, lambda t: .0085 - .0035 * t, 'Head Top', 6)
        for i in range(4):
            k = int(1 + 5.4 * i)
            t = unit(B[min(k + 1, 24)] - B[max(k - 1, 0)])
            n = unit(np.array((B[k][0], max(0., B[k][1] - 1.475), B[k][2])))
            side = np.cross(n, t) * s                                # along the dome, towards the back
            size = (.118, .142, .146, .128)[i]
            # One stands a little out and shows its face to the front, one to the back; one lies flat between them.
            leaf(m, lf, far, B[k] + n * .004 + (0, 0, .010), t * .86 + n * .50, (n[0] * .45, .12, 1), size, size * .27, bow=.16)
            leaf(m, lf, far, B[k] + n * .004 - (0, 0, .010), t * .80 + n * .46 + side * .12, (n[0] * .45, .12, -1), size * .96, size * .26, bow=.16, shade=.94)
            leaf(m, lf, far, B[min(k + 3, 24)] + n * .010, t * 1.0 + n * .16, n + (0, 0, .35), size * .92, size * .25, bow=.14, shade=.98)
        t = unit(B[-1] - B[-3])
        n = unit(B[-1] - (0, 1.475, 0))
        leaf(m, lf, far, B[-1], t + n * .20, n + (0, 0, .8), .128, .034, bow=.14)
        # A brooch where the coat is held, with a stone.
        c = np.array((s * .222, 1.128, .346))
        n = unit((s * .50, .10, 1.))
        frame_(m, gold, gem, far, c, n, .040, .060)
    # Stones: in the sun, in the yoke, in the pendant.
    stone(m, gem, far, (0, 1.050, .3835), (0, .02, 1), (0, 1, 0), .044, .044, .030, 10)
    stone(m, gem, far, (0, 1.025, -.4155), (0, .02, -1), (0, 1, 0), .036, .066, .026, 8)
    stone(m, gem, far, (0, .824, -.4375), (0, 0, -1), (0, 1, 0), .0135, .0135, .012, 8)
    stone(m, gem, far, (0, .572, .4085), (0, -.05, 1), (0, 1, 0), .0175, .038, .018, 6, motion=1, weight=.16)
    # The halo: a thin ring of light and its rays; the haze round it is made of soft discs that face the eye.
    n = unit((0, 1, .62))
    r_, f_ = np.array((1., 0, 0)), np.cross((1., 0, 0), n)
    ringat = lambda a, q: HALO + r_ * q * sin(a) + f_ * q * cos(a)
    kw = dict(motion=FLOAT, pivot=HALO, axis=n)
    tube(m, light, far, [ringat(tau * i / 48, .186) for i in range(48)], .0088, 'Head Top', 8, heat=1., closed=True, **kw)
    for i in range(12):
        a = tau * i / 12
        long = .205 if i % 3 == 0 else .130
        o = unit(ringat(a, 1) - HALO)
        s = np.cross(n, o)
        q0, q1, q2 = HALO + o * .205, HALO + o * (.205 + long * .26), HALO + o * (.205 + long)
        V = [q0, q1 + s * .0145, q1 + n * .0115, q1 - s * .0145, q1 - n * .0115, q2]
        faceted(m, light, far, V, [(0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1), (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4)], 'Head Top', kind=0, heat=.92, **kw)
    # texcoord0 of a see-through piece: metal, smooth, kind 44, how strong; movement 14: a disc that faces the eye.
    P, uv, piv, T, tri = [], [], [], [], []
    discs = [(ringat(tau * (i + .5) / 20, .186), .075, .30) for i in range(20)] + [(HALO + unit(ringat(tau * i / 12, 1) - HALO) * (.205 + (.205 if i % 3 == 0 else .130) * .45), .070, .20) for i in range(12)] + [(HALO, .52, .13)]
    for c, q, k in discs[::(2 if far else 1)] + (discs[-1:] if far and len(discs) % 2 == 0 else []):
        o = len(P)
        for x, y in ((-1, -1), (-1, 1), (1, 1), (1, -1)):
            P.append(c)
            uv.append((x, y))
            T.append((0, q, 44, k * (1.7 if far and q < .2 else 1)))
        tri += [(o, o + 1, o + 2), (o, o + 2, o + 3)]
    P = np.array(P)
    m.add('Head Top', 2 if far else 0, True, P, np.tile(n, (len(P), 1)), np.array(T), 1, np.array(uv, float), tri, (1, 1, 0, 1), 14, HALO, n)


def frame_(m, gold, gem, far, c, n, w, tall):
    """A pointed setting with a stone."""
    r = unit(np.cross((0, 1, 0), n))
    u = np.cross(n, r)
    P = lambda q, z: [c + r * w * q * x + u * tall * q * y + n * z for x, y in ((0, 1), (.62, .42), (1, 0), (.62, -.42), (0, -1), (-.62, -.42), (-1, 0), (-.62, .42))]
    V = P(1.0, -.012) + P(1.0, .006) + P(.86, .016) + P(.64, .008)
    F = [(a * 8 + i, a * 8 + (i + 1) % 8, a * 8 + 8 + (i + 1) % 8, a * 8 + 8 + i) for a in range(3) for i in range(8)]
    faceted(m, gold, far, V, F, 'Body Top', kind=0, mid=c - n * .02)
    stone(m, gem, far, c + n * .008, n, u, w * .62, tall * .64, .020, 8)


def cards():
    return (leaf_card(), dot_card('gold', lin('#e3aa3e'), 1., .30), dot_card('gem', lin('#cfeaff'), 0, .05), dot_card('light', lin('#ffe2a0'), 0, .4, lin('#ffc65c')), dot_card('halo', lin('#ffb03a')))


PARTS.append(armour)
LOOSE.append((cards, loose))
