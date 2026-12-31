"""The guests' own glass baubles for the hall's tree: eight forms, blown in a mould, with a brass cap. python3 Authoring/StallShow/baubles.py [out.bin]
Shapes are distance fields (Authoring/Goods/shape.py has the kit); the front looks to -z, the loop's top is the origin, metres.
Corner colours: r painted part (windows, chest, face: the shader has a use for each form), g raised edge (takes gold), b warm light behind it, a open to light."""
import sys
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent; sys.path[:0] = [str(HERE), str(HERE.parents[0] / "Goods")]  # both folders have a models.py: this one first
from shape import solid, melt, carve, both, noise, openness, ball
import models as show

TAU = 2 * np.pi
def egg(p, c, r): q = (p - np.asarray(c)) / np.asarray(r); n = np.linalg.norm(q, axis=1); return (n - 1) * min(r)
def box(p, c, h, r): q = np.abs(p - np.asarray(c)) - np.asarray(h) + r; return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0) - r
def rod(p, a, b, ra, rb=None): a, b = np.asarray(a, float), np.asarray(b, float); rb = ra if rb is None else rb; t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1); return np.linalg.norm(p - a - t[:, None] * (b - a), axis=1) - (ra + (rb - ra) * t)
def disc(p, c, r, half, round_=.003): d = np.hypot(p[:, 0] - c[0], p[:, 1] - c[1]) - r + round_; h = np.abs(p[:, 2] - c[2]) - half + round_; return np.hypot(np.maximum(d, 0), np.maximum(h, 0)) + np.minimum(np.maximum(d, h), 0) - round_
def neck(p, y): return rod(p, (0, y, 0), (0, y + .012, 0), .0085)
soft = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

# Every form: field, half size of its box, and what is painted where: paint(p, n) -> r, g, b
CAP = -.026  # the glass begins under the cap
def f_ball(p): q = p - [0, -.084, 0]; r = np.linalg.norm(q, axis=1); return melt(r - .058 - .0007 * noise(p, 40, 2, 2), neck(p, -.034), .010)
def f_icicle(p):
    y = -p[:, 1]; t = np.clip((y - .030) / .170, 0, 1); a = np.arctan2(p[:, 2], p[:, 0]); r = np.hypot(p[:, 0], p[:, 2]); wide = .027 * (1 - t) ** .72 + .0016; twist = .0030 * (1 - t) * np.cos(4 * a + y * 118)
    body = np.maximum(r - wide - twist, np.maximum(y - .201, .030 - y)); return melt(body * .8, neck(p, -.036), .006)
def f_cone(p):
    y = -(p[:, 1] + .088); a = np.arctan2(p[:, 2], p[:, 0]); q = p - [0, -.088, 0]; n = np.linalg.norm(q / [.040, .062, .040], axis=1); base = (n - 1) * .040
    v = y / .0148; row = np.floor(v); s = (a / TAU * 9 + .5 * (row % 2)) % 1 - .5; down = v - row; scale = np.clip(1 - np.abs(s) * 2 / np.sqrt(np.clip(1.12 - down, .02, 1)), 0, 1) ** .6 * down; return melt((base - .0068 * scale * np.clip(1.25 - n * .2, 0, 1)) * .8, neck(p, -.036), .008)
def f_star(p):
    q = p - [0, -.090, 0]; a = np.arctan2(q[:, 0], q[:, 1]); r = np.hypot(q[:, 0], q[:, 1]); k = np.abs(((a / TAU * 5 + .5) % 1) - .5) * 2; edge = .030 / (.52 + .48 * (1 - k)) * (1 + .95 * (1 - k) ** 1.6); thick = .021 * np.clip(1 - r / edge, 0, 1) ** .62
    return melt(np.maximum((r - edge) * .55, (np.abs(q[:, 2]) - thick - .0022) * .62), neck(p, -.034), .007)
def f_house(p):
    body = box(p, (0, -.105, 0), (.036, .030, .026), .006); q = p - [0, -.066, 0]; roof = np.maximum((np.abs(q[:, 0]) * .72 + q[:, 1] * .70) - .0165, np.maximum(-q[:, 1] - .016, np.abs(q[:, 2]) - .033)); roof = roof - .004
    s = melt(body, roof, .003); s = melt(s, box(p, (.021, -.058, .008), (.006, .016, .006), .002), .003); s = melt(s, box(p, (0, -.137, 0), (.043, .0045, .033), .004), .003)
    for x in (-.0195, .0195): s = carve(s, box(p, (x, -.101, -.028), (.0078, .0098, .0035), .002), .0012)
    s = carve(s, both(box(p, (0, -.118, -.028), (.0068, .0155, .0035), .002), p[:, 1] * 0 - 1, .001), .0012); return melt(s, neck(p, -.036), .006)
