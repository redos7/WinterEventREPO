"""Small pictures many pieces share: feather, fur, petal, lace, swatches. Drawn hair by hair, large, then brought down."""
from math import pi, tau, sin, cos
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
from host_sculpt import flood, Card, Sheet, lin, mix, noise, smooth, blur, curl, spline, unit


class Ink:
    """Strokes with a brightness and a height, SS times too large."""
    SS = 4

    def __init__(s, h, w):
        s.h, s.w = h, w; k = s.SS
        s.a, s.v = Image.new('L', (w * k, h * k), 0), Image.new('L', (w * k, h * k), 0)
        s.da, s.dv = ImageDraw.Draw(s.a), ImageDraw.Draw(s.v)

    def stroke(s, P, w0, w1, bright):
        """bright: a number or (root, tip), 0..1"""
        P = np.asarray(P, float) * s.SS; n = len(P); b = bright if isinstance(bright, tuple) else (bright, bright)
        for i in range(n - 1):
            t = i / max(1, n - 2); w = max(1, int(round((w0 + (w1 - w0) * t) * s.SS))); c = int(255 * np.clip(b[0] + (b[1] - b[0]) * t, 0, 1))
            q = [tuple(P[i]), tuple(P[i + 1])]
            s.da.line(q, fill=255, width=w); s.dv.line(q, fill=c, width=w)

    def out(s):
        f = lambda im: np.asarray(im.resize((s.w, s.h), Image.BOX), float) / 255
        a, v = f(s.a), f(s.v); return a, np.where(a > .02, v / np.maximum(a, .02), 0)


def feather(name, h, w, seed):
    """An ostrich plume, its foot below: a quill and long soft barbs in tufts that fall apart towards their ends."""
    r = np.random.default_rng(seed); I = Ink(h, w); mid = lambda t: w / 2 + 5 * sin(t * 3 + seed)
    foot, tip = h - 4, 16
    for q in (0, 1, 2):                                       # three layers, the lowest dark
        n = (330, 330, 200)[q]
        for side in (-1, 1):
            for i in np.linspace(0, 1, n):
                t = np.clip(i + r.normal(0, .006), 0, 1); y = foot + (tip - foot) * (.05 + .95 * t)
                tuft = np.floor(t * 17 + side * .3 + q * .4); g = np.random.default_rng(int(tuft) * 7 + (side + 1) * 31 + seed * 101 + q * 13)
                full = min(1, .34 + 2.4 * t) * (1 - t ** 1.7 * .86)
                l = (w * .47) * full * g.uniform(.72, 1.02) * r.uniform(.80, 1.02) * (1.04 - .10 * q)
                a = (.62 + .55 * t + g.normal(0, .10) + r.normal(0, .05))          # how much it leans to the tip
                u = np.linspace(0, 1, 9); x = mid(t) + side * l * u * np.cos(a * (1 - .5 * u)); yy = y - l * np.sin(a) * u + l * .34 * u ** 2.2
                b = (.12, .34, .66)[q] * r.uniform(.6, 1.35)
                I.stroke(np.stack((x, yy), 1), 1.9, .8, (b * .50, b * 1.25))
    y = np.linspace(foot, tip + 10, 40); I.stroke(np.stack((mid((foot - y) / (foot - tip)) if False else np.array([mid(k) for k in (foot - y) / (foot - tip)]), y), 1), 3.2, .9, .75)
    a, v = I.out(); c = Card(name, h, w); c.hole = np.clip(a * 1.6, 0, 1)
    tint = mix(lin('#040204'), lin('#41212f'), np.clip(v * 1.2, 0, 1) ** 1.9); tint = mix(tint, lin('#1c0610'), .25 * noise((h, w), 60, 3, seed))
    c.albedo = tint; c.height = blur(v, .6) * 2.6; c.rough[:] = .34 + .3 * (1 - v); c.give = .9 * v; c.ao = np.clip(.45 + .75 * v, 0, 1)
    return c


