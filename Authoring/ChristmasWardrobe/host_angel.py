"""The angel, sculpted (host_sculpt.py) against the approved drawing.

python host_angel.py rig.json scratch out-dir tex-dir [draft]
"""
import json, sys
from pathlib import Path
import numpy as np
from math import pi, tau, sin, cos, sqrt, radians
import host_sculpt as h
from host_sculpt import Part, Card, Sheet, Mesh, lin, mix, noise, blur, smooth, bez, spline, unit, bevel, nd

WING, FLOAT, CLOTH, HAIR = 10, 12, 30, 31
IVORY, SHADE, DEEP = lin('#fbf0de'), lin('#a8979b'), lin('#5f4d53')
GOLD, GOLDLIT, GOLDDARK = lin('#e0a030'), lin('#ffd977'), lin('#7a4512')
WARM = lin('#ffb03a')


# ==== feathers: four pictures
def feather_card(name, H, W, seed, point=1., splits=3, down=.0):
    c = Card(name, H, W)
    y, x = np.meshgrid((np.arange(H) + .5) / H, ((np.arange(W) + .5) / W) * 2 - 1, indexing='ij')
    u = 1 - y                                     # the picture's top is the tip
    r = np.random.default_rng(seed)
    # Its outline: narrow foot, broad past the middle, a point that leans a little.
    full = .30 + .66 * smooth(0, .34, u)
    tip = np.clip((1 - u) / (.40 * point + .06), 0, 1)
    wide = full * tip ** (.62 if point > .7 else .5)
    lean = .10 * u ** 2.2 * (1 if seed % 2 else -1) * point
    q = (x - lean) / np.maximum(wide, 1e-3)
    a = np.abs(q)
    side = np.sign(q)
    # Barbs run out and up from the rib; now and then they part.
    run = u * H / 7.5 - a * wide * W / 7.5 * .80
    wob = noise((H, W), (H / 14, W / 2), 3, seed) * 2.2
    barb = np.abs(((run + wob) % 1) * 2 - 1)
    lock = noise((H, W), (H / 22, W * 2), 2, seed + 5)
    hole = a < 1
    gap = np.zeros((H, W))
    for i in range(splits):
        s, at = (1 if r.random() < .5 else -1), .22 + .62 * r.random()
        deep = .35 + .35 * r.random()
        line = u - (at + a * wide * .055 * W / H * 9)
        cut = (side == s) * smooth(1 - deep, 1, a) * (.0045 + .010 * smooth(1 - deep, 1.05, a))
        hole &= ~(np.abs(line) < cut)
        gap = np.maximum(gap, (side == s) * smooth(1 - deep - .15, 1, a) * np.exp(-(line / .018) ** 2))
    c.hole = hole.astype(float)
    # Height: the vane arches from the rib to its edge, the rib is a cord that thins out.
    ribw = (.115 - .085 * u) * (.7 if down else 1)
    rib = np.sqrt(np.clip(1 - ((x - lean) / ribw) ** 2, 0, 1)) * ribw * W * .42 * smooth(1.0, .88, u)
    arch = np.cos(np.clip(a, 0, 1) * pi * .5) ** .8 * W * .16
    c.height = arch + rib + (barb - .5) * .30 + (lock - .5) * .7 - gap * 2.2 - smooth(.90, 1, a) * 2.
    # Paint: ivory where the light lies, mauve towards foot and edges, a clean light line beside the rib.
    n = noise((H, W), (H / 7, W / 1.5), 3, seed + 9)
    t = np.clip(.18 + .62 * smooth(.75, .05, u) + .34 * smooth(.45, 1, a) * (1 - .4 * u) + .45 * (n - .5) + .07 * (.5 - barb) + .50 * gap, 0, 1)
    col = mix(IVORY, SHADE, t)
    col = mix(col, DEEP, .55 * smooth(.30, 0, u) ** 1.5 + .22 * gap)
    col = mix(col, lin('#fff8ee'), np.clip(.75 * smooth(.14, .02, np.abs(np.abs(x - lean) - ribw * 1.5)) * smooth(.05, .3, u) * smooth(1, .8, u), 0, 1))
    col = mix(col, lin('#fff6ea'), .55 * smooth(.86, .99, a) * smooth(.2, .7, u))
    col = mix(col, lin('#a58d83'), .5 * (rib > .5) * smooth(.8, .0, u))
    col = mix(col, DEEP, .50 * np.exp(-((a - .86) / .055) ** 2) * smooth(.1, .4, u))
    col = mix(col, lin('#fffaf0'), .70 * smooth(.92, .985, a))
    c.albedo = col
    c.rough = np.clip(.62 - .14 * (barb - .5) + .1 * gap, .3, 1)
    c.give = np.clip(.45 + .45 * smooth(.2, .9, u) - .3 * (rib > .5), 0, 1)
    c.ao = np.clip(1 - .55 * smooth(.32, 0, u) - .28 * gap - .03 * (1 - barb), .2, 1)
    # Light that comes through from between the feathers: gold, strongest before the tip, white-hot at the very rib.
    g = smooth(.20, .54, u) * smooth(1.0, .74, u) * (.86 + .14 * barb) * (.80 + .4 * (n - .5)) * (1 - .35 * smooth(.5, 1, a))
    hot = np.clip(g * (1.05 - .55 * a), 0, 1)
    c.glow = np.clip(mix(lin('#ffa614') * .85, lin('#ffe98e'), hot ** 1.6) * (g ** 1.25)[..., None], 0, 1)
    return c


