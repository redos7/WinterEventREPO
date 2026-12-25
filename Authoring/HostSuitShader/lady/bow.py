"""The bow behind, sculpted: two full loops whose pleats run out from the pinch, two tails that spread over the train.  python3 bow.py work-dir   (after gown.py)"""
import sys
from pathlib import Path
import numpy as np
from math import pi
from scipy import ndimage as nd
sys.path.insert(0, str(Path(__file__).resolve().parent))
W = Path(sys.argv[1]); K = np.array((0., .812, -.366))
sm = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
# How far out the gown is behind, by angle and height, smoothed: the tails lie on that.
G = np.load(W / 'gown.npz')['P'].reshape(-1, 3); az = np.degrees(np.arctan2(G[:, 0], -G[:, 2])); ra = np.hypot(G[:, 0], G[:, 2]); tab = np.full((60, 90), .315)
ok = (abs(az) < 89) & (G[:, 1] < .81); np.maximum.at(tab, ((G[ok, 1] / .82 * 59).astype(int), ((az[ok] + 90) / 180 * 89).astype(int)), ra[ok]); tab = nd.gaussian_filter(nd.grey_closing(tab, 5), 2.2, mode='nearest')
out = lambda a, y: nd.map_coordinates(tab, [np.clip(y / .82 * 59, 0, 59), np.clip((np.degrees(a) + 90) / 180 * 89, 0, 89)], order=1, mode='nearest')


def loop(s, h=170, w=460):
    """Columns run from the knot out over the back of the hand, round the end, and home underneath."""
    u = np.linspace(0, 1, w)[None]; v = np.linspace(-1, 1, h)[:, None]; L = .318
    q = np.where(u < .5, u * 2, 2 - u * 2); far = np.sin(np.clip(q, 0, 1) * pi / 2) ** 1.05; front = np.cos(pi * u)                       # 1 outside .. -1 inside
    tall = .036 + (.098 - .012 * (s > 0)) * sm(.0, .62, q) - .016 * sm(.72, 1, q); lift = .020 * np.sin(q * pi * .9) - .040 * q ** 1.7
    full = np.sin(pi * np.clip(q * .86 + .06, 0, 1)) ** .8                          # how far the loop stands open
    x = s * (.012 + L * far) + s * .012 * (v ** 2) * -sm(.5, 1, q)
    y = v * tall * (1 + .05 * front) + lift - .012 * (1 - front) * q
    z = -.018 - .062 * full * front - .030 * (1 - v ** 2) * full * (front > 0) - .5 * (L * far) ** 2 * -.95
    # Pleats: deep and close at the pinch, wide and soft further out, never two alike.
    ph = v * (5.6 - 2.6 * q) * pi * .5 + s * .7 + .9 * np.sin(v * 2.1 + s); near = np.exp(-q * 1.9)
    z = z - front * (.017 * near * np.cos(ph * 1.5) + .011 * np.exp(-((q - .45) / .32) ** 2) * np.cos(v * 4.4 + 1.3 * s + q * 2.6) + .006 * np.sin(v * 7 + q * 9 + s))
    y = y + .006 * np.sin(q * 7 + s) * abs(v) + .009 * near * np.sin(ph * 1.5)
    return np.stack(np.broadcast_arrays(x, y, z), -1) + K


def tail(s, h=340, w=140):
    t = np.linspace(0, 1, h)[:, None]; v = np.linspace(-1, 1, w)[None]; long_ = .405 + .070 * v * s + .012 * s
    half = .026 + .076 * sm(0, .30, t) + .020 * t; mid = s * (.020 + .175 * t ** 1.15 + .012 * np.sin(t * 5)); ph = v * 4.6 + .7 * s + .8 * np.sin(t * 3.0 + s); fold = np.sign(np.cos(ph)) * abs(np.cos(ph)) ** .7
    x = mid + v * half * (1 - .05 * fold); y = K[1] - .018 - long_ * t * (1 - .03 * v * s); a = np.arcsin(np.clip(x / .62, -.9, .9)) * 1.25
    a = np.arctan2(x, np.sqrt(np.maximum(out(np.arctan2(x, .36), y) ** 2 - x ** 2, .01)))
    ply = .010 * np.exp(-t * 5) * np.cos(v * 9 + s) ; r = out(a, y) + .022 + (.008 if s > 0 else 0) + (.004 + .036 * sm(.03, .45, t)) * (fold * .5 + .5) + ply + .010 * np.sin(t * 6.5 + v + s) * sm(.15, .5, t) + .050 * np.exp(-t * 9)
    return np.stack(np.broadcast_arrays(r * np.sin(a), np.maximum(y, .05), -r * np.cos(a)), -1)


if __name__ == '__main__':
    np.savez_compressed(W / 'bow.npz', loop_l=loop(-1), loop_r=loop(1), tail_l=tail(-1), tail_r=tail(1))
    if len(sys.argv) > 3:
        from peek import picture
        c = (.36, .014, .055); picture([(np.load(W / 'gown.npz')['P'], (.20, .006, .025))] + [(P, c) for P in np.load(W / 'bow.npz').values()], (180, 145, 235), sys.argv[2], sys.argv[3], h=760, w=700, span=1.25, mid=.60)
