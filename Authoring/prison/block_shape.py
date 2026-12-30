"""The shape of the block for two and of the seam round it, plain Python (no Blender), used by duo.py: python3 Authoring/prison/block_shape.py proves
that the five pieces are the block. Metres about the block's pivot: x right along the wall, y up, z into it.
The stone is convex: a crooked outline cut by a few tilted planes, the big facets of its face. Its front is therefore a formula, front(x, y).
The pieces are the parts nearer to one seed than to the others; two neighbours share one and the same broken face, point for point."""
import math, random
OUT = [(-.440, -.520), (.130, -.572), (.540, -.330), (.455, .250), (.170, .572), (-.390, .455), (-.545, -.060)]       # the outline, against the clock as one looks at it; no two sides alike
FRONT, BACK = -.100, .400
# the face: (degrees the facet looks to, where it begins from the middle, how steep); the first is the big calm one, a little askew
PLANES = [(-.100 + .004, .020, -.016)] + [(-.100 - s * r, s * math.cos(math.radians(a)), s * math.sin(math.radians(a))) for a, r, s in ((176, .16, .235), (103, .27, .330), (37, .23, .290), (-20, .30, .360), (-74, .20, .215), (-131, .34, .400))]
def front(x, y): return max(a + b * x + c * y for a, b, c in PLANES)
SEEDS = [(-.30, .27, .13), (.26, .31, .17), (.02, -.05, .12), (-.31, -.33, .16), (.33, -.27, .14)]
STEP = .105                                                                              # every edge gets points this close, by a rule both neighbours share


sub = lambda a, b: (a[0] - b[0], a[1] - b[1], a[2] - b[2]); add = lambda a, b: (a[0] + b[0], a[1] + b[1], a[2] + b[2]); mul = lambda a, k: (a[0] * k, a[1] * k, a[2] * k); dot = lambda a, b: sum(p * q for p, q in zip(a, b))
cross = lambda a, b: (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]); norm = lambda a: math.sqrt(dot(a, a)); unit = lambda a: mul(a, 1 / (norm(a) or 1)); lerp = lambda a, b, t: tuple(p + (q - p) * t for p, q in zip(a, b)); key = lambda p: tuple(round(c, 5) for c in p)
def halfspaces():
    """(normal, offset): inside is dot(normal, p) <= offset."""
    out = [((0, 0, 1.), BACK)]
    for a, b, c in PLANES: n = (b, c, -1.); l = norm(n); out.append((mul(n, 1 / l), -a / l))
    for (x0, y0), (x1, y1) in zip(OUT, OUT[1:] + OUT[:1]): n = unit((y1 - y0, x0 - x1, 0)); out.append((n, dot(n, (x0, y0, 0))))
    return out
def clip(poly, n, d):
    out = []
    for a, b in zip(poly, poly[1:] + poly[:1]):
        u, v = dot(n, a) - d, dot(n, b) - d
        if u <= 1e-9: out.append(a)
        if (u < -1e-9 and v > 1e-9) or (u > 1e-9 and v < -1e-9): out.append(lerp(a, b, u / (u - v)))
    slim = [p for p, q in zip(out, out[1:] + out[:1]) if norm(sub(p, q)) > 1e-7]; return slim if len(slim) > 2 else []
def face_of(n, d, others):
    """The polygon that the plane shares with the body cut by all the others."""
    u = unit(cross(n, (0, 0, 1.) if abs(n[2]) < .9 else (1., 0, 0))); v = cross(n, u); c = mul(n, d); poly = [add(c, add(mul(u, a), mul(v, b))) for a, b in ((-3, -3), (3, -3), (3, 3), (-3, 3))]
    for m, e in others:
        poly = clip(poly, m, e)
        if not poly: return []
    return poly
def between(k, j): a, b = SEEDS[k], SEEDS[j]; n = unit(sub(b, a)); return n, dot(n, mul(add(a, b), .5))


