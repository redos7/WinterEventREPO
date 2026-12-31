#!/usr/bin/env python3
"""The handwriting of the sign over the bar: every letter of Marck Script (SIL Open Font License 1.1) as the middle line of its strokes -> Mod/Bar/script.bin. The mod lays the server's
name out with it and bends the glass (Mod/BarScript.cs, Mod/BarLook.cs).

script.bin: "SCR1", length of the body, the body deflated. Body, all little-endian: u16 steps in an em, f32 metres of an em on the sign, u16 letters; for each letter
u16 its code, i16 its advance, u8 strokes; for each stroke u16 points, i16 i16 the first point, then
i8 i8 from point to point; at last i16 a blank's width, u16 pairs that stand closer or wider: u16 u16 which letters, i16 by how much."""
import math, pathlib, struct, sys, zlib
sys.dont_write_bytecode = True; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import center_of_mass, distance_transform_edt, gaussian_filter1d, label
ROOT = pathlib.Path(__file__).resolve().parents[2]; FONT = ROOT / "Mod/FestiveFonts/MarckScript-Regular.ttf"; OUT = ROOT / "Mod/Bar/script.bin"
EM, UNIT, STEP = 480, 1024, .024                                                    # pixels an em is drawn with, steps in the file, how far apart the points are (ems)
WANTED = [chr(c) for r in ((0x21, 0x7f), (0xa1, 0x180), (0x401, 0x460), (0x490, 0x492)) for c in range(*r)] + list("–—‘’‚“”„•…№™€₴₽")

class Font:
    """What Pillow does not tell without a layout library: which letters there are, how wide they are, which pairs are moved."""
    def __init__(self, path):
        d = self.d = path.read_bytes(); u = self.u; n = u("H", 4)[0]; T = {d[12 + 16 * i:16 + 16 * i].decode(): u("LL", 20 + 16 * i)[0] for i in range(n)}; self.em = u("H", T["head"] + 18)[0]; self.glyph = {}
        for i in range(u("H", T["cmap"] + 2)[0]):
            plat, enc, o = u("HHL", T["cmap"] + 4 + 8 * i); o += T["cmap"]
            if u("H", o)[0] != 4 or plat not in (0, 3): continue
            s = u("H", o + 6)[0] // 2; ends, starts, deltas, offs = (u("%dH" % s, o + 14 + 2 * s * k + (2 if k else 0)) for k in range(4)); base = o + 16 + 6 * s
            for k in range(s):
                for c in range(starts[k], min(ends[k], 0xfffe) + 1):
                    g = (c + deltas[k]) & 0xffff if offs[k] == 0 else u("H", base + 2 * k + offs[k] + 2 * (c - starts[k]))[0]; g = g if offs[k] == 0 or g == 0 else (g + deltas[k]) & 0xffff
                    if g: self.glyph[chr(c)] = g
        m = u("H", T["hhea"] + 34)[0]; self.wide = lambda g: u("H", T["hmtx"] + 4 * min(g, m - 1))[0]; self.pairs = {}; g = T["GPOS"]; ll = g + u("H", g + 8)[0]
        for i in range(u("H", ll)[0]):
            lo = ll + u("H", ll + 2 + 2 * i)[0]; kind, _, subs = u("HHH", lo)
            for k in range(subs):
                s = lo + u("H", lo + 6 + 2 * k)[0]; form, cov, v1, v2, count = u("HHHHH", s)
                if kind != 2 or form != 1 or v1 != 4 or v2: raise SystemExit("this font's pairs are told in a way not read here")
                firsts = self.covered(s + cov)
                for q in range(count):
                    p = s + u("H", s + 10 + 2 * q)[0]
                    for w in range(u("H", p)[0]): second, by = u("Hh", p + 2 + 4 * w); self.pairs.setdefault((firsts[q], second), by)
    def u(self, f, o): return struct.unpack_from(">" + f, self.d, o)
    def covered(self, o):
        form, n = self.u("HH", o)
        if form == 1: return list(self.u("%dH" % n, o + 4))
        return [g for k in range(n) for a, b, _ in [self.u("HHH", o + 4 + 6 * k)] for g in range(a, b + 1)]

