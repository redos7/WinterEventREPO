"""The sounds of the stall's show pieces: python3 Authoring/StallShow/sounds.py [NAME...]   (NumPy, SciPy)
Synthesised here, some laid over older takes of the project (each is named where it is used). The same bytes at every run."""
import sys, wave, zlib
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt

ROOT = Path(__file__).resolve().parents[2]; R = 44100; OUT = 32000; MADE = {}
T = lambda s: np.arange(int(s * R)) / R
band = lambda x, lo, hi, order=2: sosfiltfilt(butter(order, [lo / (R / 2), min(hi / (R / 2), .98)], "band", output="sos"), x)
low = lambda x, f, order=2: sosfiltfilt(butter(order, f / (R / 2), "low", output="sos"), x)
high = lambda x, f, order=2: sosfiltfilt(butter(order, f / (R / 2), "high", output="sos"), x)
smooth = lambda q, n, f: low(q.standard_normal(n + 2000), f, 2)[1000:1000 + n]


def take(name, a=0., b=None, speed=1.):
    """A piece of an older recording of the project."""
    p = ROOT / "Audio" / (name + ".wav"); p = p if p.exists() else ROOT / "Authoring/Foley/Takes" / (name + ".wav"); w = wave.open(str(p)); r, c = w.getframerate(), w.getnchannels(); x = np.frombuffer(w.readframes(w.getnframes()), "<i2").astype(float) / 32768; x = x.reshape(-1, c).mean(1)
    x = x[int(a * r):int(b * r) if b else None]; n = int(len(x) * R / r / speed); return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x)
def put(x, y, at, g=1.): i = int(at * R); y = y[:max(0, len(x) - i)]; x[i:i + len(y)] += y * g; return x
def fade(x, a=.004, b=.05): n, m = max(1, int(a * R)), max(1, int(b * R)); x = x.copy(); x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m) ** 1.5; return x
def loop(x, over): n = int(over * R); y = x[:-n].copy(); k = np.linspace(0, np.pi / 2, n); y[:n] = x[:n] * np.sin(k) + x[-n:] * np.cos(k); return y
def swell(q, sec, f=3., depth=.5): m = smooth(q, int(sec * R), f); return 1 + depth * m / np.abs(m).max()
def sound(name, peak):
    def reg(f): MADE[name] = (f, peak); return f
    return reg
def snaps(q, sec, rate, lo, hi, long=.006, power=2.2):
    """Crackle: grains of a hard click and its ring, seldom loud."""
    x = np.zeros(int(sec * R)); at = 0.
    while True:
        at += q.exponential(1 / rate)
        if at >= sec - .03: return x
        n = int(q.uniform(.35, 2.2) * long * R) + 40; t = np.arange(n) / R; f = q.uniform(lo, hi); put(x, (np.sin(2 * np.pi * f * t + q.uniform(0, 6)) + .7 * q.standard_normal(n)) * np.exp(-t / (n / R / 5)), at, q.random() ** power)
def ting(f, sec, parts=((1, 1, .30), (2.76, .42, .13), (5.40, .18, .06), (8.9, .07, .03))): t = T(sec); return sum(g * np.sin(2 * np.pi * f * k * t) * np.exp(-t / d) for k, g, d in parts) * np.clip(t / .0012, 0, 1)


@sound("show_open", .55)
def open_(q):
    """A paper lantern shaken open: four soft folds giving way, air caught in it."""
    x = np.zeros(int(1.25 * R))
    for at, a, g, s in ((0., .12, .8, .86), (.17, .31, .9, .80), (.36, .05, 1., .74), (.56, .44, .7, .82)): put(x, fade(take("stall-paper-rustle", a, a + .42, s), .006, .12), at, g)
    air = band(q.standard_normal(len(x)), 140, 900) * np.exp(-((T(1.25) - .52) / .22) ** 2); return fade(x + .30 * air / np.abs(air).max(), .003, .22)
@sound("show_warm", .30)
def warm(q):
    """Loop, 5 s: a small flame breathing in paper."""
    n = 5.6; x = low(q.standard_normal(int(n * R)), 170) * swell(q, n, 7, .9) * 5 + band(q.standard_normal(int(n * R)), 260, 760) * swell(q, n, 11, .9) * .5
    return loop(x / np.abs(x).max() + .22 * snaps(q, n, 5, 1500, 4200, .004), .6)
