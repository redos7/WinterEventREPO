"""Can one see through the walls, and is a stone burnt white? Without Blender, back faces left out as the game does.
    python3 Authoring/prison/dig_holes.py [--depths 0123] [--sheet OUT.png] [--map DIR]
Magenta is where nothing is left behind the wall (--kept: today's coal sheet, still whole, counts as a leak too). Looked at from five places before each
of the eight, with the loose block in and out. Then every stone that does not shine by itself is asked for its baked colour."""
import json, pathlib, struct, subprocess, sys
import numpy as np
ROOT = pathlib.Path(__file__).resolve().parents[2]; arg = lambda n, d=None: sys.argv[sys.argv.index(n) + 1] if n in sys.argv else d
MAP = pathlib.Path(arg('--map', str(ROOT / 'Map'))); FF = '/opt/homebrew/bin/ffmpeg'
FACES = [f['at'] for f in json.loads((ROOT / 'Authoring/prison/layout.json').read_text())['faces']]
EYES = ((0, 1.6, 4.9), (-1.3, 1.6, 5.1), (1.3, 1.6, 5.1), (0, .9, 5.0), (0, 1.6, 2.6)); W, H = 320, 240


def load(path):
    b = path.read_bytes(); n = struct.unpack('<I', b[12:16])[0]; d = json.loads(b[20:20 + n]); raw = b[28 + n:]; pics = {}
    def acc(i): a = d['accessors'][i]; v = d['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); t = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}[a['componentType']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]; return np.frombuffer(raw, t, a['count'] * k, o).reshape(-1, k)
    def picture(m):
        t = d['materials'][m]['pbrMetallicRoughness'].get('baseColorTexture')
        if not t: return None
        i = d['textures'][t['index']]['source']
        if i not in pics: v = d['bufferViews'][d['images'][i]['bufferView']]; x = subprocess.run([FF, '-loglevel', 'error', '-i', '-', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], input=raw[v.get('byteOffset', 0):][:v['byteLength']], capture_output=True).stdout; s = int((len(x) / 3) ** .5); pics[i] = np.frombuffer(x, np.uint8).reshape(s, s, 3)
        return pics[i]
    for nd in d['nodes']:
        if 'mesh' not in nd: continue
        p = d['meshes'][nd['mesh']]['primitives'][0]; at = np.array(nd.get('translation', [0, 0, 0]), np.float32); V = (acc(p['attributes']['POSITION']) + at) * np.array([1, 1, -1], np.float32); I = acc(p['indices']).reshape(-1, 3).astype(int)
        yield nd['name'], V[I], (acc(p['attributes']['TEXCOORD_0'])[I] if 'TEXCOORD_0' in p['attributes'] else None), (lambda m=p['material']: picture(m))


def seen(eye, to, T, C, U=None, pic=None, size=(W, H), lens=18., cull=True, back=(255, 0, 255)):
    """A picture of triangles T by a depth buffer; C a colour for each, or U and pic for a painted one."""
    w, h = size; f = np.subtract(to, eye).astype(float); f /= np.linalg.norm(f); r = np.cross([0, 1, 0], f); r /= np.linalg.norm(r); u = np.cross(f, r); k = w * lens / 36
    d = T - np.array(eye); z = d @ f; x = w / 2 + k * (d @ r) / np.maximum(z, 1e-6); y = h / 2 - k * (d @ u) / np.maximum(z, 1e-6); area = (x[:, 1] - x[:, 0]) * (y[:, 2] - y[:, 0]) - (x[:, 2] - x[:, 0]) * (y[:, 1] - y[:, 0])
    keep = (z > .05).all(1) & (x.max(1) > 0) & (x.min(1) < w) & (y.max(1) > 0) & (y.min(1) < h) & (area * FRONT > 1e-9 if cull else np.abs(area) > 1e-9); img = np.zeros((h, w, 3), np.uint8); img[:] = back; near = np.zeros((h, w)); who = np.full((h, w), -1)
    for i in np.where(keep)[0]:
        x0, x1, y0, y1 = max(0, int(x[i].min())), min(w - 1, int(x[i].max()) + 1), max(0, int(y[i].min())), min(h - 1, int(y[i].max()) + 1); X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        b = ((X - x[i, 0]) * (y[i, 2] - y[i, 0]) - (x[i, 2] - x[i, 0]) * (Y - y[i, 0])) / area[i]; c = ((x[i, 1] - x[i, 0]) * (Y - y[i, 0]) - (X - x[i, 0]) * (y[i, 1] - y[i, 0])) / area[i]; a = 1 - b - c; q = a / z[i, 0] + b / z[i, 1] + c / z[i, 2]
        s = near[y0:y1 + 1, x0:x1 + 1]; m = (a >= -1e-6) & (b >= -1e-6) & (c >= -1e-6) & (q > s); s[m] = q[m]; who[y0:y1 + 1, x0:x1 + 1][m] = i
        if pic is None: img[y0:y1 + 1, x0:x1 + 1][m] = C[i]
        else: g = [(a * U[i, 0, e] / z[i, 0] + b * U[i, 1, e] / z[i, 1] + c * U[i, 2, e] / z[i, 2]) / np.maximum(q, 1e-9) for e in (0, 1)]; img[y0:y1 + 1, x0:x1 + 1][m] = pic[np.clip(g[1][m] * pic.shape[0], 0, pic.shape[0] - 1).astype(int), np.clip(g[0][m] * pic.shape[1], 0, pic.shape[1] - 1).astype(int)]
    return img, who
FRONT = -1.                                                     # the sign of a face that looks at us (a whole block shows its front, not its inside)
def on_wall(eye, to, size=(W, H), lens=18.):
    """Which points of the picture look at the wall itself, not at the floor or past its ends."""
    w, h = size; f = np.subtract(to, eye).astype(float); f /= np.linalg.norm(f); r = np.cross([0, 1, 0], f); r /= np.linalg.norm(r); u = np.cross(f, r); k = w * lens / 36; X, Y = np.meshgrid(np.arange(w) + .5 - w / 2, h / 2 - np.arange(h) - .5)
    way = f[None, None] * k + X[..., None] * r + Y[..., None] * u; t = (6.45 - eye[2]) / np.where(way[..., 2] > 1e-6, way[..., 2], np.nan); x, y = eye[0] + t * way[..., 0], eye[1] + t * way[..., 1]; return (np.abs(x) < 7.85) & (y > .08) & (y < 4.75)
WHITE = {0: 110, 1: 170, 2: 175, 3: 150}                          # the darkest of the three colours may not be brighter than this on a stone that does not shine

if __name__ == '__main__':
    old = [(T, n) for n, T, *_ in load(MAP / 'Prison.glb') if n == 'Rest'][0][0]; old = old[(old[:, :, 2].min(1) > 6.45) & (old[:, :, 1].max(1) > .40) & (np.abs(old[:, :, 0]).max(1) < 8.6)]
    if '--kept' not in sys.argv: old = old[~((old[:, :, 1].max(1) < 4.90) & (np.abs(old[:, :, 0]).max(1) < 7.95))]            # as the game drops it (parts.md); what stays closes the ceiling and the ends and is no leak
    wall = {}
    for f in ('PrisonMine.glb', 'PrisonDeep.glb'):
        for n, T, U, pic in load(MAP / f):
            if n.startswith(('Seam', 'Heart')): wall.setdefault(int(n[-1]), []).append((n, T, U, pic))
    rows = []
    for d in [int(v) for v in arg('--depths', '0123')]:
        parts = wall[d]; pic = parts[0][3](); size = pic.shape[0]; bad = {}; row = []
        A = np.concatenate([t for _, t, *_ in parts]); U = np.concatenate([u for *_, u, _ in parts]); own = np.repeat(np.arange(len(parts)), [len(t) for _, t, *_ in parts]); dull = np.array(['.glow.' not in n and not n.startswith('Heart') and not n.endswith('.0.d1') and not n.endswith('.back.d3') for n, *_ in parts])
        for i, (x, y, z) in enumerate(FACES):                                                          # what burns white before one's eyes; the crystals on the blocks of depth 1 and the heart itself may
            for a, b, c in EYES[:3]:
                img, who = seen((x + a, b, c), (x, 1.3, 6.4), A, None, U, pic); hot = (who >= 0) & (img.min(2) > WHITE[d]); hot &= dull[own[np.maximum(who, 0)]]
                for t in np.unique(who[hot]): n = parts[own[t]][0]; v = bad.setdefault(n, [0, 0, None]); m = hot & (who == t); v[0] += int(m.sum()); v[1] = max(v[1], int(img[m].min(1).max())); v[2] = A[t].mean(0).round(2).tolist()
        print(f'depth {d}: {sum(v[0] for v in bad.values())} points of {24 * W * H} burnt white on stones that do not shine', sorted(([v[0], n, *v[1:]] for n, v in bad.items()), reverse=True)[:4])
        for out in (False, True):
            holes = 0; total = 0; worst = (0, None)
            for i, (x, y, z) in enumerate(FACES):
                T = [t for n, t, *_ in parts if not (out and n == f'Seam{i}.0.d{d}')]; n = sum(map(len, T)); A = np.concatenate(T + [old]); C = np.zeros((len(A), 3), np.uint8); C[:n] = (70, 80, 90); C[n:] = (255, 0, 255) if '--kept' in sys.argv else (30, 28, 26)
                side = np.cross(A[:n, 1] - A[:n, 0], A[:n, 2] - A[:n, 0]); lit = side[:, 2] / (np.linalg.norm(side, axis=1) + 1e-9); C[:n] = np.clip(60 + 120 * np.abs(lit), 0, 255)[:, None]
                for k, (a, b, c) in enumerate(EYES):
                    img, _ = seen((x + a, b, c), (x, 1.3 if k != 3 else 1.0, 6.4), A, C); look = on_wall((x + a, b, c), (x, 1.3 if k != 3 else 1.0, 6.4)); m = (img == (255, 0, 255)).all(2) & look; img[~look] = 0; holes += m.sum(); total += look.sum()
                    if m.sum() > worst[0]: Y, X = np.where(m); worst = (int(m.sum()), (i, k), (int(np.median(X)), int(np.median(Y))))
                    if k in (0, 1) and i in (2, 4): row.append(img)
            print(f'   block {"out" if out else "in "}: {holes} of {total} points see through ({100 * holes / total:.3f} %), worst {worst}', flush=True)
        rows.append(np.concatenate(row, 1))
    if '--sheet' in sys.argv: s = np.concatenate(rows, 0); subprocess.run([FF, '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{s.shape[1]}x{s.shape[0]}', '-i', '-', '-frames:v', '1', '-update', '1', arg('--sheet')], input=s.tobytes(), check=True)
