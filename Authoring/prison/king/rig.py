"""The Mouse King's joints and how the skin hangs on them. All in metres, Blender's axes: facing -y, his left at +x, feet at z 0.
Every joint is unturned at rest. Weights: each part of him is given to its joint, then shared out along soft limits set by hand."""
import heapq
import numpy as np
from surgery import edges_of

J = dict(hips=(None, (0, .004, .150)), belly=('hips', (0, -.030, .165)), waist=('hips', (0, .002, .212)), chest=('waist', (0, .002, .272)), neck=('chest', (0, .002, .352)), head=('neck', (0, .004, .398)),
         jaw=('head', (0, -.010, .440)), tongue=('jaw', (0, -.066, .4135)), snout=('head', (0, -.050, .452)), nose=('snout', (0, -.130, .446)), crown=('head', None))
PAIR = dict(corner=('head', (.055, -.093, .453)), cheek=('head', (.075, -.050, .455)), whisk=('cheek', (.074, -.058, .457)), brow=('head', (.041, -.070, .543)), lidU=('head', None), lidD=('head', None), eye=('head', None),
            earA=('head', (.076, .004, .522)), earB=('earA', (.122, .004, .553)), clav=('chest', (.024, -.004, .326)), arm=('clav', (.078, -.010, .318)), fore=('arm', (.121, -.030, .289)), hand=('fore', (.151, -.044, .265)),
            thumb=('hand', (.158, -.057, .258)), fingA=('hand', (.168, -.047, .254)), fingB=('fingA', (.1735, -.050, .2465)), fingC=('fingA', (.1735, -.040, .2535)), flap=('chest', (.036, -.040, .362)), thigh=('hips', (.066, -.004, .132)), shin=('thigh', (.067, -.010, .087)), foot=('shin', (.069, .000, .046)), toes=('foot', (.076, -.036, .016)))
TAIL = [(.0265, .074, .177), (.044, .1165, .1575), (.0735, .139, .1425), (.1085, .1585, .1255), (.153, .171, .1195), (.197, .180, .1295), (.231, .1835, .157), (.2505, .190, .197), (.263, .203, .247)]
UNEVEN = dict(handR=(-.1525, -.051, .2645), thumbR=(-.160, -.064, .258), fingAR=(-.170, -.054, .254), fingBR=(-.1755, -.057, .2465), fingCR=(-.1755, -.047, .2535), foreR=(-.1215, -.032, .289))


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


