"""The brass suit. One mesh per socket; every wheel, hand and fold is moved by the vertex shader (Authoring/FineryShader).

blender -b --factory-startup --python-exit-code 1 -P brass_suit.py -- rig.json words.json [out.bin]
rig.json is a local dump of the player's rest pose, used for fitting and for occlusion. It is not distributed.
Coordinates: metres, x right, y up, z forward, the player's own frame.
"""
import json, struct, sys, zlib
from math import pi, tau, sin, cos, sqrt, atan2, radians
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
ARGV = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = Path(ARGV[2]) if len(ARGV) > 2 else HERE.parents[1] / 'Mod/Finery/suit.bin'
SOCKETS = ['Stand', 'Head Top', 'Body Top', 'Body Bottom', 'Leg Left', 'Leg Right', 'Arm Left', 'Arm Right']

# finishes: colour (sRGB), metal, smoothness, surface kind, glow
PLAIN, BRUSHED, ENAMEL, ENGRAVED, SKY, LINING, STONE, MOON, RUBY, GLASS, TRAIL, PEARLAGE, PANE = range(13)
F = {
    'gold':    ('ffbd60', 1.0, .80, PLAIN, 0), 'brass':  ('e09a48', 1.0, .66, BRUSHED, 0),
    'old':     ('a87038', 1.0, .50, BRUSHED, 0), 'silver': ('e4e8f0', 1.0, .74, BRUSHED, 0),
    'steel':   ('3f6be0', 1.0, .86, PLAIN, 0), 'plate':  ('26305e', .85, .62, PEARLAGE, .20),
    'enamel':  ('2446b4', .10, .88, ENAMEL, 0), 'navy':   ('0b1130', .0, .42, PLAIN, 0),
    'leather': ('1b1f3a', .0, .52, ENGRAVED, 0), 'sole':   ('0d0f18', .0, .35, PLAIN, 0),
    'engraved': ('eab05a', 1.0, .70, ENGRAVED, 0), 'sky':   ('0a1238', .0, .55, SKY, 0),
    'lining':  ('d3dcf2', .1, .62, LINING, 0), 'stone':  ('9db8ee', .0, .93, STONE, .62),
    'odd':     ('ffe2a8', .0, .93, STONE, .0), 'moon':   ('e9e4d2', .0, .30, MOON, .55),
    'ruby':    ('b01038', .0, .95, RUBY, .05), 'glass':  ('dfe9ff', .0, .97, GLASS, 0),
    'line':   ('8fb8ff', .0, .60, PLAIN, 1.0), 'pane':   ('8fb8ff', .0, .0, PANE, 0),
    'wood':   ('74503a', .0, .55, BRUSHED, 0), 'dark':   ('5c4032', .0, .48, BRUSHED, 0),
    'trail':   ('bcd2ff', .0, .0, TRAIL, 0), 'hand':   ('ffd88a', 1.0, .84, PLAIN, .55),
}
STILL, WHEEL, HOUR, MINUTE, SECOND, BALANCE, FORK, PLANET, ORBIT, FOLD, HINGE, ESCAPE = range(12)

Q = 1.             # 1 close by, .4 for the distance


def sg(n, least=6):
    return max(least, int(round(n * Q / 2)) * 2)


parts = []     # dict(socket, fine, blend, V, N, C.., )
state = dict(socket='Body Top', fine=0)


def unit(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-12)


def frame(at, forward, up=(0, 1, 0)):
    """Columns x, y, z(forward) and the place."""
    f = unit(forward)
    r = unit(np.cross(up, f))
    u = np.cross(f, r)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = r, u, f, at
    return m


ROOT = np.eye(4)


def emit(*a, **k):
    if not (Q < 1 and state['fine']):
        emit_(*a, **k)


def emit_(V, faces, finish, M=ROOT, motion=STILL, pivot=(0, 0, 0), axis=(0, 0, 1), ratio=0., uv=None, extra=0., weight=None,
         crease=38, hint=None):
    """Quads and triangles to a part. Corner normals average the faces within the crease angle, so bevels stay crisp."""
    V = np.asarray(V, float)
    tris = []
    for f in faces:
        for k in range(1, len(f) - 1):
            tris.append((f[0], f[k], f[k + 1]))
    T = np.array(tris)
    P = V @ M[:3, :3].T + M[:3, 3]
    key = {}
    weld = np.array([key.setdefault(tuple(np.round(p, 5)), len(key)) for p in P])
    n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    area = np.linalg.norm(n, axis=1)
    keep = area > 1e-10
    T, n, area = T[keep], n[keep], area[keep]
    if hint is not None:          # a point (in the part's frame) the surface faces away from
        c = M[:3, :3] @ np.asarray(hint, float) + M[:3, 3]
        flip = np.einsum('ij,ij->i', n, P[T].mean(1) - c) < 0
        T[flip] = T[flip][:, ::-1]
        n[flip] *= -1
    u = n / area[:, None]
    at = {}
    for i, t in enumerate(T):
        for v in t:
            at.setdefault(weld[v], []).append(i)
    lim = cos(radians(crease))
    pv = M[:3, :3] @ np.asarray(pivot, float) + M[:3, 3]
    ax = unit(M[:3, :3] @ np.asarray(axis, float))
    seen, rows, idx = {}, [], []
    for i, t in enumerate(T):
        for v in t:
            near = [j for j in at[weld[v]] if u[j] @ u[i] >= lim]
            m = unit(n[near].sum(0)) if near else u[i]
            k = (v, tuple(np.round(m, 2)))
            if k not in seen:
                seen[k] = len(rows)
                q = uv[v] if uv is not None else (0., 0.)
                w = weight[v] if weight is not None else ratio
                rows.append((*P[v], *m, *pv, *ax, w, q[0], q[1], extra))
            idx.append(seen[k])
    colour, metal, smooth, kind, glow = F[finish]
    blend = kind in (GLASS, TRAIL, PANE)
    parts.append(dict(socket=state['socket'], fine=state['fine'], blend=blend, rows=np.array(rows), idx=np.array(idx),
                      colour=[int(colour[i:i + 2], 16) for i in (0, 2, 4)], metal=metal, smooth=smooth, kind=kind, glow=glow,
                      motion=motion, finish=finish))


def grid(rows, cols, closed=False, off=0):
    out = []
    for i in range(rows - 1):
        for j in range(cols if closed else cols - 1):
            a, b = i * cols + j, i * cols + (j + 1) % cols
            out.append((a + off, b + off, b + cols + off, a + cols + off))
    return out


def lathe(profile, finish, M=ROOT, seg=48, warp=None, a0=0., a1=tau, **k):
    """profile: (radius, height) along +y, listed so that the surface faces outward."""
    seg = sg(seg, 10)
    closed = abs(a1 - a0 - tau) < 1e-6
    n = seg if closed else seg + 1
    V, uv = [], []
    for h, (r, y) in enumerate(profile):
        for j in range(n):
            a = a0 + (a1 - a0) * j / seg
            p = (r * sin(a), y, r * cos(a))
            V.append(warp(*p, a, h) if warp else p)
            uv.append((a, y))
    P = np.array(profile)
    faces = grid(len(profile), n, closed)
    # Orientation: outward for a profile that climbs.
    faces = [f[::1] for f in faces]
    if k.pop('inward', False):
        faces = [f[::-1] for f in faces]
    emit(V, faces, finish, M, uv=uv, **k)


