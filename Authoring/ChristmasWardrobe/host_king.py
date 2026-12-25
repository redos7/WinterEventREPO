"""The king, all of him, against the approved drawing (host-skins/concepts.png, third column).
python host_king.py rig.json work-dir out-dir tex-dir     (after host_king_cloth.py work-dir)
Writes suit3.bin and the four pictures suit3_*.png. No Blender. Metres, x right, y up, z forward; angles 0 in front, + towards x."""
import json, sys, time
from math import pi, tau, sin, cos, radians, sqrt
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from PIL import Image
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import host_king_tools as k
from host_king_tools import *
from host_sculpt import atlas, pack, bump, hollows
from host_king_cloth import edge
T0 = time.time(); say = lambda *a: print(f'{time.time() - T0:4.0f} s', *a, flush=True)
COLS = 18                                                      # spring chains in the mantle


def ring(r, a, y): r, a, y = np.broadcast_arrays(np.asarray(r, float), np.asarray(a, float), np.asarray(y, float)); return np.stack((r * np.sin(a), y, r * np.cos(a)), -1)


def outward(q):
    h, w = q.size; g = q.P[::7, ::7]; q.flip = False; q.flip = (q.normals()[::7, ::7] * (g * (1, 0, 1))).sum() < 0; return q


def gilt(q, seed=0, base='#d9962a', wear=1.):
    """Worked gold: brown in the grooves, rubbed bright on the edges, scratched and a little uneven."""
    e = hollows(q, 4); n, m = noise(q.size, 34, 4, seed), noise(q.size, (2.2, 40), 2, seed + 1); c = lin(base)[None, None] * (.80 + .36 * n[..., None]); c = mix(c, lin('#4a2408'), np.clip(-e * 1.3, 0, 1) * .85); c = mix(c, lin('#ffdf8c'), smooth(.12, .7, e) * .62 * wear)
    q.albedo, q.metal[:], q.rough, q.give[:] = c, 1., np.clip(.24 + .22 * (n - .5) + .10 * (m - .5) + .26 * np.clip(-e, 0, 1), .08, .8), 0; return q


# ==== the lion
def lion(st, x, y, high):
    """The heraldic lion (source/lion.png, public domain) raised in thread: every lock and limb a cushion, the body round under them."""
    im = np.asarray(Image.open(HERE.parent / 'HostSuitShader/source/lion.png').convert('RGBA'), float) / 255; a = im[..., 3]; lum = im[..., :3].max(-1); inside = a > .5; body = inside & (lum > .45); wide = high * im.shape[1] / im.shape[0]
    pad = 20; body, inside = (np.pad(v, pad) for v in (body, inside)); whole = nd.binary_fill_holes(nd.binary_closing(body, iterations=5)) & nd.binary_dilation(inside, iterations=1)
    def cushion(m, r): d = nd.distance_transform_edt(m); q = np.clip(d / r, 0, 1); return np.sqrt(1 - (1 - q) ** 2)
    big, small = cushion(whole, 62.), cushion(body, 17.); h, w = body.shape; Y, X = np.mgrid[0:h, 0:w].astype(float); X, Y = (X - pad) / (w - 2 * pad), (Y - pad) / (h - 2 * pad)
    # The mane in long locks that fall from the crest to the chest; hair along the limbs; ribs and thighs.
    mane = smooth(.30, .36, X) * smooth(.70, .64, X) * smooth(.13, .19, Y) * smooth(.46, .40, Y); fx, fy = X - .47, Y - .10; g = np.arctan2(fx, fy); ra = np.hypot(fx, fy); lock = np.sin(g * 21 + 3.2 * np.sin(ra * 24) + ra * 16); lock = np.sign(lock) * abs(lock) ** .6
    fine_ = np.sin((X * 1.0 + Y * .55 + .03 * np.sin(Y * 30)) * 340); muscle = noise((h, w), 95, 3, 5) - .5
    z = .0068 * nd.gaussian_filter(big, 3) + .0034 * small + mane * small * .0019 * lock + .0030 * muscle * big + .00022 * fine_ * small; z = nd.gaussian_filter(z, .9) * body; light = np.clip(.42 + .30 * small + .30 * mane * lock + 1.0 * muscle + .22 * big, 0, 1.25)
    H, W_ = int(high / st.px), int(wide / st.px); s = lambda v: np.asarray(Image.fromarray(v.astype(np.float32)).resize((W_, H), Image.LANCZOS))[::-1]; pz = lambda v: v[pad:h - pad, pad:w - pad]
    x0, y0 = int((x - wide / 2 - st.x0) / st.px), int((y - st.y0) / st.px); sl = np.s_[y0:y0 + H, x0:x0 + W_]; st.lay(sl, np.maximum(s(pz(z)), 0), s(pz(.5 + .5 * fine_)), s(pz(light)))


def small_crown(st, x, y, w):
    """The crown over the lion, sewn."""
    h = w * .20
    for v, r in ((0, .0062), (h * .5, .0042), (h, .0056)): st.cord([(x - w * .40 - v * .12, y + v + .006), (x, y + v), (x + w * .40 + v * .12, y + v + .006)], r)
    for i in range(7): st.dot((x + w * .34 * (i - 3) / 3, y + h * .5 + .002), .0052, ruby=i % 2 == 1)
    for i, q in enumerate((-1, -.52, 0, .52, 1)):
        b = np.array((x + q * w * .40, y + h + .004)); t = np.array((x + q * w * .52, y + h + w * (.46 if i == 2 else .36 if i in (1, 3) else .30))); st.leaf([b, (b + t) / 2, t], .0125, .0046); st.dot(t + (0, .004), .0072); st.dot(b + (0, .006), .0062, ruby=True)
        for s_ in (-1, 1): c = b + (t - b) * .62; st.sprig(c, pi / 2 - s_ * 1.0, w * .10, .0062)
        if i < 4: c = np.array((x + (q + .26) * w * .41, y + h + .013)); st.cord([(c[0] + .019 * cos(u), c[1] + .015 * sin(u)) for u in np.linspace(pi, 0, 14)], .0036)


# ==== the mantle
HANG = {}


def hang(P):
    """Where on the mantle a point hangs: (chain, how far down)."""
    P = np.asarray(P, float); d, i = HANG['tree'].query(P.reshape(-1, 3), k=4); w = 1 / (d + 1e-4); w /= w.sum(1, keepdims=True); s = P.shape[:-1]; return dict(extra=(HANG['p'][i] * w).sum(1).reshape(s) * (COLS - 1), weight=(HANG['t'][i] * w).sum(1).reshape(s))


def opening(a, y):
    """How far outside the slit for the arm a place is, metres (- inside it). a: its angle as cut, not as it falls in folds. The sleeve fills it."""
    e = np.abs(a - radians(87)) * .37; v = (y - .700) / .370; w = .078 * np.sin(pi * np.clip(v, 0, 1) ** .80) ** .62; return e - w + .5 * np.maximum(np.maximum(-v, v - 1), 0)


def drawn_in(Z):
    """Where the arms come out the cloth lies close to him, under the arm it swings out again."""
    r, a = np.hypot(Z[..., 0], Z[..., 2]), np.arctan2(Z[..., 0], Z[..., 2]); y = Z[..., 1]; m = np.exp(-((np.abs(a) - radians(88)) / .40) ** 4) * smooth(1.13, 1.0, y) * smooth(.34, .62, y); even = nd.gaussian_filter(r, (3, 9), mode='nearest'); to = np.interp(y, (.30, .48, .62, .76), (.430, .408, .384, .356)) + .40 * (r - even); q = r * (1 - m) + np.minimum(to, r) * m; return np.stack((q * np.sin(a), y, q * np.cos(a)), -1)


UP = .030                                                      # what the ermine at the hem takes of the needlework


def back_work():
    st = Stitch(-.86, .86, .10 - UP, 1.10 - UP); lion(st, 0, .372 - UP, .545); small_crown(st, 0, .938 - UP, .200)
    for s in (-1, 1):
        m = lambda *q: [(s * a, b) for a, b in q]
        st.laurel(m((.030, .205), (.165, .212), (.292, .290), (.352, .430), (.345, .600), (.298, .780), (.250, .945)), 19, .118, .0205, .0056, spread=.74, first=.10, grow=(1.06, .74))
        # Vines along the hem: they run out from the middle, each scroll with its leaves.
        st.cord(spline(m((.02, .186), (.12, .180), (.25, .205), (.38, .238), (.50, .205), (.62, .222), (.74, .196)), 90), lambda t: .0056 - .0024 * t, n=100)
        for c, r, a0, tu in (((.335, .272), .036, -1.9, 1.35), ((.455, .262), .031, -2.4, -1.25), ((.575, .270), .032, -1.7, 1.25), ((.690, .246), .026, -2.2, -1.2)): st.scroll((s * c[0], c[1]), r, a0 if s > 0 else pi - a0, tu * s, .0054, .0030)
        for x, y, a, l, b in ((.115, .186, .35, .080, .016), (.175, .200, -.10, .070, .014), (.215, .205, .95, .066, .014), (.290, .222, -.15, .075, .015), (.388, .238, 1.45, .092, .016), (.395, .240, .75, .070, .014), (.385, .240, 2.2, .066, .013), (.420, .228, -.35, .062, .013), (.512, .206, 1.35, .080, .015), (.520, .206, .55, .066, .013), (.560, .214, -.25, .058, .012), (.630, .222, 1.40, .084, .015), (.640, .220, .70, .064, .013), (.660, .214, -.30, .058, .012), (.742, .197, .55, .072, .014), (.738, .197, 1.35, .070, .013), (.742, .197, -.15, .062, .012)): st.sprig((s * x, y), a if s > 0 else pi - a, l, b, bend=.16 * s)
        st.sprig((s * .012, .222), pi / 2 - s * .85, .072, .0155, bend=-.2 * s); st.sprig((s * .010, .205), pi / 2 - s * 1.35, .080, .0150, bend=-.2 * s)
    st.sprig((0, .200), pi / 2, .112, .0205, bend=0, high=.0055, base=.0012); st.dot((0, .200), .0115); st.y0 += UP; return st


