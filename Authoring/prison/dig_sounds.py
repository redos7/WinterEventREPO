"""The sounds of the digging: blows, rings, falls, crumbs, the cart and the pour, for the four depths of the wall.

    /Applications/Blender.app/Contents/Resources/5.3/python/bin/python3.13 Authoring/prison/dig_sounds.py [NAME-PART...]

The body of each is a recording (Authoring/Foley/Takes: mine-* and prison-*, ElevenLabs Sound Effects V3 through Unity AI, records beside
them): long takes with several separate blows, found and cut here. Tones of the scale, some weight and crackle are made here with NumPy. Every take has a seed of its own (its name), so a second run writes the same bytes.
The key is that of the pipes: prison-pipe rings at 1176.2 Hz and the game plays it at .56, .70 and .84: E, G sharp, B, pure thirds.
"""
import pathlib, sys, wave, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import ear

ROOT = pathlib.Path(__file__).resolve().parents[2]; TAKES = ROOT / 'Authoring/Foley/Takes'; OUT = ROOT / 'Audio'
R = 44100; TAU = 2 * np.pi
E = 1176.2 * .56 / 2                                      # E4, 329.3 Hz
SCALE = (1, 9 / 8, 5 / 4, 3 / 2, 5 / 3)                   # major pentatonic, pure
tone = lambda step: E * 2. ** (step // 5) * SCALE[step % 5]   # step 0 = E4


# ---- tools
def T(sec): return np.arange(int(sec * R)) / R
def put(buf, x, at=0., gain=1.):
    i = int(at * R); n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += gain * x[:n]
    return buf
def shape(x, kind, f, q=.707, gain=0.):
    """A filter of the second order that rings only after the sound, never before it."""
    n = len(x) + 8192; s = 1j * np.fft.rfftfreq(n, 1 / R) / f; d = s * s + s / q + 1; g = 10 ** (gain / 20)
    h = {'low': 1 / d, 'high': s * s / d, 'band': s / q / d, 'peak': (s * s + s * g / q + 1) / d}[kind]
    return np.fft.irfft(np.fft.rfft(x, n) * h, n)[:len(x)]
def fade(x, end=.03, start=.0005):
    a, b = int(start * R), min(int(end * R), len(x)); x = x.copy()
    if a: x[:a] *= np.linspace(0, 1, a)
    if b: x[-b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    return x
SEEN = {}
def take(name, a=0., b=99., speed=1.):
    """A piece of a recording, played faster or slower."""
    if name not in SEEN:
        x, r = ear.read(TAKES / (name + '.wav')); assert r == R; SEEN[name] = x / np.abs(x).max()
    x = SEEN[name][int(a * R):int(b * R)]; n = int(len(x) / speed); p = np.arange(n) * speed; i = p.astype(int); out = np.zeros(n); cut = min(1., 1 / speed) * .97
    x = np.pad(x, 16)
    for k in range(-15, 16): d = p - i - k; out += x[i + k + 16] * np.sinc(d * cut) * cut * np.cos(np.clip(d / 16, -1, 1) * np.pi / 2) ** 2
    return out
def knock(name, sec, speed=1.):
    """A recording from just before its hardest moment."""
    take(name); at = max(0, int(np.abs(SEEN[name]).argmax()) - int(.004 * R)) / R; return fade(take(name, at, at + sec, speed), .12)
def hits(name, gap=.45, floor=.09):
    """Where the separate blows of a long take begin."""
    take(name); x = SEEN[name]; k = R // 200; e = np.array([np.sqrt((x[i:i + k] ** 2).mean()) for i in range(0, len(x) - k, k)]); out = []; last = -9
    for i in range(2, len(e) - 2):
        if e[i] > e.max() * floor and e[i] > 3.2 * e[max(0, i - 16):i].mean() and i / 200 - last > gap: out.append(i * k / R); last = i / 200
    if e[:2].max() > e.max() * floor: out.insert(0, 0.) if not out or out[0] > gap else None
    return out
HITS = {}
def hit(name, i, speed=1., sec=1.3):
    """One of those blows, its peak brought to one, from 4 ms before it to just before the next."""
    at = HITS.setdefault(name, hits(name)); a = at[i % len(at)]; later = [b for b in at if b > a] + [len(SEEN[name]) / R]; a = max(0, a - .004)
    return unit(fade(take(name, a, min(later[0] - .03, a + sec * speed), speed), .10))
def modes(q, sec, freqs, amps, decays, attack=.0004, phase=None):
    t = T(sec); x = np.zeros(len(t))
    for f, a, d in zip(freqs, amps, decays):
        if f < 17000: x += a * np.sin(TAU * f * t + (q.uniform(0, TAU) if phase is None else phase)) * np.exp(-t / d)
    return x * np.clip(t / attack, 0, 1)
def crackle(q, sec, count, lo, hi, ring, tau=None, heavy=1.6, tuned=False):
    """Many small breaks one after another: each a knock of a small hard thing. `tau`: how soon they thin out."""
    x = np.zeros(int(sec * R)); at = q.exponential(tau, count) if tau else q.uniform(0, sec * .92, count)
    for a in at[at < sec * .95]:
        f = np.exp(q.uniform(np.log(lo), np.log(hi)))
        if tuned: f = min((tone(s) for s in range(-5, 30)), key=lambda h: abs(np.log(h / f))) * q.uniform(.997, 1.003)
        d = q.uniform(*ring); g = min(q.pareto(heavy) + .15, 5) * (400 / f) ** .25
        put(x, modes(q, min(d * 6, .8), (f, f * q.uniform(1.4, 1.9), f * q.uniform(2.3, 3.1)) if not tuned else (f, f * 2.756), (1, .5, .3) if not tuned else (1, .18), (d, d * .6, d * .4), .0002), a, g)
    return x
def thump(q, f0, f1, decay, sec=.4, drop=.03):
    t = T(sec); f = f1 + (f0 - f1) * np.exp(-t / drop); return np.sin(TAU * np.cumsum(f) / R) * np.exp(-t / decay) * np.clip(t / .0015, 0, 1)
def hiss(q, sec, lo, hi, decay, attack=.0004):
    t = T(sec); return shape(shape(q.standard_normal(len(t)), 'low', hi), 'high', lo) * np.exp(-t / decay) * np.clip(t / attack, 0, 1)
def unit(x): return x / (np.abs(x).max() + 1e-9)


def write(name, x, want, whole=False, peak=-1.2, loop=False, half=False):
    """To the loudness asked for (loudest 100 ms, or the whole for loops), peaks rounded off, 16 bit mono."""
    x = shape(x, 'high', 32) if not loop else x - x.mean(); top = 10 ** (peak / 20)
    for _ in range(6):
        x = x * 10 ** ((want - ear.loud(x, R)[1 if whole else 0]) / 20); a = np.abs(x); knee = .62 * top
        x = np.where(a > knee, np.sign(x) * (knee + (top - knee) * np.tanh((a - knee) / (top - knee))), x)
    if not loop: x = fade(x, .02, .0003)
    if half: x = np.fft.irfft(np.fft.rfft(x)[:len(x) // 4 + 1], len(x) // 2) / 2                                                   # nothing above 9 kHz in it: half the samples
    noise = np.random.default_rng(1).uniform(-.5, .5, len(x)); path = OUT / f'foley-prison-{name}.wav'
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R // 2 if half else R); w.writeframes(np.clip(np.round(x * 32767 + noise * (np.abs(x) > 1e-5)), -32767, 32767).astype('<i2').tobytes())
    print(f'{name:16} {len(x) / (R // 2 if half else R):5.2f} s {path.stat().st_size // 1024:5} kB', flush=True)


MADE = {}
def sound(names, count, want, **more):
    def keep(make):
        for k in range(count):
            for n in (range(4) if '{n}' in names else (0,)):
                name = names.format(n=n, k=k + 1); MADE[name] = (make, n, k, want, more)
        return make
    return keep


# ---- what each depth is made of
def steel(q, k):
    """The pick's own voice: a short dull ring, never quite the same."""
    r = 1 + .035 * ((k * 2 % 5) - 2) + q.uniform(-.01, .01)
    return modes(q, .3, [h * r for h in (1609, 2367, 3134, 4730)], [.5 * q.uniform(.6, 1.2), q.uniform(.6, 1.), .35 * q.uniform(.5, 1.3), .12], (.050, .040, .026, .014))
def stuff(q, n, sec, hard):
    """What cracks under the blow: 0 coal, 1 coal with crystals, 2 blue ice, 3 the golden heart."""
    if n < 2:
        x = crackle(q, sec, int(110 * hard), 420, 3300, (.002, .011), .045 * hard) + .55 * crackle(q, sec, int(16 * hard), 240, 800, (.008, .022), .06 * hard)
        if n: x += .34 * crackle(q, sec, int(9 * hard) + 3, 1900, 6200, (.05, .20), .10 * hard, 2.4, True)
        return x
    if n == 2:
        x = .8 * crackle(q, sec, int(70 * hard), 900, 5200, (.002, .012), .028 * hard) + .5 * crackle(q, sec, int(7 * hard) + 2, 1300, 5000, (.04, .13), .09 * hard, 2.4, True)
        t = T(.16); f = 520 + 3600 * np.exp(-t / .016)                                           # ice sings downwards as the crack runs away
        x = put(x, np.sin(TAU * np.cumsum(f) / R) * np.exp(-t / .034), .002, .55 * hard); return put(x, modes(q, .4, [h * q.uniform(.94, 1.06) for h in (392, 611, 873)], (.8, .6, .35), (.085, .060, .040)), 0, .6 * hard)
    x = .8 * crackle(q, sec, int(60 * hard), 300, 1700, (.004, .016), .05 * hard)
    low = (tone(-10), tone(-7), tone(-5), tone(-3), tone(0))                                       # E2 B2 E3 G#3.. a soft old bell deep inside
    x = put(x, modes(q, .9, low, [a * q.uniform(.7, 1.2) for a in (.9, .8, .7, .28, .2)], (.30, .26, .22, .16, .12), .004), 0, .62 * hard)
    return x + .22 * crackle(q, sec, int(5 * hard) + 2, 900, 2700, (.06, .22), .12 * hard, 2.6, True)
BRIGHT = (4600, 5400, 7000, 2700)                                                                  # each depth's own dullness, Hz


@sound('blow{n}-{k}', 6, -11.5)
def blow(q, n, k):
    x = np.zeros(int(1.0 * R)); own, speed, second = (                                              # which blow of which take, how fast, and the coal under it
        ((('mine-coal-a', 0), ('mine-coal-a', 1), ('mine-coal-b', 0), ('mine-coal-a', 2), ('mine-coal-a', 3), ('mine-coal-a', 4))[k], (.94, 1., .92, .97, 1.02, .90)[k], (0, 2, 1, 3, 4, 1)[k]),
        ((('mine-crystal-a', 0), ('mine-crystal-a', 1), ('mine-crystal-a', 3), ('mine-crystal-a', 2), ('mine-crystal-a', 0), ('mine-crystal-a', 1))[k], (1., .96, .94, 1., .84, .86)[k], (0, 1, 2, 3, 4, 0)[k]),
        (('mine-ice-a', (0, 2, 4, 6, 7, 8)[k]), (1., .95, 1.03, .92, 1., .96)[k], (3, 0, 4, 1, 2, 3)[k]),
        (('mine-gold-a', k), (1.10, 1.18, 1.12, 1.22, 1.28, 1.05)[k], (0, 1, 3, 4, 2, 0)[k]))[n]
    main = hit(*own, speed); put(x, main if n != 3 else shape(main, 'high', 75), 0, (.80, .74, .84, .55)[n])
    under = hit('mine-coal-c', second, (.95, .95, 1.05, .85)[n]); put(x, shape(under, 'low', (2400, 2000, 1100, 1500)[n]), 0, (.42, .50, .26, .46)[n])
    if n == 1: put(x, shape(hit('mine-crystal-tap', k, .9 + .04 * k), 'high', 900), .012, .30)
    if n == 3: put(x, shape(hit('mine-gold-tap', k + 3, .5 + .02 * k), 'low', 2200), 0, .20)
    put(x, unit(stuff(q, n, .8, 1.)), .002, (.10, .13, .14, .30)[n]); put(x, steel(q, k), 0, (.07, .06, .05, .04)[n]); put(x, thump(q, q.uniform(112, 135), q.uniform(52, 62), q.uniform(.055, .075)), 0, (.20, .20, .16, .16)[n])
    if n < 3: crumbs = fade(take('mine-crumbs', *((1.5, 2.3), (3.0, 3.8), (2.2, 3.0), (3.9, 4.6), (4.5, 5.2), (2.6, 3.4))[(k + 2 * n) % 6]), .3, .08); put(x, crumbs, q.uniform(.14, .22), .16)
    return fade(shape(shape(x, 'high', (72, 78, 95, 58)[n]), 'peak', 3400, 1., (-3., -2., -2., 0.)[n]), .25)


@sound('tap{n}-{k}', 5, -15.)
def tap(q, n, k):
    x = np.zeros(int(.5 * R)); name, own, speed = (('mine-coal-tap', k, .82), ('mine-crystal-tap', (0, 1, 3, 4, 6)[k], .92), ('mine-ice-tap', (1, 2, 3, 6, 7)[k], .84), ('mine-gold-tap', (4, 5, 6, 7, 8)[k], .55))[n]
    put(x, hit(name, own, speed * (1., 1.05, .95, 1.03, .97)[k], .6), 0, (.72, .60, .70, .42)[n]); put(x, shape(hit('mine-coal-tap', k + 2, .7), 'low', 1500), 0, (0., .45, .14, .40)[n])
    put(x, shape(hit('mine-coal-c', k, 1.25, .3), 'low', 900), 0, .22); put(x, unit(stuff(q, n, .4, .42)), .001, (.10, .12, .12, .24)[n]); put(x, thump(q, 150, 84, .035, .2), 0, .16)
    return fade(shape(x if n != 3 else shape(x, 'low', 2600), 'peak', 3400, 1., (-3.5, -2.5, -3., 0.)[n]), .16)


@sound('step-{k}', 8, -17.)
def step(q, n, k):
    """The ring over a blow that found the glint: B4 up to E6, the last one comes home."""
    f = tone(k + 3); x = modes(q, 1.1, (f, f * 1.0015, f * 2.0, f * 2.756, f * 5.40), (1, .55, .20, .22, .06), (.30, .42, .16, .075, .022), .0012, 0.)
    x += .10 * modes(q, 1.1, (f * 3, f * 4), (1, .7), (.10, .06), .003); return fade(put(x, hiss(q, .03, 2500, 8000, .004), 0, .05), .35)


@sound('clean-{k}', 5, -16.)
def clean(q, n, k):
    """The perfect blow: two notes of good steel close together, gone at once."""
    low, high, a, d = ((10, 13, (1, .7, .30, .12), 1.), (8, 10, (.8, .9, .24, .16), .85), (10, 12, (1, .5, .38, .10), 1.1), (8, 13, (.7, 1, .30, .14), .75), (10, 15, (.9, .6, .20, .18), .9))[k]; f = tone(low)
    x = modes(q, .42, (f, tone(high), f * 3.0, f * 5.02), a, [d * v for v in (.085, .070, .035, .014)], .0006) + .5 * modes(q, .42, (f / 2,), (.6,), (.06,), .001)
    return fade(put(x, hiss(q, .02, 3000, 9000, .003), 0, .10), .12)


FLOOR = .42
@sound('fall{n}-{k}', 3, -9.5, half=True)
def fall(q, n, k):
    """The piece lets go at 0, is on the floor at FLOOR seconds, and what broke off it rolls out."""
    x = np.zeros(int(1.9 * R) // 4 * 4); speed = (.92, .85, .98)[k]
    put(x, shape(hit(('mine-coal-tap', 'mine-crystal-tap', 'mine-ice-tap', 'mine-gold-tap')[n], k + 1, .6, .4), 'low', 2400), 0, .22); put(x, unit(stuff(q, n, .5, .7)), .02, .07)       # tears loose
    slide = hiss(q, FLOOR, 160, 1300, 9., .12) * (np.arange(int(FLOOR * R)) / R / FLOOR) ** 1.5; put(x, unit(slide), 0, .05)
    main = (('mine-coal-fall', (2, 0, 3)[k]), ('mine-coal-fall', (0, 2, 3)[k]), ('mine-ice-fall', (0, 1, 2)[k]), ('mine-gold-fall', (0, 1, 3)[k]))[n]; put(x, shape(hit(*main, speed, 1.4), 'high', 48), FLOOR, .78)      # and lands
    put(x, shape(hit('mine-coal-c', k + 1, .78), 'low', (2800, 2600, 2200, 1500)[n]), FLOOR, (.62, .55, .40, .34)[n]); put(x, hit('mine-coal-a', k + 1, .72), FLOOR, (.30, .22, .10, .06)[n])
    if n == 1: put(x, shape(take('mine-crystal-fall', .02, 1.5, (.95, 1.06, .88)[k]), 'high', 500), FLOOR + .01, .42)
    if n == 2: put(x, shape(hit('mine-ice-a', k * 3 + 1, .72), 'high', 250), FLOOR, .34)
    if n == 3: put(x, unit(stuff(q, 3, 1.2, 1.25)), FLOOR, .30)
    put(x, thump(q, 100, 47, .10, .7, .045), FLOOR, .20); at, far = FLOOR + q.uniform(.17, .22), q.uniform(.12, .17)                    # bounces, sooner and softer each time
    for i in range(3): put(x, shape(hit(('mine-coal-tap', 'mine-coal-tap', 'mine-ice-tap', 'mine-gold-tap')[n], k + i, .50 + .06 * i, .4), 'low', 1800), at, .30 * .62 ** i); at += far; far *= .62
    if n < 3: a = (1.2, 2.6, 3.6)[k]; put(x, fade(take('mine-crumbs', a, a + 1.3, .85), .5, .05), FLOOR + .14, .20)
    return fade(shape(x, 'peak', 3400, 1., -2.), .4)


@sound('crumbs-{k}', 5, -23.)
def crumbs(q, n, k):
    a = (1.45, 2.35, 3.05, 3.85, 4.60)[k]; x = fade(take('mine-crumbs', a, a + .62, (.95, 1.05, .90, 1., 1.08)[k]), .22, .006)[:int(.55 * R)]
    return fade(shape(put(x, unit(crackle(q, .5, 12, 600, 3000, (.002, .009), .16, 2.2)), 0, .15), 'low', 6000), .2)


@sound('load-{k}', 4, -13.5, half=True)
def load(q, n, k):
    """A lump lands among the others in the tub: boards and iron under it."""
    x = np.zeros(int(.85 * R) // 4 * 4); s = (.92, 1.04, .85, 1.12)[k]; put(x, take('prison-hopper', .195, 1.05, s), 0, .55); put(x, shape(hit('mine-coal-c', k + 1, .95 * s, .7), 'low', 2600), 0, .42); put(x, hit('mine-coal-tap', k, .66, .5), .006, .26)
    put(x, modes(q, .5, [h * s for h in (118, 187, 296, 431)], (1, .8, .5, .25), (.10, .075, .05, .03)), 0, .30); return fade(shape(x, 'low', 4600, .6), .25)


@sound('roll', 1, -25., whole=True, loop=True, half=True)
def roll(q, n, k):
    """The cart under way: 3.6 s, six turns of the wheels, a rail joint each 1.2 s. Played faster and slower with the cart."""
    sec = 3.6; m = int(sec * R); t = np.arange(m) / R; f = np.fft.rfftfreq(m, 1 / R); x = np.zeros(m)
    def bed(lo, hi, slope): a = (f > lo) * (f < hi) * np.maximum(f, 20.) ** slope * np.exp(1j * q.uniform(0, TAU, len(f))); return unit(np.fft.irfft(a, m))
    turn = lambda c, d: 1 + d * np.cos(TAU * c * t / sec)
    x += .30 * bed(55, 260, -.5) * turn(6, .35) * turn(12, .15); over = int(.9 * R); y = shape(take('mine-roll-b', .4, .4 + sec + .9), 'high', 45); w = np.linspace(0, np.pi / 2, over)
    y[:over] = y[:over] * np.sin(w) + y[m:m + over] * np.cos(w); x += shape(np.tile(unit(y[:m]), 3), 'low', 3800)[m:2 * m] * .85
    for a in (0., 1.2, 2.4):
        for d, g in ((0., 1.), (.21, .72)):
            for y, w in ((take('joint', 0, .5, .72 + .05 * (a > 1)), .42), (modes(q, .3, (164, 247, 412), (1, .7, .4), (.05, .04, .025)), .50)): i = np.arange(len(y)) + int((a + d) * R); np.add.at(x, i % m, y * w * g)
            squeak = modes(q, .35, (1240, 2496), (1, .3), (.12, .06), .09) * np.sin(TAU * 23 * T(.35)); np.add.at(x, (np.arange(len(squeak)) + int(1.75 * R)) % m, squeak * .012); return x


@sound('stop', 1, -15., half=True)
def stop(q, n, k):
    x = np.zeros(int(.8 * R) // 4 * 4); put(x, shape(knock('mine-stop', .75, .95), 'high', 85), 0, .75); put(x, shape(knock('bolt', .5, .8), 'high', 120), .004, .30); put(x, shape(knock('joint', .4, .6), 'high', 90), .012, .30)
    put(x, hit('mine-load', 0, .9, .6), .03, .16); put(x, thump(q, 120, 74, .05, .3), 0, .12); return fade(shape(x, 'low', 4200), .3)


@sound('tip', 1, -9., half=True)
def tip(q, n, k):
    """The whole load into the hopper: the arms take the tub at 0, it lets go at .55, the last crumbs at 3."""
    sec = 3.6; m = int(sec * R) // 4 * 4; t = np.arange(m) / R; x = np.zeros(m)
    put(x, fade(take('creak', .05, .8, 1.1), .2, .02), 0, .16); put(x, knock('bolt', .5, .75), .48, .22)
    b = take('mine-tip-b', .0, 4.0, 1.06); a = take('mine-tip-a', .1, 4.2, 1.10); put(x, fade(b, .3, .10), .44, .62); put(x, shape(fade(a, .3, .10), 'low', 1600), .40, .50)
    for i, at in enumerate((.70, .92, 1.18, 1.45, 1.75, 2.1)): put(x, shape(hit('mine-coal-c', i, .74), 'low', 2200), at + q.uniform(-.03, .03), (.34, .40, .34, .28, .20, .12)[i])
    put(x, fade(take('mine-crumbs', 2.4, 4.0, .9), .6, .2), 1.95, .20); box = shape(shape(x, 'band', 118, 3.) * .35 + shape(x, 'band', 171, 4.) * .5 + shape(x, 'band', 243, 4.) * .45, 'low', 700)
    return fade(shape(x + box * np.interp(t, (.5, 1.6), (1., .35)), 'peak', 3400, 1., -2.5), .5)


@sound('glint-find', 1, -31., whole=True, loop=True)
def shimmer(q, n, k):
    """Something gleams through the cracks: a breath of glass, 4.8 s round."""
    m = int(4.8 * R); t = np.arange(m) / R; x = np.zeros(m)
    for s, a in ((5, .7), (8, .8), (10, 1.), (12, .5), (13, .7), (15, .45), (18, .22)):
        c = q.integers(1, 5); f = round(tone(s) * 4.8) / 4.8; x += a * np.sin(TAU * f * t + q.uniform(0, TAU)) * (.5 + .5 * np.sin(TAU * c * t / 4.8 + q.uniform(0, TAU))) ** 2 * (.9 + .1 * np.sin(TAU * round(5.1 * 4.8) / 4.8 * t))
    for a in q.uniform(0, 4.8, 9): y = modes(q, 1.2, (tone(int(q.choice((10, 12, 13, 15, 17)))),), (1,), (.30,), .02); np.add.at(x, (np.arange(len(y)) + int(a * R)) % m, y * q.uniform(.2, .5))
    return x


if __name__ == '__main__':
    asked = sys.argv[1:]
    for name, (make, n, k, want, more) in MADE.items():
        if not asked or any(a in name for a in asked): write(name, make(np.random.default_rng(zlib.crc32(name.encode())), n, k), want, **more)
