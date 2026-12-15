"""Render the small, close-up sounds of the market cat. Run from the checkout."""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, resample_poly, sosfilt

AUDIO = Path('Audio')
RATE = 44100
rng = np.random.default_rng(814)


def time(length):
    return np.arange(round(length * RATE)) / RATE


def write(name, samples, peak=.67):
    fade = np.linspace(0, 1, round(.005 * RATE)) ** 2
    samples[:len(fade)] *= fade
    samples[-len(fade):] *= fade[::-1]
    samples *= peak * 32767 / np.abs(samples).max()
    wavfile.write(AUDIO / f'stall-cat-{name}.wav', RATE, np.rint(samples).astype('<i2'))


def air(t, low, high):
    band = butter(2, [low, high], 'bandpass', fs=RATE, output='sos')
    n = sosfilt(band, rng.normal(size=len(t)))
    return n / n.std()


def pads(snow, take, speed):
    # Use the venue's actual surfaces. Keep just the first contact, with softer
    # attack, less sub-bass, and a little airy scuff from the fur between toes.
    material = 'snow' if snow else 'wood'
    sr, raw = wavfile.read(AUDIO / f'{material}-{take:02d}.wav')
    assert sr == RATE and raw.ndim == 1
    raw = resample_poly(raw.astype(float), 100, speed)
    t = time(.16 if snow else .125)
    start = max(0, np.argmax(abs(raw) > abs(raw).max() * .16) - 250)
    x = raw[start:start + len(t)]
    filtered = butter(2, [105, 3200 if snow else 1850], 'bandpass', fs=RATE, output='sos')
    x = sosfilt(filtered, x)
    x = x / abs(x).max() * np.exp(-t * (14 if snow else 20))
    scuff = air(t, 490, 2900) * np.exp(-((t-.046)/.032)**2)
    # A rounded, low pad impact leads a quieter, slightly longer surface sound.
    pad = np.sin(2*np.pi*(205-400*t)*t) * np.exp(-((t-.021)/.013)**2)
    return .66*x + .42*pad + (.059 if snow else .024)*scuff


def charm():
    # Two contacts in a small slotted brass bell. Non-harmonic modes, with
    # different ring times so it stays distinct from the shop's large handbell.
    t = time(.54)
    bell = np.zeros_like(t)
    for delay, strength in [(0, .67), (.062, 1)]:
        u = np.maximum(0, t - delay)
        env = strength * (1 - np.exp(-1100*u))
        bell += env * .15 * air(t, 2300, 8400) * np.exp(-325*u)
        for f, a, decay in [(2024, .6, 14), (2051, .26, 13), (3547, .38, 21),
                            (5128, .12, 27), (6871, .1, 31)]:
            bell += env * a * np.sin(2*np.pi*f*u) * np.exp(-decay*u)
    return bell


def land(snow):
    pair = np.zeros_like(time(.34))
    for delay, strength in [(0, 1), (.035, .49), (.083, .7), (.109, .38)]:
        contact = pads(snow, int(rng.choice([1, 3, 4])), int(rng.integers(117, 140)))
        i = round(delay * RATE)
        pair[i:i+len(contact)] += strength * contact
    t = time(.34)
    if snow:
        pair += .048 * air(t, 2400, 6700) * np.exp(-((t-.113)/.063)**2)
    return pair + .21 * np.sin(2*np.pi*(142-201*t)*t) * np.exp(-25*t)


if __name__ == '__main__':
    for snow, name in [(True, 'snow'), (False, 'wood')]:
        write(name+'1', pads(snow, 1, 159), .26 if snow else .33)
        write(name+'2', pads(snow, 4, 149), .24 if snow else .30)
        write('land-'+name, land(snow), .45 if snow else .55)
    write('charm', charm(), .46)
    t = time(.4)
    write('brush', air(t, 570, 4200) * (.25+np.sin(49*t)**2) *
          np.exp(-((t-.155)/.086)**2), .45)
