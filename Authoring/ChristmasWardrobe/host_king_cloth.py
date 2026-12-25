"""The king's mantle, hung as heavy velvet from the shoulders to the floor (HostSuitShader/lady/cloth.py is the solver).
python host_king_cloth.py work-dir   ->  mantle.npz: P (rows from the collar down, columns from his left front edge round the back to the right one)
Angles: 0 in front, + towards x. Metres, x right, y up, z forward."""
import sys, time
from math import pi, tau, radians
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'HostSuitShader/lady'))
from cloth import Sheet, settle

sm = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
M, N = 27, 85
TOP, HEM = 1.150, .030
T = time.time()
p = np.linspace(0, 1, N); t = np.linspace(0, 1, M)
back = lambda a: np.clip(-np.cos(a), 0, 1)                    # 1 behind him
side = lambda a: np.abs(np.sin(a))


def edge(t): return radians(27) + radians(9) * sm(.0, 1, t)       # half the gap in front


def least(a, y):
    """What he wears under it: the tunic and its skirt, the shoulders."""
    r = np.interp(y, (.0, .30, .72, .80, 1.0, 1.12, 1.24), (.30, .43, .375, .375, .345, .335, .31))
    return r + .040 * side(a) ** 6 * sm(.98, 1.10, y)


def over(P, old, off, w):
    free = w > 0; y = P[..., 1]; d = np.hypot(P[..., 0], P[..., 2]) + 1e-9; a = np.arctan2(P[..., 0], P[..., 2]); r = least(a, y) + off
    hit = (d < r) & free; k = (r / d)[hit]; P[..., 0][hit] *= k; P[..., 2][hit] *= k; P[hit] = P[hit] * .7 + old[hit] * .3
    low = (P[..., 1] < .02) & free; P[..., 1][low] = .02
    for i in (0, 2): P[..., i][low] = old[..., i][low] * .85 + P[..., i][low] * .15


def wave(a):
    """Where the folds fall: broad and uneven; quiet behind the lion."""
    b = np.arctan2(np.sin(a - pi), np.cos(a - pi))                # 0 in the middle of the back
    q = b + .16 * np.sin(b * 2.3 + .7) + .07 * np.sin(b * 5.1 + 2)
    f = .62 * np.cos(q * 11.0 + .5) + .30 * np.cos(q * 17.3 + 2.1) + .24 * np.cos(q * 6.1 + 4.)
    f = np.sign(f) * np.abs(f) ** .85
    return f * (.16 + .84 * sm(.42, .85, np.abs(b)))


def rest():
    A = np.stack([edge(k) + p * (tau - 2 * edge(k)) for k in t])
    r0 = .350 + .012 * back(A[0]) + .034 * side(A[0]) ** 4
    hem = .545 + .090 * side(A[-1]) ** 1.5 + .085 * back(A[-1]) ** .8
    q = t[:, None] ** 1.08
    # Drawn in a little where the arms come out.
    waist = -.030 * side(A) ** 6 * np.exp(-((t[:, None] - .40) / .20) ** 2)
    r = r0[None] * (1 - q) + hem[None] * q + waist + wave(A) * .062 * sm(.0, .80, t[:, None]) ** .8
    y = TOP + .012 * back(A) + (HEM - TOP) * t[:, None] * np.ones((1, N))
    return A, np.stack((r * np.sin(A), y, r * np.cos(A)), -1)


if __name__ == '__main__':
    W = Path(sys.argv[1]); W.mkdir(parents=True, exist_ok=True); A, P = rest()
    across = np.linalg.norm(np.diff(P, axis=1), axis=2); along = np.linalg.norm(np.diff(P, axis=0), axis=2)
    # More cloth than the way it goes: least behind the lion, most at the sides, so that it falls into folds of its own.
    b = np.abs(np.arctan2(np.sin(A - pi), np.cos(A - pi))); more = 1.02 + .20 * sm(.35, .9, (b[:, 1:] + b[:, :-1]) / 2) * (1 - .75 * sm(1.9, 2.5, (b[:, 1:] + b[:, :-1]) / 2))
    across = across * (1 + (more - 1) * sm(0, .25, t)[:, None] * (1 - .6 * sm(.8, 1, t))[:, None]); along = along * 1.022
    pin = np.zeros((M, N)); pin[0] = 1; pin[-1] = 1
    s = Sheet(P, along, across, pin, bend=.30, shear=.30, damp=.975, thick=.012)
    settle(s, over, 1.6, n=5, log=f'coarse {time.time() - T:.0f} s')
    for sec, bend in ((.8, .34), (.35, .30)):
        s = s.finer(); s.bend = bend; s.goal = s.P.copy(); settle(s, over, sec, h=1 / 300, n=5, log=f'finer {s.P.shape[:2]} {time.time() - T:.0f} s')
    s.V[:] = 0; settle(s, over, .06, h=1 / 300, n=8); P = s.P
    np.savez_compressed(W / 'mantle.npz', P=P); print('mantle', P.min((0, 1)).round(3), P.max((0, 1)).round(3), f'{time.time() - T:.0f} s')
    if len(sys.argv) > 2:
        from peek import picture
        picture([(P, (.30, .012, .030))], (180, 215, 0, 60), sys.argv[2], '/Users/server/dpw-033-notes/keeper/rig/rig.json', h=620, w=560, span=1.6, mid=.62)
