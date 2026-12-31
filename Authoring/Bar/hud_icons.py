#!/usr/bin/env python3
"""The signs of the bartender's panel (Mod/BarHud.cs), one sheet of white shapes that the game tints: Mod/Bar/hud.png. It prints
what the panel has to know of the vessels: that table stands in BarHud.cs (Vessels). The glasses are the mod's own (their outlines are read from Mod/CocktailShapes.cs).
    python3 Authoring/Bar/hud_icons.py"""
import json, math, os, re
import numpy as np
from PIL import Image, ImageDraw
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SS = 4; UNIT = 2                                   # drawn four times finer; two points a unit of the panel
CELL = (112, 124); ICON = 56                       # units: a vessel's cell, a sign's cell
WIDE, HIGH = 2048, 1024; ACROSS = 9
SIGNS = "bottle0 bottle1 bottle2 bottle3 glass ice crushed shaker spoon strainer star_ice starfruit hand sparkler lily twist umbrella pillow petal breath glitter leaf flame mist foam alarm neon tick star ring plate dash edge dot stopmark".split()

def pchip(p, n):
    p = np.array(p, float); t = np.r_[0, np.cumsum(np.maximum(np.hypot(*np.diff(p, axis=0).T), 1e-6))]; out = []
    for v in p.T:
        h = np.diff(t); d = np.diff(v) / h; m = np.zeros(len(v)); m[0], m[-1] = d[0], d[-1]
        for i in range(1, len(v) - 1): m[i] = 0 if d[i - 1] * d[i] <= 0 else (h[i - 1] + h[i]) * 3 / ((2 * h[i] + h[i - 1]) / d[i - 1] + (h[i] + 2 * h[i - 1]) / d[i])
        x = np.linspace(0, t[-1], n); i = np.clip(np.searchsorted(t, x) - 1, 0, len(h) - 1); s = (x - t[i]) / h[i]
        out.append((2*s**3-3*s**2+1)*v[i] + (s**3-2*s**2+s)*h[i]*m[i] + (3*s**2-2*s**3)*v[i+1] + (s**3-s**2)*h[i]*m[i+1])
    return np.array(out).T

def shapes():
    src = open(os.path.join(ROOT, "Mod", "CocktailShapes.cs"), encoding="utf-8").read(); num = lambda s: np.array([float(x.strip().rstrip("f")) for x in s.split(",")]).reshape(-1, 2)
    made = [(n, float(l) * 1000, num(a), num(b)) for n, l, a, b in re.findall(r'new GlassShape\("([^"]+)", ([.\d]+)f, new float\[\] \{([^}]*)\}, new float\[\] \{([^}]*)\}', src)]; assert len(made) == 12, len(made)
    out = np.array([0, .2, 0, 29, 3, 31, 60, 36, 128, 42, 130, 43.5, 134, 43.5, 136, 41, 158, 34, 172, 24, 174, 25.5, 178, 25.5, 200, 20, 206, .2]).reshape(-1, 2); inn = np.array([4, 0, 5, 27, 60, 33.5, 128, 39]).reshape(-1, 2)
    return made + [("Shaker", 112, out, inn)]

class Cell:
    def __init__(s, w, h): s.w, s.h = w, h; s.im = Image.new("L", (int(w * UNIT * SS), int(h * UNIT * SS)), 0); s.d = ImageDraw.Draw(s.im)
    def q(s, p): return [(x * UNIT * SS, (s.h - y) * UNIT * SS) for x, y in p]
    def line(s, p, w=2., v=255, closed=False):
        p = s.q(list(p) + ([p[0]] if closed else [])); r = w * UNIT * SS / 2; s.d.line(p, fill=v, width=max(1, round(2 * r)), joint="curve")
        for x, y in (p[0], p[-1]): s.d.ellipse((x - r, y - r, x + r, y + r), fill=v)
    def fill(s, p, v=255): s.d.polygon(s.q(p), fill=v)
    def disc(s, x, y, rx, ry=None, v=255): ry = ry or rx; (a, b), (c, d) = s.q([(x - rx, y + ry), (x + rx, y - ry)]); s.d.ellipse((a, b, c, d), fill=v)
    def ring(s, x, y, r, w, v=255, a0=0, a1=360): k = np.radians(np.linspace(a0, a1, 60)); s.line([(x + r * math.cos(a), y + r * math.sin(a)) for a in k], w, v)
    def done(s): return np.asarray(s.im.resize((int(s.w * UNIT), int(s.h * UNIT)), Image.LANCZOS))

