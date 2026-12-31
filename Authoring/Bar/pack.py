#!/usr/bin/env python3
"""The bar for the game: shapes and baked light -> Mod/Bar/bar.bin, the printed sheet, frost, and a picture all round the room for what brass and glass mirror. Read by Mod/BarLook.cs.

bar.bin: "BAR1", length of a head in JSON, the head, then for every mesh its streams, all of it deflated. A mesh's numbers are whole numbers over its own bounds, each told as the step from the
one before, low bytes and high bytes apart: that packs to a third."""
import io, json, os, pathlib, struct, sys, time, zlib
sys.dont_write_bytecode = True; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
from PIL import Image
import plan as B, room, goods, outside, ray, look, still, sheet
from shapes import K, KINDS, Soup, rot
OUT = pathlib.Path(__file__).resolve().parents[2] / "Mod/Bar"; blob = io.BytesIO(); head = dict(kinds=KINDS, meshes=[])
def octa(n):
    n = n / np.maximum(np.abs(n).sum(1), 1e-9)[:, None]; low = n[:, 2] < 0; s = np.where(n[:, :2] >= 0, 1., -1.); q = np.where(low[:, None], (1 - np.abs(n[:, [1, 0]])) * s, n[:, :2]); return np.round(q * 127).astype(np.int64) & 255
def stream(a, wide):
    """Steps between neighbours, by bytes."""
    a = np.asarray(a).astype(np.int64).ravel(); d = np.diff(a, prepend=0) & ((1 << (8 * wide)) - 1)
    for b in range(wide): blob.write(((d >> (8 * b)) & 255).astype(np.uint8).tobytes())
def level(a, lo, hi, top): return np.round((a - lo) / np.maximum(hi - lo, 1e-9) * top).astype(np.int64)
def mesh(name, P, N, U, W, C, M, light=None, **more):
    n = len(P); L = np.zeros((n, 3, 4)) if light is None else light; Q = [P.reshape(-1, 3), N.reshape(-1, 3), U.reshape(-1, 2), W.reshape(-1, 2), C.reshape(-1, 3), L.reshape(-1, 4), np.repeat(M, 3)]; lo, hi = Q[0].min(0), Q[0].max(0); ul, uh = Q[2].min(0), Q[2].max(0); wl, wh = Q[3].min(0), Q[3].max(0)
    # light: the root of half of it, so that the dark is told as finely as the bright
    cols = np.c_[level(Q[0], lo, hi, 65535), octa(Q[1]), level(Q[2], ul, uh, 65535), level(Q[3], wl, wh, 65535), np.round(np.clip(Q[4], 0, 1) ** .5 * 255), Q[6], np.round(np.clip(Q[5][:, :3] / 2, 0, 1) ** .5 * 255), np.round(np.clip(Q[5][:, 3], 0, 1) * 255)].astype(np.int64)
    _, first, back = np.unique(cols, axis=0, return_index=True, return_inverse=True); order = np.argsort(first); rank = np.empty(len(order), np.int64); rank[order] = np.arange(len(order)); v = cols[first[order]]; tri = rank[back.ravel()]; at = blob.tell()
    for k in range(v.shape[1]): stream(v[:, k], 2 if k < 3 or 5 <= k < 9 else 1)
    stream(tri, 4); r = lambda a: [round(float(x), 6) for x in a]; head["meshes"].append(dict(name=name, at=at, vertices=len(v), triangles=n, low=r(lo), high=r(hi), uv=r([*ul, *uh]), extra=r([*wl, *wh]), **more)); return len(v), n
