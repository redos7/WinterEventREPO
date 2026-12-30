"""Eyes that turn, a mouth that opens, a crown that comes off: built into today's skin (surgery.py). His own paint stays as it is;
what is new has a small paint of its own (512), every colour of it copied from his."""
import subprocess
import numpy as np
from surgery import Skin, Creases

EYE = dict(R=[(-.0684, .5007), (-.047, .5035), (-.0241, .503), (-.034, .488), (-.0497, .4801), (-.064, .489)], L=[(.0193, .5013), (.041, .507), (.0609, .5095), (.059, .4958), (.041, .4839), (.027, .489)])
LID = dict(R=[(-.0684, .5007), (-.0625, .527), (-.047, .5385), (-.031, .533), (-.0241, .503)], L=[(.0193, .5013), (.022, .527), (.036, .5395), (.052, .533), (.0609, .5095)])
CROWN = [(0, -.048, .549), (.043, -.007, .553), (.026, .028, .541), (-.019, .041, .534), (-.055, -.001, .551), (-.046, -.035, .548)]
both = lambda q: q + [(-x, y, z) for x, y, z in q[::-1] if abs(x) > 1e-6]
NECK = both([(0, -.07, .367), (.030, -.065, .383), (.065, -.045, .40), (.072, .01, .402), (.05, .06, .405), (0, .072, .405)])
COLLAR = both([(0, -.078, .352), (.045, -.09, .318), (.080, -.072, .312), (.112, -.02, .325), (.112, .02, .330), (.07, .065, .315), (0, .082, .306)])
HOLE = dict(L=[(.074, -.037, .315), (.080, -.037, .300), (.084, -.033, .290), (.089, -.021, .282), (.084, -.005, .289), (.079, .003, .299), (.071, .010, .314)],
            R=[(-.074, -.039, .310), (-.080, -.035, .296), (-.085, -.024, .285), (-.082, -.009, .293), (-.076, 0, .304), (-.069, .007, .317)])
CAP = np.radians(108)  # how much of the ball there is, from its middle outwards
SIZE = 512; Q = SIZE // 2
unit = lambda v: v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)


def read_picture(data, size=None):
    vf = ['-vf', f'scale={size}:{size}:flags=area'] if size else []
    raw = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-i', '-', *vf, '-f', 'image2pipe', '-c:v', 'ppm', '-'], input=data, stdout=subprocess.PIPE, check=True).stdout
    head = raw.split(b'\n', 3); w, h = map(int, head[1].split()); return np.frombuffer(head[3], np.uint8).reshape(h, w, 3)[::-1].astype(float) / 255  # row 0 = v 0


def sample(tex, uv):
    h, w = tex.shape[:2]; x, y = np.clip(uv[..., 0] * w - .5, 0, w - 1.001), np.clip(uv[..., 1] * h - .5, 0, h - 1.001); i, j = x.astype(int), y.astype(int); a, b = (x - i)[..., None], (y - j)[..., None]
    return (tex[j, i] * (1 - a) + tex[j, i + 1] * a) * (1 - b) + (tex[j + 1, i] * (1 - a) + tex[j + 1, i + 1] * a) * b


def spread(xy, uv, f, tex, w, h, depth=None):
    """Triangles laid flat at xy (pixels) painted from tex -> picture, where it is painted. depth: smaller lies above."""
    out = np.zeros((h, w, 3)); have = np.zeros((h, w), bool); z = np.full((h, w), 1e9)
    for t in f:
        q = xy[t]; lo, hi = np.floor(q.min(0)).astype(int), np.ceil(q.max(0)).astype(int); x0, y0 = np.maximum(lo, 0); x1, y1 = np.minimum(hi, (w - 1, h - 1)); ar = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
        if x1 < x0 or y1 < y0 or abs(ar) < 1e-9: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); a = ((q[1, 0] - gx) * (q[2, 1] - gy) - (q[2, 0] - gx) * (q[1, 1] - gy)) / ar; b = ((q[2, 0] - gx) * (q[0, 1] - gy) - (q[0, 0] - gx) * (q[2, 1] - gy)) / ar; c = 1 - a - b
        ok = (a > -1e-6) & (b > -1e-6) & (c > -1e-6); d = 0 if depth is None else a * depth[t[0]] + b * depth[t[1]] + c * depth[t[2]]; s = (slice(y0, y1 + 1), slice(x0, x1 + 1)); ok &= (d < z[s]) | (depth is None)
        if ok.any(): u = a[..., None] * uv[t[0]] + b[..., None] * uv[t[1]] + c[..., None] * uv[t[2]]; out[s][ok] = sample(tex, u[ok]); have[s] |= ok; z[s] = np.where(ok, d, z[s])
    return out, have


