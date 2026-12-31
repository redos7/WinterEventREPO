"""The sounds of the guiding star and the call: the hand bell, the chime when one is there, the glitter of the star on its way.
Everything is reckoned here (modes of a small brass bell, of glass), nothing is recorded. Needs numpy.

    python3 Authoring/GuideStar/sounds.py

The blows of the bell stand at the moments of GuideBell.Blows (Mod/GuideLook.cs): the clapper is seen to strike when it is heard."""
from pathlib import Path
import wave
import numpy as np

OUT = Path(__file__).resolve().parents[2] / "Audio"
RATE = 32000
BLOWS = (.38, .54, .70, .86, 1.02, 1.18, 1.36)
rng = np.random.default_rng(2027)


def write(name, x, peak):
    x = x * (peak / np.abs(x).max()); fade = int(.03 * RATE); x[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(str(OUT / f"foley-{name}.wav"), "wb") as w:
        w.setparams((1, 2, RATE, 0, "NONE", "")); w.writeframes(np.round(x * 32767).astype("<i2").tobytes())
    y = x[np.abs(x) > 1e-4]; print(f"{name:14s} {len(x) / RATE:.2f} s  peak {20 * np.log10(np.abs(x).max()):.1f} dB  mean {10 * np.log10((y ** 2).mean()):.1f} dB")


def ring(out, at, hz, decay, gain, beat=0., attack=.0012):
    n = min(len(out) - int(at * RATE), int(decay * 1.35 * RATE)); t = np.arange(n) / RATE; env = np.minimum(1, t / attack) * np.exp(-t * 6.9 / decay)
    tone = np.sin(2 * np.pi * hz * t + rng.uniform(0, 6.28)); tone += .6 * np.sin(2 * np.pi * (hz + beat) * t) if beat else 0; out[int(at * RATE):int(at * RATE) + n] += gain * env * tone


# A small brass bell, e in the third octave above the middle one: hum, prime, tierce, quint, nominal and what lies above them.
# Struck on alternate sides, each side a hair different; what still rings is damped a little by the next blow.
def bell():
    x = np.zeros(int(3.3 * RATE)); f = 1318.5
    modes = ((.5, 2.1, .34, 1.1), (1, 1.6, 1, 2.3), (1.19, 1.1, .42, 3.1), (1.505, .8, .30, 0), (2.0, .9, .62, 4.2), (2.67, .45, .30, 0), (3.02, .38, .26, 6), (4.12, .22, .17, 0), (5.35, .13, .10, 0), (6.8, .08, .06, 0))
    for i, at in enumerate(BLOWS):
        hard = (.62, .85, 1, .95, 1, .84, .72)[i]; side = 1 if i & 1 else 0; cut = int(at * RATE); x[cut:] *= .80
        for k, (r, decay, gain, beat) in enumerate(modes): ring(x, at, f * r * (1 + .0011 * side * (k % 3)), decay, gain * hard * (1 if k < 5 else hard) * rng.uniform(.85, 1.1), beat)
        n = int(.004 * RATE); x[cut:cut + n] += .5 * hard * rng.normal(size=n) * np.linspace(1, 0, n) ** 2
    s = np.fft.rfft(x); q = np.fft.rfftfreq(len(x), 1 / RATE); return np.fft.irfft(s / np.sqrt(1 + (q / 6200) ** 4), len(x))


# There: three glass notes laid over one another, and a little dust of light.
def chime():
    x = np.zeros(int(2.8 * RATE))
    for at, hz, g in ((0, 659.3, .55), (.075, 987.8, .8), (.16, 1318.5, 1)):
        for r, decay, gain in ((1, 2.0, 1), (2.0, 1.1, .22), (2.76, .5, .20), (5.4, .16, .07)): ring(x, at, hz * r, decay, g * gain, .9, .004)
    for _ in range(26): ring(x, .12 + rng.exponential(.35) % 1.6, rng.choice((2637, 3136, 3951, 5274, 4699)) * rng.uniform(.997, 1.003), rng.uniform(.10, .3), rng.uniform(.02, .07), 0, .002)
    return x


# The star leaves the hand, or comes down: small glass, close together at first, then thinner.
def way():
    x = np.zeros(int(1.5 * RATE)); notes = np.array((1975.5, 2349.3, 2637, 2960, 3520, 3951, 4699, 5274))
    for k in range(44): u = k / 44; ring(x, .03 + .95 * u ** 1.25, notes[int(np.clip(u * 7 + rng.normal() * 1.4, 0, 7))] * rng.uniform(.996, 1.004), rng.uniform(.10, .34), (.25 + .75 * np.sin(np.pi * min(1, u * 1.15 + .08))) * rng.uniform(.4, 1), 0, .003)
    return x


write("callbell", bell(), .70); write("guidechime", chime(), .50); write("guideway", way(), .40)