def nameless(pan, eye):
    """The picture all round without the letters of the sign that lit the bake (the game's sign bears the server's name): in their place a band of the same light, even and soft. `pan` in linear light."""
    h, w = pan.shape[:2]; sx, sy = B.BACK["sign"]; z = B.N - .335
    def at(x, y): d = np.array([x, y, z]) - eye; d /= np.linalg.norm(d); return np.arctan2(d[2], d[0]) % (2 * np.pi) / (2 * np.pi) * w, (.5 - np.arcsin(d[1]) / np.pi) * h
    out = pan.copy(); x0, x1 = sorted((at(sx + 1.36, sy)[0], at(sx - 1.36, sy)[0])); a, b = int(x0), int(np.ceil(x1)); k = w / 512; rows = int(np.ceil(5.2 * k)); line = []
    for x in range(a, b + 1): t = (x + .5 - x0) / (x1 - x0); line.append(at(sx + 1.36 - 2.72 * t, sy)[1])           # (the sign bends in this picture: every column has its own middle)
    line = np.array(line); r = np.arange(int(line.min()) - rows, int(line.max()) + rows + 2); off = r[None] + .5 - line[:, None]; cut = out[r][:, a:b + 1].transpose(1, 0, 2); near = np.abs(off) < rows
    dark = np.percentile(cut[near], 25, axis=0); glow = np.maximum(cut - dark, 0)[near].sum(0); warm = np.array([1., .70, .34]); warm = warm * (glow @ [.2126, .7152, .0722]) / (warm @ [.2126, .7152, .0722])          # (the letters were so bright that the picture has them nearly white: the glow is amber again, as bright as they were)
    n = len(line); along = np.clip(np.minimum(np.arange(n) + .5, n - np.arange(n) - .5) / (7 * k), 0, 1); along = along * along * (3 - 2 * along); band = along[:, None] * np.exp(-(off / (2.1 * k)) ** 2); band /= band.sum(); soft = (np.clip((rows - np.abs(off)) / (1.8 * k), 0, 1) * np.minimum(1, along * 3)[:, None])[..., None]
    out[r[0]:r[-1] + 1, a:b + 1] = (cut * (1 - soft) + (dark + band[..., None] * warm) * soft).transpose(1, 0, 2)
    return out
