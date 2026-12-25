"""The demon's cloth: a cape in four torn panels that smoulders at its edges, two tabs before, a black ragged coat under it."""
import hashlib, inspect
from pathlib import Path
from math import pi, tau, sin, cos, sqrt, radians
import numpy as np
import host_sculpt as h
from host_sculpt import *
from host_demon import ember, pnoise, chipped, chained, crack, lava, SOOT, LAVA
from host_angel_cloth import cut, finer, flat, outward
from host_demon_plate import gilt, kite

R = radians
BLOOD, WINE, NIGHT = lin('#690c1a'), lin('#35060e'), lin('#0c0204')


def hang(scratch):
    c = lambda v: (lambda t: v)
    line = lambda a, b: (lambda t: a + (b - a) * smooth(.12, 1., t))

    def layer(k, y=(0, .10, .22, .40, .60, .80, .95, 1.10, 1.20), r=(.70, .660, .585, .490, .425, .398, .392, .386, .362)):
        return lambda a, q: np.interp(q, y, r) + k
    pieces = {
        'front': (cut(line(R(40), R(35)), line(R(66), R(95)), 1.190, lambda p: .060 + .085 * p, .368, .720, 44, 34), lambda t: 1.02 + .22 * t, layer(.0), .45, 1.9),
        'cape': (cut(line(R(112), R(103)), line(R(152), R(148)), 1.190, lambda p: .165 - .080 * min(1, p * 1.8), .370, .700, 44, 42), lambda t: 1.02 + .22 * t, layer(.012), .45, 2.3),
        'tab': (cut(line(R(2.5), R(5)), line(R(52), R(60)), .806, lambda p: .318 + .125 * p, .350, .405, 26, 30), lambda t: 1.0 + .06 * t, layer(0, (0, .3, .6, .8), (.42, .400, .372, .350)), .7, 1.4),
        'coat': (cut(line(R(50), R(52)), line(R(179), R(176)), .806, lambda p: .235 + .05 * p, .350, .470, 30, 70), lambda t: 1.03 + .26 * t, layer(0, (0, .3, .6, .8), (.475, .425, .372, .348)), .35, 5),
    }
    src = (inspect.getsource(h.drape) + inspect.getsource(hang)).encode()
    done = Path(scratch) / f'demon-drape-{hashlib.md5(src).hexdigest()[:12]}.npz'
    done.parent.mkdir(parents=True, exist_ok=True)
    if not done.exists():
        for f in done.parent.glob('demon-drape-*.npz'):
            f.unlink()
        np.savez(done, **{k: h.drape(g, f, l, stiff=s, seed=i + 3, folds=n) for i, (k, (g, f, l, s, n)) in enumerate(pieces.items())})
    z = dict(np.load(done))
    for k, many, deep, seed in (('front', 3.1, .040, 1), ('cape', 3.7, .044, 2), ('coat', 9, .026, 3), ('tab', 1.6, .010, 4)):
        g = z[k]
        H, W = g.shape[:2]
        p, t = np.linspace(0, 1, W)[None], np.linspace(0, 1, H)[:, None]
        q = p * many + .24 * np.sin(p * many * 2.1 + seed) + .16 * t * np.sin(seed * 2.3)
        f = 1 - 2 * np.abs(np.sin(q * pi)) ** .70                # broad backs, narrow valleys
        half = np.cos(q * 2 * pi * 1.62 + seed * 1.7) * smooth(.8, .10, t) * .34
        o = g * (1, 0, 1)
        o = o / np.linalg.norm(o, axis=2, keepdims=True)
        z[k] = g + o * (deep * (.16 + .84 * t ** .75) * (-.5 * f + half) + deep * .35 * t)[..., None]
    return z


def ragged(q, seed, teeth, holes=(), slits=()):
    """Cuts the hem into long points, tears slits, burns holes. Returns metres to the nearest edge that was torn."""
    H, W = q.size
    X, D, w = flat(q)
    m = q.metres()
    x = (X + w[:, None] / 2) / w[:, None]                       # 0..1 across
    n1, n2 = noise((H, W), 40, 3, seed) - .5, noise((H, W), 9, 3, seed + 1) - .5
    T = np.interp(x + .010 * n1, [a for a, _ in teeth], [b for _, b in teeth])
    fray = noise((4, W), (3, 9), 3, seed + 2)[1]
    have = D > T + .022 * n1 + .014 * n2 + .016 * fray[None] - .004
    for x0, y0, deep, wide in slits:
        a = np.abs((x - x0) * w[:, None] - .035 * n1 - .01 * n2)
        have &= ~((a < wide * np.clip(1 - np.abs(D - y0) / deep, 0, 1) ** .8))
    for i, (x0, y0, a, b) in enumerate(holes):
        k = noise((H, W), 46, 3, seed + 20 + i) - .5
        g = np.hypot((x - x0) * w[:, None] / a, (D - y0) / b) + 1.0 * k + .5 * n2
        have &= ~(g < 1)
    have = nd.binary_opening(have, iterations=2)
    lab, _ = nd.label(have)
    have = lab == np.bincount(lab.ravel())[1:].argmax() + 1
    q.hole = have.astype(float)
    # The seam and the sides are whole cloth: they do not smoulder.
    pad = np.pad(have, ((8, 8), (8, 8)), mode='edge')
    E = nd.distance_transform_edt(pad, sampling=m)[8:-8, 8:-8]
    return X, D, w, E


