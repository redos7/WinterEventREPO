"""The sounds of the guests' fireworks: python3 Authoring/GuestFireworks/sounds.py [NAME...]   (NumPy, SciPy)
All synthesised here from noise, tones and small resonances; no recording is in them. The same bytes at every run."""
import sys, wave, zlib
from pathlib import Path
import numpy as np
ROOT = Path(__file__).resolve().parents[2]; sys.path.insert(0, str(ROOT / "Authoring/StallShow"))
from sounds import R, OUT, T, band, low, high, smooth, put, fade, loop, swell, snaps, ting  # noqa: E402  (the kit of the stall's other show pieces)
MADE = {}; TAU = 2 * np.pi
def sound(name, peak):
    def reg(f): MADE[name] = (f, peak); return f
    return reg
one = lambda x: x / max(np.abs(x).max(), 1e-9)
def drop(sec, hi, lo, fall, decay): t = T(sec); f = lo + (hi - lo) * np.exp(-t / fall); return np.sin(TAU * np.cumsum(f) / R) * np.exp(-t / decay)
def air(q, sec, lo, hi, at, rise, die): t = T(sec); return one(band(q.standard_normal(len(t)), lo, hi)) * np.clip((t - at) / rise, 0, 1) * np.exp(-np.clip(t - at - rise, 0, None) / die)
def hall(x, q, sec=1.6, wet=.30, dull=2600, first=.045):
    """The yard answers: a few walls, then a haze."""
    n = int(sec * R); t = np.arange(n) / R; tail = low(q.standard_normal(n), dull) * np.exp(-t / (sec / 4.5)) * np.clip((t - first) / .02, 0, 1); tail /= np.sqrt((tail ** 2).sum()); y = np.fft.irfft(np.fft.rfft(x, len(x) + n) * np.fft.rfft(tail, len(x) + n))[:len(x)]
    for d, g in ((.071, .22), (.118, .17), (.193, .11)): i = int(d * R); y[i:] += low(x, 3400)[:-i] * g
    return x + y * wet


def report(q, sec, crack, body, low_f, rumble):
    """A shell bursting in the open: the snap of the air, the blow under it, and the hills handing it round."""
    t = T(sec); n = len(t); snap = q.standard_normal(n) * np.exp(-t / .007) + .5 * band(q.standard_normal(n), 900, 6500) * np.exp(-t / .045); x = crack * one(snap) + body * drop(sec, low_f * 2.6, low_f, .035, .20) + body * .7 * one(low(q.standard_normal(n), 210)) * np.exp(-t / .16)
    roll = one(low(q.standard_normal(n), 150)) * swell(q, sec, 7, .9)[:n] * (np.clip(t / .10, 0, 1) * np.exp(-t / (sec / 3.6))); far = one(band(q.standard_normal(n), 200, 900)) * swell(q, sec, 9, .9)[:n] * np.clip((t - .08) / .1, 0, 1) * np.exp(-t / (sec / 5)); return np.tanh((x + rumble * roll + rumble * .35 * far) * 1.5)


@sound("salute_lift", .72)
def lift(q):
    """The rocket leaves: a kick, a rush that climbs away and thins to a hiss."""
    sec = 2.5; t = T(sec); n = len(t); w = q.standard_normal(n); a = one(band(w, 1400, 9000)) * np.exp(-t / .9) + .9 * one(band(w, 420, 1800)) * np.exp(-t / .42) + .7 * one(low(w, 260)) * np.exp(-t / .22); a *= np.clip(t / .03, 0, 1) * swell(q, sec, 26, .55)[:n]
    return fade(np.tanh(a * 1.4) + .30 * snaps(q, sec, 60, 2400, 8200, .003, 3) * np.exp(-t / 1.1) + .5 * drop(sec, 140, 60, .06, .10), .002, .8)
