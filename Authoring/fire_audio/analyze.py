"""Score raw takes without listening: python3 analyze.py [files...] (default raw/*.wav).
Columns: duration, sample rate, onset (first 10 ms window above -30 dB re max), longest internal
silence (< -45 dB re max), active RMS, peak, spectral centroid, spectral flatness (noise-like ~0.3+),
periodicity (max normalised autocorrelation 80-400 Hz over voiced frames; high = tonal/voice-like),
and for loops the level difference of first vs last 0.5 s (dB) and RMS stability (std of 0.25 s levels, dB).
"""
import json, subprocess, sys
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
RATE = 44100

def load(p):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", str(p), "-ac", "1", "-ar", str(RATE),
                          "-f", "f32le", "pipe:1"], stdout=subprocess.PIPE, check=True).stdout
    return np.frombuffer(raw, dtype="<f4").astype(np.float64)

def db(v): return 20 * np.log10(max(v, 1e-10))

def stats(x):
    w = round(.01 * RATE); n = len(x) // w
    fr = x[:n * w].reshape(n, w); lv = np.sqrt((fr ** 2).mean(1)); top = lv.max()
    onset = int(np.argmax(lv > top * 10 ** (-30 / 20))) * .01
    quiet = lv < top * 10 ** (-45 / 20); run = best = 0
    first = int(np.argmax(~quiet)); last = n - int(np.argmax(~quiet[::-1]))
    for q in quiet[first:last]:
        run = run + 1 if q else 0; best = max(best, run)
    act = lv[lv > top * .1]
    spec = np.abs(np.fft.rfft(x[:n * w].reshape(n, w) * np.hanning(w), axis=1)) + 1e-12
    f = np.fft.rfftfreq(w, 1 / RATE); loud = lv > top * .1
    cen = float((spec[loud] * f).sum(1).mean() / spec[loud].sum(1).mean())
    flat = float(np.mean(np.exp(np.log(spec[loud]).mean(1)) / spec[loud].mean(1)))
    # periodicity on 40 ms frames
    W = round(.04 * RATE); per = []
    for i in range(0, len(x) - W, W):
        s = x[i:i + W]
        if np.sqrt((s ** 2).mean()) < top * .1: continue
        s = s - s.mean(); ac = np.correlate(s, s, "full")[W - 1:]
        if ac[0] <= 0: continue
        ac /= ac[0]; per.append(ac[RATE // 400:RATE // 80].max())
    r = dict(dur=len(x) / RATE, onset=onset, gap=best * .01, rms=db(np.sqrt((act ** 2).mean())), peak=db(np.abs(x).max()),
             cen=cen, flat=flat, per=float(np.percentile(per, 90)) if per else 0.0)
    h = round(.5 * RATE)
    r["edge"] = db(np.sqrt((x[-h:] ** 2).mean())) - db(np.sqrt((x[:h] ** 2).mean()))
    q = round(.25 * RATE); seg = [db(np.sqrt((x[i:i + q] ** 2).mean())) for i in range(0, len(x) - q, q)]
    r["stab"] = float(np.std(seg))
    return r

if __name__ == "__main__":
    files = [Path(a) for a in sys.argv[1:]] or sorted((HERE / "raw").glob("*.wav"))
    print("take                dur  onset  gap   rms   peak  cen    flat  per   edge  stab")
    for p in files:
        r = stats(load(p))
        print(f"{p.stem:18s} {r['dur']:4.2f} {r['onset']:5.2f} {r['gap']:4.2f} {r['rms']:6.1f} {r['peak']:5.1f} "
              f"{r['cen']:6.0f} {r['flat']:5.2f} {r['per']:4.2f} {r['edge']:5.1f} {r['stab']:4.1f}")
