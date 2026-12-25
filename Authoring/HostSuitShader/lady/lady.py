"""The lady, all of her.  python3 lady.py work-dir rig.json out-dir [shade]   (after gown.py and bow.py; host_sculpt.py on the path)
Writes suit4.bin and the four pictures suit4_*.png; shade: also let Cycles work out where the parts shade one another."""
import json, sys, time
from math import pi, tau, sin, cos, radians, atan2, sqrt
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
sys.path.insert(0, str(Path(__file__).resolve().parent))
from host_sculpt import Part, Card, Mesh, Sheet, atlas, pack, bake, bump, lin, mix, noise, smooth, blur, unit, spline, hollows, frames
import cards, hair
SIDE = 2048
T0 = time.time(); say = lambda *a: print(f'{time.time() - T0:4.0f} s', *a, flush=True)
W, RIG, OUT = Path(sys.argv[1]), json.loads(Path(sys.argv[2]).read_text()), Path(sys.argv[3])
rng = np.random.default_rng(11)


def fit(P, h, w):
    """A grid of points brought to h x w, smoothly."""
    q = np.meshgrid(np.linspace(0, P.shape[0] - 1, h), np.linspace(0, P.shape[1] - 1, w), indexing='ij')
    return np.stack([nd.map_coordinates(P[..., i], q, order=3, mode='nearest') for i in range(3)], -1)


def run(P, axis):
    d = np.linalg.norm(np.diff(P, axis=axis), axis=2); z = np.zeros_like(np.take(d, [0], axis)); return np.concatenate((z, np.cumsum(d, axis)), axis)


def valleys(q, s=18):
    """-1 in the hollow of a fold .. 1 on its back, from the shape itself, on the side one sees."""
    P, N = q.P, q.normals(); L = np.stack([blur(P[..., i], s) for i in range(3)], -1) - P
    k = -(L * N).sum(-1); return np.clip(k / (np.percentile(abs(k), 92) + 1e-9), -1, 1)


SATIN = '#6c0a21'


def satin(q, colour=SATIN, seed=0, deep=1.):
    """Silk satin: wine in the light, almost black in the folds, a cooler bloom on their backs, a fine twill."""
    h, w = q.size; f = valleys(q); n = noise((h, w), (h / 3, w / 5), 4, seed + 1); m = q.metres(); c = lin(colour)
    q.albedo = mix(mix(c * .16 * np.array((1, .8, 1.1)), c, smooth(-1.0 * deep, .15, f)), np.minimum(c * 1.9 + .008, 1) * np.array((1, .95, 1.10)), smooth(.25, 1, f) * .6) * (.80 + .40 * n[..., None])
    # Soft, wide dents only: silk does not crackle.
    q.relief = q.relief + .0016 * (noise((h, w), (.10 / m[0], .045 / m[1]), 3, seed + 2) - .5) + .00010 * np.sin(np.add.outer(np.arange(h), np.arange(w)) * 1.6)
    q.rough = .60 + .08 * n + .10 * smooth(.2, -.6, f); q.give = .30 + .55 * smooth(-.1, 1, f)
    return f


def edge_lace(q, art, along, across, where=None, grow=1.):
    C, H = cards.lace_at(art, along, across); C = C if where is None else C * where
    black = mix(lin('#060406'), lin('#1d141b'), np.clip(H * .55, 0, 1))
    q.albedo = mix(q.albedo * (1 - .22 * blur(C, 3))[..., None], black, np.clip(C * 1.25, 0, 1))
    q.relief = q.relief + H * .0011 * (where if where is not None else 1); q.rough = q.rough * (1 - C) + .72 * C; q.give = q.give * (1 - C) + .05 * C
    return C


parts, items, pieces = [], [], []


def put(q, low, **k):
    q.low = low; q.kind = q.kind or 6
    for a, v in k.items(): setattr(q, a, v)
    parts.append(q); items.append(q); return q


class Piece:
    """A small grid that wears a card. near and far say in which of the two meshes it is."""
    def __init__(s, socket, G, card, shade=1., near=True, far=True, kind=0, flip=False, part=None, uv=None, flat=False, heat=0., normal=None, **m):
        kind = kind or (6 if isinstance(card, Part) or card.name[:4] in ('plum', 'fur1', 'fur2', 'peta', 'leaf', 'lash') else 0); s.normal = normal
        s.socket, s.G, s.card, s.shade, s.near, s.far, s.kind, s.flip, s.uv, s.flat, s.heat, s.m = socket, np.asarray(G, float), card, shade, near, far, kind, flip, uv, flat, heat, m
        pieces.append(s)

    def add(s, M, fine):
        G = s.G; r, c = G.shape[:2]; (y, x), (h, w) = s.card.at, s.card.size; a, b = np.meshgrid(np.linspace(0, 1, r), np.linspace(0, 1, c), indexing='ij')
        if getattr(s, 'across', None) is not None: b = s.across
        if s.uv is not None: u0, v0, u1, v1 = s.uv; a, b = v0 + (v1 - v0) * a, u0 + (u1 - u0) * b
        uv = np.stack(((x + 1.5 + b * (w - 3)) / SIDE, 1 - (y + 1.5 + a * (h - 3)) / SIDE), -1).reshape(-1, 2)
        N = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))); N = -N if s.flip else N; T = np.gradient(G, axis=1); T = unit(T - N * (T * N).sum(-1, keepdims=True))
        S = np.sign((np.cross(N, T) * -np.gradient(G, axis=0)).sum(-1).mean()) or 1.
        if s.normal is not None: N = unit(N * .25 + np.asarray(s.normal, float)); T = unit(T - N * (T * N).sum(-1, keepdims=True))
        i = np.arange(r * c).reshape(r, c); q = [i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()]; tri = np.concatenate((np.stack((q[0], q[1], q[2]), 1), np.stack((q[0], q[2], q[3]), 1)))
        P, n, t = G.reshape(-1, 3), N.reshape(-1, 3), T.reshape(-1, 3); tri = tri[np.linalg.norm(np.cross(P[tri[:, 1]] - P[tri[:, 0]], P[tri[:, 2]] - P[tri[:, 0]]), axis=1) > 1e-9]
        f = lambda v: np.broadcast_to(np.asarray(v, float), (r, c)).reshape(-1)
        if s.flat:                                                # every facet by itself
            k = tri.reshape(-1); P, t, uv = P[k], t[k], uv[k]; g = np.cross(P[1::3] - P[::3], P[2::3] - P[::3]); g = np.repeat(unit(g), 3, 0); g *= np.sign((g * n[k]).sum(-1, keepdims=True)) + (abs((g * n[k]).sum(-1, keepdims=True)) < 1e-9); n = g
            t = unit(np.cross(n, np.cross(t, n) + 1e-6)); tri = np.arange(len(k)).reshape(-1, 3); f0 = f; f = lambda v: f0(v)[k]
        Mesh.wind(P, n, tri); m = dict(s.m); w_ = {a: f(m.pop(a, 0.)) for a in ('weight', 'extra', 'fold')}
        col = np.column_stack((f(s.shade) * .502, f(s.heat), np.full(len(P), s.kind / 255), f(getattr(s, 'sky', 1.))))
        M.add(s.socket, 2 if fine else 0, False, P, n, t, S, uv, tri, col, **m, **w_)


