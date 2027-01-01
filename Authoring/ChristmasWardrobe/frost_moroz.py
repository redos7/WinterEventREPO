"""Дед Мороз, all of him: a long coat of royal blue velvet, silver needlework, white fur, a beard of separate locks, a red sack, a
staff of ice. Against the drawing frost-skins/concept.png.
python frost_moroz.py rig.json work-dir out-dir tex-dir   -> suit6.bin and suit6_*.png. No Blender."""
from frost_tools import *
from cloth import Sheet, settle
BODY, TOP, JAW = 'Body Top', 'Head Top', 'Head Bottom'
NUMBER = 6
WAIST, HEM = .845, .232                                        # the skirt's cloth, from the belt to the ground
COLS, ROWS_ = 7, 5                                             # spring chains in one half of the skirt
BEARD, LIP, TASSEL, SACK_, SACKT = 14, 19, 21, 23, 24           # which chain is whose
sm = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))


# ==== the skirt of the coat, hung as cloth
def least(a, y): return np.interp(y, (.0, .30, .60, .72, 1.3), (.31, .315, .318, .322, .322))


def over(P, old, off, w):
    free = w > 0; d = np.hypot(P[..., 0], P[..., 2]) + 1e-9; a = np.arctan2(P[..., 0], P[..., 2]); r = least(a, P[..., 1]) + off; hit = (d < r) & free; k = (r / d)[hit]; P[..., 0][hit] *= k; P[..., 2][hit] *= k; P[hit] = P[hit] * .7 + old[hit] * .3


def skirt_rest(M, N):
    p, t = np.linspace(0, 1, N), np.linspace(0, 1, M)[:, None]; e = radians(.6) + radians(1.6) * t; A = e + p * (tau - 2 * e); f = np.abs(np.arctan2(np.sin(A), np.cos(A)))               # f: how far from the front
    arm = np.exp(-((f - radians(88)) / .42) ** 4); y = WAIST + (HEM - WAIST) * t; r = .334 + (.500 - .334) * t ** 1.08 + .016 * np.clip(-np.cos(A), 0, 1) * t; r = r - .030 * arm * np.exp(-((y - .67) / .11) ** 2)
    q = A + .13 * np.sin(A * 2.0 + .7) + .06 * np.sin(A * 5.0 + 2); ridge = lambda n, h: (lambda c: np.sign(c) * np.abs(c) ** .75)(np.cos(q * n + h)); calm = .30 + .70 * sm(.42, 1.0, f) * (1 - .86 * sm(2.45, 2.90, f))
    w = .0105 * ridge(29, .4) * sm(0, .05, t) * (1 - .92 * sm(.10, .62, t)) + .0185 * ridge(15, 1.1) * sm(.02, .30, t) * (1 - .55 * sm(.45, 1., t)) * calm + .0400 * ridge(8, 2.2) * sm(.22, 1., t) * calm + .010 * np.cos(q * 3 + .5) * t
    return ring(r + w, A, y), A


def skirt_cloth(work):
    f = Path(work) / 'moroz_skirt.npz'
    if f.exists(): return np.load(f)['P']
    P, A = skirt_rest(25, 193); along, across = np.linalg.norm(np.diff(P, axis=0), axis=2), np.linalg.norm(np.diff(P, axis=1), axis=2); pin = np.zeros(P.shape[:2]); pin[0] = 1; pin[-1] = .55
    s = Sheet(P, along * 1.006, across * 1.012, pin, bend=.16, shear=.28, damp=.970, thick=.010); settle(s, over, .9, n=4, log='skirt'); s = s.finer(); s.bend = .20; s.goal = s.P.copy(); settle(s, over, .30, h=1 / 300, n=4, log='finer'); np.savez_compressed(f, P=s.P); return s.P


def stars(st, L):
    for x, y, r in L:
        for a in (0, pi / 3, 2 * pi / 3): st.cord([(x - r * cos(a), y - r * sin(a)), (x + r * cos(a), y + r * sin(a))], .0012, n=6)
        st.dot((x, y), .0030)


def front_work():
    """X from the front edge outwards, Y over the hem of the cloth."""
    st = Stitch(0, .92, .05, .66)
    for i in range(7):                                         # the band beside the fur: lozenges and little leaves between two cords
        y = .165 + .078 * i; st.cord([(.082, y - .030), (.102, y), (.082, y + .030), (.062, y), (.082, y - .030)], .0022, n=60); st.dot((.082, y), .0056, ruby=i % 2 == 0)
        for s in (-1, 1): st.sprig((.082, y), pi / 2 * s, .021, .0050, bend=0); st.sprig((.082 + s * .001, y + .039), pi / 2 - s * pi / 2, .017, .0045, bend=.2); st.sprig((.082, y), (0 if s > 0 else pi), .015, .0040, bend=0)
    # Under the bird two great scrolls that meet, a palm between two of them, and so on round the hem.
    bird(st, (.268, .262), .290, -1); flake(st, (.148, .560), .034, stone=True); flake(st, (.420, .560), .036, 8, stone=True); volute(st, (.392, .146), 1, .070, .060, w0=.0054, second=False)
    palm(st, (.482, .148), .112, .0125); volute(st, (.625, .146), -1, .128, .110, w0=.0076, second=False); volute(st, (.625, .146), 1, .128, .110, w0=.0076, second=False); flake(st, (.482, .345), .046, 8, stone=True); flake(st, (.660, .350), .034, 6, stone=False); 
    stars(st, ((.140, .400, .009), (.240, .545, .009), (.310, .545, .008), (.440, .430, .010), (.420, .330, .008), (.560, .430, .009), (.580, .300, .008), (.540, .530, .008), (.770, .420, .008), (.770, .290, .009))); return st


def back_work():
    """X from the seam in the back."""
    st = Stitch(-.02, .56, .05, .66); flake(st, (0, .462), .098, stone=True, w=.95); palm(st, (0, .150), .150, .0165, n=9, spread=1.25)
    volute(st, (.020, .146), 1, .118, .112, w0=.0080, second=False); bird(st, (.268, .262), .290, -1); palm(st, (.462, .148), .096, .0115); volute(st, (.550, .146), -1, .118, .080, w0=.0070, second=False); flake(st, (.440, .330), .042, 8, stone=True)
    stars(st, ((.118, .530, .010), (.150, .465, .009), (.330, .470, .010), (.380, .520, .008), (.108, .360, .008), (.395, .415, .008), (.300, .560, .008))); return st


HALF = []


