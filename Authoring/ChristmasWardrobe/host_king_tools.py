"""Tools of the king's: small pieces that share pictures, needlework drawn flat and laid on cloth, fur, cut stones, shade.
(Pieces, stones and shade follow HostSuitShader/lady/lady.py.) Metres, x right, y up, z forward."""
import sys
from math import pi, tau, sin, cos, radians
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'HostSuitShader/lady'))
from host_sculpt import Part, Card, Mesh, lin, mix, noise, smooth, blur, unit, spline
SIDE = 2048
CLOTH, METAL, STONE, LINED, PILE = 7, 7, 8, 9, 10                                 # kinds of light, King.cginc (velvet and gold tell themselves apart by the mask)
SHEET, LINE, FUR, SHEETFUR = 30, 31, 23, 24                   # movements
parts, items, pieces, K = [], [], [], {}


def put(q, low, **k):
    q.low = low; q.kind = q.kind or CLOTH; q.heat = 0.
    for a, v in k.items(): setattr(q, a, v)
    parts.append(q)
    if not getattr(q, 'same', None): items.append(q)
    return q


def fit(P, h, w):
    """A grid of points brought to h x w (or to given rows and columns), smoothly."""
    a = np.linspace(0, P.shape[0] - 1, h) if np.ndim(h) == 0 else np.asarray(h) * (P.shape[0] - 1); b = np.linspace(0, P.shape[1] - 1, w) if np.ndim(w) == 0 else np.asarray(w) * (P.shape[1] - 1)
    q = np.meshgrid(a, b, indexing='ij'); return np.stack([nd.map_coordinates(P[..., i], q, order=3, mode='nearest') for i in range(P.shape[2])], -1)


def run(P, axis):
    d = np.linalg.norm(np.diff(P, axis=axis), axis=2); return np.concatenate((np.zeros_like(np.take(d, [0], axis)), np.cumsum(d, axis)), axis)


def valleys(q, s=18):
    """-1 in the hollow of a fold .. 1 on its back."""
    P, N = q.P, q.normals(); L = np.stack([blur(P[..., i], s) for i in range(3)], -1) - P; k = -(L * N).sum(-1); return np.clip(k / (np.percentile(abs(k), 92) + 1e-9), -1, 1)


def mnoise(X, Y, cell, octaves=3, seed=0, gain=.5):
    """Noise by metres, 0..1. cell: one size, or (along X, along Y)."""
    cx, cy = np.broadcast_to(np.asarray(cell, float), (2,)); g = np.random.default_rng(seed).random((128, 128)); out, amp, tot = 0., 1., 0.
    for o in range(octaves): out = out + amp * nd.map_coordinates(g, [(Y / cy * 2 ** o + 17.3 * o) % 128, (X / cx * 2 ** o + 9.1 * o) % 128], order=2, mode='grid-wrap'); tot += amp; amp *= gain
    return np.clip(out / tot, 0, 1)