def f_fox(p):
    m = p * [1, 1, 1]; ax = np.abs(p[:, 0]); s = np.stack([ax, p[:, 1], p[:, 2]], 1); body = egg(p, (0, -.118, .004), (.030, .036, .028)); head = egg(p, (0, -.070, -.006), (.0295, .0235, .0245)); snout = rod(p, (0, -.075, -.022), (0, -.079, -.042), .0105, .0052); ears = rod(s, (.0175, -.056, -.004), (.0235, -.034, -.002), .0095, .0022)
    paws = rod(s, (.0125, -.128, -.018), (.0125, -.151, -.027), .0082, .0074); tail = rod(p, (.020, -.146, .018), (.044, -.134, -.004), .0105, .0155); tip = rod(p, (.044, -.134, -.004), (.040, -.112, -.016), .0150, .0035)
    q = melt(body, head, .009); q = melt(q, snout, .006); q = melt(q, ears, .005); q = melt(q, paws, .005); q = melt(q, melt(tail, tip, .006), .005); return melt(q, rod(p, (0, -.050, .004), (0, -.024, .004), .0072), .008)
def f_train(p):
    s = rod(p, (-.050, -.090, 0), (.012, -.090, 0), .0205); s = melt(s, box(p, (.034, -.084, 0), (.021, .033, .023), .004), .003); s = melt(s, box(p, (.034, -.048, 0), (.026, .0042, .028), .003), .003); s = melt(s, rod(p, (-.034, -.076, 0), (-.034, -.052, 0), .0070, .0125), .004); s = melt(s, egg(p, (-.008, -.068, 0), (.0085, .0085, .0085)), .003)
    s = melt(s, box(p, (-.004, -.114, 0), (.058, .0055, .021), .003), .003); s = melt(s, rod(p, (-.066, -.121, 0), (-.052, -.112, 0), .0045, .010), .006); w = np.stack([p[:, 0], p[:, 1], np.abs(p[:, 2])], 1)
    for x, r in ((-.040, .0130), (-.010, .0130), (.032, .0180)): s = melt(s, disc(w, (x, -.128 + (r - .013), .021), r, .0042), .0016)
    s = carve(s, box(w, (.034, -.076, .024), (.0115, .0100, .0030), .002), .0012); return melt(s, melt(neck(p, -.036), rod(p, (0, -.036, 0), (0, -.072, 0), .0062), .004), .007)
def f_clock(p):
    s = disc(p, (0, -.092, 0), .052, .0165, .008); rim = np.hypot(np.hypot(p[:, 0], p[:, 1] + .092) - .049, np.abs(p[:, 2]) - .0125) - .0062; s = melt(s, rim, .003); s = melt(s, rod(p, (-.020, -.044, 0), (.020, -.044, 0), .0075), .010)
    front = lambda q: np.where(p[:, 2] < 0, q, 1.)
    for k in range(12): a = k * TAU / 12; o = .0385; s = melt(s, front(rod(p, (np.sin(a) * o, -.092 + np.cos(a) * o, -.0175), (np.sin(a) * (o - (.0075 if k % 3 == 0 else .004)), -.092 + np.cos(a) * (o - (.0075 if k % 3 == 0 else .004)), -.0175), .0019 if k % 3 == 0 else .0013)), .0008)
    for a, l, r in ((-TAU / 12, .031, .0021), (-TAU / 144, .021, .0030)): s = melt(s, front(rod(p, (0, -.092, -.0185), (np.sin(a) * l, -.092 + np.cos(a) * l, -.0185), r, r * .5)), .0008)
    return melt(melt(s, front(egg(p, (0, -.092, -.0180), (.0045, .0045, .0035))), .001), neck(p, -.036), .008)

