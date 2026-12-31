"""Fit the sculpt of the fox to the estate: mesh for the game, real eyes and lids, a mouth that opens, collar and bell,
skeleton, skin weights, and the lie and length of the fur. Writes Mod/Grounds/Fox.glb.

Units are metres in Unity's axes: X right, Y up, Z forward. The sculpt itself (36 MB) is not in the repository; its hash
is below and in README.md. Stages are kept in --work, so that a late step can be repeated alone:

    python build.py --sculpt fox1.glb --work /tmp/fox  [--from mesh|cut|parts|skin|paint]
"""
import argparse, hashlib, io, json, pickle, struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix, diags
from scipy.sparse.linalg import splu
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
SCALE = .64        # the sculpt is 1.16 units high; she stands 74 cm to the ear tips
MIDDLE = .09       # halfway between fore and hind paws becomes z = 0
SHA = ''           # filled in from the file, see README


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(1e-12, np.linalg.norm(v, axis=-1, keepdims=True))


def ramp(x, a, b):
    k = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


# ------------------------------------------------------------------ the skeleton (right side; the left is its mirror)
JOINTS = [  # name, parent, place
    ('Hips', None, (0, .362, -.190)),
    ('Spine1', 'Hips', (0, .385, -.105)),
    ('Spine2', 'Spine1', (0, .392, -.010)),
    ('Chest', 'Spine2', (0, .385, .085)),
    ('Neck1', 'Chest', (0, .412, .205)),
    ('Neck2', 'Neck1', (0, .474, .262)),
    ('Head', 'Neck2', (0, .545, .305)),
    ('Jaw', 'Head', (0, .512, .345)),
    ('Nose', 'Head', (0, .5085, .5050)),
    ('Tongue1', 'Jaw', (0, .4925, .400)),
    ('Tongue2', 'Tongue1', (0, .4850, .440)),
    ('Bell', 'Neck1', (0, .392, .318)),
    ('Tail1', 'Hips', (0, .392, -.275)),
    ('Tail2', 'Tail1', (0, .366, -.340)),
    ('Tail3', 'Tail2', (0, .353, -.402)),
    ('Tail4', 'Tail3', (0, .351, -.462)),
    ('Tail5', 'Tail4', (0, .354, -.520)),
    ('Tail6', 'Tail5', (0, .359, -.578)),
    ('Tail7', 'Tail6', (0, .364, -.634)),
]
PAIRS = [
    ('Ear', 'Head', (.060, .592, .296)),
    ('EarTip', 'Ear', (.092, .672, .306)),
    ('Eye', 'Head', None),
    ('LidUp', 'Head', None),
    ('LidLow', 'Head', None),
    ('Brow', 'Head', (.0370, .5735, .4270)),
    ('Lip', 'Head', (.0390, .4990, .4270)),
    ('Whisker', 'Head', (.026, .503, .470)),
    ('Blade', 'Chest', (.040, .420, .150)),
    ('Arm', 'Blade', (.052, .322, .236)),
    ('Fore', 'Arm', (.055, .232, .200)),
    ('Wrist', 'Fore', (.0545, .088, .217)),
    ('Paw', 'Wrist', (.0540, .030, .226)),
    ('Thigh', 'Hips', (.058, .345, -.205)),
    ('Shin', 'Thigh', (.079, .222, -.148)),
    ('Hock', 'Shin', (.090, .128, -.240)),
    ('Foot', 'Hock', (.0975, .032, -.226)),
]
# The eye, measured on the sculpt: centre of the opening, its axes, its outline in millimetres.
EYE_AT = np.array([.0406, .5505, .4268])
EYE_N = unit([.602, .123, .789])
EYE_U = unit([.795, 0, -.606])
EYE_V = np.cross(EYE_N, EYE_U); EYE_V = EYE_V if EYE_V[1] > 0 else -EYE_V
EYE_RIM = np.array([(-17.2, -4), (-16.6, 1), (-14.4, 5), (-11, 8.2), (-6, 10.2), (0, 10.9), (5, 10.2), (10, 8.2), (15, 5.2), (18.6, 2.2), (19.0, .2), (17.6, -3),
                    (14.4, -6.5), (10, -9.6), (5, -11.7), (0, -12.7), (-6, -12.7), (-11, -11.6), (-15, -8.8)]) / 1000
EYE_R = .0240
# The line between the lips, from the front to behind the corner of the mouth.
LIP_Z = np.array([.4150, .4250, .4388, .446, .456, .468, .480, .4928, .5300])
LIP_Y = np.array([.5020, .5000, .4972, .4948, .4912, .4872, .4842, .4832, .4832])
CORNER = .4190


def skeleton():
    names, parents, at = [], [], []
    for n, p, x in JOINTS:
        names.append(n); parents.append(p); at.append(x)
    centre = EYE_AT - EYE_N * (EYE_R * .905)
    for n, p, x in PAIRS:
        x = centre if x is None else np.array(x, float)
        for side, s in (('L', -1), ('R', 1)):
            names.append(n + side); parents.append(p + side if any(p == q[0] for q in PAIRS) else p); at.append(np.array(x) * [s, 1, 1])
    order, done = [], set()
    while len(order) < len(names):
        for i, n in enumerate(names):
            if n not in done and (parents[i] is None or parents[i] in done):
                order.append(i); done.add(n)
    return [names[i] for i in order], [parents[i] for i in order], np.array([at[i] for i in order], float)