def front_work():
    """X from the front edge of the cloth outwards."""
    st = Stitch(0, .80, .10 - UP, 1.10 - UP); st.laurel([(.225, .205), (.205, .300), (.165, .420), (.122, .560), (.108, .740), (.110, .960)], 18, .098, .0175, .0050, spread=.56, grow=(1.16, .72))
    st.scroll((.158, .250), .062, -.55, -1.55, .0086, .0046); st.cord(spline([(.215, .200), (.300, .184), (.400, .226), (.500, .262), (.600, .216), (.700, .232)], 80), lambda t: .0082 - .0040 * t, n=90)
    for c, r, a0, tu in (((.345, .278), .056, -1.75, 1.45), ((.485, .318), .046, -2.2, -1.35), ((.612, .282), .044, -1.7, 1.35)): st.scroll(c, r, a0, tu, .0074, .0040)
    for x, y, a, l, b in ((.215, .205, .80, .118, .0230), (.225, .198, .18, .100, .0200), (.098, .232, 2.5, .062, .0150), (.108, .196, -2.5, .058, .0140), (.160, .186, -1.2, .050, .0125), (.275, .188, 1.20, .098, .0195), (.312, .186, -.22, .082, .0170), (.392, .222, 1.45, .116, .0205), (.402, .226, .80, .096, .0180), (.385, .220, 2.25, .082, .0165), (.430, .238, -.38, .078, .0160), (.515, .260, 1.30, .108, .0190), (.525, .256, .55, .088, .0165), (.548, .244, -.55, .072, .0145), (.632, .218, 1.35, .100, .0180), (.695, .232, .55, .094, .0175), (.695, .232, 1.35, .086, .0160), (.695, .232, -.25, .080, .0150)): st.sprig((x, y), a, l, b, bend=.16)
    st.y0 += UP; return st


def mantle(work):
    Z = np.load(work / 'mantle.npz')['P']; Z = np.stack([nd.gaussian_filter(Z[..., i], (1.3, 1.1), mode='nearest') for i in range(3)], -1); n0 = Z.shape[1]; ra, an = np.hypot(Z[..., 0], Z[..., 2]), np.arctan2(Z[..., 0], Z[..., 2]); even = nd.gaussian_filter1d(ra, 8, axis=1, mode='nearest'); go = smooth(.235, .125, Z[..., 1]); rb = ra * (1 - go) + (.25 * ra + .75 * even) * go; Z[..., 0], Z[..., 2] = rb * np.sin(an), rb * np.cos(an); Z = drawn_in(Z); p0 = np.linspace(0, 1, n0); mid = Z[int(Z.shape[0] * .62)]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))]
    b = np.abs(s - np.interp(.5, p0, s)); e = np.minimum(s, s[-1] - s); want = np.where(b < .50, .00100, np.where(e < .46, .00118, .0019)); want = nd.gaussian_filter(want, 5, mode='nearest'); c = np.r_[0, np.cumsum(np.diff(s) / ((want[1:] + want[:-1]) / 2))]; cols = np.interp(np.linspace(0, c[-1], 2040), c, p0); say('mantle texel', round(c[-1] / 2040, 2), 'of what was asked')
    P = fit(Z, 980, cols); h, w = P.shape[:2]; q = outward(Part('mantle', 'Body Top', P)); t = np.linspace(0, 1, h)[:, None] * np.ones((1, w)); p = cols[None] * np.ones((h, 1)); low = run(P, 0); low = low[-1:] - low + .030; e = run(P, 1); m = np.interp(.5, cols, np.arange(w)); half = e[:, int(m)][:, None]; X = half - e; Xl, Xr = e, e[:, -1:] - e
    v_ = nd.gaussian_filter1d(P[..., 1], 40, axis=1, mode='nearest'); low = (v_ - v_[-1:].min()) * 1.045 + .030; X = nd.gaussian_filter(X, (30, 0), mode='nearest')
    velvet(q, X, low, seed=3, fold=24); q.relief += .0011 * (mnoise(X, low, (.05, .30), 3, 9) - .5)
    B, F = kept(work, 'back', back_work, lion, small_crown), kept(work, 'front', front_work); say('needlework'); f_ = edge(t); a_ = f_ + p * (tau - 2 * f_); d = opening(np.abs(np.arctan2(np.sin(a_), np.cos(a_))), nd.gaussian_filter1d(v_, 60, axis=1, mode='nearest')); clear_ = smooth(.016, .024, d)
    embroider(q, B.at(X, low), clear_); embroider(q, F.at(np.minimum(Xl, Xr), low), clear_ * (np.abs(X) > .80))
    z = braid(d, .017); embroider(q, (z, .5 + .5 * np.sin(tau * (P[..., 1] + np.arctan2(P[..., 0], P[..., 2]) * .4) / .0052), np.ones_like(z), 0 * z)); q.hole = smooth(-.0012, .0012, d)
    # A gold thread between velvet and ermine.
    for near_, at in ((np.minimum(Xl, Xr), .074), (low, .176)): c = np.sqrt(np.clip(1 - ((near_ - at) / .0040) ** 2, 0, 1)) * .0032; embroider(q, (c, .5 + .5 * np.sin(tau * (low + X) / .006), np.ones_like(c), 0 * c))
    q.albedo *= mix(np.array((.35, .25, .28)), np.ones(3), smooth(.0, .22, np.linspace(0, 1, h)))[:, None]
    HANG.update(tree=cKDTree(Z[::2, ::2].reshape(-1, 3)), p=np.broadcast_to(p0[None], Z.shape[:2])[::2, ::2].ravel(), t=np.broadcast_to(np.linspace(0, 1, Z.shape[0])[:, None], Z.shape[:2])[::2, ::2].ravel(), Z=Z)
    # The gleam goes over the lion from his left to his right, second half of its way (the crown has the first).
    glow_ = np.clip(.76 + X * .62 + (low - .6) * .16, .54, .98); return put(q, (22, 104), kind=LINED, motion=SHEET, weight=t, extra=p * (COLS - 1), double=True, heat=glow_)


# ==== ermine
LAYERS = 6


