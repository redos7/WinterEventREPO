"""The surface sheets of the treats, painted by rule. usage: python3 sheets.py [out dir] ; writes Mod/Goods/*.png
Relief sheets: red and green the slope, blue and alpha what each says. All but the rooster's and the cone's repeat without a seam."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage
from scipy.spatial import cKDTree
import models

OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / 'Mod/Goods'
rng = np.random.default_rng(2027)
blur = lambda a, s: ndimage.gaussian_filter(a, s, mode='wrap')
even = lambda a: (a - a.min()) / max(np.ptp(a), 1e-9)

def slopes(high, strength):
    """Height to the two slopes of a normal, y up as Unity has it."""
    dx = (np.roll(high, -1, 1) - np.roll(high, 1, 1)) * strength
    dy = (np.roll(high, -1, 0) - np.roll(high, 1, 0)) * strength
    n = 1 / np.sqrt(dx * dx + dy * dy + 1)
    return -dx * n * .5 + .5, -dy * n * .5 + .5

def save(name, *channels):
    a = np.stack(channels, -1)
    # Row 0 of a picture is its top; v = 0 is the foot.
    Image.fromarray((np.clip(a[::-1], 0, 1) * 255 + .5).astype('u1')).save(OUT / (name + '.png'), optimize=True)
    print(name, a.shape, (OUT / (name + '.png')).stat().st_size)

def scatter(n, count, away, tries=30):
    """Points with some room between them, on a square that repeats."""
    cell = away / np.sqrt(2)
    g = int(np.ceil(n / cell)); grid = {}
    out = []
    for p in rng.uniform(0, n, (count * tries, 2)):
        c = (p / cell).astype(int)
        ok = True
        for i in range(-2, 3):
            for j in range(-2, 3):
                q = grid.get(((c[0] + i) % g, (c[1] + j) % g))
                if q is not None:
                    d = np.abs(q - p); d = np.minimum(d, n - d)
                    if d @ d < away * away: ok = False
        if ok:
            grid[(c[0] % g, c[1] % g)] = p
            out.append(p)
            if len(out) == count: break
    return np.array(out)

def near(points, n, k=2):
    y, x = np.mgrid[:n, :n]
    d, i = cKDTree(points % n, boxsize=n).query(np.stack([x.ravel() + .5, y.ravel() + .5], 1) % n, k=k)
    return d.reshape(n, n, k), i.reshape(n, n, k)

def cloud(n, scale):
    """Smooth unevenness that repeats."""
    return even(sum(blur(rng.standard_normal((n, n)), scale / 2 ** k) * scale / 2 ** k * .62 ** k for k in range(4)))

def peel(n=512):
    """Pores of many sizes, each with a tiny oil gland that lets more light through."""
    big, small = scatter(n, 620, 15), scatter(n, 1700, 8)
    (db, ib), (ds, _) = near(big, n), near(small, n)
    wide = rng.uniform(3.4, 6.4, len(big))[ib[..., 0]]
    pit = np.exp(-(db[..., 0] / wide) ** 2) * .9 + np.exp(-(ds[..., 0] / 2.4) ** 2) * .28
    swell = blur(np.minimum(db[..., 1] - db[..., 0], 9) / 9, 2.2) * .35 + cloud(n, 40) * .9
    high = blur(swell - pit, .8)
    save('peel', *slopes(high, 3.1), even(blur(pit, 1.1)), cloud(n, 26))

def flesh(n=512):
    """Juice sacs: long cells drawn out along x (from the edge to the back), with a thin skin between them."""
    points = scatter(n, 900, 13)
    y, x = np.mgrid[:n, :n]
    # Four times as long as wide: squeeze x before looking for the nearest, on a square that still repeats.
    many = np.concatenate([np.stack([(points[:, 0] + n * k) / 4, points[:, 1]], 1) for k in range(4)])
    wave = blur(rng.standard_normal((n, n)), 34); wave = wave / wave.std() * 5
    tree = cKDTree(np.concatenate([many + [dx * n, dy * n] for dx in (-1, 0, 1) for dy in (-1, 0, 1)]))
    q = np.stack([(x + .5).ravel(), ((y + .5) + wave).ravel()], 1)
    d, i = tree.query(q / [1, 1], k=2)
    # (The points were laid out squeezed: here each cell is one of them, stretched back.)
    d, i = d.reshape(n, n, 2), i.reshape(n, n, 2) % len(many)
    wall = np.clip((d[..., 1] - d[..., 0]) / 5.0, 0, 1)
    high = blur(np.sqrt(np.clip(1 - (1 - wall) ** 2, 0, 1)), 1.0)
    shade = rng.uniform(0, 1, len(many))[i[..., 0]]
    thread = np.clip(1 - np.abs(blur(rng.standard_normal((n, n)), 15) / .017), 0, 1) ** 2 * (cloud(n, 50) > .47)
    save('flesh', *slopes(high, 2.3), blur(shade, 1.0) * .7 + .3 * wall, blur(thread, .8))

def dough(n=512):
    """A baked crust: blisters, pinholes, a fine crackle."""
    blisters, holes = scatter(n, 90, 34), scatter(n, 500, 10)
    (db, ib), (dh, ih) = near(blisters, n), near(holes, n)
    size = rng.uniform(4, 15, len(blisters))[ib[..., 0]]
    up = np.sqrt(np.clip(1 - (db[..., 0] / size) ** 2, 0, 1)) * size / 15
    pins = np.exp(-(dh[..., 0] / rng.uniform(.9, 2.3, len(holes))[ih[..., 0]]) ** 2) * (rng.uniform(0, 1, len(holes))[ih[..., 0]] > .45)
    grain = cloud(n, 7)
    plates, _ = near(scatter(n, 260, 20), n)
    crackle = np.exp(-((plates[..., 1] - plates[..., 0]) / 1.0) ** 2) * (cloud(n, 36) > .56)
    high = blur(up * .75 + cloud(n, 30) * .7 + grain * .22 - pins * .5 - blur(crackle, .6) * .3, .7)
    save('dough', *slopes(high, 3.4), even(up * .6 + cloud(n, 22) * .8 + grain * .2), 1 - np.clip(pins * .8 + crackle * .7, 0, 1))

def paper(n=512):
    """Rough paper: fibres, crossing, and the cockle of a sheet that has been wrapped round something hot."""
    f = np.zeros((n, n)); im = Image.new('L', (n * 2, n * 2), 0); d = ImageDraw.Draw(im)
    for _ in range(2600):
        x, y, a, l, b = rng.uniform(0, 2 * n), rng.uniform(0, 2 * n), rng.uniform(0, np.pi), rng.uniform(16, 80), rng.uniform(-.9, .9)
        line = [(x + np.cos(a + b * t) * l * t, y + np.sin(a + b * t) * l * t) for t in np.linspace(0, 1, 7)]
        for ox in (0, -2 * n, 2 * n):
            for oy in (0, -2 * n, 2 * n):
                d.line([(p[0] + ox, p[1] + oy) for p in line], fill=int(rng.uniform(70, 255)), width=int(rng.integers(1, 3)))
    f = np.asarray(im.resize((n, n), Image.LANCZOS)) / 255.
    high = blur(f * .5 + cloud(n, 5) * .5, .6) + cloud(n, 60) * 2.2
    save('fibre', *slopes(high, 1.7), even(blur(f, .7) + cloud(n, 12) * .6), cloud(n, 48))

def rooster():
    """The mould's fine lines, the hair scratches of handling, and the flow marks of poured sugar."""
    models.rooster()
    drawn, unit, (W, H) = models.sheets['rooster']
    n = 1024
    high = np.asarray(Image.fromarray((drawn / unit).astype('f4')).resize((n, n), Image.BICUBIC)) * n / W
    dx, dy = np.gradient(high, axis=1), np.gradient(high, axis=0) * H / W
    k = 1 / np.sqrt(dx * dx + dy * dy + 1)
    im = Image.new('L', (n * 2, n * 2), 0); d = ImageDraw.Draw(im)
    for _ in range(420):
        x, y, a, l = rng.uniform(0, 2 * n), rng.uniform(0, 2 * n), rng.normal(.5, .7), rng.gamma(2, 60)
        d.line([(x, y), (x + np.cos(a) * l * .5, y + np.sin(a) * l * .5 + rng.uniform(-6, 6)), (x + np.cos(a) * l, y + np.sin(a) * l)], fill=int(rng.uniform(60, 255)), width=int(rng.choice([1, 1, 2, 3])))
    scratch = np.asarray(im.resize((n, n), Image.LANCZOS)) / 255.
    flow = cloud(n, 70)
    save('rooster', -dx * k * .5 + .5, -dy * k * .5 + .5, scratch, flow)

