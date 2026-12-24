"""art.png: small lights, 128 each, in one row: a flake, a soft spot, a grain. python3 art.py (Pillow, numpy)."""
from pathlib import Path
from math import sin, cos, tau
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
out = np.zeros((128, 384), np.uint8)
def put(i, a): out[:, i * 128:i * 128 + 128] = np.clip(a, 0, 255)
im = Image.new('L', (512, 512)); d = ImageDraw.Draw(im)
for i in range(6):
    a = tau * i / 6; p = lambda r, o=0: (256 + r * cos(a) - o * sin(a), 256 + r * sin(a) + o * cos(a))
    d.line([p(0), p(200)], fill=255, width=24)
    for s in (-1, 1): d.line([p(110), p(158, s * 52)], fill=255, width=20)
a = np.array(im.resize((128, 128), Image.LANCZOS)).astype(float); b = np.array(im.filter(ImageFilter.GaussianBlur(20)).resize((128, 128), Image.LANCZOS)).astype(float)
put(0, a * .85 + b * .7)
yy, xx = np.mgrid[0:128, 0:128]; x, y = (xx - 63.5) / 64, (yy - 63.5) / 64; r = np.hypot(x, y)
put(1, np.clip(1 - r, 0, 1) ** 2.2 * 255)
star = np.clip(1 - (np.sqrt(np.abs(x)) + np.sqrt(np.abs(y))), 0, 1); put(2, np.clip(star * 4, 0, 1) * 255 + np.clip(1 - r * 1.3, 0, 1) ** 3 * 150)
Image.fromarray(out).save(Path(__file__).resolve().parents[2] / 'Mod/Finery/art.png', optimize=True)
