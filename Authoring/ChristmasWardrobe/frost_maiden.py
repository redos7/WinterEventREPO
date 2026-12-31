"""Снегурочка, all of her: a flared coat of ice-blue velvet, a kokoshnik with filigree, pearls and cut crystals, a long plait over
her left shoulder, a muff before her. Against the drawing frost-skins/concept.png.
python frost_maiden.py rig.json work-dir out-dir tex-dir   -> suit7.bin and suit7_*.png. No Blender. Tools: frost_tools.py, frost_moroz.py."""
from frost_tools import *
import frost_moroz as fm
from frost_moroz import BODY, TOP, JAW, HALF, hang, falls, sm, felt, stars
from cloth import Sheet, settle
NUMBER = 7
fm.COLS, fm.ROWS_ = COLS, ROWS_ = 7, 4
WAIST, HEM = .866, .335
PLAIT, BOW, EAR, WISP = 14, 15, 17, 19                          # which chain is whose: 14 the plait, 15 16 ends of the bow, 17 18 earrings, 19 20 loose hair
SMOOTH = 6                                                      # leather, satin, enamel
C0, R0 = np.array((0., 1.475, 0.)), .2585


# ==== the coat
def skirt_rest(M, N):
    p, t = np.linspace(0, 1, N), np.linspace(0, 1, M)[:, None]; e = radians(1.2) + radians(3.6) * t; A = e + p * (tau - 2 * e); f = np.abs(np.arctan2(np.sin(A), np.cos(A))); arm = np.exp(-((f - radians(88)) / .42) ** 4)
    y = WAIST + (HEM - WAIST) * t; r = .312 + (.520 - .312) * t ** 1.04 + .010 * np.clip(-np.cos(A), 0, 1) * t; r = r - .034 * arm * np.exp(-((y - .68) / .11) ** 2)
    # Cut in gores: broad flutes that begin at the waist, one to a panel, not all alike.
    q = A + .10 * np.sin(A * 2 + 1.9) + .05 * np.sin(A * 5 + .6); c = np.cos((np.arctan2(np.sin(q - pi), np.cos(q - pi))) * 10); flute = np.sign(c) * np.abs(c) ** .70; calm = .40 + .60 * sm(.30, .80, f) * (1 - .62 * sm(2.50, 2.92, f)); w = .056 * flute * sm(.02, 1., t) ** .80 * calm + .010 * np.cos(q * 21 + 1) * sm(.05, .5, t) * (1 - .6 * sm(.5, 1, t)) * calm + .008 * np.cos(q * 3 + 1) * t
    return ring(r + w, A, y), A


def least(a, y): return np.interp(y, (.0, .30, .60, .72, 1.3), (.31, .315, .312, .306, .300))


def over(P, old, off, w):
    """As his (frost_moroz.py), but her waist is as narrow as the robot's trunk allows."""
    free = w > 0; d = np.hypot(P[..., 0], P[..., 2]) + 1e-9; r = least(0, P[..., 1]) + off * .6; hit = (d < r) & free; k = (r / d)[hit]; P[..., 0][hit] *= k; P[..., 2][hit] *= k; P[hit] = P[hit] * .7 + old[hit] * .3


def skirt_cloth(work):
    f = Path(work) / 'maiden_skirt4.npz'
    if f.exists(): return np.load(f)['P']
    P, A = skirt_rest(23, 169); along, across = np.linalg.norm(np.diff(P, axis=0), axis=2), np.linalg.norm(np.diff(P, axis=1), axis=2); pin = np.zeros(P.shape[:2]); pin[0] = 1; pin[-1] = .6
    s = Sheet(P, along * 1.005, across * 1.010, pin, bend=.20, shear=.30, damp=.970, thick=.010); settle(s, over, .7, n=4, log='skirt'); s = s.finer(); s.bend = .24; s.goal = s.P.copy(); settle(s, over, .25, h=1 / 300, n=4, log='finer'); Z = flare(s.P); np.savez_compressed(f, P=Z); return Z


def flare(Z):
    """The folds as they fell, the width and the height as they were cut: narrow at the belt, in a straight line out to the hem. (Left to itself the cloth sinks in to a barrel.)"""
    t = np.linspace(0, 1, len(Z))[:, None]; r, a = np.hypot(Z[..., 0], Z[..., 2]), np.arctan2(Z[..., 0], Z[..., 2]); m = r.mean(1, keepdims=True); side = np.exp(-((np.abs(a) - radians(88)) / .42) ** 4)
    r = (.312 + (.472 - .312) * t ** 1.06) + (r - m) * (1 + .25 * t) - .020 * side * np.exp(-((t - .35) / .20) ** 2); y = WAIST + (.316 - WAIST) * t + (Z[..., 1] - Z[..., 1].mean(1, keepdims=True)); return ring(np.maximum(r, least(0, y) + .006), a, y)


def front_work():
    """X from the front edge outwards, Y over the hem of the cloth."""
    st = Stitch(0, .92, .02, .58); acanthus(st, [(.098, .150), (.112, .200), (.092, .262), (.108, .330), (.092, .400), (.104, .470)], 11, w0=.0050, w1=.0028, roll=(.014, 1.2), size=(.044, .0100), first=.12)
    volute(st, (.092, .108), 1, .150, .200, w0=.0084); volute(st, (.460, .108), -1, .140, .130, w0=.0080, second=False); palm(st, (.460, .110), .120, .0130); volute(st, (.460, .108), 1, .140, .130, w0=.0080, second=False); palm(st, (.735, .110), .100, .0115); volute(st, (.735, .108), -1, .118, .100, w0=.0070, second=False); volute(st, (.735, .108), 1, .118, .100, w0=.0070, second=False)
    flake(st, (.205, .345), .068, 8, stone=True); flake(st, (.460, .300), .046, 8, stone=True); flake(st, (.330, .420), .032, 6, stone=False); flake(st, (.735, .285), .038, 6, stone=False); flake(st, (.590, .355), .030, 6, stone=False)
    stars(st, ((.150, .275, .009), (.290, .300, .010), (.390, .360, .009), (.540, .280, .008), (.170, .450, .009), (.250, .490, .008), (.420, .480, .009), (.650, .420, .008), (.810, .330, .009))); return st


def back_work():
    """X from the middle of the back."""
    st = Stitch(-.02, .56, .02, .58); flake(st, (0, .370), .088, 8, stone=True); palm(st, (0, .112), .150, .0165, n=9, spread=1.2); volute(st, (.016, .108), 1, .150, .160, w0=.0088); volute(st, (.420, .108), -1, .132, .118, w0=.0078, second=False); palm(st, (.420, .110), .108, .0120); volute(st, (.420, .108), 1, .132, .110, w0=.0078, second=False)
    flake(st, (.205, .345), .040, 8, stone=True); flake(st, (.420, .290), .042, 8, stone=True); stars(st, ((.112, .320, .009), (.140, .440, .009), (.300, .400, .009), (.080, .490, .008), (.270, .290, .008), (.360, .470, .008), (.500, .360, .008))); return st