def main():
    t = time.time(); OUT.mkdir(exist_ok=True); parts = room.build(still=False); T = goods.build(parts); parts["tools"] = parts["tools glass"] = Soup(); out = outside.build(); sh = Soup(); room.doors_shut(sh); A = {n: p.arrays() for n, p in parts.items() if p.count}; A["outside"] = out.arrays(); A["shut"] = sh.arrays(); order = list(A); P, N, U, W, C, M = (np.concatenate(a) for a in zip(*(A[n] for n in order))); sc, light = still.bake(P, N, U, W, C, M, moon=False); at = 0; own = {}
    for n in order: own[n] = slice(at, at + len(A[n][0])); at += len(A[n][0])
    glass, prints = K["glass"], K["print"]; rows = []
    def put(name, where, pick, **more):
        i = np.concatenate([np.arange(own[n].start, own[n].stop) for n in where]); i = i[pick(M[i], W[i])]
        if len(i): rows.append((name, *mesh(name, P[i], N[i], U[i], W[i], C[i], M[i], light[i], **more)))
    # (the part "sign" lights the bake and is not packed: the mod bends its own from the server's name)
    solid = lambda m, w: (m != glass) & (m != prints) & (m != K["mirror"]);   # (the mirror is the room drawn once more: BarMirror.shader)
    clear = lambda m, w: (m == glass) & (w[:, 0, 1] < -9); full = lambda m, w: (m == glass) & (w[:, 0, 1] >= -9)
    for n in ("shell", "counter", "back", "lamps", "seats", "hearth", "things"): put(n, [n], solid, of="solid", mirrored=n not in ("back",))
    every = [n for n in order if n not in ("outside", "shut", "sign")]; put("prints", every, lambda m, w: m == prints, of="solid", mirrored=True); put("bottles", every, full, of="bottle", mirrored=False); put("clear", every, clear, of="glass", mirrored=False); put("passage", ["passage"], solid, of="solid", always=True, mirrored=True); put("outside", ["outside"], solid, of="solid", outside=True); put("outside prints", ["outside"], lambda m, w: m == prints, of="solid", outside=True)
    # what moves has its foot at nothing and takes its light from the grid below
    def alone(name, s, **more):
        a = s.arrays()
        for kind, pick in (("solid", (a[5] != glass)), ("glass", (a[5] == glass))):
            if pick.any(): rows.append((name, *mesh(name, *(q[pick] for q in a), None, of=kind, moves=True, **more)))
    done = {}
    for n, x, z, turn, opens, wide, high, g0, g1 in room.wings():
        key = (g0, g1)
        if key not in done: done[key] = "wing %d %d" % key; alone(done[key], room.leaf(wide - .004, high - .012, g0, g1, seed=sum(key)))
        head.setdefault("wings", []).append(dict(name=n, mesh=done[key], at=[round(x, 4), .006, round(z, 4)], turn=turn, opens=opens))
    for n, s in T.items(): alone("tool " + n, s)
    g = Soup(); half = (B.BACK["x"][1] - B.BACK["x"][0]) / 2; goods.grille(g, half); alone("grille", g, wide=round(half, 4))
    for n, w_, l in (("hour hand", .0065, .085), ("minute hand", .0045, .125)): s = Soup(); s.box((0, l / 2 - .012, 0), (w_, l + .024, .002), .0006, kind="iron", tint=(.02, .012, .010)); s.lathe([(0, 0), (.009, 0), (.009, .003), (0, .004)], 14, turn=rot(0, 90), kind="brass", tint=room.BRASS); alone(n, s)
    # the grid of light: every half metre, what comes there from all sides
    xs, ys, zs = np.arange(B.W - 1.0, B.E + 2.01, .5), np.arange(.1, 3.5, .45), np.arange(B.S, B.N + .01, .5); G = np.stack(np.meshgrid(xs, ys, zs, indexing="ij"), -1).reshape(-1, 3); six = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)], float); L = still.lamps(False); total = np.zeros((len(G), 3)); q = light[sc.order][..., :3].astype(np.float64); tint = np.where(np.isin(M, [K["mirror"], glass])[:, None], .6, C.mean(1))[sc.order].astype(np.float64); glow = np.zeros_like(tint)
    for d in six: n = np.repeat(d[None], len(G), 0); total += np.minimum(ray.straight(G, n, L, sc.pack, 2), 1.6) + ray.thrown(G, n, sc.pack, q, tint, glow, 40, 1.2, np.array([.012, .02, .045]))[:, :3]
    total /= 6; head["grid"] = dict(low=[round(float(a[0]), 3) for a in (xs, ys, zs)], step=[.5, .45, .5], count=[len(xs), len(ys), len(zs)], at=blob.tell()); stream(np.round(np.clip(total / 2, 0, 1) ** .5 * 255).T, 1)
    head["bottles"] = [[k, *(round(float(v), 4) for v in r)] for k, *r in goods.PLACED]; head["bottle names"] = [goods.sheet.LABELS[k[1]][0] if k[1] is not None else "" for k in goods.KINDS]; head["places"] = goods.UV; head["eye"] = [12.3, 1.55, -.35]
    body = zlib.compress(blob.getvalue(), 9); text = json.dumps(head, ensure_ascii=False, separators=(",", ":")).encode(); (OUT / "bar.bin").write_bytes(b"BAR1" + struct.pack("<II", len(text), len(blob.getvalue())) + text + body[2:-4])
    im = sheet.make(); im.save(OUT / "sheet.jpg", quality=88, optimize=True); sheet.ferns(512).save(OUT / "ferns.png", optimize=True)
    # all round, as the tracer sees it; the root of an eighth of it (a lamp is far brighter than a wall)
    o = sc.order; f = np.float32; data = (P[o].astype(f), N[o].astype(f), U[o].astype(f), W[o].astype(f), C[o].astype(f), M[o], light[o].astype(f), still.tangents(P, U)[o].astype(f)); back = np.array([B.N - .012, .90, 1.94, .20, B.BACK["bays"][0][1], B.BACK["bays"][1][0]]); im.save(still.WORK / "sheet.png"); sheet.ferns().save(still.WORK / "ferns.png"); quick = "QUICK" in os.environ; pan = look.panorama(sc.pack, data, still.sheet(), still.ferns(), back, np.array(head["eye"]), 256 if quick else 512, 128 if quick else 256, 4 if quick else 14, np.array([.012, .024, .060]), 8.)
    from scipy.ndimage import rank_filter; calm = np.stack([rank_filter(pan[..., q], -3, 3, mode="wrap") for q in range(3)], -1); pan = np.where((pan.max(-1) > calm.max(-1) * 1.7 + .05)[..., None], calm, pan); pan = nameless(pan, np.array(head["eye"])); Image.fromarray((np.clip(pan / 8, 0, 1) ** .5 * 255 + .5).astype(np.uint8)).save(OUT / "round.jpg", quality=93)
    for r in rows: print("  %-20s %7d corners %7d triangles" % r)
    print("all: %d corners, %d triangles; files %s; %.0f s" % (sum(r[1] for r in rows), sum(r[2] for r in rows), {p.name: p.stat().st_size for p in sorted(OUT.iterdir())}, time.time() - t))
if __name__ == "__main__": main()
