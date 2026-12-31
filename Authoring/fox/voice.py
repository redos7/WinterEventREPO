"""The voice of the fox, made and not recorded: a rough little glottis through a narrow throat, and breath.
    python voice.py        writes Audio/fox-*.wav (mono, 16 bit, 32 kHz)"""
from pathlib import Path
import wave
import numpy as np
from scipy.signal import butter, sosfilt, lfilter

R = 32000; OUT = Path(__file__).resolve().parents[2] / 'Audio'; rng = np.random.default_rng(41)
def band(x, a, b, n=2): return sosfilt(butter(n, [a / (R / 2), min(.98, b / (R / 2))], 'band', output='sos'), x)
def low(x, b, n=2): return sosfilt(butter(n, b / (R / 2), output='sos'), x)
def curve(points, n): t, v = zip(*points); return np.interp(np.linspace(0, 1, n), t, v)
def tract(x, formants):
    out = np.zeros_like(x)
    for f, width, gain in formants: r = np.exp(-np.pi * width / R); a = [1, -2 * r * np.cos(2 * np.pi * f / R), r * r]; out += gain * lfilter([1 - r], a, x)
    return out
def call(seconds, pitch, loud, rough=.2, breath=.12, formants=((900, 160, 1), (2300, 260, .7), (3900, 420, .35)), shake=0., growl=0.):
    n = int(seconds * R); f = curve(pitch, n); slow = low(rng.normal(size=n), 28); f = f * (1 + .018 * slow / (np.abs(slow).max() + 1e-9) + shake * np.sin(2 * np.pi * 27 * np.arange(n) / R))
    ph = np.cumsum(f) / R; puls = np.where(ph % 1 < .42, np.sin(np.pi * (ph % 1) / .42) ** 2, 0) - .2; puls = np.diff(puls, prepend=0) * 6
    # Every second pulse is weaker, and noise rides on the open glottis: that is what makes it hoarse.
    puls *= 1 - rough * (np.floor(ph) % 2) * (.6 + .4 * np.sin(2 * np.pi * 3 * np.arange(n) / n)); gn = 1 + growl * np.sin(2 * np.pi * 68 * np.arange(n) / R); src = puls * gn + breath * rng.normal(size=n) * (.35 + .65 * (ph % 1 < .5))
    x = tract(src, formants); return x * curve(loud, n)
def quiet(seconds): return np.zeros(int(seconds * R))
def puff(seconds, a, b, loud): n = int(seconds * R); return band(rng.normal(size=n), a, b) * curve(loud, n)
def save(name, x, peak=.62):
    x = x - low(x, 60, 1); k = int(.004 * R); x[:k] *= np.linspace(0, 1, k); x[-k:] *= np.linspace(1, 0, k); x = np.tanh(1.3 * x / np.abs(x).max()) / np.tanh(1.3) * peak
    with wave.open(str(OUT / f'fox-{name}.wav'), 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype('<i2').tobytes())
    spec = np.abs(np.fft.rfft(x * np.hanning(len(x)))) ** 2; hz = np.fft.rfftfreq(len(x), 1 / R); print(f'fox-{name}: {len(x) / R:.2f} s, middle of the spectrum {hz[np.searchsorted(np.cumsum(spec), spec.sum() / 2)]:.0f} Hz, rms {20 * np.log10(np.sqrt(np.mean(x * x))):.1f} dB')

save('yip', np.r_[call(.15, [(0, 560), (.35, 1010), (1, 520)], [(0, 0), (.12, 1), (.6, .8), (1, 0)], .18, .10, ((1200, 200, 1), (2700, 300, .8), (4600, 500, .4))), quiet(.03), .55 * call(.10, [(0, 640), (.4, 900), (1, 600)], [(0, 0), (.2, 1), (1, 0)], .2, .14, ((1200, 200, 1), (2700, 300, .8))), quiet(.02)])
# The stuttering quarrel of foxes at play.
chat = [np.r_[call(.046 + .012 * rng.random(), [(0, 420 + 150 * rng.random()), (1, 330 + 90 * rng.random())], [(0, 0), (.2, .7 + .3 * rng.random()), (1, 0)], .75, .45, ((760, 200, 1), (1800, 300, .8), (3300, 500, .5)), growl=.5), quiet(.022 + .016 * rng.random())] for _ in range(10)]
save('chatter', np.concatenate(chat) * curve([(0, .5), (.3, 1), (.7, .9), (1, .35)], sum(map(len, chat))), .5)
save('sneeze', np.r_[.12 * puff(.20, 1500, 5200, [(0, 0), (.8, 1), (1, .2)]), quiet(.10), puff(.13, 1100, 9500, [(0, 0), (.05, 1), (.3, .6), (1, 0)]) + .5 * call(.13, [(0, 900), (1, 380)], [(0, 0), (.08, 1), (.4, .2), (1, 0)], .5, .5), quiet(.04)])
save('sniff', np.concatenate([np.r_[puff(.075 + .02 * rng.random(), 2100, 7200, [(0, 0), (.4, 1), (1, 0)]) * (.6 + .4 * rng.random()), quiet(.05 + .05 * rng.random())] for _ in range(6)]), .34)
save('yawn', call(.95, [(0, 430), (.3, 820), (.6, 700), (1, 300)], [(0, 0), (.25, .7), (.5, 1), (.8, .45), (1, 0)], .12, .45, ((800, 220, 1), (1900, 300, .7), (3300, 500, .4)), shake=.012), .42)
save('murmur', np.r_[call(.42, [(0, 330), (.5, 410), (1, 350)], [(0, 0), (.3, 1), (.7, .8), (1, 0)], .3, .25, ((520, 160, 1), (1500, 300, .3)), growl=.7), quiet(.16), .8 * call(.55, [(0, 360), (.4, 430), (1, 300)], [(0, 0), (.3, 1), (.7, .7), (1, 0)], .3, .25, ((520, 160, 1), (1500, 300, .3)), growl=.7)], .36)
save('chew', np.concatenate([np.r_[puff(.05, 500, 5200, [(0, 0), (.08, 1), (1, 0)]) + .4 * puff(.05, 2500, 9000, [(0, 1), (.2, .1), (.5, .6), (1, 0)]), quiet(.19 + .06 * rng.random())] * 1 for _ in range(7)]), .36)
save('shake', np.concatenate([np.r_[puff(.055, 180, 1700, [(0, 0), (.15, 1), (1, 0)]) + .22 * puff(.055, 2500, 7000, [(0, 0), (.2, 1), (1, 0)]), quiet(.044)] * 1 for _ in range(11)]) * curve([(0, .5), (.25, 1), (.75, .8), (1, .2)], 11 * (int(.055 * R) + int(.044 * R))), .42)
# Her song: hoarse, high, lonely; each call longer than the one before.
for k, long in enumerate((.55, .83, 1.11)):
    x = call(long, [(0, 520), (.16, 820 + 50 * k), (.55, 760 + 40 * k), (1, 430)], [(0, 0), (.10, 1), (.55, .85), (.85, .3), (1, 0)], .42, .34, ((980, 180, 1), (2100, 260, .85), (3700, 420, .5)), shake=.010, growl=.22 + .1 * k); save(f'song-{k + 1}', np.r_[x, quiet(.08)], .6)