def skirt(work):
    Z = skirt_cloth(work); say('skirt hung'); mid = Z.shape[1] // 2; two = [Z[:, :mid + 1], Z[:, mid:][:, ::-1]]; H, W = 560, 1960; first = None
    for k, C in enumerate(two):
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C[int(len(C) * .72)], axis=0), axis=1))]; p0 = np.linspace(0, 1, len(s)); e = s[-1] - s; want = np.where(s < .55, .00070, np.where(e < .48, .00072, .00105)); want = nd.gaussian_filter1d(want, 4, mode='nearest'); c = np.r_[0, np.cumsum(np.diff(s) / ((want[1:] + want[:-1]) / 2))]
        if k == 0: cols = np.interp(np.linspace(0, c[-1], W), c, p0); say('skirt texel', round(c[-1] / W, 2), 'half round', round(s[-1], 2))
        P = fit(C, H, cols); sh = fit(folds(np.stack([blur(C[..., i_], (4, 2)) for i_ in range(3)], -1), 5)[..., None], H, cols)[..., 0]; q = outward(Part('skirt' + 'ab'[k], BODY, P)); t = np.linspace(0, 1, H)[:, None] * np.ones((1, W)); q.shade = np.clip(sh, .30, 1.45); words_ = dict(motion=SHEET, kind=LINED, weight=t, extra=cols[None] * np.ones((H, 1)) * (COLS - 1) + k * COLS, double=True)
        if k == 0:
            X = nd.gaussian_filter(run(P, 1), (20, 0), mode='nearest'); Xb = X[:, -1:] - X; low = run(P, 0); low = nd.gaussian_filter1d(low[-1:] - low, 30, axis=1, mode='nearest'); velvet_(q, X[int(H * .75)][None] * np.ones((H, 1)), low, PALEBLUE, 203, worn=.55, vein=.15); q.under = (.42, .52, .70)
            F, B = kept(work, 'maiden_front', front_work, flake, acanthus, volute, palm, stars), kept(work, 'maiden_back', back_work, flake, acanthus, volute, palm, stars); say('needlework'); sew(q, F.at(X, low), 1 - smooth(.80, .82, X)); sew(q, B.at(Xb, low), smooth(.50, .49, Xb) * 1.)
            cord_line(q, X, .0660, .0040, low); pearls_line(q, X, .0745, .0030, low); cord_line(q, low, .0860, .0036, X); pearls_line(q, low, .0945, .0028, X)
            for at in (.262, .524, .786, 1.048): seam = np.exp(-((X - at * X[:, -1:] / 1.31) / .0016) ** 2) * smooth(.12, .2, low); q.relief -= .0016 * seam; q.albedo *= (1 - .30 * seam)[..., None]
            q.hole = np.ones((H, W)); put(q, (12, 108), **words_); first = q
        else: q.same = first; q.relief = first.relief; put(q, (12, 108), **words_)
        HALF.append(dict(Z=C, tree=fm.cKDTree(C[::2].reshape(-1, 3)), p=np.broadcast_to(p0[None], C.shape[:2])[::2].ravel(), t=np.broadcast_to(np.linspace(0, 1, len(C))[:, None], C.shape[:2])[::2].ravel()))
    C = two[0]; G = fit(C, 8, np.linspace(1, .955, 3)); G = G - unit(G * (1, 0, 1)) * .012; Piece(BODY, G, first, uv=(.62, .35, .66, .55), kind=LINED, shade=.7, out=(0, .5, 0), motion=SHEET, extra=np.full((8, 3), 13.), weight=np.linspace(0, 1, 8)[:, None] * np.ones((1, 3)), far=False); return two


def furs():
    for k in (0, 1):
        C = HALF[k]['Z']; E = fit(C, np.array((.93, .97)), 400)[1]; a_ = np.unwrap(np.arctan2(E[:, 0], E[:, 2])); r_ = np.hypot(E[:, 0], E[:, 2]); r_ = .40 * r_ + .60 * nd.gaussian_filter1d(r_, 16, mode='nearest') + .012; y_ = nd.gaussian_filter1d(E[:, 1], 14, mode='nearest') - .008; g = np.linspace(0, 1, 400)
        def hem(u, f, a_=a_, r_=r_, y_=y_, to=np.sign(a_[-1] - a_[0])): a, r = np.interp(u, g, a_) + to * .030 * smooth(.975, 1., u), np.interp(u, g, r_); b = 1 + .06 * np.sin(a * 12 + 2 * np.sin(a * 3)) + .04 * np.sin(a * 21 + f * 2); e = np.sqrt(np.clip(u / .014, .05, 1)); return ring(r + np.cos(f) * .040 * b * e - np.sin(f) * .010, a, np.interp(u, g, y_) + np.sin(f) * .054 * b * e)
        fur_roll(BODY, hem, 41, 10, 240, .036, .021, (-1.6, 2.1), falls(), hang(k), cells=(42, 5), span=(2.35, -2.25), hair=.040, seed=k)
        E = fit(C, np.linspace(.0, .92, 110), np.array((.022, .040)))[:, 0]; E = np.stack([nd.gaussian_filter1d(E[:, i], 5) for i in range(3)], 1); n_ = unit(E * (1, 0, 1)); s_ = np.cross((0, 1., 0), n_)
        def strip(u, f, E=E, n_=n_, s_=s_): i = np.clip(u, 0, 1) * 109; h = lambda V: np.stack([np.interp(i, np.arange(110), V[:, j]) for j in range(3)], 1); w = .0235 + .002 * np.sin(u * 23 + f); return h(E) + h(s_) * (np.cos(f) * w)[:, None] + h(n_) * (np.sin(f) * .017 + .006)[:, None]
        fur_roll(BODY, strip, 13, 6, 46, .026, .015, (.1, pi - .1), lambda q, nn, du, da, u0, a, R: du - da * np.sin(a) * .8 + np.cross(du, nn) * R.normal(0, .25), hang(k), flat=True, cells=(12, 3), span=(pi + .5, -.5), hair=.024, layers=5, seed=5 + k, skip=lambda q: q[1] < .40)


def collar():
    g0 = radians(7)
    def at(u, f):
        g = g0 + (tau - 2 * g0) * u; c = np.cos(g); back, front = np.clip(-c, 0, 1), np.clip(c, 0, 1); full = smooth(-.10, .45, np.minimum(u, 1 - u) * (tau - 2 * g0)); side = 1 - np.abs(c); r = .338 + .012 * side; y = 1.182 + .010 * side - .006 * back + .002 * front; hr, hy = .031 + .024 * full + .004 * side, .038 + .026 * full + .006 * side; b = 1 + .05 * np.sin(g * 6 + 1.3 * np.sin(g * 2) + f) + .035 * np.sin(g * 13 + 2 * f); o, v = np.cos(f) * hr * b, np.sin(f) * hy * b; return ring(r + o - v * .30, g, y + v - o * .22)
    fur_roll(BODY, at, 41, 10, 380, .040, .023, (-1.9, 2.4), falls(), None, cells=(46, 7), span=(2.85, -2.15), hair=.046, seed=9)
    # Both ends are closed: a round tip of the same fur on each, and the two meet over the brooch (the open rolls let one look into them).
    for k, (u0, m) in enumerate(((0., 1), (1., -1))):
        c0 = at(np.full(24, u0), np.linspace(0, tau, 24, endpoint=False)).mean(0); way = unit(np.cross((0, 1., 0), c0 * (1, 0, 1))) * -m
        def tip(u, f, u0=u0, c0=c0, way=way): v = np.clip(u, 0, 1); e = np.sqrt(np.clip(1 - np.clip(v * 1.45 - .45, 0, 1) ** 2, .004, 1)); return c0 + (at(np.full(np.shape(v), u0), f) - c0) * e[..., None] + way * (-.014 + .036 * v)[..., None]
        fur_roll(BODY, tip, 9, 8, 26, .032, .019, (-1.9, 2.4), falls(), None, cells=(5, 6), span=(pi, -pi), hair=.030, seed=70 + k)


GIRTH = (.84, .88, .95, 1.04, 1.12, 1.17, 1.212), (.306, .304, .309, .322, .316, .300, .276)


