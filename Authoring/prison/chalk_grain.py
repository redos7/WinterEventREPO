"""The grain of a chalk stroke: python3.13 Authoring/prison/chalk_grain.py Mod/Prison/ChalkGrain.png   (Blender's Python: NumPy)
128 x 128, white, the alpha is how much chalk lies there. It tiles both ways: u runs along the stroke (1 tile = 5 cm of line), v across it (0..1 = the whole
width of the line, both edges fade into crumbs). Mean alpha about .75 in the middle, so that a line laid over itself gets fuller, as chalk does."""
import struct, sys, zlib
import numpy as np
N = 128; q = np.random.default_rng(31); f = np.fft.fftfreq(N, 1 / N); FX, FY = np.meshgrid(f, f); FR = np.hypot(FX * .55, FY)                 # a little longer along the stroke
def noise(lo, hi, slope): a = np.where((FR >= lo) & (FR <= hi), np.maximum(FR, 1) ** slope, 0) * np.exp(1j * q.uniform(0, 2 * np.pi, (N, N))); x = np.fft.ifft2(a).real; return x / x.std()
v = (np.arange(N) + .5) / N; edge = np.clip(np.minimum(v, 1 - v) / .20, 0, 1)[:, None]; edge = edge * edge * (3 - 2 * edge)
grain = .62 * noise(10, 60, -.35) + .48 * noise(3, 14, -.8); a = np.clip(.5 + (grain + 1.05 - 2.4 * (1 - edge)) * .62, 0, 1); a = a * (.80 + .20 * np.clip(noise(2, 6, -.5) * .5 + .5, 0, 1)); px = np.dstack([np.full((N, N, 3), 255, np.uint8), np.round(a * 255).astype(np.uint8)])
raw = b''.join(b'\0' + r.tobytes() for r in px); chunk = lambda k, b: struct.pack('>I', len(b)) + k + b + struct.pack('>I', zlib.crc32(k + b))
open(sys.argv[1], 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', N, N, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
print('middle', a[N // 3:-N // 3].mean().round(2), 'edge rows', a[0].mean().round(2), a[-1].mean().round(2), 'seam along', np.abs(a[:, 0] - a[:, -1]).mean().round(3), 'usual step', np.abs(np.diff(a, axis=1)).mean().round(3))