# ==== small pieces that wear a card
class Piece:
    def __init__(s, socket, G, card, shade=1., near=True, far=False, kind=METAL, flip=None, uv=None, flat=False, heat=0., normal=None, sky=None, thin=None, out=None, **m):
        """out: a point inside it; the front looks away from it. thin: strides for the far mesh, which then gets a copy of its own."""
        s.socket, s.G, s.card, s.shade, s.near, s.far, s.kind, s.uv, s.flat, s.heat, s.normal, s.fixed, s.m = socket, np.asarray(G, float), card, shade, near, far, kind, uv, flat, heat, normal, sky, m
        if flip is None and out is not None: n = np.cross(np.gradient(s.G, axis=1), np.gradient(s.G, axis=0)); flip = ((s.G - np.asarray(out, float)) * n).sum() < 0
        s.flip = bool(flip); s.sky = 1.; pieces.append(s)
        if thin and near and not far:
            a, b = (np.unique(np.r_[np.arange(0, k, t), k - 1]) for k, t in zip(s.G.shape[:2], thin)); g = lambda v: v[np.ix_(a, b)] if np.ndim(v) == 2 and np.shape(v) == s.G.shape[:2] else v
            Piece(socket, s.G[np.ix_(a, b)], card, g(shade), False, True, kind, s.flip, uv, flat, g(heat), None if normal is None or np.ndim(normal) == 1 else np.asarray(normal)[np.ix_(a, b)], sky, **{k: g(v) for k, v in m.items()})

    def add(s, M, fine):
        G = s.G; r, c = G.shape[:2]; (y, x), (h, w) = s.card.at, s.card.size; a, b = np.meshgrid(np.linspace(0, 1, r), np.linspace(0, 1, c), indexing='ij')
        if s.uv is not None: u0, v0, u1, v1 = s.uv; a, b = v0 + (v1 - v0) * a, u0 + (u1 - u0) * b
        uv = np.stack(((x + 1.5 + b * (w - 3)) / SIDE, 1 - (y + 1.5 + a * (h - 3)) / SIDE), -1).reshape(-1, 2)
        N = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))); N = -N if s.flip else N; T = np.gradient(G, axis=1); T = unit(T - N * (T * N).sum(-1, keepdims=True)); S = np.sign((np.cross(N, T) * -np.gradient(G, axis=0)).sum(-1).mean()) or 1.
        if s.normal is not None: N = unit(N * .22 + np.asarray(s.normal, float)); T = unit(T - N * (T * N).sum(-1, keepdims=True))
        i = np.arange(r * c).reshape(r, c); q = [i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()]; tri = np.concatenate((np.stack((q[0], q[1], q[2]), 1), np.stack((q[0], q[2], q[3]), 1)))
        P, n, t = G.reshape(-1, 3), N.reshape(-1, 3), T.reshape(-1, 3); tri = tri[np.linalg.norm(np.cross(P[tri[:, 1]] - P[tri[:, 0]], P[tri[:, 2]] - P[tri[:, 0]]), axis=1) > 1e-9]; f = lambda v: np.broadcast_to(np.asarray(v, float), (r, c)).reshape(-1)
        if s.flat:
            k = tri.reshape(-1); P, t, uv = P[k], t[k], uv[k]; g = np.cross(P[1::3] - P[::3], P[2::3] - P[::3]); g = np.repeat(unit(g), 3, 0); d = (g * n[k]).sum(-1, keepdims=True); g = g * np.where(d < 0, -1, 1); n = g; t = unit(np.cross(n, np.cross(t, n) + 1e-6)); tri = np.arange(len(k)).reshape(-1, 3); f0 = f; f = lambda v: f0(v)[k]
        Mesh.wind(P, n, tri); m = dict(s.m); w_ = {a: f(m.pop(a, 0.)) for a in ('weight', 'extra', 'fold')}
        M.add(s.socket, 2 if fine else 0, False, P, n, t, S, uv, tri, np.column_stack((np.clip(f(s.shade), 0, 1.98) * .502, f(s.heat), np.full(len(P), s.kind / 255), f(s.sky))), **m, **w_)


def lathe(prof, at, axis=(0, 1, 0), n=8, a0=0., oval=(1, 1), up=None):
    """Rows along the profile (radius, height), columns round."""
    ax = unit(np.array(axis, float)); s = unit(np.cross(ax, up if up is not None else (0, 0, 1) if abs(ax[2]) < .9 else (1, 0, 0))); b = np.cross(ax, s); a = np.linspace(0, tau, n + 1) + a0
    return np.stack([np.array(at) + ax * h + (s * np.cos(a)[:, None] * oval[0] + b * np.sin(a)[:, None] * oval[1]) * r for r, h in prof])


def bead(socket, at, r, card, n=8, **m):
    n = 5 if n < 8 else 6 if n < 10 else 8; Piece(socket, lathe([(r * sin(t) + 1e-5, r * cos(t)) for t in np.linspace(0, pi, 4 if n < 8 else 5)], at, n=n), card, out=at, **m)


def tube(socket, S, r, card, n=6, closed=False, reps=1, up=(0, 0, 1), squash=1., **m):
    """A cord along the points S, r a number or one for each."""
    # As few rings and sides as the eye needs; the picture has the twist.
    S = np.asarray(S, float); k0 = len(S) - 1; k1 = max(4, int(round(k0 * (.50 if k0 > 12 else .75)))); j0 = np.linspace(0, k0, k1 + 1); pick = lambda v: np.interp(j0, np.arange(k0 + 1), v) if np.ndim(v) == 1 and len(v) == k0 + 1 else v; r = pick(r); m = {a_: pick(v) for a_, v in m.items()}; S = np.stack([np.interp(j0, np.arange(k0 + 1), S[:, i]) for i in range(3)], 1); n = min(n, 5); d = unit(np.gradient(np.concatenate((S[-2:-1], S, S[1:2])), axis=0)[1:-1] if closed else np.gradient(S, axis=0)); up = np.asarray(up, float); o = unit(np.cross(d, up)); b = np.cross(d, o); a = np.linspace(0, tau, n + 1); rr = np.broadcast_to(np.asarray(r, float), (len(S),))[:, None]
    G = np.stack([S + (o * cos(t) + b * sin(t) * squash) * rr for t in a]); k = len(S) - 1; step = max(1, int(np.ceil(k / reps)))
    for i in range(0, k, step):
        j = slice(i, min(i + step, k) + 1); g = {a_: (v[j] if np.ndim(v) == 1 and len(v) == len(S) else v) for a_, v in m.items()}; Piece(socket, G[:, j], card, out=S[j].mean(0) if False else None, flip=((G[:, j] - S[None, j]) * np.cross(np.gradient(G[:, j], axis=1), np.gradient(G[:, j], axis=0))).sum() < 0, **g)


