"""What he holds: carved like himself, painted out of his small paint, each on a joint of its own (unseen while its joint is folded away).
Every thing lies at its joint as it lies in a paw: its grip at the joint, its long way along -y (forward) unless said otherwise."""
import numpy as np
from parts import unit


def turned(rows, n, box, flat=1.):
    """A turned piece: rows of (y, radius), about the y axis; flat < 1 presses it."""
    p, uv, f = [], [], []
    for i, (y, r) in enumerate(rows):
        for j in range(n): a = 2 * np.pi * j / n; p.append((np.cos(a) * r, y, np.sin(a) * r * flat)); uv.append((box[0] + box[2] * (.5 + .46 * np.cos(a)), box[1] + box[3] * (.04 + .92 * i / (len(rows) - 1))))
    for i in range(len(rows) - 1):
        for j in range(n): a, b = i * n + j, i * n + (j + 1) % n; f += [(a, b, b + n), (a, b + n, a + n)]
    return np.array(p, float), np.array(uv, float), np.array(f)


def shaped(p, uv, f):
    a, b, c = p[f[:, 0]], p[f[:, 1]], p[f[:, 2]]; f = f if (a * np.cross(b - a, c - a)).sum() > 0 else f[:, ::-1]
    g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); mid = p[f].mean(1)
    n = np.zeros_like(p); [np.add.at(n, f[:, k], g) for k in range(3)]; return p, unit(n), uv, f


WOOD, STEEL, CHEESE, BLACK = (.133, .760, .11, .108), (.76, .76, .1, .1), (.010, .885, .105, .105), (.54, .80, .12, .12)


def spoon():
    """A wooden spoon as long as his arm; the bowl hollow on its upper side."""
    p, uv, f = turned([(.062, .001), (.060, .0052), (.040, .0046), (-.040, .0042), (-.085, .0046), (-.095, .0095), (-.108, .0165), (-.124, .0190), (-.139, .0150), (-.148, .0060), (-.150, .0005)], 12, WOOD, .62)
    q = np.hypot(p[:, 0], (p[:, 1] + .122) * .8); p[:, 2] -= .0085 * np.clip(1 - q / .015, 0, 1) * (p[:, 2] > 0) * (p[:, 1] < -.095); return shaped(p, uv, f)


def cheese():
    """A wedge with its holes, bitten once."""
    a, h, r = np.radians(46), .017, .058; P, UV, F = [], [], []
    def sheet(o, u, v, m, n):
        b = len(P)
        for i in range(m + 1):
            for j in range(n + 1): P.append(o + u * i / m + v * j / n); UV.append((CHEESE[0] + CHEESE[2] * i / m, CHEESE[1] + CHEESE[3] * j / n))
        for i in range(m):
            for j in range(n): k = b + i * (n + 1) + j; F.extend([(k, k + n + 1, k + n + 2), (k, k + n + 2, k + 1)])
    tip = np.array((0, .030, 0)); L, R = np.array((np.sin(a / 2), -np.cos(a / 2), 0)) * r, np.array((-np.sin(a / 2), -np.cos(a / 2), 0)) * r; up = np.array((0, 0, h))
    for s in (1, -1):
        b = len(P)
        for i in range(9):
            for j in range(9): w = L * (1 - j / 8) + R * j / 8; P.append(tip + w * i / 8 + up * s); UV.append((CHEESE[0] + CHEESE[2] * i / 8, CHEESE[1] + CHEESE[3] * j / 8))
        for i in range(8):
            for j in range(8): k = b + i * 9 + j; t = [(k, k + 9, k + 10), (k, k + 10, k + 1)]; F.extend(t if s < 0 else [x[::-1] for x in t])
    sheet(tip - up, L, up * 2, 10, 5); sheet(tip - up + R, -R, up * 2, 10, 5); sheet(tip - up + L, R - L, up * 2, 10, 5); p, uv, f = np.array(P), np.array(UV), np.array(F)
    n0 = shaped(p, uv, f)[1]; rnd = np.random.default_rng(4)
    for c, s in ((tip + (L * .62 + R * .12) + up, .011), (tip + (L * .25 + R * .55) + up, .009), (tip + L * .55, .010), (tip + R * .60 + up * .3, .011), (tip + (L + R) * .5, .0125), (tip + L * .92 + up * .4, .008), (tip + (R * .35 + L * .2) - up, .010)): d = np.linalg.norm(p - c, axis=1); p -= n0 * (.55 * np.sqrt(np.maximum(0, s * s - d * d)))[:, None]
    d = np.linalg.norm(p - (tip + (0, .004, 0)), axis=1); p[:, 1] -= np.where(d < .017, .017 - d, 0) * .9; return shaped(p, uv, f)


def mug():
    p, uv, f = turned([(0, .0005), (0, .0190), (.004, .0215), (.050, .0220), (.0535, .0235), (.0535, .0195), (.008, .0185), (.006, .0005)], 16, STEEL); p = p[:, [0, 2, 1]]; f = f[:, ::-1]; q, v, g = [], [], []
    for i in range(13):
        a = np.pi * i / 12
        for j in range(6): b = 2 * np.pi * j / 6; r = .0135 + .0030 * np.cos(b); q.append((.021 + np.sin(a) * r, .0030 * np.sin(b), .027 + np.cos(a) * r)); v.append((STEEL[0] + STEEL[2] * j / 6, STEEL[1] + STEEL[3] * i / 12))
    for i in range(12):
        for j in range(6): a, b = i * 6 + j, i * 6 + (j + 1) % 6; g += [(a, b, b + 6), (a, b + 6, a + 6)]
    p, uv, f = np.r_[p, q], np.r_[uv, v], np.r_[f, np.array(g) + len(p)]; p[:, 2] -= .027; p[:, 0] += .0; return shaped(p, uv, f)


def coal():
    p, uv, f = turned([(.012, .0005), (.011, .0052), (0, .0060), (-.012, .0052), (-.018, .0028), (-.0195, .0004)], 7, BLACK); p[:, 0] *= 1 + .12 * np.sin(p[:, 1] * 400); return shaped(p, uv, f)


THINGS = dict(spoon=spoon, cheese=cheese, mug=mug, coal=coal)
