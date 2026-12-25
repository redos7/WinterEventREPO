"""The demon, sculpted (host_sculpt.py) against the approved drawing. Armour: host_demon_plate.py, cloth: host_demon_cloth.py.

python host_demon.py rig.json scratch out-dir tex-dir [only=wings,horns,tail,fire,plate,cloth]
Movement: Authoring/HostSuitShader/Assets/Demon.cginc, Mod/HostDemon.cs.
"""
import copy, json, sys
from pathlib import Path
import numpy as np
from math import pi, tau, sin, cos, sqrt, radians
import host_sculpt as h
from host_sculpt import Part, Card, Sheet, Mesh, lin, mix, noise, blur, smooth, bez, spline, unit, bevel, nd, cKDTree

WEB, TAIL, FIRE, CLOTH = 15, 16, 17, 30
EMBERS, STONE, LAVA = 2, 4, 6
COAL, ASH, SOOT = lin('#1a0f11'), lin('#61443f'), lin('#060303')
PLUM, MAROON = lin('#2a1f2c'), lin('#561a1a')


# ==== light and dark
def ember(k):
    """From nothing over dark red and orange to nearly white; linear."""
    x = [0, .10, .30, .52, .74, .90, 1.]
    c = np.array([lin(q) for q in ('#000000', '#360500', '#a51d04', '#f2500c', '#ff8a1e', '#ffc24a', '#ffeeb0')])
    k = np.clip(k, 0, 1)
    return np.stack([np.interp(k, x, c[:, i]) for i in range(3)], -1)