def solid_leaf(socket, at, up, out, long, half, thick, card, bend=0., ridge=1., seed=0, wide_at=.42, whole=False, **m):
    """A pointed leaf with a sharp ridge, front and back, from its foot at `at`."""
    at, u, o = np.asarray(at, float), unit(np.asarray(up, float)), unit(np.asarray(out, float)); r = unit(np.cross(u, o)); t = np.array((0, .16, wide_at, .76, 1.)) if whole else np.array((0, wide_at * .9, .78, 1.)); w = np.array((.34, .72, 1., .54, .02) if whole else (.42, 1., .52, .02)) * half
    for face in (1,):
        G = np.stack([np.stack([at + u * long * a + o * (bend * long * a * a + face * thick * (1 - abs(v)) * (1 - .55 * a) * ridge) + r * v * b for v in (-1, 0, 1)]) for a, b in zip(t, w)]); q = .13 * (seed % 5)
        Piece(socket, G, card, uv=(q, q, q + .30, q + .36), flip=(np.cross(G[2, -1] - G[2, 0], G[3, 1] - G[1, 1]) @ (o * face)) < 0, **m)


def gem(socket, at, out, w, h, deep, card, up=(0, 1, 0), n=10, rank=0., **m):
    n = min(n, 10)
    """A cut stone, its table outwards: girdle, crown facets in two rows, table."""
    o = unit(np.array(out, float)); r = unit(np.cross(up, o)); u = np.cross(o, r); a = np.linspace(0, tau, n + 1) + pi / n; at = np.array(at, float); ring = lambda k, z, t=0.: at + o * z + (r * np.cos(a + t)[:, None] * w + u * np.sin(a + t)[:, None] * h) * k
    Piece(socket, np.stack((ring(1.03, -.06 * deep), ring(.82, deep * .62, pi / n), ring(.54, deep * .98), ring(.001, deep))), card, kind=STONE, flat=True, heat=rank, flip=False, out=at - o * .5, sky=1., **{'far': True, **m}); pieces[-1].flip = ((pieces[-1].G[1:3] - at) * np.cross(np.gradient(pieces[-1].G, axis=1), np.gradient(pieces[-1].G, axis=0))[1:3]).sum() < 0


def oval(at, out, w, h, up=(0, 1, 0), n=20):
    o = unit(np.array(out, float)); r = unit(np.cross(up, o)); u = np.cross(o, r); a = np.linspace(0, tau, n + 1); return np.array(at, float) + r * np.cos(a)[:, None] * w + u * np.sin(a)[:, None] * h


def swatch(name, size, colour, metal=0., rough=.4, give=0., seed=0, wear=.12, height=0.):
    c = Card(name, size, size); n = noise((size, size), size / 5, 4, seed); c.albedo = np.clip(lin(colour)[None, None] * (1 - wear + 2 * wear * n[..., None]), 0, 1); c.metal[:] = metal; c.rough = np.clip(rough + .18 * (n - .5), .04, 1); c.give[:] = give; c.height = n * height; return c


# ==== needlework: drawn flat in metres, then laid on the cloth
DARK, GOLD, PALE = lin('#5d3109'), lin('#cf8f25'), lin('#ffd772')


def kept(work, name, make, *of):
    """A drawing is made once and kept until its hand (the code) changes."""
    import hashlib, inspect
    f = Path(work) / f'{name}.npz'; mark = hashlib.md5(''.join(inspect.getsource(o) for o in (make, Stitch) + of).encode()).hexdigest()
    if f.exists():
        z = np.load(f)
        if str(z['mark']) == mark: s = Stitch.__new__(Stitch); s.x0, s.y0, s.px = z['at']; s.H, s.T, s.R, s.L = z['H'], z['T'], z['R'], z['L']; s.h, s.w = s.H.shape; return s
    s = make(); np.savez_compressed(f, mark=mark, at=(s.x0, s.y0, s.px), H=s.H, T=s.T, R=s.R, L=s.L); return s


