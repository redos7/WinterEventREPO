"""Rays through the bar: a tree of boxes over its triangles, the light of its lamps at every corner (straight, then thrown back twice by walls and wood), one core only."""
import math
import numpy as np, numba as nb
F = np.float32

@nb.njit(cache=True)
def _build(lo, hi, leaf=4):
    n = len(lo); order = np.arange(n); mid = (lo + hi) * .5; bmin = np.empty((2 * n + 1, 3), F); bmax = np.empty((2 * n + 1, 3), F); link = np.zeros((2 * n + 1, 2), np.int32); nodes = 1; stack = [(0, 0, n)]; B = 12
    while stack:
        k, a, b = stack.pop(); l = np.full(3, 1e30); h = np.full(3, -1e30); cl = np.full(3, 1e30); ch = np.full(3, -1e30)
        for i in range(a, b):
            t = order[i]
            for q in range(3): l[q] = min(l[q], lo[t, q]); h[q] = max(h[q], hi[t, q]); cl[q] = min(cl[q], mid[t, q]); ch[q] = max(ch[q], mid[t, q])
        for q in range(3): bmin[k, q] = l[q] - 1e-5; bmax[k, q] = h[q] + 1e-5
        if b - a <= leaf: link[k, 0] = a; link[k, 1] = b - a; continue
        best = 1e30; bax = -1; bcut = 0
        for ax in range(3):
            if ch[ax] - cl[ax] < 1e-6: continue
            s = B / (ch[ax] - cl[ax]); cnt = np.zeros(B, np.int64); bl = np.full((B, 3), 1e30); bh = np.full((B, 3), -1e30)
            for i in range(a, b):
                t = order[i]; j = min(B - 1, int((mid[t, ax] - cl[ax]) * s)); cnt[j] += 1
                for q in range(3): bl[j, q] = min(bl[j, q], lo[t, q]); bh[j, q] = max(bh[j, q], hi[t, q])
            ra = np.zeros(B); rc = np.zeros(B, np.int64); x = np.full(3, 1e30); y = np.full(3, -1e30); c = 0
            for j in range(B - 1, 0, -1):
                c += cnt[j]
                for q in range(3): x[q] = min(x[q], bl[j, q]); y[q] = max(y[q], bh[j, q])
                d = np.maximum(y - x, 0); ra[j] = d[0] * d[1] + d[1] * d[2] + d[2] * d[0]; rc[j] = c
            x = np.full(3, 1e30); y = np.full(3, -1e30); c = 0
            for j in range(B - 1):
                c += cnt[j]
                for q in range(3): x[q] = min(x[q], bl[j, q]); y[q] = max(y[q], bh[j, q])
                if c == 0 or rc[j + 1] == 0: continue
                d = np.maximum(y - x, 0); cost = (d[0] * d[1] + d[1] * d[2] + d[2] * d[0]) * c + ra[j + 1] * rc[j + 1]
                if cost < best: best = cost; bax = ax; bcut = j
        if bax < 0: m = (a + b) // 2
        else:
            s = B / (ch[bax] - cl[bax]); i, j = a, b - 1
            while i <= j:
                if min(B - 1, int((mid[order[i], bax] - cl[bax]) * s)) <= bcut: i += 1
                else: order[i], order[j] = order[j], order[i]; j -= 1
            m = i
            if m == a or m == b: m = (a + b) // 2
        link[k, 0] = nodes; link[k, 1] = 0; stack.append((nodes, a, m)); stack.append((nodes + 1, m, b)); nodes += 2
    return bmin[:nodes].copy(), bmax[:nodes].copy(), link[:nodes].copy(), order

class Scene:
    def __init__(self, P, solid=None):
        """`solid`: which triangles stop light (glass, panes and what shines do not)."""
        P = np.asarray(P, np.float64); self.lo, self.hi, self.link, self.order = _build(P.min(1), P.max(1)); Q = P[self.order].astype(F); self.v0, self.e1, self.e2 = Q[:, 0].copy(), (Q[:, 1] - Q[:, 0]).copy(), (Q[:, 2] - Q[:, 0]).copy(); self.solid = np.ones(len(P), np.uint8) if solid is None else np.asarray(solid, np.uint8)[self.order]
    @property
    def pack(self): return self.lo, self.hi, self.link, self.v0, self.e1, self.e2, self.solid

