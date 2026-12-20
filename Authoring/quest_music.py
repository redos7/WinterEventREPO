"""Compose and render the Cabaret quest suite. No sound banks or samples.

From the checkout, with Python 3.13 and NumPy 2.5.2:
    python3 Authoring/quest_music.py
    python3 Authoring/quest_music.py --check --preview /tmp/quest-suite.wav

The WAVs in Audio/ are the game assets. Only rerender when the scores change.
Each chart below gives the bass and four upper voices in MIDI pitches per bar.
Melody entries give beat offset, pitch, and held beats. All note tails and the
room response wrap around the entire piece so a loop needs no runtime splice.
"""
import argparse
import io
import wave
from pathlib import Path

import numpy as np

RATE = 24000
AUDIO = Path(__file__).resolve().parents[1] / "Audio"
TAU = 2 * np.pi


def rms(x):
    return np.sqrt(np.mean(x * x))


def smooth(x):
    return .5 - .5 * np.cos(np.pi * np.clip(x, 0, 1))


# Partial frequency, strength and decay in seconds for struck/plucked instruments.
# The felt piano has two slightly mistuned strings, the celesta a metal plate.
TONES = {
    "felt": [(1, .65, 1.06), (1.002, .38, 1.42), (2.001, .38, .72),
             (3.005, .23, .48), (4.011, .12, .36), (5.023, .08, .20), (7.09, .04, .09)],
    "celesta": [(1, 1, 1.3), (2.014, .10, .60), (3.96, .21, .24),
                (6.38, .075, .18), (9.60, .04, .07)],
    "harp": [(1, 1, .87), (2, .22, .71), (3, .35, .41), (4.001, .16, .28),
             (6.003, .12, .11), (7, .06, .08)],
    "bass": [(1, 1, .42), (2, .56, .34), (3, .30, .22), (5, .22, .1), (7, .14, .054)],
    "wood": [(1, 1, .44), (2, .18, .25), (3.99, .37, .094), (9.71, .19, .052)],
}


class Score:
    def __init__(self, seed, bars, beats, seconds):
        self.rng = np.random.default_rng(seed)
        self.beat = seconds
        self.beats = beats
        self.samples = np.zeros(round(bars * beats * seconds * RATE))

    def note(self, voice, bar, beat, pitch, beats, gain):
        hold = self.beat * beats
        release = {"strings": .63, "celesta": 1.4, "harp": .85, "felt": .54}.get(voice, .22)
        t = np.arange(round(RATE * (hold + release))) / RATE
        uniform = self.rng.uniform
        hz = 440 * 2 ** ((pitch - 69) / 12) * uniform(.9992, 1.0008)
        phase = TAU * hz * t
        if voice in TONES:
            attack = .004 if voice in ("wood", "harp", "bass") else .009
            tone = sum(a * np.sin(k * phase) * np.exp(-t / decay)
                       for k, a, decay in TONES[voice] if k * hz < 10500)
            tone += .056 * self.rng.standard_normal(len(t)) * np.exp(-t / .018)
        elif voice == "strings":
            attack = min(.54, hold * .62)
            tone = np.zeros_like(t)
            for _ in range(3):
                p = phase * uniform(.995, 1.005) + uniform(0, TAU)
                p += .29 * np.sin(TAU * uniform(4.4, 5.3) * t + uniform(0, TAU))
                for h, a in enumerate((1, .46, .26, .17, .19, .14, .07, .05), 1):
                    tone += a * np.sin(h * p)
            tone *= .48 + .11 * np.sin(TAU * t / (hold + release) - 1)
        elif voice in ("flute", "clarinet"):
            attack = min(.105, hold * .24)
            # Let the breath settle before vibrato, with a slight upward scoop.
            p = phase + smooth(t / .4) * .28 * np.sin(TAU * uniform(4.9, 5.5) * t)
            p += .95 * np.exp(-t / .058)
            series = (1, .29, .075, .045) if voice == "flute" else (1, .09, .43, .06, .16, .035, .085)
            tone = sum(a * np.sin(k * p) for k, a in enumerate(series, 1))
            tone *= .90 + .10 * np.sin(np.pi * t / hold)
            tone += .011 * self.rng.standard_normal(len(t))
        elif voice == "brush":
            attack = .012
            noise = self.rng.standard_normal(len(t) + 1)
            tone = np.diff(noise) * np.exp(-t / .115)
        else:
            raise ValueError(voice)
        tone *= smooth(t / attack) * smooth((hold + release - t) / release)
        tone *= gain * uniform(.91, 1.075)
        start = round(((bar * self.beats + beat) * self.beat + uniform(-.013, .013)) * RATE)
        start %= len(self.samples)
        count = min(len(tone), len(self.samples) - start)
        self.samples[start:start + count] += tone[:count]
        self.samples[:len(tone) - count] += tone[count:]

    def line(self, voice, bar, notes, gain):
        for beat, pitch, duration in notes:
            self.note(voice, bar, beat, pitch, duration, gain * (.86 if duration < .7 else 1))

    def pad(self, bar, chord, gain):
        for k, pitch in enumerate(chord):
            self.note("strings", bar, .055 * k, pitch, self.beats - .13, gain)

    def mix(self, wet):
        # Early reflections and a diffuse hall tail, 2.1 s to -60 dB.
        t = np.arange(3 * RATE) / RATE
        ir = self.rng.standard_normal(len(t)) * smooth((t - .028) / .088) * np.exp(-3.3 * t)
        ir /= np.linalg.norm(ir)
        for delay, level in ((.027, .33), (.041, -.22), (.069, .28), (.096, .17)):
            ir[round(delay * RATE)] += level
        size = len(self.samples)
        f = np.fft.rfftfreq(size, 1 / RATE)
        room = np.fft.rfft(ir, size) / (1 + (f / 3200) ** 2)
        # Leave the speech band open, remove rumble and tame the top octave.
        eq = (1 - .29 * np.exp(-((f - 2250) / 1400) ** 2)) / (1 + (f / 7600) ** 4)
        eq *= 1 - np.exp(-(f / 49) ** 4)
        x = np.fft.irfft(np.fft.rfft(self.samples) * (1 + wet * room) * eq)
        return .79 * np.tanh(x * (.117 / rms(x)))