def velvet(q, seed, tone=BLOOD, deep=WINE, dark=NIGHT):
    """Pile that drinks the light: bright on the backs of the folds, nearly black between them, threadbare in places."""
    H, W = q.size
    m = min(q.metres())
    base = q.sculpted()
    big = np.stack([nd.gaussian_filter(base[..., i], .034 / m, mode='nearest') for i in range(3)], -1)
    fold = np.clip(((base - big) * q.normals()).sum(-1) / .0095, -1, 1)
    n, f, s = noise((H, W), .09 / m, 4, seed), noise((H, W), .008 / m, 3, seed + 1), noise((H, W), (.12 / m, .006 / m), 3, seed + 2)
    q.relief = q.relief + .0008 * (f - .5) + .0010 * (s - .5)
    c = mix(deep, tone, np.clip(.50 + .55 * fold + .5 * (n - .5), 0, 1))
    c = mix(c, tone * 1.45 + .006, .55 * np.clip(fold - .35, 0, 1) * (.5 + s))
    c = mix(c, dark, np.clip(-fold * 1.25 - .10, 0, .93))
    c = c * (.80 + .40 * s)[..., None]
    c = mix(c, deep * .8, .35 * smooth(.62, .80, n))
    y = np.linspace(0, 1, H)[:, None]
    c = c * (1 - .45 * smooth(.14, 0, y))[..., None]
    q.albedo = np.clip(c, 0, 1)
    q.metal = np.zeros((H, W))
    q.rough = np.clip(.82 + .10 * (f - .5) - .12 * np.maximum(fold, 0) + .1 * np.maximum(-fold, 0), .4, .97)
    q.give = np.clip(.38 + .50 * fold, .02, 1)
    return fold, s


def smoulder(q, E, seed, wide=1., gain=1., low=None):
    """Char, a thin bright line, and heat that goes a little way into the cloth."""
    H, W = q.size
    m = min(q.metres())
    n, st = noise((H, W), .045 / m, 3, seed), noise((H, W), (.055 / m, .008 / m), 3, seed + 1)
    on = smooth(.28, .55, n) if low is None else np.maximum(smooth(.40, .62, n) * .75, low)
    char = np.exp(-np.maximum(E - .004, 0) / (.012 * wide))
    q.albedo = mix(q.albedo, SOOT, np.clip(.80 * char, 0, 1))
    line = np.exp(-np.maximum(E - .0012, 0) / .0034) * (.40 + .60 * on)
    into = np.exp(-E / (.026 * wide)) * (.35 + .9 * st) * on
    q.glow = np.maximum(q.glow, ember(gain * np.maximum(.93 * line, .56 * into)))
    q.rough = np.clip(q.rough + .15 * char, 0, .95)
    q.relief = q.relief + .0022 * np.exp(-E / .004)