# ------------------------------------------------------------------ reading
def read_sculpt(path):
    b = Path(path).read_bytes()
    n = struct.unpack_from('<I', b, 12)[0]; doc = json.loads(b[20:20 + n]); buf = b[28 + n:]

    def acc(i):
        a = doc['accessors'][i]; v = doc['bufferViews'][a['bufferView']]
        t = {5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']]; w = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]
        return np.frombuffer(buf, t, a['count'] * w, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, w)
    p = doc['meshes'][0]['primitives'][0]; at = p['attributes']
    im = doc['images'][doc['textures'][doc['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]
    v = doc['bufferViews'][im['bufferView']]; o = v.get('byteOffset', 0)
    V = acc(at['POSITION']).astype(float); T = acc(p['indices']).reshape(-1, 3).astype(np.int64)
    V = np.stack([-V[:, 0], V[:, 1] - V[:, 1].min(), V[:, 2]], 1) * SCALE - [0, 0, MIDDLE]
    return V, acc(at['TEXCOORD_0']).astype(float), T[:, [0, 2, 1]], Image.open(io.BytesIO(buf[o:o + v['byteLength']])).convert('RGB'), hashlib.sha256(b).hexdigest()


def weld(V, T, eps=1e-5):
    u, inv = np.unique(np.round(V / eps).astype(np.int64), axis=0, return_inverse=True)
    inv = inv.reshape(-1); F = inv[T]
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    return u * eps, F


def normals(V, T):
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); N = np.zeros_like(V)
    for k in range(3): np.add.at(N, T[:, k], f)
    return unit(N)


# ------------------------------------------------------------------ the mesh for the game
def remesh(V, T):
    import pymeshlab as ml
    V, T = weld(V, T)
    ms = ml.MeshSet(verbose=False); ms.add_mesh(ml.Mesh(V, T))
    ms.meshing_decimation_quadric_edge_collapse(targetfacenum=220000, preservenormal=True)
    # Wrap it: closes the clefts under the locks, which fur would fall into, and leaves one skin.
    ms.generate_alpha_wrap(alpha=ml.PureValue(.0062), offset=ml.PureValue(.0005))
    print('wrapped', ms.current_mesh().face_number(), flush=True)
    ms.meshing_decimation_quadric_edge_collapse(targetfacenum=60000, preservenormal=True)
    P = ml.PureValue; ms.meshing_isotropic_explicit_remeshing(iterations=4, targetlen=P(.0070), checksurfdist=False)
    # The carved locks melt into calm forms: fur of its own will lie on them. Face, ears and paws keep their edges.
    m = ms.current_mesh(); V, T = fair(m.vertex_matrix().copy(), m.face_matrix().astype(np.int64).copy()); ms.add_mesh(ml.Mesh(V, T))
    ms.meshing_isotropic_explicit_remeshing(iterations=8, targetlen=P(.0145), checksurfdist=False)

    def finer(cond, size, it=6):
        ms.set_selection_none(); ms.compute_selection_by_condition_per_vertex(condselect=cond)
        ms.compute_selection_transfer_vertex_to_face(inclusive=False)
        ms.meshing_isotropic_explicit_remeshing(iterations=it, targetlen=P(size), checksurfdist=False, selectedonly=True)
    paws = '(y < 0.07)'
    finer(paws, .0105)
    finer('(y > 0.44) && (z > 0.27)', .0098)
    finer('(z > 0.36) && (y > 0.455) && (y < 0.60)', .0070)
    e = f'((abs(x)-{EYE_AT[0]})^2+(y-{EYE_AT[1]})^2+(z-{EYE_AT[2]})^2 < {.031**2})'
    finer(e + ' || ((z > 0.41) && (y > 0.47) && (y < 0.508))', .0040)
    ms.set_selection_none()
    m = ms.current_mesh(); V, T = m.vertex_matrix().copy(), m.face_matrix().astype(np.int64).copy()
    return V, T


def fair(V, T):
    x, y, z = np.abs(V[:, 0]), V[:, 1], V[:, 2]; amount = np.full(len(V), .0105)
    face = ramp(z, .33, .40) * ramp(y, .44, .465) * (1 - ramp(x, .066, .082)); amount = amount * (1 - face) + .0008 * face
    cheek = ramp(z, .30, .34) * ramp(y, .455, .48) * (1 - ramp(y, .57, .60)) * ramp(x, .066, .082); amount = np.where(cheek > 0, amount * (1 - cheek) + .0085 * cheek, amount)
    ears = ramp(y, .590, .625); amount = amount * (1 - ears) + .0026 * ears; legs = 1 - ramp(y, .19, .235); amount = amount * (1 - legs) + .0035 * legs; paws = 1 - ramp(y, .045, .075); amount = amount * (1 - paws) + .0012 * paws
    for _ in range(3):
        L, area = laplacian(V, T, amount ** 2 / 3); V = splu((diags(area) + L).tocsc()).solve(area[:, None] * V)
    return V, T


def split(V, T, f, touch=None):
    """Cuts every triangle along f = 0. Nearly touching vertices are taken as on the line."""
    f = f.copy(); f[np.abs(f) < 2e-4] = 0
    if touch is None: touch = np.ones(len(T), bool)
    s = np.sign(f); E = {}; V = list(V); F = list(f); out = []

    def cut(a, b):
        k = (a, b) if a < b else (b, a)
        if k not in E:
            t = F[k[0]] / (F[k[0]] - F[k[1]]); E[k] = len(V); V.append(V[k[0]] * (1 - t) + V[k[1]] * t); F.append(0.)
        return E[k]
    for t, ok in zip(T, touch):
        q = s[t]
        if not ok or q.min() >= 0 or q.max() <= 0: out.append(t); continue
        if (q == 0).any():
            i = int(np.where(q == 0)[0][0]); a, b, c = np.roll(t, -i); m = cut(b, c); out += [(a, b, m), (a, m, c)]; continue
        i = next(i for i in range(3) if q[i] * q[i - 1] < 0 and q[i] * q[(i + 1) % 3] < 0)
        a, b, c = np.roll(t, -i); m, n = cut(a, b), cut(c, a); out += [(a, m, n), (m, b, n), (b, c, n)]
    return np.array(V), np.array(out, np.int64), np.array(F)


def polygon(P, uv):
    """Signed distance to a closed outline, negative inside."""
    a, b = P, np.roll(P, -1, 0); d = np.full(len(uv), 1e9); w = np.zeros(len(uv), bool)
    for p, q in zip(a, b):
        e = q - p; t = np.clip(((uv - p) @ e) / (e @ e), 0, 1); d = np.minimum(d, np.linalg.norm(uv - p - t[:, None] * e, axis=1))
        c = (p[1] > uv[:, 1]) != (q[1] > uv[:, 1])
        with np.errstate(divide='ignore', invalid='ignore'): w ^= c & (uv[:, 0] < (q[0] - p[0]) * (uv[:, 1] - p[1]) / (q[1] - p[1]) + p[0])
    return np.where(w, -d, d)


def smooth_loop(P, k):
    n = len(P); t = np.arange(k) * n / k; i = t.astype(int); u = (t - i)[:, None]
    a, b, c, d = P[(i - 1) % n], P[i % n], P[(i + 1) % n], P[(i + 2) % n]
    return .5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3)


def used(V, T, *more):
    k = np.unique(T); r = np.full(len(V), -1); r[k] = np.arange(len(k)); return (V[k], r[T]) + tuple(m[k] for m in more)


def cut_face(V, T):
    """Opens the eyes and parts the lips. Returns the skin, which vertices are the lower lip's, and the rims."""
    rim = smooth_loop(EYE_RIM, 72); eyes = []
    for s in (1, -1):
        at, n, u, v = [w * [s, 1, 1] for w in (EYE_AT, EYE_N, EYE_U, EYE_V)]
        d = V - at; uv = np.stack([d @ u, d @ v], 1); near = np.linalg.norm(d, axis=1) < .034
        f = np.where(near, polygon(rim, uv), 1.)
        V, T, f = split(V, T, f, near[T].all(1))
        T = T[~((f[T] <= 0).all(1))]
        edge = np.where(f == 0)[0]; edge = np.intersect1d(edge, np.unique(T))
        c = at - n * (EYE_R * .905); r = V[edge] - c
        want = c + unit(r) * (EYE_R + .0021); shift = np.zeros_like(V); shift[edge] = want - V[edge]
        # The rim lies on the ball; the skin round it follows softly.
        tree = cKDTree(V[edge]); q = np.where(near)[0]; dist, j = tree.query(V[q]); w = 1 - ramp(dist, 0, .010); V = V.copy(); V[q] += shift[edge][j] * w[:, None]
        eyes.append(edge)
        V, T, keep = used(V, T, np.arange(len(V))); back = np.full(keep.max() + 1, -1); back[keep] = np.arange(len(keep)); eyes = [back[e] for e in eyes]
    # Lips.
    fy = np.interp(V[:, 2], LIP_Z, LIP_Y); f = V[:, 1] - fy; zone = (V[:, 2] > CORNER - .012) & (np.abs(f) < .02)
    f = np.where(zone, f, np.where(f > 0, .02, -.02)); touch = zone[T].any(1) & (V[T][:, :, 2].max(1) > CORNER)
    n0 = len(V); V, T, f = split(V, T, f, touch)
    on = (np.abs(V[:, 1] - np.interp(V[:, 2], LIP_Z, LIP_Y)) < 3e-4) & (V[:, 2] > CORNER)
    line = np.where(on)[0]
    centre_y = V[T].mean(1)[:, 1] - np.interp(V[T].mean(1)[:, 2], LIP_Z, LIP_Y); low = (centre_y < 0) & on[T].any(1)
    copy = np.full(len(V), -1); copy[line] = np.arange(len(V), len(V) + len(line)); V = np.vstack([V, V[line]])
    T = T.copy(); L = T[low]; m = copy[L]; T[low] = np.where(m >= 0, m, L)
    lower = np.zeros(len(V), bool); lower[copy[line]] = True; mark = np.zeros(len(V), np.int8); mark[line] = 1; mark[copy[line]] = 2
    for k, e in enumerate(eyes): mark[e] = 3 + k
    V, T, lower, mark = used(V, T, lower, mark); return V, T, lower, np.where(mark == 1)[0], np.where(mark == 2)[0], [np.where(mark == k)[0] for k in (3, 4)]


# ------------------------------------------------------------------ small parts
class Part:
    """Loose geometry that hangs on one bone, coloured from a swatch."""
    def __init__(self): self.V, self.N, self.C, self.T, self.B = [], [], [], [], []; self.n = 0

    def add(self, V, T, bone, colour, N=None):
        V = np.asarray(V, float); T = np.asarray(T, np.int64); N = normals(V, T) if N is None else unit(N)
        a, b, w = colour if isinstance(colour, tuple) and len(colour) == 3 and np.ndim(colour[2]) == 1 else (colour, colour, np.zeros(len(V)))
        key = tuple(np.round(np.r_[np.asarray(a, float), np.asarray(b, float)], 4)); self.C += [(key, float(k)) for k in w]; self.V.append(V); self.N.append(N); self.T.append(T + self.n); self.B += [bone] * len(V); self.n += len(V)


def grid(P, close_u=False, close_v=False, flip=False):
    n, m = P.shape[:2]; T = []
    for i in range(n if close_u else n - 1):
        for j in range(m if close_v else m - 1):
            a, b, c, d = i * m + j, ((i + 1) % n) * m + j, ((i + 1) % n) * m + (j + 1) % m, i * m + (j + 1) % m
            T += [(a, b, c), (a, c, d)]
    T = np.array(T); return P.reshape(-1, 3), T[:, ::-1] if flip else T


def outward(V, T, c):
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); m = V[T].mean(1)
    return T if np.sum(f * (m - c)) > 0 else T[:, ::-1]


COLLAR_AT, COLLAR_N = np.array([0, .470, .285]), unit([0, .84, .54])      # through the nape and the top of the bib
BROW = (.545, .150, .022)      # as the sculpt is painted above the eye
GOLD, GREEN = (.80, .55, .17), (.040, .135, .070)
LIP, GUM, TONGUE, TOOTH = (.020, .014, .013), (.20, .052, .050), (.62, .20, .20), (.86, .82, .70)


def ball(c, r, n=18, squash=(1, 1, 1)):
    a = np.linspace(0, np.pi, n // 2 + 1); b = np.linspace(0, 2 * np.pi, n + 1)
    P = np.stack([np.sin(a)[:, None] * np.cos(b), np.cos(a)[:, None] * np.ones_like(b), np.sin(a)[:, None] * np.sin(b)], -1)
    V, T = grid(P * r * np.array(squash) + c); return V, outward(V, T, np.array(c)), unit((V - c) / np.array(squash) ** 2)


def eyeballs(part_eye):
    """The balls. Their picture is drawn round the axis: u, v of the eye sheet."""
    out = []
    for s, side in ((-1, 'L'), (1, 'R')):
        n = EYE_N * [s, 1, 1]; c = EYE_AT * [s, 1, 1] - n * (EYE_R * .905); u = unit(np.cross([0, 1, 0], n)); v = np.cross(n, u)
        a = np.radians(np.r_[0, 5, 10, 15, 20, 25, 30, 35, 41, 48, 56, 66, 78, 92, 108]); b = np.linspace(0, 2 * np.pi, 41)
        P = c + EYE_R * (np.cos(a)[:, None, None] * n + np.sin(a)[:, None, None] * (np.cos(b)[:, None] * u + np.sin(b)[:, None] * v))
        # The cornea stands out a little and catches the light.
        P += n * (.0008 * np.maximum(0, 1 - (a / np.radians(38)) ** 2) ** 2)[:, None, None]
        V, T = grid(P); T = outward(V, T, c)
        q = np.stack([np.cos(b) * np.ones_like(a)[:, None], np.sin(b) * np.ones_like(a)[:, None]], -1) * (a / np.radians(110))[:, None, None] * .5 + .5
        out.append((V, normals_smooth(V, T), q.reshape(-1, 2), T, 'Eye' + side))
    return out


def normals_smooth(V, T):
    u, inv = np.unique(np.round(V * 1e6).astype(np.int64), axis=0, return_inverse=True); inv = inv.reshape(-1); f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); N = np.zeros((len(u), 3))
    for k in range(3): np.add.at(N, inv[T[:, k]], f)
    return unit(N)[inv]


def flange(P, V, rims):
    """The inner edge of the opening, dark, so that nobody looks past the ball into the head."""
    for s, e in zip((1, -1), rims):
        n, u, v = [w * [s, 1, 1] for w in (EYE_N, EYE_U, EYE_V)]; c = EYE_AT * [s, 1, 1] - n * (EYE_R * .905); q = V[e]; a = np.arctan2((q - c) @ v, (q - c) @ u); q = q[np.argsort(a)]
        inner = c + unit(q - c) * (EYE_R - .0004); inner = c + unit(inner - c - n * .0040) * (EYE_R + .0001); Q = np.stack([q, c + unit(.45 * (q - c) + .55 * (inner - c)) * (EYE_R + .0013), inner], 1); vv, T = grid(Q, True); f = np.cross(vv[T[:, 1]] - vv[T[:, 0]], vv[T[:, 2]] - vv[T[:, 0]]); T = T if np.sum(f @ n) > 0 else T[:, ::-1]
        P.add(vv, T, 'Head', LIP)


def lids(P, brow):
    """A cap over each ball, above and below. Open, it hides behind the brow; the bones turn it down. Built in the CLOSED place."""
    edge = np.array(LIP) * 1.2
    for s, side in ((-1, 'L'), (1, 'R')):
        n, u, v = [w * [s, 1, 1] for w in (EYE_N, EYE_U, EYE_V)]; c = EYE_AT * [s, 1, 1] - n * (EYE_R * .905)
        for bone, a0, a1, R in (('LidUp', -27, 74, .0014), ('LidLow', -78, -23, .0011)):
            a = np.radians(np.linspace(a0, a1, 13)); b = np.radians(np.linspace(-66, 66, 23))
            # The slit of the closed eye hangs a little, lower towards the nose as the opening does.
            sag = np.radians(-9 * np.cos(b * 1.2) + 7 * np.sin(b)); A = a[:, None] + sag[None] * (1 - ramp(np.abs(a - (a[0] if bone == 'LidUp' else a[-1])), 0, np.radians(60)))[:, None]
            Q = c + (EYE_R + R) * (np.cos(A)[..., None] * (np.cos(b)[None, :, None] * n + np.sin(b)[None, :, None] * u) + np.sin(A)[..., None] * v)
            V, T = grid(Q); T = outward(V, T, c); k = np.abs(np.repeat(np.arange(13), 23) - (0 if bone == 'LidUp' else 12)); w = ramp(k, .5, 1.6)
            P.add(V, T, bone + side, (edge, brow, w))


def mouth(P, V, upper, lower):
    """Palate and floor between the two lips, teeth, tongue."""
    def ordered(ids):
        p = V[ids]; r = p[p[:, 0] >= 0]; l = p[p[:, 0] < 0]
        # Along the lip by arc: from the right corner round the front to the left one.
        key = lambda q: np.arctan2(np.abs(q[:, 0]) / .034, (q[:, 2] - CORNER) / (V[ids][:, 2].max() - CORNER))
        r = r[np.argsort(-key(r))]; l = l[np.argsort(key(l))]; return np.vstack([r, l])
    lip = ordered(upper); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(lip, axis=0), axis=1))]; t = np.linspace(0, d[-1], 41); lip = np.stack([np.interp(t, d, lip[:, k]) for k in range(3)], 1)
    half = lip[:21], lip[:19:-1]; k = np.linspace(0, 1, 9)
    for up, bone in ((1, 'Head'), (-1, 'Jaw')):
        rows = []
        for a, b in zip(*half):
            w = np.abs(a[0] - b[0]); arch = (min(.0095, .42 * w) if up > 0 else min(.0036, .16 * w)) * np.sin(np.pi * k) ** .6
            r = a * (1 - k)[:, None] + b * k[:, None]; r[:, 1] += up * arch; r[:, 2] -= .0015 * np.sin(np.pi * k); rows.append(r)
        Q = np.array(rows); v, T = grid(Q); N = normals(v, T); T = T if N[len(N) // 2, 1] * up < 0 else T[:, ::-1]
        e = np.minimum(np.tile(k, 21), 1 - np.tile(k, 21)); P.add(v, T, bone, (LIP, GUM, ramp(e, .0, .14)))

    def tooth(at, h, r, bone, lean=0.):
        up = 1 if h > 0 else -1; b = np.linspace(0, 2 * np.pi, 7); k = np.linspace(0, 1, 4)
        Q = np.array([[at + np.array([np.cos(a) * r * (1 - q) ** .7, h * q, np.sin(a) * r * (1 - q) ** .7 - lean * q * q]) for a in b] for q in k]); v, T = grid(Q); T = outward(v, T, at + [0, h * .3, 0]); P.add(v, T, bone, TOOTH)
    y = lambda z: np.interp(z, LIP_Z, LIP_Y)
    tip = lip[:, 2].max()
    for s in (-1, 1):
        for x, z, hu, hl, r in ((.0050, tip - .0075, -.0035, .003, .0014), (.0122, tip - .0125, -.0100, .0, .0022), (.0100, tip - .0085, .0, .0085, .0020), (.0150, tip - .024, -.0040, .0035, .0018), (.0175, tip - .034, -.0045, .0045, .0022),
                                (.0200, tip - .044, -.0050, .005, .0025)):
            at = np.array([s * x * .78, y(z), z - .0035])
            if hu: tooth(at + [0, .0012, 0], hu, r, 'Head', .002 if hu < -.008 else 0)
            if hl: tooth(at - [0, .0012, 0], hl, r, 'Jaw', .002 if hl > .008 else 0)
    # Tongue: lies on the floor, two bones.
    k = np.linspace(0, 1, 15); b = np.linspace(0, 2 * np.pi, 13); Q = []
    for q in k:
        z = .372 + q * .108; w = .0105 * (1 - ramp(q, .82, 1.0) * .93); h = .0030 * (1 - ramp(q, .82, 1.) * .8)
        Q.append([[np.cos(a) * w, y(max(z, CORNER)) - .0052 + np.sin(a) * h - (.0016 * np.cos(np.clip(np.cos(a), -1, 1) * 1.2) if np.sin(a) > 0 else 0), z] for a in b])
    v, T = grid(np.array(Q)); T = outward(v, T, v.mean(0)); z = v[:, 2]
    n0 = P.n; P.add(v, T, 'Tongue1', TONGUE); far = z > .436
    for i in np.where(far)[0]: P.B[n0 + i] = 'Tongue2'
    for i in np.where(z < .39)[0]: P.B[n0 + i] = 'Jaw'


def whiskers(P):
    rng = np.random.default_rng(5)
    for s, side in ((-1, 'L'), (1, 'R')):
        for k in range(9):
            row, col = k // 3, k % 3; a = np.array([s * (.0185 + .0035 * col), .4985 + .0052 * row, .492 - .009 * col]); L = .052 + .020 * col + .008 * rng.random()
            d = unit([s * 1., -.16 + .22 * row + .06 * rng.random(), -.28 - .12 * col]); q = np.linspace(0, 1, 6)
            c = a + d * (L * q)[:, None] + np.array([0, -1, -.4]) * (.016 * q * q)[:, None]
            for up in (np.array([0, 1., 0]), unit(np.cross(d, [0, 1, 0]))):
                w = .00042 * (1 - .85 * q)[:, None]; Q = np.stack([c - up * w, c + up * w], 1); v, T = grid(Q); T = np.vstack([T, T[:, ::-1] + len(v)]); v = np.vstack([v, v])
                P.add(v, T, 'Whisker' + side, (.80, .76, .70) if k % 4 else (.05, .04, .04), np.tile(unit([s * .3, .9, .3]), (len(v), 1)))


def pinch(V):
    """The neck narrows where the band sits."""
    d = V - COLLAR_AT; h = d @ COLLAR_N; r = d - np.outer(h, COLLAR_N); w = (1 - ramp(np.abs(h), .005, .034)) * (np.linalg.norm(r, axis=1) < .15)
    return V - unit(r) * (.0130 * w)[:, None]


def collar(P, V, T):
    """A band round the neck where the fur parts, a ring and the bell."""
    at, n = COLLAR_AT, COLLAR_N; u = np.array([1., 0, 0]); v = np.cross(n, u)
    d = V - at; near = (np.abs(d @ n) < .010) & (np.linalg.norm(d, axis=1) < .16); q = np.stack([d[near] @ u, d[near] @ v], 1); ang = np.arctan2(q[:, 1], q[:, 0]); rad = np.linalg.norm(q, axis=1)
    b = np.linspace(-np.pi, np.pi, 73)[:-1]; R = np.array([np.percentile(rad[np.argsort(np.abs((ang - a + np.pi) % (2 * np.pi) - np.pi))[:9]], 70) for a in b])
    for _ in range(10): R = (np.roll(R, 1) + 2 * R + np.roll(R, -1)) / 4
    R = R + .0030
    prof = np.array([(-.0085, 0), (-.0080, .0024), (-.004, .0033), (.004, .0033), (.0080, .0024), (.0085, 0), (.006, -.0014), (-.006, -.0014)])
    Q = np.array([[at + (np.cos(a) * u + np.sin(a) * v) * (r + h) + n * w for w, h in prof] for a, r in zip(b, R)]); vv, TT = grid(Q, True, True); TT = outward_ring(vv, TT, at, n)
    P.add(vv, TT, 'Neck1', GREEN)
    # Lowest point in front: there the ring sits.
    k = int(np.argmin(np.abs(b - (np.pi / 2 if v[1] < 0 else -np.pi / 2)))); front = at + (np.cos(b[k]) * u + np.sin(b[k]) * v) * (R[k] + .0055)
    ring = front + np.array([0, -.004, .003]); a = np.linspace(0, 2 * np.pi, 15); c = np.linspace(0, 2 * np.pi, 7)
    Q = np.array([[ring + np.array([0, np.cos(i) * (.0062 + .0014 * np.cos(j)), np.sin(i) * (.0062 + .0014 * np.cos(j))]) + np.array([.0014 * np.sin(j), 0, 0]) for j in c] for i in a]); vv, TT = grid(Q); P.add(vv, outward_ring(vv, TT, ring, np.array([1., 0, 0])), 'Neck1', GOLD)
    pivot = ring - [0, .0058, 0]; bell = pivot - [0, .0205, 0]; r = .0185
    vv, TT, nn = ball(bell, r, 26, (1, .96, 1)); dark = (.035, .022, .010); C = np.zeros(len(vv)); e = (vv - bell) / r
    slot = (e[:, 1] < -.18) & (np.abs(e[:, 0]) < .10); C[slot] = 1.; hole = (np.hypot(e[:, 0], e[:, 1] + .22) < .20) & (np.abs(e[:, 2]) > .8); C[hole] = 1.; P.add(vv, TT, 'Bell', (GOLD, dark, C), nn)
    b2 = np.linspace(0, 2 * np.pi, 33); Q = np.array([[bell + np.array([np.cos(i) * (r + h), w - .0004, np.sin(i) * (r + h)]) for w, h in ((-.0022, -.0002), (-.0012, .0014), (.0012, .0014), (.0022, -.0002))] for i in b2]); vv, TT = grid(Q); P.add(vv, outward_ring(vv, TT, bell, np.array([0, 1., 0])), 'Bell', np.array(GOLD) * 1.12)
    vv, TT, nn = ball(pivot - [0, .0015, 0], .0042, 10); P.add(vv, TT, 'Bell', GOLD, nn)
    return pivot, (at, n, u, v, b, R)


def outward_ring(V, T, c, n):
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); m = V[T].mean(1) - c; ax = m - np.outer(m @ n, n); r = np.linalg.norm(ax, axis=1).mean(); tube = m - unit(ax) * r
    return T if np.sum(f * tube) > 0 else T[:, ::-1]