@sound("show_go", .50)
def go(q):
    """It leaves the hands: a breath of air under paper, and a wish: four glassy notes going up after it."""
    sec = 3.6; t = T(sec); air = band(q.standard_normal(len(t)), 180, 1500) * np.exp(-((t - .30) / .24) ** 2); x = .55 * air / np.abs(air).max()
    for k in range(7): put(x, fade(take("stall-paper-rustle", .1 + .09 * k, .22 + .09 * k, .9), .004, .05), .12 + .085 * k + .01 * q.random(), .55 * (1 - k * .11))
    for at, step, g in ((.42, 0, .30), (.66, 4, .30), (.93, 7, .30), (1.26, 12, .34), (1.30, 16, .13)): put(x, ting(659.26 * 2 ** (step / 12), 2.2, ((1, 1, .85), (2, .30, .45), (3.01, .12, .24), (5.4, .05, .06))), at, g)
    return fade(x, .004, .7)
@sound("show_rain", .80)
def rain(q):
    """Loop, 4 s: the golden jet: a rushing hiss with a body, full of fine crackle."""
    n = 4.6; m = int(n * R); x = band(q.standard_normal(m), 2300, 9500) * swell(q, n, 24, .55) * .9 + band(q.standard_normal(m), 380, 1300) * swell(q, n, 13, .8) * 1.05 + low(q.standard_normal(m), 190) * swell(q, n, 9, .9) * 1.4
    x = x / np.abs(x).max() * .62 + .50 * snaps(q, n, 95, 2400, 8200, .0035, 3.2) + .55 * snaps(q, n, 9, 1500, 4600, .010, 2.0); return loop(np.tanh(x * 2.6), .6)  # pressed together: a roar, not single peaks
@sound("show_burst", .80)
def burst(q):
    """The fuse has reached the powder."""
    sec = 1.5; t = T(sec); x = band(q.standard_normal(len(t)), 500, 7500) * np.clip(t / .035, 0, 1) * np.exp(-t / .38); x = x / np.abs(x).max() + .75 * np.sin(2 * np.pi * (62 * t + 60 * (1 - np.exp(-t * 16)) / 16)) * np.exp(-t / .16)
    return fade(x + .55 * snaps(q, sec, 70, 2000, 8000, .004) * np.exp(-t / .8), .002, .5)
@sound("show_dies", .55)
def dies(q):
    """The last powder: three coughs, a hiss that thins, a tick of cooling clay."""
    sec = 3.4; t = T(sec); x = np.zeros(len(t))
    for at, g, d in ((0., 1., .30), (.52, .62, .20), (.95, .40, .15), (1.42, .22, .12)): y = band(q.standard_normal(int(.9 * R)), 700, 7000) * np.exp(-T(.9) / d) * np.clip(T(.9) / .02, 0, 1); put(x, y / np.abs(y).max(), at, g * .8)
    thin = band(q.standard_normal(len(t)), 4200, 9000) * np.exp(-t / 1.1); x += .22 * thin / np.abs(thin).max() + .5 * snaps(q, sec, 14, 1800, 6000, .005) * np.exp(-t / 1.0)
    for at in (2.1, 2.46, 2.95): put(x, ting(3100 * (1 + .1 * q.random()), .1, ((1, 1, .012), (2.3, .5, .006))), at, .10)
    return fade(x, .003, .6)
@sound("show_on", .45)
def on(q):
    """Glasses onto a tin nose: a plastic tap, the temples' two little clicks."""
    x = np.zeros(int(.55 * R))
    for at, f, g in ((.0, 950, 1.), (.085, 1500, .5), (.118, 1720, .42)): put(x, ting(f, .12, ((1, 1, .014), (2.4, .6, .008), (4.3, .3, .004))) + .5 * band(q.standard_normal(int(.12 * R)), 900, 6000) * np.exp(-T(.12) / .006), at, g)
    return fade(x, .001, .1)