@sound("salute_boom", .97)
def boom(q): return fade(hall(report(q, 3.6, .85, 1.25, 41, .75), q, 2.0, .35), .0005, 1.1)
@sound("salute_pop", .90)
def pop(q): return fade(hall(report(q, 1.9, .95, .85, 72, .40), q, 1.3, .32), .0005, .6)
@sound("salute_puff", .60)
def puff(q): x = report(q, 1.2, .45, .75, 105, .20); return fade(low(x, 3800) + .25 * snaps(q, 1.2, 30, 2200, 6000, .004) * np.exp(-T(1.2) / .3), .001, .5)
@sound("salute_thump", .95)
def thump(q):
    """Out of the box: a mortar's cough one feels in the stomach."""
    sec = 1.1; t = T(sec); x = 1.3 * drop(sec, 118, 46, .045, .17) + .5 * one(band(q.standard_normal(len(t)), 180, 1300)) * np.exp(-t / .035) + .25 * air(q, sec, 900, 5200, .01, .02, .12); return fade(hall(np.tanh(x * 1.6), q, .8, .2), .0008, .35)
@sound("salute_ball", .90)
def ball(q):
    """A ball leaves the candle: cork and tube, a warm thoomp, sparks after it."""
    sec = 1.0; t = T(sec); x = 1.1 * drop(sec, 205, 74, .03, .13) + .55 * np.sin(TAU * 262 * t) * np.exp(-t / .045) + .35 * one(band(q.standard_normal(len(t)), 500, 4200)) * np.exp(-t / .028) + .22 * air(q, sec, 1800, 8000, .015, .03, .22); return fade(np.tanh(x * 1.5), .0008, .3)
@sound("salute_sigh", .62)
def sigh(q):
    """The willow opens: no crack at all, a breath let out over the whole sky."""
    sec = 3.4; t = T(sec); x = .85 * drop(sec, 78, 38, .16, .42) * np.clip(t / .02, 0, 1) + .55 * air(q, sec, 260, 1700, 0, .12, .75) + .28 * air(q, sec, 2600, 9000, .10, .5, 1.1); return fade(hall(x, q, 2.0, .5, 1800), .012, 1.2)
@sound("salute_rustle", .34)
def rustle(q):
    """Loop, 6 s: ten thousand threads of gold going out one by one, far above."""
    n = 6.8; m = int(n * R); x = .55 * one(band(q.standard_normal(m), 3800, 11000)) * swell(q, n, 1.6, .5)[:m] + .9 * snaps(q, n, 110, 3000, 9500, .0028, 3.4) + .5 * snaps(q, n, 12, 2200, 6000, .006, 2.4); return loop(np.tanh(one(high(x, 900)) * 5), .8)
@sound("salute_glitter", .50)
def glitter(q):
    sec = 3.6; t = T(sec); shape = np.clip(t / .5, 0, 1) * np.exp(-np.clip(t - .9, 0, None) / .85); return fade(hall(np.tanh(3.5 * (snaps(q, sec, 170, 2200, 9000, .0035, 2.6) + .4 * snaps(q, sec, 26, 1500, 5000, .008, 2))) * shape + .12 * one(band(q.standard_normal(len(t)), 4000, 11000)) * shape, q, 1.2, .3), .01, .9)
@sound("salute_crackle", .88)
def crackle(q):
    """Dragon's eggs: dry snaps, dense at first, with their slaps off the walls."""
    sec = 1.9; t = T(sec); shape = np.clip(t / .05, 0, 1) * np.exp(-np.clip(t - .55, 0, None) / .22); x = snaps(q, sec, 105, 900, 6500, .0075, 1.3) * shape + .5 * snaps(q, sec, 38, 500, 2600, .013, 1.4) * shape; return fade(hall(np.tanh(x * 1.8), q, 1.1, .35), .001, .5)
@sound("salute_whistle", .55)
def whistle(q):
    """A dancer's whistle: up, a turn, and away."""
    sec = 2.1; t = T(sec); u = t / sec; f = 1550 + 1750 * np.sin(np.pi * np.clip(u * 1.25, 0, 1)) ** .8 + 95 * np.sin(TAU * 7.5 * t) * np.clip(u * 3, 0, 1); p = TAU * np.cumsum(f) / R; x = np.sin(p) + .30 * np.sin(2 * p) + .12 * np.sin(3 * p); breath = one(band(q.standard_normal(len(t)), 1500, 6500)); return fade((x * .8 + .22 * breath) * np.clip(t / .06, 0, 1) * (1 - np.clip((u - .72) / .28, 0, 1)) ** 1.4 * (1 + .25 * np.sin(TAU * 7.5 * t)), .003, .2)


