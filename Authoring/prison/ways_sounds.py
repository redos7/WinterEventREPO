"""The sounds of the two new ways out, of the block for two with its five finds, and of the slate: python3.13 Authoring/prison/ways_sounds.py [NAME-PART...]
(Blender's Python: it has NumPy.) Cut from recorded takes (Authoring/Foley/Takes/ways-*, ride-*, duo-*, ElevenLabs Sound Effects V3 through
Unity AI, a record beside each, and the project's older takes) with tones and weight made here. All that is tuned stands in the E of the
pipes; the music box plays the work tune's own melody over its chords (dig_tune.py), with no recording in it. The same bytes at every run."""
import pathlib, sys, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import dig_sounds as d
import dig_tune as tune
from dig_sounds import R, T, put, shape, fade, take, hit, hits, modes, crackle, thump, hiss, unit, knock, tone
d.MADE.clear(); sound = d.sound; room4 = lambda sec: np.zeros(int(sec * R) // 4 * 4)


def looped(x, sec, over=.12):
    """Closed on itself: what runs past the end comes in again at the start."""
    m, o = int(sec * R) // 4 * 4, int(over * R); w = np.linspace(0, np.pi / 2, o); y = x[:m].copy(); y[:o] = y[:o] * np.sin(w) + x[m:m + o] * np.cos(w); return y
def around(name, a, sec, over=1., speed=1.): return looped(unit(take(name, a, a + (sec + over) * speed + .05, speed)), sec, over)
def ring_filter(x, *kinds):
    """Filters laid round a loop so that its seam stays closed."""
    y = np.tile(x, 3)
    for k in kinds: y = shape(y, *k)
    return y[len(x):2 * len(x)]
def level(x, sec=.12, power=.7):
    """The slow swells of a long take evened out, for loops one hears for minutes."""
    k = int(sec * R); e = np.sqrt(np.convolve(np.pad(x ** 2, k, 'wrap'), np.ones(2 * k + 1) / (2 * k + 1), 'same')[k:-k]) + 1e-4; return x * (np.median(e) / e) ** power
def wood(q, size=1., sec=.4): return modes(q, sec, [f * size * q.uniform(.97, 1.03) for f in (128, 204, 331, 487)], (1., .8, .45, .22), (.085, .065, .040, .022), .001)
def iron_(q, size=1., sec=.8, amount=1.): return modes(q, sec, [f * size * q.uniform(.99, 1.01) for f in (212, 347, 566, 921, 1380)], (1., .8, .6, .35 * amount, .2 * amount), (.22, .17, .12, .07, .04), .0008)


# ==== the shelf
@sound('shelf-latch', 1, -17.)
def latch(q, n, k):
    """The gold point turns from 0, THE HOOK FALLS OPEN AT .42 s."""
    x = room4(1.0); put(x, unit(fade(take('ways-latch', .30, .84), .12, .05)), 0, .28); put(x, fade(take('ways-latch', 1.00, 1.62), .22, .002), .42, .80); put(x, wood(q, .9), .42, .26); return fade(x, .25)
@sound('shelf-swing', 1, -18., half=True)
def swing(q, n, k):
    """Out by a hand's breadth and a bit: groans from 0, STOPS AT 1.55 s with a soft knock, the glass on it settles."""
    x = room4(2.3); put(x, unit(fade(take('ways-shelf', .28, 2.10, 1.08), .30, .10)), 0, .62); put(x, shape(unit(fade(take('ways-shelf', 3.20, 4.0), .3, .003)), 'low', 2600), 1.55, .42); put(x, wood(q, .72), 1.55, .34)
    for a, f in ((1.60, 2380), (1.68, 3120), (1.79, 2380), (1.95, 2710)): put(x, modes(q, .25, (f, f * 1.51, f * 2.3), (1, .5, .25), (.05, .03, .015)), a + q.uniform(0, .02), .030)
    return fade(x, .45)
@sound('nail-pull', 1, -31., whole=True, loop=True)
def nail_pull(q, n, k):
    """The quiet pull, 3.2 s round: dry wood gives in small jerks. To be pitched and raised with the tension: .85 slack, 1.35 at the limit."""
    x = level(around('ways-nail-creak', 1.0, 3.2, .8, .80), .10, .75); x = ring_filter(x, ('low', 2300, .6), ('high', 120), ('peak', 640, 1., 4.)); m = len(x)
    for a in np.sort(q.uniform(0, 3.2, 15)): y = modes(q, .12, [f * q.uniform(.9, 1.1) for f in (330, 610, 980)], (1, .7, .3), (.014, .010, .006), .001); np.add.at(x, (np.arange(len(y)) + int(a * R)) % m, y * q.uniform(.08, .22) * np.abs(x).max())
    return x
@sound('nail-out-{k}', 4, -19.)
def nail_out(q, n, k):
    """It comes free at 0 with a pluck of the wood and falls on stone at about .40 s."""
    x = room4(.95); name, i, sp = (('ways-nail-pop', 0, 1.), ('ways-nail-pop', 1, .94), ('ways-nail-pop', 3, 1.05), ('ways-nail-pop', 2, .97))[k]; put(x, shape(hit(name, i, sp, .34), 'low', 5200), 0, .80); put(x, modes(q, .2, (231 * sp, 389 * sp, 702 * sp), (1, .6, .3), (.030, .022, .012)), 0, .30)
    at, f = .40 + .03 * (k % 2), 2900 * (1., 1.07, .93, 1.12)[k]
    for g in (1., .50, .24): put(x, modes(q, .16, (f, f * 1.47, f * 2.21), (1, .6, .3), (.030, .018, .010)), at, .115 * g); at += q.uniform(.07, .11) * (.5 + g / 2)
    return fade(x, .2)
@sound('nail-screech-{k}', 2, -12.5)
def screech(q, n, k):
    """Too fast: it cries out at once and is over in .7 s."""
    a, b, sp = ((.64, 1.42, 1.), (2.88, 3.62, 1.06))[k]; x = room4(.95); put(x, fade(take('ways-nail-screech', a, b, sp), .12, .004), 0, .85); put(x, wood(q, 1.4, .3), 0, .20); return fade(shape(shape(x, 'peak', 3600, 1.2, -4.), 'low', 7500), .2)
@sound('board-off-{k}', 3, -18., half=True)
def board_off(q, n, k):
    """Comes loose at 0, IS LEANED AGAINST THE ROCK AT .55 s."""
    a, b = ((.04, .52), (2.66, 3.12), (5.19, 5.66))[k]; x = room4(1.35); put(x, unit(fade(take('ways-board', a, a + .50), .12, .003)), 0, .55); put(x, hit('ways-board', (1, 3, 5)[k], (1., .94, 1.05)[k], .6), .55, .72); put(x, wood(q, (.95, 1.05, .88)[k]), .55, .34)
    slide = hiss(q, .4, 300, 1700, 9., .06) * np.clip((.4 - T(.4)) / .1, 0, 1); put(x, unit(slide), .18, .07); return fade(x, .3)
@sound('cleft', 1, -35., whole=True, loop=True, half=True)
def cleft(q, n, k): x = around('escape-draught', .9, 6., 1.2, .86); return ring_filter(x, ('low', 2100), ('peak', 310, 1.2, 4.))
@sound('hatch-bang', 1, -9.5)
def hatch(q, n, k):
    """Both leaves bang open AT .10 s, the rings jump, the snow comes down from .55 to 1.9 s."""
    x = room4(2.7); put(x, unit(fade(take('ways-hatch', .13, 1.5), .7, .002)), .10, .80); put(x, shape(hit('escape-board', 4, .55, .5), 'low', 1500), .10, .40); put(x, shape(hit('escape-board', 2, .60, .5), 'low', 1700), .135, .32); put(x, thump(q, 94, 42, .13, .8, .05), .10, .50); put(x, wood(q, .62, .7), .10, .40)
    for a in (.13, .24, .31, .42): put(x, modes(q, .4, [f * q.uniform(.98, 1.02) for f in (1040, 1710, 2630)], (.8, 1., .4), (.09, .07, .03)), a, .06)
    t = T(2.0); s = shape(shape(q.standard_normal(len(t)), 'low', 1900, .6), 'high', 130) * np.clip((t - .05) / .25, 0, 1) * np.exp(-np.clip(t - .4, 0, 9) / .45); put(x, unit(s), .45, .15)
    for a in (.72, .88, .99, 1.21, 1.52): put(x, thump(q, q.uniform(95, 140), 60, .035, .22), a + q.uniform(-.02, .02), .15)
    return fade(x, .6)


# ==== the cart
@sound('ride-in-{k}', 2, -17., half=True)
def lie_in(q, n, k):
    """Knees on the boards at 0 and .45, he lies still at about 1.3 s."""
    x = room4(1.8); a = (.76, 3.27)[k]; put(x, unit(fade(take('ride-lie-in', a, a + 1.65, (1., .95)[k]), .4, .004)), 0, .75); put(x, wood(q, .8), 0, .26); put(x, wood(q, .7), .45, .16); return fade(shape(x, 'low', 5200), .4)
@sound('hoist-stop', 1, -14.)
def hoist_stop(q, n, k):
    """The chain catches at 0, the tub swings under it and creaks."""
    x = room4(1.6); put(x, shape(hit('mine-stop', 0, .82, .7), 'high', 70), 0, .42); put(x, shape(unit(fade(take('ride-hoist', 3.58, 4.35), .25, .002)), 'low', 5200), 0, .55); put(x, iron_(q, .8), 0, .34); put(x, thump(q, 110, 60, .07, .4), 0, .26)
    put(x, shape(unit(fade(take('creak', .05, .8, .8), .2, .05)), 'low', 2400), .30, .13); put(x, shape(unit(fade(take('creak', .10, .8, .72), .2, .05)), 'low', 2200), .92, .08); return fade(x, .4)
@sound('ride-drop', 1, -10., half=True)
def ride_drop(q, n, k):
    """He and the coal land in the truck: the soft weight AT .10 s, lumps till 1.6 s, the iron hums."""
    x = room4(2.4); put(x, unit(fade(take('ride-drop', .015, 2.3), .8, .002)), .10, .72); put(x, thump(q, 82, 40, .12, .8, .05), .10, .52); put(x, iron_(q, .52, 1.4, .5), .10, .32)
    for i, a in enumerate((.03, .22, .36, .55, .78, 1.10)): put(x, shape(hit('mine-coal-c', i, .76), 'low', 2100), a + q.uniform(-.02, .02), (.30, .36, .30, .24, .16, .10)[i])
    return fade(x, .6)
@sound('ride-dark', 1, -21., whole=True, loop=True, half=True)
def ride_dark(q, n, k):
    """In the truck, under coal, through the hill: 4.8 s round, a double knock of the rail each 1.2 s. Pitch it with the speed."""
    x = level(around('ride-dark', 1.4, 4.8, 1.1), .25, .6); m = len(x); x = ring_filter(x, ('low', 1500, .6), ('peak', 96, 1., 4.)) * .8
    for a in (0., 1.2, 2.4, 3.6):
        for e, g in ((0., 1.), (.17, .75)):
            for y, w in ((shape(take('joint', 0, .5, .56), 'low', 1900), .50), (modes(q, .4, (98, 164, 247, 371), (1, .8, .5, .3), (.09, .07, .05, .03)), .55)): np.add.at(x, (np.arange(len(y)) + int((a + e) * R)) % m, y * w * g * q.uniform(.9, 1.05))
    return x
@sound('truck-bump', 1, -13., half=True)
def bump(q, n, k): x = room4(1.2); put(x, unit(fade(take('ride-bump', 3.98, 4.9), .35, .002)), 0, .50); put(x, iron_(q, .62, 1.), 0, .50); put(x, thump(q, 104, 58, .07, .4), 0, .40); put(x, shape(hit('mine-load', 1, .8, .5), 'low', 1800), .03, .18); return fade(shape(x, 'low', 4200), .35)
@sound('ride-crash', 1, -9.)
def crash(q, n, k):
    """THE moment: the flaps burst AT .10 s, wheels scream, THE BUFFER AT 1.05 s, coal and people into the heap till 3 s."""
    x = room4(3.9); put(x, unit(fade(take('ride-crash', .52, 1.5), .4, .003)), .10, .42); put(x, shape(hit('escape-board', 4, .60, .5), 'low', 1900), .10, .42); put(x, wood(q, .7, .6), .10, .40); put(x, thump(q, 98, 46, .11, .7, .05), .10, .34)
    t = T(.85); brake = sum(a * np.sin(d.TAU * f * t + 1.4 * np.sin(d.TAU * 31 * t)) for f, a in ((tone(17) * .5, .6), (tone(18), .35), (2960, .18))) * np.clip(t / .12, 0, 1) * np.clip((.85 - t) / .10, 0, 1); put(x, unit(brake), .22, .045)
    b = shape(take('mine-roll-b', .6, 1.5, 1.4), 'high', 60); put(x, unit(fade(b, .05, .05)), .16, .18)
    put(x, unit(fade(take('ride-crash', 1.17, 4.6), 1.1, .002)), 1.05, .62); put(x, thump(q, 90, 38, .16, 1., .06), 1.05, .56); put(x, iron_(q, .55, 1.3), 1.05, .38); tip = take('mine-tip-b', .5, 2.9, 1.1); put(x, fade(tip, .9, .02), 1.12, .40)
    for a in (1.42, 1.60, 1.83, 2.2): put(x, thump(q, q.uniform(95, 130), 60, .045, .25), a, .17)
    return fade(x, 1.)


# ==== the block for two
FALLS = tuple(range(7, -1, -1))                                                                  # G# F# E C# B G# F# and home on E: the scale of the glints, downwards
@sound('wedge-{k}', 8, -10.8)
def wedge_blow(q, n, k):
    """The eight blows on the wedge, each a step lower and heavier than the one before; the eighth is home."""
    x = room4(1.5); sp = 1.10 - .050 * k; a, b = ('duo-wedge-a', (0, 2, 1, 3, 4, 0, 2, 1)[k]), ('mine-coal-a', (0, 1, 2, 3, 4, 0, 1, 2)[k]); put(x, shape(hit(*a, sp, 1.2), 'peak', 3000, 1., -3.), 0, .68); put(x, shape(hit(*b, sp * .84, .9), 'low', 2100 - 120 * k), 0, .34 + .02 * k)
    if k > 3: put(x, shape(unit(fade(take('duo-wedge-b', .16, 1.4, 1.02 - .04 * (k - 4)), .5, .002)), 'low', 1700), 0, .10 + .06 * (k - 3))
    f = tone(FALLS[k]); put(x, modes(q, 1.2, (f, f * 2.003, f * 2.76, f * .5), (1., .34, .20, .30 + .05 * k), (.26 + .02 * k, .15, .07, .30), .0010, 0.), 0, .20)      # the iron's own note
    put(x, thump(q, 124 - 5 * k, 60 - 2.4 * k, .070 + .009 * k, .7, .04), 0, .28 + .035 * k); put(x, unit(crackle(q, .7, 26 + 5 * k, 300 - 14 * k, 2400 - 150 * k, (.003, .014), .07 + .012 * k)), .012, .10 + .012 * k); return fade(x, .45)
@sound('wedge-set-{k}', 3, -20.)
def wedge_set(q, n, k): x = room4(.35); put(x, shape(hit('duo-set', k, (1., .94, 1.06)[k], .28), 'low', 4800), 0, .72); f = tone(5) * (1., .75, 1.25)[k]; put(x, modes(q, .3, (f * 2, f * 5.51), (1, .3), (.045, .012), .0008), 0, .10); return fade(put(x, modes(q, .2, (310, 520), (1, .6), (.028, .018)), 0, .26), .12)
@sound('dzing-{k}', 3, -14.)
def dzing(q, n, k):
    """It jumps out: a springy ring that wobbles as it whirls, then TWO CLINKS on the floor at .72 and .90 s."""
    x = room4(1.45); i, sp = ((0, 1.), (1, 1.07), (2, .94))[k]; put(x, unit(fade(take('duo-dzing', hits('duo-dzing')[i], hits('duo-dzing')[i] + .70, sp), .35, .001)), 0, .55); t = T(.80); f = tone(9 + k) * (1 + .035 * np.exp(-t / .10)); wob = 1 + .055 * np.sin(d.TAU * (21 - 13 * t) * t) * np.clip(t / .04, 0, 1)
    p = d.TAU * np.cumsum(f * wob) / R; put(x, (np.sin(p) + .45 * np.sin(2.76 * p) + .2 * np.sin(5.4 * p) * np.exp(-t / .05)) * np.exp(-t / .24) * (.72 + .28 * np.cos(d.TAU * (16 - 8 * t) * t)) * np.clip(t / .002, 0, 1), 0, .30)
    for a, g in ((.72, 1.), (.90, .55)): put(x, modes(q, .4, (tone(12 + k), tone(12 + k) * 1.51, tone(12 + k) * 2.73), (1, .6, .35), (.085, .05, .025)), a, .20 * g); put(x, thump(q, 210, 140, .018, .1), a, .10 * g)
    return fade(x, .25)
@sound('grind', 1, -14.5, half=True)
def grind(q, n, k):
    """The block pushes itself out: stone on stone from 0, STANDS AT 1.45 s."""
    x = room4(2.0); g = unit(fade(take('duo-grind', .35, 1.95), .08, .12))[:int(1.45 * R)]; put(x, g * np.linspace(.55, 1, len(g)), 0, .62); t = T(1.45); low = shape(shape(q.standard_normal(len(t)), 'low', 120), 'high', 34) * (.6 + .4 * np.sin(d.TAU * 7.3 * t) ** 2) * np.clip(t / .15, 0, 1); put(x, unit(low), 0, .22)
    put(x, thump(q, 92, 44, .09, .5, .04), 1.45, .55); put(x, shape(hit('mine-coal-c', 1, .62, .5), 'low', 900), 1.45, .40); put(x, fade(take('mine-crumbs', 1.5, 2.3, .9), .3, .1), 1.05, .10); return fade(x, .35)
@sound('blockcrack-{k}', 3, -13., half=True)
def block_crack(q, n, k):
    """One deep crack running through the block, a little lower each time."""
    x = room4(1.1); put(x, shape(unit(fade(take('duo-crack', .150, 1.1, (1.08, .95, .84)[k]), .4, .001)), 'high', 40), 0, .62); put(x, shape(hit('mine-coal-b', k, .62, .6), 'low', 1700), 0, .36); put(x, unit(crackle(q, .7, 50, 420, 3000, (.002, .010), .06)), 0, .16); put(x, unit(crackle(q, .6, 14, 700, 3400, (.002, .008), .20, 2.2)), .12, .07); put(x, thump(q, 104 - 8 * k, 48, .08, .5), 0, .34); return fade(x, .4)
@sound('blockfall', 1, -9.3, half=True)
def block_fall(q, n, k):
    """It leans out with a groan, HITS THE FLOOR AT .60 s, breaks; the five pieces lie still at 2.0 s."""
    x = room4(2.9); t = T(.60); groan = shape(shape(q.standard_normal(len(t)), 'low', 260), 'high', 45) * (t / .60) ** 1.6; put(x, unit(groan), 0, .16); put(x, shape(hit('mine-coal-b', 1, .55, .5), 'low', 1300), 0, .26)
    put(x, unit(fade(take('duo-fall', .83, 3.4), .9, .002)), .60, .66); put(x, shape(hit('mine-coal-fall', 0, .72, 1.4), 'low', 2400), .60, .44); put(x, thump(q, 86, 36, .17, 1.1, .06), .60, .62); put(x, modes(q, 1.6, (tone(-10), tone(-7), tone(-5)), (1., .6, .5), (.42, .32, .24), .006), .60, .20)
    for i, a in enumerate((.86, 1.04, 1.27, 1.55, 1.86)): put(x, shape(hit('mine-coal-c', i, .60 + .05 * i, .5), 'low', 1600), a + q.uniform(-.02, .02), (.40, .34, .28, .18, .10)[i]); put(x, thump(q, 120 - 6 * i, 60, .04, .25), a, .20 * .75 ** i)
    return fade(put(x, fade(take('mine-crumbs', 2.4, 4.0, .9), .6, .2), 1.05, .16), .6)
@sound('bigfind', 1, -16.)
def big_find(q, n, k):
    """Light out of the hollow: a small climbing chord that opens on E at .45 s and rings out."""
    x = room4(3.2)
    for s, a, g in ((0, .0, .5), (2, .11, .5), (3, .22, .55), (5, .33, .6), (7, .45, .8), (8, .45, .6), (10, .45, .7)): f = tone(s); put(x, tune.glass(q, f, 1) * .9 + .0, a, .15 * g); put(x, tune.kalimba(q, f, 1), a, .17 * g)
    for s in (-5, 0, 3): put(x, tune.bowed(q, tone(s), 3.2, .42, .22)[:int(2.4 * R)], .40, .085)
    for a in np.sort(q.uniform(.5, 1.9, 13)): put(x, modes(q, .7, (tone(int(q.choice((12, 13, 15, 17, 18)))),), (1,), (.20,), .004), a, .020)
    return fade(x, 1.1)


# ==== what the five do
def box_tune():
    """The music box by itself: the work tune's own melody on steel tines an octave up, broken chords under it. 19.2 s, the same eight chords."""
    l = tune.Layer('box-tune'); q = l.q; at = 0.
    def pin(f, g=1.): return modes(q, 1.7, (f, f * 2.0, f * 6.27, f * 11.), (1., .13, .10, .03), (.50, .28, .045, .014), .0012) * g + .05 * hiss(q, 1.7, 2600, 7000, .004)
    for note, h in tune.TUNE:
        f = tune.hz(note) * 2; l.add(pin(f), at, .80, .004)
        if h >= 1.5: l.add(pin(f * 2), at + h - .5, .26, .004)                                      # a grace of the drum where the tune waits
        at += h
    for bar, c in enumerate(tune.CHORDS):
        a, t, s = tune.TONES[c]; b = bar * 4
        for p, (x, o) in zip((.5, 1.5, 2.5, 3.5), ((a, 4), (s, 4), (t, 4), (s, 4))): l.add(pin(tune.hz(x + str(o))), b + p, .32, .004)
        l.add(pin(tune.hz(a + '5') * 2), b, .22, .004)
    for b in range(64): l.add(modes(q, .05, (3100, 4700), (1, .5), (.004, .003)), b * .5 + .25, .012, .010)      # the clockwork, hardly there
    l.room(.16, .45, 7000); l.write(-28, 22050, 9800)
@sound('box-wind', 1, -21.)
def box_wind(q, n, k):
    """Eight turns of the crank in 1.9 s, each click a little higher and closer."""
    x = room4(2.2); at = 0.
    for i in range(15): f = 1450 * 1.022 ** i; put(x, modes(q, .10, (f, f * 1.62, f * 2.71), (1, .7, .4), (.010, .007, .004), .0004), at, .42 * (.8 + .2 * (i % 2))); put(x, modes(q, .10, (410, 690), (1, .5), (.014, .010)), at, .18); at += .150 - .0035 * i
    put(x, shape(unit(fade(take('duo-wind', .5, 2.4), .2, .05)), 'high', 300), 0, .20); return fade(x, .15)
@sound('box-end', 1, -24.)
def box_end(q, n, k):
    """The spring has run down: three last notes, each later than the one before, and the gears stop at 1.7 s."""
    x = room4(2.3)
    for a, s in ((0., 8), (.42, 7), (1.02, 5)): put(x, modes(q, 1.2, (tone(s) * 2, tone(s) * 4, tone(s) * 12.5), (1., .13, .08), (.38, .2, .03), .0012), a, .34)
    at, step = 0., .055
    while at < 1.7: put(x, modes(q, .05, (2700 - 420 * at, 4100), (1, .4), (.005, .003), .0004), at, .055); at += step; step *= 1.10
    return fade(put(x, modes(q, .12, (820, 1330, 2210), (1, .6, .3), (.016, .010, .006)), 1.72, .20), .4)
@sound('star-switch', 1, -21.)
def star_switch(q, n, k):
    """A brass tap clicks at 0, the flame takes with a breath, two high notes of glass answer."""
    x = room4(1.2); put(x, modes(q, .15, (1720, 2590, 4100), (1, .8, .4), (.016, .011, .006), .0004), 0, .50); t = T(.6); w = shape(shape(q.standard_normal(len(t)), 'low', 1300, .6), 'high', 160) * np.clip(t / .05, 0, 1) * np.exp(-t / .13); put(x, unit(w), .03, .24)
    for a, s in ((.09, 10), (.19, 13)): put(x, tune.glass(q, tone(s), 1)[:int(1. * R)], a, .11)
    return fade(x, .5)
@sound('horn-{k}', 3, -16., half=True)
def horn_call(q, n, k):
    """Out of the big horn: a short fanfare, warm, a little silly, and scratchy with age."""
    x = room4(1.7); rows = (((3, 0., .5), (3, .16, .4), (5, .32, .5), (7, .48, 1.5)), ((5, 0., .5), (3, .18, .5), (5, .36, .5), (8, .54, 1.4)), ((0, 0., .5), (3, .15, .5), (5, .30, .5), (7, .45, .5), (5, .62, 1.3)))[k]
    for s, a, h in rows: y = tune.horn(q, tone(s), h) + .55 * tune.horn(q, tone(s) * .5, h) + .40 * tune.horn(q, tone(s - 2 if s > 2 else s) * 1., h); t = np.arange(len(y)) / R; put(x, y * (1 + .03 * np.sin(d.TAU * 6.2 * t)), a, .30)
    x = shape(shape(x, 'high', 330, .8), 'low', 3100, .8); x = shape(shape(x, 'peak', 880, 1.4, 5.), 'peak', 1750, 1.6, 4.); x = unit(np.tanh(unit(x) * 1.7)); t = T(len(x) / R)[:len(x)]; env = np.clip(t / .03, 0, 1) * np.clip((1.65 - t) / .3, 0, 1); x += unit(shape(shape(q.standard_normal(len(x)), 'low', 4200), 'high', 900)) * .020 * env
    for a in q.uniform(.02, 1.45, 9): put(x, modes(q, .02, (2600, 3900), (1, .5), (.0016, .001), .0002), a, .055)
    return fade(x, .3)
@sound('horse', 1, -28., whole=True, loop=True, half=True)
def horse(q, n, k):
    """One sway there and back, 1.2 s round: the runner rolls, the wood creaks at each end."""
    m = int(1.2 * R) // 4 * 4; x = np.zeros(m); t = np.arange(m) / R; f = np.fft.rfftfreq(m, 1 / R); a = (f > 60) * (f < 700) * np.maximum(f, 40.) ** -.7 * np.exp(1j * q.uniform(0, d.TAU, len(f))); x += .20 * unit(np.fft.irfft(a, m)) * (.25 + .75 * np.sin(d.TAU * t / 1.2) ** 2)
    ends_ = hits('duo-horse', .45, .20) or [.6, 1.9]
    for i, at in enumerate((.02, .62)): y = shape(unit(fade(take('duo-horse', ends_[i % len(ends_)], ends_[i % len(ends_)] + .42, (1., 1.08)[i]), .16, .03)), 'low', 2700); np.add.at(x, (np.arange(len(y)) + int(at * R)) % m, y * (.46, .38)[i]); y = wood(q, (.9, 1.02)[i], .3); np.add.at(x, (np.arange(len(y)) + int((at + .03) * R)) % m, y * .12)
    return x
@sound('shipbell', 1, -16.)
def ship_bell(q, n, k):
    """A double stroke, AT 0 AND .34 s, tuned to B over the pipes' E, so it stands in every chord but one."""
    x = room4(3.6); f = tone(8)
    for a, g in ((0., .85), (.34, 1.)): put(x, modes(q, 3.1, (f * .5, f, f * 1.0022, f * 1.19, f * 1.5, f * 2.0, f * 2.67, f * 4.02), (.42, 1., .55, .30, .34, .48, .22, .10), (1.5, 1.15, 1.0, .62, .50, .42, .20, .08), .0012), a, .30 * g); put(x, shape(hit('duo-shipbell', 0, 1., .10), 'high', 900), a, .16 * g)
    return fade(x, 1.6)


# ==== the slate
def steadiest(name, sec):
    """Where a long take runs most evenly for so many seconds."""
    take(name); x = d.SEEN[name]; k = R // 20; e = np.log(np.array([np.sqrt((x[i:i + k] ** 2).mean()) for i in range(0, len(x) - k, k)]) + 1e-4); n = int(sec * 20); return min(range(4, len(e) - n - 2), key=lambda i: e[i:i + n].std() - .3 * e[i:i + n].mean()) / 20
CHALK_AT = steadiest('duo-chalk', 2.6)
@sound('chalk-line', 1, -33., whole=True, loop=True)
def chalk_line(q, n, k):
    """Soft dry scratching, 2.0 s round, even: raise it and pitch it a little with the speed of the hand."""
    x = around('duo-chalk', CHALK_AT, 2.0, .7, .92); x = ring_filter(x, ('low', 5200, .6), ('high', 380), ('peak', 3300, 1.2, -5.), ('peak', 1150, .9, 3.)); return level(level(x, .05, .95), .02, .5)
@sound('chalk-tap-{k}', 3, -26.)
def chalk_tap(q, n, k): x = room4(.16); put(x, shape(hit('duo-chalktap', k, (1., 1.06, .95)[k], .12), 'low', 5200), 0, .7); return fade(put(x, modes(q, .1, (920 * (1., 1.08, .93)[k], 1530, 2350), (1, .6, .3), (.010, .007, .004)), 0, .24), .06)
@sound('chalk-end', 1, -24.)
def chalk_end(q, n, k):
    """Used up: it crumbles in the hand, bits fall on the ledge."""
    x = room4(.60); put(x, unit(crackle(q, .3, 42, 900, 4200, (.001, .004), .045)), 0, .50); put(x, unit(shape(hiss(q, .2, 900, 4200, .035, .004), 'low', 4200)), 0, .16)
    for a in (.17, .23, .31, .36, .46): put(x, modes(q, .06, (q.uniform(1100, 1900), q.uniform(2300, 3300)), (1, .5), (.006, .004)), a, q.uniform(.08, .18))
    return fade(x, .12)
@sound('rag', 1, -34., whole=True, loop=True, half=True)
def rag(q, n, k): x = level(around('duo-rag', .8, 1.6, .7), .10, .6); return ring_filter(x, ('low', 2600, .6), ('high', 160))


if __name__ == '__main__':
    asked = sys.argv[1:]
    for name, (make, n, k, want, more) in d.MADE.items():
        if not asked or any(a in name for a in asked): d.write(name, make(np.random.default_rng(zlib.crc32(name.encode())), n, k), want, **more)
    if not asked or any(a in 'box-tune' for a in asked): box_tune()
