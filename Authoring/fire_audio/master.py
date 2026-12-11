"""Master the chosen Unity AI fire takes in raw/ to Audio/fire_<cue>.wav. Requires ffmpeg and ffprobe only.
Run: python3 Authoring/fire_audio/master.py
Optional regions.json maps a cue to [start_seconds, end_seconds] in its untrimmed raw take.
Take choice (PICKS) was made with analyze.py metrics (onset, internal silence, level stability,
spectral flatness/centroid, periodicity as a voice/music guard); the rejected takes stay in raw/.
"""
import argparse
from array import array
import hashlib
import json
import math
from pathlib import Path
import subprocess
import sys
import tempfile
import shutil
import wave

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RATE = 44100
# cue: (title, take, gated RMS target dBFS, true-peak ceiling dBTP, loop crossfade seconds or None, max crest dB or None)
# Max crest: crackle peaks above (gated RMS + crest) are pulled down with a fast look-ahead limiter on the whole
# raw take (before the loop fold, so the wrap stays contiguous), otherwise the true-peak ceiling caps loudness.
TRACKS = {
    "camp_loop":    ("Костёр — горение",               1, -23.0, -2.2, .40, 17),
    "hearth_loop":  ("Камин — горение",                2, -24.0, -2.2, .40, 20),
    "stove_loop":   ("Печка/жаровня — гул",            4, -24.0, -2.5, .30, 20),
    "hiss":         ("Снежок в огонь — шипение",       1, -18.5, -2.2, None, None),
    "sizzle_big":   ("Большой ком снега — тушение",     2, -19.0, -2.2, None, 17),
    "feed":         ("Полено в костёр",                 2, -18.5, -2.2, None, None),
    "snuff":        ("Свеча — задуть",                  1, -20.0, -2.5, None, None),
    "light":        ("Свеча — зажечь от бенгальского", 1, -19.5, -2.5, None, 17),
    "catch_small":  ("Маршмеллоу вспыхнул",             1, -19.0, -2.2, None, None),
    "spark_fizzle": ("Бенгальский огонь в снег",        1, -19.0, -2.2, None, None),
}

def run(args, src=None):
    return subprocess.run(args, input=src, stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=True).stdout
def floats(data):
    x = array('f'); x.frombytes(data)
    if sys.byteorder != "little": x.byteswap()
    return x
def le_bytes(x):
    if sys.byteorder == "little": return x.tobytes()
    r = x[:]; r.byteswap(); return r.tobytes()
def rms(x): return math.sqrt(sum(v * v for v in x) / max(1, len(x)))
def db(x): return round(20 * math.log10(max(1e-10, x)), 2)
def env(x, step): return [rms(x[i:i + step]) for i in range(0, len(x), step)]
def active_power(x):
    b = env(x, round(.02 * RATE)); gate = max(b) * .10
    return rms([v for v in b if v > gate])
def sha(b): return hashlib.sha256(b).hexdigest()

def decode(path):
    meta = json.loads(run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries",
                           "stream=channels,sample_rate", "-of", "json", str(path)]))["streams"][0]
    pcm = floats(run(["ffmpeg", "-nostdin", "-v", "error", "-i", str(path), "-map", "0:a:0", "-ac", "1",
                      "-af", "highpass=f=30", "-ar", str(RATE), "-f", "f32le", "pipe:1"]))
    if len(pcm) < .035 * RATE or max(map(abs, pcm)) < .0001: raise ValueError("Empty take " + str(path))
    return pcm, {"sample_rate": meta["sample_rate"], "channels": meta["channels"]}

def region(x, manual):
    if manual:
        a, b = [round(float(v) * RATE) for v in manual]
    else:
        step = round(.004 * RATE); lv = env(x, step); top = max(lv)
        a = max(0, next(i for i, v in enumerate(lv) if v >= top * .021) * step - round(.010 * RATE))
        end = max(i for i, v in enumerate(lv) if v >= top * .006)
        b = min(len(x), (end + 1) * step + round(.04 * RATE))
    return x[a:b], a, b

