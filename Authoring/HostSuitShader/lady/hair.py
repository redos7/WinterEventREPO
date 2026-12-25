"""Her hair: one combed surface from the parting round the whole head, waves that deepen down her right side, a roll at the nape, loose locks.
Every surface is rows from the root down and columns across the strands. python3 hair.py out.jpg rig.json : a look."""
import sys
from pathlib import Path
import numpy as np
from math import pi, tau, sin, cos, radians
sys.path.insert(0, str(Path(__file__).resolve().parent))
C = np.array((0., 1.475, 0.)); R0 = .2545
sm = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
unit = lambda v: v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)
lerp = lambda x, X, Y: np.interp(x, X, Y)


def soft(x, X, Y):
    from scipy.interpolate import PchipInterpolator
    return PchipInterpolator(X, Y)(x)


def scalp(d, y):
    """The bare head under a place: ball above, drum below."""
    return np.full(np.shape(y), R0)


def cap(rows, cols, bare=False):
    v = np.linspace(0, 1, cols); az = soft(v, (0, .10, .30, .50, .70, .88, 1), (50, 62, 100, 180, 246, 288, 300))         # where each strand ends, from the front to her right (+x) and round
    # The parting: from over her left eye back to the crown.
    k = soft(az, (50, 95, 150, 205, 250, 300), (0, .42, .92, 1., .55, .06))
    root = np.stack((-.112 + .030 * k + 0 * k, np.zeros_like(k), .150 - .215 * k), -1)
    root[:, 1] = np.sqrt(np.maximum(R0 ** 2 - root[:, 0] ** 2 - root[:, 2] ** 2, 0))
    a0 = unit(root); A = np.radians(az)
    el = 0 * az                                                         # over the ball to its equator, then down
    a1 = np.stack((np.cos(el) * np.sin(A), np.sin(el), np.cos(el) * np.cos(A)), -1)
    yend = soft(az, (50, 60, 80, 110, 145, 180, 215, 250, 285, 300), (1.300, 1.262, 1.238, 1.245, 1.300, 1.325, 1.320, 1.305, 1.300, 1.340))
    w = np.arccos(np.clip((a0 * a1).sum(-1), -1, 1))
    y1 = 1.475 + R0 * np.sin(el); arc = w * R0; down = y1 - yend; whole = arc + down
    u = np.linspace(0, 1, rows)[:, None]; s = u * whole                                                  # metres along the strand
    q = np.clip(s / arc, 0, 1)
    # Strands leave the parting steeply and lean over: the way across is a little late.
    d = (np.sin((1 - q) * w)[..., None] * a0 + np.sin(q * w)[..., None] * a1) / np.sin(w)[None, :, None]
    y = np.where(s < arc, 1.475 + R0 * d[..., 1], y1 - (s - arc))
    dirn = np.where((s < arc)[..., None], d, 0); flat = np.stack((np.sin(A), np.zeros_like(A), np.cos(A)), -1)
    dirn = unit(np.where((s < arc)[..., None], dirn, flat[None]))
    # Volume: over the parting it rises at once, then swells to her right.
    right = np.exp(-((az - 86) / 46) ** 2); behind = np.exp(-((az - 182) / 50) ** 2)
    lift = .008 + (.040 + .030 * np.exp(-((az - 70) / 45) ** 2)) * sm(0, .070, s) + (.012 + .036 * right + .024 * behind) * sm(.04, .36, s) + (.040 * right - .010 * behind) * sm(1.52, 1.30, y)
    front = sm(0, .070, v) * sm(1, .94, v)                                                                 # the edges lie down on the head
    lift = lift * (.16 + .84 * front ** .55)
    if bare: return dirn, y, lift
    # Waves: the strands swing forward and back, all together; where they turn the hair stands off, between it lies close.
    deep = (.004 + .040 * np.exp(-((az - 80) / 38) ** 2) + .016 * np.exp(-((az - 288) / 36) ** 2) + .010 * np.exp(-((az - 140) / 30) ** 2)) * sm(1.700, 1.530, y)
    ph = tau * (1.690 - y) / .165 + np.radians(az - 80) * .55 + .25 * np.sin(np.radians(az) * 2.5)
    r = scalp(None, y) + lift; r = np.where(s < arc, R0 + lift, r)
    P = np.where((s < arc)[..., None], C + dirn * r[..., None], np.stack((r * np.sin(A), y, r * np.cos(A)), -1))
    N = dirn; side = np.stack((np.cos(A), np.zeros_like(A), -np.sin(A)), -1)[None]
    swing = np.where(az < 180, 1, -1)
    P = P + side * (deep * np.sin(ph) * swing)[..., None] + N * (deep * .62 * np.cos(ph + .5) * (.3 + .7 * front))[..., None]
    # Broad locks within it: shallow furrows from root to tip that wander.
    lk = 13 * tau * v ** .9 + .8 * np.sin(s * 7 + v * 11) + .5 * np.sin(v * 37)
    groove = (np.abs(np.sin(lk / 2)) ** .55 - .75) * (.005 + .010 * right + .004 * sm(1.5, 1.35, y)) * sm(.05, .26, s) * front
    P = P + N * groove[..., None]
    from scipy.ndimage import gaussian_filter
    q_ = 1 - sm(.10, .42, s); P = np.stack([P[..., i] * (1 - q_) + gaussian_filter(P[..., i], (3, 9), mode='nearest') * q_ for i in range(3)], -1)
    # The ends roll in under themselves.
    e = np.clip((u - .90) / .10, 0, 1); into = (lift + .5 * deep) * (1 - np.sqrt(np.clip(1 - e ** 2, 0, 1)))
    P = P - N * into[..., None]; P[..., 1] -= .012 * np.sin(e * pi)
    return P


