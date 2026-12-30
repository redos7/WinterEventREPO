"""python3.13 voice.py: the recorded lines (dpw-033-notes/mouse-king/voices/final) -> Mod/Prison/king-voice-<ru|en>.bin (KNV1), Mod/Prison/king-lines.json (texts and how each is said), Server/data/king_lines.json (how long each takes at most).

KNV1: magic, rate, count; then per line: number, samples, first accent, second accent (seconds), mouth steps (60 a second); after that all lines' mouth (open, wide, teeth as bytes) and sound (IMA ADPCM, 4 bits, each line begins anew at 0)."""
import json, pathlib, struct, subprocess, sys
import numpy as np
from mouth import track
ROOT = pathlib.Path(__file__).resolve().parents[3]; FINAL = pathlib.Path('/Users/server/dpw-033-notes/mouse-king/voices/final'); RATE = 24000  # as quiet as 32000 (speech over noise 17 to 25 dB either way), 4 MiB less; what is lost lies above 11 kHz
STEPS = [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767]
INDEX = [-1, -1, -1, -1, 2, 4, 6, 8]

# how he says it (clips/say.py)
SAY = dict(
    proud=[1, 18, 19, 38, 54, 58, 59, 78, 86, 101, 108, 142, 202, 205, 213], scorn=[4, 11, 13, 21, 26, 30, 36, 42, 43, 53, 72, 81, 83, 84, 92, 98, 106, 111, 124, 129, 209],
    whisper=[8, 39, 45, 75, 110, 113, 114, 210, 211, 212, 215], outrage=[9, 20, 27, 28, 29, 40, 44, 49, 74, 93, 118, 133], ask=[3, 6, 7, 32, 57, 70, 71, 82, 89, 97, 99, 126, 134, 141, 204],
    sad=[14, 35, 37, 47, 80, 96, 103, 122, 125, 128, 143, 203], command=[15, 23, 52, 62, 65, 90, 94, 95, 115, 116, 137, 207, *range(301, 321)], joy=[12, 46, 50, 64, 76, 85, 88, 112, 119, 130, 132, 201],
    teach=[10, 16, 22, 25, 41, 61, 66, 68, 73, 87, 100, 102, 105, 123, 138], sly=[5, 17, 31, 33, 34, 69, 79, 91, 109, 127, 135, 136, 139, 140, 208, 214], scared=[56, 63, 67, 77], dream=[2, 48, 51, 55, 60, 104, 107, 117, 120, 121, 131, 206])
WHISPERED, SHOUTED = {8, 39, 45, 57, 75, 79, 110, 114, 210, 211, 212, 215}, {40, 41, 49, 50, 65, 90, 109, 115, 116, 118, 207}