def ermine():
    K.update(pile=pile_card('pile', 250, 21), wisp1=wisp_card('wisp1', 170, 80, 22), wisp2=wisp_card('wisp2', 170, 80, 23), fur1=fur_card('fur1', 210, 116, 3, 4), fur2=fur_card('fur2', 210, 116, 4, 5), fur3=fur_card('fur3', 210, 116, 5, 3), tail=fur_card('tail', 150, 62, 6, 1, True), pelt=pelt_card('pelt', 150, 300, 8)); items.extend(K[n] for n in ('pile', 'wisp1', 'wisp2', 'fur1', 'fur2', 'fur3', 'tail', 'pelt'))
    Z = HANG['Z']; up = np.array((0, 1., 0)); R = np.random.default_rng(12)

    def roll(at, n, rows, card_every, spots_n, long, broad, phi, flow, tails, words, flat_=None, far_n=0, skip=None, cells=(44, 8), span=(2.75, -1.95), hair=.036, tile=.16, comb=None):
        """at(u, phi) -> point; u 0..1 along, phi round. Base, tufts, tails."""
        u, f = np.linspace(0, 1, n), np.linspace(pi, -pi, rows); G = np.stack([at(u, np.full(n, a)) for a in f]); third = (rows - 1) // 3
        for i in range(0, n - 1, card_every):
            for j in range(0, rows - 1, third):
                g = G[j:j + third + 1, i:i + card_every + 1]; c = G[:, i:i + card_every + 1].mean((0, 1)); g = g.transpose(1, 0, 2) if flat_ else g; m = words(g) if words else {}; Piece('Body Top', g, K['pelt'], out=c, normal=None, shade=np.where((v_ := np.broadcast_to(f[j:j + third + 1][:, None], (third + 1, G[j:j + third + 1, i:i + card_every + 1].shape[1])).T if flat_ else np.broadcast_to(f[j:j + third + 1][:, None], (third + 1, G[j:j + third + 1, i:i + card_every + 1].shape[1]))) > span[0], .38, np.where(v_ < span[1], .38, 1.02)), motion=SHEET if words else 0, sky=None, **m); pieces[-1].coat = True
                # From afar the coat itself is as full as the pile makes it.
                uu, ff = np.meshgrid(u[i:i + card_every + 1:2], f[j:j + third + 1], indexing='xy'); g2 = np.stack([at(uu[k_], ff[k_]) for k_ in range(len(ff))]); c2 = np.stack([at(uu[k_], ff[k_] + pi) for k_ in range(len(ff))]); on = smooth(-.25, .25, np.minimum(span[0] - ff, ff - span[1])); g2 = g2 + unit(g2 - (g2 + c2) / 2) * (hair * .50 * on)[..., None]; g2 = g2.transpose(1, 0, 2) if flat_ else g2; on = on.T if flat_ else on
                Piece('Body Top', g2, K['pelt'], out=c, near=False, far=True, shade=.42 + .74 * on, motion=SHEET if words else 0, sky=None, **(words(g2) if words else {})); pieces[-1].coat = True
        # The pile: layer over layer of standing hair, each a little higher and further along the comb.
        m0, n0 = cells[1] + 1, cells[0] + 1; u, f = np.linspace(0, 1, n0), np.linspace(*span, m0); B = np.stack([at(u, np.full(n0, a)) for a in f]); C0 = np.stack([(at(u, np.full(n0, a)) + at(u, np.full(n0, a + pi))) / 2 for a in f]); dU, dF = np.gradient(B, axis=1), np.gradient(B, axis=0); nn = unit(np.cross(dU, dF)); nn = nn * np.sign((nn * (B - C0)).sum(-1, keepdims=True).mean()); down = unit(dU if flat_ else dF); down = unit(down - nn * (down * nn).sum(-1, keepdims=True)); w0 = words(B) if words else {}
        U_, F_ = run(B, 1).mean(0) / tile, run(B, 0).mean(1) / tile; reps_u, reps_f = max(1, round(U_[-1])), max(1, round(F_[-1])); cu, cf = np.unique(np.linspace(0, cells[0], reps_u + 1).round().astype(int)), np.unique(np.linspace(0, cells[1], reps_f + 1).round().astype(int)); thin_out = np.clip(np.minimum(np.linspace(0, 1, m0), np.linspace(1, 0, m0)) * 5, .25, 1)[:, None]
        for q in range(1, LAYERS + 1):
            z = q / LAYERS; L_ = hair * thin_out * np.ones((1, n0)); G = B + (nn * (z * .62 - .10 * z * z)[..., None] if False else nn * (.62 * z - .14 * z * z)) * L_[..., None] + down * (.30 * z + .62 * z * z) * L_[..., None] - up * (.10 * z * z) * L_[..., None]
            for a0, a1 in zip(cu[:-1], cu[1:]):
                for b0, b1 in zip(cf[:-1], cf[1:]):
                    j = np.s_[b0:b1 + 1, a0:a1 + 1]; tr = (lambda v: np.swapaxes(v, 0, 1)) if flat_ else (lambda v: v); g = tr(G[j]); e_ = {k_: tr(v[j]) for k_, v in w0.items()}; e_['fold'] = tr((L_ * z * 1.2)[j]); Piece('Body Top', g, K['pile'], out=C0[j].mean((0, 1)), normal=tr(unit(nn + down * .25 * z)[j]), kind=PILE, heat=.10 + .78 * z, shade=.70 + .52 * z ** .8, motion=SHEETFUR if words else FUR, **e_); pieces[-1].coat = True
        def spot(u0, a):
            u0, a = np.array([u0]), np.array([a]); e = 1e-3; q = at(u0, a)[0]; du, da = at(np.minimum(u0 + e, 1), a)[0] - at(np.maximum(u0 - e, 0), a)[0], at(u0, a + e)[0] - at(u0, a - e)[0]; nn = unit(np.cross(du, da)); c = (at(u0, a)[0] + at(u0, a + pi)[0]) / 2; nn = nn if nn @ (q - c) > 0 else -nn; return q, nn, unit(du), unit(da)
        U = np.linspace(0, 1, 400); wide = np.linalg.norm(np.diff(np.stack([at(U, np.full(400, a)) for a in (0., pi / 2, pi)]), axis=1), axis=2).mean(0); cu = np.r_[0, np.cumsum(wide)]; cu /= cu[-1]
        for count, l, b, near, far in ((spots_n, long, broad, True, False), (far_n, long * 1.5, broad * 2.4, False, True)):
            L = []
            for i in range(count):
                u0 = float(np.interp((i + R.random()) / count, cu, U)); a = R.uniform(*phi); q, nn, du, da = spot(u0, a)
                if skip is not None and skip(q): continue
                L.append((q, nn, flow(q, nn, du, da, u0, a, R), 1., u0, a))
            # The lowest first: every tuft lies over the feet of those below.
            tufts([(q, nn, fl, s_, dict(motion=SHEETFUR if words else FUR, **({k_: float(v) for k_, v in words(q).items()} if words else {}))) for q, nn, fl, s_, *_ in L], l, b, near, far, 5 + count)
        # The black tips lie on the pile and follow its round.
        for u0, a in tails:
            if not .012 < u0 < .988: continue
            q, nn, du, da = spot(u0, a); t = np.linspace(0, 1, 3); l, b = .062 * R.uniform(.88, 1.12), .029 * R.uniform(.9, 1.1); e = 1e-3; su, sa = (np.linalg.norm(at(np.array([min(u0 + e, 1)]), np.array([a]))[0] - at(np.array([max(u0 - e, 0)]), np.array([a]))[0]) / (2 * e), np.linalg.norm(at(np.array([u0]), np.array([a + e]))[0] - at(np.array([u0]), np.array([a - e]))[0]) / (2 * e))
            if skip is not None and skip(q): continue
            turn = R.normal(0, .18); along, over = l * cos(turn), l * sin(turn); U0 = u0 + (along if flat_ else over) * t / su; A0 = a - (over if flat_ else along) * t / sa; rows3 = []
            for v in (-.5, .5): rows3.append(at(np.clip(U0 + (0 if flat_ else v * b / su), 0, 1), A0 + (v * b / sa if flat_ else 0)))
            G = np.stack(rows3, 1); c0 = np.stack([(at(np.array([x]), np.array([y]))[0] + at(np.array([x]), np.array([y + pi]))[0]) / 2 for x, y in zip(np.clip(U0, 0, 1), A0)]); up_ = unit(G.mean(1) - c0); G = G + (up_ * (hair * np.array((.48, .60, .54)))[:, None])[:, None]; m = words(G) if words else {}; Piece('Body Top', G, K['tail'], normal=nn, far=True, flip=(np.cross(G[0, 1] - G[0, 0], G[1, 0] - G[0, 0]) @ nn) < 0, motion=SHEETFUR if words else FUR, fold=hair * .6, **m)

    # The collar: a heavy roll from one clasp round behind the head to the other.
    g0 = radians(23)
    def collar(u, f):
        g = g0 + (tau - 2 * g0) * u; e = np.minimum(u, 1 - u) * (tau - 2 * g0); full = smooth(-.16, .62, e); back_ = np.clip(-np.cos(g), 0, 1); c_r, c_y = .334 + .030 * full - .004 * back_, 1.178 + .026 * full + .010 * back_; hr, hy = .034 + .050 * full, .046 + .088 * full - .012 * back_; end = np.sqrt(np.clip(e / .05, .02, 1)); hr, hy = hr * end, hy * end; bump_ = 1 + .05 * np.sin(g * 5 + 1.3 * np.sin(g * 2) + f) + .03 * np.sin(g * 11 + 2 * f)
        o, v = np.cos(f) * hr * bump_, np.sin(f) * hy * bump_; tilt = .30 * full; return ring(c_r + o * cos(1) / cos(1) - v * tilt * .75, g, c_y + v - o * tilt * .2)
    def flow_c(q, nn, du, da, u0, a, R): return -da * (1 if a > -2.0 else -1) * 1. + unit(q * (1, 0, 1)) * .30 + du * R.normal(0, .22) - up * .20
    tl = [((i + .5 + .5 * (j % 2) + R.normal(0, .10)) / m, a + R.normal(0, .07)) for j, (a, m) in enumerate(((1.35, 14), (.72, 18), (.05, 18), (-.50, 16))) for i in range(m)]
    roll(collar, 31, 7, 10, 150, .066, .034, (-1.75, 2.35), flow_c, [(u0, a) for u0, a in tl if .015 < u0 < .985], None, far_n=0, cells=(36, 6), span=(2.85, -2.05), hair=.042)

    # Down both front edges.
    rows_ = np.linspace(.012, .965, 200)
    def strip(side):
        E = fit(Z, rows_, np.linspace(0, .12, 60) if side > 0 else 1 - np.linspace(0, .12, 60)); s = run(E, 1); pick = lambda x: np.stack([[np.interp(x, s[i], E[i, :, k_]) for k_ in range(3)] for i in range(len(E))]); A, B = pick(.004), pick(.060); C = (A + B) / 2; C = np.stack([nd.gaussian_filter1d(C[:, i], 6) for i in range(3)], 1); X_ = unit(np.stack([nd.gaussian_filter1d((B - A)[:, i], 6) for i in range(3)], 1)); D = unit(np.gradient(C, axis=0)); N_ = unit(np.cross(X_, D)); N_ *= np.sign((N_ * C * (1, 0, 1)).sum(1))[:, None]
        def f_(u, f):
            i = u * 199; j = [np.arange(200)]; g = lambda V: np.stack([np.interp(i, np.arange(200), V[:, k_]) for k_ in range(3)], 1); hw = .043 + .008 * u + .003 * np.sin(u * 31 + f); return g(C) + g(X_) * (np.cos(f) * hw)[:, None] + g(N_) * (np.sin(f) * (.030 + .006 * u) + .004)[:, None]
        return f_
    for side in (1, -1):
        def flow_s(q, nn, du, da, u0, a, R, side=side): return du * .95 - (da * np.sin(a)) * .75 + nn * .1 + unit(np.cross(du, nn)) * R.normal(0, .15) - up * .1
        roll(strip(side), 17, 7, 8, 30, .054, .030, (-.35, pi + .35), flow_s, [((i + .5) / 11, pi / 2 + (.55 if i % 2 else -.55) + R.normal(0, .08)) for i in range(11)], hang, flat_=True, far_n=0, cells=(18, 4), span=(pi + .55, -.55), hair=.030, skip=lambda q: q[1] < .10)

    # The hem, broad and resting on the floor.
    H_ = fit(Z, np.array((.86, .93, 1.)), 700)[1]; A_ = np.arctan2(H_[:, 0], H_[:, 2]); r_ = np.hypot(H_[:, 0], H_[:, 2]); r_ = .35 * r_ + .65 * nd.gaussian_filter1d(r_, 16, mode='nearest') + .016; A_ = np.unwrap(A_)
    def hem(u, f):
        a, r = np.interp(u, np.linspace(0, 1, 700), A_), np.interp(u, np.linspace(0, 1, 700), r_); b = 1 + .05 * np.sin(a * 13 + 2 * np.sin(a * 3)) + .03 * np.sin(a * 23 + f * 2); e = np.sqrt(np.clip(np.minimum(u, 1 - u) / .010, .03, 1)); return ring(r + np.cos(f) * .047 * b * e - np.sin(f) * .010, a, .090 + np.sin(f) * .080 * (.96 + .04 * b) * e)
    def flow_h(q, nn, du, da, u0, a, R): return -da * (1 if a > -2 else -1) + unit(q * (1, 0, 1)) * .22 + du * R.normal(0, .26) - up * .15
    tl = [((i + .5 + .5 * (j % 2) + R.normal(0, .12)) / m, a + R.normal(0, .10)) for j, (a, m) in enumerate(((1.10, 21), (.42, 25), (-.30, 22))) for i in range(m)]
    roll(hem, 61, 7, 12, 170, .058, .034, (-1.15, 2.2), flow_h, tl, hang, far_n=0, cells=(66, 4), span=(2.55, -1.75), hair=.034)