# ------------------------------------------------------------------ skin weights
def laplacian(V, T, k=None):
    n = len(V); I, J, W = [], [], []
    for a, b, c in ((0, 1, 2), (1, 2, 0), (2, 0, 1)):
        u = V[T[:, b]] - V[T[:, a]]; v = V[T[:, c]] - V[T[:, a]]; cot = np.sum(u * v, 1) / np.maximum(1e-9, np.linalg.norm(np.cross(u, v), axis=1)); cot = np.clip(cot, .02, 8) / 2
        if k is not None: cot = cot * (k[T[:, b]] + k[T[:, c]]) / 2
        I += [T[:, b], T[:, c]]; J += [T[:, c], T[:, b]]; W += [cot, cot]
    L = coo_matrix((np.concatenate(W), (np.concatenate(I), np.concatenate(J))), shape=(n, n)).tocsr()
    area = np.zeros(n); f = np.linalg.norm(np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]), axis=1) / 6
    for k in range(3): np.add.at(area, T[:, k], f)
    return diags(np.asarray(L.sum(1)).ravel()) - L, area


SEGMENT_END = {'Hips': (0, .372, -.245), 'Neck2': (0, .545, .305), 'Head': (0, .520, .455), 'Tail7': (0, .372, -.690)}


def weights(V, T, names, parents, at, lower):
    """Heat from the bones through the skin (Baran and Popovic), with a hand on what may warm what."""
    idx = {n: i for i, n in enumerate(names)}; child = {}
    for n, p in zip(names, parents): child.setdefault(p, []).append(n)
    bones = [n for n in names if not any(n.startswith(k) for k in ('Eye', 'Lid', 'Tongue', 'Bell', 'Whisker', 'Jaw', 'Nose', 'Brow', 'Lip'))]
    _, F = weld(V, T, 1e-6)          # the lips are one skin for the heat
    u, inv = np.unique(np.round(V * 1e6).astype(np.int64), axis=0, return_inverse=True); inv = inv.reshape(-1); U = u / 1e6; L, area = laplacian(U, inv[T])
    def segs(n):
        i = idx[n]; a = at[i]
        ends = {'Chest': ['Neck1'], 'Hips': [], 'Spine1': ['Spine2'], 'Spine2': ['Chest'], 'Blade': None, 'Neck1': ['Neck2']}
        base = n.rstrip('LR') if n[-1] in 'LR' and n[:-1] in {p[0] for p in PAIRS} else n
        if base in SEGMENT_END: return [(a, np.array(SEGMENT_END[base], float))] + ([(a, at[idx['Tail1']])] if n == 'Hips' else [])
        if base == 'EarTip': return [(a, a + np.array([np.sign(a[0]) * .014, .052, .004]))]
        if base in ('Paw', 'Foot'): return [(a, a + np.array([0, -.012, .050]))]
        c = child.get(n, []); c = [k for k in c if k in bones]
        if base in ends and ends[base]: c = ends[base]
        return [(a, at[idx[k]]) for k in c] or [(a, a)]
    D = np.zeros((len(U), len(bones)))
    for j, n in enumerate(bones):
        d = np.full(len(U), 1e9)
        for a, b in segs(n):
            e = b - a; t = np.clip(((U - a) @ e) / max(1e-9, e @ e), 0, 1); d = np.minimum(d, np.linalg.norm(U - a - t[:, None] * e, axis=1))
        side = 1 if n.endswith('R') else -1 if n.endswith('L') else 0
        if side: d = np.where(U[:, 0] * side < -.002, d + .20, d)          # a leg never warms the other side
        tail = n.startswith('Tail')
        if tail: d = np.where(U[:, 2] > at[idx['Tail1']][2] + .012, d + .3, d)
        if n[:-1] in ('Thigh', 'Shin', 'Hock', 'Foot'): d = np.where(U[:, 2] < -.300, d + .3, d) * (1.0 if n[:-1] != 'Thigh' else .80)
        if n[:-1] in ('Arm', 'Blade'): d = d * .82
        if n[:-1] in ('Ear', 'EarTip'): d = np.where(U[:, 1] < .585, d + .05, d)
        if n == 'Head': d = np.where(U[:, 1] > .635, d + .10, d)
        D[:, j] = d
    near = D.min(1); own = D.argmin(1); H = 1 / np.maximum(near, .004) ** 2 * .55
    A = (L + diags(H * area)).tocsc(); lu = splu(A); W = np.stack([lu.solve(H * area * (own == j)) for j in range(len(bones))], 1); W = np.clip(W, 0, None); W /= W.sum(1, keepdims=True)
    full = np.zeros((len(V), len(names)))
    for j, n in enumerate(bones): full[:, idx[n]] = W[inv, j]
    # Jaw: what lies under the line between the lips, growing out from the corner.
    y = np.interp(V[:, 2], LIP_Z, LIP_Y); below = V[:, 1] - y; z = V[:, 2]
    w = ramp(z, .352, CORNER + .012) * (1 - ramp(below, -.004, .000)) * (1 - ramp(np.abs(V[:, 0]), .036, .054))
    front = z > CORNER + .002; w = np.where(front, np.where(below < -5e-5, 1., 0.), w); w = np.where(front & (np.abs(below) < 4e-4), lower.astype(float), w)
    # Behind the corner the cheek stretches: ease in over two centimetres.
    ease = ramp(z, CORNER - .004, CORNER + .020); w = np.where(front & (below < -5e-5) | lower, np.maximum(w * ease, 0), w); w = np.where(lower & (z > CORNER + .02), 1, w)
    # Neck fur below the jaw stays with the neck.
    throat = 1 - ramp(z, .345, .385); w *= 1 - throat
    full *= (1 - w)[:, None]; full[:, idx['Jaw']] += w
    # The ears end where they grow out of the skull: laid back they may not draw the forehead along.
    for n in ('EarL', 'EarR', 'EarTipL', 'EarTipR'):
        k = ramp(V[:, 1], .598, .648) * ramp(np.abs(V[:, 0]), .016, .046); full[:, idx['Head']] += full[:, idx[n]] * (1 - k); full[:, idx[n]] *= k
    # The small muscles of the face: soft patches that move with their own bones.
    for n, r0, r1, much in (('Nose', .009, .021, 1.), ('BrowL', .004, .024, .92), ('BrowR', .004, .024, .92), ('LipL', .003, .021, .85), ('LipR', .003, .021, .85)):
        d = V - at[idx[n]]; k = much * (1 - ramp(np.linalg.norm(d * ([1, 1.35, 1] if n.startswith('Brow') else [1, 1, 1]), axis=1), r0, r1)); k *= ramp(V[:, 1], .5605, .5655) * ramp(np.linalg.norm(V - EYE_AT * [np.sign(at[idx[n]][0]), 1, 1], axis=1), .0185, .0260) if n.startswith('Brow') else 1
        take = full[:, [idx['Head'], idx['Jaw'], idx['Neck2']]] * (k if n.startswith('Lip') else k)[:, None]
        full[:, idx['Head']] -= take[:, 0]; full[:, idx['Jaw']] -= take[:, 1]; full[:, idx['Neck2']] -= take[:, 2]; full[:, idx[n]] += take.sum(1)
    return full


