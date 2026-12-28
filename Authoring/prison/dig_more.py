"""The great moments of the digging: the collapse, the charged pick, a new pick, the heart of the mountain. The blows and the tune (dig_sounds.py,
dig_tune.py) are approved and closed: nothing here writes them.

    /Applications/Blender.app/Contents/Resources/5.3/python/bin/python3.13 Authoring/prison/dig_more.py [NAME-PART...]

Stone from recorded takes (mine-collapse-*, mine-coal-*, records beside them), everything that has a note made here, in the tune's key.
"""
import pathlib, sys, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import dig_sounds as d, dig_tune as tune
from dig_sounds import R, TAU, T, crackle, fade, hiss, hit, knock, modes, put, shape, take, thump, unit, write
from dig_tune import bowed, glass, horn, hz, tine
CHORD = (('E1', 'B1', 'E2', 'B2', 'E3', 'G3'), ('E1', 'E2', 'B2', 'E3', 'B3', 'E4'), ('B1', 'E2', 'B2', 'E3', 'G3', 'B3'))      # E each time, set three ways: it lies under every bar of the tune
MADE = {}
def sound(names, count, want, **more):
    def keep(make):
        for k in range(count): MADE[names.format(k=k + 1)] = (make, k, want, more)
        return make
    return keep
def bronze(q, notes, sec, slow=1.):
    """A chord struck far inside the mountain."""
    x = np.zeros(int(sec * R))
    for i, n in enumerate(notes): f = hz(n); put(x, modes(q, sec, (f, f * 2.0, f * 3.01, f * 4.2), (1, .38, .16, .07), (1.25 * slow, .70 * slow, .36 * slow, .20 * slow), .012, 0.), i * .006, (1., .85, .9, .62, .55, .45)[i % 6])
    return x
def ring_of(x, sec):
    """Laid round: what rings past the end comes in at the beginning."""
    m = round(sec * R); y = np.zeros(m); np.add.at(y, np.arange(len(x)) % m, x); return y