# ==== tunic, belt
def dense(front, n, lo=-pi, hi=pi, more=3.):
    """Angles, close together in front."""
    a = np.linspace(lo, hi, 4000); d = np.where(np.abs(a) < front, 1., 1 / more); d = nd.gaussian_filter1d(d, 60, mode='nearest'); c = np.r_[0, np.cumsum((d[1:] + d[:-1]) / 2)]; return np.interp(np.linspace(0, c[-1], n), c, a)


def tunic():
    h, w = 400, 760; a = dense(1.15, w)[None]; y = np.linspace(1.215, .735, h)[:, None]; r = .3035 + .012 * np.exp(-((y - 1.0) / .12) ** 2) * np.clip(np.cos(a), 0, 1) + .010 * smooth(.86, .76, y); r = r + .0045 * np.sin(a * 17 + 3 * np.sin(y * 9)) * smooth(1.0, .80, y) * np.abs(np.sin(a * .5 + .2)) ** .5
    q = outward(Part('tunic', 'Body Top', ring(r, a, y))); X = a * .31 * np.ones((h, 1)); Y = (y - .735) * np.ones((1, w)); velvet(q, X, Y, 21, fold=14, base='#5e0518', light='#8d0f2a', worn=.4)
    st = Stitch(-.34, .34, 0, .50)
    for s in (-1, 1):
        m = lambda *v: [(s * a_, b_) for a_, b_ in v]; st.laurel(m((.058, .115), (.074, .175), (.090, .235), (.128, .315)), 7, .060, .0135, .0038, spread=.70, first=.12, grow=(1.05, .85)); st.scroll((s * .118, .165), .024, 2.6 if s > 0 else pi - 2.6, 1.15 * s, .0046, .0028); st.sprig((s * .064, .125), .2 if s > 0 else pi - .2, .046, .0105, bend=.2 * s); st.scroll((s * .152, .245), .020, 3.0 if s > 0 else pi - 3.0, 1.1 * s, .0040, .0026)
    embroider(q, st.at(X, Y)); d = np.abs(X)
    for x0, wd in ((.0022, .0150), (.0185, .0110)): z = braid(d - x0, wd); embroider(q, (z * 1.15, .5 + .5 * np.sin(tau * (Y - d) / .0056), np.ones_like(z), 0 * z))
    q.relief -= .003 * np.exp(-(d / .0016) ** 2); put(q, (7, 40))
    # The standing collar, open in front.
    h, w = 110, 760; a = dense(1.0, w, more=2.5)[None]; y = np.linspace(1.246, 1.110, h)[:, None]; q = outward(Part('stand', 'Body Top', ring(.2875 + .012 * smooth(1.18, 1.11, y), a, y * np.ones_like(a)))); X = a * .29 * np.ones((h, 1)); Y = y * np.ones((1, w)); velvet(q, X, Y, 31, fold=9)
    d = (np.abs(X) - .010 - .42 * np.maximum(Y - 1.150, 0)) * .92; q.hole = np.where(Y > 1.140, smooth(-.001, .001, d), 1.); top = 1.246 - Y
    for f in (d, top): z = braid(f, .0165); embroider(q, (z * 1.2, .5 + .5 * np.sin(tau * (X + Y) / .0056), np.ones_like(z), 0 * z))
    put(q, (3, 36))


SKIRT = []


def skirt():
    """Two halves, open in front, hung on chains of their own."""
    h, w = 380, 600; v = np.linspace(0, 1, h)[:, None]; c = np.linspace(0, 1, w) ** 1.45; a0 = radians(1.2) + radians(4.6) * v ** 1.2; a = a0 + (pi - a0) * c[None]; y = .770 - .462 * v; fold = np.sin(a * 9 + .8 * np.sin(a * 2.3) + .5) * .5 + .30 * np.sin(a * 15.7 + 1.9)
    r = .326 + .072 * v ** 1.1 + .013 * fold * v * smooth(.05, .5, a) - .004 * np.cos(a) * v; P = ring(r, a, y + .006 * fold * v ** 3); q = outward(Part('skirt', 'Body Top', P)); X, Y = run(P, 1), run(P, 0); low = Y[-1:] - Y; velvet(q, X, low, 41, fold=16)
    st = Stitch(0, .60, 0, .50); st.cord(spline([(.052, .230), (.066, .150), (.108, .090), (.180, .074), (.255, .100)], 60), lambda t: .0050 - .0018 * t, n=80)
    for c_, r_, a0_, tu in (((.112, .138), .030, -1.7, 1.35), ((.196, .122), .027, -2.0, 1.25), ((.082, .218), .019, -2.6, 1.15), ((.282, .118), .024, -2.0, 1.2)): st.scroll(c_, r_, a0_, tu, .0050, .0030)
    for x, y_, an, l, b in ((.054, .220, 1.75, .060, .0125), (.053, .225, 1.05, .052, .0110), (.062, .165, .35, .046, .0105), (.072, .135, 2.75, .034, .0090), (.108, .090, 2.95, .046, .0105), (.140, .080, .55, .056, .0115), (.180, .074, 1.35, .066, .0125), (.185, .074, -.05, .050, .0105), (.250, .098, .65, .056, .0115), (.255, .100, 1.55, .056, .0110), (.255, .100, -.10, .048, .0100), (.112, .172, 1.35, .044, .0095)): st.sprig((x, y_), an, l, b, bend=.16)
    embroider(q, st.at(X, low))
    for f, wd in ((X, .030), (low, .036)):
        for x0, k_ in ((.0010, .62), (.66 * wd, .34)): z = braid(f - x0, wd * k_); embroider(q, (z * 1.3, .5 + .5 * np.sin(tau * (X - low) / .0058), np.ones_like(z), 0 * z))
    m = dict(motion=SHEET, kind=LINED, weight=v * np.ones((1, w)), double=True); u = np.linspace(0, 3, w)[None] * np.ones((h, 1)); f = np.interp(u, (0, 1, 2, 3), (0, 1, 2, 3)); put(q, (8, 22), extra=f + COLS, **m)
    z = Part('skirt2', 'Body Top', P * (-1, 1, 1), flip=not q.flip); z.same = q; z.relief = q.relief; put(z, (8, 22), extra=f + COLS + 4, **m)
    for s in (1, -1):
        for j in np.linspace(0, w - 1, 4).round().astype(int): SKIRT.append([P[int(i), j] * (s, 1, 1) for i in np.linspace(0, h - 1, 3)])


