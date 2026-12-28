"""What can be measured of a sound without hearing it: loudness, peak, attack, brightness, length, and the strongest partials.
python3 Authoring/prison/ear.py FILE..."""
import sys, wave
import numpy as np


def read(path):
    with wave.open(str(path), 'rb') as w:
        assert w.getsampwidth() == 2
        x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(np.float64) / 32768
        return x.reshape(-1, w.getnchannels()).mean(1), w.getframerate()


def weigh(x, rate):
    """K weighting (BS.1770) laid on in the spectrum."""
    f = np.fft.rfftfreq(len(x), 1 / rate); s = 2j * np.pi * np.maximum(f, 1e-3)
    w0, q0, vh = 2 * np.pi * 1681.97, .7071752, 1.58486; hp, qh = 2 * np.pi * 38.135, .5003270
    shelf = (vh * s * s + 1.2587 * w0 / q0 * s + w0 * w0) / (s * s + w0 / q0 * s + w0 * w0)
    return np.fft.irfft(np.fft.rfft(x) * shelf * s * s / (s * s + hp / qh * s + hp * hp), len(x))


def loud(x, rate):
    """Loudest 100 ms and the whole, in LUFS (no gate)."""
    p = weigh(np.pad(x, (rate // 10, rate // 10)), rate) ** 2; c = np.concatenate([[0], np.cumsum(p)]); n = rate // 10
    db = lambda v: -.691 + 10 * np.log10(max(v, 1e-12))
    return db((c[n:] - c[:-n]).max() / n), db(p[n:-n].mean())


def bands(x, rate, edges=(0, 120, 400, 1200, 3500, 9000, 22050)):
    p = np.abs(np.fft.rfft(x)) ** 2; f = np.fft.rfftfreq(len(x), 1 / rate); t = p.sum() + 1e-20
    return [100 * p[(f >= a) & (f < b)].sum() / t for a, b in zip(edges, edges[1:])]


def partials(x, rate, count=6, low=60, high=9000):
    n = max(len(x), 1 << 17); p = np.abs(np.fft.rfft(x * np.hanning(len(x)), n)); f = np.fft.rfftfreq(n, 1 / rate); out = []
    p = np.where((f > low) & (f < high), p, 0)
    for _ in range(count):
        i = int(p.argmax()); a, b, c = np.log(p[i - 1:i + 2] + 1e-12); out.append((f[i] + .5 * (a - c) / (a - 2 * b + c) * f[1], 20 * np.log10(p[i] + 1e-12))); p[(f > f[i] * .97) & (f < f[i] * 1.03)] = 0
    return [(round(h, 1), round(d - out[0][1], 1)) for h, d in out]


def told(path):
    x, rate = read(path); top, whole = loud(x, rate); e = np.abs(x); k = max(1, rate // 1000); env = np.convolve(e, np.ones(k) / k, 'same')
    at = int(env.argmax()); start = int(np.argmax(env > env.max() * .1)); tail = len(x) - int(np.argmax(env[::-1] > env.max() * .03))
    f = np.fft.rfftfreq(len(x), 1 / rate); p = np.abs(np.fft.rfft(x)) ** 2
    return dict(sec=len(x) / rate, peak=20 * np.log10(e.max() + 1e-9), top=top, whole=whole, rise=(at - start) / rate * 1000, tail=tail / rate, centre=(f * p).sum() / p.sum(), bands=bands(x, rate), start=start / rate * 1000)


if __name__ == '__main__':
    print(f'{"file":26} {"sec":>5} {"peak":>6} {"L100":>6} {"Lall":>6} {"rise":>5} {"-30dB":>5} {"centre":>6}   % <120 <400 <1.2k <3.5k <9k >9k')
    for path in sys.argv[1:]:
        if path.startswith('-'): continue
        t = told(path); name = path.split('/')[-1].replace('foley-prison-', '').replace('.wav', '')
        print(f'{name:26} {t["sec"]:5.2f} {t["peak"]:6.1f} {t["top"]:6.1f} {t["whole"]:6.1f} {t["rise"]:5.1f} {t["tail"]:5.2f} {t["centre"]:6.0f}  ', ' '.join(f'{b:5.1f}' for b in t['bands']))
        if '--partials' in sys.argv: print('   ', partials(*read(path)))