def cabinet():
    """Cabinet Waltz. D major, 3/4. Celesta over a small string section."""
    c = [
        (38, 54, 57, 61, 64), (35, 54, 57, 62, 66), (43, 55, 59, 62, 66), (40, 55, 59, 62, 64),
        (42, 54, 57, 61, 64), (35, 54, 57, 62, 66), (40, 55, 59, 62, 66), (45, 55, 59, 61, 64),
        (38, 54, 57, 62, 64), (42, 54, 57, 61, 64), (43, 55, 59, 62, 66), (43, 55, 58, 62, 64),
        (42, 54, 57, 62, 66), (35, 54, 57, 62, 66), (40, 55, 59, 62, 66), (45, 55, 57, 61, 64),
        (43, 55, 59, 62, 66), (45, 55, 59, 61, 64), (42, 54, 57, 61, 64), (35, 54, 57, 62, 66),
        (40, 55, 59, 62, 64), (45, 55, 57, 61, 64), (38, 54, 57, 62, 64), (45, 55, 59, 61, 64)]
    melody = [
        [(1, 69, .7), (2, 74, .7)], [(0, 78, 1.6), (2, 76, .7)], [(0, 74, 1), (1.5, 71, 1)], [],
        [(0, 69, 1), (1, 73, .65), (2, 76, .7)], [(0, 74, 1.7), (2, 71, .7)],
        [(0, 67, 1), (1, 71, .8), (2, 74, .7)], [(0, 73, 1.2)],
        [(1, 69, .7), (2, 74, .7)], [(0, 78, 1.2), (1.5, 76, .42), (2, 73, .8)],
        [(0, 71, 1), (1, 74, .8), (2, 78, .7)], [(0, 76, 1.7), (2, 74, .7)],
        [(0, 69, 1.4)], [(1, 66, .9), (2, 69, .65)], [(0, 71, 1.7), (2, 67, .7)], [(0, 69, 1)],
        [(0, 71, 1), (1.5, 74, .9)], [(0, 76, 1.2), (2, 79, .7)], [(0, 78, 1.6), (2, 73, .8)],
        [(0, 74, 1.4)], [(1, 67, .6), (2, 71, .6)], [(0, 73, 1.3), (1.5, 71, .39), (2, 69, .7)],
        [(0, 74, 1.7)], []]
    s = Score(2041, len(c), 3, .68)
    for i, (root, a, b, d, e) in enumerate(c):
        s.note("bass", i, 0, root, 1.4, .59)
        s.pad(i, (a, b, d), .081 if i < 8 else .115)
        for beat, keys in ((1, (a, b, d)), (2, (b, e))):
            for k, pitch in enumerate(keys):
                s.note("felt", i, beat + k * .026, pitch, .54, .23 if beat == 1 else .16)
        s.line("celesta", i, melody[i], .39 if i < 16 else .3)
        if i % 4 == 3:
            s.line("harp", i, [(0, a, 1), (.5, b, 1), (1, d, 1), (1.5, e, 1), (2.5, b, .8)], .29)
        if 16 <= i < 22:
            s.line("flute", i, [(at, p - 12, dur) for at, p, dur in melody[i]], .22)
    return s.mix(.35)


