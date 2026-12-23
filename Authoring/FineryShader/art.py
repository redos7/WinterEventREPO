"""art.png: figures for the cape above, cut scrollwork and small lights below. python3 art.py (Pillow, numpy)."""
from pathlib import Path
from math import sin, cos, tau, pi, sqrt
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
S = 1024
out = np.zeros((S, S, 4), np.uint8); out[..., 3] = 255
# upper half (1024 x 512): R lines, G stars, B when a line is drawn (0..1 round its figure)
k = 3
line, star, when = (Image.new('L', (S * k, 512 * k)) for _ in range(3))
dl, ds, dw = map(ImageDraw.Draw, (line, star, when))
def figure(cx, cy, size, points, links):
    P = [(cx + x * size, cy + y * size) for x, y in points]
    for i, (a, b) in enumerate(links):
        n = 14
        for j in range(n):
            u, v = j / n, (j + 1) / n
            lo, hi = .10, .90
            if v < lo or u > hi: continue
            p, q = [(P[a][0] + (P[b][0] - P[a][0]) * t, P[a][1] + (P[b][1] - P[a][1]) * t) for t in (u, v)]
            dl.line([p[0] * k, p[1] * k, q[0] * k, q[1] * k], fill=235, width=5)
            dw.line([p[0] * k, p[1] * k, q[0] * k, q[1] * k], fill=int(255 * (i + u) / len(links)), width=26)
    for i, (x, y) in enumerate(P):
        r = 4.2 if i % 3 == 0 else 3.0
        for a in range(4):
            t = a * pi / 2
            ds.polygon([((x + r * 3.0 * cos(t)) * k, (y + r * 3.0 * sin(t)) * k), ((x + r * .42 * cos(t + pi / 2)) * k, (y + r * .42 * sin(t + pi / 2)) * k), ((x - r * .42 * cos(t + pi / 2)) * k, (y - r * .42 * sin(t + pi / 2)) * k)], fill=255)
        ds.ellipse([(x - r * .8) * k, (y - r * .8) * k, (x + r * .8) * k, (y + r * .8) * k], fill=255)
# an hourglass, an owl, a key, a sleigh's star
figure(180, 270, 120, [(-.55, -1), (.55, -1), (.10, 0), (.55, 1), (-.55, 1), (-.10, 0)], [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 0)])
figure(505, 262, 150, [(-.45, -.85), (0, -.55), (.45, -.85), (.62, -.10), (.30, .65), (0, .92), (-.30, .65), (-.62, -.10), (0, -.12)],
       [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 7), (7, 0), (1, 8), (8, 5)])
figure(830, 262, 130, [(0, -1), (.38, -.70), (.24, -.30), (-.24, -.30), (-.38, -.70), (0, .30), (0, .95), (.36, .95), (0, .62), (.30, .62)],
       [(0, 1), (1, 2), (2, 3), (3, 4), (4, 0), (2, 5), (5, 6), (6, 7), (8, 9)])
line = line.filter(ImageFilter.GaussianBlur(1.6)).resize((S, 512), Image.LANCZOS)
star = star.filter(ImageFilter.GaussianBlur(1.0)).resize((S, 512), Image.LANCZOS)
halo = star.filter(ImageFilter.GaussianBlur(5))
out[:512, :, 0] = np.array(line); out[:512, :, 1] = np.clip(np.array(star).astype(int) + np.array(halo) * 1.1, 0, 255); out[:512, :, 2] = np.array(when.resize((S, 512)))
# lower left 256: a repeating scroll. G height, R and B slopes. Unity's v runs up, so this tile sits at the very bottom left.
T = 240
hq = T * 4
im = Image.new('L', (hq, hq), 0); d = ImageDraw.Draw(im)
def curl(x, y, r, turn, a0, w):
    pts = []
    for i in range(70):
        t = i / 69; a = a0 + turn * t * 7.4; q = r * (1 - .86 * t)
        pts.append((x + q * cos(a), y + q * sin(a)))
    for ox in (-hq, 0, hq):
        for oy in (-hq, 0, hq):
            for i in range(69):
                p, q = pts[i], pts[i + 1]; ww = w * (1 - .55 * i / 69)
                d.line([p[0] + ox, p[1] + oy, q[0] + ox, q[1] + oy], fill=255, width=int(ww)); d.ellipse([p[0] + ox - ww / 2, p[1] + oy - ww / 2, p[0] + ox + ww / 2, p[1] + oy + ww / 2], fill=255)
            e = pts[-1]; d.ellipse([e[0] + ox - w * .8, e[1] + oy - w * .8, e[0] + ox + w * .8, e[1] + oy + w * .8], fill=255)