@nb.njit(cache=True, fastmath=True, inline="always")
def _tri(v0, e1, e2, k, o, d, tmax):
    px = d[1] * e2[k, 2] - d[2] * e2[k, 1]; py = d[2] * e2[k, 0] - d[0] * e2[k, 2]; pz = d[0] * e2[k, 1] - d[1] * e2[k, 0]; det = e1[k, 0] * px + e1[k, 1] * py + e1[k, 2] * pz
    if abs(det) < 1e-14: return -1., 0., 0.
    inv = 1. / det; tx = o[0] - v0[k, 0]; ty = o[1] - v0[k, 1]; tz = o[2] - v0[k, 2]; u = (tx * px + ty * py + tz * pz) * inv
    if u < -1e-6 or u > 1.000001: return -1., 0., 0.
    qx = ty * e1[k, 2] - tz * e1[k, 1]; qy = tz * e1[k, 0] - tx * e1[k, 2]; qz = tx * e1[k, 1] - ty * e1[k, 0]; v = (d[0] * qx + d[1] * qy + d[2] * qz) * inv
    if v < -1e-6 or u + v > 1.000001: return -1., 0., 0.
    t = (e2[k, 0] * qx + e2[k, 1] * qy + e2[k, 2] * qz) * inv; return (t, u, v) if 0 < t < tmax else (-1., 0., 0.)

@nb.njit(cache=True, fastmath=True)
def hit(pack, o, d, tmax, only_solid):
    """The nearest triangle (number in the tree's own order), how far, and where on it; -1 for none. `only_solid`: the first that stops light is enough."""
    lo, hi, link, v0, e1, e2, solid = pack; stack = np.empty(64, np.int32); n = 1; stack[0] = 0; best = -1; bt = tmax; bu = 0.; bv = 0.; ix = 1. / (d[0] if abs(d[0]) > 1e-12 else 1e-12); iy = 1. / (d[1] if abs(d[1]) > 1e-12 else 1e-12); iz = 1. / (d[2] if abs(d[2]) > 1e-12 else 1e-12)
    while n > 0:
        n -= 1; k = stack[n]; a = (lo[k, 0] - o[0]) * ix; b = (hi[k, 0] - o[0]) * ix; t0 = min(a, b); t1 = max(a, b); a = (lo[k, 1] - o[1]) * iy; b = (hi[k, 1] - o[1]) * iy; t0 = max(t0, min(a, b)); t1 = min(t1, max(a, b)); a = (lo[k, 2] - o[2]) * iz; b = (hi[k, 2] - o[2]) * iz; t0 = max(t0, min(a, b)); t1 = min(t1, max(a, b))
        if t1 < max(t0, 0.) or t0 > bt: continue
        if link[k, 1] > 0:
            for q in range(link[k, 0], link[k, 0] + link[k, 1]):
                if only_solid and not solid[q]: continue
                t, u, v = _tri(v0, e1, e2, q, o, d, bt)
                if t > 0:
                    if only_solid: return q, t, u, v
                    best = q; bt = t; bu = u; bv = v
        else:
            c = link[k, 0]; near, far = c, c + 1; m0 = (lo[c, 0] + hi[c, 0] - 2 * o[0]) * d[0] + (lo[c, 1] + hi[c, 1] - 2 * o[1]) * d[1] + (lo[c, 2] + hi[c, 2] - 2 * o[2]) * d[2]; m1 = (lo[far, 0] + hi[far, 0] - 2 * o[0]) * d[0] + (lo[far, 1] + hi[far, 1] - 2 * o[1]) * d[1] + (lo[far, 2] + hi[far, 2] - 2 * o[2]) * d[2]
            if m0 > m1: near, far = far, near
            stack[n] = far; stack[n + 1] = near; n += 2
    return best, bt, bu, bv