def four(W):
    i = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, i, 1); w = np.where(w < .004, 0, w); w /= w.sum(1, keepdims=True); return i.astype(np.uint8), w


# ------------------------------------------------------------------ the coat: which way it lies, how long it is
def coat(V, N, W, names, colour):
    idx = {n: i for i, n in enumerate(names)}; g = lambda *k: sum(W[:, idx[n]] for n in k); two = lambda n: g(n + 'L', n + 'R')
    x, y, z = V.T; side = np.sign(x)[:, None] * [1, 0, 0]
    up, back = np.array([0, 1., 0]), np.array([0, 0, -1.])
    trunk = back * 1. - up * .30 * ramp(np.abs(x), .02, .08)[:, None] * 1.5
    neck = back * .55 - up * .85; bib = -up * 1. + back * .10
    muzzle = back * 1. + side * .35 + up * .10; cheek = back * .9 + side * .75 - up * .28; crown = back * 1. + up * .25
    tail = back * 1.; leg = -up * 1. + back * .15; ear = up * 1. + side * .25
    F = np.zeros_like(V); L = np.zeros(len(V))
    def mix(w, d, l): nonlocal F, L; F = F + w[:, None] * unit(d); L = L + w * l
    front = ramp(N[:, 2], .15, .6) * ramp(z, .16, .26)
    mix(g('Hips', 'Spine1', 'Spine2') + two('Thigh') * .6, trunk, .74); mix(g('Chest') * (1 - front), trunk, .80); mix(g('Chest') * front, bib, .95)
    w = g('Neck1', 'Neck2'); mix(w * (1 - front), neck, .92); mix(w * front, bib, 1.)
    f = ramp(z, .40, .455); h = g('Head', 'Jaw'); ch = ramp(np.abs(x), .040, .070) * (1 - ramp(y, .555, .585)); crn = ramp(y, .565, .60)
    mix(h * f, muzzle, .13); mix(h * (1 - f) * ch, cheek, .74); mix(h * (1 - f) * (1 - ch) * crn, crown, .30); mix(h * (1 - f) * (1 - ch) * (1 - crn), muzzle, .26)
    mix(two('Ear') + two('EarTip'), ear, .20); mix(two('Blade') + two('Arm') * .7, trunk * .6 - up * .7, .66); mix(two('Arm') * .3 + two('Fore'), leg, .26); mix(two('Wrist') + two('Paw'), leg, .14)
    mix(two('Thigh') * .4, back * .5 - up * .9, .66); mix(two('Shin'), leg * .9 + back * .4, .38); mix(two('Hock') + two('Foot'), leg, .14)
    mix(g(*[f'Tail{k}' for k in range(1, 8)]), tail, 1.18)
    # Bare: nose, inside of the ears nearly, round the eyes.
    nose = ramp(z, .4965, .5015) * ramp(y, .488, .4935); lum = colour @ [.3, .6, .1]; L *= 1 - nose * (lum < .10)
    for s in (-1, 1):
        d = np.linalg.norm(V - EYE_AT * [s, 1, 1], axis=1); L *= .18 + .82 * ramp(d, .021, .046); F += (1 - ramp(d, .020, .034))[:, None] * unit(V - EYE_AT * [s, 1, 1] + 1e-9) * .8
    inner = (two('Ear') + two('EarTip')) * ramp(N[:, 2], .25, .6); L *= 1 - .3 * inner
    lipd = np.abs(y - np.interp(z, LIP_Z, LIP_Y)); L *= np.where(z > CORNER - .01, .25 + .75 * ramp(lipd, .001, .010), 1)
    L *= .35 + .65 * ramp(y, .004, .022)
    F = F - N * np.sum(F * N, 1, keepdims=True); F = unit(F + 1e-9 * up)
    return F, np.clip(L, 0, 1.25)


