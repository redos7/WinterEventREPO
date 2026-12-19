"""Bake the cabaret fir's needle sprays, enamel, ribbon and paper with Pillow and NumPy."""
from math import cos, pi, sin, tau
from random import Random

import numpy as np
from PIL import Image, ImageDraw

from hall_finishes import OUT, grid, lozenge, star

GOLD, LIGHT, SHADE = '#edac49', '#ffeb9e', '#b45921'


def save(name, img):
    img.save(OUT / ('fir_' + name + '.png'), optimize=True)


def spruce():
    # Four levels of light along a bough. Each triangle starts with a broad
    # base on the left and narrows to the tip on the right. The alpha gaps
    # leave a fine silhouette while the continuous spine survives mipmapping.
    w, h = 384, 128
    atlas = Image.new('RGBA', (w, h*4))
    rng = Random(210)
    for row in range(4):
        img = Image.new('RGBA', (w, h), (6, 36, 28, 0))
        d = ImageDraw.Draw(img)
        d.polygon([(0, 24), (w, 64), (0, 104)], '#0a3a2b')
        d.line((0, 64, w, 64), '#476339', 3)
        for i in range(33):
            s = i/33
            left = w*s - 36
            for side in (-1, 1):
                length = rng.uniform(44, 79)*(1-.55*s)
                tip = min(w, left+length)
                y = 64 + side*(1-tip/w)*rng.uniform(43, 83)
                width = (1-s)*rng.uniform(6, 12)+1
                col = rng.choice(['#196448', '#18523c', '#246542', '#145140', '#1c5d49'])
                d.polygon([(left, 64), (left+8, 64+side*width), (tip, y),
                           (left+width*2, 64+side*2)], col)
                d.line((left+7, 64+side*3, tip, y), '#3d8761', 2)
                if row == 3 and rng.random() < .25:
                    d.line((left+20, 64+side*8, tip, y), '#86b594', 2)
        data = np.array(img, dtype=float)
        data[:, :, :3] *= (.42+.21*row)*np.linspace(.68, 1.17, w)[None, :, None]
        atlas.paste(Image.fromarray(data.astype('uint8')), (0, (3-row)*h))
    save('spruce', atlas)


def enamel():
    # Each row wraps one globe. The top of a ball has V=0 in the runtime mesh.
    w, h = 512, 256
    atlas = Image.new('RGB', (w, 6*h))
    x, y = grid(w, h)
    for row, colour in enumerate(('#ba0b29', '#ffc154', '#ffe4bc', '#07546a', '#8e1032', '#80c6ce')):
        img = Image.new('RGB', (w, h), colour)
        d = ImageDraw.Draw(img)
        ink = '#9f1234' if row == 2 else '#73211b' if row == 1 else GOLD
        for k in range(8):
            cx = 32 + 64*k
            for sign in (-1, 1):
                y0 = 128+sign*76
                d.line((cx-32, y0, cx+32, y0), ink, 3)
                lozenge(d, cx, y0, 6, 13, LIGHT)
                lozenge(d, cx+16, y0, 2, 5, LIGHT)
        if row in (0, 3):
            for k in range(4):
                a = 64+128*k
                d.line([(a-64, 128), (a, 71), (a+64, 128), (a, 185), (a-64, 128)], GOLD, 4)
                star(d, a, 128, 38, LIGHT, GOLD, 1.15)
                lozenge(d, a-64, 128, 9, 14, LIGHT)
        elif row == 1:
            for k in range(-10, 13):
                d.line([(int(k*64+sin(j*pi/h)*69), j) for j in range(h)], SHADE, 15)
                d.line([(int(k*64+sin(j*pi/h)*69), j) for j in range(h)], LIGHT, 8)
        elif row == 2:
            for k in range(4):
                cx = 64+128*k
                for i in range(6):
                    a = i*tau/6+pi/2
                    def point(r, t=0):
                        return cx+r*cos(a)-t*sin(a), 128+r*sin(a)+t*cos(a)
                    d.line([point(0), point(49)], ink, 6)
                    d.line([point(35, -14), point(23), point(35, 14)], ink, 5)
                lozenge(d, cx-64, 128, 10, 16, ink)
        elif row == 4:
            for k in range(8):
                cx = 32+64*k
                d.line([(cx-32, 89), (cx, 119), (cx+32, 89)], LIGHT, 4)
                d.line([(cx-32, 167), (cx, 137), (cx+32, 167)], GOLD, 4)
                lozenge(d, cx-32, 128, 12, 17, GOLD)
                lozenge(d, cx-32, 128, 5, 11, LIGHT)
        else:
            for k in range(7):
                d.line((k*w/7, 0, k*w/7, h), '#e0fbff', 11)
                lozenge(d, (k+.5)*w/7, 152, 24, 52, '#d4eff7')
                lozenge(d, (k+.5)*w/7, 152, 10, 35, LIGHT)
        # Rolled edges and thin vertical glints in the coloured glass.
        data = np.asarray(img)*(.62+.33*np.sin(y*pi)+.10*np.cos(10*tau*x))[:, :, None]
        glints = np.exp(-((np.sin(4*pi*(x-.067))/.15)**2+((y-.68)/.14)**2))
        data += glints[:, :, None]*np.array([105, 94, 85])
        atlas.paste(Image.fromarray(np.clip(data, 0, 255).astype('uint8')), (0, (5-row)*h))
    save('enamel', atlas)


def ribbon():
    w, h = 128, 512
    img = Image.new('RGB', (w, h), '#b10c29')
    d = ImageDraw.Draw(img)
    for i in range(4):
        a = i*128
        lozenge(d, 64, a+64, 44, 64, '#7b0b29')
        lozenge(d, 64, a+64, 41, 60, '#b7182c')
        if i & 1:
            star(d, 64, a+64, 33, LIGHT, GOLD, 1.28)
        else:
            lozenge(d, 64, a+64, 16, 26, GOLD)
            lozenge(d, 64, a+64, 8, 18, '#92152a')
        lozenge(d, 64, a, 4, 8, LIGHT)
    for dx, thickness, col in [(5, 11, GOLD), (5, 3, LIGHT), (16, 3, LIGHT)]:
        for a in (dx, w-1-dx):
            d.line((a, 0, a, h), col, thickness)
    x, y = grid(w, h)
    silk = .91+.11*np.sin(x*2*tau)+.12*np.sin(y*tau)+.05*np.cos(y*135*tau)
    save('ribbon', Image.fromarray(np.clip(np.asarray(img)*silk[:, :, None], 0, 255).astype('uint8')))


def paper():
    for key, base, trim, dark, light in [('cranberry', '#a3172f', '#cb2c37', GOLD, LIGHT),
                                          ('cream', '#f9dcac', '#e7b670', '#952439', '#b83740')]:
        img = Image.new('RGB', (384, 384), base)
        d = ImageDraw.Draw(img)
        for i in range(-1, 6):
            for j in range(-1, 6):
                a, b = 96*i, 96*j
                d.line([(a-48, b), (a, b-48), (a+48, b), (a, b+48), (a-48, b)], trim, 3)
                if (i+j) % 2:
                    star(d, a, b, 27, light, dark)
                else:
                    lozenge(d, a, b, 9, 16, dark)
                    lozenge(d, a, b, 5, 10, base)
                lozenge(d, a+48, b, 5, 5, light)
        save(key, img)


if __name__ == '__main__':
    spruce()
    enamel()
    ribbon()
    paper()
