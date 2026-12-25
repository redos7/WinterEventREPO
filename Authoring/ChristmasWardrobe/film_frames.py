"""The sixteen small pictures that run down the film star's cape: a train, a pair of dancers, the moon, a house in the snow, four steps of
each. Drawn here.   python film_frames.py <out.png>"""
import math, random, sys
from PIL import Image, ImageDraw
S, N = 4, 128
im = Image.new('L', (4 * N, 4 * N))


def picture(kind, k):
    dark = kind in (2, 3)
    p = Image.new('L', (N * S, N * S), 40 if dark else 226); d = ImageDraw.Draw(p)
    q = lambda pts: [(x * S, y * S) for x, y in pts]
    poly = lambda pts, c: d.polygon(q(pts), fill=c)
    oval = lambda x, y, r, c, ry=None: d.ellipse([(x - r) * S, (y - (ry or r)) * S, (x + r) * S, (y + (ry or r)) * S], fill=c)
    line = lambda pts, w, c: d.line(q(pts), fill=c, width=int(w * S), joint='curve')
    if kind == 0:
        poly([(0, 104), (128, 92), (128, 128), (0, 128)], 178)
        for i in range(9): line([(i * 17 - k * 4, 106 - i * 1.4), (i * 17 - 7 - k * 4, 114 - i * 1.2)], 3, 70)
        line([(0, 104), (128, 93)], 2.4, 30)
        poly([(26, 58), (84, 52), (86, 86), (28, 92)], 24); poly([(80, 34), (112, 31), (114, 86), (84, 88)], 24); poly([(76, 32), (117, 27), (117, 34), (76, 39)], 14)
        poly([(88, 44), (105, 42), (106, 58), (89, 60)], 236); poly([(34, 58), (32, 34), (47, 33), (46, 56)], 24); poly([(28, 32), (50, 30), (50, 36), (28, 38)], 14); oval(63, 52, 8, 24)
        oval(24, 75, 6, 250); poly([(26, 88), (10, 104), (30, 102)], 24)
        for x, r in ((42, 11), (66, 11), (99, 14)):
            y = 95 - (x - 42) * .09; oval(x, y, r, 14); oval(x, y, r * .72, 120); a = k * math.pi / 8
            for j in range(4): line([(x - r * .8 * math.cos(a + j * math.pi / 4), y - r * .8 * math.sin(a + j * math.pi / 4)), (x + r * .8 * math.cos(a + j * math.pi / 4), y + r * .8 * math.sin(a + j * math.pi / 4))], 1.6, 14)
        for i in range(5):
            u = (i + k / 4) / 5; oval(40 + u * 74, 26 - 16 * u + 4 * math.sin(i * 2 + u * 9), 6 + 12 * u, int(110 + 90 * u))
    elif kind == 1:
        oval(64, 64, 58, 246); poly([(0, 106), (128, 106), (128, 128), (0, 128)], 190); t = math.sin(k * math.pi / 2) * 7; m = 1 if k < 2 else -1
        x = lambda v: 64 + m * v + t * .3
        poly([(x(6), 46), (x(27), 45), (x(29), 78), (x(9), 78)], 20); poly([(x(10), 76), (x(20), 76), (x(16 - t * .5), 112), (x(8 - t * .5), 112)], 20); poly([(x(20), 76), (x(29), 76), (x(33 + t * .5), 112), (x(25 + t * .5), 112)], 20)
        oval(x(17), 34, 9.5, 20); poly([(x(8), 27), (x(27), 27), (x(25), 11), (x(10), 11)], 14); line([(x(4), 27), (x(31), 27)], 3.4, 14)
        poly([(x(-8), 48), (x(-21), 48), (x(-19), 66), (x(-40 - t), 111), (x(4 - t), 113), (x(-7), 66)], 58); oval(x(-14), 37, 8.5, 58); oval(x(-19), 32, 6, 30)
        line([(x(10), 52), (x(-14), 58)], 5.4, 20); line([(x(-12), 52), (x(4), 40), (x(20), 47)], 4.6, 96)
        line([(x(-20), 52), (x(-34), 44)], 4.4, 96); line([(x(24), 51), (x(38), 60)], 5, 20)
    elif kind == 2:
        rnd = random.Random(5)
        for i in range(16):
            x, y = rnd.uniform(6, 122), rnd.uniform(6, 122); r = 1.4 + 1.7 * ((i + k) % 4 == 0); poly([(x + r * (2 if j % 2 == 0 else .8) * math.cos(j * math.pi / 4), y + r * (2 if j % 2 == 0 else .8) * math.sin(j * math.pi / 4)) for j in range(8)], 225)
        oval(62, 64, 45, 238); oval(38, 56, 40, 40)
        poly([(76, 60), (71, 71), (79, 73)], 238); line([(84, 53), (91, 51), (97, 54)], 2.4, 30)
        if k != 3: oval(91, 59, 4, 30)
        else: line([(86, 60), (96, 60)], 2.4, 30)
        line([(77, 84), (84, 88), (93, 84)], 2.6, 30)
    else:
        rnd = random.Random(8); poly([(0, 92), (40, 80), (90, 90), (128, 78), (128, 128), (0, 128)], 226)
        poly([(34, 60), (94, 60), (94, 98), (34, 98)], 112); poly([(24, 64), (64, 28), (104, 64)], 246); poly([(76, 24), (88, 24), (88, 46), (76, 38)], 112); poly([(73, 20), (91, 20), (91, 26), (73, 26)], 246)
        for x in (42, 72): poly([(x, 68), (x + 14, 68), (x + 14, 82), (x, 82)], 255); line([(x + 7, 68), (x + 7, 82)], 1.6, 40); line([(x, 75), (x + 14, 75)], 1.6, 40)
        poly([(59, 78), (69, 78), (69, 98), (59, 98)], 34)
        for i in range(26): x, y = rnd.uniform(0, 128), rnd.uniform(0, 128); oval((x + k * 2) % 128, (y + k * 32) % 128, rnd.uniform(1.2, 2.6), 255)
    return p.resize((N, N), Image.LANCZOS)


for kind in range(4):
    for k in range(4): im.paste(picture(kind, k), (k * N, kind * N))
im.save(sys.argv[1], optimize=True)