def lathe(prof, at, axis=(0, 1, 0), n=8, a0=0.):
    """Rows along the profile, columns round. prof: (radius, height)."""
    ax = unit(np.array(axis, float)); s = unit(np.cross(ax, (0, 0, 1) if abs(ax[2]) < .9 else (1, 0, 0))); b = np.cross(ax, s); a = np.linspace(0, tau, n + 1) + a0
    return np.stack([np.array(at) + ax * h + (s * np.cos(a)[:, None] + b * np.sin(a)[:, None]) * r for r, h in prof])


def bead(socket, at, r, card, near=True, far=False, **m):
    Piece(socket, lathe([(r * sin(t) + 1e-5, r * cos(t)) for t in np.linspace(0, pi, 5)], at, n=6), card, near=near, far=far, **m)


def gem(socket, at, out, w, h, deep, up=(0, 1, 0), n=8, setting=True, **m):
    """A brilliant with its table outwards, on a silver claw ring."""
    o = unit(np.array(out, float)); r = unit(np.cross(up, o)); u = np.cross(o, r); a = np.linspace(0, tau, n + 1) + pi / n; at = np.array(at, float)
    ring = lambda k, z, t=0.: at + o * z + (r * np.cos(a + t)[:, None] * w + u * np.sin(a + t)[:, None] * h) * k
    Piece(socket, np.stack((ring(1, 0), ring(.80, deep * .62, pi / n), ring(.50, deep), ring(.001, deep * 1.02))), K['diamond'], kind=4, flat=True, **m)
    if setting:
        g = lambda k, z: at + o * z + (r * np.cos(a)[:, None] * (w + k) + u * np.sin(a)[:, None] * (h + k)); e = min(w, h) * .30 + .0012
        Piece(socket, np.stack((g(-.001, deep * .10), g(e * .5, deep * .22), g(e, 0), g(e * .6, -.004))), K['silver'], **dict(m, far=False))


def pear(socket, top, long, wide, far=True, **m):
    """A long cut drop that hangs."""
    p = [(1e-4, 0), (wide * .34, -long * .16), (wide, -long * .58), (wide * .80, -long * .74), (1e-4, -long)]
    Piece(socket, lathe(p, top, n=6), K['diamond'], kind=4, flat=True, far=far, **m)
    Piece(socket, lathe([(.0022, .006), (wide * .42, -long * .02), (wide * .46, -long * .15), (wide * .30, -long * .20)], top, n=8), K['silver'], far=False, **m)


# ==== pictures that are shared
K = {}
def shared():
    K.update(plume1=cards.feather('plume1', 560, 170, 1), plume2=cards.feather('plume2', 560, 170, 2), fur1=cards.fur('fur1', 260, 130, 3), fur2=cards.fur('fur2', 260, 130, 4), petal=cards.petal('petal', 160, 150),
             diamond=cards.swatch('diamond', 40, '#dfe8f5', .1, .05, wear=.05), silver=cards.swatch('silver', 40, '#8b909b', 1., .34, wear=.25), pearl=cards.swatch('pearl', 40, '#efe2d4', .0, .16, .5, wear=.06), lash=cards.swatch('lash', 24, '#0a070a', 0, .5))
    g = Card('gold', 40, 320); a = np.linspace(0, 1, 40)[:, None]; x = np.arange(320)[None]; tw = .5 + .5 * np.sin(tau * (x / 20 + a * 2)); n = noise((40, 320), 30, 4, 9)          # a twisted cord
    g.albedo = mix(lin('#7a4a16'), lin('#f4c566'), smooth(.12, .8, tw)) * (.75 + .5 * n[..., None]); g.metal[:] = .95; g.rough = .24 + .25 * n; g.height = tw ** .6 * 5; g.ao = np.clip(.35 + .8 * tw, 0, 1); K['gold'] = g
    leaf = Card('leaf', 110, 70); y, x = np.mgrid[0:110, 0:70]; u, v = 1 - y / 109, x / 34.5 - 1; b = .62 * np.sin(pi * np.clip(u * .93 + .04, 0, 1)) ** .8; leaf.hole = smooth(.03, -.03, abs(v) - b); rib = np.exp(-(v / .05) ** 2) + .6 * np.exp(-((((u * 7 - abs(v) * 3) % 1) - .5) / .10) ** 2)
    leaf.albedo = mix(lin('#0c2a17'), lin('#2f6238'), .35 * rib + .5 * noise((110, 70), 20, 3, 6)); leaf.height = rib * 1.4; leaf.rough[:] = .42; leaf.give[:] = .3; K['leaf'] = leaf
    items.extend(K.values())


def skirt(art):
    G = np.load(W / 'gown.npz')['P']; P = fit(G, 600, 1380); rad = np.hypot(P[..., 0], P[..., 2]); far_ = .3125 - np.where(P[..., 1] < .56, (.56 - P[..., 1]) * .55, 0); k_ = np.maximum(1, np.where(P[..., 1] > .40, far_ / rad, 1)); k_ = np.maximum(k_, blur(k_, 22)); k_ = blur(k_, 9); P[..., 0] *= k_; P[..., 2] *= k_; P[..., 1] += .016 * np.clip(1 - P[..., 1] / .16, 0, 1);           # (the hem stays out of the snow)
    q = Part('skirt', 'Body Top', P); q.flip = (q.normals()[40, 700] * (P[40, 700] * (1, 0, 1))).sum() < 0
    s, e = run(P, 0), run(P, 1); left = e[:, -1:] - e; low = s[-1:] - s
    f = satin(q, seed=20)
    hem = np.exp(-((low - .010) / .006) ** 2); q.relief += hem * .0030; q.albedo *= (1 - .35 * np.exp(-((low - .020) / .003) ** 2))[..., None]       # a rolled hem and its seam
    g = s - s[int(600 * .40)][None]                                      # metres below the clasp
    # Lace on both sides of the slit, broader to the floor, and along the hem of the front.
    grow = np.clip(.72 + 1.05 * smooth(.02, .55, g), .4, 1.8); c1 = edge_lace(q, art, g / 1.25, e / grow, smooth(-.02, .02, g))
    edge_lace(q, art, g + .11, left / .72, smooth(-.10, .02, s - .06))
    front = smooth(.62, .30, e); edge_lace(q, art, e, low / .85, front * (1 - smooth(.3, .9, c1)))
    q.hole = np.where((e < .0045) & (((g / .012) % 1) > .5) & (g > 0), 0., 1.)
    t = np.linspace(0, 1, 600)[:, None] * np.ones((1, 1380)); v = np.linspace(0, 13, 1380)[None] * np.ones((600, 1))
    return put(q, (40, 96), motion=30, weight=t, extra=v, double=True)


