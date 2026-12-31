"""The five treats of the stall as shapes. usage: python3 models.py [out.bin] ; writes Mod/Goods/goods.bin.
What the four numbers of a corner's colour mean is said at each thing; the shaders beside this file read them."""
import sys
from pathlib import Path
import numpy as np
from scipy import ndimage
from shape import *

made, sheets = [], {}
def keep(m):
    made.append(m)
    return m


# ==== the mandarin ================================================================================================
R, FLAT = .0415, .84            # as wide as a small fist of the game's robots
def fruit(p):
    """The skin's surface: flattened, a dimple at both poles, five faint lobes at the stalk."""
    q = p / [1, FLAT, 1]
    r = np.linalg.norm(q, axis=1)
    turn, up = np.arctan2(p[:, 2], p[:, 0]), q[:, 1] / np.maximum(r, 1e-9)
    near = np.clip((up - .72) / .28, 0, 1)
    dimple = .0052 * np.exp(-((1 - up) / .045)) + .0035 * np.exp(-((1 + up) / .035))
    lobes = .0011 * near * (1 - near) * 4 * np.cos(turn * 5)
    uneven = .0009 * noise(p, 34, 3, 2)
    return (r - (R - dimple + lobes + uneven)) * .9

def skin_grid(rows, cols):
    v, u = np.meshgrid(np.linspace(0, 1, rows), np.linspace(0, 1, cols), indexing='ij')
    a, t = v * np.pi, u * TAU
    way = np.stack([np.sin(a) * np.cos(t), np.cos(a) * FLAT, np.sin(a) * np.sin(t)], -1)
    at = way * R
    at = settle(fruit, at.reshape(-1, 3)).reshape(at.shape)
    return at, np.stack([u, 1 - v], -1)

def mandarin():
    # Skin: r = towards the stalk (greener), g = open to light, b = 0, a = outer side.
    for name, rows, cols in (('mandarin', 41, 64), ('mandarin far', 15, 20)):
        at, uv = skin_grid(rows, cols)
        green = np.clip((uv[..., 1] - .90) / .10, 0, 1)
        light = 1 - .55 * np.exp(-((1 - uv[..., 1]) / .02)) - .4 * np.exp(-(uv[..., 1] / .02))
        m = sheet(name, at, uv, np.stack([green, light, green * 0, green * 0 + 1], -1), closed_u=True, turned=True)
        m.normal = unit(gradient(fruit, m.at + 1e-6))
        keep(m)
    # The star of the stalk, and two leaves on a twig. b = 1: leaf; r = along it, g = from its middle rib.
    top = R * FLAT - .0052
    twig = tube('twig', [[0, top - .002, 0], [.0006, top + .004, .0004], [.0022, top + .0095, .001], [.0046, top + .0135, .0012]], [.0021, .0016, .0014, .0017], 7, [.2, .5, .5, 1])
    leaves = twig
    for turn, size, lean in ((.4, .040, .30), (2.75, .030, .55)):
        s, w = np.meshgrid(np.linspace(0, 1, 25), np.linspace(-1, 1, 11), indexing='ij')
        wide = size * .255 * np.sin(np.pi * np.clip(s * .97 + .015, 0, 1) ** .80) ** 1.15 + .0005
        x = size * s
        y = size * (lean * s - .62 * s ** 2) + np.abs(w) ** 1.5 * wide * .42 + .00045 * np.sin(s * 19 + w * 2) * np.abs(w)
        z = w * wide
        flat = np.stack([x * np.cos(turn) - z * np.sin(turn), y, x * np.sin(turn) + z * np.cos(turn)], -1) + [.0012, top + .0052, .0004]
        colour = np.stack([s, np.abs(w), np.ones_like(s), np.ones_like(s)], -1)
        face = sheet('leaf', flat, np.stack([s, w * .5 + .5], -1), colour)
        if face.normal[:, 1].mean() < 0:
            face.faces, face.normal = face.faces[:, ::-1], -face.normal
        back = Mesh('leaf', face.at - face.normal * .0003, face.faces[:, ::-1], -face.normal, face.uv, face.colour * [1, 1, 1, .5])
        leaves = leaves.joined(face).joined(back)
    leaves.name = 'mandarin leaf'
    keep(leaves)

