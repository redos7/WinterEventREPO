"""Shapes of the bar, made by arithmetic: boxes with broken edges, things turned on a lathe, mouldings drawn along a line, arches. Every shape is a soup of triangles with
its own corners; `Soup.done()` gives each corner a normal (smooth where the surface is, sharp at an edge) and joins equal corners again."""
import math
import numpy as np, numba as nb

# What a surface is made of (the same numbers in Mod/BarShaders and look.py).
KINDS = ["walnut", "brass", "velvet", "tile", "stone", "resin", "tin", "paper", "oak", "glass", "steel", "copper", "print", "pane", "lamp", "china", "leather", "iron", "mirror", "fruit", "ice", "snow", "rug", "ember", "neon", "plaster", "brick", "liquid", "timber", "bulb"]
K = {n: i for i, n in enumerate(KINDS)}

def rot(yaw=0., pitch=0., roll=0.):
    """Turns as Unity counts them: yaw from north (z) to east (x)."""
    y, p, r = (math.radians(a) for a in (yaw, pitch, roll)); cy, sy, cp, sp, cr, sr = math.cos(y), math.sin(y), math.cos(p), math.sin(p), math.cos(r), math.sin(r)
    return np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]])

@nb.njit(cache=True)
def _corners(weld, fn, area, crease):
    n = len(fn); first = np.full(weld.max() + 2, 0, np.int64)
    for c in weld.ravel(): first[c + 1] += 1
    first = np.cumsum(first); fill = first.copy(); near = np.empty(n * 3, np.int64)
    for f in range(n):
        for k in range(3): w = weld[f, k]; near[fill[w]] = f; fill[w] += 1
    out = np.empty((n, 3, 3))
    for f in range(n):
        for k in range(3):
            w = weld[f, k]; s = np.zeros(3)
            for q in range(first[w], first[w + 1]):
                g = near[q]
                if fn[f, 0] * fn[g, 0] + fn[f, 1] * fn[g, 1] + fn[f, 2] * fn[g, 2] >= crease: s += fn[g] * area[g]
            l = math.sqrt((s * s).sum()); out[f, k] = s / l if l > 1e-12 else fn[f]
    return out