# ==== the wing. All of it on the right side, mirrored for the left; x is stretched as the rig is taller than the drawing.
KX = 1.30
at = lambda *P: [np.array((x * KX, y)) for x, y in P]
BONE = spline(at((.085, 1.150), (.165, 1.235), (.275, 1.330), (.345, 1.500), (.410, 1.600), (.480, 1.560), (.530, 1.450)), 121)
S = (.085 * KX, 1.150, -.330)                     # shoulder blade; Wings.cginc has the same three
E = (.285 * KX, 1.345, -.400)                     # elbow
W = (.425 * KX, 1.595, -.440)                     # wrist


def lies(x, y):
    """How far behind the middle the wing's sheet runs."""
    u = np.clip((x / KX - .085) / .55, 0, 1.4)
    return -.330 - .125 * np.sin(np.minimum(u, 1) * pi * .60) + .13 * np.maximum(0, u - .62) ** 1.4 - .05 * np.clip(1.2 - y, 0, 1) * u


def joints(root):
    """How much of elbow (0..1) and wrist (1..2) a root takes: how far out along the bone it is."""
    i = np.linalg.norm(BONE - np.asarray(root)[None], axis=1).argmin() / 120
    e, w = np.linalg.norm(BONE - np.array(E[:2]), axis=1).argmin() / 120, np.linalg.norm(BONE - np.array(W[:2]), axis=1).argmin() / 120
    return float(smooth(e - .16, e + .18, i) + smooth(w - .14, w + .16, i))


def place(m, card, side_, root, tip, width, z, own, heat, shade, face, far, bend=.0, roll=0., twist=0., ao0=.55):
    """One feather from root to tip (x, y), z before or behind the sheet."""
    n, k = (4, 3) if far else ((9, 5) if card.h > 500 else (6, 3))
    if n == 6:
        k = 5
    root, tip = np.asarray(root, float), np.asarray(tip, float)
    d = tip - root
    long = np.linalg.norm(d)
    d = d / long
    s = np.array((-d[1], d[0]))                   # across it; outward for one that hangs
    if s[0] < 0:
        s = -s
    P, uv, w = [], [], []
    for i in range(n):
        u = i / (n - 1)
        c = root + d * long * u + s * bend * long * (u * u - u) * -1
        for j in range(k):
            v = 2 * j / (k - 1) - 1
            q = c + s * v * width
            arch = .22 * width * (1 - v * v) * (1 - .4 * u)
            P.append((q[0], q[1], lies(c[0], c[1]) + z * (1 - .25 * u) + face * (arch + roll * v * width) - .055 * long * u * u * twist))
            uv.append((v, u))
            w.append(u)
    P, uv = np.array(P), np.array(uv)
    G = P.reshape(n, k, 3)
    N = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0)))
    if (N[..., 2] * face).mean() < 0:
        N = -N
    T = unit(np.gradient(G, axis=1))
    i = np.arange(n * k).reshape(n, k)
    a, b, c, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    tri = np.concatenate((np.stack((a, b, c), 1), np.stack((a, c, e), 1)))
    N, T = N.reshape(-1, 3).copy(), T.reshape(-1, 3).copy()
    mir = np.array((side_, 1, 1))
    P, N, T = P * mir, N * mir, T * mir
    # The picture's u runs with v; its handedness follows from the three.
    up = np.gradient(G, axis=0).reshape(-1, 3) * mir
    sign = np.sign((np.cross(N, T) * up).sum(-1).mean())
    Mesh.wind(P, N, tri)
    y, x = card.at
    U = np.column_stack(((x + 1 + (uv[:, 0] * .5 + .5) * (card.w - 2)) / m.side, 1 - (y + 1 + (1 - uv[:, 1]) * (card.h - 2)) / m.side))
    col = np.column_stack((np.full(len(P), shade * .502), np.full(len(P), heat), np.full(len(P), 1 / 255), ao0 + (1 - ao0) * smooth(0, .75, uv[:, 1])))
    outer = joints(root)
    m.add('Body Top', 2 if far else 0, False, P, N, T, sign, U, tri, col, WING, (side_ * root[0], root[1], lies(*root)), (side_ * d[0], d[1], 0), w, own, outer)


