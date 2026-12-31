#!/usr/bin/env python3
"""The fourteen blown figures of the great tree, out of one drawing (sheet.png, our own prompt, gpt-image-2).

    python3 Authoring/GreatTree/toys/toys.py SHEET.png [--out Mod/GreatTree] [--keep work/toys.npz]      (numpy, scipy, pillow)

Such figures are blown into a mould of two halves; so are these: every one is cut out along its outline and its outline filled with air (Poisson: a
round outline gives a ball, a long one a tube), the dark lines of the drawing are the creases, its light and dark a fine relief. Balls and icicle are
turned bodies with the picture wrapped round them. Cap and loop are turned, too. Written: toys.bin (two finenesses), toys.jpg (the paint, 2048 x 1024),
toys-n.jpg (red, green: slopes of the fine relief; blue: what glows from within)."""
import argparse, struct
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage as nd, sparse
from scipy.sparse.linalg import spsolve
from scipy.spatial import Delaunay, cKDTree
from scipy.interpolate import LinearNDInterpolator

ap = argparse.ArgumentParser(); ap.add_argument("sheet"); ap.add_argument("--out", default=str(Path(__file__).resolve().parents[3] / "Mod/GreatTree")); ap.add_argument("--keep"); args = ap.parse_args()
UNIT, S, WIDE, TALL, PAD = 340., 1.12, 2048, 1024, 7
# name, cap from and to (pixels under the drawing's top), its half width, then the mould: how deep, how flat (share of the greatest height where it levels off), creases, fine relief, points near and far
KINDS = [("train", 30, 59, 25, .74, 0, .55, 1.0, 165, 34), ("fox", 31, 60, 25, .80, 0, .9, .8, 140, 30), ("nutcracker", 28, 54, 24, .92, 0, .5, 1.0, 150, 34), ("moon", 28, 53, 24, .74, 0, .35, 1.1, 120, 28), ("robot", 32, 62, 25, .92, 0, .6, .8, 140, 32), ("clock", 27, 46, 21, .50, .30, 0, .5, 130, 34), ("microphone", 24, 47, 21, .95, 0, .5, 1.1, 135, 32),
         ("mask", 24, 52, 23, .62, .30, .35, 1.1, 130, 26), ("globe", 30, 58, 25, 1, 0, 0, .25, 190, 34), ("balloon", 27, 54, 25, 1, 0, .25, .7, 135, 30), ("cone", 30, 57, 25.5, .95, 0, .8, 1.2, 200, 32), ("icicle", 25, 48, 21.5, 1, 0, 0, 1, 0, 0), ("ruby", 31, 60, 27, 1, 0, 0, 1, 0, 0), ("midnight", 30, 62, 28.5, 1, 0, 0, 1, 0, 0)]
OPEN = ("mask", "balloon", "microphone", "clock", "robot")          # through these one sees the needles
PLAIN, GOLD, INNER, BACK, ROUND = 0, 1, 2, 3, 4          # what a corner of the mesh is: painted glass, cap and loop, the clear globe, the calmer back, a turned body

img = np.asarray(Image.open(args.sheet).convert("RGB")).astype(float) / 255; H, W, _ = img.shape
y, x = np.mgrid[0:H, 0:W]; X, Y = x / W * 2 - 1, y / H * 2 - 1; base = np.stack([X ** i * Y ** j for i in range(4) for j in range(4 - i)], -1); m = np.abs(img - np.median(img.reshape(-1, 3), 0)).max(-1) < .05
for _ in range(4): bg = np.stack([base @ np.linalg.lstsq(base[m][::7], img[m][::7][:, k], rcond=None)[0] for k in range(3)], -1); off = np.abs(img - bg).max(-1); m = off < .03
solid = nd.gaussian_filter(off, .6) > .045; lab, n = nd.label(nd.binary_closing(solid, iterations=2)); found = [o for o, z in zip(nd.find_objects(lab), nd.sum(solid, lab, range(1, n + 1))) if z > 3000]; found.sort(key=lambda o: (o[0].start > H * .47, o[1].start)); assert len(found) == 14, len(found)
lum = lambda c: c @ np.array([.3, .55, .15])
rng = np.random.default_rng(2027)

def air(mask, sink):
    """The mask filled with air: lap u = -4 with nought at its edge and little in the creases; the height is its root (a disc gives a half ball)."""
    idx = -np.ones(mask.shape, int); idx[mask] = np.arange(mask.sum()); n = mask.sum(); yy, xx = np.nonzero(mask); rows, cols, vals = [np.arange(n)], [np.arange(n)], [4 + sink[mask]]
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)): q = idx[yy + dy, xx + dx]; ok = q >= 0; rows.append(np.arange(n)[ok]); cols.append(q[ok]); vals.append(-np.ones(ok.sum()))
    u = np.zeros(mask.shape); u[mask] = spsolve(sparse.csc_matrix((np.concatenate(vals), (np.concatenate(rows), np.concatenate(cols))), (n, n)), np.full(n, 4.)); return np.sqrt(np.maximum(u, 0))

