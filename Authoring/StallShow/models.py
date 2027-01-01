"""The four show pieces of the New Year stall: sky lantern, golden fountain, glasses, postcard. Everything is modelled here,
nothing comes from outside. Run inside Blender (its cloth solver crumples the lantern's paper):

    Blender -b --factory-startup -P Authoring/StallShow/models.py -- Mod/StallShow/show.bin

Unity's axes and metres all through: x right, y up, z forward. Triangles wind clockwise seen from outside.
File: 'SHOW', int32 length of the JSON, the JSON, then the arrays it names.
(The heaps of sparks and the patch of ground are built by Mod/ShowArt.cs itself.)
Streams: pos, nrm (3 floats), uv (2), col (4 bytes), a, b (4 floats each, see the piece that has them)."""
import json, math, struct, sys
import numpy as np

TAU = 2 * math.pi


# ---------------------------------------------------------------- small geometry kit
class Part:
    """Vertices with everything they carry; sub-meshes by the name of their finish."""
    def __init__(self):
        self.pos, self.nrm, self.uv, self.col, self.a, self.b, self.subs, self.count = [], [], [], [], [], [], {}, 0

    def add(self, finish, pos, nrm, uv, tri, col=None, a=None, b=None):
        n = len(pos)
        self.pos.append(np.asarray(pos, float)); self.nrm.append(np.asarray(nrm, float)); self.uv.append(np.asarray(uv, float))
        self.col.append(np.tile([1., 1, 1, 1], (n, 1)) if col is None else np.asarray(col, float))
        self.a.append(np.zeros((n, 4)) if a is None else np.asarray(a, float))
        self.b.append(np.zeros((n, 4)) if b is None else np.asarray(b, float))
        self.subs.setdefault(finish, []).append(np.asarray(tri, int).reshape(-1, 3) + self.count)
        self.count += n

    def done(self):
        return dict(pos=np.concatenate(self.pos), nrm=unit(np.concatenate(self.nrm)), uv=np.concatenate(self.uv), col=np.concatenate(self.col),
                    a=np.concatenate(self.a), b=np.concatenate(self.b), subs={k: np.concatenate(v) for k, v in self.subs.items()})


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def grid(rows, cols):
    """Two triangles a cell, clockwise from outside when rows go up and columns go round towards +z from +x."""
    i, j = np.meshgrid(np.arange(rows - 1), np.arange(cols - 1), indexing="ij")
    a = (i * cols + j).ravel(); b = a + 1; c = a + cols; d = c + 1
    return np.concatenate([np.stack([a, c, b], 1), np.stack([b, c, d], 1)])


def normals(pos, tri):
    n = np.zeros_like(pos); p = pos[tri]
    f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    for k in range(3): np.add.at(n, tri[:, k], f)
    return unit(n)


def weld_normals(pos, nrm):
    """One normal for vertices that lie on one another (the seam of something round)."""
    key = np.round(pos * 20000).astype(np.int64); _, idx = np.unique(key, axis=0, return_inverse=True); idx = idx.ravel()
    s = np.zeros((idx.max() + 1, 3)); np.add.at(s, idx, nrm); return unit(s)[idx]


def revolve(profile, sides, radius=None, uv=(0, 0, 1, 1), smooth=True):
    """profile: [(r, y)] from below upwards along the outside. radius(theta, k, r) may ruffle it."""
    prof = np.asarray(profile, float); k = len(prof); th = np.linspace(0, TAU, sides + 1)
    seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(prof, axis=0), axis=1))]; seg /= seg[-1]
    r = np.repeat(prof[:, 0:1], sides + 1, 1); y = np.repeat(prof[:, 1:2], sides + 1, 1)
    if radius is not None: r = np.array([[radius(t, i, r[i, j]) for j, t in enumerate(th)] for i in range(k)])
    pos = np.stack([r * np.cos(th), y, r * np.sin(th)], -1).reshape(-1, 3)
    tuv = np.stack([np.repeat((uv[0] + (uv[2] - uv[0]) * th / TAU)[None], k, 0), np.repeat((uv[1] + (uv[3] - uv[1]) * seg)[:, None], sides + 1, 1)], -1).reshape(-1, 2)
    tri = grid(k, sides + 1)
    return pos, weld_normals(pos, normals(pos, tri)), tuv, tri


def bevelled(points, by, steps=3):
    """A profile whose corners are rounded by a radius: points [(r, y, sharpness 0..1)]."""
    pts = [np.array(p[:2], float) for p in points]; out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, p, c = pts[i - 1], pts[i], pts[i + 1]; d = min(by * points[i][2], .45 * np.linalg.norm(a - p), .45 * np.linalg.norm(c - p))
        if d < 1e-6: out.append(p); continue
        s, e = p + (a - p) / np.linalg.norm(a - p) * d, p + (c - p) / np.linalg.norm(c - p) * d
        for t in np.linspace(0, 1, steps + 1): out.append((1 - t) ** 2 * s + 2 * t * (1 - t) * p + t * t * e)
    out.append(pts[-1]); return [tuple(p) for p in out]