@sound("show_neon", .42)
def neon(q):
    """The tubes strike one after another, as GlassesLook has them: tick, tick, and the hum stands; the two rims last."""
    sec = 2.4; t = T(sec); x = np.zeros(len(t)); hum = np.zeros(len(t)); saw = sum(np.sin(2 * np.pi * 100 * k * t + k) / k ** .8 for k in range(1, 26)); saw = band(saw, 180, 3600); saw /= np.abs(saw).max()
    for k, at in enumerate((.10, .32, .54, .76, 1.05, 1.05)):
        for j in range(5):
            a = at + .06 * j + .03 * q.random(); g = np.where((t > a) & (t < a + .018 + .03 * q.random()), 1., 0.); hum += low(g, 400, 1) * .30; put(x, band(q.standard_normal(int(.02 * R)), 2500, 9000) * np.exp(-T(.02) / .003), a, .22)
        put(x, ting((1318.5, 1568, 1760, 2093, 1046.5, 1174.7)[k], .8, ((1, 1, .16), (2.76, .3, .05), (5.4, .1, .02))), at + .30, .20)
        hum += .085 * np.clip((t - at - .30) / .10, 0, 1)
    return fade(x + saw * hum * (1 - np.clip((t - 1.6) / .8, 0, 1) * .85), .002, .5)
@sound("show_digit", .30)
def digit(q): return fade(ting(1046.5, .7, ((1, 1, .20), (2.76, .34, .07), (5.4, .12, .03))) + .2 * put(np.zeros(int(.7 * R)), band(q.standard_normal(int(.01 * R)), 3000, 9000), 0), .001, .3)
@sound("show_leaf", .42)
def leaf(q):
    """Stiff card swung open: the fold gives, the leaf moves air, its edge comes to rest."""
    x = np.zeros(int(.72 * R)); put(x, fade(take("foley-page", 0, .38, .92), .003, .1), 0, 1.); air = band(q.standard_normal(len(x)), 300, 2400) * np.exp(-((T(.72) - .16) / .09) ** 2); x += .16 * air / np.abs(air).max() * np.abs(x).max(); put(x, fade(take("winter-room-paper", 1.1, 1.32, .95), .003, .1), .33, .6); return fade(x, .002, .15)
@sound("show_shut", .42)
def shut(q): x = np.zeros(int(.46 * R)); put(x, fade(take("foley-page", .06, .36, 1.12), .003, .1), 0, .8); put(x, band(q.standard_normal(int(.06 * R)), 200, 1600) * np.exp(-T(.06) / .012), .20, .16); return fade(x, .002, .12)
@sound("show_pen", .30)
def pen(q):
    """A few words with a steel nib: strokes of uneven length, a full stop."""
    sec = 1.7; x = np.zeros(int(sec * R)); at = .02
    while at < 1.42: d = q.uniform(.05, .15); n = int(d * R); s = band(q.standard_normal(n + 400), 2200, 7800)[200:200 + n] * np.sin(np.pi * np.linspace(0, 1, n)) ** .7 * (.6 + .4 * np.sin(np.linspace(0, q.uniform(9, 30), n))); put(x, s, at, q.uniform(.5, 1)); at += d + q.uniform(.012, .06) + (.10 if q.random() < .22 else 0)
    return fade(put(x, band(q.standard_normal(int(.03 * R)), 900, 5000) * np.exp(-T(.03) / .005), 1.52, 1.2), .002, .08)


# ---- bubbles and glass
@sound("show_dip", .32)
def dip(q):
    """The ring into the flask and out: a small wet tap, two drops."""
    x = np.zeros(int(.5 * R))
    for at, f0, g in ((.0, 620, 1.), (.17, 980, .5), (.29, 1240, .35)): t = T(.09); put(x, np.sin(2 * np.pi * np.cumsum(f0 * (1 + 1.1 * t / .09)) / R) * np.exp(-t / .016) * np.clip(t / .001, 0, 1), at, g)
    return fade(x + .12 * band(q.standard_normal(len(x)), 1200, 6000) * np.exp(-T(.5) / .03), .001, .08)
