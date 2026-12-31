#!/usr/bin/env python3
"""The great tree's needle sheet (Mod/GreatTree): eight sprays of spruce, every needle drawn by rule with its depth.

needles.py <out folder>
  needles.png   RGB colour of the needles and twigs, A coverage (cut out at one half)
  needles-n.png RG normal in the sheet's plane, B how deep it lies (0 buried, 1 on top), A how much snow it carries
Cells: four across, two down, 512 x 1024 each; a spray grows from the middle of the cell's lower edge upwards.
No picture was used: everything comes from the numbers below and one seed.
"""
import sys, math, pathlib
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt

CW, CH = 512, 1024            # one cell
PX = 1500.0                   # pixels to the metre: a spray is some 65 cm long
rng = np.random.default_rng(20261230)


class Cell:
    def __init__(self):
        self.z = np.full((CH, CW), -1e9, np.float32)
        self.rgb = np.zeros((CH, CW, 3), np.float32)
        self.n = np.zeros((CH, CW, 3), np.float32); self.n[..., 2] = 1
        self.a = np.zeros((CH, CW), np.float32)

    def stroke(self, p, q, r0, r1, colour, tip=None):
        """A tapering round stick from p to q (x right, y up, z to the eye; metres). `tip`: colour at its end."""
        ax, ay = p[0] * PX + CW / 2, CH - 1 - p[1] * PX
        bx, by = q[0] * PX + CW / 2, CH - 1 - q[1] * PX
        m = max(r0, r1) * PX + 1.5
        x0, x1 = int(max(0, min(ax, bx) - m)), int(min(CW, max(ax, bx) + m + 1))
        y0, y1 = int(max(0, min(ay, by) - m)), int(min(CH, max(ay, by) + m + 1))
        if x0 >= x1 or y0 >= y1: return
        X, Y = np.meshgrid(np.arange(x0, x1, dtype=np.float32), np.arange(y0, y1, dtype=np.float32))
        dx, dy = bx - ax, by - ay; L2 = dx * dx + dy * dy + 1e-6
        t = np.clip(((X - ax) * dx + (Y - ay) * dy) / L2, 0, 1)
        ox, oy = X - (ax + dx * t), Y - (ay + dy * t)
        r = np.maximum((r0 + (r1 - r0) * t) * PX, .9)
        d = np.sqrt(ox * ox + oy * oy); u = np.clip(d / r, 0, 1); round_ = np.sqrt(1 - u * u)
        z = p[2] + (q[2] - p[2]) * t + round_ * r / PX
        cover = np.clip(r + .5 - d, 0, 1)
        win = (cover > .35) & (z > self.z[y0:y1, x0:x1])
        if not win.any(): return
        c = np.asarray(colour, np.float32)[None, None, :]
        if tip is not None: c = c + (np.asarray(tip, np.float32)[None, None, :] - c) * (t[..., None] ** 1.6)
        c = np.broadcast_to(c * (.72 + .28 * round_[..., None]), win.shape + (3,))
        n = np.stack([ox / r, -oy / r, round_ + .15], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
        self.z[y0:y1, x0:x1][win] = z[win]; self.rgb[y0:y1, x0:x1][win] = c[win]; self.n[y0:y1, x0:x1][win] = n[win]
        a = self.a[y0:y1, x0:x1]; np.maximum(a, cover, out=a)


GREENS = np.array([[.052, .150, .082], [.066, .178, .086], [.040, .124, .078], [.080, .196, .098]], np.float32)
YOUNG = np.array([.165, .300, .135], np.float32)
WOOD = np.array([.175, .098, .056], np.float32)


def needles(cell, a, b, length, step, young, flat, dark=1.0):
    """Needles round the twig from a to b, all leaning towards its tip; fewer below, as on a spruce."""
    a, b = np.asarray(a, float), np.asarray(b, float); way = b - a; L = np.linalg.norm(way)
    if L < 1e-4: return
    way /= L; side = np.cross(way, [0, 0, 1.0]); side /= np.linalg.norm(side) + 1e-9; up = np.cross(side, way)
    n = int(L / step)
    for i in range(n):
        s = (i + rng.random()) / n; angle = i * 2.39996 + rng.normal(0, .35)
        out = side * math.cos(angle) + up * math.sin(angle) * flat
        lean = rng.uniform(.62, .95) + .55 * s ** 6           # the last ones close over the bud
        d = out + way * lean + np.array([0, 0, .05]); d /= np.linalg.norm(d)
        l = length * rng.uniform(.78, 1.12) * (1 - .30 * s ** 4) * (.75 + .25 * min(1, s * 6))
        p = a + way * (s * L); mid = p + d * l * .55; tip = p + d * l + way * l * .10      # bent towards the tip
        g = GREENS[rng.integers(len(GREENS))] * rng.uniform(.82, 1.18) * dark; g = g + (YOUNG * dark - g) * (young * s ** 2)
        cell.stroke(p, mid, .00112, .00108, g * .86, g); cell.stroke(mid, tip, .00108, .00042, g, g * 1.25)


def twig(cell, a, way, length, thick, droop, step, needle, young, flat, dark=1.0, parts=9):
    """A twig that sinks under its weight; returns its points."""
    p = np.asarray(a, float); d = np.asarray(way, float); d /= np.linalg.norm(d); pts = [p.copy()]
    for k in range(parts):
        d = d + np.array([0, -droop / parts, 0]) + rng.normal(0, .018, 3); d /= np.linalg.norm(d)
        q = p + d * (length / parts); r0, r1 = thick * (1 - .65 * k / parts), thick * (1 - .65 * (k + 1) / parts)
        cell.stroke(p, q, r0, r1, WOOD * dark, WOOD * 1.2 * dark)
        needles(cell, p, q, needle * (1 - .22 * k / parts), step, young if k > parts - 4 else 0, flat, dark)
        p = q; pts.append(p.copy())
    return pts


def spray(kind):
    c = Cell()
    if kind < 4:                                           # broad: a leader with side twigs in one plane
        L = [.62, .59, .63, .56][kind]; droop = [.05, .12, .02, .10][kind]
        lead = twig(c, (0, .004, 0), (rng.normal(0, .05), 1, 0), L, .0034, droop, .0011, .021, .9, .75, parts=14)
        pairs = [13, 11, 14, 10][kind]
        for k in range(pairs):
            t = .07 + .80 * (k + .5) / pairs
            for sgn in (-1, 1):
                if rng.random() < .07: continue
                f = min(13, t * 14 + rng.uniform(-.35, .35)); i = int(f); at = lead[i] + (lead[min(14, i + 1)] - lead[i]) * (f - i)
                reach = min(.158, .062 + .27 * (1 - t) * min(1, .45 + t * 2.4)) * rng.uniform(.82, 1.08)
                way = (sgn * rng.uniform(.80, 1.02), rng.uniform(.62, .92), rng.normal(-.05, .12))
                side = twig(c, at, way, reach, .0018, .12, .0012, .019, 1.0, .8, parts=6)
                if reach > .10:
                    for s2 in (-1, 1):
                        j = rng.integers(2, 4); twig(c, side[j], (sgn * .55 + s2 * .55, .85, rng.normal(0, .15)), reach * .42, .0012, .05, .0013, .017, 1.0, .8, parts=4)
    elif kind < 6:                                         # a slender tip: one leader, a few short side twigs
        lead = twig(c, (0, .004, 0), (0, 1, 0), .60, .0030, .04, .00095, .024, 1.0, .85, parts=14)
        for k in range(7 + kind % 2 * 2):
            t = .10 + .66 * k / 8; sgn = 1 if k % 2 else -1; i = int(t * 14)
            twig(c, lead[i], (sgn * .8, .95, rng.normal(0, .1)), rng.uniform(.055, .095), .0015, .05, .0012, .019, 1.0, .85, parts=5)
    elif kind == 6:                                        # combs that hang below an old bough
        for k in range(9):
            x = (k - 4) * .032 + rng.normal(0, .006)
            twig(c, (x * .55, .01 + abs(k - 4) * .004, rng.uniform(-.01, .01)), (x * 1.6, 1, rng.normal(0, .06)), rng.uniform(.38, .60) * (1 - abs(k - 4) * .06), .0018, 0, .0013, .019, .7, .8, parts=9)
    else:                                                  # dense and dark, for the inside
        for k in range(16):
            x = rng.uniform(-.11, .11)
            twig(c, (x * .7, rng.uniform(0, .22), rng.uniform(-.03, .03)), (x * 3 + rng.normal(0, .3), 1, rng.normal(0, .1)), rng.uniform(.26, .40), .0022, .05, .0013, .021, .2, .9, dark=.62, parts=7)
    return c


def finish(c):
    """Shade between the needles, snow on what looks up, colour drawn out under the edge so that small steps do not go dark."""
    a = np.clip(c.a, 0, 1); has = c.z > -1e8; z = np.where(has, c.z, np.nan)
    lo, hi = np.nanpercentile(z, 2), np.nanpercentile(z, 98); depth = np.where(has, np.clip((c.z - lo) / (hi - lo + 1e-6), 0, 1), 0)
    dense = gaussian_filter(a, 9); above = gaussian_filter(depth * a, 7) / (gaussian_filter(a, 7) + 1e-3)
    lit = np.clip(1 - .55 * dense + .55 * (depth - above) + .28, .34, 1.12)
    rgb = c.rgb * lit[..., None]
    # Snow: on the outer needles, in clumps, never on the shaded ones between.
    noise = gaussian_filter(rng.normal(0, 1, a.shape), 11); noise /= noise.std() + 1e-6; fine = gaussian_filter(rng.normal(0, 1, a.shape), 2.2); fine /= fine.std() + 1e-6
    snow = np.clip(.50 + .30 * noise + .14 * fine + .50 * (depth - .5), 0, 1) * a
    # The nearest needle's colour and normal under everything that is cut away.
    # Drawn out a dozen pixels, as far as the small steps reach; beyond that one flat green, which costs nothing in the file.
    far, i = distance_transform_edt(~has, return_distances=True, return_indices=True); away = far > 12
    mean = rgb[has].mean(0); rgb = rgb[i[0], i[1]]; n = c.n[i[0], i[1]]; depth = depth[i[0], i[1]]; snow = snow[i[0], i[1]]
    rgb[away] = mean; n[away] = (0, 0, 1); depth[away] = .5; snow[away] = 0
    return rgb, a, n, depth, snow


def main(out):
    out = pathlib.Path(out); out.mkdir(parents=True, exist_ok=True)
    col = np.zeros((2 * CH, 4 * CW, 4), np.uint8); nrm = np.zeros_like(col); filled = []
    for k in range(8):
        rgb, a, n, depth, snow = finish(spray(k)); y, x = (k // 4) * CH, (k % 4) * CW
        srgb = np.clip(rgb, 0, 1); srgb = np.where(srgb <= .0031308, srgb * 12.92, 1.055 * srgb ** (1 / 2.4) - .055)
        cell = np.dstack([srgb, a]); cell[:, :3, 3] = 0; cell[:, -3:, 3] = 0; cell[:3, :, 3] = 0
        col[y:y + CH, x:x + CW] = (cell * 255 + .5).astype(np.uint8)
        nrm[y:y + CH, x:x + CW] = (np.dstack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, depth, snow]) * 255 + .5).astype(np.uint8)
        filled.append(round(float((a > .5).mean()), 3))
    # Six bits of colour are enough for needles at night; relief at half the size.
    col[..., :3] = (col[..., :3] >> 2 << 2) | 2; col[..., 3] = (col[..., 3] >> 4) * 17
    small = np.asarray(Image.fromarray(nrm, 'RGBA').resize((2 * CW, CH), Image.BOX)).copy(); small = (small >> 2 << 2) | 2
    Image.fromarray(col, 'RGBA').save(out / 'needles.png', optimize=True); Image.fromarray(small, 'RGBA').save(out / 'needles-n.png', optimize=True)
    print('covered per cell', filled, {f.name: f.stat().st_size for f in sorted(out.glob('needles*.png'))})
    return col, nrm


if __name__ == '__main__':
    main(sys.argv[1])