def split(poly):
    """Points along each edge, the same whichever way round it is walked."""
    out = []
    for a, b in zip(poly, poly[1:] + poly[:1]):
        n = max(1, math.ceil(norm(sub(a, b)) / STEP - 1e-6)); lo, hi = (a, b) if key(a) < key(b) else (b, a); pts = [key(lerp(lo, hi, i / n)) for i in range(n + 1)]; pts = pts if (a, b) == (lo, hi) else pts[::-1]; out += pts[:-1]
    return out
def flat(poly):
    """An outer face: a fan round its middle."""
    ring = split(poly); c = key(tuple(sum(p[i] for p in poly) / len(poly) for i in range(3))); return [(ring[i], ring[(i + 1) % len(ring)], c) for i in range(len(ring))]
def rough(p, seed):
    """A soft uneven height, -1..1, from a few waves of no common measure."""
    q = random.Random(seed); return sum(a * math.sin(f * (p[0] * math.cos(t) + p[1] * math.sin(t) + p[2] * math.cos(t * 1.7)) + h) for a, f, t, h in [(.42, q.uniform(9, 14), q.uniform(0, 6.3), q.uniform(0, 6.3)), (.30, q.uniform(17, 25), q.uniform(0, 6.3), q.uniform(0, 6.3)), (.20, q.uniform(34, 48), q.uniform(0, 6.3), q.uniform(0, 6.3)), (.12, q.uniform(60, 80), q.uniform(0, 6.3), q.uniform(0, 6.3))])
def broken(k, j, hs):
    """The face where k and j part, k < j, looking from k to j: rings from its rim inwards, thrown up and down; the rim lies still."""
    n, d = between(k, j); poly = face_of(n, d, hs + [between(k, m) for m in range(5) if m not in (k, j)])
    if not poly: return []
    ring = split(poly); c = tuple(sum(p[i] for p in poly) / len(poly) for i in range(3)); m = len(ring); rows = []
    for t, h in ((1., 0.), (.72, .030), (.42, .036)): rows.append([key(add(lerp(c, p, t), mul(n, h * rough(p if t == 1 else lerp(c, p, t), 7 * k + j)))) for p in ring])
    mid = key(add(c, mul(n, .034 * rough(c, 7 * k + j)))); tris = [(rows[-1][i], rows[-1][(i + 1) % m], mid) for i in range(m)]
    for a, b in zip(rows, rows[1:]):
        for i in range(m): p, q, r, s = a[i], a[(i + 1) % m], b[(i + 1) % m], b[i]; tris += [(p, q, r), (p, r, s)] if i % 2 else [(p, q, s), (q, r, s)]
    return tris
def facing(tris, n): return [t if dot(cross(sub(t[1], t[0]), sub(t[2], t[0])), n) >= 0 else (t[1], t[0], t[2]) for t in tris]            # the middle of a fan stays the last point
def whole():
    """[(triangle, 0 outside | 1 broken)]"""
    hs = halfspaces(); out = []
    for i, (n, d) in enumerate(hs): p = face_of(n, d, hs[:i] + hs[i + 1:]); out += [(t, 0) for t in facing(flat(p), n)] if p else []
    return out
def piece(k):
    hs = halfspaces(); mine = [between(k, j) for j in range(5) if j != k]; out = []
    for i, (n, d) in enumerate(hs): p = face_of(n, d, hs[:i] + hs[i + 1:] + mine); out += [(t, 0) for t in facing(flat(p), n)] if p else []
    for j in range(5):
        if j == k: continue
        n, _ = between(min(k, j), max(k, j)); tris = facing(broken(min(k, j), max(k, j), hs), n); out += [(t if k < j else (t[1], t[0], t[2]), 1) for t in tris]
    return out
def middle(tris): return tuple((min(p[i] for t, _ in tris for p in t) + max(p[i] for t, _ in tris for p in t)) / 2 for i in range(3))
def volume(tris): return sum(dot(a, cross(b, c)) for (a, b, c), _ in tris) / 6
def open_edges(tris):
    seen = {}
    for (a, b, c), _ in tris:
        for e in ((a, b), (b, c), (c, a)): seen[e] = seen.get(e, 0) + 1
    return sum(1 for (a, b), n in seen.items() if seen.get((b, a), 0) != n)


