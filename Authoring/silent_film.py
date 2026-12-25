"""Paint the drawn set of the silent film: flats, figures, the moon, the train, small things. All of it is drawn here, nothing is taken
from anywhere. Painted in colour: the game takes the colour away and gives it back.   python silent_film.py <out.png> <out.json>"""
import json, math, random, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageFont

S = 3                                   # drawn three times as large
INK = (24, 20, 26, 255)
random.seed(1925)
FONTS = Path(__file__).resolve().parents[1] / 'Mod/FestiveFonts'      # the mod's own, with their licences


class Sheet:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.im = Image.new('RGBA', (w * S, h * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def p(self, pts): return [(x * S, y * S) for x, y in pts]
    def poly(self, pts, fill, ink=2.2):
        self.d.polygon(self.p(pts), fill=fill)
        if ink: self.line(pts + [pts[0]], ink)
    def line(self, pts, w=2.2, fill=INK): self.d.line(self.p(pts), fill=fill, width=max(1, round(w * S)), joint='curve')
    def box(self, x, y, w, h, fill, ink=2.2): self.poly([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], fill, ink)
    def oval(self, x, y, rx, ry, fill, ink=2.2):
        self.poly([(x + rx * math.cos(a * math.pi / 32), y + ry * math.sin(a * math.pi / 32)) for a in range(64)], fill, ink)
    def arc(self, x, y, rx, ry, a, b, w=2.2, fill=INK):
        self.line([(x + rx * math.cos(math.radians(a + (b - a) * i / 24)), y + ry * math.sin(math.radians(a + (b - a) * i / 24))) for i in range(25)], w, fill)
    def hatch(self, pts, step=7, w=.9, tone=70, slope=1.0):
        """Pen strokes inside a shape."""
        m = Image.new('L', self.im.size, 0); ImageDraw.Draw(m).polygon(self.p(pts), fill=tone)
        l = Image.new('L', self.im.size, 0); d = ImageDraw.Draw(l)
        x = -self.h
        while x < self.w + self.h:
            j = random.uniform(-1, 1)
            d.line(self.p([(x + j, 0), (x + self.h * slope + j, self.h)]), fill=255, width=max(1, round(w * S))); x += step
        a = ImageChops.multiply(m, l); self.im.alpha_composite(Image.merge('RGBA', [Image.new('L', self.im.size, c) for c in INK[:3]] + [a]))
        self.d = ImageDraw.Draw(self.im)
    def wash(self, strength=16, scale=26):
        """Uneven paint, as on a real flat."""
        n = Image.effect_noise((max(2, self.w // scale), max(2, self.h // scale)), 90).resize(self.im.size, Image.BICUBIC)
        r, g, b, a = self.im.split()
        shift = n.point(lambda v: int(128 + (v - 128) * strength / 64))
        def add(c): return ImageChops.add(c, shift, 1, -128)
        self.im = Image.merge('RGBA', (add(r), add(g), add(b), a)); self.d = ImageDraw.Draw(self.im)
    def text(self, x, y, words, size, fill=INK, face='YesevaOne-Regular', wide=None):
        f = ImageFont.truetype(str(FONTS / (face + '.ttf')), round(size * S))
        while wide and self.d.textlength(words, font=f) > wide * S: size *= .94; f = ImageFont.truetype(str(FONTS / (face + '.ttf')), round(size * S))
        self.d.text((x * S, y * S), words, font=f, fill=fill, anchor='mm')
    def done(self): return self.im.resize((self.w, self.h), Image.LANCZOS)


def lit(s, x, y, w, h, on=True, bars=(1, 1)):
    glow = (255, 214, 120, 255) if on else (70, 84, 118, 255)
    s.box(x - 4, y - 4, w + 8, h + 8, (232, 222, 200, 255), 1.6); s.box(x, y, w, h, glow, 1.6)
    if on: s.poly([(x, y + h), (x + w, y + h), (x + w, y + h * .55)], (244, 180, 84, 255), 0)
    for i in range(1, bars[0] + 1): s.line([(x + w * i / (bars[0] + 1), y), (x + w * i / (bars[0] + 1), y + h)], 1.8)
    for i in range(1, bars[1] + 1): s.line([(x, y + h * i / (bars[1] + 1)), (x + w, y + h * i / (bars[1] + 1))], 1.8)
    s.box(x - 7, y + h + 4, w + 14, 5, (214, 200, 176, 255), 1.4)


def house(w, h, wall, roof, kind):
    s = Sheet(w, h); top = 96
    lean = [6, -5, 4, -6, 5, -4][kind]                     # nothing stands quite straight
    body = [(10, h), (10 + lean, top), (w - 10 + lean, top), (w - 10, h)]
    s.poly(body, wall, 3)
    if kind % 3 == 0: peak = [(0, top + 6), (w * .5 + lean, 6), (w, top + 6)]
    elif kind % 3 == 1: peak = [(2, top + 4), (w * .16, 26), (w * .84, 26), (w - 2, top + 4)]
    else: peak = [(4, top + 4), (4, 58), (w * .22, 58), (w * .22, 34), (w * .5, 10), (w * .78, 34), (w * .78, 58), (w - 4, 58), (w - 4, top + 4)]
    s.poly(peak, roof, 3); s.hatch(peak, 9, 1.1, 90, -.7)
    s.box(w * .68, 14, 26, 50, (150, 88, 74, 255)); s.box(w * .68 - 4, 10, 34, 9, (120, 70, 62, 255))
    s.hatch([(w * .74, top), (w - 8, top), (w - 8, h), (w * .74, h)], 8, 1, 74)
    cols = 3 if w > 240 else 2
    for r in range(max(1, (h - top - 170) // 84)):
        for c in range(cols):
            lit(s, w * (c + .5) / cols - 21, top + 24 + r * 84, 42, 54, (r * 5 + c * 3 + kind) % 3 != 0)
    y = h - 128
    s.box(12, y - 20, w - 24, 26, [(168, 58, 60, 255), (56, 104, 96, 255), (60, 78, 128, 255)][kind % 3])
    n = 9; aw = (w - 24) / n
    for i in range(n):
        c = (246, 238, 220, 255) if i % 2 else [(190, 66, 66, 255), (70, 126, 112, 255), (74, 96, 150, 255)][kind % 3]
        s.poly([(12 + i * aw, y + 6), (12 + (i + 1) * aw, y + 6), (12 + (i + 1) * aw, y + 24), (12 + (i + .5) * aw, y + 32), (12 + i * aw, y + 24)], c, 1.4)
    dx = w * (.62 if kind % 2 else .16)
    s.box(dx, y + 36, 54, h - y - 36, (96, 60, 48, 255)); s.box(dx + 9, y + 46, 36, 34, (255, 210, 120, 255), 1.6); s.oval(dx + 45, y + 92, 3, 3, (240, 200, 90, 255), 1)
    vx, vy, vw, vh = w * (.12 if kind % 2 else .46), y + 38, w * .40, 62
    s.box(vx - 5, vy - 5, vw + 10, vh + 10, (110, 72, 54, 255), 2); s.box(vx, vy, vw, vh, (255, 216, 128, 255), 1.6); s.poly([(vx, vy + vh), (vx + vw, vy + vh), (vx + vw, vy + vh * .5)], (246, 186, 92, 255), 0)
    goods(s, kind, vx, vy, vw, vh); s.line([(vx + vw * .5, vy), (vx + vw * .5, vy + vh)], 1.6); s.line([(vx + 6, vy + 20), (vx + 22, vy + 5)], 1.6, (255, 250, 230, 255)); s.box(vx - 8, vy + vh + 5, vw + 16, 7, (214, 200, 176, 255), 1.4)
    s.text(w / 2, y - 7, ('ШЛЯПЫ · HATS', 'КАФЕ · CAFÉ', 'ЧАСЫ · CLOCKS', 'ХЛЕБ · BREAD', 'ИГРУШКИ · TOYS', 'КИНО · CINEMA')[kind], 17, (250, 240, 214, 255), wide=w - 40)
    s.line([(14, h - 5), (w - 14, h - 5)], 3)
    for r in range(3):
        for c in range(4 + r % 2):                       # a few bricks show through the plaster
            if random.random() < .5: bx, by = 18 + c * 13 + (r % 2) * 6, top + 30 + r * 7; s.line([(bx, by), (bx + 10, by), (bx + 10, by + 6), (bx, by + 6), (bx, by)], .9)
    s.wash(); return s


def goods(s, kind, x, y, w, h):
    f = y + h - 6; c = (70, 44, 40, 255); s.line([(x + 3, f), (x + w - 3, f)], 2)
    n = 3 if w < 110 else 4
    for i in range(n):
        q = x + w * (i + .5) / n
        if kind == 0:
            s.line([(q, f), (q, f - 14)], 2.4, c); s.poly([(q - 14, f - 14), (q + 14, f - 14), (q + 9, f - 18), (q + 8, f - (34 if i % 2 else 27)), (q - 8, f - (34 if i % 2 else 27)), (q - 9, f - 18)], [(60, 54, 80, 255), (170, 60, 70, 255)][i % 2], 1.5)
        elif kind == 1:
            s.poly([(q - 11, f - 20), (q + 11, f - 20), (q + 8, f - 4), (q - 8, f - 4)], (250, 244, 232, 255), 1.5); s.arc(q + 11, f - 13, 5, 5, -90, 90, 1.6)
            for k in range(2): s.line([(q - 3 + k * 6, f - 24), (q - 6 + k * 6, f - 30), (q - 2 + k * 6, f - 37)], 1.2)
        elif kind == 2:
            r = 13 if i % 2 else 10; s.oval(q, f - 20 - i % 2 * 5, r, r, (252, 246, 228, 255), 1.8); s.line([(q, f - 20 - i % 2 * 5), (q, f - 29 - i % 2 * 5)], 1.5); s.line([(q, f - 20 - i % 2 * 5), (q + 6, f - 18 - i % 2 * 5)], 1.5); s.line([(q, f - 9), (q, f)], 2.2, c)
        elif kind == 3:
            for k in range(3 - i % 2): s.oval(q, f - 7 - k * 10, 13 - k * 3, 6, (206, 142, 76, 255), 1.5); s.line([(q - 5, f - 10 - k * 10), (q - 1, f - 5 - k * 10)], 1.1)
        elif kind == 4:
            if i % 2: s.oval(q, f - 10, 10, 10, (190, 66, 66, 255), 1.6); s.line([(q - 10, f - 10), (q + 10, f - 10)], 1.6)
            else:
                s.poly([(q - 12, f - 22), (q + 8, f - 24), (q + 12, f - 32), (q + 15, f - 22), (q + 8, f - 8), (q - 10, f - 8)], (140, 96, 66, 255), 1.5); s.arc(q, f - 8, 15, 6, 0, 180, 2)
        else:
            s.box(q - 11, f - 40, 22, 34, (240, 226, 190, 255), 1.4); s.oval(q, f - 27, 6, 6, (216, 60, 60, 255) if i % 2 else (90, 110, 160, 255), 1.2); s.line([(q - 7, f - 14), (q + 7, f - 14)], 1.4)


def moon():
    s = Sheet(420, 420); c = 210
    s.oval(c, c, 196, 196, (250, 236, 190, 255), 5)
    outer = [(c + 196 * math.cos(math.radians(a)), c + 196 * math.sin(math.radians(a))) for a in range(-78, 79, 4)]
    inner = [(c + 40 + 150 * math.cos(math.radians(a)), c + 178 * math.sin(math.radians(a))) for a in range(78, -79, -4)]
    s.hatch(outer + inner, 9, 1.4, 110, .6)
    for x, y, r in ((120, 92, 22), (300, 108, 15), (96, 300, 17), (262, 352, 20)): s.oval(x, y, r, r * .8, (236, 216, 160, 255), 1.8)
    for x in (146, 262):                                    # eyes that look down at the street
        s.oval(x, 176, 33, 27, (255, 252, 240, 255), 3); s.oval(x + 3, 186, 13, 15, INK, 0); s.oval(x + 8, 180, 4, 4, (255, 255, 255, 255), 0)
        s.arc(x, 178, 40, 36, 200, 340, 6); s.arc(x, 168, 48, 44, 215, 325, 5)
    s.line([(206, 190), (192, 244), (204, 256), (224, 252)], 4.5)
    s.arc(204, 262, 74, 58, 22, 158, 6); s.arc(204, 296, 26, 15, 30, 150, 3.4)
    for x in (108, 304): s.oval(x, 250, 27, 17, (244, 176, 150, 255), 0)
    s.arc(132, 286, 12, 14, 60, 210, 3.5); s.arc(278, 286, 12, 14, -30, 120, 3.5)
    s.wash(8); return s


def train():
    s = Sheet(420, 470); c = 210
    s.poly([(40, 350), (380, 350), (400, 392), (20, 392)], (150, 40, 44, 255), 4)
    s.box(66, 92, 288, 190, (44, 66, 74, 255), 4)
    s.poly([(52, 96), (90, 52), (330, 52), (368, 96)], (30, 44, 52, 255), 4)
    for x in (84, 292): s.box(x, 116, 44, 62, (255, 214, 120, 255), 3)
    s.oval(c, 222, 128, 128, (52, 78, 88, 255), 5); s.oval(c, 222, 108, 108, (38, 56, 66, 255), 4)
    s.hatch([(c, 114), (c + 108, 150), (c + 108, 300), (c, 330)], 8, 1.4, 90)
    for a in range(12): s.oval(c + 118 * math.cos(a * math.pi / 6), 222 + 118 * math.sin(a * math.pi / 6), 5, 5, (190, 160, 90, 255), 1.4)
    s.poly([(182, 100), (174, 20), (246, 20), (238, 100)], (30, 44, 52, 255), 4); s.box(164, 8, 92, 18, (190, 150, 80, 255), 3.4)
    s.oval(c, 160, 36, 36, (190, 150, 80, 255), 4); s.oval(c, 160, 27, 27, (255, 246, 204, 255), 2)
    for x in (168, 252): s.oval(x, 214, 15, 18, (255, 252, 240, 255), 3); s.oval(x + (4 if x < 200 else -4), 219, 6, 8, INK, 0)   # a good-natured engine
    s.arc(c, 236, 54, 40, 25, 155, 5.5)
    for x in (84, 336): s.oval(x, 368, 21, 21, (200, 170, 100, 255), 3.4)
    for i in range(8): s.poly([(70 + i * 35, 396), (98 + i * 35, 396), (c + (98 + i * 35 - c) * .8 - 6, 462), (c + (70 + i * 35 - c) * .8 + 6, 462)], (150, 40, 44, 255), 2.4)
    s.wash(10); return s


SKIN = (246, 214, 190, 255)
SHADE = (222, 176, 150, 255)


def face(s, x, y, r, lady, shut=False):
    s.oval(x, y, r, r * 1.1, SKIN, 2.6)
    s.hatch([(x + r * .45, y - r * .8), (x + r * .98, y - r * .2), (x + r * .9, y + r * .5), (x + r * .3, y + r * 1.02), (x + r * .62, y + r * .3)], 5, .9, 60)
    for k in (-1, 1):
        ex, ey = x + k * r * .4, y - r * .04
        if shut:
            s.arc(ex, ey - r * .02, r * .21, r * .15, 15, 165, 2.6)
            for q in (30, 90, 150): s.line([(ex + r * .21 * math.cos(math.radians(q)), ey + r * .13 * math.sin(math.radians(q))), (ex + r * .30 * math.cos(math.radians(q)), ey + r * .24 * math.sin(math.radians(q)))], 1.5)
        else:
            s.oval(ex, ey, r * .21, r * .25, (255, 255, 255, 255), 1.6); s.oval(ex + 1.6, ey + r * .03, r * .125, r * .17, (62, 44, 48, 255), 0); s.oval(ex + 1.6, ey + r * .03, r * .07, r * .1, INK, 0); s.oval(ex + 3.4, ey - r * .05, r * .045, r * .05, (255, 255, 255, 255), 0)
            s.arc(ex, ey + r * .02, r * .27, r * .33, 195, 345, 3)
            if lady:
                for q in (205, 235, 305, 335): s.line([(ex + r * .26 * math.cos(math.radians(q)), ey + r * .33 * math.sin(math.radians(q))), (ex + r * .37 * math.cos(math.radians(q)), ey + r * .45 * math.sin(math.radians(q)))], 1.7)
        s.line([(x + k * r * .14, y - r * .5), (x + k * r * .38, y - r * (.66 if lady else .58)), (x + k * r * .64, y - r * (.56 if lady else .44))], 2 if lady else 3.2)
        s.oval(x + k * r * .62, y + r * .38, r * .19, r * .13, (240, 160, 146, 255), 0)
    s.line([(x + 1, y + r * .06), (x - 3, y + r * .3), (x + 3, y + r * .33)], 1.8); s.line([(x + r * .16, y + r * .1), (x + r * .14, y + r * .26)], 1, SHADE)
    if lady:
        s.poly([(x - 8, y + r * .6), (x - 3, y + r * .52), (x, y + r * .56), (x + 3, y + r * .52), (x + 8, y + r * .6), (x, y + r * .75)], (186, 40, 58, 255), 1); s.line([(x - 8, y + r * .6), (x + 8, y + r * .6)], 1.1)
        s.oval(x + r * .33, y + r * .66, 1.6, 1.6, INK, 0)
    else:
        s.poly([(x - 16, y + r * .5), (x, y + r * .4), (x + 16, y + r * .5), (x + 22, y + r * .38), (x + 11, y + r * .62), (x, y + r * .52), (x - 11, y + r * .62), (x - 22, y + r * .38)], (60, 40, 34, 255), 1); s.arc(x, y + r * .56, 9, 6, 20, 160, 2)


def hand(s, x, y, way, colour, size=1.):
    """A glove or a hand: a palm, a thumb, three fingers."""
    for k in range(3): s.line([(x + (k - 1) * 4.4 * size, y + 4 * size), (x + (k - 1) * 5 * size + way * 1.5, y + 14 * size)], 6.6 * size); s.line([(x + (k - 1) * 4.4 * size, y + 4 * size), (x + (k - 1) * 5 * size + way * 1.5, y + 14 * size)], 3.8 * size, colour)
    s.line([(x + way * 5 * size, y), (x + way * 11 * size, y + 8 * size)], 6.4 * size); s.line([(x + way * 5 * size, y), (x + way * 11 * size, y + 8 * size)], 3.6 * size, colour); s.oval(x, y, 8.4 * size, 8 * size, colour, 1.8)


def limb(s, pts, w, c): s.line(pts, w); s.oval(*pts[1], w * .47, w * .47, INK, 0); s.line(pts, w - 4.6, c); s.oval(*pts[1], w * .47 - 2.2, w * .47 - 2.2, c, 0)


def gentleman(step):
    s = Sheet(230, 470); x = 114; k = [24, -5, -22, -5][step]; coat, trousers, white = (46, 60, 100, 255), (70, 70, 88, 255), (250, 246, 238, 255)
    for a, c in ((-k, (56, 56, 72, 255)), (k, trousers)):
        knee = x + a * .42 + (5 if a > 8 else 0)
        s.poly([(x - 14, 268), (x + 14, 268), (knee + 12, 345), (x + a + 12, 424), (x + a - 12, 424), (knee - 13, 345)], c, 2.6)
        s.line([(x + 1, 290), (knee, 345), (x + a, 420)], 1.3); s.line([(knee - 10, 342), (knee - 2, 348), (knee + 8, 345)], 1.3); s.line([(x + a - 11, 416), (x + a + 11, 416)], 1.4)
        s.poly([(x + a - 14, 423), (x + a + 12, 423), (x + a + 24, 432), (x + a + 37, 437), (x + a + 36, 445), (x + a - 15, 445)], (30, 26, 30, 255), 2.4); s.line([(x + a + 16, 431), (x + a + 28, 435)], 1.6, (150, 150, 164, 255)); s.poly([(x + a - 14, 424), (x + a + 9, 424), (x + a + 12, 434), (x + a - 12, 434)], white, 1.4)
    for q, a in ((-1, k * .8),): limb(s, [(x + q * 32, 154), (x + q * 47 + a * .3, 206), (x + q * 40 + a, 248)], 20, (40, 52, 88, 255)); s.line([(x + q * 40 + a - 8, 246), (x + q * 40 + a + 8, 246)], 6, white); hand(s, x + q * 40 + a, 257, 1, white)
    s.poly([(x - 41, 280), (x - 37, 210), (x - 36, 146), (x - 15, 128), (x + 15, 128), (x + 36, 146), (x + 37, 210), (x + 41, 280), (x + 26, 318), (x + 12, 286), (x, 262), (x - 12, 286), (x - 26, 318)], coat, 3)
    s.poly([(x - 14, 132), (x + 14, 132), (x + 11, 196), (x, 236), (x - 11, 196)], (196, 172, 120, 255), 2)
    s.poly([(x - 13, 130), (x + 13, 130), (x, 176)], white, 2)
    for q in (-1, 1): s.poly([(x + q * 14, 128), (x + q * 31, 146), (x + q * 22, 162), (x + q * 26, 170), (x + q * 3, 234), (x + q * 11, 190)], (62, 80, 128, 255), 2)
    for y in (192, 206, 220): s.oval(x, y, 2.6, 2.6, (240, 208, 110, 255), 1)
    s.line([(x + 2, 208), (x + 13, 216), (x + 23, 210)], 1.8, (240, 208, 110, 255)); s.poly([(x + 17, 178), (x + 30, 176), (x + 27, 166), (x + 23, 173), (x + 19, 165)], white, 1.4)
    s.hatch([(x + 14, 150), (x + 38, 150), (x + 42, 280), (x + 26, 312), (x + 18, 250)], 6, 1, 96)
    for a, b_, c in ((-30, 226, -36), (-22, 240, -30), (29, 236, 36)): s.line([(x + a, b_), (x + c, b_ + 42)], 1.3)
    s.poly([(x - 16, 133), (x - 2, 142), (x - 16, 152)], (190, 50, 60, 255), 1.7); s.poly([(x + 16, 133), (x + 2, 142), (x + 16, 152)], (190, 50, 60, 255), 1.7); s.oval(x, 142, 4, 5, (160, 36, 50, 255), 1.6)
    for q, a in ((1, -k * .8),): limb(s, [(x + q * 34, 154), (x + q * 48 + a * .3, 206), (x + q * 41 + a, 248)], 20, coat); s.line([(x + q * 41 + a - 8, 246), (x + q * 41 + a + 8, 246)], 6, white); hand(s, x + q * 41 + a, 257, -1, white); s.line([(x + 40, 200), (x + 52 + a * .3, 210)], 1.4)
    for q in (-1, 1): s.oval(x + q * 38, 92, 6.5, 10, SKIN, 2.2)
    face(s, x, 88, 39, False, step == 3)
    s.poly([(x - 40, 82), (x - 36, 54), (x - 10, 44), (x + 20, 46), (x + 38, 60), (x + 40, 82), (x + 34, 68), (x + 6, 57), (x - 18, 62), (x - 32, 72)], (70, 44, 34, 255), 2.2)
    for a in (-24, -8, 10, 26): s.line([(x + a, 52 + abs(a) * .2), (x + a + 5, 60 + abs(a) * .25)], 1.2, (130, 92, 70, 255))
    s.wash(6); return s


def lady(step):
    s = Sheet(240, 470); x = 118; k = [13, 0, -13, 0][step]; dress, deep = (224, 130, 150, 255), (168, 60, 90, 255)
    for a in (-k - 8, k + 8): s.line([(x + a * .7, 376), (x + a, 428)], 9.5); s.line([(x + a * .7, 376), (x + a, 428)], 6, (246, 224, 206, 255)); s.poly([(x + a - 9, 424), (x + a + 8, 422), (x + a + 23, 440), (x + a + 8, 441), (x + a - 3, 434), (x + a - 6, 444), (x + a - 10, 444)], (150, 40, 60, 255), 2); s.line([(x + a - 6, 424), (x + a + 7, 430)], 1.6)
    limb(s, [(x - 25, 158), (x - 43 - k * .4, 208), (x - 34 - k, 244)], 14, SKIN); s.line([(x - 41 - k, 240), (x - 27 - k, 243)], 3, (240, 208, 110, 255)); hand(s, x - 34 - k, 252, 1, SKIN, .82)
    hem = [(x - 60 + k * .5 + i * 15, 384 + (7 if i % 2 else 0)) for i in range(9)]
    s.poly([(x - 24, 146), (x - 12, 152), (x, 160), (x + 12, 152), (x + 24, 146), (x + 29, 200), (x + 32, 252)] + hem[::-1] + [(x - 32, 252), (x - 29, 200)], dress, 3)
    s.poly([(x - 12, 150), (x, 160), (x + 12, 150), (x + 8, 140), (x - 8, 140)], SKIN, 1.8)
    for i in range(7): u = i / 6; s.line([(x - 28 + u * 56, 268), (x - 34 + u * 68 + k * .2, 320), (x - 52 + u * 104 + k * .5, 382)], 1.5 if i % 2 else 2.1)
    s.hatch([(x + 8, 156), (x + 27, 150), (x + 33, 252), (x + 58, 384), (x + 22, 388), (x + 14, 260)], 6, 1, 92)
    s.line([(x - 34, 256), (x, 269), (x + 34, 256)], 14); s.line([(x - 33, 256), (x, 269), (x + 33, 256)], 9.5, deep)
    for q in (-1, 1): s.poly([(x + 24, 262), (x + 24 + q * 15, 252), (x + 24 + q * 13, 274)], deep, 1.6)
    s.line([(x + 24, 264), (x + 21, 300)], 4.6, deep); s.line([(x + 25, 264), (x + 31, 294)], 4.6, deep); s.oval(x + 24, 263, 4.4, 4.4, (190, 80, 112, 255), 1.4)
    for i in range(11): t = i / 10; s.oval(x - 19 + 38 * t, 150 + 44 * math.sin(math.pi * t) ** .8, 2.7, 2.7, (252, 246, 236, 255), 1)
    limb(s, [(x + 25, 158), (x + 44 + k * .4, 206), (x + 35 + k, 242)], 14, SKIN); s.line([(x + 28 + k, 240), (x + 42 + k, 238)], 3, (240, 208, 110, 255)); hand(s, x + 35 + k, 250, -1, SKIN, .82)
    face(s, x, 104, 37, True, step == 3)
    s.poly([(x - 41, 114), (x - 45, 84), (x - 28, 58), (x + 8, 52), (x + 34, 64), (x + 46, 90), (x + 42, 116), (x + 31, 121), (x + 36, 100), (x + 30, 88), (x, 80), (x - 31, 90), (x - 36, 102), (x - 30, 121)], (90, 50, 40, 255), 2.4)
    for q in (-1, 1): s.arc(x + q * 38, 107, 6, 7, 0, 300, 1.4, (150, 98, 80, 255))
    s.poly([(x - 48, 84), (x - 42, 60), (x - 30, 42), (x, 31), (x + 30, 42), (x + 42, 60), (x + 48, 84), (x + 24, 72), (x, 69), (x - 24, 72)], deep, 2.8)
    s.line([(x - 46, 78), (x - 23, 65), (x, 62), (x + 23, 65), (x + 46, 78)], 6.4, (226, 190, 150, 255)); s.line([(x - 46, 81), (x - 23, 69), (x, 66), (x + 23, 69), (x + 46, 81)], 1.2)
    for a in range(5): s.oval(x + 33 + 7 * math.cos(a * 1.257), 66 + 7 * math.sin(a * 1.257), 5.4, 5.4, (250, 236, 210, 255), 1.2)
    s.oval(x + 33, 66, 4, 4, (240, 208, 110, 255), 1.2); s.hatch([(x + 8, 34), (x + 32, 44), (x + 46, 80), (x + 22, 68)], 5, .9, 90)
    for q in (-1, 1): s.line([(x + q * 37, 118), (x + q * 38, 127)], 1.6, (240, 208, 110, 255)); s.oval(x + q * 38, 129, 2.8, 2.8, (252, 246, 236, 255), 1)
    s.wash(6); return s


def flower_girl(step):
    s = Sheet(230, 410); x = 106; k = [11, 0, -11, 0][step]; dress = (96, 150, 130, 255)
    for a in (-k - 8, k + 8): s.line([(x + a, 318), (x + a, 366)], 11); s.line([(x + a, 318), (x + a, 366)], 7, (250, 246, 238, 255)); s.line([(x + a - 4, 340), (x + a + 4, 340)], 2, (200, 90, 90, 255)); s.poly([(x + a - 10, 360), (x + a + 8, 360), (x + a + 10, 370), (x + a + 22, 376), (x + a + 21, 384), (x + a - 11, 384)], (96, 62, 50, 255), 2.2); s.line([(x + a - 1, 364), (x + a + 9, 368)], 1.3, (230, 210, 180, 255))
    hem = [(x - 56 + i * 14, 326 + (6 if i % 2 else 0)) for i in range(9)]
    s.poly([(x - 23, 136), (x + 23, 136), (x + 30, 196)] + hem[::-1] + [(x - 30, 196)], dress, 3)
    for i in (0, 1, 5, 6): u = i / 6; s.line([(x - 28 + 56 * u, 206), (x - 50 + 100 * u, 322)], 1.6)
    s.poly([(x - 16, 184), (x + 16, 184), (x + 36, 300), (x + 24, 310), (x + 12, 304), (x, 311), (x - 12, 304), (x - 24, 310), (x - 36, 300)], (252, 246, 230, 255), 2.2)
    s.poly([(x - 20, 238), (x + 20, 238), (x + 22, 266), (x, 272), (x - 22, 266)], (240, 230, 206, 255), 1.5); s.line([(x - 22, 190), (x + 22, 190)], 5, (252, 246, 230, 255)); s.line([(x - 23, 187), (x + 23, 187)], 1.3); s.line([(x - 23, 194), (x + 23, 194)], 1.3)
    s.poly([(x - 17, 136), (x, 158), (x + 17, 136), (x + 22, 146), (x + 6, 168), (x, 162), (x - 6, 168), (x - 22, 146)], (252, 246, 230, 255), 1.8); s.oval(x, 162, 4, 4, (222, 90, 80, 255), 1.3)
    s.hatch([(x + 14, 150), (x + 24, 140), (x + 54, 324), (x + 38, 326), (x + 26, 210)], 6, 1, 92)
    limb(s, [(x - 23, 150), (x - 41, 190), (x - 24 - k, 220)], 15, dress); s.line([(x - 32 - k, 214), (x - 20 - k, 222)], 5, (252, 246, 230, 255)); hand(s, x - 22 - k, 228, 1, SKIN, .8)
    limb(s, [(x + 23, 150), (x + 47, 184), (x + 58, 200)], 15, dress)
    s.arc(x + 64, 226, 34, 38, 180, 360, 5); s.arc(x + 64, 226, 34, 38, 180, 360, 2.4, (222, 178, 116, 255)); s.poly([(x + 26, 226), (x + 102, 226), (x + 92, 272), (x + 36, 272)], (196, 150, 92, 255), 2.6)
    for r in range(4):
        for c in range(7): bx = x + 32 + r * 2.4 + c * (9.6 - r * .7); s.arc(bx + 4, 234 + r * 10, 4.4, 3.6, 180 * (r + c & 1), 180 + 180 * (r + c & 1), 1.4)
    for i in range(9):
        c = ((236, 120, 140, 255), (250, 236, 200, 255), (214, 70, 90, 255), (240, 190, 110, 255), (236, 140, 170, 255))[i % 5]; fx, fy = x + 34 + i * 7.6, 220 - (i % 3) * 7
        if i % 3 == 1: s.poly([(fx, fy + 6), (fx - 7, fy - 14), (fx + 3, fy - 5)], (84, 150, 88, 255), 1.3)
        for a in range(5): s.oval(fx + 5 * math.cos(a * 1.257), fy + 5 * math.sin(a * 1.257), 4.2, 4.2, c, 1)
        s.oval(fx, fy, 2.6, 2.6, (250, 214, 110, 255), .9)
    hand(s, x + 60, 196, -1, SKIN, .8); face(s, x, 96, 35, True, step == 3)
    for k_ in (-1, 0, 1): s.oval(x + k_ * 7, 108 - abs(k_), 1.1, 1.1, (206, 140, 110, 255), 0)
    for q in (-1, 1):
        for i in range(4): s.oval(x + q * (39 + i * 1.5), 112 + i * 11, 6.6 - i * .4, 7, (150, 90, 56, 255), 1.7)
        s.poly([(x + q * 44, 152), (x + q * 38, 164), (x + q * 50, 163)], (222, 90, 80, 255), 1.4)
    s.poly([(x - 42, 122), (x - 46, 74), (x - 20, 47), (x + 20, 47), (x + 46, 74), (x + 42, 122), (x + 33, 88), (x, 74), (x - 33, 88)], (222, 90, 80, 255), 2.8); s.line([(x - 34, 86), (x - 16, 76), (x, 73), (x + 16, 76), (x + 34, 86)], 1.4)
    s.line([(x - 31, 90), (x - 14, 82), (x - 4, 80)], 3.4, (150, 90, 56, 255))
    for r in range(2):
        for i in range(5): s.oval(x - 30 + i * 15 + r * 6, 62 - (2 - abs(i - 2)) * 4 + r * 11, 2.7, 2.7, (252, 246, 230, 255), 0)
    s.hatch([(x + 18, 50), (x + 44, 74), (x + 42, 116), (x + 32, 84)], 5, .9, 90); s.wash(6); return s


# ==== what fills the square
def poster(s, x, y, w, h, kind):
    paper = ((246, 226, 180, 255), (232, 214, 220, 255), (206, 222, 226, 255), (250, 238, 214, 255))[kind]; s.box(x, y, w, h, paper, 2); c = x + w / 2
    if kind == 0:
        for a in range(12): t = a * math.pi / 6; s.poly([(c, y + h * .42), (c + w * .46 * math.cos(t), y + h * .42 + w * .46 * math.sin(t)), (c + w * .46 * math.cos(t + .24), y + h * .42 + w * .46 * math.sin(t + .24))], (222, 90, 76, 255), 0)
        s.oval(c, y + h * .45, w * .19, w * .21, SKIN, 1.8); s.poly([(c - w * .26, y + h * .32), (c + w * .26, y + h * .32), (c + w * .16, y + h * .29), (c + w * .18, y + h * .13), (c - w * .18, y + h * .13), (c - w * .16, y + h * .29)], (48, 46, 60, 255), 1.8)
        for q in (-1, 1): s.oval(c + q * w * .07, y + h * .43, 2.2, 3, INK, 0)
        s.arc(c, y + h * .48, w * .07, 5, 20, 160, 2); s.text(c, y + h * .75, 'ЗВЕЗДА', w * .19, (150, 36, 44, 255), wide=w * .9); s.text(c, y + h * .89, 'THE STAR', w * .13, wide=w * .9)
    elif kind == 1:
        s.poly([(x + 5, y + h * .62), (x + w - 5, y + h * .54), (x + w - 5, y + h * .64), (x + 5, y + h * .66)], (110, 90, 100, 255), 0); s.oval(c, y + h * .38, w * .27, w * .27, (52, 78, 88, 255), 2.4); s.oval(c, y + h * .30, w * .08, w * .08, (255, 246, 204, 255), 1.6); s.poly([(c - w * .3, y + h * .54), (c + w * .3, y + h * .54), (c + w * .38, y + h * .64), (c - w * .38, y + h * .64)], (150, 40, 44, 255), 2)
        for i in range(3): s.oval(c + 6 + i * w * .12, y + h * (.14 - i * .025), 6 + i * 3, 5 + i * 2, (240, 236, 236, 255), 1.4)
        s.text(c, y + h * .76, 'ПОЕЗД!', w * .2, (40, 60, 76, 255), wide=w * .9); s.text(c, y + h * .89, 'THE TRAIN!', w * .13, wide=w * .9)
    elif kind == 2:
        s.box(x + 5, y + 5, w - 10, h * .58, (44, 50, 92, 255), 1.4); s.oval(c, y + h * .33, w * .25, w * .25, (250, 236, 190, 255), 1.8); s.oval(c + w * .13, y + h * .29, w * .21, w * .22, (44, 50, 92, 255), 0)
        for i in range(7): s.oval(x + 12 + (i * 37) % (w - 24), y + 14 + (i * 23) % (h * .46), 1.8, 1.8, (255, 246, 214, 255), 0)
        s.text(c, y + h * .75, 'ЛУНА', w * .24, (44, 50, 92, 255), wide=w * .9); s.text(c, y + h * .89, 'THE MOON', w * .13, wide=w * .9)
    else:
        s.text(c, y + h * .17, 'СЕГОДНЯ', w * .16, wide=w * .9); s.text(c, y + h * .30, 'TONIGHT', w * .13, wide=w * .9); s.line([(x + 10, y + h * .39), (x + w - 10, y + h * .39)], 2)
        for q, col in ((-1, (46, 60, 100, 255)), (1, (224, 130, 150, 255))): s.oval(c + q * w * .13, y + h * .52, w * .09, w * .1, SKIN, 1.5); s.poly([(c + q * w * .05, y + h * .60), (c + q * w * .21, y + h * .60), (c + q * w * .27, y + h * .80), (c + q * w * .02, y + h * .80)], col, 1.6)
        s.text(c, y + h * .90, 'ВСТРЕЧА', w * .16, (150, 36, 44, 255), wide=w * .9)


def column():
    s = Sheet(270, 760); green = (62, 104, 92, 255)
    s.poly([(24, 750), (30, 690), (240, 690), (246, 750)], (70, 74, 78, 255), 3.4); s.box(38, 176, 194, 516, (226, 212, 184, 255), 3.4)
    poster(s, 46, 196, 118, 206, 0); poster(s, 58, 418, 124, 214, 3); poster(s, 170, 214, 56, 190, 2); poster(s, 188, 426, 40, 196, 1)
    s.poly([(150, 402), (166, 402), (166, 386)], (226, 212, 184, 255), 1.4)
    s.hatch([(168, 178), (232, 178), (232, 690), (168, 690)], 8, 1.1, 80); s.hatch([(38, 178), (54, 178), (54, 690), (38, 690)], 7, 1, 60)
    s.box(26, 150, 218, 30, green, 3.2); s.poly([(26, 150), (60, 96), (210, 96), (244, 150)], green, 3.2)
    for i in range(7): s.poly([(32 + i * 30, 180), (60 + i * 30, 180), (46 + i * 30, 197)], green, 1.8)
    s.poly([(74, 96), (96, 48), (174, 48), (196, 96)], (80, 126, 112, 255), 3); s.line([(135, 48), (135, 16)], 5, green); s.oval(135, 14, 9, 9, (226, 190, 100, 255), 2.4)
    s.text(135, 124, 'ТЕАТР · THEATRE', 19, (250, 236, 200, 255), wide=150); s.box(30, 676, 210, 18, green, 2.6); s.wash(8); return s


def kiosk():
    s = Sheet(470, 640); wood, dark = (168, 72, 64, 255), (120, 48, 48, 255)
    s.box(40, 220, 390, 410, wood, 3.6); s.box(66, 268, 338, 176, (255, 212, 124, 255), 3); s.poly([(66, 444), (404, 444), (404, 330)], (244, 180, 86, 255), 0)
    for i in range(5): poster(s, 78 + i * 64, 280, 54, 84, (0, 2, 1, 3, 0)[i])
    s.box(52, 440, 366, 26, (206, 150, 96, 255), 3)
    for i in range(6): s.poly([(66 + i * 58, 440), (112 + i * 58, 440), (108 + i * 58, 424 - i % 2 * 7), (70 + i * 58, 424 - i % 2 * 7)], (244, 238, 222, 255), 1.8); s.line([(76 + i * 58, 432), (100 + i * 58, 432)], 1.4)
    for i in range(4): s.box(58 + i * 92, 484, 78, 122, dark, 2.4); s.box(68 + i * 92, 496, 58, 98, wood, 1.8)
    s.poly([(18, 226), (60, 142), (410, 142), (452, 226)], (62, 104, 92, 255), 3.8)
    for i in range(9): s.poly([(18 + i * 48.2, 224), (66 + i * 48.2, 224), (66 + i * 48.2, 246), (42 + i * 48.2, 260), (18 + i * 48.2, 246)], (246, 238, 220, 255) if i % 2 else (62, 104, 92, 255), 2)
    s.box(120, 84, 230, 60, (250, 238, 206, 255), 3.2); s.text(235, 104, 'ГАЗЕТЫ', 29, (150, 36, 44, 255), wide=200); s.text(235, 129, 'NEWS', 17, wide=200)
    s.hatch([(330, 150), (408, 150), (446, 222), (360, 222)], 8, 1.1, 90); s.hatch([(396, 262), (430, 262), (430, 628), (396, 628)], 7, 1.1, 90); s.wash(8); return s


def wheel_(s, x, y, r, spokes=10, rim=(120, 70, 52, 255)):
    s.oval(x, y, r, r, rim, 3); s.oval(x, y, r * .82, r * .82, (0, 0, 0, 0), 0); s.d.ellipse([(x - r * .82) * S, (y - r * .82) * S, (x + r * .82) * S, (y + r * .82) * S], fill=(0, 0, 0, 0)); s.arc(x, y, r * .82, r * .82, 0, 360, 2.4)
    for i in range(spokes): a = tau_(i, spokes); s.line([(x, y), (x + r * .84 * math.cos(a), y + r * .84 * math.sin(a))], 6); s.line([(x, y), (x + r * .84 * math.cos(a), y + r * .84 * math.sin(a))], 2.6, (206, 150, 96, 255))
    s.oval(x, y, r * .17, r * .17, (206, 150, 96, 255), 2.4)


def tau_(i, n): return 2 * math.pi * i / n


def cart():
    s = Sheet(520, 430)
    for x in (24, 496): s.box(x - 6, 40, 12, 230, (150, 98, 62, 255), 2.6)
    s.poly([(4, 56), (516, 56), (490, 12), (30, 12)], (236, 150, 160, 255), 3.4)
    for i in range(10): s.poly([(4 + i * 51.2, 54), (55 + i * 51.2, 54), (55 + i * 51.2, 74), (30 + i * 51.2, 88), (4 + i * 51.2, 74)], (252, 246, 230, 255) if i % 2 else (214, 90, 106, 255), 2)
    for row, (y, n) in enumerate(((170, 9), (214, 10), (258, 11))):
        s.box(20 + 4 * (2 - row), y, 480 - 8 * (2 - row), 26, (176, 120, 76, 255), 2.6)
        for i in range(n):
            fx = 46 + i * (430 / (n - 1)); c = ((236, 120, 140, 255), (250, 236, 200, 255), (244, 196, 104, 255), (176, 150, 214, 255), (238, 150, 176, 255), (252, 250, 240, 255))[(i * 2 + row) % 6]
            for q in (-1, 1): s.poly([(fx, y), (fx + q * 15, y - 14), (fx + q * 5, y - 20)], (84, 150, 88, 255), 1.5)
            for dx, dy in ((-11, -17), (11, -18), (0, -27)):
                for a in range(5): s.oval(fx + dx + 5.4 * math.cos(a * 1.257), y + dy + 5.4 * math.sin(a * 1.257), 4.8, 4.8, c, 1)
                s.oval(fx + dx, y + dy, 2.8, 2.8, (250, 214, 110, 255), .9)
    s.poly([(20, 284), (500, 284), (480, 344), (40, 344)], (120, 164, 146, 255), 3.4); s.text(260, 303, 'ЦВЕТЫ', 24, (252, 246, 230, 255), wide=124); s.text(260, 329, 'FLOWERS', 19, (252, 246, 230, 255), wide=124)
    s.line([(480, 330), (516, 344)], 11); s.line([(480, 330), (514, 343)], 6, (176, 120, 76, 255))
    for x in (130, 390): wheel_(s, x, 362, 60)
    s.wash(7); return s


def carriage():
    s = Sheet(920, 520); black, plum = (44, 40, 54, 255), (126, 56, 82, 255)
    s.line([(330, 330), (690, 340)], 9); s.line([(330, 330), (690, 340)], 4.6, (150, 98, 62, 255))
    # the horse, patient, with a blanket
    body = (176, 124, 88, 255)
    for x, a in ((560, -6), (592, 7), (712, -5), (742, 8)): s.poly([(x - 13, 330), (x + 13, 330), (x + a + 8, 410), (x + a + 7, 470), (x + a - 8, 470), (x + a - 7, 410)], (150, 102, 72, 255) if a > 0 else body, 2.6); s.poly([(x + a - 11, 468), (x + a + 10, 468), (x + a + 14, 488), (x + a - 13, 488)], (60, 44, 44, 255), 2.4); s.poly([(x + a - 11, 448), (x + a + 10, 448), (x + a + 14, 470), (x + a - 14, 470)], (240, 230, 214, 255), 1.8)
    s.oval(650, 284, 126, 66, body, 3.4); s.poly([(724, 250), (786, 128), (836, 136), (824, 190), (776, 306)], body, 3.2)
    s.poly([(782, 134), (812, 104), (858, 122), (898, 176), (890, 202), (862, 206), (824, 184)], body, 3.2); s.poly([(800, 112), (806, 76), (822, 104)], body, 2.6); s.oval(838, 140, 6, 7, INK, 0); s.arc(838, 138, 10, 9, 190, 340, 2.4); s.oval(882, 184, 4, 5, INK, 0); s.arc(866, 188, 18, 9, 20, 110, 2.2)
    for i in range(9): u = i / 8; s.poly([(792 - 66 * u, 112 + 130 * u), (770 - 70 * u, 122 + 128 * u), (752 - 56 * u, 158 + 118 * u), (784 - 66 * u, 146 + 120 * u)], (84, 54, 46, 255), 1.4)
    s.line([(530, 250), (500, 300), (514, 372)], 20); s.line([(530, 250), (500, 300), (514, 372)], 14, (84, 54, 46, 255))
    s.poly([(566, 226), (724, 226), (738, 318), (560, 318)], (190, 60, 66, 255), 3)
    for i in range(8): s.line([(566 + i * 22, 318), (564 + i * 22, 332)], 2.2, (240, 208, 110, 255))
    s.line([(560, 304), (738, 304)], 3, (240, 208, 110, 255)); s.line([(826, 150), (846, 196)], 4); s.line([(816, 178), (884, 168)], 4); s.line([(836, 184), (600, 220), (420, 214)], 3)
    # the cab
    s.poly([(80, 130), (120, 90), (330, 90), (366, 130), (366, 300), (330, 356), (110, 356), (80, 300)], plum, 3.8); s.box(160, 142, 122, 96, (255, 214, 124, 255), 3); s.poly([(160, 142), (196, 142), (170, 238), (160, 238)], (240, 226, 200, 255), 1.8); s.poly([(282, 142), (246, 142), (272, 238), (282, 238)], (240, 226, 200, 255), 1.8)
    s.box(152, 246, 138, 106, (146, 72, 98, 255), 2.4); s.oval(278, 300, 5, 5, (240, 208, 110, 255), 1.8); s.poly([(66, 96), (120, 70), (336, 70), (384, 96), (376, 108), (74, 108)], black, 3.4)
    s.poly([(352, 238), (446, 238), (452, 262), (366, 268)], black, 3); s.poly([(440, 262), (470, 330), (444, 336), (400, 270)], black, 3); s.box(376, 136, 24, 44, (255, 232, 160, 255), 2.8); s.poly([(370, 136), (388, 116), (406, 136)], black, 2.4)
    for x, r in ((140, 84), (372, 62)): wheel_(s, x, 494 - r, r, 12, (190, 146, 84, 255))
    s.wash(8); return s


def organ():
    s = Sheet(330, 420)
    s.line([(250, 250), (322, 214)], 11); s.line([(250, 250), (320, 215)], 6, (206, 150, 96, 255)); s.box(34, 96, 226, 176, (150, 74, 62, 255), 3.6); s.box(48, 110, 198, 92, (62, 104, 92, 255), 2.6)
    for i in range(9): h = 74 - abs(i - 4) * 9; s.box(60 + i * 20, 192 - h, 13, h, (240, 208, 110, 255), 1.8); s.poly([(62 + i * 20, 184), (71 + i * 20, 184), (66 + i * 20, 176)], INK, 0)
    s.poly([(24, 98), (147, 54), (270, 98)], (150, 74, 62, 255), 3.4); s.oval(147, 80, 11, 11, (240, 208, 110, 255), 2); s.text(147, 236, 'МУЗЫКА · MUSIC', 20, (250, 236, 200, 255), wide=190); s.box(28, 262, 238, 14, (206, 150, 96, 255), 2.6)
    s.line([(60, 274), (60, 352)], 9); s.line([(60, 274), (60, 352)], 5, (150, 98, 62, 255)); s.line([(230, 274), (244, 408)], 10); s.line([(230, 274), (244, 408)], 5.6, (150, 98, 62, 255)); wheel_(s, 104, 344, 64); s.wash(8); return s


def crank():
    s = Sheet(140, 140); s.oval(70, 70, 60, 60, (206, 150, 96, 255), 3); s.d.ellipse([(70 - 45) * S, (70 - 45) * S, (70 + 45) * S, (70 + 45) * S], fill=(0, 0, 0, 0)); s.arc(70, 70, 45, 45, 0, 360, 2.4)
    for i in range(6): a = tau_(i, 6); s.line([(70, 70), (70 + 50 * math.cos(a), 70 + 50 * math.sin(a))], 7); s.line([(70, 70), (70 + 50 * math.cos(a), 70 + 50 * math.sin(a))], 3.4, (240, 208, 110, 255))
    s.oval(70, 70, 11, 11, (150, 74, 62, 255), 2.4); s.oval(70, 18, 9, 9, (190, 50, 60, 255), 2.2); return s


def crates():
    s = Sheet(330, 270)
    def crate(x, y, w, h, words):
        s.box(x, y, w, h, (190, 142, 92, 255), 3)
        for i in range(1, 4): s.line([(x, y + h * i / 4), (x + w, y + h * i / 4)], 1.6)
        for q in (x, x + w - 13): s.box(q, y, 13, h, (160, 112, 70, 255), 2)
        s.line([(x + 14, y + h - 4), (x + w - 14, y + 4)], 9); s.line([(x + 14, y + h - 4), (x + w - 14, y + 4)], 5, (160, 112, 70, 255)); s.box(x + w * .2, y + h * .36, w * .6, h * .28, (244, 230, 196, 255), 1.6); s.text(x + w / 2, y + h / 2, words, h * .19, wide=w * .54)
    crate(10, 120, 150, 144, 'ФИЛЬМ · FILM'); crate(172, 142, 146, 122, 'СНЕГ · SNOW'); crate(76, 14, 132, 108, 'ЛУНА №2 · MOON'); s.hatch([(230, 146), (318, 146), (318, 262), (250, 262)], 8, 1, 80); s.wash(9); return s


def church():
    s = Sheet(300, 900); wall, roof = (150, 146, 176, 255), (92, 88, 128, 255)
    s.box(70, 300, 160, 590, wall, 3); s.poly([(58, 306), (150, 40), (242, 306)], roof, 3); s.line([(150, 40), (150, 6)], 4); s.line([(138, 18), (162, 18)], 4); s.oval(150, 376, 44, 44, (250, 238, 206, 255), 3)
    for i in range(12): a = tau_(i, 12); s.line([(150 + 36 * math.cos(a), 376 + 36 * math.sin(a)), (150 + 41 * math.cos(a), 376 + 41 * math.sin(a))], 2)
    s.line([(150, 376), (150, 346)], 3); s.line([(150, 376), (172, 386)], 3)
    for y in (470, 600, 730): s.poly([(134, y + 70), (134, y + 18), (150, y), (166, y + 18), (166, y + 70)], (255, 214, 130, 255), 2)
    s.hatch([(190, 306), (230, 306), (230, 890), (190, 890)], 8, 1, 70); s.wash(6); return s


def row():
    """A second street behind the first, paler for the distance."""
    s = Sheet(1500, 380); x = 0
    while x < 1500:
        w = random.randint(92, 160); h = random.randint(190, 300); c = random.choice(((132, 128, 164, 255), (142, 134, 162, 255), (124, 130, 168, 255), (148, 138, 160, 255))); y = 380 - h
        s.box(x, y, w, h, c, 2); s.poly([(x - 5, y), (x + w * .5, y - random.randint(26, 62)), (x + w + 5, y)], (100, 98, 140, 255), 2); s.box(x + w * .7, y - 44, 13, 34, (100, 98, 140, 255), 1.6)
        for r in range(int(h // 54)):
            for q in range(int(w // 38)):
                if random.random() < .74: s.box(x + 12 + q * 36, y + 16 + r * 50, 17, 25, (255, 218, 140, 255) if random.random() < .6 else (92, 96, 140, 255), 1.3)
        x += w
    s.wash(5); return s


def sign():
    s = Sheet(150, 150); s.line([(20, 14), (130, 14)], 6); s.line([(48, 14), (48, 40)], 3); s.line([(102, 14), (102, 40)], 3); s.oval(75, 88, 50, 48, (250, 238, 206, 255), 3.4); s.oval(75, 88, 41, 39, (168, 60, 90, 255), 2)
    s.poly([(48, 100), (102, 100), (96, 94), (94, 66), (56, 66), (54, 94)], (250, 238, 206, 255), 2); s.line([(56, 90), (94, 90)], 4, (240, 190, 100, 255)); return s


def cat(step):
    s = Sheet(150, 140); c = (60, 54, 66, 255); t = [0, 14][step]
    s.line([(104, 122), (134, 108 - t), (128, 74 - t), (140, 60 - t)], 13); s.line([(104, 122), (134, 108 - t), (128, 74 - t), (140, 60 - t)], 8, c); s.poly([(34, 134), (42, 82), (70, 66), (96, 84), (110, 134)], c, 2.6)
    s.oval(62, 50, 30, 26, c, 2.6); s.poly([(36, 40), (36, 10), (56, 27)], c, 2.4); s.poly([(68, 27), (88, 10), (88, 40)], c, 2.4)
    for x in (51, 73):
        if step: s.arc(x, 49, 6, 4, 15, 165, 2, (255, 236, 150, 255))
        else: s.oval(x, 49, 6, 7, (255, 226, 110, 255), 1.4); s.line([(x, 43), (x, 55)], 2.4)
    s.poly([(58, 59), (66, 59), (62, 63)], (240, 160, 160, 255), 1)
    for q in (-1, 1): s.line([(62 + q * 9, 62), (62 + q * 32, 58)], 1.1, (240, 236, 230, 255)); s.line([(62 + q * 9, 65), (62 + q * 31, 67)], 1.1, (240, 236, 230, 255))
    s.oval(50, 130, 10, 6, (240, 236, 230, 255), 1.6); s.oval(74, 130, 10, 6, (240, 236, 230, 255), 1.6); return s


def pigeon(step):
    s = Sheet(130, 110); c, d = (150, 156, 180, 255), (110, 116, 146, 255)
    if step == 2:
        s.poly([(20, 74), (62, 58), (100, 62), (112, 74), (70, 88)], c, 2.2); s.poly([(48, 64), (30, 12), (60, 26), (76, 62)], d, 2.2); s.poly([(66, 62), (82, 10), (98, 34), (88, 64)], c, 2.2); s.oval(106, 62, 11, 10, d, 2); s.poly([(115, 60), (127, 64), (115, 67)], (240, 190, 100, 255), 1.4); s.oval(108, 60, 2, 2, INK, 0); return s
    y = 24 if step == 0 else 66
    s.poly([(8, 70), (34, 56), (66, 46), (88, 56), (84, 80), (56, 88), (28, 80)], c, 2.2); s.poly([(26, 64), (62, 54), (70, 70), (34, 78)], d, 1.8); s.line([(40, 60), (44, 75)], 1.6); s.line([(54, 57), (58, 73)], 1.6)
    s.poly([(74, 52), (84, y + 4), (100, y + 4), (92, 66)], (120, 150, 146, 255), 2); s.oval(94, y, 11, 10, d, 2); s.poly([(103, y - 3), (117, y + 3), (103, y + 5)], (240, 190, 100, 255), 1.4); s.oval(96, y - 2, 2.2, 2.2, INK, 0)
    for x in (52, 64): s.line([(x, 86), (x, 102)], 2.6, (210, 110, 90, 255)); s.line([(x - 5, 103), (x + 7, 103)], 2.4, (210, 110, 90, 255))
    return s


def passer(step):
    s = Sheet(190, 400); x = 94; k = [15, -13][step]; c = (120, 96, 124, 255)
    for a in (-k, k): s.poly([(x - 10, 270), (x + 10, 270), (x + a + 8, 370), (x + a - 8, 370)], (76, 70, 92, 255), 2.2); s.poly([(x + a - 9, 368), (x + a + 8, 368), (x + a + 21, 382), (x + a - 9, 382)], (44, 38, 48, 255), 2)
    s.poly([(x - 26, 130), (x + 26, 130), (x + 40, 290), (x - 40, 290)], c, 2.8); s.line([(x, 150), (x, 288)], 1.8); s.hatch([(x + 8, 134), (x + 26, 134), (x + 40, 288), (x + 16, 288)], 6, 1, 90); s.line([(x - 22, 124), (x + 22, 124)], 14); s.line([(x - 22, 124), (x + 22, 124)], 9, (190, 80, 80, 255)); s.poly([(x - 14, 126), (x - 28, 168), (x - 14, 172)], (190, 80, 80, 255), 1.8)
    limb(s, [(x + 22, 144), (x + 36 + k * .3, 190), (x + 30 + k * .7, 226)], 14, c); s.oval(x, 92, 28, 31, SKIN, 2.4); s.oval(x + 12, 90, 2.6, 3.4, INK, 0); s.line([(x + 22, 92), (x + 32, 98), (x + 23, 102)], 2); s.line([(x + 8, 110), (x + 20, 109)], 2)
    s.poly([(x - 40, 74), (x + 40, 74), (x + 27, 66), (x + 25, 42), (x - 25, 42), (x - 27, 66)], (84, 66, 88, 255), 2.6); s.line([(x - 26, 66), (x + 26, 66)], 5, (190, 80, 80, 255)); s.wash(6); return s


def puff():
    s = Sheet(150, 110); c = (214, 208, 224, 255)
    for x, y, r in ((44, 66, 30), (82, 48, 38), (112, 68, 27), (74, 76, 30)): s.oval(x, y, r, r * .86, c, 2.6)
    for x, y, r in ((44, 66, 28), (82, 48, 36), (112, 68, 25), (74, 76, 28)): s.oval(x, y, r, r * .86, c, 0)
    s.arc(82, 50, 25, 21, 200, 300, 2); s.arc(46, 68, 18, 15, 190, 270, 1.8); return s


def paving():
    """Lies on the stones: a puddle with the moon in it, a drain, an old newspaper."""
    out = {}
    s = Sheet(300, 180); s.oval(150, 90, 140, 78, (84, 92, 130, 255), 3); s.oval(142, 88, 116, 60, (104, 114, 156, 255), 0); s.oval(184, 78, 26, 18, (250, 236, 190, 255), 1.6); s.line([(60, 104), (118, 108)], 2, (190, 198, 224, 255)); s.line([(150, 124), (220, 120)], 2, (190, 198, 224, 255)); out['puddle'] = s
    s = Sheet(180, 180); s.oval(90, 90, 84, 84, (74, 72, 84, 255), 3.4); s.oval(90, 90, 70, 70, (96, 94, 108, 255), 2)
    for r in (22, 40, 58): s.arc(90, 90, r, r, 0, 360, 2.4)
    for i in range(12): a = tau_(i, 12); s.line([(90 + 22 * math.cos(a), 90 + 22 * math.sin(a)), (90 + 58 * math.cos(a), 90 + 58 * math.sin(a))], 2.4)
    out['drain'] = s
    s = Sheet(220, 160); s.poly([(16, 30), (112, 18), (204, 34), (196, 140), (108, 128), (22, 146)], (240, 232, 212, 255), 2.4); s.line([(112, 18), (108, 128)], 1.8); s.text(62, 44, 'ВЕСТИ', 20, wide=74); s.text(156, 46, 'NEWS', 20, wide=74)
    for i in range(6): s.line([(32, 62 + i * 12), (98, 58 + i * 12)], 1.6); s.line([(122, 60 + i * 12), (184, 62 + i * 12)], 1.6)
    out['paper'] = s; return out


def hat():
    s = Sheet(190, 130)
    s.oval(95, 104, 86, 17, (40, 38, 50, 255), 3.4); s.poly([(48, 104), (40, 20), (150, 20), (142, 104), (95, 112)], (48, 46, 60, 255), 3.4); s.oval(95, 21, 55, 11, (66, 64, 82, 255), 3)
    s.poly([(46, 100), (45, 78), (95, 87), (145, 78), (144, 100), (95, 110)], (190, 50, 60, 255), 2.4); s.hatch([(100, 24), (148, 24), (142, 100), (100, 108)], 7, 1.2, 100); return s


def rose():
    s = Sheet(150, 230); red = (226, 28, 44, 255)
    s.line([(76, 86), (70, 150), (80, 222)], 9); s.line([(76, 86), (70, 150), (80, 222)], 5, (70, 130, 76, 255))
    for q, y in ((-1, 146), (1, 176)): s.poly([(74, y + 6), (74 + q * 26, y - 16), (74 + q * 52, y - 10), (74 + q * 32, y + 8)], (84, 150, 88, 255), 2.4)
    for a in range(6): s.oval(75 + 30 * math.cos(a * 1.047), 54 + 26 * math.sin(a * 1.047), 27, 24, red, 2.4)
    s.oval(75, 54, 30, 27, (240, 50, 62, 255), 2.4); s.arc(75, 54, 21, 18, 20, 250, 2.6); s.arc(77, 53, 13, 11, 180, 420, 2.6); s.arc(75, 54, 5, 5, 0, 300, 2.4); return s


def lamp(on):
    s = Sheet(170, 620); iron = (46, 58, 60, 255)
    s.poly([(58, 616), (68, 566), (102, 566), (112, 616)], iron, 3); s.box(78, 170, 14, 400, iron, 2.8)
    for y in (300, 440, 548): s.box(71, y, 28, 9, iron, 2.2)
    s.arc(60, 206, 26, 26, 300, 520, 4); s.arc(110, 206, 26, 26, 20, 240, 4)
    s.poly([(50, 78), (120, 78), (106, 166), (64, 166)], (255, 232, 160, 255) if on else (84, 98, 118, 255), 3.4)
    if on: s.oval(85, 128, 15, 25, (255, 252, 230, 255), 0)
    s.line([(85, 78), (85, 166)], 2.6); s.poly([(42, 80), (62, 42), (108, 42), (128, 80)], iron, 3.4); s.oval(85, 34, 9, 11, iron, 3); return s


def lever():
    s = Sheet(70, 300); s.poly([(28, 290), (31, 40), (41, 40), (44, 290)], (150, 60, 54, 255), 3); s.oval(36, 28, 21, 21, (244, 226, 190, 255), 3.4); s.oval(36, 28, 8, 8, (190, 50, 60, 255), 2); return s


def points():
    s = Sheet(200, 110); s.poly([(14, 106), (34, 46), (166, 46), (186, 106)], (92, 74, 62, 255), 3.4); s.box(80, 28, 40, 24, (60, 62, 70, 255), 3)
    for x in (44, 156): s.oval(x, 82, 7, 7, (200, 180, 130, 255), 2)
    return s


def card():
    s = Sheet(1000, 460); s.box(4, 4, 992, 452, (22, 20, 28, 255), 4); cream = (244, 234, 206, 255)
    for i, m in enumerate((20, 30)): s.line([(m, m), (1000 - m, m), (1000 - m, 460 - m), (m, 460 - m), (m, m)], 4 - 2 * i, cream)
    for q in (0, 1):
        for r in (0, 1):
            fx = lambda x: 1000 - x if q else x; fy = lambda y: 460 - y if r else y
            for k in range(4): s.arc(fx(52), fy(52), 14 + 14 * k, 14 + 14 * k, *((0, 90) if not q and not r else (90, 180) if q and not r else (180, 270) if q else (270, 360)), 2.6, cream)
            s.oval(fx(52), fy(52), 7, 7, cream, 0)
    return s


def piece():
    """The piece of film that lies in the other four places."""
    s = Sheet(200, 280); s.poly([(14, 10), (186, 4), (190, 272), (8, 276)], (30, 27, 34, 255), 2)
    for i in range(9):
        for x in (22, 162): s.box(x, 16 + i * 29, 16, 15, (250, 240, 214, 255), 0)
    for y in (20, 146): s.box(48, y, 104, 112, (238, 226, 194, 255), 1.6)
    s.oval(100, 74, 34, 34, (250, 246, 226, 255), 2.4); s.arc(100, 80, 17, 13, 25, 155, 2.6); s.oval(89, 68, 4, 5, INK, 0); s.oval(111, 68, 4, 5, INK, 0)
    s.oval(100, 192, 18, 16, (226, 28, 44, 255), 2.2); s.line([(100, 208), (97, 250)], 3, (70, 130, 76, 255)); return s


def bench():
    s = Sheet(330, 170)
    for y in (26, 52, 78): s.box(18, y, 294, 18, (150, 98, 62, 255), 2.6)
    s.box(8, 100, 314, 18, (170, 112, 72, 255), 2.8)
    for x in (36, 280): s.box(x, 16, 13, 150, (46, 58, 60, 255), 2.6)
    s.wash(8); return s


def backdrop():
    s = Sheet(2048, 640)
    for y in range(640):
        t = y / 640; s.d.rectangle([0, y * S, 2048 * S, y * S + S], fill=tuple(int(a + (b - a) * t ** 1.3) for a, b in zip((26, 34, 78), (150, 120, 150))) + (255,))
    for i in range(190):
        x, y, r = random.uniform(0, 2048), random.uniform(0, 440), random.choice((1.4, 2, 2.6, 5))
        if r < 5: s.oval(x, y, r, r, (255, 246, 214, 255), 0)
        else: s.poly([(x + (r * (2 if k % 2 == 0 else .7)) * math.cos(k * math.pi / 5 - 1.571), y + (r * (2 if k % 2 == 0 else .7)) * math.sin(k * math.pi / 5 - 1.571)) for k in range(10)], (255, 240, 190, 255), 1.4)
    for x, y, w in ((180, 150, 130), (760, 96, 170), (1280, 190, 140), (1800, 120, 160)):
        for k in range(5): s.oval(x + (k - 2) * w * .3, y - (2 - abs(k - 2)) * 12, w * .25, 24, (190, 176, 204, 255), 0)
        s.arc(x, y + 10, w * .7, 14, 10, 170, 2.6)
    for layer, (base, c) in enumerate(((430, (74, 76, 124, 255)), (490, (54, 54, 92, 255)))):
        x = -20; pts = [(-20, 640)]
        while x < 2070:
            w = random.randint(44, 104); h = random.randint(20, 118); y = base - h
            pts += [(x, y), (x + w * .5, y - random.choice((0, 0, 26, 40))), (x + w, y)]; x += w
        s.poly(pts + [(2070, 640)], c, 2.4)
        for i in range(120): s.box(random.uniform(0, 2040), random.uniform(base - 6, base + 80), 6, 9, (255, 214, 130, 255), 0)
    s.wash(3, 120); return s


def cobbles():
    s = Sheet(512, 512); s.d.rectangle([0, 0, 512 * S, 512 * S], fill=(96, 88, 100, 255))
    for r in range(16):
        for c in range(-1, 17):
            x, y = c * 32 + (16 if r % 2 else 0), r * 32; v = random.Random(r * 100 + c % 16).randint(-14, 14)
            s.oval(x + 16, y + 16, 14.4, 14, (140 + v, 130 + v, 142 + v, 255), 1.4); s.arc(x + 16, y + 16, 10, 9, 190, 290, 1.4, (182 + v, 172 + v, 180 + v, 255))
    return s


def pack(items, width=2048):
    items = sorted(items.items(), key=lambda i: -i[1].h); x = y = row = 0; at = {}
    for name, s in items:
        if x + s.w + 4 > width: x, y, row = 0, y + row + 4, 0
        at[name] = (x, y, s); x += s.w + 4; row = max(row, s.h)
    h = 1
    while h < y + row: h *= 2
    im = Image.new('RGBA', (width, h), (0, 0, 0, 0))
    for x, y, s in at.values(): im.paste(s.done(), (x, y))
    return im, {n: [round(v, 6) for v in (x / width, 1 - (y + s.h) / h, s.w / width, s.h / h)] + [s.w, s.h] for n, (x, y, s) in at.items()}


def main(out, plan):
    walls = [(214, 178, 140, 255), (178, 190, 170, 255), (206, 160, 150, 255), (170, 176, 204, 255), (226, 204, 156, 255), (196, 170, 190, 255)]
    roofs = [(150, 78, 70, 255), (84, 92, 120, 255), (110, 80, 96, 255), (150, 92, 66, 255), (78, 104, 100, 255), (120, 72, 76, 255)]
    size = [(250, 470), (300, 400), (230, 540), (270, 430), (240, 500), (310, 380)]
    all_ = {f'house{i}': house(*size[i], walls[i], roofs[i], i) for i in range(6)}
    all_ |= dict(moon=moon(), train=train(), hat=hat(), rose=rose(), lampon=lamp(True), lampoff=lamp(False), lever=lever(), points=points(), card=card(), piece=piece(), bench=bench())
    for i in range(4): all_ |= {f'gent{i}': gentleman(i), f'lady{i}': lady(i), f'girl{i}': flower_girl(i)}
    all_ |= dict(column=column(), kiosk=kiosk(), cart=cart(), carriage=carriage(), organ=organ(), crank=crank(), crates=crates(), church=church(), row=row(), sign=sign(), puff=puff(), **paving())
    for i in range(2): all_ |= {f'cat{i}': cat(i), f'passer{i}': passer(i)}
    for i in range(3): all_[f'pigeon{i}'] = pigeon(i)
    im, at = pack(all_, 4096)
    # Edges keep their own colour under the clear part, or a dark hem would show from afar.
    solid = im.copy(); blur = im.filter(ImageFilter.GaussianBlur(5)); r, g, b, a = blur.split()
    base = Image.composite(solid.convert('RGB'), Image.merge('RGB', [Image.eval(c, lambda v: v) for c in (r, g, b)]), im.split()[3])
    im = Image.merge('RGBA', base.split() + (im.split()[3],))
    im.save(out, optimize=True); backdrop().done().convert('RGB').save(out.replace('.png', '-sky.jpg'), quality=88); cobbles().done().convert('RGB').save(out.replace('.png', '-street.jpg'), quality=88)
    json.dump(at, open(plan, 'w'), separators=(',', ':')); print(im.size, len(at))


main(*sys.argv[1:3])
