#!/usr/bin/env python3
"""Stills of the bar without Unity: still.py <out dir> <view,view,..|all> [width height samples]. One core. It bakes the light first if shapes or lamps are newer than the bake.
SIGN=a.sign,b.sign: one still for each, with this name over the bar (ci/sign-tests writes such files with the mod's own BarScript) instead of the sign that lit the bake."""
import hashlib, math, os, pathlib, sys, time
sys.dont_write_bytecode = True; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
from PIL import Image
import plan as B, room, goods, outside, estate, ray, look
from shapes import K, Soup
WORK = pathlib.Path("/Users/server/dpw-033-notes/bar/work")
VIEWS = {  # eye, looks at, how wide (degrees, upright)
    "door": ((8.95, 1.55, -1.30), (13.6, 1.35, 1.6), 60), "counter": ((12.1, 1.52, -1.45), (12.4, 1.45, 3.4), 60), "stool": ((10.9, 1.50, .35), (12.6, 1.42, 3.8), 58), "bartender": ((12.2, 1.55, 3.10), (12.6, 1.05, -3.2), 64), "street": ((16.6, 1.55, -4.2), (11.2, 1.45, 1.8), 62), "hearth": ((11.2, 1.45, -1.2), (14.1, .95, -5.6), 58), "bend": ((16.45, 1.6, -.55), (12.0, 1.25, 3.3), 60), "top": ((11.0, 1.66, .55), (12.0, 1.0, 1.75), 56), "above": ((12.85, 3.2, -5.7), (12.85, .4, 1.4), 74), "sign": ((12.13, 3.02, 1.60), (12.13, 3.09, 3.66), 27), "bench": ((13.6, 1.5, -.6), (9.4, 1.05, -5.2), 60), "back": ((11.4, 1.5, 2.7), (10.6, 1.35, 4.), 62), "shelf": ((10.1, 1.62, 2.95), (10.1, 1.55, 4.), 52), "hall": ((3.6, 1.55, -2.9), (9.0, 1.45, -1.0), 62), "way": ((6.6, 1.55, -1.75), (11.5, 1.35, -.4), 66), "east": ((24.5, 1.7, 2.2), (15.5, 1.7, -2.4), 60), "outdoor": ((22.5, 1.5, -6.5), (16.6, 1.9, -1.2), 62), "air": ((24., 9., -9.), (12.8, 1., -1.), 50)}
def lamps(moon=True):
    L = []; kinds = dict(down=1, wall=2, fire=3)
    for name, x, y, z, c, s, r, k in B.lamps: L.append([x, y, z, *(np.array(c) * s), r, kinds[k], 0, 0, 0, 0, 0])
    b = B.BACK   # the lit walls behind the bottles, the resin's glow, the strip of light under the counter's nose, the windows
    for a, c in b["bays"]:
        for y in (1.10, 1.50, 1.90, 2.30, 2.65): L.append([(a + c) / 2, y, B.N - .02, *(np.array((1., .64, .34)) * .12), .25, 4, 0, 0, -1, (c - a) / 2, .18])
    line, out, _ = room.even(room.front(.30), .55)
    for (x, z), (nx, nz) in zip(line, out): L.append([x + nx * .012, .955, z + nz * .012, *(np.array((1., .60, .28)) * .034), .05, 1, 0, 0, 0, 0, 0]); L.append([x - nx * .08, 1.045, z - nz * .08, *(np.array((.62, .86, 1.)) * .030), .10, 0, 0, 0, 0, 0, 0])
    x0, x1 = b["mirror"]["x"] - .9, b["mirror"]["x"] + .9
    for x in np.linspace(x0, x1, 4): L.append([x, 1.02, B.N - .16, *(np.array((.62, .86, 1.)) * .020), .10, 0, 0, 0, 0, 0, 0])
    L.append([*b["sign"][:1], b["sign"][1], B.N - .36, *(np.array((.40, .80, 1.)) * .20), .5, 4, 0, 0, -1, 1.2, .12])
    for w, c, half, sill, spring in B.WINDOWS: q = room.WALLS[w]; p = q.at(q.s(c), (sill + spring + half) / 2, .02); hall = w == "west"; L.append([*p, *(np.array((1., .52, .22) if hall else (.30, .48, 1.)) * (.05 if hall else .085)), .3, 4, *q.n, half, .5])
    if not goods.PLACED: q = {"glass": Soup(), "bottles": Soup()}; goods.shelves(q["bottles"], Soup())
    for k, x, y, z, t in goods.PLACED[:len(goods.PLACED)]: c = np.array(goods.KINDS[k][2]) * goods.KINDS[k][3]; L.append([x, y + .055, z - goods.wide(k) - .03, *(c * (.0060 if y < 1.2 else .0045)), .05, 0, 0, 0, 0, 0, 0])
    if any(v in "".join(sys.argv[2:3]) for v in ("hall", "way")): L += [[x, 3.0, z, *(np.array((1., .62, .31)) * 1.1), .1, 0, 0, 0, 0, 0, 0] for x, z in ((6.6, -5.4), (6.6, -1.8), (6.6, 1.8), (2.5, -3.), (2.5, 2.))]
    if moon: L.append([0, 0, 0, *(np.array((.74, .84, 1.)) * .56), 0, 5, 0, math.sin(.48), math.cos(.48), 0, 0])
    for z in (B.STREET["z"][0] - .20, B.STREET["z"][1] + .20): L.append([B.E + B.WALL + .13, 1.94, z, *(np.array(B.warm) * .55), .08, 0, 0, 0, 0, 0, 0])
    for w, c, half, sill, spring in B.WINDOWS: q = room.WALLS[w]; L.append([*q.at(q.s(c), (sill + spring + half) / 2, -B.WALL - .02), *(np.array((1., .50, .20)) * .16), .3, 4, *(-q.n), half, .5])
    return np.array(L, float)