def fur(name, h, w, seed):
    """A lock of long hair, its root above: single hairs with air between them, that lean together towards a few points. No solid piece anywhere, so that no outline of a tuft can be seen."""
    r = np.random.default_rng(seed); I = Ink(h, w); heads = [(r.uniform(.16, .84), r.uniform(.80, .99)) for _ in range(4)]
    for q in range(3):
        for i in range((62, 70, 52)[q]):
            x0 = float(np.clip(r.normal(.5, .23), .03, .97)); k = int(np.argmin([abs(x0 - e[0]) + r.uniform(0, .30) for e in heads])); hx, hy = heads[k]; y0 = r.uniform(0, .34) ** 1.1
            l = (hy - y0) * r.uniform(.62, 1.0) * (1 - .55 * abs(x0 - .5) ** 1.4); u = np.linspace(0, 1, 12); sway = r.normal(0, .030)
            x = x0 + (hx - x0) * u ** 1.5 * .72 + sway * np.sin(u * 3.4 + r.uniform(0, 2)); y = y0 + l * u
            b = (.42, .66, .88)[q] * r.uniform(.86, 1.12); I.stroke(np.stack((x * (w - 6) + 3, y * (h - 6) + 2), 1), 1.75, .75, (b * .82, b))
    a, v = I.out(); c = Card(name, h, w); v = flood(v[..., None], a > .45)[..., 0]; c.hole = np.clip(a * 1.15, 0, 1)
    c.albedo = mix(mix(lin('#8d7a6c'), lin('#cbb9aa'), smooth(.32, .64, v)), lin('#eaddd0'), smooth(.62, .96, v))
    c.height = blur(v, .8) * .8; c.rough[:] = .92; c.give = np.full((h, w), .30); c.ao = np.ones((h, w))
    return c


def petal(name, h, w):
    """Foot below. Velvety, dark at the foot, a thin light edge."""
    c = Card(name, h, w); y, x = np.mgrid[0:h, 0:w]; u = 1 - y / (h - 1); v = 2 * x / (w - 1) - 1
    vein = .5 + .5 * np.sin(v * 26 / (.5 + .7 * u) + 1.5 * np.sin(u * 4)); n = noise((h, w), 34, 4, 5)
    c.albedo = mix(mix(lin('#23020a'), lin('#86081c'), smooth(.02, .55, u)), lin('#c41c34'), smooth(.55, 1, u) * (.35 + .5 * n)) * (1 - .16 * vein[..., None] * (1 - u[..., None]) - .10 * n[..., None])
    c.height = vein * .8 + n * 2; c.rough[:] = .74; c.give = np.full((h, w), .16); c.ao = np.clip(.30 + .85 * smooth(0, .7, u), 0, 1)
    return c


LACE = (.36, .150)                                            # metres of the drawn piece: along (it repeats), across


