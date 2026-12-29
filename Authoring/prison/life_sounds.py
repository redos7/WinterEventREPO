"""The sounds of robe, visits and dice, and of the way out: python3.13 Authoring/prison/life_sounds.py [NAME-PART...]   (Blender's Python: it has NumPy)

As dig_sounds.py: each is cut from recorded takes (Authoring/Foley/Takes/life-*.wav and escape-*.wav, ElevenLabs Sound Effects V3 through Unity AI, a record beside
each, and the project's older takes) and gets a body, a ring or a patter made here. The same bytes at every run."""
import pathlib, sys, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import dig_sounds as d
from dig_sounds import R, T, put, shape, fade, take, hit, modes, crackle, thump, hiss, unit, knock
d.MADE.clear(); sound = d.sound


def box(q, size=1., sec=.35):
    """The hollow crate under the dice."""
    return modes(q, sec, [f * size * q.uniform(.97, 1.03) for f in (172, 268, 391, 560)], (1., .75, .45, .2), (.060, .045, .030, .018), .0008)
def ends(x, sec): return fade(x[:int(sec * R)], .08)
def looped(x, sec, over=.12):
    """Closed on itself: what runs past the end comes in again at the start."""
    m, o = int(sec * R), int(over * R); w = np.linspace(0, np.pi / 2, o); y = x[:m].copy(); y[:o] = y[:o] * np.sin(w) + x[m:m + o] * np.cos(w); return y


# ---- dice
@sound('dice-{k}', 6, -17.)
def die_on_wood(q, n, k):
    """One big die lands on the cloth over boards: a round knock, no click."""
    name, at, sec = (('life-dice-roll-b', .016, .10), ('life-dice-roll-a', 1.624, .20), ('life-dice-roll-b', 2.214, .11), ('life-dice-roll-a', 4.604, .18), ('life-dice-roll-b', 7.870, .16), ('life-dice-roll-a', 6.054, .22))[k]
    x = np.zeros(int(.42 * R)); put(x, shape(unit(ends(take(name, at, at + sec + .06, (.92, .88, 1., .94, .90, .97)[k]), sec)), 'low', 5200), 0, .74); put(x, box(q, (1., .93, 1.08, .97, 1.03, .90)[k]), 0, .42)
    return fade(put(x, thump(q, 190, 120, .025, .15), 0, .16), .10)
@sound('dice-soft-{k}', 3, -23.)
def die_rolls_over(q, n, k):
    x = np.zeros(int(.30 * R)); name, at = (('life-dice-roll-a', 1.832), ('life-dice-roll-a', 3.472), ('life-dice-roll-b', 2.482))[k]
    put(x, shape(unit(ends(take(name, at, at + .14, .95), .13)), 'low', 3400), 0, .7); put(x, box(q, 1.15 + .06 * k, .2), 0, .22); return fade(x, .10)
@sound('dice-shake', 1, -22., whole=True, loop=True)
def shake(q, n, k):
    """0.8 s round: three shakes, the dice against tin."""
    x = looped(unit(take('life-dice-shake', 3.30, 4.60)), .8); m = len(x)
    for a in (0., .131, .267, .402, .535, .668): y = modes(q, .16, [f * q.uniform(.99, 1.01) for f in (905, 1480, 2390, 3310)], (.7, 1., .6, .3), (.030, .024, .016, .010)); np.add.at(x, (np.arange(len(y)) + int((a + q.uniform(-.008, .008)) * R)) % m, y * q.uniform(.10, .17))
    return shape(np.tile(x, 3), 'low', 6500)[m:2 * m]
@sound('dice-cup', 1, -17.)
def cup_down(q, n, k):
    x = np.zeros(int(.5 * R)); put(x, shape(hit('life-cup', 2, 1.05, .45), 'low', 3000), 0, .70); put(x, modes(q, .3, (905, 1480, 2390), (.6, .8, .3), (.05, .04, .02)), 0, .10); return fade(put(x, box(q, .92), 0, .30), .15)

# ---- the hatch, the gingerbread
@sound('hatch-{k}', 2, -18.)
def mug_through(q, n, k):
    """A full mug is pushed over the boards of the shelf and stands."""
    x = np.zeros(int(.75 * R)); a, b = ((.13, .62), (4.93, 5.42))[k]; put(x, fade(shape(take('life-slide', a, b + .1), 'high', 110), .14, .03), 0, .60)
    put(x, shape(hit('life-tea', (1, 2)[k], 1., .42), 'high', 90), .40, .55); put(x, modes(q, .3, (1240, 2085, 3170), (.7, .5, .25), (.055, .040, .020)), .40, .07); return fade(x, .14)