@sound('collapse-{k}', 3, -9., half=True)
def collapse(q, k):
    """To the picture's own times: the crack at 0, three blocks let go at .28 .36 .44 and are on the floor at .70 .78 .86, the roar of the coal
    to 1.25, crumbs until 3.2; and an E in the rock."""
    x = np.zeros(int(3.4 * R) // 4 * 4); t = np.arange(len(x)) / R
    put(x, hit('mine-coal-a', k, .84), 0, .50); put(x, hit('mine-ice-a', 2 * k + 1, .70, .6), .004, .18); put(x, unit(crackle(q, .34, 70, 380, 2400, (.003, .012))) * np.linspace(1, .4, int(.34 * R)), .02, .20)       # it runs through the wall
    for i, at in enumerate((.28, .36, .44)): put(x, shape(hit('mine-coal-tap', k + i, .52, .4), 'low', 1700), at, .20); put(x, unit(hiss(q, .42, 150, 1200, 9., .14)) * np.linspace(0, 1, int(.42 * R)) ** 1.5, at, .035)
    a, b, c = ((.62, .34, .40), (.36, .60, .36), (.46, .30, .52))[k]; s = (.98, .93, 1.04)[k]                                           # three takes, each leading once
    for i, at in enumerate((.70, .78, .86)): put(x, hit('mine-coal-fall', ((2, 0, 3), (0, 3, 2), (3, 2, 0))[k][i], (.84, .92, .78)[i], 1.4), at, (.62, .42, .52)[i])
    put(x, shape(hit('mine-coal-c', k, .72), 'low', 2400), .71, .42); put(x, fade(take('mine-collapse-c', .02, 3.0, 1.06), .8, .01), .705, c * .62)
    put(x, fade(take('mine-collapse-a', .02, 2.9, s), .8, .02), .74, a); put(x, fade(take('mine-collapse-b', .10, 2.8, s), .8, .003), .80, b)
    put(x, fade(take('mine-crumbs', (1.3, 2.4, 3.6)[k], (3.3, 4.4, 5.6)[k], .92), .7, .1), 1.25, .22)
    x = shape(shape(x, 'high', 40), 'peak', 3300, 1., -3.); x = unit(x * np.interp(t, (0, .10, .26, .69, .71, .80, .92, 1.25, 1.7, 2.4, 3.4), (.95, .9, .7, .7, 1.3, 1.1, 1.05, .80, .46, .32, .26))); put(x, unit(bronze(q, CHORD[k], 2.6)), .70, .34)
    for i, n in enumerate(('E4', 'B4', 'E5', 'B5')): put(x, tine(q, hz(n), 1), .92 + .15 * i, .040)                                       # dust that glitters
    return fade(x, .7)


@sound('hum', 1, -30., whole=True, loop=True, half=True)
def hum(q, k):
    """The white pick: E and B and nothing else, so that it is at home in every bar. It breathes once in two beats."""
    sec = 4.8; m = int(sec * R) // 4 * 4; t = np.arange(m) / R; near = lambda f: round(f * sec) / sec; x = np.zeros(m); breath = lambda c, p=0.: .5 + .5 * np.sin(TAU * c * t / sec + p)
    for n, a, c in (('E2', .50, 4), ('B2', .60, 4), ('E3', .90, 4), ('B3', .70, 4), ('E4', .72, 2)):
        for e in (-1, 1): x += a * np.sin(TAU * (near(hz(n)) + e / sec * .5 * 2) * t + q.uniform(0, TAU)) * (.62 + .38 * breath(c))
    for n, a, c in (('E5', .30, 3), ('B5', .20, 5), ('E6', .10, 7)): x += a * np.sin(TAU * near(hz(n)) * t + q.uniform(0, TAU)) * breath(c, q.uniform(0, TAU)) ** 2
    f = np.fft.rfftfreq(m, 1 / R); air = np.fft.irfft(np.exp(1j * q.uniform(0, TAU, len(f))) * (f > 1800) * (f < 5200) / np.maximum(f, 1), m); return x + .10 * unit(air) * breath(4)
@sound('charged', 1, -15.5)
def charged(q, k):
    """The scale is whole: it opens upwards and stays standing."""
    x = np.zeros(int(1.8 * R)); [put(x, glass(q, hz(n), 1), at, g) for n, at, g in (('E4', 0, .55), ('G4', .055, .50), ('B4', .11, .55), ('E5', .165, .80), ('B5', .24, .30), ('E6', .31, .16))]
    t = T(1.8); swell = np.clip(t / .35, 0, 1) ** 1.5 * np.exp(-np.maximum(t - .45, 0) / .5); x += swell * (.30 * np.sin(TAU * hz('E3') * t) + .22 * np.sin(TAU * hz('B3') * t)); put(x, shape(hiss(q, .5, 2500, 9000, .16, .12), 'low', 7000), .02, .07); return fade(x, .6)
@sound('tremble', 1, -31., whole=True, loop=True, half=True)
def tremble(q, k):
    """The wall before it goes: a shiver low down, dust running."""
    sec = 4.8; m = int(sec * R) // 4 * 4; t = np.arange(m) / R; f = np.fft.rfftfreq(m, 1 / R); bed = lambda lo, hi, s: unit(np.fft.irfft((f > lo) * (f < hi) * np.maximum(f, 20.) ** s * np.exp(1j * q.uniform(0, TAU, len(f))), m))
    uneven = sum(q.uniform(.3, 1) * np.sin(TAU * c * t / sec + q.uniform(0, TAU)) for c in (2, 3, 5, 7, 11, 17)); x = bed(48, 190, -.3) * (.7 + .3 * uneven / 2.4) + .62 * bed(190, 620, -1.) * (.6 + .4 * np.sin(TAU * 29 * t / sec) * np.sin(TAU * 3 * t / sec))
    dust = take('mine-crumbs', 1.0, 7.2, 1.); dust = fade(shape(dust, 'high', 500), .8, .8); return x * .8 + .95 * unit(ring_of(dust, sec))[:m]


@sound('pick-{k}', 3, -16.)
def pick(q, k):
    """A new pick in the hand: steel, crystal, gold."""
    x = np.zeros(int(2.4 * R))
    if k == 0:
        ting = hit('mine-ting', 0, 1., 1.2); p = d.ear.partials(ting, R, 1, 300, 4000)[0][0]; put(x, shape(hit('mine-ting', 0, hz('E5') / p, 1.6), 'low', 7000), .16, .50)                       # the recorded bar, brought to E
        for n, at, g in (('E5', .16, .50), ('B5', .22, .34), ('E6', .28, .18)): put(x, modes(q, 1.8, (hz(n), hz(n) * 2.756, hz(n) * 5.4), (1, .28, .08), (.55, .16, .05), .001), at, g)
        put(x, shape(hiss(q, .34, 1800, 9000, .12, .16), 'band', 4200, .8), 0, .16)
    if k == 1:
        for i, n in enumerate(('E5', 'G5', 'B5', 'E6', 'G6', 'B6')): put(x, glass(q, hz(n), 1), .02 + .085 * i, (.62, .50, .55, .48, .24, .16)[i])
        put(x, shape(hit('mine-crystal-tap', 1, .9), 'high', 900), 0, .16)
    if k == 2:
        put(x, bronze(q, ('B1', 'E2', 'G2', 'B2', 'E3'), 2.2, .8), 0, .34)
        for n, at, g in (('E3', 0, .42), ('B3', .06, .36), ('E4', .12, .40), ('G4', .18, .30)): put(x, horn(q, hz(n), 2.2), at, g)
        for i, n in enumerate(('B4', 'E5', 'G5', 'B5', 'E6')): put(x, tine(q, hz(n), 1), .20 + .10 * i, .20)
    return fade(x, .9)
@sound('heart', 1, -15.)
def heart(q, k):
    """The wall opens: the fourth, swelling, for two beats, then home at 1.2 s; it stands until eight seconds have gone."""
    x = np.zeros(int(8.4 * R)); put(x, shape(fade(take('mine-collapse-c', .02, 3.4, .9), 1.5, .05), 'low', 900), 0, .30); put(x, shape(fade(take('mine-collapse-a', .4, 4.0, .8), 1.8, .3), 'low', 1400), .1, .10)
    for n, g in (('A1', .7), ('A2', .55), ('C3', .32), ('E4', .40), ('A3', .42)): put(x, bowed(q, hz(n), 1.9, .70, .40), 0, g * .55); y = horn(q, hz(n), 1.9); put(x, y * np.clip(np.arange(len(y)) / R, .15, 1), 0, g * .5)
    for i, n in enumerate(('E4', 'A4', 'C4', 'E5', 'A5', 'C5', 'E6')): put(x, tine(q, hz(n), 1), .15 + .15 * i, .10 + .02 * i)
    put(x, bronze(q, ('E1', 'B1', 'E2', 'G2', 'B2', 'E3'), 7.0, 2.6), 1.2, .44); put(x, thump(q, 92, hz('E1'), .5, 1.6, .05), 1.2, .55)
    for n, g in (('E2', .7), ('B2', .5), ('E3', .55), ('G3', .38), ('B3', .48), ('E4', .70), ('G4', .58), ('B4', .50), ('E5', .44), ('G5', .20)):
        y = bowed(q, hz(n), 9.0, .80, .16); s = np.arange(len(y)) / R; put(x, y * np.exp(-np.maximum(s - 1.6, 0) / 2.0), 1.2, g * .62); y = horn(q, hz(n), 5.0); s = np.arange(len(y)) / R; put(x, y * np.exp(-np.maximum(s - 1.2, 0) / 1.3), 1.2, g * .50)
    for i in range(22): n = ('E5', 'G5', 'B5', 'E6', 'G6', 'B6', 'F6')[int(q.integers(7))]; at = 1.25 + i * .2 + q.uniform(-.03, .03); put(x, tine(q, hz(n), 1), at, .34 * np.exp(-(at - 1.2) / 2.8))                 # golden dust
    return fade(x, 2.2)


if __name__ == '__main__':
    asked = sys.argv[1:]
    for name, (make, k, want, more) in MADE.items():
        if not asked or any(a in name for a in asked): write(name, make(np.random.default_rng(zlib.crc32(name.encode())), k), want, **more)