def frames(path, closed, up=(0, 0, 1)):
    p = np.asarray(path, float); n = len(p)
    t = unit(np.roll(p, -1, 0) - np.roll(p, 1, 0)) if closed else unit(np.gradient(p, axis=0))
    u = np.cross(t[0], up); u = u if np.linalg.norm(u) > 1e-4 else np.cross(t[0], (1, 0, 0)); u = u / np.linalg.norm(u); us = [u]
    for i in range(1, n):  # carried along without twisting
        v = us[-1] - t[i] * np.dot(us[-1], t[i]); us.append(v / np.linalg.norm(v))
    us = np.array(us)
    if closed:  # what is left of a twist is spread over the whole ring
        v = us[-1] - t[0] * np.dot(us[-1], t[0]); v /= np.linalg.norm(v); w = np.cross(t[0], us[0]); turn = math.atan2(np.dot(v, w), np.dot(v, us[0]))
        ang = -turn * np.arange(n) / n; w = np.cross(t, us); us = us * np.cos(ang)[:, None] + w * np.sin(ang)[:, None]
    return p, t, us, np.cross(t, us)


def sweep(path, radius, sides=10, closed=False, up=(0, 0, 1), uv=(0, 0, 1, 1), section=None, cap=True):
    """A tube along a path. radius: a number, or one per point. section(phi) -> (x, y) for something not round."""
    p, t, u, w = frames(path, closed, up)
    if closed: p, u, w, t = (np.r_[x, x[:1]] for x in (p, u, w, t))
    n = len(p); r = np.broadcast_to(np.asarray(radius, float), n) if np.ndim(radius) == 0 or len(np.atleast_1d(radius)) == n else np.r_[radius, radius[:1]]
    phi = np.linspace(0, TAU, sides + 1); c = np.stack([np.cos(phi), np.sin(phi)], 1) if section is None else np.array([section(f) for f in phi])
    pos = p[:, None] + (u[:, None] * c[None, :, 0:1] + w[:, None] * c[None, :, 1:2]) * r[:, None, None]
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; s /= s[-1]
    tuv = np.stack([np.repeat((uv[0] + (uv[2] - uv[0]) * s)[:, None], sides + 1, 1), np.repeat((uv[1] + (uv[3] - uv[1]) * phi / TAU)[None], n, 0)], -1)
    tri = grid(n, sides + 1); pos = pos.reshape(-1, 3); nrm = weld_normals(pos, normals(pos, tri)); tuv = tuv.reshape(-1, 2)
    if np.mean(np.einsum("ij,ij->i", nrm, pos - np.repeat(p, sides + 1, 0))) < 0: nrm = -nrm; tri = tri[:, ::-1]
    if cap and not closed:
        for end, sgn in ((0, -1), (n - 1, 1)):  # a dome over each end
            rings = 3; base = len(pos); cp, cn, cu = [], [], []
            for k in range(1, rings + 1):
                f = k / rings * math.pi / 2
                for q in range(sides + 1):
                    d = (u[end] * c[q, 0] + w[end] * c[q, 1]); cp.append(p[end] + (d * math.cos(f) + t[end] * sgn * math.sin(f)) * r[end]); cn.append(d * math.cos(f) + t[end] * sgn * math.sin(f)); cu.append(tuv[end * (sides + 1) + q])
            ring0 = np.arange(sides + 1) + end * (sides + 1); ids = np.r_[ring0, base + np.arange(rings * (sides + 1))].reshape(rings + 1, -1); more = []
            for k in range(rings):
                for q in range(sides):
                    a, b_, c_, d_ = ids[k, q], ids[k, q + 1], ids[k + 1, q], ids[k + 1, q + 1]; more += [(a, c_, b_), (b_, c_, d_)]
            more = np.array(more); pos = np.r_[pos, cp]; nrm = np.r_[nrm, unit(np.array(cn))]; tuv = np.r_[tuv, cu]
            f = np.cross(pos[more[:, 1]] - pos[more[:, 0]], pos[more[:, 2]] - pos[more[:, 0]])  # outward is clockwise here: the cross product points out
            bad = np.einsum("ij,ij->i", f, nrm[more].sum(1)) < 0; more[bad] = more[bad][:, ::-1]; tri = np.r_[tri, more]
    f = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); bad = np.einsum("ij,ij->i", f, nrm[tri].sum(1)) < 0; tri[bad] = tri[bad][:, ::-1]
    return pos, nrm, tuv, tri


def slab(size, at=(0, 0, 0), round_=.2, uv=(0, 0, 1, 1), power=6, n=10):
    """A pillow-edged block: a superellipsoid, so that every edge catches light."""
    lat = np.linspace(-math.pi / 2, math.pi / 2, n + 1); lon = np.linspace(0, TAU, 4 * n + 1)
    f = lambda c: np.sign(c) * np.abs(c) ** (2 / power)
    la, lo = np.meshgrid(lat, lon, indexing="ij")
    pos = np.stack([f(np.cos(la)) * f(np.cos(lo)), f(np.sin(la)), f(np.cos(la)) * f(np.sin(lo))], -1).reshape(-1, 3) * np.asarray(size) / 2
    tri = grid(n + 1, 4 * n + 1); nrm = weld_normals(pos, normals(pos, tri))
    if np.mean(np.einsum("ij,ij->i", nrm, pos)) < 0: nrm = -nrm; tri = tri[:, ::-1]
    p = pos / (np.asarray(size) / 2); tuv = np.stack([uv[0] + (uv[2] - uv[0]) * (p[:, 0] * .5 + .5), uv[1] + (uv[3] - uv[1]) * ((p[:, 1] + p[:, 2]) * .25 + .5)], 1)
    return pos + np.asarray(at), nrm, tuv, tri


