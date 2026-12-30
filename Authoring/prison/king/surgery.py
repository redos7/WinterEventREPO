"""What is cut out of today's skin and what is put in instead: eyes, the inside of the mouth, the crown's foot. Nothing that is seen at rest moves."""
import sys, pathlib
from collections import defaultdict
import numpy as np
from base import Base


def edges_of(f):
    e = defaultdict(list)
    for t, (a, b, c) in enumerate(f):
        for x, y in ((a, b), (b, c), (c, a)): e[(min(x, y), max(x, y))].append(t)
    return e


class Skin:
    """Corners (p, n, uv) with the point of the skin each belongs to (pt), triangles f with a paint m: 0 his own, 1 the new small one."""
    def __init__(self):
        b = self.base = Base(); self.p, self.n, self.uv, self.pt = b.p.copy(), b.n.copy(), b.uv.copy(), b.weld.copy(); self.f = b.f[:, ::-1].copy(); self.m = np.zeros(len(self.f), int); self.tag = np.array(['skin'] * len(b.point), dtype=object)

    @property
    def points(self):
        out = np.zeros((len(self.tag), 3)); out[self.pt] = self.p; return out

    def neighbours(self, faces=None):
        nb = defaultdict(set)
        for v in edges_of(self.pt[self.f]).values():
            for a in v:
                for b in v:
                    if a != b: nb[a].add(b)
        return nb

    def take(self, tris):
        """Removes these triangles; -> the ordered loops of points around the hole, each with the corners the rest of the skin has there."""
        tris = np.asarray(sorted(tris)); gone = np.zeros(len(self.f), bool); gone[tris] = True; w = self.pt[self.f]; nxt = {}
        inner = {(a, b) for t in w[gone] for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0]))}
        for a, b in inner:
            if (b, a) not in inner: assert a not in nxt, 'the hole touches itself'; nxt[a] = b
        loops = []
        while nxt:
            a = min(nxt); loop = [a]; b = nxt.pop(a)
            while b != a: loop.append(b); b = nxt.pop(b)
            loops.append(loop)
        self.f, self.m = self.f[~gone], self.m[~gone]; return sorted(loops, key=len, reverse=True)

    def add(self, p, n, uv, f, tag, m=1):
        """New points of their own. -> their first number (point)"""
        v0, p0 = len(self.p), len(self.tag); k = len(p); self.p = np.r_[self.p, p]; self.n = np.r_[self.n, n]; self.uv = np.r_[self.uv, uv]; self.pt = np.r_[self.pt, np.arange(p0, p0 + k)]
        self.tag = np.r_[self.tag, np.array([tag] * k if isinstance(tag, str) else list(tag), dtype=object)]; self.f = np.r_[self.f, np.asarray(f) + v0]; self.m = np.r_[self.m, np.full(len(f), m)]; return p0

    def weld_copy(self, points):
        """Corners of the new paint on points the skin already has -> one point number each (they move with it)."""
        return np.asarray(points)


def grow(sk, seed, good, nb):
    got, todo = {seed}, [seed]
    while todo:
        for k in nb[todo.pop()]:
            if k not in got and good[k]: got.add(k); todo.append(k)
    return got


def tidy(sk, got, nb, may, rounds=12):
    """No teeth along the edge: fills notches (where `may` allows), drops spikes, leaves no pinched points."""
    got = set(got)
    for _ in range(rounds):
        add = {k for t in got for k in nb[t] if k not in got and may[k] and len(nb[k] & got) >= 2}; drop = {t for t in got if len(nb[t] & got) <= 1}
        got |= add; got -= drop
        if not add and not drop: break
    w = sk.pt[sk.f]
    for _ in range(20):
        out = defaultdict(int); g = {(a, b) for t in got for a, b in ((w[t][0], w[t][1]), (w[t][1], w[t][2]), (w[t][2], w[t][0]))}
        for a, b in g:
            if (b, a) not in g: out[a] += 1
        bad = {a for a, k in out.items() if k > 1}
        if not bad: break
        got -= {t for t in got if set(w[t]) & bad and len(nb[t] & got) < 3}
    return got


import heapq
class Creases:
    """Lines drawn along the folds of the skin: the shortest way from place to place, where a fold inwards costs little."""
    def __init__(self, sk, cheap=.12):
        self.sk = sk; P = self.P = sk.points; w = self.w = sk.pt[sk.f]; fn = np.cross(P[w[:, 1]] - P[w[:, 0]], P[w[:, 2]] - P[w[:, 0]]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
        fc = self.fc = P[w].mean(1); self.fn = fn; self.go = defaultdict(list); self.edge = edges_of(w); self.fold = np.zeros(len(P), bool)
        for (a, b), t in self.edge.items():
            if len(t) != 2: continue
            k = np.degrees(np.arccos(np.clip(fn[t[0]] @ fn[t[1]], -1, 1))) * np.sign((fc[t[1]] - fc[t[0]]) @ fn[t[0]]); d = np.linalg.norm(P[a] - P[b]) * (cheap if k > 16 else 1 if k > 0 else 2.5)
            self.go[a].append((b, d)); self.go[b].append((a, d))
            if k > 22: self.fold[[a, b]] = True

    def near(self, at, y=None):
        """The fold's point nearest to a place given as (x, z) from the front (y: not behind it), or as (x, y, z)."""
        if len(at) == 3: d = np.linalg.norm(self.P - np.array(at), axis=1) + ~self.fold * .05
        else: d = np.hypot(self.P[:, 0] - at[0], self.P[:, 2] - at[1]) + (self.P[:, 1] > y) * 9
        return int(np.argmin(d))

    def way(self, a, b):
        dist, back, todo = {a: 0}, {}, [(0, a)]
        while todo:
            d, k = heapq.heappop(todo)
            if k == b: break
            if d > dist[k]: continue
            for q, c in self.go[k]:
                if d + c < dist.get(q, 1e9): dist[q] = d + c; back[q] = k; heapq.heappush(todo, (d + c, q))
        out = [b]
        while out[-1] != a: out.append(back[out[-1]])
        return out[::-1]

    def line(self, places, closed=True, y=-.02):
        q = [self.near(p, y) for p in places]; out = []
        for a, b in zip(q, q[1:] + q[:1] if closed else q[1:]): out += self.way(a, b)[:-1]
        return out + ([] if closed else [q[-1]])

    def inside(self, loops, seed):
        """Triangles reached from `seed` without crossing the lines."""
        wall = set()
        for l, closed in loops: wall |= {(min(a, b), max(a, b)) for a, b in zip(l, l[1:] + (l[:1] if closed else []))}
        near = defaultdict(list)
        for e, t in self.edge.items():
            if e in wall or len(t) != 2: continue
            near[t[0]].append(t[1]); near[t[1]].append(t[0])
        got, todo = {seed}, [seed]
        while todo:
            for k in near[todo.pop()]:
                if k not in got: got.add(k); todo.append(k)
        return got

    def face(self, at, y=0.):
        d = np.hypot(self.fc[:, 0] - at[0], self.fc[:, 2] - at[1]) + (self.fc[:, 1] > y) * 9 + (self.fn[:, 1] > 0) * 9 if len(at) == 2 else np.linalg.norm(self.fc - np.array(at), axis=1); return int(np.argmin(d))
