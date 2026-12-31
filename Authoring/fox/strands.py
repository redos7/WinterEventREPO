"""The hairs of the coat, seen from above: r how much of a hair is there, g how tall it is (tufts and single hairs), b its shade."""
from pathlib import Path
import numpy as np
from PIL import Image
N, HAIRS = 512, 80
rng = np.random.default_rng(12); jit = rng.random((HAIRS, HAIRS, 2)); tall = rng.random((HAIRS, HAIRS)); shade = rng.random((HAIRS, HAIRS))
def soft(k, seed):
    g = np.random.default_rng(seed).random((k, k)); x = np.arange(HAIRS) / HAIRS * k; i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f); a = g[np.ix_(i, i)]; b = g[np.ix_(i, (i + 1) % k)]; c = g[np.ix_((i + 1) % k, i)]; d = g[np.ix_((i + 1) % k, (i + 1) % k)]
    return (a * (1 - f) + b * f) * (1 - f)[:, None] + (c * (1 - f) + d * f) * f[:, None]
tuft = .6 * soft(18, 1) + .4 * soft(41, 2); tuft = (tuft - tuft.min()) / np.ptp(tuft); tall = np.clip(.52 * tall + .60 * tuft - .05, 0, 1); shade = np.clip(.62 * shade + .38 * soft(26, 3), 0, 1)
y, x = np.mgrid[0:N, 0:N] / N * HAIRS; best = np.full((N, N), 9.); G = np.zeros((N, N)); B = np.zeros((N, N)); ci, cj = y.astype(int), x.astype(int)
for a in (-1, 0, 1):
    for b in (-1, 0, 1):
        i, j = (ci + a) % HAIRS, (cj + b) % HAIRS; d = np.hypot(y - (ci + a + .5 + .8 * (jit[i, j, 0] - .5)), x - (cj + b + .5 + .8 * (jit[i, j, 1] - .5))); k = d < best; best = np.where(k, d, best); G = np.where(k, tall[i, j], G); B = np.where(k, shade[i, j], B)
R = np.clip(1 - best / .74, 0, 1); out = Path(__file__).resolve().parents[2] / 'Mod/Fox/strands.png'; out.parent.mkdir(exist_ok=True); Image.fromarray((np.stack([R, G, B], -1) * 255 + .5).astype(np.uint8)).save(out, optimize=True); print(out, out.stat().st_size)