def skirt(work):
    Z = skirt_cloth(work); say('skirt hung'); N = Z.shape[1]; mid = N // 2; two = [Z[:, :mid + 1], Z[:, mid:][:, ::-1]]; H, W = 640, 2040; first = None
    for k, C in enumerate(two):
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C[int(len(C) * .72)], axis=0), axis=1))]; p0 = np.linspace(0, 1, len(s)); e = s[-1] - s; want = np.where(s < .55, .00070, np.where(e < .48, .00072, .00105)); want = nd.gaussian_filter1d(want, 4, mode='nearest'); c = np.r_[0, np.cumsum(np.diff(s) / ((want[1:] + want[:-1]) / 2))]
        if k == 0: cols = np.interp(np.linspace(0, c[-1], W), c, p0); say('skirt texel', round(c[-1] / W, 2), 'of what was asked; half round', round(s[-1], 2))
        P = fit(C, H, cols); sh = fit(folds(C, 3)[..., None], H, cols)[..., 0]; q = outward(Part('skirt' + 'ab'[k], BODY, P)); t = np.linspace(0, 1, H)[:, None] * np.ones((1, W)); q.shade = np.clip(sh, .26, 1.5)
        words_ = dict(motion=SHEET, kind=LINED, weight=t, extra=cols[None] * np.ones((H, 1)) * (COLS - 1) + k * COLS, double=True)
        if k == 0:
            X = nd.gaussian_filter(run(P, 1), (20, 0), mode='nearest'); Xb = X[:, -1:] - X; low = run(P, 0); low = nd.gaussian_filter1d(low[-1:] - low, 30, axis=1, mode='nearest'); velvet_(q, X[int(H * .75)][None] * np.ones((H, 1)), low, ROYAL, 3)
            F, B = kept(work, 'moroz_front', front_work, flake, bird, acanthus, volute, palm, stars), kept(work, 'moroz_back', back_work, flake, bird, acanthus, volute, palm, stars); say('needlework'); far_ = smooth(.80, .82, X); sew(q, F.at(X, low), 1 - far_); sew(q, B.at(Xb, low), smooth(.50, .49, Xb) * 1.)
            for d, at in ((X, .0525), (X, .1115)): cord_line(q, d, at, .0040, low); pearls_line(q, d, at + (.0085 if at < .1 else -.0085), .0030, low)
            cord_line(q, low, .1320, .0036, X); pearls_line(q, low, .1405, .0028, X); q.hole = np.ones((H, W)); put(q, (13, 92), **words_); first = q
        else: q.same = first; q.relief = first.relief; put(q, (13, 92), **words_)
        HALF.append(dict(Z=C, tree=cKDTree(C[::2].reshape(-1, 3)), p=np.broadcast_to(p0[None], C.shape[:2])[::2].ravel(), t=np.broadcast_to(np.linspace(0, 1, len(C))[:, None], C.shape[:2])[::2].ravel()))
    # Under the slit behind: the right half goes on a little under the left one.
    C = two[1]; G = fit(C, 9, np.linspace(1, .955, 3)); G = G * (-1, 1, 1); G = G - unit(G * (1, 0, 1)) * .012; Piece(BODY, G, first, uv=(.62, .30, .68, .55), kind=LINED, shade=.7, out=(0, .5, 0), motion=SHEET, extra=np.array((13., 13., 13.))[None] * np.ones((9, 1)), weight=np.linspace(0, 1, 9)[:, None] * np.ones((1, 3)), far=False)
    return two


from scipy.spatial import cKDTree


def hang(k):
    """Where on a half of the skirt a point hangs."""
    h = HALF[k]
    def words(P):
        P = np.asarray(P, float); d, i = h['tree'].query(P.reshape(-1, 3), k=4); w = 1 / (d + 1e-4); w /= w.sum(1, keepdims=True); s = P.shape[:-1]; return dict(extra=(h['p'][i] * w).sum(1).reshape(s) * (COLS - 1) + k * COLS, weight=(h['t'][i] * w).sum(1).reshape(s))
    return words


def falls(sign=1.): return lambda q, nn, du, da, u0, a, R: -da * (1 if a > -2 else -1) + unit(q * (1, 0, 1)) * .25 + du * R.normal(0, .30) - np.array((0, .20, 0))


# ==== fur of the coat
def furs():
    for k in (0, 1):
        C = HALF[k]['Z']; E = fit(C, np.array((.90, .96)), 400)[1]; a_ = np.unwrap(np.arctan2(E[:, 0], E[:, 2])); r_ = np.hypot(E[:, 0], E[:, 2]); r_ = .45 * r_ + .55 * nd.gaussian_filter1d(r_, 14, mode='nearest') + .012; g = np.linspace(0, 1, 400)
        def hem(u, f, a_=a_, r_=r_):
            a, r = np.interp(u, g, a_), np.interp(u, g, r_); b = 1 + .07 * np.sin(a * 11 + 2 * np.sin(a * 3)) + .05 * np.sin(a * 19 + f * 2); e = np.sqrt(np.clip(np.minimum(u, 1 - u) / .012, .05, 1)); return ring(r + np.cos(f) * .046 * b * e - np.sin(f) * .012, a, .262 + np.sin(f) * .074 * b * e)
        fur_roll(BODY, hem, 41, 10, 260, .042, .024, (-1.6, 2.1), falls(), hang(k), cells=(40, 6), span=(2.35, -2.25), hair=.046, seed=k)
    # Down the front, over the opening: on the edge of the right half.
    C = HALF[0]['Z']; E = fit(C, np.linspace(.0, .93, 120), np.array((0., .012)))[:, 0]; n_ = unit(E * (1, 0, 1)); s_ = np.cross((0, 1., 0), n_); E = np.stack([nd.gaussian_filter1d(E[:, i], 5) for i in range(3)], 1)
    def strip(u, f): i = np.clip(u, 0, 1) * 119; g = lambda V: np.stack([np.interp(i, np.arange(120), V[:, k]) for k in range(3)], 1); w = .038 + .004 * np.sin(u * 23 + f); return g(E) + g(s_) * (np.cos(f) * w)[:, None] + g(n_) * (np.sin(f) * .026 + .010)[:, None]
    def down(q, nn, du, da, u0, a, R): return du * 1. - da * np.sin(a) * .8 + np.cross(du, nn) * R.normal(0, .25)
    fur_roll(BODY, strip, 17, 8, 80, .038, .021, (.1, pi - .1), down, hang(0), flat=True, cells=(16, 4), span=(pi + .5, -.5), hair=.036, seed=5, skip=lambda q: q[1] < .33)


def collar():
    g0 = radians(9)
    def at(u, f):
        g = g0 + (tau - 2 * g0) * u; c = np.cos(g); back, front = np.clip(-c, 0, 1), np.clip(c, 0, 1); full = smooth(-.12, .60, np.minimum(u, 1 - u) * (tau - 2 * g0)); side = 1 - np.abs(c); r = .352 + .016 * side - .004 * back; y = 1.186 + .016 * side - .006 * back - .060 * front ** 1.5; hr, hy = .036 + .032 * full + .008 * side, .044 + .034 * full + .008 * side; b = 1 + .055 * np.sin(g * 6 + 1.3 * np.sin(g * 2) + f) + .04 * np.sin(g * 13 + 2 * f); o, v = np.cos(f) * hr * b, np.sin(f) * hy * b; return ring(r + o - v * .34, g, y + v - o * .36)
    fur_roll(BODY, at, 41, 10, 420, .046, .026, (-1.9, 2.4), falls(), None, cells=(46, 7), span=(2.85, -2.15), hair=.052, seed=9)


# ==== bodice, belt
def bodice():
    H, W = 420, 640; a = np.linspace(0, pi, W)[None]; y = np.linspace(1.212, .826, H)[:, None]; r = np.interp(y, (.82, .90, 1.02, 1.12, 1.17, 1.212), (.338, .333, .326, .318, .302, .276)); wr = .0050 * np.sin(a * 13 + 2.5 * np.sin(y * 13 + a)) * smooth(1.0, .84, y) + .0040 * np.sin((y - .30 * a) * 46 + 2 * np.sin(a * 3)) * np.exp(-((a - 1.35) / .5) ** 2) * smooth(1.18, 1.05, y) + .0035 * np.sin((y + .22 * a) * 38 + 1) * np.exp(-((a - 2.2) / .5) ** 2)
    P = ring(r + wr, a, y); q = outward(Part('bodicea', BODY, P)); X, Y = a * .325 * np.ones((H, 1)), (y - .826) * np.ones((1, W)); velvet_(q, X, Y, ROYAL, 21); q.shade = np.clip(folds(P, 8, .5), .4, 1.3); st = Stitch(0, .52, 0, .42)
    acanthus(st, [(.095, .070), (.120, .120), (.118, .190), (.140, .260), (.180, .320)], 9, roll=(.018, -1.2), size=(.062, .0135)); acanthus(st, [(.100, .072), (.150, .085), (.190, .115)], 3, w0=.0050, roll=(.018, 1.2), size=(.050, .0115)); flake(st, (.262, .215), .034, 6, stone=False); flake(st, (.400, .120), .030, 6, stone=False)
    sew(q, st.at(X, Y)); cord_line(q, X, .034, .0040, Y); cord_line(q, X, .070, .0040, Y); pearls_line(q, X, .052, .0044, Y); put(q, (12, 40)); z = Part('bodiceb', BODY, P * (-1, 1, 1), flip=not q.flip); z.same = q; z.relief = q.relief; z.shade = q.shade; put(z, (12, 40))