def bodice():
    H, W = 380, 640; a = np.linspace(0, pi, W)[None]; y = np.linspace(1.212, .846, H)[:, None]; r = np.interp(y, GIRTH[0], GIRTH[1]); wr = .0028 * np.sin((y - .30 * a) * 52 + 2 * np.sin(a * 3)) * np.exp(-((a - 1.35) / .45) ** 2) * smooth(1.18, 1.05, y) + .0022 * np.sin(a * 21 + 2 * np.sin(y * 17)) * smooth(.93, .86, y)
    P = ring(r + wr, a, y); q = outward(Part('bodicea', BODY, P)); X, Y = a * .318 * np.ones((H, 1)), (y - .846) * np.ones((1, W)); velvet_(q, X, Y, PALEBLUE, 221, worn=.62, vein=.25); q.under = (.42, .52, .70); q.shade = np.clip(folds(P, 8, .5), .5, 1.3); L = pi * .318
    # Her seams follow the figure; the back has a flower of frost at the waist and a snowflake over it.
    for x0, bend in ((.150, .035), (L - .135, -.030)): sx = np.exp(-((X - x0 - bend * (Y / .36) ** 2) / .0015) ** 2); q.relief -= .0018 * sx; q.albedo *= (1 - .32 * sx)[..., None]
    st = Stitch(0, L + .02, 0, .38); m = lambda x: L - x; flake(st, (L, .205), .066, 8, stone=True); acanthus(st, [(m(.004), .070), (m(.060), .082), (m(.120), .066), (m(.175), .080)], 7, roll=(.018, -1.2), size=(.054, .0120)); acanthus(st, [(m(.004), .066), (m(.050), .046), (m(.095), .032)], 3, roll=(.014, 1.2), size=(.042, .010)); st.sprig((L, .080), pi / 2, .060, .014, bend=0); st.sprig((L, .060), -pi / 2, .056, .014, bend=0); st.dot((L, .068), .010, ruby=True)
    acanthus(st, [(.062, .040), (.078, .085), (.066, .125), (.074, .165)], 6, w0=.0044, w1=.0026, roll=(.012, -1.2), size=(.036, .0088)); acanthus(st, [(.064, .200), (.080, .245), (.070, .290)], 5, w0=.0040, w1=.0024, roll=(.011, -1.2), size=(.032, .0080)); stars(st, ((.200, .110, .009), (.240, .210, .009), (.190, .270, .008), (.300, .150, .008))); flake(st, (.262, .070), .024, 6, stone=False)
    sew(q, st.at(X, Y)); cord_line(q, X, .0335, .0042, Y); pearls_line(q, X, .0245, .0032, Y); cord_line(q, Y, .012, .0044, X); put(q, (11, 40)); z = Part('bodiceb', BODY, P * (-1, 1, 1), flip=not q.flip); z.same = q; z.relief = q.relief; z.shade = q.shade; put(z, (11, 40))
    a = np.linspace(0, tau, 41); tube(BODY, np.stack((.3165 * np.sin(a), np.full(41, .860), .3165 * np.cos(a)), 1), .0078, K['silk'], 6, True, 6, up=(0, 1, 0), far=True, sky=.95, shade=1.1)
    # Frogs of silver cord with a stone between two rings, and the brooch at her neck.
    U = np.array((0, 1., 0))
    for y0, w in ((1.062, .074), (.994, .078), (.926, .080)):
        r_ = float(np.interp(y0, *GIRTH)) + .007; at = lambda x, y, z=0.: ring(r_ + z, x / r_, y0 + y)
        for s in (-1, 1): tube(BODY, np.stack([at(s * w + .0165 * cos(t), .0165 * sin(t)) for t in np.linspace(0, tau, 15)]), .0042, K['silver'], 5, True, sky=1., shade=1.2); bead(BODY, at(s * w, 0, .002), .0070, K['aqua'], 8, sky=1.); [bead(BODY, at(s * (w + .0245 * cos(t)), .0245 * sin(t)), .0038, K['pearl'], 6, sky=1.) for t in (-.9, 0, .9)]
        for e in (-1, 1): tube(BODY, np.stack([at(x, e * (.0052 + .0050 * abs(x / w) ** 2), .003 - .004 * abs(x / w)) for x in np.linspace(-w + .014, w - .014, 9)]), .0036, K['silver'], 5, False, sky=1., shade=1.2, far=e > 0)
        gem(BODY, at(0, 0, .008), (0, 0, 1), .0115, .0115, .008, K['aqua'], n=8, rank=.3)
    at = ring(.402, 0, 1.140); o = unit(np.array((0, .10, 1.))); tube(BODY, oval(at, o, .0235, .0315, n=18), .0050, K['silver'], 5, True, sky=1., shade=1.2); gem(BODY, at + o * .002, o, .0205, .0285, .014, K['sapphire'], n=10, rank=.1); Piece(BODY, lathe([(.0001, -.010), (.026, -.008)], at, o, 12, oval=(1, 1.3)), K['silver'], out=at + o, shade=.6)
    for i in range(14): t = tau * i / 14; bead(BODY, at + np.array((sin(t) * .0310, cos(t) * .0390, -.001)), .0046, K['pearl'], 6, sky=1.)