def outward(pos, nrm, tri):
    f = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); bad = np.einsum("ij,ij->i", f, nrm[tri].sum(1)) < 0
    tri = tri.copy(); tri[bad] = tri[bad][:, ::-1]; return tri


def occlude(mesh, reach=.05, rays=48, also=()):
    """How much open air each corner sees, into the alpha of its colour."""
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    tri = np.concatenate(list(mesh["subs"].values())); tree = BVHTree.FromPolygons([tuple(p) for p in mesh["pos"]], [tuple(int(k) for k in t) for t in tri])
    rng = np.random.default_rng(5); k = np.arange(rays) + .5; ph = np.arccos(1 - k / rays); th = math.pi * (1 + 5 ** .5) * k
    dirs = np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1); out = np.ones(len(mesh["pos"]))
    for i, (p, n) in enumerate(zip(mesh["pos"], mesh["nrm"])):
        t = np.cross(n, (0, 1, 0) if abs(n[1]) < .9 else (1, 0, 0)); t /= np.linalg.norm(t); b = np.cross(n, t); open_ = 0; o = Vector(p + n * .0006)
        for d in dirs:
            hit = tree.ray_cast(o, Vector(t * d[0] + b * d[1] + n * d[2]), reach); w = d[2]
            open_ += w * (1 if hit[0] is None else hit[3] / reach * .8)
        out[i] = open_ / dirs[:, 2].sum()
    mesh["col"][:, 3] = np.clip(out, 0, 1); return mesh


# ---------------------------------------------------------------- the sky lantern
GORES, HOOP, TALL, WIDE = 8, .176, .64, .232


def lantern_paper(rows=45, per=12):
    cols = GORES * per
    # The outline from the hoop up: it swells, stands nearly straight, rounds over into a small flat crown.
    key = np.array([(HOOP, 0), (.196, .06), (.216, .16), (.229, .30), (WIDE, .42), (.222, .51), (.194, .575), (.146, .615), (.086, .634), (.030, TALL)])
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(key, axis=0), axis=1))]; t /= t[-1]
    fine = np.linspace(0, 1, 400); from_ = lambda k: np.interp(fine, t, key[:, k]); r, y = from_(0), from_(1)
    ker = np.hanning(41); ker /= ker.sum(); pad = lambda q: np.convolve(np.r_[2 * q[0] - q[20:0:-1], q, 2 * q[-1] - q[-2:-22:-1]], ker, "valid"); r, y = pad(r), pad(y)
    s = np.r_[0, np.cumsum(np.hypot(np.diff(r), np.diff(y)))]; v = np.linspace(0, 1, rows); r = np.interp(v * s[-1], s, r); y = np.interp(v * s[-1], s, y); y -= y[0]
    th = np.linspace(0, TAU, cols + 1); gore = np.abs(np.sin(th * GORES / 2))
    puff = .055 * np.sin(np.pi * np.clip(v * 1.02, 0, 1)) ** .6
    rr = r[:, None] * (1 - .012 + puff[:, None] * (gore[None] ** .75 - .35))
    pos = np.stack([rr * np.cos(th), np.repeat(y[:, None], cols + 1, 1), rr * np.sin(th)], -1)
    uv = np.stack([np.repeat((th / TAU)[None], rows, 0), np.repeat(v[:, None], cols + 1, 1)], -1)
    return pos, uv, np.repeat(gore[None], rows, 0), np.repeat(v[:, None], cols + 1, 1), rows, cols + 1