class Soup:
    """Triangles with, at each corner: place, two numbers along the surface (metres, or places on the printed sheet) and two more for whoever draws it."""
    def __init__(self): self.P, self.U, self.W, self.C, self.M, self.N, self.parts = [], [], [], [], [], [], []
    def tris(self, p, u=None, kind="walnut", tint=(1, 1, 1), extra=(0, 0), crease=38, at=None, turn=None, smooth=True):
        p = np.asarray(p, float).reshape(-1, 3, 3); n = len(p)
        if turn is not None: p = p @ np.asarray(turn).T
        if at is not None: p = p + np.asarray(at, float)
        fn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]); area = np.linalg.norm(fn, axis=1); keep = area > 1e-12; p, fn, area = p[keep], fn[keep], area[keep]; n = len(p)
        if not n: return self
        u = np.zeros((n, 3, 2)) if u is None else np.asarray(u, float).reshape(-1, 3, 2)[keep]; fn = fn / area[:, None]
        _, w = np.unique(np.round(p.reshape(-1, 3) * 2e4).astype(np.int64), axis=0, return_inverse=True)
        self.N.append(_corners(w.reshape(-1, 3).astype(np.int64), fn, area, math.cos(math.radians(crease))) if smooth else np.repeat(fn[:, None], 3, 1))
        e = np.asarray(extra, float); e = np.broadcast_to(e, (n, 3, 2)) if e.ndim == 1 else e.reshape(-1, 3, 2)[keep]; c = np.asarray(tint, float); c = np.broadcast_to(c, (n, 3, 3)) if c.ndim == 1 else c.reshape(-1, 3, 3)[keep]
        self.P.append(p); self.U.append(u); self.W.append(np.array(e)); self.C.append(np.array(c)); self.M.append(np.full(n, K[kind], np.int32)); return self
    def add(self, other, at=(0, 0, 0), turn=None, scale=1.):
        R = np.eye(3) if turn is None else np.asarray(turn)
        for k in range(len(other.P)): self.P.append(other.P[k] * scale @ R.T + np.asarray(at, float)); self.N.append(other.N[k] @ R.T); self.U.append(other.U[k]); self.W.append(other.W[k]); self.C.append(other.C[k]); self.M.append(other.M[k])
        return self
    def arrays(self):
        if not self.P: return np.zeros((0, 3, 3)), np.zeros((0, 3, 3)), np.zeros((0, 3, 2)), np.zeros((0, 3, 2)), np.zeros((0, 3, 3)), np.zeros(0, np.int32)
        return tuple(np.concatenate(a) for a in (self.P, self.N, self.U, self.W, self.C, self.M))
    @property
    def count(self): return sum(len(p) for p in self.P)

    # ---- shapes
    def grid(self, pts, uv, **kw):
        """A cloth of points [rows, columns, 3] and their places on the surface; seen from the side where columns x rows points."""
        a = np.asarray(pts, float); q = np.asarray(uv, float); f = lambda m: np.stack([np.stack([m[:-1, :-1], m[:-1, 1:], m[1:, 1:]], 2), np.stack([m[:-1, :-1], m[1:, 1:], m[1:, :-1]], 2)], 2).reshape(-1, 3, m.shape[2])
        return self.tris(f(a), f(q), **kw)
    def flat(self, o, x, y, nx=1, ny=1, uv=None, step=None, **kw):
        """A flat piece from corner `o` along x and y; seen from x cross y. `step`: no field larger than this (light is kept at the corners)."""
        o, x, y = (np.asarray(v, float) for v in (o, x, y)); lx, ly = np.linalg.norm(x), np.linalg.norm(y)
        if step: nx, ny = max(1, math.ceil(lx / step)), max(1, math.ceil(ly / step))
        i, j = np.meshgrid(np.linspace(0, 1, nx + 1), np.linspace(0, 1, ny + 1)); u0, v0, u1, v1 = uv if uv is not None else (0, 0, lx, ly)
        if kw.get("kind") == "print": u0, u1 = u1, u0            # (x up into the room: whoever looks at it has x running to his left)
        return self.grid(o + i[..., None] * x + j[..., None] * y, np.stack([u0 + (u1 - u0) * i, v0 + (v1 - v0) * j], -1), **kw)
    def box(self, at, size, edge=.004, turn=None, step=None, grain=None, skip="", **kw):
        """A box round `at`, its edges broken. `grain`: the axis the wood's fibres run along (the longest if not said). `skip`: sides nobody sees, of "xXyYzZ"."""
        h = np.asarray(size, float) / 2; e = min(edge, *(h * .49)); g = int(np.argmax(h)) if grain is None else grain; R = np.eye(3) if turn is None else np.asarray(turn); at = np.asarray(at, float)
        for ax in range(3):
            b, c = (ax + 1) % 3, (ax + 2) % 3
            for s in (-1, 1):
                if "xyz"[ax] in skip and s < 0 or "XYZ"[ax] in skip and s > 0: continue
                X, Y = np.zeros(3), np.zeros(3); hb, hc = h[b] - e, h[c] - e; X[b] = 2 * hb; Y[c] = 2 * hc; o = np.zeros(3); o[ax] = s * h[ax]; o[b] = -hb; o[c] = -hc; nx = max(1, math.ceil(2 * hb / step)) if step else 1; ny = max(1, math.ceil(2 * hc / step)) if step else 1
                along = b == g or (g == ax and h[b] >= h[c]); q = (0, 0, 2 * hb, 2 * hc); i, j = np.meshgrid(np.linspace(0, 1, nx + 1), np.linspace(0, 1, ny + 1)); P = o + i[..., None] * X + j[..., None] * Y; U = np.stack([i * q[2], j * q[3]], -1) + at[g] * .37
                if not along: U = U[..., ::-1]
                if s < 0: P, U = P[:, ::-1], U[:, ::-1]
                self.grid(P, U, at=at, turn=R, **kw)
                if e > 0:
                    # Half of each edge belongs to each side: no gap, and both catch the light.
                    for other, ho, along_ax, hl in ((b, hb, c, hc), (c, hc, b, hb)):
                        for so in (-1, 1):
                            if ax > other: continue
                            if "xyz"[other] in skip and so < 0 or "XYZ"[other] in skip and so > 0: continue
                            q0, q1, q2, q3 = (np.zeros(3) for _ in range(4))
                            for v, l in ((q0, -hl), (q1, hl)): v[ax] = s * h[ax]; v[other] = so * ho; v[along_ax] = l
                            for v, l in ((q2, hl), (q3, -hl)): v[ax] = s * (h[ax] - e); v[other] = so * h[other]; v[along_ax] = l
                            n = np.cross(q1 - q0, q3 - q0); out = np.zeros(3); out[ax] = s; out[other] = so
                            if n @ out < 0: q0, q1, q2, q3 = q1, q0, q3, q2
                            uv = [[0, 0], [2 * hl, 0], [2 * hl, e], [0, e]]; self.tris([[q0, q1, q2], [q0, q2, q3]], [[uv[0], uv[1], uv[2]], [uv[0], uv[2], uv[3]]], at=at, turn=R, **kw)
        return self
    def lathe(self, line, n=24, at=(0, 0, 0), turn=None, a0=0., a1=360., uv=None, swirl=0., **kw):
        """Turned: (radius, height) from below upwards. uv: None for metres, (u0, v0, u1, v1) for a place on the sheet."""
        L = np.asarray(line, float); m = len(L); a = np.radians(np.linspace(a0, a1, n + 1)); run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]); P = np.stack([np.outer(L[:, 0], np.sin(a)), np.repeat(L[:, 1:2], n + 1, 1), np.outer(L[:, 0], np.cos(a))], -1)
        if uv is None: big = max(L[:, 0].max(), 1e-4); U = np.stack([np.repeat(run[:, None], n + 1, 1), np.repeat((a * big)[None], m, 0)], -1)
        else: t = (L[:, 1] - L[0, 1]) / max(1e-9, L[-1, 1] - L[0, 1]); U = np.stack([np.repeat(np.linspace(uv[0], uv[2], n + 1)[None], m, 0), np.repeat((uv[1] + (uv[3] - uv[1]) * t)[:, None], n + 1, 1)], -1)
        # (columns go round from north to east; seen from outside the rows rise)
        return self.grid(P, U, at=at, turn=turn, **kw)
    def tube(self, path, r, n=10, closed=False, caps=True, radii=None, **kw):
        """A round rod along points."""
        p = np.asarray(path, float); m = len(p); d = np.roll(p, -1, 0) - np.roll(p, 1, 0) if closed else np.gradient(p, axis=0); d /= np.linalg.norm(d, axis=1)[:, None] + 1e-12; x = np.cross(d[0], [0, 1, 0]); x = np.cross(d[0], [1, 0, 0]) if np.linalg.norm(x) < .1 else x; x /= np.linalg.norm(x); X = []
        for k in range(m): x = x - d[k] * (x @ d[k]); x /= np.linalg.norm(x) + 1e-12; X.append(x)
        X = np.array(X); Y = np.cross(d, X); R = np.full(m, r) if radii is None else np.asarray(radii, float); idx = np.arange(m + 1) % m if closed else np.arange(m); run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p[idx], axis=0), axis=1))]); a = np.linspace(0, 2 * np.pi, n + 1)
        if closed: # what the frame has turned by when it comes home is spread along the way
            e = math.atan2(X[0] @ (Y[-1] - d[0] * (Y[-1] @ d[0])), X[0] @ (X[-1] - d[0] * (X[-1] @ d[0]))); w = run[:-1] / run[-1] * e; X, Y = X * np.cos(w)[:, None] + Y * np.sin(w)[:, None], Y * np.cos(w)[:, None] - X * np.sin(w)[:, None]
        G = p[idx][:, None] + R[idx][:, None, None] * (np.cos(a)[None, :, None] * X[idx][:, None] + np.sin(a)[None, :, None] * Y[idx][:, None]); U = np.stack([np.repeat(run[:, None], n + 1, 1), np.repeat((a * r)[None], len(idx), 0)], -1); self.grid(G, U, **kw)
        if caps and not closed:
            for k, s in ((0, 1), (m - 1, -1)):
                c = G[k, ::s]; self.tris(np.stack([np.repeat(p[k][None], n, 0), c[1:], c[:-1]], 1), np.zeros((n, 3, 2)), **kw)
        return self
    def draw(self, line, path, closed=False, up=(0, 1, 0), caps=True, uv_across=True, **kw):
        """A moulding: `line` = its outline [(out, up), ...] (counted so that its face is seen from the right of the way), drawn along `path` with mitred corners."""
        p = np.asarray(path, float); L = np.asarray(line, float); m = len(p); up = np.asarray(up, float); seg = (np.roll(p, -1, 0) - p) if closed else np.diff(p, axis=0); seg /= np.linalg.norm(seg, axis=1)[:, None]; side = np.cross(seg, up); side /= np.linalg.norm(side, axis=1)[:, None]; S = []
        for k in range(m):
            a = side[k - 1] if closed or k > 0 else side[0]; b = side[k] if closed or k < m - 1 else side[-1]; s = a + b; l = s @ s; S.append(s * 2 / l if l > 1e-6 else a)
        S = -np.array(S); idx = np.arange(m + 1) % m if closed else np.arange(m); run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p[idx], axis=0), axis=1))]); wide = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))])
        G = p[idx][:, None] + L[None, :, 0, None] * S[idx][:, None] + L[None, :, 1, None] * up; U = np.stack([np.repeat(run[:, None], len(L), 1), np.repeat(wide[None], len(idx), 0)], -1); self.grid(G, U, **kw)
        if caps and not closed:
            for k, s in ((0, -1), (len(idx) - 1, 1)): c = G[k]; self.fan(c if s > 0 else c[::-1], **kw)
        return self
    def fan(self, ring, uv=None, **kw):
        """A flat outline filled (any simple one: cut by ears)."""
        r = np.asarray(ring, float); t = ears(r); u = r[:, [0, 2]] if uv is None else np.asarray(uv, float); return self.tris(r[t], u[t], **kw)
    def slab(self, outline, thick, at=(0, 0, 0), turn=None, holes=(), edge=0., rim=True, back=True, uv=None, **kw):
        """An outline in x and y (counted against the clock as one looks along -z at it), `thick` deep towards -z, its front at z = 0."""
        ccw = lambda a: a if area2(a) > 0 else a[::-1]; o = ccw(np.asarray(outline, float)); rings = [o] + [ccw(np.asarray(h, float))[::-1] for h in holes]; flat = bridge(o, rings[1:]); t = ears(np.c_[flat, np.zeros(len(flat))], axis=2); U = flat if uv is None else np.stack([uv[0] + (flat[:, 0] - o[:, 0].min()) / np.ptp(o[:, 0]) * (uv[2] - uv[0]), uv[1] + (flat[:, 1] - o[:, 1].min()) / np.ptp(o[:, 1]) * (uv[3] - uv[1])], -1)
        f = np.c_[flat, np.zeros(len(flat))]; self.tris(f[t], U[t], at=at, turn=turn, **kw)
        if back: b = np.c_[flat, np.full(len(flat), -thick)]; self.tris(b[t][:, ::-1], U[t][:, ::-1], at=at, turn=turn, **kw)
        if rim:
            for q, ring in enumerate(rings):
                c = np.r_[ring, ring[:1]]; run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]); G = np.stack([np.c_[c, np.full(len(c), -thick)], np.c_[c, np.zeros(len(c))]]); V = np.stack([np.stack([run, np.zeros(len(c))], -1), np.stack([run, np.full(len(c), thick)], -1)]); self.grid(G, V, at=at, turn=turn, **kw)
        return self