class Stitch:
    """H: how far the thread stands over the cloth (m); G: 1 where it is gold; way: across the thread's hatch; R: 1 where a small ruby is sewn on."""
    def __init__(s, x0, x1, y0, y1, px=.0008):
        s.x0, s.y0, s.px = x0, y0, px; s.w, s.h = int((x1 - x0) / px), int((y1 - y0) / px); s.H, s.T, s.R = (np.zeros((s.h, s.w), np.float32) for _ in range(3)); s.L = np.ones((s.h, s.w), np.float32)

    def near(s, path, reach, n=36):
        """Pixels about the path: (slice, distance, side, how far along 0..1)."""
        q = np.asarray(path, float); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; t = np.linspace(0, 1, n); P = np.stack([np.interp(t * d[-1], d, q[:, i]) for i in (0, 1)], 1); lo, hi = P.min(0) - reach, P.max(0) + reach
        a0, a1 = max(int((lo[0] - s.x0) / s.px), 0), min(int((hi[0] - s.x0) / s.px) + 1, s.w); b0, b1 = max(int((lo[1] - s.y0) / s.px), 0), min(int((hi[1] - s.y0) / s.px) + 1, s.h)
        if a1 <= a0 or b1 <= b0: return None
        X, Y = np.meshgrid(s.x0 + (np.arange(a0, a1) + .5) * s.px, s.y0 + (np.arange(b0, b1) + .5) * s.px); best = np.full(X.shape, 9.); at = np.zeros(X.shape); sd = np.zeros(X.shape); a, e = P[:-1], P[1:] - P[:-1]
        for i in range(n - 1):
            k = np.clip(((X - a[i, 0]) * e[i, 0] + (Y - a[i, 1]) * e[i, 1]) / max(e[i] @ e[i], 1e-14), 0, 1); dx, dy = X - a[i, 0] - k * e[i, 0], Y - a[i, 1] - k * e[i, 1]; D = np.hypot(dx, dy); m = D < best; best[m] = D[m]; at[m] = ((i + k) / (n - 1))[m]; sd[m] = np.sign(e[i, 0] * dy - e[i, 1] * dx)[m]
        return np.s_[b0:b1, a0:a1], best, sd, at, d[-1]

    def lay(s, sl, z, hatch, light):
        m = z > s.H[sl]; s.H[sl][m] = z[m]; s.T[sl][m] = np.broadcast_to(hatch, z.shape)[m]; s.L[sl][m] = np.broadcast_to(light, z.shape)[m]

    def cord(s, path, width, high=None, n=60, base=0.):
        """A round twisted cord; width (half) a number or a function of 0..1."""
        w0 = width if np.isscalar(width) else max(width(k) for k in np.linspace(0, 1, 9)); q = s.near(path, w0 * 1.2, n)
        if q is None: return
        sl, d, sd, t, L = q; w = np.maximum(width if np.isscalar(width) else np.vectorize(width)(t), 3e-4); k = d / w; z = np.sqrt(np.clip(1 - k * k, 0, 1)) * w * .85 + base; s.lay(sl, np.where(k < 1, z, 0), .5 + .5 * np.sin(tau * (t * L / .0052 + sd * k * .55)), 1 - .25 * k)

    def leaf(s, path, half, high=.0042, base=0., point=1.):
        """Two swelling halves on a deep vein, stitches slanting off it."""
        q = s.near(path, half * 1.15, 30)
        if q is None: return
        sl, d, sd, t, L = q; w = np.maximum(half * np.sin(pi * np.clip(t * .94 + .04, 0, 1) ** .72) ** .85 * (1 - .10 * t), 1e-4); k = d / w; pillow = np.sqrt(np.clip(1 - (1.9 * k - .92) ** 2 * .98, 0, 1)); z = high * (.30 + .70 * pillow) * np.clip((1 - k) * 5, 0, 1) ** .6 * (.75 + .25 * np.sin(pi * t)) + base
        s.lay(sl, np.where((k < 1) & (t < .9999) & (t > .0001), z, 0), .5 + .5 * np.sin(tau * (t * L + d * 1.1) / .0042), .55 + .45 * smooth(0, .35, k) + .18 * (sd > 0))

    def sprig(s, at, a, long, half, bend=.18, **k):
        """A leaf from a point, by its angle."""
        d = np.array((cos(a), sin(a))); n = np.array((-d[1], d[0])); s.leaf([np.array(at) + d * long * u + n * bend * long * u * u for u in np.linspace(0, 1, 9)], half, **k)

    def scroll(s, c, r, a0, turns, w0=.0062, w1=.0034, **k):
        u = np.linspace(0, 1, 46); a = a0 + turns * tau * u; q = r * (1 - .80 * u ** .85); path = np.stack((c[0] + q * np.cos(a), c[1] + q * np.sin(a)), 1); s.cord(path, lambda t: w0 + (w1 - w0) * t, n=90, **k); e = path[-1]; s.dot(e, w1 * 1.9); return path

    def dot(s, at, r, high=None, ruby=False):
        q = s.near([at, (at[0] + 1e-5, at[1])], r * 1.2, 2)
        if q is None: return
        sl, d, *_ = q; z = np.sqrt(np.clip(1 - (d / r) ** 2, 0, 1)) * (high or r * .8); s.lay(sl, z, 1., 1.); s.R[sl][z > 0] = 1. if ruby else 0.

    def laurel(s, path, n, long, half, stem=.0038, spread=.62, first=.05, grow=(1., .72), tip=True):
        """A branch: a stem and leaves off both its sides, smaller to the end."""
        P = spline(np.asarray(path, float), 200); s.cord(P, lambda t: stem * (1.25 - .55 * t), n=110); d = unit(np.gradient(P, axis=0)); R = np.random.default_rng(int(abs(P[0, 0]) * 1e4) + n)
        for i in range(n):
            u = first + (1 - first) * (i + .5) / n * .97; k = int(u * 199); g = grow[0] + (grow[1] - grow[0]) * u; sd = 1 if i % 2 else -1; a = np.arctan2(d[k, 1], d[k, 0]) + sd * spread * R.uniform(.85, 1.15); s.sprig(P[k], a, long * g * R.uniform(.90, 1.10), half * g * R.uniform(.92, 1.08), bend=-sd * .22, base=.0004 * (i % 3))
        if tip: s.sprig(P[-1], np.arctan2(d[-1, 1], d[-1, 0]), long * grow[1] * 1.05, half * grow[1], bend=.02)

    def at(s, X, Y):
        """Sampled at metres: height, hatch, light, ruby."""
        q = [(Y - s.y0) / s.px - .5, (X - s.x0) / s.px - .5]; f = lambda A: nd.map_coordinates(A, q, order=1, mode='constant'); return f(s.H), f(s.T), f(s.L), f(s.R)


