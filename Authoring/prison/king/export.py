"""python3.13 export.py: king.npz and the baked clips -> Mod/Prison/king.bin (KNG1) and king-moves.bin (KNM1). Unity's axes, metres, facing +z, every joint unturned at rest."""
import pathlib, struct, subprocess, sys, zlib
import numpy as np
from base import Base, KIND
HERE = pathlib.Path(__file__).resolve().parent; OUT = HERE.parents[2] / 'Mod/Prison'; CLIPS = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path('/Users/server/dpw-033-notes/mouse-king/work/clips')
U = lambda v: np.stack([-v[..., 0], v[..., 2], -v[..., 1]], -1)            # a place or a direction
T = lambda q: np.stack([q[..., 0], -q[..., 2], q[..., 1], q[..., 3]], -1)   # a turn (the axes change hands: the axis goes the other way round)
name = lambda s: struct.pack('<B', len(s)) + s.encode()


def body():
    Z = np.load(HERE / 'king.npz'); m = Z['m']; f = Z['f'][:, ::-1]; v = np.zeros(len(Z['p']), KIND); v['p'] = U(Z['p']); v['n'][:, :3] = np.round(U(Z['n']) * 127); v['uv'] = Z['uv']; v['j'] = Z['joint']; w = np.round(Z['weight'] * 255).astype(int); w[:, 0] += 255 - w.sum(1); v['w'] = w
    a = Z['atlas'][::-1]; small = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{a.shape[1]}x{a.shape[0]}', '-i', '-', '-q:v', '2', '-pix_fmt', 'yuvj444p', '-f', 'mjpeg', '-'], input=a.tobytes(), stdout=subprocess.PIPE, check=True).stdout
    big = Base().jpeg; own, new = f[m == 0].astype('<u2'), f[m == 1].astype('<u2'); shapes = [k for k in Z.files if k.startswith('shape.')]; out = bytearray(struct.pack('<4s7I', b'KNG1', len(big), len(small), len(v), own.size, new.size, len(Z['names']), len(shapes))) + big + small
    for n, u, at in zip(Z['names'], Z['up'], U(Z['at'])): out += name(str(n)) + struct.pack('<i3f', u, *at)
    out += struct.pack('<I', len(Z['things']))  # the last joints are the things he holds
    for s in 'LR': out += struct.pack('<6f', *U(Z[f'eye.{s}.gaze']), *-U(Z[f'eye.{s}.right']))  # where the pupil looks at rest; the axis the lids turn about (+ shuts the upper one)
    out += v.tobytes() + own.tobytes() + new.tobytes()
    for k in shapes: d = U(Z[k]); i = np.nonzero(np.abs(d).max(1) > 1e-6)[0]; out += name(k[6:]) + struct.pack('<I', len(i)) + i.astype('<u2').tobytes() + d[i].astype('<f4').tobytes()
    (OUT / 'king.bin').write_bytes(out); print('king.bin', round(len(out) / 1024), 'kB', len(v), 'corners', len(f), 'triangles')


def moves():
    Z = np.load(HERE / 'king.npz'); names = [str(n) for n in Z['names']]; files = sorted(CLIPS.glob('*.npz')); out = bytearray(struct.pack('<I', len(files))); still = moving = 0
    for p in files:
        c = np.load(p, allow_pickle=True); assert c['turns'].shape[1] == len(names), (p.stem, 'is of another skeleton: bake it again'); q = T(c['turns'].astype(float)); q /= np.linalg.norm(q, axis=-1, keepdims=True); q = np.where(q[..., 3:] < 0, -q, q); at = U(c['places'].astype(float)); n = len(q); tracks = [k for k in c.files if k.startswith('track.')]
        out += name(str(c['name'])) + struct.pack('<?fI6f3f', bool(c['loop']), float(c['fps']), n, float(c['step']), float(c['throw']), *map(float, c['loops']), *map(float, c['accents']), *U(c['end'].astype(float))) + np.packbits(c['downL'], bitorder='little').tobytes() + np.packbits(c['downR'], bitorder='little').tobytes() + struct.pack('<I', len(c['marks']))
        for f, what, loud in c['marks']: out += struct.pack('<ff', float(f), float(loud)) + name(what)
        for i in range(len(names)):
            turns, places = np.abs(q[:, i] - q[0, i]).max() > 2e-4, np.abs(at[:, i] - at[0, i]).max() > 5e-5; deep = np.abs(q[:, i, 3]).min() < .35; far = np.abs(at[:, i]).max() > .8; out += struct.pack('<B', turns | places << 1 | int(deep) << 2 | int(far) << 3); moving += turns; still += not turns; k = 4 if deep else 3  # turned far, the fourth number cannot be had from the other three
            out += np.round((q[:, i, :k] if turns else q[:1, i, :k]) * 32767).astype('<i2').tobytes(); w = np.round((at[:, i] if places else at[:1, i]) * (2e4 if far else 4e4)); assert np.abs(w).max() < 32768, (p.stem, names[i]); out += w.astype('<i2').tobytes()
        out += struct.pack('<B', len(tracks))
        for k in tracks: out += name(k[6:]) + np.round(np.clip(c[k], 0, 1) * 255).astype('u1').tobytes()
        walk = float(c['step']) > 0; out += struct.pack('<?', walk)
        if walk:
            for k in ('stepL', 'stepR'): s = c[k].astype(float); out += np.concatenate([U(s[:, :3]), -s[:, 3:]], 1).astype('<f4').tobytes()
    z = zlib.compress(bytes(out), 9)[2:-4]; (OUT / 'king-moves.bin').write_bytes(struct.pack('<4sI', b'KNM1', len(out)) + z); print('king-moves.bin', round(len(z) / 1024), 'kB packed,', round(len(out) / 1024), 'kB;', len(files), 'clips, turning joints', moving, 'still', still)


if __name__ == '__main__': body(); moves()