GLASS = ((1, 1, .9), (2.32, .36, .42), (4.25, .18, .20), (6.63, .08, .10))
@sound("salute_ice_grow", .52)
def ice_grow(q):
    """It grows: six voices of glass, each branch a note, and the fine creak of ice."""
    sec = 5.0; x = np.zeros(int(sec * R)); steps = [0, 7, 12, 14, 19, 24, 26, 31]
    for k, s in enumerate(steps): put(x, ting(523.25 * 2 ** (s / 12) / 1, 3.0, GLASS), .05 + .30 * k + .02 * q.random(), .5 / (1 + .05 * k)); put(x, ting(523.25 * 2 ** ((s + 7) / 12), 1.6, GLASS), .20 + .30 * k + .03 * q.random(), .16)
    for k in range(46): put(x, ting(q.uniform(2600, 6400), .5, ((1, 1, .06), (2.7, .4, .03))), 2.6 * q.random() ** .8, .05 * q.random())
    return fade(hall(x + .30 * snaps(q, sec, 26, 1800, 7000, .003, 3) * np.exp(-T(sec) / 2), q, 2.2, .55, 5200), .003, 1.6)
@sound("salute_ice_break", .82)
def ice_break(q):
    sec = 3.6; t = T(sec); x = .8 * one(band(q.standard_normal(len(t)), 1500, 9500)) * np.exp(-t / .018) + .55 * drop(sec, 320, 120, .02, .05)
    for k in range(130): put(x, ting(q.uniform(1400, 7800), .7, ((1, 1, .13), (2.41, .5, .06), (4.7, .25, .03))), .02 + 1.5 * q.random() ** 2.4, .16 * q.random() ** 1.5)
    return fade(hall(x, q, 2.0, .45, 6000), .0006, 1.2)
@sound("salute_ice_fall", .30)
def ice_fall(q):
    """Glittering snow comes down: now here, now there a grain rings."""
    sec = 9.; x = np.zeros(int(sec * R)); scale = [0, 2, 7, 9, 12, 14, 19, 21, 24]
    for k in range(95): put(x, ting(1046.5 * 2 ** (scale[q.integers(9)] / 12) * (1 + .003 * q.standard_normal()), 1.0, ((1, 1, .22), (2.76, .35, .08), (5.4, .1, .03))), 8.2 * q.random(), .30 * q.random() ** 2)
    t = T(sec); return fade(hall(x, q, 1.8, .6, 6500) * np.clip(t / .6, 0, 1) * (1 - .7 * np.clip((t - 5) / 4, 0, 1)), .02, 1.6)
@sound("salute_bird_rise", .85)
def bird_rise(q):
    """Fire that takes wing: a blaze drawn upwards, embers, a shimmer of strings under it."""
    sec = 3.4; t = T(sec); n = len(t); w = q.standard_normal(n); x = one(band(w, 160, 900)) * np.clip(t / .22, 0, 1) * np.exp(-np.clip(t - .3, 0, None) / .7) + .5 * one(band(w, 900, 5200)) * np.clip(t / .4, 0, 1) * np.exp(-np.clip(t - .5, 0, None) / .6) + .7 * drop(sec, 95, 44, .1, .25)
    for f in (293.66, 440, 587.33, 880): x += .10 * np.sin(TAU * np.cumsum(f * (1 - .5 * np.exp(-t / .5)) * (1 + .004 * np.sin(TAU * 5.5 * t + f))) / R) * np.clip(t / .8, 0, 1) * np.exp(-np.clip(t - 1, 0, None) / .8)
    return fade(hall(x * swell(q, sec, 15, .5)[:n] + .4 * snaps(q, sec, 55, 1500, 7000, .005, 2.6) * np.exp(-t / 1.4), q, 1.6, .35), .004, 1)
