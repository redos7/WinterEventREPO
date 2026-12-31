"""The sounds of the great tree: python3 Authoring/GreatTree/sounds.py [NAME...]   (NumPy, SciPy)
All synthesised here with the tools of the stall's show pieces (Authoring/StallShow/sounds.py); no recording is used but where named.
The count, the finale and the small show are in finale_sounds.py."""
import importlib.util, sys, wave, zlib
from pathlib import Path
import numpy as np
spec = importlib.util.spec_from_file_location("show_sounds", Path(__file__).resolve().parents[1] / "StallShow/sounds.py"); s = importlib.util.module_from_spec(spec); spec.loader.exec_module(s)
R, T, put, fade, band, low, high, ting, smooth = s.R, s.T, s.put, s.fade, s.band, s.low, s.high, s.ting, s.smooth
MADE = {}
def sound(name, peak): return lambda f: MADE.__setitem__(name, (f, peak)) or f
NOTE = lambda n: 174.614 * 2 ** (n / 12)                                     # n half tones over F3
BELL = ((.5, .35, 2.6), (1, 1, 1.9), (1.19, .32, 1.1), (1.5, .22, .9), (2, .55, .8), (2.74, .28, .45), (3.76, .16, .25), (5.4, .08, .12))
def air(q, sec, lo, hi): return band(q.standard_normal(int(sec * R)), lo, hi)
def pad(f, sec, rise, fall):
    t = T(sec); e = np.clip(t / rise, 0, 1) ** 1.5 * np.clip((sec - t) / fall, 0, 1) ** 1.2; return e * sum(g * np.sin(2 * np.pi * f * k * t * (1 + d) + p) for k, g, d, p in ((1, 1, 0, 0), (1, .8, .0023, 1), (2, .34, -.0016, 2), (3, .13, .0011, .4), (4, .05, 0, 1.3)))

@sound("tree_tenth", .46)
def tenth(q):
    x = np.zeros(int(2.6 * R))
    for k, n in enumerate((24, 28, 31, 36)): put(x, ting(NOTE(n), 1.9), .11 * k, .5 - .05 * k)
    return fade(x, .002, .8)

@sound("tree_basket", .30)
def basket(q):
    x = np.zeros(int(.55 * R)); put(x, fade(s.snaps(q, .42, 90, 1400, 5200, .003), .01, .15), 0, .5)
    for k in range(4): put(x, ting(2100 + 400 * q.random(), .3), .07 + .06 * k, .16)
    return fade(x, .004, .16)

if __name__ == "__main__":
    out = Path(__file__).resolve().parents[2] / "Audio"
    for name in sys.argv[1:] or MADE:
        f, peak = MADE[name]; x = f(np.random.default_rng(zlib.crc32(name.encode()))); x = np.atleast_2d(np.asarray(x)); n = int(x.shape[1] * s.OUT / R); x = np.stack([np.interp(np.linspace(0, x.shape[1] - 1, n), np.arange(x.shape[1]), low(c, 14500)) for c in x], 1); x = x / np.abs(x).max() * peak if peak else x        # (0: as loud as it was made)
        with wave.open(str(out / (name + ".wav")), "wb") as w: w.setnchannels(x.shape[1]); w.setsampwidth(2); w.setframerate(s.OUT); w.writeframes((x * 32767).astype("<i2").tobytes())
        print(f"{name:12} {len(x) / s.OUT:5.2f} s  peak {20 * np.log10(np.abs(x).max()):6.1f} dB  rms {20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9):6.1f} dB")