def zones(name, p, n):
    r = g = b = np.zeros(len(p)); front = np.clip(-n[:, 2] * 2, 0, 1)
    if name == "house":
        win = np.maximum.reduce([soft(-box(p, (x, -.101, -.026), (.0082, .0102, .006), .002), -.0012, .0004) for x in (-.0195, .0195)] + [soft(-box(p, (0, -.118, -.026), (.0072, .0160, .006), .002), -.0012, .0004)]); r = np.maximum(soft(p[:, 1] - (-.082 - np.abs(p[:, 0]) * 1.02 + .042), 0, .003), soft(-.1315 - p[:, 1], 0, .002)); b = win; r = r * (1 - win)
    if name == "fox":
        chest = soft(1.15 - np.linalg.norm((p - [0, -.112, -.026]) / [.0165, .030, .018], axis=1), 0, .25); cheeks = soft(-.073 - p[:, 1], 0, .003) * soft(-.012 - p[:, 2], 0, .006) * (p[:, 1] > -.092); tip = soft(p[:, 1] + .122, 0, .006) * soft(p[:, 0] - .030, 0, .004) * (p[:, 1] < -.095); r = np.maximum.reduce([chest, cheeks, tip])
        dark = np.maximum.reduce([soft(.0052 - np.linalg.norm(p - [0, -.0775, -.0465], axis=1), 0, .0014)] + [soft(.0040 - np.linalg.norm((p - [x, -.0655, -.0272]) * [1, .8, .6], axis=1), 0, .0012) for x in (-.0112, .0112)]); g = dark
    if name == "train":
        w = np.stack([p[:, 0], p[:, 1], np.abs(p[:, 2])], 1); b = soft(-box(w, (.034, -.076, .023), (.0122, .0107, .0055), .002), -.0012, .0004); r = np.maximum(soft(p[:, 1] + .0545, 0, .003) * (p[:, 0] > .004), soft(-.1085 - p[:, 1], 0, .002)); g = np.maximum(np.exp(-((p[:, 0] + .046) / .0026) ** 2), np.exp(-((p[:, 0] + .018) / .0026) ** 2)) * (np.abs(p[:, 1] + .090) < .024)
    if name == "clock":
        q = np.hypot(p[:, 0], p[:, 1] + .092); r = soft(.0435 - q, 0, .002) * front; g = np.maximum(soft(q - .0445, 0, .002), soft(-.01735 - p[:, 2], 0, .0008) * (q < .0445))
    if name == "cone": y = -(p[:, 1] + .088); r = soft((y / .0148) % 1, .72, .95)
    if name == "star": q = p - [0, -.090, 0]; a = np.arctan2(q[:, 0], q[:, 1]); k = np.abs(((a / TAU * 5 + .5) % 1) - .5) * 2; g = np.exp(-(k / .055) ** 2) + np.exp(-((1 - k) / .05) ** 2)
    if name == "icicle": a = np.arctan2(p[:, 2], p[:, 0]); g = soft(np.cos(4 * a - p[:, 1] * 118), .72, .98); r = soft(p[:, 1], -.060, -.036)
    return np.clip(np.stack([r, g, b], 1), 0, 1)

FORMS = {"ball": (f_ball, .062, .146), "icicle": (f_icicle, .034, .206), "cone": (f_cone, .052, .156), "star": (f_star, .064, .156), "house": (f_house, .050, .148), "fox": (f_fox, .066, .166), "train": (f_train, .078, .150), "clock": (f_clock, .062, .152)}

def plate(m=10):
    """Over every form but the ball, which has room for its owner's name on the glass: a small lacquered plate on the ribbon, a gold edge round
    it. Part of the glass's own mesh (the shader knows it by its height, over the cap), so that it costs no call of its own, on no tree."""
    p = show.Part(); w, h, r = .0350, .0142, .0052; mid = np.array([0, .0225, -.0068])
    corner = np.linspace(0, np.pi / 2, m); turn = lambda k: np.stack([np.cos(corner + k * np.pi / 2), np.sin(corner + k * np.pi / 2)], 1)
    side = np.concatenate([turn(k) for k in range(4)]); at = np.concatenate([np.tile([[sx * (w - r), sy * (h - r)]], (m, 1)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))])
    # Rings from the middle of its back over the round edge to the middle of its face: how far in, how deep, normal (outwards, forwards), gold.
    rings = [(1., .0011, 0., -1., 0), (.0008, .0011, .2, -1., 1), (0., .0004, 1., 0., 1), (.0003, -.0007, .8, .6, 1), (.0010, -.0012, 0., 1., 1), (.0017, -.0011, -.5, .85, 1), (.0021, -.0004, -.6, .8, 1), (.0023, -.0003, 0., 1., 0), (1., -.0006, 0., 1., 0)]
    n = len(side); pos, nrm, col = [], [], []
    for inn, deep, outw, fore, gold in rings:
        q = at * 0 if inn == 1. else at + side * (r - inn); pos.append(np.c_[q, np.full(n, deep)] + mid); nrm.append(np.c_[side * outw, np.full(n, -fore)]); col.append(np.tile([0., gold, 0, 1], (n, 1)))
    pos, nrm, col = np.concatenate(pos), show.unit(np.concatenate(nrm)), np.concatenate(col); k = np.arange(n); j = (k + 1) % n; tri = []
    for i in range(len(rings) - 1): a, b = i * n, (i + 1) * n; tri += [np.stack([a + k, b + k, a + j], 1), np.stack([a + j, b + k, b + j], 1)]
    tri = np.concatenate(tri); f = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); tri = tri[np.linalg.norm(f, axis=1) > 1e-10]
    return pos, nrm, np.stack([pos[:, 0] / (2 * w) + .5, (pos[:, 1] - mid[1]) / (2 * h) + .5], 1), show.outward(pos, nrm, tri), col