def brocade():
    """One length of the belt: woven silver-gold with a lozenge, scrolls and stones; it goes on over its ends."""
    H, W, L, B = 132, 264, .200, .100; c = Card('brocade', H, W); Y, X = np.meshgrid((.5 - (np.arange(H) + .5) / H) * B, ((np.arange(W) + .5) / W - .5) * L, indexing='ij'); st = Stitch(-L / 2 - .03, L / 2 + .03, -B / 2, B / 2, .0007)
    for x0 in (-L, 0, L):
        st.cord([(x0, -.030), (x0 + .040, 0), (x0, .030), (x0 - .040, 0), (x0, -.030)], .0030, n=60); flake(st, (x0, 0), .024, 8, stone=True)
        for s in (-1, 1): st.scroll((x0 + s * .064, .010), .015, pi / 2, 1.2 * s, .0032, .0020); st.scroll((x0 + s * .064, -.012), .013, -pi / 2, -1.2 * s, .0030, .0020); st.sprig((x0 + s * .046, 0), (0 if s > 0 else pi), .036, .0085, bend=0); st.sprig((x0 + s * .082, .0), pi / 2, .026, .006, bend=0); st.sprig((x0 + s * .082, .0), -pi / 2, .026, .006, bend=0)
    Hh, T, Lg, R = st.at(X, Y); weave = .5 + .5 * np.sin(tau * X / .0030) * np.sin(tau * Y / .0030); n = noise((H, W), 24, 3, 4); d = B / 2 - np.abs(Y); base = mix(lin('#6a5a48'), lin('#cbb795'), weave * .6 + .3 * n); on = smooth(.0003, .0009, Hh); k = np.clip(Hh / .0045, 0, 1); a, b, e = SILVER; tone = np.clip(.15 + .65 * k * Lg + .2 * (T - .5) + .25 * (n - .5), 0, 1); c.albedo = mix(base, mix(mix(a, b, smooth(0, .46, tone)), e, smooth(.46, .95, tone)), on); r = smooth(.4, .6, R) * on; c.albedo = mix(c.albedo, lin('#7fd0ff'), r)
    rail = np.sqrt(np.clip(1 - ((d - .0085) / .0060) ** 2, 0, 1)) * .0052 * (.75 + .25 * np.sin(tau * (X + Y) / .0050)); rl = smooth(.0003, .001, rail); c.albedo = mix(c.albedo, mix(lin('#8a6a3c'), lin('#ffeec4'), np.clip(rail / .0052, 0, 1)), rl); hollow = np.exp(-((d - .0170) / .0020) ** 2); c.albedo *= (1 - .55 * hollow)[..., None]; c.metal = np.clip(.62 + .34 * on + .3 * rl, 0, 1) * (1 - .5 * r); c.rough = .42 - .10 * on + .1 * (n - .5); c.rough = c.rough * (1 - r) + .08 * r; c.give[:] = .15; px = B / H; c.height = (Hh + rail + .0004 * weave - .001 * hollow) / px; c.ao = np.clip(.62 + .5 * np.maximum(on, rl) - .35 * hollow, 0, 1); K['brocade'] = c; items.append(c)


def belt():
    n = 11; y0 = .824; hx = .050
    for i in range(n):
        a = np.linspace(tau * i / n, tau * (i + 1) / n, 6) + .05; v = np.linspace(1, -1, 4)[:, None]; G = ring(.3560 - .004 * v ** 2 + .0022 * np.sin(a * 9)[None] * v, a[None], y0 + v * hx + .0025 * np.sin(a * 5)[None]); Piece(BODY, G, K['brocade'], out=(0, y0, 0), far=True)
    a = np.linspace(0, tau, 48); Piece(BODY, np.stack([ring(r, a, np.full(48, y)) for r, y in ((.354, y0 + hx), (.330, y0 + hx + .004))]), K['gold'], out=(0, y0 - .2, 0), shade=.5); Piece(BODY, np.stack([ring(r, a, np.full(48, y)) for r, y in ((.330, y0 - hx - .004), (.354, y0 - hx))]), K['gold'], out=(0, y0 + .2, 0), shade=.4)
    # The knot of the sash on his left hip, two tassels under it.
    a0 = radians(-23); at = ring(.378, a0, .822); o = unit(at * (1, 0, 1)); r_ = np.cross((0, 1., 0), o); U = np.array((0, 1., 0)); G = lathe([(.0001, .020), (.018, .017), (.026, .006), (.024, -.010), (.016, -.018)], at, o, 10, oval=(1, 1.25)); Piece(BODY, G, K['brocade'], uv=(.30, .25, .70, .75), out=at, far=True, sky=.95, shade=1.45)
    for s, l, w in ((1, .050, .017), (-1, .046, .015)): P = [at + o * .004, at + r_ * s * l * .8 + U * .030 + o * .012, at + r_ * s * l * 1.15 + U * .004 + o * .010, at + r_ * s * l * .75 - U * .020 + o * .006, at + o * .004]; tube(BODY, spline(np.array(P), 13), w * .62, K['cord'], 6, False, 1, up=o, squash=.7, sky=.95, shade=1.55)
    out = []
    for k, (dx, y1, half, top) in enumerate(((-.012, .590, .034, .792), (.050, .545, .023, .700))):
        p = at + r_ * -dx + o * .010; line = np.stack([p * (1, 0, 1) + U * y + o * (.004 + .020 * (.80 - y)) for y in np.linspace(.815, y1, 4)]); out.append(line); words = lambda G, k=k, a=.815, b=y1: dict(extra=float(TASSEL + k), weight=np.clip((a - G[..., 1]) / (a - b), 0, 1)); q = np.array([np.interp(top, line[::-1, 1], line[::-1, i]) for i in range(3)])
        S = np.stack([line[0] + (q - line[0]) * u for u in np.linspace(0, 1, 7)]); tube(BODY, S, .0085, K['cord'], 5, False, 1, up=o, sky=.95, shade=1.55, motion=LINE, extra=float(TASSEL + k), weight=np.clip((.815 - S[:, 1]) / (.815 - y1), 0, 1)); tassel(BODY, q, line[-1] - line[0], q[1] - y1, half, 'cord', 11, words=words, motion=LINE)
    return out