def area2(p): return .5 * float(np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]))
def bridge(outer, holes):
    o = np.asarray(outer, float); o = o if area2(o) > 0 else o[::-1]
    for h in sorted((np.asarray(h, float) for h in holes), key=lambda h: -h[:, 0].max()):
        h = h if area2(h) < 0 else h[::-1]; k = int(np.argmax(h[:, 0])); d = np.linalg.norm(o - h[k], axis=1); d[o[:, 0] < h[k, 0]] += 1e3; j = int(np.argmin(d)); o = np.concatenate([o[:j + 1], h[k:], h[:k + 1], o[j:]])
    return o
def ears(ring, axis=None):
    r = np.asarray(ring, float); n = np.zeros(3)
    for a, b in zip(r, np.roll(r, -1, 0)): n += np.cross(a, b)
    ax = int(np.argmax(np.abs(n))) if axis is None else axis; q = np.delete(r, ax, 1) * ([1, 1] if ax != 1 else [-1, 1]); s = 1 if (n[ax] if axis is None else 1) > 0 else -1; q = q * [s, 1]; return _ears(q)
@nb.njit(cache=True)
def _ears(q):
    n = len(q); idx = list(range(n)); out = []; spin = 0; k = 0
    while len(idx) > 3 and spin < 2 * len(idx) + 4:
        m = len(idx); i, j, l = idx[(k - 1) % m], idx[k % m], idx[(k + 1) % m]; a, b, c = q[i], q[j], q[l]; cr = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]); ok = cr > 1e-14
        if ok:
            for w in idx:
                if w == i or w == j or w == l: continue
                p = q[w]
                if (abs(p[0] - a[0]) + abs(p[1] - a[1]) < 1e-9) or (abs(p[0] - b[0]) + abs(p[1] - b[1]) < 1e-9) or (abs(p[0] - c[0]) + abs(p[1] - c[1]) < 1e-9): continue
                d1 = (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]); d2 = (c[0] - b[0]) * (p[1] - b[1]) - (c[1] - b[1]) * (p[0] - b[0]); d3 = (a[0] - c[0]) * (p[1] - c[1]) - (a[1] - c[1]) * (p[0] - c[0])
                if d1 >= -1e-12 and d2 >= -1e-12 and d3 >= -1e-12: ok = False; break
        if ok or abs(cr) <= 1e-14:
            if ok: out.append((i, j, l))
            idx.pop(k % m); spin = 0; k = k % len(idx)
        else: k = (k + 1) % m; spin += 1
    if len(idx) == 3: out.append((idx[0], idx[1], idx[2]))
    return np.array(out, dtype=np.int64)