def cloth(rig, scratch):
    G = hang(scratch)
    out = []

    def piece(name, H, W, low, seed):
        q = Part(name, 'Body Top', finer(G[name], H, W))
        outward(q)
        q.low, q.double, q.twin, q.kind = low, True, 'Body Top', LAVA
        return q
    # ---- the cape before the arms
    q = piece('front', 620, 300, (17, 11), 1)
    X, D, w, E = ragged(q, 701, [(0, .02), (.07, .0), (.16, .10), (.22, .13), (.33, .015), (.40, .10), (.47, .175), (.58, .045), (.66, .13), (.74, .19), (.88, .03), (.94, .015), (1, .06)],
                        [(.60, .345, .030, .062), (.30, .200, .016, .034), (.84, .255, .016, .040)], [(.72, .20, .13, .012), (.44, .20, .09, .009)])
    velvet(q, 702)
    y = np.linspace(0, 1, q.size[0])[:, None]
    smoulder(q, E, 703, 1.25, 1., smooth(.24, .05, D))
    d = X + w[:, None] / 2                                       # a thin gold cord down its inner edge
    q.relief = q.relief + np.sqrt(np.clip(1 - ((d - .0055) / .0055) ** 2, 0, 1)) * .0045
    g = smooth(.0112, .0100, d) * smooth(.10, .16, D)
    q.glow *= (1 - g)[..., None]
    gilt(q, g, 704, .35)
    chained(q, 3, 5, stiff=.75, weight=1.5, damp=1.05, wind=1.1, thick=.022)
    out.append(q)
    # ---- and behind them
    q = piece('cape', 640, 380, (17, 13), 2)
    X, D, w, E = ragged(q, 711, [(0, .06), (.05, .0), (.13, .12), (.19, .17), (.30, .03), (.37, .0), (.44, .13), (.50, .20), (.60, .035), (.67, .015), (.74, .14), (.80, .24), (.90, .14), (1, .28)],
                        [(.55, .390, .046, .070), (.24, .300, .018, .040), (.76, .52, .014, .036), (.36, .56, .010, .024)], [(.48, .24, .12, .012), (.82, .30, .16, .013), (.17, .20, .10, .010)])
    velvet(q, 712)
    smoulder(q, E, 713, 1.25, 1., smooth(.26, .05, D))
    chained(q, 3, 5, stiff=.70, weight=1.6, damp=1.05, wind=1.1, thick=.024)
    out.append(q)
    # ---- two tabs of black scale before, edged with gold, hot over the edge
    q = piece('tab', 340, 250, (9, 8), 3)
    X, D, w = flat(q)
    d = np.minimum(D, X + w[:, None] / 2)
    from host_demon_plate import rimmed, laminate
    kn, fc = chipped(q.size, q.metres(), .090, .0050, 721)
    n, st, s2 = noise(q.size, 60, 3, 722), noise(q.size, (56, 9), 3, 723), noise(q.size, (20, 5), 3, 724)
    r = np.random.default_rng(725)
    lines = [l for x, yy, a, L, wd in ((-.04, .02, 1.5, .13, .0060), (.045, .02, 1.7, .10, .0052), (.095, .02, 1.4, .09, .0046), (-.085, .06, 1.35, .10, .0044)) for l in crack(r, (x, yy), a, L, wd, 3)]
    rimmed(q, d, .0155, .0072, 720, kn, fc, lines, (X, D), seep=.5, worn=.35, rough=.50, extra=laminate(.55 * np.abs(X) - D, .098, .0105) * smooth(.014, .024, d))
    lick = smooth(.135, .012, D - .10 * (st - .5) - .05 * (n - .5)) * smooth(.35, .62, st) * (d > .0165) * (.5 + .9 * s2)
    q.glow = np.maximum(q.glow, ember(.70 * lick))
    chained(q, 2, 4, stiff=1.6, weight=1.4, damp=1.2, wind=.7, thick=.018)
    out.append(q)
    # ---- the coat: black rags to the calf, that only hold the figure together
    q = piece('coat', 290, 410, (11, 26), 4)
    X, D, w, E = ragged(q, 731, [(0, .02), (.05, .09), (.11, .0), (.18, .12), (.25, .02), (.33, .13), (.40, .01), (.48, .10), (.56, .0), (.64, .14), (.71, .02), (.79, .11), (.87, .0), (.94, .12), (1, .03)], [], [(.36, .16, .10, .010), (.68, .18, .10, .010)])
    velvet(q, 732, lin('#2a1e25'), lin('#170f14'), lin('#070405'))
    q.give *= .5
    smoulder(q, E, 733, .5, .52)
    chained(q, 3, 4, stiff=1.1, weight=1.3, damp=1.1, wind=.8, thick=.012)
    out.append(q)
    PINS.clear()
    PINS.append((out[0], .40, .50))
    return out


PINS = []


def studs(m, cards, far):
    """A gold lozenge on each front panel; it goes with the cloth it is pinned to."""
    gold = cards[1]
    for q, v, p in PINS:
        H, W = q.size
        i, j = int(v * (H - 1)), int(p * (W - 1))
        c, n = q.sculpted()[i, j], unit(q.normals()[i - 12:i + 12, j - 12:j + 12].mean((0, 1)))
        up = unit(q.P[i - 30, j] - q.P[i + 30, j])
        for sd in (1, -1):
            b = len(m.bits)
            mir = np.array((sd, 1, 1))
            kite(m, gold, far, (c + n * .006) * mir, n * mir, up * mir, .036, .066, .066, .026, table=.05)
            for k in m.bits[b:]:
                k['motion'][:] if False else None
                k['motion'] = np.full(len(k['P']), 30.)
                k['weight'] = np.full(len(k['P']), v)
                k['u'] = k['u'].copy()
                k['u'][:, 2] = q.extra[i, j] + (0 if sd > 0 else q.chains)