def belt():
    h, w = 124, 980; a = dense(1.1, w, more=2.6)[None]; v = np.linspace(-1, 1, h)[:, None]; y = .768 - .062 * v; q = outward(Part('belt', 'Body Top', ring(.3395 - .003 * v ** 2, a, y))); X = a * .34 * np.ones((h, 1)); Y = -v * .062 * np.ones((1, w)); d = .062 - np.abs(Y)
    q.relief = .0055 * np.sqrt(np.clip(1 - ((d - .0085) / .0085) ** 2, 0, 1)) + .0022 * np.sqrt(np.clip(1 - ((d - .0215) / .0030) ** 2, 0, 1)) * (.7 + .3 * np.sin(tau * X / .0062)); st = Stitch(-1.10, 1.10, -.06, .06, .0009)
    for s in (-1, 1):
        for i in range(6):
            x = .098 + .162 * i
            if i % 1 == 0: st.scroll((s * (x + .062), .004), .021, 2.9 if s > 0 else pi - 2.9, 1.2 * s, .0036, .0022); st.sprig((s * (x + .080), -.018), .9 if s > 0 else pi - .9, .040, .0085, bend=.2 * s); st.sprig((s * (x + .058), .020), -.7 if s > 0 else pi + .7, .030, .0070)
    q.relief += st.at(X, Y)[0] * .75 + .0016 * (noise((h, w), 16, 3, 61) - .5); gilt(q, 62); put(q, (4, 40), heat=np.clip(.25 + X * .5, .02, .48)); O = lambda x, y_, z=0.: ring(.3425 + z, x / .3425, y_)
    P = lambda *z: dict(motion=0)
    # The buckle: a sun of worked gold round the great ruby.
    at = O(0, .768, .004); o = (0, 0, 1.); g = lambda *v_: K[v_[0]]
    Piece('Body Top', lathe([(.040, .010), (.070, .007), (.073, -.006)], at, o, 18), K['plate'], shade=.8, out=at - (0, 0, .1), thin=(1, 2)); tube('Body Top', oval(at + (0, 0, .012), o, .062, .062, n=30), .0095, K['rope'], 7, True, 3, thin=(2, 2)); tube('Body Top', oval(at + (0, 0, .016), o, .0485, .0535, n=26), .0060, K['plate'], 6, True, thin=(2, 2))
    for i in range(8):
        t = tau * i / 8 + pi / 8 * 0; u = np.array((sin(t), cos(t), 0)); solid_leaf('Body Top', at + u * .064 + (0, 0, .004), u, o, .036 if i % 2 == 0 else .028, .0135, .010, K['plate'], seed=i, far=True); t += tau / 16; bead('Body Top', at + np.array((sin(t), cos(t), 0)) * .0775 + (0, 0, .004), .0068, K['plate'], 7)
    gem('Body Top', at + (0, 0, .014), o, .0430, .0485, .020, K['ruby'], n=12, rank=.72)
    for s, rk in ((-1, .66), (1, .78)):
        at = O(s * .148, .768, .004); o = unit(at * (1, 0, 1)); Piece('Body Top', lathe([(.0001, .006), (.030, .006), (.036, .0), (.034, -.005)], at, o, 18), K['plate'], shade=.8, out=at - o * .1); tube('Body Top', oval(at + o * .008, o, .0315, .0315, n=20), .0072, K['rope'], 6, True, 2, thin=(2, 2)); gem('Body Top', at + o * .008, o, .0245, .0245, .014, K['emerald'], n=10, rank=rk)


# ==== clasps and chain
def clasps():
    C = [ring(.392, s * radians(23.5), 1.172) for s in (-1, 1)]
    for s, at, rk in zip((-1, 1), C, (.54, .60)):
        o = unit(at * (1, 0, 1) + (0, .05, 0)); m = dict(motion=LINE, extra=float(COLS + 9 + (s > 0)), weight=1.)
        Piece('Body Top', lathe([(.026, .012), (.050, .006), (.053, -.003), (.030, -.018)], at, o, 16), K['plate'], shade=.85, out=at - o * .02, thin=(2, 2), **m); tube('Body Top', oval(at + o * .008, o, .0455, .0455, n=26), .0085, K['rope'], 7, True, 2, thin=(2, 2), **m); tube('Body Top', oval(at + o * .014, o, .0325, .0325, n=22), .0050, K['plate'], 6, True, thin=(2, 2), **m); gem('Body Top', at + o * .013, o, .0285, .0285, .017, K['ruby'], n=11, rank=rk, **m)
        for i in range(8): t = tau * (i + .5) / 8; r_ = unit(np.cross((0, 1, 0), o)); u_ = np.cross(o, r_); bead('Body Top', at + (r_ * cos(t) + u_ * sin(t)) * .0545 + o * .001, .0062, K['plate'], 6, **m)
    # A chain of worked links, lowest in the middle, with the stone.
    n = 15; x = np.linspace(-1, 1, n); sag = 1 - np.abs(x) ** 1.8; a = x * radians(20.5); L = ring(.388 - .036 * sag, a, 1.170 - .058 * sag); m = dict(motion=LINE, extra=float(COLS + 8)); D = unit(np.gradient(L, axis=0))
    for i in range(1, n - 1):
        w_ = float(sag[i]) ** .8 * .8; o = unit(L[i] * (1, 0, 1)); u = np.cross(o, D[i])
        if i == n // 2: continue
        if i % 2: tube('Body Top', np.stack([L[i] + D[i] * .0165 * cos(t) + (u if i % 4 == 1 else u * .8 + o * .5) * .0088 * sin(t) for t in np.linspace(0, tau, 13)]), .0036, K['plate'], 5, True, far=True, weight=w_, **m)
        else: bead('Body Top', L[i] + o * .001, .0085, K['plate'], 7, weight=w_, far=True, **m); solid_leaf('Body Top', L[i] - u * .004, -np.array((0, 1., 0)) if u[1] > 0 else np.array((0, -1., 0)), o, .022, .0062, .004, K['plate'], weight=w_, **m)
    at = L[n // 2] + (0, -.012, .010); o = np.array((0, 0, 1.)); m['weight'] = 1.
    for t in range(4): u = np.array((sin(t * pi / 2), cos(t * pi / 2), 0)); solid_leaf('Body Top', at + u * .021 - o * .002, u, o, .020 if t % 2 else .024, .0085, .006, K['plate'], far=True, **m)
    kite = np.array([(0, .034), (.013, .017), (.024, 0), (.013, -.019), (0, -.038), (-.013, -.019), (-.024, 0), (-.013, .017), (0, .034)]); f = lambda s_, z: np.stack([at + (x_ * s_, y_ * s_, z) for x_, y_ in kite])
    Piece('Body Top', np.stack((f(1., .001), f(.70, .014), f(.36, .018), f(.001, .018))), K['diamond'], kind=STONE, flat=True, heat=.57, far=True, out=at - o, **m); Piece('Body Top', np.stack((f(1.0, .007), f(1.14, .009), f(1.24, .002), f(1.10, -.006))), K['plate'], out=at - o * .02, far=True, **m)
    return [[ring(.390, 0, 1.176 - .028 * i) for i in range(3)]] + [[c + (0, .050 - .050 * i, 0) for i in range(2)] for c in C]


# ==== sleeves and boots
def limb(s): top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0)); d = unit(tip - top); y = -d; z = np.array((0, 0, 1.)); x = np.cross(y, z); return lambda a, b, c: top + x * np.asarray(a, float)[..., None] + y * np.asarray(b, float)[..., None] + z * np.asarray(c, float)[..., None]