# A lamp for the bake: x y z, colour r g b (its strength in it), how large, kind (0 all round, 1 downwards out of a shade, 2 from a wall, 3 fire), then for a sheet of light its two half sides
@nb.njit(cache=True, fastmath=True)
def lamp_at(L, k, p, n, pack, seed, shadows):
    """What lamp k gives a surface at p facing n (red, green and blue alike: a share of the lamp's colour)."""
    if int(L[k, 7]) == 5:   # the moon, for stills only: in the game it is a light of its own
        c = L[k, 8] * n[0] + L[k, 9] * n[1] + L[k, 10] * n[2]
        if c <= 0: return 0.
        o = np.empty(3); d = np.empty(3)
        for q in range(3): o[q] = p[q] + n[q] * .01; d[q] = L[k, 8 + q]
        return c if shadows == 0 or hit(pack, o, d, 80., True)[0] < 0 else 0.
    dx = L[k, 0] - p[0]; dy = L[k, 1] - p[1]; dz = L[k, 2] - p[2]; kind = int(L[k, 7]); r2 = dx * dx + dy * dy + dz * dz; r = math.sqrt(r2) + 1e-9; share = 1.
    if kind == 1:
        c = dy / r; s = min(1., max(0., (c - .30) / .42)); share = .07 + .93 * s * s * (3 - 2 * s)
    elif kind == 3: share = .55 + .45 * min(1., max(0., -dz / r * -1. + .3))
    elif kind == 4:
        # A lit sheet (the wall behind the bottles, a window): it faces along (L8, L9, L10).
        c = -(dx * L[k, 8] + dy * L[k, 9] + dz * L[k, 10]) / r
        if c <= 0: return 0.
        share = c
    cosn = (dx * n[0] + dy * n[1] + dz * n[2]) / r; soft = L[k, 6] / r; cosn = (cosn + soft * .5) / (1 + soft * .5)
    if cosn <= 0: return 0.
    g = share * cosn / (r2 + L[k, 6] * L[k, 6])
    if g * max(L[k, 3], L[k, 4], L[k, 5]) < 2e-4 or shadows == 0: return g if shadows == 0 else 0.
    clear = 0; o = np.empty(3); d = np.empty(3); o[0] = p[0] + n[0] * .004; o[1] = p[1] + n[1] * .004; o[2] = p[2] + n[2] * .004
    for s in range(shadows):
        a = 2.399963 * s + seed; q = L[k, 6] * math.sqrt((s + .5) / shadows); w = (s * .618034 + seed * .37) % 1. * 2 - 1
        if kind == 4: tx = L[k, 0] + (math.cos(a) * .9) * L[k, 11] * math.sqrt((s + .5) / shadows) * (1 if abs(L[k, 10]) > .5 else 0); ty = L[k, 1] + math.sin(a) * .9 * L[k, 12] * math.sqrt((s + .5) / shadows); tz = L[k, 2] + (math.cos(a) * .9) * L[k, 11] * math.sqrt((s + .5) / shadows) * (1 if abs(L[k, 8]) > .5 else 0)
        else: tx = L[k, 0] + q * math.cos(a); ty = L[k, 1] + q * w; tz = L[k, 2] + q * math.sin(a)
        d[0] = tx - o[0]; d[1] = ty - o[1]; d[2] = tz - o[2]; far = math.sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]); d /= far
        if hit(pack, o, d, far - max(.02, L[k, 6] * .9 if kind != 4 else .03), True)[0] < 0: clear += 1
    return g * clear / shadows

@nb.njit(cache=True, fastmath=True)
def straight(P, N, L, pack, shadows):
    out = np.zeros((len(P), 3), F)
    for i in range(len(P)):
        for k in range(len(L)):
            g = lamp_at(L, k, P[i], N[i], pack, (i * .754877) % 1. * 6.2831, shadows)
            if g > 0:
                for q in range(3): out[i, q] += g * L[k, 3 + q]
    return out

@nb.njit(cache=True, fastmath=True)
def thrown(P, N, pack, light, tint, glow, rays, reach, sky):
    """What walls, wood and lit things throw back at every corner: light[tri, corner, 3], tint and glow by triangle (in the tree's order). Also how open each corner is."""
    out = np.zeros((len(P), 4), F); d = np.empty(3); o = np.empty(3)
    for i in range(len(P)):
        n = P[i] * 0 + N[i]; a = np.zeros(3); a[0 if abs(n[0]) < .8 else 1] = 1; x = np.cross(a, n); x /= math.sqrt((x * x).sum()); y = np.cross(n, x); spin = (i * .618034) % 1. * 6.2831 * .25; opened = 0.; o[0] = P[i, 0] + n[0] * .006; o[1] = P[i, 1] + n[1] * .006; o[2] = P[i, 2] + n[2] * .006; s0 = s1 = s2 = 0.
        for r in range(rays):
            u = (r + .5) / rays; f = 2.399963 * r + spin; q = math.sqrt(u); c = math.sqrt(1 - u); a0 = q * math.cos(f); a1 = q * math.sin(f)
            for j in range(3): d[j] = x[j] * a0 + y[j] * a1 + n[j] * c
            k, t, b, v = hit(pack, o, d, 40., False)
            if k < 0: s0 += sky[0]; s1 += sky[1]; s2 += sky[2]; opened += 1; continue
            opened += min(1., t / reach); w = 1 - b - v; back = pack[4][k, 1] * pack[5][k, 2] - pack[4][k, 2] * pack[5][k, 1]; back = back * d[0] + (pack[4][k, 2] * pack[5][k, 0] - pack[4][k, 0] * pack[5][k, 2]) * d[1] + (pack[4][k, 0] * pack[5][k, 1] - pack[4][k, 1] * pack[5][k, 0]) * d[2]
            if back > 0: continue
            s0 += tint[k, 0] * (light[k, 0, 0] * w + light[k, 1, 0] * b + light[k, 2, 0] * v) + glow[k, 0]; s1 += tint[k, 1] * (light[k, 0, 1] * w + light[k, 1, 1] * b + light[k, 2, 1] * v) + glow[k, 1]; s2 += tint[k, 2] * (light[k, 0, 2] * w + light[k, 1, 2] * b + light[k, 2, 2] * v) + glow[k, 2]
        out[i, 0] = s0 / rays; out[i, 1] = s1 / rays; out[i, 2] = s2 / rays; out[i, 3] = opened / rays
    return out
