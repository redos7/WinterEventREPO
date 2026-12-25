"""The party popper's own two sounds and a swallow, made here from noise and sines (no recording, nobody else's rights):
party_string: the string wound, a dozen dry ticks that hurry; party_crack: the crack, a round cardboard pop under it, then paper;
drink_swallow: one mouthful going down."""
import numpy as np, wave
from pathlib import Path
SR = 44100; g = np.random.default_rng(24)
out = Path(__file__).resolve().parents[2] / 'Audio'
def band(x, lo, hi):
    f = np.fft.rfft(x); q = np.fft.rfftfreq(len(x), 1 / SR); f *= 1 / (1 + (lo / np.maximum(q, 1)) ** 4) / (1 + (q / hi) ** 4); return np.fft.irfft(f, len(x))
def save(name, x, peak):
    x = x / np.abs(x).max() * peak; f = min(400, len(x) // 8); x[-f:] *= np.linspace(1, 0, f)
    with wave.open(str(out / name), 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
def t(s): return np.arange(int(SR * s)) / SR
n = int(SR * .30); x = np.zeros(n); u = 0
for k in range(13):
    at = int(SR * u); d = t(.022); tick = band(g.normal(size=len(d)), 1400, 6500) * np.exp(-d * 420) + .25 * np.sin(2 * np.pi * (900 + 70 * k) * d) * np.exp(-d * 300)
    e = min(n, at + len(d)); x[at:e] += tick[:e - at] * (.45 + .05 * k); u += .031 * .93 ** k
creak = np.sin(2 * np.pi * np.cumsum(260 + 420 * t(.30) / .3) / SR) * band(g.normal(size=n), 20, 90); x += creak / np.abs(creak).max() * .16 * np.linspace(.2, 1, n)
save('party_string.wav', x, .7)
d = t(1.55); m = len(d)
snap = band(g.normal(size=m), 1500, 14000) * np.exp(-d * 95); crackle = band(g.normal(size=m), 700, 5000) * np.exp(-d * 34) * .42
pop = np.sin(2 * np.pi * (78 * d + 95 / 38 * (1 - np.exp(-38 * d)))) * np.exp(-d * 21) * 1.25; card = np.sin(2 * np.pi * 410 * d + 2 * np.exp(-60 * d)) * np.exp(-d * 48) * .55
paper = np.zeros(m)
for k in range(150):
    at = int(SR * (.05 + 1.2 * g.beta(1.2, 2.6))); q = t(g.uniform(.004, .018)); e = min(m, at + len(q)); paper[at:e] += (band(g.normal(size=len(q)), 2200, 9500) * np.hanning(len(q)))[:e - at] * g.uniform(.02, .11) * np.exp(-at / SR * 1.4)
save('party_crack.wav', snap / np.abs(snap).max() * 1.1 + crackle / np.abs(crackle).max() * .4 + pop + card + paper / np.abs(paper).max() * .16, .93)
d = t(.30); f = 210 * np.exp(-((d - .07) / .05) ** 2) + 120 + 260 * np.exp(-((d - .17) / .035) ** 2)
x = np.sin(2 * np.pi * np.cumsum(f) / SR) * (np.exp(-((d - .07) / .028) ** 2) + .8 * np.exp(-((d - .17) / .03) ** 2)) + band(g.normal(size=len(d)), 250, 1500) * .5 * np.exp(-((d - .115) / .03) ** 2)
save('drink_swallow.wav', x, .6)