def sheet():
    p = WORK / "sheet.png"
    if p.exists(): a = np.asarray(Image.open(p).convert("RGBA"), float) / 255; a = a.copy(); a[..., :3] = np.where(a[..., :3] <= .04045, a[..., :3] / 12.92, ((a[..., :3] + .055) / 1.055) ** 2.4); return a.astype(np.float32)
    a = np.zeros((8, 8, 4), np.float32); a[..., :3] = .4; return a
def ferns(): return np.asarray(Image.open(WORK / "ferns.png").convert("L"), np.float32) / 255
def tangents(P, U):
    e1, e2, d1, d2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0], U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]; det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; ok = np.abs(det) > 1e-12; det = np.where(ok, det, 1); du = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det[:, None]; dv = (e2 * d1[:, :1] - e1 * d2[:, :1]) / det[:, None]
    f = lambda v: v / np.maximum((v * v).sum(1), 1e-12)[:, None] * ok[:, None]; return np.stack([f(du) * np.linalg.norm(du, axis=1)[:, None], f(dv) * np.linalg.norm(dv, axis=1)[:, None]], 1)
def hung(path):
    """The sign as the mod bends it, and the light the mod gives it (BarLook.Bend has the same numbers)."""
    d = pathlib.Path(path).read_bytes(); n, t = np.frombuffer(d, np.int32, 2); p = np.frombuffer(d, np.float32, 3 * n, 8).reshape(-1, 3).astype(float); q = np.frombuffer(d, np.float32, 3 * n, 8 + 12 * n).reshape(-1, 3).astype(float); of = np.frombuffer(d, np.uint8, n, 8 + 24 * n); f = np.frombuffer(d, np.int32, t, 8 + 25 * n).reshape(-1, 3); c = np.array([(1., .70, .34), (.40, .80, 1.), goods.IRON, goods.BRASS])[of]; w = np.c_[np.array([1.9, 1.7, 0, 0])[of], np.zeros(n)]; m = np.array([K["neon"], K["neon"], K["iron"], K["brass"]], np.int32)[of]
    south, above, below, wall = np.array([(.192, .117, .073, .85), (.100, .064, .031, .31), (.183, .121, .071, .42), (.007, .007, .003, .02)]); s = q * q; l = np.where(q[:, 2:] < 0, south, wall) * s[:, 2:] + np.where(q[:, 1:2] > 0, above, below) * s[:, 1:2] + (above + below) / 2 * s[:, :1]; l[of == 3, 3] = .57; return p[f], q[f], np.zeros((len(f), 3, 2)), w[f], c[f], m[f[:, 0]], l[f].astype(np.float32)
