"""Master the three Unity AI takes for EventFoley. Requires ffmpeg on PATH."""
import array
import math
from pathlib import Path
import subprocess
import sys
import wave

ROOT = Path(__file__).resolve().parents[2]
TAKES = Path(__file__).resolve().parent / "sources"
HZ = 44100


def mono(name, rate=HZ):
    data = subprocess.check_output(["ffmpeg", "-v", "error", "-i", str(TAKES / name),
                                    "-ac", "1", "-ar", str(rate), "-f", "s16le", "-"])
    samples = array.array("h", data)
    if sys.byteorder != "little":
        samples.byteswap()
    return samples


def write(stem, samples, peak):
    gain = peak * 32767 / max(map(abs, samples))
    fade = round(.005 * HZ)
    pcm = array.array("h", (round(s * gain * min(i / fade, (len(samples) - 1 - i) / fade, 1))
                            for i, s in enumerate(samples)))
    assert 0 < max(map(abs, pcm)) < 32767 and pcm[0] == pcm[-1] == 0
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(ROOT / "Audio" / ("quest_" + stem + ".wav")), "wb") as out:
        out.setparams((1, 2, HZ, 0, "NONE", ""))
        out.writeframes(pcm.tobytes())


def cue(name, attack, speed):
    # Both raw takes have a long lead-in. Keep the catch, then a softer,
    # transposed answer. Opposite intervals distinguish success and retry.
    a = mono(name + ".wav")[round(attack * HZ):]
    b = mono(name + ".wav", round(HZ / speed))[round(attack * HZ / speed):]
    delay = round(.119 * HZ)
    mix = [0.] * (delay + max(len(a), len(b)))
    for i, v in enumerate(a):
        mix[i] = v
    for i, v in enumerate(b):
        mix[i + delay] += v * .78
    write(name.lower(), mix, .79)


if __name__ == "__main__":
    cue("Step", .333, 1.25)
    cue("Slip", .415, .75)
    # Eight three-second bars. Wrap the final decay across the first attack
    # instead of putting a long rest between repetitions.
    music = mono("Nocturne.mp3")
    length, overlap = HZ * 21, HZ * 2
    loop = list(music[:length])
    for i in range(overlap):
        loop[i] += music[length + i] * math.cos(i / overlap * math.pi / 2)
    write("nocturne", loop, .72)