class Rig:
    def __init__(self, parts):
        P = self.parts = parts; sk = self.sk = parts.sk; self.X = X = sk.points; self.tag = sk.tag.astype(str); vn = np.zeros_like(X); np.add.at(vn, sk.pt, sk.n); self.N = vn / (np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12)
        self.names, self.up, self.at = [], [], []
        def put(name, parent, at): self.names.append(name); self.up.append(self.names.index(parent) if parent else -1); self.at.append(np.array(at, float))
        for n, (up, at) in J.items(): put(n, up, at if at else P.crown_at)
        for n, (up, at) in PAIR.items():
            for s, k in (('L', 1), ('R', -1)): put(n + s, up if up in J else up + s, UNEVEN.get(n + s) or (P.eyes[s]['c'] if at is None else (at[0] * k, at[1], at[2])))
        for i, at in enumerate(TAIL[:-1]): put('tail%d' % (i + 1), 'hips' if i == 0 else 'tail%d' % i, at)
        self.at = np.array(self.at); self.k = {n: i for i, n in enumerate(self.names)}; self.W = np.zeros((len(X), len(self.names))); self.graph()
        self.trunk(); self.limbs(); self.head(); self.new(); self.settle()

    # ---- tools
    def graph(self):
        w = self.sk.pt[self.sk.f]; self.go = [[] for _ in self.X]
        for a, b in edges_of(w): d = np.linalg.norm(self.X[a] - self.X[b]); self.go[a].append((b, d)); self.go[b].append((a, d))
    def far(self, src, most=1.):
        D = np.full(len(self.X), 9.); h = [(0., int(s)) for s in src]; D[[s for _, s in h]] = 0
        while h:
            d, k = heapq.heappop(h)
            if d > D[k] or d > most: continue
            for q, c in self.go[k]:
                if d + c < D[q]: D[q] = d + c; heapq.heappush(h, (d + c, q))
        return D
    def give(self, name, m, of=None):
        """This joint takes the share m (0..1 for every point) of what `of` (or everybody) holds there."""
        m = np.clip(np.where(np.isfinite(m), m, 0), 0, 1); k = self.k[name]
        if of is None: self.W *= (1 - m)[:, None]; self.W[:, k] += m
        else:
            for o in ([of] if isinstance(of, str) else of): t = self.W[:, self.k[o]] * m; self.W[:, self.k[o]] -= t; self.W[:, k] += t
    def on(self, *tags): return np.isin(self.tag, tags)
    def soften(self, names, rounds, where, k=.5):
        """Evens the weights of these joints out over the skin."""
        c = [self.k[n] for n in names]; e = np.array([(a, b) for a in range(len(self.X)) for b, _ in self.go[a]]); n = np.bincount(e[:, 0], minlength=len(self.X)).clip(1)
        for _ in range(rounds):
            m = np.stack([np.bincount(e[:, 0], self.W[e[:, 1], i], len(self.X)) for i in range(self.W.shape[1])], 1) / n[:, None]; self.W = np.where(where[:, None], self.W * (1 - k) + m * k, self.W)

    # ---- the body
    def trunk(self):
        x, y, z = self.X.T; b = self.on('skin', 'trunk'); self.give('hips', b * 1.); self.give('waist', ss(.176, .246, z), 'hips'); self.give('chest', ss(.252, .312, z), 'waist'); self.give('chest', self.on('trunk') * 1.)
        r = np.sqrt(((x) / .085) ** 2 + ((y + .085) / .075) ** 2 + ((z - .168) / .062) ** 2); self.give('belly', b * .85 * ss(1.15, .15, r), ('hips', 'waist'))
        c = self.on('collar'); self.give('chest', c * 1.)
        for s, k in (('L', 1), ('R', -1)):
            a = ss(.026, .070, k * x); low = ss(.366, .322, z); self.give('flap' + s, c * .8 * ss(-.012, -.050, y) * ss(.004, .024, k * x) * low, 'chest'); over = a * low * ss(.055, .1, k * x + .0); self.give('clav' + s, c * .55 * a, ('chest', 'flap' + s)); self.give('arm' + s, c * .42 * over, ('chest', 'clav' + s, 'flap' + s))
        for s, k in (('L', 1), ('R', -1)):
            leg = b * ss(.152, .108, z) * ss(.010, .036, k * x) * (y < .058); self.give('thigh' + s, leg, ('hips', 'belly')); self.give('shin' + s, b * (k * x > 0) * ss(.100, .074, z), 'thigh' + s)
            self.give('foot' + s, b * (k * x > 0) * ss(.061, .041, z + .10 * np.clip(-y - .03, 0, 1)), ('shin' + s, 'thigh' + s)); self.give('toes' + s, b * (k * x > 0) * ss(-.027, -.047, y) * ss(.05, .038, z), 'foot' + s)
        # the tail: along its own middle line
        T = np.array(TAIL); seg = np.linalg.norm(np.diff(T, axis=0), axis=1); run = np.r_[0, np.cumsum(seg)]; best, t = np.full(len(x), 9.), np.zeros(len(x))
        for i in range(len(T) - 1): d = T[i + 1] - T[i]; u = np.clip(((self.X - T[i]) @ d) / (d @ d), 0 if i else -.6, 1); q = np.linalg.norm(self.X - T[i] - u[:, None] * d, axis=1); m = q < best; best[m] = q[m]; t[m] = run[i] + u[m] * seg[i]
        tail = b * (best < .034) * ((y > .070) | (x > .115)); D = self.far([int(np.argmax(np.where(b, x + y, -9)))]); tail = tail * (D < .36); self.give('tail1', tail * ss(-.012, .014, t))
        for i in range(1, 8): self.give('tail%d' % (i + 1), tail * ss(run[i] - .016, run[i] + .016, t), 'tail%d' % i)

    def limbs(self):
        for s, k in (('L', 1), ('R', -1)):
            a = self.on('arm' + s, 'shoulder' + s); S, E, W = (self.at[self.k[n + s]] for n in ('arm', 'fore', 'hand')); u = lambda p, q: (q - p) / np.linalg.norm(q - p); self.give('arm' + s, a * 1.); self.give('clav' + s, a * .6 * ss(.012, -.030, (self.X - S) @ u(S, E)), 'arm' + s)
            mid = u(S, E) + u(E, W); mid /= np.linalg.norm(mid); self.give('fore' + s, a * ss(-.015, .015, (self.X - E) @ mid), 'arm' + s); self.give('hand' + s, a * ss(-.011, .007, (self.X - W) @ u(E, W)), ('fore' + s, 'arm' + s))
            dy = 0 if s == 'L' else .0075; across = k * self.X[:, 0] * .54 + (self.X[:, 1] + dy) * .84; z = self.X[:, 2]; h = a * (k * self.X[:, 0] > .13); self.give('thumb' + s, h * ss(.0405, .0345, across) * ss(.263, .249, z), 'hand' + s)
            self.give('fingA' + s, h * ss(.0345, .0405, across) * ss(.263, .249, z), 'hand' + s); self.give('fingB' + s, h * ss(.2505, .2415, z), 'fingA' + s); self.give('fingC' + s, h * ss(.0505, .0560, across) * ss(.263, .249, z), ('fingA' + s, 'fingB' + s))  # the outer finger

    # ---- the head
    def head(self):
        P, X, N = self.parts, self.X, self.N; x, y, z = X.T; h = self.on('head'); self.give('head', self.on('head', 'scalp') * 1.); self.give('crown', self.on('crown', 'lining') * 1.)
        # which lip: the skin is parted from corner to corner, so the way along it tells
        close = lambda at: int(np.argmin(np.linalg.norm(X - at, axis=1) + ~self.on('head') * 9)); chin, snout = self.far([close((0, -.088, .392))], .4), self.far([close((0, -.135, .425)), close((0, -.128, .400))], .4); below = h * (chin < snout)
        ends = [a for a, q in P.back.items() if q == .5]; corner = self.far(ends, .2); lips = self.far([a for a, q in P.back.items() if q < .5], .2); upper = h * (below == 0) * (z < .53)
        # snout and nose
        self.give('snout', upper * ss(-.050, -.112, y) * ss(.520, .470, z) * ss(.0, .03, corner), 'head'); self.give('nose', h * ss(.0255, .0185, np.linalg.norm((X - (0, -.150, .4465)) * (1, .8, 1), axis=1)), ('snout', 'head'))
        # the lower jaw: all of the lower lip, less and less down the chin, towards the cheeks and into the corners
        self.give('jaw', below * (.34 + .66 * ss(.040, .006, lips)) * ss(.012, -.052, y) * ss(.100, .060, np.abs(x)) * ss(-.004, .030, corner), 'head'); self.below = below > 0
        for s, k in (('L', 1), ('R', -1)):
            c = self.at[self.k['corner' + s]]; r = np.linalg.norm((X - c) * (1, 1, 1.1), axis=1); self.give('corner' + s, h * .85 * ss(.024, .004, r)); c = np.array((k * .083, -.045, .452)); r = np.linalg.norm((X - c) * (1.1, 1, .9), axis=1); self.give('cheek' + s, h * .7 * ss(.044, .010, r), ('head', 'jaw', 'snout'))
            # whiskers: thin things beside the snout
            w = self.whiskers(k); self.give('whisk' + s, h * np.maximum(w, ss(.011, .002, self.far(np.nonzero(w)[0], .03)) * (k * x > .058)))
            c = np.array((k * .041 + (.001 if s == 'L' else -.002), 0, .5435)); d = np.hypot((x - c[0]) / .024, (z - c[2]) / .0135); self.give('brow' + s, h * (y < 0) * ss(1.25, .45, d), 'head')
            e = P.eyes[s]; pts, arc, loop = P.lids[s]; da, el = self.far(arc, .1), (X[loop] - e['c']) @ e['up']; ends = [loop[int(np.argmin(np.linalg.norm(X[loop] - X[q], axis=1)))] for q in (arc[0], arc[-1])]; inlid = np.isin(np.arange(len(X)), pts); a0, a1 = X[ends[0]], X[ends[1]]
            chord = lambda q: q[:, 2] - (a0[2] + (a1[2] - a0[2]) * (q[:, 0] - a0[0]) / (a1[0] - a0[0])); topp = [a for a in loop if chord(X[[a]])[0] > -.0015 and inlid[a]]; lowp = [a for a in loop if a not in topp]
            de = np.maximum(0, self.far(topp, .1) - .0055); m = np.where(inlid, da / (da + de + 1e-6), 0); m[topp] = 1; self.give('lidU' + s, m); dl = self.far(lowp, .05); self.give('lidD' + s, h * ~inlid * ss(.017, .001, dl) * (chord(X) < .001), ('head', 'snout', 'cheek' + s)); self.report = {**getattr(self, 'report', {}), 'lid' + s: (len(topp), len(lowp), int(inlid.sum()))}
            # ears
            o = self.at[self.k['earA' + s]]; d = np.array((k * .90, 0, .43)); t = (X - o) @ d; ear = h * (w == 0) * (z > .455) * (y > -.052); self.give('earA' + s, ear * ss(-.004, .020, t), 'head'); o = self.at[self.k['earB' + s]]; self.give('earB' + s, ear * ss(-.024, .030, (X - o) @ d), 'earA' + s)

    def whiskers(self, k):
        """The three rods of one side: what is thin there, grown to their ends."""
        X, N = self.X, self.N; box = np.where(self.on('head') & (k * X[:, 0] > .056) & (X[:, 1] < -.028) & (X[:, 2] > .425) & (X[:, 2] < .492))[0]; q, n = X[box], N[box]; d = q[None] - q[:, None]; r = np.linalg.norm(d, axis=2); thin = ((r < .0095) & (r > .001) & ((n @ n.T) < -.55) & (np.einsum('ijk,ik->ij', d, n) < -.0015)).any(1); m = np.zeros(len(X)); m[box[thin]] = 1
        for _ in range(3):  # what lies between two thin points belongs to it, a single one does not
            nb = np.array([np.mean([m[b] for b, _ in g]) if g else 0 for g in self.go]); m = np.where(nb > .62, 1, np.where(nb < .25, 0, m))
        return np.maximum(m, self.on('head') * (k * X[:, 0] > .100) * (X[:, 2] > .40) * (X[:, 2] < .497)) * (k * X[:, 0] > .060)

    # ---- what was modelled anew
    def new(self):
        P, X = self.parts, self.X; x, y, z = X.T
        for s in 'LR': self.give('eye' + s, self.on('eye' + s) * 1.)
        self.give('tongue', self.on('tongue') * 1.); p0, along = P.along['tongue']; m = np.zeros(len(X)); m[p0:p0 + len(along)] = ss(.75, .25, along); self.give('jaw', m, 'tongue'); self.give('jaw', self.on('teeth') * 1.)
        p0, n, k = P.rows['neck']; m = np.zeros(len(X)); m[p0:p0 + n * k + 1] = np.r_[np.repeat([0, .35, .8, 1], n), 1]; self.give('head', self.on('neck') * 1.); self.give('neck', m, 'head'); self.give('chest', self.on('under') * 1.)
        for k, a in P.follow.items(): self.W[k] = self.W[a]
        # collar lining: from the edge's own weights to the chest's
        p0, n, k = P.rows['under']
        for r in range(1, k): f = (1, .5, .12)[r]; self.W[p0 + r * n:p0 + r * n + n] = self.W[p0:p0 + n] * f; self.W[p0 + r * n:p0 + r * n + n, self.k['chest']] += 1 - f
        # the mouth's sack: the lip's edge goes with the jaw, the roof's end with the head, the depth lies between
        q = P.sack; n = q['n']; edge = self.W[q['first']:q['first'] + n].copy(); jaw, head = np.zeros(len(self.names)), np.zeros(len(self.names)); jaw[self.k['jaw']] = 1; head[self.k['head']] = 1
        for r, t in enumerate(q['s']):
            for i in range(n): deep = jaw * (1 - q['back'][i]) + head * q['back'][i]; deep = deep * (1 - t) + (jaw * .55 + head * .45) * t; u = min(1, t * 2.2); self.W[q['first'] + r * n + i] = edge[i] * (1 - u) + deep * u
        self.W[q['first'] + len(q['s']) * n] = jaw * .55 + head * .45

    def settle(self):
        """Evened out where limits meet, at most four joints to a point."""
        t = self.on('skin') & (self.X[:, 2] > .055); self.soften(self.names, 3, t); f = self.on('head') & (self.W[:, [self.k[n] for n in ('lidUL', 'lidUR', 'whiskL', 'whiskR')]].sum(1) < .01) & ~((np.abs(self.X[:, 0]) < .08) & (self.X[:, 2] < .417 + 7 * self.X[:, 0] ** 2 + .008) & (self.X[:, 2] > .417 + 7 * self.X[:, 0] ** 2 - .008)); self.soften(self.names, 2, f)
        for k, a in self.parts.follow.items(): self.W[k] = self.W[a]
        w = self.W; o = np.argsort(-w, 1); keep = np.zeros_like(w, bool); np.put_along_axis(keep, o[:, :4], True, 1); w = np.where(keep & (w > .004), w, 0); self.W = w / w.sum(1, keepdims=True)

    # ---- posing, as the game does it
    def pose(self, turns, moves=None, shapes=None):
        """turns: {joint: 3x3 in the model's axes, relative to its parent}; -> all points, moved; and every joint's matrix."""
        n = len(self.names); R, T = np.zeros((n, 3, 3)), np.zeros((n, 3)); moves = moves or {}
        for i, name in enumerate(self.names):
            r = turns.get(name, np.eye(3)); u = self.up[i]; off = self.at[i] - (self.at[u] if u >= 0 else 0) + np.array(moves.get(name, (0, 0, 0)))
            R[i] = r if u < 0 else R[u] @ r; T[i] = off if u < 0 else T[u] + R[u] @ off
        return R, T
    def skin(self, R, T, p=None, n=None):
        """Corners and their normals."""
        w = self.W[self.sk.pt]; p = self.sk.p if p is None else p; n = self.sk.n if n is None else n; M = np.einsum('vj,jab->vab', w, R); t = np.einsum('vj,ja->va', w, T - np.einsum('jab,jb->ja', R, self.at)); q = np.einsum('vab,vb->va', M, p) + t; m = np.einsum('vab,vb->va', M, n); return q, m / (np.linalg.norm(m, axis=1, keepdims=True) + 1e-12)


def rot(x=0, y=0, z=0):
    """Degrees about the model's axes, x first."""
    a, b, c = np.radians((x, y, z)); X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]]); Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); return Z @ Y @ X