def clockwork():
    """Clockwork Snow. G minor, 6/8. A winding clarinet over bouncing pizzicati."""
    c = [
        (43, 55, 58, 62, 69), (38, 53, 57, 62, 65), (39, 55, 58, 62, 67), (38, 54, 57, 60, 66),
        (43, 55, 58, 62, 67), (41, 53, 58, 62, 65), (36, 55, 58, 63, 67), (38, 54, 57, 60, 66),
        (39, 55, 58, 62, 67), (41, 53, 57, 60, 65), (46, 53, 58, 62, 65), (43, 55, 58, 62, 69),
        (36, 55, 58, 63, 67), (38, 54, 57, 60, 66), (43, 55, 58, 62, 67), (38, 54, 57, 60, 66)]
    melody = [
        [(1, 62, 1.55), (3, 67, 1), (4, 69, .74), (5, 70, .7)], [(0, 69, 2), (3, 65, 1.58)],
        [(0, 62, 2.4), (4, 63, .7), (5, 62, .7)], [(0, 60, 1.6)],
        [(0, 58, 2), (3, 62, 1.4), (5, 67, .75)], [(0, 65, 2.6), (4, 62, 1.5)],
        [(0, 63, 2), (3, 60, 1.6)], [(0, 57, 2)],
        [(1, 67, 1.4), (3, 70, 1.4), (5, 74, .7)], [(0, 72, 2.1), (3, 69, 1.1), (5, 65, .8)],
        [(0, 62, 2.3), (3, 65, 2)], [(0, 67, 3.5)],
        [(0, 63, 2), (3, 67, 1.4), (5, 70, .65)], [(0, 69, 1.4), (2, 66, .8), (3, 62, 1.55)],
        [(0, 67, 2.5)], [(3, 57, .85), (4, 60, .69), (5, 62, .68)]]
    s = Score(780, len(c), 6, .42)
    for i, (root, a, b, d, e) in enumerate(c):
        for at, p, g in ((0, root, .6), (1, a, .18), (2, b, .19), (3, root + 12, .34), (5, d, .18)):
            s.note("bass" if at in (0, 3) else "wood", i, at, p, .75, g)
        if i % 4 == 3:
            s.line("celesta", i, [(1, d + 12, 1), (2, b + 12, 1), (3, a + 12, 1)], .245)
        else:
            s.line("harp", i, [(0, d, 1.7), (3, e, 1.1), (4, b, .8)], .18)
        s.pad(i, (a, b, d), .105 if 8 <= i < 14 else .065)
        s.line("clarinet", i, melody[i], .35)
    return s.mix(.30)


def aurora():
    """Glass Garden. E flat, 4/4. Flute and high glass notes trade phrases."""
    c = [
        (39, 55, 58, 62, 65), (38, 53, 58, 62, 65), (36, 55, 58, 62, 63), (44, 55, 60, 63, 67),
        (41, 53, 56, 60, 63), (46, 53, 56, 60, 62), (39, 55, 58, 62, 65), (43, 55, 59, 62, 65),
        (36, 55, 58, 62, 63), (34, 55, 58, 62, 63), (44, 55, 60, 63, 67), (43, 53, 58, 62, 67),
        (41, 53, 56, 60, 63), (46, 53, 56, 58, 62), (39, 55, 58, 62, 65), (46, 53, 58, 60, 65)]
    melody = [
        [(1, 67, 1.4), (2.5, 70, 1.45)], [(0, 74, 2.75), (3, 72, .8)], [(0, 70, 2.4)], [],
        [(0, 68, 1.85), (2, 67, .82), (3, 65, .8)], [(0, 62, 1.4), (2, 65, 1.6)],
        [(0, 67, 2.85)], [(2, 65, .93), (3, 62, .83)],
        [(0, 63, 1.4), (1.5, 67, 1.38), (3, 70, .87)], [(0, 74, 1.9), (2, 75, 1.42)],
        [(0, 72, 3.1)], [],
        [(1, 68, 1.8), (3, 72, .86)], [(0, 70, 1.4), (1.5, 68, .42), (2, 65, 1.3)],
        [(0, 63, 2.85)], []]
    s = Score(601, len(c), 4, .78)
    for i, (root, a, b, d, e) in enumerate(c):
        s.pad(i, (root, a, b, d), .147)
        s.note("felt", i, 0, root, 3, .53)
        for k, pitch in enumerate((a, b, e, d, b, a) if i % 2 else (a, b, d, e, d, b)):
            s.note("harp", i, k * .5 + .48, pitch, 1.2, .19 if k % 3 else .245)
        s.line("flute", i, melody[i], .42)
        if not melody[i] or i == 7:
            s.line("celesta", i, [(.5, a + 12, 1.5), (1, d + 12, 1.4), (2, e + 12, 1.5),
                                  (3, b + 12, .9)], .217)
    return s.mix(.50)


