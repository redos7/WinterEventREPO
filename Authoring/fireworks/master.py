"""Master the five Unity AI originals in raw/ into spatial, mono firework cues.
Run with Python 3 and ffmpeg. All layers are drawn from the generated takes.
"""
from array import array
import hashlib
import json
import math
from pathlib import Path
import random
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "festive_audio"))
from master import RATE, decode, fade, true_peak, write_wav, active_power, db

OUT = HERE.parents[1] / "Audio"


def take(name, start, end):
    path = HERE / "raw" / (name + ".wav")
    receipt = json.loads(path.with_suffix(".wav.unityai.json").read_text())
    assert hashlib.sha256(path.read_bytes()).hexdigest() == receipt["output"]["sha256"]
    samples, _ = decode(path)
    crop = samples[round(start * RATE):round(end * RATE)]
    fade(crop)
    return crop


def mix(dest, samples, at, peak, speed=1):
    """Place a pitched copy, keeping the transient on its cue."""
    offset = round(at * RATE)
    gain = peak / max(map(abs, samples))
    for i in range(min(len(dest) - offset, int((len(samples) - 1) / speed))):
        pos = i * speed
        k = int(pos)
        dest[offset + i] += gain * (samples[k] + (pos - k) * (samples[k + 1] - samples[k]))


def blank(seconds):
    return array("f", [0]) * round(seconds * RATE)


def finish(name, samples):
    # Round off only the loudest transients, with room for simultaneous bursts.
    fade(samples)
    shaped = array("f", (math.tanh(1.8 * s) for s in samples))
    gain = .77 / true_peak(shaped)
    pcm = array("h", (round(s * gain * 32767) for s in shaped))
    write_wav(OUT / ("fireworks_" + name + ".wav"), pcm)
    print(name, round(len(samples) / RATE, 3), "s, active RMS", db(gain * active_power(shaped)), "dBFS")


def main():
    thump = take("lift", .093, 1.32)
    bright = take("peony", .055, 1.38)
    deep = take("willow", .121, 2.71)
    fizz = take("crackle", .145, 1.36)
    # The glitter take has a loud pop, then a separate cloud of sizzling sparks.
    pop = take("glitter", .060, .144)
    air = take("glitter", .61, 1.24)
    # Keep bass for the main report. Remove the low thud from the little satellite pops.
    for _ in range(2):
        low = 0
        for i, sample in enumerate(pop):
            low += .08 * (sample - low)
            pop[i] -= low

    lift = blank(1.28)
    mix(lift, thump, 0, .88)
    mix(lift, air, .025, .15, .64)
    mix(lift, air, .45, .10, .80)
    # Sweep a narrow resonant band through the recorded hiss for a receding whistle.
    wind = blank(1.21)
    mix(wind, air, 0, 1, .53)
    whistle = blank(1.21)
    previous = older = 0
    r = .998
    for i, sample in enumerate(wind):
        t = i / len(wind)
        hz = 540 + 1190 * math.sqrt(t) + 18 * math.sin(41 * t)
        y = sample + 2*r*math.cos(2*math.pi*hz/RATE)*previous - r*r*older
        older, previous = previous, y
        whistle[i] = math.tanh(.12 * y) * math.sin(math.pi * t)**.8
    mix(lift, whistle, .064, .061)
    finish("lift", lift)

    peony = blank(2.05)
    mix(peony, bright, 0, .95)
    mix(peony, deep, .072, .20, 1.08)
    mix(peony, bright, .237, .105, .85)
    finish("peony", peony)

    willow = blank(2.94)
    mix(willow, deep, 0, .92, .91)
    mix(willow, bright, .016, .74, .71)
    mix(willow, bright, .186, .19, .62)
    mix(willow, deep, .408, .095, .8)
    finish("willow", willow)

    # Split stars arrive in tight clusters. The willow sheds quieter flecks for longer.
    rng = random.Random(712)
    for name, duration, number in [("crackle", 1.45, 43), ("glitter", 2.43, 45)]:
        trail = blank(duration)
        soft = name == "glitter"
        mix(trail, fizz, 0, .34 if soft else .43, .85 if soft else 1.1)
        if soft:
            mix(trail, air, .16, .34, .60)
            mix(trail, fizz, .88, .21, .78)
        for _ in range(number):
            u = rng.random() ** 1.45
            gain = rng.uniform(.07, .46 if soft else .8) * (1 - u)**.72
            mix(trail, pop, u * (duration - .1), gain, rng.uniform(1.95, 3.35) if soft else rng.uniform(1.14, 2.5))
        finish(name, trail)


if __name__ == "__main__":
    main()