def segment_field(p):
    """One of eight, its middle along +x, its sharp edge on the fruit's axis: a crescent with rounded sides, plump in the middle."""
    r = R - .0037
    q = p / [1, FLAT, 1]
    outer = np.linalg.norm(q - [0, 0, 0], axis=1) - r
    half = np.pi / 8 - .012
    side = np.abs(p[:, 2]) * np.cos(half) - p[:, 0] * np.sin(half)
    core = .0034 - p[:, 0] + 4.6 * p[:, 1] ** 2     # the hollow middle of the fruit
    f = both(outer, side + .0003, .0052)
    f = both(f, core, .003)
    # Drupelets press the membrane out a little.
    return f - .00030 * noise(p * [1, .55, 1], 300, 11, 1)

def segments():
    # r = thickness, g = open to light, b = nearer the edge on the axis (white threads), a = 1.
    for name, cell in (('segment', .0021), ('segment far', .0046)):
        m = solid(name, segment_field, [-.002, -.040, -.022], [.046, .040, .022], cell)
        inner = np.clip(1 - m.at[:, 0] / .016, 0, 1)
        m.colour = np.stack([thickness(segment_field, m, .026), openness(segment_field, m, .006), inner, np.ones(len(m.at))], 1)
        m.uv = np.stack([np.arctan2(m.at[:, 1] / FLAT, m.at[:, 0]) / np.pi + .5, m.at[:, 2] / .04 + .5], 1)
        keep(m)

