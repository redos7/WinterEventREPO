"""Master the Unity AI firecracker takes in sounds/ into Audio/fx_petard_*.wav (44.1 kHz mono 16-bit).
Each take is cut from just before its onset to where it has died away, faded, and brought to a gated RMS
target under a peak ceiling. The fuse hiss is a loop: its tail is cross-faded into its head.
Run: python3 Authoring/petard225/master_sounds.py   (needs ffmpeg)
"""
import json, math, subprocess, hashlib, wave
from array import array
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RATE = 44100
# name: (target gated RMS dBFS, peak ceiling dBFS, max seconds, loop)
TRACKS = {
    "fuse_hiss": (-24, -4, 1.5, True),
    "bang_1": (-13, -1, 1.3, False), "bang_2": (-13, -1, 1.3, False),
    "bang_3": (-13, -1, 1.3, False), "bang_4": (-13, -1, 1.3, False),
    "thump": (-17, -2, 1.0, False), "fizzle": (-21, -3, 1.8, False), "paper_tear": (-19, -2, 0.8, False),
}

# Seconds of a take's quiet lead-in that is not part of the event (the tear proper starts at 0.35 s).
SKIP = {"paper_tear": 0.33}

def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "s16le", "-"],
                         stdout=subprocess.PIPE, check=True).stdout
    a = array("h"); a.frombytes(raw); return [x / 32768 for x in a]

def db(x): return 20 * math.log10(max(x, 1e-9))

def master(name, target, ceiling, longest, loop):
    s = load(HERE / "sounds" / f"{name}.wav")
    peak = max(abs(x) for x in s)
    if loop:
        body = s[int(0.1 * RATE):int((0.1 + longest) * RATE)]  # the take's steady part (a flare at 1.7 s left out)
        fade = int(0.25 * RATE)
        head, tail = body[:fade], body[-fade:]
        body = body[fade:-fade] + [tail[i] * (1 - i / fade) + head[i] * (i / fade) for i in range(fade)]
    else:
        lead = int(SKIP.get(name, 0) * RATE)
        onset = next(i for i, x in enumerate(s) if i >= lead and abs(x) > peak * 0.12)
        start = max(0, onset - int(0.004 * RATE))
        win = int(0.02 * RATE)
        env = [max(abs(x) for x in s[i:i + win]) for i in range(start, len(s), win)]
        end = start + win * (max(i for i, e in enumerate(env) if e > peak * 0.008) + 1)
        end = min(end, start + int(longest * RATE))
        body = s[start:end]
        out = int(min(0.12, 0.3 * len(body) / RATE) * RATE)
        for i in range(out): body[-out + i] *= (1 - i / out) ** 2
    top = max(abs(y) for y in body)
    gate = [x for x in body if abs(x) > top * 0.05]
    rms = math.sqrt(sum(x * x for x in gate) / max(1, len(gate)))
    gain = 10 ** ((target - db(rms)) / 20)
    p = max(abs(x) for x in body) * gain
    if db(p) > ceiling: gain *= 10 ** ((ceiling - db(p)) / 20)
    pcm = array("h", [max(-32767, min(32767, int(x * gain * 32767))) for x in body])
    dest = ROOT / "Audio" / f"fx_petard_{name}.wav"
    with wave.open(str(dest), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes(pcm.tobytes())
    return {"seconds": round(len(body) / RATE, 3), "gain_db": round(db(gain), 2), "peak_dbfs": round(db(max(abs(x) for x in body) * gain), 2),
            "source_sha256": hashlib.sha256((HERE / "sounds" / f"{name}.wav").read_bytes()).hexdigest(),
            "sha256": hashlib.sha256(dest.read_bytes()).hexdigest()}

if __name__ == "__main__":
    report = {n: master(n, *t) for n, t in TRACKS.items()}
    (HERE / "mastering.json").write_text(json.dumps(report, indent=1))
    for n, r in report.items(): print(n, r["seconds"], r["gain_db"], r["peak_dbfs"])