def vessel(name, level, out, inn):
    """outline, hollow, and in units: foot of the hollow, the line it is full at, half widths there and half way."""
    o, i = pchip(out, 260), pchip(inn, 200); foot = i[0, 0]; stem = foot > 50; short = lambda y: np.where(y < foot, y * .55, foot * .55 + y - foot) if stem else y
    top = float(short(np.array(o[-1, 0]))); wide = out[:, 1].max(); room = {"Punch cup": 74, "Round mug": 72, "Copper mug": 66, "Glass boot": 50, "Shaker": 46}.get(name, 92); k = min(116 / top, room / (2 * wide)); cx = CELL[0] / 2 + {"Glass boot": 20, "Copper mug": -7, "Punch cup": -7, "Round mug": -8}.get(name, 0); base = 3
    P = lambda a, side: [(cx + side * r * k, base + float(short(np.array(y))) * k) for y, r in a]; c, m = Cell(*CELL), Cell(*CELL)
    m.fill(P(i, 1) + P(i, -1)[::-1]); right, left = P(o[2:], 1), P(o[2:], -1)
    if name == "Glass boot": toe = [(cx - 26.5 * k, base + 44 * k), (cx - 38 * k, base + 36 * k), (cx - 60 * k, base + 27 * k), (cx - 71 * k, base + 15 * k), (cx - 70 * k, base + 2 * k), (cx + 25 * k, base)]; left = [q for q in left if q[1] > base + 44 * k]; c.line(pchip(toe[:5], 60).tolist() + [toe[5]], 2.4); m.fill(pchip([(x + 2, y - 1.5) for x, y in toe[:4]] + [(cx - 66 * k, base + 4 * k)], 60).tolist() + [(cx + 20 * k, base + 4 * k), (cx + 20 * k, base + 44 * k)])
    c.line(right, 2.4); c.line(left, 2.4); c.line([right[0], left[0] if name != "Glass boot" else (cx, base)], 2.4)
    lip = [(cx + s * o[-1, 1] * k, base + top * k) for s in (-1, 1)]
    if name != "Shaker": c.line(lip, 1.1, 120)
    if name in ("Punch cup", "Copper mug", "Round mug"): h = {"Punch cup": 72, "Copper mug": 85, "Round mug": 74}[name]; x = cx + 41 * k; c.line(pchip([(x, base + h * .80 * k), (x + 15 * k, base + h * .84 * k), (x + 23 * k, base + h * .55 * k), (x + 13 * k, base + h * .27 * k), (x - 1, base + h * .28 * k)], 60).tolist(), 3.2)
    if name == "Shaker": c.line([(cx - 43 * k, base + 132 * k), (cx + 43 * k, base + 132 * k)], 1.6); c.line([(cx - 24.5 * k, base + 173 * k), (cx + 24.5 * k, base + 173 * k)], 1.4)
    if name == "Tiki of ice":
        for s in (-1, 1): c.line([(cx + s * 8 * k, base + 93 * k), (cx + s * 26 * k, base + 97 * k)], 2, 190); c.disc(cx + s * 17 * k, base + 82 * k, 5 * k, 4 * k, 170)
        c.line([(cx - 20 * k, base + 42 * k), (cx + 20 * k, base + 42 * k)], 3, 170); c.line([(cx, base + 78 * k), (cx, base + 62 * k)], 2.4, 150)
    # (a streak of light down the left side)
    if name not in ("Copper mug", "Shaker"): g = [q for q in P(i, -1) if base + float(short(np.array(foot))) * k + 6 < q[1] < base + (top - 10) * k]; c.line([(x + 4.5, y) for x, y in g], 1.6, 95)
    y0, y1 = (base + float(short(np.array(float(y)))) * k for y in (foot, level)); r = lambda y: float(np.interp(y, [q[1] for q in P(i, 1)], [q[0] - cx for q in P(i, 1)]))
    return c.done(), m.done(), [round(float(v), 2) for v in (y0, y1, r((y0 + y1) / 2), r(y1), base + top * k, lip[1][0] - cx, cx)]