def lace_art(cache, h=420, w=1008):
    """(cover, height in mm): roses, leaves and scrolls on a net; the straight side above, scallops below. Repeats along."""
    f = Path(cache) / 'lace.npz'
    if f.exists(): z = np.load(f); return z['c'], z['h']
    L, B = LACE; X, Y = np.meshgrid((np.arange(w) + .5) / w * L, (np.arange(h) + .5) / h * B); H = np.zeros((h, w)); C = np.zeros((h, w))
    def put(z, grow=.0002):
        nonlocal H, C; H = np.maximum(H, z * 1000); C = np.maximum(C, np.clip(z / .0004, 0, 1))
    def draw(kind, path, width):
        path = np.asarray(path, float)
        for o in (-L, 0, L):
            q = path + (o, 0)
            if q[:, 0].max() < -.02 or q[:, 0].min() > L + .02: continue
            put(getattr(Sheet(X, Y), kind)(q, width, 90))
    # The net: small six-sided meshes.
    p = .0082; a = np.stack([np.cos(tau * (X * cos(k) + Y * sin(k)) / p) for k in (0, tau / 6, tau / 3)], -1).sum(-1); net = a < -.72
    C = np.maximum(C, np.where(net & (Y < B * .80), .85, 0)); H = np.maximum(H, np.where(net, .25, 0))
    def flower(x, y, r, turn=0.):
        for k in range(6):                                    # outlined petals, hatched
            t = turn + tau * k / 6; d = np.array((cos(t), sin(t))); n = np.array((-d[1], d[0]))
            out = [np.array((x, y)) + d * r * (.24 + .76 * sin(pi * u) ** .6) * 1. + n * r * .46 * -cos(pi * u) * sin(pi * u) ** .3 for u in np.linspace(.03, .97, 16)]
            draw('cord', out, .00135)
            for m in (-.22, 0, .22): draw('cord', [np.array((x, y)) + d * r * .30 + n * r * m * .5, np.array((x, y)) + d * r * .86 + n * r * m], .0007)
        c = [(x + r * .20 * cos(t), y + r * .20 * sin(t)) for t in np.linspace(0, tau, 18)]; draw('cord', c, .0017); draw('cord', [(x, y), (x + .0002, y)], .0022)
    for x0 in (.06, .18, .30):
        big = abs(x0 - .18) < .01; r = .032 if big else .026; y0 = .088 if big else .076
        flower(x0, y0, r, .3 if big else .8)
        for s in (-1, 1):
            draw('cord', curl((x0 + s * .040, y0 - .030), .017, 1.0 if s > 0 else pi - 1.0, s * 1.4, 40), .0014)
            for k, (dx, dy, t) in enumerate(((.034, .010, .5), (.030, .030, 1.0), (.046, -.006, .1))):
                e = np.array((x0 + s * dx, y0 + dy)); d = np.array((s * cos(t), sin(t))); n = np.array((-d[1], d[0]))
                draw('leaf', [e, e + d * .012 + n * s * .003, e + d * .025], lambda u: .0056 * sin(pi * min(1, .12 + .88 * u)) + .0004)
    for x0 in (0., .12, .24): flower(x0, .036, .015, .2)
    draw('cord', [(-.02, .005), (L + .02, .005)], .0024); draw('cord', [(-.02, .0105), (L + .02, .0105)], .0010)
    n = 9                                                     # scallops with picots
    for k in range(n):
        x0 = (k + .5) * L / n; q = [(x0 + .0200 * cos(t), .118 + .022 * sin(t)) for t in np.linspace(pi, 0, 22)]; draw('cord', q, .0021)
        draw('cord', [(x0 + .0135 * cos(t), .117 + .013 * sin(t)) for t in np.linspace(pi, 0, 16)], .0010)
        for t in np.linspace(pi * .94, pi * .06, 6): c = (x0 + .0245 * cos(t), .118 + .0268 * sin(t)); draw('cord', [c, (c[0] + .0001, c[1])], .0020)
    np.savez_compressed(f, c=C, h=H); return C, H


def lace_at(art, along, across):
    """Sampled at metres."""
    along, across = np.broadcast_arrays(np.asarray(along, float), np.asarray(across, float)); C, H = art; h, w = C.shape; q = [np.clip(across / LACE[1], 0, .9999) * h - .5, (along / LACE[0] % 1) * w - .5]
    f = lambda A: nd.map_coordinates(A, q, order=1, mode='grid-wrap')
    on = (across >= 0) & (across < LACE[1]); return f(C) * on, f(H) * on


def swatch(name, size, colour, metal=0., rough=.4, give=0., seed=0, wear=.12, glow=None, height=0.):
    c = Card(name, size, size); n = noise((size, size), size / 5, 4, seed)
    c.albedo = np.clip(lin(colour)[None, None] * (1 - wear + 2 * wear * n[..., None]), 0, 1); c.metal[:] = metal; c.rough = np.clip(rough + .18 * (n - .5), .04, 1); c.give[:] = give; c.height = n * height
    if glow: c.glow[:] = lin(glow)
    return c


if __name__ == '__main__':
    import sys
    S = [feather('a', 560, 170, 1), feather('b', 560, 170, 2), fur('f', 220, 130, 3), fur('g', 220, 130, 4), petal('p', 180, 170)]; C, H = lace_art(sys.argv[1])
    from host_sculpt import srgb
    im = np.full((1000, 1040, 3), .35); x = 6
    for c in S: q = c.hole[..., None]; im[6:6 + c.h, x:x + c.w] = srgb(c.albedo * 2) * q + im[6:6 + c.h, x:x + c.w] * (1 - q); x += c.w + 8
    im[576:996, 6:1014] = mix(np.full((420, 1008, 3), .62), np.full((420, 1008, 3), .05), C) * (.75 + .25 * np.minimum(H, 1))[..., None]
    Image.fromarray((np.clip(im, 0, 1) * 255).astype('u1')).save(sys.argv[2], quality=92)