def adpcm(x):
    """16 bit -> one nibble a sample."""
    out = bytearray((len(x) + 1) // 2); p = i = 0
    for n, s in enumerate(x.tolist()):
        st = STEPS[i]; d = s - p; c = 0
        if d < 0: c = 8; d = -d
        e = st >> 3
        if d >= st: c |= 4; d -= st; e += st
        if d >= st >> 1: c |= 2; d -= st >> 1; e += st >> 1
        if d >= st >> 2: c |= 1; e += st >> 2
        p = max(-32768, min(32767, p - e if c & 8 else p + e)); i = max(0, min(88, i + INDEX[c & 7])); out[n >> 1] |= c << (4 if n & 1 else 0)
    return bytes(out)


LIFT = 5.5
LATER = {str(n) for n in (*range(46, 55), *range(116, 122))}  # said only when he comes along at an escape: not in the package before he can
CUT = {'sneeze-1': .56}  # silence in front, so that every take of a sneeze bursts after the same 1.1 s


def lifted(x, rate):
    """16 bit, LIFT dB louder, no peak above -1 dBFS: a limiter that sees 6 ms ahead (his source plays at full volume already, and in a mine at work the picks reach -24 dB where speech lies: work/voiceband.py)."""
    y = x.astype(np.float64) / 32768 * 10 ** (LIFT / 20); h = rate // 1000; n = -(-len(y) // h); peak = np.abs(np.pad(y, (0, n * h - len(y)))).reshape(n, h).max(1); need = np.minimum(1, 10 ** (-1 / 20) / np.maximum(peak, 1e-9)); r = 6
    low = np.lib.stride_tricks.sliding_window_view(np.pad(need, r, mode='edge'), 2 * r + 1).min(1); w = np.hanning(2 * r + 1); soft = np.convolve(np.pad(low, r - 1, mode='edge'), w[1:-1] / w.sum(), 'valid')
    return (np.clip(y * np.interp(np.arange(len(y)), (np.arange(n) + .5) * h, soft), -.98, .98) * 32767).round().astype(np.int16)


def accents(path, m, secs):
    """The loud words of the first and of the last sentence: sentences are what stands between two gaps."""
    raw = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-i', str(path), '-ac', '1', '-ar', '12000', '-f', 'f32le', '-'], stdout=subprocess.PIPE, check=True).stdout; x = np.frombuffer(raw, np.float32); h = 200; e = np.sqrt((x[:len(x) // h * h].reshape(-1, h) ** 2).mean(1)); e = np.convolve(e, np.ones(7) / 7, 'same'); on = e > e.max() * .10; parts, a = [], None
    for i, v in enumerate([*on, False]):
        if v and a is None: a = i
        elif not v and a is not None:
            if parts and a - parts[-1][1] < 9: parts[-1][1] = i
            else: parts.append([a, i])
            a = None
    parts = [p for p in parts if p[1] - p[0] > 8] or [[0, len(e)]]; peak = lambda p: (p[0] + int(np.argmax(e[p[0]:p[1]]))) / 60
    first, last = peak(parts[0]), peak(parts[-1])
    if last - first < .55: last = max(first + .55, min(secs - .1, first + max(.55, (secs - first) * .6)))
    return round(first, 3), round(last, 3)


def main():
    index = json.load(open(FINAL / 'index.json')); said = {n: k for k, v in SAY.items() for n in v}; twice = [n for n in said if sum(n in v for v in SAY.values()) > 1]; assert not twice, twice; long, lines = {}, {}; sys.path.insert(0, str(ROOT))
    for lang in ('ru', 'en'):
        rows, mouths, sounds = [], b'', b''; own = {p.stem: p for p in (FINAL / lang).glob('*.wav')}
        # what has no words (chuckle-1, snore-2 ...) is the same in every language: from `shared`, or from wherever it was recorded
        for p in [*(FINAL / 'shared').glob('*.wav'), *FINAL.glob('ru/*-*.wav'), *FINAL.glob('en/*-*.wav')]: own.setdefault(p.stem, p)
        for n in LATER: own.pop(n, None)
        files = sorted(own.values(), key=lambda p: (not p.stem.isdigit(), int(p.stem) if p.stem.isdigit() else 0, p.stem))
        for p in files:
            name = p.stem; raw = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-i', str(p), '-ac', '1', '-ar', str(RATE), '-f', 's16le', '-'], stdout=subprocess.PIPE, check=True).stdout; x = np.frombuffer(raw, np.int16)[int(CUT.get(name, 0) * RATE):]; secs = len(x) / RATE; m = track(p, CUT.get(name, 0)); a, b = accents(p, m, secs)
            rows.append(struct.pack('<B', len(name)) + name.encode() + struct.pack('<IffI', len(x), a, b, len(m))); mouths += (np.stack([m[:, 0] * 255, m[:, 1] * 127 + 128, m[:, 2] * 255], 1)).round().clip(0, 255).astype('u1').tobytes(); sounds += adpcm(lifted(x, RATE))
            if name.isdigit(): long[name] = round(max(long.get(name, 0), secs), 2)
        out = struct.pack('<4s2I', b'KNV1', RATE, len(rows)) + b''.join(rows) + mouths + sounds; (ROOT / f'Mod/Prison/king-voice-{lang}.bin').write_bytes(out); print(lang, len(rows), 'sounds', round(len(out) / 1048576, 2), 'MB')
    # what the index does not name stands in the lists; a line that is spoken only in Russian is still read in English
    import re; told = {}; notes = FINAL.parents[1]
    for f in ('lines.md', 'lines2.md'):
        for n, ru, en in re.findall(r'(?m)^(\d+)\. (.*?) / (.*?) \[', (notes / f).read_text()): told[n] = (ru.replace('СТАРАЯ. ', ''), en)
    for n, ru, en in re.findall(r'(?m)^(\d+)\. ([^/\n\[]+) / ([^\n\[]+)$', (notes / 'lines.md').read_text().split('## Титулы')[1]): told[str(300 + int(n))] = (f'Встань, {ru.strip()}!', f'Rise, {en.strip()}!')
    for n in sorted({int(k) for l in ('ru', 'en') for k in index.get(l, {}) if k.isdigit()} | set(said)):
        k = str(n); t = lambda l: (index.get(l, {}).get(k) or {}).get('text') or told.get(k, ('', ''))[l == 'en']; lines[k] = [t('ru'), t('en'), said.get(n, 'teach'), 1 if n in WHISPERED else 2 if n in SHOUTED else 0]
    json.dump(lines, open(ROOT / 'Mod/Prison/king-lines.json', 'w'), ensure_ascii=False, indent=0); have = {**{k: 4. for k in lines}, **long}; json.dump(have, open(ROOT / 'Server/data/king_lines.json', 'w'), indent=0); miss = [k for k, v in lines.items() if not v[0] or not v[1]]; print(len(lines), 'lines; without a text in one language:', miss, '; without a way of saying it:', [k for k in lines if int(k) not in said])


if __name__ == '__main__': main()