def filled(rgb, keep):
    """Colours carried outwards over the edge, so that no blue of the sheet's ground comes into the small steps of the picture."""
    i = nd.distance_transform_edt(~keep, return_distances=False, return_indices=True); return rgb[i[0], i[1]]

def rim(mask, step):
    """The outlines of a mask as closed rows of points, about `step` apart (more where they turn sharply)."""
    f = np.pad(nd.gaussian_filter(mask.astype(float), 1.0), 2); segs = {}
    hh, ww = f.shape; at = lambda y0, x0, y1, x1: (y0 + (y1 - y0) * (.5 - f[y0, x0]) / (f[y1, x1] - f[y0, x0]) - 2, x0 + (x1 - x0) * (.5 - f[y0, x0]) / (f[y1, x1] - f[y0, x0]) - 2)
    b = f > .5; cells = np.argwhere((b[:-1, :-1] | b[1:, :-1] | b[:-1, 1:] | b[1:, 1:]) & ~(b[:-1, :-1] & b[1:, :-1] & b[:-1, 1:] & b[1:, 1:]))
    for cy, cx in cells:
        c = [(cy, cx), (cy, cx + 1), (cy + 1, cx + 1), (cy + 1, cx)]; cut = []
        for k in range(4):
            p, q = c[k], c[(k + 1) % 4]
            if b[p] != b[q]: a_, z_ = (p, q) if p < q else (q, p); cut.append(((a_, z_), b[p]))
        into = [k for k, s in cut if not s]; out = [k for k, s in cut if s]                      # walk with the inside on one hand
        for i_, o_ in zip(out, into): segs[i_] = o_
    lines = []
    while segs:
        a0 = next(iter(segs)); k = a0; run = []
        while k in segs: run.append(k); k = segs.pop(k)
        p = np.array([at(*q[0], *q[1]) for q in run]);
        if len(p) < 24: continue
        for _ in range(3): p = (np.roll(p, 1, 0) + 2 * p + np.roll(p, -1, 0)) / 4
        # Even steps by length, weighted by how much it turns.
        t = np.roll(p, -3, 0) - np.roll(p, 3, 0); ang = np.unwrap(np.arctan2(t[:, 0], t[:, 1])); turn = nd.uniform_filter1d(np.abs(np.gradient(ang)), 9, mode="wrap"); long_ = np.linalg.norm(np.roll(p, -1, 0) - p, axis=1); w = long_ * (1 + 11 * np.minimum(turn, .25)); s = np.concatenate([[0], np.cumsum(w)]); m_ = max(8, int(round(s[-1] / step))); g = np.interp((np.arange(m_) + .5) * s[-1] / m_, s, np.arange(len(p) + 1)); q = np.vstack([p, p[:1]]); i = g.astype(int); lines.append(q[i] + (q[i + 1] - q[i]) * (g - i)[:, None])
    return lines

