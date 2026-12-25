"""A small cloth solver for sheets that are grids (position based, small steps, coarse first and then finer). numpy only; a minute, one core.
Frame of the game: x right, y up, z forward, metres."""
import numpy as np


def up2(P):
    """Twice as fine, smoothly (cubic midpoints)."""
    def mid(Q):
        a = np.concatenate((2 * Q[:1] - Q[1:2], Q, 2 * Q[-1:] - Q[-2:-1]))
        m = (-a[:-3] + 9 * a[1:-2] + 9 * a[2:-1] - a[3:]) / 16
        out = np.empty((2 * len(Q) - 1,) + Q.shape[1:]); out[::2] = Q; out[1::2] = m
        return out
    return mid(mid(P).swapaxes(0, 1)).swapaxes(0, 1)


class Sheet:
    """P, rest: M x N x 3 and the lengths the cloth wants. pin: M x N, 1 held."""

    def __init__(s, P, along, across, pin, bend=.12, shear=.35, damp=.985, thick=.012):
        s.P = P.copy(); s.V = np.zeros_like(P); s.la, s.lc = along, across       # M-1 x N, M x N-1
        s.w = 1. - np.clip(pin, 0, 1); s.goal = P.copy(); s.bend, s.shear, s.damp, s.thick = bend, shear, damp, thick
        s.dg = np.sqrt(((along[:, :-1] + along[:, 1:]) / 2) ** 2 + ((across[:-1] + across[1:]) / 2) ** 2)

    def _pair(s, i, j, L, k, only=0):
        P, w = s.P, s.w
        d = P[j] - P[i]; l = np.sqrt((d * d).sum(-1)) + 1e-9
        wi, wj = w[i], w[j]; g = l - L
        if only: g = np.maximum(g, 0) if only > 0 else np.minimum(g, 0)
        c = (k * g / (l * np.maximum(wi + wj, 1e-6)))[..., None] * d
        P[i] += c * wi[..., None]; P[j] -= c * wj[..., None]

    def relax(s, n):
        S = np.s_
        for _ in range(n):
            for o in (0, 1):
                e = (s.P.shape[0] - 1 - o + 1) // 2
                i = np.arange(o, s.P.shape[0] - 1, 2); s._pair(i, i + 1, s.la[i], 1.)
                j = np.arange(o, s.P.shape[1] - 1, 2); s._pair((S[:], j), (S[:], j + 1), s.lc[:, j], 1.)
            for o in (0, 1):
                i = np.arange(o, s.P.shape[0] - 1, 2)[:, None]; j = np.arange(0, s.P.shape[1] - 1)[None]
                for q in (0, 1):
                    jj = j[:, q::2]
                    s._pair((i, jj), (i + 1, jj + 1), s.dg[i, jj], s.shear); s._pair((i, jj + 1), (i + 1, jj), s.dg[i, jj], s.shear)
            if s.bend > 0:
                for o in range(4):
                    if o >= s.P.shape[0] - 2: break
                    i = np.arange(o, s.P.shape[0] - 2, 4); s._pair(i, i + 2, s.la[i] + s.la[i + 1], s.bend)
                    j = np.arange(o, s.P.shape[1] - 2, 4); s._pair((S[:], j), (S[:], j + 2), s.lc[:, j] + s.lc[:, j + 1], s.bend)

    def step(s, h, collide, n=3, gravity=9.8, wind=None):
        old = s.P.copy(); f = s.w[..., None] > 0
        s.V[..., 1] -= gravity * h
        if wind is not None: s.V += wind * h
        s.V *= s.damp
        s.P += np.where(f, s.V * h, 0)
        s.P = np.where(s.w[..., None] <= 0, s.goal, s.P)
        s.relax(n); collide(s.P, old, s.thick, s.w)
        s.V = np.clip((s.P - old) / h, -4, 4)

    def finer(s):
        P = up2(s.P); r = lambda a: up2(a[..., None])[..., 0]
        M, N = P.shape[:2]
        la = np.repeat(s.la, 2, 0) / 2; la = r2(la, 1); lc = np.repeat(s.lc, 2, 1) / 2; lc = r2(lc, 0)
        pin = np.zeros((M, N)); q = 1 - s.w
        pin[::2, ::2] = q; pin[1::2, ::2] = np.minimum(q[:-1], q[1:]); pin[::2, 1::2] = np.minimum(q[:, :-1], q[:, 1:]); pin[1::2, 1::2] = np.minimum(pin[1::2, :-1:2], pin[1::2, 2::2])
        t = Sheet(P, la, lc, pin, s.bend, s.shear, s.damp, s.thick); return t