def smooth(field, V, T, rounds=6):
    n = len(V); e = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]); A = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), shape=(n, n)).tocsr(); d = np.asarray(A.sum(1)).ravel()
    for _ in range(rounds): field = .5 * field + .5 * (A @ field) / (d[:, None] if field.ndim > 1 else d)
    return field


# ------------------------------------------------------------------ writing
def write(path, V, N, UV, tan, J, W, groups, names, parents, at, image, extra):
    """GLB in glTF's axes (Z turned round), one mesh with four groups: what is bare, gold, the eyes, and last the coat (Unity draws the last one again for every further layer of fur)."""
    m = np.array([1, 1, -1]); chunks, views, accs = [], [], []; off = 0

    def add(a, target=None, kind=None, comp=None, mm=False):
        nonlocal off
        b = a.tobytes(); b += b'\0' * (-len(b) % 4); views.append({'buffer': 0, 'byteOffset': off, 'byteLength': len(b), **({'target': target} if target else {})}); chunks.append(b); off += len(b)
        if kind: accs.append({'bufferView': len(views) - 1, 'componentType': comp, 'count': len(a) if kind != 'SCALAR' else a.size, 'type': kind, **({'min': a.min(0).tolist(), 'max': a.max(0).tolist()} if mm else {})}); return len(accs) - 1
        return len(views) - 1
    f4 = lambda a: np.asarray(a, '<f4'); t = tan.copy(); t[:, :3] *= m
    at4 = {'POSITION': add(f4(V * m), 34962, 'VEC3', 5126, True), 'NORMAL': add(f4(N * m), 34962, 'VEC3', 5126), 'TEXCOORD_0': add(f4(UV), 34962, 'VEC2', 5126), 'TANGENT': add(f4(t), 34962, 'VEC4', 5126),
           'JOINTS_0': add(np.asarray(J, 'u1'), 34962, 'VEC4', 5121), 'WEIGHTS_0': add(f4(W), 34962, 'VEC4', 5126)}
    prims = [{'attributes': at4, 'indices': add(np.asarray(g[:, ::-1], '<u4').reshape(-1), 34963, 'SCALAR', 5125), 'material': k} for k, g in enumerate(groups)]
    idx = {n: i for i, n in enumerate(names)}; nodes = []
    for i, n in enumerate(names):
        p = parents[i]; q = at[i] - (at[idx[p]] if p else 0); nodes.append({'name': n, 'translation': (q * m).round(6).tolist(), **({'children': [j for j, k in enumerate(parents) if k == n]} if n in parents else {})})
    ibm = np.tile(np.eye(4), (len(names), 1, 1)); ibm[:, 3, :3] = -(at * m); ib = add(f4(ibm).reshape(len(names), 16), None, 'MAT4', 5126)
    nodes.append({'name': 'Fox', 'mesh': 0, 'skin': 0}); jpg = io.BytesIO(); image.save(jpg, 'JPEG', quality=91, subsampling=0); iv = add(np.frombuffer(jpg.getvalue(), 'u1'))
    doc = {'asset': {'version': '2.0', 'generator': 'Authoring/fox/build.py'}, 'scene': 0, 'scenes': [{'nodes': [0, len(names)]}], 'nodes': nodes, 'meshes': [{'name': 'Fox', 'primitives': prims}], 'skins': [{'joints': list(range(len(names))), 'inverseBindMatrices': ib}],
           'materials': [{'name': k, 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicFactor': 0}} for k in ('Bare', 'Gold', 'Eyes', 'Coat')], 'textures': [{'source': 0}], 'images': [{'bufferView': iv, 'mimeType': 'image/jpeg'}],
           'bufferViews': views, 'accessors': accs, 'buffers': [{'byteLength': off}], 'extras': extra}
    j = json.dumps(doc, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); body = b''.join(chunks)
    Path(path).write_bytes(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(body)) + struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(body), 0x004E4942) + body)