def embroider(q, Z, on=1., deep=1.):
    """Gold thread on the cloth of a Part: relief, paint, and its shadow on the velvet round it."""
    H, T, L, R = Z; H = H * on; c = smooth(.0003, .0009, H); m = min(q.metres()); near_ = np.clip(blur(c, .0045 / m) * 1.5, 0, 1) * (1 - c); q.albedo = q.albedo * (1 - .74 * near_ * deep)[..., None]; q.relief = q.relief + H + .00022 * (T - .5) * c - .0008 * near_
    k = np.clip(H / .0045, 0, 1); n = noise(q.size, 26, 3, 77); tone = np.clip(.10 + .62 * k * L + .22 * (T - .5) + .34 * (n - .5), 0, 1); gold = mix(mix(DARK, GOLD, smooth(0, .48, tone)), PALE, smooth(.50, 1.0, tone) * .85)
    q.albedo = mix(q.albedo, gold, c); q.metal = np.maximum(q.metal * (1 - c), c * .96); q.rough = q.rough * (1 - c) + c * (.36 + .16 * (1 - T) + .10 * (n - .5)); q.give = q.give * (1 - c); r = smooth(.4, .6, R) * c; q.albedo = mix(q.albedo, lin('#b3081c'), r); q.metal *= 1 - r * .65; q.rough = q.rough * (1 - r) + .10 * r; return c


def velvet(q, X, Y, seed=0, dark='#1d0108', base='#5b0517', light='#980f2e', fold=18, worn=.5):
    """Deep crimson pile: black-red in the folds, brushed lighter and darker in soft patches, a bloom where it turns away."""
    f = valleys(q, fold); big, mid, fine_ = mnoise(X, Y, (.16, .24), 3, seed), mnoise(X, Y, (.035, .06), 3, seed + 1), mnoise(X, Y, .0022, 2, seed + 2); t = np.clip(.52 + .42 * f + .55 * (big - .5) + .34 * (mid - .5), 0, 1)
    q.albedo = mix(mix(lin(dark), lin(base), smooth(.04, .52, t)), lin(light), smooth(.55, 1.05, t) * worn) * (.86 + .28 * fine_)[..., None]; q.relief = q.relief + .0009 * (mid - .5); q.rough = .84 + .08 * (fine_ - .5); q.give = np.clip(.30 + .52 * smooth(-.5, .9, f) + .35 * (big - .5) + .25 * (mid - .5), .05, 1); return f


def braid(d, w):
    """A flat woven braid of width w along d = 0..w: (height, hatch) or 0 outside."""
    k = d / w; on = (k > 0) & (k < 1); z = np.clip(np.minimum(k, 1 - k) * 9, 0, 1) ** .5 * .0030 + .0011 * np.exp(-((k - .14) / .07) ** 2) + .0011 * np.exp(-((k - .86) / .07) ** 2) - .0009 * np.exp(-((k - .5) / .20) ** 2); return np.where(on, z, 0)