@sound('hatch-tea-{k}', 3, -19.)
def mug_set(q, n, k): x = np.zeros(int(.55 * R)); put(x, shape(hit('life-tea', (1, 2, 4)[k], (1., .97, 1.04)[k], .5), 'high', 80), 0, .8); return fade(put(x, modes(q, .3, (1190 + 60 * k, 2050, 3120), (.7, .5, .25), (.06, .04, .02)), .015, .07), .12)
@sound('bite-{k}', 3, -18.)
def bitten(q, n, k):
    x = np.zeros(int(.42 * R)); put(x, unit(fade(take('bite', .135, .56, (1., .90, 1.10)[k]), .12)), 0, .75); return fade(put(x, unit(crackle(q, .3, 26, 900, 3600, (.002, .007), .05)), .01, .16), .1)

# ---- the robe
def dust(q, sec=.55):
    """A soft round puff, as when a carpet is beaten once."""
    t = T(sec); return unit(shape(shape(q.standard_normal(len(t)), 'low', 1500, .6), 'high', 170)) * np.clip(t / .022, 0, 1) * np.exp(-t / .095) + .55 * thump(q, 128, 74, .060, sec, .04)
@sound('robe-{k}', 2, -15.5)
def robe_on(q, n, k):
    """Thrown over the head, tugged down, and at .42 s the puff of dust out of it."""
    x = np.zeros(int(1.0 * R)); a = (.33, 3.55)[k]; put(x, unit(fade(take('life-robe-on', a - .02, a + .50, (.95, .88)[k]), .14, .01)), 0, .70); put(x, shape(unit(fade(take('life-robe-off', (.28, 2.22)[k], (.74, 2.68)[k], .85), .15, .03)), 'low', 2600), .12, .34)
    put(x, dust(q), .42, .52); return fade(x, .25)
@sound('robe-off', 1, -15.5)
def robe_off(q, n, k): x = np.zeros(int(.75 * R)); put(x, unit(fade(take('life-robe-off', 4.41, 4.95, 1.05), .14, .008)), 0, .8); return fade(put(x, dust(q, .4), .20, .22), .2)
@sound('cloth-{k}', 6, -27.)
def cloth(q, n, k):
    """One step in heavy wool: for the robe on the move, very soft."""
    at = STEPS[k]; x = fade(take('life-cloth', at, at + .46, (1., .94, 1.05, .97, .90, 1.02)[k]), .20, .06); return shape(shape(unit(x), 'low', 3200), 'high', 160)
def quiet_steps():
    """The six clearest swells of the long rustling take."""
    take('life-cloth'); x = shape(d.SEEN['life-cloth'], 'high', 200); k = R // 50; e = np.array([np.sqrt((x[i:i + k] ** 2).mean()) for i in range(0, len(x) - k, k)]); e = np.convolve(e, np.ones(5) / 5, 'same'); out = []
    for i in np.argsort(-e):
        if all(abs(i - j) > 32 for j in out) and 12 < i < len(e) - 30: out.append(i)
        if len(out) == 6: break
    return sorted(max(0, i / 50 - .16) for i in out)
STEPS = quiet_steps()

# ---- the door of the guests
@sound('visit-door', 1, -15.)
def door(q, n, k):
    """Latch and hinge at 0, shut at .78 s."""
    x = np.zeros(int(1.45 * R)); put(x, unit(fade(take('life-door', .86, 1.42, 1.1), .16, .004)), 0, .50); put(x, unit(fade(take('life-door', 6.75, 7.70, 1.05), .30, .002)), .78, .80); return fade(put(x, thump(q, 105, 58, .07, .4), .78, .22), .25)


# ==== the way out
def soil(q, sec, count, tau=.07, lo=260, hi=1500): return unit(shape(crackle(q, sec, count, lo, hi, (.002, .008), tau, 2.2), 'low', 2600))
@sound('scoop-{k}', 6, -21.)
def scoop(q, n, k):
    """A spoon goes into cold crumbly earth: soft, round, a little crunch, then the spoonful lifts. Nothing in it rings."""
    x = np.zeros(int(.56 * R)); name, at, sp = (('escape-scoop-b', .29, .84), ('escape-scoop-b', 1.01, .80), ('escape-scoop-b', 2.72, .88), ('escape-scoop-b', 3.38, .78), ('escape-scoop-b', 3.99, .86), ('escape-scoop-a', .17, .76))[k]
    body = shape(shape(unit(fade(take(name, at, at + .33, sp), .12, .006)), 'low', 2900, .6), 'peak', 520, .8, 4.); put(x, body, 0, .62); put(x, shape(body, 'low', 420), 0, .75)
    t = T(.30); push = unit(shape(shape(q.standard_normal(len(t)), 'low', 620, .6), 'high', 110)) * np.sin(np.pi * np.clip(t / .26, 0, 1)) ** 1.3; put(x, push, 0, .24)
    put(x, thump(q, q.uniform(104, 122), q.uniform(70, 80), .055, .3, .04) * np.clip(T(.3) / .012, 0, 1), .01, .30); put(x, soil(q, .3, 22), .16 + q.uniform(0, .04), .13); return fade(shape(x, 'low', 3600), .16)