def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
def linear(c): return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def eye_picture(n):
    """Looking straight at the ball, out to 110 degrees: amber with threads, a dark rim, an upright pupil of its own (drawn small; the shader widens it)."""
    y, x = np.mgrid[0:n, 0:n]; x = (x + .5) / n * 2 - 1; y = (y + .5) / n * 2 - 1; a = np.hypot(x, y) * 110; th = np.arctan2(y, x); rng = np.random.default_rng(3)
    k = np.zeros_like(a)
    for f in range(9, 60, 3): k += np.cos(th * f + rng.random() * 6.28 + a * .05 * rng.normal()) * rng.random() / f ** .35
    k /= np.abs(k).max(); r = a / 34
    inner, mid, outer = np.array((.95, .60, .10)), np.array((.80, .36, .035)), np.array((.33, .11, .012)); c = inner * (1 - ramp(r, .25, .62))[..., None] + mid * (ramp(r, .25, .62) * (1 - ramp(r, .62, .98)))[..., None] + outer * ramp(r, .62, .98)[..., None]
    c = c * (1 + .34 * k * ramp(r, .2, .5))[..., None]; white = np.array((.62, .53, .43)) * (1 - .75 * ramp(a, 40, 62))[..., None]; c = c * (1 - ramp(r, .97, 1.05))[..., None] + white * ramp(r, .97, 1.05)[..., None]
    c *= (1 - .93 * np.exp(-((r - 1.0) / .075) ** 2))[..., None]; pupil = np.hypot(x * 110 / 6.4, y * 110 / 15.); c *= ramp(pupil, .90, 1.08)[..., None]; c = c + np.array((.012, .008, .006)); return c


