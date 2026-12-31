"""The sounds of the treats, made from noise and small resonances; no recording of anybody's. usage: python3 sounds.py [out dir] ; writes Audio/goods_*.wav
(16 bit, one channel). Each is built the way the thing itself sounds: many tiny events (cells that tear, crumbs that break) under one hand's movement."""
import sys, wave
from pathlib import Path
import numpy as np
from scipy import signal
RATE = 44100
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / 'Audio'
rng = np.random.default_rng(31)
n_ = lambda s: int(s * RATE)
noise = lambda s: rng.standard_normal(n_(s))
def band(x, low, high, order=2): return signal.sosfilt(signal.butter(order, [max(20, low), min(high, RATE * .48)], 'band', fs=RATE, output='sos'), x)
def below(x, f, order=2): return signal.sosfilt(signal.butter(order, f, 'low', fs=RATE, output='sos'), x)
def ring(freqs, decays, amps, s):
    t = np.arange(n_(s)) / RATE
    return sum(a * np.exp(-t / d) * np.sin(2 * np.pi * f * t + rng.uniform(0, .6)) for f, d, a in zip(freqs, decays, amps))
def hump(s, up, down=None):
    t = np.linspace(0, 1, n_(s)); down = down or up
    return np.clip(t / up, 0, 1) ** .8 * np.clip((1 - t) / down, 0, 1) ** 1.4
def lay(total, bits):
    out = np.zeros(n_(total))
    for at, x, g in bits:
        i = n_(at); x = x[:max(0, len(out) - i)]; out[i:i + len(x)] += x * g
    return out
def grain(low, high, s): x = band(noise(s + .004), low, high)[:n_(s)]; return x / (np.abs(x).max() + 1e-9) * np.exp(-np.arange(len(x)) / (len(x) * .22))
def room(x, wet=.10, s=.16):
    """A little of the place, so that it does not sit in the ear."""
    tail = band(noise(s), 300, 5200) * np.exp(-np.arange(n_(s)) / n_(s * .28)); tail /= np.sqrt((tail ** 2).sum()); y = np.concatenate([x, np.zeros(len(tail))]); w = signal.fftconvolve(x, tail); y[:len(w)] += wet * w; return y
def save(name, x, peak=.82, fade=.006, loop=False):
    x = x - x.mean(); x = np.tanh(x / (np.abs(x).max() + 1e-9) * 1.25)
    if not loop: k = n_(fade); x[:n_(.0006)] *= np.linspace(0, 1, n_(.0006)); x[-k:] *= np.linspace(1, 0, k)
    x = x / np.abs(x).max() * peak; OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / f'goods_{name}.wav'), 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes((x * 32767).astype('<i2').tobytes())
    f, p = signal.welch(x, RATE, nperseg=2048); print(f'{name:9} {len(x) / RATE:5.2f} s  rms {20 * np.log10(np.sqrt((x ** 2).mean())):6.1f} dB  centre {(f * p).sum() / p.sum():6.0f} Hz')

def peel():
    # A wet tear that starts and stops with the hand; cells popping in it by the hundred; low leathery creak below.
    s = 2.75; t = np.arange(n_(s)) / RATE; turns = 3.6 * 4; work = np.clip(np.sin(np.clip(t / 2.8, 0, 1) ** 1.05 * turns * np.pi) * .5 + .55, 0, 1) ** 1.6 * np.clip(t / .12, 0, 1) * np.clip((s - t) / .25, 0, 1)
    bits = [(at, grain(900, 7000, rng.uniform(.002, .009)), rng.uniform(.2, 1) ** 2 * work[n_(at)]) for at in np.sort(rng.uniform(.03, s - .05, 900))]
    tear = band(noise(s), 1500, 6500) * work ** 2 * .16 * (1 + .6 * below(noise(s), 35) * 9); creak = band(noise(s), 160, 620) * work * .30
    save('peel', room(lay(s, bits) * .8 + tear + creak, .08))