@sound("salute_bird_cry", .74)
def bird_cry(q):
    """One cry: a crane's clear trumpet in a throat of fire, two notes, the second long; bells answer it."""
    sec = 4.2; x = np.zeros(int(sec * R))
    def call(at, long, f0, f1, f2, g):
        t = T(long); u = t / long; f = np.interp(u, [0, .10, .34, 1], [f0, f1, f1 * .98, f2]) * (1 + .011 * np.sin(TAU * 6.3 * t) * np.clip(u * 3 - .6, 0, 1)); p = TAU * np.cumsum(f) / R; y = np.zeros(len(t))
        for k in range(1, 12): form = np.exp(-((k * f - 1750) / 900) ** 2) + .55 * np.exp(-((k * f - 3300) / 1100) ** 2) + .10; y += form * np.sin(k * p + .4 * k) / k ** .35
        rasp = .22 * one(band(q.standard_normal(len(t)), 1200, 5200)) * (.5 + .5 * np.sin(p)); put(x, (one(y) + rasp) * np.clip(t / .025, 0, 1) * (1 - np.clip((u - .60) / .40, 0, 1)) ** 1.3, at, g)
    call(0, .34, 640, 985, 820, .75); call(.42, 1.35, 700, 1318.5, 880, 1.)
    for k, s in enumerate((12, 19, 24, 28)): put(x, ting(329.63 * 2 ** (s / 12), 2.4, ((1, 1, .7), (2, .3, .4), (3.01, .15, .2))), .75 + .13 * k, .10)
    return fade(hall(x, q, 2.4, .75, 4200), .003, 1.5)
@sound("salute_bird_wings", .50)
def bird_wings(q):
    """Loop, four beats of .95 a second (BirdLook): each down stroke draws the fire with it."""
    beat = 1 / .95; n = beat * 4; m = int((n + .5) * R); t = np.arange(m) / R; x = np.zeros(m); w = one(band(q.standard_normal(m), 110, 760)); s = one(band(q.standard_normal(m), 900, 4200)); ph = (t / beat) % 1; stroke = np.exp(-((ph - .32) / .13) ** 2) + .35 * np.exp(-((ph - .80) / .12) ** 2); x = w * (stroke * 1.1 + .10) + s * (stroke * .35 + .05) * swell(q, n + .5, 18, .6)[:m] + .30 * snaps(q, n + .5, 22, 1600, 6500, .004, 2.6)
    k = int(.5 * R); y = x[:-k].copy(); r = np.linspace(0, np.pi / 2, k); y[:k] = x[:k] * np.sin(r) + x[-k:] * np.cos(r); return y
@sound("salute_bird_gone", .58)
def bird_gone(q):
    """It dissolves: the blaze lets go, a handful of bells runs down after the embers."""
    sec = 4.4; t = T(sec); x = .7 * air(q, sec, 220, 1500, 0, .35, .8) + .35 * snaps(q, sec, 70, 1800, 7500, .004, 2.6) * np.exp(-t / 1.5)
    for k, s in enumerate((24, 19, 16, 12, 7, 4, 0)): put(x, ting(329.63 * 2 ** (s / 12), 2.0, ((1, 1, .6), (2, .3, .35), (3.01, .15, .2))), .30 + .24 * k + .02 * q.random(), .16)
    return fade(hall(x, q, 2.2, .55, 4500), .01, 1.5)
@sound("salute_comet", .60)
def comet(q):
    """The comet sings while it draws: a rush at first, then a glassy voice that climbs through an open chord."""
    sec = 9.5; t = T(sec); n = len(t); x = .9 * one(band(q.standard_normal(n), 700, 6000)) * np.exp(-t / .5) * np.clip(t / .03, 0, 1) + .10 * one(band(q.standard_normal(n), 3500, 10000)) * np.exp(-t / 5)
    key = np.array([0, 1.2, 2.6, 4.2, 6.0, 8.6]); note = 293.66 * 2 ** (np.array([0, 7, 14, 19, 26, 31]) / 12); f = np.exp(np.interp(t, key, np.log(note))); f = low(np.r_[np.full(4000, f[0]), f, np.full(4000, f[-1])], 3)[4000:4000 + n] * (1 + .004 * np.sin(TAU * 5.1 * t)); p = TAU * np.cumsum(f) / R; voice = np.sin(p) + .35 * np.sin(2.0 * p) + .16 * np.sin(3.01 * p) + .30 * np.sin(p * 1.4983)
    return fade(hall(x + .42 * voice * np.clip((t - .3) / 1.2, 0, 1) * (1 - np.clip((t - 6.6) / 2.6, 0, 1)), q, 2.6, .6, 5000), .004, 1.4)
