"""The belfry's bell (2.25 places): one strike of a small bronze bell, synthesised (no recording, no generator credits).

    python3 Authoring/places_bell.py

Writes Audio/places-bell.wav (mono, 22.05 kHz, 16 bit). A bell's voice is its partials, each dying at its own rate:
the hum an octave under the strike note, the prime, the minor third ("tierce") that makes a church bell sound like
one, the fifth, the nominal an octave up and a few upper partials, slightly inharmonic, with a short metallic
strike transient and a slow beat (the two halves of a cast bell are never quite alike). The client plays it louder
or softer by how hard the clapper met the lip, and pitches it a touch per strike.
"""
import math, pathlib, random, struct, wave

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / 'Audio/places-bell.wav'
RATE, SECONDS = 22050, 5.5
STRIKE = 523.0                # C5-ish: a bell of ~60 cm
# (ratio to the strike note, level, decay time in s, beat in Hz)
PARTIALS = [(.5, .55, 4.6, .7), (1.0, .65, 2.9, 1.1), (1.19, .50, 2.4, .9), (1.505, .22, 1.7, 0), (2.0, .48, 1.5, 1.6),
            (2.51, .16, .9, 0), (2.66, .12, .8, 0), (3.01, .10, .6, 0), (4.07, .07, .35, 0), (5.2, .05, .22, 0)]


def main():
    rnd = random.Random(225)
    n = int(RATE * SECONDS); out = [0.0] * n
    for ratio, level, decay, beat in PARTIALS:
        f = STRIKE * ratio * (1 + rnd.uniform(-.002, .002)); phase = rnd.uniform(0, 6.28)
        for i in range(n):
            t = i / RATE
            env = math.exp(-t / decay) * (1 - math.exp(-t * 900))
            if beat: env *= 1 - .18 * (1 - math.cos(2 * math.pi * beat * t)) / 2
            out[i] += level * env * math.sin(2 * math.pi * f * t + phase)
    # the clapper's knock: a few ms of filtered noise
    lp = 0.0
    for i in range(int(RATE * .03)):
        lp += .35 * (rnd.uniform(-1, 1) - lp)
        out[i] += .9 * lp * math.exp(-i / (RATE * .006))
    peak = max(abs(x) for x in out) or 1
    fade = int(RATE * .4)
    with wave.open(str(OUT), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        frames = bytearray()
        for i, x in enumerate(out):
            k = min(1.0, (n - i) / fade)
            frames += struct.pack('<h', int(max(-1, min(1, x / peak * .89 * k)) * 32767))
        w.writeframes(bytes(frames))
    print('wrote', OUT, OUT.stat().st_size, 'bytes')


if __name__ == '__main__':
    main()
