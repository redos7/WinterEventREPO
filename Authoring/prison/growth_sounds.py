"""The sounds of what one grows into in the mine: python3.13 Authoring/prison/growth_sounds.py [NAME-PART...]   (Blender's Python: it has NumPy)
All made here out of tones, in the scale of the work tune (E major); nothing recorded, nothing bought. The same bytes at every run."""
import pathlib, sys, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import dig_sounds as d
from dig_sounds import R, T, TAU, tone, put, shape, fade, modes, hiss
d.MADE.clear(); sound = d.sound


# ---- the canary: small whistles between E7 and E8, where canaries sing
def whistle(q, f0, f1, sec, bend=0., flutter=0.):
    """One note, gliding from f0 to f1 (`bend`: over a hill), a little breath in it; `flutter`: beaten so many times a second."""
    t = T(sec); u = t / sec; f = f0 * (f1 / f0) ** u * (1 + bend * np.sin(np.pi * u)); p = TAU * np.cumsum(f) / R; a = np.clip(np.minimum(u / .16, (1 - u) / .30), 0, 1) ** .8
    if flutter: a = a * (.30 + .70 * np.clip(np.sin(TAU * flutter * t), 0, 1) ** .7)
    return (np.sin(p) + .11 * np.sin(2 * p + .4) + .035 * np.sin(3 * p)) * a + .012 * shape(shape(q.standard_normal(len(t)), 'high', 3000), 'low', 9000) * a
def sung(q, *notes):
    """Notes as (pause before, from step, to step, seconds, loud, more)."""
    x = np.zeros(int(2.6 * R)); at = .01
    for rest, a, b, sec, loud, *more in notes: at += rest; put(x, whistle(q, tone(a), tone(b), sec, **(more[0] if more else {})), at, loud); at += sec
    x = x[:int((at + .20) * R)]; near = x.copy()
    for gap, g in ((.031, .10), (.047, .07), (.083, .04)): put(x, near, gap, g)                              # the bars of the cage and the rock behind it
    return fade(x, .10)
@sound('canary-{k}', 6, -25.)
def canary(q, n, k):
    chip = dict(bend=.05); roll = lambda r: dict(flutter=r)
    return (lambda: sung(q, (0, 15, 17, .070, .7, chip), (.045, 15, 17, .070, .8, chip), (.045, 15, 18, .075, .9, chip), (.05, 18, 16, .16, 1.)),
            lambda: sung(q, (0, 17, 17, .07, .6), (.03, 18, 16, .62, 1., roll(27)), (.05, 15, 15, .11, .7)),
            lambda: sung(q, (0, 16, 18, .20, .9), (.09, 18, 15, .24, 1.)),
            lambda: sung(q, *[(.030, (17, 19)[i % 2], (16, 18)[i % 2], .048, .55 + .05 * i, chip) for i in range(9)], (.06, 18, 20, .13, 1.)),
            lambda: sung(q, (0, 18, 17, .055, .9, chip), (.12, 18, 17, .055, .8, chip)),
            lambda: sung(q, (0, 15, 16, .10, .7), (.04, 16, 16, .34, .8, roll(19)), (.03, 17, 17, .34, .95, roll(24)), (.04, 20, 18, .15, 1.)))[k]()


# ---- bells
@sound('charm-ring', 1, -13.5)
def charm_ring(q, n, k):
    """The echo bell's own clear ring, the one that wants an answer: E6 and its octave, a slow shimmer, a hard bright beginning so that one can strike on it."""
    f = tone(10); x = modes(q, 1.5, (f, f * 1.0035, f * 2., f * 2.007, f * 3.01, f * 4.17, f * .5), (1, .62, .50, .30, .24, .12, .12), (.46, .52, .28, .24, .12, .05, .30), .0008, 0.)
    return fade(put(x, hiss(q, .02, 4000, 11000, .003), 0, .16), .5)
@sound('charm-tick', 1, -27.)
def charm_tick(q, n, k):
    """The same bell held in a hand: the step before the ring."""
    f = tone(10); return fade(modes(q, .16, (f, f * 2.), (1, .3), (.022, .012), .0008, 0.), .06)
@sound('cart-bell-{k}', 3, -20.)
def cart_bell(q, n, k):
    """A brass hand bell under the cart's rim, struck by its clapper twice as the cart sways round the bend."""
    f = tone(5) * (1., 1.003, .997)[k]; x = np.zeros(int(1.9 * R))
    for at, g in ((0, 1.), ((.21, .17, .24)[k], .62)): put(x, modes(q, 1.6, (f, f * 1.004, f * 2.01, f * 2.52, f * 3.74, f * 5.1), (.8, .5, 1., .30, .34, .12), (.50, .55, .36, .20, .10, .04), .0006), at, g); put(x, hiss(q, .02, 2500, 7000, .004), at, .10 * g)
    return fade(x, .5)


if __name__ == '__main__':
    asked = sys.argv[1:]
    for name, (make, n, k, want, more) in d.MADE.items():
        if not asked or any(a in name for a in asked): d.write(name, make(np.random.default_rng(zlib.crc32(name.encode())), n, k), want, **more)