def arc(cx, cy, r, a0, a1, n): a = np.radians(np.linspace(a0, a1, n + 1)); return np.stack([cx + r * np.cos(a), cy + r * np.sin(a)], -1)
def arch(half, foot, spring, rise=None, n=18):
    """The outline of an arched opening, against the clock: down left, along the foot, up right, over the arch."""
    rise = half if rise is None else rise; a = np.radians(np.linspace(0, 180, n + 1)); top = np.stack([half * np.cos(a), spring + rise * np.sin(a)], -1); return np.r_[[[-half, foot], [half, foot]], top]
def grow(line, d):
    """An outline moved outwards by `d` (inwards if less than nothing), its corners mitred."""
    p = np.asarray(line, float); p = p if area2(p) > 0 else p[::-1]; e = np.roll(p, -1, 0) - p; e /= np.linalg.norm(e, axis=1)[:, None] + 1e-12; n = np.stack([e[:, 1], -e[:, 0]], -1); m = n + np.roll(n, 1, 0); return p + m * (2 * d / np.maximum((m * m).sum(1), .3))[:, None]
def smooth(points, n=8, closed=False):
    """A soft line through points (Catmull and Rom)."""
    p = np.asarray(points, float); q = np.r_[p[-1:], p, p[:2]] if closed else np.r_[2 * p[:1] - p[1:2], p, 2 * p[-1:] - p[-2:-1]]; out = []; t = np.linspace(0, 1, n, endpoint=False)[:, None]
    for k in range(len(q) - 3): a, b, c, d = q[k:k + 4]; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    if not closed: out.append(p[-1:])
    return np.concatenate(out)