def pnoise(shape, cell, octaves=4, seed=0, wrap=False):
    """noise() that closes round the picture when it is a tube."""
    if not wrap:
        return noise(shape, cell, octaves, seed)
    H, W = shape
    K = max(8, W // 5)
    a = noise((H, W + K), cell, octaves, seed)
    out = a[:, :W].copy()
    w = np.linspace(0, 1, K)[None]
    w = w * w * (3 - 2 * w)
    out[:, :K] = a[:, :K] * w + a[:, W:W + K] * (1 - w)
    return out


def chipped(shape, metres, size, depth, seed, wrap=False):
    """Knapped planes, as on flint: height, and how much each plane looks up."""
    r = np.random.default_rng(seed)
    H, W = shape
    hh, ww = H * metres[0], W * metres[1]
    n = int(hh * ww / size ** 2 * 1.5) + 6
    P = np.stack((r.random(n) * (hh + 2 * size) - size, r.random(n) * (ww if wrap else ww + 2 * size) - (0 if wrap else size)), 1)
    G, a = r.normal(0, depth / size * 1.5, (n, 2)), r.random(n) * depth * .5
    if wrap:
        P, G, a = np.concatenate((P, P + (0, ww), P - (0, ww))), np.tile(G, (3, 1)), np.tile(a, 3)
    y, x = np.meshgrid((np.arange(H) + .5) * metres[0], (np.arange(W) + .5) * metres[1], indexing='ij')
    q = np.stack((y.ravel(), x.ravel()), 1)
    # The edges between the planes wander a little.
    wob = (noise((H, W), max(6, size / metres[0] * .5), 3, seed + 3) - .5).ravel()
    q = q + np.stack((wob, -wob), 1) * size * .22
    e, i = cKDTree(P).query(q, k=4)
    d = q[:, None] - P[i]
    v = a[i] + (G[i] * d).sum(-1) + (e / size) ** 2 * depth * .9
    b = v.argmin(1)
    j = i[np.arange(len(q)), b]
    return blur(v.min(1).reshape(H, W), 1.1), np.clip(G[j, 0] / (depth / size * 2.2), -1, 1).reshape(H, W)


def stoned(q, seed, tone=COAL, light=ASH, up=None, facet=None, rough=.46, metal=.06, wear=1.):
    """Black plate: smoke in it, worn pale along its edges, soot in the hollows. Call it when the relief stands."""
    H, W = q.size
    wrap = getattr(q, 'closed', False)
    m = min(q.metres()) if isinstance(q, Part) else q.metre
    R = q.relief if isinstance(q, Part) else q.height * m
    k = R / m
    fine, big = np.clip((k - blur(k, 3)) / 1.1, -1, 1), np.clip((k - blur(k, 11)) / 3.2, -1, 1)
    n, f, s = pnoise((H, W), .11 / m, 4, seed, wrap), pnoise((H, W), .012 / m, 3, seed + 1, wrap), pnoise((H, W), (.05 / m, .005 / m), 3, seed + 2, wrap)
    c = tone * (.62 + .76 * n[..., None])
    c = mix(c, tone * np.array((1.12, .90, 1.02)) * 1.25, .5 * smooth(.45, .75, pnoise((H, W), .2 / m, 2, seed + 4, wrap)))
    if facet is not None:
        c = c * (1 + .55 * facet)[..., None]
    if up is not None:
        c = c * (.70 + .62 * up)[..., None]
    c = mix(c, light, np.clip(wear * (.30 * np.maximum(fine, 0) * (.15 + 1.1 * f) + .34 * np.maximum(big, 0) * n), 0, .80))
    c = mix(c, light * .7, .10 * wear * smooth(.66, .80, s))
    c = mix(c, SOOT, np.clip(.85 * np.maximum(-fine, 0) + .60 * np.maximum(-big, 0), 0, .93))
    q.albedo = c
    q.metal = np.full((H, W), metal) * (1 - .6 * np.maximum(-big, 0))
    q.rough = np.clip(rough + .26 * (n - .5) + .20 * (f - .5) - .10 * np.maximum(fine, 0) + .25 * np.maximum(-big, 0), .2, .95)
    q.give = np.full((H, W), .16)
    return fine, big


def crack(r, at, way, long, wide, depth=2, step=.007, bend=.55):
    """Lines a crack runs along: [(points, width at its root)], with branches."""
    P, a = [np.array(at, float)], way
    n = max(4, int(long / step))
    out = []
    for i in range(n):
        a += r.normal(0, bend) * (1 if r.random() < .55 else .25)
        a += (way - a) * .25
        P.append(P[-1] + step * (.7 + .6 * r.random()) * np.array((cos(a), sin(a))))
        if depth > 1 and i > 1 and r.random() < .16:
            out += crack(r, P[-1], a + (1 if r.random() < .5 else -1) * (.6 + .6 * r.random()), long * (1 - i / n) * (.35 + .4 * r.random()) + .012, wide * .62, depth - 1, step, bend)
    return [(np.array(P), wide)] + out


def near_line(X, Y, P, w, reach):
    """Sheet.line, only where the line is: rows and columns of its window, distance / half width, how far along, half width."""
    P = np.asarray(P, float)
    hit = (X > P[:, 0].min() - reach) & (X < P[:, 0].max() + reach) & (Y > P[:, 1].min() - reach) & (Y < P[:, 1].max() + reach)
    r, c = np.flatnonzero(hit.any(1)), np.flatnonzero(hit.any(0))
    if not len(r) or not len(c):
        return None
    win = np.s_[r[0]:r[-1] + 1, c[0]:c[-1] + 1]
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    t = np.linspace(0, 1, max(40, len(P) * 5))
    Q = np.stack([np.interp(t * d[-1], d, P[:, i]) for i in (0, 1)], 1)
    hw = np.array([w(k) for k in t])
    e, i = cKDTree(Q).query(np.stack((X[win].ravel(), Y[win].ravel()), 1), distance_upper_bound=reach)
    off = i == len(Q)
    i = np.minimum(i, len(Q) - 1)
    e = np.where(off, reach, e)
    z = X[win].shape
    return win, (e / np.maximum(hw[i], 1e-5)).reshape(z), t[i].reshape(z), hw[i].reshape(z)


def lava(q, X, Y, lines, hot=1., deep=.0040, halo=.011):
    """Cuts the cracks and lights them: white-hot only where they are widest."""
    heat, near, cut = np.zeros(X.shape), np.zeros(X.shape), np.zeros(X.shape)
    lip = np.zeros(X.shape)
    for P, w0 in lines:
        w = lambda t: w0 * max(.16, (1 - t) ** .7 * (1 + .35 * sin(t * 40 + w0 * 9000)))
        got = near_line(X, Y, P, w, halo * 4.2 + w0 * 2)
        if got is None:
            continue
        o, e, t, ww = got
        d = np.maximum(e * ww - ww, 0)
        k = ww / .0045
        heat[o] = np.maximum(heat[o], smooth(1.10, .10, e) * np.clip(.50 + .42 * k - .32 * t, 0, 1))
        near[o] = np.maximum(near[o], np.exp(-d / (halo * np.clip(k, .4, 1.3))) * np.clip(.18 + .34 * k - .25 * t, 0, .52))
        cut[o] = np.maximum(cut[o], smooth(1.5, .4, e) * np.clip(k, .3, 1.2))
        lip[o] = np.maximum(lip[o], np.exp(-((e - 1.9) / .5) ** 2) * np.clip(k, 0, 1))
    g = ember(np.maximum(heat, near) * hot)
    q.glow = np.maximum(q.glow, g)
    c = np.clip(cut, 0, 1)
    q.albedo = mix(q.albedo, SOOT, .9 * c)
    q.albedo = mix(q.albedo, lin('#6a3322'), np.clip(near * 1.2, 0, .55) * (1 - c))
    if isinstance(q, Part):
        q.relief = q.relief - deep * cut + .0010 * lip
        q.metal = q.metal * (1 - c)
    return heat


def kept(make):
    """A finished piece is kept between runs until something in its own source, or in the tools', changes."""
    import functools, hashlib, inspect, os, pickle

    @functools.wraps(make)
    def again(*a):
        where = os.environ.get('DEMON_KEEP')
        if not where:
            return make(*a)
        tools = ''.join(inspect.getsource(f) for f in (ember, pnoise, chipped, stoned, crack, near_line, lava))
        own = inspect.getsource(make) + ''.join(inspect.getsource(sys.modules[make.__module__].__dict__[n]) for n in USES.get(make.__name__, ()))
        k = Path(where) / f'{make.__name__}-{hashlib.md5((tools + own + repr(USED.get(make.__name__, lambda: 0)())).encode()).hexdigest()[:10]}.pkl'
        if k.exists():
            return pickle.loads(k.read_bytes())
        for f in k.parent.glob(make.__name__ + '-*.pkl'):
            f.unlink()
        k.parent.mkdir(parents=True, exist_ok=True)
        q = make(*a)
        k.write_bytes(pickle.dumps(q, 4))
        print('made', make.__name__)
        return q
    return again


USES, USED = {}, {}                     # helpers a maker leans on, and tables


# ==== low pieces that share a picture
def skin(m, card, far, G, uv, out, socket='Body Top', side=1, shade=1., heat=1., kind=EMBERS, ao=1., wrap=False, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., extra=0., fold=0.):
    """A grid (n, k, 3) with its place in the card (n, k, 2: 0..1, v upwards). out: (n, k, 3) or a point it looks away from."""
    n, k = G.shape[:2]
    if wrap:
        E = np.concatenate((G[:, -3:-1], G, G[:, 1:3]), 1)
        N, T = unit(np.cross(np.gradient(E, axis=1), np.gradient(E, axis=0)))[:, 2:-2], unit(np.gradient(E, axis=1))[:, 2:-2]
    else:
        N, T = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))), unit(np.gradient(G, axis=1))
    o = np.asarray(out, float)
    o = G - o if o.ndim == 1 else o
    if (N * o).sum(-1).mean() < 0:
        N = -N
    up, across = np.gradient(G, axis=0) * np.sign(np.gradient(uv[..., 1], axis=0).mean()), np.sign(np.gradient(uv[..., 0], axis=1))
    across[across == 0] = 1
    T = T * across[..., None]
    mir = np.array((side, 1, 1))
    f = lambda v: np.broadcast_to(np.asarray(v, float), (n, k)).reshape(-1)
    P, N, T, up = (G * mir).reshape(-1, 3), (N * mir).reshape(-1, 3).copy(), (T * mir).reshape(-1, 3).copy(), (up * mir).reshape(-1, 3)
    sign = np.sign((np.cross(N, T) * up).sum(-1))
    sign[sign == 0] = 1
    i = np.arange(n * k).reshape(n, k)
    a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    tri = np.concatenate((np.stack((a, b, c), 1), np.stack((a, c, d), 1)))
    tri = tri[np.linalg.norm(np.cross(P[tri[:, 1]] - P[tri[:, 0]], P[tri[:, 2]] - P[tri[:, 0]]), axis=1) > 1e-10]
    Mesh.wind(P, N, tri)
    y, x = card.at
    U = np.column_stack(((x + 1.5 + np.clip(uv[..., 0], 0, 1).ravel() * (card.w - 3)) / m.side, 1 - (y + 1.5 + (1 - np.clip(uv[..., 1], 0, 1).ravel()) * (card.h - 3)) / m.side))
    col = np.column_stack((f(shade) * .502, f(heat), np.full(n * k, kind / 255), f(ao)))
    pivot, axis = np.asarray(pivot, float) * (mir if np.ndim(pivot) == 1 else 1), np.asarray(axis, float) * (mir if np.ndim(axis) == 1 else 1)
    # Handedness is told corner by corner: the mirrored half of a card has the other one.
    s0 = np.unique(sign)
    m.add(socket, 2 if far else 0, False, P, N, T, 1, U, tri, col, motion, pivot, axis, f(weight), f(extra), f(fold))
    m.bits[-1]['T'][:, 3] = sign if len(s0) > 1 else s0[0]