# ==== sleeves, mittens, boots
def sleeves():
    first = {}
    for s, n in ((1, 'Arm Right'), (-1, 'Arm Left')):
        F = limb(s); H, W = 330, 560; t = np.linspace(0, 1, H)[:, None]; a = np.linspace(0, tau, W)[None]; y = .066 - .456 * t; r = np.interp(t, (0, .05, .16, .45, .72, 1), (.040, .074, .094, .106, .114, .118)); full = smooth(.10, .5, t) * smooth(.80, .66, t); ph = a + .5 * np.sin(y * 14); r = r + full * (.0075 * np.sin(ph * 4 + 6 * y) + .005 * np.sin(ph * 7 - 11 * y + 1)) + .0055 * np.sin(y * 52 + 2.2 * np.sin(a * 2 + 1) + a) * smooth(.30, .55, t) * smooth(.80, .70, t)
        P = F(r * s * np.cos(a), y * np.ones_like(a), r * np.sin(a)); q = Part('sleeve' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if not first:
            X = np.arctan2(np.sin(a), np.cos(a)) * .112 * np.ones((H, 1)); Y = (y + .39) * np.ones((1, W)); velvet_(q, X, Y, ROYAL, 51); st = Stitch(-.40, .40, 0, .24)
            for i in range(-2, 3):
                flake(st, (i * .176, .066), .046, 8, stone=True)
                for e in (-1, 1): st.sprig((i * .176 + .088, .066), pi / 2 * e, .036, .0085, bend=0); st.scroll((i * .176 + .088 + e * .020, .066), .013, (pi if e > 0 else 0), 1.1 * e, .0030, .0020)
            flake(st, (0, .175), .034, 6, stone=False); flake(st, (.24, .185), .026, 6, stone=False); flake(st, (-.24, .185), .026, 6, stone=False); sew(q, st.at(X, Y)); band = smooth(.128, .122, Y); q.albedo *= (1 - .25 * band)[..., None]
            for at in (.126, .014): cord_line(q, Y, at, .0052, X); 
            pearls_line(q, Y, .1375, .0040, X); q.shade = np.clip(folds(P, 8, .5) if False else 1 + .0 * P[..., 0], .4, 1.3); w_ = r - blur(r * np.ones((1, W)), 16); q.shade = np.clip(1 + 34 * w_, .5, 1.25); put(q, (12, 18)); first['q'] = q
        else: q.same = first['q']; q.relief = first['q'].relief; q.shade = first['q'].shade; put(q, (12, 18))
        ax = F(0, 1, 0) - F(0, 0, 0)
        def cuff(u, f, F=F, s=s): g = tau * u; b = 1 + .06 * np.sin(g * 4 + f) + .04 * np.sin(g * 7 + 2 * f); R_ = .1130 + np.cos(f) * .040 * b; return F(R_ * s * np.cos(g), -.422 + np.sin(f) * .050 * b, R_ * np.sin(g))
        def flow(q, nn, du, da, u0, a, R, ax=ax): return -ax + nn * .1 + du * R.normal(0, .30)
        fur_roll(n, cuff, 17, 8, 130, .038, .022, (-1.9, 1.9), flow, None, cells=(22, 6), span=(2.4, -2.4), hair=.046, seed=20 + s)
        mitten(n, F, s, first)


def mitten(n, F, s, first):
    """White felt, a thumb in front, a crystal flower on its back."""
    H, W = 230, 330; t = np.linspace(0, 1, H)[:, None]; a = np.linspace(0, tau, W)[None]; y = -.445 - .158 * np.sin(t * pi / 2) ** .92; e = np.interp(t, (0, .12, .35, .62, .82, .93, 1), (.92, .90, 1.0, 1.04, .90, .64, .02)); P = F(s * (.0515 * e * np.cos(a) - .004 * t), y * np.ones_like(a), .0640 * e * np.sin(a) + .004); q = Part('mitten' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
    if 'm' not in first:
        X = np.arctan2(np.sin(a), np.cos(a)) * .058 * np.ones((H, 1)); Y = y * np.ones((1, W)); felt(q, X, Y, 71); st = Stitch(-.19, .19, -.62, -.44, .0006); flake(st, (0, -.520), .037, 8, stone=True); sew(q, st.at(X, Y), deep=.4, thread=(lin('#59677a'), lin('#c3cfdb'), lin('#ffffff'))); put(q, (10, 14)); first['m'] = q
    else: q.same = first['m']; q.relief = first['m'].relief; put(q, (10, 14))
    S = spline(F(s * np.array((-.006, -.012, -.014, -.012)), np.array((-.462, -.495, -.528, -.552)), np.array((.046, .072, .084, .084))), 8); rr = np.array((.020, .0235, .0245, .0245, .0235, .0205, .0140, .0004)); d = unit(np.gradient(S, axis=0)); o = unit(np.cross(d, (1., .2, 0))); b = np.cross(d, o); a = np.linspace(0, tau, 10); G = np.stack([S + (o * cos(x) + b * sin(x)) * rr[:, None] for x in a], 1); Piece(n, G, first['m'], uv=(.60, .52, .90, .86), kind=CLOTH, far=True, sky=.95, shade=1.5, flip=((G - S[:, None]) * np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))).sum() < 0)


def felt(q, X, Y, seed):
    """Boiled wool: short curled fibres, soft hollows, a little grey where it is worn."""
    a, b, c = mnoise(X, Y, (.0040, .0028), 3, seed), mnoise(X, Y, (.030, .036), 3, seed + 1), mnoise(X, Y, (.0014, .0050), 2, seed + 2); t = np.clip(.52 + .55 * (a - .5) + .42 * (b - .5) + .30 * (c - .5), 0, 1); q.albedo = mix(mix(lin('#8f8a8c'), lin('#d5d0cd'), smooth(.12, .55, t)), lin('#f6f3ef'), smooth(.50, .95, t)); q.relief = q.relief + .0022 * (a - .5) + .0030 * (b - .5) + .0008 * (c - .5); q.rough[:] = .94; q.give[:] = .42; q.kind = CLOTH


