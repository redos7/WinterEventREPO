"""The work tune of the digging: composed and rendered here, no recordings in it.

    /Applications/Blender.app/Contents/Resources/5.3/python/bin/python3.13 Authoring/prison/dig_tune.py [--mix FILE]

100 beats a minute, eight bars of four, 19.2 s to the sample. E major with the pure thirds of the pipes. The same eight chords at every
depth, so that any layer of one depth goes with any layer of another and they can change over at any bar. Layers: drum (the Mouse King on
his mug), bass, melody, bells. Everything that rings past the end comes in again at the beginning.
"""
import pathlib, sys, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import ear
from dig_sounds import R, TAU, OUT, T, shape, unit, modes, hiss, thump
import wave
BEAT = .6; SEC = 19.2; N = round(SEC * R); E4 = 1176.2 * .28
PURE = dict(E=1, F=9 / 8, G=5 / 4, A=4 / 3, B=3 / 2, C=5 / 3, D=15 / 8)                       # F G C D are sharp
hz = lambda note: E4 * PURE[note[0]] * 2. ** (int(note[1:]) - 4)                               # octaves counted from E: E4 F4 G4 A4 B4 C4 D4 | E5
CHORDS = ('E', 'C', 'A', 'B', 'E', 'C', 'F', 'B')
TONES = dict(E=('E', 'G', 'B'), C=('C', 'E', 'G'), A=('A', 'C', 'E'), B=('B', 'D', 'F'), F=('F', 'A', 'C'))
# The tune: bar by bar, (note, beats). It climbs, looks round, and stops on a question that the first bar answers.
TUNE = (('E4', 1), ('G4', .5), ('B4', .5), ('C4', 1), ('B4', 1),   ('G4', 1), ('F4', .5), ('E4', .5), ('C3', 2),
        ('A4', 1), ('C4', .5), ('B4', .5), ('A4', 1), ('E4', 1),   ('F4', 1.5), ('G4', .5), ('F4', 2),
        ('E4', 1), ('G4', .5), ('B4', .5), ('E5', 1), ('C4', 1),   ('B4', .5), ('C4', .5), ('B4', .5), ('G4', .5), ('E4', 2),
        ('A4', .5), ('G4', .5), ('F4', 1), ('C4', 1), ('A4', 1),   ('G4', .5), ('F4', .5), ('D3', .5), ('E4', .5), ('F4', 2))
SLOW = (('B4', 3), ('C4', 1), ('G4', 4), ('A4', 2), ('C4', 2), ('F4', 4), ('E5', 3), ('C4', 1), ('B4', 2), ('G4', 2), ('A4', 2), ('C4', 2), ('F4', 2), ('D3', 2))