CLEAR = [K[k] for k in ("glass", "lamp", "bulb", "neon", "pane", "liquid", "mirror")]
QUICK = "QUICK" in os.environ
def bake(P, N, U, W, C, M, moon=True, rays=48 if QUICK else 140, shadows=1 if QUICK else 3, thrown=1 if QUICK else 2):
    """Light at every corner. Kept beside the notes by what it was made from."""
    L = lamps(moon); key = hashlib.sha1(b"".join([P.astype(np.float32).tobytes(), N.astype(np.float32).tobytes(), C.astype(np.float32).tobytes(), M.tobytes(), W.astype(np.float32).tobytes(), b"2", L.tobytes(), (pathlib.Path(__file__).parent / "ray.py").read_bytes(), bytes([rays, shadows, thrown])])).hexdigest()[:16]; f = WORK / ("bake-" + key + ".npy"); solid = ~np.isin(M, CLEAR); t = time.time(); sc = ray.Scene(P, solid)
    if f.exists(): return sc, np.load(f)
    V = P.reshape(-1, 3); Q = N.reshape(-1, 3); keyv = np.unique(np.round(np.c_[V * 1e3, Q * 50]).astype(np.int64), axis=0, return_index=True, return_inverse=True); at, back = keyv[1], keyv[2].ravel(); v, n = V[at].astype(float), Q[at].astype(float); print("bake: %d triangles, %d corners, %d lamps" % (len(P), len(v), len(L)), flush=True)
    s = ray.straight(v, n, L, sc.pack, shadows); print("  straight %.0f s" % (time.time() - t), flush=True); tint = C.mean(1); tint = np.where(np.isin(M, [K["mirror"], K["glass"]])[:, None], .6, np.where((M == K["resin"])[:, None], .06, tint))[sc.order]; glow = np.zeros((len(P), 3)); e = np.isin(M, [K["lamp"], K["bulb"], K["neon"]]); glow[e] = (C * W[..., :1]).mean(1)[e] * .35; glow[M == K["ember"]] = (.5, .15, .02); r = M == K["resin"]; glow[r] = np.array((.30, .42, .50)) * W[r].mean(1)[:, 1:] * .6; g = M == K["pane"]; glow[g] = np.where(W[g].mean(1)[:, 1:] > .5, np.array([[.26, .125, .05]]), np.array([[.04, .085, .21]])); glow = glow[sc.order]; total = s.copy(); ao = None; cur = s
    for k in range(thrown):
        lt = total[back].reshape(-1, 3, 3)[sc.order] if k else s[back].reshape(-1, 3, 3)[sc.order]; b = ray.thrown(v, n, sc.pack, lt.astype(np.float64), tint.astype(np.float64), glow, rays, 1.2, np.array([.012, .02, .045])); total = s + b[:, :3]; ao = b[:, 3]; print("  thrown back %d: %.0f s" % (k + 1, time.time() - t), flush=True)
    peak = total.max(1, keepdims=True); total = total * np.where(peak > 1, (1 + .35 * np.log(np.maximum(peak, 1))) / np.maximum(peak, 1), 1); out = np.c_[total, ao][back].reshape(-1, 3, 4).astype(np.float32); [q.unlink() for q in WORK.glob("bake-*.npy") if time.time() - q.stat().st_mtime > 86400 * 3]; np.save(f, out); return sc, out
def main():
    out = pathlib.Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True); names = list(VIEWS) if sys.argv[2] == "all" else sys.argv[2].split(","); w, h, spp = (int(v) for v in (sys.argv[3:6] + ["1280", "720", "6"][len(sys.argv) - 3:])); t = time.time(); parts = room.build(); goods.build(parts); parts["outside"] = outside.build(); within = not any(n in ("hall", "way", "outdoor", "air", "east") for n in names); parts["stage"] = Soup() if within else estate.ground(); parts["estate"] = Soup() if within else estate.build(); print({k: v.count for k, v in parts.items()}, "%.0f s" % (time.time() - t), flush=True); A = [p.arrays() for p in parts.values()]; P, N, U, W, C, M = (np.concatenate(a) for a in zip(*A)); sc, light = bake(P, N, U, W, C, M); signs = [s for s in os.environ.get("SIGN", "").split(",") if s]; at = sum(len(a[0]) for a in A[:list(parts).index("sign")]); own = (P, N, U, W, C, M, light)
    for which in signs or [None]:
        if which: new = hung(which); P, N, U, W, C, M, light = (np.concatenate([a[:at], a[at + parts["sign"].count:], b]) for a, b in zip(own, new)); sc = ray.Scene(P, ~np.isin(M, CLEAR))
        draw(sc, (P, N, U, W, C, M, light), out, names, w, h, spp, "-" + pathlib.Path(which).stem if which else "")
def draw(sc, own, out, names, w, h, spp, more=""):
    P, N, U, W, C, M, light = own; o = sc.order; T = tangents(P, U); f = np.float32
    data = (P[o].astype(f), N[o].astype(f), U[o].astype(f), W[o].astype(f), C[o].astype(f), M[o], light[o].astype(f), T[o].astype(f)); back = np.array([B.N - .012, .90, 1.94, .20, B.BACK["bays"][0][1], B.BACK["bays"][1][0]]); sky = np.array([.012, .024, .060]); sh = sheet(); fern = ferns()
    for n in names:
        t = time.time(); eye, to, wide = VIEWS[n]; eye = np.array(eye, float); d = np.array(to, float) - eye; d /= np.linalg.norm(d); r = np.cross([0, 1, 0], d); r /= np.linalg.norm(r); u = np.cross(d, r); img = look.picture(sc.pack, data, sh, fern, back, eye, d, r, u, math.tan(math.radians(wide / 2)), w, h, spp, sky, 0, h); Image.fromarray(look.finish(img)).save(out / (n + more + ".jpg"), quality=92); print(n, "%.0f s" % (time.time() - t), flush=True)
if __name__ == "__main__": main()