@sound("salute_veil", .30)
def veil(q):
    """Loop, 16 s: the curtains breathe: open fifths that swell in turn, a far whisper, now and then a spark of static."""
    n = 18.; m = int(n * R); t = np.arange(m) / R; x = np.zeros(m)
    for f, w, a, d in ((146.83, 0, .9, .7), (220, 2, .9, .3), (293.66, 1, .7, 1.9), (329.63, 3, .5, .9), (440, 2, .45, 2.6), (659.26, 4, .22, 1.4), (880, 3, .12, .2)):
        env = (.5 + .5 * np.sin(TAU * t * (2 + w) / 16 + d * 3)) ** 1.6; round_ = np.round(f * 16) / 16; x += a * env * (np.sin(TAU * round_ * t + d) + .6 * np.sin(TAU * (round_ + .125) * t) + .25 * np.sin(TAU * 2 * round_ * t + 1))
    x = one(x) + .16 * one(band(q.standard_normal(m), 1800, 7000)) * swell(q, n, .5, .9)[:m] + .10 * snaps(q, n, 3, 2500, 7000, .003, 2); return loop(x, 2.)
@sound("salute_howl", .62)
def howl(q):
    """Loop, 3 s: the wheel at full speed: four drivers go by, their rush howls through the spokes."""
    n = 3.5; m = int(n * R); t = np.arange(m) / R; turn = 14 / TAU * 4; turn = np.round(turn * 3) / 3; am = .55 + .45 * np.sin(TAU * turn * t) ** 2; w = q.standard_normal(m); x = one(band(w, 320, 1500)) * am * .8 + one(band(w, 1800, 8000)) * (.35 + .4 * am) * .6
    for f, g in ((310, .34), (465.5, .22), (622, .14), (933, .08)): f = np.round(f * 3) / 3; x += g * np.sin(TAU * f * t + 2.2 * np.sin(TAU * turn / 2 * t)) * (.6 + .4 * am)
    return loop(np.tanh(x * 1.3) + .3 * snaps(q, n, 60, 2000, 8000, .003, 3), .5)
@sound("salute_volley", .98)
def volley(q):
    """Eight shells at once: a wall of a blow that ripples outwards, and the hills handing it round for seconds."""
    sec = 6.5; x = np.zeros(int(sec * R))
    for k, at in enumerate((0, .03, .10, .13, .22, .25, .36, .41)): put(x, report(np.random.default_rng(100 + k), 3.4, .75, 1.2, 36 + 2.6 * k, .8), at, 1 - .06 * k)
    n = len(x); t = T(sec)[:n]; roll = one(low(q.standard_normal(n), 120)) * swell(q, sec, 4, .95)[:n] * np.clip((t - .5) / .6, 0, 1) * np.exp(-np.clip(t - 1.1, 0, None) / 1.5); return fade(hall(np.tanh(x * 1.1) + .42 * roll, q, 3.2, .5, 1900), .0006, 2)
@sound("salute_draw", .72)
def draw(q):
    """The galaxy is drawn into its own middle: everything runs backwards into one point, and stops."""
    sec = 2.25; t = T(sec); n = len(t); u = np.clip(t / 1.75, 0, 1); rise = u ** 3.2 * (t < 1.75); x = one(band(q.standard_normal(n), 300, 2400)) * rise + .6 * one(band(q.standard_normal(n), 2400, 9500)) * rise * swell(q, sec, 30, .6)[:n]; f = 60 + 900 * u ** 3; x += .55 * np.sin(TAU * np.cumsum(f) / R) * rise + .25 * np.sin(TAU * np.cumsum(f * 1.4983) / R) * rise; return fade(low(x, 11000), .05, .02)


if __name__ == "__main__":
    asked = sys.argv[1:]; total = 0
    for name, (make, peak) in MADE.items():
        if asked and name not in asked: continue
        x = make(np.random.default_rng(zlib.crc32(name.encode()))); lasting = name in ("salute_rustle", "salute_bird_wings", "salute_veil", "salute_howl")
        x = high(x, 24) if len(x) > 4000 and not lasting else x; x = x / np.abs(x).max() * peak; n = int(len(x) * OUT / R); x = np.interp(np.arange(n) * R / OUT, np.arange(len(x)), low(x, OUT * .46, 6) if not lasting else low(np.r_[x[-4000:], x, x[:4000]], OUT * .46, 6)[4000:-4000]); total += n * 2
        with wave.open(str(ROOT / "Audio" / (name + ".wav")), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(OUT); w.writeframes((np.clip(x, -1, 1) * 32767).round().astype("<i2").tobytes())
        print("%-18s %5.2f s  peak %.2f  rms %.3f" % (name, len(x) / OUT, np.abs(x).max(), np.sqrt((x * x).mean())))
    print("%.1f MB" % (total / 1e6))