@sound('toss-{k}', 4, -23.)
def toss(q, n, k):
    x = np.zeros(int(.60 * R)); at = (1.27, 2.65, 3.92, 4.54)[k]; put(x, shape(unit(fade(take('escape-toss', at, at + .36, (.92, .86, .95, .84)[k]), .14, .004)), 'low', 3000), 0, .70)
    put(x, shape(unit(fade(take('escape-toss', at + .02, at + .34, .6), .16, .01)), 'low', 900), .01, .34); return fade(put(x, soil(q, .45, 26, .13, 300, 1900), .06, .16), .2)
@sound('burst', 1, -9.5)
def burst(q, n, k):
    """THE moment: they push from below for a breath, at .12 s the whole drift goes up, and from .9 s on it comes down again."""
    x = np.zeros(int(3.1 * R)); t = T(3.1); creak_ = shape(shape(q.standard_normal(int(.14 * R)), 'low', 900), 'high', 150) * np.linspace(0, 1, int(.14 * R)) ** 2; put(x, unit(creak_), 0, .10)
    put(x, unit(fade(take('escape-burst-b', .14, 3.2), .8, .002)), .115, .62); put(x, shape(unit(fade(take('escape-burst-a', 1.06, 3.5, .95), .6, .02)), 'high', 160), .12, .55); put(x, thump(q, 92, 38, .20, 1.1, .07), .12, .55)
    rise = shape(shape(q.standard_normal(len(t)), 'low', 2600, .6), 'high', 260); env = np.clip((t - .12) / .05, 0, 1) * np.exp(-np.clip(t - .17, 0, 9) / .33); put(x, unit(rise) * env, 0, .30)
    for a in np.sort(q.uniform(.85, 2.5, 17)): g = q.uniform(.3, 1.) * np.exp(-(a - .85) / 1.1); put(x, shape(shape(q.standard_normal(int(.16 * R)), 'low', 620 * q.uniform(.7, 1.4), .6), 'high', 90) * np.exp(-T(.16) / .035) * np.clip(T(.16) / .004, 0, 1), a, .030 * g); put(x, thump(q, q.uniform(95, 150), 62, .030, .2), a, .11 * g)      # lumps on deep snow
    dust_ = shape(shape(q.standard_normal(len(t)), 'low', 5200), 'high', 1500) * np.clip((t - .7) / .5, 0, 1) * np.exp(-np.clip(t - 1.2, 0, 9) / .62); return fade(put(x, unit(dust_), 0, .055), .7)
@sound('alarm', 1, -12.)
def alarm(q, n, k):
    """The estate's big bell rung in haste, nine strokes, the last one left to ring. The recorded bronze, tuned to the E of the pipes, over its own octave below."""
    x = np.zeros(int(7.2 * R)); up, low = d.E / 266.2, d.E / 532.4; a = 0.
    for i in range(9):
        g = (1., .80, .93, .78, .95, .80, .92, .84, 1.)[i]; one = unit(take('bronze', .045, 4.6, up * q.uniform(.9985, 1.0015))); two = unit(take('bronze', .045, 4.6, low)); sec = 1.5 if i < 8 else 2.6
        put(x, fade(one, 1.2), a, .62 * g); put(x, fade(two[:int(5 * R)], 2.), a, .40 * g); put(x, modes(q, .25, (d.E * 4.02, d.E * 5.43, d.E * 7.1), (.7, .5, .3), (.09, .06, .03)), a, .10 * g); a += .56 + q.uniform(-.012, .012) + (.03 if i == 7 else 0)
    return fade(x[:int(7.2 * R)], 1.6)