def segment(): save('segment', room(lay(.24, [(.0, grain(500, 3000, .03), .6), (.03, grain(1200, 6500, .02), .8)] + [(at, grain(1500, 8000, .004), rng.uniform(.2, .8)) for at in rng.uniform(.02, .14, 26)]), .08))
def juicy():
    # Teeth into a segment: a soft thud, sacs that burst one after the other, a sip of air.
    wet = [(at, ring([rng.uniform(420, 1500)], [rng.uniform(.004, .013)], [1], .05), rng.uniform(.15, .7)) for at in rng.exponential(.055, 34) + .012]; suck = band(noise(.2), 900, 3200) * hump(.2, .5) * .18
    save('juicy', room(lay(.42, [(0, below(noise(.07), 300) * hump(.07, .1) * 5, .8), (.006, grain(700, 4200, .045), .8), (.17, suck, 1)] + wet), .07))
def splat():
    drops = [(at, ring([rng.uniform(500, 2300)], [rng.uniform(.004, .012)], [1], .04), rng.uniform(.08, .42)) for at in .06 + rng.exponential(.16, 46) if at < .8]
    body = below(noise(.16), 240) * np.exp(-np.arange(n_(.16)) / n_(.028)) * 7; slap = band(noise(.12), 500, 5200) * np.exp(-np.arange(n_(.12)) / n_(.022))
    save('splat', room(lay(.95, [(0, body, 1), (.002, slap, 1.3), (.02, band(noise(.22), 900, 3600) * hump(.22, .1), .35)] + drops), .13, .24))
def crack():
    # The wafer bends, then snaps: one hard break with its own small resonance, and chips.
    snap = ring([1750, 2900, 4300, 6100], [.010, .008, .006, .004], [1, .8, .6, .4], .06) + band(noise(.06), 1800, 11000) * np.exp(-np.arange(n_(.06)) / n_(.006)) * 1.6
    chips = [(.342 + at, grain(2200, 11000, rng.uniform(.002, .006)), rng.uniform(.1, .55)) for at in rng.exponential(.06, 40)]; strain = [(at, grain(2500, 9000, .0025), rng.uniform(.04, .16)) for at in rng.uniform(.08, .335, 16)]
    x = lay(.78, [(.340, snap, 1.2), (.352, snap * .5, .6)] + chips + strain); save('crack', room(x[n_(.30):], .10))
def slip():
    s = 1.05; t = np.linspace(0, 1, n_(s)); rough = below(noise(s), 26) * 14; x = band(noise(s), 2600, 9500) * (hump(s, .12, .6) * (.55 + np.clip(rough, -.5, 1.2)) * .5)
    save('slip', room(x + lay(s, [(at, grain(3000, 12000, .003), rng.uniform(.1, .6) * (1 - at / s)) for at in rng.uniform(.0, s - .02, 70)]) * .6, .06))
def crunch():
    s = .52; steps = lay(s, [(at, grain(rng.uniform(900, 2400), rng.uniform(5000, 11000), rng.uniform(.003, .012)), rng.uniform(.25, 1) * np.exp(-at / .17)) for at in np.sort(np.concatenate([rng.uniform(0, .10, 36), rng.uniform(.16, .30, 26), rng.uniform(.33, .48, 14)]))])
    save('crunch', room(steps + band(noise(s), 250, 900) * np.exp(-np.arange(n_(s)) / n_(.05)) * .5, .07))
def lick():
    s = .55; t = np.linspace(0, 1, n_(s)); smooth = band(noise(s), 700, 2600) * hump(s, .35, .5) * .4; ticks = lay(s, [(at, ring([rng.uniform(600, 1700)], [.006], [1], .03), rng.uniform(.05, .35)) for at in rng.uniform(.10, .42, 18)])
    pop = lay(s, [(.46, ring([820, 1450], [.012, .007], [1, .5], .05), .8)]); save('lick', room(smooth + ticks + pop, .05))