def rows(roots, tips, count):
    """Roots and tips between the drawn ones, evenly."""
    t = np.linspace(0, 1, count)
    k = np.linspace(0, 1, len(roots))
    f = lambda A: spline_at(np.array(at(*A)), k, t)
    return f(roots), f(tips)


def spline_at(P, k, t):
    from scipy.interpolate import PchipInterpolator
    return PchipInterpolator(k, P)(t)


def wings(m, cards, far):
    r = np.random.default_rng(3)
    long_, mid, small, down = cards
    cut = (lambda n: max(4, int(round(n * .55)))) if far else (lambda n: n)
    broad = 1.5 if far else 1.
    for sd in (-1, 1):
        # Seen from the drawing: outermost first. The long ones, all one deep layer.
        R, T = rows([(.500, 1.530), (.490, 1.560), (.470, 1.560), (.445, 1.500), (.400, 1.420), (.340, 1.360), (.270, 1.290), (.190, 1.230)],
                    [(.745, 1.130), (.800, .860), (.785, .570), (.690, .290), (.585, .400), (.460, .570), (.320, .700), (.170, .790)], cut(11))
        n = len(R)
        for i in range(n):
            q = i / (n - 1)
            j = r.normal(0, 1, 4)
            tip = T[i] + (.008 * j[0], .020 * j[1])
            long = np.linalg.norm(tip - R[i])
            place(m, long_[i % 2], sd, R[i], tip, (.066 + .024 * long) * broad, .004 * (i % 2) - .004, 1 - q, .10 + .75 * float(smooth(.25, .95, q)) * (.55 + .30 * abs(j[2])), 1 - .07 * abs(j[3]), -1, far, .10 * (1 - q), .25, 1., .40)
        for face in (-1, 1):
            # Those between: their points stand in the light.
            R, T = rows([(.505, 1.545), (.470, 1.590), (.410, 1.560), (.340, 1.450), (.265, 1.330), (.170, 1.240)],
                        [(.690, 1.230), (.715, 1.010), (.610, .800), (.445, .800), (.295, .870), (.130, .930)], cut(9))
            n = len(R)
            for i in range(n):
                q = i / (n - 1)
                j = r.normal(0, 1, 4)
                tip = T[i] + (.008 * j[0], .022 * j[1])
                heat = (.10 + .90 * float(smooth(.12, .85, q))) * (.62 + .38 * sin(i * 2.4 + face))
                place(m, mid[i % 2], sd, R[i], tip,   .086 * broad, face * (.016 + .003 * (i % 2)), (1 - q) * .86, heat, .97 - .06 * abs(j[3]), face, far, .10 * (1 - q), .25, .7, .42)
            R, T = rows([(.515, 1.510), (.480, 1.585), (.415, 1.600), (.345, 1.510), (.270, 1.340), (.160, 1.235)],
                        [(.635, 1.320), (.625, 1.150), (.470, 1.030), (.355, 1.040), (.240, 1.030), (.115, 1.020)], cut(10))
            n = len(R)
            for i in range(n):
                q = i / (n - 1)
                j = r.normal(0, 1, 4)
                place(m, small[i % 2], sd, R[i], T[i] + (.006 * j[0], .014 * j[1]), .069 * broad, face * (.030 + .003 * (i % 2)), (1 - q) * .72, (.05 + .70 * float(smooth(.35, 1, q))) * (.45 + .35 * abs(j[2])), 1.02 - .05 * abs(j[3]), face, far, .06, .25, .4, .46)
            # Short ones lie like tiles over the bone.
            for row, (count, reach, wd, off) in enumerate(((11, .150, .052, .040), (12, .092, .043, .047))):
                if far and row:
                    continue
                n = cut(count)
                for i in range(n):
                    q = i / (n - 1)
                    k = int(112 * (1 - q)) + 5
                    root = BONE[k] + (0, .006 + .012 * row)
                    t = unit(BONE[min(k + 3, 120)] - BONE[max(k - 3, 0)])
                    way = unit(np.array((t[1], -t[0])) * .80 + np.array((.34 - .5 * (q > .5), -.75)))
                    j = r.normal(0, 1, 3)
                    place(m, down[i % 2], sd, root, root + way * reach * (1 + .10 * j[0]), wd * broad, face * off, (1 - q) * .5, .03, 1.05 - .04 * abs(j[1]), face, far, 0, .2, .3, .55)
        # The arm under them: a soft roll of down that closes the upper edge.
        k = np.arange(0, 121, 12 if far else 5)
        seg = 5 if far else 9
        P, N, uv, ex = [], [], [], []
        card = down[0]
        for a_, i in enumerate(k):
            t = unit(BONE[min(i + 2, 120)] - BONE[max(i - 2, 0)])
            o = np.array((-t[1], t[0]))
            rad = .040 * (1 - .45 * i / 120)
            for j in range(seg):
                g = tau * j / (seg - 1)
                P.append((*(BONE[i] + o * rad * cos(g)), lies(*BONE[i]) + rad * 1.05 * sin(g)))
                N.append((*(o * cos(g)), sin(g)))
                uv.append((.30 + .4 * j / (seg - 1), .38 + .10 * (a_ % 2)))
                ex.append(joints(BONE[i]))
        P, N = np.array(P), np.array(N)
        mir = np.array((sd, 1, 1))
        i = np.arange(len(P)).reshape(len(k), seg)
        a, b, c, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
        tri = np.concatenate((np.stack((a, b, c), 1), np.stack((a, c, e), 1)))
        P, N = P * mir, N * mir
        Mesh.wind(P, N, tri)
        uv = np.array(uv)
        y, x = card.at
        U = np.column_stack(((x + uv[:, 0] * card.w) / m.side, 1 - (y + (1 - uv[:, 1]) * card.h) / m.side))
        T = unit(np.cross(N, (0, .3, 1)))
        m.add('Body Top', 2 if far else 0, False, P, N, T, 1, U, tri, (.52, .02, 1 / 255, .92), WING, (sd * W[0], W[1], W[2]), (0, 1, 0), 0., 0., ex)