def thin(a):
    """Thinned until a line of single points is left (Zhang and Suen)."""
    a = np.pad(a.astype(np.uint8), 2)
    while True:
        gone = 0
        for step in (0, 1):
            p = [np.roll(np.roll(a, -dy, 0), -dx, 1) for dy, dx in ((-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1))]; n = sum(p); t = sum((p[k] == 0) & (p[(k + 1) % 8] == 1) for k in range(8))
            c1, c2 = (p[0] * p[2] * p[4], p[2] * p[4] * p[6]) if step == 0 else (p[0] * p[2] * p[6], p[0] * p[4] * p[6]); kill = (a == 1) & (n >= 2) & (n <= 6) & (t == 1) & (c1 == 0) & (c2 == 0); gone += int(kill.sum()); a = a * (1 - kill)
        if not gone: return a[2:-2, 2:-2]

def strokes(ink):
    """The strokes a hand would make: [points [x, y] in pixels]. At a crossing a line goes on where it bends least."""
    ys, xs = np.nonzero(ink); x0, y0 = xs.min() - 4, ys.min() - 4; ink = ink[y0:ys.max() + 5, x0:xs.max() + 5]; a = thin(ink); far = distance_transform_edt(ink); spots, n = label(ink, np.ones((3, 3)))
    for k in range(1, n + 1):                                                       # (a round dot may be thinned away to nothing)
        if not (a[spots == k]).any(): y, x = center_of_mass(spots == k); a[int(round(y)), int(round(x))] = 1
    pts = {(int(x), int(y)) for y, x in zip(*np.nonzero(a))}; pen = np.median([far[y, x] for x, y in pts]); near = {}
    for x, y in pts:
        n = [(x + i, y + j) for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1)) if (x + i, y + j) in pts]; near[x, y] = n + [(x + i, y + j) for i in (-1, 1) for j in (-1, 1) if (x + i, y + j) in pts and (x + i, y) not in pts and (x, y + j) not in pts]
    # knots: points where lines meet, those that touch taken as one
    knot = {}; hubs = []
    for p in pts:
        if len(near[p]) < 3 or p in knot: continue
        group, todo = [], [p]; knot[p] = len(hubs)
        while todo:
            q = todo.pop(); group.append(q)
            for r in near[q]:
                if len(near[r]) > 2 and r not in knot: knot[r] = len(hubs); todo.append(r)
        hubs.append(np.mean(group, 0))
    edges, seen = [], set()                                                         # [points, knot at the start or None, knot at the end or None]
    def walk(start, first, a_):
        line = [start, first]
        while line[-1] not in knot and len(near[line[-1]]) == 2:
            q = [r for r in near[line[-1]] if r != line[-2]]
            if not q or q[0] == start and a_ is None: break
            line.append(q[0])
        seen.update(line[1:] if line[-1] not in knot else line[1:-1]); return line
    for p, k in knot.items():
        for q in near[p]:
            if q in knot:
                continue
            if q in seen: continue
            l = walk(p, q, k); b = knot.get(l[-1]); e = np.array([hubs[k]] + l[1:-1] + [hubs[b] if b is not None else l[-1]], float)
            if k != b or len(l) > 4 * pen: edges.append([e, k, b])
    for p in pts:
        if p not in seen and p not in knot and len(near[p]) == 1: l = walk(p, near[p][0], None); seen.add(p); edges.append([np.array(l, float), None, None]) if l[-1] not in knot else None
    for p in pts:
        if p in seen or p in knot: continue
        if len(near[p]) == 0: edges.append([np.array([p, p], float), None, None]); seen.add(p); continue
        l = walk(p, near[p][0], None); seen.add(p); edges.append([np.array(l + [p], float), "round", "round"])
    long_ = lambda l: float(np.linalg.norm(np.diff(l, axis=0), axis=1).sum())
    # what grows out of a corner of the ink is no stroke
    while True:
        spurs = [(long_(e[0]), i) for i, e in enumerate(edges) if e[1] != "round" and (e[1] is None) != (e[2] is None)]; spurs = [(l, i) for l, i in spurs if l < 1.45 * far[tuple(int(round(v)) for v in hubs[edges[i][1] if edges[i][1] is not None else edges[i][2]][::-1])]]
        if not spurs: break
        e = edges.pop(min(spurs)[1]); k = e[1] if e[1] is not None else e[2]; at = [(i, s) for i, q in enumerate(edges) for s in (1, 2) if q[s] == k and q[1] != "round"]
        if len(at) == 2 and at[0][0] != at[1][0]:
            (i, s), (j, t) = at; p, q = edges[i], edges[j]; one = p[0] if s == 2 else p[0][::-1]; two = q[0] if t == 1 else q[0][::-1]; joined = [np.r_[one[:-1], two[1:]], p[1] if s == 2 else p[2], q[2] if t == 1 else q[1]]; edges = [x for n, x in enumerate(edges) if n not in (i, j)] + [joined]
        elif len(at) == 2: q = edges.pop(at[0][0]); edges.append([q[0], "round", "round"])
        elif len(at) == 1: edges[at[0][0]][at[0][1]] = None
    # through a knot a line goes on where it bends least
    ways = {}
    for i, e in enumerate(edges):
        if e[1] == "round": continue
        for s in (1, 2):
            if e[s] is None: continue
            l = e[0] if s == 1 else e[0][::-1]; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(l, axis=0), axis=1))]; d = np.array([np.interp(min(2.4 * pen, run[-1]), run, l[:, k]) for k in (0, 1)]) - l[0]; ways.setdefault(e[s], []).append((i, s, d / (np.linalg.norm(d) + 1e-9)))
    goes = {}
    for k, w in ways.items():
        pairs = sorted((float(p[2] @ q[2]), p[:2], q[:2]) for n, p in enumerate(w) for q in w[n + 1:])
        for bend, p, q in pairs:
            if bend < -.25 and p not in goes and q not in goes: goes[p] = q; goes[q] = p
    out, used = [], set(); starts = [(i, s) for i, e in enumerate(edges) if e[1] != "round" for s in (1, 2) if (i, s) not in goes] + [(i, 1) for i, e in enumerate(edges)]
    for i, s in starts:
        if i in used: continue
        if edges[i][1] == "round": used.add(i); out.append((edges[i][0], True, 0, 0)); continue
        line, first, at = None, edges[i][s], (i, s)
        while True:
            j, s = at; used.add(j); l = edges[j][0] if s == 1 else edges[j][0][::-1]; line = l if line is None else np.r_[line[:-1], l[1:]]; at = goes.get((j, 3 - s))
            if at is None or at[0] in used: break
        last = edges[j][3 - s]; loose = lambda p: max(1., far[int(round(p[1])), int(round(p[0]))]); out.append((line, at is not None and at[0] == i, 0 if first is not None else loose(line[0]), 0 if last is not None else loose(line[-1])))
    made = []
    for line, closed, r0, r1 in out:
        n = long_(line)
        if n < 1.3 * pen and len(out) == 1 or n < 1.3 * pen and r0 and r1:          # a dot: a short piece of tube
            c = line.mean(0); d = line[-1] - line[0]; d = d / np.linalg.norm(d) if n > 2 else np.array([1., -.25]) / 1.03; h = max(n, .036 * EM) / 2; made.append(np.array([c - d * h, c, c + d * h])); continue
        if n < .7 * pen: continue
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]; t = np.linspace(0, run[-1], max(4, int(run[-1]))); l = np.stack([np.interp(t, run, line[:, k]) for k in (0, 1)], -1); s = .0125 * EM
        if closed: l = np.stack([gaussian_filter1d(l[:-1, k], s, mode="wrap") for k in (0, 1)], -1); l = np.r_[l, l[:1]]
        else: q = 2 * int(3 * s); pad = np.r_[2 * l[0] - l[1:q + 1][::-1], l, 2 * l[-1] - l[-q - 1:-1][::-1]] if len(l) > q + 1 else None; l = np.stack([gaussian_filter1d(pad[:, k], s) for k in (0, 1)], -1)[q:-q] if pad is not None else np.stack([gaussian_filter1d(l[:, k], s * .5, mode="nearest") for k in (0, 1)], -1)
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(l, axis=0), axis=1))]; t = np.linspace(0, run[-1], max(3, int(round(run[-1] / (STEP * EM))) + 1)); made.append(np.stack([np.interp(t, run, l[:, k]) for k in (0, 1)], -1))
    return [l + (x0, y0) for l in made]