def bodice(art):
    h, w = 250, 760; a = np.linspace(-pi, pi, w)[None]; t = np.linspace(0, 1, h)[:, None]
    fr = np.clip(np.cos(a), 0, 1); cup = np.exp(-((abs(a) - .46) / .34) ** 2) * (np.cos(a) > 0); top = 1.060 + .062 * cup - .012 * np.exp(-(a / .13) ** 2) * 1.6 - .035 * smooth(1.2, 2.3, abs(a)); y = top + (.755 - top) * t
    bust = np.exp(-((y - 1.020) / .060) ** 2) * cup; r = .2990 + .026 * bust + .008 * fr * smooth(.88, 1.0, y) + .013 * smooth(.87, .77, y)
    P = np.stack((r * np.sin(a), y, r * np.cos(a)), -1); q = Part('bodice', 'Body Top', P); q.flip = (q.normals()[100, w // 2])[2] < 0
    # Gathered to her left side in long slanting pleats.
    x = a * .30; d = y - .30 * x + .02 * np.sin(x * 22); pl = np.sin(d * 165 + 2.5 * np.sin(x * 9 + y * 6)) * smooth(1.02, .93, y - .02 * cup); q.relief = .0042 * pl + .0016 * np.sin(d * 330 + x * 40) * smooth(1.02, .93, y)
    f = satin(q, seed=30, deep=.8); q.albedo *= (.62 + .38 * smooth(-1, .4, pl))[..., None]
    seam = np.exp(-(a / .012) ** 2) * (y > .95); q.relief -= .003 * seam; q.albedo *= (1 - .6 * seam)[..., None]
    edge_lace(q, art, x / .8, (top - y) / .42, smooth(.066, .058, top - y))
    put(q, (16, 72))
    # The same lace stands free above the edge.
    h2 = 80; v = np.linspace(0, 1, h2)[:, None]; yy = top - .010 + .040 * (1 - v); rr = .3035 + .022 * cup * (1 - .4 * (1 - v)); P = np.stack((rr * np.sin(a), yy, rr * np.cos(a)), -1)
    z = Part('frill', 'Body Top', P); z.flip = z.normals()[40, w // 2][2] < 0; C, H = cards.lace_at(art, x * 1.0, .104 + .046 * (1 - v) * np.ones_like(a) * 1.0)
    z.albedo[:] = lin('#120c12'); z.relief = H * .001; z.hole = np.clip(C * 1.3, 0, 1); z.rough[:] = .6; z.give[:] = .3; put(z, (3, 72), casts=False)


def flat(a, w, d, k=2.8): return (np.abs(np.sin(a) / w) ** k + np.abs(np.cos(a) / d) ** k) ** (-1 / k)


def neon(q, u, v, word_w, word_h, text):
    """A bent glass tube over the cloth: white in its middle, its colour round it, light on the satin."""
    h, w = text.shape; x, y = u / word_w + .5, .5 - v / word_h; d = (nd.map_coordinates(text, [np.clip(y, 0, 1) * (h - 1), np.clip(x, 0, 1) * (w - 1)], order=1) - .5) * 80 / 1024 * word_w      # metres, + inside
    d = np.where((x > .002) & (x < .998) & (y > .002) & (y < .998), d, -.04); m = min(q.metres())
    tube = np.clip(d / m + .5, 0, 1); core = smooth(.0006, .0052, d); pink = lin('#ff1f74')
    q.relief = q.relief + np.sqrt(np.clip(d / .007, 0, 1)) * .0045
    halo = np.exp(np.minimum(d, 0) / .0075) * .34 + np.exp(np.minimum(d, 0) / .028) * .10; lim = 40 / 1024 * word_w; far_ = np.exp(-lim / .0075) * .34 + np.exp(-lim / .028) * .10; halo = np.maximum(halo - far_, 0) * (d > -lim * 1.02)
    q.glow = mix(pink * halo[..., None], mix(pink * 1.0, np.array((1., .80, .90)), core), tube); q.albedo = mix(q.albedo, lin('#ff5f9a') * .5, tube); q.rough = q.rough * (1 - tube) + .15 * tube; q.kind = 3


def band(name, P, high, text, ww, wh, wide):
    """A broad band of black satin along a middle line P, its width along S; piped in gold."""
    n = len(P); d = unit(np.gradient(P, axis=0)); o = unit(P * (1, 0, 1)); S = unit(np.cross(o, d)); S *= np.sign(S[:, 1:2]); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    mid = np.interp(0, *(lambda i: (P[i, 0], s[i]))(np.argsort(P[:, 0]))); h = int(wide * high / s[-1]); v = np.linspace(1, -1, h)[:, None]
    G = P[None] + S[None] * (v * high / 2)[..., None] + o[None] * (.004 * (1 - v ** 2) + .0025 * np.sin(s[None] * 31 + v * 2.2) * np.cos(v * 1.2))[..., None]; q = Part(name, 'Body Top', fit(G, h, wide)); q.flip = (q.normals()[h // 2, wide // 2] * q.P[h // 2, wide // 2] * (1, 0, 1)).sum() < 0
    satin(q, '#17131b', seed=len(name)); q.albedo = q.albedo * .8 + .0015; q.rough += .06; q.give *= .5; u = (np.linspace(0, s[-1], wide) - mid)[None] * np.ones((h, 1)); vv = v * high / 2 * np.ones((1, wide))
    seam = np.exp(-((np.abs(vv) - high / 2 + .012) / .0014) ** 2); q.relief -= seam * .0008; neon(q, u, vv, ww, wh, text); put(q, (6, 44), heat=1.)
    for e in (-1, 1):
        L = P + S * e * high / 2 + o * .004; i = np.unique(np.linspace(0, n - 1, 60).round().astype(int)); a = np.linspace(0, tau, 7); Q, D, O = L[i], d[i], o[i]; B = np.cross(D, O)
        G = np.stack([Q + (O * cos(t) + B * sin(t)) * .0088 for t in a]); L_ = float(np.linalg.norm(np.diff(Q, axis=0), axis=1).sum())
        for k in range(0, len(i) - 1, 12): Piece('Body Top', G[:, k:k + 13], K['gold'], flip=None is not None, far=True)


def sashes():
    text = nd.zoom(np.asarray(__import__('PIL.Image', fromlist=['Image']).open(Path(__file__).resolve().parents[3] / 'Mod/HostSuits/art4.png'), float)[:256, :, 0] / 255, 2, order=1)
    a = np.linspace(radians(118), radians(-100), 240); r = flat(a, .352, .347); x = r * np.sin(a); dive = smooth(1.15, 1.75, a); r = r - .062 * dive; x = r * np.sin(a); y = .905 - .40 * x - .10 * dive + .05 * smooth(1.25, 1.75, -a)
    band('sash', np.stack((x, y, r * np.cos(a)), 1), .222, text, .640, .196, 1000)
    a = np.linspace(radians(-104), radians(104), 200); r = flat(a, .338, .334); band('behind', np.stack((r * np.sin(a), 1.010 - .004 * a * a, -r * np.cos(a)), 1), .176, text, .450, .130, 700)


def bow():
    z = np.load(W / 'bow.npz')
    for s, n in ((-1, 'l'), (1, 'r')):
        q = Part('loop' + n, 'Body Top', fit(z['loop_' + n], 170, 430)); c = q.P.mean((0, 1)); q.flip = ((q.P - c) * q.normals()).sum(-1).mean() < 0; satin(q, '#86102c', seed=40 + s); v = np.linspace(-1, 1, 170)[:, None]
        q.relief += .0022 * np.exp(-((abs(v) - .955) / .022) ** 2); put(q, (12, 30), double=True)
        q = Part('tail' + n, 'Body Top', fit(z['tail_' + n], 330, 130)); q.flip = q.normals()[150, 65][2] > 0; satin(q, '#8c1230', seed=50 + s); v = np.linspace(-1, 1, 130)[None]; q.relief += .0022 * np.exp(-((abs(v) - .94) / .03) ** 2)
        put(q, (24, 8), motion=30, weight=np.linspace(0, 1, 330)[:, None] * np.ones((1, 130)), extra=np.full((330, 130), 14. + (s > 0)), double=True)
    a = np.linspace(0, tau, 130)[:, None]; x = np.linspace(-1, 1, 90)[None]; r = .058 * (1 - .26 * x ** 2) * (1 + .10 * np.cos(x * 8 + .8 * np.sin(a + .6)) + .04 * np.sin(x * 17 + 2 * a))
    P = np.stack((.046 * x * (1 + .16 * np.sin(a) ** 2) + .006 * np.sin(a), .812 + r * 1.10 * np.sin(a), -.394 - r * .70 * np.cos(a)), -1); q = Part('knot', 'Body Top', P, closed=False); q.flip = q.normals()[0, 45][2] > 0; satin(q, '#8a0f2c', seed=60); put(q, (12, 8))


def stole():
    """White fox off the shoulders: a soft body and tufts laid over one another like shingles."""
    m, n = 700, 150; g = np.linspace(radians(38), radians(322), m); side = np.sin(g) ** 2; back = np.clip(-np.cos(g), 0, 1) ** 2; e = np.minimum(g - g[0], g[-1] - g) / 1.2; end = np.clip(e * 3.2, 0, 1) ** .5
    r = .352 + .052 * side - .026 * back; y = 1.150 + .056 * back - .020 * np.clip(np.cos(g), 0, 1); wide, high = (.050 + .075 * side + .004 * back) * end + .004, (.046 + .058 * side + .024 * back) * end + .004
    o = np.stack((np.sin(g), 0 * g, np.cos(g)), 1); a = np.linspace(-pi, pi, n)[:, None]
    def at(i, t): return o[i] * (r[i] + high[i] * np.cos(t))[..., None] + np.array((0, 1, 0)) * (y[i] + wide[i] * np.sin(t))[..., None]
    P = np.stack([at(np.arange(m), np.full(m, t)) for t in a[:, 0]]); q = Part('stole', 'Body Top', P); q.flip = (q.normals()[n // 2, m // 2] * o[m // 2]).sum() < 0
    s1 = noise((n, m), (16, 2.2), 4, 70); q.albedo = mix(lin('#a08d7e'), lin('#c2b0a1'), smooth(.25, .75, s1)); q.relief = .010 * (noise((n, m), (22, 14), 3, 71) - .5) + .002 * s1; q.rough[:] = .85; q.give[:] = .5; put(q, (12, 64))
    def tufts(count, long, broad, near, far, seed):
        R = np.random.default_rng(seed); L = []
        for _ in range(count):
            i = int(np.interp(R.random(), np.cumsum(wide + high) / (wide + high).sum(), np.arange(m))); t = R.uniform(-1.15 * pi / 2, 1.2 * pi / 2 + .5); L.append((-t if False else t, i))
        L.sort()                                               # the lower ones first
        for t, i in L:
            p = at(np.array([i]), np.array([t]))[0]; nn = unit(o[i] * cos(t) / high[i] + np.array((0, 1, 0)) * sin(t) / wide[i]); flow = unit(np.array((0, -.75, 0)) + o[i] * .42 + np.gradient(o, axis=0)[i] * 0 + np.cross((0, 1, 0), o[i]) * R.normal(0, .35)); flow = unit(flow - nn * (flow @ nn))
            acr = np.cross(nn, flow); l, b = long * R.uniform(.7, 1.2) * (.55 + .45 * end[i]) * (1 - .48 * float(smooth(.25, .75, back[i]) * smooth(.75, -.35, t))), broad * R.uniform(.8, 1.25); rows = 4
            G = np.stack([[p - nn * .007 + flow * l * u + nn * (l * .34 * u - l * .20 * u * u) + acr * b * v * (1 - .25 * u) - nn * .006 * abs(v) + np.array((0, -l * .16 * u * u, 0)) for v in (-.5, .5)] for u in np.linspace(0, 1, rows)])
            Piece('Body Top', G, K['fur1' if R.random() < .5 else 'fur2'], normal=nn, shade=np.clip(np.linspace(.74, 1.10, rows)[:, None] * np.ones((1, 2)) * (1 + .08 * sin(max(min(t, 1.5), -1.3)) + R.uniform(-.05, .05)), .4, 1.25), near=near, far=far, flip=(np.cross(G[0, 1] - G[0, 0], G[1, 0] - G[0, 0]) @ nn) < 0)
    tufts(2700, .118, .056, True, False, 5); tufts(190, .110, .125, False, True, 6)


def comb(q, strands, seed, wave=None):
    """Paint and relief of combed hair: strands down the rows, from the root on. mask.A keeps the strand's own shift for the highlights."""
    h, w = q.size; Y, X = np.meshgrid(np.arange(h), np.arange(w), indexing='ij'); X = X + 26 * (noise((h, w), (h * .5, w / 7), 3, seed + 7) - .5) + 9 * (noise((h, w), (h * .22, w / 22), 2, seed + 8) - .5); far_ = lambda a: nd.map_coordinates(a, [Y, X], order=1, mode='nearest')
    fine_ = far_(noise((h, w), (h * .55, 1.6), 2, seed)); mid = far_(noise((h, w), (h * .6, 4.5), 3, seed + 1)); broad = far_(noise((h, w), (h * .6, w / strands), 3, seed + 2)); part_ = far_(noise((h, w), (h * .8, 13), 2, seed + 3))
    s = np.clip(.42 * fine_ + .30 * mid + .28 * part_, 0, 1); f = valleys(q, 10)
    dark, base, light = lin('#1b0607'), lin('#481513'), lin('#7c3029'); q.albedo = mix(mix(dark, base, smooth(.22, .52, s)), light, smooth(.52, .86, s) * .75) * (.42 + .62 * smooth(-1, .5, f))[..., None]
    q.relief = q.relief + .0016 * (mid - .5) + .0009 * (fine_ - .5) + .0034 * (broad - .5) + .0022 * (part_ - .5); q.rough = .64 + .12 * (1 - s); q.give = s; q.kind = 5


def coiffure():
    q = Part('cap', 'Head Top', hair.cap(540, 880)); q.flip = (q.normals()[260, 300] * (q.P[260, 300] - hair.C)).sum() < 0; comb(q, 60, 80); u = np.linspace(0, 1, 540)[:, None]
    q.albedo *= (.45 + .55 * smooth(0, .06, u))[..., None]; put(q, (46, 76))
    P = hair.roll(); q = Part('roll', 'Head Top', fit(P, 130, 430)); q.flip = (q.normals()[60, 215] @ np.array((0, 0, -1))) < 0; comb(q, 40, 84); q.albedo *= (.55 + .45 * np.sin(np.linspace(0, pi, 130))[:, None] ** .5)[..., None]; put(q, (13, 40))
    for n, P in hair.locks():
        q = Part(n, 'Head Top', fit(P, 260, 90)); c = q.P.mean(1, keepdims=True); q.flip = ((q.P - c) * q.normals()).sum(-1).mean() < 0; comb(q, 9, 88); put(q, (22, 10), closed=False, motion=31, weight=np.linspace(0, 1, 260)[:, None] * np.ones((1, 90)), extra=np.full((260, 90), 16.))
    # Fine ends that leave the big shapes, and the pearls over the roll.
    for i, x in enumerate((-.045, 0, .045)): bead('Head Top', (x, 1.404 - .004 * abs(i - 1), -.351 + .006 * abs(i - 1)), .0185 - .002 * abs(i - 1), K['pearl'], far=True)


PLUMES = []


def plumes():
    root = np.array((-.205, 1.655, .045)); L = [((0, 0, 0), (.02, .13, -.03), (.10, .235, -.06), (.23, .270, -.08), (.35, .215, -.09)), ((0, 0, 0), (-.01, .14, -.04), (.04, .285, -.08), (.16, .365, -.10), (.30, .350, -.12)), ((0, 0, 0), (-.03, .14, -.05), (-.02, .31, -.09), (.07, .425, -.13), (.20, .455, -.15)),
        ((0, 0, 0), (-.05, .13, -.05), (-.08, .30, -.10), (-.05, .44, -.14), (.05, .515, -.17)), ((0, 0, 0), (-.08, .11, -.06), (-.145, .25, -.11), (-.17, .39, -.15), (-.12, .49, -.19)), ((0, 0, 0), (-.10, .08, -.06), (-.20, .18, -.12), (-.27, .30, -.16), (-.28, .41, -.20)),
        ((0, 0, 0), (-.11, .05, -.06), (-.22, .10, -.12), (-.32, .17, -.17), (-.38, .25, -.21)), ((0, 0, 0), (-.10, .01, -.07), (-.21, .02, -.13), (-.31, .03, -.18), (-.39, .06, -.22)), ((0, 0, 0), (-.09, -.03, -.07), (-.18, -.07, -.13), (-.27, -.10, -.18), (-.34, -.10, -.21)), ((0, 0, 0), (-.07, -.06, -.07), (-.14, -.14, -.12), (-.20, -.22, -.16), (-.24, -.29, -.18)),
        ((0, 0, 0), (.03, .10, .0), (.11, .175, -.01), (.21, .185, -.02), (.29, .130, -.02)), ((0, 0, 0), (-.06, .10, -.02), (-.12, .20, -.04), (-.15, .31, -.07), (-.12, .40, -.09))]
    L += [tuple((x * .90 + (.030 if j else 0) * (-1) ** i, y * .93, z - .022 * min(j, 1)) for j, (x, y, z) in enumerate(k)) for i, k in enumerate(L[1:9])]
    for i, k in enumerate(L):
        n = 13; S = spline(np.array(k), n) + root; line = 17 + (i if i < 12 else i - 11); i < 12 and PLUMES.append(S); d = unit(np.gradient(S, axis=0)); face = np.array((.45 * sin(i * 2.3), .12, 1.)); acr = unit(np.cross(d, face)); nn = np.cross(acr, d); u = np.linspace(0, 1, n)[:, None]; b = (.092 if i < 10 else .072) * np.ones((n, 1))
        G = np.stack([S + acr * b * v + nn * (-.24 * b * abs(v) + .012 * np.sin(u * 7 + i) * v) + np.array((0, -1, 0)) * .02 * abs(v) * u for v in (1, .5, 0, -.5, -1)], 1)
        G = G[::-1]                                              # the card's foot is its last row
        # The card is cut to the feather: no clear corners, which would lift the name over her head and cost light for nothing.
        card = K['plume1' if i % 2 else 'plume2']; on = card.hole > .5; H, Wd = card.size; tip = int(np.flatnonzero(on.any(1))[0]); at = np.linspace(tip, H - 1, n); reach = np.array([np.abs(np.flatnonzero(on[y].any(0) if on[y].ndim > 1 else on[y]) / (Wd - 1) * 2 - 1).max() if on[y].any() else 0 for y in (slice(max(0, int(a) - H // (n - 1)), int(a) + H // (n - 1) + 1) for a in at)])
        reach[0] = np.abs(np.flatnonzero(on[tip:tip + 14].any(0)) / (Wd - 1) * 2 - 1).max(); reach = np.minimum(reach + .03, 1)[:, None]; V_ = np.array((1, .5, 0, -.5, -1.))[None]; mid = G[:, 2:3]; G = mid + (G - mid) * reach[..., None]; cut = dict(uv=(0, tip / H, 1, 1), across=.5 - .5 * V_ * reach)
        w = np.linspace(1, 0, n)[:, None] * np.ones((1, 5)); sh = np.clip(.75 + .5 * np.linspace(1, 0, n)[:, None] * np.ones((1, 5)), 0, 1.25)
        Piece('Head Top', G, K['plume1' if i % 2 else 'plume2'], shade=sh, motion=31, weight=w, extra=float(line), far=False, uv=cut['uv']); pieces[-1].across = cut['across']; far_ = (i < 12) and Piece('Head Top', G[::3], K['plume1' if i % 2 else 'plume2'], shade=sh[::3], motion=31, weight=w[::3], extra=float(line), near=False, uv=cut['uv'])
        if far_: far_.across = cut['across'][::3]


def rose():
    o = unit(np.array((-.62, .42, .66))); at = np.array((-.226, 1.668, .062)) + o * .036; r = unit(np.cross((0, 1, 0), o)); u = np.cross(o, r); R = np.random.default_rng(3)
    for k, (n, r0, r1, hi, half, curl_) in enumerate(((3, .004, .017, .070, 1.55, .000), (3, .008, .029, .074, 1.35, .004), (4, .012, .043, .073, 1.12, .010), (5, .015, .060, .066, .92, .018), (5, .018, .080, .054, .84, .026), (6, .020, .100, .036, .72, .030))):
        for i in range(n):
            a0 = tau * (i + R.uniform(-.08, .08)) / n + k * 1.13; m = 7; G = np.empty((m, 9, 3)); hi_ = hi * R.uniform(.94, 1.06)
            for a_, t in enumerate(np.linspace(1, 0, m)):
                for b_, v in enumerate(np.linspace(-1, 1, 9)):
                    edge = t * (1 - .20 * abs(v) ** 2.6 * t); th = a0 + v * half * (.55 + .45 * sin(pi * min(1, .25 + .62 * t))) ; back = max(0, edge - .62) / .38
                    rad = r0 + (r1 - r0) * edge ** .75 + curl_ * back ** 1.6 + .0030 * k * .4 * (v * (1 if i % 2 else -1)) + .0022 * sin(v * 6 + i * 1.7 + k) * t ** 2; z = -.010 + hi_ * sin(min(1, edge * 1.02) * pi / 2) ** .9 - curl_ * .75 * back ** 2 - .0045 * abs(v) ** 2 * k * .3
                    G[a_, b_] = at + (r * cos(th) + u * sin(th)) * rad + o * z
            G = at + (G - at) * 1.34; c = r * cos(a0) + u * sin(a0); Piece('Head Top', G, K['petal'], shade=np.clip(np.linspace(1.22, .16, m)[:, None] * np.ones((1, 9)) * (.72 + .07 * k), 0, 1.3), flip=(np.cross(G[3, 5] - G[3, 3], G[4, 4] - G[2, 4]) @ -(c - o * .0)) < 0)
    for a, l in ((2.6, .13), (3.9, .12), (5.2, .11), (.4, .10)):
        d = r * cos(a) + u * sin(a); s = np.cross(o, d); G = np.stack([[at - o * .016 + d * (.085 + l * 1.15 * t) + s * v * .042 + o * (.010 * abs(v) - .035 * t * t) for v in (-1, 0, 1)] for t in np.linspace(1, 0, 5)]); Piece('Head Top', G, K['leaf'], shade=.9)
    # Two strings of stones under it.
    for q, (dx, dz, l) in enumerate(((-.050, .055, .150), (-.012, .078, .105))):
        p = at + np.array((dx, -.112, dz * .4))
        for j in range(4): bead('Head Top', p - (0, .012 + .021 * j, 0), .0085, K['pearl' if j % 2 else 'silver'])
        gem('Head Top', p + (0, .004, .004), (-.4, 0, 1), .013, .013, .010); pear('Head Top', p - (0, .096, 0), l * .42, .0165)


def head_jewels():
    for s in (-1, 1):
        at = np.array((.226, 1.350, .196)) if s > 0 else np.array((-.286, 1.392, .100)); o = (s * .55, 0, 1); m = dict(motion=31, extra=29. + (s > 0))
        gem('Head Top', at, o, .0175, .0195, .013)
        for j in range(2): bead('Head Top', at - (0, .030 + .022 * j, -.004), (.0125, .0100)[j], K['pearl' if j else 'silver'], weight=.3, **m)
        pear('Head Top', at - (0, .062, -.004), .098, .0265, weight=.8, **m)
    # Lashes: thick at the lid, fanned and turned up.
    for s in (-1, 1):
        E = np.array((s * .1215, 1.473, .166)); rim = lambda q, r, z: E + np.array((s * sin(q) * r, cos(q) * r, z)); L = np.stack([rim(q, .1215, .036) for q in np.linspace(-1.0, 1.75, 17)]); d = unit(np.gradient(L, axis=0)); rr = np.linspace(.0022, .0052, 17)[:, None]; b = np.cross(d, (0, 0, 1.))
        Piece('Head Top', np.stack([L + (np.array((0, 0, 1.)) * cos(t) + b * sin(t)) * rr for t in np.linspace(0, tau, 6)], 1), K['lash'])
        for i in range(21):
            t = i / 20; q = -.70 + 2.35 * t; l = (.026 + .046 * t ** 1.3 - .020 * max(0, t - .9) * 10 * .5) * (1 if i % 2 == 0 else .72); P = spline([rim(q, .120, .036), rim(q + .02, .120 + l * .42, .066), rim(q + .17, .120 + l, .070 - .020 * t)], 6); d = unit(np.gradient(P, axis=0)); b = unit(np.cross(d, (0, 0, 1.))); w = np.linspace(1, .06, 6)[:, None] * .0034
            Piece('Head Top', np.stack((P - b * w, P + np.array((0, 0, .003)) * w / .0068, P + b * w), 1), K['lash'], far=i % 2 == 0)


def necklace():
    ring = lambda a, y, r: np.array((r * sin(a), y, r * cos(a)))
    for i in range(19):
        a = radians(-76 + 152 * i / 18); y = 1.184 - .026 * cos(a * 1.15) ** 2; r = .2700 + (1.20 - y) * .12; gem('Body Top', ring(a, y, r), (sin(a), .25, cos(a)), .0125, .0125, .009, far=i % 2 == 0)
        if i % 3 == 0 and 0 < i < 18 and i != 9: pear('Body Top', ring(a, y - .012, r + .006), .040, .0115, far=False)
    gem('Body Top', ring(0, 1.137, .292), (0, .12, 1), .019, .019, .014); at = ring(0, 1.112, .306); u, v = np.array((0, 1., 0)), np.array((1., 0, 0)); o = np.array((0, .06, 1.))
    # The great drop: a kite with a table, in a silver rim.
    k = [(0, 0), (.026, -.040), (.033, -.066), (.024, -.092), (0, -.128), (-.024, -.092), (-.033, -.066), (-.026, -.040), (0, 0)]; f = lambda s, z: np.stack([at + v * x * s + u * ((y + .062) * s - .062) + o * z for x, y in k])
    Piece('Body Top', np.stack((f(1, .002), f(.74, .015), f(.40, .020), f(.001, .020))), K['diamond'], kind=4, flat=True); Piece('Body Top', np.stack((f(1.0, .006), f(1.10, .010), f(1.20, .003), f(1.14, -.004))), K['silver'])


def limb(s, name):
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0)); d = unit(tip - top); y = -d; z = np.array((0, 0, 1.)); x = np.cross(y, z); return lambda a, b, c: top + x * np.asarray(a)[..., None] + y * np.asarray(b)[..., None] + z * np.asarray(c)[..., None]


def gloves():
    first = {}
    for s, n in ((-1, 'Arm Left'), (1, 'Arm Right')):
        F = limb(s, n); h, w = 300, 180; t = np.linspace(0, 1, h)[:, None]; a = np.linspace(0, tau, w)[None]; y = -.115 - .375 * t
        r = np.interp(t, (0, .03, .25, .55, .74, .84, 1), (.0835, .0815, .0775, .0725, .0640, .0625, .0670)); P = F(r * np.cos(a), y * np.ones_like(a), r * np.sin(a)); q = Part('glove' + n, n, P); q.flip = (q.normals()[150, 0] * (P[150, 0] - P[150].mean(0))).sum() < 0
        b_ = 1.35 * np.sin(a + .6) + .5 * np.sin(2 * a + y * 31); wr = np.sin(y * 118 + b_ * 1.5 + 1.1 * np.sin(y * 47)) * (np.exp(-((y + .245) / .040) ** 2) * (.45 + .55 * np.cos(a - .5)) + .55 * np.exp(-((y + .385) / .024) ** 2)); q.relief = .0032 * wr; satin(q, '#1b161e', 90); q.albedo = q.albedo * .75 + .0012; q.give *= .55; q.rough = q.rough - .06; q.relief += .003 * smooth(.02, .008, t)
        q.low = (18, 18); q.kind = 6; parts.append(q)
        if first: q.twin = first['q']
        else: items.append(q); first['q'] = q
        # The hand: a palm and fingers, slightly closed.
        def finger(P0, rad, k):
            S = spline(np.array(P0), 9); d = unit(np.gradient(S, axis=0)); o = unit(np.cross(d, (.3, .1, 1.))); b = np.cross(d, o); rr = np.array([rad * v for v in (.92, 1, .97, .95, .97, .92, .86, .66, .02)])[:, None]
            G = np.stack([S + (o * cos(t_) + b * sin(t_)) * rr for t_ in np.linspace(0, tau, 9)], 1); Piece(n, G, first['q'], uv=(.1 + .2 * k, .30, .25 + .2 * k, .52), flip=((G - S[:, None]) * np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))).sum() < 0)
        pal = [(0, -.480, 0), (0, -.505, .006), (0, -.535, .010), (0, -.560, .010), (0, -.575, .008)]; C = np.array(pal); a_ = np.linspace(0, tau, 15); G = np.stack([F(np.full(15, c[0]) + .034 * k_ * np.cos(a_), np.full(15, c[1]), c[2] + .057 * m_ * np.sin(a_)) for c, k_, m_ in zip(C, (1.72, 1.35, 1.1, .92, .02), (1.10, 1.08, 1.05, .95, .02))])
        Piece(n, G, first['q'], uv=(0, .74, 1, .98), flip=((G - G.mean(1, keepdims=True)) * np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))).sum() < 0)
        for k, z in enumerate((.041, .014, -.013, -.038)): l = (.066, .074, .068, .054)[k]; finger([F(0, -.545, z), F(-s * .004, -.545 - l * .5, z * 1.06), F(-s * .016, -.545 - l, z * 1.08 + .004)], .0158 - .0012 * (k == 3), k)
        finger([F(0, -.488, .046), F(-s * .006, -.520, .074), F(-s * .016, -.556, .082)], .0170, 1)
        # Two rows of stones.
        for r_, y_ in ((.0735, -.408), (.0735, -.432)):
            for i in range(17): t_ = tau * (i + .5 * (y_ < -.42)) / 17; gem(n, F(r_ * cos(t_), y_, r_ * sin(t_)), F(cos(t_), 0, sin(t_)) - F(0, 0, 0), .0105, .0105, .008, up=(F(0, 1, 0) - F(0, 0, 0)), n=6, setting=False, far=i % 2 == 0)
        Piece(n, np.stack([F(.0720 * np.cos(a_), np.full(15, y_), .0720 * np.sin(a_)) for y_ in (-.394, -.420, -.446)]), K['silver'])


def legs():
    first = {}
    for s, n in ((-1, 'Leg Left'), (1, 'Leg Right')):
        X = s * .1292; w = 200; a = np.linspace(0, tau, w)[None]
        prof = np.array([(.150, .076, .086, .002), (.142, .082, .095, .004), (.110, .080, .100, .010), (.088, .083, .116, .020), (.060, .087, .137, .031), (.032, .087, .150, .036), (.020, .083, .147, .036), (.018, .089, .153, .036), (.002, .089, .153, .036)]); t = np.linspace(0, 1, 150); k = np.linspace(0, 1, len(prof)); I = [np.interp(t, k, prof[:, i])[:, None] for i in range(4)]
        P = np.stack((X + I[1] * np.sin(a), I[0] * np.ones_like(a), I[3] + I[2] * np.cos(a)), -1); q = Part('shoe' + n, n, P); q.flip = (q.normals()[70, 0])[2] < 0; q.albedo[:] = lin('#0f0b10'); q.rough = .16 + .22 * noise((150, w), 30, 4, 3); q.relief = .0012 * np.sin(I[0] * 260 + 2 * np.sin(a * 2)) * smooth(.06, .10, I[0]); q.low = (12, 18); q.kind = 6; q.give = q.give + .3; parts.append(q)
        if first: q.twin = first['q']
        else: items.append(q); first['q'] = q
        b = np.linspace(0, tau, 19); ring = lambda y, r, z=0.: np.stack((X + r * np.sin(b), np.full(19, y), z + r * np.cos(b)), 1)
        for y, h in ((.262, .017), (.312, .017)):
            Piece(n, np.stack((ring(y + h, .087), ring(y + h * .8, .0935), ring(y - h * .8, .0935), ring(y - h, .087))), first['q'], uv=(0, .10, 1, .2)); gem(n, (X, y, .0955), (0, 0, 1), .015, .013, .009, n=4)
        Piece(n, np.stack((ring(.494, .110), ring(.486, .1155), ring(.466, .1145), ring(.458, .108))), first['q'], uv=(0, .10, 1, .2))


def shade_all(rays=110, cell=.0055, reach=.34):
    """How much of the sky each place sees, past every other part, the tufts and petals and the player's body: a height map a direction."""
    from peek import robot_points
    pts, nor, own, both, shapes = [], [], [], [], []
    mine = [q for q in parts if not getattr(q, 'twin', None)]
    for k, q in enumerate(parts):
        src = getattr(q, 'twin', None) or q; h, w = q.size; rr, cc = (np.unique(np.linspace(0, n - 1, min(n, int(np.clip(m, 24, 230)))).round().astype(int)) for n, m in ((h, h * q.metres()[0] / .005), (w, w * q.metres()[1] / .005)))
        P = (q.P + q.normals() * blur(src.relief, 2)[..., None])[np.ix_(rr, cc)]; pts.append(P.reshape(-1, 3)); nor.append(q.normals()[np.ix_(rr, cc)].reshape(-1, 3)); own.append(src.hole[np.ix_(rr, cc)].reshape(-1) > .5); both.append(np.full(len(rr) * len(cc), q.double)); shapes.append((len(rr), len(cc)))
    for p in pieces:
        G = p.G; m = G[G.shape[0] // 2, G.shape[1] // 2][None]; n = np.cross(G[-1, -1] - G[0, 0], G[0, -1] - G[-1, 0]); n = unit(n if (n @ (m[0] - (0, m[0][1], 0))) > 0 else -n)[None]
        d = np.concatenate((G.reshape(-1, 3), ((G[:-1, :-1] + G[1:, 1:]) / 2).reshape(-1, 3))); pts.append(np.concatenate((m, d))); nor.append(np.repeat(n, len(d) + 1, 0)); own.append(np.full(len(d) + 1, p.near)); both.append(np.ones(len(d) + 1, bool)); shapes.append(None)
    V, _ = robot_points(sys.argv[2]); N0 = sum(map(len, pts)); pts.append(V); P, N, cast, two = np.concatenate(pts), np.concatenate(nor), np.concatenate(own + [np.ones(len(V), bool)]), np.concatenate(both)
    k = np.arange(rays) + .5; y = 1 - 2 * k / rays; f = k * 2.39996; D = np.stack((np.sqrt(1 - y * y) * np.cos(f), y, np.sqrt(1 - y * y) * np.sin(f)), 1); A, B, S = (np.zeros((N0, 2)) for _ in range(3)); n = int(3.0 / cell)
    for d in D:
        s = unit(np.cross(d, (.3, .9, .2))); t = np.cross(d, s); x = ((P @ s) / cell + n / 2).astype(int).clip(1, n - 2); z = ((P @ t) / cell + n / 2).astype(int).clip(1, n - 2); h = P @ d; H = np.full(n * n, -9.); np.maximum.at(H, (x * n + z)[cast], h[cast]); H = H.reshape(n, n)
        H = nd.grey_closing(H, 3); over = H[x[:N0], z[:N0]] - h[:N0]; hid = np.where(over > .009, 1 - .85 * np.clip(over / reach, 0, 1), 0); hid = hid if d[1] > 0 else np.maximum(hid, .62 * -d[1] * np.exp(-P[:N0, 1] / .5))
        c = N[:N0] @ d
        for i, e in enumerate((c, -c)): e = np.clip(e, 0, 1); A[:, i] += e * (1 - hid); B[:, i] += e
    sky = A / np.maximum(B, 1e-6); sky = np.where(two, sky.max(1), sky[:, 0]); o = 0
    for q, sh in zip(parts, shapes):
        m = sh[0] * sh[1]; a = blur(sky[o:o + m].reshape(sh), .8); o += m
        if getattr(q, 'twin', None): continue
        q.shaded = np.clip(nd.zoom(a, (q.size[0] / sh[0], q.size[1] / sh[1]), order=1, mode='nearest', grid_mode=True) ** 1.15, 0, 1)
    for p in pieces: m = p.G.shape[0] * p.G.shape[1] + (p.G.shape[0] - 1) * (p.G.shape[1] - 1) + 1; p.sky = float(np.clip(.30 + .80 * sky[o:o + m].mean(), .85 if p.card in (K['pearl'], K['diamond']) else 0, 1)); p.shade = np.asarray(p.shade, float) * (.45 + .60 * p.sky); o += m


def chains():
    """Mod/HostChains.cs: 0..13 the skirt from one edge of the slit round to the other, 14 15 the bow's tails, 16 the lock by the cheek, 17..28 the plumes, 29 30 the earrings."""
    by = {q.name: q for q in parts}; L = []
    def one(P, side=-1, on='body', **k): L.append({**dict(stiff=1., weight=1., damp=1., wind=1., thick=.02), 'at': [[round(float(v), 4) for v in p] for p in P], 'side': side, 'on': on, **k})
    def down(P, n): return P[np.linspace(0, len(P) - 1, n).round().astype(int)]
    S = by['skirt'].P
    for k, c in enumerate(np.linspace(0, S.shape[1] - 1, 14).round().astype(int)): one(down(S[:, c], 5), k + 1 if k < 13 else -1, weight=1.15, stiff=1.45, wind=.6, thick=.045)
    for n in 'lr': P = by['tail' + n].P; one(down(P[:, P.shape[1] // 2], 4), weight=.9, thick=.035)
    one(down(by['cheek'].P.mean(1), 4), on='head', stiff=2.5, weight=.5)
    for S in PLUMES: one(down(S, 4), on='head', stiff=3.4, weight=.6, wind=.8)
    for at in (np.array((-.286, 1.392, .100)), np.array((.226, 1.350, .196))): one([at - (0, .16 * u, 0) for u in (0, .33, .66, 1)], on='head', stiff=1.1, weight=1.0, damp=1.5, wind=.2, thick=.012)
    assert len(L) <= 32 and sum(len(c['at']) for c in L) <= 160; return L


def look(out, angles, **k):
    """Everything as points with its paint."""
    from peek import picture
    S = []
    for q in parts:
        src = getattr(q, 'twin', None) or q; m = src.hole > .5; ao = src.shaded if src.shaded is not None else np.ones(src.size); g = src.glow
        S.append((q.sculpted_ if hasattr(q, 'sculpted_') else (q.P + q.normals() * src.relief[..., None])[m], (src.albedo * (.35 + .65 * ao)[..., None])[m], None, g[m])); P = q.P + q.normals() * src.relief[..., None]; S[-1] = (P[m], S[-1][1], q.normals(P)[m], g[m])
    for p in pieces:
        if not p.near: continue
        G = p.G; d = max(np.linalg.norm(np.diff(G, axis=0), axis=2).sum(0).max(), np.linalg.norm(np.diff(G, axis=1), axis=2).sum(1).max()); a = np.linalg.norm(np.diff(G, axis=0), axis=2).sum(0).max(); b = np.linalg.norm(np.diff(G, axis=1), axis=2).sum(1).max()
        h, w = (int(np.clip(x / .0022, 6, 260)) for x in (a, b)); q = np.meshgrid(np.linspace(0, G.shape[0] - 1, h), np.linspace(0, G.shape[1] - 1, w), indexing='ij'); f = lambda A: nd.map_coordinates(np.broadcast_to(A, G.shape[:2]).astype(float), q, order=1)
        P = np.stack([f(G[..., i]) for i in range(3)], -1); u0, v0, u1, v1 = p.uv or (0, 0, 1, 1); c = p.card; H, W_ = c.size; hole = c.hole; al = c.albedo
        yy = np.clip((v0 + (v1 - v0) * q[0] / (G.shape[0] - 1)) * (H - 1), 0, H - 1).round().astype(int); xx = np.clip((f(p.across) if getattr(p, 'across', None) is not None else u0 + (u1 - u0) * q[1] / (G.shape[1] - 1)) * (W_ - 1), 0, W_ - 1).round().astype(int)
        m = hole[yy, xx] > .5; n = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0))); n = -n if p.flip else n; ao = c.ao if isinstance(c, Card) else np.ones(c.size)
        S.append((P[m], (al[yy, xx] * (.35 + .65 * ao[yy, xx])[..., None] * f(np.asarray(p.shade, float))[..., None])[m], n[m]))
    picture(S, angles, out, sys.argv[2], **k)


def build(shade):
    shared(); art = cards.lace_art(W); say('pictures')
    skirt(art); say('skirt'); bodice(art); sashes(); bow(); say('sashes, bow'); stole(); say('stole'); coiffure(); say('hair'); plumes(); rose(); head_jewels(); necklace(); gloves(); legs(); say('small things', len(pieces), 'pieces')
    used = pack(items, SIDE); say('atlas filled to', used)
    for q in parts:
        if getattr(q, 'twin', None): q.at = q.twin.at
    shade_all(); st = next(q for q in parts if q.name == 'stole'); st.shaded = .72 + .28 * st.shaded; say('shade')
    for q in items:                                            # what the light does not reach is darker in the paint too
        if isinstance(q, Part) and q.shaded is not None: q.albedo *= mix(np.array((.42, .34, .40)), np.ones(3), smooth(.10, .85, q.shaded))
    # The sign lights what is near it: the bodice, the skirt, the fur, the gloves.
    from scipy.spatial import cKDTree
    by = {q.name: q for q in parts}; signs = np.concatenate([by[n].P[8:-8:14, ::22][(by[n].glow[8:-8:14, ::22].sum(-1) > .5)] for n in ('sash', 'behind')]); tree = cKDTree(signs)
    for n in ('bodice', 'frill', 'skirt', 'stole', 'loopl', 'loopr', 'knot'):
        q = by[n]; h, w = q.size; g = q.P[::6, ::6]; d, i = tree.query(g.reshape(-1, 3)); way = unit(signs[i] - g.reshape(-1, 3)); f = np.clip((q.normals()[::6, ::6].reshape(-1, 3) * way).sum(-1) * .6 + .5, 0, 1) * np.exp(-d / .075) * .11
        f = nd.zoom(f.reshape(g.shape[:2]), (h / g.shape[0], w / g.shape[1]), order=1, mode='nearest', grid_mode=True); q.glow = q.glow + blur(f, 5)[..., None] * (lin('#ff2f80') * .35 + q.albedo * lin('#ff5fa0') * 1.6)
    OUT.mkdir(parents=True, exist_ok=True); atlas(items, SIDE, OUT, 'suit4'); say('pictures written')
    M = Mesh(RIG, SIDE); (py, px), (ph, pw) = K['petal'].at, K['petal'].size; M.words = dict(chains=chains(), petal=[round(v, 5) for v in ((px + 2) / SIDE, 1 - (py + ph - 2) / SIDE, (px + pw - 2) / SIDE, 1 - (py + 2) / SIDE)])
    # Single lines (31): every vertex says where on its line it hangs, and which way the line goes there.
    lines = [np.array(c['at']) for c in M.words['chains']]; plain_add = M.add
    def add(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion=0, pivot=(0, 0, 0), axis=(0, 1, 0), weight=0., extra=0., fold=0.):
        if np.ndim(motion) == 0 and motion == 31:
            L = lines[int(round(float(np.ravel(extra)[0])))]; x = np.broadcast_to(np.asarray(weight, float), (len(P),)).clip(0, 1) * (len(L) - 1); at = np.arange(len(L)); D = unit(np.gradient(L, axis=0))
            pivot = np.stack([np.interp(x, at, L[:, k]) for k in range(3)], 1); axis = unit(np.stack([np.interp(x, at, D[:, k]) for k in range(3)], 1))
        plain_add(socket, fine, blend, P, N, T, sign, uv, tri, colour, motion, pivot, axis, weight, extra, fold)
    M.add = add
    for q in parts:
        if getattr(q, 'twin', None): bump(q)
        M.part(q, items)
    for p in pieces:
        if p.near: p.add(M, False)
        if p.far: p.add(M, True)
    M.write(OUT / 'suit4.bin'); say('mesh')


if __name__ == '__main__':
    build('shade' in sys.argv[4:])
    for a in sys.argv[4:]:
        if a.startswith('look='): look(a[5:] + '-all.jpg', (0, 90, 180), h=1000, w=860, span=2.1, mid=.98); look(a[5:] + '-head.jpg', (0, 40, 180), h=800, w=800, span=1.0, mid=1.52); say('pictures of her')
