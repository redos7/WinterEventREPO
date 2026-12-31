"""A quick look at the shapes without Unity: python3 look.py goods.bin out.png name[:pose][@turn,lean] ... ; grey clay, one lamp and a rim."""
import struct, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

def read(path):
    raw = Path(path).read_bytes()
    n, row = struct.unpack('<I', raw[8:12])[0], struct.calcsize('<24s4I10f')
    listed, data = [struct.unpack('<24s4I10f', raw[12 + k * row:12 + (k + 1) * row]) for k in range(n)], raw[12 + n * row:]
    out = {}
    for name, c, f, poses_, start, *box in listed:
        m = dict(name=name.rstrip(b'\0').decode(), at=start, poses=poses_, low=box[:3], size=box[3:6], ulow=box[6:8], usize=box[8:])
        at = start
        def take(kind, count, width):
            nonlocal at
            a = np.frombuffer(data, kind, count * width, at).reshape(-1, width)
            at += a.nbytes
            return a
        low, size = np.array(m['low']), np.array(m['size'])
        poses = [take('<u2', c, 3) / 65535 * size + low for _ in range(m['poses'] + 1)]
        normal, colour = take('i1', c, 3) / 127, take('u1', c, 4) / 255
        at += -(at - m['at']) % 2
        uv = take('<u2', c, 2) / 65535 * np.array(m['usize']) + np.array(m['ulow'])
        out[m['name']] = dict(poses=poses, normal=normal, colour=colour, uv=uv, faces=take('<u2', f, 3).astype(int))
    return out

def draw(m, pose, turn, lean, px, channel):
    at = m['poses'][pose]
    a, b = np.radians([turn, lean])
    R = np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]]) @ np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    p = at @ R.T
    f = m['faces']
    fn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
    n = np.zeros_like(p)
    for k in range(3): np.add.at(n, f[:, k], fn)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12) if pose else m['normal'] @ R.T
    mid, wide = (p.max(0) + p.min(0)) / 2, np.ptp(p[:, :2], axis=0).max() * 1.08
    q = (p - mid) / wide * px
    q[:, 1] *= -1
    q[:, :2] += px / 2
    lamp, rim = np.array([-.45, .65, .62]), np.array([.7, .2, -.68])
    base = np.array([.80, .74, .68]) if channel < 0 else None
    shade = np.clip(n @ lamp, 0, 1)[:, None] * .78 + np.clip(n @ rim, 0, 1)[:, None] * .35 + .20
    c = (base * shade) if base is not None else np.repeat(m['colour'][:, channel:channel + 1], 3, 1)
    img, deep = np.full((px, px, 3), .16), np.full((px, px), -1e9)
    for t in f[fn[:, 2] > 0]:
        v = q[t]
        x0, y0 = np.maximum(np.floor(v[:, :2].min(0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(v[:, :2].max(0)).astype(int), px - 1)
        if x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        d = (v[1, 1] - v[2, 1]) * (v[0, 0] - v[2, 0]) + (v[2, 0] - v[1, 0]) * (v[0, 1] - v[2, 1])
        if abs(d) < 1e-9: continue
        w0 = ((v[1, 1] - v[2, 1]) * (X - v[2, 0]) + (v[2, 0] - v[1, 0]) * (Y - v[2, 1])) / d
        w1 = ((v[2, 1] - v[0, 1]) * (X - v[2, 0]) + (v[0, 0] - v[2, 0]) * (Y - v[2, 1])) / d
        w2 = 1 - w0 - w1
        z = w0 * v[0, 2] + w1 * v[1, 2] + w2 * v[2, 2]
        ok = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6) & (z > deep[y0:y1 + 1, x0:x1 + 1])
        if not ok.any(): continue
        deep[y0:y1 + 1, x0:x1 + 1][ok] = z[ok]
        img[y0:y1 + 1, x0:x1 + 1][ok] = (w0[..., None] * c[t[0]] + w1[..., None] * c[t[1]] + w2[..., None] * c[t[2]])[ok]
    return (img.clip(0, 1) ** (1 / 1.6) * 255).astype('u1')

if __name__ == '__main__':
    models, px = read(sys.argv[1]), 330
    tiles = []
    for want in sys.argv[3:]:
        want, _, view = want.partition('@')
        name, _, pose = want.partition(':')
        channel = -1
        if '#' in name: name, c = name.split('#'); channel = 'rgba'.index(c)
        turn, lean = [float(v) for v in view.split(',')] if view else (25, 18)
        im = Image.fromarray(draw(models[name], int(pose or 0), turn, lean, px, channel))
        ImageDraw.Draw(im).text((6, 5), want + ' ' + view, fill=(255, 230, 150))
        tiles.append(im)
    cols = min(5, len(tiles))
    sheet = Image.new('RGB', (cols * px, -(-len(tiles) // cols) * px))
    for i, t in enumerate(tiles): sheet.paste(t, (i % cols * px, i // cols * px))
    sheet.save(sys.argv[2])