def sheet_of(mask, high, points, step):
    """Corners and faces over a mask: its outline, then always the places where the net is farthest from the height."""
    edge = np.vstack(rim(mask, step)); inside = nd.distance_transform_edt(mask); p = edge.copy(); yy, xx = np.nonzero(inside > 2.2); z = high[yy, xx]; score = np.zeros(mask.shape); value = lambda q: nd.map_coordinates(high, q.T, order=1)
    while len(p) < len(edge) + points:
        f = LinearNDInterpolator(p, np.concatenate([np.zeros(len(edge)), value(p[len(edge):])]) if len(p) > len(edge) else np.zeros(len(p)))(np.column_stack([yy, xx])); e = np.abs(np.nan_to_num(f) - z) + .012 * np.minimum(inside[yy, xx], 30); far = cKDTree(p).query(np.column_stack([yy, xx]))[0]; e = e * np.clip(far / (3.4 if points > 100 else 9), 0, 1) ** 2; score[:] = 0; score[yy, xx] = e; peak = (score == nd.maximum_filter(score, 15 if points > 100 else 27)) & (score > 0); q = np.argwhere(peak); q = q[np.argsort(-score[peak])][:max(3, min(points // 7, len(edge) + points - len(p)))]
        if not len(q): break
        p = np.vstack([p, q])
    t = Delaunay(p).simplices; c = p[t].mean(1); ok = nd.map_coordinates(nd.gaussian_filter(mask.astype(float), .8), c.T, order=1) > .5; t = t[ok]; a = p[t]; area = (a[:, 1, 0] - a[:, 0, 0]) * (a[:, 2, 1] - a[:, 0, 1]) - (a[:, 1, 1] - a[:, 0, 1]) * (a[:, 2, 0] - a[:, 0, 0]); t = t[np.abs(area) > .3]; area = area[np.abs(area) > .3]; t[area > 0] = t[area > 0][:, ::-1]; return p, t, len(edge)      # (clockwise for the eye in front)

class Part:
    def __init__(s): s.v, s.n, s.x, s.uv, s.k, s.t, s.c = [], [], [], [], [], [], 0
    def add(s, v, n, x, uv, k, t): s.v.append(v); s.n.append(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)); s.x.append(np.broadcast_to(x, v.shape)); s.uv.append(uv); s.k.append(np.full(len(v), k)); s.t.append(np.asarray(t) + s.c); s.c += len(v)
    def whole(s): return [np.concatenate(q) for q in (s.v, s.n, s.x, s.uv, s.k, s.t)]
def turned(line, sides, uv, shift=lambda a, r, y: r):
    """(radius, height) from above downwards, turned; the eye is in front (+z), x to its right."""
    a = np.linspace(-np.pi, np.pi, sides + 1); r = np.array([q[0] for q in line], float); h = np.array([q[1] for q in line], float); A, _ = np.meshgrid(a, h); R = np.stack([shift(a, r[k], h[k]) * np.ones(len(a)) for k in range(len(h))]); Yv = np.repeat(h[:, None], len(a), 1); P = np.stack([R * np.sin(A), Yv, R * np.cos(A)], -1); du = np.gradient(P, axis=1); du[:, 0] = du[:, -1] = (P[:, 1] - P[:, 0] + P[:, -1] - P[:, -2]) / 2; dv = np.gradient(P, axis=0); N = np.cross(du, dv); N = -N
    out = np.stack([np.sin(A), 0 * A, np.cos(A)], -1); flip = (N * out).sum(-1) < -1e-9; N[flip] *= -1; small = np.linalg.norm(N, axis=-1) < 1e-9; N[small] = np.array([0, 1, 0]) * np.where(Yv[small][:, None] > h.mean(), 1, -1); X_ = np.stack([np.cos(A), 0 * A, -np.sin(A)], -1); w = len(a); t = []
    for k in range(len(h) - 1):
        for q in range(sides): i = k * w + q; t += [[i, i + 1, i + w], [i + 1, i + w + 1, i + w]]
    return P.reshape(-1, 3), N.reshape(-1, 3), X_.reshape(-1, 3), uv(A, Yv).reshape(-1, 2), t
def clean(v, t): a, b, c = (v[t[:, k]] for k in range(3)); return t[np.linalg.norm(np.cross(b - a, c - a), axis=1) > 1e-9]

cells, made = [], []
for (name, cap0, cap1, half, deep, flat, crease, fine, many, few), o in zip(KINDS, found):
    y0, x0 = o[0].start - 4, o[1].start - 4; y1, x1 = o[0].stop + 4, o[1].stop + 4; rgb = img[y0:y1, x0:x1]; a = solid[y0:y1, x0:x1].copy(); hh, ww = a.shape
    a = nd.binary_closing(np.pad(a, 3), iterations=2)[3:-3, 3:-3]; l, k_ = nd.label(~a); size = nd.sum(~a, l, range(1, k_ + 1)); under = np.array([off[y0:y1, x0:x1][l == q + 1].mean() for q in range(k_)]) if k_ else []
    for q in range(k_):                                                                                     # what shows the sheet's ground is a hole; dark glass is none
        if size[q] < 60 or under[q] > (.07 if name in OPEN else .012): a[l == q + 1] = True
    if name in ("globe", "ruby", "midnight", "icicle", "cone"): a = nd.binary_fill_holes(a)
    top = 4; cx = np.nonzero(a[top + 1])[0].mean(); body = a.copy(); yy, xx = np.mgrid[0:hh, 0:ww]; body[(yy < top + cap1 - 3) & (np.abs(xx - cx) < half + 4)] = False; body[:top + cap0] = False
    if name == "clock": body = a & (yy > top + cap0 + 3) & ~((yy < top + cap1) & (np.abs(xx - cx) < half - 6))
    l, k_ = nd.label(body); body = l == 1 + np.argmax(nd.sum(body, l, range(1, k_ + 1))) if k_ > 1 else body; body = nd.binary_erosion(body, iterations=1); L = lum(rgb); smooth = nd.gaussian_filter(filled(rgb, nd.binary_erosion(a, iterations=1))[..., :] @ np.array([.3, .55, .15]), 1.1)
    cells.append(dict(name=name, rgb=rgb, a=a, cx=cx, top=top)); C = cells[-1]; org = np.array([cx, top + 1.0]); C["org"] = org; print(name, ww, hh, "axis %.1f" % cx, end=" ")
    glow = np.zeros(a.shape); r_, g_, b_ = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    if name == "globe": glow = nd.gaussian_filter(((r_ > .80) & (g_ > .52) & (b_ < .50) & (yy > 170) & (yy < 268) & (xx > 95) & (xx < 215)).astype(float), 1.0)
    # ---- fine relief: what is lighter than what is round it stands out a little
    relief = .62 * fine * (nd.gaussian_filter(L, 1.5) - nd.gaussian_filter(filled(rgb, nd.binary_erosion(a, iterations=2)) @ np.array([.3, .55, .15]), 7)); C["relief"], C["glow"] = relief, glow; near, afar = Part(), Part()
    if name in ("ruby", "midnight", "icicle"): C["wrapped"] = True
    if name == "balloon":
        # Its silk is a turned body: one red gore with half a blue one to either side is unrolled and goes six times round.
        MOUTH = 263; rows = np.arange(np.nonzero(body.any(1))[0][0], MOUTH + 3); rad = nd.gaussian_filter1d(np.array([body[q].sum() / 2 for q in rows]), 2); mid = np.array([np.nonzero(body[q])[0].mean() for q in rows]).mean(); GW, half_ = 132, np.radians(31.3); A, Q = np.meshgrid(((np.arange(GW) + .5) / GW * 2 - 1) * half_, np.arange(len(rows))); full = filled(rgb, nd.binary_erosion(a, iterations=2)); grab = lambda A: np.stack([nd.map_coordinates(full[..., k], [rows[Q].astype(float), mid + rad[Q] * .99 * np.sin(A)], order=1, mode="nearest") for k in range(3)], -1); mix = np.clip((np.abs(A) - half_ * .86) / (half_ * .14), 0, 1)[..., None] * .5; un = grab(A) * (1 - mix) + grab(-A) * mix; Lu = lum(un); SILK = dict(rgb=un, relief=.7 * (nd.gaussian_filter(Lu, 1.5) - nd.gaussian_filter(Lu, 8)), size=(int(GW * S), int(len(rows) * S)))
        for part, rings, per in ((near, 12, 3), (afar, 6, 1)):
            q = np.linspace(0, len(rows) - 1, rings); P, N, X_, uv, t = turned([(np.interp(v, np.arange(len(rows)), rad) / UNIT, (org[1] - rows[0] - v) / UNIT) for v in q], per * 6, lambda A, Yv: np.stack([A, Yv], -1)); w = per * 6 + 1
            for k in range(6): keep_ = [q + r * w for r in range(rings) for q in range(k * per, k * per + per + 1)]; w2 = per + 1; tt = [f for r in range(rings - 1) for g in range(per) for f in ([r * w2 + g, r * w2 + g + 1, r * w2 + g + w2], [r * w2 + g + 1, r * w2 + g + w2 + 1, r * w2 + g + w2])]; part.add(P[keep_] + [(mid - cx) / UNIT, 0, 0], N[keep_], X_[keep_], np.column_stack([np.tile(np.linspace(0, GW, per + 1), rings), np.repeat(q, per + 1)]) + [2e6, 0], ROUND, np.array(tt))
        body = body & (yy >= MOUTH)
    if not C.get("wrapped"):
        # The creases: dark valleys between two lighter sides.
        valley = np.clip((nd.grey_closing(smooth, 13) - smooth - .10) / .22, 0, 1) * nd.binary_erosion(body, iterations=3); whole = air(body, np.zeros(body.shape)); cut = air(body, valley * crease * 1.2) if crease else whole; high = whole * (1 - .62 * min(1, crease * 1.6)) + cut * .62 * min(1, crease * 1.6) if crease else whole; high = high * deep
        if flat: top_ = high.max() * flat; high = top_ * np.tanh(high / top_)
        if name == "clock":
            ys, xs = np.nonzero(body & (yy > 130)); cyc, cxc = (ys.min() + ys.max()) / 2, (xs.min() + xs.max()) / 2; R = (xs.max() - xs.min()) / 2; face = yy > 120; ys2 = np.nonzero(body[:, int(cxc)])[0]; cyc = ys2.max() - R; q = np.hypot(xx - cxc, yy - cyc) / R; ring = 10 * np.sqrt(np.clip(1 - ((q - .90) / .105) ** 2, 0, 1)); dome = np.where(q < .82, 9 + 6 * np.sqrt(np.clip(1 - (q / .84) ** 2, 0, 1)), 8.5) ; high = np.where((q < 1.0), np.maximum(dome * (q < .9), 8 * np.sqrt(np.clip(1 - q, 0, 1) / .2).clip(0, 1) + ring), np.minimum(high, 11)); high[~body] = 0; high = nd.gaussian_filter(high, 1.0) * body; glow = .35 * (q < .80); C["glow"] = nd.gaussian_filter(glow.astype(float), 1.5)
        if name == "globe":
            q = body[:int(hh * .72)]; ys_, xs_ = np.nonzero(q); R = (xs_.max() - xs_.min() + 1) / 2; mx = (xs_.max() + xs_.min()) / 2; my = np.nonzero(body.sum(1) == body.sum(1).max())[0].mean(); half_ = np.sqrt(np.maximum(R * R - (xx - mx) ** 2 - (yy - my) ** 2, 0)); low_ = my + .80 * R; high = np.where(yy < low_, half_, np.minimum(high, np.sqrt(np.maximum((np.array([body[r].sum() for r in range(hh)])[:, None] / 2) ** 2 - (xx - mx) ** 2, 0)))); high[~body] = 0
        high = nd.gaussian_filter(np.where(body, high, 0), .8) * body; high[body] = np.maximum(high[body], .3); C["high"] = high
        bend = (lambda px: -.42 * ((px - ww / 2) / (ww / 2)) ** 2 * ww * .5) if name == "mask" else (lambda px: 0 * px)
        gy, gx = np.gradient(nd.gaussian_filter(high, 1.6)); g_in = nd.distance_transform_edt(body)
        for part, points, step in ((near, many, 12.0 if name not in ("train", "mask", "balloon", "nutcracker") else 11.0), (afar, few, 25.0)):
            p, t, e = sheet_of(body, high, points, step); z = nd.map_coordinates(high, p.T, order=1); z[:e] = 0; sx, sy = (nd.map_coordinates(q, p.T, order=1) for q in (gx, gy)); n3 = np.column_stack([-sx, sy, np.ones(len(p))])
            # At the outline it looks sideways, a little to the front, so that both halves close softly.
            dy, dx = np.gradient(nd.gaussian_filter(g_in, 1.5)); q = np.clip(np.round(p[:e]).astype(int), 0, [hh - 1, ww - 1]); n3[:e] = np.column_stack([-dx[q[:, 0], q[:, 1]] * 1.0, dy[q[:, 0], q[:, 1]], np.full(e, .28)]); b = bend(p[:, 1]); front = np.column_stack([p[:, 1] - org[0], org[1] - p[:, 0], z + b]) / UNIT; uv = p[:, ::-1]
            kind = INNER if name == "globe" else PLAIN
            if kind == INNER: C["split"] = 250
            part.add(front, n3, [1, 0, 0], uv, kind, t); back = front.copy(); back[:, 2] = (-z * (.35 if name == "mask" else .86 if name not in ("globe", "balloon", "cone") else 1) + b) / UNIT; nb = n3 * [1, 1, -1]; ub = uv.copy()
            if name == "clock": ub[:, 0] = 2 * cx - ub[:, 0]
            part.add(back, nb, [-1, 0, 0] if name == "clock" else [1, 0, 0], ub, INNER if kind == INNER else BACK, t[:, ::-1])
    C["body"] = body; made.append((near, afar))

# ---- the turned ones: their pictures unrolled
def pick(rgb, px, py): return np.stack([nd.map_coordinates(rgb[..., k], [py, px], order=1, mode="nearest") for k in range(3)], -1)
BALL_W, BALL_H = 384, 400
for C, (near, afar), K in zip(cells, made, KINDS):
    if not C.get("wrapped"): continue
    rgb, body, org, cx = filled(C["rgb"], nd.binary_erosion(C["a"], iterations=2)), C["body"], C["org"], C["cx"]; hh, ww = body.shape
    if C["name"] != "icicle":
        ys, xs = np.nonzero(body); bottom = ys.max(); R = (xs.max() - xs.min() + 1) / 2 + .8; mx = (xs.max() + xs.min()) / 2; my = bottom - R + .8; third = np.pi * 2 / 3; over = .16
        f = (np.arange(BALL_W) + .5) / BALL_W * third - third / 2; lat = np.pi / 2 - (np.arange(BALL_H) + .5) / BALL_H * np.pi; F, T = np.meshgrid(f, lat); wrap = lambda F: pick(rgb, mx + R * .985 * np.cos(T) * np.sin(F), my - R * .985 * np.sin(T))
        # The drawing is darker towards its rim: that is light, not paint. Where two thirds meet they go over into each other.
        T0 = T; T = np.where(T < -1.12, -2.24 - T, T)                                                      # (the lowest part is seen by whoever stands under it: glass from a little higher, turned over)
        def flat_(F):
            c = wrap(F); glass = (lum(c) < np.percentile(lum(c), 62)).astype(float)[..., None]; near_ = nd.gaussian_filter(c * glass, (26, 20, 0), mode="nearest") / np.maximum(nd.gaussian_filter(glass, (26, 20, 0), mode="nearest"), .02); mid_ = near_[150:230, 150:234].mean((0, 1)); gain = np.clip(mid_ / np.maximum(near_, .02), .35, 1.8); paint_ = nd.gaussian_filter(1 - glass, (1, 1, 0)); gain = gain * (1 - paint_) + np.clip(lum(mid_) / np.maximum(lum(near_), .02), .8, 1.35)[..., None] * paint_; low = np.clip((T0 + .2) / .9, 0, 1)[..., None] ** 2; return c * (gain * (1 - low * .45) + low * .45 * gain.mean())
        mix = np.clip((np.abs(F) - (third / 2 - over)) / over, 0, 1)[..., None] * .5; flatc = flat_(F) * (1 - mix) + flat_(F - np.sign(F) * third) * mix; hot = np.clip((lum(flatc) - .40) / .25, 0, 1) * np.clip((flatc[..., 0] - flatc[..., 1] - .30) / .2, 0, 1) if C["name"] == "ruby" else np.clip((flatc[..., 2] - .52) / .2, 0, 1) * np.clip((flatc[..., 2] - flatc[..., 0] - .18) / .15, 0, 1); flatc = flatc * (1 - .45 * hot[..., None]); flatc = np.stack([nd.gaussian_filter1d(row, min(40, .7 / max(np.cos(la), .02)), axis=0, mode="wrap") if np.cos(la) < .55 else row for row, la in zip(flatc, lat)]); C["rgb"] = np.clip(flatc, 0, 1); C["a"] = np.ones(F.shape, bool); L = lum(flatc); C["relief"] = 1.2 * (nd.gaussian_filter(L, 1.8, mode="wrap") - nd.gaussian_filter(L, 9, mode="wrap")); C["glow"] = np.zeros(F.shape); C["size"] = (300, 390)
        for part, rings, sides in ((near, 12, 21), (afar, 6, 9)):
            per = sides // 3
            for k in range(3):
                line = [(np.sin(q) * R / UNIT, (org[1] - my + R * np.cos(q)) / UNIT) for q in np.linspace(.17, np.pi, rings)]; P, N, X_, uv, t = turned(line, sides, lambda A, Yv: np.stack([A, Yv], -1)); w = sides + 1; keep = [q + r * w for r in range(rings) for q in range(k * per, k * per + per + 1)]; P, N, X_ = P[keep], N[keep], X_[keep]; N = (P - [0, (org[1] - my) / UNIT, 0]); U = np.tile(np.linspace(0, BALL_W, per + 1), rings); V = np.repeat(np.linspace(.17, np.pi, rings) / np.pi * BALL_H, per + 1); w2 = per + 1; t = np.array([q for r in range(rings - 1) for s in range(per) for q in ([r * w2 + s, r * w2 + s + 1, r * w2 + s + w2], [r * w2 + s + 1, r * w2 + s + w2 + 1, r * w2 + s + w2])]); turn = -third; c, s_ = np.cos(0), 0
                part.add(P + [(mx - cx) / UNIT, 0, 0], N, X_, np.column_stack([U, V]), ROUND, clean(P, t))
    else:
        # Two threads of glass twisted into a point. Where its ridges cross the middle of the drawing tells how steep they are.
        ys = np.nonzero(body.any(1))[0]; ytop, ybot = ys.min(), ys.max(); mid = np.array([np.nonzero(body[q])[0].mean() for q in ys]); rad = np.array([(np.nonzero(body[q])[0].max() - np.nonzero(body[q])[0].min() + 1) / 2 for q in ys]); mid = nd.gaussian_filter1d(mid, 14); rad = nd.gaussian_filter1d(rad, 9); L = lum(rgb); line = np.array([L[q, int(mid[q - ytop]) - 1:int(mid[q - ytop]) + 2].mean() for q in ys]); dark = nd.gaussian_filter1d(line, 2.5) - nd.gaussian_filter1d(line, 14); low = [k for k in range(8, len(dark) - 8) if dark[k] == dark[max(0, k - 11):k + 12].min() and dark[k] < -.012]; print("| icicle's grooves", [int(k) for k in low], end=" ")
        g = np.array(low, float); phase = np.interp(np.arange(len(ys)), g, np.arange(len(g)), left=np.nan, right=np.nan); first, last = np.diff(g)[:2].mean(), np.diff(g)[-2:].mean(); k = np.arange(len(ys)); phase = np.where(k < g[0], (k - g[0]) / first, np.where(k > g[-1], len(g) - 1 + (k - g[-1]) / last, phase)); phase = nd.gaussian_filter1d(phase, 5); STARTS = 2
        IW, IH = 200, len(ys); A, Q = np.meshgrid((np.arange(IW) + .5) / IW * np.pi * 2 - np.pi, np.arange(IH)); want = phase[Q] + A / np.pi / 2 * STARTS; back = np.interp(want, phase, k.astype(float)); back = np.where(back < 16, 32 - back, back).clip(0, IH - 1); lean = np.sin(A * 3) * .25; C["rgb"] = pick(rgb, np.interp(back, k, mid) + lean * np.interp(back, k, rad), back + ytop); C["a"] = np.ones(A.shape, bool); L = lum(C["rgb"]); C["relief"] = .8 * (nd.gaussian_filter(L, 1, mode="wrap") - nd.gaussian_filter(L, 7, mode="wrap")); C["glow"] = np.zeros(A.shape); C["size"] = (170, IH)
        for part, rings, sides in ((near, 26, 12), (afar, 9, 6)):
            q = np.linspace(0, IH - 1, rings); swell = lambda a, r, h_: r * (1 + .17 * (np.abs(np.sin(np.pi * (np.interp((org[1] - h_ * UNIT) - ytop, k, phase) + a / np.pi / 2 * STARTS))) - .62)); line = [(np.interp(v, k, rad) / UNIT, (org[1] - ytop - v) / UNIT) for v in q]; line[-1] = (.0012, line[-1][1]); P, N, X_, uv, t = turned(line, sides, lambda A, Yv: np.stack([(A / np.pi / 2 + .5) * IW, (org[1] - Yv * UNIT) - ytop], -1), swell); part.add(P + np.column_stack([np.interp(uv[:, 1], k, mid) - cx, 0 * uv[:, 1], 0 * uv[:, 1]]) / UNIT, N, X_, uv, ROUND, clean(P, np.array(t)))
# ---- caps and loops: turned brass, and a ring that hangs in it; painted with the drawing's own gold
for C, (near, afar), K, o in zip(cells, made, KINDS, found):
    _, cap0, cap1, half = K[:4]; org = C["org"]; tall = cap1 - cap0; C["gold"] = K[0]
    for part, sides, ring in ((near, 10, (12, 4)), (afar, 5, (6, 3))):
        lip = .10 if part is near else 0; line = [(.001, -cap0 + 1), (half * .52, -cap0 + .5), (half * .80, -cap0 - tall * .10), (half * .92, -cap0 - tall * .45), (half * 1.02, -cap1 + 2), (half * .90, -cap1 - 1)] if part is near else [(.001, -cap0 + 1), (half * .8, -cap0 - tall * .1), (half, -cap1 + 1)]
        P, N, X_, uv, t = turned([(r / UNIT, h / UNIT) for r, h in line], sides, lambda A, Yv: np.stack([np.sin(np.arcsin(np.sin(A)) * .9) * half * .9 * (1 + 0 * Yv), np.clip(-Yv * UNIT, cap0 + 3, cap1 - 4)], -1)); part.add(P, N, X_, uv + [1e6, 0], GOLD, clean(P, np.array(t))); r1, r0 = 14.6, 2.6; a = np.linspace(0, np.pi * 2, ring[0] + 1); b = np.linspace(0, np.pi * 2, ring[1] + 1); A, B = np.meshgrid(a, b); c = np.stack([np.cos(A), np.sin(A), 0 * A], -1); N = c * np.cos(B)[..., None] + np.array([0, 0, 1.]) * np.sin(B)[..., None]; P = (c * r1 + N * r0 + [0, -17.0, 0]) / UNIT; w = ring[0] + 1; t = [q for r in range(ring[1]) for s in range(ring[0]) for q in ([r * w + s, r * w + s + w, r * w + s + 1], [r * w + s + 1, r * w + s + w, r * w + s + w + 1])]; part.add(P.reshape(-1, 3), N.reshape(-1, 3), [1, 0, 0], np.stack([np.cos(A) * half * .3 * np.cos(B), 0 * A + (cap0 + cap1) / 2 + np.sin(A) * 4], -1).reshape(-1, 2) + [1e6, 0], GOLD, np.array(t))

# ---- the sheet: two rows of figures; the gold of every cap is a small picture of its own beside its figure (one for all of them would do: they are the same brass)
paint = np.zeros((TALL, WIDE, 3)); slopes = np.zeros((TALL, WIDE, 3)); slopes[..., :2] = .5; taken = np.zeros((TALL, WIDE), bool)
boxes = []
for C in cells:
    h, w = C["rgb"].shape[:2]; cut = 0 if C.get("wrapped") else C["top"] + int(KINDS[cells.index(C)][1]) - 2; C["cut"] = cut; tw, th = C["size"] if "size" in C else (int(w * S), int((h - cut) * S)); boxes.append([tw + 2 * PAD, th + 2 * PAD])
boxes.append([int(60 * S) + 2 * PAD, int(34 * S) + 2 * PAD])
boxes.append([SILK["size"][0] + 2 * PAD, SILK["size"][1] + 2 * PAD]); order = sorted(range(16), key=lambda i: -boxes[i][1]); shelves = []; place = {}
for i in order:
    w, h = boxes[i]
    for s in shelves:
        if s[1] + w <= WIDE: place[i] = (s[1], s[0]); s[1] += w; break
    else: y_ = sum(q[2] for q in shelves); shelves.append([y_, w, h]); place[i] = (0, y_)
print("\nshelves", shelves); assert sum(s[2] for s in shelves) <= TALL, "the sheet is too small"
def lay(i, rgb, relief, glow, keep, w, h):
    X0, Y0 = place[i]; bw, bh = boxes[i]; sh, sw = relief.shape; q = Image.fromarray((np.clip(filled(rgb, keep), 0, 1) * 255).round().astype("uint8")).resize((w, h), Image.LANCZOS); im = np.pad(np.asarray(q) / 255., ((PAD, PAD), (PAD, PAD), (0, 0)), "wrap" if i < 14 and cells[i].get("wrapped") else "edge"); paint[Y0:Y0 + bh, X0:X0 + bw] = im
    r = np.asarray(Image.fromarray(np.where(keep, relief, 0).astype("float32")).resize((w, h), Image.BICUBIC)); gy, gx = np.gradient(r * 34); g = np.stack([-gx, gy], -1); g = np.pad(np.clip(g * .5 + .5, 0, 1), ((PAD, PAD), (PAD, PAD), (0, 0)), "edge"); slopes[Y0:Y0 + bh, X0:X0 + bw, :2] = g; slopes[Y0:Y0 + bh, X0:X0 + bw, 2] = np.pad(np.clip(np.asarray(Image.fromarray(glow.astype("float32")).resize((w, h), Image.BILINEAR)), 0, 1), PAD, "edge"); return X0 + PAD, Y0 + PAD, w / sw, h / sh
globe = None
for i, C in enumerate(cells):
    w, h = boxes[i][0] - 2 * PAD, boxes[i][1] - 2 * PAD; c = C["cut"]; keep = nd.binary_erosion(C["a"], iterations=2, border_value=1) if not C.get("wrapped") else C["a"]; X0, Y0, fx, fy = lay(i, C["rgb"][c:], C["relief"][c:], C["glow"][c:], keep[c:], w, h)
    for part in made[i]:
        for q in part.uv:
            if q[0, 0] < 5e5: q[:] = np.column_stack([(X0 + q[:, 0] * fx + .5 * fx) / WIDE, 1 - (Y0 + (q[:, 1] - c) * fy + .5 * fy) / TALL])
    if C["name"] == "globe":
        b = C["body"]; ys, xs = np.nonzero(b[:int(b.shape[0] * .72)]); R = (xs.max() - xs.min() + 1) / 2; mx = (xs.max() + xs.min()) / 2; my = C["cut"] * 0 + np.nonzero(b.sum(1) == b.sum(1).max())[0].mean(); globe = [(X0 + mx * fx) / WIDE, 1 - (Y0 + (my - c) * fy) / TALL, R * fx / WIDE, R * fy / TALL, (mx - C["org"][0]) / UNIT, (C["org"][1] - my) / UNIT, R / UNIT]; C["ball"] = (mx, my, R)
# (The brass: the cap of the balloon, the cleanest of them.)
C = cells[9]; K = KINDS[9]; cx, top = int(round(C["cx"])), C["top"]; patch = np.s_[top + K[1]:top + K[1] + 34, cx - 30:cx + 30]; keep = nd.binary_erosion(C["a"], iterations=3)[patch] & (np.arange(34)[:, None] < K[2] - K[1] - 5); X0, Y0, fx, fy = lay(14, C["rgb"][patch], C["relief"][patch], np.zeros((34, 60)), keep, int(60 * S), int(34 * S))
X1, Y1, gx_, gy_ = lay(15, SILK["rgb"], SILK["relief"], np.zeros(SILK["relief"].shape), np.ones(SILK["relief"].shape, bool), *SILK["size"])
for i, (near, afar) in enumerate(made):
    K = KINDS[i]; tall = K[2] - K[1]
    for part in (near, afar):
        for q in part.uv:
            if q[0, 0] > 15e5: q[:] = np.column_stack([(X1 + (q[:, 0] - 2e6) * gx_) / WIDE, 1 - (Y1 + (q[:, 1] + .5) * gy_) / TALL])
            elif q[0, 0] > 5e5: u = q[:, 0] - 1e6; q[:] = np.column_stack([(X0 + (30 + u * 25 / K[3] * .92) * fx) / WIDE, 1 - (Y0 + np.clip((q[:, 1] - K[1]) / tall, 0, 1) * 25 * fy) / TALL])
out = Path(args.out); out.mkdir(parents=True, exist_ok=True); Image.fromarray((paint * 255).round().astype("uint8")).save(out / "toys.jpg", quality=86, optimize=True); Image.fromarray((slopes * 255).round().astype("uint8")).resize((WIDE // 2, TALL // 2), Image.LANCZOS).save(out / "toys-n.jpg", quality=86, subsampling=0, optimize=True)
# ---- toys.bin: "TOY1", then the globe's window in the sheet, then for both finenesses fourteen meshes. Unity's x runs the other way: mirrored here, faces turned to match.
b8 = lambda q: np.clip(np.round(q * 127), -127, 127).astype("i1"); data = [b"TOY1", struct.pack("<7f", *globe)]; keep = {}
for lod in range(2):
    for i, pair in enumerate(made):
        v, n3, x3, uv, k, t = pair[lod].whole(); flip = np.array([-1, 1, 1]); used = np.unique(t); new = np.zeros(len(v), int); new[used] = np.arange(len(used)); v, n3, x3, uv, k, t = v[used], n3[used], x3[used], uv[used], k[used], new[t]; keep["%d_%d" % (lod, i)] = np.concatenate([v, n3, x3, uv, k[:, None]], 1); keep["t%d_%d" % (lod, i)] = t; assert np.abs(v).max() < 2
        data += [struct.pack("<2H", len(v), len(t)), np.round(v * flip * 16000).astype("<i2").tobytes(), b8(n3 * flip).tobytes(), b8(x3 * flip).tobytes(), np.round(np.clip(uv, 0, 1) * 65535).astype("<u2").tobytes(), k.astype("u1").tobytes(), t.astype("<u2").tobytes()]
        if lod == 0 or i in (0, 12): print(["near", "far"][lod], KINDS[i][0], len(v), "corners", len(t), "faces, low %.2f wide %.2f" % (v[:, 1].min(), np.ptp(v[:, 0])))
(out / "toys.bin").write_bytes(b"".join(data)); print("faces near", sum(len(keep["t0_%d" % i]) for i in range(14)), "far", sum(len(keep["t1_%d" % i]) for i in range(14)), {p.name: p.stat().st_size for p in out.glob("toys*")}, "globe", [round(g, 4) for g in globe])
if args.keep: np.savez_compressed(args.keep, globe=globe, **keep)