def mesh(name, cell):
    f, wide, deep = FORMS[name]; m = solid(name, f, [-wide, -deep, -wide], [wide, -.018, wide], cell); at, n = np.asarray(m.at), np.asarray(m.normal); faces = np.asarray(m.faces); tri = faces if faces.shape[1] == 3 else np.concatenate([faces[:, [0, 1, 2]], faces[:, [0, 2, 3]]])
    keep = at[:, 1] < CAP + .001; ok = keep[tri].any(1); tri = tri[ok]
    a = np.arctan2(at[:, 0], -at[:, 2]) / TAU + .5; low, high = at[:, 1].min(), at[:, 1].max(); uv = np.stack([a, (at[:, 1] - low) / (high - low)], 1)
    col = np.c_[zones(name, at, n), openness(f, m, .012)]; part = show.Part(); part.add("glass", at, n, uv, show.outward(at, n, tri), col)
    if name != "ball": pos, nrm, uv, tri, col = plate(10 if cell < .005 else 3); part.add("glass", pos, nrm, uv, tri, col)
    return part.done()
def cap():
    p = show.Part(); prof = show.bevelled([(.0118, CAP - .004, 0), (.0122, CAP + .001, 1), (.0118, CAP + .0075, 1), (.0075, CAP + .0105, 1), (.0001, CAP + .0112, 0)], .002)
    p.add("brass", *show.revolve(prof, 28, radius=lambda t, i, q: q * (1 + (.045 * np.cos(t * 14) if i < 6 else 0)), uv=(0, 0, 1, 1)))
    a = np.linspace(0, TAU, 25)[:-1]; p.add("brass", *show.sweep(np.stack([.0052 * np.cos(a), CAP + .0165 + .0062 * np.sin(a), 0 * a], 1), .0011, 7, True))
    return p.done()  # the loop's top: y -.003

def ribbon():
    """A satin loop to hang it by: up from the cap's ring to a finger or a twig, and a small bow at its foot. Its top is at y .062."""
    p = show.Part(); flat = lambda f: (np.cos(f) * .14, np.sin(f)); t = np.linspace(0, 1, 40); a = t * TAU
    loop = np.stack([.0135 * np.sin(a) * np.sin(np.pi * t) ** .4, -.006 + .068 * np.sin(np.pi * t) ** .8, .0012 * np.sin(2 * a)], 1); p.add("ribbon", *show.sweep(loop, .0030, 8, section=flat, up=(0, 0, 1), uv=(0, 0, 3, 1)))
    for sg in (-1, 1):
        f = np.linspace(0, 1, 22); b = f * TAU * .9 + .3; bow = np.stack([sg * (.0015 + .0135 * (1 - np.cos(b)) / 2), -.006 + .0062 * np.sin(b), -.0045 - .003 * np.sin(np.pi * f)], 1); p.add("ribbon", *show.sweep(bow, .0030, 8, section=flat, up=(0, 0, 1), uv=(0, 0, 1, 1)))
        tail = np.stack([sg * (.001 + .010 * f + .0015 * np.sin(f * 7)), -.007 - .019 * f, -.0050 - .002 * np.sin(f * 5)], 1); p.add("ribbon", *show.sweep(tail, np.linspace(.0026, .0034, 22), 8, section=flat, up=(0, 0, 1), uv=(0, 0, 1, 1)))
    return p.done()

