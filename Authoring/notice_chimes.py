"""Synthesize the notification card chimes. Python standard library only.

python3 Authoring/notice_chimes.py
"""
from array import array
from math import pi, sin
from pathlib import Path
import sys
import wave

OUT = Path(__file__).resolve().parent.parent / 'Audio'
RATE = 32000
STEP = .09
PEAK = .5

CHIMES = {
    'arrive': (659, 988),
    'leave': (988, 659),
    'news': (784, 1175),
    'trouble': (440, 370),
}


def partial(out, hz, at, length, gain):
    # A 6 ms attack, then an exponential decay to -80 dB.
    start = round(at * RATE)
    for i in range(round(length * RATE)):
        t = i / RATE
        level = t / .006 if t < .006 else 1e-4 ** ((t - .006) / (length - .006))
        out[start + i] += gain * level * sin(2 * pi * hz * t)


def chime(notes):
    out = [0.] * round((STEP * (len(notes) - 1) + .44) * RATE)
    for i, hz in enumerate(notes):
        partial(out, hz, i * STEP, .42, 1)
        partial(out, hz * 2.76, i * STEP, .14, .28)
    scale = PEAK * 32767 / max(map(abs, out))
    return array('h', (round(x * scale) for x in out))


for name, notes in CHIMES.items():
    data = chime(notes)
    if sys.byteorder == 'big':
        data.byteswap()
    path = OUT / f'foley-notice-{name}.wav'
    with wave.open(str(path), 'wb') as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(data.tobytes())
    print(path.name, round(len(data) / RATE, 2), 's')