def ball(at, r, finish, M=ROOT, seg=14, squash=(1, 1, 1), half=False, **k):
    if Q < 1 and r < .009:
        return
    seg = sg(seg)
    prof = []
    rings = seg // 2
    lo = 0 if half else -pi / 2
    for i in range(rings + 1):
        a = lo + (pi / 2 - lo) * i / rings
        prof.append((max(cos(a), 1e-6), sin(a)))
    V, uv = [], []
    for c, s in prof:
        for j in range(seg):
            a = tau * j / seg
            V.append((at[0] + r * squash[0] * c * sin(a), at[1] + r * squash[1] * s, at[2] + r * squash[2] * c * cos(a)))
            uv.append((c * sin(a), c * cos(a)))
    emit(V, grid(len(prof), seg, True), finish, M, uv=uv, hint=at if not half else (at[0], at[1] - r * .3, at[2]), crease=60, **k)


def tube(path, radius, finish, M=ROOT, seg=8, flat=1., cap=True, up=(0, 0, 1), **k):
    P = np.array(path, float)
    if Q < 1:
        P = P[np.unique(np.linspace(0, len(P) - 1, max(4, int(len(P) * .45))).round().astype(int))]
        seg = max(4, seg // 2)
    n = len(P)
    V, uv = [], []
    ref = unit(up)
    run = 0
    for i in range(n):
        t = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        s = unit(np.cross(ref, t)) if abs(ref @ t) < .98 else unit(np.cross((1, 0, 0), t))
        b = np.cross(t, s)
        r = radius(i / (n - 1)) if callable(radius) else radius
        run += np.linalg.norm(P[i] - P[max(i - 1, 0)])
        for j in range(seg):
            a = tau * (j + .5) / seg
            V.append(P[i] + s * r * cos(a) + b * r * flat * sin(a))
            uv.append((run, j / seg))
    faces = [f[::-1] for f in grid(n, seg, True)]
    if cap:
        faces += [tuple(range(seg)), tuple(range((n - 1) * seg, n * seg))[::-1]]
    # outward by construction is checked against the axis below
    c = P.mean(0)
    A = np.array(V)
    f0 = faces[0]
    nrm = np.cross(A[f0[1]] - A[f0[0]], A[f0[2]] - A[f0[0]])
    if nrm @ (A[list(f0)].mean(0) - (P[0] + P[1]) / 2) < 0:
        faces = [f[::-1] for f in faces]
    emit(V, faces, finish, M, uv=uv, crease=50 if seg > 5 else 30, **k)


def band(outer, inner, z0, z1, bevel, finish, M=ROOT, closed=True, back=True, **k):
    """A flat ring between two outlines with as many points each, with bevelled edges. z is the thickness."""
    O, I = np.array(outer, float), np.array(inner, float)
    n = len(O)
    d = I - O
    w = np.linalg.norm(d, axis=1)[:, None]
    e = d / np.maximum(w, 1e-9)
    b = np.minimum(bevel, w * .3)
    loops = [(O, z0 + bevel), (O, z1 - bevel), (O + e * b, z1), (I - e * b, z1), (I, z1 - bevel), (I, z0 + bevel), (I - e * b, z0), (O + e * b, z0)]
    if not back:          # lies on something
        loops = [(O, z0), (O, z1 - bevel), (O + e * b, z1), (I - e * b, z1), (I, z0)]
    if Q < 1:
        loops = [(O, z0), (O, z1), (I, z1), (I, z0)]
    V, uv = [], []
    for L, z in loops:
        for p in L:
            V.append((p[0], p[1], z))
            uv.append((p[0], p[1]))
    m = len(loops)
    faces = []
    for i in range(m if back else m - 1):
        for j in range(n if closed else n - 1):
            a, b_, c, d_ = i * n + j, i * n + (j + 1) % n, ((i + 1) % m) * n + (j + 1) % n, ((i + 1) % m) * n + j
            faces.append((a, b_, c, d_))
    A = np.array(V)
    f0 = faces[(1 if Q < 1 else 2) * (n if closed else n - 1)]      # the front face looks along +z
    if np.cross(A[f0[1]] - A[f0[0]], A[f0[2]] - A[f0[0]])[2] < 0:
        faces = [f[::-1] for f in faces]
    emit(V, faces, finish, M, uv=uv, crease=30, **k)


def circle(r, n, c=(0, 0), a0=0., exact=False):
    n = n if exact else sg(n, 8)
    return [(c[0] + r * sin(a0 + tau * i / n), c[1] + r * cos(a0 + tau * i / n)) for i in range(n)]


def TEETH():
    return 4 if Q == 1 else 2


def teeth(r, count, depth, c=(0, 0), turn=0., sharp=False):
    out = []
    shape = [(0, 0), (.16, 1), (.42, 1), (.58, 0)] if not sharp else [(0, 0), (.42, 1), (.52, 1), (.62, 0)]
    if Q < 1:
        shape = [(0, 0), (.4, 1)]
    for i in range(count):
        for u, d in shape:
            a = turn + tau * (i + u - .29) / count
            out.append((c[0] + (r - depth * .5 + depth * d) * sin(a), c[1] + (r - depth * .5 + depth * d) * cos(a)))
    return out


def blade(path, width, height, finish, M=ROOT, normal=(0, 0, 1), both=True, **k):
    """A faceted leaf along a path: a ridge down the middle and two sharp edges, as on a watch hand."""
    P = np.array(path, float)
    n = len(P)
    V, uv = [], []
    N = unit(normal)
    for i in range(n):
        t = unit(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        nn = unit(N - t * (N @ t))
        s = np.cross(nn, t)
        w = width(i / (n - 1)) if callable(width) else width
        h = height * min(1., .35 + w / .02)
        for o, l in ((-w, 0), (0, h), (w, 0), (0, -h if both else -h * .2)):
            V.append(P[i] + s * o + nn * l)
            uv.append((o, i / (n - 1)))
    faces = grid(n, 4, True) + [(0, 1, 2, 3), tuple(range(4 * n - 4, 4 * n))[::-1]]
    A = np.array(V)
    f = grid(n, 4, True)[(n // 2) * 4]
    if np.cross(A[f[1]] - A[f[0]], A[f[2]] - A[f[0]]) @ N < 0:
        faces = [x[::-1] for x in faces]
    emit(V, faces, finish, M, uv=uv, crease=20, **k)


def cog(c, r, count, z, thick, finish, M, ratio, spokes=5, turn=0., depth=None, hub=None, sharp=False, motion=WHEEL, rim=.24, back=False, **k):
    depth = depth or tau * r / count * .62
    n = count * TEETH()
    spin = dict(motion=motion, pivot=(c[0], c[1], z), ratio=ratio, **k)
    inner = r * (1 - rim)
    band(teeth(r, count, depth, c, turn, sharp), circle(inner, n, c, turn, True), z, z + thick, thick * .22, finish, M, back=back, **spin)
    hub = hub or r * .24
    if Q == 1:
      band(circle(hub, 16, c), circle(hub * .42, 16, c), z - thick * .1, z + thick * 1.25, thick * .2, finish, M, back=back, **spin)
    for i in range(spokes):
        a = turn + tau * i / spokes
        p0, p1 = [(c[0] + q * sin(a), c[1] + q * cos(a), z + thick * .5) for q in (hub * .8, inner * 1.02)]
        blade([p0, tuple((np.array(p0) + p1) / 2), p1], lambda t: r * (.085 - .06 * sin(pi * t)), thick * .42, finish, M, **spin)
    ball((0, 0, 0), hub * .36, 'ruby', M @ frame((c[0], c[1], z + thick * 1.1), (0, 1, 0), (0, 0, 1)), 8, (1, .7, 1), half=True)


# ---- head
def head():
    state['socket'] = 'Head Top'
    # A watch crown on the dome, fluted for the thumb.
    lathe([(.088, 1.699), (.088, 1.712), (.079, 1.719), (.062, 1.722)], 'brass', seg=36)
    flute = lambda x, y, z, a, h: (x * (1 - .075 * (h in (1, 2)) * (.5 - .5 * cos(26 * a))), y, z * (1 - .075 * (h in (1, 2)) * (.5 - .5 * cos(26 * a))))
    lathe([(.052, 1.718), (.063, 1.726), (.063, 1.768), (.052, 1.777), (.036, 1.780)], 'gold', seg=78, warp=flute, crease=48)
    ball((0, 1.778, 0), .034, 'stone', seg=16, squash=(1, .55, 1), half=True)
    lathe([(.041, 1.776), (.041, 1.782), (.033, 1.785)], 'old', seg=26)
    # The circlet sits above the eyes.
    lathe([(.206, 1.622), (.214, 1.626), (.206, 1.655), (.196, 1.659)], 'brass', seg=60)
    lathe([(.2165, 1.6255), (.2185, 1.629), (.2165, 1.6325)], 'gold', seg=60)
    lathe([(.206, 1.652), (.2085, 1.6555), (.203, 1.659)], 'gold', seg=60)
    for s in (-1, 1):
        for j in range(1, 6):
            a = s * (.30 + .46 * j)
            h = .040 if j % 2 else .026
            b = np.array((.2 * sin(a), 1.655, .2 * cos(a)))
            blade([b, b + (0, h * .5, 0), b + (-.012 * sin(a), h, -.012 * cos(a))], lambda t: .013 * (1 - t) ** .8 + .0005, .005, 'gold', normal=(sin(a), 0, cos(a)))
    M = frame((0, 1.664, .213), (0, .25, 1))
    ball((0, 0, 0), .030, 'stone', M @ frame((0, 0, 0), (0, 1, 0), (0, 0, 1)), 16, (1, .6, 1), half=True)
    band(circle(.040, 24), circle(.029, 24), -.006, .007, .002, 'gold', M)
    # A crescent under it, lying on its back.
    arc = [(.058 * sin(t), .006 - .058 * cos(t), .001) for t in np.linspace(-1.9, 1.9, 17)]
    blade(arc, lambda t: .0145 * sin(pi * t) ** .8 + .0006, .006, 'gold', M)
    # Small wheels where the head is hinged.
    for s in (-1, 1):
        M = frame((s * .249, 1.455, -.045), (s, 0, -.18))
        band(circle(.050, 24), circle(.012, 24), -.012, .006, .003, 'old', M)
        cog((0, 0), .041, 18, .007, .008, 'gold', M, .8 * s, 4)


# ---- the movement in the chest
def movement():
    state['socket'] = 'Body Top'
    C = np.array((0, 1.022, 0))
    M = frame(C, (0, 0, 1))
    Z = .3095
    lay = frame((0, 0, 0), (0, 1, 0), (0, 0, -1))   # lathes round z
    ring = M @ np.array([[1, 0, 0, 0], [0, 0, 1, 0], [0, 1, 0, 0], [0, 0, 0, 1.]])
    def turned(profile, finish, **k):
        # profile in (r, z). The handedness changes with the axis swap, so faces are turned round.
        V, uv, seg = [], [], k.pop('seg', 60)
        warp = k.pop('warp', None)
        seg = sg(seg, 12)
        for h, (r, z) in enumerate(profile):
            for j in range(seg):
                a = tau * j / seg
                q = r * (warp(a, h) if warp else 1)
                V.append((q * sin(a), q * cos(a), z))
                uv.append((q * sin(a), q * cos(a)))
        faces = grid(len(profile), seg, True)
        A = np.array(V)
        f = faces[0]
        nrm = np.cross(A[f[1]] - A[f[0]], A[f[2]] - A[f[0]])
        d = np.array((profile[1][0] - profile[0][0], profile[1][1] - profile[0][1]))
        want = np.array((d[1], -d[0]))   # to the right of the profile's run, in (r, z)
        got = np.array((nrm[:2] @ unit(A[f[0]][:2]), nrm[2]))
        if got @ want < 0:
            faces = [x[::-1] for x in faces]
        emit(V, faces, finish, M, uv=uv, **k)
    knurl = lambda a, h: 1 - .018 * (h in (2, 3)) * (.5 - .5 * cos(48 * a))
    turned([(.166, .245), (.166, .320), (.162, .326), (.162, .342), (.156, .351), (.143, .356), (.136, .353), (.132, .344), (.132, Z)], 'gold', seg=96, warp=knurl, crease=42)
    turned([(.1665, .262), (.1735, .268), (.1735, .286), (.1665, .292)], 'old', seg=60)
    turned([(.1545, .3515), (.1525, .3565), (.1465, .3575), (.1445, .3555)], 'enamel', seg=60)
    for i in range(8):
        a = tau * (i + .5) / 8
        p = (.170 * sin(a), .170 * cos(a), .291)
        ball((0, 0, 0), .0085, 'steel', M @ frame(p, (0, 1, 0), (0, 0, 1)), 10, (1, .6, 1), half=True)
    # Main plate, with circular graining, and a chapter of fine dots.
    turned([(.133, Z), (.0001, Z + .0005)], 'plate', seg=48)
    state['fine'] = 1
    for i in range(24):
        a = tau * i / 24
        ball((0, 0, 0), .0022, 'gold', M @ frame((.1275 * sin(a), .1275 * cos(a), Z + .002), (0, 1, 0), (0, 0, 1)), 6, half=True)
    state['fine'] = 0
    g1, g2 = np.array((-.050, .045)), None
    step = lambda c, d, deg: c + d * np.array((cos(radians(deg)), sin(radians(deg))))
    g2 = step(g1, .1015, -11)
    g3 = step(g2, .069, -76)
    g4 = step(g3, .049, 196)
    cog(g1, .060, 40, Z + .006, .0075, 'gold', M, 1., 6)
    cog(g2, .042, 28, Z + .006, .0065, 'brass', M, -40 / 28, 5, turn=.11)
    cog(g3, .027, 18, Z + .006, .006, 'gold', M, 40 / 18, 4)
    cog(g4, .022, 15, Z + .008, .005, 'steel', M, -40 / 15, 4, sharp=True, motion=ESCAPE)
    cog(g1, .034, 24, Z + .017, .004, 'steel', M, 1., 0, sharp=True, hub=.012)
    cog(g2, .016, 12, Z + .015, .006, 'silver', M, -40 / 28, 3)
    # The balance swings in front of them all.
    b = (-.022, -.060)
    spin = dict(motion=BALANCE, pivot=(*b, Z + .024))
    band(circle(.047, 36, b), circle(.0405, 36, b), Z + .021, Z + .0275, .0014, 'gold', M, **spin)
    for i in range(2):
        a = tau * i / 2 + .3
        blade([(b[0] + q * sin(a), b[1] + q * cos(a), Z + .024) for q in (0, .02, .042)], lambda t: .0045 - .0018 * sin(pi * t), .0028, 'gold', M, **spin)
    state['fine'] = 1
    for i in range(10):
        a = tau * i / 10
        ball((b[0] + .048 * sin(a), b[1] + .048 * cos(a), Z + .0243), .0032, 'gold', M, 6, **spin)
    spiral = [(b[0] + r * sin(t), b[1] + r * cos(t), Z + .030) for t in np.linspace(0, tau * 3, 46) for r in [.006 + .0195 * t / (tau * 3)]]
    tube(spiral, .0008, 'steel', M, 4, **spin)
    tube([(g4[0] - .016, g4[1] + .016, Z + .016), (g4[0] - .027, g4[1] + .004, Z + .016), (g4[0] - .016, g4[1] - .017, Z + .016)], lambda t: .0022 + .001 * abs(t - .5), 'steel', M, 5,
         motion=FORK, pivot=(g4[0] - .027, g4[1] + .002, Z + .016))
    state['fine'] = 0
    # Bridges: a long one over the train, a cock over the balance.
    def bridge(points, w, z):
        P = np.array(points, float)
        t = np.linspace(0, 1, 11)
        k = np.linspace(0, 1, len(P))
        path = [(np.interp(q, k, P[:, 0]), np.interp(q, k, P[:, 1])) for q in t]
        path = np.array(path)
        for _ in range(3):
            path[1:-1] = (path[:-2] + 2 * path[1:-1] + path[2:]) / 4
        d = np.gradient(path, axis=0)
        d /= np.linalg.norm(d, axis=1)[:, None]
        nrm = np.stack((-d[:, 1], d[:, 0]), 1)
        ww = np.array([w * (1.15 - .35 * sin(pi * q)) for q in t])[:, None]
        left, right = path + nrm * ww, path - nrm * ww
        cap0 = [path[0] + w * 1.15 * np.array((-d[0] * cos(a) - nrm[0] * sin(a))) for a in np.linspace(-pi / 2, pi / 2, 7)[1:-1]]
        L = np.vstack((left, right[::-1]))
        # A strip between the two sides; ends rounded by the screws' bosses.
        band(left, right, z, z + .0055, .0013, 'silver', M, closed=False)
        for e in (path[0], path[-1]):
            band(circle(w * 1.55, 14, e), circle(w * .5, 14, e), z - .0002, z + .0062, .0013, 'silver', M)
            ball((0, 0, 0), w * .55, 'steel', M @ frame((*e, z + .005), (0, 1, 0), (0, 0, 1)), 10, (1, .45, 1), half=True)
    bridge([(-.108, .040), g1, (.0, .052), g2, (.098, .055)], .0092, Z + .0185)
    bridge([(-.088, -.082), (-.060, -.075), b], .0088, Z + .0335)
    bridge([(.112, -.030), g3, (.052, -.082), (.038, -.108)], .0075, Z + .0165)
    for c, z, r in ((g1, .0245, .0078), (g2, .0245, .0066), (g3, .0225, .0054), (b, .0395, .0074)):
        N = M @ frame((*c, Z + z), (0, 1, 0), (0, 0, 1))
        ball((0, 0, 0), r, 'ruby', N, 12, (1, .6, 1), half=True)
        band(circle(r * 1.55, 14, c), circle(r * .95, 14, c), Z + z - .002, Z + z + .0016, .0006, 'gold', M)
    # Crystal.
    dome = [(.1325, .347)] + [(.1325 * cos(a), .347 + .048 * sin(a)) for a in np.linspace(.18, pi / 2 - .001, 9)]
    turned(dome, 'glass', seg=48, crease=80)


# ---- body
def shell_point(phi, t, fold=1.):
    """The cape. phi from the middle of the back, t from the collar down."""
    half = 1.12 + .42 * t ** 1.4
    a = phi * half
    r = .322 + .020 * t + .175 * t ** 1.2
    r += fold * (.0165 * t ** 1.2 * cos(6.0 * phi * pi / 1.0) + .006 * t * cos(11 * phi + 1.))
    y = 1.196 - .545 * t - .030 * t * cos(phi * pi) + .012 * t * cos(6 * phi * pi)
    return np.array((r * sin(a), y, -r * cos(a) * (1 - .06 * t)))


def body():
    state['socket'] = 'Body Top'
    lathe([(.291, .884), (.303, .892), (.305, .95), (.306, 1.05), (.303, 1.14), (.299, 1.196), (.285, 1.208)], 'enamel', seg=56)
    for y, r in ((.889, .3035), (1.196, .3)):
        lathe([(r, y - .013), (r + .010, y - .008), (r + .010, y + .008), (r, y + .013)], 'gold', seg=56)
    lathe([(.3045, .9055), (.3085, .908), (.3045, .9105)], 'gold', seg=72)
    # Gorget: engraved, open for the jaw.
    lathe([(.300, 1.199), (.302, 1.211), (.283, 1.2215), (.272, 1.2215)], 'engraved', seg=60)
    for s in (-1, 1):
        # Inlaid filets each side of the glass, a star and a chain of rivets.
        for k, w in ((.66, .0062), (.76, .0034)):
            path = [(.3075 * sin(s * k), y, .3075 * cos(s * k)) for y in np.linspace(.912, 1.182, 5)]
            tube(path, w, 'gold', seg=6, up=(0, 0, 1))
        state['fine'] = 1
        for i in range(7):
            a = s * 1.12
            y = .925 + .24 * i / 6
            ball((.306 * sin(a), y, .306 * cos(a)), .0062, 'gold', seg=8)
        state['fine'] = 0
        a = s * .92
        for y, z in ((1.05, .034), (1.142, .016), (.955, .016)):
            M = frame((.3065 * sin(a), y, .3065 * cos(a)), (sin(a), 0, cos(a)))
            for q in range(4):
                b = q * pi / 2
                blade([(0, 0, .001), (z * .5 * sin(b), z * .5 * cos(b), .001), (z * (1.35 if q % 2 == 0 else .9) * sin(b), z * (1.35 if q % 2 == 0 else .9) * cos(b), 0)], lambda t: z * .20 * (1 - t) + .0003, .0035, 'gold', M)
    # The cape.
    cols, rows = (49, 13) if Q == 1 else (25, 6)
    ph = np.linspace(-1, 1, cols)
    tt = np.linspace(0, 1, rows)
    def sheet(off):
        V, uv, w = [], [], []
        for t in tt:
            for p in ph:
                q = shell_point(p, t)
                out = unit((q[0], 0, q[2]))
                V.append(q + out * off)
                uv.append((p * (1.12 + .42 * t ** 1.4) * .32, .545 * t))
                w.append(t)
        return V, uv, w
    axis = dict(motion=FOLD, pivot=(0, 1.19, -.32), axis=(0, 0, -1))
    V, uv, w = sheet(.005)
    f = grid(rows, cols)
    A = np.array(V)
    g = f[len(f) // 2]
    if np.cross(A[g[1]] - A[g[0]], A[g[2]] - A[g[0]])[2] > 0:
        f = [x[::-1] for x in f]
    emit(V, f, 'sky', uv=uv, weight=w, crease=80, **axis)
    V, uv, w = sheet(-.006)
    emit(V, [x[::-1] for x in f], 'lining', uv=uv, weight=w, crease=80, **axis)
    edge = [(-1, t) for t in np.linspace(0, 1, 9)] + [(p, 1) for p in np.linspace(-1, 1, 49)[1:]] + [(1, t) for t in np.linspace(1, 0, 9)[1:]]
    def trim(points, r, finish, seg=6, flat=1.):
        P = [shell_point(p, t) for p, t in points]
        n = len(parts)
        tube(P, r, finish, seg=seg, up=(0, .2, 1), flat=flat, **axis)
        # the fold weight follows the height
        rowsx = parts[-1]['rows']
        for i in range(len(rowsx)):
            d = np.linalg.norm(np.array(P) - rowsx[i, :3], axis=1)
            rowsx[i, 12] = points[int(d.argmin())][1]
    trim(edge, .0125, 'gold', 6)
    trim([(p * .955, .945) for p in np.linspace(-1, 1, 49)], .0042, 'gold', 5)
    state['fine'] = 1
    for i in range(17):
        p = -1 + 2 * (i + .5) / 17
        q = shell_point(p, .972) + unit((shell_point(p, .97)[0], 0, shell_point(p, .97)[2])) * .007
        n0 = len(parts)
        ball(q, .0065, 'stone' if i % 2 else 'gold', seg=8, **axis)
        parts[-1]['rows'][:, 12] = .972
    state['fine'] = 0
    # Collar bar across the shoulders, with the boss that carries the dial.
    path = [(.338 * sin(a), 1.188 + .012 * cos(a * 1.4), -.338 * cos(a)) for a in np.linspace(-1.20, 1.20, 21)]
    tube(path, lambda t: .0165 + .004 * sin(pi * t), 'engraved', seg=8, flat=1., up=(0, 1, .01))
    for s in (-1, 1):
        a = s * 1.22
        p = np.array((.338 * sin(a), 1.19, -.338 * cos(a)))
        M = frame(p, (sin(a), .1, -cos(a) + .5))
        band(circle(.036, 20), circle(.018, 20), -.008, .012, .003, 'gold', M)
        ball((0, 0, 0), .019, 'stone', M @ frame((0, 0, .006), (0, 1, 0), (0, 0, 1)), 14, (1, .6, 1), half=True)
        # The clasp chain to the front.
        for dip, w in ((.030, .0046), (.052, .0030)):
            swag = [(.3145 * sin(s * q), 1.182 - dip * sin(pi * (q - .42) / 1.50), .3145 * cos(s * q)) for q in np.linspace(.42, 1.92, 17)]
            tube(swag, w, 'gold', seg=6, up=(0, 1, .01), cap=False)
        q = .42
        M = frame((.312 * sin(s * q), 1.180, .312 * cos(q)), (sin(s * q), 0, cos(q)))
        band(circle(.018, 18), circle(.011, 18), -.006, .006, .002, 'gold', M)
        ball((0, 0, 0), .0115, 'stone', M @ frame((0, 0, .001), (0, 1, 0), (0, 0, 1)), 12, (1, .6, 1), half=True)
    M = frame((0, 1.182, -.350), (0, .1, -1))
    band(circle(.047, 24), circle(.026, 24), -.012, .012, .003, 'gold', M)
    ball((0, 0, 0), .028, 'stone', M @ frame((0, 0, .004), (0, 1, 0), (0, 0, 1)), 16, (1, .55, 1), half=True)


R0 = .318
DIAL = (0, 1.775, -.322)
BIG = 1.17


def dial():
    state['socket'] = 'Body Top'
    # Its clockwise is the clockwise of whoever stands before the wearer: local x runs to the viewer's right.
    M = np.eye(4)
    M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = (-BIG, 0, 0), (0, BIG, 0), (0, 0, 1), DIAL
    global parts
    first = len(parts)
    band(teeth(.349, 84, .0125), circle(.334, 84 * TEETH(), exact=True), -.007, .007, .002, 'brass', M)
    band(circle(.336, 64), circle(.298, 64), -.011, .011, .003, 'gold', M)
    band(circle(.3305, 64), circle(.3035, 64), -.0135, .0135, .0015, 'enamel', M)
    band(circle(.264, 56), circle(.2545, 56), -.005, .005, .0015, 'gold', M)
    band(circle(.3025, 64), circle(.2945, 64), -.0128, .0128, .001, 'line', M)
    V = [(q * sin(tau * j / 40), q * cos(tau * j / 40), -.008) for q in (.255, .18, .05) for j in range(40)]
    emit(V, grid(3, 40, True), 'pane', M, uv=[(q, j / 40) for q in (1., .6, 0.) for j in range(40)], crease=80)
    for i in range(12):
        a = tau * i / 12
        c = (.317 * sin(a), .317 * cos(a))
        big = .0285 if i % 3 == 0 else .0225
        band(circle(big * 1.32, 14, c), circle(big * .9, 14, c), -.0165, .0165, .0022, 'gold', M)
        ball((*c, 0), big, 'stone', M, 12, (1, 1, .98), extra=(i + 1) / 16)
        # Spears between the two rings.
        blade([(q * sin(a), q * cos(a), 0) for q in (.300, .283, .262)], lambda t: .0085 * (1 - t) + .001, .004, 'gold', M)
    a = tau / 24
    c = (.317 * sin(a), .317 * cos(a))
    band(circle(.0165, 16, c), circle(.0112, 16, c), -.015, .015, .002, 'old', M)
    ball((*c, 0), .0125, 'odd', M, 12, extra=13 / 16)
    state['fine'] = 1
    for i in range(60):
        if i % 5 and i not in (2, 3):
            a = tau * i / 60
            ball((.317 * sin(a), .317 * cos(a), .013), .0032, 'gold', M, 6)
            ball((.317 * sin(a), .317 * cos(a), -.013), .0032, 'gold', M, 6)
    state['fine'] = 0
    # Four spokes stay out of the way of the hands. Flourishes at the feet of the lower two.
    for i in range(8):
        a = tau * (i + .5) / 8
        blade([(q * sin(a), q * cos(a), -.004) for q in (.03, .10, .18, .256)], lambda t: .0042 - .0022 * sin(pi * t), .0028, 'brass', M)
    band(circle(.034, 28), circle(.010, 28), -.009, .004, .002, 'gold', M)
    # Hands.
    def hand(length, w, z, finish, motion, moon):
        k = dict(motion=motion, pivot=(0, 0, z), axis=(0, 0, 1))
        blade([(0, q * length, z) for q in (-.20, -.1, 0, .2, .4, moon - .105)], lambda t: w * (.75 + .35 * sin(pi * t)), .0045, finish, M, **k)
        band(circle(length * .088, 18, (0, moon * length)), circle(length * .055, 18, (0, moon * length)), z - .0035, z + .0035, .0012, finish, M, **k)
        blade([(0, q * length, z) for q in (moon + .085, moon + .15, 1.)], lambda t: w * (1.55 - 1.5 * t) + .0004, .0045, finish, M, **k)
        band(circle(.017, 20), circle(.004, 20), z - .004, z + .004, .0015, finish, M, **k)
    hand(.195, .0100, .010, 'hand', HOUR, .70)
    hand(.288, .0078, .019, 'hand', MINUTE, .80)
    # The same pair behind: whoever walks after the wearer sees a clock that goes backwards.
    hand(.195, .0100, -.018, 'hand', HOUR, .70)
    hand(.288, .0078, -.026, 'hand', MINUTE, .80)
    band(circle(.026, 20), circle(.004, 20), -.031, -.012, .003, 'gold', M)
    k = dict(motion=SECOND, pivot=(0, 0, .026), axis=(0, 0, 1))
    blade([(0, q, .026) for q in (-.07, 0, .15, .296)], lambda t: .0022 - .0014 * t, .002, 'steel', M, **k)
    ball((0, -.058, .026), .0085, 'steel', M, 10, (1, 1, .5), **k)
    ball((0, 0, .027), .0105, 'ruby', M, 12, (1, 1, .8))
    # Wheels that travel round the toothed rim, rolling on it.
    for a, r, n, fin in ((.7, .037, 18, 'gold'), (1.02, .0225, 11, 'silver'), (3.7, .030, 15, 'gold')):
        d = .3475 + r
        c = (d * sin(a), d * cos(a))
        start = len(parts)
        cog(c, r, n, -.0055, .011, fin, M, 1., 4 if r > .025 else 3, back=True)
        for q in parts[start:]:
            q['motion'] = PLANET
            q['rows'][:, 6:9] = M[:3, 3]
            q['rows'][:, 9:12] = M[:3, 2]
            q['rows'][:, 12] = .347 / r
            q['rows'][:, 13:15] = [c[0] * BIG, c[1] * BIG]
            q['kind'] = PLAIN
    # What holds it: two arms from the collar, clear of the lights on the neck.
    for s in (-1, 1):
        path = [(s * .225, 1.190, -.292), (s * .280, 1.26, -.356), (s * .300, 1.35, -.366), (s * .292, 1.44, -.358), (s * .268, 1.50, -.345), (s * .240, 1.462, -.336)]
        t = np.linspace(0, 1, len(path))
        q = np.linspace(0, 1, 15)
        P = np.stack([np.interp(q, t, np.array(path)[:, i]) for i in range(3)], 1)
        for _ in range(3):
            P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4
        tube(P, lambda t: .0155 - .006 * t, 'gold', seg=8, up=(0, 0, 1))
        ball((s * .238, 1.462, -.342), .0165, 'gold', seg=12)
    # The moon on its own road: low before the chest, high behind.
    k = dict(motion=ORBIT, pivot=(0, 1.31, 0), axis=(0, .952, .306))
    O = frame((0, 1.31, 0), (0, .952, .306), (0, 0, 1))
    Q = np.eye(4)
    c = O[:3, :3] @ np.array((.505, 0, 0)) + O[:3, 3]
    ball(c, .040, 'moon', seg=22, **k)
    G = frame(c, (.3, .4, 1))
    H = np.linalg.inv(G)[:3, :3]
    band(circle(.049, 28), circle(.0445, 28), -.003, .003, .001, 'gold', G, motion=ORBIT, pivot=tuple(H @ (np.array((0, 1.31, 0)) - c)), axis=tuple(H @ np.array((0, .952, .306))))
    # Faint light it leaves behind.
    V, uv = [], []
    n = 25
    for i in range(n):
        t = i / (n - 1)
        a = .10 + 1.5 * t
        for s in (-1, 1):
            w = .013 * (1 - t) ** 1.2
            # the wheel turns by the right hand about its axis; the tail points back
            V.append(O[:3, :3] @ np.array((.505 * cos(a), -.505 * sin(a), s * w)) + O[:3, 3])
            uv.append((t, s))
    emit(V, grid(n, 2), 'trail', uv=uv, crease=80, **k)


# ---- waist and limbs
def waist():
    state['socket'] = 'Body Bottom'
    pleat = lambda x, y, z, a, h: (x * (1 + .020 * h * cos(20 * a)), y, z * (1 + .020 * h * cos(20 * a)))
    lathe([(.350, .622), (.332, .70), (.316, .80), (.303, .868)], 'enamel', seg=100, warp=lambda x, y, z, a, h: pleat(x, y, z, a, (3 - h) / 2))
    lathe([(.338, .622), (.320, .70)][::1], 'lining', seg=100, inward=True, warp=lambda x, y, z, a, h: pleat(x, y, z, a, (3 - h) / 2))
    lathe([(.306, .826), (.323, .832), (.323, .872), (.306, .879)], 'leather', seg=64)
    for y in (.832, .872):
        lathe([(.322, y - .0055), (.3285, y), (.322, y + .0055)], 'gold', seg=64)
    n = 12
    for i in range(n):
        a = tau * i / n
        long = i % 2 == 0
        L = .275 if long else .20
        w = .046 if long else .031
        base = np.array((0, .828, 0))
        out = np.array((sin(a), 0, cos(a)))
        def at(t, lift=0.):
            return base + out * (.327 + .050 * t + lift) - np.array((0, L * t, 0))
        k = dict(motion=HINGE, pivot=tuple(at(0)), axis=tuple(np.cross(out, (0, 1, 0))), ratio=1.)
        fin = 'gold' if long else 'silver'
        shape = (lambda t: w * (.42 + .35 * t)) if long else (lambda t: w * (.5 + .2 * t))
        blade([at(t, .004) for t in (0, .2, .40)], shape, .006, fin, normal=tuple(out), **k)
        c = at(.52, .004)
        M = frame(c, out + (0, .19, 0))
        k2 = dict(k)
        inv = np.linalg.inv(M)
        k2['pivot'] = tuple((inv @ np.array((*at(0), 1)))[:3])
        k2['axis'] = tuple(inv[:3, :3] @ np.cross(out, (0, 1, 0)))
        band(circle(w * .98, 16), circle(w * .56, 16), -.0045, .0045, .0016, fin, M, **k2)
        if long:
            ball((0, 0, 0), w * .50, 'stone', M @ frame((0, 0, -.002), (0, 1, 0), (0, 0, 1)), 12, (1, .5, 1), half=True,
                 **{**k, 'pivot': tuple((np.linalg.inv(M @ frame((0, 0, -.002), (0, 1, 0), (0, 0, 1))) @ np.array((*at(0), 1)))[:3]),
                    'axis': tuple(np.linalg.inv(M @ frame((0, 0, -.002), (0, 1, 0), (0, 0, 1)))[:3, :3] @ np.cross(out, (0, 1, 0)))})
        blade([at(t, .004) for t in (.635, .72, 1.)], lambda t: w * (1.12 * (1 - t) ** .9) + .0006, .006, fin, normal=tuple(out), **k)
        ball(at(0, .003), .0085, 'gold', seg=8)
    M = frame((0, .852, .327), (0, 0, 1))
    cog((0, 0), .040, 16, -.002, .011, 'gold', M, -.6, 5)


def leg(s, name):
    state['socket'] = name
    X = s * .1292
    r_leg = lambda y: .110 * min(1, y / .53) ** .62
    T = np.eye(4)
    T[0, 3] = X
    lathe([(r_leg(.28) + .012, .28), (r_leg(.40) + .008, .40), (r_leg(.52) + .004, .515), (.094, .53)], 'navy', T, seg=28)
    for y, fin, h in ((.475, 'gold', .008), (.445, 'gold', .005), (.350, 'steel', .006)):
        r = r_leg(y) + .009
        lathe([(r, y - h), (r + .008, y - h * .5), (r + .008, y + h * .5), (r, y + h)], fin, T, seg=32)
    # Knee cop with a small dial.
    K = frame((X, .405, r_leg(.405) + .013), (0, .05, 1))
    band(circle(.040, 26), circle(.026, 26), -.018, .008, .003, 'gold', K)
    ball((0, 0, 0), .027, 'stone', K @ frame((0, 0, -.004), (0, 1, 0), (0, 0, 1)), 14, (1, .5, 1), half=True)
    # Boot: rings of (height, half width, half length, set forward).
    def rings(rows, finish, seg=30, **k):
        V, uv = [], []
        for y, rx, rz, f in rows:
            for j in range(seg):
                a = tau * j / seg
                e = 1 + .10 * (abs(sin(2 * a)) ** 2) * (rz > rx * 1.2)
                V.append((X + rx * e * sin(a), y, f + rz * e * cos(a)))
                uv.append((a, y))
        fs = grid(len(rows), seg, True)
        emit(V, fs, finish, uv=uv, **k)
    rings([(.0, .080, .140, .034), (.004, .086, .147, .034), (.024, .086, .147, .034), (.028, .080, .140, .034)], 'sole')
    emit([(X + .08 * sin(a), 0, .034 + .14 * cos(a)) for a in np.linspace(0, tau, 24)[:-1]], [tuple(range(23))], 'sole', hint=(X, .05, .034))
    rings([(.028, .083, .143, .034), (.033, .087, .1475, .034), (.040, .083, .143, .034)], 'gold')
    rings([(.034, .081, .138, .034), (.075, .080, .132, .030), (.108, .076, .112, .017), (.150, .073, .084, .002), (.225, .078, .083, 0), (.292, .087, .090, 0)], 'leather')
    # Toe cap, instep strap and the turned cuff.
    V, uv, seg = [], [], 18
    rows_ = [(.036, .0835, .1415), (.060, .0835, .1405), (.083, .080, .1325), (.100, .070, .1155), (.108, .052, .098)]
    for y, rx, rz in rows_:
        for j in range(seg + 1):
            a = -1.02 + 2.04 * j / seg
            e = 1 + .10 * abs(sin(2 * a)) ** 2
            V.append((X + rx * e * sin(a), y, .034 + rz * e * cos(a) + .002))
            uv.append((a, y))
    emit(V, grid(len(rows_), seg + 1), 'engraved', uv=uv)
    lathe([(.079, .170), (.086, .174), (.086, .194), (.079, .198)], 'gold', T, seg=30)
    lathe([(.086, .262), (.099, .270), (.106, .318), (.102, .324), (.092, .318), (.090, .290)], 'engraved', T, seg=36,
          warp=lambda x, y, z, a, h: (x, y + (.020 * abs(cos(2 * a)) ** 3 if h in (2, 3, 4) else 0), z))
    # A small wheel at the outer ankle, driven by the walk.
    A = frame((X + s * .0835, .183, 0), (s, 0, 0))
    cog((0, 0), .033, 14, .002, .009, 'gold', A, 1.4 * s, 4)


def arm(s, name):
    state['socket'] = name
    top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0))
    d = unit(tip - top)
    # y of this frame runs down the arm, z stays forward.
    M = np.eye(4)
    M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = np.cross(d, (0, 0, 1)), d, (0, 0, 1), top
    out = np.array((s, .28, 0))
    O = frame(top + (s * -.005, 0, 0), out, (0, 0, 1))
    # Pauldron: two lames and a cap, open towards the neck.
    def lame(r0, r1, h0, h1, fin, zs, lift):
        V, uv, seg, n = [], [], 26, 6
        for i in range(n):
            t = i / (n - 1)
            r = r0 + (r1 - r0) * sin(t * pi / 2)
            h = h0 + (h1 - h0) * (1 - cos(t * pi / 2))
            for j in range(seg + 1):
                a = -2.0 + 4.0 * j / seg     # round the shoulder, open at the neck
                V.append((r * cos(a) * 1.0, r * sin(a) * zs, h))
                uv.append((a, h))
        # frame: x' = down the shoulder's outside, y' = forward, z' = out
        B = np.eye(4)
        dn = unit(np.cross((0, 0, 1), out) * (-s))
        dn = dn if dn[1] < 0 else -dn
        B[:3, 0], B[:3, 1], B[:3, 2], B[:3, 3] = dn, (0, 0, 1), unit(out), top + unit(out) * lift
        emit(V, grid(n, seg + 1), fin, B, uv=uv, hint=(0, 0, -.12))
        rim = [V[(n - 1) * (seg + 1) + j] for j in range(seg + 1)]
        tube(rim, .0052, 'gold', B, 6, up=(0, 0, 1))
        return B
    lame(.012, .100, .066, .012, 'enamel', .98, .002)
    B = lame(.010, .074, .068, .040, 'engraved', .98, .014)
    G = B.copy()
    G[:3, 3] = B[:3, 3] + B[:3, 2] * .070
    if np.linalg.det(G[:3, :3]) < 0:
        G[:3, 1] *= -1
    cog((0, 0), .033, 14, .000, .008, 'gold', G, .9 * s, 5)
    ball((0, 0, 0), .0145, 'stone', G @ frame((0, 0, .008), (0, 1, 0), (0, 0, 1)), 12, (1, .6, 1), half=True)
    # Gauntlet: a flared cuff and a bracelet.
    def cuff(rows, fin, seg=26, **k):
        V, uv = [], []
        for r, y in rows:
            for j in range(seg):
                a = tau * j / seg
                V.append((r * sin(a), y, r * cos(a)))
                uv.append((a, y))
        fs = grid(len(rows), seg, True)
        A = np.array(V) @ M[:3, :3].T
        f = fs[0]
        nrm = np.cross(A[f[1]] - A[f[0]], A[f[2]] - A[f[0]])
        c = M[:3, :3] @ np.array((0, rows[0][1], 0))
        want = (rows[1][1] - rows[0][1])
        if (nrm @ (A[f[0]] - c) < 0) != (want < 0) and abs(want) > 1e-6:
            fs = [x[::-1] for x in fs]
        emit(V, fs, fin, M, uv=uv, **k)
    cuff([(.060, .275), (.064, .280), (.050, .375), (.040, .432), (.034, .436)], 'leather')
    cuff([(.056, .268), (.066, .271), (.070, .279), (.066, .287), (.061, .289)], 'gold')
    cuff([(.041, .420), (.0455, .424), (.0445, .436), (.036, .441)], 'gold')
    cuff([(.0555, .325), (.0600, .329), (.0585, .345), (.0530, .349)], 'engraved')
    N = frame(top + d * .336 + (s * .060, .012, 0), (s, .29, 0))
    ball((0, 0, 0), .0125, 'stone', N @ frame((0, 0, -.003), (0, 1, 0), (0, 0, 1)), 10, (1, .6, 1), half=True)
    band(circle(.0175, 18), circle(.0115, 18), -.006, .004, .0015, 'gold', N)


def stand():
    """A turned form to keep it on, and a plate on a post before it. Its own mesh, never worn."""
    state['socket'] = 'Stand'
    U = np.eye(4)
    U[1, 3] = .10            # the feet are on the plinth
    lathe([(.43, 0), (.445, .012), (.445, .055), (.425, .070), (.405, .076), (.395, .096), (.0001, .100)], 'wood', seg=56)
    lathe([(.446, .024), (.452, .032), (.446, .040)], 'gold', seg=56)
    lathe([(.18, .56), (.262, .60), (.276, .74), (.272, .90), (.268, 1.06), (.262, 1.19), (.20, 1.225), (.09, 1.235), (.075, 1.27), (.10, 1.30), (.215, 1.335),
           (.240, 1.38), (.236, 1.48), (.215, 1.575), (.185, 1.63), (.15, 1.668), (.09, 1.700), (.0001, 1.712)], 'dark', U, seg=40)
    lathe([(.030, .02), (.030, .57)], 'brass', U, seg=14)
    for s in (-1, 1):
        T = U.copy()
        T[0, 3] = s * .1292
        lathe([(.030, .03), (.042, .12), (.060, .30), (.085, .45), (.095, .55), (.08, .60)], 'dark', T, seg=18)
    lathe([(.0165, .09), (.0125, .11), (.0125, .52), (.018, .535)], 'brass', frame((0, 0, .485), (0, 0, 1)), seg=14)
    P = frame((0, .56, .490), (0, .62, 1))
    n = [(.150 * sg_(cos(a)) , .062 * sg_(sin(a))) for a in np.linspace(0, tau, 41)[:-1]]
    band(n, [(x * .90, y * .80) for x, y in n], -.006, .008, .002, 'gold', P)
    emit([(x * .91, y * .82, .003) for x, y in n] + [(0, 0, .003)], [(i, (i + 1) % 40, 40) for i in range(40)], 'engraved', P, hint=(0, 0, -1), uv=[(x * 6, y) for x, y in n] + [(0, 0)])


def sg_(v):
    """A squarer round."""
    return (1 if v > 0 else -1) * abs(v) ** .45


def occlusion(rig):
    """Sky visibility at each vertex, with the player's own body in the way. Moving parts block nothing."""
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    V, T = [], []
    for m in rig['meshes']:
        if not m['mesh'].startswith('player_') or 'grabber' in m['mesh']:
            continue
        X = np.array(m['M'])
        p = np.array(m['v']) @ X[:3, :3].T + X[:3, 3]
        T += [tuple(int(i) + len(V) for i in t) for t in np.array(m['tri']).reshape(-1, 3)]
        V += p.tolist()
    for q in parts:
        if q['blend'] or q['motion'] in (PLANET, ORBIT, HOUR, MINUTE, SECOND):
            continue
        T += [tuple(int(i) + len(V) for i in t) for t in q['idx'].reshape(-1, 3)]
        V += q['rows'][:, :3].tolist()
    tree = BVHTree.FromPolygons(V, T)
    rng = np.random.default_rng(13)
    k = np.arange(40) + .5
    y = np.sqrt(1 - k / 40)
    rays = np.stack((np.sqrt(k / 40) * np.cos(k * 2.39996), np.sqrt(k / 40) * np.sin(k * 2.39996), y), 1)
    for q in parts:
        ao = np.ones(len(q['rows']))
        if not q['blend']:
            for i, r in enumerate(q['rows']):
                n = r[3:6]
                t = unit(np.cross(n, (0.31, .9, .22)))
                b = np.cross(n, t)
                D = rays[:, :1] * t + rays[:, 1:2] * b + rays[:, 2:] * n
                o = Vector(r[:3] + n * .0016)
                hit = 0.
                for d in D:
                    h = tree.ray_cast(o, Vector(d), .22)
                    if h[0] is not None:
                        hit += 1 - h[3] / .22 * .8
                ao[i] = 1 - hit / len(D)
        q['ao'] = ao


def write(rig):
    where = {}
    for s in rig['sockets']:
        where.setdefault(s['name'].replace('Cosmetic Parent - ', ''), np.array(s['M']))
    from mathutils import Matrix
    where['Stand'] = np.eye(4)
    blob = bytearray(b'SUIT' + struct.pack('<i', 2))
    words = json.dumps(json.loads(Path(ARGV[1]).read_text()), ensure_ascii=False).encode()
    blob += struct.pack('<i', len(words)) + words
    rest = SOCKETS[1:]
    blob += struct.pack('<i', len(rest))
    for s in rest:
        q = Matrix(where[s][:3, :3].tolist()).to_quaternion()
        blob += struct.pack('<i', len(s)) + s.encode() + struct.pack('<7f', *where[s][:3, 3], q.x, q.y, q.z, q.w)
    groups = [(s, f, b) for s in SOCKETS for b in (0, 1) for f in (0, 1, 2)]
    groups = [g for g in groups if any((p['socket'], p['fine'], int(p['blend'])) == g for p in parts)]
    blob += struct.pack('<i', len(groups))
    total = 0
    for s, f, b in groups:
        mine = [p for p in parts if (p['socket'], p['fine'], int(p['blend'])) == (s, f, b)]
        inv = np.linalg.inv(where[s])
        R = inv[:3, :3]
        P, N, C, U0, U1, U2, U3, I = [], [], [], [], [], [], [], []
        n = 0
        for p in mine:
            r = p['rows']
            P.append(r[:, :3] @ R.T + inv[:3, 3])
            N.append(r[:, 3:6] @ R.T)
            C.append(np.column_stack((np.tile(p['colour'], (len(r), 1)), np.clip(p['ao'], 0, 1) * 255)))
            U0.append(np.tile((p['metal'], p['smooth'], p['kind'], p['glow']), (len(r), 1)))
            U1.append(np.column_stack((r[:, 6:9] @ R.T + inv[:3, 3], np.full(len(r), p['motion']))))
            U2.append(np.column_stack((r[:, 9:12] @ R.T, r[:, 12])))
            U3.append(np.column_stack((r[:, 13:16], np.zeros(len(r)))))
            I.append(p['idx'] + n)
            n += len(r)
        P, N, C, U0, U1, U2, U3, I = map(np.concatenate, (P, N, C, U0, U1, U2, U3, I))
        assert n < 65536, (s, n)
        assert np.isfinite(P).all() and np.isfinite(N).all()
        name = s.encode()
        blob += struct.pack('<i', len(name)) + name + struct.pack('<iiii', f, b, n, len(I))
        blob += P.astype('<f4').tobytes() + N.astype('<f4').tobytes() + C.round().astype('u1').tobytes()
        for u in (U0, U1, U2, U3):
            blob += u.astype('<f4').tobytes()
        blob += I.astype('<u2').tobytes()
        total += len(I) // 3
        print(f'{s:12} fine {f} blend {b}: {n} vertices, {len(I) // 3} triangles')
    OUT.parent.mkdir(parents=True, exist_ok=True)
    c = zlib.compressobj(9, zlib.DEFLATED, -15)
    OUT.write_bytes(c.compress(bytes(blob)) + c.flush())
    print('total', total, 'triangles', OUT.stat().st_size, 'bytes')


def everything():
    head(); movement(); body(); dial(); waist()
    leg(-1, 'Leg Left'); leg(1, 'Leg Right')
    arm(-1, 'Arm Left'); arm(1, 'Arm Right')


if __name__ == '__main__':
    rig = json.loads(Path(ARGV[0]).read_text())
    everything()
    occlusion(rig)
    close = parts
    parts = []
    stand()
    occlusion(dict(meshes=[]))
    close += parts
    parts, Q = [], .32
    everything()
    for q in parts:
        q['fine'] = 2         # the whole suit for the distance
    occlusion(rig)
    parts = close + parts
    write(rig)
    from collections import Counter
    c = Counter()
    for q in close:
        c[q['socket'], q['finish'], q['motion']] += len(q['idx']) // 3
    print(c.most_common(9))
