"""Frozen earth as a square picture that tiles both ways: python3.13 Authoring/prison/earth.py OUT.png [SIZE]   (Blender's Python: NumPy)
Everything is a height on a torus: grains, clods, pebbles, thin roots. Light from above left, dark in the hollows. One tile is about 1.1 m."""
import struct, sys, zlib
import numpy as np
N = int(sys.argv[2]) if len(sys.argv) > 2 else 1024; q = np.random.default_rng(24)
f = np.fft.fftfreq(N, 1 / N); FX, FY = np.meshgrid(f, f); FR = np.hypot(FX, FY)


def noise(lo, hi, slope=-1.3):
    a = np.where((FR >= lo) & (FR <= hi), np.maximum(FR, 1) ** slope, 0) * np.exp(1j * q.uniform(0, 2 * np.pi, (N, N))); x = np.fft.ifft2(a).real; return x / x.std()
def blur(x, r): return np.fft.ifft2(np.fft.fft2(x) * np.exp(-2 * (np.pi * FR * r / N) ** 2)).real
def cells(count):
    """Distance to the nearest and second nearest of scattered points, round the torus."""
    p = q.uniform(0, N, (count, 2)); y, x = np.mgrid[0:N, 0:N].astype(np.float32); one = np.full((N, N), 1e9, np.float32); two = one.copy(); who = np.zeros((N, N), int)
    for i, (a, b) in enumerate(p):
        dx = np.abs(x - a); dy = np.abs(y - b); dx = np.minimum(dx, N - dx); dy = np.minimum(dy, N - dy); r = np.hypot(dx, dy); near = r < one; two = np.where(near, one, np.minimum(two, r)); who = np.where(near, i, who); one = np.where(near, r, one)
    return one, two, who
s = N / 1024
one, two, who = cells(150); clod = np.clip((two - one) / (26 * s), 0, 1) ** .6; lift = q.uniform(.35, 1, 150)[who]
one2, two2, who2 = cells(900); small = np.clip((two2 - one2) / (9 * s), 0, 1) ** .6; lift2 = q.uniform(.3, 1, 900)[who2]
height = 5.5 * s * clod * lift + 2.4 * s * small * lift2 + 1.5 * s * noise(3, 40) + .55 * s * noise(40, 300, -.6)
tint = noise(2, 30); colour = np.stack([np.interp(tint, (-2, 0, 2), v) for v in ((.050, .092, .150), (.036, .063, .100), (.027, .043, .066))], -1)
colour *= (.80 + .40 * lift2 * small)[..., None] * (1 + .10 * noise(60, 400, -.3))[..., None]
y, x = np.mgrid[0:N, 0:N].astype(float)
def wrapped(d): return (d + N / 2) % N - N / 2
for _ in range(70):                                                                          # pebbles
    cx, cy = q.uniform(0, N, 2); r = s * min(34, 7 + q.pareto(2.2) * 9); a = q.uniform(0, np.pi); u, v = wrapped(x - cx), wrapped(y - cy); e = q.uniform(.6, .9); u, v = u * np.cos(a) + v * np.sin(a), (v * np.cos(a) - u * np.sin(a)) / e
    ang = np.arctan2(v, u); d = np.hypot(u, v) / (r * (1 + .10 * np.sin(3 * ang + cx) + .06 * np.sin(5 * ang + cy))); m = d < 1; bump = np.sqrt(np.clip(1 - d ** 2, 0, 1)) * r * .34
    height = np.where(m, np.maximum(height, height.mean() + bump), height); tone = q.uniform(.055, .125); grey = np.array((1.06, .97, .86)) * tone; colour = np.where(m[..., None], grey * (.85 + .15 * np.sin(u / r * 6 + cx))[..., None], colour); colour *= np.where((d >= 1) & (d < 1.22), .55, 1)[..., None]
for _ in range(13):                                                                          # roots
    px, py = q.uniform(0, N, 2); way = q.uniform(0, 2 * np.pi); w = q.uniform(1.8, 4.6) * s; n = int(q.uniform(70, 190)); tone = q.uniform(.8, 1.2)
    for i in range(n):
        way += q.normal(0, .11); px += np.cos(way) * 3.2 * s; py += np.sin(way) * 3.2 * s; r = w * (1 - .75 * i / n) + .5; k = int(r * 2 + 3); X, Y = np.meshgrid(np.arange(-k, k + 1), np.arange(-k, k + 1)); ix, iy = (int(px) + X) % N, (int(py) + Y) % N; d = np.hypot(X - px % 1, Y - py % 1) / r; m = d < 1
        height[iy[m], ix[m]] = np.maximum(height[iy[m], ix[m]], height.mean() + 3 * s + np.sqrt(1 - d[m] ** 2) * r * 1.3); colour[iy[m], ix[m]] = np.array((.120, .078, .044)) * tone * (.75 + .25 * np.sqrt(1 - d[m] ** 2))[:, None]
hx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2; hy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2
sun = np.clip((1 - .62 * hx - .78 * hy) / np.sqrt(1 + hx ** 2 + hy ** 2), .12, 1.9); hollow = np.clip(1 + (height - blur(height, 9 * s)) / (9 * s), .35, 1.35) * np.clip(1 + (height - blur(height, 34 * s)) / (26 * s), .55, 1.25)
frost = np.clip(noise(4, 60) * .5 - .55 + .5 * (height - blur(height, 20 * s)) / (6 * s), 0, 1)[..., None] ** 1.5 * .28               # rime on what stands out
c = colour * (sun * hollow)[..., None] * 1.25; c = c * (1 - frost) + np.array((.42, .50, .62)) * frost * (sun * hollow)[..., None]
c = np.clip(c, 0, 1); c = np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055); px = np.round(c * 255).astype(np.uint8)
raw = b''.join(b'\0' + row.tobytes() for row in px); chunk = lambda k, b: struct.pack('>I', len(b)) + k + b + struct.pack('>I', zlib.crc32(k + b))
open(sys.argv[1], 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', N, N, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')); print('mean', px.mean((0, 1)).round())