@sound("show_puff", .30)
def puff(q): t = T(1.5); return fade(band(q.standard_normal(len(t)), 350, 2600) * np.clip((t - .30) / .08, 0, 1) * np.exp(-np.clip(t - .55, 0, 9) / .30) * swell(q, 1.5, 16, .45), .01, .3)
@sound("show_breath", .30)
def breath(q): return loop(band(q.standard_normal(int(2.6 * R)), 300, 2200) * swell(q, 2.6, 11, .5), .6)
@sound("show_plop", .42)
def plop(q):
    """A wet one bursts: a tick, and a very short hollow note going up."""
    t = T(.13); return fade(np.sin(2 * np.pi * np.cumsum(780 * (1 + 1.5 * np.clip(t / .035, 0, 1))) / R) * np.exp(-t / .012) + .5 * band(q.standard_normal(len(t)), 2500, 11000) * np.exp(-t / .004), .0006, .03)
@sound("show_stand", .20)
def stand(q): return fade(ting(2637, .6, ((1, 1, .09), (2.32, .5, .05), (4.25, .25, .02))) + .15 * band(q.standard_normal(int(.6 * R)), 3000, 9000) * np.exp(-T(.6) / .01), .0008, .2)
@sound("show_tinkle", .55)
def tinkle(q):
    """Ice as thin as breath breaks: a bright scatter of small plates, each its own note, the last ones on the snow."""
    x = np.zeros(int(1.3 * R)); at = 0.
    for k in range(34): put(x, ting(q.uniform(2600, 8200), .35, ((1, 1, q.uniform(.012, .07)), (2.41, .5, .02), (4.6, .22, .008))), at, q.uniform(.25, 1) * np.exp(-at / .30)); at += q.exponential(.018 + .05 * at)
    return fade(x + .35 * band(q.standard_normal(len(x)), 3500, 12000) * np.exp(-T(1.3) / .014), .0006, .25)
@sound("show_ting", .42)
def ting_(q):
    """A finger to a hanging glass ball: thin, a little veiled by the silver in it."""
    f = 1480.; return fade(ting(f, 1.5, ((1, 1, .34), (1.0045, .7, .30), (2.63, .55, .13), (4.9, .28, .05), (7.7, .10, .02))) + .10 * band(q.standard_normal(int(1.5 * R)), 2500, 8000) * np.exp(-T(1.5) / .004), .0008, .5)
@sound("show_hang", .45)
def hang(q):
    """It takes hold of the twig: needles brushed, the ribbon's loop, the glass against its neighbour."""
    x = np.zeros(int(2.1 * R)); put(x, band(q.standard_normal(int(.5 * R)), 1800, 7500) * np.sin(np.pi * np.linspace(0, 1, int(.5 * R))) ** 2 * swell(q, .5, 40, .8), .55, .16)
    for at, f, g in ((.98, 1480, 1.), (1.11, 1864, .55), (1.31, 1568, .34)): put(x, ting(f, 1.1, ((1, 1, .26), (2.63, .5, .10), (4.9, .22, .04))), at, g)
    return fade(x, .004, .5)
@sound("show_crash", .85)
def crash(q):
    """A blown ball on boards: the hard crack, a spray of glass, pieces that slide and ring out."""
    x = np.zeros(int(1.9 * R)); t = T(1.9); x += band(q.standard_normal(len(t)), 1200, 13000) * np.exp(-t / .028) * 1.4 + .5 * band(q.standard_normal(len(t)), 300, 1600) * np.exp(-t / .018); at = .004
    for k in range(60): put(x, ting(q.uniform(1700, 7600), .4, ((1, 1, q.uniform(.02, .10)), (2.37, .55, .03), (3.9, .3, .012))), at, q.uniform(.12, .75) * np.exp(-at / .38)); at += q.exponential(.010 + .055 * at)
    return fade(x, .0004, .4)


if __name__ == "__main__":
    asked = sys.argv[1:]
    for name, (make, peak) in MADE.items():
        if asked and name not in asked: continue
        x = make(np.random.default_rng(zlib.crc32(name.encode()))); x = high(x, 45) if len(x) > 4000 else x; x = x / np.abs(x).max() * peak
        x = np.interp(np.arange(int(len(x) * OUT / R)) * R / OUT, np.arange(len(x)), low(x, OUT * .46, 6))  # written at 32 kHz: nothing here lives above 15
        with wave.open(str(ROOT / "Audio" / (name + ".wav")), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(OUT); w.writeframes((x * 32767).round().astype("<i2").tobytes())
        print("%-12s %.2f s  peak %.2f  rms %.3f" % (name, len(x) / OUT, np.abs(x).max(), np.sqrt((x * x).mean())))