def whistle():
    # A breath across the edge of the sugar: nearly a pure note, breath in it, no seam where it repeats.
    s = 1.6; k = n_(s); t = np.arange(k) / RATE; f = round(1320 * s) / s; slow = lambda r, p: np.sin(2 * np.pi * r / s * t + p)
    tone = np.sin(2 * np.pi * f * t + .35 * slow(8, 0)) * (1 + .10 * slow(3, 1)) + .16 * np.sin(2 * np.pi * 2 * f * t + 1) + .05 * np.sin(2 * np.pi * 3 * f * t)
    spec = np.fft.rfft(rng.standard_normal(k)); fr = np.fft.rfftfreq(k, 1 / RATE); breath = np.fft.irfft(spec * (np.exp(-((fr - f) / 260) ** 2) + .16 * np.exp(-((fr - 3600) / 1900) ** 2)), k); save('whistle', tone + breath / breath.std() * .16, .7, loop=True)
def shatter():
    glass = [(at, ring([rng.uniform(2600, 8200), rng.uniform(4200, 11000)], [rng.uniform(.004, .016)] * 2, [1, .6], .07), rng.uniform(.1, .8) * np.exp(-at / .22)) for at in np.concatenate([rng.uniform(0, .07, 22), rng.uniform(.14, .26, 18), rng.uniform(.30, .5, 12)])]
    save('shatter', room(lay(.7, glass + [(0, grain(1200, 9000, .03), 1.1), (.15, grain(1500, 9000, .02), .7)]), .08))
def tick(): save('tick', room(lay(.22, [(0, ring([1900, 3150, 4700], [.009, .006, .004], [1, .6, .3], .05), 1), (.085, ring([2050, 3300], [.007, .004], [1, .5], .04), .45), (.14, ring([2000], [.005], [1], .03), .2)]), .12))
def drop(): save('drop', room(lay(.30, [(0, below(noise(.08), 420) * np.exp(-np.arange(n_(.08)) / n_(.014)) * 5, 1), (.004, grain(500, 3500, .03), .7), (.09, grain(700, 4200, .03), .35)]), .12))
def snap(): save('snap', room(lay(.2, [(0, ring([1250, 2300, 3700], [.008, .006, .004], [1, .7, .5], .05), 1), (0, grain(1500, 9500, .012), 1), (.03, grain(2500, 9000, .006), .4)]), .08))
def knock(name, f): save(name, room(ring([f, f * 1.87, f * 3.02, f * 4.4], [.016, .010, .006, .004], [1, .55, .32, .18], .10) + lay(.10, [(0, grain(1500, 7000, .004), .5)]), .10))
def rustle(): save('rustle', room(lay(.45, [(at, grain(1800, 10000, rng.uniform(.002, .010)), rng.uniform(.1, .9) * np.sin(np.pi * at / .42) ** .6) for at in rng.uniform(.005, .40, 120)]), .06))
def pop(): save('pop', room(lay(.16, [(0, ring([rng.uniform(900, 1300), 2900], [.006, .003], [1, .5], .04), 1), (0, grain(2000, 11000, .005), .9), (.028, grain(3000, 11000, .003), .35), (.061, grain(3000, 11000, .003), .2)]), .10))
def nut():
    shell = ring([1050, 1980, 3300, 5200], [.012, .009, .006, .004], [1, .8, .6, .3], .07); save('nut', room(lay(.46, [(0, shell, 1), (0, grain(1200, 9000, .010), 1), (.055, shell, .55), (.058, grain(1500, 9000, .008), .6)] + [(at, grain(2000, 9000, .005), rng.uniform(.08, .4)) for at in rng.uniform(.07, .36, 24)]), .09))
def soft(): save('soft', room(lay(.34, [(0, below(noise(.09), 420) * hump(.09, .2) * 5, .9), (.01, band(noise(.12), 500, 2600) * hump(.12, .2), .6)] + [(at, grain(700, 3200, .008), rng.uniform(.1, .4)) for at in rng.uniform(.02, .26, 16)]), .06))
def throw(): s = .36; t = np.linspace(0, 1, n_(s)); x = noise(s); save('throw', sum(band(x, f, f * 1.7) * np.exp(-((t - c) / .16) ** 2) for f, c in ((380, .30), (620, .42), (900, .50), (640, .64))))
if __name__ == '__main__':
    for f in (peel, segment, juicy, splat, crack, slip, crunch, lick, whistle, shatter, tick, drop, snap, rustle, pop, nut, soft, throw): f()
    knock('knock', 760); knock('knock2', 930)