# ==== fur
def fur_card(name, h, w, seed, points=6, black=False):
    """A tuft, its roots above and ragged: many fine hairs that gather softly."""
    from cards import Ink
    from host_sculpt import flood
    r = np.random.default_rng(seed); I = Ink(h, w)
    if black:                                                  # the tip of an ermine's tail: a long drop
        for q in range(3):
            for i in range((300, 300, 220)[q]):
                x0 = r.normal(0, .5); u = np.linspace(0, 1, 10); y0 = r.uniform(.0, .55); l = r.uniform(.25, .50) * (1 - .3 * abs(x0)); y = np.minimum(y0 + u * l, .99); half = .36 * np.sin(pi * np.clip(y * .96 + .03, 0, 1) ** .62) ** .8; x = .5 + np.clip(x0, -1.25, 1.25) * half + r.normal(0, .02) * np.sin(u * 4); b = (.35, .55, .9)[q] * r.uniform(.7, 1.15); I.stroke(np.stack((x * (w - 6) + 3, y * (h - 6) + 2), 1), 1.3, .5, (b * .6, b))
    else:
        heads = [(x + r.normal(0, .03), r.uniform(.70, .99) * (1 - 1.5 * abs(x - .5) ** 1.6)) for x in np.linspace(.12, .88, points)]
        for q in range(3):
            for i in range((460, 460, 330)[q]):
                x0 = r.uniform(.03, .97); hx, hy = heads[np.argmin([abs(x0 - e[0]) + r.uniform(0, .16) for e in heads])]; y0 = r.uniform(.02, .50) * (.55 + 1.1 * abs(x0 - .5)); l = max(hy * r.uniform(.72, 1.) - y0, .12); u = np.linspace(0, 1, 10)
                x = x0 + (hx - x0) * u ** 1.5 * .55 + r.normal(0, .016) * np.sin(u * 4 + r.uniform(0, 3)); y = np.minimum(y0 + u * l, .992); b = (.68, .76, .86)[q] * r.uniform(.84, 1.12); I.stroke(np.stack((x * (w - 6) + 3, y * (h - 6) + 2), 1), 1.25, .42, (b * .90, b))
    a, v = I.out(); c = Card(name, h, w); y = np.linspace(0, 1, h)[:, None]; v = flood(v[..., None], a > .45)[..., 0]; v = v * .72 + blur(v, 5) * .28; c.hole = np.clip(a * 1.05, 0, 1); t = np.clip(v * (.80 + .28 * y), 0, 1)
    if black: c.albedo = mix(lin('#080607'), lin('#2a2122'), smooth(.35, 1., t)); c.give = np.full((h, w), .15)
    else: c.albedo = fur_paint(t); c.give = np.full((h, w), .30)
    c.height = blur(v, 1.) * .8; c.rough[:] = .95; c.ao = np.clip(.86 + .16 * smooth(0, .45, y) * np.ones((1, w)), 0, 1); return c


def fur_paint(t): return mix(mix(lin('#9a837d'), lin('#c9b6ad'), smooth(.22, .58, t)), lin('#e6d8cf'), smooth(.54, .90, t))


def wisp_card(name, h, w, seed):
    """A few long hairs that leave the pile."""
    from cards import Ink
    from host_sculpt import flood
    r = np.random.default_rng(seed); I = Ink(h, w)
    for lock in range(4):
        x1, x0, hi = (lock + .5) / 4 + r.normal(0, .05), .5 + (lock - 1.5) * .17, r.uniform(.72, .99)
        for i in range(46): u = np.linspace(0, 1, 10); a = x0 + r.normal(0, .055); x = a + (x1 - a) * u ** 1.3 + r.normal(0, .010) * np.sin(u * 5); y = u * hi * r.uniform(.72, 1.); b = r.uniform(.74, 1.); I.stroke(np.stack((x * (w - 6) + 3, y * (h - 6) + 2), 1), 1.5, .55, (b * .88, b))
    a, v = I.out(); c = Card(name, h, w); v = flood(v[..., None], a > .4)[..., 0]; c.hole = np.clip(a * 1.15, 0, 1); c.albedo = mix(fur_paint(np.clip(v * .98, 0, 1)), lin('#dccabf'), .25); c.height = blur(v, .8); c.rough[:] = .95; c.give[:] = .34; return c