def stains(n=256):
    """Four splashes in one sheet: slope, wet film (blue), pulp in it (alpha)."""
    tiles = []
    for t in range(4):
        y, x = (np.mgrid[:n, :n] + .5 - n / 2) / (n / 2)
        a, r = np.arctan2(y, x), np.hypot(x, y)
        arms = rng.integers(9, 15); f = np.full((n, n), -1.)
        body = .30 + .05 * np.sin(a * 3 + rng.uniform(0, 6)) + .04 * np.sin(a * 5 + rng.uniform(0, 6))
        f = body - r
        for _ in range(arms):
            w, l, thick = rng.uniform(-np.pi, np.pi), rng.uniform(.38, .86), rng.uniform(.018, .045)
            along, off = x * np.cos(w) + y * np.sin(w), -x * np.sin(w) + y * np.cos(w)
            ray = thick * (1.1 - np.clip(along / l, 0, 1) * .75) - np.abs(off)
            ray = np.where((along > 0) & (along < l), ray, -1)
            drop = rng.uniform(.03, .065) - np.hypot(along - l, off)
            f = np.maximum(f, np.maximum(ray, drop))
            if rng.random() < .7: f = np.maximum(f, rng.uniform(.012, .035) - np.hypot(along - min(l + rng.uniform(.07, .16), .93), off))
        f = ndimage.gaussian_filter(np.clip(f, -.1, .06), 2.0)
        high = np.sqrt(np.clip(f / .06, 0, 1))
        dx, dy = np.gradient(high * 6, axis=1), np.gradient(high * 6, axis=0)
        k = 1 / np.sqrt(dx * dx + dy * dy + 1)
        pulp = np.clip(ndimage.gaussian_filter(rng.standard_normal((n, n)), (2.2, 5)) * 9 - .7, 0, 1) * (r < .5)
        tiles.append(np.stack([-dx * k * .5 + .5, -dy * k * .5 + .5, high, pulp], -1))
    both = np.vstack([np.hstack(tiles[:2]), np.hstack(tiles[2:])])
    save('stain', *[both[..., k] for k in range(4)])

