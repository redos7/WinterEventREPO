"""Rebuild the mono in-game sounds from the original Unity AI stereo exports."""
import math
import struct
import wave
from pathlib import Path

SOURCES = Path(__file__).resolve().parent / "AudioSources"
OUTPUT = SOURCES.parent.parent / "Audio"
RATE = 44100

# A heel and its following toe or scrape belong to a single animation contact.
# Boundaries in seconds were selected separately for each performance.
STEPS = {
    "snow": [(0.241, 0.69), (1.044, 1.77), (1.964, 2.53), (2.792, 3.28),
             (3.386, 4.02), (4.348, 4.82)],
    "wood": [(0.213, 0.47), (0.704, 1.00), (1.220, 1.53), (1.751, 2.10),
             (2.299, 2.59), (2.846, 3.18), (3.391, 3.70), (3.942, 4.24),
             (4.446, 4.72)],
    "gravel": [(0.108, 0.50), (0.608, 1.02), (1.150, 1.57), (1.623, 2.035),
               (2.146, 2.565), (2.607, 3.025), (3.148, 3.59), (3.608, 4.125)],
    "ice": [(0.133, 0.420), (0.908, 1.285), (1.650, 1.930), (2.286, 2.626),
            (3.047, 3.433), (3.826, 4.650)],
}


def mono(name):
    with wave.open(str(SOURCES / (name + ".wav"))) as take:
        assert (take.getnchannels(), take.getsampwidth(), take.getframerate()) == (2, 2, RATE)
        return [(left + right) / 65536 for left, right in
                struct.iter_unpack("<hh", take.readframes(take.getnframes()))]


def fade(samples, attack, release):
    for index in range(attack):
        samples[index] *= index / attack
    for index in range(release):
        samples[-1 - index] *= index / release
    return samples


def write_clip(name, samples, gain):
    data = bytearray(len(samples) * 2)
    for i, sample in enumerate(samples):
        value = round(32767 * sample * gain)
        if abs(value) >= 32767:
            raise ValueError(f"Clipping in {name} at sample {i}")
        struct.pack_into("<h", data, i * 2, value)
    with wave.open(str(OUTPUT / (name + ".wav")), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(data)


def slice_at(samples, start, end):
    return samples[round(start * RATE):round(end * RATE)]


def build():
    OUTPUT.mkdir(exist_ok=True)
    for surface, regions in STEPS.items():
        source = mono(surface)
        for index, (start, end) in enumerate(regions, 1):
            clip = fade(slice_at(source, start, end), round(.002 * RATE), round(.021 * RATE))
            peak = max(map(abs, clip))
            # Partial normalization retains the difference between lighter and heavier contacts.
            gain = min(.78 / peak, (.58 / peak) ** .62)
            write_clip(f"{surface}-{index:02d}", clip, gain)

    for name in ("rolling", "bells"):
        recording = mono(name)
        overlap = round(.060 * RATE)
        seam = [recording[-overlap+i] * (1-i/(overlap-1)) + recording[i] * i/(overlap-1)
                for i in range(overlap)]
        loop = recording[overlap:-overlap] + seam
        write_clip(name, loop, .80 / max(map(abs, loop)))

    fire = slice_at(mono("fire"), .14, 4.93)
    overlap = round(.15 * RATE)
    blend = []
    for i in range(overlap):
        angle = i / (overlap - 1) * math.pi / 2
        blend.append(fire[-overlap + i] * math.cos(angle) + fire[i] * math.sin(angle))
    # Rotate the splice inside the clip so the loop point follows contiguous samples.
    loop = fire[overlap:-overlap] + blend
    write_clip("fire", loop, .68 / max(map(abs, loop)))

    whistle = slice_at(mono("whistle"), .126, 3.67)
    fade(whistle, round(.008 * RATE), round(.09 * RATE))
    write_clip("whistle", whistle, .77 / max(map(abs, whistle)))


if __name__ == "__main__":
    build()