def crumple(pos, rows, cols, drop, side, pressure, frames_, seed):
    """Blender's cloth: the crown is let down by `drop` metres (and aside), the hoop stays; the paper falls into its own folds."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = frames_
    n = cols - 1; ring = pos[:, :n]; verts = [(p[0], p[2], p[1]) for p in ring.reshape(-1, 3)]
    faces = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(rows - 1) for j in range(n)]
    faces.append(tuple((rows - 1) * n + j for j in range(n)))
    me = bpy.data.meshes.new("paper"); rng = np.random.default_rng(seed)
    jitter = rng.normal(0, .0016, (len(verts), 3)); jitter[:n] = 0; me.from_pydata([tuple(np.add(v, j)) for v, j in zip(verts, jitter)], [], faces); ob = bpy.data.objects.new("paper", me); sc.collection.objects.link(ob)
    pin = ob.vertex_groups.new(name="pin"); pin.add(list(range(n)), 1, "REPLACE"); top = list(range((rows - 3) * n, rows * n)); pin.add(top, 1, "REPLACE")
    ob.shape_key_add(name="Basis"); low = ob.shape_key_add(name="low")
    for i in top: low.data[i].co = low.data[i].co + type(low.data[i].co)((side, side * .4, -drop))
    low.value = 0; low.keyframe_insert("value", frame=1); low.value = 1; low.keyframe_insert("value", frame=int(frames_ * .55))
    cl = ob.modifiers.new("cloth", "CLOTH"); s = cl.settings; s.vertex_group_mass = "pin"; s.quality = 12; s.mass = .08; s.air_damping = 3
    s.tension_stiffness = s.compression_stiffness = 40; s.shear_stiffness = 25; s.bending_stiffness = 1.6; s.bending_damping = 3
    if pressure: s.use_pressure = True; s.uniform_pressure_force = pressure
    c = cl.collision_settings; c.use_self_collision = True; c.self_distance_min = .004; c.collision_quality = 4; cl.point_cache.frame_start = 1; cl.point_cache.frame_end = frames_
    for f in range(1, frames_ + 1): sc.frame_set(f)
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); out = np.array([v.co[:] for v in ev.data.vertices])[: rows * n][:, [0, 2, 1]].reshape(rows, n, 3)
    print("CRUMPLED", drop, "height", out[..., 1].max().round(3), "widest", np.hypot(out[..., 0], out[..., 2]).max().round(3), "lowest", out[..., 1].min().round(3))
    return np.concatenate([out, out[:, :1]], 1)


def oct16(n):
    """A direction in one float: two times twelve bits, exact in the 24 a float holds."""
    n = n / np.abs(n).sum(-1, keepdims=True); x, y, z = n[..., 0], n[..., 1], n[..., 2]
    ox = np.where(z >= 0, x, (1 - np.abs(y)) * np.where(x >= 0, 1, -1)); oy = np.where(z >= 0, y, (1 - np.abs(x)) * np.where(y >= 0, 1, -1))
    q = lambda k: np.clip(np.round((k * .5 + .5) * 4095), 0, 4095); return q(ox) * 4096 + q(oy)


def lantern():
    pos, uv, gore, v, rows, cols = lantern_paper(); flat = lambda q: q.reshape(-1, q.shape[-1])
    limp = crumple(pos, rows, cols, .27, .045, 0, 70, 3); half = crumple(pos, rows, cols, .085, .018, 1.1, 60, 9)
    # The crown is closed by a round of paper glued over it: one more ring, drawn in to the middle, in all three shapes.
    close = lambda q, up=.0015: np.concatenate([q, (q[-1:, :-1].mean(1, keepdims=True) + [0, up, 0]) + (q[-1:] - q[-1:, :-1].mean(1, keepdims=True)) * .02]); more = lambda q: np.concatenate([q, q[-1:]])
    pos, limp, half = close(pos), close(limp), close(half); uv, gore, v, rows = more(uv), more(gore) * 1., more(v), rows + 1; gore[-1] = .5; tri = grid(rows, cols)
    n = lambda p: weld_normals(flat(p), normals(flat(p), tri)); full = n(pos)
    if np.mean(np.einsum("ij,ij->i", full, flat(pos) * [1, 0, 1])) < 0: tri = tri[:, ::-1]; full = -full
    near = lambda p: weld_normals(flat(p), normals(flat(p), tri))
    rng = np.random.default_rng(1); seed = np.repeat(rng.random((rows, GORES))[:, np.minimum((np.arange(cols) * GORES) // (cols - 1), GORES - 1)][:1], rows, 0)
    col = np.stack([v, gore, seed, np.ones_like(v)], -1); part = Part()
    part.add("paper", flat(pos), full, flat(uv), tri, flat(col), np.c_[flat(limp), oct16(near(limp))], np.c_[flat(half), oct16(near(half))])
    # A small disc of paper glued over the crown, moving with the last row.
    out = {"Lantern": part.done()}
    lo_r, lo_c = np.r_[0:rows - 1:4, rows - 1], slice(0, cols, 4); small = Part(); idx = np.arange(rows * cols).reshape(rows, cols)[lo_r][:, lo_c]; g = grid(*idx.shape); g = g if np.array_equal(tri, grid(rows, cols)) else g[:, ::-1]
    m = part.done(); k = idx.ravel(); small.add("paper", m["pos"][k], m["nrm"][k], m["uv"][k], g, m["col"][k], m["a"][k], m["b"][k]); out["LanternFar"] = small.done()
    frame = Part(); th = np.linspace(0, TAU, 65)[:-1]; ring = np.stack([HOOP * np.cos(th), .004 * np.sin(3 * th) * .2, HOOP * np.sin(th)], 1)
    split = lambda f: (math.copysign(abs(math.cos(f)) ** .7, math.cos(f)) * .75, math.copysign(abs(math.sin(f)) ** .7, math.sin(f)) * 1.25)  # split bamboo: flat inside, round outside
    frame.add("bamboo", *sweep(ring, .0052, 10, True, up=(0, 1, 0), uv=(0, 0, 3, .5), section=split))
    for a in (0, math.pi / 2):  # two wires across, sagging under the wick
        x = np.linspace(-HOOP, HOOP, 21); sag = -.014 * (1 - (x / HOOP) ** 2); frame.add("wire", *sweep(np.stack([x * math.cos(a), sag, x * math.sin(a)], 1), .0011, 6))
    for q in range(4):  # the binding where a wire meets the hoop
        a = q * math.pi / 2; c = np.array([math.cos(a), 0, math.sin(a)]) * HOOP; f = np.linspace(0, TAU * 4, 60); along = np.array([-math.sin(a), 0, math.cos(a)]); r_ = np.array([math.cos(a), 0, math.sin(a)])
        frame.add("wire", *sweep(c + r_ * (np.cos(f) * .0078)[:, None] + np.array([0, 1, 0]) * (np.sin(f) * .0088)[:, None] + along * ((f / f[-1] - .5) * .013)[:, None], .0012, 5))
    frame.add("wax", *slab((.062, .017, .062), (0, -.004, 0), power=5)); wick = np.linspace(0, 1, 12)
    frame.add("wick", *sweep(np.stack([.006 * np.sin(wick * 5), .004 + wick * .017, .004 * np.cos(wick * 4) - .004], 1), np.linspace(.0034, .0018, 12), 7))
    out["LanternFrame"] = occlude(frame.done(), .03); return out


# ---------------------------------------------------------------- the golden fountain
def fountain():
    part = Part(); top, foot = .206, .018
    part.add("wood", *revolve(bevelled([(0, 0, 0), (.066, 0, 1), (.070, .004, .6), (.070, .014, 1), (.0635, foot, .5), (0, foot, 0)], .004), 48, uv=(0, 0, 2, .5)))
    # The paper cone: waisted a little, with the ridge of the winding running round it once and a half.
    y = np.linspace(foot, top, 34); r = np.interp(y, [foot, .05, .12, top], [.0605, .0535, .0455, .0375]); ker = np.array([.25, .5, .25]); r[1:-1] = np.convolve(r, ker, "valid")
    part.add("label", *revolve(list(zip(r, y)), 72, radius=lambda t, i, q: q * (1 + .012 * math.exp(-((((i / 33) * 1.5 - t / TAU) % 1) - .06) ** 2 * 900)), uv=(0, 0, 1, 1)))
    for at, wide in ((.0200, .0016), (.198, .0014)):  # gold cords at foot and neck
        th = np.linspace(0, TAU, 97)[:-1]; q = float(np.interp(at, y, r)) + .0012
        for s in range(2): f = th * 26 + s * math.pi; part.add("gold", *sweep(np.stack([(q + .0011 * np.cos(f)) * np.cos(th), at + .0011 * np.sin(f), (q + .0011 * np.cos(f)) * np.sin(th)], 1), wide, 6, True, up=(0, 1, 0)))
    # A ruffled collar of gold foil, like the paper round a cake, turned out and down at its edge.
    pleats = 22; lip = [(.0378, top - .012), (.0400, top - .002), (.0440, top + .009), (.0505, top + .018), (.0580, top + .0235), (.0640, top + .0235), (.0668, top + .0205)]
    ruffle = lambda t, i, q: q * (1 + (.002 + .022 * i / (len(lip) - 1)) * math.sin(t * pleats) + .007 * i / (len(lip) - 1) * math.sin(t * 5 + 1))
    p, n, uv, tri = revolve(lip, pleats * 8, radius=ruffle, uv=(0, 0, 6, .4)); p[:, 1] += .0035 * np.repeat(np.arange(len(lip)) / (len(lip) - 1), pleats * 8 + 1) * np.cos(np.tile(np.linspace(0, TAU, pleats * 8 + 1), len(lip)) * pleats + .6)
    n = weld_normals(p, normals(p, tri)); part.add("foil", p, n, uv, tri); back = tri[:, ::-1]; part.add("foil", p - n * .0004, -n, uv, back)
    # Inside: a ring of clay with a hole that has seen fire.
    part.add("clay", *revolve(bevelled([(.0378, top - .010, 0), (.0372, top - .004, 1), (.0300, top - .003, .7), (.0150, top - .008, 1), (.0120, top - .016, .6), (.0110, top - .040, 0)], .003), 36))
    part.add("hole", *revolve([(.0115, top - .036), (.0001, top - .036)], 20))
    # Green visco fuse: out of the hole, over the lip, a lazy curl.
    k = np.array([(.003, top - .034, 0), (.004, top + .004, .003), (.012, top + .030, .006), (.031, top + .046, .006), (.053, top + .049, .001), (.071, top + .041, -.006), (.082, top + .049, -.014), (.079, top + .062, -.020)])
    t = np.linspace(0, len(k) - 1, 72); p = np.stack([np.interp(t, np.arange(len(k)), k[:, c]) for c in range(3)], 1)
    for _ in range(16): p[1:-1] = .25 * p[:-2] + .5 * p[1:-1] + .25 * p[2:]
    s = np.linspace(0, 1, len(p)); fp, fn, fuv, ft = sweep(p, .0023, 9, uv=(0, 0, 14, 1)); part.add("fuse", fp, fn, fuv, ft)
    along = np.clip(fuv[:, 0] / 14, 0, 1); part.a[-1] = np.c_[along, np.zeros((len(fp), 3))]
    at_ = lambda h: float(np.interp(h, y, r)) + .0011; part.add("ribbon", *revolve([(at_(.166) - .001, .166), (at_(.167), .167), (at_(.179), .179), (at_(.180) - .001, .180)], 64, uv=(0, 0, 8, 1)))
    # The bow in front (+z is the side one looks at), two loops and two tails, and the star that holds it.
    c = np.array([0, .1730, .0415])
    for sgn in (-1, 1):
        f = np.linspace(0, 1, 26); a = f * TAU * .92 + .25; loop = np.stack([sgn * (.003 + .0205 * (1 - np.cos(a)) / 2 * (1 + .05 * np.sin(a))), .0100 * np.sin(a) + .004 * np.sin(np.pi * f), .006 * np.sin(np.pi * f) + .001], 1)
        flat = lambda f: (math.cos(f) * .13, math.sin(f)); part.add("ribbon", *sweep(c + loop, .0062, 8, section=flat, up=(0, 0, 1), uv=(0, 0, 2, 1)))
        f = np.linspace(0, 1, 18); tail = np.stack([sgn * (.003 + .016 * f + .002 * np.sin(f * 7)), -.021 * f, .001 + .003 * np.sin(f * 6) + .005 * f], 1); part.add("ribbon", *sweep(c + tail, np.linspace(.0045, .0066, 18), 8, section=flat, up=(0, 0, 1), uv=(0, 0, 2, 1)))
    star = [];
    for q in range(11): a = q * TAU / 10 + math.pi / 2; star.append((math.cos(a), math.sin(a)) if q % 2 == 0 else (.46 * math.cos(a), .46 * math.sin(a)))
    star = np.array(star) * .0100; pts = [c + (0, 0, .0125)] ; nn = [np.array([0, 0, 1.])]; tr = []
    for q in range(10):
        a, b = star[q], star[q + 1]; base = len(pts); A, B, C = c + (a[0], a[1], .0068), c + (b[0], b[1], .0068), c + (0, 0, .0128); f = np.cross(B - C, A - C); f = f / np.linalg.norm(f); f = f if f[2] > 0 else -f
        pts += [C, A, B, A - (0, 0, .004), B - (0, 0, .004)]; o = unit(np.array([[a[0] + b[0], a[1] + b[1], 0]]))[0]; nn += [f, f, f, o, o]; tr += [(base, base + 1, base + 2), (base + 1, base + 3, base + 2), (base + 2, base + 3, base + 4)]
    pts, nn, tr = np.array(pts), np.array(nn), np.array(tr); part.add("gold", pts, nn, np.c_[pts[:, 0] * 20, pts[:, 1] * 20], outward(pts, nn, tr))
    return {"Fountain": occlude(part.done(), .03)}


# ---------------------------------------------------------------- the glasses of the new year
# Measured on the robot (standing height 0): eyes at x +-.121, y 1.473, z .166, radius .106; the front of the skull .253 deep.
EYE, EYE_Y, EYE_Z, EYE_R = .121, 0., 0., .106   # here: origin between the eyes, z 0 = the eyes' own middle


def wrap(p, radius=.40, front=.139):
    """Lays something drawn flat (x, y, depth) round the face."""
    p = np.asarray(p, float); a = p[:, 0] / radius; d = radius + p[:, 2]
    return np.stack([np.sin(a) * d, p[:, 1], np.cos(a) * d - radius + front], 1)


def stroke(points, n=46, soften=10):
    k = np.asarray(points, float); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(k, axis=0), axis=1))]; t = np.linspace(0, s[-1], n)
    p = np.stack([np.interp(t, s, k[:, c]) for c in range(2)], 1)
    for _ in range(soften): p[1:-1] = .25 * p[:-2] + .5 * p[1:-1] + .25 * p[2:]
    return p


def digit(d):
    """In a box one high, .62 wide, as a glass blower would bend it: one tube, soft corners. (2, 0 and 7 are the ones of 2027, approved; the others are bent in the same hand.)"""
    arc = lambda cx, cy, rx, ry, a, b, n=20: [(cx + rx * math.cos(math.radians(t)), cy + ry * math.sin(math.radians(t))) for t in np.linspace(a, b, n)]
    if d == 0: return np.array(arc(.31, .5, .29, .47, 78, 430, 66))
    # A one has its flag and stands in the middle of its box; a foot would make a two of it from a few steps off.
    if d == 1: return stroke([(.09, .71), (.37, .97), (.37, .03)], 54, 2)
    if d == 2: return stroke(arc(.31, .70, .28, .27, 172, -32) + [(.42, .44), (.05, .04), (.09, .03), (.62, .03)], 60, 5)
    if d == 3: return stroke(arc(.30, .735, .255, .235, 158, -78) + arc(.30, .275, .30, .245, 78, -158, 24), 72, 3)
    # The stem first, then over the top down to the left and straight across it.
    if d == 4: return stroke([(.46, .03), (.46, .97), (-.03, .31), (.67, .31)], 76, 2)
    if d == 5: return stroke([(.57, .97), (.11, .97), (.065, .53)] + arc(.285, .315, .315, .285, 126, -154, 26), 72, 2)
    if d == 6: return stroke(arc(.50, .33, .48, .64, 84, 176, 16) + arc(.31, .31, .29, .28, 184, 528, 40), 84, 2)
    # A seven must not pass for a one from the side: a long straight bar, a sharp corner, a stem that slants all the way.
    if d == 7: return stroke([(-.03, .97), (.66, .97), (.20, .03)], 64, 2)
    # Like the nought it begins and ends beside its top; in the middle it crosses itself once.
    if d == 8: return stroke(arc(.31, .745, .235, .225, 78, 212, 14) + arc(.31, .275, .29, .245, 32, -212, 26) + arc(.31, .745, .235, .225, -32, 70, 12), 92, 2)
    if d == 9: return np.array([(.62, 1.)]) - digit(6)


def bar(d):
    """The second, thinner tube of a digit that has one: the seven's stroke."""
    if d == 7: c = np.linspace(-1, 1, 12); return np.stack([.385 + .20 * c, np.full(12, .47)], 1)