def cone(w=1536, h=768):
    """What is printed on the bag: brown paper, two inks. A border of fir twigs, a band of stars, a chestnut with its leaves, and
    the estate's name. u goes once round and a little more, v from the tip to the rim; letters are drawn wide where the cone is narrow."""
    ink, gold, sheet_ = (112, 30, 26), (176, 118, 42), (196, 158, 108)
    big = 2
    im = Image.new('RGB', (w * big, h * big), sheet_); d = ImageDraw.Draw(im)
    S = lambda x: x * w * big
    V = lambda v: (1 - v) * h * big
    def fan(x, v):
        return (S(x), V(v))
    turns = 1.18
    # Bands.
    for v, thick, c in ((.945, 7, ink), (.925, 3, gold), (.735, 3, gold), (.715, 7, ink), (.40, 6, ink), (.385, 2, gold)):
        d.rectangle([0, V(v) - thick * big / 2, w * big, V(v) + thick * big / 2], fill=c)
    # Twigs with cones and berries in the upper band.
    n = 14
    for k in range(n):
        x0 = k / n
        for s in np.linspace(0, 1, 26):
            x, v = x0 + s / n, .83 + .028 * np.sin(s * np.pi * 2)
            lean = np.cos(s * np.pi * 2) * .5
            for side in (-1, 1):
                l = .024 + .012 * np.sin(s * 40)
                d.line([fan(x, v), fan(x + .011 + .003 * lean, v + side * l * 1.6 + .01 * lean)], fill=ink, width=2 * big)
        d.line([fan(x0 + s / n, .83 + .028 * np.sin(s * np.pi * 2)) for s in np.linspace(0, 1, 30)], fill=ink, width=3 * big)
        cx, cy = fan(x0 + .5 / n, .83)
        for ox, oy in ((-7, -5), (7, -4), (0, 7)):
            d.ellipse([cx + (ox - 5.5) * big, cy + (oy - 5.5) * big, cx + (ox + 5.5) * big, cy + (oy + 5.5) * big], fill=gold, outline=ink, width=big)
    # The name, three times round, on the wide part.
    font = lambda size: ImageFont.truetype(next(p for p in ('/System/Library/Fonts/Supplemental/Georgia Bold.ttf', '/System/Library/Fonts/Supplemental/Times New Roman Bold.ttf') if Path(p).exists()), size)
    period = 1 / turns / 3
    for k in range(4):
        x = (k + .5) * period
        for text, v, size, c in (('ГОРЯЧИЕ', .668, 36, ink), ('КАШТАНЫ', .594, 46, ink), ('HOT CHESTNUTS', .522, 24, gold)):
            f = font(size * big)
            box = d.textbbox((0, 0), text, font=f)
            tile = Image.new('L', (box[2] + 8, box[3] + 8), 0)
            ImageDraw.Draw(tile).text((4, 4), text, font=f, fill=255)
            # The cone is narrow below: letters keep their look when drawn wider there. (u stays, the way round shrinks with v.)
            stretch = min(1.30, .78 / max(v, .3))
            tile = tile.resize((int(tile.width * stretch), tile.height))
            im.paste(Image.new('RGB', tile.size, c), (int(S(x) - tile.width / 2), int(V(v) - tile.height / 2)), tile)
        for ox in (-1, 1):
            cx, cy = fan(x + ox * period * .5, .555)
            for j in range(8):
                a = j * np.pi / 4; l = (19 if j % 2 == 0 else 10) * big
                d.line([(cx, cy), (cx + np.cos(a) * l, cy + np.sin(a) * l)], fill=gold, width=2 * big)
            d.ellipse([cx - 4 * big, cy - 4 * big, cx + 4 * big, cy + 4 * big], fill=ink)
    # Below: stars that grow fewer towards the tip.
    for k in range(120):
        v = rng.uniform(.06, .36); x = rng.uniform(0, 1); l = rng.uniform(3, 8) * big
        cx, cy = fan(x, v); wide = min(4, .55 / max(v, .12))
        for a in (0, np.pi / 2): d.line([(cx - np.cos(a) * l * wide, cy - np.sin(a) * l), (cx + np.cos(a) * l * wide, cy + np.sin(a) * l)], fill=gold if k % 3 else ink, width=2 * big)
    a = np.asarray(im.resize((w, h), Image.LANCZOS)) / 255.
    bare = np.array(sheet_) / 255.
    # Ink lies unevenly on rough paper, and wears off at the creases.
    grain = np.kron(np.ones((h // 256, w // 256)), cloud(256, 3))[:h, :w]
    wide = lambda s: np.asarray(Image.fromarray(cloud(512, s).astype('f4')).resize((w, w), Image.BICUBIC))[:h]
    wear = wide(40)
    covered = np.linalg.norm(a - bare, axis=-1, keepdims=True) > .05
    keep = np.clip(1.18 - .75 * np.clip(grain[..., None] - .52, 0, 1) * 2 - .55 * np.clip(wear[..., None] - .62, 0, 1) * 2, .25, 1)
    a = np.where(covered, bare + (a - bare) * keep, a) * (1 - .10 * (wear[..., None] - .5)) * (1 - .10 * (grain[..., None] - .5))
    # Butter and soot come through near the rim and in the tip.
    v = np.linspace(1, 0, h)[:, None, None]
    grease = np.clip((wide(26)[..., None] - .62) * 5, 0, 1) * np.clip(1.1 - np.abs(v - .5) * 1.2, 0, 1)
    a = a * (1 - grease * .22)
    Image.fromarray(np.dstack([(np.clip(a, 0, 1) * 255).astype('u1'), ((1 - grease[..., 0]) * 255).astype('u1')])).save(OUT / 'cone.png', optimize=True)
    print('cone', a.shape, (OUT / 'cone.png').stat().st_size)

if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    only = sys.argv[2:]
    for f in (peel, flesh, dough, paper, rooster, stains, cone):
        if not only or f.__name__ in only: f()