def tubed(m, card, far, P, r, v0=0., v1=1., seg=9, flat=1., broad=None, socket='Body Top', **k):
    """A round thing along P with the card's halves mirrored round it. r: radius at each point."""
    P, r = np.asarray(P, float), np.asarray(r, float)
    w = {a: np.asarray(b, float) for a, b in k.items() if np.ndim(b) == 1 and len(np.atleast_1d(b)) == len(P) and a not in ('pivot', 'axis', 'out')}
    if far:
        i = np.unique(np.linspace(0, len(P) - 1, max(3, int(len(P) * .4))).round().astype(int))
        seg = max(5, seg // 2 + 1)
        t0 = np.linspace(0, 1, len(P))[i]
        P, r, w = P[i], r[i], {a: b[i] for a, b in w.items()}
    else:
        t0 = np.linspace(0, 1, len(P))
    k.update({a: b[:, None] for a, b in w.items()})
    d = unit(np.gradient(P, axis=0))
    b = np.asarray((0, 0, 1.) if broad is None else broad, float)
    s = unit(b - d * (d * b).sum(-1, keepdims=True))
    e = np.cross(d, s)
    a = np.linspace(-pi, pi, seg)
    G = P[:, None] + r[:, None, None] * (np.cos(a)[None, :, None] * s[:, None] * flat + np.sin(a)[None, :, None] * e[:, None])
    uv = np.stack((np.broadcast_to(1 - np.abs(np.linspace(-1, 1, seg)), (len(P), seg)), np.broadcast_to((v0 + (v1 - v0) * t0)[:, None], (len(P), seg))), -1)
    skin(m, card, far, G, uv, G - P[:, None], socket, wrap=True, **k)


# ==== the wings: all of it on the right, mirrored for the left. Six ribs fan out from the wrist: three long fingers, a short
# one, the inner corner, and the arm itself, from the wrist back to the shoulder blade.
def lies(x):
    """How far behind the middle the wing's sheet runs."""
    return -.335 - .120 * smooth(.08, .55, x) + .125 * smooth(.62, 1.20, x)


WRIST = (.615, 1.600)
RIBS2 = [[WRIST, (.730, 1.535), (.885, 1.400), (1.020, 1.170), (1.130, .840)],
         [WRIST, (.745, 1.390), (.880, 1.120), (.960, .840), (1.000, .500)],
         [WRIST, (.665, 1.390), (.705, 1.130), (.712, .880), (.695, .600)],
         [WRIST, (.595, 1.400), (.570, 1.220), (.535, 1.030), (.485, .830)],
         [WRIST, (.560, 1.400), (.440, 1.230), (.330, 1.100), (.235, .920)],
         [WRIST, (.572, 1.440), (.455, 1.268), (.300, 1.205), (.135, 1.165)]]
RIBS = [np.column_stack((p := spline(q, 161), lies(p[:, 0]))) for q in RIBS2]
S3, E3, W3 = RIBS[5][-1], RIBS[5][88], RIBS[5][0]         # shoulder, elbow, wrist
KNEE = .50                                                 # the fingers' second joint
SPAN = np.r_[0, np.cumsum([.30, .29, .23, .26, .15])]
SPAN = SPAN / SPAN[-1]
USES['web'] = ('past_elbow', 'lies')
USED['web'] = lambda: (RIBS2, SPAN.tolist())


def past_elbow(r, u):
    """1 what goes with the forearm, 0 what stays with the upper arm; r across the ribs."""
    arm = smooth(.70, .40, u)
    return np.where(r <= 3, 1., np.where(r <= 4, 1 - (r - 3) * (1 - np.maximum(arm, .55)), np.maximum(arm, .55) * (5 - r) + arm * (r - 4)))


@kept
def web():
    H, W = 800, 880
    u, v = np.meshgrid(np.linspace(.015, 1, H), np.linspace(0, 1, W), indexing='ij')
    r = np.interp(v, SPAN, np.arange(6))
    i = np.minimum(r.astype(int), 4)
    f = r - i
    r0 = np.random.default_rng(5)
    # Between two fingers the edge hangs in a bow.
    bow = np.array([.17, .19, .20, .20, .10])[i] * (4 * f * (1 - f)) ** .75
    uu = u * (1 - bow)
    R = np.stack(RIBS)
    at = lambda k: np.stack([nd.map_coordinates(R[..., c], [k.ravel(), (uu * 160).ravel()], order=1).reshape(H, W) for c in range(3)], -1)
    P = mix(at(i.astype(float)), at(i + 1.), f)
    sag = np.sin(f * pi) * np.sin(np.clip(uu, 0, 1) ** .8 * pi * .75)
    P[..., 2] -= .040 * sag * np.array([1, 1, .8, .7, .3])[i]
    q = Part('web', 'Body Top', P)
    q.flip = q.normals()[..., 2].mean() < 0
    m = q.metres()
    long = np.array([np.linalg.norm(np.diff(k, axis=0), axis=1).sum() for k in RIBS])
    reach = mix(long[i], long[i + 1], f)
    edge = (1 - u) * reach                                  # metres to the untorn edge
    X, Y = P[..., 0], P[..., 1]
    # ---- torn: rags along the edge, a few deep rents, holes burnt through
    rag = noise((4, W), (3, 46), 4, 11)[1]
    rag2 = noise((4, W), (3, 13), 3, 12)[1]
    tooth = np.abs((v[0] * 21 + rag * 4) % 1 * 2 - 1)
    calm = np.min([np.abs(v[0] - k) for k in SPAN], 0)
    T = (.003 + (.046 * rag ** 1.6 + .032 * tooth * rag + .012 * rag2) * smooth(.004, .035, calm))
    have = edge > T[None]
    wob = noise((H, W), 34, 3, 13) - .5
    wob2 = noise((H, W), 9, 3, 14) - .5
    for v0, deep, wide in ((.095, .13, .018), (.290, .15, .020), (.485, .09, .022), (.610, .13, .016), (.745, .08, .020)):
        a = np.abs((v - v0 - .030 * wob - .02 * (edge - .05)) * 1.9)     # metres across, about
        have &= ~((edge < deep) & (a < wide * (1 - edge / deep) ** .8 + .004 * wob2))
    holes = [(.905, 1.215, .024, .056, -.6), (.850, 1.120, .032, .046, -.4), (.985, 1.020, .021, .046, -.4), (.900, .935, .014, .050, -.15), (.975, .810, .058, .074, -.15),
             (.795, 1.060, .015, .044, -.1), (.795, .840, .027, .044, 0.), (.628, .985, .017, .040, .1), (.450, 1.040, .018, .030, .4)]
    ang = lambda x, y, t: (x * cos(t) - y * sin(t), x * sin(t) + y * cos(t))
    for k, (x0, y0, a, b, t) in enumerate(holes):
        dx, dy = ang(X - x0, Y - y0, t)
        w1 = noise((H, W), 60, 3, 100 + k) - .5
        g = np.hypot(dx / a, dy / b) + .95 * w1 + .55 * wob2 
        have &= ~(g < 1)
    have = nd.binary_opening(have, iterations=2)
    lab, n = nd.label(have)                                 # no loose scraps
    have = lab == np.bincount(lab.ravel())[1:].argmax() + 1
    q.hole = have.astype(float)
    D = nd.distance_transform_edt(have, sampling=(m[0], m[1] * 1.15))
    # ---- leather: folds that run together at the wrist, veins from the fingers, grain
    fold = np.zeros((H, W))
    for a, many, s in ((1., 3.2, 0.), (.55, 7.3, 1.7), (.25, 15, .6)):
        fold += a * np.sin(tau * (f * many * .5 + s + .55 * (noise((H, W), (300, 90), 2, int(20 + many)) - .5) * many * .4) + i * 1.3)
    fold *= np.sin(np.clip(f, 0, 1) * pi) ** .5 * smooth(0, .35, u) * smooth(1.02, .7, u) ** .4
    grain, leath = noise((H, W), 5, 3, 31), noise((H, W), (26, 14), 3, 32)
    vein = np.zeros((H, W))
    for k in range(4):
        P0 = RIBS[k]
        for t in (.22, .36, .50, .63, .76, .88):
            p = P0[int(t * 160)]
            d = P0[min(int(t * 160) + 3, 160)] - P0[int(t * 160) - 3]
            a0 = np.arctan2(d[1], d[0])
            for s_ in ((1, -1) if 0 < k < 3 else ((-1,) if k == 0 else (1, -1))):
                for L, w in crack(r0, p[:2], a0 + s_ * (.55 + .3 * r0.random()), .10 + .12 * r0.random(), .0032, 3, .012, .30):
                    got = near_line(X, Y, L, lambda tt, w=w: w * (1 - .75 * tt) + .0004, .006)
                    if got:
                        vein[got[0]] = np.maximum(vein[got[0]], np.sqrt(np.clip(1 - got[1] ** 2, 0, 1)) * w / .0032)
    curlup = np.exp(-D / .006)
    q.relief = .0050 * fold + .0016 * vein + .0008 * (grain - .5) + .0016 * (leath - .5) + .0030 * curlup
    # ---- paint: plum by the fingers' roots, maroon lower, fire at the rim that licks upwards
    n, st = noise((H, W), 120, 4, 41), noise((H, W), (150, 15), 3, 42)
    st2 = noise((H, W), (70, 7), 3, 43)
    low = smooth(.30, .98, u + .30 * (st - .5) + .10 * (n - .5))
    c = mix(PLUM * 1.15, MAROON * 1.25, smooth(.02, .62, low))
    c = mix(c, lin('#8e2f14'), smooth(.55, 1., low) * .8)
    c = c * (.74 + .52 * n + .22 * np.clip(fold, -1, 1))[..., None]
    c = mix(c, lin('#7a5b66') * .75, .40 * np.clip(fold - .25, 0, 1) * (1 - low))
    c = mix(c, SOOT, .55 * np.clip(-fold - .15, 0, 1))
    c = mix(c, lin('#3d1a20'), .5 * vein * (1 - low) + .0)
    bone = np.min([np.abs(v - k) for k in SPAN[1:5]], 0) * 1.45 * np.clip(u * 1.1, .1, 1)
    c = c * (1 - .55 * np.exp(-bone / .016))[..., None]
    char = np.exp(-D / .0045)
    c = mix(c, SOOT, .7 * np.exp(-D / .010) * (1 - low))
    q.albedo = np.clip(c, 0, 1)
    fire = smooth(.34, 1.30, low * .75 + .42 * smooth(.45, 1.0, u) + .42 * (st - .5) + .30 * (st2 - .5))
    calm_ = 1 - .80 * smooth(3.3, 4.5, r)
    fire = fire * calm_
    rim = np.exp(-np.maximum(D - .0010, 0) / .0042) * smooth(.12, .62, u + .2 * (n - .5))
    near = np.exp(-D / .020) * smooth(.28, .80, u + .25 * (st - .5))
    k = np.maximum.reduce([.52 * fire ** 1.15 * (.55 + .8 * st2), .98 * rim * (.62 + .5 * n), .60 * near * (.6 + .7 * st2) * (.35 + .65 * calm_)])
    k = np.maximum(k, .50 * vein * smooth(.40, .85, low) * smooth(.3, .7, st))
    q.glow = ember(k)
    q.metal[:] = 0
    q.rough = np.clip(.50 + .22 * (leath - .5) - .10 * np.clip(fold, 0, 1) + .2 * char, .3, .95)
    q.give = np.clip(.50 - .2 * vein, 0, 1)
    q.low, q.double, q.twin = (16, 35), True, 'Body Top'
    q.motion, q.pivot, q.kind, q.heat = WEB, (.5, 0, 0), LAVA, 1.
    q.weight, q.extra, q.fold = uu, r, past_elbow(r, uu)
    q.metre = min(m)
    return q


@kept
def bone_card():
    """Half round of a finger; its picture's top is the claw at the end."""
    H, W = 760, 74
    c = Card('bone', H, W)
    y, x = np.meshgrid((np.arange(H) + .5) / H, (np.arange(W) + .5) / W, indexing='ij')
    t = 1 - y
    n, g = noise((H, W), (120, 40), 4, 51), noise((H, W), (90, 7), 3, 52)
    k, a = chipped((H, W), (.0011, .0011), .060, .0034, 53)
    joint = sum(np.exp(-((t - p) / .012) ** 2) for p in (.06, .50, .76))
    c.height = (k / .0011) * .75 + (g - .5) * 3.0 + joint * 3 - 2.2 * np.exp(-((t - .52) / .004) ** 2)
    c.metre = .0011
    stoned(c, 54, tone=lin('#261a28'), light=lin('#70566c'), facet=a * .5, rough=.42, metal=.08, wear=1.1)
    # Embers in the grooves towards its end, a hot tip.
    q = smooth(.42, .98, t + .16 * (n - .5)) * smooth(.62, .34, g + .15 * (x - .5)) + .55 * smooth(.88, 1., t)
    c.glow = ember(np.clip(q * .72, 0, .88))
    c.albedo = mix(c.albedo, lin('#a5521d'), .6 * smooth(.80, 1, t)[..., None])
    c.ao = np.clip(1 - .35 * smooth(.45, 0, x), .3, 1)
    return c


@kept
def claw_card():
    H, W = 230, 70
    c = Card('claw', H, W)
    y, x = np.meshgrid((np.arange(H) + .5) / H, (np.arange(W) + .5) / W, indexing='ij')
    t = 1 - y
    g = noise((H, W), (60, 7), 3, 61)
    c.height = (g - .5) * 3.4 + 2.2 * np.exp(-((x - 1) / .16) ** 2)
    c.metre = .0009
    stoned(c, 62, tone=lin('#271c26'), light=lin('#7e6474'), rough=.34, metal=.15, wear=1.3)
    w = smooth(.44, .80, t + .30 * (g - .5))
    gold = mix(lin('#b06a22'), lin('#ffcf78'), np.clip(.35 + 1.1 * (g - .4) + .5 * smooth(.7, 1, x), 0, 1))
    c.albedo = mix(c.albedo, gold, w)
    c.metal = c.metal * (1 - w) + .9 * w
    c.rough = c.rough * (1 - w) + .30 * w
    c.glow = ember(np.clip(.34 * smooth(.40, .62, t) * smooth(.95, .62, t) * smooth(.58, .40, g), 0, 1))
    return c


def claw(m, card, far, at, way, long, r, bend=(0, 0, 0), socket='Body Top', side=1, seg=9, n=8, flat=1., **k):
    """A spike or claw, bent towards `bend` by so many metres at its end."""
    t = np.linspace(0, 1, n)[:, None]
    P = np.asarray(at, float) + unit(way) * long * t + np.asarray(bend, float) * t ** 2
    tubed(m, card, far, P, r * np.r_[(1 - t[:-1, 0] ** 1.5) * (1 - .12 * t[:-1, 0]), .02], 0, 1, seg, flat, None, socket, side=side, **k)


def bones(m, cards, far):
    bone, cl = cards
    kw = dict(motion=WEB, kind=LAVA)
    for sd in (-1, 1):
        for i, (r0, r1, n) in enumerate(((.034, .011, 20), (.027, .009, 20), (.027, .009, 18), (.018, .006, 14))):
            P = RIBS[i][np.linspace(0, 160, n).round().astype(int)].copy()
            t = np.linspace(0, 1, n)
            r = r0 + (r1 - r0) * t ** .8 + .30 * r0 * np.exp(-((t - KNEE) / .045) ** 2) - .15 * r0 * np.exp(-((t - .30) / .15) ** 2)
            r[-1] = .0008
            P[-1] = P[-1] + (P[-1] - P[-2]) * .35
            tubed(m, bone, far, P, r, .0, 1., 9, side=sd, pivot=(.5, 0, 0), weight=t, extra=float(i), fold=1., heat=.35 + .65 * t, ao=1., **kw)
            if i in (0, 2):
                k = int(160 * KNEE)
                d = unit(RIBS[i][k + 4] - RIBS[i][k - 4])
                o = np.array((d[1], -d[0], 0)) * (-1 if i == 0 else 1)
                claw(m, cl, far, RIBS[i][k], (o * (1.0 if i == 0 else .3) + d * (.75 if i == 0 else 1.) + (0, 0, -.35 if i else 0)), .115 if i == 0 else .070, .019 if i == 0 else .016, d * .03, side=sd, pivot=(.5, 0, 0), weight=KNEE, extra=float(i), fold=1., **kw)
        # The arm: thick at the shoulder, a strong wrist.
        n = 22
        P = RIBS[5][np.linspace(160, 0, n).round().astype(int)]
        t = np.linspace(1, 0, n)
        r = .046 - .012 * np.sin((1 - t) * pi * .9) + .010 * np.exp(-((t - .55) / .06) ** 2) + .004 * np.exp(-(t / .08) ** 2)
        P = np.concatenate(([(.070, 1.130, -.262), (.100, 1.150, -.300)], P))
        t, r = np.r_[1, 1, t], np.r_[.050, .050, r]
        tubed(m, bone, far, P, r, .04, .46, 11, 1.1, side=sd, pivot=(.5, 0, 0), weight=t, extra=5., fold=past_elbow(5., t), heat=.25, ao=.62 + .38 * smooth(0, .3, 1 - t), **kw)
        # Its claws: a thumb that stands up and a longer one that lies along the first finger, one more at the elbow.
        W = RIBS[5][0]
        at_ = dict(side=sd, pivot=(.5, 0, 0), weight=0., extra=5., fold=1., **kw)
        claw(m, cl, far, W + (-.010, -.010, 0), (.16, 1, .15), .150, .034, (-.055, 0, .02), n=9, **at_)
        claw(m, cl, far, W + (.015, .005, .0), (1, .38, .1), .165, .031, (.0, -.050, 0), n=9, **at_)
        claw(m, cl, far, W + (.0, .0, -.02), (.3, .45, -1), .085, .024, (.0, -.030, 0), **at_)
        e = RIBS[5][88]
        claw(m, cl, far, e + (.01, .0, -.01), (.35, -.55, -.8), .075, .020, (0, -.03, 0), side=sd, pivot=(.5, 0, 0), weight=.55, extra=5., fold=float(past_elbow(np.array(5.), np.array(.55))), **kw)


# ==== the horns
@kept
def horn():
    H, W = 780, 350
    P = spline([(.140, 1.598, -.035), (.290, 1.608, -.035), (.430, 1.668, -.030), (.500, 1.790, -.015), (.455, 1.920, .010), (.362, 2.015, .030), (.300, 2.100, .040), (.318, 2.190, .035)], 400)[::-1]
    k = np.linspace(0, 399, H)
    C = np.stack([np.interp(k, np.arange(400), P[:, i]) for i in range(3)], -1)
    t = 1 - np.linspace(0, 1, H)                             # 0 root, 1 tip
    d = unit(np.gradient(C, axis=0))
    e1 = unit(np.array((0, 0, 1.)) - d * d[:, 2:3])
    e2 = np.cross(d, e1)
    a = np.linspace(0, tau, W)
    rad = np.interp(t, [0, .12, .28, .45, .62, .78, .90, .97, 1], [.098, .130, .131, .112, .083, .053, .029, .014, .002])
    q0 = np.cos(a)[None, :, None] * e1[:, None] + np.sin(a)[None, :, None] * e2[:, None]
    # Its rings lie over one another like tiles, not evenly and not quite straight.
    way = (q0 * np.array((.74, -.67, 0))).sum(-1)             # 1 on the outer, lower side
    n = pnoise((H, W), 80, 3, 71, True)
    g = 11.5 * t[:, None] ** .86 + .16 * np.sin(a)[None] + .30 * (n - .5) + .10 * way
    f = g % 1
    ring = np.floor(g)
    lip = f ** 1.25 * smooth(1., .93, f)
    chip = pnoise((H, W), (30, 12), 3, 72, True)
    lip = lip * (1 - .75 * smooth(.60, .72, chip) * smooth(.55, .95, f))
    keel = 1 + .055 * np.cos(2 * a)[None] + .05 * np.maximum(way, 0) ** 3
    amp = .105 * smooth(1., .80, t)[:, None]
    q = Part('horn', 'Head Top', C[:, None] + q0 * (rad[:, None] * keel * (.95 + amp * lip))[..., None], closed=True)
    q.flip = (q.normals() * q0).sum(-1).mean() < 0
    m = q.metres()
    q.metre = min(m)
    kn, fc = chipped((H, W), m, .100, .0045, 73, True)
    line = pnoise((H, W), (90, 5), 3, 74, True)
    s = (rad[:, None] / .13)
    q.relief = s * (kn * 1.0 + .0036 * (line - .5) + .0030 * smooth(.85, .95, f) * smooth(1., .955, f) - .0045 * smooth(.05, .0, np.minimum(f, 1 - f)))
    fine, big = stoned(q, 75, tone=lin('#231619'), light=lin('#74535a'), facet=fc * .8, rough=.36, metal=.08, wear=1.05)
    lit = smooth(.80, .93, f) * smooth(1., .96, f)
    q.albedo = mix(q.albedo, lin('#b0776a'), .60 * lit * (.4 + .8 * chip))
    # Fire within: it shows in the grooves by the root and licks up the outer side.
    st, st2 = pnoise((H, W), (110, 13), 3, 76, True), pnoise((H, W), (40, 8), 3, 77, True)
    tt = t[:, None]
    under = smooth(-.15, .95, way + .55 * (st - .5))
    body = under * smooth(.70, .06, tt + .22 * (st - .5)) * (.45 + .95 * st2)
    seam = np.maximum(smooth(.055, .0, f), smooth(.965, 1., f)) * smooth(.80, .15, tt - .25 * way) * smooth(-.9, .3, way)
    r = np.random.default_rng(78)
    X, Y = a[None] * .115 * np.ones((H, 1)), np.broadcast_to((t * 1.02)[:, None], (H, W))
    lines = []
    for _ in range(15):
        y0 = .06 + .46 * r.random() ** 1.3
        x0 = .115 * ((np.arctan2(-.67, .74) + 0) % tau) + r.normal(0, .12)
        lines += crack(r, (x0 % (.115 * tau), y0), pi / 2 + r.normal(0, .5), .06 + .10 * r.random(), .0036, 2)
    k = np.clip(.60 * body ** 1.35 + .74 * seam * (.55 + .7 * st2), 0, .97)
    lava(q, X, Y, lines, .95, .0035, .008)
    q.glow = np.maximum(q.glow, ember(k))
    q.albedo = mix(q.albedo, lin('#7a2b12'), np.clip(body * .75, 0, .8))
    q.low, q.twin, q.kind = (44, 15), 'Head Top', LAVA
    return q


@kept
def cuff():
    """The plate the horn stands in."""
    H, W = 130, 330
    P = spline([(.140, 1.598, -.035), (.290, 1.608, -.035), (.430, 1.668, -.030), (.500, 1.790, -.015)], 300)
    t = np.linspace(.56, .06, H)
    a = np.linspace(0, tau, W)
    # Its outer edge runs out into points.
    pts = np.abs(((a / tau * 5 + .15) % 1) * 2 - 1)[None] ** 1.4
    tt = .06 + (t[:, None] - .06) * (.62 + .38 * pts)
    C = np.stack([np.interp(tt * 299, np.arange(300), P[:, i]) for i in range(3)], -1)
    d = unit(np.stack([np.interp(tt * 299, np.arange(300), np.gradient(P[:, i])) for i in range(3)], -1))
    e1 = unit(np.array((0, 0, 1.)) - d * d[..., 2:3])
    e2 = np.cross(d, e1)
    o = np.cos(a)[None, :, None] * e1 + np.sin(a)[None, :, None] * e2
    v = np.linspace(1, 0, H)[:, None]
    q = Part('cuff', 'Head Top', C + o * (np.interp(t, [.06, .2, .5], [.128, .143, .144])[:, None] + .014 * v ** 3 + .004 * np.sin(v * pi))[..., None], closed=True)
    q.flip = (q.normals() * o).sum(-1).mean() < 0
    down = np.linalg.norm(np.diff(q.P, axis=0), axis=2)
    D = np.concatenate((np.zeros((1, W)), np.cumsum(down, 0)), 0)
    kn, fc = chipped((H, W), q.metres(), .075, .0045, 81, True)
    from host_demon_plate import rimmed
    rimmed(q, D, .014, .0070, 82, kn, fc)
    q.low, q.twin, q.double, q.kind = (5, 30), 'Head Top', True, LAVA
    return q


def horn_loose(m, cards, far):
    cl = cards[0]
    for sd in (-1, 1):
        kw = dict(socket='Head Top', side=sd, kind=LAVA)
        claw(m, cl, far, (.235, 1.700, -.010), (.10, 1, .10), .110, .026, (-.02, 0, 0), **kw)
        claw(m, cl, far, (.250, 1.680, -.120), (.15, .8, -.55), .085, .022, (-.01, .02, 0), **kw)
        claw(m, cl, far, (.265, 1.655, .085), (.35, .55, .75), .075, .021, (0, .02, 0), **kw)


# ==== the tail: eight points, a curve through them, tiles over one another, a barbed blade
TAIL_AT = np.array([(0, .800, -.300), (-.004, .610, -.420), (-.030, .405, -.505), (-.130, .215, -.580), (-.310, .105, -.625), (-.520, .095, -.600), (-.690, .220, -.540), (-.790, .425, -.490)])


def tail_curve(u, A):
    """The same curve Demon.cginc runs through the points."""
    x = np.clip(u, 0, 1) * 6.999
    i = x.astype(int)
    f = (x - i)[:, None]
    g = lambda k: A[np.clip(k, 0, 7)]
    a, b, c, d = g(i - 1), g(i), g(i + 1), g(i + 2)
    m0, m1 = (c - a) * .5, (d - b) * .5
    P = b * (2 * f ** 3 - 3 * f ** 2 + 1) + m0 * (f ** 3 - 2 * f ** 2 + f) + c * (3 * f ** 2 - 2 * f ** 3) + m1 * (f ** 3 - f ** 2)
    t = m0 + (6 * f - 6 * f ** 2) * (c - b) + (3 * f ** 2 - 4 * f) * m0 + (3 * f ** 2 - 2 * f) * m1
    return P, unit(t)


def tail_ups(A):
    """Which way each point is broad: carried along without a twist."""
    _, T = tail_curve(np.linspace(0, 1, 8), A)
    b = np.array((0, .4, -1.))
    out = []
    for t in T:
        b = unit(b - t * (b @ t))
        out.append(b)
    return np.array(out)


def tail_frame(u, A, U):
    P, t = tail_curve(u, A)
    x = np.clip(u, 0, 1) * 6.999
    i = x.astype(int)
    f = (x - i)[:, None]
    b = U[i] * (1 - f) + U[np.minimum(i + 1, 7)] * f
    b = unit(b - t * (b * t).sum(-1, keepdims=True))
    return P, t, b, np.cross(t, b)


@kept
def tile_card():
    """One ring of the tail, half round (u 0 its belly, 1 its keel); the picture's top is the edge that lies over the ring before."""
    H, W = 230, 200
    c = Card('tile', H, W)
    y, x = np.meshgrid((np.arange(H) + .5) / H, (np.arange(W) + .5) / W, indexing='ij')
    c.metre = .0009
    kn, fc = chipped((H, W), (.0009, .0009), .080, .0046, 91)
    n, g = noise((H, W), 40, 4, 92), noise((H, W), (50, 9), 3, 93)
    edge = y - .012 * (n - .5)
    rim = np.sqrt(np.clip(1 - ((edge - .042) / .042) ** 2, 0, 1))
    c.height = kn / .0009 + 5.5 * rim + 4.0 * np.exp(-((x - 1) / .055) ** 2) * (y > .1) + (g - .5) * 2.0 - 3.2 * np.exp(-((y - .115) / .018) ** 2)
    stoned(c, 94, tone=lin('#1f1418'), light=lin('#6c5058'), facet=fc, rough=.37, metal=.09, wear=1.05)
    w = smooth(.086, .076, edge)
    gold = mix(lin('#7a3c10'), lin('#f2b04e'), np.clip(.30 + .75 * (n - .35) + .55 * rim ** 3, 0, 1))
    c.albedo = mix(c.albedo, gold, w)
    c.metal, c.rough = c.metal * (1 - w) + w, c.rough * (1 - w) + (.34 + .3 * (n - .5)) * w
    # Heat under the edge, in the groove behind it and in a crack or two.
    k = .56 * np.exp(-((y - .106) / .017) ** 2) * smooth(.30, .62, n) + .30 * np.exp(-np.maximum(y - .11, 0) / .08) * smooth(.45, .72, g) * (y > .10)
    k = np.maximum(k, .55 * smooth(.030, .0, y) * smooth(.35, .6, n))
    r = np.random.default_rng(95)
    X, Y = x * .18, (1 - y) * .207
    lines = [q for x0 in (.050, .125) for q in crack(r, (x0, .175), -pi / 2 + .3, .085, .0030, 2)]
    lava(c, X, Y, lines, .85)
    c.glow = np.maximum(c.glow, ember(k))
    c.ao = np.clip(1 - .55 * smooth(.62, 1., y) - .25 * smooth(.4, 0, x) - .35 * np.exp(-((y - .15) / .03) ** 2), .2, 1)
    return c


@kept
def spear_card():
    """The blade at the end, one half from its middle ridge outwards."""
    H, W = 400, 170
    c = Card('spear', H, W)
    y, x = np.meshgrid((np.arange(H) + .5) / H, (np.arange(W) + .5) / W, indexing='ij')
    t = 1 - y
    s = Sheet(x * .150, t * .355)
    poly = [(-.01, -.02), (.020, .0), (.022, .070), (.055, .055), (.142, .010), (.112, .090), (.078, .165), (.040, .265), (.002, .352), (-.01, .352)]
    n, g = noise((H, W), 45, 4, 101), noise((H, W), (70, 8), 3, 102)
    d = s.inside(poly) - .003 * (noise((H, W), 9, 3, 103) - .5)
    c.hole = (d > 0).astype(float)
    c.metre = .0009
    kn, fc = chipped((H, W), (.0009, .0009), .045, .004, 104)
    rim = np.sqrt(np.clip(1 - ((d - .0065) / .0065) ** 2, 0, 1))
    c.height = kn / .0009 + 5.0 * rim + np.clip(d / .05, 0, 1) * 10 + 5 * np.exp(-(x / .05) ** 2)
    stoned(c, 105, tone=lin('#4c1d22'), light=lin('#a55a4a'), facet=fc, rough=.38, metal=.25, wear=1.)
    w = smooth(.0135, .0115, d)
    c.albedo = mix(c.albedo, mix(lin('#a8571a'), lin('#ffd077'), np.clip(.4 + .9 * (n - .4), 0, 1)), w)
    c.metal, c.rough = c.metal * (1 - w) + w, c.rough * (1 - w) + .30 * w
    k = .62 * np.exp(-np.maximum(d - .011, 0) / .012) * (d > .010) * (.5 + .9 * n) + .36 * smooth(.35, 1, t + .4 * (g - .5)) * smooth(.62, .42, g) + .62 * smooth(.006, .0, d)
    c.glow = ember(np.clip(k, 0, .95))
    return c


def tail(m, cards, far):
    tile, spear = cards
    U = tail_ups(TAIL_AT)
    long = np.linalg.norm(np.diff(tail_curve(np.linspace(0, 1, 400), TAIL_AT)[0], axis=0), axis=1).sum()
    # Rings shorter towards the end.
    count = 14
    cut = np.cumsum(np.r_[0, np.linspace(1.35, .72, count)])
    cut = cut / cut[-1] * .875
    rad = lambda u: np.interp(u, [0, .10, .35, .62, .82, .90, 1], [.110, .102, .082, .058, .039, .032, .027])
    seg, rows = (9, 3) if far else (17, 6)
    a = np.linspace(-pi, pi, seg)                             # 0 the keel
    for i in range(count):
        u0, u1 = cut[i], cut[i + 1]
        s = np.linspace(0, 1, rows)
        L = u1 - u0
        G, V, W_ = [], [], []
        for j, q in enumerate(s):
            # Its forward edge comes to a point on the keel, and stands off.
            u = u0 + L * (q * 1.30 - (.42 * np.maximum(np.cos(a), 0) ** 1.5 - .06) * (1 - q))
            u = np.maximum(u, .0)
            P, t, b, e = tail_frame(np.clip(u, 0, 1), TAIL_AT, U)
            k = rad(u) * (1.17 - .19 * smooth(0, .75, q)) * (1 - .10 * (q == 0))
            shape = 1 + .13 * np.maximum(np.cos(a), 0) ** 7 - .10 * np.maximum(-np.cos(a), 0) ** 2
            G.append(P + (b * np.cos(a)[:, None] + e * np.sin(a)[:, None]) * (k * shape)[:, None])
            V.append(np.stack((1 - np.abs(np.linspace(-1, 1, seg)), np.full(seg, 1 - q)), -1))
            W_.append(np.clip(u, 0, 1))
        G, W_ = np.array(G), np.array(W_)
        mid = tail_curve(W_.ravel(), TAIL_AT)[0].reshape(G.shape)
        skin(m, tile, far, G, np.array(V), G - mid, wrap=True, motion=TAIL, kind=LAVA, heat=.45 + .55 * i / count, shade=1.02, weight=W_, ao=.70 + .30 * smooth(0, .2, W_))
    # The blade: two sides, a ridge along each.
    u = np.linspace(.862, 1., 4 if far else 8)
    P, t, b, e = tail_frame(np.array([.875]), TAIL_AT, U)
    n, k = (4, 5) if far else (8, 9)
    v, p = np.meshgrid(np.linspace(0, 1, n), np.linspace(-1, 1, k), indexing='ij')
    for face in (-1, 1):
        G = P[0] + t[0] * (v * .355 - .02)[..., None] + e[0] * (p * .150)[..., None] + b[0] * (face * .026 * (1 - np.abs(p)) ** 1.1 * np.sin(np.clip(.25 + .75 * v, 0, 1) * pi) ** .6 + .020 * v ** 2)[..., None]
        skin(m, spear, far, G, np.stack((np.abs(p), v), -1), np.broadcast_to(b[0] * face, G.shape), motion=TAIL, kind=LAVA, heat=1., weight=.875)


# ==== the crown of fire: every tongue a leaf of its own that turns to the eye (HostDemonFire.shader)
CROWN = np.array((0, 1.830, -.015))


def fire(m, cards, far):
    # (round, out, up, half width, height, which)
    t = [(0, 0, .0, .088, .325, .10)]
    for i in range(8):
        a = tau * (i + .5) / 8
        t.append((a, .105, .0, .050 + .008 * (i % 3), (.170, .120, .185, .130, .165, .125, .190, .135)[i], .2 + i * .37))
    if not far:
        for i in range(5):
            a = tau * i / 5 + .3
            t.append((a, .052, .0, .048, (.205, .165, .215, .175, .190)[i], 4 + i * .53))
    P, uv, T, tri = [], [], [], []
    rows = 3 if far else 6
    for a, o, up, w, tall, seed in t:
        c = CROWN + (o * sin(a), up, o * cos(a))
        n = len(P)
        for j in range(rows + 1):
            for x in (-1, 1):
                P.append(c)
                uv.append((x, j / rows))
                T.append((w, tall, 45, seed))
        for j in range(rows):
            q = n + 2 * j
            tri += [(q, q + 2, q + 3), (q, q + 3, q + 1)]
    P = np.array(P)
    m.add('Head Top', 2 if far else 0, True, P, np.tile((0, 1., 0), (len(P), 1)), np.array(T), 1, np.array(uv, float), tri, (1, 1, 0, 1), FIRE, CROWN, (0, 1, 0))
    # The air that glows round it, round the stone on the breast and under the horns' roots.
    P, uv, T, tri, piv = [], [], [], [], []
    disc = [(CROWN + (0, .09, 0), .29, .30, 1)] + [(CROWN + (.092 * sin(tau * i / 12), .008, .092 * cos(tau * i / 12)), .046, .80, 1) for i in range(12)]
    for c, r, k, _ in disc:
        n = len(P)
        for x, y in ((-1, -1), (-1, 1), (1, 1), (1, -1)):
            P.append(c)
            uv.append((x, y))
            T.append((0, r, 44, k))
        tri += [(n, n + 1, n + 2), (n, n + 2, n + 3)]
    m.add('Head Top', 2 if far else 0, True, np.array(P), np.tile((0, 1., 0), (len(P), 1)), np.array(T), 1, np.array(uv, float), tri, (1, 1, 0, 1), FIRE + 1, CROWN, (0, 1, 0))


# ==== all of it together
CHAINS = []


def chained(q, count, points, **how):
    """Hangs the piece on `count` chains side by side, and its mirror image on as many more."""
    H, W = q.size
    o = len(CHAINS)
    for sd in ((1, -1) if q.twin else (1,)):
        b = len(CHAINS)
        for k in range(count):
            c = int(round(k * (W - 1) / (count - 1)))
            P = q.P[np.linspace(0, H - 1, points).round().astype(int), c] * (sd, 1, 1)
            CHAINS.append(dict(at=P.round(4).tolist(), side=b + k + 1 if k < count - 1 else -1, on='body', **how))
    assert len(CHAINS) <= 32 and sum(len(k['at']) for k in CHAINS) <= 160, len(CHAINS)
    q.motion = CLOTH
    q.weight = np.repeat(np.linspace(0, 1, H)[:, None], W, 1)
    q.extra = np.repeat(np.linspace(o, o + count - 1, W)[None], H, 0)
    q.chains = count


def put(m, q, items):
    """A Part and its mirror image; hanging ones have chains of their own on either side."""
    twin, q.twin = q.twin, None
    m.part(q, items)
    if twin:
        p = copy.copy(q)
        mir = np.array((-1, 1, 1))
        p.P, p.socket, p.flip, p.sign = q.P * mir, twin, not q.flip, -q.sign
        p.pivot, p.axis = np.asarray(q.pivot, float) * mir, np.asarray(q.axis, float) * mir
        if q.motion == CLOTH:
            p.extra = q.extra + q.chains
        m.part(p, items)
    q.twin = twin


def calm(tex, stem='suit2'):
    """Grain finer than anybody sees costs megabytes in the mod: it is laid smooth, edges and everything that stands out stay."""
    def lay(a, s, small):
        b = np.stack([nd.gaussian_filter(a[..., i], s, mode='nearest') for i in range(a.shape[-1])], -1)
        d = np.abs(a - b).max(-1, keepdims=True)
        return b + (a - b) * smooth(small * .6, small * 1.8, d)
    for n, s, small in (('normal', 1.4, .046), ('albedo', 1.2, .022), ('mask', 1.2, .045), ('glow', 1.0, .014)):
        f = Path(tex) / f'{stem}_{n}.png'
        a = np.array(h.Image.open(f)).astype(float) / 255
        k = 3 if n == 'albedo' else a.shape[-1]
        a[..., :k] = lay(a[..., :k], s, small)
        if n == 'normal' and a.shape[0] > 1024:            # half the size: laid side by side at arm's length nobody can tell
            a = unit((a * 2 - 1).reshape(a.shape[0] // 2, 2, -1, 2, 3).mean((1, 3))) * .5 + .5
        h.Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype('u1')).save(f, optimize=True)


def shade(parts, scratch, rig, more):
    """The shade parts throw on one another. DEMON_SHADE=kept takes the last one worked out, for a quick look at new paint."""
    import os
    f = Path(scratch) / 'demon-shade.npz'
    if os.environ.get('DEMON_SHADE') == 'kept' and f.exists():
        z = np.load(f)
        for q in parts:
            a = z[q.name].astype(float) / 255 if q.name in z.files else np.full((8, 8), .8)
            q.shaded = np.clip(nd.zoom(a, (q.size[0] / a.shape[0], q.size[1] / a.shape[1]), order=1, mode='nearest', grid_mode=True), 0, 1)
        return
    h.bake(parts, scratch, rig, more=more)
    f.parent.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(f, **{q.name: (nd.zoom(q.shaded, .5, order=1) * 255).astype('u1') for q in parts})


def build(rig, scratch, out, tex, only=None, side=2048):
    from host_demon_plate import plates, trinkets, trinket_cards
    from host_demon_cloth import cloth, studs
    CHAINS.clear()
    on = lambda k: only is None or k in only
    parts, loose_ = [], []
    if on('wings'):
        parts.append(web())
        loose_.append(((bone_card(), claw_card()), bones))
    if on('horns'):
        parts += [horn(), cuff()]
        loose_.append(((claw_card(),), horn_loose))
    if on('tail'):
        loose_.append(((tile_card(), spear_card()), tail))
    if on('plate'):
        parts += plates()
        loose_.append((trinket_cards(), trinkets))
    if on('cloth'):
        parts += cloth(rig, scratch)
        loose_.append((trinket_cards(), studs))
    if on('fire'):
        loose_.append(((), fire))
    # The same picture is packed once.
    seen, cards = {}, []
    for cs, f in loose_:
        cs = tuple(seen.setdefault(c.name, c) for c in cs)
        cards.append((cs, f))
    items = list(seen.values()) + parts
    print('atlas used', h.pack(items, side), 'of', side)
    m = Mesh(rig, side)
    for cs, f in cards:
        for far in (False, True):
            f(m, cs, far)
    # What the small pieces are made of throws shade too.
    more = [b['P'][b['tri']].mean(1) for b in m.bits if b['k'][1] == 0 and not b['k'][2]]
    if parts:
        shade(parts, scratch, rig, more)
        for q in parts:
            q.albedo = q.albedo * mix(np.array((.42, .30, .34)), np.ones(3), smooth(.05, .80, q.shaded))
    h.atlas(items, side, tex, 'suit2')
    calm(tex)
    for q in parts:
        put(m, q, items)
    m.words = dict(chains=CHAINS, tail=TAIL_AT.round(4).tolist(), tailUp=tail_ups(TAIL_AT).round(4).tolist(),
                   wing=[np.round(k, 4).tolist() for k in (S3, E3, W3)], knees=[np.round(RIBS[i][int(160 * KNEE)], 4).tolist() for i in range(6)], crown=CROWN.tolist())
    m.write(Path(out) / 'suit2.bin')


if __name__ == '__main__':
    import host_demon as me                         # one module, whoever imports it
    rig, scratch, out, tex = sys.argv[1:5]
    Path(tex).mkdir(parents=True, exist_ok=True)
    only = [a[5:].split(',') for a in sys.argv if a.startswith('only=')]
    me.build(json.loads(Path(rig).read_text()), scratch, out, tex, only[0] if only else None)