def pelt_card(name, h, w, seed):
    """The coat itself: tuft over tuft, drawn hair by hair, from above down; it goes on over its edges on all sides."""
    from cards import Ink
    r = np.random.default_rng(seed); I = Ink(h, w); n = int(h * w / 215); spots = sorted((r.uniform(0, h), r.uniform(0, w)) for _ in range(n))
    for again in (-h, 0):
        for y0, x0 in spots:
            y0 = y0 + again; lean, l, half, tone = r.normal(0, .20), r.uniform(30, 48), r.uniform(9, 15), r.uniform(.88, 1.10); u = np.linspace(0, 1, 7)
            for i in range(34):
                q = r.uniform(-1, 1); k = l * (1 - .45 * q * q) * r.uniform(.65, 1.); x = x0 + q * half * (1 - .55 * u ** 1.4) + lean * k * u + r.normal(0, .8) * u; y = y0 + r.uniform(0, 7) + k * u; b = tone * r.uniform(.80, 1.10) * (1 - .10 * abs(q))
                for dx in (-w, 0, w):
                    if x.max() + dx > -2 and x.min() + dx < w + 2: I.stroke(np.stack((x + dx, y), 1), 1.35, .55, (b * .46, b * .92))
    a, v = I.out(); c = Card(name, h, w); v = np.where(a > .3, v, .4); t = np.clip(v * .80 + .20 * blur(v, 6), 0, 1); c.albedo = fur_paint(t); c.height = blur(v, .8) * 3.2; c.rough[:] = .95; c.give[:] = .30; c.ao = np.clip(.62 + .48 * t, 0, 1); return c