def sign(name):
    c = Cell(ICON, ICON); L, m = c.line, 28.; s5 = lambda x, y, r, q=.42, n=5, a0=90: [(x + (r if i % 2 == 0 else r * q) * math.cos(math.radians(a0 + i * 180 / n)), y + (r if i % 2 == 0 else r * q) * math.sin(math.radians(a0 + i * 180 / n))) for i in range(2 * n)]
    spark = lambda x, y, r, v=255: c.fill(s5(x, y, r, .22, 4), v); flake = lambda x, y, r, w=2.2: [(L([(x - r * math.cos(a), y - r * math.sin(a)), (x + r * math.cos(a), y + r * math.sin(a))], w), [L([(x + r * .62 * math.cos(a + t), y + r * .62 * math.sin(a + t)), (x + r * .62 * math.cos(a + t) + r * .3 * math.cos(a + t + u), y + r * .62 * math.sin(a + t) + r * .3 * math.sin(a + t + u))], w * .8) for t in (0, math.pi) for u in (.8, -.8)]) for a in (math.pi / 2, math.pi / 6, 5 * math.pi / 6)]
    if name.startswith("bottle"):
        body = {"0": [(18, 4), (18, 30), (20, 35), (24.5, 40), (24.5, 50)], "1": [(14, 4), (14, 31), (16, 34), (24, 36), (24, 48)], "2": [(17, 4), (12, 10), (11, 17), (14, 25), (23, 32), (24, 49)], "3": [(15, 4), (17, 14), (21, 30), (24, 40), (24.5, 51)]}[name[-1]]
        body = pchip(body, 40).tolist() if name[-1] in "23" else body; c.fill(body + [(56 - x, y) for x, y in body[::-1]], 205); t = body[-1][1]; c.fill([(23, t - 2), (33, t - 2), (33, t + 2.5), (23, t + 2.5)]); y0, y1 = {"0": (11, 24), "1": (10, 25), "2": (11, 22), "3": (9, 19)}[name[-1]]; w = {"0": 9, "1": 13, "2": 15, "3": 10.5}[name[-1]]; c.fill([(m - w, y0 - 1.2), (m + w, y0 - 1.2), (m + w, y1 + 1.2), (m - w, y1 + 1.2)], 70); c.fill([(m - w, y0), (m + w, y0), (m + w, y1), (m - w, y1)]); c.fill(s5(m, (y0 + y1) / 2, 4.2), 110)
    elif name == "glass": L(pchip([(8, 46), (10, 36), (18, 28), (27, 26)], 30).tolist(), 3); L(pchip([(48, 46), (46, 36), (38, 28), (29, 26)], 30).tolist(), 3); L([(8, 46), (48, 46)], 2.4); L([(28, 26), (28, 8)], 3); L([(17, 6.5), (39, 6.5)], 3.4)
    elif name == "ice":
        for x, y, a in ((20, 20, .25), (37, 25, -.35), (26, 38, .6)): p = [(x + 9.5 * math.cos(a + k * math.pi / 2), y + 9.5 * math.sin(a + k * math.pi / 2)) for k in range(4)]; c.fill(p, 120); L(p, 2.2, closed=True)
    elif name == "crushed":
        rng = np.random.default_rng(4)
        for k in range(13): x, y = 28 + rng.uniform(-17, 17), 12 + (k // 5) * 10 + rng.uniform(-2, 3); x = 28 + (x - 28) * (1 - .22 * (k // 5)); a = rng.uniform(0, 6); p = [(x + r * math.cos(a + j * 2.1), y + r * math.sin(a + j * 2.1)) for j, r in enumerate(rng.uniform(4.5, 7, 3))]; c.fill(p, 130); L(p, 1.5, closed=True)
    elif name == "shaker": L([(16, 5), (13, 32), (43, 32), (40, 5)], 3, closed=True); c.fill([(17, 6), (14.5, 31), (24, 31), (24, 6)], 110); L([(14, 32), (18, 42), (38, 42), (42, 32)], 3); c.fill([(22, 42), (22, 50), (34, 50), (34, 42)], 235)
    elif name == "spoon": L([(40, 51), (22, 17)], 2.6); c.disc(19, 11, 6.5, 6.5); L([(31, 34), (35, 41.5)], 4.4, 170)
    elif name == "strainer":
        c.ring(24, 26, 15, 3)
        for x in (17, 24, 31):
            for y in (20, 26, 32): c.disc(x, y, 1.9)
        L([(36, 36), (50, 48)], 4.2)
    elif name == "star_ice": c.fill(s5(m, m, 23, .40), 120); L(s5(m, m, 22, .40), 2.4, closed=True); flake(m, m, 11, 1.8)
    elif name == "starfruit": c.fill(s5(m, 27, 24, .55), 130); L(s5(m, 27, 23, .55), 2.8, closed=True); [L([(m, 27), (m + 13 * math.cos(math.radians(90 + k * 72)), 27 + 13 * math.sin(math.radians(90 + k * 72)))], 1.8) for k in range(5)]
    elif name == "hand": c.ring(m, m, 22, 2.6); L([(m, m), (m, 45)], 3); L([(m, m), (19.5, 41)], 4); c.disc(m, m, 3.6); [c.disc(m + 18 * math.cos(k * math.pi / 2), m + 18 * math.sin(k * math.pi / 2), 1.4) for k in range(4)]
    elif name == "sparkler": L([(14, 5), (30, 33)], 2.6); [L([(33 + 6 * math.cos(a), 38 + 6 * math.sin(a)), (33 + r * math.cos(a), 38 + r * math.sin(a))], 2) for a, r in zip(np.linspace(0, 6.283, 13)[:-1], (17, 12) * 6)]; c.disc(33, 38, 3.4)
    elif name == "lily": c.fill([(28 + 25 * math.cos(a), 13 + 7 * math.sin(a)) for a in np.linspace(.35, 6.0, 50)] + [(28, 13)], 130); [c.fill([(28, 15), (28 + w * 14 - 6 * abs(w) - 4, 15 + h * .55), (28 + w * 20, 15 + h), (28 + w * 14 + 4, 15 + h * .5)], v) for w, h, v in ((-1, 20, 190), (1, 20, 190), (-.55, 27, 225), (.55, 27, 225), (0, 31, 255))]
    elif name == "twist":
        half = lambda r: [(26 + r * math.cos(a), 34 + r * math.sin(a)) for a in np.linspace(math.pi, 2 * math.pi, 50)]; c.fill(half(22)); c.fill(half(18.5), 90); [c.fill([(26 + 3 * math.cos(a), 32.5 + 3 * math.sin(a)), (26 + 16.5 * math.cos(a - .24), 32.5 + 16.5 * math.sin(a - .24)), (26 + 16.5 * math.cos(a + .24), 32.5 + 16.5 * math.sin(a + .24))], 235) for a in np.linspace(math.pi + .34, 2 * math.pi - .34, 5)]
        [c.fill(pchip([(36, 36), (36 + r * .5 * math.cos(a + .55), 36 + r * .5 * math.sin(a + .55)), (36 + r * math.cos(a), 36 + r * math.sin(a)), (36 + r * .5 * math.cos(a - .55), 36 + r * .5 * math.sin(a - .55)), (36, 36)], 40).tolist(), v) for a, r, v in ((.5, 18, 190), (1.6, 19, 235), (2.5, 13, 170))]
    elif name == "umbrella": L([(25, 5), (33, 44)], 2.4); c.fill([(33 + 24 * math.cos(a) * math.cos(-.2) - 14 * max(0, math.sin(a)) * math.sin(-.2) , 32 + 24 * math.cos(a) * math.sin(-.2) + 17 * max(0, math.sin(a))) for a in np.linspace(0, math.pi, 40)], 235); [L([(33, 48), (33 + 23 * x, 32 - 4.7 * x)], 1.3, 90) for x in (-.5, .05, .55)]
    elif name == "pillow": c.fill(pchip([(6, 40), (17, 38.5), (28, 39.5), (39, 38.5), (50, 40), (48, 28), (50, 15), (39, 17), (28, 16), (17, 17), (6, 15), (8, 28), (6, 40)], 160).tolist(), 225); [L(pchip([(m + s * 9 - 5, 29), (m + s * 9, 25.5), (m + s * 9 + 5, 29)], 24).tolist(), 2.2, 60) for s in (-1, 1)]
    elif name == "petal": c.fill(pchip([(28, 5), (13, 17), (9, 32), (16, 46), (28, 43), (40, 47), (47, 33), (43, 17), (28, 5)], 140).tolist(), 215); L(pchip([(28, 9), (26, 22), (22, 35)], 30).tolist(), 1.8, 110); L(pchip([(29, 10), (33, 22), (35, 33)], 30).tolist(), 1.6, 130)
    elif name == "alarm": c.ring(m, 25, 17, 4); L([(m, 25), (m, 36)], 3); L([(m, 25), (35, 21)], 3); [c.fill([(m + s * 15 + 7.5 * math.cos(a - s * .7), 42 + 7.5 * math.sin(a - s * .7)) for a in np.linspace(0, math.pi, 30)]) for s in (-1, 1)]; [L([(m + s * 11, 11), (m + s * 15, 5)], 3.4) for s in (-1, 1)]; L([(m, 43), (m, 48)], 2.4)
    elif name == "neon": h = [(16 * math.sin(a) ** 3 * 1.35 + m, (13 * math.cos(a) - 5 * math.cos(2 * a) - 2 * math.cos(3 * a) - math.cos(4 * a)) * 1.35 + 30) for a in np.linspace(0, 2 * math.pi, 120)]; c.fill(h, 70); L(h, 3.4); spark(46, 47, 7)
    elif name == "breath": [L(pchip(p, 50).tolist(), 3) for p in ([(6, 34), (26, 34), (36, 38), (33, 46), (26, 43)], [(6, 25), (34, 25), (47, 29), (46, 38), (39, 37)], [(10, 16), (26, 16), (35, 12), (31, 5), (25, 8)])]; flake(47, 13, 7, 1.6)
    elif name == "glitter": spark(20, 32, 17); spark(41, 41, 10); spark(40, 16, 12); spark(16, 10, 7)
    elif name == "leaf": [c.fill([(x + r * math.cos(a + k * 1.5708 + .3 * (k % 2)), y + r * math.sin(a + k * 1.5708 + .3 * (k % 2))) for k in range(4)], v) for x, y, r, a, v in ((20, 36, 13, .3, 255), (39, 26, 11, .9, 215), (20, 14, 9, 1.3, 235), (42, 45, 6, .2, 200))]
    elif name == "flame": c.fill(pchip([(28, 4), (14, 10), (12, 23), (20, 33), (24, 51), (33, 41), (37, 34), (43, 25), (42, 11), (28, 4)], 120).tolist()); c.fill(pchip([(28, 7), (21, 12), (22, 20), (28, 30), (33, 21), (35, 13), (28, 7)], 70).tolist(), 90)
    elif name == "mist": [L([(x, y + 3.2 * math.sin((x + p) / 5.2)) for x in np.linspace(a, b, 60)], 3.2, v) for y, a, b, p, v in ((42, 14, 46, 0, 150), (32, 6, 44, 9, 200), (22, 12, 51, 3, 235), (12, 6, 46, 14, 255))]
    elif name == "foam": c.ring(m, m, 22, 3); c.disc(m, m, 19, v=95); c.fill(s5(m, m, 14, .42))
    elif name == "tick": L([(11, 28), (23, 15), (46, 42)], 7)
    elif name == "star": c.fill(s5(m, 26.5, 25, .46))
    elif name == "ring": c.ring(m, m, 25.4, 4)
    elif name == "plate": r = 10; c.d.rounded_rectangle([1 * UNIT * SS, 1 * UNIT * SS, 55 * UNIT * SS, 55 * UNIT * SS], r * UNIT * SS, fill=255)
    elif name == "dash": [c.fill([(x, 26), (x + 8, 26), (x + 8, 30), (x, 30)]) for x in range(3, 56, 14)]
    elif name == "edge": return np.repeat(np.exp(-((np.arange(112) - 56) / 13.) ** 2)[:, None] * 255, 112, 1).astype(np.uint8)
    elif name == "dot": c.disc(m, m, 25)
    elif name == "stopmark": c.fill([(6, 14), (6, 42), (48, 28)])
    return c.done()

def make():
    a = np.zeros((HIGH, WIDE), np.uint8); told = {"cell": CELL, "icon": ICON, "vessels": [], "signs": {}}; w, h = CELL[0] * UNIT, CELL[1] * UNIT
    for n, s in enumerate(shapes()):
        lines, hollow, numbers = vessel(*s); told["vessels"].append(numbers)
        for k, pic in enumerate((lines, hollow)): j = n * 2 + k; y, x = j // ACROSS * h, j % ACROSS * w; a[y:y + h, x:x + w] = pic
    y0 = 3 * h; q = ICON * UNIT
    for n, s in enumerate(SIGNS): y, x = y0 + n // 18 * q, n % 18 * q; a[y:y + q, x:x + q] = sign(s); told["signs"][s] = n
    return a, told

if __name__ == "__main__":
    a, told = make(); im = np.full((HIGH, WIDE, 4), 255, np.uint8); im[..., 3] = a; path = os.path.join(ROOT, "Mod", "Bar", "hud.png"); Image.fromarray(im, "RGBA").save(path, optimize=True); print(path, os.path.getsize(path), "bytes")
    for n, v in enumerate(told["vessels"]): print(n, v)
