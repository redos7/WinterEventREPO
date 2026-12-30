"""python3.13 mouth.py voice.(mp3|wav) [seconds]: how the mouth goes with this sound, 60 steps a second: open (0..1), wide (-1 round .. 1 wide), teeth (0..1, hissing: nearly shut)."""
import subprocess, sys
import numpy as np
RATE, HOP = 24000, 400


def track(path, start=0., end=None):
    raw = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-i', str(path), '-ac', '1', '-ar', str(RATE), '-f', 'f32le', '-'], stdout=subprocess.PIPE, check=True).stdout; x = np.frombuffer(raw, np.float32)[int(start * RATE):None if end is None else int(end * RATE)]; n = len(x) // HOP; size = 1024; pad = np.pad(x, size // 2); win = np.hanning(size)
    S = np.abs(np.fft.rfft(np.stack([pad[i * HOP:i * HOP + size] * win for i in range(n)]), axis=1)) ** 2; f = np.fft.rfftfreq(size, 1 / RATE); band = lambda a, b: S[:, (f >= a) & (f < b)].sum(1) + 1e-9
    voice, hiss, first, second, third = band(120, 4000), band(4500, 11000), band(250, 550), band(550, 1300), band(1300, 3200); db = 10 * np.log10(voice); top = np.percentile(db, 96); loud = np.clip((db - top + 30) / 30, 0, 1)
    # an open vowel (a) has its strength at 600 to 1300 Hz, a closed one (o, u, i) below that; bright ones (i, e) above
    vowel = np.clip((np.log(second / first) + 1.6) / 2.6, 0, 1); bright = np.clip((np.log(third / (second + first)) + 2.6) / 2.6, 0, 1); teeth = np.clip((np.log(hiss / voice) + .3) / 1.6, 0, 1) * (10 * np.log10(hiss) > top - 34)
    o = loud ** 1.35 * (.38 + .62 * vowel) * (1 - .8 * teeth); w = np.clip(1.7 * bright - .5 - .5 * (1 - vowel) * (1 - bright), -1, 1) * np.clip(loud * 1.6, 0, 1)
    # the jaw has weight: it opens faster than it falls shut, and dips between syllables stay to be seen
    m = np.convolve(np.pad(o, 6, 'edge'), np.ones(13) / 13, 'same')[6:-6]; o = np.clip(o + .75 * (o - m), 0, 1.1)
    def follow(v, up, down):
        r, q = np.zeros(len(v)), 0.
        for i, a in enumerate(v): q += (a - q) * (up if a > q else down); r[i] = q
        return r
    lead = 2; o = follow(np.r_[o[lead:], np.zeros(lead)], .55, .34); w = follow(np.r_[w[lead:], np.zeros(lead)], .30, .30); t = follow(np.r_[teeth[lead:], np.zeros(lead)], .6, .4); return np.stack([np.clip(o, 0, 1), w, t], 1).astype(np.float32)


if __name__ == '__main__':
    t = track(sys.argv[1], 0, float(sys.argv[2]) if len(sys.argv) > 2 else None); print(len(t), 'steps, open mean', t[:, 0].mean().round(2), 'most', t[:, 0].max().round(2)); print(''.join(' .:-=+*#%@'[int(v * 9.9)] for v in t[::6, 0])); print(''.join('o' if v < -.25 else 'e' if v > .3 else '.' for v in t[::6, 1]))