def skates():
    """Two Pairs of Skates. F major, swung eighths, brushes and wooden mallets."""
    c = [
        (41, 57, 60, 64, 67), (38, 53, 57, 60, 64), (43, 53, 58, 62, 65), (36, 52, 58, 62, 67),
        (41, 57, 60, 64, 67), (38, 54, 57, 60, 64), (43, 53, 58, 62, 65), (36, 52, 58, 62, 67),
        (46, 53, 57, 62, 65), (46, 53, 56, 61, 65), (41, 53, 57, 60, 64), (38, 54, 57, 60, 64),
        (43, 53, 58, 62, 65), (36, 52, 58, 62, 67), (41, 53, 57, 60, 62), (36, 52, 58, 62, 67)]
    melody = [
        [(1, 69), (1.66, 72), (2, 76), (3.66, 74)], [(0, 72), (1.66, 69), (3, 65)],
        [(0, 67), (1.66, 70), (2, 74), (2.66, 72)], [(0, 67), (1, 64)],
        [(.66, 69), (1, 72), (1.66, 76), (3, 79)], [(0, 78), (1.66, 76), (2, 74), (3.66, 72)],
        [(0, 70), (2, 67), (2.66, 65)], [(0, 64), (1.66, 67)],
        [(0, 65), (1, 70), (1.66, 74), (2, 77)], [(0, 76), (1.66, 73), (3, 70)],
        [(0, 69), (1.66, 72), (2, 76)], [(0, 74), (2, 69), (3, 66)],
        [(0, 67), (1, 70), (1.66, 74), (3, 77)], [(0, 76), (1.66, 72), (2, 70), (3, 67)],
        [(0, 65), (1.66, 69), (2, 72)], []]
    s = Score(218, len(c), 4, .60)
    for i, (root, a, b, d, e) in enumerate(c):
        s.note("bass", i, 0, root, 1.24, .72)
        s.note("bass", i, 2, root - 5 if root > 41 else root + 7, 1.04, .51)
        for at in (1, 3):
            s.note("brush", i, at, 60, .55, .102)
            s.note("brush", i, at + .66, 60, .19, .035)
        for beat, pitches in ((.66, (a, b, d)), (2.66 if i % 2 else 3, (b, d, e))):
            for k, p in enumerate(pitches):
                s.note("felt", i, beat + .025 * k, p, .57, .227 if beat < 1 else .18)
        if 8 <= i < 14:
            s.pad(i, (a, b, d), .08)
        for at, p in melody[i]:
            s.note("wood", i, at, p, .57, .51)
            s.note("felt", i, at + .013, p - 12, .65, .18)
        if i % 4 == 3:
            s.line("celesta", i, [(2, 67, .8), (2.66, 72, .8), (3, 76, .9)], .20)
    return s.mix(.26)


def wav(x):
    out = io.BytesIO()
    with wave.open(out, "wb") as w:
        w.setparams((1, 2, RATE, 0, "NONE", ""))
        w.writeframes(np.rint(x * 32767).astype("<i2").tobytes())
    return out.getvalue()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="compare instead of overwriting game assets")
    parser.add_argument("--preview", type=Path, help="optional short suite of excerpts")
    args = parser.parse_args()
    excerpts = []
    for piece in (cabinet, clockwork, aurora, skates):
        path = AUDIO / ("quest_" + piece.__name__ + ".wav")
        song = piece()
        level = 20 * np.log10(rms(song))
        peak = np.max(np.abs(song))
        seam = abs(song[-1] - song[0])
        if not (-22 < level < -20 and peak < .8 and seam < 6 * rms(np.diff(song))):
            raise ValueError(f"{path.name} failed loudness, peak or loop boundary check")
        print(f"{path.name}: {len(song)/RATE:.2f}s  {level:.2f} dB RMS  {20*np.log10(peak):.2f} dB peak  boundary Δ {seam:.5f}")
        data = wav(song)
        if args.check:
            if path.read_bytes() != data:
                raise ValueError(f"Regenerate {path.name}")
        else:
            path.write_bytes(data)
        if args.preview:
            clip = song[:12 * RATE].copy()
            fade = smooth(np.arange(RATE) / RATE)
            clip[:RATE] *= fade
            clip[-RATE:] *= fade[::-1]
            excerpts.append(clip)
    if args.preview:
        args.preview.write_bytes(wav(np.concatenate(excerpts)))
