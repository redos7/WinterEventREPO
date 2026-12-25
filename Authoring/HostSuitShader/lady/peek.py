"""A quick picture of dense grids: points, a depth buffer, soft light. For judging shapes only."""
import json, sys
from pathlib import Path
import numpy as np
from math import radians, sin, cos
sys.path.insert(0, str(Path(__file__).resolve().parent))
from cloth import up2


def normals(P):
    n = np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0)); return n / (np.linalg.norm(n, axis=-1, keepdims=True) + 1e-12)


def robot_points(rig):
    r = json.loads(Path(rig).read_text()); V, N = [], []
    g = np.random.default_rng(1)
    for q in r['meshes']:
        n = q['mesh']
        if not n.startswith('player_') or 'grabber' in n or 'shadow' in n: continue
        X = np.array(q['M']); p = np.array(q['v']) @ X[:3, :3].T + X[:3, 3]; T = p[np.array(q['tri']).reshape(-1, 3)]
        c = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); a = np.linalg.norm(c, axis=1); k = (a * 120000).astype(int) + 1
        i = np.repeat(np.arange(len(T)), k); u = g.random((len(i), 2)); f = u.sum(1) > 1; u[f] = 1 - u[f]
        V.append(T[i, 0] + (T[i, 1] - T[i, 0]) * u[:, :1] + (T[i, 2] - T[i, 0]) * u[:, 1:]); N.append((c / (a[:, None] + 1e-12))[i])
    return np.concatenate(V), np.concatenate(N)


def picture(sheets, angles, out, rig=None, h=720, w=620, span=2.2, mid=.95, eye=6.):
    """sheets: (P grid or points, colour, normals or None, light of its own or None)"""
    pts = []
    for q in sheets:
        P, c = q[0], np.array(q[1], float); n = q[2] if len(q) > 2 and q[2] is not None else None
        if n is None:
            while P.shape[0] * P.shape[1] < 2.2e5: P = up2(P)
            n = normals(P)
        g = q[3] if len(q) > 3 and q[3] is not None else np.zeros(3); pts.append((P.reshape(-1, 3), n.reshape(-1, 3), np.broadcast_to(c, P.reshape(-1, 3).shape) if c.ndim == 1 else c.reshape(-1, 3), np.broadcast_to(g, P.reshape(-1, 3).shape) if np.ndim(g) == 1 else g.reshape(-1, 3)))
    if rig: V, N = robot_points(rig); pts.append((V, N, np.broadcast_to(np.array((.20, .20, .225)), V.shape), np.zeros(V.shape)))
    V, N, C, E = (np.concatenate([q[i] for q in pts]) for i in range(4))
    row = []
    for a in angles:
        a = radians(a); f = np.array((sin(a), 0, cos(a))); f = f * cos(.10) + np.array((0, sin(.10), 0)); r = np.cross((0, 1, 0), f); r /= np.linalg.norm(r); r = -r; u = np.cross(f, -r)
        q = V - (0, mid, 0); z = eye - q @ f; k = eye / z * h / span
        x = (w / 2 + (q @ r) * k).astype(int); y = (h / 2 - (q @ u) * k).astype(int); ok = (x >= 0) & (x < w) & (y >= 0) & (y < h)
        i = np.flatnonzero(ok); b = np.full(h * w, 1e9); q1 = y[i] * w + x[i]; np.minimum.at(b, q1, z[i])
        for _ in range(1):                       # close pinholes: a point also hides what lies clearly behind its neighbours
            B = b.reshape(h, w); B = np.minimum.reduce([B, np.roll(B, 1, 0) + .02, np.roll(B, -1, 0) + .02, np.roll(B, 1, 1) + .02, np.roll(B, -1, 1) + .02]); b = B.ravel()
        i = i[z[i] <= b[q1] + 1e-6]
        n = N[i]; s = np.sign(n @ f); n = n * np.where(s == 0, 1, s)[:, None]
        key = f * .55 + r * -.55 + np.array((0, .75, 0)); key /= np.linalg.norm(key); hal = key + f; hal /= np.linalg.norm(hal)
        nl = np.clip(n @ key, 0, 1); nf = np.clip(n @ f, 0, 1); sp = np.clip(n @ hal, 0, 1) ** 26
        c = C[i] * (.16 + .85 * nl + .25 * nf)[:, None] + (C[i] * .6 + .10) * (sp * .8)[:, None] + C[i] * ((1 - nf) ** 3)[:, None] * .7
        c = c + E[i]; im = np.full((h, w, 3), .012); im[y[i], x[i]] = c; row.append(im)
    from PIL import Image
    S = np.concatenate(row, 1); S = np.clip(S, 0, 1) ** (1 / 2.2)
    Image.fromarray((S * 255).astype('u1')).save(out, quality=90)


if __name__ == '__main__':
    P = np.load(sys.argv[1])['P']
    picture([(P, (.30, .012, .045))], [float(x) for x in sys.argv[3].split(',')], sys.argv[2], sys.argv[4] if len(sys.argv) > 4 else None)