@sound('tug-{k}', 3, -16., half=True)
def tug(q, n, k):
    x = np.zeros(int(.88 * R) // 4 * 4); a, b = ((.05, .74), (3.09, 3.92), (5.99, 6.80))[k]; put(x, fade(take('escape-stone', a, b, (.95, 1., .92)[k]), .15, .01), 0, .8); put(x, thump(q, 88, 56, .07, .4), .03, .18); return fade(put(x, unit(crackle(q, .4, 14, 500, 2400, (.002, .008), .12, 2.2)), .30, .09), .2)
@sound('stoneout', 1, -13., half=True)
def stone_out(q, n, k):
    """Drags free from 0, STANDS ON THE FLOOR AT .72 s."""
    x = np.zeros(int(1.5 * R) // 4 * 4); m = int(.72 * R); g = fade(take('escape-stoneout', 3.1, 3.95), .10, .05)[:m]; put(x, unit(g) * np.linspace(.45, 1, len(g)), 0, .50); put(x, unit(fade(take('escape-stone', 3.12, 3.80, .82), .2, .02)), .02, .40)
    put(x, thump(q, 96, 44, .095, .6, .04), .72, .72); put(x, shape(hit('mine-coal-c', 2, .66, .6), 'low', 1100), .72, .48); put(x, soil(q, .5, 34, .14, 280, 2000), .76, .16); return fade(x, .35)
@sound('board', 1, -13.)
def board_on(q, n, k):
    """Planks slapped over the hole at 0, three blows of a hammer at .45, .83 and 1.21 s, the last one drives it home."""
    x = np.zeros(int(1.75 * R)); put(x, shape(hit('escape-board', 5, .72, .4), 'low', 2600), 0, .55); put(x, modes(q, .4, (138, 221, 347, 498), (1., .8, .5, .25), (.07, .055, .035, .02)), 0, .40)
    for i, a in enumerate((.45, .83, 1.21)): put(x, hit('escape-board', (1, 2, 4)[i], (1., 1.05, .92)[i], .34), a, (.72, .74, .90)[i]); put(x, thump(q, 150, 92, .04, .25), a, .24); put(x, modes(q, .2, (2210 * 1.06 ** i, 3480 * 1.06 ** i), (.6, .3), (.030, .018)), a, .06)
    return fade(x, .25)
@sound('through', 1, -14.5, half=True)
def through(q, n, k):
    """The last crust gives way at 0, falls in till .8, and the cold wind comes."""
    x = np.zeros(int(1.9 * R) // 4 * 4); put(x, unit(fade(take('escape-through', .28, 2.4, 1.1), .7, .004)), 0, .75); put(x, thump(q, 105, 58, .09, .5), .02, .26); put(x, soil(q, .9, 60, .22, 240, 1800), .02, .20)
    t = T(1.9); w = shape(shape(q.standard_normal(len(t)), 'band', 430, 1.6), 'high', 140) * np.clip((t - .30) / .55, 0, 1) ** 1.5 * np.clip((1.9 - t) / .7, 0, 1); return fade(put(x, unit(w), 0, .20), .5)
def around(name, a, sec, over=1.2): return looped(unit(take(name, a, a + sec + over + .05)), sec, over)
@sound('draught', 1, -34., whole=True, loop=True, half=True)
def draught(q, n, k): x = around('escape-draught', .3, 6.); m = len(x) // 4 * 4; return shape(np.tile(x[:m], 3), 'low', 3200)[m:2 * m]
@sound('under', 1, -33., whole=True, loop=True, half=True)
def under(q, n, k): x = around('escape-under', .4, 8.); m = len(x) // 4 * 4; return shape(np.tile(x[:m], 3), 'low', 2200)[m:2 * m]
@sound('whistle-{k}', 2, -14.)
def whistle(q, n, k):
    a, b = ((.05, 1.02), (2.36, 3.36))[k]; x = np.zeros(int(.95 * R)); put(x, fade(take('escape-whistle', a, b, (1.10, 1.16)[k]), .10, .006), 0, .8); return fade(shape(x, 'low', 5200), .08)

# ---- the glass bauble on its chain
@sound('bauble-{k}', 5, -30.)
def bauble(q, n, k):
    """Thin glass hops after him over stone and a link of the chain ticks: very soft."""
    x = np.zeros(int(.34 * R)); f = 2350 * (1., 1.09, .94, 1.16, 1.03)[k]; put(x, modes(q, .3, (f, f * 1.53, f * 2.31, f * 3.02), (1., .55, .30, .12), (.060, .040, .022, .012), .0008), 0, .6); put(x, modes(q, .2, (f * 1.004, f * 1.535), (1, .5), (.035, .025)), q.uniform(.055, .095), .26)
    return fade(put(x, shape(modes(q, .12, (1130, 1790, 2950), (.6, .8, .3), (.012, .009, .006)), 'high', 700), q.uniform(.0, .02), .28), .12)


if __name__ == '__main__':
    asked = sys.argv[1:]
    for name, (make, n, k, want, more) in d.MADE.items():
        if not asked or any(a in name for a in asked): d.write(name, make(np.random.default_rng(zlib.crc32(name.encode())), n, k), want, **more)
