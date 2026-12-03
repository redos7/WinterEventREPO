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
    "rug": [(0.141, 0.414), (0.795, 1.110), (1.490, 1.770),
            (1.797, 2.120), (2.895, 3.180), (4.624, 4.980)],
    "tile": [(0.301, 0.700), (0.904, 1.340), (1.550, 1.970), (2.120, 2.550),
             (2.750, 3.160), (3.370, 3.800), (3.980, 4.380), (4.560, 4.980)],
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


def write_clip(name, samples, gain, folder=OUTPUT):
    data = bytearray(len(samples) * 2)
    for i, sample in enumerate(samples):
        value = round(32767 * sample * gain)
        if abs(value) >= 32767:
            raise ValueError(f"Clipping in {name} at sample {i}")
        struct.pack_into("<h", data, i * 2, value)
    with wave.open(str(folder / (name + ".wav")), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(data)


def slice_at(samples, start, end):
    return samples[round(start * RATE):round(end * RATE)]


def write_bells():
    crossing = fade(slice_at(mono("crossing"), .129, 2.36), round(.004 * RATE), round(.14 * RATE))
    write_clip("crossing", crossing, .38 / max(map(abs, crossing)))

    # The strongest sustained partial of this take is 1581 Hz. Start at the main
    # strike and shorten the decay after pitching down so successive notes stay clear.
    bell = slice_at(mono("note"), .107, 1.20)
    for index, hz in enumerate((392, 494, 587, 784)):
        note = []
        for i in range(2 * RATE):
            pos = i * hz / 1581
            j = int(pos)
            sample = bell[j] + (bell[j + 1] - bell[j]) * (pos - j)
            note.append(sample * math.exp(-2.7 * i / RATE))
        fade(note, round(.005 * RATE), round(.08 * RATE))
        write_clip(f"note-{index}", note, .72 / max(map(abs, note)))

    chime = fade(slice_at(mono("join"), .021, .820), round(.003 * RATE), round(.06 * RATE))
    write_clip("JoinChime", chime, .72 / max(map(abs, chime)), OUTPUT.parent / "Mod" / "JoinArt")


def build():
    OUTPUT.mkdir(exist_ok=True)
    for surface, regions in STEPS.items():
        source = mono(surface)
        for index, (start, end) in enumerate(regions, 1):
            clip = fade(slice_at(source, start, end), round(.002 * RATE), round(.021 * RATE))
            peak = max(map(abs, clip))
            # Partial normalization retains the difference between lighter and heavier contacts.
            gain = min(.78 / peak, (.58 / peak) ** .62)
            # Carpet has a soft, broad attack. Tile has short, much sharper peaks.
            if surface == "rug":
                gain = .26 / peak
            elif surface == "tile":
                gain = .67 / peak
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
    write_bells()


if __name__ == "__main__":
    build()