HIGH, STEP = .140, .1130   # a digit's height, and from one to the next
def glasses(far=False, year=2027, seen=None):
    """year: the four digits (Mod/YearTubes.cs bends any other year than 2027 in the game, from the same lines; ci/year-tests). seen: told which corners of the solid part are the boots of which digit. far: the same for whoever stands a few steps off: a sixth of the triangles, no clear glass, no posts and screws."""
    def sweep(path, radius, sides=10, closed=False, **more):  # (thinned out for the far one)
        if not far: return globals()["sweep"](path, radius, sides, closed, **more)
        p = np.asarray(path); k = 3 if len(p) > 24 else 2 if len(p) > 9 else 1; keep = np.arange(0, len(p), k) if closed else np.unique(np.r_[np.arange(0, len(p), k), len(p) - 1]); r = radius if np.ndim(radius) == 0 else np.asarray(radius)[keep]; return globals()["sweep"](p[keep], r, max(4, sides // 2), closed, cap=False, **more)
    solid, gas, glass, aura = Part(), Part(), Part(), Part(); mark = 0
    def tube(p, index, r=.0060, closed=False):
        p = np.asarray(p); col = lambda q: np.tile([index / 8, 0, 0, 1.], (len(q), 1)); up = (0, 1, .2)
        a = sweep(p, r * .60, 8, closed, up=up); gas.add("gas", *a, col=col(a[0])); a = sweep(p, r, 12, closed, up=up); glass.add("glass", *a, col=col(a[0])); a = sweep(p, r * 3.6, 10, closed, up=up); aura.add("aura", *a, col=col(a[0]))
        if closed or far: return
        for end, into in ((0, 1), (-1, -2)):  # a black boot on each end, and the wire that leaves it for the frame
            d = unit((p[end] - p[into])[None])[0]; solid.add("black", *sweep(np.stack([p[end] - d * .0045, p[end] - d * .002, p[end] + d * .003, p[end] + d * .0045]), np.array([r * 1.12, r * 1.22, r * 1.22, r * .7]), 12))
    rim = lambda side, r, n=72: np.stack([side * EYE + r * np.cos(np.linspace(0, TAU, n + 1)[:-1]), r * 1.0 * np.sin(np.linspace(0, TAU, n + 1)[:-1]), np.zeros(n)], 1)
    flat = lambda f: (math.copysign(abs(math.cos(f)) ** .55, math.cos(f)) * .62, math.copysign(abs(math.sin(f)) ** .55, math.sin(f)) * 1.15)
    for side in (-1, 1):
        ring = wrap(rim(side, .1115)); solid.add("frame", *sweep(ring, .0105, 14, True, up=(0, 0, 1), uv=(0, 0, 9, .5), section=lambda f: (flat(f)[1], flat(f)[0])))
        # The rim's own tube lies in front of it, not quite closed at the temple, where it is wired.
        th = np.linspace(math.radians(3.5), math.radians(356.5), 74); a = np.stack([side * (EYE + .1115 * np.cos(th)), .1115 * np.sin(th), np.full(74, .0125)], 1); tube(wrap(a), 4 + (side > 0), .0052)
    bridge = np.stack([np.linspace(-.026, .026, 13), .052 + .010 * np.cos(np.linspace(-1.5, 1.5, 13)), np.full(13, .002)], 1); solid.add("frame", *sweep(wrap(bridge), .0085, 12, uv=(0, 0, 1, .5)))
    # The brow: a bar over both rims the digits stand on.
    x = np.linspace(-.218, .218, 49); brow = np.stack([x, .1235 - .030 * (np.abs(x) / .218) ** 3, np.full(49, .002)], 1); solid.add("frame", *sweep(wrap(brow), .0088, 14, uv=(0, 0, 8, .5), section=flat))
    high, step = HIGH, STEP
    for k, d in enumerate(int(c) for c in str(year)):
        start = solid.count
        # Whoever reads them stands before the face and sees its +x on the left: digits and their order are laid out the other way about.
        p = digit(d); lift = .139 - .012 * (abs(k - 1.5) - .5); x0 = (1.5 - k) * step; lean = (1.5 - k) * -.035
        q = np.stack([(.31 - p[:, 0]) * high * .98, p[:, 1] * high], 1); q = np.stack([q[:, 0] * math.cos(lean) - q[:, 1] * math.sin(lean), q[:, 0] * math.sin(lean) + q[:, 1] * math.cos(lean)], 1)
        # Each digit is flat and turned only a third as far as the brow it stands on: a row that follows the face shows its end edge-on.
        foot, yaw = wrap([(x0, lift, .006)])[0], x0 / .40 * .34; stand = lambda c: foot + np.stack([c[:, 0] * math.cos(yaw), c[:, 1], -c[:, 0] * math.sin(yaw)], 1)
        tube(stand(q), k, .0070)
        if (c := bar(d)) is not None: tube(stand(np.stack([(.31 - c[:, 0]) * high * .98, c[:, 1] * high], 1)), k, .0056)
        if seen is not None: seen.append((start, solid.count - start))
        for u in () if far else (-.019, .019):  # two clear posts carry each digit
            solid.add("post", *sweep(wrap(np.array([(x0 + u, .118, .002), (x0 + u, .128, .003), (x0 + u, lift + .010, .004)])), .0022, 8))
    for side in (-1, 1):  # temples: from the brow's end round the head, down behind
        path = np.array([(side * .2235, .088, .076), (side * .249, .086, .035), (side * .266, .082, -.04), (side * .272, .076, -.14), (side * .266, .062, -.24), (side * .252, .020, -.305), (side * .244, -.020, -.325)])
        t = np.linspace(0, len(path) - 1, 40); p = np.stack([np.interp(t, np.arange(len(path)), path[:, c]) for c in range(3)], 1)
        for _ in range(8): p[1:-1] = .25 * p[:-2] + .5 * p[1:-1] + .25 * p[2:]
        solid.add("frame", *sweep(p, np.interp(np.linspace(0, 1, 40), [0, .1, .75, 1], [.0085, .0075, .0062, .0078]), 10, up=(0, 1, 0), uv=(0, 0, 9, .5)))
        if not far: solid.add("steel", *slab((.010, .017, .012), (side * .2265, .088, .080), power=5))
    if not far:
        # The little battery on the right temple, its lid screw and its lamp.
        solid.add("black", *slab((.017, .034, .062), (.2795, .073, -.075), power=8)); solid.add("steel", *revolve([(.0001, 0), (.0042, 0), (.0042, .0016), (.0001, .0024)], 14))
        m = solid.nrm[-1]; q = solid.pos[-1]; solid.pos[-1] = np.stack([q[:, 1] + .2880, q[:, 0] + .060, q[:, 2] - .095], 1); solid.nrm[-1] = np.stack([m[:, 1], m[:, 0], m[:, 2]], 1); t = solid.subs["steel"][-1]; o = t.min(); solid.subs["steel"][-1] = outward(solid.pos[-1], solid.nrm[-1], t - o) + o
        solid.add("lamp", *slab((.004, .005, .005), (.2885, .084, -.055), power=2.4, n=6))
    if seen is not None: return {"Glasses": solid.done(), "GlassesGas": gas.done(), "GlassesGlass": glass.done(), "GlassesAura": aura.done()}
    if far: return {"GlassesFar": occlude(solid.done(), .035, 16), "GlassesGasFar": gas.done(), "GlassesAuraFar": aura.done()}
    return {"Glasses": occlude(solid.done(), .035), "GlassesGas": gas.done(), "GlassesGlass": glass.done(), "GlassesAura": aura.done()}


# ---------------------------------------------------------------- the postcard
def postcard(nx=28, ny=18, w=.156, h=.110, thick=.0009):
    """A folded card, its cover towards -z as Unity's own quads: x from the fold (0) to the open edge (1), two leaves, each with two faces and an edge.
    col.r: leaf (0 back, 1 cover), col.g: face (0 outside, 1 inside). The shader opens and bends it."""
    part = Part(); u, v = np.meshgrid(np.linspace(0, 1, nx + 1), np.linspace(0, 1, ny + 1)); flat = np.stack([u * w, (v - .5) * h, np.zeros_like(u)], -1).reshape(-1, 3); uv = np.stack([u, v], -1).reshape(-1, 2); g = grid(ny + 1, nx + 1)
    for leaf in (0, 1):
        for face in (0, 1):
            out = (-1 if leaf else 1) * (-1 if face else 1); p = flat + (0, 0, out * thick * .5); n = np.tile([0., 0, out], (len(p), 1)); part.add("card", p, n, uv, outward(p, n, g), np.tile([leaf, face, 0, 1.], (len(p), 1)))
        rim = [(i, 0) for i in range(nx + 1)] + [(nx, j) for j in range(1, ny + 1)] + [(i, ny) for i in range(nx - 1, -1, -1)]; pts, nn, uu = [], [], []
        for i, j in rim:
            q = np.array([i / nx * w, (j / ny - .5) * h, 0]); o = np.array([0., (-1 if j == 0 else 1) if j in (0, ny) else 0, 0]); o[0] = 1 if i == nx else 0; o = o / max(np.linalg.norm(o), 1e-6)
            for z in (-.5, .5): pts.append(q + (0, 0, z * thick)); nn.append(o); uu.append((i / nx, j / ny))
        pts, nn = np.array(pts), np.array(nn); t = np.array([q for k in range(len(rim) - 1) for q in ((2 * k, 2 * k + 1, 2 * k + 2), (2 * k + 1, 2 * k + 3, 2 * k + 2))]); part.add("card", pts, nn, uu, outward(pts, nn, t), np.tile([leaf, .5, 0, 1.], (len(pts), 1)))
    return {"Postcard": part.done()}


# ---------------------------------------------------------------- the file
def write(path, meshes):
    blob, doc = bytearray(), {"meshes": []}
    def put(a): at = len(blob); blob.extend(a.tobytes()); blob.extend(b"\0" * (-len(blob) % 4)); return at
    for name, m in meshes.items():
        n = len(m["pos"]); e = {"name": name, "n": n, "pos": put(m["pos"].astype("<f4")), "nrm": put(np.round(m["nrm"] * 127).astype("i1")), "uv": put(m["uv"].astype("<f4")), "col": put(np.round(np.clip(m["col"], 0, 1) * 255).astype("u1")), "subs": []}
        for k in "ab":
            if np.abs(m[k]).max() > 0: e[k] = put(m[k].astype("<f4"))
        for finish, tri in m["subs"].items(): e["subs"].append({"finish": finish, "at": put(tri.astype("<u2" if n < 65536 else "<u4")), "count": int(tri.size)})
        e["wide"] = n >= 65536; lo, hi = m["pos"].min(0), m["pos"].max(0); doc["meshes"].append(e); print("MESH %-14s %6d corners %6d triangles  %s .. %s" % (name, n, sum(t["count"] for t in e["subs"]) // 3, lo.round(3), hi.round(3)))
    head = json.dumps(doc, separators=(",", ":")).encode(); head += b" " * (-len(head) % 4)
    with open(path, "wb") as f: f.write(b"SHOW" + struct.pack("<i", len(head)) + head + bytes(blob))
    print("WROTE", path, len(blob) + len(head) + 8)


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]; meshes = {}
    meshes.update(lantern()); meshes.update(fountain()); meshes.update(glasses()); meshes.update(glasses(far=True)); meshes.update(postcard())
    write(out, meshes)
