"""Embroidery, lace and neon of the two host gowns, as distance fields in two channels.

python3 gown_art.py [out-dir]            (numpy, pillow; fonts from Mod/FestiveFonts)
art3.png 2048x1024: left half the back of the mantle, one metre square; right half, from the top: the running scroll of the
hem (.64 x .16 m, repeats), the laurel of the front edges (.64 x .128 m, repeats), the doublet's scroll (.32 x .32 m), a sprig.
art4.png 1024x512: upper half the neon word, lower half the lace (repeats).
R: distance to the edge of the thread, .5 on it, brighter inside. G: grooves between the stitches, dark in them. A: the padding under the thread.
source/lion.png: "Meuble heraldique Lion" from Wikimedia Commons, public domain.
"""
import sys
from math import pi, tau, sin, cos, atan2, hypot
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / 'Mod/HostSuits'
SS = 3


def edt1(f):
    """Lower envelope of parabolas, one line."""
    n = len(f)
    v = np.zeros(n, int); z = np.empty(n + 1); k = 0
    z[0], z[1] = -1e20, 1e20
    for q in range(1, n):
        s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2 * q - 2 * v[k])
        while s <= z[k]:
            k -= 1
            s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2 * q - 2 * v[k])
        k += 1
        v[k] = q; z[k] = s; z[k + 1] = 1e20
    idx = np.searchsorted(z[1:k + 1], np.arange(n), side='left')
    return (np.arange(n) - v[idx]) ** 2 + f[v[idx]]


def distance(mask, reach):
    """Distance in pixels to the nearest set pixel, up to reach (separable, exact)."""
    big = float((reach + 2) ** 2)
    f = np.where(mask, 0., big)
    r = int(reach) + 1
    g = np.full(f.shape, big)
    for d in range(-r, r + 1):           # columns
        s = np.full(f.shape, big)
        if d >= 0:
            s[d:] = f[:f.shape[0] - d]
        else:
            s[:d] = f[-d:]
        g = np.minimum(g, s + d * d)
    h = np.full(f.shape, big)
    for d in range(-r, r + 1):
        s = np.full(f.shape, big)
        if d >= 0:
            s[:, d:] = g[:, :f.shape[1] - d]
        else:
            s[:, :d] = g[:, -d:]
        h = np.minimum(h, s + d * d)
    return np.sqrt(np.minimum(h, big))


