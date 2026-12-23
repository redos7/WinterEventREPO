"""The high road's plan: Server/data/sky_road.json, read alike by the world and by the client.

road     [x, y, z, half width] every half metre, in the map's metres; a row with width 0 is a gap
pads     [x, y, z, radius]: round floors (a cloud, the hall at the end, and a small cloud under the gap)
stars    [x, z] on the last floor, from its middle
land     one row of the estate a string, two letters a metre: the way (x, z) to the nearest open ground from there
ground   one letter a metre: how high that ground is
Argument: a file of cells (.npz: ground, seen, cover, drail, top) made from the walk audit of the estate.
"""
import json, math, sys
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent.parent
X0, Z0, W, H = -46, -70, 95, 103
# From the knoll's shoulder beside the belfry: straight through it one walks into the bell.
FIRST = [(-22.35, .45, -63.0), (-21.7, .62, -63.9), (-20.8, 1.0, -65.0), (-19.2, 1.65, -66.3), (-16, 2.9, -67.3), (-10, 5.0, -67.6), (0, 8.2, -67), (9, 11.4, -63), (14.5, 14.2, -55),
         (16.5, 16.8, -45), (16.2, 19.2, -35), (15, 21.4, -25), (14, 23.4, -14), (13, 25.4, -3), (8.5, 27.2, 8), (-2, 29.0, 13.5), (-12.5, 30.6, 9), (-16.5, 32.2, -2)]
SECOND = [(-17.4, 31.9, -4.6), (-15.6, 32.0, -9.4), (-10, 32.4, -14.5), (-2, 33, -20), (7.2, 33.6, -25.0)]
THIRD = [(17.3, 33.58, -30.4), (19.6, 34.1, -32.6), (22, 35.2, -36), (25.5, 36.8, -41.2), (28.6, 38.0, -46)]
CLOUD, HALL, REST = (12.4, 33.6, -27.6, 7.0), (33.2, 38.0, -53.4, 8.6), (-16.95, 31.25, -3.3, 1.42)
HALF = 1.6


def curve(points, step=.5):
    p = np.array(points, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    fine = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1:i + 3]
        ts = [0.]
        for u, v in ((a, b), (b, c), (c, d)):
            ts.append(ts[-1] + math.sqrt(np.linalg.norm(v - u)))
        t0, t1, t2, t3 = ts
        for t in np.linspace(t1, t2, 80, endpoint=False):
            a1 = (t1 - t) / (t1 - t0) * a + (t - t0) / (t1 - t0) * b
            a2 = (t2 - t) / (t2 - t1) * b + (t - t1) / (t2 - t1) * c
            a3 = (t3 - t) / (t3 - t2) * c + (t - t2) / (t3 - t2) * d
            b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
            b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
            fine.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    fine.append(p[-2])
    fine = np.array(fine)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(fine, axis=0), axis=1))]
    n = max(2, int(round(s[-1] / step)) + 1)
    at = np.linspace(0, s[-1], n)
    out = np.stack([np.interp(at, s, fine[:, k]) for k in range(3)], 1)
    return out


def main(cells):
    road = []
    for i, part in enumerate((FIRST, SECOND, THIRD)):
        if i:
            road.append([0, 0, 0, 0])
        c = curve(part)
        slope = np.diff(c[:, 1]) / np.hypot(np.diff(c[:, 0]), np.diff(c[:, 2]))
        print(f'part {i}: {len(c)/2:.0f} m, steepest {math.degrees(math.atan(np.abs(slope).max())):.1f} deg')
        road += [[round(float(v), 3) for v in q] + [HALF if i else round(min(HALF, .9 + .1 * n), 2)] for n, q in enumerate(c)]
    d = np.load(cells)
    zz, xx = np.mgrid[0:H, 0:W]
    cx, cz = xx + X0 + .5, zz + Z0 + .5
    # near the foot one falls a few metres at most: under the spruces there is well enough
    clear = ~d['cover'] | (np.hypot(cx + 19, cz + 65) < 10)
    ok = (d['seen'] > 0) & (d['drail'] > 3.7) & (d['top'] < d['ground'] + .9) & (d['ground'] < 1.6)
    for x, z, r in ((2, -49.8, 3), (-24, -63.2, 1.6), (-42.25, 24.35, 9), (21, -23.5, 5)):
        ok &= np.hypot(cx - x, cz - z) > r
    ok &= (cx > X0 + 3) & (cx < X0 + W - 3) & (cz > Z0 + 3) & (cz < Z0 + H - 3)
    # there the library has the same heights
    ok &= ~((cx < -21) & (cz > -2))
    grown = ok.copy()
    for dz in (-1, 0, 1):
        for dx in (-1, 0, 1):
            grown &= np.roll(np.roll(ok, dz, 0), dx, 1)
    ok = grown & clear
    # nothing as small as a pocket: what a guest lands on is a yard, not a gap between two walls
    seen = np.zeros_like(ok); keep = np.zeros_like(ok)
    for r, c in zip(*np.nonzero(ok)):
        if seen[r, c]:
            continue
        todo, part = [(r, c)], []
        seen[r, c] = True
        while todo:
            a, b = todo.pop(); part.append((a, b))
            for u, v in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                if 0 <= u < H and 0 <= v < W and ok[u, v] and not seen[u, v]:
                    seen[u, v] = True; todo.append((u, v))
        if len(part) >= 16:
            for q in part:
                keep[q] = True
    ok = keep
    good = np.argwhere(ok)
    land, ground, worst = [], [], 0
    for r in range(H):
        row, low = '', ''
        for c in range(W):
            if ok[r, c]:
                a = b = 0
                g = d['ground'][r - 1:r + 2, c - 1:c + 2].max()
            else:
                k = ((good - (r, c)) ** 2).sum(1).argmin()
                b, a = good[k] - (r, c)
                worst = max(worst, math.hypot(a, b)); g = d['ground'][tuple(good[k])]
            assert abs(a) < 45 and abs(b) < 45
            row += chr(80 + a) + chr(80 + b)
            low += chr(48 + int(round((max(g, -.4) + .4) * 10)))
        land.append(row.replace('\\', '~')); ground.append(low.replace('\\', '~'))
    turn = math.atan2(THIRD[-1][0] - HALL[0], THIRD[-1][2] - HALL[2])
    stars = [[round(6.0 * math.sin(turn + math.radians(a)), 2), round(6.0 * math.cos(turn + math.radians(a)), 2)] for a in (36, 72, 108, 144, 180, 216, 252, 288, 324)]
    stars += [[round(3.0 * math.sin(turn + math.radians(a)), 2), round(3.0 * math.cos(turn + math.radians(a)), 2)] for a in (60, 180, 300)]
    plan = dict(road=road, pads=[list(CLOUD), list(HALL), list(REST)], stars=stars, corner=[X0, Z0], land=land, ground=ground)
    (HERE / 'Server/data/sky_road.json').write_text(json.dumps(plan, separators=(',', ':')) + '\n')
    print('open cells', int(ok.sum()), 'farthest from one', round(worst, 1), 'samples', len(road), 'height', max(q[1] for q in road))


main(sys.argv[1])