def r2(a, ax):
    a = np.moveaxis(a, ax, 0); o = np.empty((2 * len(a) - 1,) + a.shape[1:]); o[::2] = a; o[1::2] = (a[:-1] + a[1:]) / 2
    return np.moveaxis(o, 0, ax)


def robot(P, old, off, w, body=True, floor=True, legs=((-.129, .118, .100), (.129, .118, .100)), belly=None):
    """Trunk, two legs with their shoes, the floor. Friction where it touches."""
    free = w > 0
    def out(D, r, on, to):
        l = np.sqrt((D * D).sum(-1)) + 1e-9; hit = on & (l < r) & free
        P[hit] = to(hit, D, l)
        return hit
    y = P[..., 1]
    if body:
        # a barrel: .294 at the hips, round below
        R = np.where(y > .72, .294, np.sqrt(np.maximum(.294 ** 2 - np.clip(.72 - y, 0, .29) ** 2 * 1.05, 0))) if belly is None else belly(y)
        d = np.sqrt(P[..., 0] ** 2 + P[..., 2] ** 2) + 1e-9
        hit = (d < R + off) & (y > .43) & (y < 1.24) & free
        k = ((R + off) / d)[hit]; P[..., 0][hit] *= k; P[..., 2][hit] *= k
        P[hit] = P[hit] * .75 + (old[hit] * .25 if True else 0)
    for x, r, foot in legs:
        dx, dz = P[..., 0] - x, P[..., 2]
        r_ = r + .012 * np.clip((y - .3) / .3, 0, 1)
        d = np.sqrt(dx * dx + dz * dz) + 1e-9; hit = (d < r_ + off) & (y < .62) & free
        k = ((r_ + off) / d)[hit]; P[..., 0][hit] = x + dx[hit] * k; P[..., 2][hit] = dz[hit] * k
        q = np.stack(((P[..., 0] - x) / .105, (y - .02) / .11, (P[..., 2] - .055) / .165), -1); l = np.sqrt((q * q).sum(-1)) + 1e-9; hit = (l < 1.08) & free
        P[hit] = np.stack((x + q[hit][:, 0] / l[hit] * 1.08 * .105, .02 + q[hit][:, 1] / l[hit] * 1.08 * .11, .055 + q[hit][:, 2] / l[hit] * 1.08 * .165), -1)
    if floor:
        hit = (P[..., 1] < off * .5) & free
        P[..., 1][hit] = off * .5
        P[..., 0][hit] = old[..., 0][hit] * .82 + P[..., 0][hit] * .18; P[..., 2][hit] = old[..., 2][hit] * .82 + P[..., 2][hit] * .18


def settle(s, collide, seconds, h=1 / 240, n=3, log='', goal=None, gravity=9.8):
    m = int(seconds / h)
    for i in range(m):
        if goal: s.goal = goal(i / m)
        s.step(h, collide, n, gravity)
    if log: print(log, 'pace', round(float(np.sqrt((s.V ** 2).sum(-1)).mean()), 4), 'stretch', round(float((np.sqrt((np.diff(s.P, axis=0) ** 2).sum(-1)) / s.la).mean()), 3), flush=True)
    return s
