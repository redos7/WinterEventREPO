"""python3.13 make.py: today's skin (Mod/Prison/mouse.bin) and his large paint (sources/MouseKing.glb) -> king.npz: parted skin, joints, weights, shapes, small paint."""
import json, pathlib, pickle, struct, sys
import numpy as np
from parts import Parts
from rig import Rig
from things import THINGS
HERE = pathlib.Path(__file__).resolve().parent


def paint():
    b = (HERE.parent / 'sources/MouseKing.glb').read_bytes(); n = struct.unpack_from('<I', b, 12)[0]; j = json.loads(b[20:20 + n]); v = j['bufferViews'][j['images'][0]['bufferView']]; o = 28 + n + v.get('byteOffset', 0); return b[o:o + v['byteLength']]


def tight(sk):
    """Only the points and corners that triangles still use."""
    c = np.unique(sk.f); new = np.full(len(sk.p), -1); new[c] = np.arange(len(c)); return c, new[sk.f]


if __name__ == '__main__':
    P = Parts(paint()); r = Rig(P); sk = r.sk; c, f = tight(sk); W = r.W[sk.pt[c]]; o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); w /= w.sum(1, keepdims=True); shapes = {}
    for k, (p0, d) in P.shapes.items(): full = np.zeros((len(sk.tag), 3)); full[p0:p0 + len(d)] = d; shapes['shape.' + k] = full[sk.pt[c]]
    eyes = {f'eye.{s}.{k}': np.array(P.eyes[s][k]) for s in 'LR' for k in ('c', 'r', 'fwd', 'right', 'up', 'gaze')}
    a = dict(p=sk.p[c], n=sk.n[c], uv=sk.uv[c], pt=sk.pt[c], f=f, m=sk.m, tag=sk.tag[sk.pt[c]].astype('<U10'), joint=o, weight=w); names, up, at = list(r.names), list(r.up), list(r.at)
    for thing, made in THINGS.items():  # each on a joint of its own that hangs on nothing
        q, n, uv, g = made(); k, v0 = len(names), len(a['p']); names.append(thing); up.append(-1); at.append(np.zeros(3)); one = np.zeros((len(q), 4)); one[:, 0] = 1; j = np.zeros((len(q), 4), int); j[:, 0] = k
        for x, y in dict(p=q, n=n, uv=uv, pt=np.arange(len(q)) + a['pt'].max() + 1, f=g + v0, m=np.ones(len(g), int), tag=np.array([thing] * len(q)), joint=j, weight=one).items(): a[x] = np.concatenate([a[x], y])
    shapes = {k: np.concatenate([v, np.zeros((len(a['p']) - len(v), 3))]) for k, v in shapes.items()}; f = a['f']; c = a['p']
    np.savez_compressed(HERE / 'king.npz', **a, names=np.array(names), up=np.array(up), at=np.array(at), things=np.array(list(THINGS)), atlas=(P.atlas * 255 + .5).astype(np.uint8), paint=(P.tex * 255 + .5).astype(np.uint8), **shapes, **eyes)
    print('KING', len(c), 'corners', len(f), 'triangles', len(names), 'joints', P.report)