# ---- the seam: broken stones round the block, the gold lies deep between them and it
WIDE = .030                                                                              # what the seam measured all round before
DEEP, LIP = -.116, -.150                                                                 # the gold's floor, the stones' edge at the wall's front
# along the outline: (side, from, to, width of the seam at its beginning and end); a negative width: the stone leans on the block, the vein stops there
STONES = [(0, .00, .62, .016, .036), (0, .62, 1.0, .040, -.012), (1, .00, .46, -.014, .020), (1, .46, 1.0, .026, .012), (2, .00, .78, .030, .045), (2, .78, 1.0, .040, .022), (3, .00, .55, .018, -.012), (3, .55, 1.0, -.014, .012),
          (4, .00, .34, .022, .034), (4, .34, 1.0, .042, .016), (5, .00, .58, .010, .026), (5, .58, 1.0, .034, .045), (6, .00, .40, .043, .030), (6, .40, 1.0, .026, .012)]
SIDE = {2: (.017, .165), 9: (.021, .200)}                                                # after this stone a crack runs outwards: its width, how far
SIZE = (.21, .10, .17, .24, .12, .19, .09, .22, .15, .25, .20, .11, .18, .23)               # how far each stone reaches into the wall
def along(side, t, off):
    """A point beside the outline; near a corner the way out turns gradually, so that neighbours meet."""
    n_ = len(OUT); nrm = lambda i: unit((OUT[(i + 1) % n_][1] - OUT[i % n_][1], OUT[i % n_][0] - OUT[(i + 1) % n_][0], 0)); a, b = OUT[side], OUT[(side + 1) % n_]; me = nrm(side); before, after = nrm(side - 1), nrm(side + 1); c0, c1 = unit(add(me, before)), unit(add(me, after))
    w0, w1 = max(0, 1 - t / .30), max(0, 1 - (1 - t) / .30); dirn = unit(add(me, add(mul(sub(c0, me), w0), mul(sub(c1, me), w1)))); k = off / max(.6, dot(dirn, me)); return a[0] + (b[0] - a[0]) * t + dirn[0] * k, a[1] + (b[1] - a[1]) * t + dirn[1] * k
def shards():
    """[(triangle, 0)] of the stones: broken blocks of very different size. Only the lip at the seam stands at the wall's front; outwards they sink under the wall's own stones."""
    q = random.Random(23); out = []
    for i, (side, t0, t1, g0, g1) in enumerate(STONES):
        gap = SIDE.get(i, (.004, 0))[0] / 2; before = SIDE.get((i - 1) % len(STONES), (.004, 0))[0] / 2; l = math.dist(OUT[side], OUT[(side + 1) % len(OUT)]); a, b = t0 + before / l, t1 - gap / l; far = SIZE[i]; h0, h1 = far * q.uniform(.75, 1.05), far * q.uniform(.75, 1.05); peak = q.uniform(.3, .7)
        rim = [along(side, a, g0), along(side, a * .6 + b * .4, g0 * .6 + g1 * .4 + q.uniform(-.007, .007)), along(side, b, g1), along(side, b, g1 + h1 * .55), along(side, a + (b - a) * peak, max(g0, g1) + far * 1.05), along(side, a, g0 + h0 * .60)]; m = len(rim)
        level = [LIP + q.uniform(-.012, .008) for _ in range(3)] + [LIP + .045, LIP + .085, LIP + .045]; low = [(x, y, -.030) for x, y in rim]; mid = [(x, y, z) for (x, y), z in zip(rim, level)]
        cx, cy = [sum(p[k] for p in rim[:3]) / 3 * .55 + sum(p[k] for p in rim[3:]) / 3 * .45 for k in (0, 1)]; crest = (cx, cy, LIP - q.uniform(.014, .034)); k_ = [q.uniform(.50, .62), q.uniform(.45, .60), q.uniform(.50, .62), .45, .40, .45]; top = [(cx + (p[0] - cx) * k, cy + (p[1] - cy) * k, crest[2] + (p[2] - crest[2]) * k * .30) for p, k in zip(mid, k_)]; tris = []
        for r0, r1 in ((low, mid), (mid, top)):
            for j in range(m): p, p2, s, s2 = r0[j], r0[(j + 1) % m], r1[j], r1[(j + 1) % m]; tris += [(p, p2, s2), (p, s2, s)]
        tris += [(top[j], top[(j + 1) % m], crest) for j in range(m)]
        out += [(t if dot(cross(sub(t[1], t[0]), sub(t[2], t[0])), sub(mul(add(add(t[0], t[1]), t[2]), 1 / 3), (cx, cy, -.06))) >= 0 else (t[0], t[2], t[1]), 0) for t in tris]
    return out
