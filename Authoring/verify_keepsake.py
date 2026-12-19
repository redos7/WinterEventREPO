"""Check the miniature at rest and during a full rotation, including reused parts."""
from collections import Counter
from pathlib import Path
import sys
import numpy as np
from meshio_cabaret import read_glb, accessor

ROOT = Path(__file__).resolve().parents[1]
path = ROOT / 'Mod/TreeDecor/KeepersStation.glb'
doc, data = read_glb(path)
copies = dict(Village=1, Rails=1, Engine=1, Coach=2, Wheelset=6, Hand=8)
assert [mesh['name'] for mesh in doc['meshes']] == list(copies)
assert Counter(node['name'] for node in doc['nodes']) == copies
assert len(doc['materials']) == 1 and len(doc['images']) == 2
for image in doc['images']:
    view = doc['bufferViews'][image['bufferView']]
    assert data[view['byteOffset']:].startswith(b'\x89PNG\r\n\x1a\n')
lights = np.array(doc['meshes'][0]['extras']['glows'])
assert lights.shape[1] == 4 and np.all(lights[:, 3] > 0)
assert np.all(np.linalg.norm(lights[:, :3] - [0, .45, 0], axis=1) < 1.11)


def clearance(name, points):
    # Yaw about the bowl axis preserves distance to its centre. For the
    # in-plane rotations, bound the offset by the tip of each moving part.
    def radius(p):
        return np.linalg.norm(p, axis=-1).max()
    if name in ('Village', 'Rails'):
        extent = radius(points - [0, .45, 0])
    elif name == 'Hand':
        extent = radius([.164, .423, -.012]) + .182 + radius(points * [1.4, 1, 1])
    elif name == 'Wheelset':
        extent = radius([.074, -.277, .852]) + radius(points)
    else:
        extent = radius(points + [0, -.308, .852])
    return 1.11 - extent


triangles = 0
for mesh in doc['meshes']:
    name = mesh['name']
    prim, = mesh['primitives']
    assert prim['material'] == 0
    pos, normals, uv = [np.array(accessor(doc, data, prim['attributes'][k]))
                        for k in ['POSITION', 'NORMAL', 'TEXCOORD_0']]
    faces = np.array(accessor(doc, data, prim['indices'])).reshape(-1, 3)
    assert 0 <= faces.min() and faces.max() < len(pos) <= 65535
    assert len(pos) == len(normals) == len(uv) and np.isfinite(pos).all()
    assert uv.min() >= 0 and uv.max() <= 1
    assert np.allclose(np.linalg.norm(normals, axis=1), 1, atol=.0001)
    a, b, c = pos[faces].transpose(1, 0, 2)
    cross = np.cross(b-a, c-a)
    assert np.all(np.linalg.norm(cross, axis=1) > 1e-11), name
    dots = (normals[faces].mean(axis=1)*cross).sum(axis=1)
    assert np.all(dots > 0), (name, (dots <= 0).sum(), a[dots <= 0][:4])
    gap = clearance(name, pos * [1, 1, -1])
    assert gap > 0, (name, gap)
    triangles += copies[name] * len(faces)
    print(f'{name}: {len(faces)} triangles x {copies[name]}, clearance >= {gap*1000:.1f} mm')
if '--built' in sys.argv:
    assert path.read_bytes() in (ROOT / 'ci/plugin/StarlightCabaret.dll').read_bytes()
print(f'Keeper’s station passed, {triangles} triangles with {len(lights)} lamp anchors')