def feathers():
    L = [feather_card(f'long{i}', 1000, 138, 21 + i, 1.15, 5) for i in (0, 1)]
    M = [feather_card(f'mid{i}', 560, 138, 31 + i, 1.0, 3) for i in (0, 1)]
    K = [feather_card(f'small{i}', 360, 120, 41 + i, .9, 2) for i in (0, 1)]
    D = [feather_card(f'down{i}', 190, 120, 51 + i, .62, 1, 1) for i in (0, 1)]
    return L, M, K, D


PARTS, LOOSE = [], []                                        # filled by host_angel_*.py's makers


def build(rig, scratch, out, tex, draft=False, side=2048):
    cards = feathers()
    parts = [q for make in PARTS for q in make(rig, scratch)]
    more = [(make(), put) for make, put in LOOSE]
    items = [c for k in cards for c in k] + [c for k, _ in more for c in k] + parts
    print('atlas used', h.pack(items, side), 'of', side)
    if parts:
        h.bake(parts, scratch, rig)
        for q in parts:                           # what the light does not reach is darker in the paint too, and warmer
            q.albedo = q.albedo * mix(np.array((.50, .36, .27)), np.ones(3), smooth(.05, .80, q.shaded))
    h.atlas(items, side, tex, 'suit1')
    m = Mesh(rig, side)
    for q in parts:
        m.part(q, items)
    for far in (False, True):
        wings(m, cards, far)
        for k, put in more:
            put(m, k, far)
    from host_angel_cloth import CHAINS
    m.words = dict(chains=CHAINS)
    m.write(Path(out) / 'suit1.bin')


if __name__ == '__main__':
    import host_angel as me                         # one module, whoever imports it
    import host_angel_cloth, host_angel_gold
    rig, scratch, out, tex = sys.argv[1:5]
    Path(tex).mkdir(parents=True, exist_ok=True)
    me.build(json.loads(Path(rig).read_text()), scratch, out, tex, 'draft' in sys.argv)