def fade(x):
    n = min(round(.0008 * RATE), len(x) // 5); m = min(round(.03 * RATE), len(x) // 4)
    for i in range(n): x[i] *= .5 - .5 * math.cos(i * math.pi / max(1, n - 1))
    for i in range(m): x[-1 - i] *= .5 - .5 * math.cos(i * math.pi / max(1, m - 1))

def make_loop(x, xfade):
    # Unity "loop=true" takes are already near-seamless; still drop the first/last 0.2 s and fold the
    # tail over the head with a correlation-compensated equal-power crossfade, so the wrap is made of
    # contiguous source material on both sides.
    margin = round(.2 * RATE); s = x[margin:len(x) - margin]
    n = round(xfade * RATE); head, tail = s[:n], s[-n:]
    h, t = rms(head), rms(tail)
    corr = max(0., min(1., sum(a * b for a, b in zip(head, tail)) / max(1e-12, n * h * t)))
    splice = array('f')
    for i, (a, b) in enumerate(zip(tail, head)):
        ph = i / (n - 1) * math.pi / 2; wa, wb = math.cos(ph), math.sin(ph)
        splice.append((a * wa + b * wb) / math.sqrt(1 + 2 * corr * wa * wb))
    seq = s[n:-n] + splice
    # Rotate so the file boundary falls on a quiet zero-ish sample pair (interior of the source).
    j = min(range(1, round(.05 * RATE)), key=lambda k: abs(seq[k]) + abs(seq[k - 1]))
    return seq[j:] + seq[:j], {"crossfade_s": round(n / RATE, 3), "end_margin_s": round(margin / RATE, 3),
                               "head_tail_corr": round(corr, 3)}

def seam_report(pcm):
    w = round(.05 * RATE); x = [v / 32768 for v in pcm]
    wrap = x[-w:] + x[:w]
    lv = [db(rms(x[i:i + w])) for i in range(0, len(x) - w, w)]
    mean = sum(lv) / len(lv); spread = (sum((v - mean) ** 2 for v in lv) / len(lv)) ** .5
    return {"seam_step_dbfs": db(abs(pcm[0] - pcm[-1]) / 32768),
            "seam_rms_dbfs": db(rms(wrap)), "body_50ms_rms_mean_dbfs": round(mean, 2),
            "body_50ms_rms_std_db": round(spread, 2),
            "seam_level_jump_db": round(db(rms(x[:w])) - db(rms(x[-w:])), 2)}

def true_peak(x):
    up = floats(run(["ffmpeg", "-v", "error", "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-i", "pipe:0",
                     "-af", f"aresample={RATE * 4}", "-f", "f32le", "pipe:1"], le_bytes(x)))
    return max(max(map(abs, x)), max(map(abs, up)))

def lufs(path):
    err = subprocess.run(["ffmpeg", "-nostdin", "-i", str(path), "-af", "ebur128=peak=true", "-f", "null", "-"],
                         stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True).stderr
    vals = [l.split()[1] for l in err.splitlines() if l.strip().startswith("I:")]
    return float(vals[-1]) if vals else None

def write_wav(path, pcm):
    with wave.open(str(path), "wb") as o:
        o.setparams((1, 2, RATE, 0, "NONE", "not compressed")); o.writeframes(le_bytes(pcm))

def limit(x, crest):
    peak = max(map(abs, x)); over = db(peak) - db(active_power(x)) - crest
    if over <= 0: return x, 0.0
    norm = array('f', (v / peak for v in x))
    lim = 10 ** (-over / 20)
    out = floats(run(["ffmpeg", "-v", "error", "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-i", "pipe:0", "-af",
                      f"alimiter=limit={max(.0625, lim):.5f}:attack=2:release=50:level=0:asc=1",
                      "-f", "f32le", "pipe:1"], le_bytes(norm)))
    return out, round(over, 2)

def master(key, src, dst, override):
    title, take, target, ceiling, xfade, crest = TRACKS[key]
    full, meta = decode(src)
    if crest: full, info_lim = limit(full, crest)
    info = {"take": src.name, "source_sha256": sha(src.read_bytes()), "source": meta,
            "source_seconds": round(len(full) / RATE, 4)}
    if crest: info["limiter_reduction_db"] = info_lim
    if xfade:
        clip, info["loop"] = make_loop(full, xfade)
    else:
        clip, a, b = region(full, override); fade(clip)
        info["region_s"] = [round(a / RATE, 4), round(b / RATE, 4)]
    gain = min(10 ** (target / 20) / max(active_power(clip), 1e-10), 10 ** (ceiling / 20) / true_peak(clip))
    pcm = array('h', (max(-32768, min(32767, round(v * gain * 32767))) for v in clip))
    write_wav(dst, pcm)
    scaled = array('f', (v / 32768 for v in pcm)); peak = db(true_peak(scaled))
    if peak > ceiling + .07: raise ValueError("Inter-sample peak too high in " + key)
    info.update(duration_s=round(len(pcm) / RATE, 4), gain_db=db(gain), active_rms_dbfs=db(active_power(scaled)),
                integrated_lufs=lufs(dst), true_peak_dbtp=peak, bytes=dst.stat().st_size, sha256=sha(dst.read_bytes()))
    if xfade: info["loop"].update(seam_report(pcm))
    return info

def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--raw", type=Path, default=HERE / "raw"); ap.add_argument("--audio", type=Path, default=ROOT / "Audio")
    args = ap.parse_args()
    r = HERE / "regions.json"; overrides = json.loads(r.read_text()) if r.exists() else {}
    report = {}
    with tempfile.TemporaryDirectory() as folder:
        tmp = Path(folder)
        for key, (_, take, *_rest) in TRACKS.items():
            src = args.raw / f"{key}_t{take}.wav"
            if not src.is_file(): ap.error("Missing take " + str(src))
            report[key] = master(key, src, tmp / f"fire_{key}.wav", overrides.get(key))
        for key in TRACKS: shutil.copyfile(tmp / f"fire_{key}.wav", args.audio / f"fire_{key}.wav")
    (HERE / "mastering.json").write_text(json.dumps({"sample_rate": RATE, "mono": True, "tracks": report},
                                                    ensure_ascii=False, indent=2) + "\n")
    total = 0
    for key, s in report.items():
        total += s["bytes"]; seam = s.get("loop", {})
        print(f"fire_{key}.wav {s['duration_s']:.2f}s {s['bytes']/1024:.0f}KB rms {s['active_rms_dbfs']} "
              f"I {s['integrated_lufs']} LUFS tp {s['true_peak_dbtp']}"
              + (f" seam jump {seam['seam_level_jump_db']} dB step {seam['seam_step_dbfs']}" if seam else ""))
    print(f"total {total/1048576:.2f} MB")

if __name__ == "__main__": main()