def close(img, have, rounds=1500):
    """Fills what is not painted from the edges of what is: soft, without a seam."""
    out = img.copy(); out[~have] = img[have].mean(0) if have.any() else .5
    for _ in range(rounds):
        a = np.pad(out, ((1, 1), (1, 1), (0, 0)), 'edge'); m = (a[:-2, 1:-1] + a[2:, 1:-1] + a[1:-1, :-2] + a[1:-1, 2:]) / 4; out[~have] = m[~have]
    return out


def patch(b, tex, axis, box, size):
    """A square of his own paint, seen from in front (axis +1) or from behind (-1)."""
    x0, x1, z0, z1 = box; s = axis; xy = np.c_[(b.p[:, 0] - x0) / (x1 - x0) * size, (b.p[:, 2] - z0) / (z1 - z0) * size]; f = b.f; near = f[(np.abs(xy[f].mean(1) - size / 2) < size).all(1)]
    img, have = spread(xy, b.uv, near, tex, size, size, b.p[:, 1] * s); return close(img, have, 60)


class Parts:
    def __init__(self, paint=None):
        sk = self.sk = Skin(); b = sk.base; self.tex = read_picture(b.jpeg); fine = read_picture(paint) if paint else self.tex; self.atlas = np.zeros((SIZE, SIZE, 3)); self.follow = {}; self.eyes = {}; self.report = {}
        grey, pink = patch(b, fine, -1, (-.045, .045, .42, .51), 128), patch(b, fine, 1, (-.150, -.115, .515, .55), 128); tooth, gold, red = patch(b, fine, 1, (.0015, .0135, .396, .408), 64), patch(b, fine, 1, (-.03, .02, .563, .585), 128), patch(b, fine, -1, (-.05, .05, .335, .36), 128)
        self.atlas[Q:Q + 128, :128] = grey; self.atlas[Q:Q + 128, 128:256] = pink * (.62, .40, .40); self.atlas[Q + 128:Q + 192, :64] = tooth * .9; self.atlas[Q + 128:Q + 256, 128:256] = red * (.42, .30, .30)
        # the mouth: at the lip his own dark grey, then dark red, black in the depth. v runs from the lip into the depth
        k = np.linspace(0, 1, 128)[:, None, None]; deep = np.clip(1.15 - k * 1.25, 0, 1) ** 1.5; self.atlas[Q:Q + 128, 256:384] = (red * .55 + pink * (.30, .16, .15) * .8) * deep * np.clip(k * 5 - .6, 0, 1) + grey * .22 * np.clip(1.6 - k * 5, 0, 1)
        self.atlas[Q:Q + 128, 384:512] = gold * .45; self.atlas[Q + 128:, 256:384] = grey * (.17, .15, .14)
        # for what he holds: the wood of his tail, his teeth for the cheese, his grey for the steel
        wood = patch(b, fine, -1, (.13, .17, .108, .128), 64); lum = tooth.mean(2, keepdims=True); steel = patch(b, fine, -1, (-.03, .03, .43, .49), 128); self.atlas[Q + 128:Q + 192, 64:128] = wood * (.86, .78, .66); self.atlas[Q + 192:Q + 256, :64] = np.clip(lum / lum.mean(), .7, 1.2) * (.90, .66, .20); self.atlas[Q + 128:, 384:512] = np.clip(steel.mean(2, keepdims=True) * 1.25, 0, 1) * (.92, .97, 1.04)
        cr = Creases(sk); P = sk.points; loops = {}
        eyes = {s: cr.inside([(cr.line(EYE[s]), True)], cr.face((-.05, .492) if s == 'R' else (.036, .495))) for s in 'RL'}
        self.lids = {}
        for s in 'RL':
            line = cr.line(LID[s], False); low = cr.line(EYE[s]); got = cr.inside([(line, False), (low, True)], cr.face((-.047, .52) if s == 'R' else (.037, .522))); self.lids[s] = (np.unique(sk.pt[sk.f][list(got)]), np.array(line), np.array(low)); self.report['lid' + s] = len(got)
        neck, edge = cr.line(NECK), cr.line(COLLAR); head = cr.inside([(neck, True)], cr.face((0, -.1, .5))); collar = cr.inside([(neck, True), (edge, True)], cr.face((.07, -.06, .345)))
        arms = {q: cr.inside([(edge, True), (self.hole(cr, q, edge), False)], cr.face(((.17 if q == 'L' else -.17), -.05, .25))) for q in 'LR'}
        crown = cr.inside([(cr.line(CROWN), True)], int(np.argmax(cr.fc[:, 2]))); mouth = self.mouth_faces(cr)
        for s in 'RL': self.eye_paint(s, eyes[s], fine)
        # numbers of triangles change with each take: name them by their points
        key = lambda got: {tuple(t) for t in sk.pt[sk.f][list(got)]}; sets = {'mouth': key(mouth), 'eyeR': key(eyes['R']), 'eyeL': key(eyes['L'])}; crowned, collared, headed, armed = key(crown), key(collar), key(head) - key(crown) - sets['mouth'] - sets['eyeR'] - sets['eyeL'], {q: key(a) for q, a in arms.items()}
        for name, k in sets.items(): now = [i for i, t in enumerate(sk.pt[sk.f]) if tuple(t) in k]; loops[name] = sk.take(now); self.report[name] = (len(now), [len(x) for x in loops[name]])
        self.crown_off(crowned)
        loop = self.split(headed, 'head')[0]; go = lambda a: int(self.where[a]) if a < len(self.where) and self.where[a] >= 0 else a  # what was noted before now lies on the head's own points
        loops = {k: [[go(a) for a in l] for l in v] for k, v in loops.items()}; self.lids = {k: tuple(np.array([go(a) for a in q]) for q in v) for k, v in self.lids.items()}; self.follow = {k: go(a) for k, a in self.follow.items()}; self.neck_in(loop)
        for q in 'LR': self.shoulder(self.split(armed[q], 'arm' + q)[0], q)
        self.collar_in(self.split(collared, 'collar')); self.body_in()
        for s in 'RL': self.eye(s, loops['eye' + s][0])
        self.mouth(self.slit(loops['mouth'][0]))

    # ---- the inside of the mouth
    def mouth_faces(self, cr):
        from surgery import grow, tidy
        sk = self.sk; w = cr.w; fc, fn = cr.fc, cr.fn; nb = sk.neighbours(); P = cr.P
        # inside: under the roof, behind the lips; the teeth's backs and the roof stay his own
        lip = lambda x: -.1125 + 6.5 * x * x; good = (fc[:, 2] > .412 + 7 * fc[:, 0] ** 2) & (fc[:, 2] < .432 + 12 * fc[:, 0] ** 2) & (fc[:, 1] > lip(fc[:, 0]) + .0035) & (fc[:, 1] < -.05) & (np.abs(fc[:, 0]) < .047) & (fn[:, 2] > -.55)
        seed = int(np.argmin(np.linalg.norm(fc - (0, -.095, .419), axis=1) + (fn[:, 2] < .5))); return tidy(sk, grow(sk, seed, good, nb), nb, good)

    def slit(self, loop):
        """Opens the groove from the hole on to both corners of the mouth, along its deepest line: nothing is taken away, the two sides only part."""
        sk = self.sk; cr = Creases(sk); self.back = {}; P = cr.P
        for a in loop: self.back[a] = float(np.clip((P[a][1] - (-.1125 + 6.5 * P[a][0] ** 2)) / .017, 0, 1))
        for k in (1, -1):
            cr = Creases(sk); P = cr.P
            v0 = max(loop, key=lambda a: k * P[a][0] + .3 * (P[a][1] < -.09)); head = np.unique(sk.pt[sk.f[sk.tag[sk.pt[sk.f[:, 0]]] == 'head']]); end = min((a for a in head if cr.fold[a]), key=lambda a: np.linalg.norm(P[a] - ((.0536, -.0935, .455) if k > 0 else (-.0525, -.0970, .4505)))); way = cr.way(v0, end); way = [v0] + [a for a in way[1:]]; inloop = set(loop)
            while len(way) > 1 and way[1] in inloop: way.pop(0)
            v0 = way[0]; self.report['slit' + 'RL'[k > 0]] = (len(way), P[way[-1]].round(3).tolist()); walls = {(min(a, b), max(a, b)) for a, b in zip(way, way[1:])}; w = sk.pt[sk.f]; ring = np.nonzero(np.isin(w, way[:-1]).any(1))[0]; i = loop.index(v0); before, after = loop[i - 1], loop[(i + 1) % len(loop)]
            # the triangles on the side that begins at the loop's edge (before, v0): across the way from the others
            near = {}
            for t in ring:
                for a, b in ((w[t][0], w[t][1]), (w[t][1], w[t][2]), (w[t][2], w[t][0])): near.setdefault((min(a, b), max(a, b)), []).append(t)
            side = {t for t in ring if {before, v0} <= set(w[t])}; todo = list(side)
            while todo:
                t = todo.pop()
                for a, b in ((w[t][0], w[t][1]), (w[t][1], w[t][2]), (w[t][2], w[t][0])):
                    e = (min(a, b), max(a, b))
                    if e in walls or not (set(e) & set(way[:-1])): continue
                    for q in near[e]:
                        if q not in side: side.add(q); todo.append(q)
            twin = {}; tris = np.array(sorted(side))
            for a in way[:-1]: twin[a] = len(sk.tag); sk.tag = np.r_[sk.tag, np.array([sk.tag[a]], dtype=object)]
            copy = {}
            for t in tris:
                for c in range(3):
                    v = sk.f[t, c]
                    if sk.pt[v] in twin:
                        if v not in copy: copy[v] = len(sk.p); sk.p = np.r_[sk.p, sk.p[[v]]]; sk.n = np.r_[sk.n, sk.n[[v]]]; sk.uv = np.r_[sk.uv, sk.uv[[v]]]; sk.pt = np.r_[sk.pt, twin[sk.pt[v]]]
                        sk.f[t, c] = copy[v]
            up = sk.points[[q for t in tris for q in sk.pt[sk.f[t]]]][:, 2].mean() > sk.points[[q for t in ring if t not in side for q in sk.pt[sk.f[t]]]][:, 2].mean()  # does the parted side lie above?
            for a in way[1:-1]: self.back[a], self.back[twin[a]] = float(not up), float(up)
            self.back[way[-1]] = .5; b0 = self.back[v0]; self.back[v0], self.back[twin[v0]] = (min(b0, .35), max(b0, .65)) if up else (max(b0, .65), min(b0, .35)); loop[i:i + 1] = [twin[a] for a in way[:-1]] + way[::-1]
            for k2, v in list(self.lids.items()): self.lids[k2] = v
        self.upper = {a for a, b in self.back.items() if b > .5}; return loop

    def mouth(self, loop):
        sk = self.sk; q = sk.points[loop]; n = len(loop); mid = np.array((0, -.050, .4105)); back = np.array([self.back[a] for a in loop])[:, None]  # 0 at the lip, 1 at the roof's end
        ctrl = q * (.93, 1, 1) + (1 - back) * np.array((0, .006, -.016)) + back * np.array((0, .050, .012)); S = (0, .07, .2, .38, .6, .82); rows = [(1 - s) ** 2 * q + 2 * s * (1 - s) * ctrl + s * s * mid for s in S]; p = np.r_[np.concatenate(rows), mid[None]]; along = np.r_[0, np.cumsum(np.linalg.norm(np.roll(q, -1, 0) - q, axis=1))]; along = along[:-1] / along[-1]
        uv = np.r_[np.concatenate([np.c_[.5 + (.02 + .21 * np.abs(2 * ((along * 3) % 1) - 1)), np.full(n, .5 + .245 * s + .003)] for s in S]), [[.62, .745]]]; f = []
        for r in range(len(S) - 1):
            for i in range(n): a, b = r * n + i, r * n + (i + 1) % n; f += [(a, b, b + n), (a, b + n, a + n)]
        r = (len(S) - 1) * n; f += [(r + i, r + (i + 1) % n, r + n) for i in range(n)]; f = np.array(f); g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); vn = np.zeros_like(p); [np.add.at(vn, f[:, k], g) for k in range(3)]
        p0 = sk.add(p, unit(vn), uv, f, 'sack'); self.sack = dict(first=p0, n=n, s=S, back=back[:, 0], loop=loop)
        for i, a in enumerate(loop): self.follow[p0 + i] = a
        # the tongue: a flat carved leaf on the floor of it
        A, B = 13, 12; p, uv, f, root = [], [], [], []
        for i in range(A + 1):
            t = i / A; y = -.044 - .051 * t; wide = .0205 * np.sqrt(max(0, 1 - ((t - .45) / .56) ** 2)) if t > .45 else .0155 + .005 * t / .45; thick = .0052 * (1 - .45 * t) * (1 if t < .97 else .4); z = .4115 + .0045 * np.sin(np.pi * t * .8)
            for j in range(B): a = 2 * np.pi * j / B; x = np.cos(a) * wide; h = np.sin(a) * thick; h -= .0022 * np.exp(-(x / .004) ** 2) * (h > 0); p.append((x, y, z + h)); uv.append((.25 + .125 + .11 * np.cos(a) * wide / .0205, .5 + .24 * t)); root.append(t)
        for i in range(A):
            for j in range(B): a, b = i * B + j, i * B + (j + 1) % B; f += [(a, b, b + B), (a, b + B, a + B)]
        p, uv, f = np.array(p), np.array(uv), np.array(f); f = np.r_[f, [(A * B, A * B + j, A * B + j + 1) for j in range(1, B - 1)]]; self.push(p, uv, f, 'tongue', np.array(root))
        # two small teeth in the lower lip
        for s in (-1, 1): self.block((s * .0050, -.0965, .4160), (.0042, .0026, .0062), 'teeth', (.003, .753, .115, .11))

    def push(self, p, uv, f, tag, along=None):
        g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
        if (g * (p[f].mean(1) - p.mean(0))).sum() < 0: f = f[:, ::-1]; g = -g
        vn = np.zeros_like(p); [np.add.at(vn, f[:, k], g) for k in range(3)]; p0 = self.sk.add(p, unit(vn), uv, f, tag)
        if along is not None: self.report[tag] = p0; self.along = {**getattr(self, 'along', {}), tag: (p0, along)}
        return p0

    def block(self, at, half, tag, box):
        """A tooth: a box with rounded edges, thinner at the top."""
        at, half = np.array(at), np.array(half); p, uv, f = [], [], []
        for i, (h, w) in enumerate(((-1, .92), (-.2, 1), (.7, .9), (.95, .74))):
            for j in range(12): a = 2 * np.pi * (j + .5) / 12; c, s = np.cos(a), np.sin(a); k = (abs(c) ** 5 + abs(s) ** 5) ** (-.2) * w; p.append(at + half * (c * k, s * k, h)); uv.append((box[0] + box[2] * (.5 + .45 * c), box[1] + box[3] * (.1 + .8 * (h + 1) / 2)))
        for i in range(3):
            for j in range(12): a, b = i * 12 + j, i * 12 + (j + 1) % 12; f += [(a, b, b + 12), (a, b + 12, a + 12)]
        f += [(36, 36 + j, 37 + j) for j in range(1, 11)]; self.push(np.array(p), np.array(uv), np.array(f), tag)

    # ---- the eyes
    def eye_paint(self, s, faces, fine):
        sk = self.sk; f = sk.f[list(faces)]; q = sk.p[np.unique(f)]; so = np.linalg.lstsq(np.c_[2 * q, np.ones(len(q))], (q ** 2).sum(1), rcond=None)[0]; c = so[:3]; r = float(np.sqrt(so[3] + c @ c)); fwd = unit(q.mean(0) - c); right = unit(np.cross(fwd, (0, 0, 1))); right = right if right[0] > 0 else -right; up = np.cross(right, fwd); up = up if up[2] > 0 else -up
        def flat(p): d = unit(p - c); th = np.arccos(np.clip(d @ fwd, -1, 1)); a = np.arctan2(d @ up, d @ right); return np.c_[np.cos(a), np.sin(a)] * (th / CAP * .5)[:, None] + .5
        N = Q; img, have = spread(flat(sk.p) * N, sk.uv, f, fine, N, N)
        # a rim of two points is left out: there the paint is already the lid's
        solid = have.copy()
        for _ in range(3): a = np.pad(solid, 1); solid = solid & a[:-2, 1:-1] & a[2:, 1:-1] & a[1:-1, :-2] & a[1:-1, 2:]
        lum = img.mean(2); dark = solid & (lum < .33); white = solid & (lum > .55); smudge = solid & (lum <= .55); gy, gx = np.nonzero(dark); sat = np.ones(len(gx), bool)
        # the pupil's round: its edge against the white, fitted by a circle
        a = np.pad(dark, 1); b = np.pad(white, 1); near = np.zeros_like(dark)
        for dx in range(-4, 5):
            for dy in range(-4, 5):
                if dx * dx + dy * dy <= 16: near |= np.roll(np.roll(white, dy, 0), dx, 1)
        ey, ex = np.nonzero(dark & near); pick = np.random.default_rng(3); best = (0, None); lo, hi = np.radians(17) / CAP * N / 2, np.radians(34) / CAP * N / 2
        for _ in range(4000):  # the circle most of the edge lies on; what is only shadow at the lid does not count
            i = pick.choice(len(ex), 3, replace=False); A = np.c_[2 * ex[i], 2 * ey[i], np.ones(3)]
            if abs(np.linalg.det(A)) < 1e-6: continue
            m = np.linalg.solve(A, ex[i].astype(float) ** 2 + ey[i].astype(float) ** 2); rr = np.sqrt(max(0, m[2] + m[0] ** 2 + m[1] ** 2))
            if not lo < rr < hi: continue
            on = np.abs(np.hypot(ex - m[0], ey - m[1]) - rr) < 1.2; k = on.sum()
            if k > best[0]: best = (k, on)
        ex, ey = ex[best[1]], ey[best[1]]; m = np.linalg.lstsq(np.c_[2 * ex, 2 * ey, np.ones(len(ex))], ex.astype(float) ** 2 + ey.astype(float) ** 2, rcond=None)[0]; pr = float(np.sqrt(m[2] + m[0] ** 2 + m[1] ** 2)) + 1.5; pc = m[:2]
        gx, gy = np.meshgrid(np.arange(N), np.arange(N)); far = np.hypot(gx - pc[0], gy - pc[1]); rnd = np.random.default_rng(7); grain = rnd.normal(0, 1, (N, N))
        for _ in range(2): grain = (grain + np.roll(grain, 1, 0) + np.roll(grain, 1, 1) + np.roll(grain, -1, 0) + np.roll(grain, -1, 1)) / 5
        grain /= grain.std(); ball = close(img, white & (far > pr + 3), 2500); ball = np.where((white & (far > pr + 3))[..., None], img, ball * (1 + .022 * grain[..., None])); inner = close(img, dark & (far < pr - 3), 900); inner = np.where((dark & (far < pr - 3))[..., None], img, inner * (1 + .10 * grain[..., None]))
        k = np.clip((far - pr) / 1.6 + .5, 0, 1)[..., None]; whole = inner * (1 - k) + ball * k; dark &= far < pr * 1.45; wedge = dark & (far > pr + 1.5); whole = np.where((solid & ~(smudge & (far > pr + 6)) & ~wedge)[..., None], img, whole)
        # at rest the pupil reaches into the corner of the lid: how far, all round (a shape pulls it there)
        az = np.degrees(np.arctan2(gy - pc[1], gx - pc[0])) % 360; reach = np.full(72, pr)
        for i in range(72):
            m = dark & (np.abs((az - i * 5 + 180) % 360 - 180) < 5); reach[i] = max(pr, np.percentile(far[m], 97)) if m.sum() > 8 and (wedge & m).sum() > 3 else pr; y0, x0 = 0, 0 if s == 'R' else Q; self.atlas[y0:y0 + Q, x0:x0 + Q] = np.clip(whole, 0, 1)
        pd = (pc + .5) / N - .5; th = np.hypot(*pd) * 2 * CAP; a = np.arctan2(pd[1], pd[0]); gaze = fwd * np.cos(th) + (right * np.cos(a) + up * np.sin(a)) * np.sin(th)
        self.eyes[s] = dict(c=c, r=r, fwd=fwd, right=right, up=up, gaze=gaze, pupil=pr / N * 2 * CAP, pc=pc, pr=pr, reach=reach, off=(x0 / SIZE, 0)); self.report['pupil' + s] = (np.degrees(pr / N * 2 * CAP).round(1), gaze.round(3).tolist())

    def eye(self, s, loop):
        sk = self.sk; e = self.eyes[s]; R, C = 20, 36; p, uv, f = [e['c'] + e['fwd'] * e['r']], [(.5, .5)], []
        for i in range(1, R + 1):
            th = CAP * i / R * .985
            for j in range(C): a = 2 * np.pi * j / C; d = e['fwd'] * np.cos(th) + (e['right'] * np.cos(a) + e['up'] * np.sin(a)) * np.sin(th); p.append(e['c'] + d * e['r']); uv.append((.5 + np.cos(a) * th / CAP * .5, .5 + np.sin(a) * th / CAP * .5))
        f += [(0, 1 + j, 1 + (j + 1) % C) for j in range(C)]
        for i in range(R - 1):
            for j in range(C): a, b = 1 + i * C + j, 1 + i * C + (j + 1) % C; f += [(a, b, b + C), (a, b + C, a + C)]
        p, uv, f = np.array(p), np.array(uv), np.array(f); g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); wrong = (g * (p[f].mean(1) - e['c'])).sum(1) < 0; f[wrong] = f[wrong][:, ::-1]
        p0 = sk.add(p, unit(p - e['c']), uv * .5 + e['off'], f, 'eye' + s); q = uv * Q - .5 - e['pc']; far, az = np.hypot(*q.T), np.degrees(np.arctan2(q[:, 1], q[:, 0])) % 360; to = np.interp(az, np.arange(73) * 5, np.r_[e['reach'], e['reach'][0]]); pr = e['pr']; grown = np.where(far < pr, far * to / pr, np.maximum(far, to + (far - pr) * (1 - (to - pr) / 60))); q = (q * (grown / np.maximum(far, 1e-6))[:, None] + e['pc'] + .5) / Q - .5
        th = np.hypot(*q.T) * 2 * CAP; a = np.arctan2(q[:, 1], q[:, 0]); d = e['fwd'] * np.cos(th)[:, None] + (e['right'] * np.cos(a)[:, None] + e['up'] * np.sin(a)[:, None]) * np.sin(th)[:, None]; self.shapes = {**getattr(self, 'shapes', {}), 'rest' + s: (p0, e['c'] + d * e['r'] - p)}  # by points
        # the lid's own thickness: from the edge of the opening inwards, into the ball
        q = sk.points[loop]; d = unit(q - e['c']); n = len(loop); p = np.r_[q, e['c'] + d * (e['r'] - .0045)]; t = np.arange(n) / n; uv = np.r_[np.c_[.02 + .2 * np.abs(2 * t - 1), np.full(n, .52)], np.c_[.02 + .2 * np.abs(2 * t - 1), np.full(n, .54)]]; f = np.array([x for i in range(n) for x in ((i, (i + 1) % n, (i + 1) % n + n), (i, (i + 1) % n + n, i + n))])
        g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); mid = q.mean(0); f = f if (g * (mid - p[f].mean(1))).sum() > 0 else f[:, ::-1]; g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); vn = np.zeros_like(p); [np.add.at(vn, f[:, k], g) for k in range(3)]
        p0 = sk.add(p, unit(vn), uv, f, 'rim' + s)
        for i, a in enumerate(loop): self.follow[p0 + i] = self.follow[p0 + n + i] = a

    # ---- the crown
    def split(self, key, tag):
        """These triangles (named by their points) get points of their own. -> the edges that came of it, in the new points; self.old: new point -> the one it lies on"""
        sk = self.sk; w = sk.pt[sk.f]; mine = np.array([tuple(t) in key for t in w]); assert mine.sum() == len(key), (tag, mine.sum(), len(key)); keep_f, keep_m = sk.f[mine], sk.m[mine]; loops = sk.take(np.nonzero(mine)[0]); used = np.unique(keep_f); new = np.full(len(sk.p), -1); new[used] = np.arange(len(used))
        old = sk.pt[used]; names = np.unique(old); where = np.full(len(sk.tag), -1); p0 = len(sk.tag); v0 = len(sk.p); where[names] = p0 + np.arange(len(names)); sk.p = np.r_[sk.p, sk.p[used]]; sk.n = np.r_[sk.n, sk.n[used]]; sk.uv = np.r_[sk.uv, sk.uv[used]]; sk.pt = np.r_[sk.pt, where[old]]
        sk.tag = np.r_[sk.tag, np.array([tag] * len(names), dtype=object)]; sk.f = np.r_[sk.f, new[keep_f] + v0]; sk.m = np.r_[sk.m, keep_m]; self.report[tag] = (int(mine.sum()), [len(l) for l in loops]); self.last = loops; self.where = where; return [[int(where[a]) for a in l] for l in loops]

    def crown_off(self, key):
        """The crown loose; the head below it is closed, and so is the crown."""
        sk = self.sk; mine = self.split(key, 'crown')[0]; loop = self.last[0]; q = sk.points[loop]; mid = q.mean(0); n = len(loop); self.crown_at = mid
        for tag, lift, box, turn in (('scalp', .0035, (0, .5), 1), ('lining', .0025, (.25, .75), -1)):
            rows = [q, mid + (q - mid) * .6 + np.array((0, 0, lift * .8))]; p = np.r_[rows[0], rows[1], [mid + np.array((0, 0, lift))]]; d = (p - mid)[:, :2] / .062; uv = np.c_[box[0] + .125 + .12 * np.clip(d[:, 0], -1, 1), box[1] + .125 + .12 * np.clip(d[:, 1], -1, 1)]
            f = np.array([x for i in range(n) for x in ((i, (i + 1) % n, (i + 1) % n + n), (i, (i + 1) % n + n, i + n), (i + n, (i + 1) % n + n, 2 * n))]); g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
            if g[:, 2].sum() * turn < 0: f = f[:, ::-1]
            nn = np.tile((0., 0, turn), (len(p), 1))
            if tag == 'scalp':  # the head goes on round under the crown: at the edge its own light, towards the middle upwards
                around = np.zeros((len(sk.tag), 3)); np.add.at(around, sk.pt, sk.n); nn[:n] = unit(around[loop]); nn[n:2 * n] = unit(nn[:n] + (0, 0, 1.6))
            p1 = sk.add(p, nn, uv, f, tag)
            if tag == 'scalp':
                for i, a in enumerate(loop): self.follow[p1 + i] = a
            else:
                for i, a in enumerate(mine): self.follow[p1 + i] = a

    # ---- what lies behind the parted edges
    def hole(self, cr, s, edge):
        """The armhole's line, carried on to the collar's edge at both ends."""
        l = cr.line(HOLE[s], False); e = np.array(edge); near = lambda k: int(e[np.argmin(np.linalg.norm(cr.P[e] - cr.P[k], axis=1))]); return cr.way(near(l[0]), l[0])[:-1] + l + cr.way(l[-1], near(l[-1]))[1:]

    def tube(self, rows, tag, box, out, follow=None, close=True):
        """Rows of points of one length, sewn together; `out`: +1 when its outside looks away from its own middle line."""
        n = len(rows[0]); p = np.concatenate(rows); k = len(rows); u = .5 + .46 * np.cos(2 * np.pi * np.arange(n) / n); uv = np.concatenate([np.c_[box[0] + .25 * u, np.full(n, box[1] + .02 + .21 * i / max(1, k - 1))] for i in range(k)]); f = []
        for i in range(k - 1):
            for j in range(n): a, b = i * n + j, i * n + (j + 1) % n; f += [(a, b, b + n), (a, b + n, a + n)]
        if close: p = np.r_[p, rows[-1].mean(0)[None]]; uv = np.r_[uv, [[box[0] + .125, box[1] + .23]]]; f += [((k - 1) * n + j, (k - 1) * n + (j + 1) % n, k * n) for j in range(n)]
        f = np.array(f); g = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); line = np.repeat(np.array([r.mean(0) for r in rows]), n, 0); line = np.r_[line, rows[-2].mean(0)[None]] if close else line
        if (g * (p - line)[f].mean(1)).sum() * out < 0: f = f[:, ::-1]; g = -g
        vn = np.zeros_like(p); [np.add.at(vn, f[:, q], g) for q in range(3)]; p0 = self.sk.add(p, unit(vn), uv, f, tag)
        if follow is not None:
            for i, a in enumerate(follow): self.follow[p0 + i] = a
        self.rows = {**getattr(self, 'rows', {}), tag: (p0, n, k)}; return p0

    def neck_in(self, loop):
        q = self.sk.points[loop]; m = q.mean(0); self.tube([q, m + (q - m) * (.93, .93, .3) - (0, 0, .012), m + (q - m) * (.86, .86, 0) - (0, 0, .034), m + (q - m) * (.8, .8, 0) - (0, 0, .062)], 'neck', (0, .5), 1, loop)

    def shoulder(self, loop, s):
        q = self.sk.points[loop]; m = q.mean(0); to = np.array(((.045 if s == 'L' else -.045), -.008, .322)); self.tube([q, m + (q - m) * .92 + (to - m) * .3, m + (q - m) * .72 + (to - m) * .62, m + (q - m) * .4 + (to - m) * .86], 'shoulder' + s, (0, .5), 1, loop)

    def collar_in(self, loops):
        """Its lining, from the lower edge up to the neck; the two edges have not the same number of points."""
        P = self.sk.points; low, top = sorted(loops, key=len, reverse=True); a, b = P[low], P[top]; mid = lambda q: np.arctan2(q[:, 0], -(q[:, 1] + .01)); order = lambda l: [l[i] for i in np.argsort(mid(P[l]))]
        top = np.array(order(top)); ang = mid(P[top]); g = P[top]; at = np.array([[np.interp(x, ang, g[:, k], period=2 * np.pi) for k in range(3)] for x in mid(a)]); self.tube([a, a * .55 + at * .45 - (0, 0, .004), at * (.985, .985, 1) - (0, 0, .002)], 'under', (.25, .75), -1, low, close=False)

    def body_in(self):
        sk = self.sk; g = {(a, b) for t in sk.pt[sk.f[(sk.tag[sk.pt[sk.f[:, 0]]] == 'skin')]] for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0]))}; nxt = {b: a for a, b in g if (b, a) not in g}; loops = []
        while nxt:
            a = max(nxt, key=lambda k: sk.points[k][2]); l = [a]; b = nxt.pop(a)
            while b != a: l.append(b); b = nxt.pop(b)
            loops.append(l)
        loop = max(loops, key=lambda l: sk.points[l][:, 2].mean() if len(l) > 40 else 0); self.report['body'] = [len(l) for l in loops]; q = sk.points[loop]; m = np.array((0, -.01, .33)); self.tube([q, m + (q - m) * (.8, .8, .5), m + (q - m) * (.45, .45, .2) + (0, 0, .012)], 'trunk', (.5, .75), 1, loop)