def sleeves():
    first = {}
    for s, n in ((1, 'Arm Right'), (-1, 'Arm Left')):
        F = limb(s); h, w = 360, 400; t = np.linspace(0, 1, h)[:, None]; a = np.linspace(0, tau, w)[None]; y = .045 - .395 * t; r = np.interp(t, (0, .06, .20, .55, .85, 1), (.052, .070, .082, .094, .104, .100)); ph = a + .5 * np.sin(y * 14)
        full = smooth(.12, .5, t); r = r + full * (.0065 * np.sin(ph * 5 + 6 * y) + .0045 * np.sin(ph * 9 - 11 * y + 1)) + .0050 * np.sin(y * 62 + 2.2 * np.sin(a * 2 + 1) + a) * smooth(.45, .7, t) * smooth(1.02, .86, t); S = s
        out_ = lambda a_: (S * np.cos(a_), np.sin(a_)); P = F(r * S * np.cos(a), y * np.ones_like(a), r * np.sin(a)); q = Part('sleeve' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if not first:
            X = np.arctan2(np.sin(a), np.cos(a)) * .098 * np.ones((h, 1)); Y = (y + .35) * np.ones((1, w)); velvet(q, X, Y, 51, fold=12); st = Stitch(-.32, .32, 0, .40)
            for x0 in (0., .205, -.205):
                st.sprig((x0, .078), pi / 2, .072, .0140, bend=0)
                for s_ in (-1, 1): st.sprig((x0 + s_ * .006, .076), pi / 2 - s_ * .75, .058, .0120, bend=.2 * s_); st.scroll((x0 + s_ * .046, .086), .020, -pi / 2 if s_ > 0 else -pi / 2, 1.1 * s_, .0040, .0026); st.sprig((x0 + s_ * .040, .072), pi / 2 - s_ * 1.1, .042, .0090, bend=.2 * s_)
                st.dot((x0, .076), .0085)
            embroider(q, st.at(X, Y)); q.hole = np.ones((h, w)); put(q, (8, 14)); first['q'] = q
        else: q.same = first['q']; q.relief = first['q'].relief; put(q, (8, 14))
        # The cuff: broad, flared, two rails, a shield on its outer side.
        h, w = 150, 460; a = np.linspace(0, tau, w)[None]; u = np.linspace(0, 1, h)[:, None]; y = -.292 - .100 * u; r = .1075 + .010 * u + .003 * np.cos(2 * pi * u); P = F(r * S * np.cos(a), y * np.ones_like(a), r * np.sin(a)); q = Part('cuff' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if 'c' not in first:
            X = np.arctan2(np.sin(a), np.cos(a)) * .112 * np.ones((h, 1)); Y = (.5 - u) * .100 * np.ones((1, w)); d = .050 - np.abs(Y); q.relief = .0050 * np.sqrt(np.clip(1 - ((d - .009) / .009) ** 2, 0, 1)) + .0020 * np.sqrt(np.clip(1 - ((d - .0225) / .0028) ** 2, 0, 1)) * (.7 + .3 * np.sin(tau * X / .006)); st = Stitch(-.38, .38, -.05, .05)
            for i in range(-3, 4):
                for s_ in (-1, 1): st.scroll((i * .101 + s_ * .026, -.002), .017, pi / 2, 1.2 * s_, .0034, .0022)
                st.sprig((i * .101, -.020), pi / 2, .044, .0085, bend=0)
            q.relief += st.at(X, Y)[0] * .7 + .0014 * (noise((h, w), 15, 3, 71) - .5); gilt(q, 72); put(q, (4, 16), heat=0.); first['c'] = q
        else: q.same = first['c']; q.relief = first['c'].relief; put(q, (4, 16))
        o = F(s, 0, 0) - F(0, 0, 0); u_ = F(0, 1, 0) - F(0, 0, 0); z_ = np.array((0, 0, 1.)); b = np.linspace(0, tau, 15)
        for yy, r0, r1 in ((-.3925, .1165, .088), (-.2915, .1095, .096)): Piece(n, np.stack([F(r_ * np.cos(b), np.full(15, yy + d_), r_ * np.sin(b)) for r_, d_ in ((r0, 0), (r1, .003 if yy < -.35 else -.003), (r1 - .004, .03 if yy < -.35 else -.03))]), K['plate'], out=F(0, yy + (.05 if yy < -.35 else -.05), 0), shade=.55, far=True)
        # Shield: five corners, a boss, the stone.
        at = F(s * .117, -.315, 0); S5 = [(-.036, -.040), (.036, -.040), (.043, .012), (.024, .050), (0, .074), (-.024, .050), (-.043, .012), (-.036, -.040)]; g = lambda k_, z0: np.stack([at + z_ * (x_ * k_) + u_ * (y_ * k_ + (1 - k_) * .008) + o * (z0 - 3.2 * (x_ * k_) ** 2) for x_, y_ in S5])
        Piece(n, np.stack((g(1.02, -.012), g(1.02, .001), g(.93, .008), g(.80, .008), g(.74, .0035), g(.01, .0045))), K['plate'], out=at - o * .1, far=True); tube(n, oval(at + o * .008 + u_ * .008, o, .0215, .0255, up=u_, n=18), .0056, K['rope'], 6, True, 2, thin=(2, 2)); gem(n, at + o * .007 + u_ * .008, o, .0165, .0205, .013, K['ruby'], up=u_, n=10, rank=.88 if s < 0 else .94)
        for x_, y_ in ((-.028, -.030), (.028, -.030), (0, .052)): bead(n, at + z_ * x_ + u_ * y_ + o * (.007 - 3 * x_ * x_), .0052, K['pearl' if y_ > 0 else 'plate'], 7)


def boots():
    first = {}; prof = np.array([(.560, .110, .110, 0), (.420, .1105, .1105, 0), (.400, .1155, .1155, 0), (.300, .1150, .1150, 0), (.215, .1130, .1140, .002), (.150, .1110, .1170, .006), (.100, .1100, .1300, .016), (.062, .1080, .1450, .029), (.034, .1070, .1510, .033), (.024, .1050, .1500, .033), (.022, .1115, .1575, .033), (.0, .1115, .1575, .033)]); d = np.r_[0, np.cumsum(np.hypot(np.diff(prof[:, 0]), np.diff(prof[:, 2] + prof[:, 3])) + 1e-3)]; d /= d[-1]
    for s, n in ((1, 'Leg Right'), (-1, 'Leg Left')):
        h, w = 420, 380; x0 = s * .1292; t = np.linspace(0, 1, h); a = np.linspace(-pi, pi, w)[None]; I = [np.interp(t, d, prof[:, i])[:, None] for i in range(4)]; P = np.stack((x0 + I[1] * np.sin(a), I[0] * np.ones_like(a), I[3] + I[2] * np.cos(a) * np.where(np.cos(a) < 0, 1 - .25 * smooth(.12, .05, I[0]), 1)), -1); q = Part('boot' + n, n, P); c = P.mean(1, keepdims=True); q.flip = ((P - c) * q.normals()).sum() < 0
        if not first:
            y = I[0] * np.ones_like(a); X = a * .115 * np.ones((h, 1)); n1, n2 = noise((h, w), 40, 4, 81), noise((h, w), 3.2, 3, 82); crease = np.sin(y * 150 + 2.4 * np.sin(a * 2) + 6 * n1) * smooth(.24, .14, y) * smooth(.055, .09, y); q.relief = .0022 * crease * np.clip(np.cos(a) + .4, 0, 1) + .0005 * (n2 - .5); leather = mix(lin('#1c0b08'), lin('#4a231a'), np.clip(.45 + .9 * (n1 - .5) + .35 * crease + .3 * (n2 - .5), 0, 1)); q.albedo = leather; q.rough = .38 + .20 * n2; q.give[:] = .12
            cloth = smooth(.398, .404, y); q.albedo = mix(q.albedo, lin('#3a0410') * (.7 + .6 * n1[..., None]), cloth); q.rough = q.rough * (1 - cloth) + .85 * cloth; sole = smooth(.026, .022, y); z = braid(.424 - y, .022); embroider(q, (z, .5 + .5 * np.sin(tau * X / .006), np.ones_like(z), 0 * z)); g = lin('#c98a28') * (.7 + .6 * n1[..., None]); q.albedo = mix(q.albedo, g, sole); q.metal = np.maximum(q.metal, sole); q.rough = q.rough * (1 - sole) + .32 * sole; welt = np.exp(-((y - .031) / .004) ** 2); q.relief += .002 * welt; q.albedo *= (1 - .6 * np.exp(-((y - .038) / .003) ** 2))[..., None]
            put(q, (12, 14)); first['q'] = q
        else: q.same = first['q']; q.relief = first['q'].relief; put(q, (12, 14))
        b = np.linspace(-pi, pi, 15); f_ = lambda k_, y_: np.stack((x0 + .1115 * k_ * np.sin(b), np.full(15, y_), .033 + .1575 * k_ * np.cos(b) * np.where(np.cos(b) < 0, .75, 1)), -1); Piece(n, np.stack((f_(1., .0005), f_(.001, .0))), q.same if getattr(q, 'same', None) else q, uv=(.1, .30, .9, .42), shade=.6, out=(x0, .2, .03), far=True)
        # A gold band with a pointed plate in front.
        h, w = 130, 420; a = np.linspace(-pi, pi, w)[None]; u = np.linspace(0, 1, h)[:, None]; y = .222 - .078 * u; q = Part('band' + n, n, np.stack((x0 + (.1205 + .003 * u) * np.sin(a), y * np.ones_like(a), .003 + .006 * u + (.1235 + .004 * u) * np.cos(a)), -1)); c = q.P.mean(1, keepdims=True); q.flip = ((q.P - c) * q.normals()).sum() < 0
        if 'b' not in first:
            X, Y = a * .122 * np.ones((h, 1)), (.5 - u) * .078 * np.ones((1, w)); e = .039 - np.abs(Y); q.relief = .0045 * np.sqrt(np.clip(1 - ((e - .0075) / .0075) ** 2, 0, 1)); st = Stitch(-.40, .40, -.04, .04)
            for i in (-2, -1, 1, 2):
                for s_ in (-1, 1): st.scroll((i * .125 + s_ * .022, 0), .014, pi / 2, 1.15 * s_, .0030, .0020)
            q.relief += st.at(X, Y)[0] * .7; dia = np.abs(X) / .034 + np.abs(Y) / .030; q.relief += .0055 * np.clip((1 - dia) * 4, 0, 1) - .003 * np.clip((.62 - dia) * 5, 0, 1); q.relief += .0014 * (noise((h, w), 15, 3, 91) - .5); gilt(q, 92); put(q, (4, 14)); first['b'] = q
        else: q.same = first['b']; q.relief = first['b'].relief; put(q, (4, 14))
        b = np.linspace(-pi, pi, 15)
        for yy, r0, dz in ((.222, .1205, .003), (.144, .1235, .009)): Piece(n, np.stack([np.stack((x0 + r_ * np.sin(b), np.full(15, yy), dz + (r_ + .003) * np.cos(b)), -1) for r_ in (r0, r0 - .012)]), K['plate'], out=(x0, .183, 0), shade=.7)
        gem(n, (x0, .183, .1335), (0, 0, 1), .0105, .0125, .008, K['ruby'], n=8, rank=.98, far=False)


# ==== the crown
def crown():
    low = lambda a: 1.548 + .050 * np.clip(np.cos(a), 0, 1) ** 2 + .020 * np.clip(-np.cos(a), 0, 1) ** 2; HIGH = .100
    h, w = 124, 1500; a = np.linspace(-pi, pi, w)[None]; v = np.linspace(0, 1, h)[:, None]; r = .2860 - .010 * v + .0022 * np.cos(tau * v); P = ring(r, a, low(a) + HIGH * (1 - v)); q = Part('band', 'Head Top', P, closed=True); q.flip = (q.normals()[60, ::50] * (P[60, ::50] * (1, 0, 1))).sum() < 0; X = a * .283 * np.ones((h, 1)); Y = (.5 - v) * HIGH * np.ones((1, w)); d = HIGH / 2 - np.abs(Y)
    q.relief = .0068 * np.sqrt(np.clip(1 - ((d - .0100) / .0100) ** 2, 0, 1)) + .0026 * np.sqrt(np.clip(1 - ((d - .0245) / .0032) ** 2, 0, 1)) * (.62 + .38 * np.sin(tau * X / (.283 * tau / 270))); st = Stitch(-.90, .90, -.05, .05)
    for i in range(20):
        x = (i - 9.5) * tau * .283 / 20
        for s_ in (-1, 1): st.scroll((x + s_ * .0195, -.001), .0125, pi / 2, 1.2 * s_, .0028, .0018)
        st.sprig((x, -.016), pi / 2, .032, .0065, bend=0)
    q.relief += st.at(X, Y)[0] * .60 + .0016 * (noise((h, w), 16, 4, 101) - .5); gilt(q, 102); mark = lambda P_: np.clip(.25 + P_[..., 0] * .60 + (P_[..., 1] - 1.75) * .22, .02, .48); put(q, (5, 44), heat=mark(P))
    b = np.linspace(-pi, pi, 33); inner = np.stack((ring(.2860, b, low(b) + HIGH), ring(.2720, b, low(b) + HIGH + .001), ring(.2660, b, low(b) + HIGH * .5), ring(.2640, b, low(b) + .001), ring(.2760, b, low(b)))); Piece('Head Top', inner[:3], K['plate'], shade=.55, out=(0, 5., 0), thin=(1, 2)); Piece('Head Top', inner[2:], K['plate'], shade=.5, flip=True, thin=(1, 2)); G = inner[2:]; pieces[-2].flip = ((G * (1, 0, 1)) * np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))).sum() > 0; pieces[-1].flip = pieces[-2].flip
    lean = radians(9)

    def frame(a0):
        o = np.array((sin(a0), 0, cos(a0))); r_ = np.array((cos(a0), 0, -sin(a0))); u_ = np.array((0, cos(lean), 0)) + o * sin(lean); n_ = o * cos(lean) - np.array((0, sin(lean), 0)); base = ring(.2815, a0, float(low(np.array(a0))) + HIGH - .004)
        def F(x, y, z=0.): x, y, z = (np.asarray(v_, float)[..., None] for v_ in (x, y, z)); return base + r_ * x + u_ * y + n_ * (z - 1.55 * x ** 2 * (1 - .2 * y / .2))         # it follows the round of the band
        return F, r_, u_, n_
    def gold(shape, *q_, **m): shape('Head Top', *q_, **m)
    for i in range(10):
        a0 = tau * i / 10; tall = i in (0, 5); F, r_, u_, n_ = frame(a0); hw, hh, yc = (.0465, .0640, .098) if tall else (.0345, .0465, .072); stone_ = 'ruby' if i in (0, 5, 2, 8, 3, 7) else 'emerald'; w1, h1 = hw + .0095, hh + .0095; hot = float(mark(F(0, yc))); m = dict(heat=hot); tt = np.linspace(0, tau, 27)
        # Setting: a plate behind, a twisted rim, a smooth one round the stone.
        c = F(0, yc); tt = np.linspace(0, tau, 15); Piece('Head Top', np.stack([F(k_ * w1 * np.cos(tt), yc + k_ * h1 * np.sin(tt), z) for k_, z in ((1.10, -.010), (.93, .0125), (.74, .004))]), K['plate'], shade=.85, out=c - n_ * .05, far=True, **m); Piece('Head Top', np.stack([F(k_ * w1 * np.cos(tt[::2]), yc + k_ * h1 * np.sin(tt[::2]), -.010) for k_ in (1.10, .001)]), K['plate'], shade=.75, out=c + n_ * .05, **m)
        tt = np.linspace(0, tau, 27); gold(tube, F(1.05 * w1 * np.cos(tt), yc + 1.05 * h1 * np.sin(tt), .003), .0088 if tall else .0074, K['rope'], 7, True, 3, thin=(2, 2), **m)
        o = n_; gem('Head Top', F(0, yc, .007), o, hw, hh, .026 if tall else .020, K[stone_], up=u_, n=12, rank=((a0 / tau + .5) % 1) * .5)
        # Small leaves round the rim, the lily on top.
        for g in ((.62, 1.06, 1.52, 2.04) if tall else (.66, 1.18, 1.74)):
            for s_ in (-1, 1): x, y = s_ * sin(g) * w1 * 1.10, yc + cos(g) * h1 * 1.10; way = unit(r_ * s_ * sin(g + .10) + u_ * cos(g + .10)); solid_leaf('Head Top', F(x, y, .001), way, n_, .030 if tall else .024, .0105 if tall else .0088, .007, K['plate'], bend=.10, seed=int(g * 9), **m)
        top = yc + h1 * 1.08; big = 1.22 if tall else 1.; solid_leaf('Head Top', F(0, top - .004, .001), u_, n_, .070 * big, .0165 * big, .012, K['plate'], whole=True, far=True, seed=i, wide_at=.46, **m)
        for s_ in (-1, 1): solid_leaf('Head Top', F(s_ * .006, top - .002, .002), unit(u_ + r_ * s_ * .95), n_, .040 * big, .0110 * big, .009, K['plate'], far=True, bend=.12, seed=i + 1, **m); solid_leaf('Head Top', F(s_ * .008, top + .000, .002), unit(u_ * .25 + r_ * s_), n_, .030 * big, .0085 * big, .007, K['plate'], bend=.15, seed=i + 2, **m)
        bead('Head Top', F(0, top + .006, .010), .0092 * big, K['pearl'], 9, sky=1., far=tall)
        # Between two settings: an open ring of scrolls with a leaf and a pearl on it.
        F, r_, u_, n_ = frame(a0 + tau / 20); m = dict(heat=float(mark(F(0, .05)))); tt = np.linspace(0, tau, 21); gold(tube, F(.0315 * np.cos(tt), .040 + .0385 * np.sin(tt), -.001), .0076, K['rope'], 6, True, 2, thin=(2, 2), **m)
        for s_ in (-1, 1): u0 = np.linspace(0, 1, 15); an = -pi / 2 + s_ * u0 * 1.25 * tau * .75; rr = .021 * (1 - .72 * u0); gold(tube, F(s_ * .047 + rr * np.cos(an) * 1., .024 + rr * np.sin(an), .003), .0056 * (1.1 - .5 * u0), K['plate'], 5, False, thin=(2, 2), **m)
        solid_leaf('Head Top', F(0, .080, .001), u_, n_, .046, .0125, .009, K['plate'], far=True, seed=i, **m)
        for s_ in (-1, 1): solid_leaf('Head Top', F(s_ * .008, .080, .001), unit(u_ * .55 + r_ * s_), n_, .030, .0085, .007, K['plate'], bend=.12, seed=i + 3, **m)
        bead('Head Top', F(0, .086, .010), .0082, K['pearl'], 8, sky=1.)
    # Studs on the band: a ruby lozenge in front and behind, then pearl, emerald, pearl, ruby.
    for i in range(20):
        a0 = tau * i / 20; at = ring(.2840, a0, float(low(np.array(a0))) + HIGH * .5); o = np.array((sin(a0), .07, cos(a0))); rk = ((a0 / tau + .5) % 1) * .5
        if i % 10 == 0: tube('Head Top', np.stack([at + np.array((cos(a0), 0, -sin(a0))) * x + np.array((0, 1, 0)) * y + unit(o) * .004 for x, y in ((0, .025), (.023, 0), (0, -.025), (-.023, 0), (0, .025))]), .0045, K['plate'], 5, True); gem('Head Top', at + unit(o) * .002, o, .0200, .0220, .014, K['ruby'], n=4, rank=rk)
        elif i % 2: bead('Head Top', at + unit(o) * .001, .0094, K['pearl'], 9, sky=1.); tube('Head Top', oval(at, o, .0112, .0112, n=12), .0030, K['plate'], 5, True)
        else: tube('Head Top', oval(at + unit(o) * .002, o, .0150, .0150, n=14), .0042, K['plate'], 5, True, thin=(2, 2)); gem('Head Top', at + unit(o) * .002, o, .0130, .0130, .010, K['emerald' if i % 4 == 2 else 'ruby'], n=8, rank=rk)
    # The velvet cap, puffed and gathered to a knot.
    h, w = 260, 520; a = np.linspace(-pi, pi, w)[None]; rho = np.linspace(1, .0, h)[:, None]; puff = np.abs(np.sin(a * 5 + .15 * np.sin(rho * 9))) ** .7; y = 1.655 + .185 * np.sqrt(np.clip(1 - rho ** 2.5, 0, 1)) + (.022 * puff - .008) * rho * (1 - rho) * 4; r = .272 * rho * (1 + .030 * puff * (1 - rho) * 4 * rho); P = ring(r + 1e-5, a, y + .018 * np.cos(a) * rho); q = Part('cap', 'Head Top', P, closed=True); q.flip = (q.normals()[h // 2, ::40] * (P[h // 2, ::40] - (0, 1.5, 0))).sum() < 0
    velvet(q, a * .16 * np.ones((h, 1)), rho * .28 * np.ones((1, w)), 111, fold=9, base='#6d0418', light='#a50f2e'); q.albedo *= (.45 + .55 * puff ** .6)[..., None]; put(q, (7, 30)); bead('Head Top', (0, 1.848, 0), .016, K['plate'], 10, far=True)


def cards():
    K['plate'] = c = Card('plate', 170, 170); n, m = noise((170, 170), 38, 4, 201), noise((170, 170), 9, 3, 202); scr = noise((170, 170), (1.6, 60), 2, 203); c.albedo = mix(mix(lin('#9c5d14'), lin('#dc9a2c'), smooth(.25, .6, n)), lin('#ffd678'), smooth(.55, .9, m) * .5); c.metal[:] = 1; c.rough = np.clip(.23 + .25 * (n - .5) + .14 * (scr - .5), .08, 1); c.height = 1.2 * m + .5 * scr
    K['rope'] = c = Card('rope', 40, 340); a = np.linspace(0, 1, 40)[:, None]; x = np.arange(340)[None]; tw = .5 + .5 * np.sin(tau * (x / 20 + a * 2)); n = noise((40, 340), 30, 4, 9); c.albedo = mix(lin('#b06f22'), lin('#f4bf58'), smooth(.05, .70, tw)) * (.80 + .4 * n[..., None]); c.metal[:] = 1; c.rough = .22 + .25 * n; c.height = tw ** .6 * 1.7; c.ao = np.clip(.74 + .4 * tw, 0, 1)
    K['ruby'], K['emerald'], K['diamond'], K['pearl'] = swatch('ruby', 32, '#b40518', .1, .05, wear=.10), swatch('emerald', 32, '#067a38', .1, .05, wear=.10), swatch('diamond', 32, '#d3e2f2', .1, .05, wear=.05), swatch('pearl', 32, '#eadccd', 0, .16, .5, wear=.06)
    items.extend(K[n] for n in ('plate', 'rope', 'ruby', 'emerald', 'diamond', 'pearl'))


def chains(more):
    """0..17 the mantle from his left front edge round the back to the right one, 18..25 the halves of the tunic's skirt, 26 the chain with the stone, 27 28 the clasps."""
    Z = HANG['Z']; L = []; r = lambda P: [[round(float(v), 4) for v in p] for p in P]
    for i in range(COLS):
        c = fit(Z, np.linspace(0, 1, 5), np.array([i / (COLS - 1)]))[:, 0]; c[-1, 1] = max(c[-1, 1], .055); L.append(dict(at=r(c), side=i + 1 if i < COLS - 1 else -1, on='body', stiff=1.25, weight=2.0, damp=1.25, wind=1.05, thick=.050))
    for i, P in enumerate(SKIRT): L.append(dict(at=r(P), side=i % 4 < 3 and COLS + i + 1 or -1, on='body', stiff=1.5, weight=1.3, damp=1.1, wind=.6, thick=.028))
    for i, P in enumerate(more): L.append(dict(at=r(P), side=-1, on='body', stiff=(.35, 1.6, 1.6)[i], weight=1.5, damp=.75, wind=.15, thick=.004))
    assert len(L) <= 32 and sum(len(c['at']) for c in L) <= 160, (len(L), sum(len(c['at']) for c in L)); return L


def build(rig_path, work, out, tex):
    rig = json.loads(Path(rig_path).read_text()); cards(); mantle(work); say('mantle'); ermine(); say('ermine', len(pieces), 'pieces'); tunic(); skirt(); belt(); links = clasps(); sleeves(); boots(); say('clothes'); crown(); say('crown', len(pieces), 'pieces'); say('atlas filled to', pack(items, SIDE))
    for q in parts:
        if getattr(q, 'same', None): q.at = q.same.at
    shade_all(rig_path); say('shade')
    for q in items:
        if isinstance(q, Part) and q.shaded is not None: q.albedo *= mix(np.array((.46, .34, .36)), np.ones(3), smooth(.06, .72, q.shaded)); q.shaded = .12 + .88 * q.shaded
    Path(tex).mkdir(parents=True, exist_ok=True); atlas(items, SIDE, tex, 'suit3'); f = Path(tex) / 'suit3_normal.png'; v = np.asarray(Image.open(f).convert('RGB'), float) / 127.5 - 1; v = unit(v.reshape(SIDE // 2, 2, SIDE // 2, 2, 3).mean((1, 3))); Image.fromarray(((v * .5 + .5) * 255 + .5).clip(0, 255).astype('u1')).save(f); say('pictures');          # (half the size of the paint: nobody sees it at arm's length, 2 MB less)
    M = Mesh(rig, SIDE); M.words = dict(chains=chains(links)); lines = [np.array(c['at']) for c in M.words['chains']]; plain = M.add
    def add(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., extra=0., fold=0.):
        if np.ndim(motion) == 0 and motion == LINE:
            L = lines[int(round(float(np.ravel(extra)[0])))]; x = np.broadcast_to(np.asarray(weight, float), (len(P),)).clip(0, 1) * (len(L) - 1); i = np.arange(len(L)); D = unit(np.gradient(L, axis=0)); pivot = np.stack([np.interp(x, i, L[:, j]) for j in range(3)], 1); axis = unit(np.stack([np.interp(x, i, D[:, j]) for j in range(3)], 1))
        plain(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion, pivot, axis, weight, extra, fold)
    M.add = add
    for q in parts:
        if getattr(q, 'same', None): bump(q)
        M.part(q, items)
    for p in pieces:
        if p.near: p.add(M, False)
        if p.far: p.add(M, True)
    M.write(Path(out) / 'suit3.bin'); say('mesh'); count = {}
    for p in pieces: g = p.G.shape; q = ('pile' if p.kind == PILE else 'tufts' if p.normal is not None else 'coat' if getattr(p, 'coat', 0) else p.socket) + (' near' if p.near else ' far'); count[q] = count.get(q, 0) + 2 * (g[0] - 1) * (g[1] - 1)
    for q in parts: count[q.name] = 2 * (len(q.grid()[0]) - 1) * (len(q.grid()[1]) - 1)
    say('triangles', count)


if __name__ == '__main__': build(sys.argv[1], Path(sys.argv[2]), sys.argv[3], sys.argv[4])