def vein():
    """[(triangle, 1)]: the gold's floor under the seam, a little uneven, and under the side cracks."""
    pts_in, pts_out = [], []
    for side in range(len(OUT)):
        for i in range(6): t = i / 6; pts_in.append((*along(side, t, -.030), DEEP + .004 * math.sin(side * 5 + i * 2.1))); pts_out.append((*along(side, t, .056), DEEP + .006 * math.sin(side * 3 + i * 1.7)))
    m = len(pts_in); out = []
    for i in range(m): a, b, c, d = pts_in[i], pts_in[(i + 1) % m], pts_out[(i + 1) % m], pts_out[i]; out += [(a, b, c), (a, c, d)]
    for i, (w, far) in SIDE.items(): side, _, t, _, _ = STONES[i]; e = .020; l = math.dist(OUT[side], OUT[(side + 1) % len(OUT)]); a, b, c, d = [(*along(side, min(1, t + s * e / l), o), DEEP - .006) for s, o in ((-1, .02), (1, .02), (.4, far), (-.4, far))]; out += [(a, b, c), (a, c, d)]
    return [(t, 1) for t in facing([t for t in out], (0, 0, -1.))]


if __name__ == '__main__':
    w = whole(); ps = [piece(k) for k in range(5)]; v = volume(w); parts = [volume(p) for p in ps]; xs = [p for t, _ in w for p in t]
    print('block', len(w), 'triangles', round(v, 5), 'm3, x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f' % tuple(f(p[i] for p in xs) for i in range(3) for f in (min, max)), 'open edges', open_edges(w))
    print('pieces', [len(p) for p in ps], 'triangles, volumes', [round(p, 4) for p in parts], 'sum - block', '%.2e' % (sum(parts) - v), 'open edges', [open_edges(p) for p in ps])
    faces = {}
    for k, p in enumerate(ps):
        for t, m in p:
            if m: faces.setdefault(frozenset(t), []).append(k)
    print('broken triangles shared by exactly two pieces:', sum(len(set(v)) == 2 for v in faces.values()), 'of', len(faces)); deep = [front(x, y) - FRONT for x, y in OUT]; print('how far the face lies back at the outline, cm:', [round(d * 100, 1) for d in deep]); big = [face_of(n, d, [h for h in halfspaces() if h != (n, d)]) for n, d in halfspaces()[1:1 + len(PLANES)]]
    area = lambda p: norm(tuple(sum(cross(sub(a, p[0]), sub(b, p[0]))[i] for a, b in zip(p[1:], p[2:])) for i in range(3))) / 2 if p else 0; print('facets of the face, dm2:', [round(area(p) * 100, 1) for p in big]); r = shards(); print('seam:', len(r), 'triangles of stone,', len(vein()), 'of gold; width, times the old one:', sorted({round(max(0, g) / WIDE, 2) for s in STONES for g in s[3:]}), 'x %.2f..%.2f y %.2f..%.2f' % tuple(f(p[i] for t, _ in r for p in t) for i in range(2) for f in (min, max)))