SHEET, EYE_SIZE, SWATCH = 2048, 232, 12


def paint(V, T, raw, size=SHEET):
    """Unwraps the coat and takes the sculpt's colour over by the nearest place on it."""
    import xatlas
    rv, ruv, rt, image = raw; a = xatlas.Atlas(); a.add_mesh(V.astype(np.float32), T.astype(np.uint32)); co = xatlas.ChartOptions(); co.max_iterations = 4; co.normal_deviation_weight = 1.2; co.max_cost = 3.2
    po = xatlas.PackOptions(); po.resolution = size - 260; po.padding = 5; po.bilinear = True; a.generate(co, po); m, F, uv = a[0]; print('atlas', a.width, a.height, 'charts', a.chart_count, 'verts', len(m), flush=True)
    s = (size - 258) / max(a.width, a.height); uv = uv * [a.width, a.height] * s + 2          # the strip along the foot stays free for the eye and the swatches
    pic = np.asarray(image, np.float32) / 255; h = pic.shape[0]
    # Dots all over the sculpt with their colours.
    tri = rv[rt]; ar = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1); rng = np.random.default_rng(1); n = 7000000; pick = rng.choice(len(rt), n, p=ar / ar.sum()); r = np.sqrt(rng.random(n)); q = rng.random(n); b = np.stack([1 - r, r * (1 - q), r * q], 1)
    X = np.einsum('ij,ijk->ik', b, tri[pick]).astype(np.float32); w = np.einsum('ij,ijk->ik', b, ruv[rt[pick]]); C = pic[np.clip((w[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((w[:, 0] % 1 * h).astype(int), 0, h - 1)]; fn = unit(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]))[pick].astype(np.float32); tree = cKDTree(X)
    P = V[m]; Nn = normals(V, T)[m]; pos = np.zeros((size, size, 3), np.float32); nor = np.zeros_like(pos); mask = np.zeros((size, size), bool)
    raster_uv(uv.astype(np.float64), F.astype(np.int64), P, Nn, pos, nor, mask); yy, xx = np.where(mask); sheet = np.zeros((size, size, 3), np.float32)
    dist, j = tree.query(pos[yy, xx], k=10, workers=-1); facing = np.einsum('ijk,ik->ij', fn[j], unit(nor[yy, xx])); ww = np.exp(-(dist / .0011) ** 2) * np.clip(facing, .02, 1) ** 2 + 1e-9; sheet[yy, xx] = np.sum(linear(C[j]) * ww[..., None], 1) / ww.sum(1, keepdims=True)
    q = pos[yy, xx]; nose = np.sqrt((q[:, 0] / .0185) ** 2 + ((q[:, 1] - .5085) / .0150) ** 2 + ((q[:, 2] - .5085) / .0175) ** 2); k = (1 - ramp(nose, .93, 1.05))[:, None]; sheet[yy, xx] = sheet[yy, xx] * (1 - k) + np.array((.016, .013, .013)) * k
    # White locks of the bib that the sculptor laid over the shoulder: copper there, as the rest of it.
    e = unit(nor[yy, xx]); on = ramp(np.abs(q[:, 0]), .042, .056) * ramp(np.abs(e[:, 0]), .36, .60) * ramp(q[:, 1], .238, .268) * (1 - ramp(q[:, 1], .455, .475)) * ramp(q[:, 2], -.20, -.16) * (1 - ramp(q[:, 2], .315, .335)) * (1 - ramp(e[:, 2], .30, .55)); c = sheet[yy, xx]; pale = ramp(c[:, 2], .06, .16); k = (on * pale)[:, None]
    sheet[yy, xx] = c * (1 - k) + np.array((.470, .125, .020)) * k * (.72 + .5 * c.mean(1, keepdims=True))
    # And no copper crumbs in the bib.
    c = sheet[yy, xx]; k = ((1 - ramp(np.abs(q[:, 0]), .030, .048)) * ramp(e[:, 2], .25, .5) * ramp(q[:, 1], .235, .26) * (1 - ramp(q[:, 1], .43, .455)) * ramp(q[:, 2], .20, .24) * ramp(c[:, 0] / np.maximum(c[:, 2], .004), 2.2, 3.4))[:, None]; sheet[yy, xx] = c * (1 - k) + np.array((.78, .70, .58)) * k
    # Bleed over the edges of the charts.
    from scipy.ndimage import distance_transform_edt
    _, ind = distance_transform_edt(~mask, return_indices=True); sheet = sheet[ind[0], ind[1]]
    return m, F.astype(np.int64), uv / size, sheet, (tree, C)


def raster_uv(uv, F, P, N, pos, nor, mask):
    import numba
    global _r
    if '_r' not in globals():
        @numba.njit(cache=False)
        def _r(uv, F, P, N, pos, nor, mask):
            H, W = mask.shape
            for t in range(len(F)):
                a, b, c = uv[F[t, 0]], uv[F[t, 1]], uv[F[t, 2]]; ar = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
                if abs(ar) < 1e-9: continue
                for y in range(max(0, int(min(a[1], b[1], c[1])) - 1), min(H - 1, int(max(a[1], b[1], c[1])) + 1) + 1):
                    for x in range(max(0, int(min(a[0], b[0], c[0])) - 1), min(W - 1, int(max(a[0], b[0], c[0])) + 1) + 1):
                        px = x + .5; py = y + .5; p = ((b[0] - px) * (c[1] - py) - (c[0] - px) * (b[1] - py)) / ar; q = ((c[0] - px) * (a[1] - py) - (a[0] - px) * (c[1] - py)) / ar; r = 1 - p - q
                        if p < -.02 or q < -.02 or r < -.02: continue
                        for k in range(3): pos[y, x, k] = P[F[t, 0], k] * p + P[F[t, 1], k] * q + P[F[t, 2], k] * r; nor[y, x, k] = N[F[t, 0], k] * p + N[F[t, 1], k] * q + N[F[t, 2], k] * r
                        mask[y, x] = True
    _r(uv, F, P, N, pos, nor, mask)


def main():
    ap = argparse.ArgumentParser(description=__doc__); ap.add_argument('--sculpt', required=True); ap.add_argument('--work', type=Path, required=True); ap.add_argument('--from', dest='start', default='mesh'); ap.add_argument('--out', type=Path, default=HERE.parents[1] / 'Mod/Grounds/Fox.glb'); o = ap.parse_args()
    o.work.mkdir(parents=True, exist_ok=True); order = ['mesh', 'cut', 'skin', 'paint', 'write']; start = order.index(o.start)

    def stage(name, make):
        f = o.work / (name + '.pkl')
        if order.index(name) < start and f.exists(): return pickle.loads(f.read_bytes())
        r = make(); f.write_bytes(pickle.dumps(r)); return r
    rv, ruv, rt, image, sha = read_sculpt(o.sculpt)
    V, T = stage('mesh', lambda: remesh(rv, rt)); print('mesh', len(V), len(T), flush=True)
    V, T, lower, up_lip, low_lip, eyes = stage('cut', lambda: cut_face(V, T)); print('cut', len(V), len(T), 'lips', len(up_lip), 'eye rims', [len(e) for e in eyes], flush=True)
    names, parents, at = skeleton(); V = pinch(V)
    P = Part(); mouth(P, V, up_lip, low_lip); flange(P, V, eyes); lids(P, BROW); whiskers(P); pivot, ring = collar(P, V, T); at[names.index('Bell')] = pivot
    W = stage('skin', lambda: weights(V, T, names, parents, at, lower)); print('skin done', flush=True)
    m, F, uv, sheet, (tree, C) = stage('paint', lambda: paint(V, T, (rv, ruv, rt, image)))
    N = normals_smooth(V, T); _, j = tree.query(V, k=6); near = linear(C[j]).mean(1)
    flow, length = coat(V, N, W, names, near); length = np.clip(smooth(length, V, T, 3), 0, 1.25); flow = unit(smooth(flow, V, T, 5)); flow = unit(flow - N * np.sum(flow * N, 1, keepdims=True))
    # The collar presses the fur down where it lies.
    a, n, u, v, b, R = ring; d = V - a; h = np.abs(d @ n); press = (1 - ramp(h, .009, .020)) * (np.linalg.norm(d, axis=1) < .14); length = length * (1 - .72 * press)
    # Root of the fur: the skin goes in under it, so that the outline stays the sculpt's.
    skin = V - N * (np.minimum(length, 1.) * FUR * .50)[:, None]
    # The free strip: eye picture and swatches.
    size = SHEET; e = eye_picture(EYE_SIZE); y0 = size - EYE_SIZE - 4; sheet = sheet.copy(); sheet[y0 - 6:] = 0; sheet[y0:y0 + EYE_SIZE, 4:4 + EYE_SIZE] = e
    keys = sorted(set(k for k, _ in P.C)); wide = 56; per = (size - EYE_SIZE - 40) // (wide + 8); PV, PN = np.concatenate(P.V), np.concatenate(P.N); place = {}
    for k, key in enumerate(keys):
        x = EYE_SIZE + 24 + (k % per) * (wide + 8); y = y0 + (k // per) * SWATCH; w = np.clip((np.arange(-3, wide + 3) - 4) / (wide - 9), 0, 1)[None, :, None]; place[key] = (x, y); sheet[y:y + SWATCH, x - 3:x + wide + 3] = np.array(key[:3]) * (1 - w) + np.array(key[3:]) * w
    suv = np.array([[(place[k][0] + 4.5 + w * (wide - 9)) / size, (place[k][1] + SWATCH / 2) / size] for k, w in P.C]); print('swatches', len(keys), flush=True)
    hug = cKDTree(V); green = np.array([k[0][:3] == tuple(np.round(np.array(GREEN), 4)) for k in P.C]); idx = {n: i for i, n in enumerate(names)}; allV, allN, allUV, allJ, allW, bare = [skin[m]], [N[m]], [uv], [], [], []; j4, w4 = four(W); allJ.append(j4[m]); allW.append(w4[m]); base = len(m); tan = [np.c_[flow[m], length[m]]]
    def loose(v, n, q, t, bone):
        nonlocal base
        i = np.zeros((len(v), 4), np.uint8); i[:, 0] = [idx[b] for b in bone]; w = np.zeros((len(v), 4)); w[:, 0] = 1
        if len(v) == len(green):
            # Every slice of the band keeps its shape and takes the mean of the skin beneath it.
            slices = np.where(green)[0].reshape(-1, 8); _, close = hug.query(v[slices].mean(1), k=14); mean = W[close].mean(1); mean = (np.roll(mean, 1, 0) + 2 * mean + np.roll(mean, -1, 0)) / 4; ji, jw = four(mean); i[slices] = ji[:, None]; w[slices] = jw[:, None]
        allV.append(v); allN.append(n); allUV.append(q); allJ.append(i); allW.append(w); tan.append(np.tile([0, 0, 1, 0.], (len(v), 1))); bare.append(t + base); base += len(v)
    loose(PV, PN, suv, np.concatenate(P.T), P.B)
    ball_group = []
    for v, n, q, t, bone in eyeballs(None): loose(v, n, (q * EYE_SIZE + [4, y0]) / size, t, [bone] * len(v)); ball_group.append(bare.pop())
    bare = np.concatenate(bare); gold = np.zeros(base, bool); gold[len(m):len(m) + len(PV)] = [k[0][:3] in (GOLD, tuple(np.round(np.array(GOLD) * 1.12, 4))) for k in P.C]; shiny = gold[bare].all(1)
    groups = [bare[~shiny], bare[shiny], np.concatenate(ball_group), F]
    V, N, UV, J, W4, TAN = [np.concatenate(k) for k in (allV, allN, allUV, allJ, allW, tan)]
    write(o.out, V, N, UV, TAN, J, W4, groups, names, parents, at, Image.fromarray((srgb(sheet) * 255 + .5).astype(np.uint8)), {'sculpt_sha256': sha, 'fur': FUR, 'eye_radius': EYE_R, 'eye_axis': EYE_N.round(5).tolist(), 'eye_side': EYE_U.round(5).tolist(), 'eye_sheet': [(4 + EYE_SIZE / 2) / SHEET, (SHEET - EYE_SIZE - 4 + EYE_SIZE / 2) / SHEET, EYE_SIZE / 2 / SHEET]})
    print('wrote', o.out, o.out.stat().st_size, 'bytes; vertices', len(V), 'triangles', [len(g) for g in groups], 'bones', len(names))


FUR = .024         # the longest hair, metres (length 1)
if __name__ == '__main__': main()
