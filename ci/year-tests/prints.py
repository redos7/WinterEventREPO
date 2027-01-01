"""The year on the printed sheets as the mod composes it (Mod/YearPrints.cs), held against the same sheets printed with that year in one go.

    python3 ci/year-tests/prints.py DIR [years ...]      wants GameManaged (Newtonsoft), dotnet, Chrome; leaves DIR/compare.png: printed above, composed below"""
import subprocess, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
ROOT = Path(__file__).resolve().parents[2]; out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True); years = sys.argv[2:] or ["2027", "2028", "2031", "2046", "2059", "2080"]
im = Image.open(ROOT / "Mod/StallShow/year.jpg").convert("RGB"); (out / "year.raw").write_bytes(np.int32(im.size).tobytes() + im.tobytes())
for n in ("year.json", "year-ink.bin", "show.bin"): (out / n).write_bytes((ROOT / "Mod/StallShow" / n).read_bytes())
subprocess.run([sys.executable, str(ROOT / "Authoring/StallShow/year.py"), "--whole", str(out), *(y for y in years if not (out / (y + "-postmark-card-back.png")).exists())], check=True, stdout=subprocess.DEVNULL)
subprocess.run(["dotnet", "run", "--project", str(ROOT / "ci/year-tests"), "-c", "Release", "--", str(out), *years], check=True)
rows = []; worst = {}
for y in years:
    pairs = []
    for p in sorted(out.glob(y + "-*.png")):
        b = p.with_suffix(".raw").read_bytes(); w, h = np.frombuffer(b[:8], np.int32); made = np.frombuffer(b[8:], np.uint8).reshape(h, w, 3); whole = np.asarray(Image.open(p).convert("RGB")); d = np.abs(made.astype(int) - whole); key = p.stem[5:]
        worst.setdefault(key, []).append((int(np.percentile(d, 99)), int(d.max()), float(d.mean()))); pairs.append((whole, made))
    tall = max(a.shape[0] for a, _ in pairs); row = Image.new("RGB", (sum(a.shape[1] + 4 for a, _ in pairs), tall * 2 + 8)); x = 0
    for a, b in pairs: row.paste(Image.fromarray(a), (x, 0)); row.paste(Image.fromarray(b), (x, tall + 4)); x += a.shape[1] + 4
    rows.append(row)
sheet = Image.new("RGB", (max(r.width for r in rows), sum(r.height for r in rows))); y = 0
for r in rows: sheet.paste(r, (0, y)); y += r.height
sheet.save(out / "compare.png")
for k, v in worst.items(): print("%-24s mean %.2f, 99%% of it within %d, most %d" % (k, max(q[2] for q in v), max(q[0] for q in v), max(q[1] for q in v)))


# ---- the glasses: what the mod bends, against the script they were modelled with (every corner has one of the other's close by, with the same normal and the same place along its tube)
sys.path.insert(0, str(ROOT / "Authoring/StallShow")); import models  # noqa: E402
from scipy.spatial import cKDTree  # noqa: E402
def mesh(path):
    b = path.read_bytes(); n = int(np.frombuffer(b[:4], np.int32)[0]); at = 4; take = lambda k, t, w: np.frombuffer(b[at:at + k * w], t); pos = take(n * 3, np.float32, 4).reshape(-1, 3); at += n * 12; nrm = take(n * 3, np.float32, 4).reshape(-1, 3); at += n * 12; uv = take(n * 2, np.float32, 4).reshape(-1, 2); at += n * 8; col = take(n * 4, np.uint8, 1).reshape(-1, 4); at += n * 4; subs = []; k = int(take(1, np.int32, 4)[0]); at += 4
    for _ in range(k): c = int(take(1, np.int32, 4)[0]); at += 4; subs.append(take(c, np.int32, 4).reshape(-1, 3)); at += c * 4
    return pos, nrm, uv, col, subs
bad = 0
for y in years:
    far = models.glasses(True, int(y), []); both = {**models.glasses(seen=[], year=int(y)), "GlassesGasFar": far["GlassesGas"], "GlassesAuraFar": far["GlassesAura"]}
    for name, m in both.items():
        pos, nrm, uv, col, subs = mesh(out / ("%s-%s.mesh" % (y, name))); key = lambda p, n, u: np.c_[p, n * .01, u * .02]; d, i = cKDTree(key(m["pos"], m["nrm"], m["uv"])).query(key(pos, nrm, uv)); back, _ = cKDTree(key(pos, nrm, uv)).query(key(m["pos"], m["nrm"], m["uv"])); off = np.linalg.norm(pos - m["pos"][i], axis=1).max() * 1000; tris = sum(len(t) for t in subs), sum(len(t) for t in m["subs"].values())
        faces = np.concatenate(subs); f = np.cross(pos[faces[:, 1]] - pos[faces[:, 0]], pos[faces[:, 2]] - pos[faces[:, 0]]); inward = int((np.einsum("ij,ij->i", f, nrm[faces].sum(1)) < -1e-12).sum()); ok = len(pos) == len(m["pos"]) and tris[0] == tris[1] and off < .05 and d.max() < .0005 and back.max() < .0005 and not inward; bad += not ok
        if not ok or y == years[0]: print("%s %-12s %5d corners (%d), %5d triangles (%d), at most %.4f mm off, %.5f with normal and uv, %d inside out%s" % (y, name, len(pos), len(m["pos"]), *tris, off, max(d.max(), back.max()), inward, "" if ok else "   WRONG"))
print("glasses: all as the script models them" if not bad else "glasses: %d WRONG" % bad); sys.exit(bad)