# ---- soap bubbles: a ring on a stem (its ring's middle is the origin, the stem goes down) and a little flask (its mouth is the origin)
def wand():
    p = show.Part(); a = np.linspace(0, TAU, 49)[:-1]; ring = np.stack([.0205 * np.cos(a), .0205 * np.sin(a), 0 * a], 1); p.add("gold", *show.sweep(ring, .0016, 8, True))
    f = np.linspace(0, TAU * 17, 420); c = f / 17; p.add("gold", *show.sweep(np.stack([(.0205 + .0026 * np.cos(f)) * np.cos(c), (.0205 + .0026 * np.cos(f)) * np.sin(c), .0026 * np.sin(f)], 1)[:-1], .00062, 5, True))
    t = np.linspace(0, 1, 40); w = .0016 * np.sin(np.pi * t); p.add("gold", *show.sweep(np.stack([w * np.cos(t * 60), -.0225 - .098 * t, w * np.sin(t * 60)], 1), .0017, 8)); p.add("gold", *show.sweep(np.stack([-w * np.cos(t * 60), -.0225 - .098 * t, -w * np.sin(t * 60)], 1), .0017, 8))
    p.add("ribbon", *show.revolve(show.bevelled([(.0001, -.1290, 0), (.0062, -.1290, 1), (.0074, -.1235, 1), (.0055, -.1185, 1), (.0001, -.1170, 0)], .003), 20)); s = lambda q: (np.cos(q) * .6, np.sin(q)); return p.done()
def film(): r = np.linspace(0, 1, 7); a = np.linspace(0, TAU, 33); pos = np.stack([np.outer(r, np.cos(a)), np.outer(r, np.sin(a)), np.zeros((7, 33))], -1).reshape(-1, 3) * .0200; n = np.tile([0., 0, -1], (len(pos), 1)); p = show.Part(); p.add("film", pos, n, np.stack([np.tile(a / TAU, 7), np.repeat(r, 33)], 1), show.outward(pos, n, show.grid(7, 33))); return p.done()
def flask():
    p = show.Part(); prof = show.bevelled([(.0001, -.094, 0), (.0230, -.094, 1), (.0272, -.080, 1), (.0278, -.052, 1), (.0205, -.030, 1), (.0142, -.020, 1), (.0142, -.004, .6), (.0165, 0, 1), (.0140, .0015, 1), (.0122, -.004, .5), (.0118, -.020, 0)], .006); p.add("frame", *show.revolve(prof, 40, radius=lambda t, i, q: q * (1 + .012 * np.cos(t * 8)), uv=(0, 0, 3, 1)))
    a = np.linspace(0, TAU, 65)[:-1]
    for y, r in ((-.0225, .0152), (-.0865, .0268)): p.add("gold", *show.sweep(np.stack([r * np.cos(a), np.full(64, y), r * np.sin(a)], 1), .0013, 7, True, up=(0, 1, 0)))
    pts, nn, tr = [], [], []
    for k in range(8):  # a star of gilded glass on its front
        for q in (0, 1): a0, a1 = (k + q * .5) * TAU / 8, (k + (q + 1) * .5) * TAU / 8; r0, r1 = (.0150, .0060) if q == 0 else (.0060, .0150); A, B, C = np.array([np.sin(a0) * r0, -.062 + np.cos(a0) * r0, -.0274]), np.array([np.sin(a1) * r1, -.062 + np.cos(a1) * r1, -.0274]), np.array([0, -.062, -.0312]); f = np.cross(B - C, A - C); f = f / np.linalg.norm(f); f = f if f[2] < 0 else -f; b = len(pts); pts += [C, A, B]; nn += [f] * 3; tr.append((b, b + 1, b + 2))
    pts, nn, tr = np.array(pts), np.array(nn), np.array(tr); p.add("gold", pts, nn, pts[:, :2] * 20, show.outward(pts, nn, tr)); return p.done()

if __name__ == "__main__":
    out = {}
    for name in FORMS:
        out["B " + name] = mesh(name, .0027 if name in ("clock", "house", "train") else .0030); out["B " + name + " far"] = mesh(name, .0078)
    out["B cap"] = cap(); out["B ribbon"] = ribbon(); out["B wand"] = wand(); out["B film"] = film(); out["B flask"] = flask(); show.write(sys.argv[1] if len(sys.argv) > 1 else str(HERE.parents[1] / "Mod/StallShow/glass.bin"), out)