def field(img, reach):
    """A mask drawn SS times too large -> distance field at size, reach in final pixels."""
    a = np.asarray(img) > 127
    d = distance(~a, reach * SS) - distance(a, reach * SS)
    d = d / SS
    h, w = d.shape
    d = d.reshape(h // SS, SS, w // SS, SS).mean((1, 3))
    return np.clip(.5 + .5 * d / reach, 0, 1)


class Sheet:
    def __init__(s, w, h, wrap=False):
        s.w, s.h, s.wrap = w, h, wrap
        s.gold = Image.new('L', (w * SS, h * SS), 0)
        s.cut = Image.new('L', (w * SS, h * SS), 255)
        s.g, s.c = ImageDraw.Draw(s.gold), ImageDraw.Draw(s.cut)

    def places(s):
        return (-s.w, 0, s.w) if s.wrap else (0,)

    def poly(s, P, fill=255, on=None):
        for o in s.places():
            (on or s.g).polygon([((x + o) * SS, y * SS) for x, y in P], fill=fill)

    def stroke(s, P, w0, w1=None, fill=255, on=None):
        P = np.array(P, float)
        n = len(P)
        for i in range(n - 1):
            k = max(2, int(np.hypot(*(P[i + 1] - P[i])) * SS / 2))
            for j in range(k):
                t = (i + j / k) / (n - 1)
                r = (w0 + ((w1 if w1 is not None else w0) - w0) * t) * SS / 2
                x, y = P[i] + (P[i + 1] - P[i]) * j / k
                for o in s.places():
                    (on or s.g).ellipse(((x + o) * SS - r, y * SS - r, (x + o) * SS + r, y * SS + r), fill=fill)

    def groove(s, P, w0, w1=None):
        s.stroke(P, w0, w1, 0, s.c)

    def dot(s, x, y, r):
        s.stroke([(x, y), (x + .1, y)], r * 2)

    def leaf(s, x, y, a, long, wide, bend=0., rib=True):
        """Angle in degrees, 0 to the right, up is positive; the leaf bends towards its tip."""
        a = -a * pi / 180
        mid, L, R = [], [], []
        px, py, d = x, y, a
        n = 14
        for i in range(n + 1):
            u = i / n
            w = wide * .5 * sin(pi * min(1, .06 + .94 * u) ** .8) ** .9 if i < n else 0
            mid.append((px, py))
            L.append((px - sin(d) * w, py + cos(d) * w)); R.append((px + sin(d) * w, py - cos(d) * w))
            px += cos(d) * long / n; py += sin(d) * long / n
            d -= bend * pi / 180 / n
        s.poly(L + R[::-1])
        if rib:
            s.groove(mid[2:-3], max(1.6, wide * .11), 1.2)

    def curl(s, x, y, r, a0, turns, way, w0, w1, ball=1.5):
        """A spiral that begins at (x, y) heading a0 degrees and winds in."""
        a = -a0 * pi / 180
        nx, ny = -sin(a) * way, cos(a) * way          # towards its middle
        cx, cy = x + nx * r, y + ny * r
        s0 = atan2(y - cy, x - cx)
        P = []
        for t in np.linspace(0, 1, int(40 * turns) + 8):
            q = s0 + way * turns * tau * t
            k = r * (1 - .80 * t ** .85)
            P.append((cx + k * cos(q), cy + k * sin(q)))
        s.stroke(P, w0, w1)
        s.dot(*P[-1], w1 * ball)
        return P

    def spiral(s, x, y, r, a0, turns, way, w0, w1, flower=0):
        """Begins at (x, y) heading a0 degrees; way 1 winds to the right hand, -1 to the left."""
        a = -a0 * pi / 180
        cx, cy = x - sin(a) * way * r, y + cos(a) * way * r
        q0 = atan2(y - cy, x - cx)
        P = []
        for t in np.linspace(0, 1, 48):
            q = q0 + way * turns * tau * t
            k = r * (1 - .66 * t ** .9)
            P.append((cx + k * cos(q), cy + k * sin(q)))
        s.stroke(P, w0, w1)
        if flower:
            for i in range(5):
                s.leaf(cx, cy, 90 + 72 * i, flower, flower * .74, 0, False)
            s.groove([(cx + flower * .34 * cos(t), cy + flower * .34 * sin(t)) for t in np.linspace(0, tau, 24)], 3)
        else:
            s.dot(*P[-1], w1 * 1.5)
        return P

    def sprays(s, P, count, long, wide, lean, small=1.):
        """Pairs of leaves along a stem, and one at its end."""
        n = len(P)
        for i in range(count):
            k = 2 + int((n - 6) * i / (count - 1))
            f = 1 - (1 - small) * i / count
            for q in (-1, 1):
                s.leaf(*P[k], heading(P, k) + q * lean, long * f, wide * f, -q * lean * .7)
        s.leaf(*P[-1], heading(P, n - 2), long * small * .8, wide * small)

    def out(s, reach):
        g = np.asarray(s.cut, float) / 255
        g = g.reshape(s.h, SS, s.w, SS).mean((1, 3))
        g = np.asarray(Image.fromarray((g * 255).astype('u1')).filter(ImageFilter.GaussianBlur(.7)), float) / 255
        # Padding: how far from the edge or from a groove, broad and soft.
        pad = np.minimum(np.asarray(s.gold), np.asarray(s.cut)) > 127
        small = np.asarray(Image.fromarray((pad * 255).astype('u1')).resize((s.w, s.h), Image.BOX)) > 127
        d = np.minimum(distance(~small, 34.), 34.) / 34.
        d = np.sqrt(np.clip(1 - (1 - d) ** 2, 0, 1))
        d = np.asarray(Image.fromarray((d * 255).astype('u1')).filter(ImageFilter.GaussianBlur(2.2)), float) / 255
        return field(s.gold, reach), g, d


def heading(P, k):
    a, b = P[max(k - 1, 0)], P[min(k + 1, len(P) - 1)]
    return atan2(-(b[1] - a[1]), b[0] - a[0]) * 180 / pi


def wave(x0, x1, y, amp, period, n=200, ph=0.):
    return [(x, y + amp * sin(tau * (x - x0) / period + ph)) for x in np.linspace(x0, x1, n)]


REACH = 12.


def back():
    """1 px = 1 mm. Middle at x 512. Row 0 is 1.12 m above the ground, row 1023 .096 m."""
    s = Sheet(1024, 1024)
    lion = Image.open(HERE / 'source/lion.png').convert('RGBA')
    A = np.asarray(lion, float)
    solid = A[..., 3] > 127
    dark = solid & (A[..., :3].max(2) < 110)
    H = 545
    W = round(H * lion.width / lion.height)
    big = (W * SS, H * SS)
    m = Image.fromarray((solid * 255).astype('u1')).resize(big, Image.LANCZOS)
    line = Image.fromarray((dark * 255).astype('u1')).resize(big, Image.LANCZOS)
    x0, y0 = (512 - W // 2 + 4) * SS, 146 * SS
    # Heavier than the drawing: it is padded embroidery.
    s.gold.paste(255, (x0, y0), m)
    s.gold = s.gold.filter(ImageFilter.MaxFilter(SS * 2 + 1))
    s.g = ImageDraw.Draw(s.gold)
    # The outline belongs to the gold; only lines inside are grooves.
    inside = np.asarray(m.filter(ImageFilter.MinFilter(SS * 4 + 1)), float) / 255
    s.cut.paste(0, (x0, y0), Image.fromarray((np.asarray(line, float) * inside).astype('u1')).filter(ImageFilter.MaxFilter(SS * 1 | 1)))
    s.c = ImageDraw.Draw(s.cut)
    # A small crown above it.
    cx, cy = 512, 122
    s.poly([(cx - 74, cy), (cx + 74, cy), (cx + 70, cy - 26), (cx - 70, cy - 26)])
    s.groove([(cx - 66, cy - 27), (cx + 66, cy - 27)], 4)
    for i in range(5):
        k = i - 2
        x = cx + k * 34
        h = (92, 70, 62)[abs(k)]
        lean = k * 9
        s.poly([(x - 17, cy - 24), (x + 17, cy - 24), (x + lean, cy - h)])
        s.dot(x + lean, cy - h - 6, 9)
        s.groove([(x, cy - 13), (x + .1, cy - 13)], 9)
    # Two branches of laurel round it.
    for w in (-1, 1):
        P = []
        for a in np.linspace(-1.28, .98, 60):
            P.append((512 + w * 338 * cos(a) ** .8, 436 - 352 * sin(a)))
        s.stroke(P, 11, 5)
        s.sprays(P, 13, 90, 34, 40, .72)
    # Where the branches meet: a fleur between two scrolls.
    y = 772
    s.leaf(512, y + 10, 90, 84, 44)
    for w in (-1, 1):
        a = lambda d: d if w > 0 else 180 - d
        s.leaf(512 + w * 6, y + 8, a(38), 84, 34, w * -50)
        s.spiral(512 + w * 8, y + 16, 40, a(-6), 1.3, -w, 13, 6)
    s.dot(512, y + 20, 16)
    return s.out(REACH)


def border():
    """The running scroll. 1600 px a metre: 1024 = .64 m, 256 = .16 m."""
    s = Sheet(1024, 256, True)
    s.stroke(wave(0, 1024, 126, 52, 512), 15)
    for i in range(4):
        w = 1 if i % 2 == 0 else -1
        x0 = i * 256 + 6                    # on the middle line, going down for w > 0
        y0 = 126 + w * 8
        a = lambda d: d * w
        # A branch leaves the stem and winds into the hollow beside it, with a flower in its middle.
        P = s.spiral(x0 + 26, y0 + w * 26, 64, a(-4), 1.22, w * -1, 14, 8, flower=26)
        for k, l in ((6, 58), (13, 56), (20, 48), (27, 40)):
            d = heading(P, k)
            s.leaf(*P[k], d + a(-48), l, l * .46, a(44))
        s.leaf(x0 + 116, 126 + w * 50, a(-28), 66, 30, a(56))
        s.leaf(x0 + 118, 126 + w * 50, a(-78), 44, 24, a(-40))
        s.leaf(x0 + 190, 126 + w * 34, a(2), 58, 26, a(-54))
    s.stroke([(0, 242), (1024, 242)], 10)
    s.stroke([(0, 10), (1024, 10)], 7)
    return s.out(REACH)


def laurel():
    """The branch that climbs the front edges. 1024 = .64 m, 205 = .128 m."""
    s = Sheet(1024, 192, True)
    P = wave(0, 1024, 96, 9, 512)
    s.stroke(P, 9)
    for i in range(12):
        x = 20 + i * 1024 / 12
        y = 96 + 9 * sin(tau * x / 512)
        for q in (-1, 1):
            s.leaf(x, y, q * 40, 104, 33, -q * 30)
        s.dot(x + 44, y + (54 if i % 2 else -54) * .98, 8)
    return s.out(REACH)


def scroll():
    """The doublet's: mirrored about the middle by the surface. 1600 px a metre, 512 = .32 m; it grows from the lower left."""
    s = Sheet(512, 576)
    P = [(84 + 34 * sin(t * 5.4) + 30 * t, 566 - 540 * t) for t in np.linspace(0, 1, 60)]
    s.stroke(P, 18, 9)
    for k, r, way, ang in ((8, 86, -1, 8), (30, 74, -1, 6), (47, 50, -1, 12)):
        Q = s.spiral(P[k][0], P[k][1], r, ang, 1.3, way, 16, 8, flower=r * .40)
        for j in (5, 11, 17, 23, 30):
            l = r * (1.0 - .010 * j)
            s.leaf(*Q[j], heading(Q, j) - 46, l, l * .44, 46)
    for k in (4, 14, 22, 36, 43, 53):
        s.leaf(*P[k], heading(P, k) + 46, 76, 32, -46)
    s.leaf(*P[-1], heading(P, 58), 40, 26)
    return s.out(REACH)


def lay(sheet, x, y, parts):
    r, g, d = parts
    h, w = r.shape
    sheet[y:y + h, x:x + w, 0] = r
    sheet[y:y + h, x:x + w, 1] = g
    sheet[y:y + h, x:x + w, 3] = d


def king():
    S = np.zeros((1024, 2048, 4)); S[..., 1] = 1
    lay(S, 0, 0, back())
    lay(S, 1024, 0, border())
    lay(S, 1024, 256, laurel())
    lay(S, 1024, 448, scroll())
    return S


def word():
    """1024 x 256. The tube: bright along its middle line, R; the halo reaches 40 px."""
    f = ImageFont.truetype(str(ROOT / 'Mod/FestiveFonts/Pacifico-Regular.ttf'), 220 * SS)
    t = '\u044d\u0440\u043e\u0442\u0438\u043a\u0430'
    b = f.getbbox(t)
    im = Image.new('L', (b[2] - b[0] + 8, b[3] - b[1] + 8), 0)
    ImageDraw.Draw(im).text((4 - b[0], 4 - b[1]), t, 255, font=f)
    W, H = 930, 196
    k = min(W * SS / im.width, H * SS / im.height)
    # Drawn wide to fill its sash: a sign is read by its width.
    im = im.resize((W * SS, min(H * SS, round(im.height * k * 1.12))), Image.LANCZOS)
    c = Image.new('L', (1024 * SS, 256 * SS), 0)
    c.paste(im, ((c.width - im.width) // 2, (c.height - im.height) // 2))
    r = field(c, 40.)
    print('word', im.width / SS, im.height / SS, 'font keeps its shape by', round(im.width / im.height / (b[2] / (b[3] - b[1])), 2))
    return r, np.ones_like(r), r


def lace():
    """Flowers on a net, a scalloped lower edge. 1024 = .40 m, 256 = .10 m."""
    s = Sheet(1024, 256, True)
    for x in np.arange(0, 1024, 32):                     # the net
        s.stroke([(x, 0), (x + 85, 170)], 3.4); s.stroke([(x, 0), (x - 85, 170)], 3.4)
    s.stroke([(0, 8), (1024, 8)], 12)
    for i in range(4):
        x = 128 + i * 256
        arc = [(x + 128 * cos(a), 168 + 70 * sin(a)) for a in np.linspace(pi, 0, 40)]
        s.stroke(arc, 9)
        s.stroke([(x + 108 * cos(a), 166 + 52 * sin(a)) for a in np.linspace(pi, 0, 40)], 4)
        for j in range(11):
            a = pi - pi * (j + .5) / 11
            s.dot(x + 134 * cos(a), 170 + 78 * sin(a), 8)
        for j in range(6):                              # a rose
            s.leaf(x, 128, 90 + j * 60, 56, 46, 20)
        s.dot(x, 128, 14)
        for q in (-1, 1):
            s.leaf(x + q * 50, 150, 90 - q * 62, 74, 30, q * 40)
            s.leaf(x + q * 44, 104, 90 - q * 38, 72, 28, q * -36)
        for j in range(5):
            s.leaf(x + 128, 66, 90 + j * 72, 34, 28, 20)
        s.dot(x + 128, 66, 9)
    return s.out(8.)


def lady():
    S = np.zeros((512, 1024, 4)); S[..., 1] = 1
    lay(S, 0, 0, word())
    lay(S, 0, 256, lace())
    return S


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    for n, f in (('art3', king), ('art4', lady)):
        S = f()
        Image.fromarray((S * 255).round().astype('u1')).save(OUT / f'{n}.png', optimize=True)
        print(n, S.shape, (OUT / f'{n}.png').stat().st_size)