class Layer:
    def __init__(self, name): self.q = np.random.default_rng(zlib.crc32(name.encode())); self.x = np.zeros(N); self.name = name
    def add(self, y, beat, gain=1., loose=.006):
        i = int((beat * BEAT + (self.q.normal(0, loose) if loose else 0)) * R); np.add.at(self.x, (np.arange(len(y)) + i) % N, y * gain * self.q.uniform(.90, 1.06))
    def room(self, wet, tail=.9, low=3200):
        n = int(tail * 3 * R); t = np.arange(n) / R; h = shape(self.q.standard_normal(n) * np.exp(-t / tail * 3.2), 'low', low) * np.clip((t - .012) / .02, 0, 1); h /= np.sqrt((h ** 2).sum())
        f = np.zeros(N); np.add.at(f, np.arange(n) % N, h); self.x = self.x + wet * np.fft.irfft(np.fft.rfft(self.x) * np.fft.rfft(f), N)
    def write(self, want, rate, top):
        """Low pass laid round the ring, so that the seam stays closed; fewer samples where nothing high is left."""
        X = np.fft.rfft(self.x); f = np.fft.rfftfreq(N, 1 / R); X *= 1 / np.sqrt(1 + (f / top) ** 8) * (f > 28); m = round(SEC * rate); y = np.fft.irfft(X[:m // 2 + 1], m) * m / N
        for _ in range(4): y *= 10 ** ((want - ear.loud(y, rate)[1]) / 20); a = np.abs(y); y = np.where(a > .55, np.sign(y) * (.55 + .30 * np.tanh((a - .55) / .30)), y)
        path = OUT / f'foley-prison-{self.name}.wav'
        with wave.open(str(path), 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate); w.writeframes(np.round(y * 32767).astype('<i2').tobytes())
        l = ear.loud(y, rate); print(f'{self.name:18} {m} samples at {rate}, whole {l[1]:6.1f}, loudest {l[0]:6.1f}, peak {20 * np.log10(np.abs(y).max()):5.1f}, seam {abs(y[0] - y[-1]) / np.sqrt((np.diff(y) ** 2).mean()):4.2f}, {path.stat().st_size // 1024} kB', flush=True)


# ---- voices
def both(*parts):
    x = np.zeros(max(map(len, parts)))
    for p in parts: x[:len(p)] += p
    return x
def partials(q, f, sec, rows, attack=.004, noise=0.):
    t = T(sec); x = sum(a * np.sin(TAU * f * k * t + q.uniform(0, TAU)) * np.exp(-t / d) for k, a, d in rows if f * k < 15000); x *= 1 - np.exp(-t / attack)
    return x + noise * hiss(q, sec, 900, 5000, .008) if noise else x
def let_go(x, hold, release): t = np.arange(len(x)) / R; return x * np.where(t < hold, 1, np.exp(-np.maximum(t - hold, 0) / release)) * np.clip((len(x) / R - t) / .02, 0, 1)
kalimba = lambda q, f, h: partials(q, f, 1.6, ((1, 1, .48), (2, .10, .20), (5.42, .16, .055), (8.9, .05, .02)), .003, .05)
glass = lambda q, f, h: partials(q, f, 2.6, ((1, 1, .95), (1.003, .5, 1.2), (2.32, .16, .30), (4.25, .09, .14), (6.63, .03, .06)), .006, .015)
tine = lambda q, f, h: partials(q, f, 2.0, ((1, 1, .62), (2, .16, .4), (6.27, .13, .06), (11., .04, .02)), .002, .02)
def plucked(q, f, h): return let_go(partials(q, f, h * BEAT + .5, ((1, 1, .55), (2, .62, .40), (3, .30, .26), (4, .15, .17), (5, .11, .11), (7, .05, .06)), .005, .035), h * BEAT * .92, .07)
def bowed(q, f, h, bright=1., slow=.09):
    """Two or three players who are never quite together."""
    sec = h * BEAT + .7; t = T(sec); x = np.zeros(len(t))
    for _ in range(3):
        p = TAU * f * q.uniform(.9975, 1.0025) * t + .10 * np.sin(TAU * q.uniform(4.6, 5.4) * t + q.uniform(0, TAU)) * np.clip(t / .5, 0, 1) + q.uniform(0, TAU)
        for k in range(1, 11):
            if f * k < 9000: x += np.sin(k * p) * bright ** (k - 1) / k ** 1.25
    return let_go(x * (1 - np.exp(-t / slow)), h * BEAT * .95, .13) / 3
def reed(q, f, h):
    """Somebody humming through a comb: odd partials, breath, a small scoop into each note."""
    sec = h * BEAT + .3; t = T(sec); p = TAU * f * (t - .0009 * np.exp(-t / .05)) + .16 * np.sin(TAU * 5.1 * t) * np.clip((t - .25) / .3, 0, 1); x = sum(a * np.sin(k * p) for k, a in ((1, 1), (2, .10), (3, .36), (4, .05), (5, .14), (7, .05)) if k * f < 9000)
    return let_go((x + .05 * shape(q.standard_normal(len(t)), 'band', f * 2, 1.2)) * (1 - np.exp(-t / .045)), h * BEAT * .90, .06)
def horn(q, f, h):
    sec = h * BEAT + .35; t = T(sec); p = TAU * f * t + .09 * np.sin(TAU * 4.9 * t) * np.clip((t - .3) / .4, 0, 1); e = 1 - np.exp(-t / .06); x = sum(a * e ** (1 + .5 * k) * np.sin(k * p + k) for k, a in enumerate((1, .62, .40, .22, .12, .07, .04), 1) if k * f < 7000)
    return let_go(x, h * BEAT * .92, .08)
def mug(q, open_):
    """A dented tin mug: knuckle on the bottom, or the rim on a bar."""
    if open_: return modes(q, .5, [h * q.uniform(.99, 1.01) for h in (812, 1560, 2230, 3420)], (.8, 1, .5, .25), (.11, .08, .05, .03), .0008) * .5 + .25 * hiss(q, .5, 1500, 6000, .010)
    return both(thump(q, 260, 172, .055, .3, .02), .28 * modes(q, .3, (430, 812, 1190), (1, .6, .3), (.035, .03, .02), .001))
def grit(q, decay=.030): return hiss(q, .2, 2400, 7000, decay, .006)
def boot(q): return both(thump(q, 120, 62, .10, .45, .02), .10 * hiss(q, .2, 200, 1200, .02))


def drum(n):
    l = Layer(f'tune{n}-drum'); q = l.q
    for b in range(32):
        bar, on = divmod(b, 4); last = bar in (3, 7)
        if n in (0, 3):                                                                                   # a slow stamp, the mug answers
            if on in (0, 2): l.add(boot(q), b, (1., .8)[on // 2] * (1. if n == 3 else .85))
            if on in (1, 3): l.add(mug(q, True), b, .62)
            l.add(mug(q, False), b + .5, (.30, .22, .34, .45)[on]); [l.add(grit(q), b + h, .10 + .05 * (h == .5)) for h in (0, .5)]
            if last and on == 3: [l.add(mug(q, False), b + h, g) for h, g in ((.25, .4), (.5, .5), (.75, .65))]
            if n == 3 and on in (1, 3): l.add(grit(q, .06), b, .22)
        if n == 1:                                                                                        # lighter, on its toes
            if on == 0: l.add(boot(q), b, .7)
            if on in (1, 3): l.add(mug(q, False), b, .55); l.add(modes(q, .4, (2100, 3380, 5200), (1, .5, .3), (.05, .035, .02)), b, .16)
            if on == 2: l.add(boot(q), b + .5, .45)
            [l.add(grit(q, .02), b + h, g) for h, g in ((0, .06), (.5, .12), (.75, .07))]
            if last and on == 3: l.add(mug(q, True), b + .5, .4)
        if n == 2:                                                                                        # far away, half as often
            if on == 0: l.add(boot(q), b, .8)
            if on == 2: l.add(mug(q, True), b, .34); l.add(hiss(q, .5, 3000, 8000, .09, .02), b, .06)
            if on == 3 and bar % 2: l.add(mug(q, False), b + .5, .30)
    l.room((.16, .22, .50, .18)[n], (.5, .7, 1.4, .6)[n]); l.write((-25, -26, -28, -24.5)[n], 16000, 6800)
def bass(n):
    l = Layer(f'tune{n}-bass'); q = l.q; LOW = dict(E='E2', C='C1', A='A1', B='B1', F='F2'); FIFTH = dict(E='B1', C='G1', A='E2', B='F2', F='C1')
    for bar, c in enumerate(CHORDS):
        b = bar * 4; root, fifth = hz(LOW[c]), hz(FIFTH[c])
        if n == 0: [l.add(plucked(q, f, h), b + at, g) for f, at, h, g in ((root, 0, 1.4, 1.), (root, 1.5, .4, .5), (fifth, 2, 1.2, .85), (hz(TONES[c][1] + ('2' if TONES[c][1] in 'EFG' else '1')), 3, .8, .62))]
        if n == 1: [l.add(plucked(q, f, h), b + at, g) for f, at, h, g in ((root, 0, .9, 1.), (root * 2, 1.5, .4, .45), (fifth, 2.5, .5, .7), (root, 3, .8, .55))]
        if n == 2: l.add(bowed(q, root, 4.1, .55, .35), b, .8, 0); l.add(bowed(q, fifth * (2 if fifth < root else 1), 4.1, .45, .5), b, .35, 0)
        if n == 3: [l.add(both(plucked(q, f, h), .55 * horn(q, f, h)), b + at, g) for f, at, h, g in ((root, 0, .8, 1.), (root, 1, .5, .42), (fifth, 2, .8, .9), (root * 2, 3, .45, .45), (fifth, 3.5, .4, .4))]
    l.room((.06, .07, .22, .07)[n], .5, 900); l.write((-25, -26, -27, -24.5)[n], 11025, 2600)
def melody(n):
    l = Layer(f'tune{n}-melody'); q = l.q; at = 0.
    for note, h in (SLOW if n == 2 else TUNE):
        f = hz(note)
        if n == 0: l.add(reed(q, f, h), at, .60); l.add(kalimba(q, f, h), at, .75)
        if n == 1: l.add(glass(q, f * 2, h), at, .75); l.add(kalimba(q, f, h), at, .40); (h >= 2 and l.add(glass(q, f * 3, h), at + .5, .22))
        if n == 2: l.add(glass(q, f * 2, h), at, .80); l.add(bowed(q, f, h, .42, .28), at, .42, 0); l.add(glass(q, f * 2, h), at + 1.5, .20)
        if n == 3:
            c = CHORDS[int(at // 4) % 8]; under = max((g for t in TONES[c] for g in (hz(t + '3'), hz(t + '4')) if g < f * .92), default=f / 2); l.add(horn(q, f, h), at, .60); l.add(bowed(q, f, h, .72, .05), at, .42); l.add(horn(q, under, h), at, .34)
        at += h
    assert abs(at - 32) < 1e-9; l.room((.20, .34, .60, .26)[n], (.7, 1.1, 1.9, .9)[n]); l.write((-26, -27, -28, -25)[n], 22050, 9000)
def bells(n):
    l = Layer(f'tune{n}-bells'); q = l.q
    for bar, c in enumerate(CHORDS):
        b = bar * 4; a, t, s = TONES[c]; up = lambda x, o=5: hz(x + str(o))
        if n == 0: [l.add(tine(q, up(x, o), 1), b + p, g) for x, o, p, g in ((t, 5, .5, .5), (s, 5, 1.5, .6), (a, 6, 2.5, .5))]
        if n == 1: [l.add(tine(q, up(x, o), 1), b + p, .38 + .2 * (p in (0, 2))) for p, (x, o) in zip(np.arange(0, 4, .5), ((a, 5), (t, 5), (s, 5), (a, 6), (t, 6), (a, 6), (s, 5), (t, 5)))]
        if n == 2: [l.add(glass(q, up(x, o), 3), b + p, g) for x, o, p, g in ((s, 5, 0, .5), (t, 6, 1.75, .32), (a, 6, 3, .26))]
        if n == 3:
            [l.add(both(tine(q, up(x, o), 1), .4 * glass(q, up(x, o), 1)), b + p, g) for x, o, p, g in ((a, 6, 0, .7), (s, 5, .5, .35), (t, 5, 1, .5), (s, 5, 1.5, .35), (a, 6, 2, .6), (t, 6, 2.5, .4), (s, 5, 3, .5), (t, 5, 3.5, .35))]
            if bar in (0, 4): l.add(partials(q, hz('E5'), 4., ((.5, .4, 2.), (1, 1, 1.5), (1.2, .5, 1.), (1.5, .3, .8), (2, .6, .7), (2.7, .3, .4), (4.1, .15, .2)), .004), b, .55)
    l.room((.26, .30, .60, .30)[n], (.9, 1.1, 2.0, 1.1)[n], 6000); l.write((-30, -30, -30, -28)[n], 22050, 9500)


if __name__ == '__main__':
    for n in range(4): drum(n); bass(n); melody(n); bells(n)
    if '--mix' in sys.argv:                                                                               # to listen to: each depth builds up as the game does it, with blows
        out = []; m = 22050
        def got(name, rate=m): x, r = ear.read(OUT / f'foley-prison-{name}.wav'); return np.interp(np.arange(int(len(x) * rate / r)) * r / rate, np.arange(len(x)), x)
        for n in range(4):
            y = np.zeros(int(SEC * 2 * m)); parts = [np.tile(got(f'tune{n}-{v}'), 2) for v in ('drum', 'bass', 'melody', 'bells')]
            for x, start in zip(parts, (0, 4, 8, 16)): i = int(start * BEAT * 2 * m); y[i:] += x[i:len(y)]
            for k in range(16): z = got(f'blow{n}-{k % 6 + 1}'); i = int((k * 4 + 2 * (k % 2)) * BEAT * m); j = min(len(z), len(y) - i); y[i:i + j] += .5 * z[:j]; w = got(f'step-{k % 8 + 1}'); j = min(len(w), len(y) - i); y[i:i + j] += .5 * w[:j]
            out.append(y)
        y = np.concatenate(out); y = np.tanh(y * 1.4) * .8
        with wave.open(sys.argv[sys.argv.index('--mix') + 1], 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(m); w.writeframes(np.round(y * 32767).astype('<i2').tobytes())