def sleeves():
    first = {}
    for s, n in ((1, 'Arm Right'), (-1, 'Arm Left')):
        F = limb(s); H, W = 330, 540; t = np.linspace(0, 1, H)[:, None]; a = np.linspace(0, tau, W)[None]; y = .062 - .432 * t; r = np.interp(t, (0, .05, .16, .45, .72, 1), (.038, .070, .088, .094, .098, .102)); ph = a + .5 * np.sin(y * 14); r = r + smooth(.10, .5, t) * smooth(.86, .70, t) * (.0055 * np.sin(ph * 4 + 6 * y) + .004 * np.sin(ph * 7 - 11 * y + 1)) + .0045 * np.sin(y * 56 + 2.2 * np.sin(a * 2 + 1) + a) * smooth(.30, .55, t) * smooth(.86, .74, t)
        P = F(r * s * np.cos(a), y * np.ones_like(a), r * np.sin(a)); q = Part('sleeve' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if not first:
            X = np.arctan2(np.sin(a), np.cos(a)) * .098 * np.ones((H, 1)); Y = (y + .37) * np.ones((1, W)); velvet_(q, X, Y, PALEBLUE, 251, worn=.62, vein=.25); q.under = (.42, .52, .70); st = Stitch(-.35, .35, 0, .43); flake(st, (0, .300), .046, 8, stone=True); acanthus(st, [(.0, .215), (.035, .205), (.066, .222)], 3, w0=.0040, roll=(.012, 1.2), size=(.034, .0085)); acanthus(st, [(.0, .215), (-.035, .205), (-.066, .222)], 3, w0=.0040, roll=(.012, -1.2), size=(.034, .0085)); stars(st, ((.09, .290, .009), (-.09, .290, .009), (.17, .250, .008), (-.17, .250, .008), (.05, .165, .007), (-.05, .165, .007), (.24, .200, .009), (-.24, .200, .009)))
            for i in range(-3, 4):
                st.sprig((i * .098, .064), pi / 2, .024, .0075, bend=0); st.sprig((i * .098, .064), -pi / 2, .024, .0075, bend=0); [st.scroll((i * .098 + e * .024, .064), .012, (0 if e > 0 else pi), 1.15 * e, .0030, .0020) for e in (-1, 1)]; st.dot((i * .098, .064), .0062, ruby=True)
            sew(q, st.at(X, Y)); cord_line(q, Y, .096, .0046, X); cord_line(q, Y, .031, .0046, X); pearls_line(q, Y, .1055, .0036, X); w_ = r - blur(r * np.ones((1, W)), 16); q.shade = np.clip(1 + 40 * w_, .5, 1.25); put(q, (12, 18)); first['q'] = q
        else: q.same = first['q']; q.relief = first['q'].relief; q.shade = first['q'].shade; put(q, (12, 18))
        ax = F(0, 1, 0) - F(0, 0, 0)
        def cuff(u, f, F=F, s=s): g = tau * u; b = 1 + .06 * np.sin(g * 4 + f) + .04 * np.sin(g * 7 + 2 * f); R_ = .1010 + np.cos(f) * .042 * b; return F(R_ * s * np.cos(g), -.412 + np.sin(f) * .056 * b, R_ * np.sin(g))
        fur_roll(n, cuff, 17, 8, 130, .036, .021, (-1.9, 1.9), lambda q, nn, du, da, u0, a, R, ax=ax: -ax + nn * .1 + du * R.normal(0, .30), None, cells=(22, 6), span=(2.4, -2.4), hair=.044, seed=20 + s); fm.mitten(n, F, s, first)


def boots():
    """White leather to over the ankle, a heel, a band of stones, a silver flower in front; white tights above."""
    first = {}; prof = np.array([(.262, .0790, .0790, -.004), (.250, .0800, .0800, -.004), (.236, .0765, .0765, -.004), (.170, .0670, .0690, -.003), (.118, .0600, .0660, .001), (.088, .0590, .0800, .012), (.064, .0610, .1020, .028), (.040, .0620, .1180, .039), (.022, .0610, .1240, .043), (.012, .0590, .1220, .043), (.0, .0560, .1180, .042)]); d = np.r_[0, np.cumsum(np.hypot(np.diff(prof[:, 0]), np.diff(prof[:, 2] + prof[:, 3])) + 1e-3)]; d /= d[-1]
    for s, n in ((1, 'Leg Right'), (-1, 'Leg Left')):
        H, W = 380, 320; x0 = s * .1292; t = np.linspace(0, 1, H); a = np.linspace(-pi, pi, W)[None]; I = [nd.gaussian_filter1d(np.interp(t, d, prof[:, i]), 7, mode='nearest')[:, None] for i in range(4)]; arch = .024 * np.exp(-((np.clip(-np.cos(a), -1, 1) - .15) / .38) ** 2) * smooth(.045, .0, I[0]); P = np.stack((x0 + s * I[1] * np.sin(a) * (1 - .10 * np.clip(-np.cos(a), 0, 1) * smooth(.08, .03, I[0])), I[0] + arch, I[3] + I[2] * np.cos(a) * np.where(np.cos(a) < 0, 1 - .12 * smooth(.12, .05, I[0]), 1)), -1); q = Part('boot' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if not first:
            y = I[0] * np.ones_like(a); X = a * .072 * np.ones((H, 1)); m, f = noise((H, W), 40, 4, 281), noise((H, W), 3, 3, 282); crease = np.sin(y * 170 + 2.2 * np.sin(a * 2) + 5 * m) * smooth(.155, .11, y) * smooth(.060, .085, y); q.albedo = mix(lin('#cfc9c8'), lin('#fbf8f5'), np.clip(.55 + .6 * (m - .5) + .2 * (f - .5), 0, 1)); q.relief = .0012 * crease + .00025 * (f - .5); q.rough = .26 + .14 * f; q.give[:] = .1; st = Stitch(-.13, .13, .03, .26, .0006); flake(st, (.004, .170), .044, 8, stone=True); acanthus(st, [(.004, .118), (-.014, .098), (-.034, .092)], 2, w0=.0028, w1=.0018, roll=(.008, 1.1), size=(.024, .0060)); acanthus(st, [(.004, .118), (.022, .098), (.042, .092)], 2, w0=.0028, w1=.0018, roll=(.008, -1.1), size=(.024, .0060)); st.dot((.004, .112), .005, ruby=True); sew(q, st.at(X, y), deep=.35); sew(q, st.at(X - .226 * np.sign(X), y), deep=.35)
            cord_line(q, y, .238, .0032, X); pearls_line(q, y, .230, .0030, X); sole = smooth(.016, .012, y); q.albedo = mix(q.albedo, lin('#b9b0ac'), sole); q.relief += .0018 * np.exp(-((y - .018) / .002) ** 2); zip_ = np.exp(-((np.abs(X) - .110) / .0010) ** 2) * smooth(.05, .09, y); q.relief -= .0012 * zip_; q.kind = SMOOTH; put(q, (15, 16), kind=SMOOTH); first['q'] = q
        else: q.same = first['q']; q.relief = first['q'].relief; q.kind = SMOOTH; put(q, (15, 16), kind=SMOOTH)
        b = np.linspace(0, tau, 11); heel = np.stack([np.stack((x0 + r * np.sin(b), np.full(11, y), z + r * .92 * np.cos(b)), 1) for y, r, z in ((.046, .040, -.046), (.020, .032, -.050), (.0015, .031, -.052), (.0010, .0005, -.052))]); Piece(n, heel, first['q'], uv=(.36, .012, .44, .040), kind=SMOOTH, out=(x0, .02, -.05), far=True, sky=.9)
        G = np.stack([np.stack((x0 + r * np.sin(b), np.full(11, y), r * np.cos(b)), 1) for y, r in ((.585, .1070), (.440, .0965), (.330, .0815), (.245, .0700))]); Piece(n, G, K['knit'], out=(x0, .4, 0), far=True, kind=SMOOTH, sky=.95)


# ==== the muff
MUFF_AT = np.array((0., .802, .418))


def muff():
    m = dict(motion=MUFF); first_piece = len(pieces)
    def at(u, f): x = (u - .5) * .430; e = np.sqrt(np.clip(1 - np.abs(2 * u - 1) ** 5, .10, 1)); b = 1 + .05 * np.sin(u * 17 + f * 2) + .035 * np.sin(f * 5 + u * 9); return np.stack((x, MUFF_AT[1] + np.sin(f) * .100 * e * b - .010 * np.cos(2 * u * pi), MUFF_AT[2] + np.cos(f) * .086 * e * b), -1)
    fur_roll(BODY, at, 25, 8, 260, .040, .023, (-3.1, 3.1), lambda q, nn, du, da, u0, a, R: np.array((0, -1., 0)) * (.5 if nn[1] > .7 else 1) + du * R.normal(0, .3) + nn * .1, None, cells=(24, 14), span=(pi, -pi), hair=.044, seed=61)
    for s in (-1, 1): b = np.linspace(0, tau, 13); G = np.stack([np.stack((np.full(13, s * x), MUFF_AT[1] + np.sin(b) * r, MUFF_AT[2] + np.cos(b) * r * .9), 1) for x, r in ((.211, .078), (.203, .060), (.160, .050))]); Piece(BODY, G, K['silkblue'], shade=np.array((.9, .5, .15))[:, None] * np.ones((1, 13)), flip=None, out=MUFF_AT * 1. + (s * 9, 0, 0), kind=SMOOTH, sky=1.); pieces[-1].flip = not pieces[-1].flip if False else pieces[-1].flip
    # The flower of stones on its front.
    c = MUFF_AT + (0, .002, .121); o = np.array((0, 0, 1.))
    for i in range(8):
        a = tau * i / 8; d = np.array((sin(a), cos(a), 0)); l = .070 if i % 2 == 0 else .052; tube(BODY, np.stack([c + d * x for x in np.linspace(.010, l, 5)]), .0024, K['silver'], 4, False, sky=1., shade=1.3); gem(BODY, c + d * l * .72 + o * .003, o, .0082, .0135 if i % 2 == 0 else .0105, .006, K['sapphire' if i % 2 == 0 else 'aqua'], up=d, n=8, rank=.1 * i); bead(BODY, c + d * (l + .004), .0046, K['pearl'], 6, sky=1.)
        for e in (-1, 1): t = a + e * .34; d2 = np.array((sin(t), cos(t), 0)); tube(BODY, np.stack([c + d * l * .45, c + d2 * l * .62, c + d2 * l * .80]), .0018, K['silver'], 4, False, sky=1., shade=1.3); bead(BODY, c + d2 * l * .82, .0032, K['pearl'], 6, sky=1.)
    gem(BODY, c + o * .004, o, .0145, .0145, .011, K['sapphire'], n=10, rank=.45, far=True); tube(BODY, oval(c + o * .003, o, .0165, .0165, n=14), .0030, K['silver'], 5, True, sky=1., shade=1.3)
    for p in pieces[first_piece:]: p.m = {k: v for k, v in p.m.items() if k in ('fold',)}; p.m.update(motion=MUFF)


# ==== the kokoshnik
def shape(x):
    """Height of the outer edge over |x|: a pointed arch over two round shoulders."""
    x = np.abs(x); mid = np.where(x < .150, 1.728 + .130 * np.clip(1 - x / .150, 0, 1) ** 1.25 - .012 * np.sin(pi * x / .150), 0); sh = 1.560 + .186 * np.sqrt(np.clip(1 - np.clip((x - .172) / .138, -1, 1) ** 2, 0, 1)); return np.maximum(mid, np.where(x > .06, sh, 0))


def outline():
    """Outer edge from the middle to her left, down the side and back along the inner edge; half of it."""
    x = np.linspace(0, .310, 90); y = shape(x); O = np.stack((x, y), 1); O = np.concatenate((O, np.array([(.3105, 1.545), (.3060, 1.515), (.2960, 1.486), (.2800, 1.462)]))); t = np.linspace(0, 1, 60)[:, None]; A, B, C, D = (np.array(v) for v in ((.2800, 1.462), (.262, 1.560), (.170, 1.652), (.0, 1.652))); I = A * (1 - t) ** 3 + 3 * B * t * (1 - t) ** 2 + 3 * C * t * t * (1 - t) + D * t ** 3; return O, I


def plate(x, y, off=0.):
    """Where a place of the flat drawing is: bent round the head, leaning back a little."""
    z = .196 - 2.15 * x ** 2 - .26 * np.maximum(y - 1.64, 0) ** 1.0 - .10 * np.maximum(1.60 - y, 0); zx, zy = -4.30 * x, np.where(y > 1.64, -.26, np.where(y < 1.60, .10, 0)); n = unit(np.stack((-zx, -zy * np.ones_like(zx), np.ones_like(zx)), -1)); return np.stack((x, y, z), -1) + n * np.asarray(off, float)[..., None] if np.ndim(off) else np.stack((x, y, z), -1) + n * off, n


def filigree():
    st = Stitch(-.02, .33, 1.44, 1.88, .0006)
    acanthus(st, [(.012, 1.690), (.050, 1.680), (.092, 1.700), (.128, 1.690), (.170, 1.668)], 7, w0=.0060, roll=(.020, 1.25), size=(.046, .0110)); acanthus(st, [(.030, 1.684), (.050, 1.720), (.050, 1.760), (.034, 1.788)], 3, w0=.0052, roll=(.016, 1.3), size=(.036, .0090)); acanthus(st, [(.150, 1.676), (.178, 1.700), (.214, 1.706), (.244, 1.688)], 5, w0=.0052, roll=(.018, -1.3), size=(.038, .0095)); acanthus(st, [(.205, 1.640), (.238, 1.640), (.262, 1.610), (.272, 1.570)], 5, w0=.0050, roll=(.015, -1.2), size=(.036, .0090)); acanthus(st, [(.090, 1.700), (.096, 1.730), (.120, 1.742)], 2, w0=.0040, roll=(.012, -1.2), size=(.028, .0075)); acanthus(st, [(.275, 1.545), (.282, 1.520), (.278, 1.500)], 2, w0=.0034, roll=(.008, 1.1), size=(.022, .0060))
    for x, y, r, b in ((.066, 1.738, .0050, 0), (.078, 1.664, .0055, 1), (.140, 1.718, .0052, 1), (.196, 1.728, .0050, 0), (.232, 1.660, .0055, 1), (.262, 1.650, .0045, 0), (.020, 1.806, .0045, 0), (.026, 1.672, .0045, 0), (.120, 1.664, .0042, 0), (.286, 1.590, .0050, 1)): st.dot((x, y), r, ruby=bool(b))
    return st


def kokoshnik():
    H, W = 560, 440; x = np.linspace(0, .322, W)[None] * np.ones((H, 1)); y = np.linspace(1.872, 1.452, H)[:, None] * np.ones((1, W)); O, I = outline(); L = np.concatenate((O, I[1:])); tr = fm.cKDTree(spline(O, 900)); ti = fm.cKDTree(I); pts = np.stack((x.ravel(), y.ravel()), 1); do, di = tr.query(pts)[0].reshape(x.shape), ti.query(pts)[0].reshape(x.shape); from host_sculpt import Sheet as Flat
    poly = np.concatenate((L, np.array([(-.05, 1.652), (-.05, 1.858)]))); ins = Flat(x, y).inside(poly) > 0; d = np.where(ins, np.minimum(do, di), -np.minimum(do, di)); P, _ = plate(x, y); q = Part('koka', TOP, P); q.flip = q.normals()[H // 2, W // 3][2] < 0; velvet_(q, x, y, dict(dark='#24497d', base='#5585c2', light='#9cc4ea'), 303, worn=.5); q.relief += .004 * np.clip(d / .02, 0, 1); inner = np.where(ins, di, 9.); outer = np.where(ins, do, 9.); along = np.where(np.minimum(inner, outer) < 9, x * 1.2 - y, 0); sew(q, filigree().at(x, y), smooth(.018, .024, d), metal=.96)
    for f, a_ in ((outer, .0135), (inner, .0215), (inner, .0050)): cord_line(q, f, a_, .0032, along, pitch=.0046)
    pearls_line(q, inner, .0135, .0040, np.arctan2(x, y - 1.44) * .22); q.hole = smooth(-.0012, .0012, d); q.under = (.45, .52, .68); put(q, (22, 22)); say('kokoshnik drawn')
    N = np.stack([nd.gaussian_filter(v, 1) for v in np.moveaxis(plate(x, y)[1], -1, 0)], -1)
    for k, (sx, off) in enumerate(((-1, 0.), (1, -.018), (-1, -.018))):
        Q = (P + N * off) * (sx, 1, 1); z = Part('kok' + 'bcd'[k], TOP, Q); z.flip = (z.normals()[H // 2, W // 3][2] < 0) != (off < 0); z.same = q; z.relief = q.relief; put(z, (22, 22))
    # The rim: a silver edge round the plate, pearls on it.
    for s in (-1, 1):
        E = spline(O[np.unique(np.r_[np.arange(0, len(O), 3), len(O) - 1])], 60); C, n_ = plate(E[:, 0], E[:, 1], -.009); C = C * (s, 1, 1); tube(TOP, C, .0105, K['silver'], 6, False, 5, up=(0, 0, 1), far=True, sky=1., shade=1.25); E = spline(I[::4], 40); C, n_ = plate(E[:, 0], E[:, 1], -.009); C = C * (s, 1, 1); tube(TOP, C, .0085, K['silver'], 5, False, 3, up=(0, 0, 1), far=True, sky=1., shade=1.2)
        E = spline(O[np.unique(np.r_[np.arange(0, len(O), 3), len(O) - 1])], 800); dl = np.r_[0, np.cumsum(np.linalg.norm(np.diff(E, axis=0), axis=1))]; n = 27; T = np.gradient(E, axis=0); out = unit(np.stack((-T[:, 1], T[:, 0]), 1)); out = out * np.sign((out * (E - (.12, 1.60))).sum(1))[:, None]
        for i in range(n):
            j = int(np.searchsorted(dl, dl[-1] * (i + .5) / n)); r = .0118 if i % 3 != 1 else .0092; e = E[j] + out[j] * (.0085 + r * .55); p, _ = plate(e[:1], e[1:], -.009); bead(TOP, p[0] * (s, 1, 1), r, K['pearl'], 10, sky=1.); bead(TOP, p[0] * (s, 1, 1), r * 1.05, K['pearl'], 6, near=False, far=True, sky=1.)
    # Cut stones: the great blue one, a palm of ice over it, small ones about.
    f = lambda x_, y_, o=.006: (lambda v: (v[0][0], v[1][0]))(plate(np.array([x_]), np.array([y_]), o))
    p, o = f(0, 1.728); tube(TOP, oval(p, o, .0250, .0430, n=20), .0046, K['silver'], 5, True, sky=1., shade=1.3); gem(TOP, p + o * .001, o, .0225, .0405, .020, K['sapphire'], n=10, rank=.2, far=True); p, o = f(0, 1.672); gem(TOP, p, o, .0095, .0095, .008, K['aqua'], n=8, rank=.6); tube(TOP, oval(p, o, .0110, .0110, n=12), .0026, K['silver'], 4, True, sky=1., shade=1.3); p, o = f(0, 1.778)
    for a, l in ((0, .050), (.55, .036), (-.55, .036), (1.05, .024), (-1.05, .024)): crystal(TOP, p, np.array((sin(a), cos(a), 0)) + o * .10, l, .0085, side=o, waist=.45, flatten=.6)
    for s in (-1, 1):
        for x_, y_, r in ((.150, 1.700, .0085), (.236, 1.662, .0080), (.285, 1.548, .0072), (.085, 1.690, .0065)): p, o = f(x_, y_); o = o * (s, 1, 1); p = p * (s, 1, 1); gem(TOP, p, o, r, r * 1.25, r * .8, K['sapphire' if x_ == .150 else 'aqua'], n=8, rank=.3 + x_); tube(TOP, oval(p, o, r * 1.12, r * 1.38, n=12), .0022, K['silver'], 4, True, sky=1., shade=1.3)
    # The snowflake on its point.
    c, o = f(0, 1.902, -.009); up = np.array((0, 1., 0)); r_ = np.cross(up, o)
    for i in range(8):
        a = tau * i / 8; d = r_ * sin(a) + np.cross(o, r_) * cos(a); l = .052 if i % 2 == 0 else .040; crystal(TOP, c, d, l, .0088, side=o, waist=.62, flatten=.7)
        for e in (-1, 1): b = a + e * .42; d2 = r_ * sin(b) + np.cross(o, r_) * cos(b); crystal(TOP, c + d * l * .45, d2, l * .34, .0040, side=o, waist=.5, flatten=.7, far=False)
    for e in (-1, 1): gem(TOP, c + o * e * .004, o * e, .0125, .0125, .009, K['aqua'], n=8, rank=.8)
    p, o = f(0, 1.856, -.009); bead(TOP, p, .0125, K['pearl'], 9, far=True, sky=1.)


# ==== hair
def on_head(Q, lift):
    """A point laid on the head: a ball above, a drum below, `lift` over it."""
    Q = np.asarray(Q, float); y = Q[..., 1]; d = unit(np.where((y > C0[1])[..., None], Q - C0, Q * (1, 0, 1))); base = np.where((y > C0[1])[..., None], C0 + d * R0, Q * (0, 1, 0) + d * (R0 + .014 * smooth(1.40, 1.34, y))[..., None]); return base + d * np.asarray(lift)[..., None], d


KNOT = np.array((-.075, 1.392, -.262))


def mane():
    """Combed from under the kokoshnik to the knot at the nape, one half from each side; broad locks within it."""
    for s, name in ((-1, 'manel'), (1, 'maner')):
        H, W = 420, 400; v, u = np.linspace(0, 1, W)[None], np.linspace(0, 1, H)[:, None]; az = radians(94) * v ** .9; S = np.stack((s * .262 * np.sin(az * 1.02) - .010 * s * (1 - v), 1.415 + .325 * np.clip(np.cos(az), 0, 1) ** .75 * np.ones_like(az), .150 - .115 * v), -1); S, _ = on_head(S, np.zeros((1, W))); E = KNOT + np.stack((s * (-.004 + .020 * v), .060 * (1 - 2 * v), -.0 * v), -1); M = np.stack((-.030 * (1 - v) + s * (-.008 + .345 * np.sin(v * 1.5)), 1.72 - .42 * v ** 1.3, -.235 + .10 * v), -1)
        Q = S * (1 - u[..., None]) ** 2 + 2 * M * (u * (1 - u))[..., None] + E * (u ** 2)[..., None]; warp = v * 6.2 + .35 * np.sin(u * 3 + v * 4); cell = np.abs(np.sin(warp * pi)) ** .6; sub = np.abs(np.sin((warp * 2.7 + .3 * np.sin(u * 6)) * pi)) ** .7; lift = .006 + .020 * np.sin(pi * np.clip(u, 0, 1)) ** .7 * (.35 + .65 * smooth(.0, .45, u)) + (.016 * (cell - .6) + .005 * (sub - .6)) * smooth(0, .15, u) * smooth(1.02, .85, u) + .010 * np.sin(v * pi); P, _ = on_head(Q, lift); P = np.stack([nd.gaussian_filter(P[..., i], (4, 2), mode='nearest') for i in range(3)], -1); q = Part(name, TOP, P); q = outward(q, C0); comb(q, warp, cell, sub, 510 + s); put(q, (18, 24), kind=HAIR, double=True)


def comb(q, warp, cell, sub, seed, root=.05):
    H, W = q.size; u = np.linspace(0, 1, H)[:, None]; Y, X = np.meshgrid(np.arange(H), np.arange(W), indexing='ij'); X = X + 16 * (noise((H, W), (H * .35, W / 6), 3, seed) - .5); f = lambda A: nd.map_coordinates(A, [Y, X], order=1, mode='nearest'); fi, md, br = f(noise((H, W), (H * .5, 1.6), 2, seed + 1)), f(noise((H, W), (H * .5, 4.4), 3, seed + 2)), f(noise((H, W), (H * .6, 12), 2, seed + 3)); s = np.clip(.40 * fi + .34 * md + .26 * br, 0, 1); k = np.clip(.70 * smooth(.05, .62, cell) + .30 * smooth(.1, .7, sub), 0, 1); lo, mi, hi = BLONDE; q.albedo = mix(mix(lo, mi, smooth(.24, .50, s)), hi, smooth(.50, .74, s)) * (.40 + .60 * k)[..., None] * (.6 + .4 * smooth(0, root, u))[..., None]; q.relief = q.relief + .0015 * (md - .5) + .0009 * (fi - .5) + .0026 * (br - .5); q.rough[:] = .5; q.give = s; q.kind = HAIR; q.under = (.55, .42, .36)


def plait_path():
    """From the knot over the collar and her left shoulder down her front."""
    return spline(np.array([KNOT + (.0, .0, -.020), (-.165, 1.318, -.292), (-.292, 1.284, -.190), (-.366, 1.262, -.030), (-.366, 1.232, .130), (-.312, 1.160, .262), (-.262, 1.060, .342), (-.238, .960, .376), (-.226, .868, .388), (-.222, .790, .388)]), 240)


PLAITS = []


def plait():
    S = plait_path(); d = unit(np.gradient(S, axis=0)); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(S, axis=0), axis=1))]; t = L / L[-1]; mid = np.stack((-.02 + 0 * t, S[:, 1] - .02, -.02 + 0 * t), 1); O = unit((S - mid) * (1, .15, 1)); O = np.stack([nd.gaussian_filter1d(O[:, i], 14, mode='nearest') for i in range(3)], 1); O = unit(O - d * (O * d).sum(1, keepdims=True)); B = np.cross(d, O); turns = 6.4; big = np.interp(t, (0, .06, .25, .7, .94, 1), (.55, .85, 1.08, 1.0, .80, .52)); line = fit(S[:, None], 8, 1)[:, 0]; PLAITS.append(line); words = lambda w: dict(motion=SHEET, extra=float(PLAIT), weight=w); K['plait'] = plait_card(); items.append(K['plait'])
    for k in range(3):
        ph = tau * (t * turns + k / 3); C = S + B * (np.sin(ph) * .0340 * big)[:, None] + O * (np.sin(2 * ph) * .0165 * big)[:, None]; n = 133; j = np.linspace(0, 239, n); g = lambda A: np.stack([np.interp(j, np.arange(240), A[:, i]) for i in range(3)], 1); C, O_, B_ = g(C), g(O), g(B); h = np.interp(j, np.arange(240), big); w = np.interp(j, np.arange(240), t); dc = unit(np.gradient(C, axis=0)); o = unit(O_ - dc * (O_ * dc).sum(1, keepdims=True)); b = np.cross(dc, o); a = np.linspace(0, tau, 9); G = np.stack([C + (o * cos(x) * .0215 + b * sin(x) * .0290) * h[:, None] for x in a], 1); depth = np.interp(j, np.arange(240), np.sin(2 * ph)); sh = np.clip(1.22 + .36 * depth[:, None] + .20 * np.cos(a)[None], .40, 1.7); cut = 22; skin = np.cross(np.gradient(np.concatenate((G[:, -2:-1], G, G[:, 1:2]), 1), axis=1)[:, 1:-1], np.gradient(G, axis=0)); skin = unit(skin * np.sign(((G - C[:, None]) * skin).sum(-1, keepdims=True)))
        for i in range(0, n - 1, cut): e = np.s_[i:min(i + cut, n - 1) + 1]; Piece(BODY, G[e], K['plait'], uv=(0, .02 + .32 * (k % 3), 1, .34 + .32 * (k % 3)), kind=HAIR, shade=sh[e], out=None, flip=((G[e] - C[e][:, None]) * np.cross(np.gradient(G[e], axis=1), np.gradient(G[e], axis=0))).sum() < 0, far=False, sky=.86, **words(w[e][:, None] * np.ones((1, 9)))); pieces[-1].round = skin[e]
        e = np.unique(np.linspace(0, n - 1, 60).round().astype(int)); c = [0, 2, 4, 6, 8]; Piece(BODY, G[np.ix_(e, c)], K['plait'], uv=(0, 0, 1, 1), kind=HAIR, shade=sh[np.ix_(e, c)], flip=((G[e] - C[e][:, None]) * np.cross(np.gradient(G[e], axis=1), np.gradient(G[e], axis=0))).sum() < 0, near=False, far=True, sky=.86, **words(w[e][:, None] * np.ones((1, 5)))); pieces[-1].round = skin[np.ix_(e, c)]
    # A ribbon of satin runs through it, three flowers of stones sit on it.
    ph = tau * (t * turns + .52); C = S + B * (np.sin(ph) * .036 * big)[:, None] + O * ((np.sin(2 * ph) * .017 + .0125) * big)[:, None]; j = np.linspace(4, 232, 66).round().astype(int); C = C[j]; dc = unit(np.gradient(C, axis=0)); b = np.cross(dc, O[j]); G = np.stack([C + b * x * .0115 + O[j] * (.0035 * (1 - x * x)) for x in (-1, 0, 1)], 1); G = G.transpose(1, 0, 2)
    for i in range(0, 65, 13): e = np.s_[i:min(i + 13, 65) + 1]; Piece(BODY, G[:, e], K['satin'], kind=SMOOTH, normal=None, flip=(np.cross(G[1, e][1] - G[1, e][0], G[2, e][0] - G[0, e][0]) @ O[j][i]) > 0, shade=1.1, far=False, **words((np.ones((3, 1)) * t[j][e][None])))
    for tt, si in ((.10, 1.1), (.36, 1.0), (.60, .9)): i = int(np.searchsorted(t, tt)); clip(BODY, S[i] + O[i] * .046 * big[i], O[i], .024 * si, words(float(t[i])))
    # The bow with its stone, the loose end under it.
    i = int(np.searchsorted(t, .945)); at, o = S[i] + O[i] * .046, O[i]; r_ = unit(np.cross((0, 1., 0), o)); U = np.array((0, 1., 0)); m = words(float(t[i])); BOWS.append((at, o, r_))
    for s in (-1, 1):
        n = 11; a = np.linspace(0, 1, n); wd = np.interp(a, (0, .10, .30, .50, .70, .90, 1), (.010, .019, .038, .044, .038, .019, .010)); P = np.stack([at + r_ * s * (.092 * sin(pi * x)) + o * (.022 * cos(pi * x) + .010 * sin(pi * x)) + U * (.016 * sin(pi * x) - .010 * (x - .5) * 2 * .4) for x in a]); G = np.stack([P + U * w_ * wd[:, None] + o * (-.006 * w_ * w_) for w_ in (-1, -.35, .35, 1)]); Piece(BODY, G, K['satin'], kind=SMOOTH, shade=np.interp(a, (0, .25, .5, .75, 1), (.55, 1.05, 1.25, .9, .5))[None] * np.ones((4, 1)), far=True, sky=1., **m)
        n = 9; a = np.linspace(0, 1, n); P = np.stack([at + r_ * s * (.012 + .046 * x) - U * (.012 + .126 * x) + o * (.006 + .010 * sin(x * 4)) for x in a]); G = np.stack([P + unit(r_ + U * .30 * s) * w_ * np.interp(a, (0, .3, 1), (.008, .017, .022))[:, None] + o * .005 * np.sin(a * 6 + w_)[:, None] for w_ in (-1, 0, 1)]); G[1, -1] += U * .014; Piece(BODY, G, K['satin'], kind=SMOOTH, shade=np.linspace(.7, 1.12, n)[None] * np.ones((3, 1)), far=True, sky=1., motion=LINE, extra=float(BOW + (s > 0)), weight=a[None] * np.ones((3, 1))); TAILS.append(P[[0, n // 2, n - 1]])
    clip(BODY, at + o * .026, o, .026, m, far=True)
    for k in range(9): a = k / 9 * tau; P = np.array([S[i] + (r_ * cos(a) + o * sin(a)) * .012, S[i] + (r_ * cos(a) + o * sin(a)) * .034 - U * .045, S[i] + (r_ * cos(a) + o * sin(a) * .8) * .036 - U * .105, S[i] + (r_ * (cos(a) * .4 + .25) + o * sin(a) * .5) * .022 - U * (.165 + .012 * (k % 3))]); lock(BODY, P, lambda t_: .021 * (.45 + .75 * sin(pi * min(1, .1 + t_ * .85))), .010, unit(r_ * cos(a) + o * (sin(a) + .3)), K['blond%d' % (k % 2)], 9, 4, shade=(.8, 1.02, 1.12), far=k % 3 == 0, motion=SHEET, extra=float(PLAIT), weight=1.)


BOWS, TAILS = [], []


def clip(socket, at, o, r, m, far=False):
    """A small flower of cut stones."""
    o = unit(np.asarray(o, float)); r_ = unit(np.cross((0, 1., 0), o)); u = np.cross(o, r_); m = {k: v for k, v in m.items()}
    for i in range(6): a = tau * i / 6; d = r_ * sin(a) + u * cos(a); gem(socket, at + d * r * .62, o, r * .24, r * .40, r * .30, K['diamond'], up=d, n=6, rank=.1 * i, **{**m, 'far': False})
    gem(socket, at + o * r * .12, o, r * .34, r * .34, r * .36, K['aqua'], n=8, rank=.7, **{**m, 'far': far or True}); tube(socket, oval(at + o * r * .06, o, r * .40, r * .40, n=10), r * .09, K['silver'], 4, True, sky=1., shade=1.3, **m)


def plait_card():
    H, W = 420, 130; c = Card('plait', H, W); X = np.arange(W)[None] + 5 * np.sin(np.linspace(0, 7, H))[:, None]; Y, _ = np.mgrid[0:H, 0:W]; f = lambda A: nd.map_coordinates(A, [Y, X % W], order=1, mode='wrap'); fi, md, br = f(noise((H, W), (170, 1.5), 2, 601)), f(noise((H, W), (170, 4.2), 3, 602)), f(noise((H, W), (200, 12), 2, 603)); s = np.clip(.42 * fi + .34 * md + .24 * br, 0, 1); lo, mi, hi = BLONDE; c.albedo = mix(mix(lo, mi, smooth(.24, .48, s)), hi, smooth(.48, .74, s)); c.height = 3.0 * (md - .5) + 1.6 * (fi - .5) + 3 * (br - .5); c.rough[:] = .5; c.give = s; c.ao = np.clip(.62 + .6 * smooth(.25, .6, s), 0, 1); return c


def tress():
    """Locks round her face, loose ends before the ears, brows and lashes."""
    K.update({f'blond{i}': lock_card(f'blond{i}', 400, 96, 640 + i, BLONDE, (2, 3)[i], (.06, .10)[i]) for i in range(2)}); items.extend(K[f'blond{i}'] for i in range(2)); ends = []; R = np.random.default_rng(8)
    for s in (-1, 1):
        # From the middle of the forehead along the inner edge to the temple and back over the ear.
        for k, (dx, dr, w, sh) in enumerate(((0, .0, .024, (.70, .90)), (.010, .008, .020, (.90, 1.05)), (.020, .013, .014, (1.0, 1.14)), (.002, .012, .012, (.95, 1.1)))):
            P = np.array([(s * (.004 + dx), 1.655 - dx * .3, .185), (s * (.070 + dx), 1.646 - dx * .6, .182), (s * (.140 + dx * .6), 1.620 - dx * .9, .160), (s * (.200 + dx * .3), 1.572 - dx, .125), (s * (.240 + dx * .1), 1.500, .080), (s * .258, 1.425, .030), (s * .262, 1.360 + dx, -.030)]); P, O = on_head(P, np.full(7, .004 + dr * .7)); lock(TOP, P, lambda t, w=w: w * min(1, t / .22 + .04) ** .8 * (1 - .25 * t), .012, O, K['blond%d' % (k % 2)], 14, 5, shade=np.linspace(*sh, 5), far=k == 1)
        E = np.array([(s * .262, 1.500, .070), (s * .290, 1.430, .078), (s * .300, 1.360, .060), (s * .318, 1.292, .075), (s * .306, 1.250, .092)]); ends.append(E[[0, 2, 4]])
        for k in range(5): J = R.normal(0, .010, (5, 3)) * np.linspace(.2, 1.4, 5)[:, None]; e = E.copy() + J; e[-1, 1] += .05 * k / 4; lock(TOP, e, lambda t: .0075 * (1 - .6 * t), .004, (s, 0, .5), K['blond%d' % (k % 2)], 12, 3, shade=(.95, 1.15), far=k == 0, motion=SHEET, extra=float(WISP + (s > 0)), weight=np.linspace(0, 1, 12) ** 1.2)
        for k, (y0, dr, g0, g1, w, sh) in enumerate(((1.600, .006, .16, .66, .0095, (.88, 1.05)), (1.606, .012, .14, .60, .0085, (1.0, 1.15)), (1.603, .015, .28, .72, .0065, (1.0, 1.16)))):
            P = np.stack([ring(.262 + dr + .008 * sin(pi * x), s * (g0 + (g1 - g0) * x), 1.6025 + (y0 - 1.6025) * min(1, .1 + x / .4) + .020 * sin(pi * min(1, .10 + .80 * x)) - .022 * x ** 2.2) for x in np.linspace(0, 1, 6)]); lock(TOP, P, lambda t_, w=w: w * min(1, t_ / .34 + .01) ** .85 * (1 - .55 * max(0, t_ - .4) / .6), .006, unit(P * (1, 0, 1) + (0, .45, 0)), K['blond%d' % (k % 2)], 10, 4, shade=np.linspace(*sh, 4), far=k == 1, sky=.95)
        # Lashes: five at the outer corner, thick at the lid and soon thin, turned up; brown and not black. (Many long ones look like needles.)
        C = np.array((s * .1215, 1.473, .166)); rim = lambda q, r, z: C + np.array((s * sin(q) * r, cos(q) * r, z)); L = np.stack([rim(q, .1165, .026) for q in np.linspace(.45, 1.50, 15)]); d = unit(np.gradient(L, axis=0)); rr = (.0006 + .0040 * np.linspace(0, 1, 15) ** 1.6)[:, None]; b = np.cross(d, (0, 0, 1.)); Piece(TOP, np.stack([L + (np.array((0, 0, 1.)) * cos(t) + b * sin(t)) * rr for t in np.linspace(0, tau, 6)], 1), K['lash'], kind=SMOOTH, far=True)
        for i in range(5): t = i / 4; q = .84 + .60 * t; l = (.026, .034, .040, .038, .029)[i]; P = spline([rim(q, .1150, .026), rim(q + .07, .1165 + l * .42, .046), rim(q + .06, .1165 + l * .80, .056), rim(q - .04, .1165 + l * 1.05, .062)], 9); d = unit(np.gradient(P, axis=0)); b = unit(np.cross(d, (0, 0, 1.))); w = (np.array((1.25, 1.15, 1.0, .86, .70, .53, .36, .19, .03))[:, None]) * .0044; Piece(TOP, np.stack((P - b * w, P + np.array((0, 0, 1.)) * w * .9, P + b * w), 1), K['lash'], kind=SMOOTH, far=i in (1, 3))
    ears = []
    for s in (-1, 1):
        at = np.array((s * .286, 1.418, .085)); o = np.array((s * .75, 0, .66)); m = dict(motion=LINE, extra=float(EAR + (s > 0))); gem(TOP, at, o, .0110, .0125, .009, K['aqua'], n=8, rank=.2, **{**m, 'weight': 0.}); bead(TOP, at - (0, .021, 0), .0062, K['silver'], 7, sky=1., weight=.2, **m); top = at - (0, .030, 0); l, w = .074, .0165
        Piece(TOP, lathe([(1e-4, 0), (w * .34, -l * .16), (w, -l * .58), (w * .80, -l * .76), (1e-4, -l)], top, n=7), K['diamond'], kind=STONE, flat=True, heat=.4, far=True, out=top - (0, l * .6, 0), sky=1., weight=.75, **m); Piece(TOP, lathe([(.0022, .006), (w * .42, -l * .02), (w * .46, -l * .15), (w * .30, -l * .20)], top, n=8), K['silver'], out=top - (0, .01, 0), sky=1., shade=1.3, weight=.4, **m); ears.append(np.array([at, at - (0, .050, 0), at - (0, .106, 0)]))
    clip(TOP, KNOT + (.030, .040, -.030), (.1, .1, -1), .030, {}, far=True); return ears, ends


def cards_():
    K['sapphire'] = swatch('sapphire', 32, '#1f62d6', .1, .05, wear=.12); K['lash'] = swatch('lash', 20, '#2b1b17', 0, .42); K['silkblue'] = swatch('silkblue', 28, '#3d6aa6', 0, .5, .4, wear=.2)
    c = K['satin'] = Card('satin', 90, 260); n = noise((90, 260), (60, 40), 3, 700); y = np.linspace(0, 1, 90)[:, None]; hem = np.exp(-((np.minimum(y, 1 - y) - .05) / .02) ** 2); c.albedo = mix(mix(lin('#3f74bd'), lin('#7fb2ea'), n), lin('#d4e9ff'), .35 * hem); c.rough = .34 + .1 * n; c.give[:] = .55; c.height = n * 2 + hem * 1.5
    c = K['knit'] = Card('knit', 128, 64); Y, X = np.mgrid[0:128, 0:64]; v = .5 + .5 * np.sin(tau * X / 8) * np.sin(tau * Y / 8 + np.cos(tau * X / 8)); c.albedo = mix(lin('#d3d6de'), lin('#f7f8fb'), v); c.rough[:] = .7; c.give[:] = .3; c.height = v * 1.2; items.extend(K[n_] for n_ in ('sapphire', 'lash', 'silkblue', 'satin', 'knit'))


def build(rig_path, work, out, tex, only=None):
    work = Path(work); work.mkdir(parents=True, exist_ok=True); on = lambda n: not only or n in only; stone_cards(); fur_cards(); cards_(); say('cards'); Z_ = None if on('coat') else skirt_cloth(work); two = skirt(work) if on('coat') else [Z_[:, :Z_.shape[1] // 2 + 1], Z_[:, Z_.shape[1] // 2:][:, ::-1]]; empty = np.array([(0, .8, .4), (0, .7, .4), (0, .6, .4)]); ears, ends = [empty] * 2, [empty] * 2
    if on('coat'): furs(); collar(); bodice(); say('coat')
    if on('limbs'): sleeves(); boots(); say('sleeves, boots')
    if on('muff'): muff(); say('muff')
    if on('head'): kokoshnik(); mane(); ears, ends = tress(); plait(); say('head', len(pieces))
    L = []
    for k, Z in enumerate(two):
        for i in range(COLS): c = fit(Z, np.linspace(0, 1, ROWS_), np.array([i / (COLS - 1)]))[:, 0]; L.append(dict(at=line_words(c), side=k * COLS + i + 1 if i < COLS - 1 else -1, on='body', stiff=1.7, weight=1.3, damp=1.15, wind=.70, thick=.028, open=.10, sits=1, limp=.5))
    L.append(dict(at=line_words(PLAITS[0] if PLAITS else np.repeat(empty, 3, 0)[:8] + np.arange(8)[:, None] * (0, -.01, 0)), side=-1, on='body', root='head', stiff=1.5, weight=1.4, damp=.95, wind=.35, thick=.045, limp=.6))
    for c in (TAILS or [empty] * 2): L.append(dict(at=line_words(c), side=-1, on='body', stiff=.8, weight=.5, damp=.8, wind=.8, thick=.010, limp=.5))
    for c in ears: L.append(dict(at=line_words(c), side=-1, on='head', stiff=.9, weight=1.0, damp=1.2, wind=.2, thick=.010))
    for c in ends: L.append(dict(at=line_words(c), side=-1, on='head', stiff=1.6, weight=.3, damp=.8, wind=.9, thick=.006))
    assert len(L) <= 32 and sum(len(c['at']) for c in L) <= 160; finish(rig_path, out, tex, NUMBER, L, dict(muff=[round(float(v), 4) for v in MUFF_AT], bowOn=PLAIT))


if __name__ == '__main__': build(sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5].split(',') if len(sys.argv) > 5 else None)