def boots():
    first = {}; prof = np.array([(.372, .1150, .1150, 0), (.300, .1165, .1165, 0), (.215, .1155, .1165, .002), (.150, .1140, .1190, .006), (.112, .1150, .1300, .015), (.080, .1165, .1450, .027), (.050, .1165, .1520, .032), (.024, .1120, .1470, .032), (.006, .1030, .1370, .031), (.0, .0920, .1240, .031)]); d = np.r_[0, np.cumsum(np.hypot(np.diff(prof[:, 0]), np.diff(prof[:, 2] + prof[:, 3])) + 1e-3)]; d /= d[-1]
    for s, n in ((1, 'Leg Right'), (-1, 'Leg Left')):
        H, W = 400, 420; x0 = s * .1292; t = np.linspace(0, 1, H); a = np.linspace(-pi, pi, W)[None]; I = [nd.gaussian_filter1d(np.interp(t, d, prof[:, i]), 9, mode='nearest')[:, None] for i in range(4)]; P = np.stack((x0 + s * I[1] * np.sin(a), I[0] * np.ones_like(a), I[3] + I[2] * np.cos(a) * np.where(np.cos(a) < 0, 1 - .22 * smooth(.12, .05, I[0]), 1)), -1); q = Part('boot' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if not first:
            y = I[0] * np.ones_like(a); X = a * .117 * np.ones((H, 1)); q.relief = .0040 * np.sin(y * 92 + 1.6 * np.sin(a * 2 + .5)) * smooth(.24, .15, y) * smooth(.080, .12, y) * np.clip(.4 + np.cos(a), 0, 1); felt(q, X, y, 81); st = Stitch(-.20, .24, .02, .36, .0007); flake(st, (.010, .128), .060, 8, stone=True, w=1.25); sew(q, st.at(X, y), deep=.45, thread=(lin('#33435c'), lin('#7f97b5'), lin('#e8f3ff'))); q.albedo *= (1 - .45 * smooth(.030, .004, y))[..., None]; put(q, (15, 18)); first['q'] = q
        else: q.same = first['q']; q.relief = first['q'].relief; put(q, (15, 18))


# ==== head
def hat():
    lean = lambda g: .026 * np.cos(g) - .004                          # higher in front
    H, W = 330, 900; a = np.linspace(0, pi, W)[None]; v = np.linspace(0, 1, H)[:, None]; th = v * pi / 2 * 1.0; full = np.sin(th) ** .84; hgt = np.cos(th) ** .76; pu = np.abs(np.sin(a * 7 + .5 * np.sin(v * 6))) ** .6; r = .2700 * full * (1 + .020 * (pu - .6) * smooth(.95, .4, v) * smooth(.02, .15, v)); y = 1.734 + lean(a) * .8 * full + .222 * hgt - .010 * (1 - pu) * smooth(.8, .2, v) * smooth(.0, .1, v); P = ring(r + 1e-5, a, y); q = outward(Part('hata', TOP, P), (0, 1.70, 0)); X, Y = a * .272 * np.ones((H, 1)), run(P, 0)[-1:] - run(P, 0); velvet_(q, X * np.maximum(full, .2), Y, ROYAL, 111); q.relief -= .0022 * np.exp(-((((a / (pi / 7)) + .5) % 1 - .5) / .022) ** 2) * smooth(.0, .2, v); q.albedo *= (.62 + .38 * pu ** .5)[..., None]
    st = Stitch(0, .90, 0, .36); L = pi * .272
    for x0, m in ((0, 1), (L, -1)):
        flake(st, (x0, .168), .090, 8, stone=True); volute(st, (x0 + m * .086, .062), m, .128, .138, w0=.0074, size=(.058, .0118)); acanthus(st, [(x0 + m * .092, .060), (x0 + m * .062, .064), (x0 + m * .040, .080)], 1, w0=.0052, roll=(.014, -1.2 * m), size=(.036, .009))
        for x, y_ in ((.112, .206), (.098, .250), (.052, .272), (.150, .240)): st.dot((x0 + m * x, y_), .0060)
    palm(st, (L / 2, .062), .118, .0150, n=7); st.dot((L / 2, .200), .0085, ruby=True); st.dot((L / 2, .224), .0050); sew(q, st.at(X, Y)); cord_line(q, Y, .046, .0044, X); put(q, (11, 34)); z = Part('hatb', TOP, P * (-1, 1, 1), flip=not q.flip); z.same = q; z.relief = q.relief; put(z, (11, 34))
    def band(u, f): g = tau * u; b = 1 + .05 * np.sin(g * 6 + f) + .035 * np.sin(g * 11 + 2 * f); return ring(.262 + np.cos(f) * .058 * b - np.sin(f) * .012, g, 1.706 + lean(g) + np.sin(f) * .078 * b)
    fur_roll(TOP, band, 41, 10, 420, .038, .021, (-1.5, 2.1), falls(), None, cells=(44, 7), span=(2.55, -2.45), hair=.042, seed=31)
    # Pearls sewn through the fur, front and back.
    for g, r_, dy in [(0, .0205, 0), (0, .0105, .034), (0, .0085, -.028)] + [(s * x, r_, dy) for s in (-1, 1) for x, r_, dy in ((.155, .0085, .006), (.245, .0100, .004), (.345, .0080, .002), (.455, .0165, -.002), (.575, .0085, -.004), (.690, .0115, -.008), (.820, .0080, -.010))]:
        for b0 in (0, pi):
            g_ = g + b0; at = ring(.262 + .058 + .029, g_, 1.704 + float(lean(g_)) + dy); bead(TOP, at, r_, K['pearl'], 10 if r_ > .012 else 8, far=r_ > .010, sky=1.)
            if r_ > .015: tube(TOP, oval(at - unit(at * (1, 0, 1)) * .004, at * (1, 0, 1), r_ * 1.10, r_ * 1.10, n=24), .0030, K['gold'], 5, True, sky=.95, shade=1.35)
    return


def beard_line(a0, k0, layer=0., y0=1.318, spread=.60):
    """The way of a lock without its waves: from the jaw over the collar down the chest."""
    s = np.linspace(0, 1, 14); y1 = .795 + .30 * (abs(a0) / radians(52)) ** 2.5 if k0 is None else k0; y = y0 + (y1 - y0) * s ** .94; a = a0 * (1 - spread * smooth(.05, 1.0, s)); r = np.interp(y, (.78, .86, .95, 1.05, 1.14, 1.21, 1.27, 1.32), (.392, .398, .412, .424, .420, .384, .318, .270)) + layer; return a, r, y, s


def beard_words(a0, y): c = np.clip((np.degrees(a0) + 46) / 23, 0, 4); y1 = .795 + .30 * (np.abs(a0) / radians(52)) ** 2.5; return dict(extra=BEARD + c, weight=np.clip((1.318 - y) / (1.318 - y1), 0, 1))


def swing(a0, s, L, amp=1.):
    """The waves all the hair has in common: small at the jaw, wide at the ends; both sides swing away from the middle."""
    ph = 1.1 + 2.3 * np.abs(a0) + .5 * np.sin(a0 * 5); m = np.where(np.asarray(a0) >= 0, 1., -1.) * smooth(0, .10, np.abs(a0)) + .55 * (1 - smooth(0, .10, np.abs(a0))); w = smooth(.06, .55, s) * amp; k = tau * s * L / .235; return m * w * (.0165 * np.sin(k + ph) + .0060 * np.sin(k * 1.9 + ph * 2 + 1)), w * (.0100 * np.cos(k + ph + .6))


def beard_sheet():
    """The body of the beard: one combed surface, waves and locks sculpted into it, its lower edge cut into ends."""
    H, W = 680, 560; v = np.linspace(-1, 1, W)[None]; u = np.linspace(0, 1, H)[:, None]; a0 = v * radians(53); far_ = np.abs(v); y1 = .806 + .285 * far_ ** 2.5 + .012 * np.sin(v * 19); y0 = 1.336 - .010 * far_; y = y0 + (y1 - y0) * u ** .95; L = y0 - y1; a = a0 * (1 - .52 * smooth(.04, 1., u)); r = np.interp(y, (.78, .86, .95, 1.05, 1.14, 1.21, 1.27, 1.31, 1.34), (.398, .404, .418, .432, .430, .398, .336, .288, .266)); r = r - .030 * smooth(.72, 1., far_) * smooth(.0, .3, u)
    dx, dr = swing(a0, u, L); n = 8.5; warp = v * n + .55 * np.sin(u * 4.2 + v * 3) * smooth(.1, .6, u) + .35 * np.sin(u * 9 + v * 7) * smooth(.2, .8, u); cell = np.abs(np.sin(warp * pi / 1.0)) ** .62; sub = np.abs(np.sin((warp * 2.6 + .4 * np.sin(u * 7 + warp)) * pi)) ** .7; r = r + dr + (.026 * (cell - .62) + .007 * (sub - .6)) * smooth(.02, .26, u); P = ring(r, a + dx / r, y); q = outward(Part('beard', JAW, P))
    Y, X = np.meshgrid(np.arange(H), np.arange(W), indexing='ij'); X = X + 20 * (noise((H, W), (H * .35, W / 6), 3, 501) - .5) + 8 * np.sin(warp * pi * 2) * u; f = lambda A: nd.map_coordinates(A, [Y, X], order=1, mode='nearest'); fi, md, br = f(noise((H, W), (H * .5, 1.7), 2, 502)), f(noise((H, W), (H * .5, 4.6), 3, 503)), f(noise((H, W), (H * .6, 13), 2, 504)); s = np.clip(.40 * fi + .34 * md + .26 * br, 0, 1); k = np.clip(.72 * smooth(.05, .62, cell) + .28 * smooth(.1, .7, sub), 0, 1); k = 1 - (1 - k) * smooth(.03, .30, u); lo, mi, hi = WHITE; q.albedo = mix(mix(lo, mi, smooth(.24, .50, s)), hi, smooth(.48, .72, s)) * (.52 + .48 * k)[..., None]; q.relief = .0016 * (md - .5) + .0010 * (fi - .5) + .0030 * (br - .5); q.rough[:] = .55; q.give = s; q.kind = HAIR; q.under = (.50, .50, .58)
    end = .80 + .18 * (cell - .1) * (.75 + .25 * np.sin(warp * 2.1)) + .02 * (fi - .5) * 4; q.hole = np.where(u < .78, 1., np.where(u < end + .10 * (fi - .5), 1., 0.)); w = beard_words(a0, y); put(q, (26, 44), motion=SHEET, extra=np.broadcast_to(w['extra'], (H, W)), weight=np.broadcast_to(w['weight'], (H, W)), kind=HAIR, double=True)


def beard():
    K.update({f'lock{i}': lock_card(f'lock{i}', 470, 104, 40 + i, WHITE, (2, 1, 2, 3)[i], (.08, .12, .05, .10)[i]) for i in range(4)}); items.extend(K[f'lock{i}'] for i in range(4)); R = np.random.default_rng(5); lines = []; beard_sheet()
    for g in np.radians((-46, -23, 0, 23, 46)): a, r, y, s = beard_line(g, None); P = ring(r, a, y); lines.append(fit(P[:, None], 5, 1)[:, 0])
    def one(a0, layer, wide, thick, y1=None, y0=1.318, amp=1., shade=(.8, 1.05), far=False, tip=0., rows=20, near=True):
        e = .795 + .30 * (abs(a0) / radians(52)) ** 2.5 if y1 is None else y1; s = np.linspace(0, 1, 34); y = y0 + (e - y0) * s ** .95; a = a0 * (1 - .52 * smooth(.04, 1., (1.336 - y) / (1.336 - .806 - .285 * (abs(a0) / radians(53)) ** 2.5))); r = np.interp(y, (.78, .86, .95, 1.05, 1.14, 1.21, 1.27, 1.31, 1.34), (.398, .404, .418, .432, .430, .398, .336, .288, .266)) + layer * smooth(0, .16, s); S_ = np.clip((1.336 - y) / (1.336 - .800), 0, 1.1); dx, dr = swing(a0 + R.normal(0, .05), S_, .53, amp * R.uniform(.9, 1.25)); a = a + dx / r + tip * .030 / r * smooth(.72, 1, s) ** 1.3; r = r + dr + abs(tip) * .012 * smooth(.8, 1, s)
        P = ring(r, a, y); O = unit(P * (1, 0, 1) + (0, .10, 0)); yy = np.interp(np.linspace(0, 1, rows), s, y); m = beard_words(a0, yy); lock(JAW, P, lambda t: wide * min(1, t / .13 + .04) ** .8 * (.30 + .85 * sin(pi * min(1, .10 + t * .86)) ** .8) * (1 - .45 * max(0, t - .6) / .4), lambda t: thick * min(1, t / .10 + .10) * (.45 + .75 * sin(pi * min(1, .06 + t * .9))), O, K[f'lock{R.integers(4)}'], rows, 5, shade=np.linspace(shade[0], shade[1], 5), far=far, near=near, twist=lambda t: .35 * sin(t * 4 + a0 * 3), motion=SHEET, extra=float(m['extra']), weight=m['weight'])
    E = lambda a0: .795 + .30 * (abs(a0) / radians(52)) ** 2.5
    for i in range(13): a0 = radians(-50 + 8.35 * i + R.normal(0, 1.5)); one(a0, -.004, .030, .015, E(a0) - R.uniform(-.01, .035), shade=(.62, .92), y0=1.20 - R.uniform(0, .06), tip=R.uniform(-1, 1), far=i % 2 == 0)
    for i in range(11): a0 = radians(-46 + 9.2 * i + R.normal(0, 2)); one(a0, .012, .025, .015, E(a0) + R.uniform(.02, .12), shade=(.88, 1.08), y0=1.300 - R.uniform(0, .05), tip=R.uniform(-1.2, 1.2), far=i % 3 == 0)
    for i in range(8): a0 = radians(-36 + 10.3 * i + R.normal(0, 3)); one(a0, .023, .020, .013, E(a0) + R.uniform(.09, .24), shade=(.96, 1.14), y0=1.315 - R.uniform(0, .04), amp=1.1, tip=R.uniform(-1.4, 1.4))
    for i in range(18): a0 = radians(R.uniform(-52, 52)); one(a0, .018 + R.uniform(-.006, .014), .0075, .0045, E(a0) + R.uniform(-.03, .22), shade=(1.0, 1.16), y0=1.26 - R.uniform(0, .12), amp=1.4, tip=R.uniform(-2, 2), rows=15)
    # The moustache, on the upper lip: it goes up when he opens his mouth.
    lips = []
    for s in (-1, 1):
        base = [ring(.278 + .012 * min(max(i - 1, 0), 2), s * g, y) for i, (g, y) in enumerate(((.010, 1.362), (.285, 1.357), (.44, 1.352), (.64, 1.338), (.84, 1.327), (1.02, 1.334), (1.16, 1.360), (1.20, 1.396), (1.13, 1.418)))]; lips.append(np.array([base[2], base[4], base[6]]))
        for k, (dy, dr, w, th, sh, cut, g0) in enumerate(((-.012, -.006, .026, .018, (.60, .80), 7, 0), (.007, .006, .026, .019, (.92, 1.08), 9, 0), (-.014, .012, .020, .015, (.92, 1.04), 8, 1), (.016, .010, .016, .013, (1.0, 1.12), 9, 1), (-.001, .020, .013, .010, (1.05, 1.16), 9, 0), (-.022, .006, .012, .010, (.84, 1.0), 7, 2))):
            P = np.array([p + (0, dy * min(1, i + .12) * (1 - .75 * max(i - 1, 0) / 7), 0) + unit(p * (1, 0, 1)) * dr * (1 - .5 * max(i - 1, 0) / 7) for i, p in enumerate(base[:cut])])[g0:]; O = unit(P * (1, 0, 1) + (0, .25, 0)); u = np.linspace(0, 1, 17)
            lock(TOP, P, lambda t, w=w: w * min(1, t / .26 + .01) ** .85 * (.35 + .75 * sin(pi * min(1, .06 + t * .92)) ** .62) * (1 - .55 * max(0, t - .4) / .6), lambda t, th=th: th * (.25 + .9 * sin(pi * min(1, .10 + t * .85)) ** .7), O, K['lock%d' % (k % 4)], 17, 5, shade=np.linspace(*sh, 5), far=k in (1, 2), motion=SHEET, extra=float(LIP + (s > 0)), weight=np.clip((u - .15) / .85, 0, 1) ** 1.5)
        # Brows: short thick locks from the nose outwards, over the lids.
        for k, (y0, dr, g0, g1, w, sh) in enumerate(((1.580, .012, .115, .80, .020, (.80, 1.0)), (1.596, .022, .085, .74, .023, (.92, 1.08)), (1.612, .018, .125, .84, .019, (.88, 1.06)), (1.599, .033, .110, .60, .015, (1.0, 1.14)), (1.614, .026, .30, .92, .014, (.95, 1.1)), (1.588, .026, .32, .90, .014, (.95, 1.12)))):
            t = np.linspace(0, 1, 6); P = np.stack([ring(.264 + dr + .012 * sin(pi * x), s * (g0 + (g1 - g0) * x), 1.594 + (y0 - 1.594) * min(1, .10 + x / .38) + .026 * sin(pi * min(1, .10 + .80 * x)) - .040 * x ** 2.2 - .004) for x in t]); lock(TOP, P, lambda t_, w=w: w * min(1, t_ / .34 + .01) ** .85 * (1 - .50 * max(0, t_ - .4) / .6), .012, unit(P * (1, 0, 1) + (0, .45, 0)), K['lock%d' % (k % 4)], 12, 5, shade=np.linspace(*sh, 5), far=k in (1, 2), sky=.95)
        for k in range(7): x = .30 + .65 * k / 6; g = .10 + .70 * x; P = np.stack([ring(.272 + .010 * v, s * (g + dg), 1.614 + .020 * sin(pi * min(1, .1 + .8 * x)) - .034 * x ** 2.2 + dy) for v, dg, dy in ((0, 0, 0), (1, .07, .014), (1.4, .15, .018 - .010 * x), (1.0, .23, .008 - .016 * x))]); lock(TOP, P, lambda t_: .0085 * min(1, t_ / .2 + .1) ** .6 * (1 - .4 * t_), .006, unit(P * (1, 0, 1) + (0, .6, 0)), K['lock%d' % (k % 4)], 8, 4, shade=(.95, 1.14), sky=.95)
    return lines, lips


# ==== the sack
def sack():
    c = np.array((.055, .950, -.468)); ax = np.array((.262, 1, .136)); H, W = 470, 980; v = np.linspace(0, 1, H)[:, None]; u = np.linspace(0, tau, W)[None]                            # u 0: towards his back
    prof = np.array([(0, .200, .262), (.06, .235, .232), (.14, .440, .196), (.26, .715, .135), (.40, .930, .045), (.54, 1.000, -.050), (.68, .960, -.128), (.80, .800, -.182), (.90, .520, -.206), (1, .001, -.212)]); from scipy.interpolate import PchipInterpolator as pc; rr, yy = pc(prof[:, 0], prof[:, 1])(v), pc(prof[:, 0], prof[:, 2])(v); gath = np.abs(np.sin(u * 9 + .6 * np.sin(u * 3))) ** .7 - .6; lump = noise((H, W), (170, 190), 2, 401) - .5; lump = lump * (1 - np.exp(-((np.arange(W) - 0) / 60.) ** 2) - np.exp(-((np.arange(W) - W) / 60.) ** 2)); rr = rr * (1 + .115 * gath * smooth(.0, .05, v) * smooth(.62, .10, v) + .20 * lump * smooth(.15, .45, v) * smooth(1, .85, v)); P = np.stack((c[0] - ax[0] * rr * np.sin(u), c[1] + yy * np.where(yy < .2, 1.07, 1.) + .030 * lump * smooth(.3, .6, v), c[2] + ax[2] * rr * np.cos(u)), -1); back = P[..., 2] > -.338; P[..., 2] = np.where(back, -.338 + (P[..., 2] + .338) * .12, P[..., 2]); q = outward(Part('sack', BODY, P), c)
    X, Y = (P[..., 0] - c[0]), P[..., 1] - c[1]; velvet_(q, run(P, 1), Y, WINE, 121); q.shade = np.clip(1 + .30 * gath * smooth(.45, .05, v) + .5 * lump, .5, 1.3); st = Stitch(-.26, .26, -.24, .24); flake(st, (.082, .020), .080, 8, stone=True)
    volute(st, (.012, -.150), 1, .092, .150, w0=.0070, size=(.048, .0100)); volute(st, (-.012, -.150), -1, .092, .150, w0=.0070, size=(.048, .0100)); palm(st, (0, -.150), .084, .0110, n=7); st.dot((0, -.148), .0080, ruby=True)
    for x, y in ((.172, -.020), (.165, .070), (-.150, -.040), (-.165, .040), (-.120, .000), (.020, .090)): st.dot((x, y), .0052)
    sew(q, st.at(-X, Y), smooth(-.40, -.44, P[..., 2]), thread=GOLDEN); seam = np.exp(-((np.abs(X) - .205) / .0022) ** 2) * (P[..., 2] < -.45); q.relief -= .002 * seam; q.albedo *= (1 - .45 * seam)[..., None]; q.under = (.50, .30, .34); words = dict(motion=SACK, extra=float(SACK_), weight=np.clip((1.215 - P[..., 1]) / .47, 0, 1)); put(q, (18, 44), motion=SACK, weight=words['weight'], extra=np.full((H, W), float(SACK_)))
    w_ = lambda G: np.clip((1.215 - G[..., 1]) / .47, 0, 1)
    # Its mouth above the cord, open like a flower.
    H, W = 110, 620; v = np.linspace(0, 1, H)[:, None]; u = np.linspace(0, tau, W)[None]; wave = np.sin(u * 7 + .8 * np.sin(u * 2)) * .6 + .4 * np.sin(u * 11 + 1); r = .210 * (1 - v) + (.200 + .36 * v ** 1.2) + .16 * wave * v ** 1.3 - .20 * (1 - v); P = np.stack((c[0] - ax[0] * r * np.sin(u), 1.214 + .118 * v ** .9 * (1 + .16 * np.sin(u + 1)) - .018 * wave * v ** 2, c[2] + ax[0] * .74 * r * np.cos(u)), -1)[::-1]; P[..., 2] = np.where(P[..., 2] > -.375, -.375 + (P[..., 2] + .375) * .2, P[..., 2]); m = Part('mouth', BODY, P); m = outward(m, (c[0], 1.25, c[2])); velvet_(m, run(P, 1), run(P, 0), WINE, 131); m.shade = np.clip(1 + .30 * (wave * v)[::-1], .5, 1.3); top = run(P, 0); cord_line(m, top, .007, .0060, run(P, 1), thread=GOLDEN); m.under = (.50, .30, .34); put(m, (5, 40), motion=SACK, weight=np.zeros((H, W)), extra=np.full((H, W), float(SACK_)), double=True, kind=LINED)
    a = np.linspace(0, tau, 21)
    for k, y in enumerate((1.206, 1.222)): S = np.stack((c[0] - (.0560 + .004 * k) * np.sin(a), y + .005 * np.sin(a * 2 + k), c[2] + (.0390 + .003 * k) * np.cos(a)), -1); tube(BODY, S, .0105, K['cord'], 6, True, 3, up=(0, 1, 0), motion=SACK, extra=float(SACK_), weight=0.)
    kn = c * (0, 0, 0) + np.array((c[0] - .010, 1.210, c[2] - .050)); Piece(BODY, lathe([(.0001, .021), (.017, .015), (.022, 0), (.017, -.015), (.0001, -.021)], kn, (1, .2, 0), 10), K['cord'], out=kn, far=True, motion=SACK, extra=float(SACK_), weight=0.)
    lines = []
    for k, (dx, y1, half) in enumerate(((.022, .925, .030), (.088, .905, .030))):
        P0 = kn + (dx * .3, -.004, -.008); P = np.array([P0, P0 + (dx * .5, -.060, -.050), P0 + (dx, -.135, -.088), P0 + (dx, y1 - P0[1], -.098)]); lines.append(P); S = spline(P[:3], 9); nrm = lambda G, a=P0[1], b=y1: np.clip((a - G[..., 1]) / (a - b), 0, 1); tube(BODY, S, .0092, K['cord'], 5, False, 2, up=(1, 0, 0), motion=SACK, extra=float(SACKT + k), weight=np.clip((P0[1] - S[:, 1]) / (P0[1] - y1), 0, 1)); tassel(BODY, P[2] + (0, .004, 0), (0, -1, -.05), P[2][1] - y1, half, 'cord', 10, words=lambda G, k=k, f=nrm: dict(extra=float(SACKT + k), weight=f(G)), motion=SACK)
    # The rope over his back to the belt. Its weight runs along it: with the sack on the floor it hangs down the sack's side (Frost.cginc).
    S = spline(np.array([kn + (-.030, .006, .012), ring(.420, radians(188), 1.160), ring(.362, radians(203), 1.060), ring(.352, radians(222), .960), ring(.360, radians(243), .868)]), 17); tube(BODY, S, .0125, K['cord'], 6, False, 3, up=(0, 1, 0), far=True, motion=ROPE, weight=np.linspace(0, 1, 17))
    return [np.array([(c[0], y, c[2]) for y in (1.215, .985, .745)])], lines


# ==== the staff
STAND = np.array((.492, 0, .262))


def staff():
    m = dict(motion=STAFF); at = lambda y: STAND + (0, y, 0); U = (0, 1., 0); n = 8
    # Shaft: cut ice in lengths, a silver net round it, turned knobs between.
    cuts = ((.122, .505, .0215, .0205), (.548, .905, .0200, .0190), (.945, 1.225, .0185, .0195))
    for k, (a, b, r0, r1) in enumerate(cuts):
        t = np.linspace(0, 1, 6); G = np.stack([lathe([(r0 + (r1 - r0) * x + .0012 * (i % 2), a + (b - a) * x)], at(0), U, 8, a0=.39 * (i % 2))[0] for i, x in enumerate(t)]); Piece('Body Top', G, K['ice'], kind=ICE, flat=True, heat=.8, out=at((a + b) / 2), far=True, uv=(0, 0, 1, 1), **m)
        for turn in (1, -1):
            for o in (0, pi): g = np.linspace(0, 1, 28); an = o + turn * g * (b - a) / .150 * tau * .5; rr = r0 + (r1 - r0) * g + .0022; S = np.stack((STAND[0] + rr * np.cos(an), a + (b - a) * g, STAND[2] + rr * np.sin(an)), 1); tube('Body Top', S, .0021, K['silver'], 4, False, 1, up=(0, 1, 0), shade=1.4, sky=1., **m)
    def turned(y, prof): Piece('Body Top', lathe([(r, y + h) for r, h in prof], at(0), U, 14), K['silver'], out=at(y), far=True, shade=1.12, sky=.97, **m)
    knob = [(.0215, -.026), (.0285, -.022), (.0285, -.017), (.0235, -.013), (.0310, -.005), (.0325, .002), (.0290, .010), (.0225, .014), (.0265, .018), (.0265, .023), (.0205, .027)]
    turned(.526, knob); turned(.925, knob); turned(.104, [(.0100, -.022), (.0215, -.018), (.0300, -.008), (.0310, .002), (.0240, .010), (.0265, .016), (.0225, .022)])
    crystal('Body Top', at(.092), (0, -1, 0), .092, .0245, sides=6, waist=.26, flatten=1., foot=0., **m); crystal('Body Top', at(1.262), (0, -1, 0), .044, .0300, sides=8, waist=.4, flatten=1., **m); crystal('Body Top', at(1.236), (0, 1, 0), .060, .0300, sides=8, waist=.4, flatten=1., **m)
    turned(1.330, [(.0205, -.058), (.0300, -.050), (.0300, -.043), (.0230, -.036), (.0250, -.022), (.0390, -.008), (.0425, .003), (.0370, .016), (.0250, .024), (.0230, .034), (.0330, .044), (.0360, .052), (.0300, .060), (.0200, .062)])
    for i in range(10): a = tau * i / 10; p = at(1.333) + .0420 * np.array((cos(a), 0, sin(a))); bead('Body Top', p, .0060, K['pearl' if i % 2 else 'aqua'], 6, **m)
    # The star: long and short points round a pearl, one before the other, and a few towards the eye.
    c = at(1.545); f = np.array((0, 0, 1.))
    for i in range(12):
        a = tau * i / 12 + pi / 2; d = np.array((cos(a), sin(a), 0)); long = (.205 if i == 0 else .150 if i == 6 else .172) if i % 3 == 0 else .128; crystal('Body Top', c + d * .012, d + f * .02, long, .0230 if i % 3 == 0 else .0185, side=f, waist=.36, flatten=.62, **m)
    for i in range(12): a = tau * (i + .5) / 12 + pi / 2; d = np.array((cos(a), sin(a), 0)); [crystal('Body Top', c + d * .010 + f * e * .010, d + f * e * .42, .082, .0135, side=f, waist=.36, flatten=.7, far=False, **m) for e in (-1, 1)]
    for e in (-1, 1):
        for i in range(6): a = tau * i / 6 + .3; d = np.array((cos(a), sin(a), 0)); crystal('Body Top', c + f * e * .012, d * .55 + f * e, .060, .0130, side=(0, 1, 0), waist=.36, flatten=.8, far=False, **m)
        bead('Body Top', c + f * e * .046, .0185, K['pearl'], 10, far=True, sky=1., **m); tube('Body Top', oval(c + f * e * .041, f * e, .0190, .0190, n=24), .0036, K['gold'], 5, True, sky=1., shade=1.35, **m)


def build(rig_path, work, out, tex, only=None):
    work = Path(work); work.mkdir(parents=True, exist_ok=True); on = lambda n: not only or n in only; stone_cards(); skirt_cards(); fur_cards(); brocade(); say('cards'); Z_ = None if on('coat') else skirt_cloth(work); two = skirt(work) if on('coat') else [Z_[:, :Z_.shape[1] // 2 + 1], Z_[:, Z_.shape[1] // 2:][:, ::-1]]; empty = np.array([(0, .8, .4), (0, .7, .4), (0, .6, .4)]); tas, bl, lip, sl, st_ = [empty] * 2, [empty] * 5, [empty] * 2, [empty], [empty] * 2
    if on('coat'): furs(); collar(); bodice(); tas = belt(); say('coat')
    if on('limbs'): sleeves(); boots(); say('sleeves, boots')
    if on('head'): hat(); bl, lip = beard(); say('head', len(pieces))
    if on('sack'): sl, st_ = sack(); say('sack')
    if on('staff'): staff(); say('staff')
    L = []
    for k, Z in enumerate(two):
        for i in range(COLS): c = fit(Z, np.linspace(0, 1, ROWS_), np.array([i / (COLS - 1)]))[:, 0]; L.append(dict(at=line_words(c), side=k * COLS + i + 1 if i < COLS - 1 else -1, on='body', stiff=1.5, weight=1.7, damp=1.25, wind=.75, thick=.030, open=.10, sits=1, limp=.5))
    for i, c in enumerate(bl): L.append(dict(at=line_words(c), side=BEARD + i + 1 if i < 4 else -1, on='jaw', stiff=1.05, weight=.9, damp=.95, wind=.7, thick=.055, limp=.7))
    for c in lip: L.append(dict(at=line_words(c), side=-1, on='head', stiff=3.2, weight=.5, damp=.9, wind=.5, thick=.004))
    for c in tas: L.append(dict(at=line_words(c), side=-1, on='body', stiff=.35, weight=1.3, damp=.70, wind=.25, thick=.040, limp=.8))
    for c in sl: L.append(dict(at=line_words(c), side=-1, on='body', stiff=1.9, weight=2.6, damp=1.0, wind=.15, thick=.020, limp=.3))
    for c in st_: L.append(dict(at=line_words(c), side=-1, on='body', stiff=.35, weight=1.2, damp=.80, wind=.25, thick=.015, limp=.8))
    assert len(L) <= 32 and sum(len(c['at']) for c in L) <= 160; finish(rig_path, out, tex, NUMBER, L, dict(staff=[round(float(v), 4) for v in STAND], star=[round(float(v), 4) for v in STAND + (0, 1.545, 0)]))


if __name__ == '__main__': build(sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5].split(',') if len(sys.argv) > 5 else None)