def pile_card(name, side, seed):
    """Standing hair seen from above, combed downwards; alpha = how high each hair reaches, so that a layer of the pile keeps only
    what is higher than itself (King.cginc, kind 10). Goes on over its edges on all sides."""
    r = np.random.default_rng(seed); H = np.zeros((side, side)); V = np.zeros((side, side)); y, x = np.mgrid[-9:10, -4:5].astype(float)
    wrap = lambda cell, s: nd.gaussian_filter(np.random.default_rng(s).random((side, side)), cell, mode='wrap'); lock = wrap((15, 7), seed + 1); lock = (lock - lock.min()) / np.ptp(lock); slow = wrap((30, 24), seed + 2); slow = (slow - slow.min()) / np.ptp(slow)
    for _ in range(side * side // 7):
        a, b = r.integers(side), r.integers(side); h = np.clip(.30 + .62 * smooth(.2, .75, lock[a, b]) + r.normal(0, .13), .1, 1.); w, l = r.uniform(.85, 1.5), r.uniform(4.0, 7.5); lean = r.normal(0, .10); d = np.hypot((x - lean * y) / w, y / l); k = np.clip(1 - d, 0, 1) ** .75 * h; i, j = np.ix_((a + np.arange(-9, 10)) % side, (b + np.arange(-4, 5)) % side); m = k > H[i, j]; g = H[i, j]; g[m] = k[m]; H[i, j] = g; g = V[i, j]; g[m] = np.clip(.60 + .30 * r.random() + .16 * (slow[a, b] - .5), 0, 1); V[i, j] = g
    c = Card(name, side, side); c.hole = np.clip(H, 0, 1); c.albedo = mix(fur_paint(np.clip(V * (.80 + .28 * H), 0, 1)), lin('#dccabf'), .30); c.height = H * 2.0; c.rough[:] = .95; c.give[:] = .34; return c


def tufts(spots, long, broad, near, far, seed, lift=.30, black=False, sink=.006):
    """spots: (point, normal, flow, size, movement words). Laid like shingles: give them lowest first."""
    R = np.random.default_rng(seed)
    for p, nn, flow, size, m in spots:
        nn = unit(nn); flow = unit(flow - nn * (flow @ nn)); acr = np.cross(nn, flow); l, b = long * size * R.uniform(.80, 1.16), broad * size * R.uniform(.85, 1.2); turn = R.normal(0, .16) * (0 if black else 1); flow, acr = flow * cos(turn) + acr * sin(turn), acr * cos(turn) - flow * sin(turn); u_ = np.linspace(0, 1, 3)
        G = np.stack([[p - nn * sink + flow * l * u + nn * l * (lift * u - lift * .62 * u * u) + acr * b * v * (1 - .18 * u) - nn * .005 * abs(v) for v in (-.5, .5)] for u in u_]); w = {k: v for k, v in m.items() if k != 'socket'}; w['fold'] = (u_[:, None] ** 1.5 * np.ones((1, 2))) * l
        Piece(m.get('socket', 'Body Top'), G, K['tail'] if black else K['fur%d' % (1 + R.integers(3)) if far else 'wisp%d' % (1 + R.integers(2))], normal=nn, shade=(1. if black else R.uniform(.93, 1.07)), near=near, far=far, flip=(np.cross(G[0, 1] - G[0, 0], G[1, 0] - G[0, 0]) @ nn) < 0, **w)


# ==== shade
def shade_all(rig, rays=110, cell=.0055, reach=.34):
    """How much of the sky each place sees past every other part, tufts, stones and his body: a height map a direction (as lady.py)."""
    from peek import robot_points
    pts, nor, own, both, shapes = [], [], [], [], []
    for q in parts:
        src = getattr(q, 'same', None) or q; h, w = q.size; rr, cc = (np.unique(np.linspace(0, n - 1, min(n, int(np.clip(m, 24, 420)))).round().astype(int)) for n, m in ((h, h * q.metres()[0] / .005), (w, w * q.metres()[1] / .005))); P = (q.P + q.normals() * blur(src.relief, 2)[..., None])[np.ix_(rr, cc)]
        pts.append(P.reshape(-1, 3)); nor.append(q.normals()[np.ix_(rr, cc)].reshape(-1, 3)); own.append(src.hole[np.ix_(rr, cc)].reshape(-1) > .5); both.append(np.full(len(rr) * len(cc), q.double)); shapes.append((len(rr), len(cc)))
    for p in pieces:
        G = p.G; m = G[G.shape[0] // 2, G.shape[1] // 2][None]; n = np.cross(G[-1, -1] - G[0, 0], G[0, -1] - G[-1, 0]); n = unit(n if (n @ (m[0] - (0, m[0][1], 0))) > 0 else -n)[None] if p.normal is None or np.ndim(p.normal) > 1 else unit(np.asarray(p.normal))[None]
        d = np.concatenate((G.reshape(-1, 3), ((G[:-1, :-1] + G[1:, 1:]) / 2).reshape(-1, 3))); pts.append(np.concatenate((m + n * .004, d))); nor.append(np.repeat(n, len(d) + 1, 0)); own.append(np.full(len(d) + 1, p.near and p.kind != PILE)); both.append(np.ones(len(d) + 1, bool)); shapes.append(None)
    V, _ = robot_points(rig); N0 = sum(map(len, pts)); pts.append(V); P, N, cast, two = np.concatenate(pts), np.concatenate(nor), np.concatenate(own + [np.ones(len(V), bool)]), np.concatenate(both); k = np.arange(rays) + .5; y = 1 - 2 * k / rays; f = k * 2.39996; D = np.stack((np.sqrt(1 - y * y) * np.cos(f), y, np.sqrt(1 - y * y) * np.sin(f)), 1); A, B = np.zeros((N0, 2)), np.zeros((N0, 2)); n = int(3.0 / cell); mid = np.array((0, 1., 0))
    for d in D:
        s = unit(np.cross(d, (.3, .9, .2))); t = np.cross(d, s); Q = P - mid; x = ((Q @ s) / cell + n / 2).astype(int).clip(1, n - 2); z = ((Q @ t) / cell + n / 2).astype(int).clip(1, n - 2); h = P @ d; H = np.full(n * n, -9.); np.maximum.at(H, (x * n + z)[cast], h[cast]); H = nd.grey_closing(H.reshape(n, n), 3); over = H[x[:N0], z[:N0]] - h[:N0]
        hid = np.where(over > .009, 1 - .85 * np.clip(over / reach, 0, 1), 0); hid = hid if d[1] > 0 else np.maximum(hid, .62 * -d[1] * np.exp(-P[:N0, 1] / .5)); c = N[:N0] @ d
        for i, e in enumerate((c, -c)): e = np.clip(e, 0, 1); A[:, i] += e * (1 - hid); B[:, i] += e
    sky = A / np.maximum(B, 1e-6); sky = np.where(two, sky.max(1), sky[:, 0]); o = 0
    for q, sh in zip(parts, shapes):
        m = sh[0] * sh[1]; a = blur(sky[o:o + m].reshape(sh), .8); o += m
        if getattr(q, 'same', None): continue
        q.shaded = np.clip(nd.zoom(a, (q.size[0] / sh[0], q.size[1] / sh[1]), order=1, mode='nearest', grid_mode=True) ** 1.1, 0, 1)
    see = []
    for p in pieces: m = p.G.shape[0] * p.G.shape[1] + (p.G.shape[0] - 1) * (p.G.shape[1] - 1) + 1; see.append(float(sky[o]) if p.normal is not None else float(sky[o:o + m].mean())); o += m
    from scipy.spatial import cKDTree
    hair = [i for i, p in enumerate(pieces) if p.normal is not None]; tree = cKDTree(np.array([pieces[i].G[1].mean(0) for i in hair])); v0 = np.array([see[i] for i in hair])
    def coat(P): _, j = tree.query(P.reshape(-1, 3), k=26); return np.clip(np.sort(v0[j], axis=1)[:, 10:].mean(1) * 1.30, 0, 1).reshape(P.shape[:-1])
    for i in hair: see[i] = float(coat(pieces[i].G[1].mean(0)[None])[0])
    for p, v in zip(pieces, see):
        if getattr(p, 'coat', False): p.sky = np.clip(.25 + .85 * coat(p.G), .3, 1); p.shade = p.shade * (.52 + .52 * p.sky); continue
        p.sky = p.fixed if p.fixed is not None else float(np.clip(.25 + .85 * v, .3, 1)); p.shade = np.asarray(p.shade, float) * (.52 + .52 * p.sky)