def peel():
    """The skin as one long strip from the stalk to the foot, on the fruit; its other pose is how it lies when it has fallen."""
    turns, along, across = 3.6, 190, 5
    s = np.linspace(0, 1, along)
    # Even steps in length: the angle down from the pole as a function of the way along.
    fine = np.linspace(.0, 1, 4001)
    polar = .10 + fine * (np.pi - .26)
    speed = np.hypot(np.sin(polar) * TAU * turns, np.pi)
    way = np.concatenate([[0], np.cumsum((speed[1:] + speed[:-1]) / 2)])
    fine_at = np.interp(s, way / way[-1], fine)
    a, t = .10 + fine_at * (np.pi - .26), fine_at * TAU * turns
    band = np.pi / turns * .5 * .93
    w = np.linspace(-1, 1, across)
    A = np.clip(a[:, None] + w[None] * band * np.clip(np.minimum(s, 1 - s)[:, None] * 14, .25, 1), .015, np.pi - .015)
    T = np.broadcast_to(t[:, None], A.shape)
    way3 = np.stack([np.sin(A) * np.cos(T), np.cos(A) * FLAT, np.sin(A) * np.sin(T)], -1)
    on = settle(fruit, (way3 * R).reshape(-1, 3)).reshape(way3.shape)
    normal = unit(gradient(fruit, on.reshape(-1, 3))).reshape(on.shape)
    mid = on[:, across // 2]
    forward = unit(np.gradient(mid, axis=0))
    out = normal[:, across // 2]
    aside = unit(np.cross(forward, out))
    out = np.cross(aside, forward)
    step = np.linalg.norm(np.diff(mid, axis=0), axis=1)
    # Each cross row in the frame of the middle line, and how that frame turns from row to row.
    local = np.stack([np.einsum('ijk,ik->ij', on - mid[:, None], e) for e in (forward, out, aside)], -1)
    frame = np.stack([forward, out, aside], 1)          # rows: the three ways
    def lying():
        """Fallen: a flat loose spiral, pith half up."""
        at, fr = np.zeros_like(mid), frame.copy()
        heading, here = 0., np.zeros(3)
        for k in range(along - 1):
            r = .030 + .020 * abs(k / along - .45)
            heading += step[k] / r * (1 if k < along * .62 else -.75)
            f = np.array([np.cos(heading), 0, np.sin(heading)])
            here = here + f * step[k]
            at[k + 1] = here
            fr[k + 1] = np.stack([f, *(lambda o: (o, np.cross(f, o) * np.sign(np.cross(frame[0][0], frame[0][1]) @ frame[0][2])))(unit(np.array([np.cos(heading - np.pi / 2), .9, np.sin(heading - np.pi / 2)])))])
        fr[0] = fr[1]
        at = at - at.mean(0) + [0, .008, 0]
        rows = at[:, None] + np.einsum('ijk,ikl->ijl', local, fr)
        rows[..., 1] = np.maximum(rows[..., 1] - rows[..., 1].min(), 0) * .7 + .0022
        return rows, fr
    # How it hangs while it comes off is reckoned in the game (GoodsModels.cs, Strip): it never jumps from pose to pose there.
    poses = [(on, frame), lying()]
    thick = .0021
    def closed(rows, fr):
        """Outer side, pith inside, and the cut edges between."""
        n = np.stack([np.gradient(rows, axis=0), np.gradient(rows, axis=1)], 0)
        nrm = unit(np.cross(n[0], n[1]))
        flip = np.sign(np.einsum('ijk,ik->ij', nrm, fr[:, 1]).mean())
        inner = rows - nrm * flip * thick
        ring = np.concatenate([rows, inner[:, ::-1], rows[:, :1]], 1)
        return ring
    rings = [closed(rows, fr) for rows, fr in poses]
    sides = across * 2 + 1
    uu, ss = np.meshgrid(np.linspace(0, 1, sides), s, indexing='xy')
    outer = np.concatenate([np.ones(across), np.zeros(across), [1]])
    # r = along the strip, g = how far across, b = 0, a = outer side (1) or pith (0).
    colour = np.stack([ss, uu, ss * 0, np.broadcast_to(outer, ss.shape)], -1)
    uv = np.concatenate([np.stack([T / TAU, 1 - A / np.pi], -1), np.stack([T / TAU, 1 - A / np.pi], -1)[:, ::-1], np.stack([T / TAU, 1 - A / np.pi], -1)[:, :1]], 1)
    # Corners of the edges twice, so that skin and pith keep a sharp line between them.
    order = [k for k in range(across)] + [across - 1, across] + [k for k in range(across, across * 2)] + [across * 2 - 1, across * 2]
    pick = lambda g: g[:, order]
    col = pick(colour).copy()
    col[:, across, 3] = 0; col[:, -1, 3] = 0; col[:, -2, 3] = 0
    m = sheet('peel', pick(rings[0]), pick(uv), col)
    if np.einsum('ij,ij->i', m.normal, unit(gradient(fruit, m.at)))[m.colour[:, 3] > .5].mean() < 0:
        m.faces, m.normal = m.faces[:, ::-1], -m.normal
    m.poses = [pick(r).reshape(-1, 3) for r in rings[1:]]
    keep(m)
    # It is bent, never stretched.
    long = [np.linalg.norm(np.diff(rows[:, across // 2], axis=0), axis=1).sum() for rows, _ in poses]
    assert max(long) / min(long) < 1.02, long
    # The white threads that stay on the peeled fruit are the shader's.


# ==== the fortune cookie ==========================================================================================
def cookie():
    """A round wafer folded over the slip and bent over the rim of a cup. Left and right half, broken along a ragged line."""
    size, thick, rho = .036, .0023, .0068
    def place(x, y, leaf, deep):
        """x -1..1 along the fold, y 0..1 from the fold to the open edge, leaf +-1, deep 0 outside, 1 inside."""
        pinch = np.exp(-(x / .17) ** 2)
        reach = (np.sqrt(np.clip(1 - x ** 2, 0, 1)) * .93 + .07 * (1 - np.abs(x))) * (1 - .17 * pinch)
        out = y * reach
        puff = .0125 * np.sqrt(np.clip(np.sin(np.pi * np.clip(y * .80 + .02, 0, 1)), 0, 1)) * (1 - .62 * np.abs(x) ** 2.4) * (1 - .42 * pinch) * 1.12 + .0010
        gap = np.clip(puff - deep * thick, .0002, None)
        bend = x * 1.98
        r = rho + out * size
        ripple = .0007 * np.sin(x * 9 + leaf) * y
        return np.stack([r * np.sin(bend), r * np.cos(bend) - rho - size * .42, leaf * gap + ripple], -1)
    rng = np.random.default_rng(5)
    ys = np.linspace(0, 1, 15)
    jag = np.interp(np.linspace(0, 1, 15), np.linspace(0, 1, 8), rng.uniform(-.055, .055, 8)) + rng.uniform(-.014, .014, 15)
    for name, sign in (('cookie left', -1), ('cookie right', 1)):
        whole = None
        for leaf in (1, -1):
            for deep in (0, 1):
                u, y = np.meshgrid(np.linspace(0, 1, 23), ys, indexing='ij')
                x = sign * (np.broadcast_to(sign * jag + 0, u.shape) * (1 - u) + (1 - (1 - u) ** 1.25) * .985)
                at = place(x, y, leaf, deep)
                # r = browned (edges, high spots), g = open to light, b = the break's crumb (1 at the ragged line), a = outside.
                brown = np.clip(.95 * y ** 3.2 + .5 * np.abs(x) ** 3 + .28 * noise(at.reshape(-1, 3), 95, 7).reshape(x.shape) + .18, 0, 1)
                light = np.clip(1 - .75 * deep - .35 * np.exp(-y / .05), .12, 1)
                colour = np.stack([brown * (1 - .55 * deep), light, np.exp(-u / .03), np.full_like(u, 1 - deep)], -1)
                m = sheet(name, at, np.stack([x * .5 + .5, y * .5 * leaf + .5], -1), colour)
                outward = np.array([0, 0, leaf * (1 if deep == 0 else -1)])
                if (m.normal @ outward).mean() < 0:
                    m.faces, m.normal = m.faces[:, ::-1], -m.normal
                whole = m if whole is None else whole.joined(m)
            # The wafer's edge: at the open side and along the break.
            for kind in ('open', 'break'):
                k = np.linspace(0, 1, 23 if kind == 'open' else 15)
                d = np.linspace(0, 1, 3)
                K, D = np.meshgrid(k, d, indexing='ij')
                if kind == 'open':
                    x, y = sign * (sign * jag[-1] * (1 - K) + (1 - (1 - K) ** 1.25) * .985), np.ones_like(K)
                else:
                    x, y = np.broadcast_to(np.interp(k, ys, jag)[:, None], K.shape), K
                at = place(x, y, leaf, D)
                colour = np.stack([np.full_like(K, .85 if kind == 'open' else .22), np.full_like(K, .85), np.full_like(K, 0. if kind == 'open' else 1.), np.full_like(K, .5)], -1)
                m = sheet(name, at, np.stack([x * .5 + .5, y * .5 * leaf + .5], -1), colour)
                centre = place(np.full_like(K, sign * .5), np.full_like(K, .5), leaf, D).reshape(-1, 3)
                if np.einsum('ij,ij->i', m.normal, m.at - centre).mean() < 0:
                    m.faces, m.normal = m.faces[:, ::-1], -m.normal
                whole = whole.joined(m)
        whole.name = name
        keep(whole)
    # A crumb, for the few that fall.
    crumb = lambda p: np.linalg.norm(p * [1, 1.5, 1.2], axis=1) - .0016 - .0006 * noise(p, 900, 21, 2)
    m = solid('crumb', crumb, [-.003] * 3, [.003] * 3, .00075)
    m.colour[:] = [.35, .9, .8, 0]
    keep(m)
    # The slip: a strip of paper, rolled and unrolled by the shader (r = along, g = across, a = front).
    s, w = np.meshgrid(np.linspace(0, 1, 49), np.linspace(0, 1, 4), indexing='ij')
    keep(sheet('slip', np.stack([(s - .5) * .150, (w - .5) * .030, s * 0], -1), np.stack([s, w], -1), np.stack([s, w, s * 0, s * 0 + 1], -1), turned=True))


# ==== the rooster on a stick ======================================================================================
def rooster():
    """Cast sugar: two halves of a mould, so a flat back-to-back relief with a seam. Poses: licked a third, two thirds, nearly away."""
    unitpx = .00016
    W, H = 640, 760
    X, Y = np.meshgrid((np.arange(W) - W * .5) * unitpx, (np.arange(H) - H * .42) * unitpx)
    P = np.stack([X, Y], -1)
    def disc(c, r): return np.hypot(X - c[0], Y - c[1]) - r
    def egg(c, r, lean=0):
        co, si = np.cos(lean), np.sin(lean)
        x, y = X - c[0], Y - c[1]
        a, b = x * co + y * si, -x * si + y * co
        k = np.hypot(a / r[0], b / r[1])
        return (k - 1) * min(r)
    def limb(points, radii):
        """A chain of tapering strokes."""
        best = np.full(X.shape, 1.)
        for (a, b, ra, rb) in zip(points[:-1], points[1:], radii[:-1], radii[1:]):
            a, b = np.asarray(a), np.asarray(b)
            t = np.clip(((P - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
            best = np.minimum(best, np.hypot(X - a[0] - t * (b - a)[0], Y - a[1] - t * (b - a)[1]) - (ra + (rb - ra) * t))
        return best
    def curl(start, turn, length, bend, n=14):
        """A tail feather's middle line."""
        at, way, out = np.asarray(start, float), turn, [start]
        for k in range(n):
            at = at + np.array([np.cos(way), np.sin(way)]) * length / n
            way += bend / n * (1 + 1.6 * k / n)
            out.append(tuple(at))
        return out
    flow = lambda a, b, k: b + (a - b) * np.clip(.5 + .5 * (b - a) / k, 0, 1) - k * np.clip(.5 + .5 * (b - a) / k, 0, 1) * (1 - np.clip(.5 + .5 * (b - a) / k, 0, 1))
    # He looks to the left (-x). Body, breast, neck, head.
    body = egg((.002, .000), (.0215, .0160), .30)
    body = flow(body, egg((-.009, .004), (.0135, .0150), -.35), .006)
    neck = limb([(-.010, .010), (-.0150, .0225), (-.0165, .0315)], [.0125, .0092, .0078])
    body = flow(body, neck, .007)
    head = disc((-.0170, .0335), .0084)
    body = flow(body, head, .003)
    beak = limb([(-.0225, .0338), (-.0315, .0312)], [.0034, .0007])
    comb = np.minimum.reduce([disc((-.0225, .0415), .0034), disc((-.0178, .0445), .0043), disc((-.0122, .0437), .0040), disc((-.0083, .0398), .0033)])
    wattle = np.minimum(egg((-.0215, .0252), (.0026, .0042), .1), egg((-.0178, .0245), (.0022, .0036), -.1))
    feathers = []
    for turn, length, bend, wide in ((1.52, .047, -1.75, .0052), (1.15, .046, -1.80, .0053), (.78, .041, -1.70, .0052), (.38, .034, -1.45, .0049), (.02, .026, -1.0, .0044)):
        line = curl((.0145, .0040), turn, length, bend)
        k = np.linspace(0, 1, len(line))
        feathers.append(limb(line, wide * (.62 + .60 * np.sin(np.pi * np.clip(k * .93 + .05, 0, 1)) ** .8) * (1 - .45 * k ** 5)))
    tail = np.minimum.reduce(feathers)
    foot = egg((.0010, -.0165), (.0105, .0062), 0)
    shape = body
    for part, k in ((tail, .0022), (comb, .0014), (beak, .0016), (wattle, .0012), (foot, .005)):
        shape = flow(shape, part, k)
    mask = shape < 0
    inside = ndimage.distance_transform_edt(mask) * unitpx - ndimage.distance_transform_edt(~mask) * unitpx
    # The relief: a cushion from the edge in, then the drawing of the mould on top of it.
    def cushion(d, wide, high): return high * np.sqrt(np.clip(1 - (1 - np.clip(d / wide, 0, 1)) ** 2, 0, 1))
    drawing = np.zeros_like(X)
    groove = lambda d, wide, deep: -deep * np.exp(-(d / wide) ** 2)
    for f in feathers:
        drawing += groove(f, .00042, .0010) * (np.clip(X - .011, 0, .004) / .004)
    wing = egg((.0045, .0015), (.0135, .0088), .22)
    drawing += np.where(wing < 0, cushion(-wing, .0040, .0017), 0) + groove(wing, .00045, .0009)
    for k in range(3):
        line = limb([(.0005 + k * .0042, .0068 - k * .0010), (.0060 + k * .0036, -.0005 - k * .0004), (.0148 + k * .0012, -.0012 + k * .0012)], [.0001] * 3)
        drawing += groove(line, .00045, .0010) * (wing < -.0006)
    for k in range(4):
        # The ruff at the neck.
        line = limb([(-.0235 + k * .0052, .0135 - k * .0010), (-.0205 + k * .0040, .0195), (-.0185 + k * .0027, .0245)], [.0001] * 3)
        drawing += groove(line, .00042, .0008) * (neck < .001)
    eye = disc((-.0185, .0347), .0012)
    drawing += np.where(eye < 0, cushion(-eye, .0012, .0011), 0) + groove(eye, .0003, .0007)
    crease = limb([(-.0232, .0332), (-.0300, .0315)], [.0001, .0001])
    drawing += groove(crease, .0003, .0006)
    pebble = egg((.0005, -.0030), (.0150, .0135), .2)
    def worn(t):
        """t 0 as cast, 1 a small smooth pebble: licking takes corners first, then size."""
        if t == 0:
            d, high, mark = inside, .0064, 1.
        else:
            soft = ndimage.gaussian_filter(inside, t * .0050 / unitpx) - t * .0022
            go = np.clip((t - .25) / .75, 0, 1) ** 1.3
            d = soft * (1 - go) - pebble * go
            high, mark = .0064 * (1 + .12 * t), max(0., 1 - 1.9 * t)
        h = cushion(d, .0062 + t * .0062, high) + np.where(d > 0, drawing * .55 * mark * np.clip(d / .0016, 0, 1), 0)
        h = ndimage.gaussian_filter(h, 4 + t * 6)
        far = ndimage.gaussian_filter(d, 1.5)
        def f(p):
            c = [(p[:, 1] / unitpx + H * .42), (p[:, 0] / unitpx + W * .5)]
            hh, dd = (ndimage.map_coordinates(a, c, order=1, mode='nearest') for a in (h, far))
            top = np.abs(p[:, 2]) - hh
            return np.where(dd < -.0012, np.maximum(-dd, top * .5), both(top * .72, -dd - .0002, .0011))
        return f
    # The mould's fine lines as a relief sheet: x and y as in uv, the same for both sides.
    sheets['rooster'] = (ndimage.gaussian_filter(np.where(inside > 0, drawing * np.clip(inside / .0014, 0, 1), 0), 1.2), unitpx, (W, H))
    fields = [worn(0), worn(1.)]
    low, high = [-.036, -.026, -.0085], [.046, .052, .0085]
    for name, cell in (('rooster', .00098), ('rooster far', .0024)):
        m = solid(name, fields[0], low, high, cell)
        # Licked: every corner goes to the nearest place on the smaller shape, by small steps so that none crosses another.
        poses, p = [], m.at
        for t in np.linspace(0, 1, 31)[1:]:
            p = settle(worn(t), p, 7, .0009)
            if round(t * 30) in (10, 20, 30):
                poses.append(p)
        m.poses = poses
        # r = thickness, g = open to light, b = how much is left of the thickness at the end, a = on the seam.
        thin = thickness(fields[0], m, .0135)
        end = Mesh('end', p, m.faces, unit(gradient(fields[1], p)))
        m.colour = np.stack([thin, openness(fields[0], m, .003), thickness(fields[1], end, .0135), np.exp(-(m.at[:, 2] / .0005) ** 2)], 1)
        m.uv = np.stack([(m.at[:, 0] / unitpx + W * .5) / W, (m.at[:, 1] / unitpx + H * .42) / H], 1)
        keep(m)
    # The stick: a split of birch, not quite even.
    k = np.linspace(0, 1, 15)
    path = np.stack([.0010 + .0004 * np.sin(k * 5), -.014 + (-.078) * k, .0003 * np.cos(k * 4)], 1)
    stick = tube('stick', path[::-1], (.00215 + .00012 * np.sin(k * 11))[::-1], 9, [.5, 1, 0, 1])
    cap = np.vstack([path[-1:], stick.at[:10]])
    faces = [[0, i + 1, i + 2] for i in range(9)]
    end = Mesh('stick', cap, faces, np.tile([0, -1., 0], (len(cap), 1)), None, np.tile([.8, .9, 0, 1], (len(cap), 1)))
    a, b, c = (end.at[end.faces[:, k]] for k in range(3))
    if (np.cross(b - a, c - a)[:, 1] > 0).mean() > .5:
        end.faces = end.faces[:, ::-1]
    keep(stick.joined(end))


# ==== sushki ======================================================================================================
def sushki():
    """A small hard ring of dough, boiled, then baked: glazed, darker above, with a split round its waist where it burst."""
    big, thin = .0185, .0072
    def ring(seed):
        def f(p):
            a = np.arctan2(p[:, 1], p[:, 0])
            flat = np.hypot(p[:, 0], p[:, 1])
            uneven = 1 + .045 * np.sin(a * 2 + seed) + .03 * np.sin(a * 3 - seed * 1.7) + .02 * noise(p, 60, seed + 3, 2)
            q = np.stack([(flat - big) / 1.08, p[:, 2] / .94], 1)
            d = np.linalg.norm(q, axis=1) - thin * uneven
            # Where the two ends were joined there is a knuckle.
            d = melt(d, ball(p, [big * np.cos(seed), big * np.sin(seed), .0008], thin * .88), .004)
            split = np.hypot((flat - big - thin * 1.02) * .9, p[:, 2] - .0012 * np.sin(a * 3 + seed)) - .0021 * (.45 + .55 * np.sin(a * 1.5 + seed) ** 2)
            return carve(d, split, .0022)
        return f
    for k, (name, cell, seed) in enumerate((('sushka', .0017, 1.0), ('sushka two', .0017, 3.3), ('sushka far', .0036, 1.0))):
        f = ring(seed)
        m = solid(name, f, [-.029, -.029, -.0105], [.029, .029, .0105], cell)
        a = np.arctan2(m.at[:, 1], m.at[:, 0])
        flat = np.hypot(m.at[:, 0], m.at[:, 1])
        round_ = np.arctan2(m.at[:, 2], flat - big)
        light = openness(f, m, .004)
        crack = np.clip(1 - np.abs(round_) / .42, 0, 1) * np.clip((.985 - light) * 4, 0, 1)
        # r = baked (the upper side darker), g = open to light, b = the pale inside of the split, a = 1.
        baked = np.clip(.42 + .40 * m.normal[:, 2] + .25 * noise(m.at, 120, 5 + k), 0, 1)
        m.colour = np.stack([baked, light, crack, np.ones(len(m.at))], 1)
        m.uv = np.stack([a / TAU * 3, round_ / TAU + .5], 1)
        keep(m)


# ==== hot chestnuts ===============================================================================================
def nut_field(p):
    """Broad and flat-bottomed, one side flatter, drawn to a point at the top."""
    q = p / [.0150, .0135, .0112]
    r = np.linalg.norm(q, axis=1)
    up = q[:, 1] / np.maximum(r, 1e-9)
    point = .30 * np.clip(up, 0, 1) ** 7
    flat = both((r - 1 - point) * .0112, (-p[:, 1] - .0098), .004)
    flat = both(flat, p[:, 2] - .0086, .0045)
    return flat - .00022 * noise(p * [1, .35, 1], 260, 31, 2)

def chestnuts():
    def cut(p):
        """The cross cut into the shell before roasting, its lips curled open by the heat."""
        a = np.abs(p[:, 0] + p[:, 1] * .15 - .0006) - .0017 * np.sqrt(np.clip(1 - np.abs(p[:, 1] - .001) / .0092, 0, 1))
        b = np.abs(p[:, 1] - p[:, 0] * .12 - .001) - .0014 * np.sqrt(np.clip(1 - np.abs(p[:, 0]) / .0098, 0, 1))
        reach = np.maximum(np.abs(p[:, 0]) - .0096, np.abs(p[:, 1] - .001) - .0090)
        return np.maximum(np.minimum(a, b), np.maximum(reach, .0045 - p[:, 2]))
    def shell(p):
        body = nut_field(p)
        c = cut(p)
        curl = .0011 * np.exp(-np.clip(c, 0, None) / .0014) * (p[:, 2] > 0)
        return carve(body - curl, np.maximum(c, -(body + .0015)), .0008)
    for name, cell in (('chestnut', .00095), ('chestnut far', .0030)):
        m = solid(name, shell, [-.020, -.016, -.016], [.020, .022, .016], cell)
        depth = np.clip(-nut_field(m.at) / .0014, 0, 1) * (m.at[:, 2] > .002)
        scar = np.clip((-.0066 - m.at[:, 1]) / .0014, 0, 1) * np.clip(1.25 - np.hypot(m.at[:, 0] / .0105, m.at[:, 2] / .0085), 0, 1) ** .3
        # r = the pale scar at its foot, g = open to light, b = the golden flesh in the cut, a = towards the point.
        m.colour = np.stack([np.clip(scar, 0, 1), openness(shell, m, .003), depth, np.clip(m.at[:, 1] / .018 + .5, 0, 1)], 1)
        m.uv = np.stack([np.arctan2(m.at[:, 0], m.at[:, 2]) / TAU + .5, m.at[:, 1] / .034 + .5], 1)
        keep(m)
    def kernel(p):
        folds = .0007 * np.abs(noise(p * [1, .5, 1], 150, 41, 2)) + .0009 * np.exp(-(p[:, 0] / .0007) ** 2) * (p[:, 1] > -.004)
        return nut_field(p * 1.12) / 1.12 + folds
    m = solid('kernel', kernel, [-.016, -.014, -.014], [.016, .020, .014], .0014)
    m.colour = np.stack([thickness(kernel, m, .022), openness(kernel, m, .0025), np.zeros(len(m.at)), np.ones(len(m.at))], 1)
    keep(m)
    # Two halves of an empty shell, for the peel that falls.
    def half(p):
        s = nut_field(p)
        return both(np.maximum(s, -(s + .0017)), -p[:, 0] + .0006 * np.sin(p[:, 1] * 900) + .0004 * np.sin(p[:, 2] * 1300), .0003)
    m = solid('shell', half, [-.003, -.016, -.016], [.020, .022, .016], .00085)
    inner = (np.einsum('ij,ij->i', m.normal, unit(gradient(nut_field, m.at))) < 0).astype(float)
    m.colour = np.stack([np.zeros(len(m.at)), openness(half, m, .003), np.zeros(len(m.at)), 1 - inner], 1)
    keep(m)
    # The cone: a sheet rolled up, its edge overlapping, its rim a little crumpled, its tip folded over.
    long, wide, turns = .118, .041, 1.18
    u, v = np.meshgrid(np.linspace(0, 1, 61), np.linspace(0, 1, 19), indexing='xy')
    a = u * TAU * turns
    lap = u * turns
    r = (.0016 + (wide - .0016) * v ** .96) * (1 + .018 * np.sin(a * 3 + 1) * v ** 2 + .012 * np.sin(a * 7) * v ** 4) + .0009 * (lap - .5)
    y = (v - .5) * long + .0042 * np.sin(a + .6) * v ** 5 + .0015 * np.sin(a * 5 + 2) * v ** 8
    lean = .004 * (1 - v) ** 3
    at = np.stack([r * np.cos(a) + lean, y, r * np.sin(a)], -1)
    # r = along the rim, g = open to light (dark at the bottom inside), b = the overlap, a = outside.
    over = np.exp(-((u - (1 - 1 / turns) * .5) / .5) ** 2) * 0 + (lap > 1) * 1.
    uv = np.stack([u, v], -1)
    outer = sheet('paper cone', at, uv, np.stack([u, .55 + .45 * v, over, u * 0 + 1], -1))
    if np.einsum('ij,ij->i', outer.normal, outer.at * [1, 0, 1]).mean() < 0:
        outer.faces, outer.normal = outer.faces[:, ::-1], -outer.normal
    inner = Mesh('paper cone', outer.at - outer.normal * .0004, outer.faces[:, ::-1], -outer.normal, outer.uv, outer.colour * [1, 1, 1, 0] + [0, 0, 0, 0])
    inner.colour[:, 1] = np.clip(v.ravel() * 1.15 - .15, .05, 1)
    keep(outer.joined(inner))


if __name__ == '__main__':
    for step in (mandarin, segments, peel, cookie, rooster, sushki, chestnuts):
        step()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / 'Mod/Goods/goods.bin'
    out.parent.mkdir(parents=True, exist_ok=True)
    write(out, made)
    for m in made:
        print(f'{m.name:14} {len(m.at):6} corners {len(m.faces):6} faces {len(m.poses):2} poses   {(np.ptp(m.at, axis=0) * 100).round(1)} cm')
    print(out, out.stat().st_size)
