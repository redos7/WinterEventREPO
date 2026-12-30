"""Today's Mouse King out of Mod/Prison/mouse.bin, in metres, Blender's axes: feet at z 0, facing -y, his left hand at +x."""
import pathlib, struct
import numpy as np
ROOT = pathlib.Path(__file__).resolve().parents[3]
KIND = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('uv', '<f4', 2), ('j', 'u1', 4), ('w', 'u1', 4)])
blender = lambda v: np.stack([-v[:, 0], -v[:, 2], v[:, 1]], 1).astype(float)
unity = lambda v: np.stack([-v[:, 0], v[:, 2], -v[:, 1]], 1)


class Base:
    def __init__(self, path=ROOT / 'Mod/Prison/mouse.bin'):
        b = pathlib.Path(path).read_bytes(); magic, jpeg, nv, ni, nb = struct.unpack_from('<4s4I', b); o = 20; assert magic == b'PRC1'
        self.jpeg = b[o:o + jpeg]; o += jpeg; self.names, self.parents, at = [], [], []
        for _ in range(nb):
            k = b[o]; self.names.append(b[o + 1:o + 1 + k].decode()); o += 1 + k; q = struct.unpack_from('<i3f', b, o); o += 16; self.parents.append(q[0]); at.append(q[1:])
        v = np.frombuffer(b, KIND, nv, o); o += nv * KIND.itemsize; self.f = np.frombuffer(b, '<u2', ni, o).reshape(-1, 3).astype(int)
        self.at = blender(np.array(at)); self.p = blender(v['p']); n = blender(v['n'][:, :3].astype(float)); self.n = n / np.linalg.norm(n, axis=1, keepdims=True)
        self.uv = v['uv'].astype(float); self.j = v['j'].astype(int); self.w = v['w'] / 255.
        # corners at one place are one point of the skin
        _, first, self.weld = np.unique(np.round(self.p, 6), axis=0, return_index=True, return_inverse=True); self.weld = self.weld.ravel(); self.point = self.p[first]; self.wf = self.weld[self.f]


if __name__ == '__main__':
    s = Base(); print('corners', len(s.p), 'points', len(s.point), 'triangles', len(s.f), 'lo', s.p.min(0).round(4), 'hi', s.p.max(0).round(4)); print(dict(zip(s.names, s.at.round(3).tolist())))
    a = s.p[s.f]; g = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]); print('faces turned as their normals:', ((g * s.n[s.f[:, 0]]).sum(1) > 0).mean())