def tube(path, wide, high, rows, cols, twist=0., grooves=0, seed=0., axis_out=None):
    """A closed lock along a path. rows go round it, columns along?  No: rows along the path, columns round. out: the way it bulges."""
    from scipy.interpolate import CubicSpline
    K = np.array(path, float); t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(K, axis=0), axis=1))]; t /= t[-1]
    x = np.linspace(0, 1, rows); Q = CubicSpline(t, K)(x); T = unit(np.gradient(Q, axis=0))
    o = np.stack([lerp(x, np.linspace(0, 1, len(axis_out)), np.array(axis_out, float)[:, i]) for i in range(3)], -1)
    o = unit(o - T * (o * T).sum(-1, keepdims=True)); b = np.cross(T, o)
    f = lambda q: np.array([q(k) for k in x]) if callable(q) else np.full(rows, q)
    W, H = f(wide)[:, None], f(high)[:, None]; a = np.linspace(0, tau, cols)[None] + twist * x[:, None]
    g = 1 + (.10 * (np.abs(np.sin(a * grooves / 2 + seed + 1.2 * np.sin(x[:, None] * 5))) ** .6 - .7) if grooves else 0)
    return Q[:, None] + o[:, None] * (np.cos(a) * H * g)[..., None] + b[:, None] * (np.sin(a) * W * g)[..., None]


def roll():
    """At the nape: hair wound round and under, from behind one ear to the other. Columns go along the head, rows round the roll (the way of the strands)."""
    n, m = 90, 260
    x = np.linspace(0, 1, m); az = np.radians(118 + 134 * x)
    thick = .070 * np.clip(np.sin(pi * np.clip(x * .96 + .02, 0, 1)), 0, 1) ** .55 * (1 - .16 * np.exp(-((x - .5) / .05) ** 2)) + .004
    lobes = 1 + .07 * np.sin(x * tau * 2.0 + .6)
    r = R0 + .012 + thick * .80; y = 1.306 + .030 * np.abs(x - .5) * 2
    a = np.linspace(-.35 * pi, 1.45 * pi, n)[:, None]              # from the top, out, under, to the head
    out = np.stack((np.sin(az), 0 * az, np.cos(az)), -1)
    strand = 1 + .030 * np.sin(x * 88 + 2.2 * np.sin(a * 1.1) + 3 * np.sin(x * 9))
    H = thick * lobes * strand * (1 - .05 * a / pi)
    b = pi / 2 - a                                                 # the angle in the cut: up is pi/2
    return (out * r[:, None])[None] + (0, 1, 0) * y[None, :, None] + out[None] * (np.cos(b) * H)[..., None] + np.array((0, 1, 0)) * (np.sin(b) * H * .92)[..., None]


def on(az, y, lift):
    a = radians(az)
    if y > 1.475:
        h = min((y - 1.475) / (R0 + lift), .999); c = np.sqrt(1 - h * h); return np.array((c * sin(a), h, c * cos(a))) * (R0 + lift) + C
    return np.array(((R0 + .004 + lift) * sin(a), y, (R0 + .004 + lift) * cos(a)))


def locks():
    """Loose ones over the big surface: name, grid, how far it hangs free (root, end)."""
    L = []
    taper = lambda w, a=.10, b=.35: lambda t: w * (min(1, (t + .02) / a) ** .6) * min(1, ((1.02 - t) / b)) ** .7
    # The one by the cheek, on a chain: broad and thin, in the same swing as the rest.
    p = [on(47, 1.560, .050), on(56, 1.500, .062), on(66, 1.440, .078), on(64, 1.385, .070), on(54, 1.335, .072), on(52, 1.285, .084), on(60, 1.240, .092), on(70, 1.222, .080)]
    L.append(('cheek', tube(p, taper(.034, .25, .45), taper(.013, .25, .45), 200, 60, .2, 5, .3, [(.5, .5, .7), (.7, .1, .7), (.8, 0, .6), (.8, -.2, .5)])))
    return L


if __name__ == '__main__':
    from peek import picture
    c = (.085, .018, .012)
    S = [(cap(260, 620), c), (roll(), c)] + [(P, c) for _, P in locks()]
    picture(S, [float(x) for x in (sys.argv[3] if len(sys.argv) > 3 else '0,30,90,180,-90').split(',')], sys.argv[1], sys.argv[2], h=620, w=560, span=.86, mid=1.50)