curl(hq * .27, hq * .42, hq * .21, 1, pi * .9, 34); curl(hq * .77, hq * .58, hq * .21, 1, -pi * .1, 34)
curl(hq * .55, hq * .22, hq * .10, -1, pi * .4, 22); curl(hq * .05, hq * .78, hq * .10, -1, pi * 1.4, 22)
for x, y in ((.52, .93), (.02, .13)):
    for i in range(3):
        a = -pi / 2 + (i - 1) * .7
        for ox in (-hq, 0, hq):
            for oy in (-hq, 0, hq):
                cx, cy = hq * x + ox, hq * y + oy
                d.polygon([(cx, cy), (cx + hq * .07 * cos(a - .35), cy + hq * .07 * sin(a - .35)), (cx + hq * .14 * cos(a), cy + hq * .14 * sin(a)), (cx + hq * .07 * cos(a + .35), cy + hq * .07 * sin(a + .35))], fill=255)
big = Image.new('L', (hq * 3, hq * 3))
for i in range(3):
    for j in range(3): big.paste(im, (i * hq, j * hq))
h = np.array(big.filter(ImageFilter.GaussianBlur(5)).crop((hq, hq, 2 * hq, 2 * hq)).resize((T, T), Image.LANCZOS)).astype(float) / 255
gx, gy = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * .9, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .9
tile = np.stack((np.clip(gx * .5 + .5, 0, 1), h, np.clip(gy * .5 + .5, 0, 1)), 2)
pad = np.pad(tile, ((8, 8), (8, 8), (0, 0)), 'wrap')
out[S - 256:, :256, :3] = (pad * 255).round()
# small lights, 128 each, R only: thirteen numerals in two rows from x 256, then a flake, a soft spot
from PIL import ImageFont
font = None
for f in ('/System/Library/Fonts/Supplemental/Didot.ttc', '/System/Library/Fonts/Supplemental/Times New Roman.ttf'):
    if Path(f).exists(): font = ImageFont.truetype(f, 200); break
names = 'I II III IV V VI VII VIII IX X XI XII XIII'.split()
def put(i, img):
    x, y = 256 + (i % 6) * 128, S - 384 + (i // 6) * 128
    a = np.array(img.resize((128, 128), Image.LANCZOS)).astype(float)
    b = np.array(img.filter(ImageFilter.GaussianBlur(16)).resize((128, 128), Image.LANCZOS)).astype(float)
    out[y:y + 128, x:x + 128, 0] = np.clip(a * .85 + b * .75, 0, 255)
for i, t in enumerate(names):
    im = Image.new('L', (512, 512)); d = ImageDraw.Draw(im)
    box = d.textbbox((0, 0), t, font=font, stroke_width=3); w = box[2] - box[0]
    tmp = Image.new('L', (w + 20, box[3] - box[1] + 20)); ImageDraw.Draw(tmp).text((10 - box[0], 10 - box[1]), t, font=font, fill=255, stroke_width=3)
    s = min(1, 330 / tmp.width); tmp = tmp.resize((int(tmp.width * s), tmp.height if s == 1 else int(tmp.height * max(s, .8))), Image.LANCZOS)
    im.paste(tmp, ((512 - tmp.width) // 2, (512 - tmp.height) // 2))
    d.arc([46, 46, 466, 466], 0, 360, fill=150, width=5)
    for j in range(12): a = tau * j / 12; d.line([256 + 196 * cos(a), 256 + 196 * sin(a), 256 + 208 * cos(a), 256 + 208 * sin(a)], fill=220, width=7)
    put(i, im)
im = Image.new('L', (512, 512)); d = ImageDraw.Draw(im)
for i in range(6):
    a = tau * i / 6; p = lambda r, o=0: (256 + r * cos(a) - o * sin(a), 256 + r * sin(a) + o * cos(a))
    d.line([p(0), p(200)], fill=255, width=13)
    for r, l in ((75, 48), (125, 58), (165, 34)):
        for s in (-1, 1): d.line([p(r), p(r + l * .6, s * l * .8)], fill=255, width=10)
put(13, im)
yy, xx = np.mgrid[0:512, 0:512]; r = np.hypot(xx - 255.5, yy - 255.5) / 256
put(14, Image.fromarray((np.clip(1 - r, 0, 1) ** 2.4 * 255).astype(np.uint8)))
Image.fromarray(out, 'RGBA').convert('RGB').save(Path(__file__).resolve().parents[2] / 'Mod/Finery/art.png', optimize=True)