def drawn(text, f=None, size=EM):
    """Ink of a word as Pillow sets it, and where the pen began in it (x, y)."""
    f = f or ImageFont.truetype(str(FONT), size); w = int(f.getlength(text)) + size; im = Image.new("L", (w, size * 2)); ImageDraw.Draw(im).text((size // 2, int(size * 1.25)), text, font=f, fill=255, anchor="ls"); return np.asarray(im) > 110, (size // 2, int(size * 1.25))
def letters(text):
    """The strokes of one letter: points in ems from where the pen begins, up counted upwards."""
    ink, (x, y) = drawn(text)
    return [np.c_[l[:, 0] - x, y - l[:, 1]] / EM for l in strokes(ink)] if ink.any() else []

def main():
    font = Font(FONT); have = [c for c in WANTED if c in font.glyph]; print("not in the font:", "".join(c for c in WANTED if c not in font.glyph and not 0x7e < ord(c) < 0xa1)); rows = []
    for c in have:
        s = letters(c)
        if s: rows.append((c, font.wide(font.glyph[c]) / font.em, s))
    # an em on the sign: as large as «Полярная звезда» stood there first, 2.55 m wide
    first = sum(font.wide(font.glyph[c]) for c in "Полярная звезд") / font.em; wide = first + max(l[:, 0].max() for l in letters("а")) - min(l[:, 0].min() for l in letters("П")); metre = 2.55 / wide; q = lambda v: int(round(v * UNIT)); body = struct.pack("<HfH", UNIT, metre, len(rows)); at = {c: k for k, (c, _, _) in enumerate(rows)}; points = 0
    for c, w, s in rows:
        body += struct.pack("<HhB", ord(c), q(w), len(s))
        for l in s: p = np.round(l * UNIT).astype(int); d = np.diff(p, axis=0); assert abs(d).max() < 128, c; body += struct.pack("<Hhh", len(p), *p[0]) + d.astype(np.int8).tobytes(); points += len(p)
    code = {g: c for c, g in font.glyph.items() if c in at}; same = {}; [same.setdefault(font.glyph[c], []).append(c) for c in at]; pairs = [(at[x], at[y], q(v / font.em)) for (g, h), v in font.pairs.items() for x in same.get(g, ()) for y in same.get(h, ()) if v and abs(v) < font.em]   # (one pair of the font, ъ and “, is told as 32767)
   
    space = q(font.wide(font.glyph[" "]) / font.em); body += struct.pack("<hH", space, len(pairs)) + b"".join(struct.pack("<HHh", *p) for p in sorted(pairs)); OUT.write_bytes(b"SCR1" + struct.pack("<I", len(body)) + zlib.compress(body, 9)[2:-4]); print("%d letters, %d points, %d pairs, an em is %.4f m, %d bytes (%d unpacked)" % (len(rows), points, len(pairs), metre, OUT.stat().st_size, len(body)))
if __name__ == "__main__": main()
